namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Filtercharakter von AF Mono.</summary>
public enum FilterCharacter
{
    /// <summary>Transistor-Ladder (Minimoog, Prodigy): rund, tief, 6 bis 24 dB.</summary>
    Ladder,

    /// <summary>MS (Korg MS-20): resonanter Hochpass und Tiefpass in Serie, bissig und kreischend.</summary>
    Ms,

    /// <summary>Curtis (Pro-One, CEM 3320): 24-dB-OTA-Kaskade, glatt und sauber im Sweep.</summary>
    Curtis,

    /// <summary>Multimode 12 dB (Oberheim SEM, ARP 4023): stufenlos Tiefpass, Bandpass, Hochpass, Notch.</summary>
    Multimode,
}

/// <summary>Dual-Modus des Ladder-Filters (wie beim Voyager).</summary>
public enum DualFilterMode
{
    /// <summary>Aus: ein Filter.</summary>
    Off,

    /// <summary>Zwei Tiefpässe parallel, links und rechts um den Abstand auseinander – Stereo aus einem Mono-Synth.</summary>
    ParallelStereo,

    /// <summary>Hochpass vor dem Tiefpass, der Abstand legt die Hochpass-Frequenz relativ zum Tiefpass fest.</summary>
    SerialHighLowPass,
}

/// <summary>Gemeinsame Schnittstelle der Filterkerne (überabgetastet, ein Kanal).</summary>
internal interface IMonoFilterCore
{
    /// <summary>Bereitet auf eine Abtastrate vor.</summary>
    void Prepare(double sampleRate);

    /// <summary>Löscht den Zustand.</summary>
    void Reset();

    /// <summary>Setzt die Grenzfrequenz (einmal pro Ausgangssample).</summary>
    void SetCutoff(double cutoffHz);

    /// <summary>Filtert ein Sample.</summary>
    double Process(double inputSample, double resonance, double drive);
}

/// <summary>Kleine Rechenhilfen der Filterkerne.</summary>
internal static class FilterMath
{
    /// <summary>tan über die Taylorreihe bis x¹³ (bei x ≤ 0,8 relativer Fehler unter 10⁻⁵).</summary>
    public static double FastTan(double angle)
    {
        if (angle > 0.8)
        {
            return Math.Tan(angle);
        }

        double squared = angle * angle;
        double series = 21_844.0 / 6_081_075.0;
        series = (series * squared) + (1_382.0 / 155_925.0);
        series = (series * squared) + (62.0 / 2_835.0);
        series = (series * squared) + (17.0 / 315.0);
        series = (series * squared) + (2.0 / 15.0);
        series = (series * squared) + (1.0 / 3.0);
        series = (series * squared) + 1.0;
        return angle * series;
    }

    /// <summary>Vorverzerrte Integratorverstärkung g = tan(π·f/fs), mit Begrenzung.</summary>
    public static double WarpedGain(double cutoffHz, double sampleRate)
    {
        double limited = Math.Clamp(double.IsFinite(cutoffHz) ? cutoffHz : 1_000.0, 8.0, Math.Min(22_000.0, sampleRate * 0.45));
        return FastTan(Math.PI * limited / sampleRate);
    }

    /// <summary>tanh(v)/v – Steilheit einer tanh-Kennlinie, 1 bei kleinen Pegeln.</summary>
    public static double TanhSlope(double value)
        => Math.Abs(value) < 1e-5 ? 1.0 : AudioMath.FastTanh(value) / value;

    /// <summary>Asymmetrische Diodenbegrenzung: negative Halbwelle begrenzt früher (MS-20-Charakter).</summary>
    public static double DiodeClip(double value)
        => value >= 0.0 ? AudioMath.FastTanh(value) : AudioMath.FastTanh(value * 1.4) / 1.4;
}

/// <summary>Einpoliger Zero-Delay-Feedback-Tiefpass/Hochpass (Topology-Preserving Transform).</summary>
internal struct OnePoleTpt
{
    private double _state;

    /// <summary>Integratorzustand.</summary>
    public readonly double State => _state;

    /// <summary>Löscht den Zustand.</summary>
    public void Reset() => _state = 0.0;

    /// <summary>Tiefpass-Ausgang; <paramref name="gain"/> = g/(1+g).</summary>
    public double LowPass(double input, double gain)
    {
        double step = (input - _state) * gain;
        double output = step + _state;
        _state = AudioMath.FlushTiny(output + step);
        return output;
    }

    /// <summary>Hochpass-Ausgang; <paramref name="gain"/> = g/(1+g).</summary>
    public double HighPass(double input, double gain) => input - LowPass(input, gain);
}
