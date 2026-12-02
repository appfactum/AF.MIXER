using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Art eines Filters von AF Wave.</summary>
public enum WaveFilterType
{
    /// <summary>Ladder 24 dB (aus AF Mono).</summary>
    Ladder24,

    /// <summary>Ladder 12 dB.</summary>
    Ladder12,

    /// <summary>MS (resonanter Hochpass und Tiefpass, bissig).</summary>
    Ms,

    /// <summary>Curtis 24 dB (glatt).</summary>
    Curtis,

    /// <summary>Multimode 12 dB: stufenlos Tiefpass → Bandpass → Hochpass → Kerbe.</summary>
    Multimode,

    /// <summary>Kammfilter mit positiver Rückkopplung.</summary>
    CombPlus,

    /// <summary>Kammfilter mit negativer Rückkopplung.</summary>
    CombMinus,

    /// <summary>Formantfilter: Vokale A–E–I–O–U stufenlos.</summary>
    Formant,

    /// <summary>Disperser: Allpass-Kette (Laser, Pfeifen).</summary>
    Disperser,

    /// <summary>Phaser-Filter: Kerben aus Allpässen mit Rückkopplung.</summary>
    Phaser,
}

/// <summary>Verschaltung der beiden Filter.</summary>
public enum WaveFilterRouting
{
    /// <summary>Hintereinander.</summary>
    Serial,

    /// <summary>Nebeneinander (Summe).</summary>
    Parallel,

    /// <summary>Stereo-Paar: Filter 1 links, Filter 2 rechts.</summary>
    Stereo,
}

/// <summary>Einstellungen eines Filters.</summary>
public sealed class WaveFilterSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Art.</summary>
    public WaveFilterType Type { get; set; } = WaveFilterType.Ladder24;

    /// <summary>Grenzfrequenz in Hz (20 … 20 000).</summary>
    public double CutoffHz { get; set; } = 20_000.0;

    /// <summary>Resonanz 0 … 1.</summary>
    public double Resonance { get; set; } = 0.1;

    /// <summary>Drive 1 … 8.</summary>
    public double Drive { get; set; } = 1.0;

    /// <summary>Übergang 0 … 3 (Multimode: Tiefpass, Bandpass, Hochpass, Kerbe; Formant: Vokalverschiebung).</summary>
    public double Morph { get; set; }

    /// <summary>Tastaturverfolgung 0 … 1 (1 = eine Oktave je Oktave).</summary>
    public double KeyTracking { get; set; }

    /// <summary>Hüllkurve für die Frequenz (0 … 3 = Hüllkurve 1 … 4).</summary>
    public int EnvelopeIndex { get; set; } = 1;

    /// <summary>Hub der Hüllkurve in Oktaven (−8 … +8).</summary>
    public double EnvelopeOctaves { get; set; }

    /// <summary>Anschlag auf die Frequenz in Oktaven (−4 … +4).</summary>
    public double VelocityOctaves { get; set; }

    /// <summary>Mischung trocken/gefiltert 0 … 1.</summary>
    public double Mix { get; set; } = 1.0;

    /// <summary>Kopie.</summary>
    public WaveFilterSettings Clone() => (WaveFilterSettings)MemberwiseClone();

    internal void Normalize()
    {
        if (!Enum.IsDefined(Type))
        {
            Type = WaveFilterType.Ladder24;
        }

        CutoffHz = WaveParameters.Clamp(CutoffHz, 20.0, 20_000.0, 20_000.0);
        Resonance = WaveParameters.Clamp(Resonance, 0.0, 1.0, 0.1);
        Drive = WaveParameters.Clamp(Drive, 1.0, 8.0, 1.0);
        Morph = WaveParameters.Clamp(Morph, 0.0, 3.0, 0.0);
        KeyTracking = WaveParameters.Clamp(KeyTracking, 0.0, 1.0, 0.0);
        EnvelopeIndex = Math.Clamp(EnvelopeIndex, 0, WaveParameters.EnvelopeCount - 1);
        EnvelopeOctaves = WaveParameters.Clamp(EnvelopeOctaves, -8.0, 8.0, 0.0);
        VelocityOctaves = WaveParameters.Clamp(VelocityOctaves, -4.0, 4.0, 0.0);
        Mix = WaveParameters.Clamp(Mix, 0.0, 1.0, 1.0);
    }
}

/// <summary>
/// Ein Filter-Platz einer Stimme (zwei Kanäle). Die analogen Arten nutzen die Filterkerne von AF Mono, die digitalen
/// sind hier umgesetzt. Läuft im Echtzeit-Thread ohne Allokation; die Frequenz wird je Sample logarithmisch
/// zwischen Abschnittsanfang und -ende geführt.
/// </summary>
internal sealed class WaveFilterUnit
{
    private readonly Channel _left = new();
    private readonly Channel _right = new();
    private WaveFilterType _type = (WaveFilterType)(-1);

    public void Prepare(double sampleRate)
    {
        _left.Prepare(sampleRate);
        _right.Prepare(sampleRate);
    }

    public void Reset()
    {
        _left.Reset();
        _right.Reset();
    }

    /// <summary>Filtert einen Abschnitt in place.</summary>
    public void Process(Span<float> left, Span<float> right, WaveFilterType type, double cutoffStart, double cutoffEnd,
        double resonance, double drive, double morph, double mix)
    {
        if (type != _type)
        {
            _type = type;
            Reset();
        }

        if (!left.IsEmpty)
        {
            _left.Process(left, type, cutoffStart, cutoffEnd, resonance, drive, morph, mix);
        }

        if (!right.IsEmpty)
        {
            _right.Process(right, type, cutoffStart, cutoffEnd, resonance, drive, morph, mix);
        }
    }

    private sealed class Channel
    {
        private readonly NonlinearLadderFilter _ladder = new();
        private readonly MsFilter _ms = new();
        private readonly CurtisFilter _curtis = new();
        private readonly MultimodeFilter _multimode = new();
        private readonly CombCore _comb = new();
        private readonly FormantCore _formant = new();
        private readonly AllpassChainCore _disperser = new(8, isPhaser: false);
        private readonly AllpassChainCore _phaser = new(6, isPhaser: true);

        public void Prepare(double sampleRate)
        {
            _ladder.Prepare(sampleRate);
            _ms.Prepare(sampleRate);
            _curtis.Prepare(sampleRate);
            _multimode.Prepare(sampleRate);
            _comb.Prepare(sampleRate);
            _formant.Prepare(sampleRate);
            _disperser.Prepare(sampleRate);
            _phaser.Prepare(sampleRate);
        }

        public void Reset()
        {
            _ladder.Reset();
            _ms.Reset();
            _curtis.Reset();
            _multimode.Reset();
            _comb.Reset();
            _formant.Reset();
            _disperser.Reset();
            _phaser.Reset();
        }

        public void Process(Span<float> samples, WaveFilterType type, double cutoffStart, double cutoffEnd, double resonance, double drive, double morph, double mix)
        {
            int count = samples.Length;
            double logStart = Math.Log(Math.Clamp(cutoffStart, 16.0, 22_000.0));
            double logEnd = Math.Log(Math.Clamp(cutoffEnd, 16.0, 22_000.0));
            double logStep = count > 1 ? (logEnd - logStart) / count : 0.0;
            float wet = (float)Math.Clamp(mix, 0.0, 1.0);
            float dry = 1f - wet;
            switch (type)
            {
                case WaveFilterType.Ladder24:
                case WaveFilterType.Ladder12:
                    _ladder.Slope = type == WaveFilterType.Ladder12 ? LadderFilterSlope.TwoPole : LadderFilterSlope.FourPole;
                    Run(_ladder, samples, logStart, logStep, resonance, drive, dry, wet);
                    break;
                case WaveFilterType.Ms:
                    _ms.HighPassCutoffHz = 20.0;
                    Run(_ms, samples, logStart, logStep, resonance, drive, dry, wet);
                    break;
                case WaveFilterType.Curtis:
                    Run(_curtis, samples, logStart, logStep, resonance, drive, dry, wet);
                    break;
                case WaveFilterType.Multimode:
                    _multimode.Morph = Math.Clamp(morph, 0.0, 3.0);
                    Run(_multimode, samples, logStart, logStep, resonance, drive, dry, wet);
                    break;
                case WaveFilterType.CombPlus:
                case WaveFilterType.CombMinus:
                    _comb.Process(samples, logStart, logStep, resonance, drive, type == WaveFilterType.CombMinus, dry, wet);
                    break;
                case WaveFilterType.Formant:
                    _formant.Process(samples, logStart, logStep, resonance, drive, morph, dry, wet);
                    break;
                case WaveFilterType.Disperser:
                    _disperser.Process(samples, logStart, logStep, resonance, drive, dry, wet);
                    break;
                case WaveFilterType.Phaser:
                    _phaser.Process(samples, logStart, logStep, resonance, drive, dry, wet);
                    break;
            }
        }

        // Die analogen Kerne sättigen schon bei Pegel 1; AF Wave führt sie mit Reserve (Drive 1 = sauber), damit sie
        // ohne Überabtastung keine Spiegeltöne erzeugen. Drive hebt den Pegel gezielt in die Sättigung.
        private const float AnalogInputScale = 0.35f;

        private static void Run(IMonoFilterCore core, Span<float> samples, double logStart, double logStep, double resonance, double drive, float dry, float wet)
        {
            double logCutoff = logStart;
            bool isSweeping = Math.Abs(logStep) > 1e-9;
            core.SetCutoff(Math.Exp(logCutoff));
            const float outputScale = 1f / AnalogInputScale;
            for (int index = 0; index < samples.Length; index++)
            {
                if (isSweeping && index > 0)
                {
                    logCutoff += logStep;
                    core.SetCutoff(Math.Exp(logCutoff));
                }

                float input = samples[index];
                float filtered = (float)core.Process(input * AnalogInputScale, resonance, drive) * outputScale;
                samples[index] = (input * dry) + (filtered * wet);
            }
        }
    }

    /// <summary>Kammfilter mit Rückkopplung: Grundton der Kerben bzw. Spitzen = Grenzfrequenz.</summary>
    private sealed class CombCore
    {
        private const int Length = 4_096;
        private readonly float[] _buffer = new float[Length];
        private double _sampleRate = 48_000.0;
        private int _write;

        public void Prepare(double sampleRate) => _sampleRate = sampleRate;

        public void Reset()
        {
            Array.Clear(_buffer);
            _write = 0;
        }

        public void Process(Span<float> samples, double logStart, double logStep, double resonance, double drive, bool isNegative, float dry, float wet)
        {
            double feedback = Math.Clamp(resonance, 0.0, 1.0) * 0.97 * (isNegative ? -1.0 : 1.0);
            double logCutoff = logStart;
            float gain = (float)(1.0 - (Math.Abs(feedback) * 0.6));
            for (int index = 0; index < samples.Length; index++)
            {
                double delay = Math.Clamp(_sampleRate / Math.Exp(logCutoff), 2.0, Length - 2.0);
                double readPosition = _write - delay;
                if (readPosition < 0.0)
                {
                    readPosition += Length;
                }

                int first = (int)readPosition;
                double fraction = readPosition - first;
                float delayed = (float)(_buffer[first] + ((_buffer[(first + 1) & (Length - 1)] - _buffer[first]) * fraction));
                float input = samples[index];
                float driven = drive > 1.0 ? (float)AudioMath.FastTanh(input * drive) : input;
                float output = driven + ((float)feedback * delayed);
                _buffer[_write] = (float)AudioMath.FlushTiny(AudioMath.FastTanh(output));
                _write = (_write + 1) & (Length - 1);
                samples[index] = (input * dry) + (output * gain * wet);
                logCutoff += logStep;
            }
        }
    }

    /// <summary>Formantfilter: drei Bandpässe auf den Formanten eines Vokals; die Frequenz wählt den Vokal.</summary>
    private sealed class FormantCore
    {
        // Formanten (Hz) und relative Pegel für A, E, I, O, U (männliche Stimme, nach Peterson/Barney gerundet).
        private static readonly double[,] s_formants =
        {
            { 730, 1_090, 2_440 },
            { 530, 1_840, 2_480 },
            { 270, 2_290, 3_010 },
            { 570, 840, 2_410 },
            { 300, 870, 2_240 },
        };

        private static readonly double[,] s_gains =
        {
            { 1.0, 0.5, 0.25 },
            { 1.0, 0.4, 0.3 },
            { 1.0, 0.25, 0.2 },
            { 1.0, 0.6, 0.2 },
            { 1.0, 0.35, 0.12 },
        };

        private readonly StateVariable[] _bands = [new(), new(), new()];
        private double _sampleRate = 48_000.0;

        public void Prepare(double sampleRate) => _sampleRate = sampleRate;

        public void Reset()
        {
            foreach (StateVariable band in _bands)
            {
                band.Reset();
            }
        }

        public void Process(Span<float> samples, double logStart, double logStep, double resonance, double drive, double morph, float dry, float wet)
        {
            double q = 4.0 + (resonance * 16.0);
            double logCutoff = logStart;
            int count = samples.Length;
            for (int index = 0; index < count; index++)
            {
                if ((index & 7) == 0)
                {
                    // Frequenz 80 Hz … 16 kHz wählt den Vokal A → E → I → O → U; „Übergang“ verschiebt alle Formanten.
                    double vowel = Math.Clamp((logCutoff - Math.Log(80.0)) / Math.Log(200.0) * 4.0, 0.0, 4.0);
                    int lower = Math.Min((int)vowel, 3);
                    double fraction = vowel - lower;
                    double shift = Math.Pow(2.0, (morph - 1.5) / 1.5);
                    for (int band = 0; band < 3; band++)
                    {
                        double frequency = (s_formants[lower, band] + ((s_formants[lower + 1, band] - s_formants[lower, band]) * fraction)) * shift;
                        double gain = s_gains[lower, band] + ((s_gains[lower + 1, band] - s_gains[lower, band]) * fraction);
                        _bands[band].Set(frequency, q, _sampleRate, gain);
                    }
                }

                float input = samples[index];
                double driven = drive > 1.0 ? AudioMath.FastTanh(input * drive) : input;
                double output = 0.0;
                foreach (StateVariable band in _bands)
                {
                    output += band.BandPass(driven);
                }

                samples[index] = (input * dry) + ((float)(output * 1.8) * wet);
                logCutoff += logStep;
            }
        }
    }

    /// <summary>Allpass-Kette: als Disperser (nur Allpässe) oder Phaser (gemischt mit dem Eingang, mit Rückkopplung).</summary>
    private sealed class AllpassChainCore
    {
        private readonly StateVariable[] _stages;
        private readonly bool _isPhaser;
        private double _sampleRate = 48_000.0;
        private double _feedback;

        public AllpassChainCore(int stageCount, bool isPhaser)
        {
            _stages = [.. Enumerable.Range(0, stageCount).Select(_ => new StateVariable())];
            _isPhaser = isPhaser;
        }

        public void Prepare(double sampleRate) => _sampleRate = sampleRate;

        public void Reset()
        {
            foreach (StateVariable stage in _stages)
            {
                stage.Reset();
            }

            _feedback = 0.0;
        }

        public void Process(Span<float> samples, double logStart, double logStep, double resonance, double drive, float dry, float wet)
        {
            double q = _isPhaser ? 0.5 : 0.5 + (resonance * 6.0);
            double feedbackAmount = _isPhaser ? Math.Clamp(resonance, 0.0, 1.0) * 0.85 : 0.0;
            double logCutoff = logStart;
            for (int index = 0; index < samples.Length; index++)
            {
                if ((index & 3) == 0)
                {
                    double cutoff = Math.Exp(logCutoff);
                    for (int stage = 0; stage < _stages.Length; stage++)
                    {
                        // Phaser: Stufen leicht gespreizt für breitere Kerben.
                        double spread = _isPhaser ? Math.Pow(1.4, stage - (_stages.Length / 2.0)) : 1.0;
                        _stages[stage].Set(cutoff * spread, q, _sampleRate, 1.0);
                    }
                }

                float input = samples[index];
                double signal = (drive > 1.0 ? AudioMath.FastTanh(input * drive) : input) + (_feedback * feedbackAmount);
                foreach (StateVariable stage in _stages)
                {
                    signal = stage.AllPass(signal);
                }

                _feedback = AudioMath.FlushTiny(Math.Clamp(signal, -4.0, 4.0));
                double output = _isPhaser ? 0.5 * (input + signal) : signal;
                samples[index] = (input * dry) + ((float)output * wet);
                logCutoff += logStep;
            }
        }
    }

    /// <summary>Zustandsvariablen-Filter (TPT) für Bandpass und Allpass.</summary>
    private sealed class StateVariable
    {
        private double _g;
        private double _k = 1.0;
        private double _a1;
        private double _a2;
        private double _a3;
        private double _gain = 1.0;
        private double _state1;
        private double _state2;

        public void Reset()
        {
            _state1 = 0.0;
            _state2 = 0.0;
        }

        public void Set(double frequency, double q, double sampleRate, double gain)
        {
            _g = FilterMath.WarpedGain(frequency, sampleRate);
            _k = 1.0 / Math.Max(0.05, q);
            _a1 = 1.0 / (1.0 + (_g * (_g + _k)));
            _a2 = _g * _a1;
            _a3 = _g * _a2;
            _gain = gain;
        }

        public double BandPass(double input)
        {
            (double band, _) = Tick(input);
            return band * _k * _gain;
        }

        public double AllPass(double input)
        {
            (double band, double low) = Tick(input);
            double high = input - (_k * band) - low;
            return low - (_k * band) + high;
        }

        private (double Band, double Low) Tick(double input)
        {
            double v3 = input - _state2;
            double v1 = (_a1 * _state1) + (_a2 * v3);
            double v2 = _state2 + (_a2 * _state1) + (_a3 * v3);
            _state1 = AudioMath.FlushTiny((2.0 * v1) - _state1);
            _state2 = AudioMath.FlushTiny((2.0 * v2) - _state2);
            return (v1, v2);
        }
    }
}
