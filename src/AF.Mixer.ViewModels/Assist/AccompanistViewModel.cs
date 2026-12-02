using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Auswahl-Chip (Stil).</summary>
public sealed class AccompanimentStyleChoice : ObservableObject
{
    private bool _isSelected;

    internal AccompanimentStyleChoice(AccompanimentStyle style, string title, string description)
    {
        Style = style;
        Title = title;
        Description = description;
    }

    /// <summary>Stil.</summary>
    public AccompanimentStyle Style { get; }

    /// <summary>Titel.</summary>
    public string Title { get; }

    /// <summary>Kurzbeschreibung.</summary>
    public string Description { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>Mitspieler an/aus.</summary>
public sealed class AccompanistPartChoice : ObservableObject
{
    private bool _isEnabled;

    internal AccompanistPartChoice(AccompanistPart part, string title, bool isEnabled)
    {
        Part = part;
        Title = title;
        _isEnabled = isEnabled;
    }

    /// <summary>Rolle.</summary>
    public AccompanistPart Part { get; }

    /// <summary>Titel.</summary>
    public string Title { get; }

    /// <summary>Spielt mit.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }
}

/// <summary>Ein Abschnitt mit Intensität (ab Standard einstellbar).</summary>
public sealed class AccompanimentSectionViewModel : ObservableObject
{
    private readonly ILocalizationService _localizationService;
    private double _intensity;

    internal AccompanimentSectionViewModel(AccompanimentSection section, string name, ILocalizationService localizationService)
    {
        Section = section;
        Name = name;
        _localizationService = localizationService;
        _intensity = section.Intensity;
    }

    /// <summary>Abschnitt.</summary>
    public AccompanimentSection Section { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Intensität 0 … 1.</summary>
    public double Intensity
    {
        get => _intensity;
        set
        {
            if (SetProperty(ref _intensity, Math.Clamp(value, 0, 1)))
            {
                OnPropertyChanged(nameof(IntensityText));
            }
        }
    }

    /// <summary>„leise“, „mittel“, „voll“.</summary>
    public string IntensityText => _localizationService[_intensity < 0.35 ? "Accompanist_IntensityLow" : _intensity < 0.75 ? "Accompanist_IntensityMid" : "Accompanist_IntensityHigh"];
}

/// <summary>
/// Dialog „Begleitmusiker“: Stil, Mitspieler und (ab Standard) Intensität je Abschnitt wählen, dann einspielen. Die
/// Begleitung folgt Tonart, Tempo und den Akkorden der eigenen Spuren (Akkordspur); ohne Akkorde schlägt sie eine bekannte
/// Folge vor. Erneutes Einspielen oder „Neu würfeln“ ersetzt die vorige Begleitung – als ein Rückgängig-Schritt.
/// </summary>
public sealed class AccompanistViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private bool _isOpen;
    private int _seed = 1;
    private AccompanimentStyleChoice? _selectedStyle;
    private IReadOnlyList<AccompanimentSectionViewModel> _sections = [];

    /// <summary>Erzeugt den Dialog.</summary>
    public AccompanistViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        ApplyCommand = new RelayCommand(Apply);
        RerollCommand = new RelayCommand(() =>
        {
            _seed++;
            Apply();
        });
        RemoveCommand = new RelayCommand(() => _main.ApplyAccompaniment([], "Edit_RemoveAccompaniment"), () => HasAccompaniment);
        CloseCommand = new RelayCommand(() => IsOpen = false);
        SelectStyleCommand = new RelayCommand<AccompanimentStyleChoice>(choice => SelectedStyle = choice);
        BuildChoices();
        _localizationService.CultureChanged += (_, _) => BuildChoices();
    }

    /// <summary>Sichtbar.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set => SetProperty(ref _isOpen, value);
    }

    /// <summary>Stile.</summary>
    public IReadOnlyList<AccompanimentStyleChoice> Styles { get; private set; } = [];

    /// <summary>Gewählter Stil.</summary>
    public AccompanimentStyleChoice? SelectedStyle
    {
        get => _selectedStyle;
        set
        {
            if (value is not null && SetProperty(ref _selectedStyle, value))
            {
                foreach (AccompanimentStyleChoice choice in Styles)
                {
                    choice.IsSelected = ReferenceEquals(choice, value);
                }
            }
        }
    }

    /// <summary>Mitspieler.</summary>
    public IReadOnlyList<AccompanistPartChoice> Parts { get; private set; } = [];

    /// <summary>Abschnitte mit Intensität.</summary>
    public IReadOnlyList<AccompanimentSectionViewModel> Sections
    {
        get => _sections;
        private set => SetProperty(ref _sections, value);
    }

    /// <summary>„Spielt in A-Moll, 92 BPM“.</summary>
    public string IntroText => string.Format(_localizationService.CurrentCulture, _localizationService["Accompanist_Intro"], _main.KeyText, _main.Project.TempoBeatsPerMinute.ToString("0.#", _localizationService.CurrentCulture));

    /// <summary>Herkunft der Akkorde.</summary>
    public string ChordSourceText { get; private set; } = string.Empty;

    /// <summary>Die ersten Akkorde („Am · F · C · G“).</summary>
    public string ChordPreviewText { get; private set; } = string.Empty;

    /// <summary>True, wenn es schon eine Begleitung gibt (Einspielen ersetzt sie).</summary>
    public bool HasAccompaniment => _main.Project.Tracks.Any(track => track.AccompanistPart.Length > 0);

    /// <summary>Einspielen.</summary>
    public IRelayCommand ApplyCommand { get; }

    /// <summary>Neu würfeln (andere Variation, ersetzt die vorige Begleitung).</summary>
    public IRelayCommand RerollCommand { get; }

    /// <summary>Begleitung entfernen.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Schließen.</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Stil wählen.</summary>
    public IRelayCommand<AccompanimentStyleChoice> SelectStyleCommand { get; }

    /// <summary>Öffnet den Dialog mit dem aktuellen Stand des Projekts.</summary>
    public void Open()
    {
        ProjectDocument project = _main.Project;
        List<AccompanimentSection> sections = AccompanimentGenerator.SectionsOf(project);
        Sections = [.. sections.Select(section => new AccompanimentSectionViewModel(section, SectionName(section.KindKey, project), _localizationService))];
        int beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        int barCount = Math.Max(1, (int)Math.Ceiling(sections.Max(section => section.StartBeat + section.LengthBeats) / beatsPerBar));
        (Editing.Chord[] chords, int detected) = AccompanimentGenerator.ChordsPerBar(project, barCount);
        ChordSourceText = detected > 0
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Accompanist_ChordsDetected"], detected)
            : _localizationService["Accompanist_ChordsSuggested"];
        ChordPreviewText = string.Join(" · ", chords.Take(8).Select(chord => chord.Name(_localizationService.CurrentCulture)));
        OnPropertyChanged(nameof(ChordSourceText));
        OnPropertyChanged(nameof(ChordPreviewText));
        OnPropertyChanged(nameof(IntroText));
        OnPropertyChanged(nameof(HasAccompaniment));
        RemoveCommand.NotifyCanExecuteChanged();
        IsOpen = true;
    }

    /// <summary>Öffnet den Dialog mit einer bestimmten Besetzung (z. B. nur Bass aus dem Coach).</summary>
    public void OpenWith(IReadOnlyCollection<AccompanistPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        foreach (AccompanistPartChoice choice in Parts)
        {
            choice.IsEnabled = parts.Contains(choice.Part);
        }

        Open();
    }

    /// <summary>Erzeugt die Spuren (für Tests ohne Projektänderung).</summary>
    public List<AccompanimentTrack> CreateTracks()
    {
        AccompanimentStyle style = _selectedStyle?.Style ?? AccompanimentStyle.Pop;
        HashSet<AccompanistPart> parts = [.. Parts.Where(part => part.IsEnabled).Select(part => part.Part)];
        List<AccompanimentSection> sections = _sections.Count > 0
            ? [.. _sections.Select(section => section.Section with { Intensity = section.Intensity })]
            : AccompanimentGenerator.SectionsOf(_main.Project);
        string styleName = _localizationService["AccompanimentStyle_" + style];
        return AccompanimentGenerator.Generate(
            _main.Project,
            style,
            parts,
            sections,
            _seed,
            part => string.Format(_localizationService.CurrentCulture, _localizationService["Accompanist_TrackName"], _localizationService["AccompanistPart_" + part], styleName));
    }

    private void Apply()
    {
        List<AccompanimentTrack> tracks = CreateTracks();
        if (tracks.Count == 0)
        {
            _main.ShowStatus(_localizationService["Accompanist_NoParts"]);
            return;
        }

        _main.ApplyAccompaniment([.. tracks.Select(track => track.Track)], "Edit_Accompaniment");
        OnPropertyChanged(nameof(HasAccompaniment));
        RemoveCommand.NotifyCanExecuteChanged();
    }

    private string SectionName(string kindKey, ProjectDocument project)
    {
        string name = _localizationService["Section_" + kindKey];
        return project.Sections.Count == 0 ? _localizationService["Accompanist_WholeSong"] : name;
    }

    private void BuildChoices()
    {
        AccompanimentStyle selected = _selectedStyle?.Style ?? AccompanimentStyle.Pop;
        Styles = [.. Enum.GetValues<AccompanimentStyle>().Select(style => new AccompanimentStyleChoice(style, _localizationService["AccompanimentStyle_" + style], _localizationService["AccompanimentStyleHint_" + style]))];
        HashSet<AccompanistPart> enabled = Parts.Count > 0 ? [.. Parts.Where(part => part.IsEnabled).Select(part => part.Part)] : [AccompanistPart.Drums, AccompanistPart.Bass, AccompanistPart.Keys];
        Parts = [.. Enum.GetValues<AccompanistPart>().Select(part => new AccompanistPartChoice(part, _localizationService["AccompanistPart_" + part], enabled.Contains(part)))];
        _selectedStyle = null;
        SelectedStyle = Styles.First(choice => choice.Style == selected);
        OnPropertyChanged(nameof(Styles));
        OnPropertyChanged(nameof(Parts));
        OnPropertyChanged(nameof(IntroText));
    }
}
