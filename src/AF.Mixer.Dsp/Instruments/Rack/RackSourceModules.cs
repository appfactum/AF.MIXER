using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Spannungsgesteuerter Oszillator mit Sinus, Dreieck, Sägezahn und Puls (±5 V; Sägezahn und Puls PolyBLEP-geglättet,
/// das Dreieck fällt mit 12 dB je Oktave ab und bleibt bei zweifacher Überabtastung sauber). Tonhöhe 1 V/Okt (ohne Kabel
/// vom MIDI-Modul), Oktave, Feinstimmung, exponentielle FM und Pulsbreite. Der Puls läuft gleichphasig zum Sägezahn
/// (beide fallen am Periodenende), damit sich ihre Grundtöne beim Mischen verstärken statt auslöschen. Jeder Oszillator
/// beginnt mit einer anderen Phase.
/// </summary>
public sealed class RackVcoProcessor : RackModuleProcessor
{
    private const double MinimumFrequencyHz = 0.5;
    private const double PulseWidthPerVolt = 0.08;

    private readonly int _octave;
    private readonly int _fine;
    private readonly int _fmAmount;
    private readonly int _pulseWidth;
    private readonly int _pitchInput;
    private readonly int _fmInput;
    private readonly int _pulseWidthInput;
    private readonly int _sineOutput;
    private readonly int _triangleOutput;
    private readonly int _sawOutput;
    private readonly int _pulseOutput;
    private double _phase;
    private double _frequency;

    /// <summary>Erzeugt das Modul.</summary>
    public RackVcoProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _octave = ParameterIndex("octave");
        _fine = ParameterIndex("fine");
        _fmAmount = ParameterIndex("fm");
        _pulseWidth = ParameterIndex("pulseWidth");
        _pitchInput = InputIndex("pitch");
        _fmInput = InputIndex("fm");
        _pulseWidthInput = InputIndex("pulseWidth");
        _sineOutput = OutputIndex("sine");
        _triangleOutput = OutputIndex("triangle");
        _sawOutput = OutputIndex("saw");
        _pulseOutput = OutputIndex("pulse");
    }

    /// <summary>Aktuelle Frequenz (für das LCD).</summary>
    public double CurrentFrequencyHz => Volatile.Read(ref _frequency);

    /// <inheritdoc />
    public override void Reset() => _phase = (ModuleId * 0.618_033_988_749_895) % 1.0;

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] pitch = inputs.Buffers[_pitchInput];
        double[] fm = inputs.Buffers[_fmInput];
        double[] pulseWidthCv = inputs.Buffers[_pulseWidthInput];
        double[] sine = Outputs[_sineOutput];
        double[] triangle = Outputs[_triangleOutput];
        double[] saw = Outputs[_sawOutput];
        double[] pulse = Outputs[_pulseOutput];
        double offset = Parameter(_octave) + (Parameter(_fine) / 12.0);
        double fmAmount = Parameter(_fmAmount);
        double pulseWidthKnob = Parameter(_pulseWidth);
        double sampleRate = Context.SampleRate;
        double maximumFrequency = sampleRate * AnalogOscillator.MaximumPhaseIncrement;
        double phase = _phase;
        double frequency = _frequency;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            frequency = Math.Clamp(RackVolts.ToFrequency(pitch[sampleIndex] + offset + (fmAmount * fm[sampleIndex])), MinimumFrequencyHz, maximumFrequency);
            double increment = frequency / sampleRate;
            double pulseWidth = Math.Clamp(pulseWidthKnob + (pulseWidthCv[sampleIndex] * PulseWidthPerVolt), 0.05, 0.95);
            double rise = 1.0 - pulseWidth;

            sine[sampleIndex] = Math.Sin(2.0 * Math.PI * phase) * RackVolts.AudioPeak;

            // Dreieck gleichphasig zum Sinus: 0 bei Phase 0, Spitze bei 0,25.
            double shifted = phase + 0.25;
            shifted -= Math.Floor(shifted);
            triangle[sampleIndex] = (1.0 - (4.0 * Math.Abs(shifted - 0.5))) * RackVolts.AudioPeak;
            double sawValue = (2.0 * phase) - 1.0 - polyBlep(phase, increment);
            double pulseValue = phase < rise ? -1.0 : 1.0;
            pulseValue -= polyBlep(phase, increment);
            double fromRise = phase - rise;
            pulseValue += polyBlep(fromRise < 0.0 ? fromRise + 1.0 : fromRise, increment);
            saw[sampleIndex] = sawValue * RackVolts.AudioPeak;
            pulse[sampleIndex] = pulseValue * RackVolts.AudioPeak;

            phase += increment;
            if (phase >= 1.0)
            {
                phase -= 1.0;
            }
        }

        _phase = phase;
        Volatile.Write(ref _frequency, frequency);
    }

    // Korrektur eines Sprungs um −2 an der Phase 0 (PolyBLEP zweiter Ordnung).
    private static double polyBlep(double phase, double increment)
    {
        if (phase < increment)
        {
            double position = phase / increment;
            return position + position - (position * position) - 1.0;
        }

        if (phase > 1.0 - increment)
        {
            double position = (phase - 1.0) / increment;
            return (position * position) + position + position + 1.0;
        }

        return 0.0;
    }
}

/// <summary>Rauschgenerator: weißes, rosa und rotes Rauschen (etwa ±5 V).</summary>
public sealed class RackNoiseProcessor : RackModuleProcessor
{
    private ColoredNoise _white = new(1);
    private ColoredNoise _pink = new(2);
    private ColoredNoise _red = new(3);
    private readonly int _whiteOutput;
    private readonly int _pinkOutput;
    private readonly int _redOutput;

    /// <summary>Erzeugt das Modul.</summary>
    public RackNoiseProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _whiteOutput = OutputIndex("white");
        _pinkOutput = OutputIndex("pink");
        _redOutput = OutputIndex("red");
    }

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    protected override void OnPrepare()
    {
        // Je Modul ein eigener, wiederholbarer Zufall (gleicher Patch = gleiches Rauschen).
        uint seed = ((uint)ModuleId + 1u) * 2_654_435_761u;
        _white = new ColoredNoise(seed + 1) { Color = NoiseColor.White };
        _pink = new ColoredNoise(seed + 2) { Color = NoiseColor.Pink };
        _red = new ColoredNoise(seed + 3) { Color = NoiseColor.Red };
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] white = Outputs[_whiteOutput];
        double[] pink = Outputs[_pinkOutput];
        double[] red = Outputs[_redOutput];
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            white[sampleIndex] = RackVolts.Saturate(_white.Next() * RackVolts.AudioPeak * 0.6);
            pink[sampleIndex] = RackVolts.Saturate(_pink.Next() * RackVolts.AudioPeak);
            red[sampleIndex] = RackVolts.Saturate(_red.Next() * RackVolts.AudioPeak);
        }
    }
}

/// <summary>
/// Gemeinsame Grundlage der Filter: Grenzfrequenz mit zwei CV-Eingängen (in Oktaven je Volt, CV1 ohne Kabel vom MIDI-Modul
/// für die Tastaturverfolgung), Resonanz, Eingangspegel ±5 V → ±1.
/// </summary>
public abstract class RackFilterProcessor : RackModuleProcessor
{
    private readonly int _cutoff;
    private readonly int _resonance;
    private readonly int _cv1Amount;
    private readonly int _cv2Amount;
    private readonly int _audioInput;
    private readonly int _cv1Input;
    private readonly int _cv2Input;
    private double _currentCutoff = 1_000.0;

    /// <summary>Erzeugt das Filter.</summary>
    protected RackFilterProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _cutoff = ParameterIndex("cutoff");
        _resonance = ParameterIndex("resonance");
        _cv1Amount = ParameterIndex("cv1");
        _cv2Amount = ParameterIndex("cv2");
        _audioInput = InputIndex("audio");
        _cv1Input = InputIndex("cv1");
        _cv2Input = InputIndex("cv2");
    }

    /// <summary>Aktuelle Grenzfrequenz (mit Modulation, für das LCD).</summary>
    public double CurrentCutoffHz => Volatile.Read(ref _currentCutoff);

    /// <summary>Aktuelle Resonanz 0 bis 1 (für das LCD).</summary>
    public double CurrentResonance => Parameter(_resonance);

    /// <inheritdoc />
    public sealed override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] audio = inputs.Buffers[_audioInput];
        double[] cv1 = inputs.Buffers[_cv1Input];
        double[] cv2 = inputs.Buffers[_cv2Input];
        double[] output = Outputs[0];
        double cutoff = Parameter(_cutoff);
        double resonance = Parameter(_resonance);
        double cv1Amount = Parameter(_cv1Amount);
        double cv2Amount = Parameter(_cv2Amount);
        double maximumCutoff = Math.Min(20_000.0, Context.SampleRate * 0.45);
        double current = cutoff;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            current = Math.Clamp(cutoff * AudioMath.FastExp2((cv1[sampleIndex] * cv1Amount) + (cv2[sampleIndex] * cv2Amount)), 10.0, maximumCutoff);
            double filtered = Filter(audio[sampleIndex] / RackVolts.AudioPeak, current, resonance);
            output[sampleIndex] = RackVolts.Saturate(filtered * RackVolts.AudioPeak);
        }

        Volatile.Write(ref _currentCutoff, current);
    }

    /// <summary>Filtert ein Sample (Eingang etwa ±1).</summary>
    protected abstract double Filter(double input, double cutoffHz, double resonance);
}

/// <summary>
/// Ladder-Tiefpass mit 24 dB/Oktave (nichtlineares Transistor-Leiterfilter von AF Mono): warmer Drive (Übersteuern macht
/// dichter und lauter, Pegelausgleich nur über die vierte Wurzel) und Ausgleich des Bassverlusts bei Resonanz.
/// </summary>
public sealed class RackLadderFilterProcessor : RackFilterProcessor
{
    private readonly NonlinearLadderFilter _filter = new() { IsWarmDrive = true };
    private readonly int _drive;
    private double _driveValue = 1.0;

    /// <summary>Erzeugt das Modul.</summary>
    public RackLadderFilterProcessor(RackModuleDescriptor descriptor)
        : base(descriptor) => _drive = ParameterIndex("drive");

    /// <inheritdoc />
    public override void Reset() => _filter.Reset();

    /// <inheritdoc />
    protected override void OnPrepare() => _filter.Prepare(Context.SampleRate);

    /// <inheritdoc />
    protected override void OnBlockStart() => _driveValue = 1.0 + (Parameter(_drive) * 4.0);

    /// <inheritdoc />
    protected override double Filter(double input, double cutoffHz, double resonance)
    {
        _filter.SetCutoff(cutoffHz);
        return _filter.Process(input, resonance, _driveValue);
    }
}

/// <summary>Multimode-Filter mit 12 dB/Oktave (State Variable), stufenlos Tiefpass → Bandpass → Hochpass → Kerbe.</summary>
public sealed class RackMultimodeFilterProcessor : RackFilterProcessor
{
    private readonly MultimodeFilter _filter = new();
    private readonly int _mode;

    /// <summary>Erzeugt das Modul.</summary>
    public RackMultimodeFilterProcessor(RackModuleDescriptor descriptor)
        : base(descriptor) => _mode = ParameterIndex("mode");

    /// <summary>Aktuelle Form 0 bis 3 (für das LCD).</summary>
    public double CurrentMode => Parameter(_mode);

    /// <inheritdoc />
    public override void Reset() => _filter.Reset();

    /// <inheritdoc />
    protected override void OnPrepare() => _filter.Prepare(Context.SampleRate);

    /// <inheritdoc />
    protected override void OnBlockStart() => _filter.Morph = Parameter(_mode);

    /// <inheritdoc />
    protected override double Filter(double input, double cutoffHz, double resonance)
    {
        _filter.SetCutoff(cutoffHz);
        return _filter.Process(input, resonance, 1.0);
    }
}

/// <summary>Spannungsgesteuerter Verstärker: Verstärkung = Grundpegel + CV/10 V (0 bis 1), weich gesättigt.</summary>
public sealed class RackVcaProcessor : RackModuleProcessor
{
    private readonly int _level;
    private readonly int _audioInput;
    private readonly int _cvInput;

    /// <summary>Erzeugt das Modul.</summary>
    public RackVcaProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _level = ParameterIndex("level");
        _audioInput = InputIndex("audio");
        _cvInput = InputIndex("cv");
    }

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] audio = inputs.Buffers[_audioInput];
        double[] cv = inputs.Buffers[_cvInput];
        double[] output = Outputs[0];
        double level = Parameter(_level);
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double gain = Math.Clamp(level + (cv[sampleIndex] / RackVolts.GateHigh), 0.0, 1.0);
            output[sampleIndex] = RackVolts.Saturate(audio[sampleIndex] * gain);
        }
    }
}

/// <summary>Mischer mit vier Eingängen: summiert die Pegel ohne Normierung (analog), weich gesättigt; dazu die Summe invertiert.</summary>
public sealed class RackMixerProcessor : RackModuleProcessor
{
    private readonly int[] _levels;
    private readonly int[] _inputs;
    private readonly double[] _inputPeaks = new double[4];

    /// <summary>Erzeugt das Modul.</summary>
    public RackMixerProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _levels = [ParameterIndex("level1"), ParameterIndex("level2"), ParameterIndex("level3"), ParameterIndex("level4")];
        _inputs = [InputIndex("in1"), InputIndex("in2"), InputIndex("in3"), InputIndex("in4")];
    }

    /// <summary>Pegel je Kanal nach dem Regler (Spitze in Volt, für das LCD).</summary>
    public double InputPeak(int channel) => Volatile.Read(ref _inputPeaks[channel]);

    /// <inheritdoc />
    public override void Reset() => Array.Clear(_inputPeaks);

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] sum = Outputs[0];
        double[] inverted = Outputs[1];
        double level1 = Parameter(_levels[0]);
        double level2 = Parameter(_levels[1]);
        double level3 = Parameter(_levels[2]);
        double level4 = Parameter(_levels[3]);
        double[] input1 = inputs.Buffers[_inputs[0]];
        double[] input2 = inputs.Buffers[_inputs[1]];
        double[] input3 = inputs.Buffers[_inputs[2]];
        double[] input4 = inputs.Buffers[_inputs[3]];
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double mixed = RackVolts.Saturate((input1[sampleIndex] * level1) + (input2[sampleIndex] * level2) + (input3[sampleIndex] * level3) + (input4[sampleIndex] * level4));
            sum[sampleIndex] = mixed;
            inverted[sampleIndex] = -mixed;
        }

        trackPeak(0, input1, level1, firstSample, endSample);
        trackPeak(1, input2, level2, firstSample, endSample);
        trackPeak(2, input3, level3, firstSample, endSample);
        trackPeak(3, input4, level4, firstSample, endSample);
    }

    // Spitze je Kanal mit langsamem Abfall.
    private void trackPeak(int channel, double[] input, double level, int firstSample, int endSample)
    {
        double peak = _inputPeaks[channel] * 0.995;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            peak = Math.Max(peak, Math.Abs(input[sampleIndex] * level));
        }

        Volatile.Write(ref _inputPeaks[channel], peak);
    }
}

/// <summary>Zwei Abschwächer/Invertierer: Ausgang = Eingang × Regler (−1 bis +1); ohne Kabel liegen 10 V an (Spannungsquelle).</summary>
public sealed class RackAttenuatorProcessor : RackModuleProcessor
{
    private readonly int _amountA;
    private readonly int _amountB;
    private readonly int _inputA;
    private readonly int _inputB;
    private readonly int _outputA;
    private readonly int _outputB;

    /// <summary>Erzeugt das Modul.</summary>
    public RackAttenuatorProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _amountA = ParameterIndex("a");
        _amountB = ParameterIndex("b");
        _inputA = InputIndex("a");
        _inputB = InputIndex("b");
        _outputA = OutputIndex("a");
        _outputB = OutputIndex("b");
    }

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        scale(inputs.Buffers[_inputA], Outputs[_outputA], Parameter(_amountA), firstSample, endSample);
        scale(inputs.Buffers[_inputB], Outputs[_outputB], Parameter(_amountB), firstSample, endSample);
    }

    // Ausgang = Eingang × Faktor.
    private static void scale(double[] input, double[] output, double factor, int firstSample, int endSample)
    {
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            output[sampleIndex] = input[sampleIndex] * factor;
        }
    }
}
