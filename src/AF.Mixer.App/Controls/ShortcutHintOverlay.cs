using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Blendet über dem Fenster an jedem sichtbaren Bedienelement sein Tastenkürzel ein (Alt gedrückt halten). Die Schicht
/// liegt über allem, nimmt keine Maus an und zeichnet nur kleine Schilder in der Akzentfarbe. Die Kürzel stammen aus der
/// Befehlstabelle – umbelegte Tasten erscheinen sofort richtig.
/// </summary>
public sealed class ShortcutHintOverlay : FrameworkElement
{
    /// <summary>Fläche der Schilder (Akzentfarbe).</summary>
    public static readonly DependencyProperty BadgeBrushProperty = RegisterBrush(nameof(BadgeBrush), Brushes.Orange);

    /// <summary>Schrift der Schilder.</summary>
    public static readonly DependencyProperty BadgeTextBrushProperty = RegisterBrush(nameof(BadgeTextBrush), Brushes.Black);

    private const int MaximumBadges = 120;
    private const double BadgeHeight = 18.0;
    private static readonly Typeface BadgeTypeface = new(new FontFamily("JetBrains Mono, Cascadia Mono, Consolas"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Brush ShadowBrush = CreateShadowBrush();
    private readonly List<(Rect Bounds, string Text)> _badges = [];

    /// <summary>Erzeugt die Schicht.</summary>
    public ShortcutHintOverlay()
    {
        IsHitTestVisible = false;
        Focusable = false;
        Visibility = Visibility.Collapsed;
        SetResourceReference(BadgeBrushProperty, "Brush.Accent");
        SetResourceReference(BadgeTextBrushProperty, "Brush.On.Accent");
    }

    /// <summary>Fläche der Schilder.</summary>
    public Brush BadgeBrush { get => (Brush)GetValue(BadgeBrushProperty); set => SetValue(BadgeBrushProperty, value); }

    /// <summary>Schrift der Schilder.</summary>
    public Brush BadgeTextBrush { get => (Brush)GetValue(BadgeTextBrushProperty); set => SetValue(BadgeTextBrushProperty, value); }

    /// <summary>
    /// Sucht unter <paramref name="root"/> alle sichtbaren Schaltflächen, deren Befehl ein Kürzel hat, und zeigt die Schilder.
    /// </summary>
    /// <param name="root">Wurzel der Suche (der Fensterinhalt).</param>
    /// <param name="shortcutTextFor">Liefert den Text des Kürzels zu einem Bedienelement, leer ohne Kürzel.</param>
    public void Show(Visual root, Func<FrameworkElement, string> shortcutTextFor)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(shortcutTextFor);
        _badges.Clear();
        Visibility = Visibility.Visible;
        UpdateLayout();
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Rect area = new(0, 0, ActualWidth, ActualHeight);
        List<(FrameworkElement Element, string Text)> candidates = [];
        Collect(root, shortcutTextFor, candidates);
        foreach ((FrameworkElement element, string text) in candidates)
        {
            AddBadge(root, element, text, area, pixelsPerDip, onlyWhenOnTop: true);
        }

        if (_badges.Count == 0)
        {
            // Die Sichtbarkeitsprüfung hat alles verworfen (ungewöhnlicher Aufbau): lieber alle Schilder als keine.
            foreach ((FrameworkElement element, string text) in candidates)
            {
                AddBadge(root, element, text, area, pixelsPerDip, onlyWhenOnTop: false);
            }
        }

        InvalidateVisual();
    }

    /// <summary>Blendet die Schilder aus.</summary>
    public void Hide()
    {
        if (Visibility == Visibility.Collapsed)
        {
            return;
        }

        _badges.Clear();
        Visibility = Visibility.Collapsed;
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach ((Rect bounds, string text) in _badges)
        {
            drawingContext.DrawRoundedRectangle(ShadowBrush, null, new Rect(bounds.X, bounds.Y + 2.0, bounds.Width, bounds.Height), 3, 3);
            drawingContext.DrawRoundedRectangle(BadgeBrush, null, bounds, 3, 3);
            FormattedText formatted = Format(text, BadgeTextBrush, pixelsPerDip);
            drawingContext.DrawText(formatted, new Point(bounds.X + ((bounds.Width - formatted.Width) / 2.0), bounds.Y + ((bounds.Height - formatted.Height) / 2.0)));
        }
    }

    private static FormattedText Format(string text, Brush brush, double pixelsPerDip)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, BadgeTypeface, 10.5, brush, pixelsPerDip);

    private static Brush CreateShadowBrush()
    {
        SolidColorBrush brush = new(Color.FromArgb(0x99, 0, 0, 0));
        brush.Freeze();
        return brush;
    }

    private static DependencyProperty RegisterBrush(string name, Brush fallback) => DependencyProperty.Register(
        name, typeof(Brush), typeof(ShortcutHintOverlay), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    private void Collect(DependencyObject node, Func<FrameworkElement, string> shortcutTextFor, List<(FrameworkElement Element, string Text)> candidates)
    {
        if (candidates.Count >= MaximumBadges || ReferenceEquals(node, this) || node is UIElement { IsVisible: false })
        {
            return;
        }

        if (node is FrameworkElement { ActualWidth: > 0.0, ActualHeight: > 0.0 } element and not System.Windows.Controls.MenuItem)
        {
            string text = shortcutTextFor(element);
            if (text.Length > 0)
            {
                candidates.Add((element, text));
            }
        }

        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int index = 0; index < count; index++)
        {
            Collect(VisualTreeHelper.GetChild(node, index), shortcutTextFor, candidates);
        }
    }

    private void AddBadge(Visual root, FrameworkElement element, string text, Rect area, double pixelsPerDip, bool onlyWhenOnTop)
    {
        Rect target;
        try
        {
            target = element.TransformToVisual(this).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        }
        catch (InvalidOperationException)
        {
            // Nicht mit dem Fenster verbunden (z. B. gerade entfernt).
            return;
        }

        Point center = new(target.X + (target.Width / 2.0), target.Y + (target.Height / 2.0));
        if (!area.Contains(center) || (onlyWhenOnTop && !IsOnTop(root, element, center)))
        {
            return;
        }

        // Dasselbe Kürzel dicht daneben (Rahmen und Schaltfläche darin tragen denselben Befehl): nur ein Schild.
        if (_badges.Any(existing => existing.Text == text && Math.Abs(existing.Bounds.X + (existing.Bounds.Width / 2.0) - center.X) < 90.0 && Math.Abs(existing.Bounds.Y - target.Top) < 60.0))
        {
            return;
        }

        double width = Math.Ceiling(Format(text, BadgeTextBrush, pixelsPerDip).Width) + 12.0;
        // Über der oberen Kante, sonst an der unteren; liegt dort schon ein Schild, entfällt dieses.
        double[] tops = [target.Top - (BadgeHeight / 2.0) - 2.0, target.Bottom - (BadgeHeight / 2.0) + 2.0];
        foreach (double top in tops)
        {
            Rect bounds = new(
                Math.Clamp(center.X - (width / 2.0), 2.0, Math.Max(2.0, area.Width - width - 2.0)),
                Math.Clamp(top, 2.0, Math.Max(2.0, area.Height - BadgeHeight - 2.0)),
                width,
                BadgeHeight);
            Rect guarded = Rect.Inflate(bounds, 2.0, 2.0);
            if (!_badges.Any(existing => existing.Bounds.IntersectsWith(guarded)))
            {
                _badges.Add((bounds, text));
                return;
            }
        }
    }

    // Nur Bedienelemente, die an ihrer Mitte wirklich mit der Maus erreichbar sind – nicht verdeckt, nicht aus einer
    // Liste gerollt. Schmuckschichten, die keine Maus annehmen (Glanz, Schatten), zählen dabei nicht als Verdeckung.
    private bool IsOnTop(Visual root, FrameworkElement element, Point centerInOverlay)
    {
        Point centerInRoot = TransformToVisual(root).Transform(centerInOverlay);
        DependencyObject? topmost = null;
        VisualTreeHelper.HitTest(
            root,
            candidate => candidate is UIElement { IsHitTestVisible: false } or UIElement { IsVisible: false }
                ? HitTestFilterBehavior.ContinueSkipSelfAndChildren
                : HitTestFilterBehavior.Continue,
            result =>
            {
                topmost = result.VisualHit;
                return HitTestResultBehavior.Stop;
            },
            new PointHitTestParameters(centerInRoot));
        return topmost is not null && (ReferenceEquals(topmost, element) || (topmost is Visual visual && visual.IsDescendantOf(element)));
    }
}
