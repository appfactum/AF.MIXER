using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Ergebnis einer Prüfung des Mix-Checks.</summary>
public enum MixCheckState
{
    /// <summary>Noch keine Aussage (zu wenig gemessen).</summary>
    Unknown,

    /// <summary>In Ordnung.</summary>
    Good,

    /// <summary>Hinweis.</summary>
    Warning,

    /// <summary>Problem.</summary>
    Problem,
}

/// <summary>Eine Zeile des Mix-Checks (Übersteuerung, Lautheit, Breite, Mono).</summary>
public sealed class MixCheckItemViewModel : ObservableObject
{
    private MixCheckState _state;
    private string _valueText = string.Empty;
    private string _adviceText = string.Empty;

    internal MixCheckItemViewModel(string titleKey) => TitleKey = titleKey;

    /// <summary>Ressourcenschlüssel des Titels.</summary>
    public string TitleKey { get; }

    /// <summary>Titel.</summary>
    public string Title { get; internal set; } = string.Empty;

    /// <summary>Zustand.</summary>
    public MixCheckState State
    {
        get => _state;
        internal set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsGood));
                OnPropertyChanged(nameof(IsWarning));
                OnPropertyChanged(nameof(IsProblem));
            }
        }
    }

    /// <summary>In Ordnung.</summary>
    public bool IsGood => _state == MixCheckState.Good;

    /// <summary>Hinweis.</summary>
    public bool IsWarning => _state == MixCheckState.Warning;

    /// <summary>Problem.</summary>
    public bool IsProblem => _state == MixCheckState.Problem;

    /// <summary>Messwert.</summary>
    public string ValueText
    {
        get => _valueText;
        internal set => SetProperty(ref _valueText, value);
    }

    /// <summary>Erklärung und Abhilfe.</summary>
    public string AdviceText
    {
        get => _adviceText;
        internal set => SetProperty(ref _adviceText, value);
    }

    internal void Notify() => OnPropertyChanged(nameof(Title));
}

/// <summary>Gespeicherter Mix-Stand (A/B).</summary>
public sealed class MixSnapshotViewModel : ObservableObject
{
    private bool _isActive;

    internal MixSnapshotViewModel(MixSnapshotDefinition definition) => Definition = definition;

    /// <summary>Gespeicherte Werte.</summary>
    public MixSnapshotDefinition Definition { get; }

    /// <summary>Name („A“, „B“).</summary>
    public string Name => Definition.Name;

    /// <summary>Gerade abgerufen.</summary>
    public bool IsActive
    {
        get => _isActive;
        internal set => SetProperty(ref _isActive, value);
    }
}

/// <summary>
/// Mix-Check im Mixer-Vollbild: prüft laufend Übersteuerung, Lautheit gegen das Ziel, Stereobreite und
/// Mono-Verträglichkeit, zeigt das Spektrum des Masters und verwaltet die Schnappschüsse A/B mit Lautheitsangleich.
/// </summary>
public sealed class MixCheckViewModel : ObservableObject
{
    private const int SpectrumBandCount = 32;
    private const int RefreshFrames = 6;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private readonly SpectrumAnalyzer _spectrumAnalyzer = new(4_096);
    private readonly double[] _bandFrequencies = [.. Enumerable.Range(0, SpectrumBandCount).Select(bandIndex => 30.0 * Math.Pow(16_000.0 / 30.0, bandIndex / (double)(SpectrumBandCount - 1)))];
    private PlaybackEngine? _playbackEngine;
    private int _frameCounter;
    private bool _isLoudnessMatchEnabled = true;
    private IReadOnlyList<double> _spectrum = [];

    /// <summary>Erzeugt den Mix-Check.</summary>
    public MixCheckViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        Items = [new("MixCheck_Clipping"), new("MixCheck_Loudness"), new("MixCheck_Width"), new("MixCheck_Mono")];
        SaveSnapshotCommand = new RelayCommand<string>(SaveSnapshot);
        RecallSnapshotCommand = new RelayCommand<MixSnapshotViewModel>(Recall);
        ResetMeasurementCommand = new RelayCommand(() => _main.MasterChannel?.ResetLoudnessCommand.Execute(null));
        RefreshTitles();
        _localizationService.CultureChanged += (_, _) => RefreshTitles();
    }

    /// <summary>Prüfungen.</summary>
    public IReadOnlyList<MixCheckItemViewModel> Items { get; }

    /// <summary>Schnappschüsse des Projekts.</summary>
    public ObservableCollection<MixSnapshotViewModel> Snapshots { get; } = [];

    /// <summary>Speichert den aktuellen Mix (Parameter: Name „A“ oder „B“).</summary>
    public IRelayCommand<string> SaveSnapshotCommand { get; }

    /// <summary>Ruft einen Schnappschuss ab.</summary>
    public IRelayCommand<MixSnapshotViewModel> RecallSnapshotCommand { get; }

    /// <summary>Startet die Lautheitsmessung neu.</summary>
    public IRelayCommand ResetMeasurementCommand { get; }

    /// <summary>Lautheitsangleich beim A/B-Vergleich (nur das Abhören wird angeglichen).</summary>
    public bool IsLoudnessMatchEnabled
    {
        get => _isLoudnessMatchEnabled;
        set
        {
            if (SetProperty(ref _isLoudnessMatchEnabled, value) && !value && _playbackEngine is not null)
            {
                _playbackEngine.MonitorTrimDecibels = 0.0;
                OnPropertyChanged(nameof(MonitorTrimText));
            }
        }
    }

    /// <summary>Aktuelle Abhör-Korrektur als Text.</summary>
    public string MonitorTrimText => _playbackEngine is null || Math.Abs(_playbackEngine.MonitorTrimDecibels) < 0.05
        ? string.Empty
        : string.Format(_localizationService.CurrentCulture, _localizationService["MixCheck_TrimFormat"], _playbackEngine.MonitorTrimDecibels.ToString("+0.0;−0.0", _localizationService.CurrentCulture));

    /// <summary>Spektrum des Masters, Pegel 0 … 1 je Band (−90 … 0 dB).</summary>
    public IReadOnlyList<double> Spectrum
    {
        get => _spectrum;
        private set => SetProperty(ref _spectrum, value);
    }

    /// <summary>Übernimmt eine neue Engine (Projekt geladen).</summary>
    public void Load(PlaybackEngine playbackEngine)
    {
        _playbackEngine = playbackEngine;
        Snapshots.Clear();
        foreach (MixSnapshotDefinition snapshotDefinition in playbackEngine.Project.MixSnapshots)
        {
            Snapshots.Add(new MixSnapshotViewModel(snapshotDefinition));
        }

        OnPropertyChanged(nameof(MonitorTrimText));
    }

    /// <summary>Pro Bild; rechnet nur, wenn der Mixer im Vollbild oder im eigenen Fenster sichtbar ist.</summary>
    public void RefreshFromEngine()
    {
        if (_playbackEngine is null || !_main.IsMixerVisible || ++_frameCounter < RefreshFrames)
        {
            return;
        }

        _frameCounter = 0;
        LoudnessMeter loudness = _playbackEngine.Master.Loudness;
        double targetLufs = _main.AppSettings.LoudnessTargetLufs;
        CultureInfo culture = _localizationService.CurrentCulture;

        MixCheckItemViewModel clipping = Items[0];
        double truePeak = loudness.MaximumTruePeakDecibels;
        clipping.ValueText = truePeak <= -119 ? "−∞ dBTP" : truePeak.ToString("+0.0;−0.0;0.0", culture) + " dBTP";
        (clipping.State, clipping.AdviceText) = truePeak switch
        {
            <= -119 => (MixCheckState.Unknown, _localizationService["MixCheck_NeedsPlayback"]),
            > 0.0 => (MixCheckState.Problem, _localizationService["MixCheck_ClippingProblem"]),
            > -1.0 => (MixCheckState.Warning, _localizationService["MixCheck_ClippingWarning"]),
            _ => (MixCheckState.Good, _localizationService["MixCheck_ClippingGood"]),
        };

        MixCheckItemViewModel loudnessItem = Items[1];
        double integratedLufs = loudness.IntegratedLufs;
        loudnessItem.ValueText = integratedLufs <= -69.9 ? "−∞ LUFS" : integratedLufs.ToString("0.0", culture) + " LUFS";
        double difference = integratedLufs - targetLufs;
        (loudnessItem.State, loudnessItem.AdviceText) = integratedLufs <= -69.9
            ? (MixCheckState.Unknown, _localizationService["MixCheck_NeedsPlayback"])
            : Math.Abs(difference) <= 1.5
                ? (MixCheckState.Good, _localizationService["MixCheck_LoudnessGood"])
                : difference < 0
                    ? (Math.Abs(difference) > 6 ? MixCheckState.Problem : MixCheckState.Warning, string.Format(culture, _localizationService["MixCheck_LoudnessQuiet"], Math.Abs(difference).ToString("0.0", culture)))
                    : (difference > 4 ? MixCheckState.Problem : MixCheckState.Warning, string.Format(culture, _localizationService["MixCheck_LoudnessLoud"], difference.ToString("0.0", culture)));

        bool hasSignal = loudness.ShortTermLufs > -60.0;
        MixCheckItemViewModel width = Items[2];
        width.ValueText = (loudness.StereoWidth * 100.0).ToString("0", culture) + " %";
        (width.State, width.AdviceText) = !hasSignal
            ? (MixCheckState.Unknown, _localizationService["MixCheck_NeedsPlayback"])
            : loudness.StereoWidth switch
            {
                < 0.08 => (MixCheckState.Warning, _localizationService["MixCheck_WidthNarrow"]),
                > 0.85 => (MixCheckState.Warning, _localizationService["MixCheck_WidthWide"]),
                _ => (MixCheckState.Good, _localizationService["MixCheck_WidthGood"]),
            };

        MixCheckItemViewModel mono = Items[3];
        mono.ValueText = loudness.Correlation.ToString("+0.00;−0.00;0.00", culture);
        (mono.State, mono.AdviceText) = !hasSignal
            ? (MixCheckState.Unknown, _localizationService["MixCheck_NeedsPlayback"])
            : loudness.Correlation switch
            {
                < 0.0 => (MixCheckState.Problem, _localizationService["MixCheck_MonoProblem"]),
                < 0.3 => (MixCheckState.Warning, _localizationService["MixCheck_MonoWarning"]),
                _ => (MixCheckState.Good, _localizationService["MixCheck_MonoGood"]),
            };

        double[] levels = new double[SpectrumBandCount];
        _spectrumAnalyzer.Analyze(_playbackEngine.Master.OutputTap, _playbackEngine.SampleRate, _bandFrequencies, levels);
        Spectrum = [.. levels.Select(level => Math.Clamp((level + 90.0) / 90.0, 0.0, 1.0))];
    }

    private void RefreshTitles()
    {
        foreach (MixCheckItemViewModel item in Items)
        {
            item.Title = _localizationService[item.TitleKey];
            item.Notify();
        }
    }

    private void SaveSnapshot(string? name)
    {
        if (_playbackEngine is null || string.IsNullOrEmpty(name))
        {
            return;
        }

        ProjectDocument project = _playbackEngine.Project;
        MixSnapshotDefinition snapshot = new()
        {
            Name = name,
            IntegratedLufs = _playbackEngine.Master.Loudness.IntegratedLufs,
            MasterVolumeDecibels = project.MasterVolumeDecibels,
            Tracks = [.. project.Tracks.Select(track => new MixSnapshotChannel { VolumeDecibels = track.VolumeDecibels, Pan = track.Pan, IsMuted = track.IsMuted, SendLevels = [.. track.SendLevels] })],
            ReturnBuses = [.. project.ReturnBuses.Select(bus => new MixSnapshotChannel { VolumeDecibels = bus.VolumeDecibels, IsMuted = bus.IsMuted })],
        };
        project.MixSnapshots.RemoveAll(existing => existing.Name == name);
        project.MixSnapshots.Add(snapshot);
        project.MixSnapshots.Sort((first, second) => string.CompareOrdinal(first.Name, second.Name));
        Load(_playbackEngine);
        foreach (MixSnapshotViewModel snapshotViewModel in Snapshots)
        {
            snapshotViewModel.IsActive = snapshotViewModel.Name == name;
        }
    }

    private void Recall(MixSnapshotViewModel? snapshot)
    {
        if (snapshot is null || _playbackEngine is null)
        {
            return;
        }

        _main.ApplyMixSnapshot(snapshot.Definition);
        foreach (MixSnapshotViewModel other in Snapshots)
        {
            other.IsActive = ReferenceEquals(other, snapshot);
        }

        // Lautheitsangleich: lautere Fassungen werden beim Abhören auf die leiseste gemessene abgesenkt,
        // damit „lauter“ nicht mit „besser“ verwechselt wird.
        if (_isLoudnessMatchEnabled)
        {
            double[] measuredLoudness = [.. Snapshots.Select(other => other.Definition.IntegratedLufs).Where(lufs => lufs > -69.9)];
            _playbackEngine.MonitorTrimDecibels = measuredLoudness.Length >= 2 && snapshot.Definition.IntegratedLufs > -69.9
                ? measuredLoudness.Min() - snapshot.Definition.IntegratedLufs
                : 0.0;
        }

        OnPropertyChanged(nameof(MonitorTrimText));
    }
}
