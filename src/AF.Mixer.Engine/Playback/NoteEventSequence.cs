using AF.Mixer.Dsp;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Alle Noten-Ereignisse einer Spur, nach Zeit sortiert, mit Lesezeiger für die Wiedergabe.
/// Wird beim Laden des Projekts aufgebaut; im Echtzeit-Thread wird nur noch gelesen.
/// </summary>
public sealed class NoteEventSequence
{
    private readonly TimedNoteEvent[] _events;
    private int _readCursor;
    private UInt128 _soundingNotes;

    /// <summary>Baut die Ereignisliste aus den Clips einer Spur.</summary>
    public NoteEventSequence(IEnumerable<MidiClipDefinition> clips)
    {
        List<TimedNoteEvent> collectedEvents = [];
        foreach (MidiClipDefinition clip in clips)
        {
            double clipEndBeat = clip.StartBeat + clip.LengthBeats;
            foreach (NoteDefinition note in clip.TrialNotes is { } trialNotes ? clip.Notes.Concat(trialNotes) : clip.Notes)
            {
                double noteStartBeat = clip.StartBeat + NoteTiming.PlayedStartBeat(clip, note);
                if (clip.StartBeat + note.StartBeat >= clipEndBeat || !NoteTiming.Sounds(clip, note, clip.StartBeat + note.StartBeat))
                {
                    continue;
                }

                double noteEndBeat = Math.Min(noteStartBeat + note.LengthBeats, clipEndBeat);
                float velocity = (float)Math.Clamp(note.Velocity, 0.0, 1.0);
                float pan = (float)Math.Clamp(double.IsFinite(note.Pan) ? note.Pan : 0.0, -1.0, 1.0);
                int repeatCount = NoteTiming.RepeatCount(note);
                double repeatLength = (noteEndBeat - noteStartBeat) / repeatCount;
                for (int repeatIndex = 0; repeatIndex < repeatCount; repeatIndex++)
                {
                    double repeatStart = noteStartBeat + (repeatIndex * repeatLength);
                    double repeatEnd = repeatIndex == repeatCount - 1 ? noteEndBeat : repeatStart + (repeatLength * 0.9);
                    if (note.Locks is { IsEmpty: false } locks)
                    {
                        AddLocks(collectedEvents, repeatStart, note.NoteNumber, locks);
                    }

                    collectedEvents.Add(new TimedNoteEvent(repeatStart, MidiEventType.NoteOn, note.NoteNumber, velocity, pan));
                    collectedEvents.Add(new TimedNoteEvent(repeatEnd, MidiEventType.NoteOff, note.NoteNumber, 0f, 0f));
                }
            }
        }

        // Gleichzeitige Ereignisse: zuerst Loslassen, dann Parameter-Locks, dann Anschlagen – so bleibt keine Note
        // hängen und die Locks gelten für den folgenden Anschlag.
        _events = [.. collectedEvents
            .OrderBy(timedEvent => timedEvent.Beat)
            .ThenBy(timedEvent => timedEvent.EventType switch
            {
                MidiEventType.NoteOff => 0,
                MidiEventType.ParameterLock => 1,
                _ => 2,
            })];
    }

    /// <summary>
    /// Parameter-Locks einer Note als (Art, Wert)-Paare; liefert die Anzahl (höchstens
    /// <see cref="ParameterLockKind.Count"/>). Ohne Allokation – auch im Audio-Thread nutzbar.
    /// </summary>
    internal static int LockValues(NoteParameterLocks locks, Span<(int Kind, float Value)> destination)
    {
        ArgumentNullException.ThrowIfNull(locks);
        int count = 0;
        if (locks.Pitch is double pitch && double.IsFinite(pitch))
        {
            destination[count++] = (ParameterLockKind.Pitch, (float)Math.Clamp(pitch, -24.0, 24.0));
        }

        if (locks.Filter is double filter && double.IsFinite(filter))
        {
            destination[count++] = (ParameterLockKind.Filter, (float)Math.Clamp(filter, -4.0, 4.0));
        }

        if (locks.Start is double start && double.IsFinite(start))
        {
            destination[count++] = (ParameterLockKind.Start, (float)Math.Clamp(start, 0.0, 0.95));
        }

        if (locks.Length is double length && double.IsFinite(length))
        {
            destination[count++] = (ParameterLockKind.Length, (float)Math.Clamp(length, 0.02, 1.0));
        }

        if (locks.Articulation != NoteArticulation.None)
        {
            destination[count++] = (ParameterLockKind.Articulation, (float)locks.Articulation);
        }

        return count;
    }

    private static void AddLocks(List<TimedNoteEvent> events, double beat, int noteNumber, NoteParameterLocks locks)
    {
        Span<(int Kind, float Value)> values = stackalloc (int, float)[ParameterLockKind.Count];
        int count = LockValues(locks, values);
        for (int index = 0; index < count; index++)
        {
            events.Add(new TimedNoteEvent(beat, MidiEventType.ParameterLock, noteNumber, values[index].Value, 0f, values[index].Kind));
        }
    }

    /// <summary>Beim Übernehmen klingen die Töne der vorigen Sequenz aus, statt abzubrechen.</summary>
    public bool LetsPreviousNotesRing { get; init; }

    /// <summary>Aus dieser Sequenz klingt noch mindestens ein Ton (Audio-Thread).</summary>
    internal bool HasSoundingNotes => _soundingNotes != UInt128.Zero;

    /// <summary>Anzahl der Ereignisse.</summary>
    public int EventCount => _events.Length;

    /// <summary>Setzt den Lesezeiger auf das erste Ereignis ab <paramref name="beatPosition"/>.</summary>
    public void SeekToBeat(double beatPosition)
    {
        int lowerBound = 0;
        int upperBound = _events.Length;
        while (lowerBound < upperBound)
        {
            int middleIndex = lowerBound + ((upperBound - lowerBound) / 2);
            if (_events[middleIndex].Beat < beatPosition)
            {
                lowerBound = middleIndex + 1;
            }
            else
            {
                upperBound = middleIndex;
            }
        }

        _readCursor = lowerBound;
        _soundingNotes = UInt128.Zero;
    }

    /// <summary>
    /// Reicht alle Ereignisse im Bereich [<paramref name="startSample"/>, <paramref name="startSample"/>+<paramref name="frameCount"/>)
    /// mit sample-genauer Position an das Instrument weiter (Schläge über die Tempokarte, auch bei Tempowechseln).
    /// </summary>
    public void QueueEventsForBlock(long startSample, int frameCount, TempoMap tempoMap, double sampleRate, InstrumentNode instrumentNode)
    {
        ArgumentNullException.ThrowIfNull(tempoMap);
        double blockEndBeat = tempoMap.SampleToBeat(startSample + frameCount, sampleRate);
        while (_readCursor < _events.Length && _events[_readCursor].Beat < blockEndBeat)
        {
            ref readonly TimedNoteEvent timedEvent = ref _events[_readCursor];
            long eventSample = tempoMap.BeatToSample(timedEvent.Beat, sampleRate);
            int sampleOffset = (int)Math.Clamp(eventSample - startSample, 0, frameCount - 1);
            instrumentNode.TryQueueEvent(new MidiEvent(sampleOffset, timedEvent.EventType, timedEvent.NoteNumber, timedEvent.Velocity, timedEvent.Channel, timedEvent.Pan));
            if (timedEvent.EventType == MidiEventType.NoteOn)
            {
                _soundingNotes |= noteBit(timedEvent.NoteNumber);
            }
            else if (timedEvent.EventType == MidiEventType.NoteOff)
            {
                _soundingNotes &= ~noteBit(timedEvent.NoteNumber);
            }

            _readCursor++;
        }
    }

    /// <summary>Reicht nur noch die Schlüsse klingender Töne weiter (abgelöste Sequenz).</summary>
    internal void QueueEndings(long startSample, int frameCount, TempoMap tempoMap, double sampleRate, InstrumentNode instrumentNode)
    {
        double blockEndBeat = tempoMap.SampleToBeat(startSample + frameCount, sampleRate);
        while (HasSoundingNotes && _readCursor < _events.Length && _events[_readCursor].Beat < blockEndBeat)
        {
            ref readonly TimedNoteEvent timedEvent = ref _events[_readCursor++];
            if (timedEvent.EventType == MidiEventType.NoteOff && (_soundingNotes & noteBit(timedEvent.NoteNumber)) != UInt128.Zero)
            {
                int sampleOffset = (int)Math.Clamp(tempoMap.BeatToSample(timedEvent.Beat, sampleRate) - startSample, 0, frameCount - 1);
                instrumentNode.TryQueueEvent(new MidiEvent(sampleOffset, MidiEventType.NoteOff, timedEvent.NoteNumber, 0f));
                _soundingNotes &= ~noteBit(timedEvent.NoteNumber);
            }
        }

        if (_readCursor >= _events.Length)
        {
            _soundingNotes = UInt128.Zero;
        }
    }

    /// <summary>Schlägt diese Sequenz einen Ton an, der aus der alten noch klingt, endet der alte vorher.</summary>
    internal void StopRepeatedNotes(NoteEventSequence ringing, long startSample, int frameCount, TempoMap tempoMap, double sampleRate, InstrumentNode instrumentNode)
    {
        double blockEndBeat = tempoMap.SampleToBeat(startSample + frameCount, sampleRate);
        for (int eventIndex = _readCursor; eventIndex < _events.Length && _events[eventIndex].Beat < blockEndBeat; eventIndex++)
        {
            ref readonly TimedNoteEvent timedEvent = ref _events[eventIndex];
            if (timedEvent.EventType == MidiEventType.NoteOn && (ringing._soundingNotes & noteBit(timedEvent.NoteNumber)) != UInt128.Zero)
            {
                instrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.NoteOff, timedEvent.NoteNumber, 0f));
                ringing._soundingNotes &= ~noteBit(timedEvent.NoteNumber);
            }
        }
    }

    private static UInt128 noteBit(int noteNumber) => UInt128.One << (noteNumber & 127);

    private readonly record struct TimedNoteEvent(double Beat, MidiEventType EventType, int NoteNumber, float Velocity, float Pan, int Channel = 0);
}
