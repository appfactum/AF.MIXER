namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Art eines Warp-Platzes.</summary>
public enum WaveWarpType
{
    /// <summary>Aus.</summary>
    None,

    /// <summary>Phase: Welle nach hinten biegen.</summary>
    BendPlus,

    /// <summary>Phase: Welle nach vorn biegen.</summary>
    BendMinus,

    /// <summary>Phase: zur Mitte hin zusammendrücken.</summary>
    Squeeze,

    /// <summary>Phase: vorwärts und rückwärts spielen.</summary>
    Mirror,

    /// <summary>Phase: Welle in den ersten Teil der Periode drücken, danach Stille (Pulsbreite).</summary>
    PulseWidth,

    /// <summary>Phase: harter Sync (Welle schneller durchlaufen, bei jeder Periode neu beginnen).</summary>
    Sync,

    /// <summary>Phase: Phasenverzerrung mit Knick wie beim Casio CZ.</summary>
    PhaseDistortion,

    /// <summary>Form: Falten (Wavefolder).</summary>
    Fold,

    /// <summary>Form: Asymmetrie (gerade Obertöne).</summary>
    Asymmetry,

    /// <summary>Form: Phase in Stufen (grober werdende Welle).</summary>
    Quantize,

    /// <summary>Form: Bitreduzierung der Werte.</summary>
    BitReduce,

    /// <summary>Zwischen Oszillatoren: Frequenzmodulation (als Phasenmodulation, Index bis 8).</summary>
    Fm,

    /// <summary>Zwischen Oszillatoren: Ringmodulation.</summary>
    Ring,

    /// <summary>Zwischen Oszillatoren: Amplitudenmodulation.</summary>
    Am,

    /// <summary>Spektrum: Obertöne auseinanderziehen.</summary>
    SpectralStretch,

    /// <summary>Spektrum: Obertöne nach oben verschieben.</summary>
    SpectralShift,

    /// <summary>Spektrum: Phasen verschmieren.</summary>
    SpectralSmear,

    /// <summary>Spektrum: Formant (Hüllkurve des Spektrums) verschieben.</summary>
    FormantShift,

    /// <summary>Spektrum: gerade Obertöne absenken.</summary>
    OddEven,

    /// <summary>Spektrum: obere Obertöne entfernen (Tiefpass im Spektrum).</summary>
    HarmonicFilter,
}

/// <summary>Gruppe einer Warp-Art.</summary>
public enum WaveWarpGroup
{
    /// <summary>Aus.</summary>
    None,

    /// <summary>Phase.</summary>
    Phase,

    /// <summary>Form.</summary>
    Form,

    /// <summary>Zwischen Oszillatoren (braucht eine Quelle).</summary>
    Between,

    /// <summary>Spektrum.</summary>
    Spectral,
}

/// <summary>Quelle für FM, Ring und AM.</summary>
public enum WaveModulatorSource
{
    /// <summary>Oszillator A.</summary>
    OscillatorA,

    /// <summary>Oszillator B.</summary>
    OscillatorB,

    /// <summary>Oszillator C.</summary>
    OscillatorC,

    /// <summary>Sub-Oszillator.</summary>
    Sub,

    /// <summary>Rauschen.</summary>
    Noise,
}

/// <summary>Klangcharakter eines Oszillators.</summary>
public enum WaveCharacter
{
    /// <summary>Sauber: bandbegrenzt, ohne Spiegeltöne.</summary>
    Clean,

    /// <summary>12 Bit, volle Obertöne mit Spiegeltönen.</summary>
    Bits12,

    /// <summary>8 Bit, volle Obertöne mit Spiegeltönen (PPG-Charakter).</summary>
    Bits8,
}

/// <summary>Ein Warp-Platz eines Oszillators.</summary>
public sealed class WaveWarpSettings
{
    /// <summary>Art.</summary>
    public WaveWarpType Type { get; set; }

    /// <summary>Stärke 0 … 1.</summary>
    public double Amount { get; set; }

    /// <summary>Quelle (nur FM, Ring, AM).</summary>
    public WaveModulatorSource Source { get; set; } = WaveModulatorSource.OscillatorB;

    /// <summary>Kopie.</summary>
    public WaveWarpSettings Clone() => (WaveWarpSettings)MemberwiseClone();

    /// <summary>Gruppe einer Art.</summary>
    public static WaveWarpGroup GroupOf(WaveWarpType type) => type switch
    {
        WaveWarpType.None => WaveWarpGroup.None,
        >= WaveWarpType.BendPlus and <= WaveWarpType.PhaseDistortion => WaveWarpGroup.Phase,
        >= WaveWarpType.Fold and <= WaveWarpType.BitReduce => WaveWarpGroup.Form,
        >= WaveWarpType.Fm and <= WaveWarpType.Am => WaveWarpGroup.Between,
        _ => WaveWarpGroup.Spectral,
    };

    internal void Normalize()
    {
        if (!Enum.IsDefined(Type))
        {
            Type = WaveWarpType.None;
        }

        if (!Enum.IsDefined(Source))
        {
            Source = WaveModulatorSource.OscillatorB;
        }

        Amount = WaveParameters.Clamp(Amount, 0.0, 1.0, 0.0);
    }
}

/// <summary>
/// Rechenregeln der Phasen- und Form-Warps (Echtzeit-Thread). Phase 0 … 1 rein, Phase 0 … 1 raus; Werte etwa ±1.
/// </summary>
internal static class WaveWarpMath
{
    /// <summary>Größte Steigung der Phasenabbildung: so viel schneller läuft die Welle höchstens (für die Stufenwahl).</summary>
    public static double PhaseSlope(WaveWarpType type, double amount) => type switch
    {
        WaveWarpType.BendPlus or WaveWarpType.BendMinus or WaveWarpType.Squeeze => 1.0 + (3.0 * amount),
        WaveWarpType.Mirror => 1.0 + amount,
        WaveWarpType.PulseWidth => 1.0 / Math.Max(0.05, 1.0 - (0.95 * amount)),
        WaveWarpType.Sync => 1.0 + (7.0 * amount),
        WaveWarpType.PhaseDistortion => 0.5 / Math.Max(0.01, 0.5 * (1.0 - (0.98 * amount))),
        WaveWarpType.Quantize => 1.0,
        _ => 1.0,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double WarpPhase(WaveWarpType type, double amount, double phase)
    {
        switch (type)
        {
            case WaveWarpType.BendPlus:
                return Math.Pow(phase, 1.0 + (3.0 * amount));
            case WaveWarpType.BendMinus:
                return 1.0 - Math.Pow(1.0 - phase, 1.0 + (3.0 * amount));
            case WaveWarpType.Squeeze:
            {
                double centered = (2.0 * phase) - 1.0;
                double shaped = Math.Sign(centered) * Math.Pow(Math.Abs(centered), 1.0 / (1.0 + (3.0 * amount)));
                return 0.5 + (0.5 * shaped);
            }

            case WaveWarpType.Mirror:
            {
                double mirrored = phase < 0.5 ? 2.0 * phase : 2.0 - (2.0 * phase);
                double mixed = phase + (amount * (mirrored - phase));
                return mixed - Math.Floor(mixed);
            }

            case WaveWarpType.PulseWidth:
            {
                double width = Math.Max(0.05, 1.0 - (0.95 * amount));
                return phase < width ? phase / width : 0.0;
            }

            case WaveWarpType.Sync:
            {
                double synced = phase * (1.0 + (7.0 * amount));
                return synced - Math.Floor(synced);
            }

            case WaveWarpType.PhaseDistortion:
            {
                double knee = 0.5 * (1.0 - (0.98 * amount));
                return phase < knee ? 0.5 * phase / knee : 0.5 + (0.5 * (phase - knee) / (1.0 - knee));
            }

            case WaveWarpType.Quantize:
            {
                double steps = Wavetable.FrameSize * Math.Pow(2.0, -9.0 * amount);
                return Math.Floor(phase * steps) / steps;
            }

            default:
                return phase;
        }
    }

    /// <summary>Pulsbreite: hinter dem Ende der gedrückten Welle ist es still.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsGated(WaveWarpType type, double amount, double phase)
        => type == WaveWarpType.PulseWidth && phase >= Math.Max(0.05, 1.0 - (0.95 * amount));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float WarpValue(WaveWarpType type, double amount, float value, float modulator)
    {
        switch (type)
        {
            case WaveWarpType.Fold:
            {
                double driven = value * (1.0 + (5.0 * amount));
                double folded = Math.Sin(driven * Math.PI / 2.0);
                return (float)(value + (amount * (folded - value)));
            }

            case WaveWarpType.Asymmetry:
                return (float)(value + (amount * 0.5 * ((value * value) - 0.33)));
            case WaveWarpType.BitReduce:
            {
                double levels = Math.Pow(2.0, 1.0 + (11.0 * (1.0 - amount)));
                return (float)(Math.Round(value * levels) / levels);
            }

            case WaveWarpType.Ring:
                return (float)(value * ((1.0 - amount) + (amount * modulator)));
            case WaveWarpType.Am:
                return (float)(value * (1.0 - (amount * 0.5 * (1.0 - modulator))));
            default:
                return value;
        }
    }
}
