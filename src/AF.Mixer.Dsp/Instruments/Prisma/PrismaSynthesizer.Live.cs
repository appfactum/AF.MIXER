using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Live-Eingang von AF Prisma: Mikrofon, andere Spur, Datei oder mitgelieferter Satz, wie beim Vocoder gewählt.</summary>
public sealed partial class PrismaSynthesizer : IVoiceInputInstrument, ISongScaleInstrument
{
    private VoiceInput? _voiceInput;
    private VoiceInput? _playingInput;
    private long _voiceTimelineSample;
    private double _samplePlace;
    private float[] _liveLeft = new float[MinimumCapacityFrames];
    private float[] _liveRight = new float[MinimumCapacityFrames];
    private int _songScaleMask = 0xFFF;

    /// <inheritdoc />
    public VoiceInput? VoiceInput
    {
        get => Volatile.Read(ref _voiceInput);
        set => Volatile.Write(ref _voiceInput, value);
    }

    /// <inheritdoc />
    public int SongScaleMask
    {
        get => Volatile.Read(ref _songScaleMask);
        set => Volatile.Write(ref _songScaleMask, value);
    }

    /// <inheritdoc />
    public bool UsesVoice => _parameters.UsesLiveInput;

    /// <summary>Das Messfenster liegt gut 20 ms zurück; das hört man als weichen Einsatz, nicht als Versatz.</summary>
    public int VoiceLatencySamples => 0;

    /// <inheritdoc />
    public VoiceMeter VoiceMeter { get; } = new();

    /// <inheritdoc />
    public void BeginVoiceBlock(long timelineSample) => _voiceTimelineSample = timelineSample;

    private void prepareLive(int frames)
    {
        _liveLeft = new float[frames];
        _liveRight = new float[frames];
        _samplePlace = 0.0;
    }

    // Holt den Eingang für diesen Abschnitt und hängt ihn an den Speicher; eingefroren bleibt der Speicher stehen.
    private void fetchLive(int frameCount)
    {
        if (!UsesVoice)
        {
            _voiceTimelineSample += frameCount;
            return;
        }

        VoiceInput input = VoiceInput ?? BuiltInVoices.DefaultInput;
        if (!ReferenceEquals(input, _playingInput))
        {
            _playingInput = input;
            _samplePlace = 0.0;
        }

        Span<float> left = _liveLeft.AsSpan(0, Math.Min(frameCount, _liveLeft.Length));
        Span<float> right = _liveRight.AsSpan(0, left.Length);
        if (input.Signal is { } signal)
        {
            if (signal.TryGetBlock(_voiceTimelineSample, left.Length, out ReadOnlySpan<float> signalLeft, out ReadOnlySpan<float> signalRight))
            {
                signalLeft.CopyTo(left);
                signalRight.CopyTo(right);
            }
            else
            {
                left.Clear();
                right.Clear();
            }
        }
        else if (input.Sample is { Samples.Length: > 1 } sample)
        {
            playSample(sample, left);
            left.CopyTo(right);
        }
        else
        {
            left.Clear();
            right.Clear();
        }

        _voiceTimelineSample += frameCount;
        if (!_parameters.IsLiveFrozen)
        {
            Live.Write(left, right);
            VoiceMeter.Update([], LiveLevel, 0.0, LiveNote);
        }
    }

    // Aufnahme als laufendes Signal: endlos wiederholt, in ihrer eigenen Tonhöhe.
    private void playSample(VoiceSample sample, Span<float> target)
    {
        double step = sample.SampleRate / SampleRate;
        float[] samples = sample.Samples;
        for (int frame = 0; frame < target.Length; frame++)
        {
            int index = (int)_samplePlace;
            float part = (float)(_samplePlace - index);
            float next = samples[index + 1 < samples.Length ? index + 1 : 0];
            target[frame] = samples[index] + ((next - samples[index]) * part);
            _samplePlace += step;
            _samplePlace -= _samplePlace >= samples.Length ? samples.Length : 0.0;
        }
    }
}
