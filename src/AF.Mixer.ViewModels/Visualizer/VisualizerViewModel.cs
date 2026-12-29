using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Visuals;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Visualizer;

/// <summary>Ein wählbarer Stil.</summary>
public sealed class VisualizerStyleItem : ObservableObject
{
    private readonly VisualizerViewModel _owner;

    internal VisualizerStyleItem(VisualizerViewModel owner, VisualStyle style)
    {
        _owner = owner;
        Style = style;
    }

    /// <summary>Der Stil.</summary>
    public VisualStyle Style { get; }

    /// <summary>Name.</summary>
    public string Name => _owner.Text("Visualizer_Style_" + Style.Identifier);

    /// <summary>Was der Stil zeigt.</summary>
    public string Description => _owner.Text("Visualizer_StyleInfo_" + Style.Identifier);

    /// <summary>Farbwelt des Vorschaubilds (die gerade gewählte).</summary>
    public VisualPalette Palette => _owner.Palette;

    /// <summary>True, wenn der Stil gewählt ist; Setzen wählt ihn.</summary>
    public bool IsSelected
    {
        get => ReferenceEquals(_owner.Style, Style);
        set
        {
            if (value)
            {
                _owner.Style = Style;
            }
        }
    }

    internal void RaiseChanged() => OnPropertyChanged(string.Empty);
}

/// <summary>Eine wählbare Farbwelt.</summary>
public sealed class VisualizerPaletteItem : ObservableObject
{
    private readonly VisualizerViewModel _owner;

    internal VisualizerPaletteItem(VisualizerViewModel owner, VisualPalette palette)
    {
        _owner = owner;
        Palette = palette;
    }

    /// <summary>Die Farbwelt.</summary>
    public VisualPalette Palette { get; }

    /// <summary>Name.</summary>
    public string Name => _owner.Text("Visualizer_Palette_" + (Palette.Identifier.Length == 0 ? "own" : Palette.Identifier));

    /// <summary>Farben als Texte („#ff3d9a“) für die Farbfelder.</summary>
    public IReadOnlyList<string> Colors => Palette.Colors;

    /// <summary>True, wenn die Farbwelt gewählt ist; Setzen wählt sie.</summary>
    public bool IsSelected
    {
        get => ReferenceEquals(_owner.Palette, Palette);
        set
        {
            if (value)
            {
                _owner.Palette = Palette;
            }
        }
    }

    internal void RaiseChanged() => OnPropertyChanged(string.Empty);
}

/// <summary>Reiter des Einstellbereichs.</summary>
public enum VisualizerPanelTab
{
    /// <summary>Stil: Beschreibung, Farbwelt, Stärke.</summary>
    Style,

    /// <summary>Texteinblendung.</summary>
    Text,

    /// <summary>Song als Video.</summary>
    Video,
}

/// <summary>
/// Visualizer: zeigt die gerade gespielte Musik als Bild. Hier stehen Auswahl und Daten; gezeichnet wird im
/// <see cref="VisualRenderWorker"/> der Bühne. Stil, Farben und Stärke gehören zum Song.
/// </summary>
public sealed class VisualizerViewModel : ObservableObject
{
    /// <summary>Schwächste Reaktion.</summary>
    public const double MinimumStrength = 0.4;

    /// <summary>Stärkste Reaktion.</summary>
    public const double MaximumStrength = 1.6;

    /// <summary>Kleinste Breite des Einstellbereichs.</summary>
    public const double MinimumPanelWidth = 240.0;

    /// <summary>Übliche Breite des Einstellbereichs.</summary>
    public const double DefaultPanelWidth = 300.0;

    /// <summary>Größte Breite des Einstellbereichs.</summary>
    public const double MaximumPanelWidth = 640.0;

    private readonly MainViewModel _main;
    private readonly Services.ILocalizationService _localizationService;
    private ProjectDocument? _shownProject;
    private ProjectDocument? _songProject;
    private (long Edits, int Audible) _songVersion = (-1, 0);
    private VisualSong _song = VisualSong.Empty;
    private readonly VisualizerDefinition _noProject = new();

    internal VisualizerViewModel(MainViewModel main, Services.ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        Styles = [.. VisualStyle.All.Select(style => new VisualizerStyleItem(this, style))];
        Palettes = [.. VisualPalette.All.Select(palette => new VisualizerPaletteItem(this, palette))];
        TextOptions = new VisualizerTextViewModel(this);
        ShowFullScreenCommand = new RelayCommand(() => FullScreenRequested?.Invoke(this, EventArgs.Empty));
        localizationService.CultureChanged += (_, _) =>
        {
            TextOptions.RefreshLocalization();
            RefreshVideoRanges();
            raiseAll();
        };
    }

    /// <summary>Die Bühne soll den ganzen Bildschirm füllen.</summary>
    public event EventHandler? FullScreenRequested;

    /// <summary>Alle Stile.</summary>
    public IReadOnlyList<VisualizerStyleItem> Styles { get; }

    /// <summary>Texteinblendung.</summary>
    public VisualizerTextViewModel TextOptions { get; }

    /// <summary>Speichert den Song als Video mit dem gewählten Stil.</summary>
    public IAsyncRelayCommand ExportVideoCommand => _main.ExportVideoCommand;

    /// <summary>Offener Reiter des Einstellbereichs.</summary>
    public VisualizerPanelTab PanelTab
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                // Schleife und Abschnitte können sich geändert haben, seit der Reiter zuletzt zu sehen war.
                RefreshVideoRanges();
                OnPropertyChanged(nameof(IsStyleTabOpen));
                OnPropertyChanged(nameof(IsTextTabOpen));
                OnPropertyChanged(nameof(IsVideoTabOpen));
            }
        }
    }

    /// <summary>True: Der Reiter „Stil“ ist offen.</summary>
    public bool IsStyleTabOpen => PanelTab == VisualizerPanelTab.Style;

    /// <summary>True: Der Reiter „Texte“ ist offen.</summary>
    public bool IsTextTabOpen => PanelTab == VisualizerPanelTab.Text;

    /// <summary>True: Der Reiter „Video“ ist offen.</summary>
    public bool IsVideoTabOpen => PanelTab == VisualizerPanelTab.Video;

    /// <summary>Breite des Einstellbereichs (wird gemerkt, gilt auch im eigenen Fenster).</summary>
    public double PanelWidth
    {
        get => limitedPanelWidth(_main.VisualizerPanelWidth);
        set
        {
            double limited = limitedPanelWidth(value);
            if (Math.Abs(limited - PanelWidth) > 0.5)
            {
                _main.VisualizerPanelWidth = limited;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Bereiche für das Video: Song, Schleife, Abschnitte.</summary>
    public IReadOnlyList<Export.ExportRangeChoice> VideoRanges { get; private set; } = [];

    /// <summary>Gewählter Bereich des Videos.</summary>
    public Export.ExportRangeChoice? VideoRange
    {
        get;
        set
        {
            // Eine Liste, die gerade neu entsteht, meldet null.
            if (value is not null)
            {
                SetProperty(ref field, value);
            }
        }
    }

    /// <summary>True: Das Video blendet am Ende nach Schwarz.</summary>
    public bool FadesOutVideo
    {
        get => _main.FadesOutVideo;
        set
        {
            _main.FadesOutVideo = value;
            OnPropertyChanged();
        }
    }

    /// <summary>True: Das Video bekommt 60 statt 30 Bilder je Sekunde.</summary>
    public bool IsSmoothVideo
    {
        get => _main.VideoFramesPerSecond > 30;
        set
        {
            _main.VideoFramesPerSecond = value ? 60 : 30;
            OnPropertyChanged();
        }
    }

    /// <summary>Alle Farbwelten.</summary>
    public IReadOnlyList<VisualizerPaletteItem> Palettes { get; }

    /// <summary>Zeigt die Bühne im Vollbild.</summary>
    public IRelayCommand ShowFullScreenCommand { get; }

    /// <summary>Gewählter Stil.</summary>
    public VisualStyle Style
    {
        get => VisualStyle.Find(definition.StyleIdentifier);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!ReferenceEquals(Style, value))
            {
                definition.StyleIdentifier = value.Identifier;
                markChanged();
            }
        }
    }

    /// <summary>Gewählte Farbwelt.</summary>
    public VisualPalette Palette
    {
        get => VisualPalette.Find(definition.PaletteIdentifier);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!ReferenceEquals(Palette, value))
            {
                definition.PaletteIdentifier = value.Identifier;
                markChanged();
            }
        }
    }

    /// <summary>Stärke der Ausschläge.</summary>
    public double Strength
    {
        get => LimitedStrength(definition.Strength);
        set
        {
            double limited = LimitedStrength(value);
            if (Math.Abs(limited - Strength) > 1e-6)
            {
                definition.Strength = limited;
                _main.MarkProjectChanged();
                OnPropertyChanged();
                OnPropertyChanged(nameof(StrengthText));
            }
        }
    }

    /// <summary>Stärke in Prozent.</summary>
    public string StrengthText => (Strength * 100.0).ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Name des gewählten Stils.</summary>
    public string StyleName => Text("Visualizer_Style_" + Style.Identifier);

    /// <summary>Was der gewählte Stil zeigt.</summary>
    public string StyleDescription => Text("Visualizer_StyleInfo_" + Style.Identifier);

    /// <summary>True, solange die Bühne im Vollbild steht: Die kleine Bühne zeichnet dann nicht mit.</summary>
    public bool IsFullScreen
    {
        get;
        set => SetProperty(ref field, value);
    }

    // Beim Programmstart fragt die Oberfläche schon, bevor das erste Projekt geladen ist.
    /// <summary>Einstellungen des offenen Songs.</summary>
    internal VisualizerDefinition Definition => definition;

    /// <summary>Name des offenen Songs.</summary>
    internal string ProjectName => _main.ProjectName;

    private VisualizerDefinition definition => _main.Project is { } project ? project.Visualizer : _noProject;

    /// <summary>
    /// Füllt den Auftrag für das nächste Bild: hörbare Songzeit, Klang des Ausgangs, Noten. Im Oberflächen-Thread, je Bild
    /// einmal. Die Noten werden nur nach einer Änderung am Projekt neu gelesen.
    /// </summary>
    public void Fill(VisualFrameRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        refreshSong();
        request.Song = _song;
        request.Style = Style;
        request.Palette = Palette;
        request.Strength = (float)Strength;
        request.Title = _main.ProjectName;
        request.Overlay = TextOptions.Overlay;
        request.OverlayPreviewTime = TextOptions.PreviewTime;
        if (_main.PlaybackEngineForPreview is not PlaybackEngine engine)
        {
            Array.Clear(request.Samples);
            request.Time = 0.0;
            return;
        }

        request.Time = _song.TimeAt(engine.EstimateAudiblePositionBeats());
        request.SampleRate = engine.SampleRate;
        request.InaudibleSampleCount = (int)Math.Max(0.0, engine.OutputLatencySeconds * engine.SampleRate);
        engine.Master.OutputTap.CopyLatest(request.Samples);
    }

    /// <summary>Ein anderes Projekt ist offen: seine Einstellungen zeigen.</summary>
    internal void RefreshFromEngine()
    {
        if (!ReferenceEquals(_shownProject, _main.Project))
        {
            _shownProject = _main.Project;
            RefreshVideoRanges(keepsSelection: false);
            raiseAll();
        }
    }

    /// <summary>Liest Schleife und Abschnitte neu; die Auswahl bleibt, solange es ihren Bereich noch gibt.</summary>
    /// <param name="keepsSelection">False: wieder der ganze Song (anderes Projekt).</param>
    internal void RefreshVideoRanges(bool keepsSelection = true)
    {
        string? key = keepsSelection ? VideoRange?.Key : null;
        VideoRanges = _main.VideoRanges();
        OnPropertyChanged(nameof(VideoRanges));
        VideoRange = VideoRanges.FirstOrDefault(range => range.Key == key) ?? VideoRanges.FirstOrDefault();
        OnPropertyChanged(nameof(VideoRange));
    }

    internal string Text(string key) => _localizationService[key];

    /// <summary>Die Einstellungen haben sich geändert: Das Projekt ist nicht mehr gespeichert.</summary>
    internal void MarkProjectChanged() => _main.MarkProjectChanged();

    /// <summary>Stärke im erlaubten Bereich, auch bei kaputten Werten aus einer Datei.</summary>
    internal static double LimitedStrength(double strength) => double.IsFinite(strength) ? Math.Clamp(strength, MinimumStrength, MaximumStrength) : 1.0;

    private static double limitedPanelWidth(double width) => double.IsFinite(width) ? Math.Clamp(width, MinimumPanelWidth, MaximumPanelWidth) : DefaultPanelWidth;

    private void refreshSong()
    {
        // Stumm und Solo ändern, welche Noten zu hören sind, zählen aber nicht überall als Bearbeitung.
        HashCode audible = default;
        foreach (TrackDefinition track in _main.Project.Tracks)
        {
            audible.Add(track.IsMuted);
            audible.Add(track.IsSoloed);
        }

        (long Edits, int Audible) version = (_main.EditVersion, audible.ToHashCode());
        if (ReferenceEquals(_songProject, _main.Project) && _songVersion == version)
        {
            return;
        }

        _songProject = _main.Project;
        _songVersion = version;
        _song = VisualSong.FromProject(_main.Project);
    }

    private void markChanged()
    {
        _main.MarkProjectChanged();
        raiseAll();
    }

    private void raiseAll()
    {
        OnPropertyChanged(string.Empty);
        TextOptions.RaiseChanged();
        foreach (VisualizerStyleItem style in Styles)
        {
            style.RaiseChanged();
        }

        foreach (VisualizerPaletteItem palette in Palettes)
        {
            palette.RaiseChanged();
        }
    }
}
