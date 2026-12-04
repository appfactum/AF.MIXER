using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Vierfache Überabtastung für Verzerrer: Vor der Kennlinie wird das Signal auf die vierfache Abtastrate gebracht,
/// danach wieder herunter. So falten sich die vielen neuen Obertöne einer harten Verzerrung kaum als Aliasing zurück.
/// Filter: Butterworth vierter Ordnung (zwei Biquads) bei 0,45 × der Original-Abtastrate.
/// </summary>
public sealed class Oversampler4
{
    /// <summary>Überabtastungsfaktor.</summary>
    public const int Factor = 4;

    private readonly BiquadFilter _upFirst = new();
    private readonly BiquadFilter _upSecond = new();
    private readonly BiquadFilter _downFirst = new();
    private readonly BiquadFilter _downSecond = new();

    /// <summary>Stellt die Filter auf die Abtastrate ein.</summary>
    public void Configure(double sampleRate)
    {
        double oversampledRate = sampleRate * Factor;
        double cutoff = sampleRate * 0.45;
        _upFirst.Configure(BiquadFilterType.LowPass, cutoff, 0.5412, oversampledRate);
        _upSecond.Configure(BiquadFilterType.LowPass, cutoff, 1.3066, oversampledRate);
        _downFirst.Configure(BiquadFilterType.LowPass, cutoff, 0.5412, oversampledRate);
        _downSecond.Configure(BiquadFilterType.LowPass, cutoff, 1.3066, oversampledRate);
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _upFirst.Reset();
        _upSecond.Reset();
        _downFirst.Reset();
        _downSecond.Reset();
    }

    /// <summary>Ein Eingangswert → <see cref="Factor"/> Werte auf der höheren Abtastrate.</summary>
    public void Upsample(double inputSample, Span<double> oversampled)
    {
        oversampled[0] = _upSecond.Process(_upFirst.Process(inputSample * Factor));
        for (int index = 1; index < Factor; index++)
        {
            oversampled[index] = _upSecond.Process(_upFirst.Process(0.0));
        }
    }

    /// <summary><see cref="Factor"/> Werte auf der höheren Abtastrate → ein Ausgangswert.</summary>
    public double Downsample(ReadOnlySpan<double> oversampled)
    {
        double result = _downSecond.Process(_downFirst.Process(oversampled[0]));
        for (int index = 1; index < Factor; index++)
        {
            _downSecond.Process(_downFirst.Process(oversampled[index]));
        }

        return result;
    }
}

/// <summary>Kennlinien der Gitarren-Verzerrer – im Effekt und in seinem Bild dieselben.</summary>
public static class GuitarShapes
{
    private const double OverdriveBias = 0.15;
    private static readonly double _overdriveOffset = Math.Tanh(OverdriveBias);

    /// <summary>Overdrive: weich, leicht unsymmetrisch (gerade Obertöne wie eine Röhre); 0 bleibt 0.</summary>
    public static double Overdrive(double inputSample) => Math.Tanh(inputSample + OverdriveBias) - _overdriveOffset;

    /// <summary>Distortion: harte Begrenzung, je nach Dioden-Art (0 Silizium, 1 Germanium, 2 LED).</summary>
    public static double Distortion(double inputSample, int diode) => diode switch
    {
        // Germanium: setzt früher und weicher ein, die negative Halbwelle stärker (unsymmetrisch).
        1 => inputSample >= 0.0 ? softClip(inputSample, 1.6) : softClip(inputSample * 1.3, 1.6) * 0.8,
        // LED: höhere Schwelle, dann sehr hart.
        2 => softClip(inputSample / 1.3, 4.0),
        _ => softClip(inputSample, 2.5),
    };

    /// <summary>Verstärker-Vorstufe: Röhre, unsymmetrisch.</summary>
    public static double Tube(double inputSample) => inputSample >= 0.0 ? Math.Tanh(inputSample) : Math.Tanh(inputSample * 0.75) / 0.8;

    // Weiche Begrenzung auf ±1; je größer die Härte, desto eckiger das Knie.
    private static double softClip(double inputSample, double hardness)
        => inputSample / Math.Pow(1.0 + Math.Pow(Math.Abs(inputSample), hardness), 1.0 / hardness);
}

/// <summary>
/// Overdrive: weich übersteuert mit betonten Mitten – der Klassiker für Blues und Rock. Vor der Kennlinie nimmt ein
/// Hochpass die Bässe heraus (sie würden matschig verzerren), danach betont ein Glockenfilter die Mitten. Ein Teil
/// des unverzerrten Signals wird darunter gemischt, so bleiben Bässe und Anschlag. Ohne Antrieb: sauberer Booster.
/// Vierfache Überabtastung.
/// </summary>
public sealed class OverdriveEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "overdrive";

    private const int DriveIndex = 0;
    private const int CharacterIndex = 1;
    private const int ToneIndex = 2;
    private const int LevelIndex = 3;
    private const int MixIndex = 4;

    // Je Charakter (Warm, Mitten, Offen): Hochpass vor der Kennlinie, Mitten nach ihr, Tiefpass, sauberer Anteil.
    private static readonly double[] _preHighPassHertz = [160.0, 650.0, 90.0];
    private static readonly double[] _midHertz = [500.0, 850.0, 1_000.0];
    private static readonly double[] _midDecibels = [2.0, 5.0, 0.0];
    private static readonly double[] _lowPassHertz = [4_200.0, 5_500.0, 8_000.0];
    private static readonly double[] _cleanBlend = [0.25, 0.4, 0.15];

    private readonly ChannelState[] _channels = [new(), new()];
    private readonly double[] _oversampled = new double[Oversampler4.Factor];
    private double _driveGain;
    private double _levelGain;
    private double _wetAmount;
    private double _cleanAmount;

    /// <summary>Erzeugt den Overdrive.</summary>
    public OverdriveEffect()
        : base(
        [
            new("drive", new("Drive", "Antrieb"), 0, 40, 18, ParameterUnit.Decibels),
            new("character", new("Character", "Charakter"), 0, 2, 1, ParameterUnit.Choice, Choices: [new("Warm", "Warm"), new("Mids", "Mitten"), new("Open", "Offen")]),
            new("tone", new("Tone", "Klang"), -12, 12, 0, ParameterUnit.Decibels),
            new("level", new("Level", "Pegel"), -24, 12, -2, ParameterUnit.Decibels),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        foreach (ChannelState channel in _channels)
        {
            channel.Oversampler.Configure(sampleRate);
            channel.DcBlocker.Prepare(sampleRate);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        int character = Math.Clamp(ChoiceParameter(CharacterIndex), 0, 2);
        _driveGain = AudioMath.DecibelsToGain(GetParameter(DriveIndex));
        _levelGain = AudioMath.DecibelsToGain(GetParameter(LevelIndex));
        _wetAmount = GetParameter(MixIndex) / 100.0;
        _cleanAmount = _cleanBlend[character];
        foreach (ChannelState channel in _channels)
        {
            channel.PreHighPass.Configure(BiquadFilterType.HighPass, _preHighPassHertz[character], 0.707, SampleRate);
            channel.Mid.Configure(BiquadFilterType.Peak, _midHertz[character], 0.9, SampleRate, _midDecibels[character]);
            channel.LowPass.Configure(BiquadFilterType.LowPass, _lowPassHertz[character], 0.707, SampleRate);
            channel.Tone.Configure(BiquadFilterType.HighShelf, 1_800.0, 0.6, SampleRate, GetParameter(ToneIndex));
        }
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        foreach (ChannelState channel in _channels)
        {
            channel.Reset();
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        processChannel(leftChannel, _channels[0]);
        processChannel(rightChannel, _channels[1]);
    }

    private void processChannel(Span<float> channelSamples, ChannelState channel)
    {
        Span<double> oversampled = _oversampled;
        for (int frameIndex = 0; frameIndex < channelSamples.Length; frameIndex++)
        {
            double drySample = channelSamples[frameIndex];
            channel.Oversampler.Upsample(channel.PreHighPass.Process(drySample) * _driveGain, oversampled);
            for (int index = 0; index < Oversampler4.Factor; index++)
            {
                oversampled[index] = GuitarShapes.Overdrive(oversampled[index]);
            }

            double shaped = channel.Oversampler.Downsample(oversampled);
            double wetSample = (shaped * 0.7) + (drySample * _cleanAmount);
            wetSample = channel.DcBlocker.Process(channel.Tone.Process(channel.LowPass.Process(channel.Mid.Process(wetSample))));
            channelSamples[frameIndex] = (float)(((drySample * (1.0 - _wetAmount)) + (wetSample * _wetAmount)) * _levelGain);
        }
    }

    /// <summary>Filter und Zustand eines Kanals.</summary>
    private sealed class ChannelState
    {
        public Oversampler4 Oversampler { get; } = new();

        public BiquadFilter PreHighPass { get; } = new();

        public BiquadFilter Mid { get; } = new();

        public BiquadFilter LowPass { get; } = new();

        public BiquadFilter Tone { get; } = new();

        public DcBlocker DcBlocker { get; } = new();

        public void Reset()
        {
            Oversampler.Reset();
            PreHighPass.Reset();
            Mid.Reset();
            LowPass.Reset();
            Tone.Reset();
            DcBlocker.Reset();
        }
    }
}

/// <summary>
/// Distortion: hart begrenzt, viel Verstärkung – für Rock und Metal. Die Dioden-Art bestimmt, wie früh und wie rau
/// es kippt; „Tiefen“ legt fest, wie viel Bass vor der Verzerrung bleibt (wenig = straff, viel = fett). Danach glätten
/// zwei Tiefpässe die schärfsten Höhen. Vierfache Überabtastung.
/// </summary>
public sealed class DistortionEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "distortion";

    private const int GainIndex = 0;
    private const int DiodeIndex = 1;
    private const int ToneIndex = 2;
    private const int LevelIndex = 3;
    private const int LowsIndex = 4;
    private const int MixIndex = 5;

    private readonly ChannelState[] _channels = [new(), new()];
    private readonly double[] _oversampled = new double[Oversampler4.Factor];
    private double _gain;
    private double _levelGain;
    private double _wetAmount;
    private int _diode;

    /// <summary>Erzeugt die Distortion.</summary>
    public DistortionEffect()
        : base(
        [
            new("gain", new("Distortion", "Verzerrung"), 0, 50, 30, ParameterUnit.Decibels),
            new("diode", new("Diodes", "Dioden"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Silicon", "Silizium"), new("Germanium", "Germanium"), new("LED", "LED")]),
            new("tone", new("Tone", "Klang"), -12, 12, 0, ParameterUnit.Decibels),
            new("level", new("Level", "Pegel"), -24, 12, -6, ParameterUnit.Decibels),
            new("lows", new("Lows", "Tiefen"), 0, 100, 60, ParameterUnit.Percent),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Frequenz des Hochpasses vor der Verzerrung für „Tiefen“ in Prozent (100 % = 40 Hz, 0 % = 400 Hz).</summary>
    public static double PreHighPassHertz(double lowsPercent) => 40.0 * Math.Pow(10.0, 1.0 - (Math.Clamp(lowsPercent, 0.0, 100.0) / 100.0));

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        foreach (ChannelState channel in _channels)
        {
            channel.Oversampler.Configure(sampleRate);
            channel.DcBlocker.Prepare(sampleRate);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _gain = AudioMath.DecibelsToGain(GetParameter(GainIndex));
        _levelGain = AudioMath.DecibelsToGain(GetParameter(LevelIndex));
        _wetAmount = GetParameter(MixIndex) / 100.0;
        _diode = Math.Clamp(ChoiceParameter(DiodeIndex), 0, 2);
        double highPassHertz = PreHighPassHertz(GetParameter(LowsIndex));
        foreach (ChannelState channel in _channels)
        {
            channel.PreHighPass.Configure(BiquadFilterType.HighPass, highPassHertz, 0.707, SampleRate);
            channel.FirstLowPass.Configure(BiquadFilterType.LowPass, 6_500.0, 0.707, SampleRate);
            channel.SecondLowPass.Configure(BiquadFilterType.LowPass, 9_000.0, 0.6, SampleRate);
            channel.Tone.Configure(BiquadFilterType.HighShelf, 1_500.0, 0.6, SampleRate, GetParameter(ToneIndex));
        }
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        foreach (ChannelState channel in _channels)
        {
            channel.Reset();
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        processChannel(leftChannel, _channels[0]);
        processChannel(rightChannel, _channels[1]);
    }

    private void processChannel(Span<float> channelSamples, ChannelState channel)
    {
        Span<double> oversampled = _oversampled;
        for (int frameIndex = 0; frameIndex < channelSamples.Length; frameIndex++)
        {
            double drySample = channelSamples[frameIndex];
            channel.Oversampler.Upsample(channel.PreHighPass.Process(drySample) * _gain, oversampled);
            for (int index = 0; index < Oversampler4.Factor; index++)
            {
                oversampled[index] = GuitarShapes.Distortion(oversampled[index], _diode);
            }

            double wetSample = channel.Oversampler.Downsample(oversampled) * 0.8;
            wetSample = channel.DcBlocker.Process(channel.Tone.Process(channel.SecondLowPass.Process(channel.FirstLowPass.Process(wetSample))));
            channelSamples[frameIndex] = (float)(((drySample * (1.0 - _wetAmount)) + (wetSample * _wetAmount)) * _levelGain);
        }
    }

    /// <summary>Filter und Zustand eines Kanals.</summary>
    private sealed class ChannelState
    {
        public Oversampler4 Oversampler { get; } = new();

        public BiquadFilter PreHighPass { get; } = new();

        public BiquadFilter FirstLowPass { get; } = new();

        public BiquadFilter SecondLowPass { get; } = new();

        public BiquadFilter Tone { get; } = new();

        public DcBlocker DcBlocker { get; } = new();

        public void Reset()
        {
            Oversampler.Reset();
            PreHighPass.Reset();
            FirstLowPass.Reset();
            SecondLowPass.Reset();
            Tone.Reset();
            DcBlocker.Reset();
        }
    }
}
