using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Vorhören im Browser und Testton der Einrichtung. Spielt neben dem Song, wird direkt auf den Ausgang gemischt
/// (nicht über den Master) und verfälscht deshalb weder Lautheitsmessung noch Export.
/// </summary>
public sealed class PreviewNode : AudioNode
{
    private const double TailSeconds = 2.0;
    private const float TestToneGain = 0.25f;

    private PreviewRequest? _pendingRequest;
    private int _stopRequested;
    private IInstrument? _instrument;
    private float _levelTrim = 1f;
    private float _pendingLevelTrim = 1f;
    private MidiEvent[] _events = [];
    private long[] _eventSamples = [];
    private int _nextEventIndex;
    private long _positionSamples;
    private long _endSamples;
    private double _testToneFrequency;
    private double _testTonePhase;
    private double _sampleRate = 48_000;
    private int _isActive;
    private AudioPreviewRequest? _pendingAudio;
    private AF.Mixer.Engine.Audio.AudioSource? _audioSource;
    private long _audioPosition;
    private bool _isAudioLooping;
    private int _remainingLoops;
    private int _isAudioActive;

    private IPreviewSource? _externalSource;

    /// <summary>
    /// Quelle von außen, die mit auf den Ausgang gemischt wird (z. B. der Editor eines ARA-Plugins); null = keine.
    /// </summary>
    public IPreviewSource? ExternalSource
    {
        get => Volatile.Read(ref _externalSource);
        set => Volatile.Write(ref _externalSource, value);
    }

    /// <summary>Erzeugt den Knoten.</summary>
    public PreviewNode()
        : base("Preview")
    {
    }

    /// <summary>Pegel des Vorhörens (für die Anzeige beim Testton).</summary>
    public PeakMeter Meter { get; } = new();

    /// <summary>
    /// True, solange etwas erklingt oder gerade beginnt. Ein Auftrag zählt ab dem Aufruf, nicht erst, wenn der
    /// Audio-Thread ihn übernimmt. Die Reihenfolge ist wichtig: Der Audio-Thread meldet „aktiv“, bevor er den Auftrag
    /// herausnimmt – wer zuerst den Auftrag und dann „aktiv“ liest, sieht deshalb nie eine Lücke.
    /// </summary>
    public bool IsActive
        => Volatile.Read(ref _pendingRequest) is not null
            || Volatile.Read(ref _pendingAudio) is { Source: not null }
            || Volatile.Read(ref _isActive) == 1
            || Volatile.Read(ref _isAudioActive) == 1;

    /// <summary>Spielt Audio vor (Loop im Browser), ab <paramref name="startFrame"/>, wahlweise in Schleife.</summary>
    /// <param name="source">Das Audio.</param>
    /// <param name="startFrame">Startstelle.</param>
    /// <param name="isLooping">True: in Schleife.</param>
    /// <param name="loopCount">
    /// Anzahl ganzer Durchläufe, danach endet die Schleife (0 = endlos). Beginnt sie mitten im Loop, zählt der
    /// angefangene Durchlauf nicht mit.
    /// </param>
    public void StartAudio(AF.Mixer.Engine.Audio.AudioSource source, long startFrame, bool isLooping, int loopCount = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        Interlocked.Exchange(ref _pendingAudio, new AudioPreviewRequest(source, Math.Max(0, startFrame), isLooping, Math.Max(0, loopCount)));
    }

    /// <summary>Beendet nur das Audio-Vorhören.</summary>
    public void StopAudio() => Interlocked.Exchange(ref _pendingAudio, new AudioPreviewRequest(null, 0, false, 0));

    /// <summary>Startet eine Phrase mit einem vorbereiteten Instrument (UI-Thread).</summary>
    /// <param name="preparedInstrument">Instrument, bereits mit <see cref="IInstrument.Prepare"/> vorbereitet.</param>
    /// <param name="events">Ereignisse mit Sample-Position ab Start in <see cref="MidiEvent.SampleOffset"/> (nicht pro Block).</param>
    /// <param name="eventSamples">Absolute Startposition jedes Ereignisses in Samples.</param>
    /// <param name="startDelaySamples">Wartezeit bis zum ersten Ton (für den Taktbeginn).</param>
    /// <param name="levelTrim">Pegel-Abgleich des Klangs (linear).</param>
    public void Start(IInstrument preparedInstrument, MidiEvent[] events, long[] eventSamples, long startDelaySamples, float levelTrim = 1f)
    {
        Volatile.Write(ref _pendingLevelTrim, levelTrim);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(eventSamples);
        long lastSample = eventSamples.Length == 0 ? 0 : eventSamples.Max();
        Interlocked.Exchange(ref _pendingRequest, new PreviewRequest(preparedInstrument, events, [.. eventSamples.Select(sample => sample + startDelaySamples)], lastSample + startDelaySamples, 0.0));
    }

    /// <summary>Spielt einen Sinus-Testton (UI-Thread).</summary>
    public void StartTestTone(double frequencyHz, double durationSeconds)
        => Interlocked.Exchange(ref _pendingRequest, new PreviewRequest(null, [], [], (long)(durationSeconds * _sampleRate), frequencyHz));

    /// <summary>Beendet das Vorhören (Töne klingen kurz aus).</summary>
    public void Stop()
    {
        // Ein noch nicht übernommener Start entfällt; sonst begänne er nach dem Stopp.
        Interlocked.Exchange(ref _pendingRequest, null);
        Interlocked.Exchange(ref _stopRequested, 1);
        StopAudio();
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _sampleRate = sampleRate;
        _instrument = null;
        Volatile.Write(ref _isActive, 0);
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        Span<float> leftChannel = OutputBuffer.GetChannel(0, frameCount);
        Span<float> rightChannel = OutputBuffer.GetChannel(1, frameCount);
        leftChannel.Clear();
        rightChannel.Clear();

        int wasActive = Volatile.Read(ref _isActive);
        if (Volatile.Read(ref _pendingRequest) is not null)
        {
            Volatile.Write(ref _isActive, 1);
        }

        if (Interlocked.Exchange(ref _pendingRequest, null) is PreviewRequest request)
        {
            _instrument?.HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
            _instrument = request.Instrument;
            _levelTrim = request.TestToneFrequency > 0 ? 1f : Volatile.Read(ref _pendingLevelTrim);
            _events = request.Events;
            _eventSamples = request.EventSamples;
            _nextEventIndex = 0;
            _positionSamples = 0;
            _testToneFrequency = request.TestToneFrequency;
            _testTonePhase = 0.0;
            _endSamples = request.LastEventSample + (long)(TailSeconds * _sampleRate);
            if (_testToneFrequency > 0)
            {
                _endSamples = request.LastEventSample;
            }

            Volatile.Write(ref _isActive, 1);
            Interlocked.Exchange(ref _stopRequested, 0);
        }
        else
        {
            // Der Auftrag wurde im selben Moment gestoppt.
            Volatile.Write(ref _isActive, wasActive);
        }

        if (Volatile.Read(ref _pendingAudio) is { Source: not null })
        {
            Volatile.Write(ref _isAudioActive, 1);
        }

        if (Interlocked.Exchange(ref _pendingAudio, null) is AudioPreviewRequest audioRequest)
        {
            _audioSource = audioRequest.Source;
            _audioPosition = audioRequest.StartFrame;
            _isAudioLooping = audioRequest.IsLooping;
            _remainingLoops = audioRequest.LoopCount == 0 ? 0 : audioRequest.LoopCount + (audioRequest.StartFrame > 0 ? 1 : 0);
            Volatile.Write(ref _isAudioActive, _audioSource is null ? 0 : 1);
        }

        if (Volatile.Read(ref _isActive) == 0)
        {
            RenderAudio(leftChannel, rightChannel, context.SampleRate);
            Volatile.Read(ref _externalSource)?.Render(leftChannel, rightChannel, in context);
            Meter.Update(VectorMath.PeakAbsolute(leftChannel), VectorMath.PeakAbsolute(rightChannel), frameCount, context.SampleRate);
            return;
        }

        if (Interlocked.Exchange(ref _stopRequested, 0) == 1)
        {
            // Nur das Instrument: Das Audio beendet Stop() über StopAudio(); ein seither gestarteter Loop läuft weiter.
            _instrument?.HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
            _nextEventIndex = _events.Length;
            _testToneFrequency = 0.0;
            _endSamples = Math.Min(_endSamples, _positionSamples + (long)(0.5 * _sampleRate));
        }

        if (_testToneFrequency > 0)
        {
            RenderTestTone(leftChannel, rightChannel);
        }
        else if (_instrument is IInstrument instrument)
        {
            RenderInstrument(instrument, leftChannel, rightChannel, frameCount);
        }

        _positionSamples += frameCount;
        if (_positionSamples >= _endSamples)
        {
            _instrument?.HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
            _instrument = null;
            _testToneFrequency = 0.0;
            Volatile.Write(ref _isActive, 0);
        }

        RenderAudio(leftChannel, rightChannel, context.SampleRate);
        Volatile.Read(ref _externalSource)?.Render(leftChannel, rightChannel, in context);
        Meter.Update(VectorMath.PeakAbsolute(leftChannel), VectorMath.PeakAbsolute(rightChannel), frameCount, context.SampleRate);
    }

    private void RenderAudio(Span<float> leftChannel, Span<float> rightChannel, double sampleRate)
    {
        AF.Mixer.Engine.Audio.AudioSource? source = _audioSource;
        if (source is null || source.FrameCount == 0)
        {
            return;
        }

        double rate = source.SampleRate / sampleRate;
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            int sourceIndex = (int)(_audioPosition * rate);
            if (sourceIndex >= source.FrameCount)
            {
                if (!_isAudioLooping || (_remainingLoops > 0 && --_remainingLoops == 0))
                {
                    _audioSource = null;
                    Volatile.Write(ref _isAudioActive, 0);
                    return;
                }

                _audioPosition = 0;
                sourceIndex = 0;
            }

            leftChannel[frameIndex] += source.Left[sourceIndex];
            rightChannel[frameIndex] += source.Right[sourceIndex];
            _audioPosition++;
        }
    }

    private void RenderInstrument(IInstrument instrument, Span<float> leftChannel, Span<float> rightChannel, int frameCount)
    {
        int renderedFrameCount = 0;
        while (_nextEventIndex < _events.Length && _eventSamples[_nextEventIndex] < _positionSamples + frameCount)
        {
            int eventFrame = (int)Math.Clamp(_eventSamples[_nextEventIndex] - _positionSamples, renderedFrameCount, frameCount);
            if (eventFrame > renderedFrameCount)
            {
                instrument.Render(leftChannel[renderedFrameCount..eventFrame], rightChannel[renderedFrameCount..eventFrame]);
                renderedFrameCount = eventFrame;
            }

            MidiEvent scheduledEvent = _events[_nextEventIndex];
            instrument.HandleEvent(new MidiEvent(0, scheduledEvent.EventType, scheduledEvent.NoteNumber, scheduledEvent.Velocity));
            _nextEventIndex++;
        }

        if (renderedFrameCount < frameCount)
        {
            instrument.Render(leftChannel[renderedFrameCount..], rightChannel[renderedFrameCount..]);
        }

        if (_levelTrim != 1f)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                leftChannel[frameIndex] *= _levelTrim;
                rightChannel[frameIndex] *= _levelTrim;
            }
        }
    }

    private void RenderTestTone(Span<float> leftChannel, Span<float> rightChannel)
    {
        double phaseIncrement = 2.0 * Math.PI * _testToneFrequency / _sampleRate;
        double fadeSamples = 0.02 * _sampleRate;
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            long samplePosition = _positionSamples + frameIndex;
            double fade = Math.Min(1.0, Math.Min(samplePosition / fadeSamples, Math.Max(0.0, _endSamples - samplePosition) / fadeSamples));
            float sampleValue = (float)(Math.Sin(_testTonePhase) * fade) * TestToneGain;
            leftChannel[frameIndex] = sampleValue;
            rightChannel[frameIndex] = sampleValue;
            _testTonePhase += phaseIncrement;
            if (_testTonePhase > 2.0 * Math.PI)
            {
                _testTonePhase -= 2.0 * Math.PI;
            }
        }
    }

    private sealed record AudioPreviewRequest(AF.Mixer.Engine.Audio.AudioSource? Source, long StartFrame, bool IsLooping, int LoopCount);

    private sealed record PreviewRequest(IInstrument? Instrument, MidiEvent[] Events, long[] EventSamples, long LastEventSample, double TestToneFrequency);
}
