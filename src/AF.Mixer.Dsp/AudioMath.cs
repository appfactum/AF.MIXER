namespace AF.Mixer.Dsp;

/// <summary>
/// Gemeinsame Umrechnungen für Tonhöhe und Pegel.
/// Shared conversions for pitch and level.
/// </summary>
public static class AudioMath
{
    /// <summary>MIDI-Notennummer des Kammertons A4.</summary>
    public const int ConcertPitchNoteNumber = 69;

    /// <summary>Frequenz des Kammertons A4 in Hz.</summary>
    public const double ConcertPitchFrequencyHz = 440.0;

    /// <summary>Kleinster Pegel, der noch als hörbar gilt (−120 dBFS).</summary>
    public const double SilenceThresholdLinear = 1e-6;

    /// <summary>Rechnet eine (auch gebrochene) MIDI-Notennummer in eine Frequenz um.</summary>
    public static double NoteNumberToFrequency(double noteNumber)
        => ConcertPitchFrequencyHz * Math.Pow(2.0, (noteNumber - ConcertPitchNoteNumber) / 12.0);

    /// <summary>Rechnet Dezibel in einen linearen Faktor um.</summary>
    public static double DecibelsToGain(double decibels)
        => decibels <= -120.0 ? 0.0 : Math.Pow(10.0, decibels / 20.0);

    /// <summary>Rechnet einen linearen Faktor in Dezibel um.</summary>
    public static double GainToDecibels(double gain)
        => gain <= SilenceThresholdLinear ? -120.0 : 20.0 * Math.Log10(gain);

    /// <summary>
    /// Koeffizient eines Einpol-Glätters, der in <paramref name="timeMilliseconds"/> etwa 63 % des Zielwerts erreicht.
    /// </summary>
    public static double OnePoleCoefficient(double timeMilliseconds, double sampleRate)
    {
        if (timeMilliseconds <= 0.0)
        {
            return 1.0;
        }

        double timeInSamples = timeMilliseconds * 0.001 * sampleRate;
        return 1.0 - Math.Exp(-1.0 / timeInSamples);
    }

    /// <summary>Weiche Sättigung, wie sie analoge Stufen zeigen.</summary>
    public static double SoftSaturate(double inputValue) => FastTanh(inputValue);

    /// <summary>Werte unter 10⁻²⁰ (−400 dB) werden zu null – verhindert langsame denormalisierte Zahlen.</summary>
    public static double FlushTiny(double value) => Math.Abs(value) < 1e-20 ? 0.0 : value;

    private const int Exp2TableSize = 2_048;
    private const double Log2OfE = 1.4426950408889634;

    // 2^(i/2048) für i = 0 … 2048 (ein Eintrag mehr für die Interpolation).
    private static readonly double[] s_exp2Table = [.. Enumerable.Range(0, Exp2TableSize + 1).Select(index => Math.Pow(2.0, index / (double)Exp2TableSize))];

    /// <summary>
    /// 2^x über eine Tabelle mit linearer Interpolation (relativer Fehler unter 3·10⁻⁸, also unter −150 dB) –
    /// etwa viermal schneller als <see cref="Math.Pow(double, double)"/>. Für Hüllkurven und Filterfrequenzen je Sample.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double FastExp2(double exponent)
    {
        if (!(exponent > -1_020.0))
        {
            return 0.0;
        }

        if (exponent >= 1_020.0)
        {
            return double.PositiveInfinity;
        }

        // Ganzzahliges Abrunden statt Math.Floor (deutlich schneller, Bereich ist auf ±1020 begrenzt).
        long wholeExponent = (long)exponent;
        if (exponent < wholeExponent)
        {
            wholeExponent--;
        }

        double whole = wholeExponent;
        double position = (exponent - whole) * Exp2TableSize;
        int index = (int)position;
        double weight = position - index;
        ref double table = ref MemoryMarshal.GetArrayDataReference(s_exp2Table);
        double lower = Unsafe.Add(ref table, index);
        double mantissa = lower + ((Unsafe.Add(ref table, index + 1) - lower) * weight);
        return mantissa * BitConverter.Int64BitsToDouble((long)((int)whole + 1_023) << 52);
    }

    /// <summary>
    /// Weicher Knick: bis <paramref name="knee"/> linear, darüber weich gegen <paramref name="ceiling"/> – analoge
    /// Sättigung ohne harte Kante, kleine Pegel bleiben unverändert und frei von Spiegelfrequenzen. Die Kurve über dem
    /// Knick ist rational (t / (1 + t), Steigung 1 am Knick) und kostet je Sample nur eine Division.
    /// </summary>
    /// <param name="sample">Eingangswert.</param>
    /// <param name="knee">Betrag, bis zu dem der Wert unverändert bleibt.</param>
    /// <param name="ceiling">Obergrenze des Betrags (größer als der Knick).</param>
    public static double SoftKnee(double sample, double knee, double ceiling)
    {
        double magnitude = Math.Abs(sample);
        if (magnitude <= knee)
        {
            return sample;
        }

        double range = ceiling - knee;
        double excess = magnitude - knee;
        return Math.CopySign(knee + (range * excess / (range + excess)), sample);
    }

    /// <summary>tanh über <see cref="FastExp2"/> (Fehler unter 10⁻⁷) – für Sättigung je Sample.</summary>
    public static double FastTanh(double inputValue)
    {
        if (inputValue > 19.0)
        {
            return 1.0;
        }

        if (inputValue < -19.0)
        {
            return -1.0;
        }

        if (Math.Abs(inputValue) < 1e-4)
        {
            return inputValue;
        }

        double exponential = FastExp2(2.0 * Log2OfE * inputValue);
        return (exponential - 1.0) / (exponential + 1.0);
    }
}
