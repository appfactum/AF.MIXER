using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments;

/// <summary>Reihenfolge des Arpeggiators.</summary>
public enum ArpeggiatorMode
{
    /// <summary>Aufwärts.</summary>
    Up,

    /// <summary>Abwärts.</summary>
    Down,

    /// <summary>Auf und ab (ohne doppelte Endtöne).</summary>
    UpDown,

    /// <summary>Zufällig.</summary>
    Random,

    /// <summary>In der gespielten Reihenfolge.</summary>
    AsPlayed,
}

/// <summary>Einstellungen des Arpeggiators (unveränderlich; zum Ändern ein neues Objekt setzen).</summary>
/// <param name="IsEnabled">Ein.</param>
/// <param name="Mode">Reihenfolge.</param>
/// <param name="RateIndex">Notenwert (Index in <see cref="NoteDivisions"/>).</param>
/// <param name="Octaves">Oktavumfang 1 bis 4.</param>
/// <param name="Gate">Tonlänge relativ zum Schritt 0,05 bis 1.</param>
public sealed record ArpeggiatorSettings(bool IsEnabled, ArpeggiatorMode Mode, int RateIndex, int Octaves, double Gate)
{
    /// <summary>Aus, Sechzehntel aufwärts, eine Oktave, 70 % Länge.</summary>
    public static ArpeggiatorSettings Default { get; } = new(false, ArpeggiatorMode.Up, 2, 1, 0.7);
}

/// <summary>
/// Arpeggiator: verwandelt gehaltene Akkorde in rhythmische Tonfolgen. Während der Wiedergabe sitzen die Schritte
/// exakt im Raster der Zeitleiste, beim freien Spielen beginnt das Muster mit dem ersten Anschlag.
/// Arbeitet sample-genau auf den Ereignissen eines Blocks; ohne Allokationen.
/// </summary>
public sealed class Arpeggiator
{
    private const int MaximumHeldNotes = 32;
    private const int MaximumPatternLength = MaximumHeldNotes * 4 * 2;

    private readonly int[] _heldNotes = new int[MaximumHeldNotes];
    private readonly float[] _heldVelocities = new float[MaximumHeldNotes];
    private readonly int[] _pattern = new int[MaximumPatternLength];
    private readonly float[] _patternVelocities = new float[MaximumPatternLength];
    private readonly AnalogDrift _randomSource = new(0xA4B);
    private int _heldCount;
    private int _patternLength;
    private int _patternPosition;
    private int _soundingNote = -1;
    private int _lastPatternIndex = -1;
    private double _samplesUntilNoteOff;
    private long _freeRunningSample;
    private bool _isPatternDirty = true;

    /// <summary>Anzahl gehaltener Tasten.</summary>
    public int HeldNoteCount => _heldCount;

    /// <summary>Gerade klingender Ton oder −1 (für die Anzeige; beliebiger Thread).</summary>
    public int SoundingNote => Volatile.Read(ref _soundingNote);

    /// <summary>Stelle im Muster, die zuletzt gespielt wurde, oder −1 (für die Anzeige; beliebiger Thread).</summary>
    public int LastPatternIndex => Volatile.Read(ref _lastPatternIndex);

    /// <summary>Kopiert das laufende Muster (Notennummern in Spielreihenfolge) für die Anzeige; gibt seine Länge zurück.</summary>
    public int CopyPattern(Span<int> destination)
    {
        int length = Math.Min(Math.Min(Volatile.Read(ref _patternLength), destination.Length), _pattern.Length);
        for (int index = 0; index < length; index++)
        {
            destination[index] = _pattern[index];
        }

        return length;
    }

    /// <summary>
    /// Verarbeitet die Ereignisse eines Blocks. Noten gehen in den Arpeggiator, alles andere wird durchgereicht.
    /// </summary>
    /// <returns>Anzahl der Ausgabe-Ereignisse.</returns>
    public int Process(ReadOnlySpan<MidiEvent> inputEvents, int frameCount, ArpeggiatorSettings settings, double samplesPerBeat, long timelineSample, bool isPlaying, Span<MidiEvent> outputEvents)
    {
        int outputCount = 0;
        double stepSamples = Math.Max(16.0, NoteDivisions.BeatsAt(settings.RateIndex) * samplesPerBeat);
        long blockStartSample = isPlaying ? timelineSample : _freeRunningSample;
        int inputIndex = 0;

        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            bool isFirstStepPending = false;

            // Eingehende Ereignisse an dieser Stelle.
            while (inputIndex < inputEvents.Length && inputEvents[inputIndex].SampleOffset <= frameIndex)
            {
                MidiEvent inputEvent = inputEvents[inputIndex++];
                switch (inputEvent.EventType)
                {
                    case MidiEventType.NoteOn when inputEvent.Velocity > 0f:
                        bool wasEmpty = _heldCount == 0;
                        AddHeldNote(inputEvent.NoteNumber, inputEvent.Velocity);
                        if (wasEmpty)
                        {
                            // Erster Anschlag: sofort spielen, damit es sich direkt anfühlt.
                            _patternPosition = 0;
                            if (!isPlaying)
                            {
                                _freeRunningSample = 0;
                                blockStartSample = -frameIndex;
                            }

                            // Erst spielen, wenn alle Noten dieses Zeitpunkts da sind (ein Akkord kommt als mehrere Ereignisse).
                            isFirstStepPending = true;
                        }

                        break;
                    case MidiEventType.NoteOn:
                    case MidiEventType.NoteOff:
                        RemoveHeldNote(inputEvent.NoteNumber);
                        if (_heldCount == 0)
                        {
                            outputCount = StopSoundingNote(frameIndex, outputEvents, outputCount);
                        }

                        break;
                    case MidiEventType.AllNotesOff:
                        _heldCount = 0;
                        _isPatternDirty = true;
                        outputCount = StopSoundingNote(frameIndex, outputEvents, outputCount);
                        outputCount = Append(outputEvents, outputCount, inputEvent with { SampleOffset = frameIndex });
                        break;
                    default:
                        outputCount = Append(outputEvents, outputCount, inputEvent with { SampleOffset = frameIndex });
                        break;
                }
            }

            if (isFirstStepPending && _heldCount > 0)
            {
                outputCount = Step(frameIndex, stepSamples, settings, outputEvents, outputCount);
                continue;
            }

            if (_soundingNote >= 0)
            {
                _samplesUntilNoteOff--;
                if (_samplesUntilNoteOff <= 0)
                {
                    outputCount = StopSoundingNote(frameIndex, outputEvents, outputCount);
                }
            }

            long absoluteSample = blockStartSample + frameIndex;
            bool isStepBoundary = absoluteSample > 0 && Math.Floor(absoluteSample / stepSamples) != Math.Floor((absoluteSample - 1) / stepSamples);
            if (isStepBoundary && _heldCount > 0)
            {
                outputCount = Step(frameIndex, stepSamples, settings, outputEvents, outputCount);
            }
        }

        while (inputIndex < inputEvents.Length)
        {
            MidiEvent remainingEvent = inputEvents[inputIndex++];
            if (remainingEvent.EventType is not (MidiEventType.NoteOn or MidiEventType.NoteOff))
            {
                outputCount = Append(outputEvents, outputCount, remainingEvent with { SampleOffset = frameCount - 1 });
            }
        }

        _freeRunningSample = blockStartSample + frameCount;
        return outputCount;
    }

    /// <summary>Beendet den klingenden Ton (beim Ausschalten des Arpeggiators).</summary>
    public int Flush(Span<MidiEvent> outputEvents)
    {
        _heldCount = 0;
        _isPatternDirty = true;
        return StopSoundingNote(0, outputEvents, 0);
    }

    private static int Append(Span<MidiEvent> outputEvents, int outputCount, in MidiEvent midiEvent)
    {
        if (outputCount < outputEvents.Length)
        {
            outputEvents[outputCount++] = midiEvent;
        }

        return outputCount;
    }

    private int Step(int frameIndex, double stepSamples, ArpeggiatorSettings settings, Span<MidiEvent> outputEvents, int outputCount)
    {
        outputCount = StopSoundingNote(frameIndex, outputEvents, outputCount);
        if (_isPatternDirty)
        {
            BuildPattern(settings);
        }

        if (_patternLength == 0)
        {
            return outputCount;
        }

        int patternIndex = settings.Mode == ArpeggiatorMode.Random
            ? (int)((_randomSource.NextRandomBipolar() + 1.0) * 0.5 * _patternLength) % _patternLength
            : _patternPosition % _patternLength;
        _patternPosition = (_patternPosition + 1) % _patternLength;

        _soundingNote = _pattern[patternIndex];
        _lastPatternIndex = patternIndex;
        _samplesUntilNoteOff = Math.Max(8.0, stepSamples * Math.Clamp(settings.Gate, 0.05, 1.0) - 1.0);
        return Append(outputEvents, outputCount, new MidiEvent(frameIndex, MidiEventType.NoteOn, _soundingNote, _patternVelocities[patternIndex]));
    }

    private int StopSoundingNote(int frameIndex, Span<MidiEvent> outputEvents, int outputCount)
    {
        if (_soundingNote < 0)
        {
            return outputCount;
        }

        int noteToStop = _soundingNote;
        _soundingNote = -1;
        return Append(outputEvents, outputCount, new MidiEvent(frameIndex, MidiEventType.NoteOff, noteToStop, 0f));
    }

    private void AddHeldNote(int noteNumber, float velocity)
    {
        for (int heldIndex = 0; heldIndex < _heldCount; heldIndex++)
        {
            if (_heldNotes[heldIndex] == noteNumber)
            {
                _heldVelocities[heldIndex] = velocity;
                return;
            }
        }

        if (_heldCount < MaximumHeldNotes)
        {
            _heldNotes[_heldCount] = noteNumber;
            _heldVelocities[_heldCount] = velocity;
            _heldCount++;
            _isPatternDirty = true;
        }
    }

    private void RemoveHeldNote(int noteNumber)
    {
        for (int heldIndex = 0; heldIndex < _heldCount; heldIndex++)
        {
            if (_heldNotes[heldIndex] != noteNumber)
            {
                continue;
            }

            for (int shiftIndex = heldIndex; shiftIndex < _heldCount - 1; shiftIndex++)
            {
                _heldNotes[shiftIndex] = _heldNotes[shiftIndex + 1];
                _heldVelocities[shiftIndex] = _heldVelocities[shiftIndex + 1];
            }

            _heldCount--;
            _isPatternDirty = true;
            return;
        }
    }

    private void BuildPattern(ArpeggiatorSettings settings)
    {
        _isPatternDirty = false;
        Span<int> orderedNotes = stackalloc int[MaximumHeldNotes];
        Span<float> orderedVelocities = stackalloc float[MaximumHeldNotes];
        for (int heldIndex = 0; heldIndex < _heldCount; heldIndex++)
        {
            orderedNotes[heldIndex] = _heldNotes[heldIndex];
            orderedVelocities[heldIndex] = _heldVelocities[heldIndex];
        }

        if (settings.Mode != ArpeggiatorMode.AsPlayed)
        {
            // Einfache Einfügesortierung (wenige Töne, ohne Allokation).
            for (int sortIndex = 1; sortIndex < _heldCount; sortIndex++)
            {
                int note = orderedNotes[sortIndex];
                float velocity = orderedVelocities[sortIndex];
                int insertIndex = sortIndex - 1;
                while (insertIndex >= 0 && orderedNotes[insertIndex] > note)
                {
                    orderedNotes[insertIndex + 1] = orderedNotes[insertIndex];
                    orderedVelocities[insertIndex + 1] = orderedVelocities[insertIndex];
                    insertIndex--;
                }

                orderedNotes[insertIndex + 1] = note;
                orderedVelocities[insertIndex + 1] = velocity;
            }
        }

        int octaveCount = Math.Clamp(settings.Octaves, 1, 4);
        int ascendingLength = 0;
        for (int octaveIndex = 0; octaveIndex < octaveCount; octaveIndex++)
        {
            for (int heldIndex = 0; heldIndex < _heldCount; heldIndex++)
            {
                _pattern[ascendingLength] = Math.Min(127, orderedNotes[heldIndex] + (12 * octaveIndex));
                _patternVelocities[ascendingLength] = orderedVelocities[heldIndex];
                ascendingLength++;
            }
        }

        _patternLength = ascendingLength;
        if (settings.Mode == ArpeggiatorMode.Down)
        {
            _pattern.AsSpan(0, ascendingLength).Reverse();
            _patternVelocities.AsSpan(0, ascendingLength).Reverse();
        }
        else if (settings.Mode == ArpeggiatorMode.UpDown && ascendingLength > 2)
        {
            for (int downIndex = ascendingLength - 2; downIndex >= 1; downIndex--)
            {
                _pattern[_patternLength] = _pattern[downIndex];
                _patternVelocities[_patternLength] = _patternVelocities[downIndex];
                _patternLength++;
            }
        }

        if (_patternLength > 0)
        {
            _patternPosition %= _patternLength;
        }
    }
}
