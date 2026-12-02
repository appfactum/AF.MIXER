using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Help;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 17: F1-Hilfe – Hilfe-Center mit Artikeln, Suche und der Erklärung des Elements unter der Maus.</summary>
public sealed partial class MainViewModel
{
    private HelpCenterViewModel? _helpCenter;
    private IReadOnlyList<string>? _helpKeys;

    /// <summary>Hilfe-Center (beim ersten Öffnen erzeugt).</summary>
    public HelpCenterViewModel HelpCenter => _helpCenter ??= new HelpCenterViewModel(this, _localizationService);

    /// <summary>Öffnet das Hilfe-Center (Startseite bzw. zuletzt gezeigter Artikel).</summary>
    public IRelayCommand OpenHelpCommand { get; private set; } = null!;

    /// <summary>Schlüssel aller Hilfetexte der Bedienelemente („Help_…“).</summary>
    internal IReadOnlyList<string> HelpKeys => _helpKeys ??= [.. _localizationService.ResourceKeys.Where(key => key.StartsWith("Help_", StringComparison.Ordinal))];

    /// <summary>Alle Tastenkürzel nach Gruppen.</summary>
    internal IReadOnlyList<ShortcutListEntry> ShortcutList => BuildShortcutList();

    /// <summary>
    /// F1: erklärt das Bedienelement mit dem Hilfetext <paramref name="helpKey"/> im Hilfe-Center; ohne Element die
    /// Startseite.
    /// </summary>
    /// <param name="helpKey">Hilfeschlüssel des Elements („Help_Play“) oder null.</param>
    /// <param name="title">Titel wie im Tooltip.</param>
    /// <param name="shortcutText">Kürzel wie im Tooltip.</param>
    public void OpenHelpForElement(string? helpKey, string? title, string? shortcutText)
    {
        if (helpKey is { Length: > 0 })
        {
            HelpCenter.ShowElement(helpKey, title ?? string.Empty, shortcutText ?? string.Empty);
        }

        _dialogService.ShowHelpCenter(HelpCenter);
    }

    /// <summary>Führt einen Befehl der Befehlstabelle aus („view.mixer“).</summary>
    internal void ExecuteCommandById(string commandIdentifier)
    {
        if (_commandsByIdentifier.TryGetValue(commandIdentifier, out AppCommandDefinition? definition) && definition.Command.CanExecute(null))
        {
            definition.Command.Execute(null);
        }
    }

    /// <summary>Startet einen Lernpfad im Coach und zeigt ihn.</summary>
    internal void StartCoachPath(string pathIdentifier)
    {
        LearningPathChoice? choice = Coach.PathChoices.FirstOrDefault(candidate => candidate.Identifier == pathIdentifier);
        if (choice is null)
        {
            return;
        }

        Coach.StartPathCommand.Execute(choice);
        if (Complexity.Browser.IsAtLeastStandard)
        {
            IsHistoryOpen = false;
            IsCoachOpen = true;
        }
        else
        {
            IsHistoryOpen = false;
            IsBrowserVisible = true;
        }
    }

    private void InitializeHelp()
    {
        OpenHelpCommand = new RelayCommand(() => OpenHelpForElement(null, null, null));
        _localizationService.CultureChanged += (_, _) => _helpCenter?.RefreshTexts();
    }
}
