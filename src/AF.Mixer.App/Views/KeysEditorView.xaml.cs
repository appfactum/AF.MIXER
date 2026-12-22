using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Views;

/// <summary>
/// Editor der AF Keys; die Logik liegt im ViewModel. Solange die Ansicht zu sehen ist, zeigen Regler und das Bild des
/// Flügels etwa 30-mal je Sekunde, was gerade klingt (Pad-Ziele, Morph und Automation als wandernder Punkt bzw. als
/// gestrichelter Deckel).
/// </summary>
public partial class KeysEditorView : UserControl
{
    private const double LiveIntervalSeconds = 1.0 / 30.0;
    private readonly global::AF.Mixer.ViewModels.Film.FilmStopwatch _clock = global::AF.Mixer.ViewModels.Film.FilmStopwatch.StartNew();
    private double _lastLiveRefresh;
    private bool _isRendering;

    /// <summary>Erstellt die Ansicht.</summary>
    public KeysEditorView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => UpdateRendering();
        Loaded += (_, _) => UpdateRendering();
        Unloaded += (_, _) => StopRendering();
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
        (DataContext as KeysEditorViewModel)?.RefreshLive();
    }
}
