using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Sammelt live gespielte Noten während der Aufnahme und macht daraus einen Clip.
/// Thread-sicher: Noten kommen aus dem MIDI-Thread, Start und Ende aus dem UI-Thread.
/// </summary>
public sealed class NoteRecorder : ILivePerformanceRecorder
{
    /// <summary>Kürzeste aufgenommene Note in Schlägen (1/64), damit sehr kurze Anschläge sichtbar bleiben.</summary>
    public const double MinimumRecordedLengthBeats = 1.0 / 16.0;

    private readonly Lock _recordingLock = new();
    private readonly List<NoteDefinition> _completedNotes = [];
    private readonly Dictionary<int, HeldNote> _heldNotes = [];
    private readonly Dictionary<(int NoteNumber, NoteExpressionKind Kind), double> _keyExpression = [];
    private readonly Dictionary<int, double> _controllerPositions = [];
    private readonly List<(int Controller, double Beat, double Value)> _controllerPoints = [];
    private readonly List<(double Beat, byte[] Data)> _systemExclusives = [];
    private readonly HashSet<int> _notesHeldByPedal = [];
    private bool _isRecording;
    private bool _isSustainPedalDown;
    private double _recordingStartBeat;
    private double _recordingEndBeat = double.PositiveInfinity;
    private bool _ignoresEarlyNotes;

    /// <summary>True während der Aufnahme.</summary>
    public bool IsRecording
    {
        get
        {
            lock (_recordingLock)
            {
                return _isRecording;
            }
        }
    }

    /// <summary>Anzahl bisher abgeschlossener Noten.</summary>
    public int RecordedNoteCount
    {
        get
        {
            lock (_recordingLock)
            {
                return _completedNotes.Count;
            }
        }
    }

    /// <summary>
    /// Startet die Aufnahme ab einer Position. Mit <paramref name="endBeat"/> (Punch-Out) enden Noten dort, später
    /// angeschlagene werden nicht aufgenommen. <paramref name="ignoresEarlyNotes"/> (Punch-In, Vorlauf): Anschläge
    /// deutlich vor dem Start gehören zum Mitspielen und werden nicht aufgenommen; sonst zählen sie ab dem Start.
    /// </summary>
    public void Begin(double startBeat, double? endBeat = null, bool ignoresEarlyNotes = false)
    {
        lock (_recordingLock)
        {
            _completedNotes.Clear();
            _heldNotes.Clear();
            _notesHeldByPedal.Clear();
            _controllerPoints.Clear();
            _systemExclusives.Clear();
            _recordingStartBeat = Math.Max(0.0, startBeat);

            // Regler, die beim Start schon bewegt sind (Modulationsrad oben), gelten von Anfang an.
            foreach ((int controller, double value) in _controllerPositions)
            {
                if (value != 0.0)
                {
                    _controllerPoints.Add((controller, _recordingStartBeat, value));
                }
            }

            _recordingEndBeat = endBeat is double end && end > _recordingStartBeat ? end : double.PositiveInfinity;
            _ignoresEarlyNotes = ignoresEarlyNotes;
            _isRecording = true;
        }
    }

    /// <summary>Merkt den Beginn einer Note. Anschläge vor dem Aufnahmestart zählen ab dem Start.</summary>
    public void NoteOn(int noteNumber, double velocity, double beatPosition, int channel = 0)
    {
        lock (_recordingLock)
        {
            if (!_isRecording || beatPosition >= _recordingEndBeat || (_ignoresEarlyNotes && beatPosition < _recordingStartBeat - EarlyToleranceBeats))
            {
                return;
            }

            if (_heldNotes.ContainsKey(noteNumber))
            {
                CompleteHeldNote(noteNumber, beatPosition);
            }

            HeldNote held = new(Math.Max(_recordingStartBeat, beatPosition), Math.Clamp(velocity, 0.01, 1.0), channel);
            foreach (NoteExpressionKind kind in Enum.GetValues<NoteExpressionKind>())
            {
                // Werte, die vor dem Anschlag kamen (MIDI 2.0 und MPE schicken sie voraus), gehören zum Notenanfang.
                if (kind != NoteExpressionKind.Pressure && _keyExpression.TryGetValue((noteNumber, kind), out double value) && value != NoteExpressionPoint.NeutralValue(kind))
                {
                    held.Expression.Add(new NoteExpressionPoint(kind, 0.0, value));
                }
            }

            _heldNotes[noteNumber] = held;
        }
    }

    /// <summary>Schließt eine gehaltene Note ab.</summary>
    public void NoteOff(int noteNumber, double beatPosition, double releaseVelocity = 0.0)
    {
        lock (_recordingLock)
        {
            if (!_isRecording || !_heldNotes.TryGetValue(noteNumber, out HeldNote? held))
            {
                return;
            }

            held.ReleaseVelocity = releaseVelocity;

            // Mit gedrücktem Haltepedal klingt die Note weiter: Sie endet erst, wenn das Pedal losgelassen wird.
            // So bleibt der Pedalklang in der Aufnahme erhalten, auch ohne gespeicherte Pedal-Ereignisse.
            if (_isSustainPedalDown)
            {
                _notesHeldByPedal.Add(noteNumber);
            }
            else
            {
                CompleteHeldNote(noteNumber, beatPosition);
            }
        }
    }

    /// <inheritdoc />
    public void SetNoteExpression(NoteExpressionKind kind, int noteNumber, double value, double beatPosition)
    {
        lock (_recordingLock)
        {
            _keyExpression[(noteNumber, kind)] = value;
            if (_isRecording && beatPosition < _recordingEndBeat && _heldNotes.TryGetValue(noteNumber, out HeldNote? held))
            {
                held.Expression.Add(new NoteExpressionPoint(kind, Math.Max(0.0, beatPosition - held.StartBeat), value));
            }
        }
    }

    /// <inheritdoc />
    public void SetChannelExpression(NoteExpressionKind kind, int channel, double value, double beatPosition)
    {
        lock (_recordingLock)
        {
            if (!_isRecording || beatPosition >= _recordingEndBeat)
            {
                return;
            }

            foreach (HeldNote held in _heldNotes.Values)
            {
                if (held.Channel == channel)
                {
                    held.Expression.Add(new NoteExpressionPoint(kind, Math.Max(0.0, beatPosition - held.StartBeat), value));
                }
            }
        }
    }

    /// <inheritdoc />
    public void SetController(int controller, double value, double beatPosition)
    {
        lock (_recordingLock)
        {
            _controllerPositions[controller] = value;
            if (_isRecording && beatPosition < _recordingEndBeat)
            {
                _controllerPoints.Add((controller, Math.Max(_recordingStartBeat, beatPosition), value));
            }
        }
    }

    /// <summary>Merkt eine System-Exclusive-Nachricht (mit Rahmen F0 … F7).</summary>
    public void AddSystemExclusive(byte[] message, double beatPosition)
    {
        lock (_recordingLock)
        {
            if (_isRecording && beatPosition < _recordingEndBeat)
            {
                _systemExclusives.Add((Math.Max(_recordingStartBeat, beatPosition), message));
            }
        }
    }

    /// <inheritdoc />
    public void SetSustainPedal(bool isDown, double beatPosition)
    {
        lock (_recordingLock)
        {
            _isSustainPedalDown = isDown;
            if (isDown || !_isRecording)
            {
                return;
            }

            foreach (int pedalHeldNote in _notesHeldByPedal)
            {
                if (_heldNotes.ContainsKey(pedalHeldNote))
                {
                    CompleteHeldNote(pedalHeldNote, beatPosition);
                }
            }

            _notesHeldByPedal.Clear();
        }
    }

    /// <summary>
    /// Beendet die Aufnahme. Noch gehaltene Noten enden an der Stopp-Position.
    /// Der Clip beginnt am Takt der ersten Note und endet am Taktende nach der letzten; null, wenn nichts gespielt wurde.
    /// </summary>
    public MidiClipDefinition? Finish(double stopBeat, int beatsPerBar, string clipName) => Finish(stopBeat, MeterMap.Constant(Math.Max(1, beatsPerBar), 4), clipName);

    /// <summary>Wie oben, mit Takten aus der Taktartkarte (Taktartwechsel).</summary>
    public MidiClipDefinition? Finish(double stopBeat, MeterMap meter, string clipName)
    {
        ArgumentNullException.ThrowIfNull(meter);
        lock (_recordingLock)
        {
            if (!_isRecording)
            {
                return null;
            }

            foreach (int heldNoteNumber in _heldNotes.Keys.ToList())
            {
                CompleteHeldNote(heldNoteNumber, stopBeat);
            }

            _isRecording = false;
            if (_completedNotes.Count == 0)
            {
                return null;
            }

            double firstNoteBeat = _completedNotes.Min(note => note.StartBeat);
            double lastNoteEndBeat = _completedNotes.Max(note => note.StartBeat + note.LengthBeats);
            double clipStartBeat = meter.BarStartBeat(meter.BarAtBeat(firstNoteBeat));
            int endBar = meter.BarAtBeat(Math.Max(firstNoteBeat, lastNoteEndBeat - 1e-6)) + 1;
            double clipEndBeat = Math.Max(meter.BarStartBeat(meter.BarAtBeat(firstNoteBeat) + 1), meter.BarStartBeat(endBar));

            MidiClipDefinition recordedClip = new()
            {
                Name = clipName,
                StartBeat = clipStartBeat,
                LengthBeats = clipEndBeat - clipStartBeat,
            };
            foreach (NoteDefinition completedNote in _completedNotes.OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber))
            {
                completedNote.StartBeat -= clipStartBeat;
                recordedClip.Notes.Add(completedNote);
            }

            AddControlData(recordedClip, clipStartBeat);
            _completedNotes.Clear();
            return recordedClip;
        }
    }

    /// <summary>Verwirft eine laufende Aufnahme.</summary>
    public void Cancel()
    {
        lock (_recordingLock)
        {
            _isRecording = false;
            _completedNotes.Clear();
            _heldNotes.Clear();
        }
    }

    private const double EarlyToleranceBeats = 0.125;

    private void CompleteHeldNote(int noteNumber, double endBeat)
    {
        endBeat = Math.Min(endBeat, _recordingEndBeat);
        HeldNote held = _heldNotes[noteNumber];
        _heldNotes.Remove(noteNumber);
        _notesHeldByPedal.Remove(noteNumber);
        _completedNotes.Add(new NoteDefinition
        {
            StartBeat = held.StartBeat,
            LengthBeats = Math.Max(MinimumRecordedLengthBeats, endBeat - held.StartBeat),
            NoteNumber = noteNumber,
            Velocity = held.Velocity,
            ReleaseVelocity = held.ReleaseVelocity > 0.0 ? held.ReleaseVelocity : null,
            Expression = ThinExpression(held.Expression),
        });
    }

    /// <summary>Dünnt den Ausdruck einer Note aus; null, wenn er nur aus Ruhewerten besteht.</summary>
    internal static List<NoteExpressionPoint>? ThinExpression(List<NoteExpressionPoint> points)
    {
        if (points.Count == 0)
        {
            return null;
        }

        List<NoteExpressionPoint> thinned = [.. points.GroupBy(point => point.Kind)
            .SelectMany(group => ClipExpression.Thin([.. group], group.Key == NoteExpressionKind.Pitch ? PitchTolerance : ValueTolerance, point => point.Beat, point => point.Value))
            .OrderBy(point => point.Beat)];
        return thinned.TrueForAll(point => point.Value == NoteExpressionPoint.NeutralValue(point.Kind)) ? null : thinned;
    }

    // Reglerverläufe und System Exclusive ab Clip-Anfang.
    private void AddControlData(MidiClipDefinition clip, double clipStartBeat)
    {
        clip.Controllers = BuildControllers(_controllerPoints.Where(point => point.Beat < clipStartBeat + clip.LengthBeats)
            .Select(point => new ClipControllerPoint(point.Controller, Math.Max(0.0, point.Beat - clipStartBeat), point.Value)));
        List<ClipSystemExclusive> messages = [.. _systemExclusives.Where(message => message.Beat < clipStartBeat + clip.LengthBeats)
            .Select(message => new ClipSystemExclusive(Math.Max(0.0, message.Beat - clipStartBeat), message.Data))];
        clip.SystemExclusives = messages.Count > 0 ? messages : null;
        _controllerPoints.Clear();
        _systemExclusives.Clear();
    }

    /// <summary>Reglerverläufe eines Clips: je Regler ausgedünnt, ohne Regler, die nie bewegt wurden; null, wenn keiner übrig ist.</summary>
    internal static List<ClipControllerPoint>? BuildControllers(IEnumerable<ClipControllerPoint> points)
    {
        List<ClipControllerPoint> controllers = [.. points.GroupBy(point => point.Controller)
            .Where(group => group.Any(point => point.Value != 0.0))
            .SelectMany(group => ClipExpression.Thin([.. group], ValueTolerance, point => point.Beat, point => point.Value))
            .OrderBy(point => point.Beat)];
        return controllers.Count > 0 ? controllers : null;
    }

    private const double PitchTolerance = 0.01;
    private const double ValueTolerance = 1.0 / 512.0;

    /// <summary>Eine gerade gehaltene Note mit ihrem bisherigen Ausdruck.</summary>
    private sealed class HeldNote(double startBeat, double velocity, int channel)
    {
        public double StartBeat { get; } = startBeat;

        public double Velocity { get; } = velocity;

        public int Channel { get; } = channel;

        public double ReleaseVelocity { get; set; }

        public List<NoteExpressionPoint> Expression { get; } = [];
    }
}
