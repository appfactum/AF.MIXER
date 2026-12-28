using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Visualizer;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Visualizer als letzte Ansicht des Hauptfensters oder in einem eigenen Fenster.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Das Visualizer-Fenster soll nach vorn kommen.</summary>
    public event EventHandler? VisualizerWindowActivationRequested;

    /// <summary>Der Visualizer.</summary>
    public VisualizerViewModel Visualizer => field ??= new VisualizerViewModel(this, _localizationService);

    /// <summary>True, wenn der Visualizer im Hauptfenster zu sehen ist.</summary>
    public bool IsVisualizerActive => _activeView == WorkspaceView.Visualizer;

    /// <summary>True, wenn der Visualizer in einem eigenen Fenster steht (wird gespeichert).</summary>
    public bool IsVisualizerDetached => _settings.IsVisualizerDetached;

    /// <summary>Zuletzt benutzte Lage des Visualizer-Fensters; null, wenn es noch nie offen war.</summary>
    public MixerWindowPlacement? VisualizerWindowPlacement => _settings.VisualizerWindowPlacement;

    /// <summary>Zeigt den Visualizer.</summary>
    public IRelayCommand ShowVisualizerCommand => field ??= new RelayCommand(() => ActiveView = WorkspaceView.Visualizer);

    /// <summary>Löst den Visualizer in ein eigenes Fenster oder dockt ihn wieder an.</summary>
    public IRelayCommand ToggleVisualizerWindowCommand => field ??= new RelayCommand(toggleVisualizerWindow);

    /// <summary>Zählt jede Änderung am Projekt (für Anzeigen, die daraus etwas Eigenes bauen).</summary>
    internal long EditVersion => _precomputeEditVersion;

    /// <summary>Löst den Visualizer in ein eigenes Fenster; das Hauptfenster zeigt dann statt seiner das Arrangement.</summary>
    public void DetachVisualizer()
    {
        if (IsVisualizerDetached)
        {
            return;
        }

        _settings.IsVisualizerDetached = true;
        if (_activeView == WorkspaceView.Visualizer)
        {
            ActiveView = WorkspaceView.Arrangement;
        }

        SaveSettings();
        raiseVisualizerDetachedChanged();
    }

    /// <summary>Dockt den Visualizer wieder am Hauptfenster an.</summary>
    /// <param name="showsVisualizer">True: das Hauptfenster zeigt ihn danach; false: seine Ansicht bleibt (Fenster geschlossen).</param>
    public void DockVisualizer(bool showsVisualizer)
    {
        if (!IsVisualizerDetached)
        {
            return;
        }

        _settings.IsVisualizerDetached = false;
        SaveSettings();
        raiseVisualizerDetachedChanged();
        if (showsVisualizer)
        {
            ActiveView = WorkspaceView.Visualizer;
        }
    }

    /// <summary>Merkt sich die Lage des Visualizer-Fensters für das nächste Öffnen.</summary>
    public void RememberVisualizerWindowPlacement(MixerWindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (_settings.VisualizerWindowPlacement != placement)
        {
            _settings.VisualizerWindowPlacement = placement;
            SaveSettings();
        }
    }

    private void toggleVisualizerWindow()
    {
        if (IsVisualizerDetached)
        {
            DockVisualizer(showsVisualizer: true);
        }
        else
        {
            DetachVisualizer();
        }
    }

    private void raiseVisualizerDetachedChanged()
    {
        OnPropertyChanged(nameof(IsVisualizerDetached));
        RebuildMainMenu();
    }
}
