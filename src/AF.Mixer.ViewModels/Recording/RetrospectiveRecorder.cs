using System.Diagnostics;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Nachträgliche Aufnahme: merkt sich alles, was ohne laufende Aufnahme gespielt wird (die letzten zehn Minuten), und
/// macht auf Wunsch einen Clip aus der letzten zusammenhängenden Phrase. Lief der Transport, liegen die Noten wie
/// gespielt im Song; stand er, beginnt der Clip am Takt der Abspielposition im Projekttempo. Thread-sicher.
/// </summary>
public sealed class RetrospectiveRecorder
{
    /// <summary>Älteste gemerkte Note in Sekunden.</summary>
    public const double MaximumAgeSeconds = 600.0;

    /// <summary>Pause, ab der eine neue Phrase beginnt (nur ohne laufenden Transport).</summary>
    public const double PhraseGapSeconds = 4.0;

    private const int MaximumNotes = 20_000;

    private readonly Lock _lock = new();
    private readonly Func<double> _clockSeconds;
    private readonly Dictionary<int, (double Seconds, double Beat, double Velocity, bool WasPlaying)> _held = [];
    private readonly List<CapturedNote> _notes = [];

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
    public void NoteOn(int noteNumber, double velocity, double beatPosition, bool isPlaying)
    {
        lock (_lock)
        {
            double now = _clockSeconds();
            if (_held.ContainsKey(noteNumber))
            {
                Complete(noteNumber, now, beatPosition);
            }

            _held[noteNumber] = (now, beatPosition, Math.Clamp(velocity, 0.01, 1.0), isPlaying);
        }
    }

    /// <summary>Taste losgelassen.</summary>
    public void NoteOff(int noteNumber, double beatPosition)
    {
        lock (_lock)
        {
            if (_held.ContainsKey(noteNumber))
            {
                Complete(noteNumber, _clockSeconds(), beatPosition);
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
                Complete(noteNumber, now, _held[noteNumber].Beat);
            }

            if (_notes.Count == 0)
            {
                return null;
            }

            List<CapturedNote> phrase = LastPhrase();
            _notes.RemoveRange(_notes.Count - phrase.Count, phrase.Count);
            List<NoteDefinition> notes;
            double clipStart;
            if (phrase[^1].WasPlaying)
            {
                double firstBeat = phrase.Min(note => note.StartBeat);
                clipStart = meter.BarStartBeat(meter.BarAtBeat(Math.Max(0.0, firstBeat)));
                notes = [.. phrase.Select(note => new NoteDefinition
                {
                    StartBeat = Math.Max(0.0, note.StartBeat) - clipStart,
                    LengthBeats = Math.Max(NoteRecorder.MinimumRecordedLengthBeats, note.EndBeat - note.StartBeat),
                    NoteNumber = note.NoteNumber,
                    Velocity = note.Velocity,
                })];
            }
            else
            {
                // Frei gespielt: Zeit in Schläge im Tempo der Abspielposition, erste Note am Clipanfang.
                double beatsPerSecond = tempo.TempoAt(Math.Max(0.0, playheadBeat)) / 60.0;
                double firstSeconds = phrase.Min(note => note.StartSeconds);
                clipStart = meter.BarStartBeat(meter.BarAtBeat(Math.Max(0.0, playheadBeat)));
                notes = [.. phrase.Select(note => new NoteDefinition
                {
                    StartBeat = (note.StartSeconds - firstSeconds) * beatsPerSecond,
                    LengthBeats = Math.Max(NoteRecorder.MinimumRecordedLengthBeats, (note.EndSeconds - note.StartSeconds) * beatsPerSecond),
                    NoteNumber = note.NoteNumber,
                    Velocity = note.Velocity,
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

    private void Complete(int noteNumber, double endSeconds, double endBeat)
    {
        (double startSeconds, double startBeat, double velocity, bool wasPlaying) = _held[noteNumber];
        _held.Remove(noteNumber);
        _notes.Add(new CapturedNote(startSeconds, Math.Max(startSeconds, endSeconds), startBeat, wasPlaying ? Math.Max(startBeat, endBeat) : startBeat, noteNumber, velocity, wasPlaying));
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

    private sealed record CapturedNote(double StartSeconds, double EndSeconds, double StartBeat, double EndBeat, int NoteNumber, double Velocity, bool WasPlaying);
}
