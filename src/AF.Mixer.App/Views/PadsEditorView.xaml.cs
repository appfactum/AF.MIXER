using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Views;

/// <summary>
/// Editor von AF Pads; die Logik liegt im ViewModel. Hier liegen nur Maus und Ziehen: Klickhöhe als Anschlag, Dateien
/// und Ordner auf Pads, Pads untereinander tauschen (mit Strg kopieren), Klänge aus der Klangkarte und Stücke aus dem
/// Slicer (Nummer oder Wellenform) auf ein Pad; das Pad unter dem Zeiger leuchtet beim Ziehen. Solange die Ansicht zu
/// sehen ist, leuchten angeschlagene Pads etwa 30-mal je Sekunde nach.
/// </summary>
public partial class PadsEditorView : UserControl
{
    private const double LiveIntervalSeconds = 1.0 / 30.0;
    private const string PadDragFormat = "AF.Mixer.PadIndex";
    private readonly global::AF.Mixer.ViewModels.Film.FilmStopwatch _clock = global::AF.Mixer.ViewModels.Film.FilmStopwatch.StartNew();
    private double _lastLiveRefresh;
    private bool _isRendering;
    private Point _padPressPoint;
    private PadCellViewModel? _pressedPad;
    private Point _slicePressPoint;
    private PadsSlicePieceViewModel? _pressedSlice;

    /// <summary>Erstellt die Ansicht.</summary>
    public PadsEditorView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => UpdateRendering();
        Loaded += (_, _) => UpdateRendering();
        Unloaded += (_, _) => StopRendering();
        SliceWaveform.Clicked = fraction => Editor?.ToggleManualMarker(fraction);
        SliceWaveform.MarkerMoved = (marker, fraction) => Editor?.MoveSliceMarker(marker, fraction);
    }

    private PadsEditorViewModel? Editor => DataContext as PadsEditorViewModel;

    private void OnMapZoomReset(object sender, RoutedEventArgs e) => SoundMap.Zoom = SoundMapView.MinimumZoom;

    private void OnPadMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PadCellViewModel pad } element)
        {
            _pressedPad = pad;
            _padPressPoint = e.GetPosition(element);
            pad.PlayCommand.Execute(Math.Clamp(_padPressPoint.Y / Math.Max(1.0, element.ActualHeight), 0.0, 1.0));
            element.CaptureMouse();
            e.Handled = true;
        }
    }

    private void OnPadMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PadCellViewModel pad } element)
        {
            element.ReleaseMouseCapture();
            pad.ReleaseCommand.Execute(null);
            _pressedPad = null;
            e.Handled = true;
        }
    }

    private void OnPadMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedPad is null || e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement element)
        {
            return;
        }

        if ((e.GetPosition(element) - _padPressPoint).Length > 8)
        {
            // Ein Pad auf ein anderes ziehen: tauschen (mit Strg: kopieren).
            PadCellViewModel dragged = _pressedPad;
            _pressedPad = null;
            element.ReleaseMouseCapture();
            dragged.ReleaseCommand.Execute(null);
            DragDrop.DoDragDrop(element, new DataObject(PadDragFormat, dragged.PadIndex), DragDropEffects.Move | DragDropEffects.Copy);
        }
    }

    private void OnPadDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(PadDragFormat)
            ? ((e.KeyStates & DragDropKeyStates.ControlKey) != 0 ? DragDropEffects.Copy : DragDropEffects.Move)
            : e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(typeof(PadsMapPointViewModel)) || e.Data.GetDataPresent(PadWaveformView.SliceDragFormat)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        if (sender is Border cell && e.Effects != DragDropEffects.None)
        {
            cell.BorderBrush = TryFindResource("Brush.Accent") as Brush;
            cell.BorderThickness = new Thickness(2);
        }

        e.Handled = true;
    }

    // Das Pad unter dem Zeiger leuchtet nur, solange etwas darüber gezogen wird.
    private void OnPadDragLeave(object sender, DragEventArgs e)
    {
        if (sender is Border cell)
        {
            cell.ClearValue(Border.BorderBrushProperty);
            cell.ClearValue(Border.BorderThicknessProperty);
        }
    }

    private void OnPadDrop(object sender, DragEventArgs e)
    {
        OnPadDragLeave(sender, e);
        if (Editor is not { } editor || sender is not FrameworkElement { Tag: PadCellViewModel target })
        {
            return;
        }

        if (e.Data.GetData(PadWaveformView.SliceDragFormat) is int slice)
        {
            editor.DropSlice(slice, target.PadIndex);
        }
        else if (e.Data.GetData(PadDragFormat) is int source)
        {
            if ((e.KeyStates & DragDropKeyStates.ControlKey) != 0)
            {
                editor.CopyPad(source, target.PadIndex);
            }
            else
            {
                editor.SwapPads(source, target.PadIndex);
            }
        }
        else if (e.Data.GetData(typeof(PadsMapPointViewModel)) is PadsMapPointViewModel point)
        {
            editor.DropMapPoint(point, target.PadIndex);
        }
        else if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            editor.DropFiles(paths, target.PadIndex);
        }

        e.Handled = true;
    }

    private void OnWaveformDrop(object sender, DragEventArgs e)
    {
        if (Editor is { } editor && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            editor.DropFiles(paths, editor.SelectedPadIndex);
            e.Handled = true;
        }
    }

    // Nummer eines Stücks: Klick hört vor (über den Knopf), Ziehen legt es auf ein Pad.
    private void OnSliceChipMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PadsSlicePieceViewModel piece } element)
        {
            _pressedSlice = piece;
            _slicePressPoint = e.GetPosition(element);
        }
    }

    private void OnSliceChipMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedSlice is null || e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement element)
        {
            _pressedSlice = null;
            return;
        }

        if ((e.GetPosition(element) - _slicePressPoint).Length > 8)
        {
            PadsSlicePieceViewModel piece = _pressedSlice;
            _pressedSlice = null;
            element.ReleaseMouseCapture();
            DragDrop.DoDragDrop(element, new DataObject(PadWaveformView.SliceDragFormat, piece.Index), DragDropEffects.Copy);
            e.Handled = true;
        }
    }

    private void OnSliceDrop(object sender, DragEventArgs e)
    {
        if (Editor is { } editor && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
        {
            editor.LoadSliceSource(paths[0]);
            e.Handled = true;
        }
    }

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
