using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Dienste des Editors des AF GMSynth: Datei-Dialog, Klangbank des Projekts, zuletzt benutzte Bänke, Favoriten.</summary>
/// <param name="Files">Datei-Dialoge.</param>
/// <param name="ReportStatus">Zeigt einen Hinweis in der Statuszeile.</param>
/// <param name="Settings">Liefert die Einstellungen des Projekts (Bank, Betriebsart, Stimmen).</param>
/// <param name="ApplySettings">Übernimmt geänderte Einstellungen für das ganze Projekt.</param>
/// <param name="RecentBanks">Zuletzt geladene Bank-Dateien, neueste zuerst.</param>
/// <param name="RememberBank">Merkt eine geladene Bank-Datei.</param>
/// <param name="Favorites">Kennungen der Lieblingsklänge („gm.0.0“).</param>
/// <param name="SetFavorite">Setzt oder löscht einen Lieblingsklang.</param>
public sealed record GmEditorServices(
    IFileDialogService Files,
    Action<string> ReportStatus,
    Func<GeneralMidiSettings> Settings,
    Action<GeneralMidiSettings> ApplySettings,
    Func<IReadOnlyList<string>> RecentBanks,
    Action<string> RememberBank,
    Func<IReadOnlyCollection<string>> Favorites,
    Action<string, bool> SetFavorite);

/// <summary>Eine Klanggruppe in der linken Spalte (16 nach General MIDI, dazu Schlagzeug-Sets und Favoriten).</summary>
public sealed class GmGroupViewModel : ObservableObject
{
    private bool _isSelected;
    private int _count;

    internal GmGroupViewModel(int index, string title, Action<GmGroupViewModel> select)
    {
        Index = index;
        Title = title;
        SelectCommand = new RelayCommand(() => select(this));
    }

    /// <summary>0 … 15: Klanggruppe; 16: Schlagzeug-Sets; 17: Favoriten.</summary>
    public int Index { get; }

    /// <summary>Name der Gruppe.</summary>
    public string Title { get; }

    /// <summary>Anzahl der Klänge.</summary>
    public int Count
    {
        get => _count;
        set => SetProperty(ref _count, value);
    }

    /// <summary>True für die gewählte Gruppe.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Wählt die Gruppe.</summary>
    public IRelayCommand SelectCommand { get; }
}

/// <summary>Ein Klang in der Liste: Nummer, Name, gegebenenfalls Variation.</summary>
public sealed class GmSoundItemViewModel : ObservableObject
{
    private bool _isSelected;
    private bool _isFavorite;

    internal GmSoundItemViewModel(string identifier, string numberText, string name, string detail, bool isVariation, bool isFavorite, Action<GmSoundItemViewModel> select, Action<GmSoundItemViewModel> toggleFavorite)
    {
        Identifier = identifier;
        NumberText = numberText;
        Name = name;
        Detail = detail;
        IsVariation = isVariation;
        _isFavorite = isFavorite;
        SelectCommand = new RelayCommand(() => select(this));
        ToggleFavoriteCommand = new RelayCommand(() => toggleFavorite(this));
    }

    /// <summary>Kennung („gm.0.0“, „gm.drums.0“).</summary>
    public string Identifier { get; }

    /// <summary>Programmnummer dreistellig (1 … 128).</summary>
    public string NumberText { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Zusatz: „Bank 8“ bei Variationen, sonst leer.</summary>
    public string Detail { get; }

    /// <summary>True für Variationen (eingerückt unter dem Grundklang).</summary>
    public bool IsVariation { get; }

    /// <summary>True, wenn ein Zusatz gezeigt wird.</summary>
    public bool HasDetail => Detail.Length > 0;

    /// <summary>True für den Klang der Spur.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>True für Lieblingsklänge.</summary>
    public bool IsFavorite
    {
        get => _isFavorite;
        internal set => SetProperty(ref _isFavorite, value);
    }

    /// <summary>Wählt den Klang (und spielt ihn kurz an).</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Merkt den Klang als Favorit oder nimmt ihn heraus.</summary>
    public IRelayCommand ToggleFavoriteCommand { get; }
}

/// <summary>Eine Klangbank in der Auswahl oder im Stapel des Projekts.</summary>
public sealed class GmBankChoiceViewModel
{
    internal GmBankChoiceViewModel(string entry, string title, string info, bool isMissing)
    {
        Entry = entry;
        Title = title;
        Info = info;
        IsMissing = isMissing;
    }

    /// <summary>Eintrag im Projekt: Dateipfad oder Platzhalter.</summary>
    public string Entry { get; }

    /// <summary>Name.</summary>
    public string Title { get; }

    /// <summary>Zusatz: Format und Zahl der Klänge, oder „fehlt“.</summary>
    public string Info { get; }

    /// <summary>True, wenn die Datei fehlt oder nicht lesbar ist.</summary>
    public bool IsMissing { get; }

    /// <summary>Entfernt die Bank aus dem Stapel (nur im Stapel gesetzt).</summary>
    public IRelayCommand? RemoveCommand { get; internal set; }

    /// <summary>Legt die Bank im Stapel nach oben (nur im Stapel gesetzt).</summary>
    public IRelayCommand? MoveUpCommand { get; internal set; }

    /// <inheritdoc />
    public override string ToString() => Title;
}

/// <summary>Ein Schlaginstrument eines Schlagzeug-Sets: Note und Name, zum Anspielen.</summary>
public sealed class GmDrumNoteViewModel
{
    internal GmDrumNoteViewModel(int noteNumber, string noteText, string name, Action<int> play)
    {
        NoteNumber = noteNumber;
        NoteText = noteText;
        Name = name;
        PlayCommand = new RelayCommand(() => play(noteNumber));
    }

    /// <summary>MIDI-Note.</summary>
    public int NoteNumber { get; }

    /// <summary>Note als Text („36 · C1“).</summary>
    public string NoteText { get; }

    /// <summary>Name des Schlaginstruments.</summary>
    public string Name { get; }

    /// <summary>Spielt das Schlaginstrument an.</summary>
    public IRelayCommand PlayCommand { get; }
}

/// <summary>
/// Editor des AF GMSynth: links die Klanggruppen, in der Mitte die Klänge der Projekt-Klangbank, rechts die Formung.
/// Die Kopfzeile wählt die Klangbank und die Betriebsart – beides gilt für das ganze Projekt.
/// </summary>
public sealed class GmEditorViewModel : ObservableObject, IDisposable
{
    private const int DrumGroupIndex = 16;
    private const int FavoriteGroupIndex = 17;
    private static readonly string[] NoteNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private InstrumentMacroViewModel[] _followedMacros = [];
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly GmEditorServices? _services;
    private readonly Timer _auditionTimer;
    private GmSynthParameters _sound;
    private IReadOnlyList<GmBankEntry> _bankEntries = [];
    private GmBankSet _bankSet = GmBankSet.Empty;
    private GmGroupViewModel? _selectedGroup;
    private GmBankChoiceViewModel? _selectedBankChoice;
    private string _searchText = string.Empty;
    private int _auditionNote = -1;
    private bool _isRefreshing;
    private bool _isAuditionOnSelect = true;

    /// <summary>Erzeugt den Editor für eine Spur.</summary>
    public GmEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, GmEditorServices? services)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(level);
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        level.PropertyChanged += OnLevelChanged;
        _sound = InstrumentCatalog.GmSettings(Definition);
        _auditionTimer = new Timer(_ => StopAudition(), null, Timeout.Infinite, Timeout.Infinite);

        for (int index = 0; index < GmNames.GroupCount; index++)
        {
            Groups.Add(new GmGroupViewModel(index, GmNames.Group(index).ForCulture(Culture), SelectGroup) { Count = 8 });
        }

        Groups.Add(new GmGroupViewModel(DrumGroupIndex, Text("Gm_GroupDrums"), SelectGroup));
        Groups.Add(new GmGroupViewModel(FavoriteGroupIndex, Text("Gm_GroupFavorites"), SelectGroup));

        LoadBankCommand = new RelayCommand(() => LoadBank(onTop: false), () => _services is not null);
        AddBankCommand = new RelayCommand(() => LoadBank(onTop: true), () => _services is not null);
        PreviousSoundCommand = new RelayCommand(() => StepSound(-1));
        NextSoundCommand = new RelayCommand(() => StepSound(+1));
        AuditionCommand = new RelayCommand(() => Audition(IsDrums ? 38 : 60));
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        FollowMacros();
        track.SoundChanged += OnTrackSoundChanged;
        ReloadBank();
    }

    /// <summary>Komplexitätsstufe des Editors.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: nur Klangwahl, Hall und Helligkeit.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Ab Standard: Bank laden, Chorus, Transponieren, Betriebsart.</summary>
    public bool IsNotBeginner => !Level.IsBeginner;

    /// <summary>Profi: Banknummern, Lesart der Bankwahl, Stimmenzahl, Bank-Stapel.</summary>
    public bool IsExpert => !Level.IsBeginner && !Level.IsStandard;

    /// <summary>Die Klanggruppen.</summary>
    public ObservableCollection<GmGroupViewModel> Groups { get; } = [];

    /// <summary>Klänge der gewählten Gruppe (oder Treffer der Suche).</summary>
    public ObservableCollection<GmSoundItemViewModel> Sounds { get; } = [];

    /// <summary>Schlaginstrumente des gewählten Sets.</summary>
    public ObservableCollection<GmDrumNoteViewModel> DrumNotes { get; } = [];

    /// <summary>Bänke zur Auswahl: Windows-Klangsatz, mitgelieferte Bank, zuletzt geladene.</summary>
    public ObservableCollection<GmBankChoiceViewModel> BankChoices { get; } = [];

    /// <summary>Der Stapel des Projekts, oberste Bank zuerst.</summary>
    public ObservableCollection<GmBankChoiceViewModel> BankStack { get; } = [];

    /// <summary>Lädt eine Bank-Datei als Klangbank des Projekts.</summary>
    public IRelayCommand LoadBankCommand { get; }

    /// <summary>Legt eine weitere Bank über die vorhandene (Stapel).</summary>
    public IRelayCommand AddBankCommand { get; }

    /// <summary>Vorheriger Klang.</summary>
    public IRelayCommand PreviousSoundCommand { get; }

    /// <summary>Nächster Klang.</summary>
    public IRelayCommand NextSoundCommand { get; }

    /// <summary>Spielt den gewählten Klang kurz an.</summary>
    public IRelayCommand AuditionCommand { get; }

    /// <summary>Leert das Suchfeld.</summary>
    public IRelayCommand ClearSearchCommand { get; }

    /// <summary>Die gewählte Bank der Auswahl; Setzen macht sie zur einzigen Bank des Projekts.</summary>
    public GmBankChoiceViewModel? SelectedBankChoice
    {
        get => _selectedBankChoice;
        set
        {
            if (!SetProperty(ref _selectedBankChoice, value) || _isRefreshing || value is null)
            {
                return;
            }

            ChangeSettings(settings => settings.BankPaths = [value.Entry]);
        }
    }

    /// <summary>True, wenn der Windows-Klangsatz mitspielt (Hinweis zu den Rechten).</summary>
    public bool ShowsWindowsNote => _bankEntries.Any(entry => entry.IsWindows && entry.Bank is not null);

    /// <summary>True, wenn eine Bank des Projekts fehlt oder gar keine Bank gefunden wurde.</summary>
    public bool HasBankProblem => _bankEntries.Any(entry => entry.Bank is null) || _bankSet.Banks.Count == 0;

    /// <summary>Text zum Bank-Problem.</summary>
    public string BankProblemText
    {
        get
        {
            GmBankEntry? missing = _bankEntries.FirstOrDefault(entry => entry.Bank is null);
            return missing is null
                ? _bankSet.Banks.Count == 0 ? Text("Gm_NoBank") : string.Empty
                : string.Format(Culture, Text(missing.Problem == "unreadable" ? "Gm_BankUnreadable" : "Gm_BankMissing"), BankTitle(missing));
        }
    }

    /// <summary>True, wenn mehrere Bänke gestapelt sind.</summary>
    public bool HasBankStack => BankStack.Count > 1;

    /// <summary>Betriebsart „Modern“.</summary>
    public bool IsModernMode
    {
        get => !IsCompatibleMode;
        set
        {
            if (value && IsCompatibleMode)
            {
                ChangeSettings(settings => settings.Mode = nameof(GmSynthMode.Modern));
            }
        }
    }

    /// <summary>Betriebsart „Wie Windows“.</summary>
    public bool IsCompatibleMode
    {
        get => GmBankLocator.ModeOf(Settings) == GmSynthMode.Compatible;
        set
        {
            if (value && !IsCompatibleMode)
            {
                ChangeSettings(settings => settings.Mode = nameof(GmSynthMode.Compatible));
            }
        }
    }

    /// <summary>Mögliche Stimmenzahlen.</summary>
    public IReadOnlyList<int> VoiceLimitOptions { get; } = [32, 64, 128, 256, 512];

    /// <summary>Stimmen je Spur (Betriebsart „Modern“).</summary>
    public int VoiceLimit
    {
        get => Math.Clamp(Settings.VoiceLimit, 32, 512);
        set
        {
            if (!_isRefreshing && value >= 32 && value != VoiceLimit)
            {
                ChangeSettings(settings => settings.VoiceLimit = value);
            }
        }
    }

    /// <summary>Stimmen, die gerade gelten („256 Stimmen“).</summary>
    public string VoicesText => string.Format(Culture, Text("Gm_Voices"), IsCompatibleMode ? GmSynth.CompatibleVoices : VoiceLimit);

    /// <summary>Lesarten der Bankwahl.</summary>
    public IReadOnlyList<string> BankSelectOptions => [Text("Gm_BankSelectFollow"), "Roland GS", "Yamaha XG", "General MIDI 2"];

    /// <summary>Gewählte Lesart der Bankwahl.</summary>
    public int BankSelectIndex
    {
        get => (int)GmBankLocator.BankSelectOf(Settings);
        set
        {
            if (!_isRefreshing && value is >= 0 and <= 3 && value != BankSelectIndex)
            {
                ChangeSettings(settings => settings.BankSelect = ((GmBankSelectMode)value).ToString());
            }
        }
    }

    /// <summary>Suchtext; durchsucht alle Klänge der Bank.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(IsSearching));
                OnPropertyChanged(nameof(ListTitle));
                OnPropertyChanged(nameof(ListHint));
                RebuildSounds();
            }
        }
    }

    /// <summary>True, solange gesucht wird.</summary>
    public bool IsSearching => _searchText.Trim().Length > 0;

    /// <summary>Überschrift der Klangliste.</summary>
    public string ListTitle => IsSearching ? Text("Gm_SearchResults") : _selectedGroup?.Title ?? string.Empty;

    /// <summary>Hinweis neben der Überschrift („Programme 1–8“).</summary>
    public string ListHint
    {
        get
        {
            if (IsSearching || _selectedGroup is null)
            {
                return string.Format(Culture, Text("Gm_SoundCount"), Sounds.Count);
            }

            return _selectedGroup.Index switch
            {
                DrumGroupIndex => Text("Gm_DrumHint"),
                FavoriteGroupIndex => string.Format(Culture, Text("Gm_SoundCount"), Sounds.Count),
                int index => string.Format(Culture, Text("Gm_ProgramRange"), (index * 8) + 1, (index * 8) + 8),
            };
        }
    }

    /// <summary>True, wenn die Liste leer ist.</summary>
    public bool HasNoSounds => Sounds.Count == 0;

    /// <summary>True: ein gewählter Klang wird gleich angespielt.</summary>
    public bool IsAuditionOnSelect
    {
        get => _isAuditionOnSelect;
        set => SetProperty(ref _isAuditionOnSelect, value);
    }

    /// <summary>True, wenn die Spur ein Schlagzeug-Set spielt.</summary>
    public bool IsDrums => CurrentSound.IsDrums;

    /// <summary>True für Klänge (kein Schlagzeug): Transponieren und Portamento wirken.</summary>
    public bool IsMelodic => !IsDrums;

    /// <summary>Nummer und Name des gewählten Klangs („001  Flügel“).</summary>
    public string SelectedTitle
    {
        get
        {
            (int _, int program, bool _) = CurrentSound;
            return (program + 1).ToString("000", CultureInfo.InvariantCulture) + "  " + InstrumentCatalog.GmSoundName(WithCurrentSound(), Culture);
        }
    }

    /// <summary>Bank, Programm und Herkunft des gewählten Klangs.</summary>
    public string SelectedMeta
    {
        get
        {
            (int bank, int program, bool isDrums) = CurrentSound;
            GmResolvedPreset? resolved = _bankSet.Resolve(bank, program, isDrums);
            string place = isDrums
                ? string.Format(Culture, Text("Gm_MetaDrums"), program + 1)
                : string.Format(Culture, Text("Gm_MetaSound"), bank, program + 1);
            string origin = resolved is null ? Text("Gm_MetaNoBank") : resolved.IsFallback ? string.Format(Culture, Text("Gm_MetaFallback"), resolved.Preset.Name) : resolved.Bank.Name;
            return place + " · " + origin;
        }
    }

    /// <summary>Regler „Hall“ der Karte.</summary>
    public InstrumentMacroViewModel? Reverb => Macro("reverb");

    /// <summary>Regler „Chorus“ der Karte.</summary>
    public InstrumentMacroViewModel? Chorus => Macro("chorus");

    /// <summary>Regler „Helligkeit“ der Karte.</summary>
    public InstrumentMacroViewModel? Brightness => Macro("brightness");

    /// <summary>Regler „Anschwellen“ der Karte.</summary>
    public InstrumentMacroViewModel? Attack => Macro("attack");

    /// <summary>Regler „Ausklang“ der Karte.</summary>
    public InstrumentMacroViewModel? Release => Macro("release");

    /// <summary>Regler „Lautstärke“ der Karte.</summary>
    public InstrumentMacroViewModel? Volume => Macro("volume");

    /// <summary>Transponierung in Halbtönen (−24 … +24).</summary>
    public double Transpose
    {
        get => _sound.TransposeSemitones;
        set => Change("transpose", sound => sound.TransposeSemitones = (int)Math.Round(value));
    }

    /// <summary>Transponierung als Text.</summary>
    public string TransposeText => _sound.TransposeSemitones.ToString("+0;-0;0", Culture) + " " + Text("Unit_Semitones");

    /// <summary>Feinstimmung in Cent (−100 … +100).</summary>
    public double FineTune
    {
        get => _sound.FineCents;
        set => Change("fine", sound => sound.FineCents = Math.Round(value));
    }

    /// <summary>Feinstimmung als Text.</summary>
    public string FineTuneText => _sound.FineCents.ToString("+0;-0;0", Culture) + " ct";

    /// <summary>Bereich des Pitch-Bend-Rads in Halbtönen (0 … 24).</summary>
    public double BendRange
    {
        get => _sound.BendRangeSemitones;
        set => Change("bend", sound => sound.BendRangeSemitones = Math.Round(value));
    }

    /// <summary>Bend-Bereich als Text.</summary>
    public string BendRangeText => "±" + _sound.BendRangeSemitones.ToString("0", Culture) + " " + Text("Unit_Semitones");

    /// <summary>Portamento in Millisekunden (0 … 2000).</summary>
    public double Portamento
    {
        get => _sound.PortamentoMilliseconds;
        set => Change("portamento", sound => sound.PortamentoMilliseconds = Math.Round(value / 10.0) * 10.0);
    }

    /// <summary>Portamento als Text.</summary>
    public string PortamentoText => _sound.PortamentoMilliseconds <= 0.0 ? Text("Common_Off") : _sound.PortamentoMilliseconds.ToString("0", Culture) + " ms";

    /// <summary>True: Hall und Chorus des Geräts sind aus, die Effekte des Mixers übernehmen.</summary>
    public bool UsesMixerEffects
    {
        get => !_sound.UseInternalEffects;
        set => Change("mixfx", sound => sound.UseInternalEffects = !value);
    }

    /// <summary>Bankwahl, Controller 0 (0 … 127): wählt die Variation.</summary>
    public int BankMsb
    {
        get => CurrentSound.Bank;
        set
        {
            if (!_isRefreshing && !IsDrums && value is >= 0 and <= 127 && value != BankMsb)
            {
                ApplySound(GmSynthSerializer.Identifier(value, CurrentSound.Program, false), audition: false);
            }
        }
    }

    /// <summary>Bankwahl, Controller 32 (0 … 127): für XG und General MIDI 2.</summary>
    public int BankLsb
    {
        get => _sound.BankLsb;
        set => Change("lsb", sound => sound.BankLsb = value);
    }

    private TrackDefinition Definition => _track.Runtime.Definition;

    private CultureInfo Culture => _localizationService.CurrentCulture;

    private GeneralMidiSettings Settings => _services?.Settings() ?? new GeneralMidiSettings();

    // Der Klang der Spur: aus der Klang-Kennung; der Regler „Klang“ der Karte kann das Programm überschreiben.
    private (int Bank, int Program, bool IsDrums) CurrentSound
    {
        get
        {
            (int bank, int program, bool isDrums) = GmSynthSerializer.ParseIdentifier(Definition.PresetIdentifier) ?? (0, 0, false);
            if (Definition.InstrumentMacros.TryGetValue("program", out double programKnob))
            {
                program = Math.Clamp((int)Math.Round(programKnob) - 1, 0, 127);
            }

            return (bank, program, isDrums);
        }
    }

    /// <summary>Liest die Klangbank des Projekts neu (nach „Bank laden“, anderer Betriebsart, anderem Projektstand).</summary>
    public void ReloadBank()
    {
        _isRefreshing = true;
        try
        {
            GeneralMidiSettings settings = Settings;
            _bankEntries = GmBankLocator.Load(settings);
            _bankSet = GmBankHost.Current;
            BankStack.Clear();
            foreach (GmBankEntry entry in _bankEntries)
            {
                GmBankChoiceViewModel row = new(entry.Entry, BankTitle(entry), BankInfo(entry), entry.Bank is null);
                string rowEntry = entry.Entry;
                row.RemoveCommand = new RelayCommand(() => ChangeSettings(changed => changed.BankPaths = [.. GmBankLocator.EffectiveEntries(changed).Where(path => path != rowEntry)]), () => _bankEntries.Count > 1);
                row.MoveUpCommand = new RelayCommand(() => ChangeSettings(changed =>
                {
                    List<string> paths = [.. GmBankLocator.EffectiveEntries(changed)];
                    int position = paths.IndexOf(rowEntry);
                    if (position > 0)
                    {
                        (paths[position - 1], paths[position]) = (paths[position], paths[position - 1]);
                    }

                    changed.BankPaths = paths;
                }));
                BankStack.Add(row);
            }

            BankChoices.Clear();
            List<string> choices = [];
            if (GmBankLocator.WindowsBankPath() is not null)
            {
                choices.Add(GeneralMidiSettings.WindowsBank);
            }

            if (GmBankLocator.BuiltInBankPath() is not null)
            {
                choices.Add(GeneralMidiSettings.BuiltInBank);
            }

            choices.AddRange(_services?.RecentBanks() ?? []);
            choices.AddRange(_bankEntries.Select(entry => entry.Entry));
            foreach (string choice in choices.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                GmBankEntry? loaded = _bankEntries.FirstOrDefault(entry => string.Equals(entry.Entry, choice, StringComparison.OrdinalIgnoreCase));
                bool exists = choice is GeneralMidiSettings.WindowsBank or GeneralMidiSettings.BuiltInBank || File.Exists(choice);
                BankChoices.Add(new GmBankChoiceViewModel(choice, BankTitle(choice, loaded?.Bank), loaded is not null ? BankInfo(loaded) : exists ? string.Empty : Text("Gm_BankInfoMissing"), !exists));
            }

            string? top = _bankEntries.Count > 0 ? _bankEntries[0].Entry : null;
            _selectedBankChoice = BankChoices.FirstOrDefault(choice => string.Equals(choice.Entry, top, StringComparison.OrdinalIgnoreCase));
            OnPropertyChanged(nameof(SelectedBankChoice));
        }
        finally
        {
            _isRefreshing = false;
        }

        Groups[DrumGroupIndex].Count = _bankSet.AllPresets().Count(entry => entry.Preset.IsDrums);
        Groups[FavoriteGroupIndex].Count = _services?.Favorites().Count ?? 0;
        OnPropertyChanged(nameof(ShowsWindowsNote));
        OnPropertyChanged(nameof(HasBankProblem));
        OnPropertyChanged(nameof(BankProblemText));
        OnPropertyChanged(nameof(HasBankStack));
        OnPropertyChanged(nameof(IsModernMode));
        OnPropertyChanged(nameof(IsCompatibleMode));
        OnPropertyChanged(nameof(VoiceLimit));
        OnPropertyChanged(nameof(VoicesText));
        OnPropertyChanged(nameof(BankSelectIndex));
        Reload();
    }

    /// <summary>Liest den Klang neu aus der Spur (anderer Klang, Rückgängig) und zeigt seine Gruppe.</summary>
    public void Reload()
    {
        _sound = InstrumentCatalog.GmSettings(Definition);
        (int _, int program, bool isDrums) = CurrentSound;
        GmGroupViewModel wanted = _selectedGroup is { Index: FavoriteGroupIndex } favorites && (_services?.Favorites().Contains(Definition.PresetIdentifier) ?? false)
            ? favorites
            : Groups[isDrums ? DrumGroupIndex : GmNames.GroupOf(program)];
        SelectGroup(wanted);
        RebuildDrumNotes();
        RaiseSoundChanged();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        StopAudition();
        _auditionTimer.Dispose();
        Level.PropertyChanged -= OnLevelChanged;
        _track.SoundChanged -= OnTrackSoundChanged;
        foreach (InstrumentMacroViewModel macro in _followedMacros)
        {
            macro.PropertyChanged -= OnMacroChanged;
        }
    }

    /// <summary>Beendet einen angespielten Ton.</summary>
    public void StopAudition()
    {
        int note = Interlocked.Exchange(ref _auditionNote, -1);
        if (note >= 0)
        {
            _track.SendLiveNote(false, note, 0.0);
        }
    }

    /// <summary>Beendet einen angespielten Ton (Fenster wird geschlossen).</summary>
    public void EndAudition() => StopAudition();

    // Anderer Klang auf der Spur (Klangmenü, Pfeile im Kopf, Rückgängig): Auswahl und Werte folgen.
    private void OnTrackSoundChanged(object? sender, EventArgs eventArgs)
    {
        if (_track.InstrumentKind == InstrumentKind.GmSynth)
        {
            FollowMacros();
            Reload();
        }
    }

    // Die Karte baut ihre Regler bei jedem Klangwechsel neu: Ansicht und Ereignisse auf die neuen umhängen.
    private void FollowMacros()
    {
        foreach (InstrumentMacroViewModel macro in _followedMacros)
        {
            macro.PropertyChanged -= OnMacroChanged;
        }

        _followedMacros = [.. _card.Macros];
        foreach (InstrumentMacroViewModel macro in _followedMacros)
        {
            macro.PropertyChanged += OnMacroChanged;
        }

        OnPropertyChanged(nameof(Reverb));
        OnPropertyChanged(nameof(Chorus));
        OnPropertyChanged(nameof(Brightness));
        OnPropertyChanged(nameof(Attack));
        OnPropertyChanged(nameof(Release));
        OnPropertyChanged(nameof(Volume));
    }

    private void OnLevelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        OnPropertyChanged(nameof(IsBeginner));
        OnPropertyChanged(nameof(IsNotBeginner));
        OnPropertyChanged(nameof(IsExpert));
    }

    // Der Regler „Klang“ der Karte wurde gedreht: Auswahl und Titel folgen.
    private void OnMacroChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (sender is InstrumentMacroViewModel { Identifier: "program" } && eventArgs.PropertyName == nameof(InstrumentMacroViewModel.ValueText))
        {
            MarkSelection();
            RaiseSoundChanged();
        }
    }

    private InstrumentMacroViewModel? Macro(string identifier) => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier);

    private string Text(string key) => _localizationService[key];

    private string BankTitle(GmBankEntry entry) => BankTitle(entry.Entry, entry.Bank);

    private string BankTitle(string entry, GmSoundBank? bank) => entry switch
    {
        GeneralMidiSettings.WindowsBank => Text("Gm_BankWindows"),
        GeneralMidiSettings.BuiltInBank => Text("Gm_BankBuiltIn"),
        _ => bank is { Name.Length: > 0 } ? bank.Name + " (" + Path.GetFileName(entry) + ")" : Path.GetFileName(entry),
    };

    private string BankInfo(GmBankEntry entry) => entry.Bank is { } bank
        ? bank.Format + " · " + string.Format(Culture, Text("Gm_SoundCount"), bank.Presets.Count)
        : Text(entry.Problem == "unreadable" ? "Gm_BankInfoUnreadable" : "Gm_BankInfoMissing");

    private GmSynthParameters WithCurrentSound()
    {
        (int bank, int program, bool isDrums) = CurrentSound;
        GmSynthParameters named = _sound.Clone();
        named.BankMsb = bank;
        named.Program = program;
        named.IsDrums = isDrums;
        return named;
    }

    private void ChangeSettings(Action<GeneralMidiSettings> change)
    {
        if (_services is null || _isRefreshing)
        {
            return;
        }

        GeneralMidiSettings changed = Settings.Clone();
        change(changed);
        _services.ApplySettings(changed);
    }

    private void LoadBank(bool onTop)
    {
        if (_services?.Files.ShowOpenSoundFileDialog(SoundFileKind.SoundBank) is not { } path)
        {
            return;
        }

        try
        {
            GmBankLocator.EnsureDecoder();
            GmBankHost.Load(path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            _services.ReportStatus(string.Format(Culture, Text("Gm_BankUnreadable"), Path.GetFileName(path)));
            return;
        }

        _services.RememberBank(path);
        ChangeSettings(settings => settings.BankPaths = onTop
            ? [path, .. GmBankLocator.EffectiveEntries(settings).Where(entry => !string.Equals(entry, path, StringComparison.OrdinalIgnoreCase))]
            : [path]);
    }

    private void SelectGroup(GmGroupViewModel group)
    {
        bool isSearchCleared = _searchText.Length > 0 && !ReferenceEquals(group, _selectedGroup);
        _selectedGroup = group;
        foreach (GmGroupViewModel other in Groups)
        {
            other.IsSelected = ReferenceEquals(other, group);
        }

        if (isSearchCleared)
        {
            _searchText = string.Empty;
            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(IsSearching));
        }

        RebuildSounds();
        OnPropertyChanged(nameof(ListTitle));
    }

    private void RebuildSounds()
    {
        IReadOnlyCollection<string> favorites = _services?.Favorites() ?? [];
        IReadOnlyList<GmResolvedPreset> all = _bankSet.AllPresets();
        List<GmSoundItemViewModel> items = [];

        GmSoundItemViewModel Item(int bank, int program, bool isDrums, string? bankName)
        {
            string identifier = GmSynthSerializer.Identifier(bank, program, isDrums);
            string name = isDrums
                ? bankName ?? GmNames.DrumKit(program).ForCulture(Culture)
                : bank == 0 ? GmNames.Program(program).ForCulture(Culture) : bankName ?? GmNames.Program(program).ForCulture(Culture);
            string detail = !isDrums && bank != 0 ? string.Format(Culture, Text("Gm_Variation"), bank) : string.Empty;
            return new GmSoundItemViewModel(identifier, (program + 1).ToString("000", CultureInfo.InvariantCulture), name, detail, !isDrums && bank != 0, favorites.Contains(identifier), SelectSound, ToggleFavorite);
        }

        void AddProgram(int program)
        {
            items.Add(Item(0, program, false, null));
            items.AddRange(all.Where(entry => !entry.Preset.IsDrums && entry.Preset.Program == program && entry.Preset.Bank != 0).Select(entry => Item(entry.Preset.Bank, program, false, entry.Preset.Name)));
        }

        string search = _searchText.Trim();
        if (search.Length > 0)
        {
            for (int program = 0; program < 128; program++)
            {
                AddProgram(program);
            }

            items.AddRange(all.Where(entry => entry.Preset.IsDrums).Select(entry => Item(0, entry.Preset.Program, true, entry.Preset.Name)));
            items = [.. items.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || item.NumberText.Contains(search, StringComparison.Ordinal))];
        }
        else if (_selectedGroup is { Index: DrumGroupIndex })
        {
            items.AddRange(all.Where(entry => entry.Preset.IsDrums).Select(entry => Item(0, entry.Preset.Program, true, entry.Preset.Name)));
            if (items.Count == 0)
            {
                items.AddRange(GmNames.DrumKits.Select(kit => Item(0, kit.Program, true, null)));
            }
        }
        else if (_selectedGroup is { Index: FavoriteGroupIndex })
        {
            foreach (string identifier in favorites.Order(StringComparer.Ordinal))
            {
                if (GmSynthSerializer.ParseIdentifier(identifier) is { } favorite)
                {
                    items.Add(Item(favorite.Bank, favorite.Program, favorite.IsDrums, _bankSet.Resolve(favorite.Bank, favorite.Program, favorite.IsDrums) is { IsFallback: false } found ? found.Preset.Name : null));
                }
            }
        }
        else if (_selectedGroup is { } group)
        {
            for (int program = group.Index * 8; program < (group.Index * 8) + 8; program++)
            {
                AddProgram(program);
            }
        }

        Sounds.Clear();
        foreach (GmSoundItemViewModel item in items)
        {
            Sounds.Add(item);
        }

        MarkSelection();
        OnPropertyChanged(nameof(HasNoSounds));
        OnPropertyChanged(nameof(ListHint));
    }

    private void MarkSelection()
    {
        (int bank, int program, bool isDrums) = CurrentSound;
        string current = GmSynthSerializer.Identifier(bank, program, isDrums);
        foreach (GmSoundItemViewModel item in Sounds)
        {
            item.IsSelected = item.Identifier == current;
        }
    }

    private void SelectSound(GmSoundItemViewModel item) => ApplySound(item.Identifier, _isAuditionOnSelect);

    private void ToggleFavorite(GmSoundItemViewModel item)
    {
        if (_services is null)
        {
            return;
        }

        item.IsFavorite = !item.IsFavorite;
        _services.SetFavorite(item.Identifier, item.IsFavorite);
        Groups[FavoriteGroupIndex].Count = _services.Favorites().Count;
        if (_selectedGroup is { Index: FavoriteGroupIndex } && !IsSearching)
        {
            RebuildSounds();
        }
    }

    // Klang wechseln: neue Kennung, die Formung (Daten und Regler der Karte) bleibt – nur der Regler „Klang“ fällt weg,
    // sonst würde er die neue Wahl gleich wieder überschreiben.
    private void ApplySound(string identifier, bool audition)
    {
        StopAudition();
        (int bank, int program, bool isDrums) = CurrentSound;
        if (identifier != GmSynthSerializer.Identifier(bank, program, isDrums) || Definition.InstrumentMacros.ContainsKey("program"))
        {
            Dictionary<string, double> macros = new(Definition.InstrumentMacros);
            macros.Remove("program");
            TrackSoundState sound = new(InstrumentKind.GmSynth, identifier, Definition.InstrumentData, string.Empty, 0) { Macros = macros };
            _ = _track.ApplySoundAsync(sound, "Edit_ChangeSound");
            foreach (InstrumentMacroViewModel macro in _card.Macros)
            {
                macro.Refresh();
            }
        }

        if (audition)
        {
            Audition(CurrentSound.IsDrums ? 38 : 60);
        }
    }

    private void StepSound(int direction)
    {
        (int bank, int program, bool isDrums) = CurrentSound;
        if (isDrums)
        {
            List<int> kits = [.. _bankSet.AllPresets().Where(entry => entry.Preset.IsDrums).Select(entry => entry.Preset.Program).Distinct().Order()];
            if (kits.Count == 0)
            {
                return;
            }

            int position = kits.IndexOf(program);
            int next = kits[((position < 0 ? 0 : position + direction) + kits.Count) % kits.Count];
            ApplySound(GmSynthSerializer.Identifier(0, next, true), _isAuditionOnSelect);
        }
        else
        {
            ApplySound(GmSynthSerializer.Identifier(0, (program + direction + 128) % 128, false), _isAuditionOnSelect);
            _ = bank;
        }
    }

    private void Audition(int noteNumber)
    {
        StopAudition();
        Interlocked.Exchange(ref _auditionNote, noteNumber);
        _track.SendLiveNote(true, noteNumber, 0.8);
        _auditionTimer.Change(700, Timeout.Infinite);
    }

    private void RebuildDrumNotes()
    {
        DrumNotes.Clear();
        (int bank, int program, bool isDrums) = CurrentSound;
        if (!isDrums || _bankSet.Resolve(bank, program, true) is not { } kit)
        {
            return;
        }

        IReadOnlyList<SampleZone> zones = kit.Zones;
        for (int note = 27; note <= 87; note++)
        {
            int current = note;
            if (zones.Any(zone => current >= zone.LowKey && current <= zone.HighKey))
            {
                string name = Dsp.Instruments.Pads.PadsKits.GeneralMidiName(note);
                DrumNotes.Add(new GmDrumNoteViewModel(note, note.ToString(CultureInfo.InvariantCulture) + " · " + NoteNames[note % 12] + ((note / 12) - 2).ToString(CultureInfo.InvariantCulture), name.Length > 0 ? name : "–", Audition));
            }
        }
    }

    // Formung in den Daten der Spur ändern: speichern, in die Engine laden, ein Rückgängig-Schritt.
    private void Change(string mergeKey, Action<GmSynthParameters> apply)
    {
        if (_isRefreshing)
        {
            return;
        }

        GmSynthParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = GmSynthSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == GmSynthSerializer.Encode(_sound))
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "gm." + mergeKey, previousData, newData, StoreData, "Edit_GmSound"));
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = InstrumentCatalog.GmSettings(Definition);
        _card.RefreshEngine();
        RaiseSoundChanged();
    }

    private void RaiseSoundChanged()
    {
        OnPropertyChanged(nameof(SelectedTitle));
        OnPropertyChanged(nameof(SelectedMeta));
        OnPropertyChanged(nameof(IsDrums));
        OnPropertyChanged(nameof(IsMelodic));
        OnPropertyChanged(nameof(Transpose));
        OnPropertyChanged(nameof(TransposeText));
        OnPropertyChanged(nameof(FineTune));
        OnPropertyChanged(nameof(FineTuneText));
        OnPropertyChanged(nameof(BendRange));
        OnPropertyChanged(nameof(BendRangeText));
        OnPropertyChanged(nameof(Portamento));
        OnPropertyChanged(nameof(PortamentoText));
        OnPropertyChanged(nameof(UsesMixerEffects));
        OnPropertyChanged(nameof(BankMsb));
        OnPropertyChanged(nameof(BankLsb));
    }
}
