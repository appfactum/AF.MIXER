using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Views;

/// <summary>
/// Editor des AF Sampler; die Logik liegt im ViewModel. Hier liegen nur Ziehen und Ablegen (Ablageflächen erscheinen,
/// sobald Dateien über das Fenster gezogen werden; die Taste unter der Maus im Raster wird zur Zieltaste), Umschalt+Klick
/// auf einen Stem und die laufende Anzeige der Stimmen (etwa 30-mal je Sekunde, solange die Ansicht zu sehen ist).
/// </summary>
public partial class SamplerEditorView : UserControl
{
    private const double LiveIntervalSeconds = 1.0 / 30.0;
    private const string ChopDragFormat = "AF.Mixer.SamplerChop";
    private readonly global::AF.Mixer.ViewModels.Film.FilmStopwatch _clock = global::AF.Mixer.ViewModels.Film.FilmStopwatch.StartNew();
    private double _lastLiveRefresh;
    private bool _isRendering;
    private Point _padPressPoint;
    private SamplerChopPadViewModel? _pressedPad;

    /// <summary>Erstellt die Ansicht.</summary>
    public SamplerEditorView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => UpdateRendering();
        Loaded += (_, _) => UpdateRendering();
        Unloaded += (_, _) => StopRendering();
    }

    private SamplerEditorViewModel? Editor => DataContext as SamplerEditorViewModel;

    private static string[]? DraggedFiles(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) as string[];

    // ---- Hereinziehen: Ablageflächen zeigen ----

    private void OnPreviewDragEnter(object sender, DragEventArgs e)
    {
        if (Editor is { IsZonesMode: true } editor && DraggedFiles(e) is { Length: > 0 } files && !editor.IsDragActive)
        {
            editor.BeginDrag(files);
        }
    }

    private void OnPreviewDragLeave(object sender, DragEventArgs e)
    {
        // DragLeave kommt auch beim Wechsel zwischen inneren Elementen: nur beim echten Verlassen ausblenden.
        Point point = e.GetPosition(this);
        if (point.X < 0 || point.Y < 0 || point.X >= ActualWidth || point.Y >= ActualHeight)
        {
            Editor?.EndDrag();
            ZoneMap.HighlightedKey = -1;
        }
    }

    private void OnFallbackDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DraggedFiles(e) is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    // Abgelegt außerhalb der Flächen: Art Zonen verteilt über die Tasten, Art Chops lädt den Song.
    private void OnFallbackDrop(object sender, DragEventArgs e)
    {
        if (Editor is { } editor && DraggedFiles(e) is { Length: > 0 } files)
        {
            _ = editor.DropFilesAsync(files, files.Length == 1 ? SamplerDropKind.OnKey : SamplerDropKind.Spread);
            e.Handled = true;
        }

        ZoneMap.HighlightedKey = -1;
    }

    // ---- Ablageflächen ----

    private void OnDropAreaDragEnter(object sender, DragEventArgs e) => SetAreaHighlight(sender, isHighlighted: true);

    private void OnDropAreaDragLeave(object sender, DragEventArgs e) => SetAreaHighlight(sender, isHighlighted: false);

    private void OnDropAreaDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DraggedFiles(e) is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDropAreaDrop(object sender, DragEventArgs e)
    {
        SetAreaHighlight(sender, isHighlighted: false);
        if (sender is FrameworkElement { DataContext: SamplerDropAreaViewModel area } && DraggedFiles(e) is { Length: > 0 } files)
        {
            _ = area.DropAsync(files);
            e.Handled = true;
        }

        ZoneMap.HighlightedKey = -1;
    }

    private void SetAreaHighlight(object sender, bool isHighlighted)
    {
        if (sender is Panel panel && panel.Children.OfType<Rectangle>().FirstOrDefault() is { } fill)
        {
            fill.Fill = isHighlighted ? (TryFindResource("Brush.Accent.Soft") as Brush ?? Brushes.Transparent) : Brushes.Transparent;
        }
    }

    // ---- Raster: die Taste unter der Maus wird zur Zieltaste ----

    private void OnMapDragOver(object sender, DragEventArgs e)
    {
        if (Editor is { } editor && DraggedFiles(e) is { Length: > 0 })
        {
            int key = ZoneMap.KeyAt(e.GetPosition(ZoneMap));
            editor.DropKey = key;
            ZoneMap.HighlightedKey = key;
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    // Abgelegt im Raster: eine Datei auf die Taste unter der Maus, mehrere über die Tasten verteilt.
    private void OnMapDrop(object sender, DragEventArgs e)
    {
        if (Editor is { } editor && DraggedFiles(e) is { Length: > 0 } files)
        {
            editor.DropKey = ZoneMap.KeyAt(e.GetPosition(ZoneMap));
            _ = editor.DropFilesAsync(files, files.Length == 1 ? SamplerDropKind.OnKey : SamplerDropKind.Spread);
            e.Handled = true;
        }

        ZoneMap.HighlightedKey = -1;
    }

    // ---- Pads der Art Chops: Klickhöhe als Anschlag, Ziehen tauscht (mit Strg: kopiert) ----

    private void OnChopPadMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SamplerChopPadViewModel pad } element)
        {
            _pressedPad = pad;
            _padPressPoint = e.GetPosition(element);
            double velocity = Math.Clamp(1.0 - (0.85 * _padPressPoint.Y / Math.Max(1.0, element.ActualHeight)), 0.15, 1.0);
            pad.PlayCommand.Execute(velocity);
            element.CaptureMouse();
            e.Handled = true;
        }
    }

    private void OnChopPadMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SamplerChopPadViewModel pad } element)
        {
            element.ReleaseMouseCapture();
            pad.ReleaseCommand.Execute(null);
            _pressedPad = null;
            e.Handled = true;
        }
    }

    private void OnChopPadMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedPad is not { HasChop: true } dragged || e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement element)
        {
            return;
        }

        if ((e.GetPosition(element) - _padPressPoint).Length > 8)
        {
            _pressedPad = null;
            element.ReleaseMouseCapture();
            dragged.ReleaseCommand.Execute(null);
            DragDrop.DoDragDrop(element, new DataObject(ChopDragFormat, dragged.Index), DragDropEffects.Move | DragDropEffects.Copy);
        }
    }

    private void OnChopPadDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(ChopDragFormat)
            ? ((e.KeyStates & DragDropKeyStates.ControlKey) != 0 ? DragDropEffects.Copy : DragDropEffects.Move)
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnChopPadDrop(object sender, DragEventArgs e)
    {
        if (Editor is { } editor && sender is FrameworkElement { Tag: SamplerChopPadViewModel target } && e.Data.GetData(ChopDragFormat) is int source)
        {
            if ((e.KeyStates & DragDropKeyStates.ControlKey) != 0)
            {
                editor.CopyChop(source, target.Index);
            }
            else
            {
                editor.SwapChops(source, target.Index);
            }

            e.Handled = true;
        }
    }

    // ---- Stems: Umschalt+Klick hört einen Stem allein ----

    private void OnStemToggleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 && sender is FrameworkElement { Tag: SamplerStemToggleViewModel stem })
        {
            stem.SoloCommand.Execute(null);
            e.Handled = true;
        }
    }

    // ---- Laufende Anzeige ----

    private void UpdateRendering()
    {
        if (IsVisible && IsLoaded)
        {
            if (!_isRendering)
            {
                _isRendering = true;
                CompositionTarget.Rendering += OnRendering;
            }
        }
        else
        {
            StopRendering();
        }
    }

    private void StopRendering()
    {
        if (_isRendering)
        {
            _isRendering = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        if (now - _lastLiveRefresh < LiveIntervalSeconds)
        {
            return;
        }

        _lastLiveRefresh = now;
        Editor?.RefreshLive();
    }
}
