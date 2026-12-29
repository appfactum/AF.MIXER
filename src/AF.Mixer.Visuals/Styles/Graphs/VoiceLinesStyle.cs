using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>
/// Stimmenlinien: Jede Spur ist eine Kurve durch ihre höchsten Töne und zieht an der Abspiellinie vorbei. Songs nur aus
/// Aufnahmen zeigen stattdessen den Verlauf von Bass, Mitten und Höhen.
/// </summary>
public sealed class VoiceLinesStyle : GraphStyle
{
    private const float PlayheadX = 760f;
    private const float PixelsPerSecond = 230f;
    private const float LowestY = 700f;
    private const float FullHeight = 520f;
    private const float GridTop = 130f;
    private const double PastSeconds = 4.6;
    private const double ComingSeconds = 6.4;

    /// <inheritdoc />
    public override string Identifier => "voices";

    /// <inheritdoc />
    protected override float FloorY => 765f;

    /// <inheritdoc />
    protected override float FloorVeil => 0.38f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawGrid(painter, scene);
        if (scene.Song.PartCount == 0)
        {
            drawLevels(painter, scene);
        }

        List<VisualNote> tops = [];
        for (int part = 0; part < scene.Song.PartCount; part++)
        {
            collectTops(scene, part, tops);
            drawVoice(painter, scene, part, tops);
        }

        painter.Line(PlayheadX, GridTop - 10f, PlayheadX, FloorY, Fade(SKColors.White, 0.7f), 2f);
    }

    private void drawGrid(VisualPainter painter, VisualScene scene)
    {
        for (int row = 0; row < 9; row++)
        {
            float y = LowestY - (row * (FullHeight / 8f));
            painter.Line(0f, y, Width, y, Fade(SKColors.White, 0.06f), 1.5f);
        }

        double firstBeat = Math.Max(0.0, Math.Ceiling(scene.Song.BeatAt(scene.Time - PastSeconds)));
        double lastBeat = Math.Min(firstBeat + 64.0, scene.Song.BeatAt(scene.Time + ComingSeconds));
        for (double beat = firstBeat; beat <= lastBeat; beat++)
        {
            float x = xOf(scene, scene.Song.TimeAt(beat));
            painter.Line(x, GridTop, x, FloorY, Fade(SKColors.White, beat % 4.0 == 0.0 ? 0.16f : 0.05f), 1.5f);
        }
    }

    // Bei Akkorden zählt der höchste Ton: Ihn hört man als Linie.
    private static void collectTops(VisualScene scene, int part, List<VisualNote> tops)
    {
        const double ChordSeconds = 0.03;
        tops.Clear();
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - PastSeconds - 4.0, scene.Time + ComingSeconds))
        {
            if (note.Part != part)
            {
                continue;
            }

            if (tops.Count > 0 && note.Time - tops[^1].Time < ChordSeconds)
            {
                if (note.Pitch > tops[^1].Pitch)
                {
                    tops[^1] = note;
                }

                continue;
            }

            tops.Add(note);
        }
    }

    private static void drawVoice(VisualPainter painter, VisualScene scene, int part, List<VisualNote> tops)
    {
        if (tops.Count == 0)
        {
            return;
        }

        SKColor color = scene.Colors.Of(part);
        float pulse = scene.Song.PartPulse(part, scene.Time, 0.4);
        painter.IsAdditive = true;
        painter.Outline(build, Fade(color, 0.1f + (0.14f * pulse)), 24f);
        painter.IsAdditive = false;
        painter.Outline(build, Fade(Mix(color, SKColors.White, 0.25f), 0.95f), 4.5f);
        foreach (VisualNote note in tops)
        {
            if (scene.Time < note.Time || scene.Time > note.End + 0.25)
            {
                continue;
            }

            float light = scene.Time < note.End ? 1f : 1f - (float)((scene.Time - note.End) / 0.25);
            float y = yOf(scene, note);
            painter.IsAdditive = true;
            painter.Glow(PlayheadX, y, 80f, color, 0.55f * light);
            painter.IsAdditive = false;
            painter.Disc(PlayheadX, y, 11f, Fade(Mix(color, SKColors.White, 0.7f), light));
        }

        void build(SKPathBuilder path)
        {
            SKPoint previous = default;
            for (int index = 0; index < tops.Count; index++)
            {
                VisualNote note = tops[index];
                double next = index + 1 < tops.Count ? tops[index + 1].Time : double.MaxValue;
                SKPoint start = new(xOf(scene, note.Time), yOf(scene, note));

                // Der Ton steht, solange er klingt; das letzte Fünftel gehört dem Übergang zum nächsten.
                float end = xOf(scene, note.Time + (Math.Min(note.Length, next - note.Time) * 0.8));
                if (index == 0)
                {
                    path.MoveTo(start);
                }
                else
                {
                    float middle = (previous.X + start.X) / 2f;
                    path.CubicTo(middle, previous.Y, middle, start.Y, start.X, start.Y);
                }

                path.LineTo(end, start.Y);
                previous = new SKPoint(end, start.Y);
            }
        }
    }

    private static void drawLevels(VisualPainter painter, VisualScene scene)
    {
        const int PointCount = 101;
        ReadOnlySpan<float> places = [4f, 24f, 46f];
        Span<SKPoint> line = stackalloc SKPoint[PointCount];
        for (int level = 0; level < places.Length; level++)
        {
            for (int point = 0; point < PointCount; point++)
            {
                double age = (PointCount - 1 - point) / (double)(PointCount - 1) * (PlayheadX / PixelsPerSecond);
                float value = LevelAt(scene.History.At(scene.History.Clock - age), places[level]);
                line[point] = new SKPoint(PlayheadX - (float)(age * PixelsPerSecond), LowestY - (level * 175f) - (value * 165f));
            }

            GlowingLine(painter, line, scene.Colors.Of(level), 4f);
            painter.Disc(PlayheadX, line[^1].Y, 11f, Mix(scene.Colors.Of(level), SKColors.White, 0.7f));
        }
    }

    private static float xOf(VisualScene scene, double time) => PlayheadX + (float)((time - scene.Time) * PixelsPerSecond);

    private static float yOf(VisualScene scene, VisualNote note) => LowestY - (scene.Song.PitchShare(note.Pitch) * FullHeight);
}
