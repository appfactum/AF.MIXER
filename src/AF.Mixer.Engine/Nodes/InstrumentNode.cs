using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Knoten, der ein Instrument spielt. Ereignisse eines Blocks werden sample-genau ausgeführt:
/// Der Block wird an jeder Ereignisposition geteilt und abschnittsweise gerendert.
/// </summary>
public sealed class InstrumentNode : AudioNode
{
    private const int MaximumEventsPerBlock = 512;

    private readonly MidiEvent[] _pendingEvents = new MidiEvent[MaximumEventsPerBlock];
    private readonly MidiEvent[] _arpeggiatedEvents = new MidiEvent[MaximumEventsPerBlock * 2];
    private readonly Arpeggiator _arpeggiator = new();
    private readonly MidiEffectProcessor _midiEffects = new();
    private readonly MidiEvent[] _midiEffectEvents = new MidiEvent[MaximumEventsPerBlock * MidiEffectProcessor.MaximumNotesPerKey];
    private readonly MidiTimingProcessor _midiTiming = new();
    private readonly MidiEvent[] _midiTimingEvents = new MidiEvent[MaximumEventsPerBlock * MidiEffectProcessor.MaximumNotesPerKey];
    private readonly LiveSequencePlayer _livePlayer = new();
    private readonly MidiEvent[] _liveSequenceEvents = new MidiEvent[MaximumEventsPerBlock];
    private LiveSequence? _liveSequence;
    private VoiceInput? _voiceInput;
    private MidiEffectSettings _midiEffectSettings = MidiEffectSettings.Disabled;
    private MidiTimingSettings _midiTimingSettings = MidiTimingSettings.Neutral;
    private ArpeggiatorSettings _arpeggiatorSettings = ArpeggiatorSettings.Default;
    private bool _wasArpeggiatorEnabled;
    private bool _hasMidiEffectState;
    private int _pendingEventCount;
    private IInstrument _instrument;
    private IInstrument? _replacementInstrument;
    private object? _pendingParameters;
    private float _levelTrim = 1f;
    private float _replacementLevelTrim = 1f;
    private float _pendingLevelTrim = float.NaN;
    private int _noteOnCount;
    private const int MaximumSystemExclusivePerBlock = 32;
    private readonly (int SampleOffset, byte[]? Data)[] _pendingSystemExclusive = new (int, byte[]?)[MaximumSystemExclusivePerBlock];
    private int _pendingSystemExclusiveCount;
    private Playback.MidiOutputFeed? _outputFeed;

    /// <summary>Erzeugt den Knoten für ein Instrument.</summary>
    public InstrumentNode(string name, IInstrument instrument)
        : base(name)
    {
        _instrument = instrument;
    }

    /// <summary>Das gespielte Instrument.</summary>
    public IInstrument Instrument => Volatile.Read(ref _instrument);

    /// <summary>Verzögerung des Instruments (Plugins in der Sandbox), für den Latenzausgleich.</summary>
    public int LatencySamples => Instrument switch
    {
        ILatencyReporting reporting => reporting.LatencySamples,
        IVoiceInputInstrument voiceInstrument => voiceInstrument.VoiceLatencySamples,
        _ => 0,
    };

    /// <summary>Stimme für Vocoder und Mitsingen; null = der mitgelieferte Satz (beliebiger Thread).</summary>
    public VoiceInput? VoiceInput
    {
        get => Volatile.Read(ref _voiceInput);
        set
        {
            Volatile.Write(ref _voiceInput, value);
            if (Instrument is IVoiceInputInstrument voiceInstrument)
            {
                voiceInstrument.VoiceInput = value;
            }
        }
    }

    /// <summary>Töne der Tonleiter des Songs als Bitmaske, für Instrumente, die sie kennen (beliebiger Thread).</summary>
    public int SongScaleMask
    {
        get;
        set
        {
            field = value;
            if (Instrument is ISongScaleInstrument scaleInstrument)
            {
                scaleInstrument.SongScaleMask = value;
            }
        }
    } = 0xFFF;

    /// <summary>
    /// Tauscht das Instrument während der Wiedergabe: Das neue Instrument muss bereits vorbereitet sein
    /// (<see cref="IInstrument.Prepare"/>); übernommen wird es zu Beginn des nächsten Blocks im Audio-Thread.
    /// </summary>
    /// <summary>Einstellungen des Arpeggiators (beliebiger Thread; wirkt ab dem nächsten Block).</summary>
    public ArpeggiatorSettings ArpeggiatorSettings
    {
        get => Volatile.Read(ref _arpeggiatorSettings);
        set => Volatile.Write(ref _arpeggiatorSettings, value);
    }

    /// <summary>Einstellungen für Humanizer, Groove und Strumming (beliebiger Thread; wirkt ab dem nächsten Block).</summary>
    public MidiTimingSettings MidiTimingSettings
    {
        get => Volatile.Read(ref _midiTimingSettings);
        set => Volatile.Write(ref _midiTimingSettings, value);
    }

    /// <summary>
    /// Sequenz von AF Rondo, die live gespielte Tasten übernimmt (beliebiger Thread; wirkt ab dem nächsten Block);
    /// null = Tasten spielen direkt. Noten aus Clips sind davon nicht betroffen.
    /// </summary>
    public LiveSequence? LiveSequence
    {
        get => Volatile.Read(ref _liveSequence);
        set => Volatile.Write(ref _liveSequence, value);
    }

    /// <summary>
    /// Warteschlange zum MIDI-Ausgang der Spur (beliebiger Thread); null = kein Ausgang. Bekommt alles, was auch das
    /// Instrument spielt, also nach MIDI-Effekten und Arpeggiator.
    /// </summary>
    public Playback.MidiOutputFeed? OutputFeed
    {
        get => Volatile.Read(ref _outputFeed);
        set => Volatile.Write(ref _outputFeed, value);
    }

    /// <summary>MIDI-Effekte dieser Spur – nur zum Ablesen für die Displays.</summary>
    public MidiEffectProcessor MidiEffectsState => _midiEffects;

    /// <summary>Humanizer, Groove und Strumming dieser Spur – nur zum Ablesen für die Displays.</summary>
    public MidiTimingProcessor MidiTimingState => _midiTiming;

    /// <summary>Arpeggiator dieser Spur – nur zum Ablesen für die Displays.</summary>
    public Arpeggiator ArpeggiatorState => _arpeggiator;

    /// <summary>Einstellungen der MIDI-Effekte (beliebiger Thread; wirkt ab dem nächsten Block).</summary>
    public MidiEffectSettings MidiEffectSettings
    {
        get => Volatile.Read(ref _midiEffectSettings);
        set => Volatile.Write(ref _midiEffectSettings, value);
    }

    /// <summary>
    /// Pegel-Abgleich des Presets (linear, siehe <see cref="Playback.InstrumentLevelCalibration"/>): alle Werksklänge
    /// sind damit gleich laut. Nur beim Erzeugen setzen; beim Tausch über <see cref="ScheduleInstrumentReplacement"/>.
    /// </summary>
    public float LevelTrim
    {
        get => Volatile.Read(ref _levelTrim);
        init => _levelTrim = value;
    }

    /// <summary>Tauscht das Instrument (vorbereitet) zum nächsten Block, mit dem Pegel-Abgleich des neuen Klangs.</summary>
    public void ScheduleInstrumentReplacement(IInstrument preparedInstrument, float levelTrim = 1f)
    {
        if (preparedInstrument is IVoiceInputInstrument voiceInstrument)
        {
            voiceInstrument.VoiceInput = VoiceInput;
        }

        if (preparedInstrument is ISongScaleInstrument scaleInstrument)
        {
            scaleInstrument.SongScaleMask = SongScaleMask;
        }

        Volatile.Write(ref _replacementLevelTrim, levelTrim);
        Interlocked.Exchange(ref _replacementInstrument, preparedInstrument);
    }

    /// <summary>
    /// Übergibt neue Klangparameter (aus <see cref="Playback.InstrumentFactory.CreateParameters"/>); sie werden am
    /// Anfang des nächsten Blocks im Audio-Thread geladen. Laufende Töne klingen weiter.
    /// </summary>
    public void ScheduleParameterUpdate(object parameters) => Interlocked.Exchange(ref _pendingParameters, parameters);

    /// <summary>
    /// Wie <see cref="ScheduleParameterUpdate(object)"/>, dazu der Pegel-Abgleich des Klangs: Er wechselt im selben Block
    /// wie die Parameter. Wird ein Werksklang bearbeitet, wandert sein Abgleich in den Klang und der Abgleich der Spur
    /// wird 1 – so bleibt der Pegel gleich, statt doppelt abgesenkt zu werden.
    /// </summary>
    public void ScheduleParameterUpdate(object parameters, float levelTrim)
    {
        Volatile.Write(ref _pendingLevelTrim, levelTrim);
        Interlocked.Exchange(ref _pendingParameters, parameters);
    }

    /// <summary>
    /// Zahl der bisher gespielten Anschläge (läuft über; nur auf Änderung prüfen). Die Oberfläche fragt sie ab, z. B. damit
    /// der Physik-Modus des Pads die Kugel bei jeder neuen Note anstößt.
    /// </summary>
    public int NoteOnCount => Volatile.Read(ref _noteOnCount);

    /// <summary>Ausgang des Instruments für die Wellenform-Vorschau der Instrument-Karte.</summary>
    public Dsp.Analysis.SampleTap OutputTap { get; } = new(2_048);

    private volatile bool _isSuspended;

    /// <summary>Spur ist vorausberechnet: das Instrument wird nicht gerechnet.</summary>
    public bool IsSuspended
    {
        get => _isSuspended;
        set => _isSuspended = value;
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _instrument.Prepare(sampleRate, maximumBlockSize);
        _pendingEventCount = 0;
    }

    /// <summary>
    /// Merkt ein Ereignis für den nächsten Block vor. Wird vom Audio-Thread vor der Graph-Verarbeitung aufgerufen.
    /// Ereignisse müssen nach <see cref="MidiEvent.SampleOffset"/> aufsteigend eingereiht werden.
    /// </summary>
    public bool TryQueueEvent(in MidiEvent midiEvent)
    {
        if (_pendingEventCount >= MaximumEventsPerBlock)
        {
            return false;
        }

        _pendingEvents[_pendingEventCount] = midiEvent;
        _pendingEventCount++;
        return true;
    }

    /// <summary>Merkt eine System-Exclusive-Nachricht für den MIDI-Ausgang vor (Audio-Thread); false ohne Ausgang oder Platz.</summary>
    public bool TryQueueSystemExclusive(int sampleOffset, byte[] message)
    {
        if (OutputFeed is null || _pendingSystemExclusiveCount >= MaximumSystemExclusivePerBlock)
        {
            return false;
        }

        _pendingSystemExclusive[_pendingSystemExclusiveCount++] = (sampleOffset, message);
        return true;
    }

    /// <summary>
    /// Wie <see cref="TryQueueEvent"/>, für live gespielte Ereignisse: Ist eine <see cref="LiveSequence"/> gesetzt, halten
    /// Tasten deren Töne, statt selbst zu klingen.
    /// </summary>
    public bool TryQueueLiveEvent(in MidiEvent midiEvent)
    {
        if (LiveSequence is not null)
        {
            if (midiEvent.EventType == MidiEventType.NoteOn && midiEvent.Velocity > 0f)
            {
                _livePlayer.Press(midiEvent.NoteNumber);
                return true;
            }

            if (midiEvent.EventType is MidiEventType.NoteOff or MidiEventType.NoteOn)
            {
                _livePlayer.Release(midiEvent.NoteNumber);
            }
        }

        // Loslassen geht auch weiter: Die Taste kann schon vor dem Einschalten der Sequenz geklungen haben.
        return TryQueueEvent(in midiEvent);
    }

    // Töne der Live-Sequenz in die Ereignisse des Blocks einsortieren.
    private void queueLiveSequence(in ProcessContext context)
    {
        if (!_livePlayer.IsActive)
        {
            return;
        }

        LiveSequence? sequence = LiveSequence;
        int count = sequence is null
            ? _livePlayer.Flush(_liveSequenceEvents)
            : _livePlayer.Process(sequence, context.FrameCount, context.SamplesPerBeat, context.StartBeat, context.IsPlaying, _liveSequenceEvents);
        for (int eventIndex = 0; eventIndex < count && _pendingEventCount < MaximumEventsPerBlock; eventIndex++)
        {
            MidiEvent liveEvent = _liveSequenceEvents[eventIndex];
            int position = _pendingEventCount - 1;
            while (position >= 0 && _pendingEvents[position].SampleOffset > liveEvent.SampleOffset)
            {
                _pendingEvents[position + 1] = _pendingEvents[position];
                position--;
            }

            _pendingEvents[position + 1] = liveEvent;
            _pendingEventCount++;
        }
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        IInstrument? replacementInstrument = Interlocked.Exchange(ref _replacementInstrument, null);
        if (replacementInstrument is not null)
        {
            if (_instrument is IDisposable retired)
            {
                ThreadPool.UnsafeQueueUserWorkItem(static state => ((IDisposable)state!).Dispose(), retired);
            }

            Volatile.Write(ref _instrument, replacementInstrument);
            Volatile.Write(ref _levelTrim, Volatile.Read(ref _replacementLevelTrim));
        }

        IInstrument instrument = _instrument;
        if (Interlocked.Exchange(ref _pendingParameters, null) is object pendingParameters)
        {
            Playback.InstrumentMacros.LoadInto(instrument, pendingParameters);
            float pendingTrim = Interlocked.Exchange(ref _pendingLevelTrim, float.NaN);
            if (!float.IsNaN(pendingTrim))
            {
                Volatile.Write(ref _levelTrim, pendingTrim);
            }
        }

        if (instrument is ITempoAwareInstrument tempoAware)
        {
            tempoAware.SetTempo(context.TempoBeatsPerMinute);
        }

        if (instrument is ITransportAwareInstrument transportAware)
        {
            transportAware.SetTransport(context.StartBeat, context.IsPlaying);
        }

        if (instrument is IVoiceInputInstrument voiceInstrument)
        {
            voiceInstrument.BeginVoiceBlock(context.TimelineStartSample);
        }

        int frameCount = context.FrameCount;
        Span<float> leftChannel = OutputBuffer.GetChannel(0, frameCount);
        Span<float> rightChannel = OutputBuffer.GetChannel(1, frameCount);

        queueLiveSequence(in context);
        ReadOnlySpan<MidiEvent> blockEvents = ApplyArpeggiator(context, frameCount);
        CountNoteOns(blockEvents);
        FeedMidiOutput(blockEvents, in context);
        if (_isSuspended)
        {
            // Vorausberechnet: Ereignisse übernehmen (Zustand bleibt stimmig), aber nicht rechnen.
            foreach (ref readonly MidiEvent midiEvent in blockEvents)
            {
                instrument.HandleEvent(in midiEvent);
            }

            leftChannel.Clear();
            rightChannel.Clear();
            _pendingEventCount = 0;
            return;
        }

        if (instrument is IBlockInstrument blockInstrument)
        {
            blockInstrument.RenderBlock(blockEvents, leftChannel, rightChannel, context.EffectTiming());
            ApplyLevelTrim(leftChannel, rightChannel, frameCount);
            OutputTap.Write(leftChannel, rightChannel);
            _pendingEventCount = 0;
            return;
        }

        int renderedFrameCount = 0;
        for (int eventIndex = 0; eventIndex < blockEvents.Length; eventIndex++)
        {
            ref readonly MidiEvent midiEvent = ref blockEvents[eventIndex];
            int eventFrame = Math.Clamp(midiEvent.SampleOffset, renderedFrameCount, frameCount);
            if (eventFrame > renderedFrameCount)
            {
                instrument.Render(leftChannel[renderedFrameCount..eventFrame], rightChannel[renderedFrameCount..eventFrame]);
                renderedFrameCount = eventFrame;
            }

            instrument.HandleEvent(in midiEvent);
        }

        if (renderedFrameCount < frameCount)
        {
            instrument.Render(leftChannel[renderedFrameCount..], rightChannel[renderedFrameCount..]);
        }

        ApplyLevelTrim(leftChannel, rightChannel, frameCount);
        OutputTap.Write(leftChannel, rightChannel);
        _pendingEventCount = 0;
    }

    private void FeedMidiOutput(ReadOnlySpan<MidiEvent> blockEvents, in ProcessContext context)
    {
        if (OutputFeed is not { } feed)
        {
            _pendingSystemExclusiveCount = 0;
            return;
        }

        feed.BeginBlock(context.FrameCount, context.SampleRate);
        int messageIndex = 0;
        for (int eventIndex = 0; eventIndex <= blockEvents.Length; eventIndex++)
        {
            int eventOffset = eventIndex < blockEvents.Length ? blockEvents[eventIndex].SampleOffset : int.MaxValue;
            while (messageIndex < _pendingSystemExclusiveCount && _pendingSystemExclusive[messageIndex].SampleOffset <= eventOffset)
            {
                (int sampleOffset, byte[]? data) = _pendingSystemExclusive[messageIndex];
                _pendingSystemExclusive[messageIndex++] = default;
                feed.TryWrite(new MidiEvent(sampleOffset, MidiEventType.ControlChange, 0, 0f), data);
            }

            if (eventIndex < blockEvents.Length && blockEvents[eventIndex].EventType != MidiEventType.ParameterLock)
            {
                feed.TryWrite(in blockEvents[eventIndex]);
            }
        }

        _pendingSystemExclusiveCount = 0;
        feed.EndBlock();
    }

    private void CountNoteOns(ReadOnlySpan<MidiEvent> blockEvents)
    {
        int count = 0;
        foreach (ref readonly MidiEvent midiEvent in blockEvents)
        {
            if (midiEvent.EventType == MidiEventType.NoteOn && midiEvent.Velocity > 0f)
            {
                count++;
            }
        }

        if (count > 0)
        {
            Volatile.Write(ref _noteOnCount, unchecked(_noteOnCount + count));
        }
    }

    private ReadOnlySpan<MidiEvent> ApplyArpeggiator(in ProcessContext context, int frameCount)
    {
        ArpeggiatorSettings settings = Volatile.Read(ref _arpeggiatorSettings);
        ReadOnlySpan<MidiEvent> pendingEvents = ApplyMidiTiming(ApplyMidiEffects(), context, frameCount);
        if (settings.IsEnabled)
        {
            int outputOffset = 0;
            if (!_wasArpeggiatorEnabled)
            {
                // Einschalten: normal klingende Töne beenden, sonst blieben sie hängen.
                _arpeggiatedEvents[outputOffset++] = new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f);
                _wasArpeggiatorEnabled = true;
            }

            int generatedCount = _arpeggiator.Process(
                pendingEvents,
                frameCount,
                settings,
                context.SamplesPerBeat,

                // Raster des Arpeggiators in Schlägen (auch nach Tempowechseln im Takt): Position als Samples beim Blocktempo.
                (long)Math.Round(context.StartBeat * context.SamplesPerBeat),
                context.IsPlaying,
                _arpeggiatedEvents.AsSpan(outputOffset));
            return _arpeggiatedEvents.AsSpan(0, outputOffset + generatedCount);
        }

        if (_wasArpeggiatorEnabled)
        {
            // Ausschalten: den Ton des Arpeggiators beenden, dann die normalen Ereignisse.
            _wasArpeggiatorEnabled = false;
            int flushedCount = _arpeggiator.Flush(_arpeggiatedEvents);
            pendingEvents.CopyTo(_arpeggiatedEvents.AsSpan(flushedCount));
            return _arpeggiatedEvents.AsSpan(0, flushedCount + pendingEvents.Length);
        }

        return pendingEvents;
    }

    // MIDI-Effekte vor dem Arpeggiator; ohne Einstellungen und ohne gemerkte Tasten unverändert (keine Kopie).
    private ReadOnlySpan<MidiEvent> ApplyMidiEffects()
    {
        ReadOnlySpan<MidiEvent> pendingEvents = _pendingEvents.AsSpan(0, _pendingEventCount);
        MidiEffectSettings settings = Volatile.Read(ref _midiEffectSettings);
        if (pendingEvents.IsEmpty || (!settings.IsEnabled && !_hasMidiEffectState))
        {
            return pendingEvents;
        }

        int count = _midiEffects.Process(pendingEvents, settings, _midiEffectEvents);
        _hasMidiEffectState = settings.IsEnabled || _midiEffects.HasHeldKeys;
        return _midiEffectEvents.AsSpan(0, count);
    }

    // Humanizer, Groove und Strumming nach den MIDI-Effekten; ohne Einstellungen und ohne wartende Töne unverändert.
    private ReadOnlySpan<MidiEvent> ApplyMidiTiming(ReadOnlySpan<MidiEvent> events, in ProcessContext context, int frameCount)
    {
        MidiTimingSettings settings = Volatile.Read(ref _midiTimingSettings);
        if (!_midiTiming.HasPending && (!settings.IsActive || events.IsEmpty))
        {
            return events;
        }

        int count = _midiTiming.Process(
            events, frameCount, settings.IsActive ? settings : MidiTimingSettings.Neutral, context.SampleRate, context.SamplesPerBeat, context.StartBeat, context.IsPlaying, _midiTimingEvents);
        return _midiTimingEvents.AsSpan(0, count);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && _instrument is IDisposable disposable)
        {
            disposable.Dispose();
        }

        base.Dispose(disposing);
    }

    private void ApplyLevelTrim(Span<float> leftChannel, Span<float> rightChannel, int frameCount)
    {
        float levelTrim = _levelTrim;
        if (levelTrim != 1f)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                leftChannel[frameIndex] *= levelTrim;
                rightChannel[frameIndex] *= levelTrim;
            }
        }
    }
}
