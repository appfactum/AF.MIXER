using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Pegelanzeige als LED-Kette (Design „Atelier“): kurze Segmente mit Lücke, grün, im oberen Bereich gelb und ganz oben
/// rot; unbeleuchtete Segmente bleiben sichtbar. Die eine Pegelanzeige des Programms – Spurköpfe, Kanalzüge, Summe,
/// Eingang, Aufnahme und Auslastung verwenden sie alle (über den Stil ProgressBar.Meter oder direkt).
/// </summary>
public sealed class LedMeter : FrameworkElement
{
    /// <summary>Pegel 0 … 1 entlang der Kette.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(LedMeter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gehaltene Spitze 0 … 1 (NaN: keine): ein einzelnes leuchtendes Segment.</summary>
    public static readonly DependencyProperty HoldValueProperty = DependencyProperty.Register(
        nameof(HoldValue), typeof(double), typeof(LedMeter), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Richtung der Kette: waagerecht von links, senkrecht von unten.</summary>
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(
        nameof(Orientation), typeof(Orientation), typeof(LedMeter), new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Stelle 0 … 1, ab der die Segmente gelb sind.</summary>
    public static readonly DependencyProperty HotStartProperty = DependencyProperty.Register(
        nameof(HotStart), typeof(double), typeof(LedMeter), new FrameworkPropertyMetadata(0.72, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Stelle 0 … 1, ab der die Segmente rot sind.</summary>
    public static readonly DependencyProperty ClipStartProperty = DependencyProperty.Register(
        nameof(ClipStart), typeof(double), typeof(LedMeter), new FrameworkPropertyMetadata(0.86, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Länge eines Segments in Pixeln.</summary>
    public static readonly DependencyProperty SegmentLengthProperty = DependencyProperty.Register(
        nameof(SegmentLength), typeof(double), typeof(LedMeter), new FrameworkPropertyMetadata(3.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Lücke zwischen zwei Segmenten in Pixeln.</summary>
    public static readonly DependencyProperty SegmentGapProperty = DependencyProperty.Register(
        nameof(SegmentGap), typeof(double), typeof(LedMeter), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Eine Farbe für alle leuchtenden Segmente (null: grün/gelb/rot nach der Stelle) – für Anzeigen ohne Übersteuerung.</summary>
    public static readonly DependencyProperty LitBrushProperty = DependencyProperty.Register(
        nameof(LitBrush), typeof(Brush), typeof(LedMeter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Segmente im sicheren Bereich.</summary>
    public static readonly DependencyProperty SafeBrushProperty = RegisterBrush(nameof(SafeBrush), Brushes.LimeGreen);

    /// <summary>Farbe der Segmente kurz vor der Übersteuerung.</summary>
    public static readonly DependencyProperty HotBrushProperty = RegisterBrush(nameof(HotBrush), Brushes.Gold);

    /// <summary>Farbe der Segmente in der Übersteuerung.</summary>
    public static readonly DependencyProperty ClipBrushProperty = RegisterBrush(nameof(ClipBrush), Brushes.Red);

    /// <summary>Farbe der unbeleuchteten Segmente.</summary>
    public static readonly DependencyProperty OffBrushProperty = RegisterBrush(nameof(OffBrush), Brushes.DimGray);

    /// <summary>Erzeugt die Anzeige mit den Farben des Themas.</summary>
    public LedMeter()
    {
        SetResourceReference(SafeBrushProperty, "Brush.Meter.Safe");
        SetResourceReference(HotBrushProperty, "Brush.Meter.Hot");
        SetResourceReference(ClipBrushProperty, "Brush.Meter.Clip");
        SetResourceReference(OffBrushProperty, "Brush.Meter.Off");
        SnapsToDevicePixels = true;
        IsHitTestVisible = false;
    }

    /// <summary>Pegel 0 … 1.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gehaltene Spitze 0 … 1 (NaN: keine).</summary>
    public double HoldValue
    {
        get => (double)GetValue(HoldValueProperty);
        set => SetValue(HoldValueProperty, value);
    }

    /// <summary>Richtung der Kette.</summary>
    public Orientation Orientation
    {
        get => (Orientation)GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    /// <summary>Beginn des gelben Bereichs.</summary>
    public double HotStart
    {
        get => (double)GetValue(HotStartProperty);
        set => SetValue(HotStartProperty, value);
    }

    /// <summary>Beginn des roten Bereichs.</summary>
    public double ClipStart
    {
        get => (double)GetValue(ClipStartProperty);
        set => SetValue(ClipStartProperty, value);
    }

    /// <summary>Länge eines Segments.</summary>
    public double SegmentLength
    {
        get => (double)GetValue(SegmentLengthProperty);
        set => SetValue(SegmentLengthProperty, value);
    }

    /// <summary>Lücke zwischen Segmenten.</summary>
    public double SegmentGap
    {
        get => (double)GetValue(SegmentGapProperty);
        set => SetValue(SegmentGapProperty, value);
    }

    /// <summary>Eine Farbe für alle leuchtenden Segmente (null: nach der Stelle).</summary>
    public Brush? LitBrush
    {
        get => (Brush?)GetValue(LitBrushProperty);
        set => SetValue(LitBrushProperty, value);
    }

    /// <summary>Farbe im sicheren Bereich.</summary>
    public Brush SafeBrush
    {
        get => (Brush)GetValue(SafeBrushProperty);
        set => SetValue(SafeBrushProperty, value);
    }

    /// <summary>Farbe kurz vor der Übersteuerung.</summary>
    public Brush HotBrush
    {
        get => (Brush)GetValue(HotBrushProperty);
        set => SetValue(HotBrushProperty, value);
    }

    /// <summary>Farbe in der Übersteuerung.</summary>
    public Brush ClipBrush
    {
        get => (Brush)GetValue(ClipBrushProperty);
        set => SetValue(ClipBrushProperty, value);
    }

    /// <summary>Farbe der unbeleuchteten Segmente.</summary>
    public Brush OffBrush
    {
        get => (Brush)GetValue(OffBrushProperty);
        set => SetValue(OffBrushProperty, value);
    }

    /// <summary>Anzahl der Segmente, die in eine Länge passen (mindestens eines).</summary>
    public static int SegmentCount(double length, double segmentLength, double gap)
    {
        double pitch = Math.Max(1.0, segmentLength) + Math.Max(0.0, gap);
        return Math.Max(1, (int)Math.Floor((length + Math.Max(0.0, gap)) / pitch));
    }

    /// <summary>Anzahl der leuchtenden Segmente für einen Pegel: Ein Segment leuchtet, sobald der Pegel seinen Anfang überschreitet.</summary>
    public static int LitCount(double value, int segmentCount)
    {
        double level = double.IsNaN(value) ? 0.0 : Math.Clamp(value, 0.0, 1.0);
        return level <= 0.0 ? 0 : Math.Min(segmentCount, (int)Math.Ceiling((level * segmentCount) - 1e-9));
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        bool isVertical = Orientation == Orientation.Vertical;
        double length = isVertical ? ActualHeight : ActualWidth;
        double thickness = isVertical ? ActualWidth : ActualHeight;
        if (length < 1 || thickness < 1)
        {
            return;
        }

        double segmentLength = Math.Max(1.0, SegmentLength);
        double gap = Math.Max(0.0, SegmentGap);
        int count = SegmentCount(length, segmentLength, gap);
        int lit = LitCount(Value, count);
        int hold = double.IsNaN(HoldValue) || HoldValue <= 0.005 ? -1 : Math.Min(count, LitCount(HoldValue, count)) - 1;
        double radius = Math.Min(0.8, Math.Min(segmentLength, thickness) / 2.0);
        Brush? single = LitBrush;
        for (int index = 0; index < count; index++)
        {
            double position = (index + 0.5) / count;
            Brush brush = index < lit || index == hold
                ? single ?? (position >= ClipStart ? ClipBrush : position >= HotStart ? HotBrush : SafeBrush)
                : OffBrush;
            double offset = index * (segmentLength + gap);
            Rect segment = isVertical
                ? new Rect(0, length - offset - segmentLength, thickness, segmentLength)
                : new Rect(offset, 0, segmentLength, thickness);
            drawingContext.DrawRoundedRectangle(brush, null, segment, radius, radius);
        }
    }

    private static DependencyProperty RegisterBrush(string name, Brush defaultValue)
        => DependencyProperty.Register(name, typeof(Brush), typeof(LedMeter), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
