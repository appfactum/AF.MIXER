namespace AF.Mixer.Model;

/// <summary>Regler einer einzelnen Note (MIDI 2.0).</summary>
public enum NoteExpressionKind
{
    /// <summary>Tonhöhe: Verstimmung in Halbtönen.</summary>
    Pitch,

    /// <summary>Druck auf die Taste 0 bis 1.</summary>
    Pressure,

    /// <summary>Klangfarbe 0 bis 1.</summary>
    Timbre,

    /// <summary>Lautstärke 0 bis 1 (1 = unverändert).</summary>
    Volume,

    /// <summary>Panorama −1 bis +1.</summary>
    Pan,
}

/// <summary>Ein Wert im Verlauf einer Note.</summary>
/// <param name="Kind">Regler.</param>
/// <param name="Beat">Stelle in Schlägen ab Notenanfang.</param>
/// <param name="Value">Wert (siehe <see cref="NoteExpressionKind"/>).</param>
public readonly record struct NoteExpressionPoint(NoteExpressionKind Kind, double Beat, double Value)
{
    /// <summary>Wert eines Reglers, mit dem die Note klingt wie ohne ihn.</summary>
    public static double NeutralValue(NoteExpressionKind kind) => kind switch
    {
        NoteExpressionKind.Volume => 1.0,
        NoteExpressionKind.Timbre => -1.0,
        _ => 0.0,
    };
}

/// <summary>Ein Reglerwert im Clip, der für alle Noten gilt.</summary>
/// <param name="Controller">Controller 0 bis 127, <see cref="PitchBend"/> oder <see cref="ChannelPressure"/>.</param>
/// <param name="Beat">Stelle in Schlägen ab Clip-Anfang.</param>
/// <param name="Value">Wert 0 bis 1, beim Tonhöhenrad −1 bis +1.</param>
public readonly record struct ClipControllerPoint(int Controller, double Beat, double Value)
{
    /// <summary>Nummer des Tonhöhenrads.</summary>
    public const int PitchBend = 128;

    /// <summary>Nummer des Drucks auf alle Tasten.</summary>
    public const int ChannelPressure = 129;

    /// <summary>Anzahl aller Nummern.</summary>
    public const int ControllerCount = 130;

    /// <summary>
    /// True, wenn der Regler am Ende des Clips in seine Ruhelage gehört (Räder, Druck, Pedale), damit nachfolgende Clips
    /// nicht verstimmt oder gehalten weiterklingen.
    /// </summary>
    public static bool ReturnsToRest(int controller) => controller is PitchBend or ChannelPressure or 1 or 2 or (>= 64 and <= 69);
}

/// <summary>Eine System-Exclusive-Nachricht im Clip.</summary>
/// <param name="Beat">Stelle in Schlägen ab Clip-Anfang.</param>
/// <param name="Data">Nachricht mit Rahmen F0 … F7.</param>
public sealed record ClipSystemExclusive(double Beat, byte[] Data);

/// <summary>Bearbeitet Ausdruck, Reglerverläufe und System Exclusive von Clips.</summary>
public static class ClipExpression
{
    /// <summary>Entfernt Werte, die sich auf einer Geraden nicht hören lassen würden, und begrenzt so die Datenmenge.</summary>
    /// <param name="points">Werte eines Reglers, nach Zeit sortiert.</param>
    /// <param name="tolerance">Größte erlaubte Abweichung.</param>
    /// <param name="beatOf">Stelle eines Werts.</param>
    /// <param name="valueOf">Wert.</param>
    public static List<TPoint> Thin<TPoint>(IReadOnlyList<TPoint> points, double tolerance, Func<TPoint, double> beatOf, Func<TPoint, double> valueOf)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(beatOf);
        ArgumentNullException.ThrowIfNull(valueOf);
        List<TPoint> kept = new(points.Count);
        for (int index = 0; index < points.Count; index++)
        {
            // Die Wiedergabe springt von Wert zu Wert; ein Wert ist überflüssig, wenn er sich kaum vom letzten behaltenen
            // unterscheidet und nicht der letzte ist (der Endwert bleibt genau).
            if (kept.Count > 0 && index < points.Count - 1 && Math.Abs(valueOf(points[index]) - valueOf(kept[^1])) < tolerance)
            {
                continue;
            }

            if (kept.Count > 0 && Math.Abs(beatOf(kept[^1]) - beatOf(points[index])) < 1e-9)
            {
                kept[^1] = points[index];
                continue;
            }

            kept.Add(points[index]);
        }

        return kept;
    }

    /// <summary>Teilt Reglerverläufe und System Exclusive eines Clips; der hintere Teil beginnt mit den zuletzt gültigen Werten.</summary>
    public static void Split(MidiClipDefinition front, MidiClipDefinition back, double offsetBeats)
    {
        ArgumentNullException.ThrowIfNull(front);
        ArgumentNullException.ThrowIfNull(back);
        if (front.Controllers is { } controllers)
        {
            back.Controllers =
            [
                .. controllers.Where(point => point.Beat < offsetBeats - 1e-9).GroupBy(point => point.Controller).Select(group => group.MaxBy(point => point.Beat) with { Beat = 0.0 })
                    .Where(start => !controllers.Exists(point => point.Controller == start.Controller && Math.Abs(point.Beat - offsetBeats) < 1e-9)),
                .. controllers.Where(point => point.Beat >= offsetBeats - 1e-9).Select(point => point with { Beat = Math.Max(0.0, point.Beat - offsetBeats) }),
            ];
            front.Controllers = [.. controllers.Where(point => point.Beat < offsetBeats - 1e-9)];
        }

        if (front.SystemExclusives is { } messages)
        {
            back.SystemExclusives = [.. messages.Where(message => message.Beat >= offsetBeats - 1e-9).Select(message => message with { Beat = Math.Max(0.0, message.Beat - offsetBeats) })];
            front.SystemExclusives = [.. messages.Where(message => message.Beat < offsetBeats - 1e-9)];
        }
    }

    /// <summary>Ausschnitt eines Notenausdrucks für ein Teilstück der Note; es beginnt mit den zuletzt gültigen Werten.</summary>
    public static List<NoteExpressionPoint>? Part(List<NoteExpressionPoint>? expression, double startBeat, double lengthBeats)
    {
        if (expression is null)
        {
            return null;
        }

        List<NoteExpressionPoint> part =
        [
            .. expression.Where(point => point.Beat <= startBeat + 1e-9).GroupBy(point => point.Kind).Select(group => group.MaxBy(point => point.Beat) with { Beat = 0.0 }),
            .. expression.Where(point => point.Beat > startBeat + 1e-9 && point.Beat < startBeat + lengthBeats).Select(point => point with { Beat = point.Beat - startBeat }),
        ];
        return part.Count > 0 ? part : null;
    }

    /// <summary>True, wenn der Clip Ausdruck einzelner Noten oder Reglerverläufe enthält.</summary>
    public static bool HasExpression(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.Controllers is { Count: > 0 } || clip.Notes.Exists(note => note.Expression is { Count: > 0 });
    }
}
