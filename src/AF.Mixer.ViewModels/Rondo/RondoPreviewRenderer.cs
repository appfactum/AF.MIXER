using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Rondo;

/// <summary>
/// Zeichnet die Vorschau: Die kommenden Töne laufen auf die Jetzt-Linie zu. Töne, die der Zufall oder eine Regel weglässt,
/// sind gestrichelt. Darüber stehen die Akkorde.
/// </summary>
public sealed class RondoPreviewRenderer
{
    private const double PastShare = 0.2;
    private const double HeaderHeight = 20.0;

    /// <summary>Gezeigte Zeit in Schlägen.</summary>
    public double VisibleBeats { get; set; } = 12.0;

    /// <summary>Breite.</summary>
    public double Width { get; set; }

    /// <summary>Höhe.</summary>
    public double Height { get; set; }

    /// <summary>Alle gerechneten Töne des Clips, nach Beginn sortiert.</summary>
    public IReadOnlyList<RondoNote> Notes { get; set; } = [];

    /// <summary>Akkorde relativ zum Clip-Anfang.</summary>
    public IReadOnlyList<(double Beat, string Name)> Chords { get; set; } = [];

    /// <summary>Länge des Clips.</summary>
    public double LengthBeats { get; set; }

    /// <summary>Der Clip läuft in Schleife (Launcher oder Loop genau über dem Clip).</summary>
    public bool IsLooping { get; set; }

    /// <summary>Schläge je Takt.</summary>
    public double BarBeats { get; set; } = 4.0;

    /// <summary>Farben nach Ringen (Schlagzeug) statt nach Stärke.</summary>
    public bool IsDrums { get; set; }

    /// <summary>Zeichnet das Bild.</summary>
    /// <param name="canvas">Zeichenfläche.</param>
    /// <param name="clipBeat">Abspielstelle im Clip; NaN = steht (dann der Anfang).</param>
    public void Draw(IRondoCanvas canvas, double clipBeat)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (Width < 60.0 || Height < 40.0 || LengthBeats <= 0.0)
        {
            return;
        }

        bool isRunning = !double.IsNaN(clipBeat);
        double now = isRunning ? clipBeat : 0.0;
        double pastBeats = isRunning ? VisibleBeats * PastShare : 0.4;
        double beatWidth = Width / VisibleBeats;
        double firstBeat = now - pastBeats;
        double lastBeat = firstBeat + VisibleBeats;
        drawGrid(canvas, firstBeat, lastBeat, beatWidth);
        (int lowestNote, int highestNote) = pitchRange();
        double rowHeight = (Height - HeaderHeight - 8.0) / Math.Max(1, highestNote - lowestNote + 1);
        double noteHeight = Math.Clamp(rowHeight, 3.0, 9.0);
        int firstCycle = IsLooping ? (int)Math.Floor(firstBeat / LengthBeats) : 0;
        int lastCycle = IsLooping ? (int)Math.Floor(lastBeat / LengthBeats) : 0;
        for (int cycle = firstCycle; cycle <= lastCycle; cycle++)
        {
            double cycleStart = cycle * LengthBeats;
            for (int noteIndex = firstVisible(firstBeat - cycleStart - 4.0); noteIndex < Notes.Count; noteIndex++)
            {
                RondoNote note = Notes[noteIndex];
                double start = cycleStart + note.StartBeat;
                if (start > lastBeat)
                {
                    break;
                }

                double end = start + Math.Max(0.12, note.LengthBeats);
                if (end >= firstBeat)
                {
                    double top = HeaderHeight + 4.0 + ((highestNote - note.NoteNumber) * rowHeight) + ((rowHeight - noteHeight) / 2.0);
                    drawNote(canvas, note, (start - firstBeat) * beatWidth, top, (end - start) * beatWidth, noteHeight, isRunning && start <= now && end > now, isRunning && end <= now);
                }
            }
        }

        double nowLeft = pastBeats * beatWidth;
        canvas.Glow(nowLeft, Height / 2.0, Height * 0.3, RondoColors.WithOpacity(RondoColors.Accent, isRunning ? 0.2 : 0.08));
        canvas.Line(nowLeft, 2.0, nowLeft, Height - 2.0, RondoColors.WithOpacity(RondoColors.White, isRunning ? 0.95 : 0.4), 1.6);
    }

    private void drawGrid(IRondoCanvas canvas, double firstBeat, double lastBeat, double beatWidth)
    {
        double lastShown = IsLooping ? lastBeat : Math.Min(lastBeat, LengthBeats);
        for (double beat = Math.Max(IsLooping ? double.MinValue : 0.0, Math.Ceiling(firstBeat)); beat <= lastShown + 1e-6; beat += 1.0)
        {
            bool isBarStart = Math.Abs(beat - (Math.Round(beat / BarBeats) * BarBeats)) < 1e-6;
            double left = (beat - firstBeat) * beatWidth;
            canvas.Line(left, isBarStart ? 0.0 : HeaderHeight, left, Height, isBarStart ? 0xFF465064 : 0xFF232833, 1.0);
        }

        foreach ((double beat, string name) in Chords)
        {
            for (int cycle = IsLooping ? (int)Math.Floor(firstBeat / LengthBeats) : 0; cycle <= (IsLooping ? (int)Math.Floor(lastBeat / LengthBeats) : 0); cycle++)
            {
                double left = ((cycle * LengthBeats) + beat - firstBeat) * beatWidth;
                if (left > -40.0 && left < Width)
                {
                    canvas.Text(name, left + 6.0, HeaderHeight / 2.0, 12.0, 0xFFB4BCCA, RondoTextAlignment.Start, true);
                }
            }
        }
    }

    private void drawNote(IRondoCanvas canvas, RondoNote note, double left, double top, double width, double height, bool isSounding, bool isPast)
    {
        double shownWidth = Math.Max(4.0, width - 1.5);
        if (!note.Sounds)
        {
            canvas.DashedBox(left, top, shownWidth, height, 2.5, RondoColors.WithOpacity(0xFF97A1B2, isPast ? 0.25 : 0.7));
            return;
        }

        uint baseColor = IsDrums ? RondoColors.ForRing(RondoRingKind.Drum, note.RingIndex) : RondoColors.Accent;
        double opacity = isPast ? 0.3 : 0.4 + (0.6 * note.Velocity);
        if (isSounding)
        {
            canvas.Glow(left + (shownWidth / 2.0), top + (height / 2.0), 16.0 + (shownWidth * 0.3), RondoColors.WithOpacity(baseColor, 0.4));
        }

        uint color = isSounding ? RondoColors.White : RondoColors.WithOpacity(baseColor, opacity);
        double partWidth = shownWidth / note.Repeats;
        for (int repeatIndex = 0; repeatIndex < note.Repeats; repeatIndex++)
        {
            canvas.Box(left + (repeatIndex * partWidth), top, Math.Max(2.5, partWidth - (note.Repeats > 1 ? 1.5 : 0.0)), height, 2.5, color);
        }
    }

    private (int Lowest, int Highest) pitchRange()
    {
        if (Notes.Count == 0)
        {
            return (59, 61);
        }

        int lowest = int.MaxValue;
        int highest = int.MinValue;
        for (int noteIndex = 0; noteIndex < Notes.Count; noteIndex++)
        {
            lowest = Math.Min(lowest, Notes[noteIndex].NoteNumber);
            highest = Math.Max(highest, Notes[noteIndex].NoteNumber);
        }

        // Mindestens eine Oktave, damit wenige Töne nicht über die ganze Höhe springen.
        int missing = Math.Max(0, 12 - (highest - lowest));
        return (lowest - (missing / 2), highest + (missing - (missing / 2)));
    }

    private int firstVisible(double beat)
    {
        int low = 0;
        int high = Notes.Count;
        while (low < high)
        {
            int middle = (low + high) >> 1;
            if (Notes[middle].StartBeat < beat)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}

/// <summary>Zeichnet ein Muster als kleines Bild (Variationen, Stammbaum).</summary>
public static class RondoThumbnail
{
    private const double FullTurn = Math.PI * 2.0;

    /// <summary>Zeichnet das Muster in ein Quadrat.</summary>
    public static void Draw(IRondoCanvas canvas, RondoPattern pattern, double size)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(pattern);
        double center = size / 2.0;
        if (pattern.IsDrums)
        {
            for (int ringIndex = 0; ringIndex < pattern.Rings.Count; ringIndex++)
            {
                double radius = size * (0.43 - (ringIndex * 0.36 / Math.Max(3, pattern.Rings.Count)));
                drawHits(canvas, pattern.Rings[ringIndex], RondoColors.ForRing(RondoRingKind.Drum, ringIndex), center, radius, size * 0.028);
            }

            return;
        }

        if (pattern.Ring(RondoRingKind.Pitch) is RondoRing pitchRing)
        {
            int count = pitchRing.ActiveStepCount;
            Span<(double Left, double Top)> shape = stackalloc (double, double)[RondoRing.MaximumStepCount];
            for (int stepIndex = 0; stepIndex < count; stepIndex++)
            {
                double angle = (stepIndex / (double)count * FullTurn) - (FullTurn / 4.0);
                double radius = size * (0.08 + (0.24 * pitchRing.StepAt(stepIndex).Value));
                shape[stepIndex] = (center + (Math.Cos(angle) * radius), center + (Math.Sin(angle) * radius));
            }

            uint color = RondoColors.ForRing(RondoRingKind.Pitch, 0);
            canvas.Path(shape[..count], true, color, 1.6, RondoColors.WithOpacity(color, 0.2));
        }

        if (pattern.Ring(RondoRingKind.Rhythm) is RondoRing rhythmRing)
        {
            drawHits(canvas, rhythmRing, RondoColors.ForRing(RondoRingKind.Rhythm, 0), center, size * 0.42, size * 0.036);
        }
    }

    private static void drawHits(IRondoCanvas canvas, RondoRing ring, uint color, double center, double radius, double dotRadius)
    {
        int count = ring.ActiveStepCount;
        for (int stepIndex = 0; stepIndex < count; stepIndex++)
        {
            RondoStep step = ring.StepAt(stepIndex);
            double angle = (stepIndex / (double)count * FullTurn) - (FullTurn / 4.0);
            canvas.Disc(center + (Math.Cos(angle) * radius), center + (Math.Sin(angle) * radius), step.IsOn ? dotRadius : dotRadius * 0.45, step.IsOn ? RondoColors.WithOpacity(color, 0.5 + (0.5 * step.Value)) : 0xFF4A5160);
        }
    }
}
