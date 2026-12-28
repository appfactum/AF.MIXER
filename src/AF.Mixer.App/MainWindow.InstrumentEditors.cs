using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App;

/// <summary>Instrument-Fenster: folgt der Liste <see cref="MainViewModel.InstrumentEditors"/>.</summary>
public partial class MainWindow
{
    private readonly Dictionary<Guid, InstrumentEditorWindow> _instrumentEditorWindows = [];
    private MainViewModel? _instrumentEditorSource;
    private bool _isInstrumentEditorSyncPending;

    private void AttachInstrumentEditors(MainViewModel? viewModel)
    {
        if (_instrumentEditorSource is not null)
        {
            _instrumentEditorSource.InstrumentEditors.CollectionChanged -= OnInstrumentEditorsChanged;
            _instrumentEditorSource.InstrumentEditorActivationRequested -= OnInstrumentEditorActivationRequested;
        }

        _instrumentEditorSource = viewModel;
        if (viewModel is not null)
        {
            viewModel.InstrumentEditors.CollectionChanged += OnInstrumentEditorsChanged;
            viewModel.InstrumentEditorActivationRequested += OnInstrumentEditorActivationRequested;
        }

        ScheduleInstrumentEditorSync();
    }

    // Beim Neuaufbau des Projekts wird die Liste geleert und neu gefüllt: einmal danach abgleichen,
    // damit Fenster derselben Spur offen bleiben (nur ihr Modell wechselt) statt zu flackern.
    private void OnInstrumentEditorsChanged(object? sender, NotifyCollectionChangedEventArgs changeArguments) => ScheduleInstrumentEditorSync();

    private void ScheduleInstrumentEditorSync()
    {
        if (_isInstrumentEditorSyncPending)
        {
            return;
        }

        _isInstrumentEditorSyncPending = true;
        Dispatcher.BeginInvoke(new Action(SyncInstrumentEditorWindows), DispatcherPriority.Background);
    }

    private void SyncInstrumentEditorWindows()
    {
        _isInstrumentEditorSyncPending = false;
        if (!IsLoaded)
        {
            // Besitzer muss schon angezeigt sein: nach dem ersten Anzeigen des Hauptfensters abgleichen.
            Loaded -= OnLoadedSyncInstrumentEditors;
            Loaded += OnLoadedSyncInstrumentEditors;
            return;
        }

        IReadOnlyList<InstrumentEditorViewModel> editors = _instrumentEditorSource is null ? [] : [.. _instrumentEditorSource.InstrumentEditors];
        HashSet<Guid> wanted = [.. editors.Select(editor => editor.TrackIdentifier)];
        foreach ((Guid trackIdentifier, InstrumentEditorWindow window) in _instrumentEditorWindows.ToList())
        {
            if (!wanted.Contains(trackIdentifier))
            {
                _instrumentEditorWindows.Remove(trackIdentifier);
                window.CloseSilently();
            }
        }

        foreach (InstrumentEditorViewModel editor in editors)
        {
            if (_instrumentEditorWindows.TryGetValue(editor.TrackIdentifier, out InstrumentEditorWindow? existingWindow))
            {
                if (!ReferenceEquals(existingWindow.Editor, editor))
                {
                    AF.Mixer.Model.DiagnosticsLog.Write("ui: instrument window gets new model (" + editor.Title + ")");
                    existingWindow.Editor = editor;
                    AF.Mixer.Model.DiagnosticsLog.Write("ui: instrument window model set");
                }

                continue;
            }

            AF.Mixer.Model.DiagnosticsLog.Write("ui: instrument window opens (" + editor.Title + ")");
            InstrumentEditorWindow window = new(editor, _instrumentEditorSource!) { Owner = this };
            Guid trackIdentifier = editor.TrackIdentifier;
            window.Closed += (_, _) =>
            {
                if (_instrumentEditorWindows.TryGetValue(trackIdentifier, out InstrumentEditorWindow? registered) && ReferenceEquals(registered, window))
                {
                    _instrumentEditorWindows.Remove(trackIdentifier);
                }
            };
            _instrumentEditorWindows[trackIdentifier] = window;
            window.Show();
        }
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel)
        {
            // Beim Beenden bleiben die Fenster im Projekt „offen“ und erscheinen beim nächsten Laden wieder.
            foreach (InstrumentEditorWindow window in _instrumentEditorWindows.Values.ToList())
            {
                window.CloseSilently();
            }

            _instrumentEditorWindows.Clear();
            CloseRecordingWindowsOnExit();
            closeMixerWindow();
            closeVisualizerWindow();
            closeRondoWindow();
        }
    }

    private void OnLoadedSyncInstrumentEditors(object sender, RoutedEventArgs routedEventArguments)
    {
        Loaded -= OnLoadedSyncInstrumentEditors;
        ScheduleInstrumentEditorSync();
    }

    private void OnInstrumentEditorActivationRequested(object? sender, InstrumentEditorViewModel editor)
    {
        if (_instrumentEditorWindows.TryGetValue(editor.TrackIdentifier, out InstrumentEditorWindow? window))
        {
            window.BringToFront();
        }
    }
}
