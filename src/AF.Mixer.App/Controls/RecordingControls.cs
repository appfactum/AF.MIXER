using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Linien-Symbole des Aufnahme-Fensters (16 × 16, Strich 1,6, runde Enden – wie im Entwurf A). Gezeichnet mit
/// <see cref="System.Windows.Shapes.Path"/> in einer Viewbox, damit Größe und Strichstärke wie im Entwurf mitwachsen.
/// </summary>
public static class RecordingIconGeometries
{
    private static readonly Dictionary<string, string> PathData = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mic"] = "M8,1.5 h0 a2.5,2.5 0 0 1 2.5,2.5 v3.5 a2.5,2.5 0 0 1 -2.5,2.5 h-0 a2.5,2.5 0 0 1 -2.5,-2.5 v-3.5 a2.5,2.5 0 0 1 2.5,-2.5 z M 3 7.5 a 5 5 0 0 0 10 0 M 8 12.5 v 2.5 M 5.5 15 h 5",
        ["webcam"] = "M3,7 a5,5 0 1 0 10,0 a5,5 0 1 0 -10,0 z M6,7 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0 z M 4.5 15 h 7 M 8 12 v 3",
        ["headset"] = "M 2.5 10 V 8 a 5.5 5.5 0 0 1 11 0 v 2 M2.5,9 h1 a1,1 0 0 1 1,1 v3 a1,1 0 0 1 -1,1 h-1 a1,1 0 0 1 -1,-1 v-3 a1,1 0 0 1 1,-1 z M12.5,9 h1 a1,1 0 0 1 1,1 v3 a1,1 0 0 1 -1,1 h-1 a1,1 0 0 1 -1,-1 v-3 a1,1 0 0 1 1,-1 z M 13 14 c 0 1 -1.5 1.5 -4 1.5",
        ["input"] = "M3.5,3.5 h9 a2,2 0 0 1 2,2 v5 a2,2 0 0 1 -2,2 h-9 a2,2 0 0 1 -2,-2 v-5 a2,2 0 0 1 2,-2 z M3.4,8 a1.6,1.6 0 1 0 3.2,0 a1.6,1.6 0 1 0 -3.2,0 z M9.4,8 a1.6,1.6 0 1 0 3.2,0 a1.6,1.6 0 1 0 -3.2,0 z",
        ["disc"] = "M1.5,8 a6.5,6.5 0 1 0 13,0 a6.5,6.5 0 1 0 -13,0 z M6.2,8 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 z M 8 3.5 a 4.5 4.5 0 0 1 4.5 4.5",
        ["app"] = "M3.5,2.5 h9 a2,2 0 0 1 2,2 v7 a2,2 0 0 1 -2,2 h-9 a2,2 0 0 1 -2,-2 v-7 a2,2 0 0 1 2,-2 z M 1.5 5.5 h 13 M 3.5 4 h .01 M 5.5 4 h .01",
        ["speaker"] = "M 2 6 h 2.5 L 8 3 v 10 L 4.5 10 H 2 z M 10.5 5.5 a 3.5 3.5 0 0 1 0 5 M 12.5 3.5 a 6.5 6.5 0 0 1 0 9",
        ["lock"] = "M4.5,7 h7 a1.5,1.5 0 0 1 1.5,1.5 v4.5 a1.5,1.5 0 0 1 -1.5,1.5 h-7 a1.5,1.5 0 0 1 -1.5,-1.5 v-4.5 a1.5,1.5 0 0 1 1.5,-1.5 z M 5 7 V 5 a 3 3 0 0 1 6 0 v 2",
        ["check"] = "M 3 8.5 l 3 3 7 -7",
        ["close"] = "M 4 4 l 8 8 M 12 4 l -8 8",
        ["globe"] = "M1.5,8 a6.5,6.5 0 1 0 13,0 a6.5,6.5 0 1 0 -13,0 z M 1.5 8 h 13 M 8 1.5 c 2 2 2.8 4.2 2.8 6.5 S 10 12.5 8 14.5 M 8 1.5 C 6 3.5 5.2 5.7 5.2 8 S 6 12.5 8 14.5",
        ["note"] = "M 6 12.5 V 3 l 7 -1.5 v 9 M2.7,12.5 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 z M9.7,10.5 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 z",
        ["people"] = "M3.2,5.5 a2.3,2.3 0 1 0 4.6,0 a2.3,2.3 0 1 0 -4.6,0 z M9.1,6 a1.9,1.9 0 1 0 3.8,0 a1.9,1.9 0 1 0 -3.8,0 z M 1.5 13.5 c .6 -2.6 2.2 -4 4 -4 s 3.4 1.4 4 4 M 10 9.6 c 1.9 0 3.6 1.2 4.3 3.4",
        ["film"] = "M3,3 h10 a1.5,1.5 0 0 1 1.5,1.5 v7 a1.5,1.5 0 0 1 -1.5,1.5 h-10 a1.5,1.5 0 0 1 -1.5,-1.5 v-7 a1.5,1.5 0 0 1 1.5,-1.5 z M 4.5 3 v 10 M 11.5 3 v 10 M 1.5 6 h 3 M 1.5 10 h 3 M 11.5 6 h 3 M 11.5 10 h 3",
        ["monitor"] = "M3,2.5 h10 a1.5,1.5 0 0 1 1.5,1.5 v5.5 a1.5,1.5 0 0 1 -1.5,1.5 h-10 a1.5,1.5 0 0 1 -1.5,-1.5 v-5.5 a1.5,1.5 0 0 1 1.5,-1.5 z M 5.5 14 h 5 M 8 11 v 3",
        ["play"] = "M 5 3.5 v 9 l 7 -4.5 z",
        ["info"] = "M1.5,8 a6.5,6.5 0 1 0 13,0 a6.5,6.5 0 1 0 -13,0 z M 8 7.2 v 4 M 8 4.8 h .01",
        ["search"] = "M2.5,7 a4.5,4.5 0 1 0 9,0 a4.5,4.5 0 1 0 -9,0 z M 10.5 10.5 l 3.5 3.5",
        ["arrow"] = "M 2 8 h 11 M 9.5 4.5 L 13 8 l -3.5 3.5",
        ["warn"] = "M 8 2 l 6.5 11.5 h -13 z M 8 6.5 v 3.2 M 8 11.6 h .01",
        ["dot"] = "M4,8 a4,4 0 1 0 8,0 a4,4 0 1 0 -8,0 z",
    };

    private static readonly Dictionary<string, Geometry> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Namen aller Symbole.</summary>
    public static IReadOnlyCollection<string> Names => PathData.Keys;

    /// <summary>Symbol zu einem Namen („mic“, „lock“ …) oder zu einer <see cref="RecordingIcon"/>; null, wenn unbekannt.</summary>
    public static Geometry? Get(object? key)
    {
        string? name = key switch
        {
            RecordingIcon icon => NameOf(icon),
            string text when text.Length > 0 => text,
            _ => null,
        };
        if (name is null || !PathData.TryGetValue(name, out string? data))
        {
            return null;
        }

        if (!Cache.TryGetValue(name, out Geometry? geometry))
        {
            geometry = Geometry.Parse(data);
            geometry.Freeze();
            Cache[name] = geometry;
        }

        return geometry;
    }

    /// <summary>Name des Symbols einer Quelle.</summary>
    public static string NameOf(RecordingIcon icon) => icon switch
    {
        RecordingIcon.Microphone => "mic",
        RecordingIcon.Webcam => "webcam",
        RecordingIcon.Headset => "headset",
        RecordingIcon.Disc => "disc",
        RecordingIcon.Application => "app",
        RecordingIcon.Speaker => "speaker",
        RecordingIcon.Monitor => "monitor",
        RecordingIcon.Globe => "globe",
        RecordingIcon.Note => "note",
        RecordingIcon.People => "people",
        RecordingIcon.Film => "film",
        _ => "input",
    };
}

/// <summary>
/// Pegel des Aufnahme-Fensters (Entwurf A): eingelassene Bahn mit Rand, Verlauf grün bis −12 dBFS (80 %), gelb bis
/// −3 dBFS (95 %), rot darüber; der Verlauf liegt über die ganze Breite und wird nur bis zum Wert gezeigt. Wahlweise
/// mit gehaltener Spitze als heller Strich.
/// </summary>
public sealed class RecordingMeterBar : FrameworkElement
{
    /// <summary>Wert 0 … 1.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gehaltene Spitze 0 … 1; NaN = keine.</summary>
    public static readonly DependencyProperty HoldValueProperty = DependencyProperty.Register(
        nameof(HoldValue), typeof(double), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fläche der Bahn.</summary>
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Rand der Bahn.</summary>
    public static readonly DependencyProperty EdgeBrushProperty = DependencyProperty.Register(
        nameof(EdgeBrush), typeof(Brush), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des grünen Bereichs.</summary>
    public static readonly DependencyProperty SafeBrushProperty = DependencyProperty.Register(
        nameof(SafeBrush), typeof(SolidColorBrush), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(Brushes.Green, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des gelben Bereichs.</summary>
    public static readonly DependencyProperty HotBrushProperty = DependencyProperty.Register(
        nameof(HotBrush), typeof(SolidColorBrush), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des roten Bereichs.</summary>
    public static readonly DependencyProperty ClipBrushProperty = DependencyProperty.Register(
        nameof(ClipBrush), typeof(SolidColorBrush), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Spitze.</summary>
    public static readonly DependencyProperty MarkBrushProperty = DependencyProperty.Register(
        nameof(MarkBrush), typeof(Brush), typeof(RecordingMeterBar), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Wert 0 … 1.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gehaltene Spitze 0 … 1; NaN = keine.</summary>
    public double HoldValue
    {
        get => (double)GetValue(HoldValueProperty);
        set => SetValue(HoldValueProperty, value);
    }

    /// <summary>Fläche der Bahn.</summary>
    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Rand der Bahn.</summary>
    public Brush EdgeBrush
    {
        get => (Brush)GetValue(EdgeBrushProperty);
        set => SetValue(EdgeBrushProperty, value);
    }

    /// <summary>Farbe des grünen Bereichs.</summary>
    public SolidColorBrush SafeBrush
    {
        get => (SolidColorBrush)GetValue(SafeBrushProperty);
        set => SetValue(SafeBrushProperty, value);
    }

    /// <summary>Farbe des gelben Bereichs.</summary>
    public SolidColorBrush HotBrush
    {
        get => (SolidColorBrush)GetValue(HotBrushProperty);
        set => SetValue(HotBrushProperty, value);
    }

    /// <summary>Farbe des roten Bereichs.</summary>
    public SolidColorBrush ClipBrush
    {
        get => (SolidColorBrush)GetValue(ClipBrushProperty);
        set => SetValue(ClipBrushProperty, value);
    }

    /// <summary>Farbe der Spitze.</summary>
    public Brush MarkBrush
    {
        get => (Brush)GetValue(MarkBrushProperty);
        set => SetValue(MarkBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 2 || height <= 2)
        {
            return;
        }

        // LED-Kette wie jede Pegelanzeige des Programms (LedMeter): Segmente mit Lücke, die gehaltene Spitze als einzelnes Segment.
        const double SegmentLength = 4.0;
        const double Gap = 1.0;
        int count = LedMeter.SegmentCount(width, SegmentLength, Gap);
        int lit = LedMeter.LitCount(Value, count);
        double hold = HoldValue;
        int holdIndex = double.IsNaN(hold) || hold <= 0.005 ? -1 : LedMeter.LitCount(hold, count) - 1;
        Brush off = TryFindResource("Brush.Meter.Off") as Brush ?? TrackBrush;
        for (int index = 0; index < count; index++)
        {
            double position = (index + 0.5) / count;
            Brush brush = index == holdIndex && index >= lit
                ? MarkBrush
                : index < lit ? (position >= 0.95 ? ClipBrush : position >= 0.8 ? HotBrush : SafeBrush) : off;
            drawingContext.DrawRoundedRectangle(brush, null, new Rect(index * (SegmentLength + Gap), 0, SegmentLength, height), 0.8, 0.8);
        }
    }
}

/// <summary>Ein Linien-Symbol des Aufnahme-Fensters in der Größe des Elements (Strich wächst mit, wie im Entwurf).</summary>
public sealed class RecordingIconView : FrameworkElement
{
    /// <summary>Symbol: <see cref="RecordingIcon"/> oder Name („lock“, „check“ …).</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(object), typeof(RecordingIconView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Strichs.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(RecordingIconView), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Symbol: <see cref="RecordingIcon"/> oder Name.</summary>
    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Farbe des Strichs.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (RecordingIconGeometries.Get(Icon) is not Geometry geometry || ActualWidth <= 0)
        {
            return;
        }

        double scale = Math.Min(ActualWidth, ActualHeight) / 16.0;
        Pen pen = new(Stroke, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        drawingContext.PushTransform(new ScaleTransform(scale, scale));
        drawingContext.DrawGeometry(null, pen, geometry);
        drawingContext.Pop();
    }
}

/// <summary>
/// Hinweis-Chip (Entwurf A): Pille 20 px hoch, Hinterlegung, Schrift und feiner Rand im Ton des Hinweises, wahlweise
/// mit Symbol. Die Farben kommen als Ressourcen-Verweis, damit sie beim Wechsel Hell/Dunkel mitgehen.
/// </summary>
public sealed class RecordingChip : System.Windows.Controls.Control
{
    /// <summary>Text.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(RecordingChip), new PropertyMetadata(string.Empty));

    /// <summary>Ton.</summary>
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(
        nameof(Tone), typeof(RecordingTone), typeof(RecordingChip), new PropertyMetadata(RecordingTone.Neutral, (chip, _) => ((RecordingChip)chip).ApplyTone()));

    /// <summary>Symbolname (leer = keins).</summary>
    public static readonly DependencyProperty IconNameProperty = DependencyProperty.Register(
        nameof(IconName), typeof(string), typeof(RecordingChip), new PropertyMetadata(string.Empty));

    /// <summary>Hinterlegung (aus dem Ton).</summary>
    public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
        nameof(FillBrush), typeof(Brush), typeof(RecordingChip), new PropertyMetadata(null));

    /// <summary>Schrift (aus dem Ton).</summary>
    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush), typeof(Brush), typeof(RecordingChip), new PropertyMetadata(null));

    /// <summary>Rand (aus dem Ton).</summary>
    public static readonly DependencyProperty EdgeBrushProperty = DependencyProperty.Register(
        nameof(EdgeBrush), typeof(Brush), typeof(RecordingChip), new PropertyMetadata(null));

    /// <summary>Deckkraft des Rands (farbige Töne: zarter Rand in der Schriftfarbe).</summary>
    public static readonly DependencyProperty EdgeOpacityProperty = DependencyProperty.Register(
        nameof(EdgeOpacity), typeof(double), typeof(RecordingChip), new PropertyMetadata(1.0));

    /// <summary>Erzeugt den Chip.</summary>
    public RecordingChip() => ApplyTone();

    /// <summary>Text.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Ton.</summary>
    public RecordingTone Tone
    {
        get => (RecordingTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    /// <summary>Symbolname.</summary>
    public string IconName
    {
        get => (string)GetValue(IconNameProperty);
        set => SetValue(IconNameProperty, value);
    }

    /// <summary>Hinterlegung.</summary>
    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Schrift.</summary>
    public Brush? TextBrush
    {
        get => (Brush?)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Rand.</summary>
    public Brush? EdgeBrush
    {
        get => (Brush?)GetValue(EdgeBrushProperty);
        set => SetValue(EdgeBrushProperty, value);
    }

    /// <summary>Deckkraft des Rands.</summary>
    public double EdgeOpacity
    {
        get => (double)GetValue(EdgeOpacityProperty);
        set => SetValue(EdgeOpacityProperty, value);
    }

    private void ApplyTone()
    {
        (string fill, string text) = Tone switch
        {
            RecordingTone.Ok => ("Brush.Status.Ok.Soft", "Brush.Status.Ok.Text"),
            RecordingTone.Warn => ("Brush.Status.Warn.Soft", "Brush.Status.Warn.Text"),
            RecordingTone.Accent => ("Brush.Accent.Soft", "Brush.Accent.Text"),
            RecordingTone.Error => ("Brush.Status.Error.Soft", "Brush.Status.Error.Text"),
            _ => ("Brush.Surface.Raised", "Brush.Text.Secondary"),
        };
        SetResourceReference(FillBrushProperty, fill);
        SetResourceReference(TextBrushProperty, text);
        SetResourceReference(EdgeBrushProperty, Tone == RecordingTone.Neutral ? "Brush.Border" : text);
        EdgeOpacity = Tone == RecordingTone.Neutral ? 1.0 : 0.3;
    }
}
