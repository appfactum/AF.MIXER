using AF.Mixer.Model;
using AF.Mixer.Visuals;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Visualizer;

/// <summary>Eine Auswahl der Texteinblendung.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="Name">Angezeigter Text.</param>
public sealed record VisualizerTextChoice(string Identifier, string Name)
{
    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>Eine wählbare Farbe des Titels.</summary>
public sealed class VisualizerTextColorItem : ObservableObject
{
    private readonly VisualizerTextViewModel _owner;
    private readonly int _colorIndex;

    internal VisualizerTextColorItem(VisualizerTextViewModel owner, int colorIndex)
    {
        _owner = owner;
        _colorIndex = colorIndex;
    }

    /// <summary>Farbe als Text („#ff3d9a“).</summary>
    public string Color => _colorIndex < 0 ? "#ffffff" : _owner.AccentOf(_colorIndex);

    /// <summary>True, wenn die Farbe gewählt ist; Setzen wählt sie.</summary>
    public bool IsSelected
    {
        get => _owner.ColorIndex == _colorIndex;
        set
        {
            if (value)
            {
                _owner.ColorIndex = _colorIndex;
            }
        }
    }

    internal void RaiseChanged() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Texteinblendung des Visualizers. Jede Änderung führt den Text auf der Bühne einmal vor, auch wenn der Song steht oder
/// gerade an einer anderen Stelle ist. Die Einstellungen gehören zum Song.
/// </summary>
public sealed class VisualizerTextViewModel : ObservableObject
{
    // Ab hier steht der Text: Kleine Änderungen (Farbe, Buchstaben) sollen ihn nicht jedes Mal neu hereinfahren.
    private const double SettledSeconds = 2.5;

    private readonly VisualizerViewModel _owner;
    private long _previewStart;

    internal VisualizerTextViewModel(VisualizerViewModel owner)
    {
        _owner = owner;
        Colors = [.. Enumerable.Range(-1, 6).Select(index => new VisualizerTextColorItem(this, index))];
        PreviewCommand = new RelayCommand(() => preview(isFromStart: true));
        RefreshLocalization();
    }

    /// <summary>Farben: Weiß und die der Farbwelt.</summary>
    public IReadOnlyList<VisualizerTextColorItem> Colors { get; }

    /// <summary>Führt die Einblendung auf der Bühne vor.</summary>
    public IRelayCommand PreviewCommand { get; }

    /// <summary>True: Text einblenden.</summary>
    public bool IsEnabled
    {
        get => definition.IsEnabled;
        set => change(definition.IsEnabled != value, () => definition.IsEnabled = value, isFromStart: true);
    }

    /// <summary>Titel; steht hier nichts anderes, ist es der Name des Songs.</summary>
    public string Title
    {
        get => definition.Title ?? _owner.ProjectName;
        set => change(Title != value, () => definition.Title = value == _owner.ProjectName ? null : value ?? string.Empty, isFromStart: false);
    }

    /// <summary>Interpret.</summary>
    public string Artist
    {
        get => definition.Artist;
        set => change(definition.Artist != value, () => definition.Artist = value ?? string.Empty, isFromStart: false);
    }

    /// <summary>Album.</summary>
    public string Album
    {
        get => definition.Album;
        set => change(definition.Album != value, () => definition.Album = value ?? string.Empty, isFromStart: false);
    }

    /// <summary>Freie Zeile.</summary>
    public string Extra
    {
        get => definition.Extra;
        set => change(definition.Extra != value, () => definition.Extra = value ?? string.Empty, isFromStart: false);
    }

    /// <summary>Alle Animationen.</summary>
    public IReadOnlyList<VisualizerTextChoice> Animations { get; private set; } = [];

    /// <summary>Alle Schriften.</summary>
    public IReadOnlyList<VisualizerTextChoice> Fonts { get; private set; } = [];

    /// <summary>Alle Lagen.</summary>
    public IReadOnlyList<VisualizerTextChoice> Places { get; private set; } = [];

    /// <summary>Alle Zeitpunkte.</summary>
    public IReadOnlyList<VisualizerTextChoice> Moments { get; private set; } = [];

    /// <summary>Animation.</summary>
    public VisualizerTextChoice? Animation
    {
        get => find(Animations, definition.Animation);
        set => change(value is not null && value.Identifier != definition.Animation, () => definition.Animation = value!.Identifier, isFromStart: true);
    }

    /// <summary>Schrift.</summary>
    public VisualizerTextChoice? Font
    {
        get => find(Fonts, definition.Font);
        set => change(value is not null && value.Identifier != definition.Font, () => definition.Font = value!.Identifier, isFromStart: false);
    }

    /// <summary>Lage.</summary>
    public VisualizerTextChoice? Place
    {
        get => find(Places, definition.Place);
        set => change(value is not null && value.Identifier != definition.Place, () => definition.Place = value!.Identifier, isFromStart: false);
    }

    /// <summary>Wann der Text zu sehen ist.</summary>
    public VisualizerTextChoice? Moment
    {
        get => find(Moments, definition.Moment);
        set => change(value is not null && value.Identifier != definition.Moment, () => definition.Moment = value!.Identifier, isFromStart: false);
    }

    /// <summary>True: dunkle Fläche hinter dem Text.</summary>
    public bool HasPanel
    {
        get => definition.HasPanel;
        set => change(definition.HasPanel != value, () => definition.HasPanel = value, isFromStart: false);
    }

    /// <summary>Die Einblendung für das nächste Bild; null = keine.</summary>
    internal TextOverlay? Overlay => TextOverlay.From(definition, _owner.ProjectName);

    /// <summary>Uhr der Vorführung in Sekunden; null = keine Vorführung, es gilt die Songzeit.</summary>
    internal double? PreviewTime
    {
        get
        {
            if (_previewStart == 0)
            {
                return null;
            }

            double time = Stopwatch.GetElapsedTime(_previewStart).TotalSeconds;
            if (time <= TextOverlay.ShownSeconds)
            {
                return time;
            }

            _previewStart = 0;
            return null;
        }
    }

    internal int ColorIndex
    {
        get => definition.ColorIndex is >= 0 and < 5 ? definition.ColorIndex : -1;
        set => change(ColorIndex != value, () => definition.ColorIndex = value, isFromStart: false);
    }

    private VisualizerTextDefinition definition => _owner.Definition.Text ??= new VisualizerTextDefinition();

    internal string AccentOf(int colorIndex) => _owner.Palette.AccentText(_owner.Style, colorIndex);

    /// <summary>Liest die Namen der Auswahlen in der Sprache der Oberfläche.</summary>
    internal void RefreshLocalization()
    {
        Animations = choices("Visualizer_TextAnimation_", TextOverlay.Animations);
        Fonts = choices("Visualizer_TextFont_", TextOverlay.Fonts);
        Places = choices("Visualizer_TextPlace_", TextOverlay.Places);
        Moments = choices("Visualizer_TextMoment_", TextOverlay.Moments);
    }

    /// <summary>Ein anderer Song, eine andere Sprache oder Farbwelt: alles neu lesen.</summary>
    internal void RaiseChanged()
    {
        OnPropertyChanged(string.Empty);
        foreach (VisualizerTextColorItem color in Colors)
        {
            color.RaiseChanged();
        }
    }

    private static VisualizerTextChoice find(IReadOnlyList<VisualizerTextChoice> choices, string identifier) => choices.FirstOrDefault(choice => choice.Identifier == identifier) ?? choices[0];

    private VisualizerTextChoice[] choices(string keyPrefix, IReadOnlyList<string> identifiers) => [.. identifiers.Select(identifier => new VisualizerTextChoice(identifier, _owner.Text(keyPrefix + identifier)))];

    private void change(bool isDifferent, Action apply, bool isFromStart)
    {
        if (!isDifferent)
        {
            return;
        }

        apply();
        _owner.MarkProjectChanged();
        preview(isFromStart);
        RaiseChanged();
    }

    private void preview(bool isFromStart)
    {
        if (isFromStart || PreviewTime is null)
        {
            _previewStart = Stopwatch.GetTimestamp();
        }
        else if (PreviewTime > SettledSeconds)
        {
            // Steht der Text schon, bleibt er noch einmal so lange stehen.
            _previewStart = Stopwatch.GetTimestamp() - (long)(SettledSeconds * Stopwatch.Frequency);
        }
    }
}
