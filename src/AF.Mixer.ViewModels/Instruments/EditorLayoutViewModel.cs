using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Speicher für frei angeordnete Reiter (gilt für alle Fenster desselben Instruments, dauerhaft).</summary>
public interface IEditorLayoutStore
{
    /// <summary>Gespeicherte Anordnung eines Bereichs; null, wenn keine.</summary>
    IReadOnlyList<EditorLayoutItem>? Load(string scope);

    /// <summary>Speichert die Anordnung eines Bereichs.</summary>
    void Save(string scope, IReadOnlyList<EditorLayoutItem> items);

    /// <summary>Löscht die Anordnung eines Bereichs (zurück zur Standardanordnung).</summary>
    void Clear(string scope);
}

/// <summary>
/// Layout-Modus eines Instrument-Fensters: Das Symbol in der Titelleiste schaltet ihn ein; die Kästen des Reiters
/// lassen sich dann verschieben und in der Größe ändern (Raster 10 px). Erneutes Drücken speichert die Anordnung,
/// sie wird künftig genau so wiederhergestellt. Die Oberfläche (FreeLayoutHost) erledigt das Anordnen.
/// </summary>
public sealed class EditorLayoutViewModel : ObservableObject
{
    /// <summary>Rastermaß in Pixeln; zugleich der Abstand zwischen den Kästen der Standardanordnungen.</summary>
    public const double GridSize = 10.0;

    // Rundungsreste der Anzeige (gebrochene Skalierung) zählen nicht als eigener Schritt.
    private const double RoundingTolerance = 0.5;

    private readonly IEditorLayoutStore _store;
    private readonly Func<string, IReadOnlyList<EditorLayoutItem>?> _defaults = DefaultEditorLayouts.For;
    private bool _isLayoutMode;

    /// <summary>Erzeugt den Layout-Modus über einem Speicher.</summary>
    public EditorLayoutViewModel(IEditorLayoutStore store)
    {
        _store = store;
        ToggleCommand = new RelayCommand(() => IsLayoutMode = !IsLayoutMode);
        ResetCommand = new RelayCommand(() => ResetRequested?.Invoke(this, EventArgs.Empty));
    }

    /// <summary>Der Layout-Modus wird verlassen: jetzt speichern (die Oberfläche antwortet mit <see cref="Save"/>).</summary>
    public event EventHandler? LayoutModeEnding;

    /// <summary>„Standard-Anordnung“ gewählt: den aktuellen Reiter zurücksetzen.</summary>
    public event EventHandler? ResetRequested;

    /// <summary>Layout-Modus aktiv.</summary>
    public bool IsLayoutMode
    {
        get => _isLayoutMode;
        set
        {
            if (value == _isLayoutMode)
            {
                return;
            }

            if (!value)
            {
                LayoutModeEnding?.Invoke(this, EventArgs.Empty);
            }

            SetProperty(ref _isLayoutMode, value);
        }
    }

    /// <summary>Layout-Modus ein/aus (Symbol in der Titelleiste).</summary>
    public IRelayCommand ToggleCommand { get; }

    /// <summary>Anordnung des aktuellen Reiters auf die Standardanordnung zurücksetzen.</summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>Gespeicherte Anordnung eines Bereichs.</summary>
    public IReadOnlyList<EditorLayoutItem>? Load(string scope) => _store.Load(scope);

    /// <summary>Anordnung eines Bereichs speichern (auf das Raster gerundet).</summary>
    public void Save(string scope, IReadOnlyList<EditorLayoutItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _store.Save(scope, [.. items.Select(item => new EditorLayoutItem
        {
            Id = item.Id,
            X = Snap(item.X),
            Y = Snap(item.Y),
            Width = Math.Max(GridSize, Snap(item.Width)),
            Height = Math.Max(GridSize, Snap(item.Height)),
        })]);
    }

    /// <summary>Eingebaute Standardanordnung eines Bereichs (null = automatische Anordnung).</summary>
    public IReadOnlyList<EditorLayoutItem>? DefaultFor(string scope) => _defaults(scope);

    /// <summary>Anordnung eines Bereichs löschen.</summary>
    public void Clear(string scope) => _store.Clear(scope);

    /// <summary>Auf das Raster runden.</summary>
    public static double Snap(double value) => Math.Round(value / GridSize) * GridSize;

    /// <summary>Auf die nächste Rasterlinie aufrunden.</summary>
    public static double SnapUp(double value) => Math.Ceiling((value - RoundingTolerance) / GridSize) * GridSize;

    /// <summary>Auf die vorige Rasterlinie abrunden.</summary>
    public static double SnapDown(double value) => Math.Floor((value + RoundingTolerance) / GridSize) * GridSize;
}
