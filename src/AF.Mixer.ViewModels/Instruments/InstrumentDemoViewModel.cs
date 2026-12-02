using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein Klangbeispiel im Kopf des Instrument-Fensters: Knopf mit Titel, läuft in Schleife, zeigt den Fortschritt.</summary>
public sealed partial class InstrumentDemoViewModel : ObservableObject
{
    private readonly InstrumentEditorViewModel _owner;
    private bool _isPlaying;
    private double _progress;

    internal InstrumentDemoViewModel(InstrumentEditorViewModel owner, InstrumentDemo demo, string title, string helpText)
    {
        _owner = owner;
        Demo = demo;
        Title = title;
        HelpText = helpText;
        ToggleCommand = new RelayCommand(() => _owner.ToggleDemo(this));
    }

    /// <summary>Noten und Tempo.</summary>
    public InstrumentDemo Demo { get; }

    /// <summary>Titel auf dem Knopf.</summary>
    public string Title { get; }

    /// <summary>Hilfetext: was das Beispiel zeigt.</summary>
    public string HelpText { get; }

    /// <summary>Startet das Beispiel oder hält es an.</summary>
    public IRelayCommand ToggleCommand { get; }

    /// <summary>True, solange dieses Beispiel läuft.</summary>
    public bool IsPlaying
    {
        get => _isPlaying;
        internal set => SetProperty(ref _isPlaying, value);
    }

    /// <summary>Stelle im Durchgang 0 … 1.</summary>
    public double Progress
    {
        get => _progress;
        internal set => SetProperty(ref _progress, value);
    }
}
