using AF.Mixer.Model;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Besitzer eines Clips, der auf keiner Spur liegt (Loop eines Platzes im Spielplatz): liefert der Piano-Roll Titel,
/// Farbe, Schlagzeug-Namen, das Vorhören auf dem eigenen Instrument, die Abspielposition und nimmt die fertigen
/// Bearbeitungen entgegen.
/// </summary>
public sealed class PianoRollExternalClip
{
    /// <summary>Titel („Bass · Platz 3 · Groove B“).</summary>
    public required Func<string> Title { get; init; }

    /// <summary>Farbe (Ressourcenschlüssel).</summary>
    public required string ColorResourceKey { get; init; }

    /// <summary>True für ein Schlagzeug (Zeilen mit Namen statt Tonart).</summary>
    public bool IsDrum { get; init; }

    /// <summary>Name eines Schlagzeugklangs (null: kein Klang auf dieser Note).</summary>
    public Func<int, string?> DrumNoteName { get; init; } = _ => null;

    /// <summary>Spielt eine Note auf dem Instrument an (an/aus, Note, Anschlag).</summary>
    public Action<bool, int, double> SendLiveNote { get; init; } = (_, _, _) => { };

    /// <summary>Stelle im Loop in Schlägen (−1: läuft nicht).</summary>
    public Func<double> PlayheadBeat { get; init; } = () => -1.0;

    /// <summary>Klang für das Vorhören von Akkorden (Akkord-Helfer).</summary>
    public TrackDefinition? Sound { get; init; }

    /// <summary>Solo im Drum-Editor geändert (wirkt sofort, ohne Rückgängig-Schritt).</summary>
    public Action<HashSet<int>> SoloChanged { get; init; } = _ => { };

    /// <summary>Schläge zur Probe geändert (klingen mit, gehören nicht zum Clip); null = keine.</summary>
    public Action<NoteDefinition[]?> TrialChanged { get; init; } = _ => { };

    /// <summary>Eine Bearbeitung ist fertig: der bearbeitete Clip (Arbeitskopie) und der Schlüssel der Beschreibung.</summary>
    public required Action<MidiClipDefinition, string> Commit { get; init; }
}
