using System.ComponentModel;
using System.Windows;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App;

/// <summary>Ausgelagerter Mixer: das Fenster folgt <see cref="MainViewModel.IsMixerDetached"/>.</summary>
public partial class MainWindow
{
    private MixerWindow? _mixerWindow;
    private MainViewModel? _mixerWindowSource;

    private void attachMixerWindow(MainViewModel? viewModel)
    {
        if (_mixerWindowSource is not null)
        {
            _mixerWindowSource.PropertyChanged -= onMixerDetachedChanged;
            _mixerWindowSource.MixerWindowActivationRequested -= onMixerWindowActivationRequested;
        }

        _mixerWindowSource = viewModel;
        if (viewModel is not null)
        {
            viewModel.PropertyChanged += onMixerDetachedChanged;
            viewModel.MixerWindowActivationRequested += onMixerWindowActivationRequested;
        }

        if (IsLoaded)
        {
            syncMixerWindow(isActivated: false);
        }
        else
        {
            // Beim Programmstart erst nach dem Hauptfenster öffnen – ohne ihm den Fokus zu nehmen.
            Loaded -= onLoadedSyncMixerWindow;
            Loaded += onLoadedSyncMixerWindow;
        }
    }

    private void onLoadedSyncMixerWindow(object sender, RoutedEventArgs routedEventArguments)
    {
        Loaded -= onLoadedSyncMixerWindow;
        syncMixerWindow(isActivated: false);
    }

    private void onMixerDetachedChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName == nameof(MainViewModel.IsMixerDetached) && IsLoaded)
        {
            syncMixerWindow(isActivated: true);
        }
    }

    private void onMixerWindowActivationRequested(object? sender, EventArgs eventArguments)
    {
        if (IsLoaded)
        {
            syncMixerWindow(isActivated: true);
            _mixerWindow?.BringToFront();
        }
    }

    private void syncMixerWindow(bool isActivated)
    {
        if (_mixerWindowSource is not { IsMixerDetached: true } viewModel)
        {
            closeMixerWindow();
            return;
        }

        if (_mixerWindow is not null)
        {
            return;
        }

        MixerWindow window = new(viewModel, this) { ShowActivated = isActivated };
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_mixerWindow, window))
            {
                _mixerWindow = null;
            }
        };
        _mixerWindow = window;
        window.Show();
    }

    // Schließt ohne anzudocken: beim Beenden bleibt der Mixer „ausgelagert“ und erscheint beim nächsten Start wieder.
    private void closeMixerWindow()
    {
        MixerWindow? window = _mixerWindow;
        _mixerWindow = null;
        window?.CloseSilently();
    }
}
