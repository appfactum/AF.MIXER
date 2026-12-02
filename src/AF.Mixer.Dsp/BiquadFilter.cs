namespace AF.Mixer.Dsp;

/// <summary>Filterart eines <see cref="BiquadFilter"/>.</summary>
public enum BiquadFilterType
{
    /// <summary>Tiefpass.</summary>
    LowPass,

    /// <summary>Hochpass.</summary>
    HighPass,

    /// <summary>Bandpass mit konstanter Spitzenverstärkung 0 dB.</summary>
    BandPass,

    /// <summary>Glockenfilter (Anhebung/Absenkung um die Mittenfrequenz).</summary>
    Peak,

    /// <summary>Tiefen-Kuhschwanz.</summary>
    LowShelf,

    /// <summary>Höhen-Kuhschwanz.</summary>
    HighShelf,

    /// <summary>Allpass zweiter Ordnung (nur Phase; z. B. für komplementäre Frequenzweichen).</summary>
    AllPass,
}

/// <summary>
/// Biquad-Filter zweiter Ordnung (Formeln nach Robert Bristow-Johnson, „Audio EQ Cookbook“),
/// Direktform II transponiert – numerisch stabil auch bei tiefen Frequenzen.
/// </summary>
public sealed class BiquadFilter
{
    private double _feedforward0 = 1.0;
    private double _feedforward1;
    private double _feedforward2;
    private double _feedback1;
    private double _feedback2;
    private double _state1;
    private double _state2;

    /// <summary>Berechnet die Koeffizienten.</summary>
    /// <param name="filterType">Filterart.</param>
    /// <param name="frequencyHz">Eck- bzw. Mittenfrequenz.</param>
    /// <param name="quality">Güte Q (0,707 = Butterworth).</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="gainDecibels">Verstärkung für Glocken- und Kuhschwanzfilter.</param>
    public void Configure(BiquadFilterType filterType, double frequencyHz, double quality, double sampleRate, double gainDecibels = 0.0)
    {
        double clampedFrequency = Math.Clamp(frequencyHz, 5.0, sampleRate * 0.49);
        double angularFrequency = 2.0 * Math.PI * clampedFrequency / sampleRate;
        double sine = Math.Sin(angularFrequency);
        double cosine = Math.Cos(angularFrequency);
        double alpha = sine / (2.0 * Math.Max(0.05, quality));
        double amplitude = Math.Pow(10.0, gainDecibels / 40.0);

        double numerator0;
        double numerator1;
        double numerator2;
        double denominator0;
        double denominator1;
        double denominator2;
        switch (filterType)
        {
            case BiquadFilterType.LowPass:
                numerator0 = (1.0 - cosine) / 2.0;
                numerator1 = 1.0 - cosine;
                numerator2 = numerator0;
                denominator0 = 1.0 + alpha;
                denominator1 = -2.0 * cosine;
                denominator2 = 1.0 - alpha;
                break;
            case BiquadFilterType.HighPass:
                numerator0 = (1.0 + cosine) / 2.0;
                numerator1 = -(1.0 + cosine);
                numerator2 = numerator0;
                denominator0 = 1.0 + alpha;
                denominator1 = -2.0 * cosine;
                denominator2 = 1.0 - alpha;
                break;
            case BiquadFilterType.BandPass:
                numerator0 = alpha;
                numerator1 = 0.0;
                numerator2 = -alpha;
                denominator0 = 1.0 + alpha;
                denominator1 = -2.0 * cosine;
                denominator2 = 1.0 - alpha;
                break;
            case BiquadFilterType.Peak:
                numerator0 = 1.0 + (alpha * amplitude);
                numerator1 = -2.0 * cosine;
                numerator2 = 1.0 - (alpha * amplitude);
                denominator0 = 1.0 + (alpha / amplitude);
                denominator1 = -2.0 * cosine;
                denominator2 = 1.0 - (alpha / amplitude);
                break;
            case BiquadFilterType.LowShelf:
            {
                double shelfTerm = 2.0 * Math.Sqrt(amplitude) * alpha;
                numerator0 = amplitude * ((amplitude + 1.0) - ((amplitude - 1.0) * cosine) + shelfTerm);
                numerator1 = 2.0 * amplitude * ((amplitude - 1.0) - ((amplitude + 1.0) * cosine));
                numerator2 = amplitude * ((amplitude + 1.0) - ((amplitude - 1.0) * cosine) - shelfTerm);
                denominator0 = (amplitude + 1.0) + ((amplitude - 1.0) * cosine) + shelfTerm;
                denominator1 = -2.0 * ((amplitude - 1.0) + ((amplitude + 1.0) * cosine));
                denominator2 = (amplitude + 1.0) + ((amplitude - 1.0) * cosine) - shelfTerm;
                break;
            }

            case BiquadFilterType.AllPass:
                numerator0 = 1.0 - alpha;
                numerator1 = -2.0 * cosine;
                numerator2 = 1.0 + alpha;
                denominator0 = 1.0 + alpha;
                denominator1 = -2.0 * cosine;
                denominator2 = 1.0 - alpha;
                break;
            default:
            {
                double shelfTerm = 2.0 * Math.Sqrt(amplitude) * alpha;
                numerator0 = amplitude * ((amplitude + 1.0) + ((amplitude - 1.0) * cosine) + shelfTerm);
                numerator1 = -2.0 * amplitude * ((amplitude - 1.0) + ((amplitude + 1.0) * cosine));
                numerator2 = amplitude * ((amplitude + 1.0) + ((amplitude - 1.0) * cosine) - shelfTerm);
                denominator0 = (amplitude + 1.0) - ((amplitude - 1.0) * cosine) + shelfTerm;
                denominator1 = 2.0 * ((amplitude - 1.0) - ((amplitude + 1.0) * cosine));
                denominator2 = (amplitude + 1.0) - ((amplitude - 1.0) * cosine) - shelfTerm;
                break;
            }
        }

        _feedforward0 = numerator0 / denominator0;
        _feedforward1 = numerator1 / denominator0;
        _feedforward2 = numerator2 / denominator0;
        _feedback1 = denominator1 / denominator0;
        _feedback2 = denominator2 / denominator0;
    }

    /// <summary>Betrag des Frequenzgangs bei <paramref name="frequencyHz"/> in dB (für Kurven-Anzeigen, nicht im Audio-Thread nötig).</summary>
    public double MagnitudeDecibelsAt(double frequencyHz, double sampleRate)
    {
        double angle = 2.0 * Math.PI * frequencyHz / sampleRate;
        double cosine1 = Math.Cos(angle);
        double sine1 = Math.Sin(angle);
        double cosine2 = Math.Cos(2.0 * angle);
        double sine2 = Math.Sin(2.0 * angle);
        double numeratorReal = _feedforward0 + (_feedforward1 * cosine1) + (_feedforward2 * cosine2);
        double numeratorImaginary = -((_feedforward1 * sine1) + (_feedforward2 * sine2));
        double denominatorReal = 1.0 + (_feedback1 * cosine1) + (_feedback2 * cosine2);
        double denominatorImaginary = -((_feedback1 * sine1) + (_feedback2 * sine2));
        double numeratorSquared = (numeratorReal * numeratorReal) + (numeratorImaginary * numeratorImaginary);
        double denominatorSquared = Math.Max(1e-30, (denominatorReal * denominatorReal) + (denominatorImaginary * denominatorImaginary));
        return 10.0 * Math.Log10(Math.Max(1e-30, numeratorSquared / denominatorSquared));
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _state1 = 0.0;
        _state2 = 0.0;
    }

    /// <summary>
    /// Setzt winzige Zustände auf null (einmal je Block aufrufen): Ausklingende Filter erreichen sonst
    /// denormalisierte Zahlen, die der Prozessor bis zu hundertmal langsamer rechnet.
    /// </summary>
    public void FlushDenormals()
    {
        _state1 = AudioMath.FlushTiny(_state1);
        _state2 = AudioMath.FlushTiny(_state2);
    }

    /// <summary>
    /// Filtert einen Block an Ort und Stelle – gleiches Ergebnis wie <see cref="Process"/> je Sample, aber mit dem
    /// Zustand in lokalen Variablen (schneller).
    /// </summary>
    public void ProcessBlock(Span<float> samples)
    {
        double feedforward0 = _feedforward0;
        double feedforward1 = _feedforward1;
        double feedforward2 = _feedforward2;
        double feedback1 = _feedback1;
        double feedback2 = _feedback2;
        double state1 = _state1;
        double state2 = _state2;
        for (int index = 0; index < samples.Length; index++)
        {
            double inputSample = samples[index];
            double outputSample = (feedforward0 * inputSample) + state1;
            state1 = (feedforward1 * inputSample) - (feedback1 * outputSample) + state2;
            state2 = (feedforward2 * inputSample) - (feedback2 * outputSample);
            samples[index] = (float)outputSample;
        }

        _state1 = state1;
        _state2 = state2;
    }

    /// <summary>Filtert ein Sample.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Process(double inputSample)
    {
        double outputSample = (_feedforward0 * inputSample) + _state1;
        _state1 = (_feedforward1 * inputSample) - (_feedback1 * outputSample) + _state2;
        _state2 = (_feedforward2 * inputSample) - (_feedback2 * outputSample);
        return outputSample;
    }
}
