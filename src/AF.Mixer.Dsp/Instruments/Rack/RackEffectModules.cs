namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Wavefolder: verstärkt das Signal und faltet es weich (Sinus-Kennlinie) zurück – je mehr „Falten“, desto mehr
/// Obertöne. „Symmetrie“ verschiebt den Arbeitspunkt (gerade Obertöne). Die CV addiert sich zum Falten (10 V = voller Weg).
/// </summary>
public sealed class RackWavefolderProcessor : RackModuleProcessor
{
    private readonly int _fold;
    private readonly int _symmetry;
    private readonly int _audioInput;
    private readonly int _foldInput;
    private double _dcInput;
    private double _dcOutput;
    private double _dcCoefficient;

    /// <summary>Erzeugt das Modul.</summary>
    public RackWavefolderProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _fold = ParameterIndex("fold");
        _symmetry = ParameterIndex("symmetry");
        _audioInput = InputIndex("audio");
        _foldInput = InputIndex("fold");
    }

    /// <summary>Aktuelle Faltung 0 bis 1 (für das LCD).</summary>
    public double CurrentFold => Parameter(_fold);

    /// <summary>Kennlinie des Folders (Eingang etwa ±1 → Ausgang ±1).</summary>
    public static double Transfer(double input, double fold, double symmetry)
    {
        double gain = 1.0 + (Math.Clamp(fold, 0.0, 1.0) * 7.0);
        return Math.Sin(Math.PI * 0.5 * ((input * gain) + symmetry));
    }

    /// <inheritdoc />
    public override void Reset()
    {
        _dcInput = 0.0;
        _dcOutput = 0.0;
    }

    /// <inheritdoc />
    protected override void OnPrepare() => _dcCoefficient = Math.Exp(-2.0 * Math.PI * 10.0 / Context.SampleRate);

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] audio = inputs.Buffers[_audioInput];
        double[] foldCv = inputs.Buffers[_foldInput];
        double[] output = Outputs[0];
        double fold = Parameter(_fold);
        double symmetry = Parameter(_symmetry);
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double folded = Transfer(audio[sampleIndex] / RackVolts.AudioPeak, fold + (foldCv[sampleIndex] / RackVolts.GateHigh), symmetry);

            // Die Symmetrie erzeugt Gleichspannung – ein Hochpass bei 10 Hz entfernt sie.
            double filtered = folded - _dcInput + (_dcCoefficient * _dcOutput);
            _dcInput = folded;
            _dcOutput = AudioMath.FlushTiny(filtered);
            output[sampleIndex] = filtered * RackVolts.AudioPeak;
        }
    }
}

/// <summary>Ringmodulator: Produkt zweier Signale (5 V × 5 V ergeben 5 V) – Summen- und Differenztöne, metallisch.</summary>
public sealed class RackRingModulatorProcessor : RackModuleProcessor
{
    private readonly int _xInput;
    private readonly int _yInput;

    /// <summary>Erzeugt das Modul.</summary>
    public RackRingModulatorProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _xInput = InputIndex("x");
        _yInput = InputIndex("y");
    }

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] x = inputs.Buffers[_xInput];
        double[] y = inputs.Buffers[_yInput];
        double[] output = Outputs[0];
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            output[sampleIndex] = RackVolts.Saturate(x[sampleIndex] * y[sampleIndex] / RackVolts.AudioPeak);
        }
    }
}

/// <summary>
/// Delay bis 2 s mit Rückkopplung und Mischung, Zeit in ms oder – mit „Takt“ – als Notenwert zum Songtempo. Die Zeit
/// gleitet (kein Knacksen beim Drehen), die Rückkopplung ist weich begrenzt und leicht bedämpft (analoges Echo).
/// </summary>
public sealed class RackDelayProcessor : RackModuleProcessor
{
    /// <summary>Notenwerte im Takt-Betrieb in Schlägen.</summary>
    public static readonly double[] SyncedBeats = [0.125, 1.0 / 6.0, 0.25, 1.0 / 3.0, 0.375, 0.5, 2.0 / 3.0, 0.75, 1.0, 1.5, 2.0];

    /// <summary>Beschriftung der Notenwerte.</summary>
    public static readonly string[] SyncedLabels = ["1/32", "1/16T", "1/16", "1/8T", "1/16.", "1/8", "1/4T", "1/8.", "1/4", "1/4.", "1/2"];

    private const double MaximumSeconds = 2.0;

    private readonly int _time;
    private readonly int _feedback;
    private readonly int _mix;
    private readonly int _sync;
    private readonly int _audioInput;
    private readonly int _timeInput;
    private float[] _buffer = new float[2];
    private int _writeIndex;
    private double _currentDelaySamples = 1.0;
    private double _dampingState;
    private double _currentTimeMilliseconds;

    /// <summary>Erzeugt das Modul.</summary>
    public RackDelayProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _time = ParameterIndex("time");
        _feedback = ParameterIndex("feedback");
        _mix = ParameterIndex("mix");
        _sync = ParameterIndex("sync");
        _audioInput = InputIndex("audio");
        _timeInput = InputIndex("time");
    }

    /// <summary>Aktuelle Verzögerung in ms (für das LCD).</summary>
    public double CurrentTimeMilliseconds => Volatile.Read(ref _currentTimeMilliseconds);

    /// <summary>Notenwert-Index zum Drehweg des Zeit-Reglers.</summary>
    public static int SyncedIndex(RackParameterDescriptor time, double value)
    {
        ArgumentNullException.ThrowIfNull(time);
        return (int)Math.Round(time.ToNormalized(value) * (SyncedBeats.Length - 1));
    }

    /// <inheritdoc />
    public override void Reset()
    {
        Array.Clear(_buffer);
        _writeIndex = 0;
        _dampingState = 0.0;
    }

    /// <inheritdoc />
    protected override void OnPrepare()
    {
        int length = 1;
        while (length < (int)((MaximumSeconds * Context.SampleRate) + 4))
        {
            length <<= 1;
        }

        _buffer = new float[length];
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] audio = inputs.Buffers[_audioInput];
        double[] timeCv = inputs.Buffers[_timeInput];
        double[] output = Outputs[0];
        double sampleRate = Context.SampleRate;
        double milliseconds = Parameter(_sync) >= 0.5
            ? SyncedBeats[SyncedIndex(Descriptor.Parameters[_time], Parameter(_time))] * 60_000.0 / Context.Tempo
            : Parameter(_time);
        double feedback = Parameter(_feedback);
        double mix = Parameter(_mix);
        int mask = _buffer.Length - 1;
        double glide = 1.0 - Math.Exp(-1.0 / (0.05 * sampleRate));
        double damping = 1.0 - Math.Exp(-2.0 * Math.PI * 6_000.0 / sampleRate);
        double maximumDelay = (MaximumSeconds * sampleRate) - 2.0;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double targetSamples = Math.Clamp(milliseconds * 0.001 * sampleRate * AudioMath.FastExp2(timeCv[sampleIndex] * 0.2), 1.0, maximumDelay);
            _currentDelaySamples += (targetSamples - _currentDelaySamples) * glide;
            double readPosition = _writeIndex - _currentDelaySamples;
            int readIndex = (int)Math.Floor(readPosition);
            double fraction = readPosition - readIndex;
            double first = _buffer[readIndex & mask];
            double second = _buffer[(readIndex + 1) & mask];
            double delayed = first + ((second - first) * fraction);

            _dampingState += (delayed - _dampingState) * damping;
            double input = audio[sampleIndex];
            double written = AudioMath.SoftKnee(input + (_dampingState * feedback), RackVolts.SaturationKnee, RackVolts.SaturationCeiling);
            _buffer[_writeIndex & mask] = (float)AudioMath.FlushTiny(written);
            _writeIndex = (_writeIndex + 1) & mask;
            output[sampleIndex] = input + ((delayed - input) * mix);
        }

        Volatile.Write(ref _currentTimeMilliseconds, _currentDelaySamples / sampleRate * 1_000.0);
    }
}
