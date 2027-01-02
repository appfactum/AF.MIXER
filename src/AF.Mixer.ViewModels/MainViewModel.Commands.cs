using System.Windows.Input;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Befehle, Tastenkürzel und Hauptmenü. Alle Kürzel sind genau einmal hier beschrieben; daraus entstehen die
/// Tastaturbelegung des Fensters, die Anzeige im Menü, die Tooltips und die Kürzel-Übersicht.
/// </summary>
public sealed partial class MainViewModel
{
    private readonly Dictionary<string, AppCommandDefinition> _commandsByIdentifier = [];
    private readonly Dictionary<ICommand, string> _commandIdentifiersByCommand = new(ReferenceEqualityComparer.Instance);
    private readonly List<AppCommandDefinition> _commandsInOrder = [];
    private readonly Dictionary<string, ShortcutKey[]> _defaultShortcuts = [];
    private IReadOnlyList<MenuEntryViewModel> _mainMenu = [];

    /// <summary>Hauptmenü; die vorhandenen Menüs hängen von der aktiven Ansicht ab.</summary>
    public IReadOnlyList<MenuEntryViewModel> MainMenu
    {
        get => _mainMenu;
        private set => SetProperty(ref _mainMenu, value);
    }

    /// <summary>Standardkürzel eines Befehls (für „Zurücksetzen“ in den Einstellungen).</summary>
    public IReadOnlyList<ShortcutKey> DefaultShortcutsFor(string identifier) => _defaultShortcuts.TryGetValue(identifier, out ShortcutKey[]? shortcuts) ? shortcuts : [];

    /// <summary>
    /// Belegt ein Kürzel neu (Einstellungen → Tastenkürzel). null setzt auf den Standard zurück. Liefert den
    /// Befehl, dem das Kürzel bisher gehörte (dessen Kürzel entfällt), oder null.
    /// </summary>
    public string? AssignShortcut(string identifier, ShortcutKey? newShortcut)
    {
        string? previousOwner = AssignShortcutCore(identifier, newShortcut);
        SaveSettings();
        OnPropertyChanged(nameof(KeyboardShortcuts));
        RebuildMainMenu();
        return previousOwner;
    }

    /// <summary>Name der zuletzt gewählten Kürzel-Vorlage.</summary>
    public string KeymapTemplateName => _localizationService[Control.KeymapTemplates.Find(_settings.KeymapTemplate).NameKey];

    /// <summary>
    /// Übernimmt eine Vorlage für Tastenkürzel (AF.MIXER, Ableton Live, Pro Tools, Logic Pro): alle eigenen
    /// Belegungen werden verworfen, dann die Kürzel der Vorlage gesetzt.
    /// </summary>
    public void ApplyKeymapTemplate(string identifier)
    {
        Control.KeymapTemplate template = Control.KeymapTemplates.Find(identifier);
        _settings.ShortcutOverrides.Clear();
        foreach (AppCommandDefinition definition in _commandsInOrder.ToArray())
        {
            ReplaceDefinition(definition with { Shortcuts = DefaultShortcutsFor(definition.Identifier) });
        }

        foreach ((string commandIdentifier, string shortcutText) in template.Shortcuts)
        {
            if (!_commandsByIdentifier.TryGetValue(commandIdentifier, out AppCommandDefinition? definition))
            {
                continue;
            }

            if (ShortcutKey.TryParse(shortcutText, out ShortcutKey shortcut))
            {
                AssignShortcutCore(commandIdentifier, shortcut);
            }
            else
            {
                ReplaceDefinition(definition with { Shortcuts = [] });
                _settings.ShortcutOverrides[commandIdentifier] = string.Empty;
            }
        }

        _settings.KeymapTemplate = template.Identifier;
        SaveSettings();
        OnPropertyChanged(nameof(KeyboardShortcuts));
        OnPropertyChanged(nameof(KeymapTemplateName));
        RebuildMainMenu();
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_KeymapApplied"], _localizationService[template.NameKey]);
    }

    private string? AssignShortcutCore(string identifier, ShortcutKey? newShortcut)
    {
        if (!_commandsByIdentifier.TryGetValue(identifier, out AppCommandDefinition? definition))
        {
            return null;
        }

        string? previousOwner = null;
        if (newShortcut is ShortcutKey shortcut)
        {
            AppCommandDefinition? owner = _commandsInOrder.FirstOrDefault(other => other.Identifier != identifier && other.Shortcuts.Contains(shortcut));
            if (owner is not null)
            {
                previousOwner = owner.Identifier;
                ReplaceDefinition(owner with { Shortcuts = [.. owner.Shortcuts.Where(existing => existing != shortcut)] });
                _settings.ShortcutOverrides[owner.Identifier] = owner.Shortcuts.Where(existing => existing != shortcut).Select(existing => existing.ToStorageText()).FirstOrDefault() ?? string.Empty;
            }

            ReplaceDefinition(definition with { Shortcuts = [shortcut] });
            _settings.ShortcutOverrides[identifier] = shortcut.ToStorageText();
        }
        else
        {
            ReplaceDefinition(definition with { Shortcuts = DefaultShortcutsFor(identifier) });
            _settings.ShortcutOverrides.Remove(identifier);
        }

        return previousOwner;
    }

    private void ReplaceDefinition(AppCommandDefinition newDefinition)
    {
        _commandsByIdentifier[newDefinition.Identifier] = newDefinition;
        int index = _commandsInOrder.FindIndex(existing => existing.Identifier == newDefinition.Identifier);
        if (index >= 0)
        {
            _commandsInOrder[index] = newDefinition;
        }
    }

    /// <summary>Alle Befehle in Menü-Reihenfolge (Befehlssuche, Einstellungen → Tastenkürzel).</summary>
    public IReadOnlyList<AppCommandDefinition> CommandDefinitions => _commandsInOrder;

    /// <summary>Alle Tastenkürzel, die das Fenster belegen soll.</summary>
    public IReadOnlyList<KeyboardShortcutBinding> KeyboardShortcuts =>
        [.. _commandsInOrder.Where(definition => !definition.IsShortcutHandledBySystem)
            .SelectMany(definition => definition.Shortcuts.Select(shortcut => new KeyboardShortcutBinding(shortcut, definition.Command)))];

    /// <summary>Farbschema-Modus: Hell, wie Windows, Dunkel.</summary>
    public ThemePreference ThemeMode
    {
        get => _themeService.Mode;
        set
        {
            if (value != _themeService.Mode)
            {
                _themeService.ApplyThemeMode(value);
                RaiseThemeChanged();
            }
        }
    }

    /// <summary>Stellung des Dreifach-Schalters: 0 = Hell, 1 = System, 2 = Dunkel.</summary>
    public int ThemeModeIndex
    {
        get => (int)ThemeMode;
        set
        {
            if (value >= 0)
            {
                ThemeMode = (ThemePreference)Math.Clamp(value, 0, 2);
            }
        }
    }

    /// <summary>Beschreibung des aktuellen Farbschemas (Tooltip des Schalters).</summary>
    public string ThemeModeText => _localizationService[ThemeMode switch
    {
        ThemePreference.Light => "Theme_Light",
        ThemePreference.Dark => "Theme_Dark",
        _ => "Theme_System",
    }];

    /// <summary>Speichert unter einem neuen Namen.</summary>
    public IAsyncRelayCommand SaveProjectAsCommand { get; private set; } = null!;

    /// <summary>Beendet die Anwendung.</summary>
    public IRelayCommand ExitCommand { get; private set; } = null!;

    /// <summary>Löscht die Auswahl der aktiven Ansicht (Noten oder Clip).</summary>
    public IRelayCommand DeleteSelectionCommand { get; private set; } = null!;

    /// <summary>Ausschneiden im sichtbaren Editor (Noten, Schläge, Audio-Bereich) oder den gewählten Clip.</summary>
    public IRelayCommand CutSelectionCommand { get; private set; } = null!;

    /// <summary>Kopieren im sichtbaren Editor oder den gewählten Clip.</summary>
    public IRelayCommand CopySelectionCommand { get; private set; } = null!;

    /// <summary>Einfügen im sichtbaren Editor oder auf der gewählten Spur, an der Abspielposition.</summary>
    public IRelayCommand PasteCommand { get; private set; } = null!;

    /// <summary>Dupliziert die Auswahl der aktiven Ansicht.</summary>
    public IRelayCommand DuplicateSelectionCommand { get; private set; } = null!;

    /// <summary>Wählt alle Noten im Editor.</summary>
    public IRelayCommand SelectAllCommand { get; private set; } = null!;

    /// <summary>Öffnet den gewählten Clip im Editor.</summary>
    public IRelayCommand OpenSelectedClipCommand { get; private set; } = null!;

    /// <summary>Vergrößert die Zeitachse der aktiven Ansicht.</summary>
    public IRelayCommand ZoomInCommand { get; private set; } = null!;

    /// <summary>Verkleinert die Zeitachse der aktiven Ansicht.</summary>
    public IRelayCommand ZoomOutCommand { get; private set; } = null!;

    /// <summary>Zeigt alles (Zeitachse einpassen).</summary>
    public IRelayCommand ZoomToFitCommand { get; private set; } = null!;

    /// <summary>Schaltet das Metronom ein oder aus.</summary>
    public IRelayCommand ToggleMetronomeCommand { get; private set; } = null!;

    /// <summary>Schaltet die Computer-Tastatur als Klavier ein oder aus.</summary>
    public IRelayCommand ToggleComputerKeyboardCommand { get; private set; } = null!;

    /// <summary>Schaltet die gewählte Spur stumm.</summary>
    public IRelayCommand ToggleMuteSelectedTrackCommand { get; private set; } = null!;

    /// <summary>Schaltet die gewählte Spur solo.</summary>
    public IRelayCommand ToggleSoloSelectedTrackCommand { get; private set; } = null!;

    /// <summary>Wählt die vorherige Spur.</summary>
    public IRelayCommand SelectPreviousTrackCommand { get; private set; } = null!;

    /// <summary>Wählt die nächste Spur.</summary>
    public IRelayCommand SelectNextTrackCommand { get; private set; } = null!;

    /// <summary>Löscht die gewählte Spur.</summary>
    public IRelayCommand DeleteSelectedTrackCommand { get; private set; } = null!;

    /// <summary>Zeigt alle Tastenkürzel.</summary>
    public IRelayCommand ShowKeyboardShortcutsCommand { get; private set; } = null!;

    /// <summary>Zeigt Informationen über AF.MIXER.</summary>
    public IRelayCommand ShowAboutCommand { get; private set; } = null!;

    /// <summary>Setzt den Farbschema-Modus (Parameter: <see cref="ViewModels.Services.ThemePreference"/>).</summary>
    public IRelayCommand<ThemePreference> SetThemeModeCommand { get; private set; } = null!;

    /// <summary>Setzt die Sprache (Parameter: „de“ oder „en“).</summary>
    public IRelayCommand<string> SetLanguageCommand { get; private set; } = null!;

    /// <summary>Tastenkürzel eines Befehls als Text („Strg+S“) – für Tooltips; leer ohne Kürzel.</summary>
    public string ShortcutTextFor(ICommand? command)
        => command is not null && _commandIdentifiersByCommand.TryGetValue(command, out string? identifier) ? ShortcutTextForIdentifier(identifier) : string.Empty;

    /// <summary>Hilfeschlüssel eines gebundenen Befehls (Befehlstabelle) – Super-Tooltips ohne eigenen Schlüssel; leer, wenn unbekannt.</summary>
    public string HelpKeyFor(ICommand? command)
        => command is not null && _commandIdentifiersByCommand.TryGetValue(command, out string? identifier)
           && _commandsByIdentifier.TryGetValue(identifier, out AppCommandDefinition? definition) ? definition.HelpKey : string.Empty;

    /// <summary>Hilfeschlüssel eines Befehls über seine Kennung; leer, wenn unbekannt.</summary>
    public string HelpKeyForIdentifier(string commandIdentifier)
        => _commandsByIdentifier.TryGetValue(commandIdentifier, out AppCommandDefinition? definition) ? definition.HelpKey : string.Empty;

    /// <summary>Tastenkürzel eines Befehls über seine Kennung („transport.metronome“).</summary>
    public string ShortcutTextForIdentifier(string commandIdentifier)
        => _commandsByIdentifier.TryGetValue(commandIdentifier, out AppCommandDefinition? definition) && definition.Shortcuts.Count > 0
            ? definition.Shortcuts[0].ToDisplayText(_localizationService)
            : string.Empty;

    /// <summary>Alle Kürzel für die Übersicht, nach Menüs gruppiert.</summary>
    public IReadOnlyList<ShortcutListEntry> BuildShortcutList()
        => [.. _commandsInOrder.Where(definition => definition.Shortcuts.Count > 0)
            .Select(definition => new ShortcutListEntry(
                StripAccessKey(_localizationService[definition.GroupKey]),
                _localizationService[definition.TitleKey],
                string.Join("  /  ", definition.Shortcuts.Select(shortcut => shortcut.ToDisplayText(_localizationService)))))];

    /// <summary>Baut das Hauptmenü neu (nach Ansichts- oder Sprachwechsel).</summary>
    public void RebuildMainMenu()
    {
        // Eine sofort fertige Plugin-Suche meldet sich schon, bevor die Befehle angelegt sind; das Menü entsteht danach ohnehin.
        if (_commandsByIdentifier.Count == 0)
        {
            return;
        }

        List<MenuEntryViewModel> topLevelMenus =
        [
            TopLevel("Menu_Project", BuildProjectMenu),
            TopLevel("Menu_Edit", BuildEditMenu),
            TopLevel("Menu_View", BuildViewMenu),
        ];
        if (IsPianoRollEditTarget)
        {
            topLevelMenus.Add(TopLevel("Menu_Notes", BuildNotesMenu));
        }

        if (IsDeviceChainVisible)
        {
            topLevelMenus.Add(TopLevel("Menu_Devices", BuildDevicesMenu));
        }

        topLevelMenus.Add(TopLevel("Menu_Track", BuildTrackMenu));
        topLevelMenus.Add(TopLevel("Menu_Transport", BuildTransportMenu));
        topLevelMenus.Add(TopLevel("Menu_Options", BuildOptionsMenu));
        topLevelMenus.Add(TopLevel("Menu_Help", BuildHelpMenu));
        MainMenu = topLevelMenus;
    }

    private static string StripAccessKey(string title) => title.Replace("_", string.Empty, StringComparison.Ordinal);

    private void InitializeAppCommands()
    {
        SaveProjectAsCommand = new AsyncRelayCommand(() => SaveProjectAsync(alwaysAskForPath: true));
        ExitCommand = new RelayCommand(() => _dialogService.RequestExit());
        // Im Audio-Editor entfernt Löschen den markierten Bereich; ohne Markierung gilt es wie bisher dem Clip.
        DeleteSelectionCommand = RoutedByView(() => IsAudioEditorShown && AudioEditor.HasSelection
            ? AudioEditor.CutSelectionCommand
            : ByEditTarget(PianoRoll.DeleteSelectedCommand, Arrangement.DeleteSelectedClipCommand));
        // Kopieren, Ausschneiden, Einfügen: wie „Löschen“ in dem Editor, den man sieht; im Arrangement für den gewählten Clip.
        CutSelectionCommand = RoutedByView(() => clipboardCommand(AudioEditor.CutRangeCommand, DrumEditor.CutSelectionCommand, PianoRoll.CutSelectedCommand, CutArrangementClipCommand));
        CopySelectionCommand = RoutedByView(() => clipboardCommand(AudioEditor.CopyRangeCommand, DrumEditor.CopySelectionCommand, PianoRoll.CopySelectedCommand, CopyArrangementClipCommand));
        PasteCommand = RoutedByView(() => clipboardCommand(AudioEditor.PasteRangeCommand, DrumEditor.PasteCommand, PianoRoll.PasteCommand, PasteArrangementClipCommand));
        DuplicateSelectionCommand = RoutedByView(() => ByEditTarget(PianoRoll.DuplicateSelectedCommand, Arrangement.DuplicateSelectedClipCommand));
        SelectAllCommand = RoutedByView(() => EditorOnly(PianoRoll.SelectAllCommand));
        OpenSelectedClipCommand = RoutedByView(() => IsArrangementEditTarget ? Arrangement.OpenSelectedClipCommand : null);
        ZoomInCommand = RoutedByView(() => ByEditTarget(PianoRoll.ZoomInCommand, Arrangement.ZoomInCommand));
        ZoomOutCommand = RoutedByView(() => ByEditTarget(PianoRoll.ZoomOutCommand, Arrangement.ZoomOutCommand));
        ZoomToFitCommand = RoutedByView(() => ByEditTarget(PianoRoll.ZoomToFitCommand, Arrangement.ZoomToFitCommand));
        ToggleMetronomeCommand = new RelayCommand(() => IsMetronomeEnabled = !IsMetronomeEnabled);
        ToggleComputerKeyboardCommand = new RelayCommand(() => IsComputerKeyboardEnabled = !IsComputerKeyboardEnabled);
        ToggleMuteSelectedTrackCommand = new RelayCommand(
            () =>
            {
                if (_selectedTrack is TrackViewModel track)
                {
                    track.IsMuted = !track.IsMuted;
                }
            },
            () => _selectedTrack is not null);
        ToggleSoloSelectedTrackCommand = new RelayCommand(
            () =>
            {
                if (_selectedTrack is TrackViewModel track)
                {
                    track.IsSoloed = !track.IsSoloed;
                }
            },
            () => _selectedTrack is not null);
        SelectPreviousTrackCommand = new RelayCommand(() => SelectTrackByOffset(-1), () => Tracks.Count > 1);
        SelectNextTrackCommand = new RelayCommand(() => SelectTrackByOffset(+1), () => Tracks.Count > 1);
        DeleteSelectedTrackCommand = new RelayCommand(
            () =>
            {
                if (_selectedTrack is not null)
                {
                    DeleteTrack(_selectedTrack);
                }
            },
            () => _selectedTrack is not null);
        ShowKeyboardShortcutsCommand = new RelayCommand(() => _dialogService.ShowKeyboardShortcuts(BuildShortcutList()));
        ShowAboutCommand = new RelayCommand(() => _dialogService.ShowAbout());
        SetThemeModeCommand = new RelayCommand<ThemePreference>(mode => ThemeMode = mode);
        SetLanguageCommand = new RelayCommand<string>(languageCode =>
        {
            if (languageCode is not null)
            {
                _localizationService.SetCulture(CultureInfo.GetCultureInfo(languageCode));
            }
        });

        _themeService.ThemeChanged += (_, _) => RaiseThemeChanged();

        // Projekt
        Define("project.new", "Menu_Project", "Menu_New", "Help_New", NewProjectCommand, ShortcutKey.Control("N"));
        Define("project.newCustom", "Menu_Project", "Menu_NewCustom", "Help_NewCustom", NewCustomProjectCommand, ShortcutKey.ControlShift("N"));
        Define("project.demo", "Menu_Project", "Menu_Demo", "Help_Demo", NewDemoProjectCommand);
        DefineExampleCommands();
        Define("project.open", "Menu_Project", "Menu_Open", "Help_Open", OpenProjectCommand, ShortcutKey.Control("O"));
        Define("project.save", "Menu_Project", "Menu_Save", "Help_Save", SaveProjectCommand, ShortcutKey.Control("S"));
        Define("project.saveAs", "Menu_Project", "Menu_SaveAs", "Help_SaveAs", SaveProjectAsCommand, ShortcutKey.ControlShift("S"));
        Define("project.export", "Menu_Project", "Menu_Export", "Help_Export", ExportAudioCommand, ShortcutKey.Control("E"));
        Define("project.masterAssistant", "Menu_Project", "Menu_MasterAssistant", "Help_MasterAssistant", OpenMasterAssistantCommand);
        Define("project.settings", "Menu_Project", "Menu_ProjectSettings", "Help_ProjectSettings", OpenProjectSettingsCommand, ShortcutKey.ControlShift("P"));
        Define("project.exportVideo", "Menu_Project", "Visualizer_ExportVideo", "Help_ExportVideo", ShowVideoExportCommand);
        Define("project.cancelExport", "Menu_Project", "Menu_CancelExport", "Help_CancelExport", CancelExportCommand);
        Define("project.importMidi", "Menu_Project", "Menu_ImportMidi", "Help_ImportMidi", ImportMidiCommand, ShortcutKey.ControlShift("I"));
        Define("project.exportMidi", "Menu_Project", "Menu_ExportMidi", "Help_ExportMidi", ExportMidiCommand);
        DefineSystemHandled("project.exit", "Menu_Project", "Menu_Exit", "Help_Exit", ExitCommand, ShortcutKey.Alt("F4"));

        // Bearbeiten
        Define("edit.undo", "Menu_Edit", "Menu_Undo", "Help_Undo", UndoCommand, ShortcutKey.Control("Z"));
        Define("edit.redo", "Menu_Edit", "Menu_Redo", "Help_Redo", RedoCommand, ShortcutKey.Control("Y"), ShortcutKey.ControlShift("Z"));
        Define("edit.history", "Menu_Edit", "Menu_History", "Help_ViewHistory", ToggleHistoryCommand, ShortcutKey.Control("H"));
        Define("edit.selectAll", "Menu_Edit", "Menu_SelectAll", "Help_SelectAll", SelectAllCommand, ShortcutKey.Control("A"));
        Define("edit.cut", "Menu_Edit", "Menu_Cut", "Help_Cut", CutSelectionCommand, ShortcutKey.Control("X"));
        Define("edit.copy", "Menu_Edit", "Menu_Copy", "Help_Copy", CopySelectionCommand, ShortcutKey.Control("C"));
        Define("edit.paste", "Menu_Edit", "Menu_Paste", "Help_Paste", PasteCommand, ShortcutKey.Control("V"));
        Define("edit.duplicate", "Menu_Edit", "Menu_Duplicate", "Help_Duplicate", DuplicateSelectionCommand, ShortcutKey.Control("D"));
        Define("edit.delete", "Menu_Edit", "Menu_Delete", "Help_Delete", DeleteSelectionCommand, new ShortcutKey("Delete"), new ShortcutKey("Back"));
        Define("edit.openClip", "Menu_Edit", "Menu_OpenClip", "Help_OpenClip", OpenSelectedClipCommand, new ShortcutKey("Enter"));
        Define("edit.split", "Menu_Edit", "Menu_SplitClip", "Help_SplitClip", SplitClipCommand, ShortcutKey.Control("T"));

        // Ansicht
        Define("view.arrangement", "Menu_View", "View_Arrangement", "Help_ViewArrangement", ShowArrangementCommand, ShortcutKey.Control("D1"));
        Define("view.mixer", "Menu_View", "View_Mixer", "Help_ViewMixer", ShowMixerCommand, ShortcutKey.Control("D2"));
        Define("view.mixerWindow", "Menu_View", "View_MixerWindow", "Help_MixerDetach", ToggleMixerWindowCommand, ShortcutKey.ControlShift("D2"));
        Define("view.playground", "Menu_View", "View_Playground", "Help_ViewPlayground", ShowPlaygroundCommand, ShortcutKey.Control("D7"));
        Define("view.pianoRoll", "Menu_View", "View_PianoRoll", "Help_ViewPianoRoll", ShowEditorCommand, ShortcutKey.Control("D3"));
        Define("view.deviceChainFull", "Menu_View", "View_DeviceChainFull", "Help_ViewDeviceChainFull", ShowDeviceChainFullscreenCommand);
        Define("view.deviceChain", "Menu_View", "View_DeviceChain", "Help_ViewDeviceChain", ShowDevicesCommand, ShortcutKey.Control("D4"));
        Define("view.automation", "Menu_View", "View_Automation", "Help_ViewAutomation", ShowAutomationCommand, ShortcutKey.Control("D5"));
        Define("view.routing", "Menu_View", "View_Routing", "Help_ViewRouting", ShowRoutingCommand, ShortcutKey.Control("D6"));
        Define("view.visualizer", "Menu_View", "View_Visualizer", "Help_ViewVisualizer", ShowVisualizerCommand, ShortcutKey.Control("D8"));
        Define("view.visualizerWindow", "Menu_View", "View_VisualizerWindow", "Help_VisualizerDetach", ToggleVisualizerWindowCommand, ShortcutKey.ControlShift("D8"));
        Define("view.dockAutomation", "Menu_View", "View_DockAutomation", "Help_DockAutomation", new RelayCommand(() => ShowDockTab(DockTab.Automation), () => AreExpertDockTabsVisible || IsMixerDetached), ShortcutKey.Alt("D5"));
        Define("view.clipLauncher", "Menu_View", "View_ClipLauncher", "Help_ViewClipLauncher", ToggleClipLauncherCommand, ShortcutKey.Alt("L"));
        Define("view.arrangementOverview", "Menu_View", "View_ArrangementOverview", "Help_ViewArrangementOverview", ToggleArrangementOverviewCommand);
        Define("view.dockRouting", "Menu_View", "View_DockRouting", "Help_DockRouting", new RelayCommand(() => ShowDockTab(DockTab.Routing), () => AreExpertDockTabsVisible), ShortcutKey.Alt("D6"));
        Define("mix.createBus", "Menu_View", "Bus_Create", "Help_BusCreate", CreateGroupBusCommand);
        Define("mix.createVca", "Menu_Track", "Vca_Create", "Help_VcaCreate", CreateVcaGroupCommand);
        Define("mix.insertBuildUp", "Menu_Edit", "BuildUp_Insert", "Help_BuildUpInsert", InsertBuildUpCommand);
        Define("view.dockMixer", "Menu_View", "View_DockMixer", "Help_DockMixer", new RelayCommand(() => ShowDockTab(DockTab.Mixer), () => AreTrackDetailsAvailable), ShortcutKey.Alt("D1"));
        Define("view.dockPianoRoll", "Menu_View", "View_DockPianoRoll", "Help_DockPianoRoll", new RelayCommand(() => ShowDockTab(DockTab.PianoRoll), () => AreTrackDetailsAvailable), ShortcutKey.Alt("D3"));
        Define("view.inspector", "Menu_View", "View_Inspector", "Help_Inspector", ToggleInspectorCommand, ShortcutKey.Control("I"));
        Define("view.browser", "Menu_View", "View_Browser", "Help_Browser", ToggleBrowserCommand, ShortcutKey.Control("B"));
        Define("view.coach", "Menu_View", "View_Coach", "Help_ViewCoach", ToggleCoachCommand, ShortcutKey.Alt("C"));
        Define("assist.accompanist", "Menu_Track", "Menu_Accompanist", "Help_AddAccompanist", OpenAccompanistCommand);
        Define("view.commandPalette", "Menu_View", "Menu_CommandSearch", "Help_CommandSearch", CommandPalette.OpenCommand, ShortcutKey.Control("K"));
        Define("view.zoomIn", "Menu_View", "Menu_ZoomIn", "Help_Zoom", ZoomInCommand, ShortcutKey.Control("OemPlus"), ShortcutKey.Control("Add"));
        Define("view.zoomOut", "Menu_View", "Menu_ZoomOut", "Help_Zoom", ZoomOutCommand, ShortcutKey.Control("OemMinus"), ShortcutKey.Control("Subtract"));
        Define("view.zoomFit", "Menu_View", "Menu_ZoomToFit", "Help_Zoom", ZoomToFitCommand, ShortcutKey.Control("D0"), ShortcutKey.Control("NumPad0"));
        Alias("view.zoomIn", Arrangement.ZoomInCommand, PianoRoll.ZoomInCommand);
        Alias("view.zoomOut", Arrangement.ZoomOutCommand, PianoRoll.ZoomOutCommand);
        Alias("view.zoomFit", Arrangement.ZoomToFitCommand, PianoRoll.ZoomToFitCommand);
        Alias("edit.delete", Arrangement.DeleteSelectedClipCommand, PianoRoll.DeleteSelectedCommand);
        Alias("edit.duplicate", Arrangement.DuplicateSelectedClipCommand, PianoRoll.DuplicateSelectedCommand);
        Alias("edit.selectAll", PianoRoll.SelectAllCommand);
        Alias("edit.cut", PianoRoll.CutSelectedCommand, AudioEditor.CutRangeCommand);
        Alias("edit.copy", PianoRoll.CopySelectedCommand, AudioEditor.CopyRangeCommand);
        Alias("edit.paste", PianoRoll.PasteCommand, AudioEditor.PasteRangeCommand);
        Alias("edit.openClip", Arrangement.OpenSelectedClipCommand);

        // Noten (nur im Editor)
        Define("notes.quantize", "Menu_Notes", "Menu_Quantize", "Help_Quantize", RoutedByView(() => EditorOnly(PianoRoll.QuantizeCommand)), new ShortcutKey("Q"));
        Define("notes.join", "Menu_Notes", "Menu_JoinNotes", "Help_JoinNotes", RoutedByView(() => EditorOnly(PianoRoll.JoinSelectedCommand)), ShortcutKey.Control("J"));
        Define("notes.up", "Menu_Notes", "Menu_TransposeUp", "Help_Transpose", RoutedByView(() => EditorOnly(PianoRoll.TransposeUpCommand)), new ShortcutKey("Up"));
        Define("notes.down", "Menu_Notes", "Menu_TransposeDown", "Help_Transpose", RoutedByView(() => EditorOnly(PianoRoll.TransposeDownCommand)), new ShortcutKey("Down"));
        Define("notes.octaveUp", "Menu_Notes", "Menu_OctaveUp", "Help_Transpose", RoutedByView(() => EditorOnly(PianoRoll.OctaveUpCommand)), ShortcutKey.Shift("Up"));
        Define("notes.octaveDown", "Menu_Notes", "Menu_OctaveDown", "Help_Transpose", RoutedByView(() => EditorOnly(PianoRoll.OctaveDownCommand)), ShortcutKey.Shift("Down"));
        Alias("notes.quantize", PianoRoll.QuantizeCommand);
        Alias("notes.up", PianoRoll.TransposeUpCommand);
        Alias("notes.down", PianoRoll.TransposeDownCommand);
        Alias("notes.octaveUp", PianoRoll.OctaveUpCommand);
        Alias("notes.octaveDown", PianoRoll.OctaveDownCommand);

        // Spur
        Define("track.previous", "Menu_Track", "Menu_TrackPrevious", "Help_TrackPrevious", SelectPreviousTrackCommand, ShortcutKey.Control("Up"));
        Define("track.next", "Menu_Track", "Menu_TrackNext", "Help_TrackNext", SelectNextTrackCommand, ShortcutKey.Control("Down"));
        Define("track.mute", "Menu_Track", "Menu_TrackMute", "Help_Mute", ToggleMuteSelectedTrackCommand, new ShortcutKey("M"));
        Define("track.solo", "Menu_Track", "Menu_TrackSolo", "Help_Solo", ToggleSoloSelectedTrackCommand, ShortcutKey.Shift("M"));
        Define("track.devices", "Menu_Track", "Menu_TrackDevices", "Help_TrackEffects", new RelayCommand(() => ShowTrackDevices(_selectedTrack), () => _selectedTrack is not null && AreTrackDetailsAvailable));
        Define("track.instrumentEditor", "Menu_Track", "Menu_InstrumentEditor", "Help_InstrumentEditor", OpenInstrumentEditorCommand, ShortcutKey.ControlShift("E"));
        Define("track.rondo", "Menu_Track", "Menu_Rondo", "Help_Rondo", OpenRondoCommand, ShortcutKey.ControlShift("O"));
        Define("track.recordingSource", "Menu_Track", "Menu_RecordingSource", "Help_Rec_Open", OpenRecordingWindowCommand, ShortcutKey.ControlShift("R"));
        Define("track.delete", "Menu_Track", "Menu_TrackDelete", "Help_TrackDelete", DeleteSelectedTrackCommand, ShortcutKey.Control("Delete"));

        // Transport
        Define("transport.toggle", "Menu_Transport", "Menu_PlayStop", "Help_TogglePlayback", TogglePlaybackCommand, new ShortcutKey("Space"));
        Define("transport.play", "Menu_Transport", "Transport_Play", "Help_Play", PlayCommand);
        Define("transport.stop", "Menu_Transport", "Transport_Stop", "Help_Stop", StopCommand);
        Define("transport.start", "Menu_Transport", "Transport_ReturnToStart", "Help_ReturnToStart", ReturnToStartCommand, new ShortcutKey("Home"));
        Define("transport.record", "Menu_Transport", "Transport_Record", "Help_Record", ToggleRecordCommand, new ShortcutKey("R"));
        Define("transport.metronome", "Menu_Transport", "Transport_MetronomeTooltip", "Help_Metronome", ToggleMetronomeCommand, new ShortcutKey("C"));
        Define("transport.loop", "Menu_Transport", "Transport_Loop", "Help_Loop", ToggleLoopCommand, ShortcutKey.Control("L"));
        Define("transport.loopSelection", "Menu_Transport", "Menu_LoopToSelection", "Help_LoopToSelection", SetLoopToSelectionCommand, new ShortcutKey("L", ShortcutModifiers.Control | ShortcutModifiers.Alt));
        Define("transport.capture", "Menu_Transport", "Record_Capture", "Help_Capture", CaptureCommand, ShortcutKey.Shift("R"));
        Define("transport.punch", "Menu_Transport", "Record_Punch", "Help_Punch", TogglePunchCommand, ShortcutKey.Alt("P"));
        Define("control.midiLearn", "Menu_Transport", "MidiLearn_Title", "Help_MidiLearn", ToggleMidiLearnCommand, ShortcutKey.ControlShift("M"));
        Define("control.sysex", "Menu_Transport", "Sysex_Title", "Help_Sysex", ShowSystemExclusiveCommand);
        Define("transport.computerKeyboard", "Menu_Transport", "Menu_ComputerKeyboard", "Help_ComputerKeyboard", ToggleComputerKeyboardCommand, ShortcutKey.ControlShift("K"));

        // Optionen und Hilfe
        Define("options.settings", "Menu_Options", "Menu_Settings", "Help_Settings", ShowSettingsCommand, ShortcutKey.Control("OemComma"));
        Define("options.audio", "Menu_Options", "Menu_AudioSettings", "Help_AudioSettings", ShowAudioSettingsCommand);
        Define("options.language", "Menu_Options", "Language_SwitchTooltip", "Help_Language", ToggleLanguageCommand, ShortcutKey.ControlShift("L"));
        Define("options.theme", "Menu_Options", "Menu_ToggleTheme", "Help_Theme", ToggleThemeCommand, ShortcutKey.ControlShift("T"));
        Define("help.center", "Menu_Help", "Menu_HelpCenter", "Help_HelpCenter", OpenHelpCommand, new ShortcutKey("F1"));
        Define("help.shortcuts", "Menu_Help", "Menu_KeyboardShortcuts", "Help_KeyboardShortcuts", ShowKeyboardShortcutsCommand, ShortcutKey.Shift("F1"));
        Define("help.updates", "Menu_Help", "Menu_CheckForUpdates", "Help_CheckForUpdates", Updates.CheckNowCommand);
        Define("help.about", "Menu_Help", "Menu_About", "Help_About", ShowAboutCommand);

        RebuildMainMenu();
    }

    private static RelayCommand RoutedByView(Func<ICommand?> resolveCommand)
        => new(() => resolveCommand()?.Execute(null), () => resolveCommand()?.CanExecute(null) == true);

    // Im Dock liegt der Audio-Clip zugleich im Arrangement: Mit Markierung gilt der Befehl dem Bereich, sonst dem Clip.
    private ICommand? clipboardCommand(ICommand audioCommand, ICommand drumCommand, ICommand noteCommand, ICommand arrangementCommand)
        => IsAudioEditorShown && (AudioEditor.HasSelection || _activeView == WorkspaceView.PianoRoll || _editFocus == EditFocus.PianoRoll) ? audioCommand
            : IsPianoRollEditTarget ? (PianoRoll.IsDrumTrack ? drumCommand : noteCommand)
            : IsArrangementEditTarget ? arrangementCommand
            : null;

    private RelayCommand CutArrangementClipCommand => field ??= new RelayCommand(() => Arrangement.CutClip(Arrangement.SelectedClip!), () => Arrangement.SelectedClip is not null);

    private RelayCommand CopyArrangementClipCommand => field ??= new RelayCommand(() => Arrangement.CopyClip(Arrangement.SelectedClip!), () => Arrangement.SelectedClip is not null);

    private RelayCommand PasteArrangementClipCommand => field ??= new RelayCommand(
        () => Arrangement.PasteClip(_selectedTrack!, Math.Max(0.0, Arrangement.PlayheadBeat)),
        () => _selectedTrack is not null && Arrangement.CanPasteClip(_selectedTrack));

    private ICommand? EditorOnly(ICommand editorCommand) => IsPianoRollEditTarget ? editorCommand : null;

    private ICommand? ByEditTarget(ICommand pianoRollCommand, ICommand arrangementCommand)
        => IsPianoRollEditTarget ? pianoRollCommand : IsArrangementEditTarget ? arrangementCommand : null;

    private void Define(string identifier, string groupKey, string titleKey, string helpKey, ICommand command, params ShortcutKey[] shortcuts)
    {
        _defaultShortcuts[identifier] = shortcuts;

        // Eigene Belegung aus den Einstellungen ersetzt das Standardkürzel (leer = ohne Kürzel).
        if (_settings.ShortcutOverrides.TryGetValue(identifier, out string? overrideText))
        {
            shortcuts = ShortcutKey.TryParse(overrideText, out ShortcutKey overrideShortcut) ? [overrideShortcut] : [];
        }

        AppCommandDefinition definition = new(identifier, groupKey, titleKey, helpKey, command, shortcuts);
        _commandsByIdentifier[identifier] = definition;
        _commandsInOrder.Add(definition);
        _commandIdentifiersByCommand.TryAdd(command, identifier);
    }

    private void DefineSystemHandled(string identifier, string groupKey, string titleKey, string helpKey, ICommand command, ShortcutKey shortcut)
    {
        AppCommandDefinition definition = new(identifier, groupKey, titleKey, helpKey, command, [shortcut], IsShortcutHandledBySystem: true);
        _commandsByIdentifier[identifier] = definition;
        _commandsInOrder.Add(definition);
        _commandIdentifiersByCommand.TryAdd(command, identifier);
    }

    // Dieselbe Funktion über einen anderen Befehl (z. B. Zoom-Knopf im Arrangement): Tooltip zeigt dasselbe Kürzel.
    private void Alias(string identifier, params ICommand[] aliasCommands)
    {
        foreach (ICommand aliasCommand in aliasCommands)
        {
            _commandIdentifiersByCommand.TryAdd(aliasCommand, identifier);
        }
    }

    private MenuEntryViewModel TopLevel(string titleKey, Func<IEnumerable<MenuEntryViewModel>> buildChildren)
        => MenuEntryViewModel.DynamicSubmenu(_localizationService[titleKey], buildChildren);

    // Tastenkürzel eines Befehls als Text (für Kontextmenüs mit eigenem Befehl).
    private string ShortcutTextOf(string identifier)
        => _commandsByIdentifier.TryGetValue(identifier, out AppCommandDefinition? definition) && definition.Shortcuts.Count > 0
            ? definition.Shortcuts[0].ToDisplayText(_localizationService)
            : string.Empty;

    /// <summary>Einträge für eine Überblendung zweier Clips: Verlauf wählen, ganze Überlappung nutzen.</summary>
    public IReadOnlyList<MenuEntryViewModel> BuildCrossfadeMenu(TrackViewModel track, AF.Mixer.Model.ClipCrossfade crossfade)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(crossfade);
        MenuEntryViewModel Curve(string key, AF.Mixer.Model.FadeCurve curve) => MenuEntryViewModel.Item(
            _localizationService[key], new RelayCommand(() => track.SetCrossfadeCurve(crossfade, curve)), crossfade.Curve == curve);
        return
        [
            Curve("Crossfade_EqualPower", AF.Mixer.Model.FadeCurve.EqualPower),
            Curve("Crossfade_SCurve", AF.Mixer.Model.FadeCurve.SCurve),
            Curve("Crossfade_Linear", AF.Mixer.Model.FadeCurve.Linear),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(
                _localizationService["Crossfade_Reset"],
                new RelayCommand(() => track.ResetCrossfade(crossfade), () => !crossfade.UsesWholeOverlap || crossfade.Curve != AF.Mixer.Model.FadeCurve.EqualPower),
                string.Empty,
                "Help_Crossfade"),
        ];
    }

    /// <summary>
    /// Rechtsklick auf einen Clip im Arrangement: öffnen, ausschneiden, kopieren, duplizieren, teilen, in den Clip-Launcher
    /// kopieren, löschen.
    /// Der Clip wird dafür gewählt; die Befehle wirken immer auf ihn (nicht auf eine Auswahl in der Piano-Roll).
    /// </summary>
    public IReadOnlyList<MenuEntryViewModel> BuildClipMenu(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        double playheadBeat = _playbackEngine?.PositionBeats ?? -1.0;
        bool canSplit = playheadBeat > clip.StartBeat + 1e-6 && playheadBeat < clip.StartBeat + clip.LengthBeats - 1e-6;
        List<MenuEntryViewModel> entries = !clip.IsRondo ? [] :
        [
            MenuEntryViewModel.Action(_localizationService["ClipMenu_OpenRondo"], new RelayCommand(() => OpenRondo(clip)), string.Empty, "Help_ClipMenuOpenRondo"),
            MenuEntryViewModel.Action(_localizationService["Rondo_ToNotes"], new RelayCommand(() =>
            {
                clip.Track.EditClip(clip, definition => definition.Rondo = null, "Edit_RondoConvert");
                ShowStatus(_localizationService["Status_RondoConverted"]);
            }), string.Empty, "Help_Rondo_ToNotes"),
        ];
        entries.AddRange(
        [
            MenuEntryViewModel.Action(
                _localizationService[clip.IsAudio ? "ClipMenu_EditInInspector" : (clip.Track.IsDrumTrack ? "ClipMenu_OpenDrumEditor" : "ClipMenu_OpenPianoRoll")],
                new RelayCommand(() => OpenClipInEditor(clip)), string.Empty, "Help_ClipMenuOpen"),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(_localizationService["ClipMenu_Cut"], new RelayCommand(() => Arrangement.CutClip(clip)), string.Empty, "Help_ClipMenuCut"),
            MenuEntryViewModel.Action(_localizationService["ClipMenu_Copy"], new RelayCommand(() => Arrangement.CopyClip(clip)), string.Empty, "Help_ClipMenuCopy"),
            MenuEntryViewModel.Action(_localizationService["Menu_Duplicate"], new RelayCommand(() =>
            {
                Arrangement.SelectClip(clip);
                Arrangement.DuplicateSelectedClipCommand.Execute(null);
            }), ShortcutTextOf("edit.duplicate"), "Help_Duplicate"),
            MenuEntryViewModel.Action(_localizationService["ClipMenu_SplitAtPlayhead"], new RelayCommand(
                () =>
                {
                    Arrangement.SelectClip(clip);
                    SplitSelectedClip();
                },
                () => canSplit), ShortcutTextOf("edit.split"), "Help_SplitClip"),
            MenuEntryViewModel.Action(_localizationService["ClipMenu_LoopClip"], new RelayCommand(
                () => SetLoopRange(clip.StartBeat, clip.StartBeat + clip.LengthBeats),
                () => clip.LengthBeats > 1e-6), string.Empty, "Help_ClipMenuLoopClip"),
        ]);
        if (clip.IsAudio)
        {
            entries.Add(MenuEntryViewModel.Action(_localizationService["ClipMenu_SplitIntoChops"], new RelayCommand(
                () => SplitClipIntoChops(clip), () => CanSplitClipIntoChops(clip)), string.Empty, "Help_ClipMenuSplitIntoChops"));
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["ClipMenu_Stretch"], BuildStretchMenu(clip)));
        }

        if (clip.IsAudio)
        {
            // Überlappt der Clip einen Nachbarn, lässt sich die Überblendung auch von hier aus einstellen.
            foreach (AF.Mixer.Model.ClipCrossfade crossfade in clip.Track.FindCrossfades())
            {
                if (ReferenceEquals(crossfade.Later, clip.Definition))
                {
                    entries.Add(MenuEntryViewModel.Submenu(_localizationService["ClipMenu_CrossfadeStart"], BuildCrossfadeMenu(clip.Track, crossfade)));
                }
                else if (ReferenceEquals(crossfade.Earlier, clip.Definition))
                {
                    entries.Add(MenuEntryViewModel.Submenu(_localizationService["ClipMenu_CrossfadeEnd"], BuildCrossfadeMenu(clip.Track, crossfade)));
                }
            }
        }

        entries.Add(MenuEntryViewModel.Action(_localizationService["ClipMenu_SaveAsLoop"], new RelayCommand(
            () => _ = SaveClipAsLoopAsync(clip), () => clip.LengthBeats > 1e-6), string.Empty, "Help_ClipMenuSaveAsLoop"));

        // Experte mit Clip-Launcher: Kopie in einen Slot derselben Spur.
        if (IsClipLauncherVisible && ClipLauncher.Columns.FirstOrDefault(column => ReferenceEquals(column.Track, clip.Track)) is { } column)
        {
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["ClipMenu_CopyToLauncher"], [.. column.Slots.Select(slot => MenuEntryViewModel.Item(
                ClipLauncher.SceneName(slot.SceneIndex) + (slot.HasClip ? " (" + slot.Name + ")" : string.Empty),
                new RelayCommand(() => ClipLauncher.SetSlot(slot, clip.Definition, "Edit_LauncherSetClip"))))]));
        }

        if (!clip.IsAudio)
        {
            entries.Add(ClipMidiExportEntry(clip));
            entries.Add(MenuEntryViewModel.Action(
                _localizationService["ClipMenu_RemoveExpression"],
                new RelayCommand(() => clip.Track.EditClip(clip, RemoveExpression, "Edit_RemoveExpression"), () => Model.ClipExpression.HasExpression(clip.Definition)), string.Empty, "Help_ClipMenuRemoveExpression"));
        }

        entries.Add(MenuEntryViewModel.Separator());
        entries.Add(MenuEntryViewModel.Action(_localizationService["Menu_Delete"], new RelayCommand(() =>
        {
            if (ReferenceEquals(Arrangement.SelectedClip, clip))
            {
                Arrangement.SelectClip(null);
            }

            clip.Track.DeleteClip(clip);
        }), ShortcutTextOf("edit.delete"), "Help_ClipMenuDelete"));
        return entries;
    }

    /// <summary>
    /// Untermenü „Dehnen“ eines Audio-Clips: halbe/doppelte Geschwindigkeit, ganze Takte, auf den Loop-Bereich, Original,
    /// Dehn-Art. Jeder Befehl ist ein eigener Rückgängig-Schritt.
    /// </summary>
    public IReadOnlyList<MenuEntryViewModel> BuildStretchMenu(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        TrackViewModel track = clip.Track;
        double factor = clip.StretchFactor;
        bool hasLoop = _project.LoopEndBeat > _project.LoopStartBeat + 1e-6;
        AF.Mixer.Model.AudioStretchMode currentMode = clip.Definition.Audio?.StretchMode ?? AF.Mixer.Model.AudioStretchMode.Automatic;
        MenuEntryViewModel Mode(string titleKey, AF.Mixer.Model.AudioStretchMode mode) => Choice(
            _localizationService[titleKey],
            new RelayCommand(() => track.EditClip(clip, definition => definition.Audio!.StretchMode = mode, "Edit_StretchMode")),
            () => currentMode == mode,
            "Help_ClipStretchMode");
        return
        [
            MenuEntryViewModel.Action(_localizationService["Stretch_HalfSpeed"], new RelayCommand(
                () => track.SetClipStretchFactor(clip, factor * 2.0), () => factor * 2.0 <= TrackViewModel.MaximumStretchFactor + 1e-9), string.Empty, "Help_ClipStretch"),
            MenuEntryViewModel.Action(_localizationService["Stretch_DoubleSpeed"], new RelayCommand(
                () => track.SetClipStretchFactor(clip, factor / 2.0), () => factor / 2.0 >= TrackViewModel.MinimumStretchFactor - 1e-9), string.Empty, "Help_ClipStretch"),
            MenuEntryViewModel.Action(_localizationService["Stretch_FitToBars"], new RelayCommand(() => track.FitClipToBars(clip)), string.Empty, "Help_ClipStretchFitBars"),
            MenuEntryViewModel.Action(_localizationService["Stretch_ToLoop"], new RelayCommand(
                () => StretchClipToRange(clip, _project.LoopStartBeat, _project.LoopEndBeat), () => hasLoop), string.Empty, "Help_ClipStretchToLoop"),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(_localizationService["Stretch_Reset"], new RelayCommand(
                () => track.SetClipStretchFactor(clip, 1.0), () => clip.IsStretched), string.Empty, "Help_ClipStretch"),
            MenuEntryViewModel.Separator(),
            Mode("AudioEditor_StretchAutomatic", AF.Mixer.Model.AudioStretchMode.Automatic),
            Mode("Stretch_ModeRhythmic", AF.Mixer.Model.AudioStretchMode.Rhythmic),
            Mode("Stretch_ModeTonal", AF.Mixer.Model.AudioStretchMode.Tonal),
            Mode("Stretch_ModeRepitch", AF.Mixer.Model.AudioStretchMode.Repitch),
        ];
    }

    /// <summary>Dehnt einen Audio-Clip genau auf einen Bereich: Anfang an den Bereichsanfang, Länge = Bereich (ein Rückgängig-Schritt).</summary>
    public static void StretchClipToRange(ClipViewModel clip, double startBeat, double endBeat)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio is null || endBeat <= startBeat + 1e-6)
        {
            return;
        }

        TrackViewModel track = clip.Track;
        track.BeginClipEdit();
        AF.Mixer.Model.MidiClipDefinition origin = clip.Definition.Clone();
        track.StretchClip(clip, origin, endBeat - startBeat, keepEnd: false);
        track.MoveClip(clip, startBeat);
        track.CommitClipEdit("Edit_StretchClip");
    }

    private MenuEntryViewModel Entry(string identifier, Func<bool>? isCheckedProvider = null, Func<string>? titleProvider = null)
    {
        AppCommandDefinition definition = _commandsByIdentifier[identifier];
        return MenuEntryViewModel.Action(
            _localizationService[definition.TitleKey],
            definition.Command,
            definition.Shortcuts.Count > 0 ? definition.Shortcuts[0].ToDisplayText(_localizationService) : string.Empty,
            definition.HelpKey,
            isCheckedProvider,
            titleProvider);
    }

    private static MenuEntryViewModel Choice(string title, ICommand command, Func<bool> isCheckedProvider, string helpKey = "")
        => MenuEntryViewModel.Action(title, command, string.Empty, helpKey, isCheckedProvider);

    private IEnumerable<MenuEntryViewModel> BuildProjectMenu()
    {
        yield return Entry("project.new");
        yield return Entry("project.newCustom");
        yield return Entry("project.demo");
        yield return ExamplesSubmenu();

        yield return MenuEntryViewModel.Separator();
        yield return Entry("project.open");
        yield return RecentProjectsSubmenu();
        yield return Entry("project.save");
        yield return Entry("project.saveAs");
        yield return MenuEntryViewModel.Separator();
        yield return Entry("project.settings");
        yield return Entry("project.export");
        yield return Entry("project.exportVideo");
        yield return Entry("project.masterAssistant");
        if (IsExporting)
        {
            yield return Entry("project.cancelExport");
        }

        yield return Entry("project.importMidi");
        yield return Entry("project.exportMidi");

        yield return MenuEntryViewModel.Separator();
        yield return Entry("project.exit");
    }

    private IEnumerable<MenuEntryViewModel> BuildEditMenu()
    {
        yield return Entry("edit.undo", titleProvider: () => DescribeHistoryStep("Menu_Undo", UndoHistory.CanUndo, UndoHistory.NextUndoDescriptionKey));
        yield return Entry("edit.redo", titleProvider: () => DescribeHistoryStep("Menu_Redo", UndoHistory.CanRedo, UndoHistory.NextRedoDescriptionKey));
        yield return Entry("edit.history", () => IsHistoryOpen);
        yield return MenuEntryViewModel.Separator();
        if (IsPianoRollEditTarget)
        {
            yield return Entry("edit.selectAll");
        }

        if (IsArrangementEditTarget)
        {
            yield return Entry("edit.openClip");
            yield return Entry("edit.split");
        }

        if (IsPianoRollEditTarget || IsArrangementEditTarget || IsAudioEditorShown)
        {
            yield return Entry("edit.cut");
            yield return Entry("edit.copy");
            yield return Entry("edit.paste");
            yield return Entry("edit.duplicate");
            yield return Entry("edit.delete");
        }
    }

    private string DescribeHistoryStep(string titleKey, bool isAvailable, string descriptionKey)
        => isAvailable && descriptionKey.Length > 0
            ? _localizationService[titleKey] + ": " + _localizationService[descriptionKey]
            : _localizationService[titleKey];

    private IEnumerable<MenuEntryViewModel> BuildViewMenu()
    {
        yield return Entry("view.arrangement", () => _activeView == WorkspaceView.Arrangement);
        yield return Entry("view.mixer", () => _activeView == WorkspaceView.Mixer);
        yield return Entry("view.mixerWindow", () => IsMixerDetached);
        yield return Entry("view.playground", () => _activeView == WorkspaceView.Playground);
        yield return Entry("view.pianoRoll", () => _activeView == WorkspaceView.PianoRoll);
        yield return Entry("view.automation", () => _activeView == WorkspaceView.Automation);
        yield return Entry("view.routing", () => _activeView == WorkspaceView.Routing);
        yield return Entry("view.visualizer", () => _activeView == WorkspaceView.Visualizer);
        yield return Entry("view.visualizerWindow", () => IsVisualizerDetached);
        if (AreTrackDetailsAvailable)
        {
            yield return MenuEntryViewModel.Separator();
            if (AreDockMixerTabsVisible)
            {
                yield return Entry("view.dockMixer", () => _activeView == WorkspaceView.Arrangement && _activeDockTab == DockTab.Mixer);
                yield return Entry("view.deviceChain", () => IsDeviceChainVisible);
            }

            yield return Entry("view.dockPianoRoll", () => _activeView == WorkspaceView.Arrangement && _activeDockTab == DockTab.PianoRoll);
            if (IsDockAutomationTabVisible)
            {
                yield return Entry("view.dockAutomation", () => _activeView == WorkspaceView.Arrangement && _activeDockTab == DockTab.Automation);
            }
        }

        if (Complexity.Arrangement.IsExpert)
        {
            yield return Entry("view.clipLauncher", () => IsClipLauncherVisible);
        }

        yield return Entry("view.arrangementOverview", () => IsArrangementOverviewVisible);

        yield return MenuEntryViewModel.Separator();
        yield return Entry("mix.createBus");

        yield return MenuEntryViewModel.Separator();
        yield return Entry("view.inspector", () => IsInspectorVisible);
        yield return Entry("view.browser", () => IsBrowserVisible);
        if (Complexity.Browser.IsAtLeastStandard)
        {
            yield return Entry("view.coach", () => IsCoachOpen);
        }
        yield return Entry("view.commandPalette");
        if (IsPianoRollEditTarget || IsArrangementEditTarget)
        {
            yield return MenuEntryViewModel.Separator();
            yield return Entry("view.zoomIn");
            yield return Entry("view.zoomOut");
            yield return Entry("view.zoomFit");
        }

        if (IsArrangementEditTarget)
        {
            yield return Choice(_localizationService["Arrangement_Follow"], new RelayCommand(() => Arrangement.FollowPlayhead = !Arrangement.FollowPlayhead), () => Arrangement.FollowPlayhead, "Help_Follow");
        }

        yield return MenuEntryViewModel.Separator();
        yield return MenuEntryViewModel.Submenu(_localizationService["Complexity_Label"],
        [
            Choice(_localizationService["Complexity_Beginner"], new RelayCommand(() => Complexity.SetAll(ComplexityLevel.Beginner)), () => Complexity.UniformLevel == ComplexityLevel.Beginner, "Help_Complexity"),
            Choice(_localizationService["Complexity_Standard"], new RelayCommand(() => Complexity.SetAll(ComplexityLevel.Standard)), () => Complexity.UniformLevel == ComplexityLevel.Standard, "Help_Complexity"),
            Choice(_localizationService["Complexity_Expert"], new RelayCommand(() => Complexity.SetAll(ComplexityLevel.Expert)), () => Complexity.UniformLevel == ComplexityLevel.Expert, "Help_Complexity"),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(_localizationService["Complexity_Individual"], ShowSettingsCommand, ShortcutTextForIdentifier("options.settings"), "Help_ComplexityIndividual", () => Complexity.IsIndividual),
        ]);
    }

    private IEnumerable<MenuEntryViewModel> BuildNotesMenu()
    {
        yield return Entry("notes.quantize");
        yield return Entry("notes.join");
        yield return MenuEntryViewModel.Separator();
        yield return Entry("notes.up");
        yield return Entry("notes.down");
        yield return Entry("notes.octaveUp");
        yield return Entry("notes.octaveDown");
        yield return MenuEntryViewModel.Separator();
        yield return Choice(_localizationService["Editor_ScaleLock"], new RelayCommand(() => PianoRoll.IsScaleLockEnabled = !PianoRoll.IsScaleLockEnabled), () => PianoRoll.IsScaleLockEnabled, "Help_ScaleLock");
        yield return MenuEntryViewModel.Submenu(_localizationService["Editor_GridLabel"],
            [.. PianoRoll.GridDivisions.Select(gridDivision => Choice(
                gridDivision.Label,
                new RelayCommand(() => PianoRoll.SelectedGridDivision = gridDivision),
                () => PianoRoll.SelectedGridDivision == gridDivision,
                "Help_Grid"))]);
    }

    private IEnumerable<MenuEntryViewModel> BuildDevicesMenu()
    {
        if (_devices?.SelectedTarget is not DeviceTargetViewModel selectedTarget)
        {
            yield break;
        }

        yield return MenuEntryViewModel.Submenu(_localizationService["Effect_Add"], selectedTarget.AddEffectMenu);
        if (selectedTarget.Arpeggiator is ArpeggiatorViewModel arpeggiator)
        {
            yield return Choice(_localizationService["Arp_Title"], new RelayCommand(() => arpeggiator.IsEnabled = !arpeggiator.IsEnabled), () => arpeggiator.IsEnabled, "Help_Arpeggiator");
        }

        yield return MenuEntryViewModel.Separator();
        yield return MenuEntryViewModel.Submenu(_localizationService["Devices_Channels"],
            [.. _devices.Targets.Select(target => Choice(
                target.Name,
                new RelayCommand(() => _devices.SelectedTarget = target),
                () => ReferenceEquals(_devices.SelectedTarget, target),
                "Help_DeviceTargets"))]);
    }

    private IEnumerable<MenuEntryViewModel> BuildTrackMenu()
    {
        yield return MenuEntryViewModel.Submenu(_localizationService["Menu_TrackAdd"], AddTrackMenu);
        yield return Entry("assist.accompanist");
        yield return MenuEntryViewModel.Separator();
        yield return MenuEntryViewModel.Submenu(_localizationService["Menu_TrackSelect"],
            [.. Tracks.Select(track => Choice(
                track.Name,
                new RelayCommand(() => SelectTrack(track)),
                () => ReferenceEquals(_selectedTrack, track)))]);
        yield return Entry("track.previous");
        yield return Entry("track.next");
        if (_selectedTrack is TrackViewModel selectedTrack)
        {
            yield return MenuEntryViewModel.Separator();
            yield return MenuEntryViewModel.Submenu(_localizationService["Menu_TrackSound"], selectedTrack.SoundMenu);
            yield return Entry("track.mute", () => selectedTrack.IsMuted);
            yield return Entry("track.solo", () => selectedTrack.IsSoloed);
            if (AreTrackDetailsAvailable)
            {
                yield return Entry("track.devices");
            }

            if (!selectedTrack.IsAudioTrack)
            {
                yield return Entry("track.instrumentEditor");
            }

            yield return MenuEntryViewModel.Separator();
            yield return Entry("track.delete");
        }
    }

    private IEnumerable<MenuEntryViewModel> BuildTransportMenu()
    {
        yield return Entry("transport.toggle");
        yield return Entry("transport.play");
        yield return Entry("transport.stop");
        yield return Entry("transport.start");
        yield return MenuEntryViewModel.Separator();
        yield return Entry("transport.loop", () => IsLoopEnabled);
        yield return Entry("transport.loopSelection");
        yield return MenuEntryViewModel.Separator();
        yield return Entry("transport.record", () => IsRecording);
        yield return Entry("transport.capture");
        yield return Entry("transport.punch", () => IsPunchEnabled);
        yield return MenuEntryViewModel.Submenu(_localizationService["Record_CountIn"], [.. RecordBarChoices.Select(bars => MenuEntryViewModel.Action(
            BarsText(bars), new RelayCommand(() => CountInBars = bars), string.Empty, "Help_CountIn", () => CountInBars == bars))]);
        yield return MenuEntryViewModel.Submenu(_localizationService["Record_PreRoll"], [.. RecordBarChoices.Select(bars => MenuEntryViewModel.Action(
            BarsText(bars), new RelayCommand(() => PreRollBars = bars), string.Empty, "Help_PreRoll", () => PreRollBars == bars))]);
        yield return Entry("transport.metronome", () => IsMetronomeEnabled);
        yield return Entry("transport.computerKeyboard", () => IsComputerKeyboardEnabled);
    }

    private IEnumerable<MenuEntryViewModel> BuildOptionsMenu()
    {
        yield return Entry("options.settings");
        yield return Entry("options.audio");
        yield return MenuEntryViewModel.Separator();
        yield return MenuEntryViewModel.Submenu(_localizationService["Menu_Theme"],
        [
            Choice(_localizationService["Theme_Light"], SetThemeModeCommandFor(ThemePreference.Light), () => ThemeMode == ThemePreference.Light, "Help_Theme"),
            Choice(_localizationService["Theme_System"], SetThemeModeCommandFor(ThemePreference.System), () => ThemeMode == ThemePreference.System, "Help_Theme"),
            Choice(_localizationService["Theme_Dark"], SetThemeModeCommandFor(ThemePreference.Dark), () => ThemeMode == ThemePreference.Dark, "Help_Theme"),
            MenuEntryViewModel.Separator(),
            Entry("options.theme"),
        ]);
        yield return MenuEntryViewModel.Submenu(_localizationService["Menu_Language"],
        [
            Choice("Deutsch", new RelayCommand(() => SetLanguageCommand.Execute("de")), () => _localizationService.CurrentCulture.TwoLetterISOLanguageName == "de", "Help_Language"),
            Choice("English", new RelayCommand(() => SetLanguageCommand.Execute("en")), () => _localizationService.CurrentCulture.TwoLetterISOLanguageName == "en", "Help_Language"),
            MenuEntryViewModel.Separator(),
            Entry("options.language"),
        ]);
    }

    private IEnumerable<MenuEntryViewModel> BuildHelpMenu()
    {
        yield return Entry("help.center");
        yield return Entry("help.shortcuts");
        yield return MenuEntryViewModel.Separator();
        yield return Entry("help.updates");
        yield return Entry("help.about");
    }

    private RelayCommand SetThemeModeCommandFor(ThemePreference mode) => new(() => ThemeMode = mode);

    private void SelectTrackByOffset(int offset)
    {
        if (Tracks.Count == 0)
        {
            return;
        }

        int currentIndex = _selectedTrack is null ? 0 : Tracks.IndexOf(_selectedTrack);
        int newIndex = Math.Clamp(currentIndex + offset, 0, Tracks.Count - 1);
        SelectTrack(Tracks[newIndex]);
    }

    private void RaiseThemeChanged()
    {
        OnPropertyChanged(nameof(ThemeMode));
        OnPropertyChanged(nameof(ThemeModeIndex));
        OnPropertyChanged(nameof(ThemeModeText));
        OnPropertyChanged(nameof(IsDarkTheme));
        if (_settings is not null && _settingsStore is not null)
        {
            StoreAppearance();
        }
    }
}
