using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>
/// Grundlage der sachlichen Stile: ruhiger Grund, spiegelnder Boden und nur Linien, Kurven und Flächen, die der Klang oder
/// die Noten bestimmen.
/// </summary>
public abstract class GraphStyle : VisualStyle
{
    private const int LastBand = SoundFrame.BandCount - 1;

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#05080f", "#142238", "#7fd4ff", "#3f7fe0", "#b9c7ff", "#ffb36b", "#e8f2ff");

    /// <summary>Höhe, in der sich das Bild spiegelt.</summary>
    protected abstract float FloorY { get; }

    /// <summary>Wie stark der Boden das Spiegelbild gleich unter der Kante schluckt (0 = gar nicht).</summary>
    protected virtual float FloorVeil => 0.35f;

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        float floorHeight = Height - FloorY;
        painter.Gradient(0f, 0f, Width, FloorY, colors.Dark, Mix(colors.Dark, colors.Middle, 0.75f));
        painter.Gradient(0f, FloorY, Width, floorHeight, Mix(colors.Dark, colors.Middle, 0.45f), colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(960f, FloorY, 1_100f, colors.Of(1), 0.1f + (0.14f * scene.Sound.Level));
        painter.IsAdditive = false;

        // Erst das Spiegelbild, darüber der Boden, dann die Figur selbst.
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, FloorY, Width, Height));
        canvas.Translate(0f, 2f * FloorY);
        canvas.Scale(1f, -1f);
        DrawFigure(painter, scene);
        canvas.Restore();
        painter.Gradient(0f, FloorY, Width, floorHeight, Fade(Mix(colors.Dark, colors.Middle, 0.3f), FloorVeil), Fade(colors.Dark, 0.97f));
        DrawFigure(painter, scene);
    }

    /// <summary>Zeichnet die Figur; wird je Bild zweimal aufgerufen (Spiegelbild und Figur).</summary>
    protected abstract void DrawFigure(VisualPainter painter, VisualScene scene);

    /// <summary>Farbe auf dem Verlauf durch alle fünf Leuchtfarben (0 … 1).</summary>
    protected static SKColor Shade(VisualScene scene, float share)
    {
        ArgumentNullException.ThrowIfNull(scene);
        float place = Math.Clamp(share, 0f, 1f) * 3.999f;
        int first = (int)place;
        return Mix(scene.Colors.Of(first), scene.Colors.Of(first + 1), place - first);
    }

    /// <summary>Ausschlag zwischen zwei Bändern, weich verbunden.</summary>
    protected static float LevelAt(ReadOnlySpan<float> bands, float place)
    {
        float limited = Math.Clamp(place, 0f, LastBand - 0.001f);
        int band = (int)limited;
        float share = limited - band;
        return Between(bands[band], bands[band + 1], share * share * (3f - (2f * share)));
    }

    /// <summary>Leuchtende Linie.</summary>
    protected static void GlowingLine(VisualPainter painter, ReadOnlySpan<SKPoint> points, SKColor color, float thickness, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(painter);
        painter.IsAdditive = true;
        painter.Polyline(points, Fade(color, 0.13f * opacity), thickness * 7f);
        painter.Polyline(points, Fade(color, 0.28f * opacity), thickness * 3f);
        painter.IsAdditive = false;
        painter.Polyline(points, Fade(Mix(color, SKColors.White, 0.35f), opacity), thickness);
    }
}
