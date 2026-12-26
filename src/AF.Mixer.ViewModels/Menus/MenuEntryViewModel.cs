using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Menus;

/// <summary>
/// Ein Eintrag eines Menüs (Hauptmenü oder Kontextmenü), unabhängig von der Oberfläche beschrieben.
/// Untermenüs können ihren Inhalt beim Öffnen neu erzeugen (<see cref="RefreshDynamicChildren"/>), damit z. B.
/// „Rückgängig: Note verschieben“, Häkchen und Spurlisten immer aktuell sind.
/// </summary>
public sealed class MenuEntryViewModel : ObservableObject
{
    private readonly bool _isCheckedFixed;
    private readonly Func<bool>? _isCheckedProvider;
    private readonly Func<IEnumerable<MenuEntryViewModel>>? _childrenProvider;
    private readonly Func<string>? _titleProvider;
    private readonly string _title;

    private MenuEntryViewModel(
        string title,
        ICommand? command,
        bool isChecked,
        bool isSeparator,
        IEnumerable<MenuEntryViewModel> children,
        string shortcutText = "",
        string helpKey = "",
        Func<bool>? isCheckedProvider = null,
        Func<IEnumerable<MenuEntryViewModel>>? childrenProvider = null,
        Func<string>? titleProvider = null)
    {
        _title = title;
        Command = command;
        _isCheckedFixed = isChecked;
        IsSeparator = isSeparator;
        ShortcutText = shortcutText;
        HelpKey = helpKey;
        _isCheckedProvider = isCheckedProvider;
        _childrenProvider = childrenProvider;
        _titleProvider = titleProvider;
        Children = [.. children];
    }

    /// <summary>Beschriftung (bei Hauptmenü-Einträgen mit Zugriffstaste „_Datei“).</summary>
    public string Title => _titleProvider?.Invoke() ?? _title;

    /// <summary>Auszuführender Befehl (null bei Untermenüs und Trennlinien).</summary>
    public ICommand? Command { get; }

    /// <summary>Häkchen (aktuelle Auswahl oder eingeschaltet).</summary>
    public bool IsChecked => _isCheckedProvider?.Invoke() ?? _isCheckedFixed;

    /// <summary>True, wenn der Eintrag ein- und ausgeschaltet werden kann (zeigt Platz für das Häkchen).</summary>
    public bool IsCheckable => _isCheckedProvider is not null;

    /// <summary>Trennlinie statt Eintrag.</summary>
    public bool IsSeparator { get; }

    /// <summary>Tastenkürzel als Text („Strg+S“); leer ohne Kürzel.</summary>
    public string ShortcutText { get; }

    /// <summary>Ressourcenschlüssel des Hilfetexts für den Tooltip; leer ohne Hilfe.</summary>
    public string HelpKey { get; }

    /// <summary>Kennung des Symbols vor dem Namen (Effektart, „plugin“); null ohne Symbol.</summary>
    public string? GlyphKind { get; init; }

    /// <summary>Untermenü.</summary>
    public ObservableCollection<MenuEntryViewModel> Children { get; }

    /// <summary>True, wenn ein Untermenü vorhanden ist.</summary>
    public bool HasChildren => Children.Count > 0 || _childrenProvider is not null;

    /// <summary>Normaler Eintrag.</summary>
    public static MenuEntryViewModel Item(string title, ICommand command, bool isChecked = false) => new(title, command, isChecked, false, []);

    /// <summary>Eintrag mit Symbol vor dem Namen.</summary>
    public static MenuEntryViewModel GlyphItem(string title, ICommand command, string glyphKind) => new(title, command, false, false, []) { GlyphKind = glyphKind };

    /// <summary>Eintrag eines Befehls mit Tastenkürzel, Hilfe und optionalem Ein/Aus-Zustand.</summary>
    public static MenuEntryViewModel Action(string title, ICommand command, string shortcutText, string helpKey, Func<bool>? isCheckedProvider = null, Func<string>? titleProvider = null)
        => new(title, command, false, false, [], shortcutText, helpKey, isCheckedProvider, titleProvider: titleProvider);

    /// <summary>Untermenü.</summary>
    public static MenuEntryViewModel Submenu(string title, IReadOnlyList<MenuEntryViewModel> children, string? glyphKind = null)
        => new(title, null, false, false, children) { GlyphKind = glyphKind };

    /// <summary>Untermenü, dessen Inhalt bei jedem Öffnen neu erzeugt wird.</summary>
    public static MenuEntryViewModel DynamicSubmenu(string title, Func<IEnumerable<MenuEntryViewModel>> childrenProvider, string helpKey = "")
        => new(title, null, false, false, childrenProvider(), helpKey: helpKey, childrenProvider: childrenProvider);

    /// <summary>Trennlinie.</summary>
    public static MenuEntryViewModel Separator() => new(string.Empty, null, false, true, []);

    /// <summary>Erzeugt dynamische Untermenüs neu und aktualisiert Häkchen und Beschriftungen (beim Öffnen).</summary>
    public void RefreshDynamicChildren()
    {
        if (_childrenProvider is not null)
        {
            Children.Clear();
            foreach (MenuEntryViewModel child in RemoveRedundantSeparators(_childrenProvider()))
            {
                Children.Add(child);
            }
        }

        foreach (MenuEntryViewModel child in Children)
        {
            child.RefreshState();
        }
    }

    /// <summary>Aktualisiert Häkchen und Beschriftung.</summary>
    public void RefreshState()
    {
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(Title));
    }

    // Trennlinien am Anfang, am Ende und doppelte Trennlinien entstehen, wenn kontextabhängige Abschnitte leer sind.
    private static List<MenuEntryViewModel> RemoveRedundantSeparators(IEnumerable<MenuEntryViewModel> entries)
    {
        List<MenuEntryViewModel> cleanedEntries = [];
        foreach (MenuEntryViewModel entry in entries)
        {
            if (entry.IsSeparator && (cleanedEntries.Count == 0 || cleanedEntries[^1].IsSeparator))
            {
                continue;
            }

            cleanedEntries.Add(entry);
        }

        while (cleanedEntries.Count > 0 && cleanedEntries[^1].IsSeparator)
        {
            cleanedEntries.RemoveAt(cleanedEntries.Count - 1);
        }

        return cleanedEntries;
    }
}
