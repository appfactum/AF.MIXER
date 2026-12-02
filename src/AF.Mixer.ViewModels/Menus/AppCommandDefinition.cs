using System.Windows.Input;

namespace AF.Mixer.ViewModels.Menus;

/// <summary>
/// Ein Befehl der Anwendung mit allem, was Menü, Tastaturbelegung, Tooltip und Kürzel-Übersicht brauchen.
/// </summary>
/// <param name="Identifier">Eindeutige Kennung („project.save“).</param>
/// <param name="GroupKey">Ressourcenschlüssel der Gruppe für die Kürzel-Übersicht („Menu_Project“).</param>
/// <param name="TitleKey">Ressourcenschlüssel der Beschriftung.</param>
/// <param name="HelpKey">Ressourcenschlüssel des Hilfetexts (Tooltip).</param>
/// <param name="Command">Der Befehl.</param>
/// <param name="Shortcuts">Tastenkürzel; das erste wird angezeigt.</param>
/// <param name="IsShortcutHandledBySystem">True, wenn Windows das Kürzel selbst behandelt (Alt+F4): nur anzeigen, nicht belegen.</param>
public sealed record AppCommandDefinition(
    string Identifier,
    string GroupKey,
    string TitleKey,
    string HelpKey,
    ICommand Command,
    IReadOnlyList<ShortcutKey> Shortcuts,
    bool IsShortcutHandledBySystem = false);

/// <summary>Ein Tastenkürzel, das das Fenster belegen soll.</summary>
/// <param name="Shortcut">Kürzel.</param>
/// <param name="Command">Befehl.</param>
public sealed record KeyboardShortcutBinding(ShortcutKey Shortcut, ICommand Command);

/// <summary>Eine Zeile der Kürzel-Übersicht (Hilfe → Tastenkürzel).</summary>
/// <param name="GroupTitle">Gruppe („Projekt“).</param>
/// <param name="Title">Funktion.</param>
/// <param name="ShortcutText">Kürzel („Strg+S“).</param>
public sealed record ShortcutListEntry(string GroupTitle, string Title, string ShortcutText);
