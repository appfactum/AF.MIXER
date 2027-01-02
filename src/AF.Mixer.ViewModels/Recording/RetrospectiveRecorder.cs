using System.Diagnostics;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Nachträgliche Aufnahme: merkt sich alles, was ohne laufende Aufnahme gespielt wird (die letzten zehn Minuten), und
/// macht auf Wunsch einen Clip aus der letzten zusammenhängenden Phrase. Lief der Transport, liegen die Noten wie
/// gespielt im Song; stand er, beginnt der Clip am Takt der Abspielposition im Projekttempo. Ausdruck der Noten, Räder und
/// Druck kommen mit; das Haltepedal verlängert die Noten wie bei der normalen Aufnahme. Thread-sicher.
/// </summary>
public sealed class RetrospectiveRecorder : ILivePerformanceRecorder
{
    /// <summary>Älteste gemerkte Note in Sekunden.</summary>
    public const double MaximumAgeSeconds = 600.0;

    /// <summary>Pause, ab der eine neue Phrase beginnt (nur ohne laufenden Transport).</summary>
    public const double PhraseGapSeconds = 4.0;

    private const int MaximumNotes = 20_000;
    private const int MaximumControllerPoints = 200_000;
    private const int MaximumExpressionPointsPerNote = 20_000;

    private readonly Lock _lock = new();
    private readonly Func<double> _clockSeconds;
    private readonly Dictionary<int, HeldNote> _held = [];
    private readonly Dictionary<(int NoteNumber, NoteExpressionKind Kind), double> _keyExpression = [];
    private readonly Dictionary<int, double> _forgottenPositions = [];
    private readonly List<ControllerPoint> _controllerPoints = [];
    private readonly HashSet<int> _notesHeldByPedal = [];
    private readonly List<CapturedNote> _notes = [];
    private bool _isSustainPedalDown;

    /// <summary>Erzeugt den Speicher; <paramref name="clockSeconds"/> liefert die Zeit (für Tests ersetzbar).</summary>
    public RetrospectiveRecorder(Func<double>? clockSeconds = null)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        _clockSeconds = clockSeconds ?? (() => stopwatch.Elapsed.TotalSeconds);
    }

    /// <summary>True, wenn es etwas zu übernehmen gibt.</summary>
    public bool HasNotes
    {
        get
        {
            lock (_lock)
            {
                return _notes.Count > 0;
            }
        }
    }

    /// <summary>Taste gedrückt.</summary>
    public void NoteOn(int noteNumber, double velocity, double beatPosition, bool isPlaying, int channel = 0)
    {
        lock (_lock)
        {
            double now = _clockSeconds();
            if (_held.ContainsKey(noteNumber))
            {
                Complete(noteNumber, now, beatPosition);
            }

            HeldNote held = new(now, beatPosition, Math.Clamp(velocity, 0.01, 1.0), isPlaying, channel);
            foreach (NoteExpressionKind kind in Enum.GetValues<NoteExpressionKind>())
            {
                // Werte, die vor dem Anschlag kamen, gehören zum Notenanfang (wie bei der normalen Aufnahme).
                if (kind != NoteExpressionKind.Pressure && _keyExpression.TryGetValue((noteNumber, kind), out double value) && value != NoteExpressionPoint.NeutralValue(kind))
                {
                    held.Expression.Add((kind, now, beatPosition, value));
                }
            }

            _held[noteNumber] = held;
        }
    }

    /// <summary>Taste losgelassen.</summary>
    public void NoteOff(int noteNumber, double beatPosition, double releaseVelocity = 0.0)
    {
        lock (_lock)
        {
            if (!_held.TryGetValue(noteNumber, out HeldNote? held))
            {
                return;
            }

            held.ReleaseVelocity = releaseVelocity;
            if (_isSustainPedalDown)
            {
                _notesHeldByPedal.Add(noteNumber);
            }
            else
            {
                Complete(noteNumber, _clockSeconds(), beatPosition);
            }
        }
    }

    /// <inheritdoc />
    public void SetNoteExpression(NoteExpressionKind kind, int noteNumber, double value, double beatPosition)
    {
        lock (_lock)
        {
            _keyExpression[(noteNumber, kind)] = value;
            if (_held.TryGetValue(noteNumber, out HeldNote? held))
            {
                addExpression(held, kind, value, beatPosition);
            }
        }
    }

    /// <inheritdoc />
    public void SetChannelExpression(NoteExpressionKind kind, int channel, double value, double beatPosition)
    {
        lock (_lock)
        {
            foreach (HeldNote held in _held.Values)
            {
                if (held.Channel == channel)
                {
                    addExpression(held, kind, value, beatPosition);
                }
            }
        }
    }

    /// <inheritdoc />
    public void SetController(int controller, double value, double beatPosition)
    {
        lock (_lock)
        {
            if (_controllerPoints.Count >= MaximumControllerPoints)
            {
                // Die ältere Hälfte vergessen; die zuletzt gültigen Stellungen bleiben bekannt.
                foreach (ControllerPoint point in _controllerPoints.Take(MaximumControllerPoints / 2))
                {
                    _forgottenPositions[point.Controller] = point.Value;
                }

                _controllerPoints.RemoveRange(0, MaximumControllerPoints / 2);
            }

            _controllerPoints.Add(new ControllerPoint(controller, _clockSeconds(), beatPosition, value));
        }
    }

    /// <inheritdoc />
    public void SetSustainPedal(bool isDown, double beatPosition)
    {
        lock (_lock)
        {
            _isSustainPedalDown = isDown;
            if (isDown || _notesHeldByPedal.Count == 0)
            {
                return;
            }

            double now = _clockSeconds();
            foreach (int noteNumber in _notesHeldByPedal.ToArray())
            {
                Complete(noteNumber, now, beatPosition);
            }
        }
    }

    /// <summary>Vergisst alles (nach einer echten Aufnahme oder einem Projektwechsel).</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _held.Clear();
            _notes.Clear();
            _notesHeldByPedal.Clear();
            foreach (ControllerPoint point in _controllerPoints)
            {
                _forgottenPositions[point.Controller] = point.Value;
            }

            _controllerPoints.Clear();
        }
    }

    /// <summary>
    /// Clip aus der letzten Phrase; die übernommenen Noten werden danach vergessen. Null, wenn nichts gespielt wurde.
    /// </summary>
    /// <param name="meter">Taktarten (Clip auf ganze Takte).</param>
    /// <param name="tempo">Tempokarte (für frei gespielte Phrasen).</param>
    /// <param name="playheadBeat">Abspielposition (Anfang frei gespielter Phrasen).</param>
    /// <param name="clipName">Name des Clips.</param>
    public MidiClipDefinition? Capture(MeterMap meter, TempoMap tempo, double playheadBeat, string clipName)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(tempo);
        lock (_lock)
        {
            double now = _clockSeconds();
            foreach (int noteNumber in _held.Keys.ToList())
            {
                Complete(noteNumber, now, _held[noteNumber].StartBeat);
            }

            if (_notes.Count == 0)
            {
                return null;
            }

            List<CapturedNote> phrase = LastPhrase();
            _notes.RemoveRange(_notes.Count - phrase.Count, phrase.Count);
            List<NoteDefinition> notes;
            double clipStart;
            bool wasPlaying = phrase[^1].WasPlaying;
            double firstSeconds = phrase.Min(note => note.StartSeconds);

            // Frei gespielt: Zeit in Schläge im Tempo der Abspielposition.
            double beatsPerSecond = tempo.TempoAt(Math.Max(0.0, playheadBeat)) / 60.0;
            if (wasPlaying)
            {
                double firstBeat = phrase.Min(note => note.StartBeat);
                clipStart = meter.BarStartBeat(meter.BarAtBeat(Math.Max(0.0, firstBeat)));
                notes = [.. phrase.Select(note => new NoteDefinition
                {
                    StartBeat = Math.Max(0.0, note.StartBeat) - clipStart,
                    LengthBeats = Math.Max(NoteRecorder.MinimumRecordedLengthBeats, note.EndBeat - note.StartBeat),
                    NoteNumber = note.NoteNumber,
                    Velocity = note.Velocity,
                    ReleaseVelocity = note.ReleaseVelocity > 0.0 ? note.ReleaseVelocity : null,
                    Expression = expressionOf(note, null),
                })];
            }
            else
            {
                // Erste Note am Clipanfang.
                clipStart = meter.BarStartBeat(meter.BarAtBeat(Math.Max(0.0, playheadBeat)));
                notes = [.. phrase.Select(note => new NoteDefinition
                {
                    StartBeat = (note.StartSeconds - firstSeconds) * beatsPerSecond,
                    LengthBeats = Math.Max(NoteRecorder.MinimumRecordedLengthBeats, (note.EndSeconds - note.StartSeconds) * beatsPerSecond),
                    NoteNumber = note.NoteNumber,
                    Velocity = note.Velocity,
                    ReleaseVelocity = note.ReleaseVelocity > 0.0 ? note.ReleaseVelocity : null,
                    Expression = expressionOf(note, beatsPerSecond),
                })];
            }

            double lastEnd = clipStart + notes.Max(note => note.StartBeat + note.LengthBeats);
            int endBar = meter.BarAtBeat(lastEnd - 1e-6) + 1;
            double clipEnd = Math.Max(meter.BarStartBeat(meter.BarAtBeat(clipStart) + 1), meter.BarStartBeat(endBar));
            return new MidiClipDefinition
            {
                Name = clipName,
                StartBeat = clipStart,
                LengthBeats = clipEnd - clipStart,
                Notes = [.. notes.OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber)],
                Controllers = controllersOf(firstSeconds, phrase.Max(note => note.EndSeconds), point => wasPlaying ? point.Beat - clipStart : (point.Seconds - firstSeconds) * beatsPerSecond),
            };
        }
    }

    // Letzte Phrase: gleiche Art (Transport lief oder nicht); frei gespielt endet sie an einer Pause, mit laufendem
    // Transport an einem Rücksprung (Schleife) oder einer langen Pause.
    private List<CapturedNote> LastPhrase()
    {
        List<CapturedNote> ordered = [.. _notes];
        bool wasPlaying = ordered[^1].WasPlaying;
        int first = ordered.Count - 1;
        double phraseStartSeconds = ordered[^1].StartSeconds;
        double phraseStartBeat = ordered[^1].StartBeat;
        for (int index = ordered.Count - 2; index >= 0; index--)
        {
            CapturedNote note = ordered[index];
            if (note.WasPlaying != wasPlaying
                || phraseStartSeconds - note.EndSeconds > (wasPlaying ? PhraseGapSeconds * 4 : PhraseGapSeconds)
                || (wasPlaying && note.StartBeat > phraseStartBeat + 1e-6))
            {
                break;
            }

            first = index;
            phraseStartSeconds = Math.Min(phraseStartSeconds, note.StartSeconds);
            phraseStartBeat = Math.Min(phraseStartBeat, note.StartBeat);
        }

        return ordered.GetRange(first, ordered.Count - first);
    }

    private void addExpression(HeldNote held, NoteExpressionKind kind, double value, double beatPosition)
    {
        if (held.Expression.Count < MaximumExpressionPointsPerNote)
        {
            held.Expression.Add((kind, _clockSeconds(), beatPosition, value));
        }
    }

    // Ausdruck einer Note ab ihrem Anfang; ohne beatsPerSecond gelten die Schläge des laufenden Songs.
    private static List<NoteExpressionPoint>? expressionOf(CapturedNote note, double? beatsPerSecond)
        => NoteRecorder.ThinExpression([.. note.Expression.Select(point => new NoteExpressionPoint(
            point.Kind,
            Math.Max(0.0, beatsPerSecond is double speed ? (point.Seconds - note.StartSeconds) * speed : point.Beat - note.StartBeat),
            point.Value))]);

    // Reglerverläufe einer Phrase; Regler, die vorher schon bewegt waren (Modulationsrad oben), gelten vom Clipanfang an.
    private List<ClipControllerPoint>? controllersOf(double firstSeconds, double lastSeconds, Func<ControllerPoint, double> beatInClip)
    {
        Dictionary<int, double> positions = new(_forgottenPositions);
        List<ClipControllerPoint> points = [];
        foreach (ControllerPoint point in _controllerPoints)
        {
            if (point.Seconds < firstSeconds)
            {
                positions[point.Controller] = point.Value;
            }
            else if (point.Seconds <= lastSeconds)
            {
                points.Add(new ClipControllerPoint(point.Controller, Math.Max(0.0, beatInClip(point)), point.Value));
            }
        }

        return NoteRecorder.BuildControllers(positions.Where(position => position.Value != 0.0).Select(position => new ClipControllerPoint(position.Key, 0.0, position.Value)).Concat(points));
    }

    private void Complete(int noteNumber, double endSeconds, double endBeat)
    {
        HeldNote held = _held[noteNumber];
        _held.Remove(noteNumber);
        _notesHeldByPedal.Remove(noteNumber);
        _notes.Add(new CapturedNote(held.StartSeconds, Math.Max(held.StartSeconds, endSeconds), held.StartBeat, held.WasPlaying ? Math.Max(held.StartBeat, endBeat) : held.StartBeat, noteNumber, held.Velocity, held.WasPlaying, held.ReleaseVelocity, held.Expression));
        _notes.Sort((a, b) => a.StartSeconds.CompareTo(b.StartSeconds));
        double oldest = endSeconds - MaximumAgeSeconds;
        int expired = _notes.FindIndex(note => note.EndSeconds >= oldest);
        if (expired > 0)
        {
            _notes.RemoveRange(0, expired);
        }

        if (_notes.Count > MaximumNotes)
        {
            _notes.RemoveRange(0, _notes.Count - MaximumNotes);
        }
    }

    private sealed record CapturedNote(double StartSeconds, double EndSeconds, double StartBeat, double EndBeat, int NoteNumber, double Velocity, bool WasPlaying,
        double ReleaseVelocity, List<(NoteExpressionKind Kind, double Seconds, double Beat, double Value)> Expression);

    /// <summary>Stellung eines Reglers zu einem Zeitpunkt.</summary>
    private readonly record struct ControllerPoint(int Controller, double Seconds, double Beat, double Value);

    /// <summary>Eine gehaltene Note mit ihrem bisherigen Ausdruck.</summary>
    private sealed class HeldNote(double startSeconds, double startBeat, double velocity, bool wasPlaying, int channel)
    {
        public double StartSeconds { get; } = startSeconds;

        public double StartBeat { get; } = startBeat;

        public double Velocity { get; } = velocity;

        public bool WasPlaying { get; } = wasPlaying;

        public int Channel { get; } = channel;

        public double ReleaseVelocity { get; set; }

        public List<(NoteExpressionKind Kind, double Seconds, double Beat, double Value)> Expression { get; } = [];
    }
}
