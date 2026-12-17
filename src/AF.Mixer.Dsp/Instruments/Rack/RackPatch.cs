using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Ein Patch von AF.Rack: eingebaute Module mit ihren Reglerstellungen, die Kabel dazwischen und Notizen. Wird als JSON
/// in den Instrumentdaten der Spur gespeichert. Unbekannte Module (aus neueren Versionen) bleiben als Leerplatz mit ihren
/// Kabeln erhalten.
/// </summary>
public sealed class RackPatch
{
    /// <summary>Aktuelle Version des Formats.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Zahl der Reihen (immer drei).</summary>
    public const int RowCount = 3;

    /// <summary>Breite einer Reihe, für die die Werks-Patches gesetzt sind (HP); die sichtbare Breite folgt dem Fenster.</summary>
    public const int DefaultRowWidthHp = 104;

    /// <summary>Größte Breite einer Reihe in HP (Grenze beim Laden).</summary>
    public const int MaximumRowWidthHp = 400;

    /// <summary>Höchstzahl der Module.</summary>
    public const int MaximumModules = 64;

    /// <summary>Version des Formats.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Name des Patches (leer bei Werks-Patches).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Notizen zum Patch (Spielhinweise, Ideen).</summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>Lautstärke des Instruments in dB (Schnellregler „Lautstärke“, −36 bis +6).</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>
    /// Pegelabgleich in dB: beim Bearbeiten eines Werks-Patches wandert dessen Abgleich hierher, damit der Patch gleich
    /// laut bleibt (eigene Patches erhalten keinen Abgleich der Spur mehr).
    /// </summary>
    public double OutputTrimDecibels { get; set; }

    /// <summary>Zahl der Reihen (immer <see cref="RowCount"/>; ältere Patches mit anderen Werten werden umgestellt).</summary>
    public int Rows { get; set; } = RowCount;

    /// <summary>Eingebaute Module.</summary>
    public List<RackModuleState> Modules { get; set; } = [];

    /// <summary>Kabel zwischen den Modulen.</summary>
    public List<RackCable> Cables { get; set; } = [];

    /// <summary>Aufbau-Kennung, von <see cref="RackInstrument.PrepareForPlaying"/> berechnet (nicht gespeichert).</summary>
    [JsonIgnore]
    public string? PreparedStructureKey { get; set; }

    /// <summary>Sucht ein Modul nach seiner Kennung.</summary>
    public RackModuleState? FindModule(int moduleId)
    {
        foreach (RackModuleState module in Modules)
        {
            if (module.Id == moduleId)
            {
                return module;
            }
        }

        return null;
    }

    /// <summary>Kleinste noch freie Modulkennung.</summary>
    public int NextModuleId()
    {
        int highest = 0;
        foreach (RackModuleState module in Modules)
        {
            highest = Math.Max(highest, module.Id);
        }

        return highest + 1;
    }

    /// <summary>Tiefe Kopie (für Rückgängig und Vergleiche).</summary>
    public RackPatch Clone() => new()
    {
        Version = Version,
        Name = Name,
        Notes = Notes,
        Rows = Rows,
        VolumeDecibels = VolumeDecibels,
        OutputTrimDecibels = OutputTrimDecibels,
        Modules = [.. Modules.Select(module => module.Clone())],
        Cables = [.. Cables.Select(cable => cable with { })],
    };

    /// <summary>
    /// Bringt den Patch in einen gültigen Zustand: Reihen begrenzt, doppelte Kennungen und überzählige Module entfernt,
    /// Kabel ohne Ziel entfernt, je Eingang höchstens ein Kabel, MIDI- und Ausgangsmodul vorhanden.
    /// </summary>
    public RackPatch Normalize()
    {
        Version = CurrentVersion;
        Name ??= string.Empty;
        Notes ??= string.Empty;
        Rows = RowCount;
        VolumeDecibels = double.IsFinite(VolumeDecibels) ? Math.Clamp(VolumeDecibels, -36.0, 6.0) : 0.0;
        OutputTrimDecibels = double.IsFinite(OutputTrimDecibels) ? Math.Clamp(OutputTrimDecibels, -40.0, 20.0) : 0.0;
        Modules ??= [];
        Cables ??= [];

        HashSet<int> seenIds = [];
        List<RackModuleState> validModules = [];
        foreach (RackModuleState module in Modules)
        {
            if (module is null || module.Id <= 0 || !seenIds.Add(module.Id) || validModules.Count >= MaximumModules)
            {
                continue;
            }

            module.Type ??= string.Empty;
            module.Parameters ??= [];
            module.Row = Math.Max(0, module.Row);
            module.Position = Math.Clamp(module.Position, 0, MaximumRowWidthHp - 1);

            if (RackModuleCatalog.Find(module.Type) is { } descriptor)
            {
                descriptor.NormalizeParameters(module.Parameters);
            }

            validModules.Add(module);
        }

        Modules = validModules;

        // Module aus einer vierten Reihe (ältere Patches) wandern an die erste freie Stelle.
        foreach (RackModuleState module in Modules.Where(module => module.Row >= RowCount).ToArray())
        {
            int width = RackModuleCatalog.Find(module.Type)?.WidthHp ?? RackModuleCatalog.BlankWidthHp;
            module.Row = -1;
            (int row, int position) = RackLayout.FindFreeSpot(this, width, MaximumRowWidthHp) ?? (0, 0);
            module.Row = row;
            module.Position = position;
        }

        ensureFixedModule(RackModuleCatalog.MidiType);
        ensureFixedModule(RackModuleCatalog.OutputType);

        HashSet<(int, string)> usedInputs = [];
        List<RackCable> validCables = [];
        foreach (RackCable cable in Cables)
        {
            if (cable is null || cable.FromPort is null || cable.ToPort is null)
            {
                continue;
            }

            RackModuleState? source = FindModule(cable.FromModule);
            RackModuleState? target = FindModule(cable.ToModule);
            if (source is null || target is null || !hasPort(source, cable.FromPort, isInput: false) || !hasPort(target, cable.ToPort, isInput: true))
            {
                continue;
            }

            // Ein Eingang nimmt nur ein Kabel; das spätere ersetzt das frühere nicht, es wird verworfen.
            if (usedInputs.Add((cable.ToModule, cable.ToPort)))
            {
                validCables.Add(cable with { Color = Math.Clamp(cable.Color, 0, RackCable.PaletteSize - 1) });
            }
        }

        Cables = validCables;
        return this;
    }

    // Unbekannte Module behalten ihre Kabel (sie gelten als Leerplatz), bekannte nur gültige Buchsen.
    private static bool hasPort(RackModuleState module, string portName, bool isInput)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
        if (descriptor is null)
        {
            return true;
        }

        return isInput ? descriptor.FindInput(portName) >= 0 : descriptor.FindOutput(portName) >= 0;
    }

    // Fehlt eines der festen Module, wird es an der ersten freien Stelle ergänzt.
    private void ensureFixedModule(string type)
    {
        foreach (RackModuleState module in Modules)
        {
            if (module.Type == type)
            {
                return;
            }
        }

        RackModuleDescriptor descriptor = RackModuleCatalog.Find(type)!;
        (int row, int position) = RackLayout.FindFreeSpot(this, descriptor.WidthHp, MaximumRowWidthHp) ?? (0, 0);
        Modules.Add(descriptor.CreateState(NextModuleId(), row, position));
    }
}

/// <summary>Ein eingebautes Modul: Typ, Kennung, Platz im Rack und Reglerstellungen (nach Reglername).</summary>
public sealed class RackModuleState
{
    /// <summary>Modultyp (siehe <see cref="RackModuleCatalog"/>).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Eindeutige Kennung im Patch (ab 1).</summary>
    public int Id { get; set; }

    /// <summary>Reihe (0 = oben).</summary>
    public int Row { get; set; }

    /// <summary>Linke Kante in HP.</summary>
    public int Position { get; set; }

    /// <summary>Reglerstellungen nach Reglername (in der Einheit des Reglers).</summary>
    public Dictionary<string, double> Parameters { get; set; } = [];

    /// <summary>Tiefe Kopie.</summary>
    public RackModuleState Clone() => new()
    {
        Type = Type,
        Id = Id,
        Row = Row,
        Position = Position,
        Parameters = new Dictionary<string, double>(Parameters),
    };

    /// <summary>Wert eines Reglers oder die Vorgabe.</summary>
    public double GetParameter(string name, double fallback) => Parameters.TryGetValue(name, out double value) ? value : fallback;
}

/// <summary>Ein Kabel von einem Ausgang zu einem Eingang.</summary>
/// <param name="FromModule">Kennung des Quellmoduls.</param>
/// <param name="FromPort">Name des Ausgangs.</param>
/// <param name="ToModule">Kennung des Zielmoduls.</param>
/// <param name="ToPort">Name des Eingangs.</param>
/// <param name="Color">Farbe aus der Palette (0 bis 7).</param>
public sealed record RackCable(int FromModule, string FromPort, int ToModule, string ToPort, int Color)
{
    /// <summary>Zahl der Kabelfarben.</summary>
    public const int PaletteSize = 8;
}

/// <summary>Speichert Patches als Text mit Kennung („afrack1:{…}“).</summary>
public static class RackSerializer
{
    /// <summary>Kennung vor dem JSON-Text.</summary>
    public const string Prefix = "afrack1:";

    /// <summary>Patch → Text mit Kennung.</summary>
    public static string Encode(RackPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return Prefix + JsonSerializer.Serialize(patch, RackJsonContext.Default.RackPatch);
    }

    /// <summary>Text mit Kennung → Patch (geprüft); null, wenn kein gültiger Patch von AF.Rack.</summary>
    public static RackPatch? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), RackJsonContext.Default.RackPatch)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RackPatch))]
internal sealed partial class RackJsonContext : JsonSerializerContext;

/// <summary>Platzsuche im Rack (drei Reihen; ihre Breite in HP gibt der Aufrufer vor, meist die sichtbare Breite).</summary>
public static class RackLayout
{
    /// <summary>True, wenn der Bereich in der Reihe frei ist (ein Modul darf ausgenommen werden).</summary>
    public static bool IsFree(RackPatch patch, int row, int position, int widthHp, int ignoredModuleId = 0, int rowWidthHp = RackPatch.MaximumRowWidthHp)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (row < 0 || row >= RackPatch.RowCount || position < 0 || position + widthHp > rowWidthHp)
        {
            return false;
        }

        foreach (RackModuleState module in patch.Modules)
        {
            if (module.Id == ignoredModuleId || module.Row != row || module.Row < 0)
            {
                continue;
            }

            int otherWidth = RackModuleCatalog.Find(module.Type)?.WidthHp ?? RackModuleCatalog.BlankWidthHp;
            if (position < module.Position + otherWidth && module.Position < position + widthHp)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Erste freie Stelle (Reihe für Reihe von links, innerhalb der Breite) oder null, wenn kein Platz ist.</summary>
    public static (int Row, int Position)? FindFreeSpot(RackPatch patch, int widthHp, int rowWidthHp)
    {
        ArgumentNullException.ThrowIfNull(patch);
        for (int row = 0; row < RackPatch.RowCount; row++)
        {
            for (int position = 0; position + widthHp <= rowWidthHp; position++)
            {
                if (IsFree(patch, row, position, widthHp, rowWidthHp: rowWidthHp))
                {
                    return (row, position);
                }
            }
        }

        return null;
    }
}
