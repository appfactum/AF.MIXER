using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Views;

/// <summary>
/// Editor des FM-Synth; die Logik liegt im <see cref="FmEditorViewModel"/>. Solange die Ansicht zu sehen ist, zeigen die
/// Regler etwa 30-mal je Sekunde, was gerade klingt (Pad, Morph und Automation als wandernder Punkt).
/// </summary>
public partial class FmEditorView : UserControl
{
    private const double LiveIntervalSeconds = 1.0 / 30.0;
    private readonly global::AF.Mixer.ViewModels.Film.FilmStopwatch _clock = global::AF.Mixer.ViewModels.Film.FilmStopwatch.StartNew();
    private double _lastLiveRefresh;
    private bool _isRendering;

    /// <summary>Erstellt die Ansicht.</summary>
    public FmEditorView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => UpdateRendering();
        Loaded += (_, _) => UpdateRendering();
        Unloaded += (_, _) => StopRendering();
    }

    // Mausrad auf einer Zelle der Verschaltung ändert die Tiefe in Schritten von 0,05 (Umschalttaste = 0,2).
    private void MatrixCell_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FmMatrixCellViewModel cell } && !cell.IsDiagonal)
        {
            int steps = e.Delta > 0 ? 1 : -1;
            cell.Nudge((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? steps * 4 : steps);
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
        (DataContext as FmEditorViewModel)?.RefreshLive();
    }
}
