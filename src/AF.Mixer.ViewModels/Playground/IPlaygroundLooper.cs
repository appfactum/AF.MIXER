using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>
/// Gemeinsame Form der Loop-Aufnahmen im Play-Bereich (Noten für Instrument-Körper, Mikrofon für Audio-Körper): Ziel,
/// Länge, Takt-Kacheln mit Schutz und Leeren, Speichern. Die Oberfläche bindet an diese Form.
/// </summary>
public interface IPlaygroundLooper
{
    /// <summary>Kacheln, ein Takt je Kachel.</summary>
    ObservableCollection<PlaygroundLoopBarViewModel> Bars { get; }

    /// <summary>Die acht Plätze als Zielauswahl.</summary>
    ObservableCollection<PlaygroundLoopTargetViewModel> Targets { get; }

    /// <summary>Länge in Takten (1, 2, 4 oder 8).</summary>
    int BarCount { get; set; }

    /// <summary>Ziel-Platz (−1: kein freier).</summary>
    int TargetIndex { get; }

    /// <summary>Schützt einen Takt oder gibt ihn frei.</summary>
    IRelayCommand<PlaygroundLoopBarViewModel> ToggleBarLockCommand { get; }

    /// <summary>Leert einen Takt.</summary>
    IRelayCommand<PlaygroundLoopBarViewModel> ClearBarCommand { get; }

    /// <summary>Leert alles.</summary>
    IRelayCommand ClearCommand { get; }

    /// <summary>Speichert in den Ziel-Platz.</summary>
    IRelayCommand SaveCommand { get; }

    /// <summary>Wählt einen freien Platz als Ziel.</summary>
    IRelayCommand<PlaygroundLoopTargetViewModel> SelectTargetCommand { get; }
}
