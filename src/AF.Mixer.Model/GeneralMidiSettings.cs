namespace AF.Mixer.Model;

/// <summary>
/// Klangbank und Betriebsart des AF GMSynth für das ganze Projekt. Alle AF-GMSynth-Spuren teilen sich diese Bank.
/// </summary>
public sealed class GeneralMidiSettings
{
    /// <summary>Platzhalter für den Klangsatz, den Windows mitbringt (gm.dls); er wird nur dort gelesen.</summary>
    public const string WindowsBank = "windows:";

    /// <summary>Platzhalter für die freie Klangbank, die AF.MIXER mitliefert.</summary>
    public const string BuiltInBank = "builtin:";

    /// <summary>
    /// Klangbänke, oberste zuerst: Dateipfade oder die Platzhalter <see cref="WindowsBank"/> und
    /// <see cref="BuiltInBank"/>. Leer = Vorgabe (Windows-Klangsatz, sonst die mitgelieferte Bank).
    /// </summary>
    public List<string> BankPaths { get; set; } = [];

    /// <summary>Betriebsart: „Modern“ oder „Compatible“ (klingt wie der Synthesizer in Windows).</summary>
    public string Mode { get; set; } = "Modern";

    /// <summary>Stimmen je Spur in der Betriebsart „Modern“ (32 … 512).</summary>
    public int VoiceLimit { get; set; } = 256;

    /// <summary>Lesart der Bankwahl: „FollowSender“, „Gs“, „Xg“ oder „Gm2“.</summary>
    public string BankSelect { get; set; } = "FollowSender";

    /// <summary>Kopie.</summary>
    public GeneralMidiSettings Clone() => new() { BankPaths = [.. BankPaths], Mode = Mode, VoiceLimit = VoiceLimit, BankSelect = BankSelect };
}
