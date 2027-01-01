using System.Windows;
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
    public static readonly AttachedProperty<Brush?> ShadowBrushProperty = DependencyProperty.RegisterAttached<Brush?>(
        "ShadowBrush", typeof(Plate), new FrameworkPropertyMetadata(null, OnShadowChanged));

    /// <summary>Weite des Schattens in Pixeln (0 = kein Schatten).</summary>
    public static readonly AttachedProperty<double> ShadowDepthProperty = DependencyProperty.RegisterAttached<double>(
        "ShadowDepth", typeof(Plate), new FrameworkPropertyMetadata(0.0, OnShadowChanged));

    /// <summary>Lichtkante: 1 px oben innerhalb der Fläche, über dem Inhalt; null = keine.</summary>
    public static readonly AttachedProperty<Brush?> HighlightProperty = DependencyProperty.RegisterAttached<Brush?>(
        "Highlight", typeof(Plate), new FrameworkPropertyMetadata(null, OnOverlayChanged));

    /// <summary>Verlauf über dem Inhalt (oben heller, unten dunkler); null = keiner.</summary>
    public static readonly AttachedProperty<Brush?> SheenProperty = DependencyProperty.RegisterAttached<Brush?>(
        "Sheen", typeof(Plate), new FrameworkPropertyMetadata(null, OnOverlayChanged));

    private readonly Underlay _underlay;
    private readonly Overlay _overlay;

    /// <summary>Erzeugt die Fläche.</summary>
    public Plate()
    {
        _underlay = new Underlay(this);
        _overlay = new Overlay(this);
        // Der Inhalt kommt dazwischen: Avalonia hängt ihn hinten an, die obere Schicht liegt über ihren Rang darüber.
        _overlay.ZIndex = 1;
        VisualChildren.Add(_underlay);
        VisualChildren.Add(_overlay);
    }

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
    /// <paramref name="depth"/> ist der Weichzeichner-Radius, die Deckkraft steckt in <paramref name="brush"/>; leicht nach
    /// unten versetzt (Licht von oben).
    /// Auch für eigene Zeichnungen (Fader-Kappe) nutzbar.
    /// </summary>
    public static void DrawShadow(DrawingContext drawingContext, Rect bounds, double radius, Brush? brush, double depth)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (brush is not Avalonia.Media.ISolidColorBrush solid || depth <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        // Skia rechnet den Weichzeichner selbst und lässt die Fläche darunter frei.
        drawingContext.Target.DrawRectangle(null, null, new RoundedRect(bounds, radius), new Avalonia.Media.BoxShadows(new Avalonia.Media.BoxShadow
        {
            OffsetY = Math.Max(1.0, Math.Round(depth / 3.0)),
            Blur = depth,
            Color = Color.FromArgb((byte)Math.Clamp(Math.Round(solid.Color.A * solid.Opacity), 0.0, 255.0), solid.Color.R, solid.Color.G, solid.Color.B),
        }));
    }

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
    private sealed class Underlay : WpfElement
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
    private sealed class Overlay : WpfElement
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
                drawingContext.DrawLine(pen, new Point(Math.Min(radius, width / 2.0), 0.5), new Point(Math.Max(width - radius, width / 2.0), 0.5));
            }
        }
    }
}
