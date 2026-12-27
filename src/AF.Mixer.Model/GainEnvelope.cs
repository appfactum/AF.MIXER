namespace AF.Mixer.Model;

/// <summary>Ein Punkt der Pegelkurve eines Audio-Clips.</summary>
public sealed class GainPoint
{
    /// <summary>Stelle in Schlägen ab Clip-Anfang.</summary>
    public double Beat { get; set; }

    /// <summary>Anhebung (+) oder Absenkung (−) in dB, zusätzlich zur Clip-Lautstärke.</summary>
    public double Decibels { get; set; }

    /// <summary>Kopie.</summary>
    public GainPoint Clone() => new() { Beat = Beat, Decibels = Decibels };
}

/// <summary>
/// Rechnen mit der Pegelkurve eines Audio-Clips: Punkte (Schlag, dB), dazwischen gerade Linien in dB; vor dem ersten
/// und nach dem letzten Punkt gilt dessen Wert. Ohne Punkte ist die Kurve 0 dB (ändert nichts).
/// </summary>
public static class GainEnvelope
{
    /// <summary>Kleinster Wert eines Punkts in dB.</summary>
    public const double MinimumDecibels = -36.0;

    /// <summary>Größter Wert eines Punkts in dB.</summary>
    public const double MaximumDecibels = 12.0;

    /// <summary>Wert der Kurve an einer Stelle (Punkte nach Schlag sortiert).</summary>
    /// <param name="points">Punkte, aufsteigend nach <see cref="GainPoint.Beat"/>.</param>
    /// <param name="beat">Stelle in Schlägen ab Clip-Anfang.</param>
    public static double DecibelsAt(IReadOnlyList<GainPoint> points, double beat)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0)
        {
            return 0.0;
        }

        if (beat <= points[0].Beat)
        {
            return points[0].Decibels;
        }

        for (int index = 1; index < points.Count; index++)
        {
            GainPoint next = points[index];
            if (beat <= next.Beat)
            {
                GainPoint previous = points[index - 1];
                double span = next.Beat - previous.Beat;
                return span <= 1e-12 ? next.Decibels : previous.Decibels + ((next.Decibels - previous.Decibels) * (beat - previous.Beat) / span);
            }
        }

        return points[^1].Decibels;
    }

    /// <summary>Sortiert die Punkte nach ihrer Stelle und begrenzt ihre Werte.</summary>
    /// <param name="points">Punkte (werden verändert).</param>
    /// <param name="lengthBeats">Länge des Clips: Punkte bleiben darin.</param>
    public static void Normalize(List<GainPoint> points, double lengthBeats)
    {
        ArgumentNullException.ThrowIfNull(points);
        foreach (GainPoint point in points)
        {
            point.Beat = Math.Clamp(double.IsFinite(point.Beat) ? point.Beat : 0.0, 0.0, Math.Max(0.0, lengthBeats));
            point.Decibels = Math.Clamp(double.IsFinite(point.Decibels) ? point.Decibels : 0.0, MinimumDecibels, MaximumDecibels);
        }

        points.Sort((first, second) => first.Beat.CompareTo(second.Beat));
    }

    /// <summary>
    /// Teilt eine Kurve an einer Stelle: Beide Teile klingen danach wie vorher. Der vordere endet, der hintere beginnt
    /// mit dem Wert der Kurve an der Schnittstelle; die Stellen des hinteren zählen ab seinem neuen Anfang.
    /// </summary>
    /// <param name="points">Punkte, aufsteigend sortiert.</param>
    /// <param name="atBeat">Schnittstelle in Schlägen ab Clip-Anfang.</param>
    public static (List<GainPoint> Front, List<GainPoint> Back) Split(IReadOnlyList<GainPoint> points, double atBeat)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0)
        {
            return ([], []);
        }

        double atSplit = DecibelsAt(points, atBeat);
        List<GainPoint> front = [.. points.Where(point => point.Beat < atBeat - 1e-9).Select(point => point.Clone())];
        front.Add(new GainPoint { Beat = atBeat, Decibels = atSplit });
        List<GainPoint> back = [new GainPoint { Beat = 0.0, Decibels = atSplit }];
        back.AddRange(points.Where(point => point.Beat > atBeat + 1e-9).Select(point => new GainPoint { Beat = point.Beat - atBeat, Decibels = point.Decibels }));
        return (front, back);
    }

    /// <summary>
    /// Hebt (oder senkt) einen Bereich: Innerhalb gilt die bisherige Kurve plus <paramref name="deltaDecibels"/>, davor
    /// und dahinter bleibt sie, wie sie ist. Die Übergänge an den Rändern sind kurze Rampen.
    /// </summary>
    /// <param name="points">Punkte (werden verändert, bleiben sortiert).</param>
    /// <param name="startBeat">Beginn des Bereichs.</param>
    /// <param name="endBeat">Ende des Bereichs.</param>
    /// <param name="deltaDecibels">Änderung in dB.</param>
    /// <param name="lengthBeats">Länge des Clips.</param>
    /// <param name="rampBeats">Länge der Rampen an den Rändern.</param>
    public static void OffsetRange(List<GainPoint> points, double startBeat, double endBeat, double deltaDecibels, double lengthBeats, double rampBeats = 0.05)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (endBeat - startBeat <= 1e-9 || Math.Abs(deltaDecibels) < 1e-9)
        {
            return;
        }

        double ramp = Math.Min(rampBeats, (endBeat - startBeat) / 4.0);
        double before = Math.Max(0.0, startBeat - ramp);
        double after = Math.Min(lengthBeats, endBeat + ramp);
        // Die Werte an den vier Eckstellen vor dem Ändern festhalten.
        double beforeValue = DecibelsAt(points, before);
        double startValue = DecibelsAt(points, startBeat);
        double endValue = DecibelsAt(points, endBeat);
        double afterValue = DecibelsAt(points, after);
        points.RemoveAll(point => point.Beat > before - 1e-9 && point.Beat < startBeat - 1e-9);
        points.RemoveAll(point => point.Beat > endBeat + 1e-9 && point.Beat < after + 1e-9);
        points.RemoveAll(point => Math.Abs(point.Beat - startBeat) <= 1e-9 || Math.Abs(point.Beat - endBeat) <= 1e-9);
        foreach (GainPoint point in points.Where(point => point.Beat > startBeat && point.Beat < endBeat))
        {
            point.Decibels += deltaDecibels;
        }

        if (startBeat > 1e-9)
        {
            points.Add(new GainPoint { Beat = before, Decibels = beforeValue });
        }

        points.Add(new GainPoint { Beat = startBeat, Decibels = startValue + deltaDecibels });
        points.Add(new GainPoint { Beat = endBeat, Decibels = endValue + deltaDecibels });
        if (endBeat < lengthBeats - 1e-9)
        {
            points.Add(new GainPoint { Beat = after, Decibels = afterValue });
        }

        Normalize(points, lengthBeats);
    }

    /// <summary>
    /// Blendet einen Bereich an seinem Anfang ein und an seinem Ende aus. Die Kurve davor, dahinter und in der Mitte
    /// bleibt; ganz außen liegt der Bereich bei <see cref="MinimumDecibels"/>.
    /// </summary>
    /// <param name="points">Punkte (werden verändert, bleiben sortiert).</param>
    /// <param name="startBeat">Beginn des Bereichs.</param>
    /// <param name="endBeat">Ende des Bereichs.</param>
    /// <param name="fadeInBeats">Länge der Einblendung; 0 = keine.</param>
    /// <param name="fadeOutBeats">Länge der Ausblendung; 0 = keine.</param>
    /// <param name="lengthBeats">Länge des Clips.</param>
    /// <param name="rampBeats">Länge der Rampe zwischen Bereich und Umgebung.</param>
    public static void FadeRange(List<GainPoint> points, double startBeat, double endBeat, double fadeInBeats, double fadeOutBeats, double lengthBeats, double rampBeats = 0.05)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (fadeInBeats > 1e-9)
        {
            fadeEdge(points, startBeat, Math.Min(endBeat, startBeat + fadeInBeats), Math.Max(0.0, startBeat - rampBeats));
        }

        if (fadeOutBeats > 1e-9)
        {
            fadeEdge(points, endBeat, Math.Max(startBeat, endBeat - fadeOutBeats), Math.Min(lengthBeats, endBeat + rampBeats));
        }

        Normalize(points, lengthBeats);
    }

    // Blende von der stillen Kante bis zur vollen Lautstärke; der Verlauf entspricht gleicher Leistung (Viertel-Sinus).
    private static void fadeEdge(List<GainPoint> points, double silentBeat, double fullBeat, double outsideBeat)
    {
        ReadOnlySpan<double> fractions = [0.0, 0.0625, 0.125, 0.25, 0.5, 0.75, 1.0];
        List<GainPoint> fadePoints = [];
        foreach (double fraction in fractions)
        {
            double beat = silentBeat + ((fullBeat - silentBeat) * fraction);
            double gain = Math.Sin(fraction * Math.PI / 2.0);
            double decibels = gain <= 0.0 ? MinimumDecibels : DecibelsAt(points, beat) + (20.0 * Math.Log10(gain));
            fadePoints.Add(new GainPoint { Beat = beat, Decibels = Math.Clamp(decibels, MinimumDecibels, MaximumDecibels) });
        }

        if (Math.Abs(outsideBeat - silentBeat) > 1e-9)
        {
            fadePoints.Add(new GainPoint { Beat = outsideBeat, Decibels = DecibelsAt(points, outsideBeat) });
        }

        double first = Math.Min(outsideBeat, fullBeat);
        double last = Math.Max(outsideBeat, fullBeat);
        points.RemoveAll(point => point.Beat >= first - 1e-9 && point.Beat <= last + 1e-9);
        points.AddRange(fadePoints);
        points.Sort((left, right) => left.Beat.CompareTo(right.Beat));
    }
}
