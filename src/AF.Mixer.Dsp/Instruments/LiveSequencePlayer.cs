namespace AF.Mixer.Dsp.Instruments;

/// <summary>Ein Schlag einer Live-Sequenz.</summary>
/// <param name="StartBeat">Beginn in Schlägen ab dem Anfang der Sequenz.</param>
/// <param name="LengthBeats">Dauer.</param>
/// <param name="ToneIndex">Tonstufe über der tiefsten gehaltenen Taste.</param>
/// <param name="OctaveShift">Oktaven dazu.</param>
/// <param name="Velocity">Anschlagstärke 0 … 1.</param>
/// <param name="FixedNote">Feste MIDI-Note (Schlagzeug) oder −1.</param>
public readonly record struct LiveSequenceStep(double StartBeat, double LengthBeats, int ToneIndex, int OctaveShift, float Velocity, int FixedNote = -1);

/// <summary>Unveränderliche Sequenz, die mit gehaltenen Tasten gespielt wird.</summary>
public sealed class LiveSequence
{
    private readonly LiveSequenceStep[] _steps;

    /// <summary>Erzeugt die Sequenz.</summary>
    /// <param name="steps">Schläge (werden nach Beginn sortiert).</param>
    /// <param name="lengthBeats">Länge der Schleife in Schlägen.</param>
    /// <param name="scaleMask">Töne der Tonart: Bit 0 = C … Bit 11 = H.</param>
    /// <param name="usesScaleTones">Tonstufen zählen in der Tonleiter statt in den gehaltenen Tasten.</param>
    public LiveSequence(IEnumerable<LiveSequenceStep> steps, double lengthBeats, int scaleMask, bool usesScaleTones)
    {
        _steps = [.. steps.Where(step => step.StartBeat >= 0.0 && step.StartBeat < lengthBeats).OrderBy(step => step.StartBeat)];
        LengthBeats = Math.Max(0.25, lengthBeats);
        ScaleMask = (scaleMask & 0xFFF) == 0 ? 0xFFF : scaleMask & 0xFFF;
        UsesScaleTones = usesScaleTones;
    }

    /// <summary>Schläge nach Beginn sortiert.</summary>
    public ReadOnlySpan<LiveSequenceStep> Steps => _steps;

    /// <summary>Länge der Schleife in Schlägen.</summary>
    public double LengthBeats { get; }

    /// <summary>Töne der Tonart als Bits.</summary>
    public int ScaleMask { get; }

    /// <summary>Tonstufen zählen in der Tonleiter.</summary>
    public bool UsesScaleTones { get; }
}

/// <summary>
/// Spielt eine <see cref="LiveSequence"/>, solange Tasten gehalten werden: Die Tasten bestimmen die Töne, die Sequenz
/// Rhythmus, Stärke und Länge. Eine einzelne Taste wird zum Dreiklang der Tonart. Läuft im Audio-Thread, ohne Speicher
/// anzufordern.
/// </summary>
public sealed class LiveSequencePlayer
{
    private const int MaximumHeldKeys = 16;
    private const int MaximumSoundingNotes = 48;

    private readonly int[] _heldKeys = new int[MaximumHeldKeys];
    private readonly (int NoteNumber, double RemainingBeats)[] _soundingNotes = new (int, double)[MaximumSoundingNotes];
    private int _heldKeyCount;
    private int _soundingNoteCount;
    private double _freePositionBeats;
    private bool _wasPlaying;

    /// <summary>Es werden Tasten gehalten oder es klingt noch etwas.</summary>
    public bool IsActive => _heldKeyCount > 0 || _soundingNoteCount > 0;

    /// <summary>Taste gedrückt.</summary>
    public void Press(int noteNumber)
    {
        int position = 0;
        while (position < _heldKeyCount && _heldKeys[position] < noteNumber)
        {
            position++;
        }

        if (_heldKeyCount >= MaximumHeldKeys || (position < _heldKeyCount && _heldKeys[position] == noteNumber))
        {
            return;
        }

        if (_heldKeyCount == 0)
        {
            // Erste Taste bei stehendem Transport: von vorn beginnen.
            _freePositionBeats = 0.0;
        }

        Array.Copy(_heldKeys, position, _heldKeys, position + 1, _heldKeyCount - position);
        _heldKeys[position] = noteNumber;
        _heldKeyCount++;
    }

    /// <summary>Taste losgelassen.</summary>
    public void Release(int noteNumber)
    {
        int position = Array.IndexOf(_heldKeys, noteNumber, 0, _heldKeyCount);
        if (position >= 0)
        {
            Array.Copy(_heldKeys, position + 1, _heldKeys, position, _heldKeyCount - position - 1);
            _heldKeyCount--;
        }
    }

    /// <summary>Beendet alle klingenden Töne und vergisst die Tasten.</summary>
    /// <returns>Anzahl der geschriebenen Ereignisse.</returns>
    public int Flush(Span<MidiEvent> output)
    {
        int count = 0;
        for (int noteIndex = 0; noteIndex < _soundingNoteCount && count < output.Length; noteIndex++)
        {
            output[count++] = new MidiEvent(0, MidiEventType.NoteOff, _soundingNotes[noteIndex].NoteNumber, 0f);
        }

        _soundingNoteCount = 0;
        _heldKeyCount = 0;
        return count;
    }

    /// <summary>Rechnet einen Block.</summary>
    /// <param name="sequence">Sequenz.</param>
    /// <param name="frameCount">Länge des Blocks in Samples.</param>
    /// <param name="samplesPerBeat">Samples je Schlag.</param>
    /// <param name="startBeat">Songposition am Blockanfang.</param>
    /// <param name="isPlaying">Transport läuft (dann im Takt des Songs).</param>
    /// <param name="output">Ziel der Ereignisse, nach Position sortiert.</param>
    /// <returns>Anzahl der Ereignisse.</returns>
    public int Process(LiveSequence sequence, int frameCount, double samplesPerBeat, double startBeat, bool isPlaying, Span<MidiEvent> output)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        if (samplesPerBeat <= 0.0 || frameCount <= 0)
        {
            return 0;
        }

        if (_wasPlaying && !isPlaying)
        {
            _freePositionBeats = startBeat;
        }

        _wasPlaying = isPlaying;
        double blockBeats = frameCount / samplesPerBeat;
        double blockStart = isPlaying ? startBeat : _freePositionBeats;
        _freePositionBeats += blockBeats;
        int count = 0;

        // Zuerst Töne beenden, deren Zeit in diesem Block abläuft (oder deren Tasten alle losgelassen sind).
        for (int noteIndex = _soundingNoteCount - 1; noteIndex >= 0; noteIndex--)
        {
            double remainingBeats = _heldKeyCount == 0 ? 0.0 : _soundingNotes[noteIndex].RemainingBeats;
            if (remainingBeats < blockBeats)
            {
                if (count < output.Length)
                {
                    output[count++] = new MidiEvent(offsetOf(remainingBeats, samplesPerBeat, frameCount), MidiEventType.NoteOff, _soundingNotes[noteIndex].NoteNumber, 0f);
                }

                _soundingNotes[noteIndex] = _soundingNotes[--_soundingNoteCount];
            }
            else
            {
                _soundingNotes[noteIndex].RemainingBeats = remainingBeats - blockBeats;
            }
        }

        if (_heldKeyCount > 0 && sequence.Steps.Length > 0)
        {
            count = startSteps(sequence, frameCount, samplesPerBeat, blockStart, blockBeats, output, count);
        }

        sort(output[..count]);
        return count;
    }

    private int startSteps(LiveSequence sequence, int frameCount, double samplesPerBeat, double blockStart, double blockBeats, Span<MidiEvent> output, int count)
    {
        double loopBeats = sequence.LengthBeats;
        double loopStart = Math.Floor(blockStart / loopBeats) * loopBeats;
        double blockEnd = blockStart + blockBeats;
        ReadOnlySpan<LiveSequenceStep> steps = sequence.Steps;
        for (; loopStart < blockEnd; loopStart += loopBeats)
        {
            for (int stepIndex = firstStepAt(steps, blockStart - loopStart); stepIndex < steps.Length; stepIndex++)
            {
                ref readonly LiveSequenceStep step = ref steps[stepIndex];
                double beatInBlock = loopStart + step.StartBeat - blockStart;
                if (beatInBlock >= blockBeats)
                {
                    break;
                }

                int noteNumber = step.FixedNote >= 0 ? step.FixedNote : noteFor(sequence, step.ToneIndex) + (step.OctaveShift * 12);
                if ((uint)noteNumber > 127u || count + 2 > output.Length)
                {
                    continue;
                }

                int offset = offsetOf(beatInBlock, samplesPerBeat, frameCount);
                count = stopSameNote(noteNumber, offset, output, count);
                output[count++] = new MidiEvent(offset, MidiEventType.NoteOn, noteNumber, step.Velocity);
                double remainingBeats = beatInBlock + step.LengthBeats - blockBeats;
                if (remainingBeats <= 0.0 || _soundingNoteCount >= MaximumSoundingNotes)
                {
                    if (count < output.Length)
                    {
                        output[count++] = new MidiEvent(Math.Max(offset, offsetOf(beatInBlock + step.LengthBeats, samplesPerBeat, frameCount)), MidiEventType.NoteOff, noteNumber, 0f);
                    }
                }
                else
                {
                    _soundingNotes[_soundingNoteCount++] = (noteNumber, remainingBeats);
                }
            }
        }

        return count;
    }

    private int stopSameNote(int noteNumber, int offset, Span<MidiEvent> output, int count)
    {
        for (int noteIndex = 0; noteIndex < _soundingNoteCount; noteIndex++)
        {
            if (_soundingNotes[noteIndex].NoteNumber == noteNumber)
            {
                output[count++] = new MidiEvent(offset, MidiEventType.NoteOff, noteNumber, 0f);
                _soundingNotes[noteIndex] = _soundingNotes[--_soundingNoteCount];
                break;
            }
        }

        return count;
    }

    private int noteFor(LiveSequence sequence, int toneIndex)
    {
        int lowestKey = _heldKeys[0];
        if (sequence.UsesScaleTones)
        {
            int noteNumber = lowestKey;
            for (int remaining = toneIndex; remaining > 0 && noteNumber < 127;)
            {
                noteNumber++;
                if (isInScale(sequence.ScaleMask, noteNumber))
                {
                    remaining--;
                }
            }

            return noteNumber;
        }

        if (_heldKeyCount > 1)
        {
            int octave = toneIndex / _heldKeyCount;
            return _heldKeys[toneIndex - (octave * _heldKeyCount)] + (octave * 12);
        }

        // Eine Taste allein: Dreiklang der Tonart auf diesem Ton.
        int third = isInScale(sequence.ScaleMask, lowestKey + 4) || !isInScale(sequence.ScaleMask, lowestKey + 3) ? 4 : 3;
        int fifth = !isInScale(sequence.ScaleMask, lowestKey + 7) && isInScale(sequence.ScaleMask, lowestKey + 6) ? 6 : 7;
        int triadOctave = toneIndex / 3;
        return lowestKey + (triadOctave * 12) + ((toneIndex % 3) switch { 0 => 0, 1 => third, _ => fifth });
    }

    private static bool isInScale(int scaleMask, int noteNumber) => (scaleMask & (1 << (noteNumber % 12))) != 0;

    private static int firstStepAt(ReadOnlySpan<LiveSequenceStep> steps, double beat)
    {
        int low = 0;
        int high = steps.Length;
        while (low < high)
        {
            int middle = (low + high) >> 1;
            if (steps[middle].StartBeat < beat)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private static int offsetOf(double beats, double samplesPerBeat, int frameCount) => (int)Math.Clamp(Math.Round(beats * samplesPerBeat), 0.0, frameCount - 1);

    // Einfügesortierung (wenige Ereignisse); sie ist stabil: Loslassen vor Anschlagen an derselben Stelle bleibt so.
    private static void sort(Span<MidiEvent> events)
    {
        for (int index = 1; index < events.Length; index++)
        {
            MidiEvent current = events[index];
            int position = index - 1;
            while (position >= 0 && events[position].SampleOffset > current.SampleOffset)
            {
                events[position + 1] = events[position];
                position--;
            }

            events[position + 1] = current;
        }
    }
}
