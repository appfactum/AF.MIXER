namespace AF.Mixer.App.Controls;

/// <summary>
/// Wie sich ein Bedienelement im 3D-Stil „Feine Kappe“ zeigt (design/tokens.json, Gruppe relief).
/// Die Vorlagen legen dafür eine Schicht mit Verlauf und Lichtkante über die Fläche; Maße und Rand bleiben.
/// </summary>
public enum ReliefKind
{
    /// <summary>Flach: Text- und Symbolknöpfe ohne eigene Fläche (Menüs, Kopfzeile).</summary>
    None,

    /// <summary>Erhaben auf neutraler Fläche (Nebenknopf, Umschalter aus, Auswahlfeld, gewähltes Segment).</summary>
    Raised,

    /// <summary>Erhaben auf farbiger Fläche (Hauptknopf, Wiedergabe, laufende Aufnahme): kräftigerer Verlauf.</summary>
    RaisedFilled,

    /// <summary>Eingesunken auf neutraler Fläche (eingeschalteter Umschalter wie Sync); gedrückte Knöpfe sinken von selbst ein.</summary>
    Sunken,

    /// <summary>Eingesunken auf farbiger Fläche (Stumm, Solo, Aufnahmebereit eingeschaltet).</summary>
    SunkenFilled,
}
