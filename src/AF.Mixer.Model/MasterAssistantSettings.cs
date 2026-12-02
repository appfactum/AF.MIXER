namespace AF.Mixer.Model;

/// <summary>
/// Was der Master-Assistent zuletzt übernommen hat: Ziel, Referenz, Charakter, Stärke und welche Geräte der Summe
/// von ihm stammen. Ein neuer Durchlauf ersetzt genau diese Geräte und stellt umgangene wieder her.
/// </summary>
public sealed class MasterAssistantSettings
{
    /// <summary>Lautheitsziel („spotify“, „club“ …); leer mit Referenz.</summary>
    public string TargetKey { get; set; } = "spotify";

    /// <summary>Referenztrack (Pfad); leer ohne.</summary>
    public string ReferencePath { get; set; } = string.Empty;

    /// <summary>Charakter: clean, warm, punch, transparent.</summary>
    public string Character { get; set; } = "transparent";

    /// <summary>Stärke 0 … 1.</summary>
    public double Intensity { get; set; } = 0.75;

    /// <summary>Vorhandene Summen-Geräte umgehen.</summary>
    public bool BypassesExisting { get; set; } = true;

    /// <summary>Kennungen der Geräte, die der Assistent eingefügt hat.</summary>
    public List<Guid> EffectIdentifiers { get; set; } = [];

    /// <summary>Kennungen der vorhandenen Geräte, die er umgangen hat.</summary>
    public List<Guid> BypassedIdentifiers { get; set; } = [];

    /// <summary>Tiefe Kopie.</summary>
    public MasterAssistantSettings Clone() => new()
    {
        TargetKey = TargetKey,
        ReferencePath = ReferencePath,
        Character = Character,
        Intensity = Intensity,
        BypassesExisting = BypassesExisting,
        EffectIdentifiers = [.. EffectIdentifiers],
        BypassedIdentifiers = [.. BypassedIdentifiers],
    };
}
