using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Sammelt live gespielte Noten während der Aufnahme und macht daraus einen Clip.
/// Thread-sicher: Noten kommen aus dem MIDI-Thread, Start und Ende aus dem UI-Thread.
/// </summary>
public sealed class NoteRecorder
{
    /// <summary>Kürzeste aufgenommene Note in Schlägen (1/64), damit sehr kurze Anschläge sichtbar bleiben.</summary>
    public const double MinimumRecordedLengthBeats = 1.0 / 16.0;

    private readonly Lock _recordingLock = new();
    private readonly List<NoteDefinition> _completedNotes = [];
    private readonly Dictionary<int, (double StartBeat, double Velocity)> _heldNotes = [];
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
            _recordingStartBeat = Math.Max(0.0, startBeat);
            _recordingEndBeat = endBeat is double end && end > _recordingStartBeat ? end : double.PositiveInfinity;
            _ignoresEarlyNotes = ignoresEarlyNotes;
            _isRecording = true;
        }
    }

    /// <summary>Merkt den Beginn einer Note. Anschläge vor dem Aufnahmestart zählen ab dem Start.</summary>
    public void NoteOn(int noteNumber, double velocity, double beatPosition)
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

            _heldNotes[noteNumber] = (Math.Max(_recordingStartBeat, beatPosition), Math.Clamp(velocity, 0.01, 1.0));
        }
    }

    /// <summary>Schließt eine gehaltene Note ab.</summary>
    public void NoteOff(int noteNumber, double beatPosition)
    {
        lock (_recordingLock)
        {
            if (!_isRecording || !_heldNotes.ContainsKey(noteNumber))
            {
                return;
            }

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

    /// <summary>Haltepedal gedrückt oder losgelassen.</summary>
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
        (double startBeat, double velocity) = _heldNotes[noteNumber];
        _heldNotes.Remove(noteNumber);
        _notesHeldByPedal.Remove(noteNumber);
        _completedNotes.Add(new NoteDefinition
        {
            StartBeat = startBeat,
            LengthBeats = Math.Max(MinimumRecordedLengthBeats, endBeat - startBeat),
            NoteNumber = noteNumber,
            Velocity = velocity,
        });
    }
}
