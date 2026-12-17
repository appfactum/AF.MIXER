using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Wofür AF.MIXER vor allem genutzt wird (Ersteinrichtung → Vorlage).</summary>
public enum ProjectPurpose
{
    /// <summary>Beats und Hip-Hop: Drums, Bass, Keys.</summary>
    Beats,

    /// <summary>Songs schreiben: Klavier, E-Piano, Bass, Drums.</summary>
    Songwriting,

    /// <summary>Elektronische Musik: Drums, AF Poly, Bass, FM.</summary>
    Electronic,

    /// <summary>Leeres Projekt mit einer Klavierspur.</summary>
    Empty,

    /// <summary>Aufnehmen: Gesang- und Gitarrenspur (Audio), Gesang scharfgeschaltet.</summary>
    Recording,

    /// <summary>Mischen und Mastern: leeres Projekt für fertige Spuren (Audio-Dateien).</summary>
    Mixing,
}

/// <summary>Projektvorlagen für die Ersteinrichtung und „Neu“.</summary>
public static class ProjectTemplates
{
    // Flügel und E-Piano spielen als AF Keys mit dem passenden Klang; die Spuren heißen „Flügel“ bzw. „E-Piano“.
    private static readonly TemplateTrack Piano = new(InstrumentKind.Keys, AfKeysPresets.ConcertGrand.Identifier, new LocalizedName("Piano", "Flügel"), "track-blue");
    private static readonly TemplateTrack ElectricPiano = new(InstrumentKind.Keys, AfKeysPresets.ClassicTine.Identifier, new LocalizedName("Electric Piano", "E-Piano"), "track-teal");
    private static readonly TemplateTrack BeatDrums = new(InstrumentKind.Pads, "pads.hiphop-boom-bap", new LocalizedName("Drums", "Drums"), "track-red");
    private static readonly TemplateTrack ElectronicChords = new(InstrumentKind.Poly, "poly.ju60-house-chord", new LocalizedName("AF Poly", "AF Poly"), "track-violet");
    private static readonly TemplateTrack Vocals = new(InstrumentKind.Audio, string.Empty, new LocalizedName("Vocals", "Gesang"), "track-orange", InputChannel: 0, IsArmed: true);
    private static readonly TemplateTrack Guitar = new(InstrumentKind.Audio, string.Empty, new LocalizedName("Guitar", "Gitarre"), "track-amber", InputChannel: 1);

    /// <summary>Erzeugt ein Projekt für einen Zweck.</summary>
    public static ProjectDocument Create(ProjectPurpose purpose, string projectName, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        (TemplateTrack Track, double Volume)[] trackKinds = purpose switch
        {
            ProjectPurpose.Beats => [(BeatDrums, -6.0), (Default(InstrumentKind.MonoSynth), -8.0), (ElectricPiano, -9.0)],
            ProjectPurpose.Songwriting => [(Piano, -6.0), (ElectricPiano, -10.0), (Default(InstrumentKind.MonoSynth), -9.0), (Default(InstrumentKind.DrumMachine), -8.0)],
            ProjectPurpose.Electronic => [(Default(InstrumentKind.DrumMachine), -6.0), (ElectronicChords, -12.0), (Default(InstrumentKind.MonoSynth), -8.0), (Default(InstrumentKind.FmSynth), -10.0)],
            ProjectPurpose.Recording => [(Vocals, -6.0), (Guitar, -8.0)],
            ProjectPurpose.Mixing => [],
            _ => [(Piano, -6.0)],
        };
        ProjectDocument project = new()
        {
            Name = projectName,
            TempoBeatsPerMinute = purpose switch
            {
                ProjectPurpose.Beats => 90.0,
                ProjectPurpose.Electronic => 124.0,
                ProjectPurpose.Mixing => 120.0,
                _ => 100.0,
            },
            KeyIsMinor = purpose is ProjectPurpose.Beats or ProjectPurpose.Electronic,
            KeyRootPitchClass = purpose == ProjectPurpose.Electronic ? 9 : 0,
        };
        foreach ((TemplateTrack track, double volume) in trackKinds)
        {
            project.Tracks.Add(new TrackDefinition
            {
                Name = track.Name.ForCulture(culture),
                InstrumentKind = track.Kind,
                PresetIdentifier = track.PresetIdentifier,
                ColorToken = track.ColorToken,
                VolumeDecibels = volume,
                AudioInputChannel = track.InputChannel,
                IsRecordArmed = track.IsArmed,
            });
        }

        if (purpose is not ProjectPurpose.Empty and not ProjectPurpose.Mixing)
        {
            int beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
            project.Sections.Add(new SongSection { KindKey = "intro", StartBeat = 0, LengthBeats = 4 * beatsPerBar, ColorToken = "track-grey" });
            project.Sections.Add(new SongSection { KindKey = "verse", StartBeat = 4 * beatsPerBar, LengthBeats = 8 * beatsPerBar, ColorToken = "track-blue" });
            project.Sections.Add(new SongSection { KindKey = "chorus", StartBeat = 12 * beatsPerBar, LengthBeats = 8 * beatsPerBar, ColorToken = "track-violet" });
        }

        return project;
    }

    /// <summary>Spur einer Vorlage mit dem Standardklang ihres Instruments.</summary>
    private static TemplateTrack Default(InstrumentKind kind)
    {
        InstrumentKindInfo kindInfo = InstrumentCatalog.Info(kind);
        return new TemplateTrack(kind, kindInfo.DefaultPresetIdentifier, kindInfo.Name, kindInfo.DefaultColorToken);
    }

    private sealed record TemplateTrack(InstrumentKind Kind, string PresetIdentifier, LocalizedName Name, string ColorToken, int InputChannel = 0, bool IsArmed = false);
}

/// <summary>
/// Ersteinrichtung beim ersten Start (und erneut aus den Einstellungen): Audio prüfen, Arbeitsordner wählen,
/// Zweck wählen (Vorlage), Erfahrung wählen (Bedienstufe), Klänge der Sample-Bibliothek laden (läuft im Hintergrund
/// weiter), loslegen.
/// </summary>
public sealed class FirstRunViewModel : ObservableObject
{
    private const int StepCount = 6;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private bool _isOpen;
    private int _stepIndex;
    private ProjectPurpose _purpose = ProjectPurpose.Songwriting;
    private ComplexityLevel _experience = ComplexityLevel.Beginner;
    private string _workFolder = string.Empty;

    /// <summary>Erzeugt den Assistenten.</summary>
    public FirstRunViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        NextCommand = new RelayCommand(Next);
        BackCommand = new RelayCommand(() => StepIndex--, () => _stepIndex > 0);
        SkipCommand = new RelayCommand(Skip);
        TestToneCommand = new RelayCommand(() => _main.PlaybackEngineForPreview?.StartTestTone());
        SetPurposeCommand = new RelayCommand<ProjectPurpose>(purpose => Purpose = purpose);
        SetExperienceCommand = new RelayCommand<ComplexityLevel>(level => Experience = level);
        UseDefaultWorkFolderCommand = new RelayCommand(() => WorkFolder = Projects.ProjectFolders.DefaultProjectsRoot);
    }

    /// <summary>Assistent sichtbar.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>Schritt 0 … 5.</summary>
    public int StepIndex
    {
        get => _stepIndex;
        private set
        {
            if (SetProperty(ref _stepIndex, Math.Clamp(value, 0, StepCount - 1)))
            {
                OnPropertyChanged(nameof(IsAudioStep));
                OnPropertyChanged(nameof(IsWorkFolderStep));
                OnPropertyChanged(nameof(IsPurposeStep));
                OnPropertyChanged(nameof(IsExperienceStep));
                OnPropertyChanged(nameof(IsSamplesStep));
                OnPropertyChanged(nameof(IsStartStep));
                OnPropertyChanged(nameof(StepText));
                OnPropertyChanged(nameof(NextText));
                BackCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Schritt Audio.</summary>
    public bool IsAudioStep => _stepIndex == 0;

    /// <summary>Schritt Arbeitsordner.</summary>
    public bool IsWorkFolderStep => _stepIndex == 1;

    /// <summary>Schritt Zweck.</summary>
    public bool IsPurposeStep => _stepIndex == 2;

    /// <summary>Schritt Erfahrung.</summary>
    public bool IsExperienceStep => _stepIndex == 3;

    /// <summary>Schritt Klänge (Sample-Bibliothek laden).</summary>
    public bool IsSamplesStep => _stepIndex == 4;

    /// <summary>Schritt Loslegen.</summary>
    public bool IsStartStep => _stepIndex == 5;

    /// <summary>Sample-Bibliothek (Schritt Klänge): Pakete laden, auch nach dem Abschluss weiter im Hintergrund.</summary>
    public Samples.SampleLibraryViewModel SampleLibrary => _main.SampleLibrary;

    /// <summary>Gewählter Arbeitsordner (Projekte, eigene Presets); wird beim Abschluss übernommen.</summary>
    public string WorkFolder
    {
        get => _workFolder;
        set => SetProperty(ref _workFolder, (value ?? string.Empty).Trim());
    }

    /// <summary>Setzt den Arbeitsordner auf den Standard (Dokumente\AF.MIXER).</summary>
    public IRelayCommand UseDefaultWorkFolderCommand { get; }

    /// <summary>„Schritt 2 von 4“.</summary>
    public string StepText => string.Format(_localizationService.CurrentCulture, _localizationService["FirstRun_StepFormat"], _stepIndex + 1, StepCount);

    /// <summary>Beschriftung des Weiter-Knopfs.</summary>
    public string NextText => _localizationService[_stepIndex == StepCount - 1 ? "FirstRun_Start" : "FirstRun_Next"];

    /// <summary>Gewählter Zweck.</summary>
    public ProjectPurpose Purpose
    {
        get => _purpose;
        set => SetProperty(ref _purpose, value);
    }

    /// <summary>Gewählte Erfahrung (wird zur Bedienstufe).</summary>
    public ComplexityLevel Experience
    {
        get => _experience;
        set => SetProperty(ref _experience, value);
    }

    /// <summary>Audioformat (Schritt Audio).</summary>
    public string AudioFormatText => _main.AudioFormatText;

    /// <summary>Weiter bzw. Loslegen.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>Zurück.</summary>
    public IRelayCommand BackCommand { get; }

    /// <summary>Überspringen (Standard-Einstellungen bleiben).</summary>
    public IRelayCommand SkipCommand { get; }

    /// <summary>Testton.</summary>
    public IRelayCommand TestToneCommand { get; }

    /// <summary>Wählt den Zweck.</summary>
    public IRelayCommand<ProjectPurpose> SetPurposeCommand { get; }

    /// <summary>Wählt die Erfahrung.</summary>
    public IRelayCommand<ComplexityLevel> SetExperienceCommand { get; }

    /// <summary>Beispielprojekte zum Anhören (Schritt Loslegen): öffnen das Beispiel statt der Vorlage.</summary>
    public IReadOnlyList<ExampleProjectItemViewModel> Examples => [.. _main.ExampleProjectItems.Select(item => new ExampleProjectItemViewModel(
        item.Info,
        item.Title,
        item.Description,
        new RelayCommand(() =>
        {
            ApplyWorkFolder();
            _main.Complexity.SetAll(_experience);
            _main.OpenExampleProject(item.Info.Kind);
            Complete();
        })))];

    /// <summary>Öffnet den Assistenten am ersten Schritt.</summary>
    public void Open()
    {
        StepIndex = 0;
        WorkFolder = _main.ProjectsFolder;
        OnPropertyChanged(nameof(AudioFormatText));
        OnPropertyChanged(nameof(Examples));
        IsOpen = true;
    }

    private void Next()
    {
        if (_stepIndex < StepCount - 1)
        {
            StepIndex++;
            return;
        }

        ApplyWorkFolder();
        _main.Complexity.SetAll(_experience);
        _main.LoadProject(ProjectTemplates.Create(_purpose, _localizationService["Project_UntitledName"], _localizationService.CurrentCulture), projectFilePath: null);
        Complete();
    }

    private void Skip() => Complete();

    // Beim ersten Start ist der Ordner meist leer – dann wird nur die Einstellung gesetzt; sonst zieht der Inhalt um.
    private void ApplyWorkFolder() => _ = _main.ChangeWorkFolderAsync(_workFolder);

    private void Complete()
    {
        _main.AppSettings.IsFirstRunCompleted = true;
        _main.SaveSettings();
        IsOpen = false;
    }
}
