using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Chorus von AF Poly nach dem Juno: eine Eimerketten-Verzögerung je Kanal, deren Länge ein Dreieck-LFO schwingen
/// lässt – rechts gegenläufig. So wird ein Mono-Signal breit, und links plus rechts heben sich nicht auf (die Summe
/// bleibt monotauglich). Modus I und II sind langsam (unter 1 Hz), I+II schnell und flach. Das Ensemble nutzt drei
/// um 120° versetzte Verzögerungen mit einer langsamen und einer schnellen Bewegung, wie String-Maschinen.
/// Die Juno-Modi folgen Messungen an einem Juno-60: I und II pendeln beide zwischen 1,66 und 5,35 ms (0,513 und
/// 0,863 Hz), I+II zwischen 3,3 und 3,7 ms mit 9,75 Hz und auf beiden Kanälen gleich (kaum Breite, wie ein Vibrato).
/// Der Effektanteil läuft durch die Filter der Eimerkette: ab etwa 4 kHz fällt er steil ab (24 dB/Oktave).
/// </summary>
internal sealed class PolyChorus
{
    private const double MaximumDelayMilliseconds = 30.0;
    private const double WetCutoffHz = 9_000.0;
    private const double BucketBrigadeCutoffHz = 5_000.0;

    private readonly FractionalDelayLine _left = new();
    private readonly FractionalDelayLine _right = new();
    private double _sampleRate = 48_000.0;
    private double _phase;
    private double _fastPhase;
    private double _wetCoefficient;
    private double _wetLeft;
    private double _wetRight;
    private readonly BiquadFilter[] _bucketLeft = [new BiquadFilter(), new BiquadFilter()];
    private readonly BiquadFilter[] _bucketRight = [new BiquadFilter(), new BiquadFilter()];

    /// <summary>Tempo des LFO je Modus in Hz (Ensemble: langsame Bewegung).</summary>
    public static double RateHz(PolyChorusMode mode) => mode switch
    {
        PolyChorusMode.One => 0.513,
        PolyChorusMode.Two => 0.863,
        PolyChorusMode.Both => 9.75,
        PolyChorusMode.Ensemble => 0.6,
        _ => 0.0,
    };

    /// <summary>Mittlere Verzögerung und Hub je Modus in ms (auch für das Bild des Effekts).</summary>
    public static (double Center, double Depth) Delay(PolyChorusMode mode) => mode switch
    {
        PolyChorusMode.One => (3.505, 1.845),
        PolyChorusMode.Two => (3.505, 1.845),
        PolyChorusMode.Both => (3.5, 0.2),
        _ => (6.0, 1.2),
    };

    /// <summary>Bereitet auf die Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        int size = (int)Math.Ceiling(MaximumDelayMilliseconds * 0.001 * sampleRate) + 8;
        _left.Prepare(size);
        _right.Prepare(size);
        _wetCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * WetCutoffHz / sampleRate);

        // Butterworth vierter Ordnung als zwei Stufen (Güten 0,541 und 1,307).
        double bucketCutoff = Math.Min(BucketBrigadeCutoffHz, sampleRate * 0.4);
        _bucketLeft[0].Configure(BiquadFilterType.LowPass, bucketCutoff, 0.5412, sampleRate);
        _bucketLeft[1].Configure(BiquadFilterType.LowPass, bucketCutoff, 1.3066, sampleRate);
        _bucketRight[0].Configure(BiquadFilterType.LowPass, bucketCutoff, 0.5412, sampleRate);
        _bucketRight[1].Configure(BiquadFilterType.LowPass, bucketCutoff, 1.3066, sampleRate);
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
        foreach (BiquadFilter filter in _bucketLeft)
        {
            filter.Reset();
        }

        foreach (BiquadFilter filter in _bucketRight)
        {
            filter.Reset();
        }
    }

    /// <summary>Bearbeitet einen Block.</summary>
    /// <param name="leftChannel">Linker Kanal.</param>
    /// <param name="rightChannel">Rechter Kanal.</param>
    /// <param name="mode">Modus (Aus = unverändert).</param>
    /// <param name="mix">Anteil des Effekts 0 … 1.</param>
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

        (double centerMilliseconds, double depthMilliseconds) = Delay(mode);
        double samplesPerMillisecond = _sampleRate * 0.001;
        double center = centerMilliseconds * samplesPerMillisecond;
        double depth = depthMilliseconds * samplesPerMillisecond;
        double step = RateHz(mode) / _sampleRate;
        double fastStep = 6.0 / _sampleRate;
        double fastDepth = 0.15 * samplesPerMillisecond;
        bool isEnsemble = mode == PolyChorusMode.Ensemble;
        bool isMono = mode == PolyChorusMode.Both;
        double wetGain = Math.Clamp(mix, 0.0, 1.0);
        double dryGain = 1.0 - (0.3 * wetGain);
        double side = Math.Clamp(width, 0.0, 2.0);
        for (int index = 0; index < leftChannel.Length; index++)
        {
            double dryLeft = leftChannel[index];
            double dryRight = rightChannel[index];
            _left.Write(dryLeft);
            _right.Write(dryRight);
            double wetLeft;
            double wetRight;
            if (isEnsemble)
            {
                wetLeft = 0.0;
                wetRight = 0.0;
                for (int tap = 0; tap < 3; tap++)
                {
                    double offset = tap / 3.0;
                    double slow = Triangle(_phase + offset);
                    double fast = Triangle(_fastPhase + offset);
                    wetLeft += _left.Read(center + (depth * slow) + (fastDepth * fast));
                    wetRight += _right.Read(center + (depth * Triangle(_phase + offset + (1.0 / 6.0))) + (fastDepth * Triangle(_fastPhase + offset + 0.5)));
                }

                wetLeft /= 3.0;
                wetRight /= 3.0;
            }
            else
            {
                // I und II: rechts gegenläufig (breit); I+II: beide Kanäle gleich.
                double modulation = Triangle(_phase);
                wetLeft = _left.Read(center + (depth * modulation));
                wetRight = _right.Read(center + (depth * (isMono ? modulation : -modulation)));
            }

            if (isEnsemble)
            {
                // Ensemble: etwas weniger Höhen im Effekt.
                _wetLeft += (wetLeft - _wetLeft) * _wetCoefficient;
                _wetRight += (wetRight - _wetRight) * _wetCoefficient;
            }
            else
            {
                // Eimerkette des Juno: steiler Tiefpass im Effektweg.
                _wetLeft = _bucketLeft[1].Process(_bucketLeft[0].Process(wetLeft));
                _wetRight = _bucketRight[1].Process(_bucketRight[0].Process(wetRight));
            }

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
        _bucketLeft[0].FlushDenormals();
        _bucketLeft[1].FlushDenormals();
        _bucketRight[0].FlushDenormals();
        _bucketRight[1].FlushDenormals();
    }

    // Dreieck −1 … +1 über eine Phase (beliebig, wird gefaltet).
    private static double Triangle(double phase)
    {
        double wrapped = phase - Math.Floor(phase);
        return 1.0 - (4.0 * Math.Abs(wrapped - 0.5));
    }
}
