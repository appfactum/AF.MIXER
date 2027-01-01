using System.Collections.Specialized;
using System.Windows;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App;

/// <summary>Aufnahme-Fenster der Audiospuren: folgt der Liste <see cref="MainViewModel.RecordingWindows"/>.</summary>
public partial class MainWindow
{
    private readonly Dictionary<Guid, RecordingWindow> _recordingWindows = [];
    private MainViewModel? _recordingWindowSource;
    private bool _isRecordingWindowSyncPending;

    private void AttachRecordingWindows(MainViewModel? viewModel)
    {
        if (_recordingWindowSource is not null)
        {
            _recordingWindowSource.RecordingWindows.CollectionChanged -= OnRecordingWindowsChanged;
            _recordingWindowSource.RecordingWindowActivationRequested -= OnRecordingWindowActivationRequested;
        }

        _recordingWindowSource = viewModel;
        if (viewModel is not null)
        {
            viewModel.RecordingWindows.CollectionChanged += OnRecordingWindowsChanged;
            viewModel.RecordingWindowActivationRequested += OnRecordingWindowActivationRequested;
            viewModel.OpenMicrophonePrivacySettings = OpenMicrophonePrivacySettings;
        }

        ScheduleRecordingWindowSync();
    }

    // Beim Neuaufbau des Projekts wird die Liste geleert und neu gefüllt: einmal danach abgleichen, damit das Fenster
    // derselben Spur offen bleibt (nur sein Modell wechselt).
    private void OnRecordingWindowsChanged(object? sender, NotifyCollectionChangedEventArgs changeArguments) => ScheduleRecordingWindowSync();

    private void ScheduleRecordingWindowSync()
    {
        if (_isRecordingWindowSyncPending)
        {
            return;
        }

        _isRecordingWindowSyncPending = true;
        Dispatcher.BeginInvoke(new Action(SyncRecordingWindows), DispatcherPriority.Background);
    }

    private void SyncRecordingWindows()
    {
        _isRecordingWindowSyncPending = false;
        if (!IsLoaded)
        {
            Loaded -= OnLoadedSyncRecordingWindows;
            Loaded += OnLoadedSyncRecordingWindows;
            return;
        }

        IReadOnlyList<RecordingWindowViewModel> models = _recordingWindowSource is null ? [] : [.. _recordingWindowSource.RecordingWindows];
        HashSet<Guid> wanted = [.. models.Select(model => model.TrackIdentifier)];
        foreach ((Guid trackIdentifier, RecordingWindow window) in _recordingWindows.ToList())
        {
            if (!wanted.Contains(trackIdentifier))
            {
                _recordingWindows.Remove(trackIdentifier);
                window.CloseSilently();
            }
        }

        foreach (RecordingWindowViewModel model in models)
        {
            if (_recordingWindows.TryGetValue(model.TrackIdentifier, out RecordingWindow? existingWindow))
            {
                if (!ReferenceEquals(existingWindow.Model, model))
                {
                    existingWindow.Model = model;
                }

                continue;
            }

            RecordingWindow window = new(model, _recordingWindowSource!) { Owner = this };
            Guid trackIdentifier = model.TrackIdentifier;
            window.Closed += (_, _) =>
            {
                if (_recordingWindows.TryGetValue(trackIdentifier, out RecordingWindow? registered) && ReferenceEquals(registered, window))
                {
                    _recordingWindows.Remove(trackIdentifier);
                }
            };
            _recordingWindows[trackIdentifier] = window;
            window.Show();
        }
    }

    private void OnLoadedSyncRecordingWindows(object sender, RoutedEventArgs routedEventArguments)
    {
        Loaded -= OnLoadedSyncRecordingWindows;
        ScheduleRecordingWindowSync();
    }

    private void OnRecordingWindowActivationRequested(object? sender, RecordingWindowViewModel model)
    {
        if (_recordingWindows.TryGetValue(model.TrackIdentifier, out RecordingWindow? window))
        {
            window.BringToFront();
        }
    }

    private void CloseRecordingWindowsOnExit()
    {
        foreach (RecordingWindow window in _recordingWindows.Values.ToList())
        {
            window.CloseSilently();
        }

        _recordingWindows.Clear();
    }

    // Windows: Einstellung „Mikrofon“ (Datenschutz), dort lässt sich der Zugriff der Desktop-Apps einschalten.
    // Linux: die Klangeinstellungen des Desktops. macOS: Datenschutz & Sicherheit › Mikrofon.
    private static void OpenMicrophonePrivacySettings()
    {
        if (OperatingSystem.IsLinux())
        {
            Services.LinuxDesktop.OpenSoundSettings();
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            Services.MacDesktop.OpenMicrophoneSettings();
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:privacy-microphone") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Ohne Einstellungs-App bleibt der Hinweis im Fenster stehen.
        }
    }
}
