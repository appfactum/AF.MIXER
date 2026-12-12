using System.Windows.Input;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Treffer der Befehlssuche.</summary>
/// <param name="Title">Name des Befehls.</param>
/// <param name="Group">Menü, in dem er steht.</param>
/// <param name="ShortcutText">Tastenkürzel.</param>
/// <param name="Command">Befehl.</param>
public sealed record CommandPaletteEntry(string Title, string Group, string ShortcutText, ICommand Command);

/// <summary>
/// Befehlssuche (Strg+K) in der Kopfzeile: findet jeden ausführbaren Menübefehl über Namen, Menü und Synonyme
/// und führt ihn mit Eingabe aus.
/// </summary>
public sealed class CommandPaletteViewModel : ObservableObject
{
    private const int MaximumResultCount = 12;

    // Synonyme je Befehl (deutsch und englisch), damit auch Umgangssprache trifft.
    private static readonly Dictionary<string, string> Synonyms = new(StringComparer.Ordinal)
    {
        ["project.new"] = "neu leer anlegen new blank create",
        ["project.open"] = "laden öffnen load open",
        ["project.save"] = "sichern speichern store save",
        ["project.export"] = "wav mp3 bounce rendern mixdown exportieren export render",
        ["edit.undo"] = "zurück rückgängig undo back",
        ["edit.redo"] = "wiederholen redo again",
        ["edit.delete"] = "entfernen löschen remove delete erase",
        ["edit.duplicate"] = "kopieren verdoppeln copy duplicate clone",
        ["view.mixer"] = "kanäle fader pult mixer channels console",
        ["view.playground"] = "spielplatz bühne live auftritt schleifen loops szenen jam playground stage performance scenes",
        ["view.pianoRoll"] = "noten editor notes midi editor piano roll",
        ["view.deviceChain"] = "effekte plugins instrument geräte effects devices chain",
        ["transport.toggle"] = "abspielen start stopp play stop pause",
        ["transport.record"] = "aufnahme aufnehmen record rec",
        ["transport.metronome"] = "klick takt metronom click metronome",
        ["transport.loop"] = "schleife wiederholen cycle loop repeat",
        ["transport.computerKeyboard"] = "tastatur klavier spielen keyboard typing piano virtuell virtual midi klaviatur onscreen bildschirm",
        ["options.settings"] = "einstellungen optionen preferences settings options",
        ["options.audio"] = "soundkarte gerät treiber asio latenz audio device driver latency",
        ["options.theme"] = "dunkel hell farbe dark light theme colour color",
        ["options.language"] = "sprache deutsch englisch language german english",
        ["notes.quantize"] = "raster ausrichten quantisieren quantize snap grid",
        ["track.mute"] = "stumm leise mute silence",
        ["track.solo"] = "solo allein solo alone",
        ["help.shortcuts"] = "kürzel tasten hilfe shortcuts keys help",
        ["help.center"] = "hilfe f1 erklärung artikel suche help article explain search manual handbuch",
    };

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private string _queryText = string.Empty;
    private bool _isOpen;
    private int _selectedIndex;
    private IReadOnlyList<CommandPaletteEntry> _results = [];

    /// <summary>Erzeugt die Befehlssuche.</summary>
    public CommandPaletteViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        OpenCommand = new RelayCommand(() =>
        {
            QueryText = string.Empty;
            IsOpen = true;
        });
        CloseCommand = new RelayCommand(() => IsOpen = false);
        ExecuteSelectedCommand = new RelayCommand(ExecuteSelected);
        ExecuteEntryCommand = new RelayCommand<CommandPaletteEntry>(Execute);
        MoveSelectionCommand = new RelayCommand<int>(offset => SelectedIndex = Math.Clamp(_selectedIndex + offset, 0, Math.Max(0, _results.Count - 1)));
    }

    /// <summary>Öffnet die Suche (Fokus ins Suchfeld).</summary>
    public IRelayCommand OpenCommand { get; }

    /// <summary>Schließt die Suche.</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Führt den markierten Treffer aus (Eingabe).</summary>
    public IRelayCommand ExecuteSelectedCommand { get; }

    /// <summary>Führt einen angeklickten Treffer aus.</summary>
    public IRelayCommand<CommandPaletteEntry> ExecuteEntryCommand { get; }

    /// <summary>Bewegt die Markierung (Parameter: −1 oder +1).</summary>
    public IRelayCommand<int> MoveSelectionCommand { get; }

    /// <summary>Ergebnisliste offen.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (SetProperty(ref _isOpen, value) && value)
            {
                Search();
            }
        }
    }

    /// <summary>Suchtext.</summary>
    public string QueryText
    {
        get => _queryText;
        set
        {
            if (SetProperty(ref _queryText, value ?? string.Empty))
            {
                IsOpen = true;
                Search();
            }
        }
    }

    /// <summary>Treffer.</summary>
    public IReadOnlyList<CommandPaletteEntry> Results
    {
        get => _results;
        private set
        {
            if (SetProperty(ref _results, value))
            {
                OnPropertyChanged(nameof(HasNoResults));
            }
        }
    }

    /// <summary>True, wenn nichts gefunden wurde.</summary>
    public bool HasNoResults => _results.Count == 0;

    /// <summary>Markierter Treffer.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set => SetProperty(ref _selectedIndex, value);
    }

    /// <summary>Alle Einträge, die gefunden werden können (Befehle und „Spur hinzufügen“).</summary>
    public IEnumerable<(CommandPaletteEntry Entry, string SearchText)> AllEntries()
    {
        foreach (AppCommandDefinition definition in _main.CommandDefinitions)
        {
            if (!definition.Command.CanExecute(null))
            {
                continue;
            }

            string title = _localizationService[definition.TitleKey];
            string group = _localizationService[definition.GroupKey].Replace("_", string.Empty, StringComparison.Ordinal);
            string shortcutText = definition.Shortcuts.Count > 0 ? definition.Shortcuts[0].ToDisplayText(_localizationService) : string.Empty;
            string searchText = title + " " + group + " " + Synonyms.GetValueOrDefault(definition.Identifier, string.Empty);
            yield return (new CommandPaletteEntry(title, group, shortcutText, definition.Command), searchText);
        }

        string addTrackTitle = _localizationService["Menu_TrackAdd"].Replace("_", string.Empty, StringComparison.Ordinal);
        foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds)
        {
            string instrumentName = kindInfo.Name.ForCulture(_localizationService.CurrentCulture);
            InstrumentKindInfo capturedKind = kindInfo;
            yield return (
                new CommandPaletteEntry(addTrackTitle + ": " + instrumentName, _localizationService["Menu_Track"].Replace("_", string.Empty, StringComparison.Ordinal), string.Empty, new RelayCommand(() => _main.AddTrack(capturedKind.Kind))),
                addTrackTitle + " " + instrumentName + " spur track instrument");
        }

        foreach (AF.Mixer.PluginInterop.PluginDescription plugin in AF.Mixer.Plugins.PluginRuntime.Registry.Plugins.Where(plugin => plugin.Kind == AF.Mixer.PluginInterop.PluginKind.Instrument))
        {
            AF.Mixer.PluginInterop.PluginDescription capturedPlugin = plugin;
            yield return (
                new CommandPaletteEntry(addTrackTitle + ": " + plugin.Name, _localizationService["Menu_Track"].Replace("_", string.Empty, StringComparison.Ordinal), string.Empty, new RelayCommand(() => _main.AddPluginTrack(capturedPlugin))),
                addTrackTitle + " " + plugin.Name + " " + plugin.Vendor + " plugin vst3 clap instrument");
        }
    }

    /// <summary>Bewertung eines Eintrags: alle Wörter der Suche müssen vorkommen; Wortanfänge zählen mehr.</summary>
    public static int Score(string searchText, string query)
    {
        ArgumentNullException.ThrowIfNull(searchText);
        ArgumentNullException.ThrowIfNull(query);
        string[] queryWords = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (queryWords.Length == 0)
        {
            return 1;
        }

        int score = 0;
        foreach (string queryWord in queryWords)
        {
            int index = searchText.IndexOf(queryWord, StringComparison.CurrentCultureIgnoreCase);
            if (index < 0)
            {
                return 0;
            }

            bool isWordStart = index == 0 || !char.IsLetterOrDigit(searchText[index - 1]);
            score += isWordStart ? 10 : 3;
            if (index == 0)
            {
                score += 5;
            }
        }

        return score;
    }

    private void Search()
    {
        string query = _queryText.Trim();
        Results = [.. AllEntries()
            .Select(candidate => (candidate.Entry, Score: Score(candidate.SearchText, query)))
            .Where(candidate => candidate.Score > 0)
            .OrderByDescending(candidate => candidate.Score)
            .Take(MaximumResultCount)
            .Select(candidate => candidate.Entry)];
        SelectedIndex = 0;
    }

    private void ExecuteSelected()
    {
        if (_selectedIndex >= 0 && _selectedIndex < _results.Count)
        {
            Execute(_results[_selectedIndex]);
        }
    }

    private void Execute(CommandPaletteEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        IsOpen = false;
        _queryText = string.Empty;
        OnPropertyChanged(nameof(QueryText));
        if (entry.Command.CanExecute(null))
        {
            entry.Command.Execute(null);
        }
    }
}
