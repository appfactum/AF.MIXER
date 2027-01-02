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
    private readonly bool _hasControllers;
    private UInt128 _soundingNotes;
    private bool _mustChaseControllers;

    /// <summary>Baut die Ereignisliste aus den Clips einer Spur.</summary>
    public NoteEventSequence(IEnumerable<MidiClipDefinition> clips)
    {
        List<TimedNoteEvent> collectedEvents = [];
        Dictionary<int, HashSet<NoteExpressionKind>> expressedKeys = [];
        List<(double Beat, NoteDefinition Note)> playedNotes = [];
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
                    collectedEvents.Add(new TimedNoteEvent(repeatEnd, MidiEventType.NoteOff, note.NoteNumber, (float)Math.Clamp(note.ReleaseVelocity ?? 0.0, 0.0, 1.0), 0f));
                }

                playedNotes.Add((noteStartBeat, note));
                if (note.Expression is { Count: > 0 } expression)
                {
                    AddExpression(collectedEvents, expression, note.NoteNumber, noteStartBeat, noteEndBeat);
                    if (!expressedKeys.TryGetValue(note.NoteNumber, out HashSet<NoteExpressionKind>? kinds))
                    {
                        expressedKeys[note.NoteNumber] = kinds = [];
                    }

                    kinds.UnionWith(expression.Select(point => point.Kind));
                }
            }

            _hasControllers |= AddControllers(collectedEvents, clip);
        }

        // Regler einzelner Noten gelten für die Taste weiter: Jede Note auf so einer Taste beginnt deshalb mit klaren Werten.
        foreach ((double beat, NoteDefinition note) in playedNotes)
        {
            if (!expressedKeys.TryGetValue(note.NoteNumber, out HashSet<NoteExpressionKind>? kinds))
            {
                continue;
            }

            foreach (NoteExpressionKind kind in kinds)
            {
                if (note.Expression?.Exists(point => point.Kind == kind && point.Beat <= 1e-9) != true)
                {
                    collectedEvents.Add(new TimedNoteEvent(beat, EventTypeOf(kind), note.NoteNumber, (float)NoteExpressionPoint.NeutralValue(kind), 0f));
                }
            }
        }

        // Gleichzeitige Ereignisse: zuerst Loslassen, dann Regler und Parameter-Locks, dann Anschlagen – so bleibt keine
        // Note hängen und die Werte gelten für den folgenden Anschlag.
        _events = [.. collectedEvents
            .OrderBy(timedEvent => timedEvent.Beat)
            .ThenBy(timedEvent => timedEvent.EventType switch
            {
                _ when timedEvent.IsRest => 0,
                MidiEventType.NoteOff => 0,
                MidiEventType.NoteOn => 2,
                _ => 1,
            })];
        _mustChaseControllers = _hasControllers;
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

    /// <summary>Ereignis, mit dem ein Regler einer einzelnen Note an das Instrument geht.</summary>
    internal static MidiEventType EventTypeOf(NoteExpressionKind kind) => kind switch
    {
        NoteExpressionKind.Pitch => MidiEventType.NotePitch,
        NoteExpressionKind.Pressure => MidiEventType.PolyPressure,
        NoteExpressionKind.Timbre => MidiEventType.NoteTimbre,
        NoteExpressionKind.Volume => MidiEventType.NoteVolume,
        _ => MidiEventType.NotePan,
    };

    /// <summary>Ereignis, mit dem ein Regler des Clips an das Instrument geht.</summary>
    internal static MidiEventType EventTypeOf(int controller) => controller switch
    {
        ClipControllerPoint.PitchBend => MidiEventType.PitchBend,
        ClipControllerPoint.ChannelPressure => MidiEventType.ChannelPressure,
        1 => MidiEventType.ModulationWheel,
        2 => MidiEventType.Breath,
        11 => MidiEventType.Expression,
        64 => MidiEventType.SustainPedal,
        66 => MidiEventType.SostenutoPedal,
        67 => MidiEventType.SoftPedal,
        74 => MidiEventType.Slide,
        _ => MidiEventType.ControlChange,
    };

    private static void AddExpression(List<TimedNoteEvent> events, List<NoteExpressionPoint> expression, int noteNumber, double startBeat, double endBeat)
    {
        foreach (NoteExpressionPoint point in expression)
        {
            double beat = startBeat + Math.Max(0.0, point.Beat);
            if (beat <= endBeat && double.IsFinite(point.Value))
            {
                MidiEventType eventType = EventTypeOf(point.Kind);
                events.Add(new TimedNoteEvent(beat, eventType, noteNumber, Math.Clamp((float)point.Value, MidiEvent.MinimumValue(eventType), MidiEvent.MaximumValue(eventType)), 0f));
            }
        }
    }

    // Reglerverläufe und System Exclusive; true, wenn der Clip Regler bewegt.
    private static bool AddControllers(List<TimedNoteEvent> events, MidiClipDefinition clip)
    {
        foreach (ClipSystemExclusive message in clip.SystemExclusives ?? [])
        {
            if (message.Beat >= 0.0 && message.Beat < clip.LengthBeats)
            {
                events.Add(new TimedNoteEvent(clip.StartBeat + message.Beat, MidiEventType.ControlChange, 0, 0f, 0f) { SystemExclusive = message.Data });
            }
        }

        if (clip.Controllers is not { Count: > 0 } controllers)
        {
            return false;
        }

        foreach (ClipControllerPoint point in controllers)
        {
            if (point.Beat >= 0.0 && point.Beat < clip.LengthBeats && double.IsFinite(point.Value) && (uint)point.Controller < ClipControllerPoint.ControllerCount)
            {
                MidiEventType eventType = EventTypeOf(point.Controller);
                events.Add(new TimedNoteEvent(clip.StartBeat + point.Beat, eventType, point.Controller, Math.Clamp((float)point.Value, MidiEvent.MinimumValue(eventType), 1f), 0f));
            }
        }

        foreach (int controller in controllers.Select(point => point.Controller).Distinct().Where(ClipControllerPoint.ReturnsToRest))
        {
            events.Add(new TimedNoteEvent(clip.StartBeat + clip.LengthBeats, EventTypeOf(controller), controller, 0f, 0f) { IsRest = true });
        }

        return true;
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
        _mustChaseControllers = _hasControllers;
    }

    // Nach einem Sprung: jeder Regler bekommt den Wert, den er an dieser Stelle hätte.
    private void ChaseControllers(InstrumentNode instrumentNode)
    {
        _mustChaseControllers = false;
        UInt128 finished = UInt128.Zero;
        int finishedWheels = 0;
        for (int eventIndex = _readCursor - 1; eventIndex >= 0; eventIndex--)
        {
            ref readonly TimedNoteEvent timedEvent = ref _events[eventIndex];
            if (timedEvent.SystemExclusive is not null || !IsController(timedEvent.EventType))
            {
                continue;
            }

            bool isWheel = timedEvent.NoteNumber >= 128;
            UInt128 controllerBit = noteBit(timedEvent.NoteNumber);
            int wheelBit = isWheel ? 1 << (timedEvent.NoteNumber - 128) : 0;
            if (isWheel ? (finishedWheels & wheelBit) != 0 : (finished & controllerBit) != UInt128.Zero)
            {
                continue;
            }

            finishedWheels |= wheelBit;
            finished |= isWheel ? UInt128.Zero : controllerBit;
            instrumentNode.TryQueueEvent(new MidiEvent(0, timedEvent.EventType, timedEvent.NoteNumber, timedEvent.Velocity));
        }
    }

    /// <summary>
    /// Bringt Räder und Druck in die Ruhelage, wenn die Clips sie bewegen (Stopp, Sprung): sonst bliebe das Instrument
    /// verstimmt (Audio-Thread).
    /// </summary>
    internal void QueueRestPositions(InstrumentNode instrumentNode)
    {
        if (!_hasControllers)
        {
            return;
        }

        instrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.PitchBend, ClipControllerPoint.PitchBend, 0f));
        instrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.ChannelPressure, ClipControllerPoint.ChannelPressure, 0f));
        instrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.ModulationWheel, 1, 0f));
        instrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.SustainPedal, 64, 0f));
    }

    private static bool IsController(MidiEventType eventType) => eventType is MidiEventType.ControlChange or MidiEventType.PitchBend or MidiEventType.ChannelPressure
        or MidiEventType.ModulationWheel or MidiEventType.Breath or MidiEventType.Expression or MidiEventType.SustainPedal or MidiEventType.SostenutoPedal
        or MidiEventType.SoftPedal or MidiEventType.Slide;

    /// <summary>
    /// Reicht alle Ereignisse im Bereich [<paramref name="startSample"/>, <paramref name="startSample"/>+<paramref name="frameCount"/>)
    /// mit sample-genauer Position an das Instrument weiter (Schläge über die Tempokarte, auch bei Tempowechseln).
    /// </summary>
    public void QueueEventsForBlock(long startSample, int frameCount, TempoMap tempoMap, double sampleRate, InstrumentNode instrumentNode)
    {
        ArgumentNullException.ThrowIfNull(tempoMap);
        if (_mustChaseControllers)
        {
            ChaseControllers(instrumentNode);
        }

        double blockEndBeat = tempoMap.SampleToBeat(startSample + frameCount, sampleRate);
        while (_readCursor < _events.Length && _events[_readCursor].Beat < blockEndBeat)
        {
            ref readonly TimedNoteEvent timedEvent = ref _events[_readCursor];
            long eventSample = tempoMap.BeatToSample(timedEvent.Beat, sampleRate);
            int sampleOffset = (int)Math.Clamp(eventSample - startSample, 0, frameCount - 1);
            if (timedEvent.SystemExclusive is { } systemExclusive)
            {
                instrumentNode.TryQueueSystemExclusive(sampleOffset, systemExclusive);
                _readCursor++;
                continue;
            }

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

    private readonly record struct TimedNoteEvent(double Beat, MidiEventType EventType, int NoteNumber, float Velocity, float Pan, int Channel = 0)
    {
        /// <summary>System-Exclusive-Nachricht statt eines Noten-Ereignisses.</summary>
        public byte[]? SystemExclusive { get; init; }

        /// <summary>Rückkehr eines Reglers in die Ruhelage am Ende eines Clips.</summary>
        public bool IsRest { get; init; }
    }
}
