using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace AF.Mixer.App.Services;

/// <summary>Was aus dem Browser gezogen wird (ein Ziel nennt, welche Arten es annimmt).</summary>
[Flags]
public enum BrowserDragKinds
{
    /// <summary>Nichts.</summary>
    None = 0,

    /// <summary>Klang.</summary>
    Sound = 1,

    /// <summary>Loop.</summary>
    Loop = 2,

    /// <summary>Datei.</summary>
    File = 4,

    /// <summary>Plugin.</summary>
    Plugin = 8,

    /// <summary>Gespeicherter Effekt oder gespeicherte Kette.</summary>
    Chain = 16,

    /// <summary>Alles aus dem Browser.</summary>
    All = Sound | Loop | File | Plugin | Chain,
}

/// <summary>Kennzeichnet in XAML die Flächen, auf die Einträge des Browsers gezogen werden können.</summary>
public static class BrowserDropTarget
{
    /// <summary>Arten von Browser-Einträgen, die das Element annimmt.</summary>
    public static readonly DependencyProperty KindsProperty = DependencyProperty.RegisterAttached(
        "Kinds", typeof(BrowserDragKinds), typeof(BrowserDropTarget), new PropertyMetadata(BrowserDragKinds.None));

    /// <summary>Liest <see cref="KindsProperty"/>.</summary>
    public static BrowserDragKinds GetKinds(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (BrowserDragKinds)element.GetValue(KindsProperty);
    }

    /// <summary>Setzt <see cref="KindsProperty"/>.</summary>
    public static void SetKinds(DependencyObject element, BrowserDragKinds value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(KindsProperty, value);
    }
}

/// <summary>
/// Darstellung, solange ein Eintrag aus dem Browser gezogen wird: Das ganze Fenster tritt hinter einen dunklen Schleier
/// zurück; frei bleiben der Browser selbst und alle Flächen, die den Eintrag annehmen (<see cref="BrowserDropTarget"/>).
/// Jede dieser Flächen hat einen gestrichelten Rahmen in der Akzentfarbe, die Fläche unter dem Zeiger einen kräftigen
/// Rahmen und eine leichte Tönung.
/// </summary>
/// <remarks>
/// Gezeichnet wird in einer Schicht über dem Fenster, die keine Mausereignisse annimmt – am Baum darunter ändert sich
/// nichts, und das Ablegen läuft wie bisher. Flächen, die in einem Rollbereich liegen, werden auf dessen sichtbaren
/// Teil beschnitten.
/// </remarks>
internal sealed class BrowserDragOverlay : IDisposable
{
    private const double ScrimOpacity = 0.62;

    private readonly FrameworkElement _root;
    private readonly FrameworkElement _source;
    private readonly List<FrameworkElement> _targets = [];
    private readonly OverlayAdorner? _adorner;
    private Point? _pointer;

    private BrowserDragOverlay(FrameworkElement root, FrameworkElement source, BrowserDragKinds kind)
    {
        _root = root;
        _source = source;
        Collect(root, kind);
        if (_targets.Count > 0 && AdornerLayer.GetAdornerLayer(root) is { } layer)
        {
            _adorner = new OverlayAdorner(this, root);
            layer.Add(_adorner);
            root.AddHandler(UIElement.PreviewDragOverEvent, new DragEventHandler(OnDragOver), handledEventsToo: true);
            root.AddHandler(UIElement.PreviewDragLeaveEvent, new DragEventHandler(OnDragLeave), handledEventsToo: true);
        }
    }

    /// <summary>
    /// Beginnt die Darstellung für einen Zug aus dem Browser. Gibt es im Fenster keine Fläche, die den Eintrag annimmt,
    /// bleibt das Fenster, wie es ist.
    /// </summary>
    /// <param name="source">Der Browser (bleibt hell).</param>
    /// <param name="kind">Art des gezogenen Eintrags.</param>
    internal static BrowserDragOverlay? Begin(FrameworkElement source, BrowserDragKinds kind)
    {
        if (kind == BrowserDragKinds.None || Window.GetWindow(source)?.Content is not FrameworkElement root)
        {
            return null;
        }

        return new BrowserDragOverlay(root, source, kind);
    }

    /// <summary>Art des Eintrags in den gezogenen Daten.</summary>
    internal static BrowserDragKinds KindOf(IDataObject data)
        => data.GetDataPresent(BrowserDragData.SoundFormat) ? BrowserDragKinds.Sound
            : data.GetDataPresent(BrowserDragData.LoopFormat) ? BrowserDragKinds.Loop
            : data.GetDataPresent(BrowserDragData.ChainFormat) ? BrowserDragKinds.Chain
            : data.GetDataPresent(BrowserDragData.PluginFormat) ? BrowserDragKinds.Plugin
            : data.GetDataPresent(BrowserDragData.FileFormat) ? BrowserDragKinds.File
            : BrowserDragKinds.None;

    /// <inheritdoc />
    public void Dispose()
    {
        if (_adorner is null)
        {
            return;
        }

        _root.RemoveHandler(UIElement.PreviewDragOverEvent, new DragEventHandler(OnDragOver));
        _root.RemoveHandler(UIElement.PreviewDragLeaveEvent, new DragEventHandler(OnDragLeave));
        AdornerLayer.GetAdornerLayer(_root)?.Remove(_adorner);
    }

    private void Collect(DependencyObject node, BrowserDragKinds kind)
    {
        if (node is UIElement { IsVisible: false })
        {
            return;
        }

        if (node is FrameworkElement element && (BrowserDropTarget.GetKinds(element) & kind) != 0)
        {
            _targets.Add(element);
        }

        int count = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;
        for (int index = 0; index < count; index++)
        {
            Collect(VisualTreeHelper.GetChild(node, index), kind);
        }
    }

    private void OnDragOver(object sender, DragEventArgs eventArguments)
    {
        _pointer = eventArguments.GetPosition(_root);
        _adorner?.InvalidateVisual();
    }

    private void OnDragLeave(object sender, DragEventArgs eventArguments)
    {
        Point position = eventArguments.GetPosition(_root);
        if (position.X < 0 || position.Y < 0 || position.X >= _root.ActualWidth || position.Y >= _root.ActualHeight)
        {
            _pointer = null;
            _adorner?.InvalidateVisual();
        }
    }

    // Sichtbarer Teil eines Elements in den Koordinaten des Fensterinhalts (null: nichts zu sehen).
    private Rect? VisibleBounds(FrameworkElement element)
    {
        if (!element.IsVisible || element.ActualWidth <= 0.0 || element.ActualHeight <= 0.0 || !element.IsDescendantOf(_root))
        {
            return null;
        }

        Rect bounds = element.TransformToAncestor(_root).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        for (DependencyObject? parent = VisualTreeHelper.GetParent(element); parent is not null && !ReferenceEquals(parent, _root); parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollContentPresenter or ScrollViewer || parent is FrameworkElement { ClipToBounds: true })
            {
                FrameworkElement clip = (FrameworkElement)parent;
                bounds.Intersect(clip.TransformToAncestor(_root).TransformBounds(new Rect(0, 0, clip.ActualWidth, clip.ActualHeight)));
                if (bounds.IsEmpty || bounds.Width <= 0.0 || bounds.Height <= 0.0)
                {
                    return null;
                }
            }
        }

        return bounds;
    }

    private void Render(DrawingContext drawingContext)
    {
        Rect everything = new(0, 0, _root.ActualWidth, _root.ActualHeight);
        List<Rect> areas = [];
        foreach (FrameworkElement target in _targets)
        {
            if (VisibleBounds(target) is Rect bounds)
            {
                areas.Add(bounds);
            }
        }

        // Schleier über allem außer dem Browser und den Zielen.
        Geometry clear = Geometry.Empty;
        if (VisibleBounds(_source) is Rect sourceBounds)
        {
            clear = new RectangleGeometry(sourceBounds);
        }

        foreach (Rect area in areas)
        {
            clear = Geometry.Combine(clear, new RectangleGeometry(area), GeometryCombineMode.Union, null);
        }

        Geometry scrim = Geometry.Combine(new RectangleGeometry(everything), clear, GeometryCombineMode.Exclude, null);
        scrim.Freeze();
        Brush shade = _root.TryFindResource("Brush.Surface.Base") as Brush ?? Brushes.Black;
        drawingContext.PushOpacity(ScrimOpacity);
        drawingContext.DrawGeometry(shade, null, scrim);
        drawingContext.Pop();

        // Rahmen der Ziele; das innerste Ziel unter dem Zeiger ist hervorgehoben.
        Brush accent = _root.TryFindResource("Brush.Accent") as Brush ?? Brushes.Orange;
        Rect? hovered = null;
        if (_pointer is Point pointer)
        {
            foreach (Rect area in areas)
            {
                if (area.Contains(pointer) && (hovered is not Rect current || (area.Width * area.Height) < (current.Width * current.Height)))
                {
                    hovered = area;
                }
            }
        }

        Pen dashed = new(accent, 1.5) { DashStyle = new DashStyle([4.0, 3.0], 0.0) };
        dashed.Freeze();
        Pen solid = new(accent, 2.0);
        solid.Freeze();
        foreach (Rect area in areas)
        {
            if (area.Width < 6.0 || area.Height < 6.0)
            {
                continue;
            }

            Rect frame = Rect.Inflate(area, -1.5, -1.5);
            if (hovered is Rect current && current == area)
            {
                drawingContext.PushOpacity(0.14);
                drawingContext.DrawRoundedRectangle(accent, null, frame, 4.0, 4.0);
                drawingContext.Pop();
                drawingContext.DrawRoundedRectangle(null, solid, frame, 4.0, 4.0);
            }
            else
            {
                drawingContext.DrawRoundedRectangle(null, dashed, frame, 4.0, 4.0);
            }
        }
    }

    private sealed class OverlayAdorner : Adorner
    {
        private readonly BrowserDragOverlay _overlay;

        internal OverlayAdorner(BrowserDragOverlay overlay, UIElement root)
            : base(root)
        {
            _overlay = overlay;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext drawingContext) => _overlay.Render(drawingContext);
    }
}
