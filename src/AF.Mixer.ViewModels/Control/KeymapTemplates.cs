namespace AF.Mixer.ViewModels.Control;

/// <summary>Eine Vorlage für Tastenkürzel: Befehl → Kürzel (Speicherform wie „Control+E“; leer = ohne Kürzel).</summary>
/// <param name="Identifier">Kennung („ableton“).</param>
/// <param name="NameKey">Ressourcenschlüssel des Namens.</param>
/// <param name="Shortcuts">Abweichungen vom Standard von AF.MIXER.</param>
public sealed record KeymapTemplate(string Identifier, string NameKey, IReadOnlyDictionary<string, string> Shortcuts);

/// <summary>
/// Vorlagen, mit denen Umsteiger ihre gewohnten Kürzel behalten (Windows-Belegung der jeweiligen Programme, bei Logic
/// Cmd → Strg). Belegt eine Vorlage ein Kürzel, das im Standard ein anderer Befehl hat, verliert dieser es.
/// </summary>
public static class KeymapTemplates
{
    /// <summary>Standard von AF.MIXER.</summary>
    public const string DefaultIdentifier = "afmixer";

    /// <summary>Alle Vorlagen (die erste ist der Standard).</summary>
    public static IReadOnlyList<KeymapTemplate> All { get; } =
    [
        new(DefaultIdentifier, "Keymap_AfMixer", new Dictionary<string, string>()),
        new("ableton", "Keymap_Ableton", new Dictionary<string, string>
        {
            ["transport.record"] = "F9",
            ["transport.loopSelection"] = "Control+L",
            ["transport.loop"] = "Control+Shift+L",
            ["transport.computerKeyboard"] = "M",
            ["track.mute"] = "F10",
            ["edit.split"] = "Control+E",
            ["project.export"] = "Control+Shift+R",
            ["notes.quantize"] = "Control+U",
            ["view.browser"] = "Control+Alt+B",
            ["view.mixer"] = "Control+Alt+M",
            ["view.dockAutomation"] = "A",
            ["track.instrumentEditor"] = "Control+Alt+L",
        }),
        new("protools", "Keymap_ProTools", new Dictionary<string, string>
        {
            ["transport.record"] = "F12",
            ["transport.loop"] = "NumPad4",
            ["transport.metronome"] = "NumPad7",
            ["transport.start"] = "Enter",
            ["edit.split"] = "Control+E",
            ["project.export"] = "Control+Alt+B",
            ["track.mute"] = "Shift+M",
            ["track.solo"] = "Shift+S",
            ["notes.quantize"] = "Alt+D0",
            ["view.mixer"] = "Control+OemPlus",
            ["view.zoomIn"] = "Control+OemCloseBrackets",
            ["view.zoomOut"] = "Control+OemOpenBrackets",
        }),
        new("logic", "Keymap_Logic", new Dictionary<string, string>
        {
            ["transport.loop"] = "C",
            ["transport.metronome"] = "K",
            ["transport.start"] = "Enter",
            ["view.mixer"] = "X",
            ["view.pianoRoll"] = "P",
            ["view.inspector"] = "I",
            ["view.browser"] = "F",
            ["view.automation"] = "A",
            ["track.solo"] = "S",
            ["project.export"] = "Control+B",
            ["transport.computerKeyboard"] = "Control+K",
            ["view.commandPalette"] = "Control+Shift+K",
            ["track.instrumentEditor"] = "Control+Shift+I",
            ["project.importMidi"] = "Control+Alt+I",
        }),
    ];

    /// <summary>Sucht eine Vorlage (unbekannt = Standard).</summary>
    public static KeymapTemplate Find(string? identifier) => All.FirstOrDefault(template => template.Identifier == identifier) ?? All[0];
}
