using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Chorus von AF Poly nach dem Roland Juno-106 (gleiche Schaltung wie Juno-6/60): das Mono-Signal läuft in zwei
/// Eimerketten (MN3009, je 256 Stufen), deren Takt ein gemeinsamer LFO verstimmt – rechts gegenläufig. Jeder Ausgang ist
/// trocken plus eine Kette, so wird der Klang breit und bleibt in der Summe monotauglich.
/// Die Modi folgen Messungen an einem Juno-60 (Andy Harman): I 0,513 Hz und II 0,863 Hz mit Dreieck, beide zwischen
/// 1,66 und 5,35 ms; I+II (beide Knöpfe) 9,75 Hz, fast Sinus, nur 3,3 bis 3,7 ms und auf beiden Kanälen gleich – ein
/// schnelles, flaches Vibrato wie ein Leslie. Nachgebildet sind außerdem:
/// der lineare Takt des Treibers (die Verzögerung ist der Kehrwert des Takts, die Kurve ist daher gebogen),
/// die Filter vor und hinter der Kette (je 12 dB/Oktave), der Halteverlust der Kette bei langsamem Takt (dumpfer bei
/// langer Verzögerung), die weiche Sättigung der Kette und ihr leises Rauschen, das nur bei anliegendem Signal hörbar ist.
/// Das Ensemble nutzt drei um 120° versetzte Verzögerungen mit einer langsamen und einer schnellen Bewegung, wie
/// String-Maschinen.
/// </summary>
internal sealed class PolyChorus
{
    private const double MaximumDelayMilliseconds = 30.0;
    private const double WetCutoffHz = 9_000.0;

    // Eimerkette MN3009: 256 Stufen, Verzögerung = Stufen / (2 · Takt).
    private const double BucketStages = 256.0;
    private const double AntiAliasCutoffHz = 8_000.0;
    private const double HoldLossFactor = 0.35;
    private const double SaturationKnee = 0.7;
    private const double NoiseLevel = 6e-5;
    private const double NoiseGateAttack = 0.01;

    private readonly FractionalDelayLine _left = new();
    private readonly FractionalDelayLine _right = new();
    private double _sampleRate = 48_000.0;
    private double _phase;
    private double _fastPhase;
    private double _wetCoefficient;
    private double _wetLeft;
    private double _wetRight;
    private double _holdLeft;
    private double _holdRight;
    private double _signalEnvelope;
    private double _noiseGateRelease;
    private uint _noiseState = 0x2468_ACE1u;
    private readonly BiquadFilter _preLeft = new();
    private readonly BiquadFilter _preRight = new();
    private readonly BiquadFilter _postLeft = new();
    private readonly BiquadFilter _postRight = new();

    /// <summary>Tempo des LFO je Modus in Hz (Ensemble: langsame Bewegung).</summary>
    public static double RateHz(PolyChorusMode mode) => mode switch
    {
        PolyChorusMode.One => 0.513,
        PolyChorusMode.Two => 0.863,
        PolyChorusMode.Both => 9.75,
        PolyChorusMode.Ensemble => 0.6,
        _ => 0.0,
    };

    /// <summary>Kürzeste und längste Verzögerung der Eimerkette je Juno-Modus in ms.</summary>
    public static (double Minimum, double Maximum) DelayRange(PolyChorusMode mode) => mode switch
    {
        PolyChorusMode.Both => (3.3, 3.7),
        _ => (1.66, 5.35),
    };

    /// <summary>Mittlere Verzögerung und Hub je Modus in ms (auch für das Bild des Effekts).</summary>
    public static (double Center, double Depth) Delay(PolyChorusMode mode)
    {
        if (mode == PolyChorusMode.Ensemble || mode == PolyChorusMode.Off)
        {
            return (6.0, 1.2);
        }

        (double minimum, double maximum) = DelayRange(mode);
        return (0.5 * (minimum + maximum), 0.5 * (maximum - minimum));
    }

    /// <summary>Takt der Eimerkette in Hz für eine Verzögerung in ms.</summary>
    public static double ClockHz(double delayMilliseconds) => BucketStages / (2.0 * delayMilliseconds * 0.001);

    /// <summary>
    /// Verzögerung in ms an einer Stelle des LFO (−1 … +1): Der Treiber setzt die Spannung linear in den Takt um,
    /// die Verzögerung folgt dem Kehrwert.
    /// </summary>
    public static double DelayAt(PolyChorusMode mode, double modulation)
    {
        (double minimum, double maximum) = DelayRange(mode);
        double fastClock = ClockHz(minimum);
        double slowClock = ClockHz(maximum);
        // +1 = langsamster Takt (längste Verzögerung).
        double clock = fastClock + ((slowClock - fastClock) * 0.5 * (1.0 + Math.Clamp(modulation, -1.0, 1.0)));
        return BucketStages / (2.0 * clock) * 1000.0;
    }

    /// <summary>Bereitet auf die Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        int size = (int)Math.Ceiling(MaximumDelayMilliseconds * 0.001 * sampleRate) + 8;
        _left.Prepare(size);
        _right.Prepare(size);
        _wetCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * WetCutoffHz / sampleRate);

        // Tiefpass vor der Kette (gegen Spiegelfrequenzen) und dahinter (Glättung), je zweiter Ordnung.
        double cutoff = Math.Min(AntiAliasCutoffHz, sampleRate * 0.4);
        _preLeft.Configure(BiquadFilterType.LowPass, cutoff, 0.7071, sampleRate);
        _preRight.Configure(BiquadFilterType.LowPass, cutoff, 0.7071, sampleRate);
        _postLeft.Configure(BiquadFilterType.LowPass, cutoff, 0.7071, sampleRate);
        _postRight.Configure(BiquadFilterType.LowPass, cutoff, 0.7071, sampleRate);
        _noiseGateRelease = Math.Exp(-1.0 / (0.3 * sampleRate));
        Reset();
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _left.Clear();
        _right.Clear();
        _phase = 0.0;
        _fastPhase = 0.0;
        _wetLeft = 0.0;
        _wetRight = 0.0;
        _holdLeft = 0.0;
        _holdRight = 0.0;
        _signalEnvelope = 0.0;
        _preLeft.Reset();
        _preRight.Reset();
        _postLeft.Reset();
        _postRight.Reset();
    }

    /// <summary>Bearbeitet einen Block.</summary>
    /// <param name="leftChannel">Linker Kanal.</param>
    /// <param name="rightChannel">Rechter Kanal.</param>
    /// <param name="mode">Modus (Aus = unverändert).</param>
    /// <param name="mix">Anteil des Effekts 0 … 1 (1 = wie am Juno: trocken und Kette etwa gleich laut).</param>
    /// <param name="width">Breite 0 … 2 (Seitenanteil des Effekts).</param>
    public void Process(Span<float> leftChannel, Span<float> rightChannel, PolyChorusMode mode, double mix, double width)
    {
        if (mode == PolyChorusMode.Off || mix <= 0.0)
        {
            for (int index = 0; index < leftChannel.Length; index++)
            {
                _left.Write(leftChannel[index]);
                _right.Write(rightChannel[index]);
            }

            return;
        }

        if (mode == PolyChorusMode.Ensemble)
        {
            processEnsemble(leftChannel, rightChannel, mix, width);
        }
        else
        {
            processJuno(leftChannel, rightChannel, mode, mix, width);
        }
    }

    // Juno I, II, I+II: zwei Eimerketten mit gemeinsamem LFO.
    private void processJuno(Span<float> leftChannel, Span<float> rightChannel, PolyChorusMode mode, double mix, double width)
    {
        (double minimum, double maximum) = DelayRange(mode);
        double fastClock = ClockHz(minimum);
        double clockSwing = ClockHz(maximum) - fastClock;
        double samplesPerSecondHalfStages = 0.5 * BucketStages * _sampleRate;
        double step = RateHz(mode) / _sampleRate;
        bool isVibrato = mode == PolyChorusMode.Both;
        double wetGain = Math.Clamp(mix, 0.0, 1.0);

        // Trocken plus Kette addieren sich; das Trockene tritt leicht zurück, damit die Lautheit beim Umschalten etwa gleich bleibt.
        double dryGain = 1.0 - (0.3 * wetGain);
        double side = Math.Clamp(width, 0.0, 2.0);
        double twoPiOverRate = 2.0 * Math.PI / _sampleRate;
        for (int index = 0; index < leftChannel.Length; index++)
        {
            double dryLeft = leftChannel[index];
            double dryRight = rightChannel[index];
            _left.Write(saturate(_preLeft.Process(dryLeft)));
            _right.Write(saturate(_preRight.Process(dryRight)));

            // I und II: Dreieck, rechts gegenläufig; I+II: fast Sinus, beide Kanäle gleich.
            double modulation = isVibrato ? Math.Sin(2.0 * Math.PI * _phase) : triangle(_phase);
            double clockLeft = fastClock + (clockSwing * 0.5 * (1.0 + modulation));
            double clockRight = isVibrato ? clockLeft : fastClock + (clockSwing * 0.5 * (1.0 - modulation));
            double tapLeft = _left.Read(samplesPerSecondHalfStages / clockLeft);
            double tapRight = _right.Read(samplesPerSecondHalfStages / clockRight);

            // Halteverlust der Kette: je langsamer der Takt, desto dumpfer.
            _holdLeft += (tapLeft - _holdLeft) * holdCoefficient(clockLeft, twoPiOverRate);
            _holdRight += (tapRight - _holdRight) * holdCoefficient(clockRight, twoPiOverRate);

            // Leises Rauschen der Kette, nur solange Signal anliegt (sonst endet der Klang nie).
            double level = Math.Abs(dryLeft) + Math.Abs(dryRight);
            _signalEnvelope = level > _signalEnvelope
                ? _signalEnvelope + ((level - _signalEnvelope) * NoiseGateAttack)
                : _signalEnvelope * _noiseGateRelease;
            double hiss = NoiseLevel * Math.Min(1.0, _signalEnvelope * 8.0);
            _wetLeft = _postLeft.Process(_holdLeft + (hiss * nextNoise()));
            _wetRight = _postRight.Process(_holdRight + (hiss * nextNoise()));

            double middle = 0.5 * (_wetLeft + _wetRight);
            double difference = 0.5 * (_wetLeft - _wetRight) * side;
            leftChannel[index] = (float)((dryLeft * dryGain) + ((middle + difference) * wetGain));
            rightChannel[index] = (float)((dryRight * dryGain) + ((middle - difference) * wetGain));

            _phase += step;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }
        }

        _holdLeft = AudioMath.FlushTiny(_holdLeft);
        _holdRight = AudioMath.FlushTiny(_holdRight);
        _signalEnvelope = AudioMath.FlushTiny(_signalEnvelope);
        _preLeft.FlushDenormals();
        _preRight.FlushDenormals();
        _postLeft.FlushDenormals();
        _postRight.FlushDenormals();
    }

    // Ensemble: drei Abgriffe je Kanal, langsame und schnelle Bewegung.
    private void processEnsemble(Span<float> leftChannel, Span<float> rightChannel, double mix, double width)
    {
        (double centerMilliseconds, double depthMilliseconds) = Delay(PolyChorusMode.Ensemble);
        double samplesPerMillisecond = _sampleRate * 0.001;
        double center = centerMilliseconds * samplesPerMillisecond;
        double depth = depthMilliseconds * samplesPerMillisecond;
        double step = RateHz(PolyChorusMode.Ensemble) / _sampleRate;
        double fastStep = 6.0 / _sampleRate;
        double fastDepth = 0.15 * samplesPerMillisecond;
        double wetGain = Math.Clamp(mix, 0.0, 1.0);
        double dryGain = 1.0 - (0.3 * wetGain);
        double side = Math.Clamp(width, 0.0, 2.0);
        for (int index = 0; index < leftChannel.Length; index++)
        {
            double dryLeft = leftChannel[index];
            double dryRight = rightChannel[index];
            _left.Write(dryLeft);
            _right.Write(dryRight);
            double wetLeft = 0.0;
            double wetRight = 0.0;
            for (int tap = 0; tap < 3; tap++)
            {
                double offset = tap / 3.0;
                double slow = triangle(_phase + offset);
                double fast = triangle(_fastPhase + offset);
                wetLeft += _left.Read(center + (depth * slow) + (fastDepth * fast));
                wetRight += _right.Read(center + (depth * triangle(_phase + offset + (1.0 / 6.0))) + (fastDepth * triangle(_fastPhase + offset + 0.5)));
            }

            // Etwas weniger Höhen im Effekt.
            _wetLeft += ((wetLeft / 3.0) - _wetLeft) * _wetCoefficient;
            _wetRight += ((wetRight / 3.0) - _wetRight) * _wetCoefficient;
            double middle = 0.5 * (_wetLeft + _wetRight);
            double difference = 0.5 * (_wetLeft - _wetRight) * side;
            leftChannel[index] = (float)((dryLeft * dryGain) + ((middle + difference) * wetGain));
            rightChannel[index] = (float)((dryRight * dryGain) + ((middle - difference) * wetGain));

            _phase += step;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }

            _fastPhase += fastStep;
            if (_fastPhase >= 1.0)
            {
                _fastPhase -= 1.0;
            }
        }

        _wetLeft = AudioMath.FlushTiny(_wetLeft);
        _wetRight = AudioMath.FlushTiny(_wetRight);
    }

    // Glättung durch das Halten jeder Stufe: Grenze bei einem Bruchteil des Takts.
    private static double holdCoefficient(double clockHz, double twoPiOverRate)
    {
        double omega = clockHz * HoldLossFactor * twoPiOverRate;
        return omega >= 2.0 ? 1.0 : omega / (1.0 + omega);
    }

    // Eimerkette: bis zum Knie linear, darüber weich begrenzt.
    private static double saturate(double sampleValue)
    {
        double magnitude = Math.Abs(sampleValue);
        if (magnitude <= SaturationKnee)
        {
            return sampleValue;
        }

        double excess = magnitude - SaturationKnee;
        return Math.CopySign(SaturationKnee + (excess / (1.0 + (2.0 * excess))), sampleValue);
    }

    // Weißes Rauschen −1 … +1 (Xorshift, ohne Speicher im Audio-Thread).
    private double nextNoise()
    {
        uint state = _noiseState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _noiseState = state;
        return (state * (2.0 / uint.MaxValue)) - 1.0;
    }

    // Dreieck −1 … +1 über eine Phase (beliebig, wird gefaltet).
    private static double triangle(double phase)
    {
        double wrapped = phase - Math.Floor(phase);
        return 1.0 - (4.0 * Math.Abs(wrapped - 0.5));
    }
}
