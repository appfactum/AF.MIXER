using System.ComponentModel;
using System.Windows;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App;

/// <summary>Ausgelagerter Visualizer: das Fenster folgt <see cref="MainViewModel.IsVisualizerDetached"/>.</summary>
public partial class MainWindow
{
    private VisualizerWindow? _visualizerWindow;
    private MainViewModel? _visualizerWindowSource;

    private void attachVisualizerWindow(MainViewModel? viewModel)
    {
        if (_visualizerWindowSource is not null)
        {
            _visualizerWindowSource.PropertyChanged -= onVisualizerDetachedChanged;
            _visualizerWindowSource.VisualizerWindowActivationRequested -= onVisualizerWindowActivationRequested;
        }

        _visualizerWindowSource = viewModel;
        if (viewModel is not null)
        {
            viewModel.PropertyChanged += onVisualizerDetachedChanged;
            viewModel.VisualizerWindowActivationRequested += onVisualizerWindowActivationRequested;
        }

        if (IsLoaded)
        {
            syncVisualizerWindow(isActivated: false);
        }
        else
        {
            // Beim Programmstart erst nach dem Hauptfenster öffnen – ohne ihm den Fokus zu nehmen.
            Loaded -= onLoadedSyncVisualizerWindow;
            Loaded += onLoadedSyncVisualizerWindow;
        }
    }

    private void onLoadedSyncVisualizerWindow(object sender, RoutedEventArgs routedEventArguments)
    {
        Loaded -= onLoadedSyncVisualizerWindow;
        syncVisualizerWindow(isActivated: false);
    }

    private void onVisualizerDetachedChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName == nameof(MainViewModel.IsVisualizerDetached) && IsLoaded)
        {
            syncVisualizerWindow(isActivated: true);
        }
    }

    private void onVisualizerWindowActivationRequested(object? sender, EventArgs eventArguments)
    {
        if (IsLoaded)
        {
            syncVisualizerWindow(isActivated: true);
            _visualizerWindow?.BringToFront();
        }
    }

    private void syncVisualizerWindow(bool isActivated)
    {
        if (_visualizerWindowSource is not { IsVisualizerDetached: true } viewModel)
        {
            closeVisualizerWindow();
            return;
        }

        if (_visualizerWindow is not null)
        {
            return;
        }

        VisualizerWindow window = new(viewModel, this) { ShowActivated = isActivated };
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_visualizerWindow, window))
            {
                _visualizerWindow = null;
            }
        };
        _visualizerWindow = window;
        window.Show();
    }

    // Schließt ohne anzudocken: beim Beenden bleibt der Visualizer „ausgelagert“ und erscheint beim nächsten Start wieder.
    private void closeVisualizerWindow()
    {
        VisualizerWindow? window = _visualizerWindow;
        _visualizerWindow = null;
        window?.CloseSilently();
    }
}
