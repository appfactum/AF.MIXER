using AF.Mixer.Dsp.Instruments.Swarm;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Eine Möglichkeit in einer Reihe von Schaltflächen (Flugzeit, Flugweise, Beginn).</summary>
public sealed class SwarmOptionViewModel : ObservableObject
{
    private readonly Func<string> _name;
    private readonly Func<bool> _isSelected;

    internal SwarmOptionViewModel(Func<string> name, Func<bool> isSelected, Action select)
    {
        _name = name;
        _isSelected = isSelected;
        SelectCommand = new RelayCommand(() =>
        {
            select();
            Refresh();
        });
    }

    /// <summary>Beschriftung.</summary>
    public string Name => _name();

    /// <summary>Gewählt.</summary>
    public bool IsSelected => _isSelected();

    /// <summary>Wählt diese Möglichkeit.</summary>
    public IRelayCommand SelectCommand { get; }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Ein Schritt im Muster der mittleren Schicht.</summary>
public sealed class SwarmPatternStepViewModel : ObservableObject
{
    private readonly SwarmEditorViewModel _editor;

    internal SwarmPatternStepViewModel(SwarmEditorViewModel editor, int stepIndex)
    {
        _editor = editor;
        StepIndex = stepIndex;
    }

    /// <summary>Schritt 0 … 15.</summary>
    public int StepIndex { get; }

    /// <summary>Beschriftung der Schläge („1“ … „4“), sonst leer.</summary>
    public string Label => StepIndex % 4 == 0 ? ((StepIndex / 4) + 1).ToString(CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>Beginn eines Schlags (hebt die Taste ab).</summary>
    public bool IsBeat => StepIndex % 4 == 0;

    /// <summary>Die Schicht spielt in diesem Schritt.</summary>
    public bool IsOn
    {
        get => _editor.Sound.IsPatternStepOn(StepIndex);
        set
        {
            if (value != IsOn)
            {
                _editor.Change("pattern", sound => sound.Pattern ^= 1 << StepIndex);
            }
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine der drei Schichten: Klangquelle, Pegel und Oktave.</summary>
public sealed class SwarmLayerViewModel : ObservableObject
{
    private static readonly string[] s_names = ["Swarm_Low", "Swarm_Middle", "Swarm_High"];
    private static readonly string[] s_colors = ["#F0707E", "#F0A53A", "#5FD0E6"];

    private readonly SwarmEditorViewModel _editor;
    private readonly int _layerIndex;

    internal SwarmLayerViewModel(SwarmEditorViewModel editor, int layerIndex)
    {
        _editor = editor;
        _layerIndex = layerIndex;
        OctaveDownCommand = new RelayCommand(() => shiftOctave(-1), () => Settings.Octave > -1);
        OctaveUpCommand = new RelayCommand(() => shiftOctave(+1), () => Settings.Octave < 1);
    }

    /// <summary>Name der Schicht.</summary>
    public string Name => _editor.Text(s_names[_layerIndex]);

    /// <summary>Farbe der Schicht (wie auf der Bühne).</summary>
    public string Color => s_colors[_layerIndex];

    /// <summary>Pegel (Regler der Gerätekarte, automatisierbar).</summary>
    public InstrumentMacroViewModel? Level { get; internal set => SetProperty(ref field, value); }

    /// <summary>Name der Klangquelle.</summary>
    public string SourceName => SwarmSources.NameOf(Settings.Source).ForCulture(_editor.Culture);

    /// <summary>Auswahl der Klangquelle.</summary>
    public IReadOnlyList<MenuEntryViewModel> SourceMenu =>
        [.. Enum.GetValues<SwarmSource>().Select(source => MenuEntryViewModel.Item(
            SwarmSources.NameOf(source).ForCulture(_editor.Culture), new RelayCommand(() => SelectSource(source)), source == Settings.Source))];

    /// <summary>Oktave als Text („−1“, „0“, „+1“).</summary>
    public string OctaveText => Settings.Octave.ToString("+0;−0;0", CultureInfo.InvariantCulture);

    /// <summary>Eine Oktave tiefer.</summary>
    public IRelayCommand OctaveDownCommand { get; }

    /// <summary>Eine Oktave höher.</summary>
    public IRelayCommand OctaveUpCommand { get; }

    private SwarmLayerSettings Settings => _editor.Sound.Layers[_layerIndex];

    /// <summary>Wählt die Klangquelle.</summary>
    public void SelectSource(SwarmSource source) => _editor.Change("source" + _layerIndex.ToString(CultureInfo.InvariantCulture), sound => sound.Layers[_layerIndex].Source = source);

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        OctaveDownCommand.NotifyCanExecuteChanged();
        OctaveUpCommand.NotifyCanExecuteChanged();
    }

    private void shiftOctave(int octaves) => _editor.Change("octave" + _layerIndex.ToString(CultureInfo.InvariantCulture), sound => sound.Layers[_layerIndex].Octave += octaves);
}

/// <summary>Ein Akkord zum Ausprobieren: ein Klick lässt den Schwarm hinfliegen, noch ein Klick lässt ihn ausklingen.</summary>
public sealed class SwarmChordViewModel : ObservableObject
{
    private readonly SwarmEditorViewModel _editor;

    internal SwarmChordViewModel(SwarmEditorViewModel editor, string name, int[] notes)
    {
        _editor = editor;
        Name = name;
        Notes = notes;
        ToggleCommand = new RelayCommand(() => _editor.ToggleChord(this));
    }

    /// <summary>Name („Am“).</summary>
    public string Name { get; }

    /// <summary>Töne.</summary>
    public IReadOnlyList<int> Notes { get; }

    /// <summary>Klingt gerade.</summary>
    public bool IsPlaying { get; internal set => SetProperty(ref field, value); }

    /// <summary>Spielt den Akkord oder beendet ihn.</summary>
    public IRelayCommand ToggleCommand { get; }
}
