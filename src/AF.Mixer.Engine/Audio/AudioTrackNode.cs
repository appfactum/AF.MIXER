using AF.Mixer.Engine.Graph;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Audio;

/// <summary>Ein Audio-Clip, bereit für den Audio-Thread (Quelle schon in Abtastrate, Tempo und Tonhöhe des Projekts).</summary>
/// <param name="StartBeat">Beginn auf der Zeitleiste.</param>
/// <param name="LengthBeats">Länge.</param>
/// <param name="Source">Audio.</param>
/// <param name="SourceOffsetFrames">Beginn innerhalb der Quelle.</param>
/// <param name="Gain">Clip-Lautstärke (linear).</param>
/// <param name="FadeInBeats">Einblende.</param>
/// <param name="FadeOutBeats">Ausblende.</param>
/// <param name="FadeInCurve">Verlauf der Einblende.</param>
/// <param name="FadeOutCurve">Verlauf der Ausblende.</param>
/// <param name="Owner">Clip, aus dem die Wiedergabe stammt (Comp-Bereiche eines Clips überblenden sich selbst).</param>
/// <param name="FadeInDelayBeats">Die Einblende beginnt erst so viele Schläge nach dem Anfang; davor ist der Clip still (Überblendung mit Einzug).</param>
/// <param name="FadeOutLeadBeats">Die Ausblende endet schon so viele Schläge vor dem Ende; danach ist der Clip still.</param>
/// <param name="Envelope">Pegelkurve des Clips (null: keine).</param>
public sealed record AudioClipPlayback(
    double StartBeat,
    double LengthBeats,
    AudioSource Source,
    long SourceOffsetFrames,
    float Gain,
    double FadeInBeats,
    double FadeOutBeats,
    FadeCurve FadeInCurve = FadeCurve.Linear,
    FadeCurve FadeOutCurve = FadeCurve.Linear,
    MidiClipDefinition? Owner = null,
    double FadeInDelayBeats = 0.0,
    double FadeOutLeadBeats = 0.0,
    GainEnvelopePlayback? Envelope = null)
{
    /// <summary>Ende auf der Zeitleiste.</summary>
    public double EndBeat => StartBeat + LengthBeats;
}

/// <summary>
/// Pegelkurve eines Clips für die Wiedergabe: eine unveränderliche Kopie der Punkte (der Audio-Thread liest sie, während
/// die Oberfläche die Kurve des Clips ändert). Stellen zählen in Schlägen ab Beginn dieses Abschnitts der Wiedergabe.
/// </summary>
public sealed class GainEnvelopePlayback
{
    private readonly double[] _beats;
    private readonly double[] _decibels;

    /// <summary>Erzeugt die Kopie.</summary>
    /// <param name="points">Punkte des Clips, aufsteigend sortiert (Schläge ab Clip-Anfang).</param>
    /// <param name="segmentStartBeat">Beginn des Abschnitts in Schlägen ab Clip-Anfang.</param>
    public GainEnvelopePlayback(IReadOnlyList<GainPoint> points, double segmentStartBeat)
    {
        ArgumentNullException.ThrowIfNull(points);
        _beats = new double[points.Count];
        _decibels = new double[points.Count];
        for (int index = 0; index < points.Count; index++)
        {
            _beats[index] = points[index].Beat - segmentStartBeat;
            _decibels[index] = points[index].Decibels;
        }
    }

    /// <summary>Verstärkung (linear) an einer Stelle in Schlägen ab Beginn des Abschnitts.</summary>
    /// <param name="beat">Stelle.</param>
    public float GainAt(double beat)
    {
        double[] beats = _beats;
        double[] decibels = _decibels;
        int count = beats.Length;
        if (count == 0)
        {
            return 1f;
        }

        double value;
        if (beat <= beats[0])
        {
            value = decibels[0];
        }
        else if (beat >= beats[count - 1])
        {
            value = decibels[count - 1];
        }
        else
        {
            int index = 1;
            while (index < count - 1 && beats[index] < beat)
            {
                index++;
            }

            double span = beats[index] - beats[index - 1];
            value = span <= 1e-12 ? decibels[index] : decibels[index - 1] + ((decibels[index] - decibels[index - 1]) * (beat - beats[index - 1]) / span);
        }

        return (float)Math.Pow(10.0, value / 20.0);
    }
}

/// <summary>
/// Aufnahmefenster (Punch, Vorlauf): Nur Eingang innerhalb von Anfang bis Ende (Samples der Zeitleiste) wird
/// aufgenommen. Von der Engine gesetzt, im Audio-Thread gelesen.
/// </summary>
public sealed class RecordingWindow
{
    private long _startSample = long.MinValue;
    private long _endSample = long.MaxValue;

    /// <summary>Erstes aufgenommenes Sample.</summary>
    public long StartSample => Interlocked.Read(ref _startSample);

    /// <summary>Erstes nicht mehr aufgenommenes Sample.</summary>
    public long EndSample => Interlocked.Read(ref _endSample);

    /// <summary>True, wenn das Fenster begrenzt ist.</summary>
    public bool IsLimited => StartSample != long.MinValue || EndSample != long.MaxValue;

    /// <summary>Setzt das Fenster (null = offen).</summary>
    public void Set(long? startSample, long? endSample)
    {
        Interlocked.Exchange(ref _startSample, startSample ?? long.MinValue);
        Interlocked.Exchange(ref _endSample, endSample ?? long.MaxValue);
    }
}

/// <summary>
/// Klangquelle einer Audiospur: spielt die Audio-Clips (bzw. den laufenden Launcher-Clip in Schleife), mischt beim
/// Mithören den Eingang dazu und legt während der Aufnahme den Eingang im <see cref="RecordingTap"/> ab.
/// </summary>
public sealed class AudioTrackNode : AudioNode
{
    private readonly LiveInputBuffer _interfaceInput;
    private LiveInputBuffer? _inputSource;
    private ProbeTap? _probeTap;
    private float _inputGain = 1f;
    private volatile bool _invertsPhase;
    private volatile bool _sumsToMono;
    private AudioClipPlayback[] _clips = [];
    private AudioClipPlayback? _launcherClip;
    private long _launcherStartSample;
    private volatile AudioClipPlayback[]? _auditionClips;
    private long _auditionStartSample;
    private RecordingTap? _recordingTap;
    private InstrumentBusTap? _busSource;
    private int _inputChannel;
    private volatile bool _isInputStereo;
    private volatile bool _isMonitoring;
    private float _inputPeak;
    private float[] _inputLeft = [];
    private float[] _inputRight = [];

    /// <summary>Erzeugt den Knoten.</summary>
    public AudioTrackNode(string name, LiveInputBuffer liveInput, RecordingWindow? recordingWindow = null)
        : base(name)
    {
        _interfaceInput = liveInput;
        _inputSource = liveInput;
        Window = recordingWindow ?? new RecordingWindow();
    }

    /// <summary>
    /// Puffer der Aufnahmequelle (das Interface oder eine weitere Quelle); null = keine Quelle (die gewählte läuft nicht).
    /// </summary>
    public LiveInputBuffer? InputSource
    {
        get => Volatile.Read(ref _inputSource);
        set => Volatile.Write(ref _inputSource, value);
    }

    /// <summary>Eingang des Audio-Interfaces (Standardquelle).</summary>
    public LiveInputBuffer InterfaceInput => _interfaceInput;

    /// <summary>Verstärkung des Eingangs (linear).</summary>
    public float InputGain
    {
        get => Volatile.Read(ref _inputGain);
        set => Volatile.Write(ref _inputGain, value);
    }

    /// <summary>Phase des Eingangs umkehren.</summary>
    public bool InvertsPhase
    {
        get => _invertsPhase;
        set => _invertsPhase = value;
    }

    /// <summary>Zwei Kanäle ab <see cref="InputChannel"/> zu Mono zusammenfassen.</summary>
    public bool SumsToMono
    {
        get => _sumsToMono;
        set => _sumsToMono = value;
    }

    /// <summary>Probeaufnahme (unabhängig vom Transport); null = keine.</summary>
    public ProbeTap? ProbeTap
    {
        get => Volatile.Read(ref _probeTap);
        set => Volatile.Write(ref _probeTap, value);
    }

    /// <summary>Aufnahmefenster (Punch, Vorlauf).</summary>
    public RecordingWindow Window { get; }

    /// <summary>Clips der Zeitleiste (atomar getauscht).</summary>
    public IReadOnlyList<AudioClipPlayback> Clips
    {
        get => Volatile.Read(ref _clips);
        set => Volatile.Write(ref _clips, [.. value]);
    }

    /// <summary>Erster Eingangskanal (−1 = keiner).</summary>
    public int InputChannel
    {
        get => Volatile.Read(ref _inputChannel);
        set => Volatile.Write(ref _inputChannel, value);
    }

    /// <summary>Stereo-Eingang.</summary>
    public bool IsInputStereo
    {
        get => _isInputStereo;
        set => _isInputStereo = value;
    }

    /// <summary>Eingang ist im Kanal zu hören.</summary>
    public bool IsMonitoring
    {
        get => _isMonitoring;
        set => _isMonitoring = value;
    }

    /// <summary>Aufnahme läuft in diesen Puffer (null = keine).</summary>
    public RecordingTap? RecordingTap
    {
        get => Volatile.Read(ref _recordingTap);
        set => Volatile.Write(ref _recordingTap, value);
    }

    /// <summary>
    /// Bus eines Instruments als Quelle (AF Pads, „Bus als eigener Kanal“); null = normale Audiospur. Wird immer
    /// gespielt, auch bei stehendem Transport.
    /// </summary>
    public InstrumentBusTap? BusSource
    {
        get => Volatile.Read(ref _busSource);
        set => Volatile.Write(ref _busSource, value);
    }

    /// <summary>Spitzenpegel des Eingangs im letzten Block (Anzeige beim Einpegeln).</summary>
    public float InputPeak => Volatile.Read(ref _inputPeak);

    /// <summary>Launcher-Clip in Schleife ab <paramref name="startSample"/>; null = Zeitleiste.</summary>
    internal void SetLauncherClip(AudioClipPlayback? clip, long startSample)
    {
        Volatile.Write(ref _launcherStartSample, startSample);
        Volatile.Write(ref _launcherClip, clip);
    }

    /// <summary>Clip-Wiedergabe der Editoren: was der nächste Block spielt (null = nichts). Vor dem Rechnen des Blocks im Audio-Thread gesetzt.</summary>
    /// <param name="clips">Audio-Fassungen des Clips.</param>
    /// <param name="timelineStartSample">Stelle der Zeitleiste, an der der Block beginnt.</param>
    internal void SetAudition(AudioClipPlayback[]? clips, long timelineStartSample)
    {
        _auditionStartSample = timelineStartSample;
        _auditionClips = clips;
    }

    /// <summary>Verschiebt den Beginn des Launcher-Clips (Phase bleibt bei Sprüngen erhalten).</summary>
    internal void SetLauncherStart(long startSample) => Volatile.Write(ref _launcherStartSample, startSample);

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _inputLeft = new float[maximumBlockSize];
        _inputRight = new float[maximumBlockSize];
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        Span<float> outputLeft = OutputBuffer.GetChannel(0, frameCount);
        Span<float> outputRight = OutputBuffer.GetChannel(1, frameCount);
        outputLeft.Clear();
        outputRight.Clear();
        if (context.IsPlaying)
        {
            AudioClipPlayback? launcherClip = Volatile.Read(ref _launcherClip);
            if (launcherClip is not null)
            {
                MixLooped(launcherClip, Volatile.Read(ref _launcherStartSample), in context, outputLeft, outputRight);
            }
            else
            {
                AudioClipPlayback[] clips = Volatile.Read(ref _clips);
                for (int clipIndex = 0; clipIndex < clips.Length; clipIndex++)
                {
                    MixClip(clips[clipIndex], in context, outputLeft, outputRight);
                }
            }
        }

        else if (_auditionClips is { } auditionClips)
        {
            // Clip-Wiedergabe der Editoren: Der Song steht, dieser Block spielt ihre Stelle der Zeitleiste.
            ProcessContext auditionContext = context with
            {
                TimelineStartSample = _auditionStartSample,
                TempoBeatsPerMinute = context.Tempo?.TempoAt(context.SampleToBeat(_auditionStartSample)) ?? context.TempoBeatsPerMinute,
            };
            for (int clipIndex = 0; clipIndex < auditionClips.Length; clipIndex++)
            {
                MixClip(auditionClips[clipIndex], in auditionContext, outputLeft, outputRight);
            }
        }

        // Gilt nur für diesen Block; die Engine setzt sie für den nächsten neu.
        _auditionClips = null;
        Volatile.Read(ref _busSource)?.AddTo(outputLeft, outputRight);
        ProcessInput(in context, outputLeft, outputRight);
    }

    private static void MixClip(AudioClipPlayback clip, in ProcessContext context, Span<float> outputLeft, Span<float> outputRight)
    {
        double samplesPerBeat = context.SamplesPerBeat;
        long clipStartSample = context.BeatToSample(clip.StartBeat);
        long clipEndSample = context.BeatToSample(clip.StartBeat + clip.LengthBeats);
        long blockStart = context.TimelineStartSample;
        long blockEnd = blockStart + context.FrameCount;
        if (clipEndSample <= blockStart || clipStartSample >= blockEnd)
        {
            return;
        }

        long from = Math.Max(blockStart, clipStartSample);
        long to = Math.Min(blockEnd, clipEndSample);
        RenderRange(clip, from - clipStartSample, clipEndSample - clipStartSample, (int)(from - blockStart), (int)(to - from), samplesPerBeat, context.SampleRate, outputLeft, outputRight);
    }

    private static void MixLooped(AudioClipPlayback clip, long startSample, in ProcessContext context, Span<float> outputLeft, Span<float> outputRight)
    {
        double samplesPerBeat = context.SamplesPerBeat;
        long loopLength = Math.Max(1, (long)Math.Round(clip.LengthBeats * samplesPerBeat));
        int written = 0;
        while (written < context.FrameCount)
        {
            long timeline = context.TimelineStartSample + written;
            if (timeline < startSample)
            {
                int skip = (int)Math.Min(startSample - timeline, context.FrameCount - written);
                written += skip;
                continue;
            }

            long positionInLoop = (timeline - startSample) % loopLength;
            int count = (int)Math.Min(loopLength - positionInLoop, context.FrameCount - written);
            RenderRange(clip, positionInLoop, loopLength, written, count, samplesPerBeat, context.SampleRate, outputLeft, outputRight);
            written += count;
        }
    }

    // Spielt Frames ab Clip-Position positionInClip (Samples der Zeitleiste) nach outputOffset.
    private static void RenderRange(AudioClipPlayback clip, long positionInClip, long clipLengthSamples, int outputOffset, int frameCount, double samplesPerBeat, double sampleRate, Span<float> outputLeft, Span<float> outputRight)
    {
        AudioSource source = clip.Source;
        double rate = source.SampleRate / sampleRate;
        double fadeInSamples = clip.FadeInBeats * samplesPerBeat;
        double fadeOutSamples = clip.FadeOutBeats * samplesPerBeat;
        double fadeInDelaySamples = clip.FadeInDelayBeats * samplesPerBeat;
        double fadeOutLeadSamples = clip.FadeOutLeadBeats * samplesPerBeat;
        float[] left = source.Left;
        float[] right = source.Right;
        int sourceLength = source.FrameCount;
        GainEnvelopePlayback? envelope = clip.Envelope;
        float envelopeGain = 1f;
        float envelopeStep = 0f;
        int envelopeCountdown = 0;
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            long clipPosition = positionInClip + frameIndex;
            if (clipPosition < fadeInDelaySamples || clipLengthSamples - clipPosition <= fadeOutLeadSamples)
            {
                // Überblendung mit Einzug: vor ihrem Beginn bzw. nach ihrem Ende schweigt dieser Clip.
                envelopeCountdown = 0;
                continue;
            }

            double sourcePosition = clip.SourceOffsetFrames + (clipPosition * rate);
            if (sourcePosition < 0)
            {
                envelopeCountdown = 0;
                continue;
            }

            int sourceIndex = (int)sourcePosition;
            if (sourceIndex >= sourceLength)
            {
                envelopeCountdown = 0;
                continue;
            }

            float sampleLeft;
            float sampleRight;
            if (Math.Abs(rate - 1.0) < 1e-9 || sourceIndex + 1 >= sourceLength)
            {
                sampleLeft = left[sourceIndex];
                sampleRight = right[sourceIndex];
            }
            else
            {
                float fraction = (float)(sourcePosition - sourceIndex);
                sampleLeft = left[sourceIndex] + ((left[sourceIndex + 1] - left[sourceIndex]) * fraction);
                sampleRight = right[sourceIndex] + ((right[sourceIndex + 1] - right[sourceIndex]) * fraction);
            }

            float gain = clip.Gain;
            if (envelope is not null)
            {
                // Die Kurve wird alle 16 Frames genau gerechnet und dazwischen gerade geführt (kein Knistern, wenig Rechenzeit).
                if (envelopeCountdown == 0)
                {
                    envelopeGain = envelope.GainAt(clipPosition / samplesPerBeat);
                    envelopeStep = (envelope.GainAt((clipPosition + EnvelopeControlFrames) / samplesPerBeat) - envelopeGain) / EnvelopeControlFrames;
                    envelopeCountdown = EnvelopeControlFrames;
                }

                gain *= envelopeGain;
                envelopeGain += envelopeStep;
                envelopeCountdown--;
            }

            double sinceFadeIn = clipPosition - fadeInDelaySamples;
            if (fadeInSamples > 0 && sinceFadeIn < fadeInSamples)
            {
                gain *= FadeGain(sinceFadeIn / fadeInSamples, clip.FadeInCurve);
            }

            double remaining = clipLengthSamples - clipPosition - fadeOutLeadSamples;
            if (fadeOutSamples > 0 && remaining < fadeOutSamples)
            {
                gain *= FadeGain(Math.Max(0.0, remaining / fadeOutSamples), clip.FadeOutCurve);
            }

            outputLeft[outputOffset + frameIndex] += sampleLeft * gain;
            outputRight[outputOffset + frameIndex] += sampleRight * gain;
        }
    }

    private const int EnvelopeControlFrames = 16;

    /// <summary>Verstärkung einer Blende an der Stelle 0 (still) … 1 (voll).</summary>
    public static float FadeGain(double position, FadeCurve curve)
    {
        return (float)ClipCrossfades.Gain(position, curve);
    }

    private void ProcessInput(in ProcessContext context, Span<float> outputLeft, Span<float> outputRight)
    {
        int inputChannel = InputChannel;
        RecordingTap? tap = RecordingTap;
        ProbeTap? probe = ProbeTap;
        bool isMonitoring = _isMonitoring;
        LiveInputBuffer? source = InputSource;
        float gain = InputGain;
        bool usesPair = _isInputStereo || _sumsToMono;
        if (source is null || inputChannel < 0 || source.ChannelCount == 0 || (!isMonitoring && tap is null && probe is null))
        {
            float idlePeak = source is null || inputChannel < 0 ? 0f : source.PeakOf(inputChannel);
            if (source is not null && inputChannel >= 0 && usesPair)
            {
                idlePeak = MathF.Max(idlePeak, source.PeakOf(inputChannel + 1));
            }

            Volatile.Write(ref _inputPeak, idlePeak * MathF.Abs(gain));
            return;
        }

        int frameCount = context.FrameCount;
        Span<float> inputLeft = _inputLeft.AsSpan(0, frameCount);
        Span<float> inputRight = _inputRight.AsSpan(0, frameCount);
        source.CopyChannel(inputChannel, inputLeft);
        if (usesPair)
        {
            source.CopyChannel(inputChannel + 1, inputRight);
        }
        else
        {
            inputLeft.CopyTo(inputRight);
        }

        if (_sumsToMono)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                float mono = 0.5f * (inputLeft[frameIndex] + inputRight[frameIndex]);
                inputLeft[frameIndex] = mono;
                inputRight[frameIndex] = mono;
            }
        }

        float factor = _invertsPhase ? -gain : gain;
        float peak = 0f;
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            inputLeft[frameIndex] *= factor;
            inputRight[frameIndex] *= factor;
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(inputLeft[frameIndex]), MathF.Abs(inputRight[frameIndex])));
        }

        Volatile.Write(ref _inputPeak, peak);
        probe?.Write(inputLeft, inputRight);
        if (tap is not null && context.IsPlaying)
        {
            // Nur der Teil des Blocks im Aufnahmefenster (Punch, Vorlauf) wird aufgenommen.
            long blockStart = context.TimelineStartSample;
            long from = Math.Max(blockStart, Window.StartSample);
            long to = Math.Min(blockStart + frameCount, Window.EndSample);
            if (to > from)
            {
                int offset = (int)(from - blockStart);
                int count = (int)(to - from);
                tap.Write(inputLeft.Slice(offset, count), inputRight.Slice(offset, count), from);
            }
        }

        if (isMonitoring)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                outputLeft[frameIndex] += inputLeft[frameIndex];
                outputRight[frameIndex] += inputRight[frameIndex];
            }
        }
    }
}
