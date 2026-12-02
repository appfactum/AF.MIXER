namespace AF.Mixer.ViewModels;

/// <summary>Ein Clip in der Übersicht des Arrangements.</summary>
/// <param name="Row">Zeile (Spur), 0 = oberste.</param>
/// <param name="StartBeat">Beginn in Schlägen.</param>
/// <param name="LengthBeats">Länge in Schlägen.</param>
/// <param name="ColorResourceKey">Farbe der Spur (Schlüssel des Pinsels).</param>
public readonly record struct ArrangementOverviewClip(int Row, double StartBeat, double LengthBeats, string ColorResourceKey);

/// <summary>Ein Song-Abschnitt in der Übersicht.</summary>
/// <param name="StartBeat">Beginn in Schlägen.</param>
/// <param name="Name">Beschriftung.</param>
public readonly record struct ArrangementOverviewSection(double StartBeat, string Name);

/// <summary>
/// Momentaufnahme für die Übersicht über das ganze Stück: alle Clips aller Spuren und die Song-Abschnitte.
/// <see cref="Signature"/> ändert sich, sobald sich etwas Sichtbares ändert – die Ansicht zeichnet nur dann neu.
/// </summary>
/// <param name="LengthBeats">Länge der Zeitleiste in Schlägen.</param>
/// <param name="RowCount">Anzahl der Spuren.</param>
/// <param name="Clips">Clips.</param>
/// <param name="Sections">Abschnitte.</param>
/// <param name="Signature">Prüfwert über den Inhalt.</param>
public sealed record ArrangementOverview(double LengthBeats, int RowCount, IReadOnlyList<ArrangementOverviewClip> Clips, IReadOnlyList<ArrangementOverviewSection> Sections, int Signature);
