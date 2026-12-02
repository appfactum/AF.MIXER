using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Spielweise eines Pads beim Anschlag (auf Tasten).</summary>
public enum PadArticulation
{
    /// <summary>Ein Schlag.</summary>
    None,

    /// <summary>Flam: leiser Vorschlag, der Schlag folgt nach der Flam-Zeit.</summary>
    Flam,

    /// <summary>Drag: zwei schnelle leise Vorschläge, dann der Schlag.</summary>
    Drag,

    /// <summary>Wirbel: wiederholt im Takt-Raster, solange die Taste gehalten wird.</summary>
    Roll,
}

/// <summary>Ein Effekt auf einem Pad, Bus oder der Summe: Art aus dem Effekt-Katalog und Parameterwerte.</summary>
public sealed class PadEffectSettings
{
    /// <summary>Kennung der Effektart (z. B. „compressor“).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Umgangen.</summary>
    public bool IsBypassed { get; set; }

    /// <summary>Parameterwerte nach Bezeichner (fehlende behalten ihren Standard).</summary>
    public Dictionary<string, double> Parameters { get; set; } = [];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PadEffectSettings Clone() => new() { Kind = Kind, IsBypassed = IsBypassed, Parameters = new Dictionary<string, double>(Parameters) };
}

/// <summary>Einer der vier Busse von AF Pads: Pegel, Panorama, Stumm, bis zu drei Effekte, auf Wunsch eigener Mixer-Kanal.</summary>
public sealed class PadsBusSettings
{
    /// <summary>Höchste Zahl der Effekte.</summary>
    public const int MaximumEffects = 3;

    /// <summary>Name (leer = „Bus 1“ …).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Pegel in dB.</summary>
    public double LevelDecibels { get; set; }

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; set; }

    /// <summary>
    /// Eigener Kanal im Mixer: der Bus geht nicht in die Summe des Instruments, sondern auf eine eigene Spur
    /// (eine Audiospur mit dem Bus als Quelle).
    /// </summary>
    public bool IsSeparateOutput { get; set; }

    /// <summary>Effekte (0 … 3).</summary>
    public List<PadEffectSettings> Effects { get; set; } = [];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PadsBusSettings Clone()
    {
        PadsBusSettings copy = (PadsBusSettings)MemberwiseClone();
        copy.Effects = [.. Effects.Select(effect => effect.Clone())];
        return copy;
    }

    internal void Normalize()
    {
        Name ??= string.Empty;
        LevelDecibels = PadsParameters.Clamp(LevelDecibels, -60.0, 12.0, 0.0);
        Pan = PadsParameters.Clamp(Pan, -1.0, 1.0, 0.0);
        Effects = PadsMixing.NormalizeEffects(Effects, MaximumEffects, PadsMixing.BusEffectKinds);
    }
}

/// <summary>Mischen eines Pads: Ziel, Sends, Effekte, Stumm/Solo, Spielweise.</summary>
public sealed partial class PadSettings
{
    /// <summary>Höchste Zahl der Effekte je Pad.</summary>
    public const int MaximumEffects = 2;

    /// <summary>Ziel: 0 = Summe des Instruments, 1 … 4 = Bus.</summary>
    public int OutputBus { get; set; }

    /// <summary>Sends auf die vier Busse 0 … 1 (zusätzlich zum Ziel, nach den Effekten des Pads).</summary>
    public double[] Sends { get; set; } = new double[PadsParameters.BusCount];

    /// <summary>Effekte des Pads (0 … 2).</summary>
    public List<PadEffectSettings> Effects { get; set; } = [];

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; set; }

    /// <summary>Solo (ist irgendein Pad solo, klingen nur Solo-Pads).</summary>
    public bool IsSoloed { get; set; }

    /// <summary>Spielweise beim Anschlag auf Tasten.</summary>
    public PadArticulation Articulation { get; set; }

    /// <summary>Abstand von Vorschlag und Schlag bei Flam und Drag in ms (5 … 80).</summary>
    public double FlamMilliseconds { get; set; } = 25.0;

    /// <summary>Pegel der Vorschläge im Verhältnis zum Schlag 0,1 … 1.</summary>
    public double GraceLevel { get; set; } = 0.5;

    /// <summary>Wirbel-Raster als Notenwert (16, 24, 32, 48 oder 64 = 1/16 … 1/64).</summary>
    public int RollDivision { get; set; } = 32;

    /// <summary>Hat Effekte, Sends oder ein Bus-Ziel (sonst geht das Pad direkt in die Summe).</summary>
    [JsonIgnore]
    public bool NeedsOwnChannel => OutputBus > 0 || Effects.Any(effect => !effect.IsBypassed) || Sends.Any(send => send > 0.0);

    partial void CloneMixing(PadSettings copy)
    {
        copy.Sends = (double[])Sends.Clone();
        copy.Effects = [.. Effects.Select(effect => effect.Clone())];
    }

    partial void NormalizeMixing()
    {
        OutputBus = Math.Clamp(OutputBus, 0, PadsParameters.BusCount);
        double[] sends = Sends ?? [];
        Sends = [.. Enumerable.Range(0, PadsParameters.BusCount).Select(bus => bus < sends.Length ? PadsParameters.Clamp(sends[bus], 0.0, 1.0, 0.0) : 0.0)];
        Effects = PadsMixing.NormalizeEffects(Effects, MaximumEffects, PadsMixing.PadEffectKinds);
        Articulation = Enum.IsDefined(Articulation) ? Articulation : PadArticulation.None;
        FlamMilliseconds = PadsParameters.Clamp(FlamMilliseconds, 5.0, 80.0, 25.0);
        GraceLevel = PadsParameters.Clamp(GraceLevel, 0.1, 1.0, 0.5);
        RollDivision = RollDivision is 16 or 24 or 32 or 48 or 64 ? RollDivision : 32;
    }
}

/// <summary>Busse und Summen-Effekt eines Kits.</summary>
public sealed partial class PadsParameters
{
    /// <summary>Anzahl der Busse.</summary>
    public const int BusCount = 4;

    /// <summary>Die vier Busse.</summary>
    public PadsBusSettings[] Buses { get; set; } = [.. Enumerable.Range(0, BusCount).Select(_ => new PadsBusSettings())];

    /// <summary>Effekt auf der Summe (0 oder 1).</summary>
    public List<PadEffectSettings> MasterEffects { get; set; } = [];

    partial void CloneMore(PadsParameters copy)
    {
        copy.Buses = [.. Buses.Select(bus => bus.Clone())];
        copy.MasterEffects = [.. MasterEffects.Select(effect => effect.Clone())];
    }

    partial void NormalizeMore()
    {
        PadsBusSettings[] buses = Buses ?? [];
        Buses = [.. Enumerable.Range(0, BusCount).Select(index => index < buses.Length && buses[index] is { } bus ? bus : new PadsBusSettings())];
        foreach (PadsBusSettings bus in Buses)
        {
            bus.Normalize();
        }

        MasterEffects = PadsMixing.NormalizeEffects(MasterEffects, 1, PadsMixing.BusEffectKinds);
    }
}

/// <summary>Erlaubte Effekte und Hilfen zum Mischen von AF Pads.</summary>
public static class PadsMixing
{
    /// <summary>Effekte je Pad (kurz, ohne Nachhall: EQ, Kompressor, Sättigung, Filter, Gate).</summary>
    public static IReadOnlyList<string> PadEffectKinds { get; } = [EqualizerEffect.Kind, CompressorEffect.Kind, SaturationEffect.Kind, FilterEffect.Kind, GateEffect.Kind];

    /// <summary>Effekte auf Bussen und der Summe (zusätzlich Hall, Delay, Chorus, Phaser, Limiter).</summary>
    public static IReadOnlyList<string> BusEffectKinds { get; } =
        [.. PadEffectKinds, ReverbEffect.Kind, DelayEffect.Kind, ChorusEffect.Kind, PhaserEffect.Kind, LimiterEffect.Kind];

    /// <summary>Ein Effekt mit den Werten eines Katalog-Presets (Index 0 = Ausgangszustand).</summary>
    public static PadEffectSettings Effect(string kind, int presetIndex = 0)
    {
        EffectKindInfo? info = EffectCatalog.Find(kind);
        Dictionary<string, double> values = info is not null && presetIndex < info.Presets.Count
            ? new Dictionary<string, double>(info.Presets[presetIndex].ParameterValues)
            : [];
        return new PadEffectSettings { Kind = kind, Parameters = values };
    }

    internal static List<PadEffectSettings> NormalizeEffects(List<PadEffectSettings>? effects, int maximum, IReadOnlyList<string> allowed)
    {
        List<PadEffectSettings> result = [.. (effects ?? []).Where(effect => effect is not null && allowed.Contains(effect.Kind)).Take(maximum)];
        foreach (PadEffectSettings effect in result)
        {
            effect.Parameters ??= [];
        }

        return result;
    }
}
