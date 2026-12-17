using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// ADSR-Hüllkurve (0 bis 10 V) mit dem Verlauf eines analogen RC-Glieds (Hüllkurve von AF Mono). Gate ohne Kabel vom
/// MIDI-Modul; eine steigende Flanke am Retrigger-Eingang startet sie bei offenem Gate neu. „Invers“ liefert 0 bis −10 V.
/// </summary>
public sealed class RackEnvelopeProcessor : RackModuleProcessor
{
    private readonly MonoEnvelope _envelope = new();
    private readonly EnvelopeSettings _settings = new() { Curve = 0.85 };
    private readonly int _attack;
    private readonly int _decay;
    private readonly int _sustain;
    private readonly int _release;
    private readonly int _gateInput;
    private readonly int _retriggerInput;
    private readonly int _envelopeOutput;
    private readonly int _invertedOutput;
    private RackGateDetector _gate;
    private RackGateDetector _retrigger;
    private double _level;

    /// <summary>Erzeugt das Modul.</summary>
    public RackEnvelopeProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _attack = ParameterIndex("attack");
        _decay = ParameterIndex("decay");
        _sustain = ParameterIndex("sustain");
        _release = ParameterIndex("release");
        _gateInput = InputIndex("gate");
        _retriggerInput = InputIndex("retrigger");
        _envelopeOutput = OutputIndex("envelope");
        _invertedOutput = OutputIndex("inverted");
    }

    /// <summary>Aktueller Pegel 0 bis 1 (für den laufenden Punkt im LCD).</summary>
    public double CurrentLevel => Volatile.Read(ref _level);

    /// <summary>True, solange das Gate offen ist.</summary>
    public bool IsGateOpen => _gate.IsHigh;

    /// <inheritdoc />
    public override void Reset()
    {
        _envelope.Reset();
        _gate.Reset();
        _retrigger.Reset();
        _level = 0.0;
    }

    /// <inheritdoc />
    protected override void OnPrepare() => _envelope.Prepare(Context.SampleRate);

    /// <inheritdoc />
    protected override void OnBlockStart()
    {
        _settings.AttackMilliseconds = Parameter(_attack);
        _settings.DecayMilliseconds = Parameter(_decay);
        _settings.SustainLevel = Parameter(_sustain);
        _settings.ReleaseMilliseconds = Parameter(_release);
        _envelope.Configure(_settings, 1.0, releaseFollowsDecay: false);
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] gate = inputs.Buffers[_gateInput];
        double[] retrigger = inputs.Buffers[_retriggerInput];
        double[] envelope = Outputs[_envelopeOutput];
        double[] inverted = Outputs[_invertedOutput];
        double level = _level;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            bool wasOpen = _gate.IsHigh;
            if (_gate.Rising(gate[sampleIndex]))
            {
                _envelope.Trigger();
            }
            else if (wasOpen && !_gate.IsHigh)
            {
                _envelope.ReleaseNote();
            }

            if (_retrigger.Rising(retrigger[sampleIndex]) && _gate.IsHigh)
            {
                _envelope.Trigger();
            }

            level = _envelope.NextSample();
            envelope[sampleIndex] = level * RackVolts.GateHigh;
            inverted[sampleIndex] = -level * RackVolts.GateHigh;
        }

        Volatile.Write(ref _level, level);
    }
}

/// <summary>
/// LFO mit Sinus und Puls (±5 V). Rate in Hz oder – mit „Takt“ – als Notenwert zum Songtempo (läuft dann mit dem Lied
/// und beginnt bei Wiedergabestart neu). Rate-CV exponentiell (1 Oktave je Volt), Reset-Eingang setzt die Phase auf null.
/// </summary>
public sealed class RackLfoProcessor : RackModuleProcessor
{
    /// <summary>Notenwerte im Takt-Betrieb (Länge einer Periode in Schlägen), vom langsamsten zum schnellsten.</summary>
    public static readonly double[] SyncedBeats = [16.0, 8.0, 4.0, 2.0, 1.0, 2.0 / 3.0, 0.5, 1.0 / 3.0, 0.25, 1.0 / 6.0, 0.125];

    /// <summary>Beschriftung der Notenwerte.</summary>
    public static readonly string[] SyncedLabels = ["4/1", "2/1", "1/1", "1/2", "1/4", "1/4T", "1/8", "1/8T", "1/16", "1/16T", "1/32"];

    private readonly int _rate;
    private readonly int _sync;
    private readonly int _rateInput;
    private readonly int _resetInput;
    private readonly int _sineOutput;
    private readonly int _pulseOutput;
    private RackGateDetector _reset;
    private double _phase;

    /// <summary>Erzeugt das Modul.</summary>
    public RackLfoProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _rate = ParameterIndex("rate");
        _sync = ParameterIndex("sync");
        _rateInput = InputIndex("rate");
        _resetInput = InputIndex("reset");
        _sineOutput = OutputIndex("sine");
        _pulseOutput = OutputIndex("pulse");
    }

    /// <summary>Phase 0 bis 1 (für das LCD).</summary>
    public double CurrentPhase => Volatile.Read(ref _phase);

    /// <summary>Notenwert-Index zum Drehweg des Rate-Reglers.</summary>
    public static int SyncedIndex(RackParameterDescriptor rate, double value)
    {
        ArgumentNullException.ThrowIfNull(rate);
        return (int)Math.Round(rate.ToNormalized(value) * (SyncedBeats.Length - 1));
    }

    /// <inheritdoc />
    public override void Reset()
    {
        _phase = 0.0;
        _reset.Reset();
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] rateCv = inputs.Buffers[_rateInput];
        double[] reset = inputs.Buffers[_resetInput];
        double[] sine = Outputs[_sineOutput];
        double[] pulse = Outputs[_pulseOutput];
        bool isSynced = Parameter(_sync) >= 0.5;
        double baseRate;
        if (isSynced)
        {
            double beatsPerCycle = SyncedBeats[SyncedIndex(Descriptor.Parameters[_rate], Parameter(_rate))];
            baseRate = Context.Tempo / 60.0 / beatsPerCycle;
            if (Context.IsRestart && firstSample == 0)
            {
                double cycles = Context.BlockStartBeat / beatsPerCycle;
                _phase = cycles - Math.Floor(cycles);
            }
        }
        else
        {
            baseRate = Parameter(_rate);
        }

        double phase = _phase;
        double sampleRate = Context.SampleRate;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            if (_reset.Rising(reset[sampleIndex]))
            {
                phase = 0.0;
            }

            sine[sampleIndex] = Math.Sin(2.0 * Math.PI * phase) * RackVolts.AudioPeak;
            pulse[sampleIndex] = phase < 0.5 ? RackVolts.AudioPeak : -RackVolts.AudioPeak;
            phase += Math.Min(baseRate * AudioMath.FastExp2(rateCv[sampleIndex]), sampleRate * 0.25) / sampleRate;
            phase -= Math.Floor(phase);
        }

        Volatile.Write(ref _phase, phase);
    }
}

/// <summary>
/// Funktionsgenerator nach dem Vorbild von MATHS: ein Trigger startet Anstieg (0 → 10 V) und Abfall; mit „Cycle“ läuft
/// er als LFO. Steckt ein Signal, folgt der Ausgang ihm mit begrenzter Anstiegs- und Abfallzeit (Slew/Portamento).
/// „Kurve“ biegt die Segmente von logarithmisch (−) über linear (0) zu exponentiell (+). „Ende“ gibt am Ende des
/// Abfalls einen Trigger.
/// </summary>
public sealed class RackFunctionProcessor : RackModuleProcessor
{
    private readonly int _rise;
    private readonly int _fall;
    private readonly int _curve;
    private readonly int _cycle;
    private readonly int _signalInput;
    private readonly int _triggerInput;
    private readonly int _output;
    private readonly int _endOutput;
    private RackGateDetector _trigger;
    private int _stage;
    private double _position;
    private double _value;
    private int _endSamples;

    /// <summary>Erzeugt das Modul.</summary>
    public RackFunctionProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _rise = ParameterIndex("rise");
        _fall = ParameterIndex("fall");
        _curve = ParameterIndex("curve");
        _cycle = ParameterIndex("cycle");
        _signalInput = InputIndex("signal");
        _triggerInput = InputIndex("trigger");
        _output = OutputIndex("out");
        _endOutput = OutputIndex("end");
    }

    /// <summary>Aktueller Ausgang 0 bis 1 (für das LCD).</summary>
    public double CurrentLevel => Volatile.Read(ref _value) / RackVolts.GateHigh;

    /// <inheritdoc />
    public override void Reset()
    {
        _trigger.Reset();
        _stage = 0;
        _position = 0.0;
        _value = 0.0;
        _endSamples = 0;
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] signal = inputs.Buffers[_signalInput];
        double[] trigger = inputs.Buffers[_triggerInput];
        double[] output = Outputs[_output];
        double[] endOutput = Outputs[_endOutput];
        bool hasSignal = inputs.IsPatched(_signalInput);
        double sampleRate = Context.SampleRate;
        double riseStep = 1.0 / Math.Max(1.0, Parameter(_rise) * 0.001 * sampleRate);
        double fallStep = 1.0 / Math.Max(1.0, Parameter(_fall) * 0.001 * sampleRate);
        double curve = Parameter(_curve);
        bool isCycling = Parameter(_cycle) >= 0.5;
        int triggerLength = Math.Max(1, (int)(RackVolts.TriggerSeconds * sampleRate));
        double value = _value;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            if (_trigger.Rising(trigger[sampleIndex]) || (_stage == 0 && isCycling && !hasSignal))
            {
                // Neuer Anstieg ab dem aktuellen Wert (kein Sprung).
                _stage = 1;
                _position = shapeInverse(value / RackVolts.GateHigh, curve);
            }

            if (_stage == 1)
            {
                _position += riseStep;
                if (_position >= 1.0)
                {
                    _position = 1.0;
                    _stage = 2;
                }

                value = shape(_position, curve) * RackVolts.GateHigh;
            }
            else if (_stage == 2)
            {
                _position -= fallStep;
                if (_position <= 0.0)
                {
                    _position = 0.0;
                    _stage = 0;
                    _endSamples = triggerLength;
                }

                value = shape(_position, curve) * RackVolts.GateHigh;
            }
            else if (hasSignal)
            {
                // Slew: dem Signal mit der Anstiegs- bzw. Abfallzeit (je 10 V) folgen.
                double target = signal[sampleIndex];
                double difference = target - value;
                double limit = (difference > 0.0 ? riseStep : fallStep) * RackVolts.GateHigh;
                value += Math.Clamp(difference, -limit, limit);
            }

            output[sampleIndex] = value;
            endOutput[sampleIndex] = _endSamples > 0 ? RackVolts.GateHigh : 0.0;
            if (_endSamples > 0)
            {
                _endSamples--;
            }
        }

        Volatile.Write(ref _value, value);
    }

    // Segmentform: Kurve > 0 exponentiell (langsam beginnend), < 0 logarithmisch (schnell beginnend).
    private static double shape(double position, double curve)
    {
        if (curve >= 0.0)
        {
            return Math.Pow(position, 1.0 + (curve * 3.0));
        }

        return 1.0 - Math.Pow(1.0 - position, 1.0 - (curve * 3.0));
    }

    // Umkehrung der Segmentform (Startposition zum aktuellen Wert).
    private static double shapeInverse(double level, double curve)
    {
        double clamped = Math.Clamp(level, 0.0, 1.0);
        if (curve >= 0.0)
        {
            return Math.Pow(clamped, 1.0 / (1.0 + (curve * 3.0)));
        }

        return 1.0 - Math.Pow(1.0 - clamped, 1.0 / (1.0 - (curve * 3.0)));
    }
}
