using System.Collections.ObjectModel;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Kategorien der Einstellungsseite (Plugins folgen mit Etappe 9).</summary>
public enum SettingsCategory
{
    /// <summary>Allgemein: Sprache, Speichern, Sicherungen.</summary>
    General,

    /// <summary>Darstellung: Farbschema, Akzent, Größe, Schrift.</summary>
    Appearance,

    /// <summary>Komplexität je Bereich.</summary>
    Complexity,

    /// <summary>Hinweise: Tooltips, Tipps.</summary>
    Hints,

    /// <summary>Barrierefreiheit.</summary>
    Accessibility,

    /// <summary>Audio.</summary>
    Audio,

    /// <summary>MIDI.</summary>
    Midi,

    /// <summary>Tastenkürzel.</summary>
    Shortcuts,

    /// <summary>Plugins (VST3, CLAP): Ordner, Prüfung, Probleme.</summary>
    Plugins,

    /// <summary>Erweitert: Mix-Check-Ziel, Threads, Einstellungsdatei.</summary>
    Advanced,

    /// <summary>Speichern und Backup: automatisch speichern, Sicherungen, Ordner für neue Projekte.</summary>
    Saving,

    /// <summary>KI-Modelle: Stem-Trennung des AF Sampler (Modelle, Rechengerät, Ablage der Stems).</summary>
    AiModels,

    /// <summary>Sample-Bibliothek: Pakete der VCSL laden und entfernen.</summary>
    SampleLibrary,
}

/// <summary>Eintrag der Kategorie-Liste.</summary>
public sealed class SettingsCategoryViewModel : ObservableObject
{
    private bool _isSelected;
    private bool _isMatch = true;
    private string _title = string.Empty;

    internal SettingsCategoryViewModel(SettingsCategory category, string glyph)
    {
        Category = category;
        Glyph = glyph;
    }

    internal Action<SettingsCategory>? Select { get; set; }

    /// <summary>Kategorie.</summary>
    public SettingsCategory Category { get; }

    /// <summary>Symbol (Segoe Fluent Icons).</summary>
    public string Glyph { get; }

    /// <summary>Titel.</summary>
    public string Title
    {
        get => _title;
        internal set => SetProperty(ref _title, value);
    }

    /// <summary>Passt zur Suche (sonst ausgeblendet).</summary>
    public bool IsMatch
    {
        get => _isMatch;
        internal set => SetProperty(ref _isMatch, value);
    }

    /// <summary>Gewählt; true wählt die Kategorie.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                Select?.Invoke(Category);
            }
        }
    }
}

/// <summary>Bedienstufe eines Bereichs in den Einstellungen.</summary>
public sealed class AreaLevelSettingViewModel : ObservableObject
{
    internal AreaLevelSettingViewModel(AreaLevel areaLevel, string title, string description)
    {
        AreaLevel = areaLevel;
        Title = title;
        Description = description;
        areaLevel.PropertyChanged += (_, _) => OnPropertyChanged(nameof(LevelIndex));
    }

    /// <summary>Bereich mit Stufe.</summary>
    public AreaLevel AreaLevel { get; }

    /// <summary>Titel.</summary>
    public string Title { get; }

    /// <summary>Was der Bereich umfasst.</summary>
    public string Description { get; }

    /// <summary>0 = Einstieg, 1 = Standard, 2 = Experte.</summary>
    public int LevelIndex
    {
        get => AreaLevel.LevelIndex;
        set => AreaLevel.LevelIndex = value;
    }
}

/// <summary>Zeile der Tastenkürzel-Liste.</summary>
public sealed class ShortcutSettingViewModel : ObservableObject
{
    private readonly SettingsPageViewModel _page;
    private bool _isRecording;

    internal ShortcutSettingViewModel(SettingsPageViewModel page, AppCommandDefinition definition, string title, string group, string shortcutText)
    {
        _page = page;
        Identifier = definition.Identifier;
        Title = title;
        Group = group;
        ShortcutText = shortcutText;
        IsSystemShortcut = definition.IsShortcutHandledBySystem;
        StartRecordingCommand = new RelayCommand(() => _page.StartRecording(this), () => !IsSystemShortcut);
        ResetCommand = new RelayCommand(() => _page.ResetShortcut(this), () => !IsSystemShortcut);
        ClearCommand = new RelayCommand(() => _page.ClearShortcut(this), () => !IsSystemShortcut);
    }

    /// <summary>Befehls-ID.</summary>
    public string Identifier { get; }

    /// <summary>Befehl.</summary>
    public string Title { get; }

    /// <summary>Menü.</summary>
    public string Group { get; }

    /// <summary>Kürzel als Text.</summary>
    public string ShortcutText { get; internal set; }

    /// <summary>Vom System belegt (Alt+F4), nicht änderbar.</summary>
    public bool IsSystemShortcut { get; }

    /// <summary>Wartet auf eine Tastenkombination.</summary>
    public bool IsRecording
    {
        get => _isRecording;
        internal set => SetProperty(ref _isRecording, value);
    }

    /// <summary>Beginnt die Aufnahme einer Tastenkombination.</summary>
    public IRelayCommand StartRecordingCommand { get; }

    /// <summary>Standardkürzel wiederherstellen.</summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>Kürzel entfernen.</summary>
    public IRelayCommand ClearCommand { get; }

    internal void NotifyShortcutChanged() => OnPropertyChanged(nameof(ShortcutText));
}

/// <summary>
/// Einstellungsseite: Kategorien links, Inhalt rechts. Jede Änderung wirkt sofort und wird gespeichert.
/// </summary>
public sealed class SettingsPageViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private SettingsCategory _selectedCategory = SettingsCategory.General;
    private ShortcutSettingViewModel? _recordingShortcut;
    private string _shortcutFilter = string.Empty;
    private string _shortcutMessage = string.Empty;
    private string _searchText = string.Empty;

    // Begriffe je Bereich für „Einstellung suchen“ (Texte der Beschriftungen in diesem Bereich).
    private static readonly Dictionary<SettingsCategory, string[]> SearchKeys = new()
    {
        [SettingsCategory.General] = ["Settings_FirstRun", "Settings_Language", "Settings_RunFirstRun", "Settings_StartPage", "Start_ShowOnStartup", "Start_OpenLastOnStart"],
        [SettingsCategory.Saving] = ["Settings_Autosave", "Settings_AutosaveInterval", "Settings_Backups", "Settings_Saving", "Settings_ProjectsFolder"],
        [SettingsCategory.Appearance] = ["Settings_Accent", "Settings_FontSize", "Settings_UiScale", "Theme_Dark", "Theme_Light", "Theme_SwitchTitle", "Theme_System", "SettingsCategory_Complexity", "Settings_ComplexityHint", "Complexity_Beginner", "Complexity_Standard", "Complexity_Expert"],
        [SettingsCategory.Hints] = ["Settings_ExtendedToolTips", "Settings_OfferLearningPaths", "Settings_ResetDoctorHints", "Settings_ShowShortcutHints", "Settings_ShowTips", "Settings_ShowToolTips", "Settings_SmartDoctor", "Settings_SmartDoctorHint"],
        [SettingsCategory.Accessibility] = ["Settings_AccessibilityHint", "Settings_AnnounceClipping", "Settings_HighContrast", "Settings_ReduceMotion"],
        [SettingsCategory.Audio] = ["Latency_Title", "Settings_AudioInput", "Settings_ChangeAudioDevice", "Settings_LoopFolders", "Settings_RecordingOffset", "Settings_TestTone"],
        [SettingsCategory.Midi] = ["Midi_NoDevices", "Settings_MidiHint", "Sysex_Title", "Sysex_Hint", "Settings_Midi2On", "VirtualPort_Title", "VirtualPort_Hint", "Mackie_Title", "MidiLearn_Title", "Settings_MidiLearnHint"],
        [SettingsCategory.Shortcuts] = ["Settings_ShortcutRecord", "Settings_ShortcutsHint", "Settings_KeymapTemplate", "Keymap_Ableton", "Keymap_ProTools", "Keymap_Logic"],
        [SettingsCategory.Plugins] = ["Settings_PluginFolders", "Settings_PluginProblems", "Settings_PluginRescanAll", "Settings_PluginScan", "Settings_PluginScanOnStart", "Settings_PluginStandardFolders", "Settings_PluginsIntro"],
        [SettingsCategory.Advanced] = ["Settings_Engine", "Settings_File", "Settings_LoudnessTarget", "Settings_Precompute", "Settings_PrecomputeInterval", "Settings_DiagnosticsLog", "Settings_SoundFolders"],
        [SettingsCategory.SampleLibrary] = ["SampleLibrary_Title", "SampleLibrary_Intro", "SampleLibrary_DownloadAll"],
        [SettingsCategory.AiModels] = ["Stems_SettingsModels", "Stems_SettingsDevice", "Stems_SettingsLocation", "Stems_LocationProject", "Stems_LocationShared", "Stems_SettingsIntro"],
    };

    /// <summary>Erzeugt die Seite.</summary>
    public SettingsPageViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        Categories =
        [
            // Reihenfolge und Gruppierung wie im Entwurf „Einstellungen“ (Komplexität gehört zu „Darstellung und Bedienung“).
            new(SettingsCategory.General, ""),
            new(SettingsCategory.Audio, ""),
            new(SettingsCategory.Midi, ""),
            new(SettingsCategory.Plugins, ""),
            new(SettingsCategory.Appearance, ""),
            new(SettingsCategory.Shortcuts, ""),
            new(SettingsCategory.Hints, ""),
            new(SettingsCategory.Accessibility, ""),
            new(SettingsCategory.Saving, ""),
            new(SettingsCategory.SampleLibrary, "\uEC4F"),
            new(SettingsCategory.AiModels, ""),
            new(SettingsCategory.Advanced, ""),
        ];
        foreach (SettingsCategoryViewModel category in Categories)
        {
            category.Select = selected => SelectedCategory = selected;
        }

        SelectCategoryCommand = new RelayCommand<SettingsCategoryViewModel>(category =>
        {
            if (category is not null)
            {
                SelectedCategory = category.Category;
            }
        });
        SetAccentCommand = new RelayCommand<AccentColor>(accent => Accent = accent);
        SetThemeCommand = new RelayCommand<ThemePreference>(theme => _main.ThemeMode = theme);
        AddSoundFolderCommand = new RelayCommand<string>(AddSoundFolder);
        RemoveSoundFolderCommand = new RelayCommand<string>(folder =>
        {
            if (folder is not null && Settings.SoundFolders.Remove(folder))
            {
                SaveAndNotify(nameof(SoundFolders));
            }
        });
        AddLoopFolderCommand = new RelayCommand<string>(folderPath =>
        {
            if (!string.IsNullOrWhiteSpace(folderPath) && !Settings.LoopFolders.Contains(folderPath, StringComparer.OrdinalIgnoreCase))
            {
                Settings.LoopFolders.Add(folderPath);
                SaveAndNotify(nameof(LoopFolders));
                _main.Browser.Loops.RescanFolders();
            }
        });
        RemoveLoopFolderCommand = new RelayCommand<string>(folder =>
        {
            if (folder is not null && Settings.LoopFolders.Remove(folder))
            {
                SaveAndNotify(nameof(LoopFolders));
                _main.Browser.Loops.RescanFolders();
            }
        });
        AddPluginFolderCommand = new RelayCommand<string>(folderPath =>
        {
            if (!string.IsNullOrWhiteSpace(folderPath) && !Settings.PluginFolders.Contains(folderPath, StringComparer.OrdinalIgnoreCase))
            {
                Settings.PluginFolders.Add(folderPath);
                SaveAndNotify(nameof(PluginFolders));
                _main.ScanPluginsCommand.Execute(null);
            }
        });
        RemovePluginFolderCommand = new RelayCommand<string>(folder =>
        {
            if (folder is not null && Settings.PluginFolders.Remove(folder))
            {
                SaveAndNotify(nameof(PluginFolders));
                _main.ScanPluginsCommand.Execute(null);
            }
        });
        TestToneCommand = new RelayCommand(() => _main.PlaybackEngineForPreview?.StartTestTone());
        ResetAllCommand = new RelayCommand(ResetAll);
        RunFirstRunWizardCommand = new RelayCommand(() => _main.FirstRun.Open());
        RefreshTitles();
        _localizationService.CultureChanged += (_, _) =>
        {
            RefreshTitles();
            Reload();
        };
    }

    /// <summary>Kategorien.</summary>
    public IReadOnlyList<SettingsCategoryViewModel> Categories { get; }

    /// <summary>„Einstellung suchen“: blendet Bereiche aus, in denen der Begriff nicht vorkommt; wählt den ersten Treffer.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value ?? string.Empty))
            {
                return;
            }

            string term = _searchText.Trim();
            foreach (SettingsCategoryViewModel category in Categories)
            {
                category.IsMatch = term.Length == 0
                    || category.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                    || SearchKeys.GetValueOrDefault(category.Category, []).Any(key => _localizationService[key].Contains(term, StringComparison.CurrentCultureIgnoreCase));
            }

            if (Categories.FirstOrDefault(category => category.IsMatch) is SettingsCategoryViewModel first && !Categories.Any(category => category.IsMatch && category.Category == _selectedCategory))
            {
                SelectedCategory = first.Category;
            }

            OnPropertyChanged(nameof(HasNoSearchResult));
        }
    }

    /// <summary>Suche ohne Treffer.</summary>
    public bool HasNoSearchResult => !Categories.Any(category => category.IsMatch);

    /// <summary>
    /// Arbeitsordner (Projekte, eigene Presets). Ein Wechsel verschiebt nach Bestätigung den gesamten Inhalt in den
    /// neuen Ordner.
    /// </summary>
    public string ProjectsFolder
    {
        get => _main.ProjectsFolder;
        set => _ = ChangeProjectsFolderAsync(value);
    }

    private async Task ChangeProjectsFolderAsync(string? folder)
    {
        await _main.ChangeWorkFolderAsync(folder).ConfigureAwait(true);
        OnPropertyChanged(nameof(ProjectsFolder));
    }

    /// <summary>KI-Modelle (Stem-Trennung).</summary>
    public Stems.StemSettingsViewModel Stems => _main.StemSettings;

    /// <summary>Sample-Bibliothek (VCSL).</summary>
    public Samples.SampleLibraryViewModel SampleLibrary => _main.SampleLibrary;

    /// <summary>Gewählte Kategorie.</summary>
    public SettingsCategory SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                foreach (SettingsCategoryViewModel category in Categories)
                {
                    category.IsSelected = category.Category == value;
                }

                if (value == SettingsCategory.AiModels)
                {
                    Stems.Refresh();
                }

                if (value == SettingsCategory.SampleLibrary)
                {
                    SampleLibrary.Refresh();
                }

                StopRecording();
            }
        }
    }

    /// <summary>Wählt eine Kategorie.</summary>
    public IRelayCommand<SettingsCategoryViewModel> SelectCategoryCommand { get; }

    /// <summary>Setzt die Akzentfarbe.</summary>
    public IRelayCommand<AccentColor> SetAccentCommand { get; }

    /// <summary>Setzt das Farbschema.</summary>
    public IRelayCommand<ThemePreference> SetThemeCommand { get; }

    /// <summary>Fügt einen Klang-Ordner hinzu (Parameter: Pfad aus dem Ordnerdialog).</summary>
    public IRelayCommand<string> AddSoundFolderCommand { get; }

    /// <summary>Entfernt einen Klang-Ordner.</summary>
    public IRelayCommand<string> RemoveSoundFolderCommand { get; }

    /// <summary>Spielt einen Testton.</summary>
    public IRelayCommand TestToneCommand { get; }

    /// <summary>Setzt alle Einstellungen zurück.</summary>
    public IRelayCommand ResetAllCommand { get; }

    /// <summary>Startet die Ersteinrichtung erneut.</summary>
    public IRelayCommand RunFirstRunWizardCommand { get; }

    /// <summary>Einstellungen.</summary>
    public AppSettings Settings => _main.AppSettings;

    /// <summary>Stellung des Farbschema-Schalters.</summary>
    public int ThemeIndex
    {
        get => _main.ThemeModeIndex;
        set
        {
            _main.ThemeModeIndex = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Akzentfarbe.</summary>
    public AccentColor Accent
    {
        get => Settings.Accent;
        set
        {
            if (Settings.Accent != value)
            {
                Settings.Accent = value;
                SaveAndNotify(nameof(Accent));
                _main.RaiseAppearanceSettingsChanged();
            }
        }
    }

    /// <summary>Alle Akzentfarben.</summary>
    public IReadOnlyList<AccentColor> AccentColors { get; } = [AccentColor.Amber, .. Enum.GetValues<AccentColor>().Where(accent => accent != AccentColor.Amber)];

    /// <summary>Oberflächengröße in Prozent.</summary>
    public int UiScalePercent
    {
        get => Settings.UiScalePercent;
        set
        {
            int clampedValue = Math.Clamp(value / 10 * 10, AppSettings.MinimumUiScalePercent, AppSettings.MaximumUiScalePercent);
            if (Settings.UiScalePercent != clampedValue)
            {
                Settings.UiScalePercent = clampedValue;
                SaveAndNotify(nameof(UiScalePercent));
                OnPropertyChanged(nameof(UiScaleText));
                _main.RaiseAppearanceSettingsChanged();
            }
        }
    }

    /// <summary>Größe als Text.</summary>
    public string UiScaleText => Settings.UiScalePercent.ToString(CultureInfo.InvariantCulture) + " %";

    /// <summary>Schriftgröße in Prozent.</summary>
    public int FontScalePercent
    {
        get => Settings.FontScalePercent;
        set
        {
            int clampedValue = Math.Clamp(value / 5 * 5, 90, 150);
            if (Settings.FontScalePercent != clampedValue)
            {
                Settings.FontScalePercent = clampedValue;
                SaveAndNotify(nameof(FontScalePercent));
                OnPropertyChanged(nameof(FontScaleText));
                _main.RaiseAppearanceSettingsChanged();
            }
        }
    }

    /// <summary>Schriftgröße als Text.</summary>
    public string FontScaleText => Settings.FontScalePercent.ToString(CultureInfo.InvariantCulture) + " %";

    /// <summary>Sprache („de“ oder „en“).</summary>
    public int LanguageIndex
    {
        get => _localizationService.CurrentCulture.TwoLetterISOLanguageName == "de" ? 0 : 1;
        set => _main.SetLanguageCommand.Execute(value == 0 ? "de" : "en");
    }

    /// <summary>Bereiche mit Stufe.</summary>
    public IReadOnlyList<AreaLevelSettingViewModel> AreaLevels { get; private set; } = [];

    /// <summary>Tooltips anzeigen.</summary>
    public bool ShowToolTips
    {
        get => Settings.ShowToolTips;
        set => SetSetting(Settings.ShowToolTips, value, newValue => Settings.ShowToolTips = newValue, nameof(ShowToolTips), raiseAppearance: true);
    }

    /// <summary>Super-Tooltips mit Erklärung.</summary>
    public bool ShowExtendedToolTips
    {
        get => Settings.ShowExtendedToolTips;
        set => SetSetting(Settings.ShowExtendedToolTips, value, newValue => Settings.ShowExtendedToolTips = newValue, nameof(ShowExtendedToolTips), raiseAppearance: true);
    }

    /// <summary>Tipps im Inspektor.</summary>
    public bool ShowTips
    {
        get => Settings.ShowTips;
        set
        {
            SetSetting(Settings.ShowTips, value, newValue => Settings.ShowTips = newValue, nameof(ShowTips));
            _main.Inspector.RefreshLevel();
        }
    }

    /// <summary>Wann sich der Smart Doctor meldet.</summary>
    public SmartDoctorMode SmartDoctorMode
    {
        get => Settings.SmartDoctor;
        set
        {
            if (Settings.SmartDoctor != value)
            {
                Settings.SmartDoctor = value;
                SaveAndNotify(nameof(SmartDoctorMode));
            }
        }
    }

    /// <summary>Smart Doctor wählen (Parameter: Modus).</summary>
    public IRelayCommand<SmartDoctorMode> SetSmartDoctorModeCommand => _setSmartDoctorModeCommand ??= new RelayCommand<SmartDoctorMode>(mode => SmartDoctorMode = mode);

    /// <summary>Alt gedrückt halten blendet die Tastenkürzel an den Bedienelementen ein.</summary>
    public bool ShowShortcutHints
    {
        get => Settings.ShowShortcutHints;
        set => SetSetting(Settings.ShowShortcutHints, value, newValue => Settings.ShowShortcutHints = newValue, nameof(ShowShortcutHints));
    }

    /// <summary>Lernpfade im Coach anbieten.</summary>
    public bool OfferLearningPaths
    {
        get => Settings.OfferLearningPaths;
        set
        {
            SetSetting(Settings.OfferLearningPaths, value, newValue => Settings.OfferLearningPaths = newValue, nameof(OfferLearningPaths));
            _main.Coach.Refresh();
        }
    }

    /// <summary>True, wenn abgeschaltete Smart-Doctor-Hinweise wieder eingeschaltet werden können.</summary>
    public bool HasDisabledDoctorHints => Settings.DisabledDoctorHints.Count > 0;

    /// <summary>Abgeschaltete Hinweise wieder einschalten.</summary>
    public IRelayCommand ResetDoctorHintsCommand => _resetDoctorHintsCommand ??= new RelayCommand(() =>
    {
        Settings.DisabledDoctorHints.Clear();
        SaveAndNotify(nameof(HasDisabledDoctorHints));
    });

    private IRelayCommand<SmartDoctorMode>? _setSmartDoctorModeCommand;
    private IRelayCommand? _resetDoctorHintsCommand;

    /// <summary>Hoher Kontrast.</summary>
    public bool IsHighContrast
    {
        get => Settings.IsHighContrast;
        set => SetSetting(Settings.IsHighContrast, value, newValue => Settings.IsHighContrast = newValue, nameof(IsHighContrast), raiseAppearance: true);
    }

    /// <summary>Bewegung reduzieren.</summary>
    public bool ReduceMotion
    {
        get => Settings.ReduceMotion;
        set => SetSetting(Settings.ReduceMotion, value, newValue => Settings.ReduceMotion = newValue, nameof(ReduceMotion), raiseAppearance: true);
    }

    /// <summary>Übersteuerung ansagen.</summary>
    public bool AnnounceClipping
    {
        get => Settings.AnnounceClipping;
        set => SetSetting(Settings.AnnounceClipping, value, newValue => Settings.AnnounceClipping = newValue, nameof(AnnounceClipping));
    }

    /// <summary>Startseite beim Programmstart zeigen.</summary>
    public bool ShowStartPage
    {
        get => Settings.ShowStartPage;
        set => SetSetting(Settings.ShowStartPage, value, newValue => Settings.ShowStartPage = newValue, nameof(ShowStartPage));
    }

    /// <summary>Beim Programmstart nach einer neuen Fassung suchen.</summary>
    public bool ChecksForUpdatesOnStart
    {
        get => Settings.ChecksForUpdatesOnStart;
        set => SetSetting(Settings.ChecksForUpdatesOnStart, value, newValue => Settings.ChecksForUpdatesOnStart = newValue, nameof(ChecksForUpdatesOnStart));
    }

    /// <summary>Beim Programmstart direkt das zuletzt geöffnete Projekt laden.</summary>
    public bool OpenLastProjectOnStart
    {
        get => Settings.OpenLastProjectOnStart;
        set => SetSetting(Settings.OpenLastProjectOnStart, value, newValue => Settings.OpenLastProjectOnStart = newValue, nameof(OpenLastProjectOnStart));
    }

    /// <summary>Ein Rechtsklick in Piano-Roll und Drum-Editor löscht sofort, statt die Bedienkarte zu öffnen.</summary>
    public bool DeletesOnRightClick
    {
        get => Settings.DeletesOnRightClick;
        set => SetSetting(Settings.DeletesOnRightClick, value, newValue => Settings.DeletesOnRightClick = newValue, nameof(DeletesOnRightClick));
    }

    /// <summary>Automatisch speichern.</summary>
    public bool IsAutosaveEnabled
    {
        get => Settings.IsAutosaveEnabled;
        set => SetSetting(Settings.IsAutosaveEnabled, value, newValue => Settings.IsAutosaveEnabled = newValue, nameof(IsAutosaveEnabled));
    }

    /// <summary>Abhörschutz am Ausgang (Lautsprecher und Ohren vor plötzlichen Pegelspitzen schützen).</summary>
    public bool IsMonitorProtectionEnabled
    {
        get => Settings.IsMonitorProtectionEnabled;
        set => SetSetting(Settings.IsMonitorProtectionEnabled, value, newValue => Settings.IsMonitorProtectionEnabled = newValue, nameof(IsMonitorProtectionEnabled));
    }

    /// <summary>Abstand der Prüfrunden der Vorausberechnung in Sekunden (2 … 120).</summary>
    public int PrecomputeCheckIntervalSeconds
    {
        get => Settings.PrecomputeCheckIntervalSeconds;
        set
        {
            Settings.PrecomputeCheckIntervalSeconds = Math.Clamp(value, 2, 120);
            SaveAndNotify(nameof(PrecomputeCheckIntervalSeconds));
        }
    }

    /// <summary>Abstand des automatischen Speicherns in Minuten.</summary>
    public int AutosaveIntervalMinutes
    {
        get => Settings.AutosaveIntervalMinutes;
        set
        {
            Settings.AutosaveIntervalMinutes = Math.Clamp(value, 1, 60);
            SaveAndNotify(nameof(AutosaveIntervalMinutes));
        }
    }

    /// <summary>Anzahl der Sicherungskopien.</summary>
    public int BackupCount
    {
        get => Settings.BackupCount;
        set
        {
            Settings.BackupCount = Math.Clamp(value, 0, 100);
            SaveAndNotify(nameof(BackupCount));
        }
    }

    /// <summary>Lautheitsziel in LUFS.</summary>
    public double LoudnessTargetLufs
    {
        get => Settings.LoudnessTargetLufs;
        set
        {
            Settings.LoudnessTargetLufs = Math.Clamp(Math.Round(value), -30.0, -5.0);
            SaveAndNotify(nameof(LoudnessTargetLufs));
            if (_main.MasterChannel is not null)
            {
                _main.MasterChannel.LoudnessTargetLufs = Settings.LoudnessTargetLufs;
            }
        }
    }

    /// <summary>Klang-Ordner des Browsers.</summary>
    public IReadOnlyList<string> SoundFolders => [.. Settings.SoundFolders];

    /// <summary>Eigene Loop-Ordner.</summary>
    public IReadOnlyList<string> LoopFolders => [.. Settings.LoopFolders];

    /// <summary>Eigene Plugin-Ordner.</summary>
    public IReadOnlyList<string> PluginFolders => [.. Settings.PluginFolders];

    /// <summary>Standardordner des Systems (VST3 und CLAP).</summary>
    public IReadOnlyList<string> StandardPluginFolders => Settings is null ? [] : [.. AF.Mixer.Plugins.PluginScanner.DefaultFolders(AF.Mixer.PluginInterop.PluginFormat.Vst3)
        .Concat(AF.Mixer.Plugins.PluginScanner.DefaultFolders(AF.Mixer.PluginInterop.PluginFormat.Clap))];

    /// <summary>Standardordner durchsuchen.</summary>
    public bool UseStandardPluginFolders
    {
        get => Settings.UseStandardPluginFolders;
        set
        {
            if (Settings.UseStandardPluginFolders != value)
            {
                Settings.UseStandardPluginFolders = value;
                SaveAndNotify(nameof(UseStandardPluginFolders));
            }
        }
    }

    /// <summary>Beim Start neue Plugins prüfen.</summary>
    public bool ScanPluginsOnStart
    {
        get => Settings.ScanPluginsOnStart;
        set
        {
            if (Settings.ScanPluginsOnStart != value)
            {
                Settings.ScanPluginsOnStart = value;
                SaveAndNotify(nameof(ScanPluginsOnStart));
            }
        }
    }

    /// <summary>Plugin-Ordner hinzufügen (Parameter: Pfad).</summary>
    public IRelayCommand<string> AddPluginFolderCommand { get; }

    /// <summary>Plugin-Ordner entfernen.</summary>
    public IRelayCommand<string> RemovePluginFolderCommand { get; }

    /// <summary>Loop-Ordner hinzufügen (Parameter: Pfad).</summary>
    public IRelayCommand<string> AddLoopFolderCommand { get; }

    /// <summary>Loop-Ordner entfernen (Parameter: Pfad).</summary>
    public IRelayCommand<string> RemoveLoopFolderCommand { get; }

    /// <summary>Feinabgleich der Aufnahme in Millisekunden (−200 … +200).</summary>
    public double RecordingOffsetMilliseconds
    {
        get => Settings.RecordingOffsetMilliseconds;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, -200.0, 200.0));
            if (Math.Abs(Settings.RecordingOffsetMilliseconds - clamped) > 0.01)
            {
                Settings.RecordingOffsetMilliseconds = clamped;
                _main.ApplyRecordingOffset();
                SaveAndNotify(nameof(RecordingOffsetMilliseconds));
                OnPropertyChanged(nameof(RecordingOffsetText));
            }
        }
    }

    /// <summary>Feinabgleich als Text.</summary>
    public string RecordingOffsetText => (Settings.RecordingOffsetMilliseconds > 0 ? "+" : string.Empty) + Settings.RecordingOffsetMilliseconds.ToString("0", CultureInfo.CurrentCulture) + " ms";

    /// <summary>Audio-Eingang (Gerät, Kanäle, Latenz).</summary>
    public string AudioInputText => _main.AudioInputDescription;

    /// <summary>MIDI-Eingänge.</summary>
    public IReadOnlyList<string> MidiDeviceNames => _main.MidiDeviceNames;

    /// <summary>MIDI-Eingänge mit ihren Fähigkeiten.</summary>
    public IReadOnlyList<Services.MidiPortInformation> MidiInputPorts => _main.MidiInputPorts;

    /// <summary>Ob Windows MIDI 2.0 anbietet.</summary>
    public string Midi2StatusText => _localizationService[_main.UsesMidi2Services ? "Settings_Midi2On" : "Settings_Midi2Off"];

    /// <summary>Öffnet das Fenster „MIDI-Geräte und SysEx“.</summary>
    public IRelayCommand ShowSystemExclusiveCommand => _main.ShowSystemExclusiveCommand;

    /// <summary>AF.MIXER erscheint anderen Programmen als MIDI-Gerät.</summary>
    public bool IsVirtualMidiPortOn
    {
        get => _main.IsVirtualMidiPortOn;
        set
        {
            _main.IsVirtualMidiPortOn = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VirtualMidiPortHint));
            OnPropertyChanged(nameof(MidiInputPorts));
            OnPropertyChanged(nameof(MidiDeviceNames));
            OnPropertyChanged(nameof(HasNoMidiDevices));
        }
    }

    /// <summary>Den virtuellen Anschluss gibt es nur mit den Windows MIDI Services.</summary>
    public bool CanUseVirtualMidiPort => _main.UsesMidi2Services;

    /// <summary>Erklärung, Voraussetzung oder Fehler.</summary>
    public string VirtualMidiPortHint => _localizationService[!CanUseVirtualMidiPort ? "VirtualPort_NeedsServices" : _main.HasVirtualMidiPortFailed ? "VirtualPort_Failed" : "VirtualPort_Hint"];

    /// <summary>True ohne MIDI-Eingänge.</summary>
    public bool HasNoMidiDevices => _main.MidiDeviceNames.Count == 0;

    /// <summary>Eingang der Mackie Control als Text.</summary>
    public string MackieInputText => Settings.MackieInputDeviceName.Length > 0 ? Settings.MackieInputDeviceName : _localizationService["Mackie_None"];

    /// <summary>Ausgang der Mackie Control als Text.</summary>
    public string MackieOutputText => Settings.MackieOutputDeviceName.Length > 0 ? Settings.MackieOutputDeviceName : _localizationService["Mackie_None"];

    /// <summary>Verbindungsstatus der Mackie Control.</summary>
    public string MackieStatusText => _main.ControlSurfaceStatusText;

    /// <summary>Auswahl des Eingangs (Aus oder ein MIDI-Eingang); wählt einen gleichnamigen Ausgang mit.</summary>
    public IReadOnlyList<MenuEntryViewModel> MackieInputMenu =>
    [
        MenuEntryViewModel.Item(_localizationService["Mackie_None"], new RelayCommand(() => ConnectMackie(string.Empty, string.Empty)), Settings.MackieInputDeviceName.Length == 0),
        .. _main.MidiDeviceNames.Select(name => MenuEntryViewModel.Item(name, new RelayCommand(() => ConnectMackie(name, GuessOutput(name))), name == Settings.MackieInputDeviceName)),
    ];

    /// <summary>Auswahl des Ausgangs (Motorfader, Leuchten, Display).</summary>
    public IReadOnlyList<MenuEntryViewModel> MackieOutputMenu =>
    [
        MenuEntryViewModel.Item(_localizationService["Mackie_None"], new RelayCommand(() => ConnectMackie(Settings.MackieInputDeviceName, string.Empty)), Settings.MackieOutputDeviceName.Length == 0),
        .. _main.MidiOutputDeviceNames.Select(name => MenuEntryViewModel.Item(name, new RelayCommand(() => ConnectMackie(Settings.MackieInputDeviceName, name)), name == Settings.MackieOutputDeviceName)),
    ];

    /// <summary>Anzahl der MIDI-Zuweisungen des Projekts.</summary>
    public string MidiMappingCountText => _main.MidiMappingCountText;

    /// <summary>Name der Kürzel-Vorlage.</summary>
    public string KeymapTemplateName => _main.KeymapTemplateName;

    /// <summary>Auswahl der Kürzel-Vorlage.</summary>
    public IReadOnlyList<MenuEntryViewModel> KeymapTemplateMenu => [.. Control.KeymapTemplates.All.Select(template => MenuEntryViewModel.Item(
        _localizationService[template.NameKey],
        new RelayCommand(() =>
        {
            _main.ApplyKeymapTemplate(template.Identifier);
            ShortcutMessage = string.Empty;
            RebuildShortcuts();
            OnPropertyChanged(nameof(KeymapTemplateName));
            OnPropertyChanged(nameof(KeymapTemplateMenu));
        }),
        template.Identifier == Control.KeymapTemplates.Find(Settings.KeymapTemplate).Identifier))];

    /// <summary>Audioformat.</summary>
    public string AudioFormatText => _main.AudioFormatText;

    /// <summary>Pfad der Einstellungsdatei.</summary>
    public string SettingsFilePath => _main.SettingsFilePath;

    /// <summary>Anzahl der Audio-Worker-Threads.</summary>
    public int AudioWorkerThreadCount => _main.AudioWorkerThreadCount;

    /// <summary>Filter der Tastenkürzel-Liste.</summary>
    public string ShortcutFilter
    {
        get => _shortcutFilter;
        set
        {
            if (SetProperty(ref _shortcutFilter, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(FilteredShortcuts));
            }
        }
    }

    /// <summary>Alle Kürzel.</summary>
    public ObservableCollection<ShortcutSettingViewModel> Shortcuts { get; } = [];

    /// <summary>Gefilterte Kürzel.</summary>
    public IReadOnlyList<ShortcutSettingViewModel> FilteredShortcuts => [.. Shortcuts.Where(shortcut => _shortcutFilter.Length == 0
        || shortcut.Title.Contains(_shortcutFilter, StringComparison.CurrentCultureIgnoreCase)
        || shortcut.Group.Contains(_shortcutFilter, StringComparison.CurrentCultureIgnoreCase)
        || shortcut.ShortcutText.Contains(_shortcutFilter, StringComparison.CurrentCultureIgnoreCase))];

    /// <summary>Meldung nach einer Neubelegung („Strg+L war Schleife – dort entfernt“).</summary>
    public string ShortcutMessage
    {
        get => _shortcutMessage;
        private set => SetProperty(ref _shortcutMessage, value);
    }

    /// <summary>True, solange eine Tastenkombination aufgenommen wird (das Fenster leitet Tasten hierher).</summary>
    public bool IsRecordingShortcut => _recordingShortcut is not null;

    /// <summary>Liest alle Werte neu (beim Öffnen und nach Sprachwechsel).</summary>
    public void Reload()
    {
        AreaLevels =
        [
            .. _main.Complexity.Areas.Select(areaLevel => new AreaLevelSettingViewModel(
                areaLevel,
                _localizationService["Area_" + areaLevel.Area],
                _localizationService["Area_" + areaLevel.Area + "_Description"])),
        ];
        RebuildShortcuts();
        OnPropertyChanged(string.Empty);
        foreach (SettingsCategoryViewModel category in Categories)
        {
            category.IsSelected = category.Category == _selectedCategory;
        }
    }

    /// <summary>Taste während der Aufnahme eines Kürzels. True, wenn verbraucht.</summary>
    public bool HandleRecordedKey(string keyName, ShortcutModifiers modifiers)
    {
        if (_recordingShortcut is not ShortcutSettingViewModel target)
        {
            return false;
        }

        if (keyName is "LeftCtrl" or "RightCtrl" or "LeftShift" or "RightShift" or "LeftAlt" or "RightAlt" or "System" or "LWin" or "RWin")
        {
            return true;
        }

        if (keyName == "Escape")
        {
            StopRecording();
            return true;
        }

        ShortcutKey shortcut = new(keyName, modifiers);
        string? previousOwner = _main.AssignShortcut(target.Identifier, shortcut);
        ShortcutMessage = previousOwner is null
            ? string.Empty
            : string.Format(_localizationService.CurrentCulture, _localizationService["Settings_ShortcutMoved"], shortcut.ToDisplayText(_localizationService), Shortcuts.FirstOrDefault(entry => entry.Identifier == previousOwner)?.Title ?? previousOwner);
        StopRecording();
        RebuildShortcuts();
        return true;
    }

    internal void StartRecording(ShortcutSettingViewModel shortcut)
    {
        StopRecording();
        _recordingShortcut = shortcut;
        shortcut.IsRecording = true;
        OnPropertyChanged(nameof(IsRecordingShortcut));
    }

    internal void ResetShortcut(ShortcutSettingViewModel shortcut)
    {
        _main.AssignShortcut(shortcut.Identifier, null);
        ShortcutMessage = string.Empty;
        RebuildShortcuts();
    }

    internal void ClearShortcut(ShortcutSettingViewModel shortcut)
    {
        _main.AppSettings.ShortcutOverrides[shortcut.Identifier] = string.Empty;
        _main.AssignShortcutNone(shortcut.Identifier);
        RebuildShortcuts();
    }

    private void StopRecording()
    {
        if (_recordingShortcut is not null)
        {
            _recordingShortcut.IsRecording = false;
            _recordingShortcut = null;
            OnPropertyChanged(nameof(IsRecordingShortcut));
        }
    }

    private void RebuildShortcuts()
    {
        Shortcuts.Clear();
        foreach (AppCommandDefinition definition in _main.CommandDefinitions)
        {
            Shortcuts.Add(new ShortcutSettingViewModel(
                this,
                definition,
                _localizationService[definition.TitleKey],
                _localizationService[definition.GroupKey].Replace("_", string.Empty, StringComparison.Ordinal),
                string.Join("  /  ", definition.Shortcuts.Select(shortcut => shortcut.ToDisplayText(_localizationService)))));
        }

        OnPropertyChanged(nameof(FilteredShortcuts));
    }

    private void SetSetting(bool currentValue, bool newValue, Action<bool> apply, string propertyName, bool raiseAppearance = false)
    {
        if (currentValue == newValue)
        {
            return;
        }

        apply(newValue);
        SaveAndNotify(propertyName);
        if (raiseAppearance)
        {
            _main.RaiseAppearanceSettingsChanged();
        }
    }

    private string GuessOutput(string inputName)
    {
        IReadOnlyList<string> outputs = _main.MidiOutputDeviceNames;
        return outputs.FirstOrDefault(name => name == inputName)
            ?? outputs.FirstOrDefault(name => name.Contains(inputName, StringComparison.OrdinalIgnoreCase) || inputName.Contains(name, StringComparison.OrdinalIgnoreCase))
            ?? string.Empty;
    }

    private void ConnectMackie(string inputName, string outputName)
    {
        _main.ConnectControlSurface(inputName, outputName);
        OnPropertyChanged(nameof(MackieInputText));
        OnPropertyChanged(nameof(MackieOutputText));
        OnPropertyChanged(nameof(MackieStatusText));
        OnPropertyChanged(nameof(MackieInputMenu));
        OnPropertyChanged(nameof(MackieOutputMenu));
    }

    private void SaveAndNotify(string propertyName)
    {
        _main.SaveSettings();
        OnPropertyChanged(propertyName);
    }

    private void AddSoundFolder(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || Settings.SoundFolders.Contains(folderPath, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        Settings.SoundFolders.Add(folderPath);
        SaveAndNotify(nameof(SoundFolders));
        _main.Browser.CurrentFolder = string.Empty;
    }

    private void ResetAll()
    {
        if (!_main.ConfirmResetSettings())
        {
            return;
        }

        _main.ResetSettings();
        Reload();
    }

    private void RefreshTitles()
    {
        foreach (SettingsCategoryViewModel category in Categories)
        {
            category.Title = _localizationService["SettingsCategory_" + category.Category];
            category.IsSelected = category.Category == _selectedCategory;
        }
    }
}
