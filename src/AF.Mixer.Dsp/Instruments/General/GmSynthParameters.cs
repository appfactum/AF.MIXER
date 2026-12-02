using System.Text.Json;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.General;

/// <summary>
/// Einstellungen einer AF-GMSynth-Spur: welcher Klang der Projekt-Klangbank spielt und wie er geformt wird. Die Bank
/// selbst gehört zum Projekt (<see cref="GmBankHost"/>), nicht zur Spur.
/// </summary>
public sealed class GmSynthParameters
{
    /// <summary>Anzeigename; leer = Name aus der Bank.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Programm 0 … 127 (bei Schlagzeug: Nummer des Sets).</summary>
    public int Program { get; set; }

    /// <summary>Bankwahl, Controller 0 (0 … 127).</summary>
    public int BankMsb { get; set; }

    /// <summary>Bankwahl, Controller 32 (0 … 127).</summary>
    public int BankLsb { get; set; }

    /// <summary>True: die Spur spielt ein Schlagzeug-Set (Noten sind Schlaginstrumente).</summary>
    public bool IsDrums { get; set; }

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>Hall-Anteil 0 … 1 (entspricht Controller 91).</summary>
    public double Reverb { get; set; } = 0.3;

    /// <summary>Chorus-Anteil 0 … 1 (entspricht Controller 93).</summary>
    public double Chorus { get; set; }

    /// <summary>Helligkeit 0 … 1; 0,5 = wie in der Bank.</summary>
    public double Brightness { get; set; } = 0.5;

    /// <summary>Anschwellen 0 … 1: verlängert den Anstieg (0 = wie in der Bank, 1 = zwei Sekunden mehr).</summary>
    public double Attack { get; set; }

    /// <summary>Ausklang −1 … +1: verkürzt oder verlängert den Ausklang (0 = wie in der Bank).</summary>
    public double Release { get; set; }

    /// <summary>Transponierung in Halbtönen (−24 … +24); bei Schlagzeug ohne Wirkung.</summary>
    public int TransposeSemitones { get; set; }

    /// <summary>Feinstimmung in Cent (−100 … +100).</summary>
    public double FineCents { get; set; }

    /// <summary>Bereich des Pitch-Bend-Rads in Halbtönen (0 … 24).</summary>
    public double BendRangeSemitones { get; set; } = 2.0;

    /// <summary>Portamento: Gleitzeit von der vorigen Note in Millisekunden (0 = aus).</summary>
    public double PortamentoMilliseconds { get; set; }

    /// <summary>True: Hall und Chorus kommen aus dem Gerät; False: das Gerät bleibt trocken (Effekte des Mixers).</summary>
    public bool UseInternalEffects { get; set; } = true;

    /// <summary>Vorbereitet: die Zonen des Klangs (aus der Projekt-Bank).</summary>
    [JsonIgnore]
    public IReadOnlyList<SampleZone> PreparedZones { get; set; } = [];

    /// <summary>Vorbereitet: Betriebsart.</summary>
    [JsonIgnore]
    public GmSynthMode PreparedMode { get; set; }

    /// <summary>Vorbereitet: Stimmenzahl.</summary>
    [JsonIgnore]
    public int PreparedVoiceLimit { get; set; } = 256;

    /// <summary>Vorbereitet: Name des Klangs in der Bank; leer, wenn die Bank keinen passenden Klang hat.</summary>
    [JsonIgnore]
    public string PreparedSoundName { get; set; } = string.Empty;

    /// <summary>Vorbereitet: Name der Bank, die den Klang liefert.</summary>
    [JsonIgnore]
    public string PreparedBankName { get; set; } = string.Empty;

    /// <summary>Vorbereitet: True, wenn ein Ersatzklang spielt (Variation oder Set fehlt in der Bank).</summary>
    [JsonIgnore]
    public bool PreparedIsFallback { get; set; }

    /// <summary>Kopie (die vorbereiteten Zonen werden geteilt, sie sind unveränderlich).</summary>
    public GmSynthParameters Clone() => (GmSynthParameters)MemberwiseClone();

    /// <summary>Begrenzt alle Werte auf ihren gültigen Bereich.</summary>
    public GmSynthParameters Normalize()
    {
        Name ??= string.Empty;
        Program = Math.Clamp(Program, 0, 127);
        BankMsb = Math.Clamp(BankMsb, 0, 127);
        BankLsb = Math.Clamp(BankLsb, 0, 127);
        Volume = Clamp(Volume, 0.0, 1.0, 0.8);
        Reverb = Clamp(Reverb, 0.0, 1.0, 0.3);
        Chorus = Clamp(Chorus, 0.0, 1.0, 0.0);
        Brightness = Clamp(Brightness, 0.0, 1.0, 0.5);
        Attack = Clamp(Attack, 0.0, 1.0, 0.0);
        Release = Clamp(Release, -1.0, 1.0, 0.0);
        TransposeSemitones = Math.Clamp(TransposeSemitones, -24, 24);
        FineCents = Clamp(FineCents, -100.0, 100.0, 0.0);
        BendRangeSemitones = Clamp(BendRangeSemitones, 0.0, 24.0, 2.0);
        PortamentoMilliseconds = Clamp(PortamentoMilliseconds, 0.0, 2_000.0, 0.0);
        return this;
    }

    private static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}

/// <summary>Liest und schreibt die Einstellungen einer AF-GMSynth-Spur als Text (im Projekt gespeichert).</summary>
public static class GmSynthSerializer
{
    /// <summary>Kennung am Anfang des Texts.</summary>
    public const string Prefix = "afgm1:";

    /// <summary>Kennung eines Klangs im Klangmenü: „gm.0.0“ (Bank, Programm) oder „gm.drums.0“.</summary>
    public static string Identifier(int bank, int program, bool isDrums)
        => isDrums
            ? "gm.drums." + program.ToString(CultureInfo.InvariantCulture)
            : "gm." + bank.ToString(CultureInfo.InvariantCulture) + "." + program.ToString(CultureInfo.InvariantCulture);

    /// <summary>Liest eine Kennung aus <see cref="Identifier"/>; null, wenn es keine ist.</summary>
    public static (int Bank, int Program, bool IsDrums)? ParseIdentifier(string? identifier)
    {
        string[] parts = (identifier ?? string.Empty).Split('.');
        if (parts.Length != 3 || parts[0] != "gm" || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int program) || program > 127)
        {
            return null;
        }

        if (parts[1] == "drums")
        {
            return (0, program, true);
        }

        return int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int bank) && bank <= 127 ? (bank, program, false) : null;
    }

    /// <summary>Einstellungen für einen Klang aus dem Klangmenü (Vorgaben, nur Klangwahl gesetzt).</summary>
    public static GmSynthParameters FromIdentifier(string? identifier)
    {
        (int bank, int program, bool isDrums) = ParseIdentifier(identifier) ?? (0, 0, false);
        return new GmSynthParameters { BankMsb = bank, Program = program, IsDrums = isDrums };
    }

    /// <summary>Schreibt die Einstellungen als Text.</summary>
    public static string Encode(GmSynthParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, GmJsonContext.Default.GmSynthParameters);
    }

    /// <summary>Liest Einstellungen; null, wenn der Text keine sind.</summary>
    public static GmSynthParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), GmJsonContext.Default.GmSynthParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GmSynthParameters))]
internal sealed partial class GmJsonContext : JsonSerializerContext;
