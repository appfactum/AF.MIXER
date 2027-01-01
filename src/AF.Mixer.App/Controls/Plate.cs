using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Design „Atelier“: eine Fläche mit Tiefe – weicher Schatten nach außen, Lichtkante oben und ein leichter Verlauf
/// über dem Inhalt. Verhält sich sonst wie ein <see cref="Border"/> (Stile für Border gelten weiter).
/// Der Schatten wird gezeichnet statt als Effekt gerechnet und nimmt keine Maus an: Der Inhalt bleibt scharf (ClearType) und Pegelanzeigen
/// oder Displays darin kosten beim Neuzeichnen nichts extra.
/// </summary>
public class Plate : Border
{
    /// <summary>Farbe des Schattens (mit Deckkraft); null = kein Schatten.</summary>
    public static readonly DependencyProperty ShadowBrushProperty = DependencyProperty.RegisterAttached(
        "ShadowBrush", typeof(Brush), typeof(Plate), new FrameworkPropertyMetadata(null, OnShadowChanged));

    /// <summary>Weite des Schattens in Pixeln (0 = kein Schatten).</summary>
    public static readonly DependencyProperty ShadowDepthProperty = DependencyProperty.RegisterAttached(
        "ShadowDepth", typeof(double), typeof(Plate), new FrameworkPropertyMetadata(0.0, OnShadowChanged));

    /// <summary>Lichtkante: 1 px oben innerhalb der Fläche, über dem Inhalt; null = keine.</summary>
    public static readonly DependencyProperty HighlightProperty = DependencyProperty.RegisterAttached(
        "Highlight", typeof(Brush), typeof(Plate), new FrameworkPropertyMetadata(null, OnOverlayChanged));

    /// <summary>Verlauf über dem Inhalt (oben heller, unten dunkler); null = keiner.</summary>
    public static readonly DependencyProperty SheenProperty = DependencyProperty.RegisterAttached(
        "Sheen", typeof(Brush), typeof(Plate), new FrameworkPropertyMetadata(null, OnOverlayChanged));

    private readonly Underlay _underlay;
    private readonly Overlay _overlay;

    /// <summary>Erzeugt die Fläche.</summary>
    public Plate()
    {
        _underlay = new Underlay(this);
        _overlay = new Overlay(this);
        AddVisualChild(_underlay);
        AddVisualChild(_overlay);
    }

    /// <inheritdoc />
    protected override int VisualChildrenCount => base.VisualChildrenCount + 2;

    /// <summary>Liest <see cref="ShadowBrushProperty"/>.</summary>
    public static Brush? GetShadowBrush(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (Brush?)element.GetValue(ShadowBrushProperty);
    }

    /// <summary>Setzt <see cref="ShadowBrushProperty"/>.</summary>
    public static void SetShadowBrush(DependencyObject element, Brush? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ShadowBrushProperty, value);
    }

    /// <summary>Liest <see cref="ShadowDepthProperty"/>.</summary>
    public static double GetShadowDepth(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (double)element.GetValue(ShadowDepthProperty);
    }

    /// <summary>Setzt <see cref="ShadowDepthProperty"/>.</summary>
    public static void SetShadowDepth(DependencyObject element, double value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ShadowDepthProperty, value);
    }

    /// <summary>Liest <see cref="HighlightProperty"/>.</summary>
    public static Brush? GetHighlight(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (Brush?)element.GetValue(HighlightProperty);
    }

    /// <summary>Setzt <see cref="HighlightProperty"/>.</summary>
    public static void SetHighlight(DependencyObject element, Brush? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(HighlightProperty, value);
    }

    /// <summary>Liest <see cref="SheenProperty"/>.</summary>
    public static Brush? GetSheen(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (Brush?)element.GetValue(SheenProperty);
    }

    /// <summary>Setzt <see cref="SheenProperty"/>.</summary>
    public static void SetSheen(DependencyObject element, Brush? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(SheenProperty, value);
    }

    /// <summary>
    /// Zeichnet einen weichen Schatten um ein gerundetes Rechteck, wie ihn der Entwurf vorgibt („0 2px 6px …“):
    /// <paramref name="depth"/> ist der Weichzeichner-Radius, die Deckkraft steckt in <paramref name="brush"/>. Der Verlauf
    /// folgt einer Glockenkurve – an der Kante die halbe Deckkraft, nach außen schnell auslaufend –, zusammengesetzt aus
    /// nach außen wachsenden, sehr schwachen Schichten; leicht nach unten versetzt (Licht von oben).
    /// Auch für eigene Zeichnungen (Fader-Kappe) nutzbar.
    /// </summary>
    public static void DrawShadow(DrawingContext drawingContext, Rect bounds, double radius, Brush? brush, double depth)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (brush is not SolidColorBrush solid || depth <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        double sigma = Math.Max(0.5, depth / 2.0);
        double offset = Math.Max(1.0, Math.Round(depth / 3.0));
        Color color = solid.Color;
        double strength = color.A / 255.0 * solid.Opacity;
        int rings = Math.Clamp((int)Math.Ceiling(sigma * 2.4), 2, 16);
        for (int ring = rings; ring >= 1; ring--)
        {
            // Anteil dieser Schicht: was die Glockenkurve zwischen ihrem inneren und äußeren Rand verliert.
            double share = strength * (ShadowFalloff((ring - 1) / sigma) - ShadowFalloff(ring / sigma));
            byte alpha = (byte)Math.Clamp(Math.Round(share * 255.0), 0, 255);
            if (alpha == 0)
            {
                continue;
            }

            SolidColorBrush layerBrush = new(Color.FromArgb(alpha, color.R, color.G, color.B));
            layerBrush.Freeze();
            // Nur der Rand außerhalb der Fläche: Der Schatten liegt so nie über dem Inhalt, gleich in welcher Schicht er gezeichnet wird.
            Rect rect = new(bounds.X - ring, bounds.Y - ring + offset, bounds.Width + (ring * 2.0), bounds.Height + (ring * 2.0));
            CombinedGeometry frame = new(GeometryCombineMode.Exclude, new RectangleGeometry(rect, radius + ring, radius + ring), new RectangleGeometry(bounds, radius, radius));
            frame.Freeze();
            drawingContext.DrawGeometry(layerBrush, null, frame);
        }
    }

    // Rest der Glockenkurve jenseits von x Standardabweichungen (1 − Φ(x)); Näherung nach Abramowitz/Stegun.
    private static double ShadowFalloff(double x)
    {
        double t = 1.0 / (1.0 + (0.2316419 * x));
        double polynomial = t * (0.319381530 + (t * (-0.356563782 + (t * (1.781477937 + (t * (-1.821255978 + (t * 1.330274429))))))));
        return Math.Exp(-x * x / 2.0) / Math.Sqrt(2.0 * Math.PI) * polynomial;
    }

    /// <inheritdoc />
    protected override Visual GetVisualChild(int index) =>
        index == 0 ? _underlay : index == base.VisualChildrenCount + 1 ? _overlay : base.GetVisualChild(index - 1);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        Size size = base.MeasureOverride(constraint);
        if (FreeLayout.GetIsItem(this) && FreeLayout.GetSnapsSizes(this))
        {
            // Kasten in einem Instrument-Fenster: Breite und Höhe sind immer ganze Rasterschritte.
            size = new Size(
                Math.Min(constraint.Width, EditorLayoutViewModel.SnapUp(size.Width)),
                Math.Min(constraint.Height, EditorLayoutViewModel.SnapUp(size.Height)));
        }

        _underlay.Measure(size);
        _overlay.Measure(size);
        return size;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = base.ArrangeOverride(finalSize);
        _underlay.Arrange(new Rect(size));
        _overlay.Arrange(new Rect(size));
        return size;
    }

    private static void OnShadowChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (dependencyObject is Plate plate)
        {
            plate._underlay.InvalidateVisual();
        }
    }

    private static void OnOverlayChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (dependencyObject is Plate plate)
        {
            plate._overlay.InvalidateVisual();
        }
    }

    /// <summary>
    /// Schicht mit dem Schatten. Sie nimmt keine Maus an: Der Schatten ragt über die Fläche hinaus und läge sonst über
    /// Nachbarn – etwa über den Trennern, mit denen man Bereiche in der Größe zieht.
    /// </summary>
    private sealed class Underlay : FrameworkElement
    {
        private readonly Plate _plate;

        public Underlay(Plate plate)
        {
            _plate = plate;
            IsHitTestVisible = false;
            Focusable = false;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            DrawShadow(drawingContext, new Rect(RenderSize), _plate.CornerRadius.TopLeft, GetShadowBrush(_plate), GetShadowDepth(_plate));
        }
    }

    /// <summary>Schicht über dem Inhalt; nimmt keine Maus an.</summary>
    private sealed class Overlay : FrameworkElement
    {
        private readonly Plate _plate;

        public Overlay(Plate plate)
        {
            _plate = plate;
            IsHitTestVisible = false;
            Focusable = false;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 2 || height <= 2)
            {
                return;
            }

            double radius = _plate.CornerRadius.TopLeft;
            if (GetSheen(_plate) is Brush sheen)
            {
                drawingContext.DrawRoundedRectangle(sheen, null, new Rect(0, 0, width, height), radius, radius);
            }

            if (GetHighlight(_plate) is Brush highlight)
            {
                // Halber Pixel: die Linie liegt genau auf der obersten Pixelreihe.
                Pen pen = new(highlight, 1.0);
                pen.Freeze();
                drawingContext.DrawLine(pen, new Point(Math.Min(radius, width / 2.0), 0.5), new Point(Math.Max(width - radius, width / 2.0), 0.5));
            }
        }
    }
}
