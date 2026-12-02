namespace AF.Mixer.Model;

/// <summary>
/// Überblendung zwischen zwei Audio-Clips derselben Spur, die sich überlappen: Der frühere blendet aus, der spätere ein.
/// Die Einstellungen (Verlauf, Einzüge) gehören zum späteren Clip.
/// </summary>
/// <param name="Earlier">Clip, der ausblendet.</param>
/// <param name="Later">Clip, der einblendet (trägt die Einstellungen).</param>
/// <param name="OverlapStartBeat">Beginn der Überlappung (= Anfang des späteren Clips).</param>
/// <param name="OverlapEndBeat">Ende der Überlappung (= Ende des früheren Clips).</param>
/// <param name="FadeStartBeat">Beginn der Blende; davor spielt nur der frühere Clip.</param>
/// <param name="FadeEndBeat">Ende der Blende; danach spielt nur der spätere Clip.</param>
/// <param name="Curve">Verlauf der Blende.</param>
public sealed record ClipCrossfade(
    MidiClipDefinition Earlier,
    MidiClipDefinition Later,
    double OverlapStartBeat,
    double OverlapEndBeat,
    double FadeStartBeat,
    double FadeEndBeat,
    FadeCurve Curve)
{
    /// <summary>Länge der Überlappung.</summary>
    public double OverlapBeats => OverlapEndBeat - OverlapStartBeat;

    /// <summary>Länge der Blende.</summary>
    public double FadeBeats => FadeEndBeat - FadeStartBeat;

    /// <summary>True, wenn die Blende die ganze Überlappung nutzt.</summary>
    public bool UsesWholeOverlap => FadeStartBeat - OverlapStartBeat < 1e-9 && OverlapEndBeat - FadeEndBeat < 1e-9;
}

/// <summary>Findet und berechnet Überblendungen überlappender Audio-Clips.</summary>
public static class ClipCrossfades
{
    /// <summary>Kürzeste Blende in Schlägen (kürzer wäre ein Knacken).</summary>
    public const double MinimumFadeBeats = 1.0 / 64.0;

    /// <summary>
    /// Blende innerhalb einer Überlappung: Anfang und Ende nach den Einzügen, begrenzt auf die Überlappung und die
    /// kürzeste Länge. Ohne Einzüge ist es die ganze Überlappung.
    /// </summary>
    public static (double StartBeat, double EndBeat) Window(double overlapStartBeat, double overlapEndBeat, double insetStartBeats, double insetEndBeats)
    {
        double overlap = overlapEndBeat - overlapStartBeat;
        if (overlap <= 0)
        {
            return (overlapStartBeat, overlapStartBeat);
        }

        double minimum = Math.Min(MinimumFadeBeats, overlap);
        double insetStart = Math.Clamp(double.IsFinite(insetStartBeats) ? insetStartBeats : 0.0, 0.0, overlap - minimum);
        double insetEnd = Math.Clamp(double.IsFinite(insetEndBeats) ? insetEndBeats : 0.0, 0.0, overlap - minimum - insetStart);
        return (overlapStartBeat + insetStart, overlapEndBeat - insetEnd);
    }

    /// <summary>
    /// Alle Überblendungen einer Spur, nach Beginn sortiert. Regel wie in der Wiedergabe: zwei Audio-Clips überblenden,
    /// wenn der spätere im früheren beginnt und über dessen Ende hinausreicht; liegt ein Clip ganz in einem anderen,
    /// wird nur gemischt.
    /// </summary>
    public static IReadOnlyList<ClipCrossfade> Find(IEnumerable<MidiClipDefinition> clips)
    {
        ArgumentNullException.ThrowIfNull(clips);
        MidiClipDefinition[] sorted = [.. clips.Where(clip => clip.Audio is not null).OrderBy(clip => clip.StartBeat)];
        List<ClipCrossfade> crossfades = [];
        for (int first = 0; first < sorted.Length; first++)
        {
            MidiClipDefinition earlier = sorted[first];
            double earlierEnd = earlier.StartBeat + earlier.LengthBeats;
            for (int second = first + 1; second < sorted.Length; second++)
            {
                MidiClipDefinition later = sorted[second];
                if (later.StartBeat >= earlierEnd - 1e-9)
                {
                    break;
                }

                if (later.StartBeat + later.LengthBeats <= earlierEnd + 1e-9 || later.Audio is not { } audio)
                {
                    continue;
                }

                (double fadeStart, double fadeEnd) = Window(later.StartBeat, earlierEnd, audio.CrossfadeInsetStartBeats, audio.CrossfadeInsetEndBeats);
                crossfades.Add(new ClipCrossfade(earlier, later, later.StartBeat, earlierEnd, fadeStart, fadeEnd, audio.CrossfadeCurve));
            }
        }

        return [.. crossfades.OrderBy(crossfade => crossfade.OverlapStartBeat)];
    }

    /// <summary>Verstärkung einer Blende an der Stelle 0 (still) … 1 (voll).</summary>
    public static double Gain(double position, FadeCurve curve)
    {
        double clamped = Math.Clamp(position, 0.0, 1.0);
        return curve switch
        {
            FadeCurve.EqualPower => Math.Sin(clamped * Math.PI * 0.5),
            FadeCurve.SCurve => clamped * clamped * (3.0 - (2.0 * clamped)),
            _ => clamped,
        };
    }
}
