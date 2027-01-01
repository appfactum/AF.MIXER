using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Visualizer;

namespace AF.Mixer.App.Views;

/// <summary>
/// Die Bühne des Visualizers über den ganzen Bildschirm. Esc, F11 oder ein Doppelklick schließen, die Leertaste startet und
/// stoppt den Song. Der Mauszeiger verschwindet nach kurzer Ruhe.
/// </summary>
public sealed class VisualizerFullScreenWindow : Window
{
    private static readonly TimeSpan CursorRest = TimeSpan.FromSeconds(2.0);

    private readonly VisualizerViewModel _source;
    private readonly DispatcherTimer _cursorTimer = new() { Interval = CursorRest };
    private Point _lastPointer;

    /// <summary>Erzeugt das Fenster auf dem Bildschirm von <paramref name="owner"/>.</summary>
    public VisualizerFullScreenWindow(VisualizerViewModel source, Window owner)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        ArgumentNullException.ThrowIfNull(owner);
        Owner = owner;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Background = Brushes.Black;
        Title = "Visualizer";
        Content = new VisualizerStage { Source = source };

        // Erst auf den Bildschirm des Besitzers legen, dann maximieren: Windows nimmt den Bildschirm der Ecke links oben.
        WindowStartupLocation = WindowStartupLocation.Manual;
        PixelPoint corner = owner.PointToScreen(new Point(owner.ActualWidth / 2.0, 40.0));
        DpiScale dpi = VisualTreeHelper.GetDpi(owner);
        Width = 320.0;
        Height = 180.0;
        Left = corner.X / dpi.DpiScaleX;
        Top = corner.Y / dpi.DpiScaleY;
        source.IsFullScreen = true;
        Loaded += (_, _) =>
        {
            WindowState = WindowState.Maximized;
            Activate();
            _cursorTimer.Start();
        };
        Closed += (_, _) =>
        {
            _cursorTimer.Stop();
            _source.IsFullScreen = false;
        };
        _cursorTimer.Tick += (_, _) => Cursor = Cursors.None;
        this.AddMouseDoubleClickHandler((_, _) => Close());
        this.AddPreviewKeyDownHandler(onPreviewKeyDown);
        this.AddMouseMoveHandler(onMouseMove);
    }

    private void onPreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        switch (keyEventArguments.Key)
        {
            case Key.Escape or Key.F11:
                Close();
                keyEventArguments.Handled = true;
                break;
            case Key.Space when Application.Current.MainWindow?.DataContext is MainViewModel main && main.TogglePlaybackCommand.CanExecute(null):
                main.TogglePlaybackCommand.Execute(null);
                keyEventArguments.Handled = true;
                break;
        }
    }

    // WPF meldet auch ohne Bewegung MouseMove (wenn sich unter dem Zeiger etwas ändert): nur echte Bewegung zählt.
    private void onMouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        Point pointer = mouseEventArguments.GetPosition(this);
        if ((pointer - _lastPointer).Length < 3.0)
        {
            return;
        }

        _lastPointer = pointer;
        Cursor = Cursors.Arrow;
        _cursorTimer.Stop();
        _cursorTimer.Start();
    }
}
