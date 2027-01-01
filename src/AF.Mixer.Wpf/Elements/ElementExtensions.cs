using Avalonia;
using Avalonia.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Windows.Input;

namespace System.Windows;

/// <summary>Sichtbarkeit eines Elements.</summary>
public enum Visibility
{
    /// <summary>Zu sehen.</summary>
    Visible,

    /// <summary>Nicht zu sehen, der Platz bleibt frei.</summary>
    Hidden,

    /// <summary>Nicht zu sehen und ohne Platz.</summary>
    Collapsed,
}

/// <summary>Eigenschaften und Methoden von WPF an den Elementen von Avalonia.</summary>
public static class ElementExtensions
{
    private static readonly Transform s_identity = new MatrixTransform(Matrix.Identity);

    extension(Visual visual)
    {
        /// <summary>Breite nach dem Anordnen.</summary>
        public double ActualWidth => visual.Bounds.Width;

        /// <summary>Höhe nach dem Anordnen.</summary>
        public double ActualHeight => visual.Bounds.Height;

        /// <summary>Größe nach dem Anordnen.</summary>
        public Size RenderSize => visual.Bounds.Size;

        /// <summary>True, wenn das Element in einem Fenster liegt und samt seiner übergeordneten Elemente sichtbar ist.</summary>
        public bool IsVisibleInTree => visual.IsEffectivelyVisible && TopLevel.GetTopLevel(visual) is not null;

        /// <summary>Sichtbarkeit.</summary>
        public Visibility Visibility
        {
            get => !visual.IsVisible ? Visibility.Collapsed : AF.Mixer.Wpf.HiddenState.GetIsHidden(visual) ? Visibility.Hidden : Visibility.Visible;
            set
            {
                // Ein fest gesetzter Wert löst in WPF die Bindung ab; in Avalonia schriebe sie beim nächsten Mal darüber.
                if (BindingOperations.GetBindingExpressionBase(visual, Visual.IsVisibleProperty) is { } binding
                    && visual.GetDiagnostic(Visual.IsVisibleProperty).Priority is BindingPriority.LocalValue or BindingPriority.Unset)
                {
                    binding.Dispose();
                }

                visual.IsVisible = value != Visibility.Collapsed;
                if (value == Visibility.Hidden || AF.Mixer.Wpf.HiddenState.GetIsHidden(visual))
                {
                    AF.Mixer.Wpf.HiddenState.SetIsHidden(visual, value == Visibility.Hidden);
                }
            }
        }

        /// <summary>True, wenn das Element unter <paramref name="ancestor"/> liegt.</summary>
        public bool IsDescendantOf(Visual ancestor) => ancestor == visual || ancestor.IsVisualAncestorOf(visual);

        /// <summary>True, wenn das Element über <paramref name="descendant"/> liegt.</summary>
        public bool IsAncestorOf(Visual descendant) => visual == descendant || visual.IsVisualAncestorOf(descendant);

        /// <summary>Umrechnung in die Koordinaten eines übergeordneten Elements.</summary>
        public ElementTransform TransformToAncestor(Visual ancestor) => new(visual.TransformToVisual(ancestor) ?? Matrix.Identity);

        /// <summary>Umrechnung in die Koordinaten eines beliebigen Elements im selben Fenster.</summary>
        public ElementTransform TransformTo(Visual other) => new(visual.TransformToVisual(other) ?? Matrix.Identity);

        /// <summary>Punkt in den Koordinaten eines anderen Elements.</summary>
        public Point PointIn(Point point, Visual other) => visual.TranslatePoint(point, other) ?? point;
    }

    extension(Layoutable element)
    {
        /// <summary>Entfernt den Wert einer Eigenschaft und folgt einer Ressource, auch bei deren Austausch.</summary>
        public void SetResourceReference(AvaloniaProperty property, object resourceKey)
        {
            if (element is Control control)
            {
                control.Bind(property, control.GetResourceObservable(resourceKey), BindingPriority.LocalValue);
            }
        }
    }

    extension(StyledElement element)
    {
        /// <summary>Sucht eine Ressource; null, wenn es sie nicht gibt.</summary>
        public object? TryFindResource(object resourceKey)
            => ((IResourceHost)element).TryFindResource(resourceKey, out object? value) && value != AvaloniaProperty.UnsetValue ? value : null;

        /// <summary>Sucht eine Ressource, die es geben muss.</summary>
        public object FindResource(object resourceKey)
            => element.TryFindResource(resourceKey) ?? throw new KeyNotFoundException($"Ressource „{resourceKey}“ fehlt.");

        /// <summary>Element, aus dessen Vorlage dieses stammt.</summary>
        public AvaloniaObject? OwnerOfTemplate => element.TemplatedParent;

        /// <summary>Teil mit Namen, der kein Element ist (Zeile oder Spalte eines Rasters); dafür erzeugt Avalonia kein Feld.</summary>
        public TPart Named<TPart>(string name)
            where TPart : class
            => AF.Mixer.Wpf.PartName.Find(element, name) as TPart ?? throw new InvalidOperationException($"„{name}“ gibt es in {element.GetType().Name} nicht.");

        /// <summary>Sucht ein Element mit Namen im selben Namensbereich.</summary>
        public object? FindName(string name) => element.FindNameScope()?.Find(name);
    }

    extension(Application application)
    {
        /// <summary>Sucht eine Ressource der Anwendung; null, wenn es sie nicht gibt.</summary>
        public object? TryFindResource(object resourceKey)
            => ((IResourceHost)application).TryFindResource(resourceKey, out object? value) && value != AvaloniaProperty.UnsetValue ? value : null;

        /// <summary>Sucht eine Ressource der Anwendung, die es geben muss.</summary>
        public object FindResource(object resourceKey)
            => application.TryFindResource(resourceKey) ?? throw new KeyNotFoundException($"Ressource „{resourceKey}“ fehlt.");
    }

    extension(Control control)
    {
        /// <summary>Kurzhinweis an der Maus.</summary>
        public object? ToolTip
        {
            get => Avalonia.Controls.ToolTip.GetTip(control);
            set => Avalonia.Controls.ToolTip.SetTip(control, value);
        }

        /// <summary>True, wenn dieses Element die Maus festhält.</summary>
        public bool IsMouseCaptured => ReferenceEquals(Mouse.Captured, control);

        /// <summary>True, wenn dieses Element oder eines darin die Maus festhält.</summary>
        public bool IsMouseCaptureWithin => Mouse.Captured is { } captured && (captured == control || control.IsVisualAncestorOf(captured));

        /// <summary>True, wenn der Zeiger über dem Element steht.</summary>
        public bool IsMouseOver => control.IsPointerOver;

        /// <summary>True, wenn das Element selbst den Tastaturfokus hat.</summary>
        public bool IsKeyboardFocused => control.IsFocused;

        /// <summary>Hält die Maus fest: alle Bewegungen kommen hier an, bis losgelassen wird.</summary>
        public bool CaptureMouse()
        {
            if (Mouse.LastPointer is not { } pointer)
            {
                return false;
            }

            Control? previous = Mouse.Captured;
            Mouse.Captured = control;
            pointer.Capture(control);
            if (previous is not null && previous != control)
            {
                (previous as AF.Mixer.Wpf.IWpfElement)?.RaiseLostMouseCapture();
            }

            return true;
        }

        /// <summary>Gibt die Maus frei.</summary>
        public void ReleaseMouseCapture()
        {
            if (!ReferenceEquals(Mouse.Captured, control))
            {
                return;
            }

            Mouse.LastPointer?.Capture(null);
            if (ReferenceEquals(Mouse.Captured, control))
            {
                Mouse.Captured = null;
                (control as AF.Mixer.Wpf.IWpfElement)?.RaiseLostMouseCapture();
            }
        }

        /// <summary>Rollt so, dass das Element zu sehen ist.</summary>
        public void BringIntoViewIfNeeded() => control.BringIntoView();

        /// <summary>Bindung einer Eigenschaft oder null.</summary>
        public BindingExpressionBase? GetBindingExpression(AvaloniaProperty property)
            => BindingOperations.GetBindingExpressionBase(control, property);

        /// <summary>Größe, die das Element einnimmt, in beide Richtungen vergrößert.</summary>
        public ITransform? LayoutTransform
        {
            get => (control.Parent as LayoutTransformControl)?.LayoutTransform;
            set => LayoutScaling.Apply(control, value);
        }
    }

    extension(Dispatcher dispatcher)
    {
        /// <summary>Führt etwas später im Faden der Oberfläche aus.</summary>
        public void BeginInvoke(Action action) => dispatcher.Post(action, DispatcherPriority.Normal);

        /// <summary>Führt etwas später mit einem Rang aus.</summary>
        public void BeginInvoke(DispatcherPriority priority, Action action) => dispatcher.Post(action, priority);

        /// <summary>Führt etwas später mit einem Rang aus.</summary>
        public void BeginInvoke(Action action, DispatcherPriority priority) => dispatcher.Post(action, priority);
    }

    extension(Point point)
    {
        /// <summary>Abstand vom Ursprung; die Differenz zweier Punkte ist in Avalonia selbst ein Punkt.</summary>
        public double Length => Math.Sqrt((point.X * point.X) + (point.Y * point.Y));

        /// <summary>Quadrat des Abstands vom Ursprung.</summary>
        public double LengthSquared => (point.X * point.X) + (point.Y * point.Y);
    }


    extension(MenuItem item)
    {
        /// <summary>Angezeigtes Tastenkürzel.</summary>
        public string? InputGestureText
        {
            get => AF.Mixer.Wpf.MenuText.GetGesture(item);
            set => AF.Mixer.Wpf.MenuText.SetGesture(item, value);
        }
    }

    extension(Popup popup)
    {
        /// <summary>Hängt das Popup an ein Element: Von dort bekommt sein Inhalt Farben, Stile und Schrift.</summary>
        public void AttachTo(Control owner)
        {
            if (!ReferenceEquals(popup.Parent, owner))
            {
                ((ISetLogicalParent)popup).SetParent(null);
                ((ISetLogicalParent)popup).SetParent(owner);
            }

            popup.PlacementTarget = owner;
        }

        /// <summary>Legt das Popup an eine Stelle im Element; gezählt wird von dessen linker oberer Ecke.</summary>
        public void PlaceRelativeTo(Control target)
        {
            popup.AttachTo(target);
            popup.PlacementTarget = target;
            popup.Placement = PlacementMode.AnchorAndGravity;
            popup.PlacementAnchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.TopLeft;
            popup.PlacementGravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight;
        }
    }

    extension(VectorEventArgs dragArguments)
    {
        /// <summary>Waagerechter Weg des Griffs.</summary>
        public double HorizontalChange => dragArguments.Vector.X;

        /// <summary>Senkrechter Weg des Griffs.</summary>
        public double VerticalChange => dragArguments.Vector.Y;
    }

    extension(ContextMenu menu)
    {
        /// <summary>Öffnet das Menü an seinem <c>PlacementTarget</c>.</summary>
        public void OpenAtTarget()
        {
            if (menu.PlacementTarget is { } target)
            {
                menu.Open(target);
            }
        }
    }

    extension(TopLevel topLevel)
    {
        /// <summary>Oberstes Element an einer Stelle.</summary>
        public Avalonia.Input.IInputElement? InputHitTest(Point position) => InputExtensions.InputHitTest(topLevel, position);

        /// <summary>Oberstes Element an einer Stelle, auf Wunsch auch ein gesperrtes.</summary>
        public Avalonia.Input.IInputElement? InputHitTest(Point position, bool enabledElementsOnly) => InputExtensions.InputHitTest(topLevel, position, enabledElementsOnly);
    }

    extension(Vector vector)
    {
        /// <summary>Quadrat der Länge.</summary>
        public double LengthSquared => vector.SquaredLength;
    }

    extension(FontFamily family)
    {
        /// <summary>Namen, aus denen die Schrift gewählt wurde.</summary>
        public string Source => family.ToString();
    }

    extension(KeyModifiers)
    {
        /// <summary>Windows-Taste.</summary>
        public static KeyModifiers Windows => KeyModifiers.Meta;
    }


    extension(Transform)
    {
        /// <summary>Keine Änderung.</summary>
        public static Transform Identity => s_identity;
    }

    extension(IBrush brush)
    {
        /// <summary>Gleicher Pinsel mit anderer Deckkraft; der vorhandene bleibt, wie er ist.</summary>
        public IBrush WithOpacity(double opacity) => brush switch
        {
            ISolidColorBrush solid => new SolidColorBrush(solid.Color, opacity),
            LinearGradientBrush linear => new LinearGradientBrush { StartPoint = linear.StartPoint, EndPoint = linear.EndPoint, GradientStops = linear.GradientStops, SpreadMethod = linear.SpreadMethod, Opacity = opacity },
            _ => brush,
        };
    }

    extension(ScrollViewer viewer)
    {
        /// <summary>Breite des sichtbaren Teils.</summary>
        public double ViewportWidth => viewer.Viewport.Width;

        /// <summary>Höhe des sichtbaren Teils.</summary>
        public double ViewportHeight => viewer.Viewport.Height;

        /// <summary>Breite des ganzen Inhalts.</summary>
        public double ExtentWidth => viewer.Extent.Width;

        /// <summary>Höhe des ganzen Inhalts.</summary>
        public double ExtentHeight => viewer.Extent.Height;

        /// <summary>Waagerechte Stelle.</summary>
        public double HorizontalOffset => viewer.Offset.X;

        /// <summary>Senkrechte Stelle.</summary>
        public double VerticalOffset => viewer.Offset.Y;

        /// <summary>Größte waagerechte Stelle.</summary>
        public double ScrollableWidth => Math.Max(0.0, viewer.Extent.Width - viewer.Viewport.Width);

        /// <summary>Größte senkrechte Stelle.</summary>
        public double ScrollableHeight => Math.Max(0.0, viewer.Extent.Height - viewer.Viewport.Height);

        /// <summary>Rollt waagerecht an eine Stelle.</summary>
        public void ScrollToHorizontalOffset(double offset) => viewer.Offset = viewer.Offset.WithX(Math.Clamp(offset, 0.0, viewer.ScrollableWidth));

        /// <summary>Rollt senkrecht an eine Stelle.</summary>
        public void ScrollToVerticalOffset(double offset) => viewer.Offset = viewer.Offset.WithY(Math.Clamp(offset, 0.0, viewer.ScrollableHeight));
    }

    extension(Interactive element)
    {
        /// <summary>Nimmt Gezogenes an.</summary>
        public bool AllowDrop
        {
            get => DragDrop.GetAllowDrop(element);
            set => DragDrop.SetAllowDrop(element, value);
        }
    }

    extension(RoutedEventArgs eventArguments)
    {
        /// <summary>Element, von dem das Ereignis ausging.</summary>
        public object? OriginalSource => eventArguments.Source;
    }

    /// <summary>Flächen von WPF, die <c>Rect</c> in Avalonia fehlen.</summary>
    extension(Rect rectangle)
    {
        /// <summary>Leeres Rechteck.</summary>
        public static Rect Empty => new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);

        /// <summary>True für <c>Rect.Empty</c>.</summary>
        public bool IsEmpty => rectangle.Width < 0.0;

        /// <summary>True, wenn sich beide berühren oder überschneiden.</summary>
        public bool IntersectsWith(Rect other)
            => !rectangle.IsEmpty && !other.IsEmpty && other.Left <= rectangle.Right && other.Right >= rectangle.Left && other.Top <= rectangle.Bottom && other.Bottom >= rectangle.Top;

        /// <summary>Vergrößertes Rechteck.</summary>
        public static Rect Inflate(Rect source, double width, double height) => source.Inflate(new Thickness(width, height));
    }
}

/// <summary>Umrechnung zwischen zwei Elementen.</summary>
public readonly record struct ElementTransform(Matrix Matrix)
{
    /// <summary>Rechnet einen Punkt um.</summary>
    public Point Transform(Point point) => point.Transform(Matrix);

    /// <summary>Rechnet ein Rechteck um.</summary>
    public Rect TransformBounds(Rect bounds) => bounds.TransformToAABB(Matrix);
}

/// <summary>Vergrößert ein Element samt seinem Platz: Avalonia braucht dafür ein eigenes Element darum herum.</summary>
public static class LayoutScaling
{
    /// <summary>Setzt die Vergrößerung; beim ersten Mal kommt das Element in ein <see cref="LayoutTransformControl"/>.</summary>
    public static void Apply(Control element, ITransform? transform)
    {
        if (element.Parent is LayoutTransformControl existing)
        {
            existing.LayoutTransform = transform;
            return;
        }

        if (transform is null || transform.Value.IsIdentity)
        {
            return;
        }

        LayoutTransformControl container = new() { LayoutTransform = transform };
        switch (element.Parent)
        {
            case Panel panel:
                int childIndex = panel.Children.IndexOf(element);
                copyPlacement(element, container);
                panel.Children.RemoveAt(childIndex);
                container.Child = element;
                panel.Children.Insert(childIndex, container);
                break;
            case ContentControl contentControl:
                contentControl.Content = null;
                container.Child = element;
                contentControl.Content = container;
                break;
            case Decorator decorator:
                decorator.Child = null;
                container.Child = element;
                decorator.Child = container;
                break;
        }
    }

    private static void copyPlacement(Control source, Control target)
    {
        Grid.SetRow(target, Grid.GetRow(source));
        Grid.SetColumn(target, Grid.GetColumn(source));
        Grid.SetRowSpan(target, Grid.GetRowSpan(source));
        Grid.SetColumnSpan(target, Grid.GetColumnSpan(source));
        DockPanel.SetDock(target, DockPanel.GetDock(source));
    }
}

/// <summary>Leere Größe; eigene Klasse, weil gleichnamige Erweiterungen in einer Klasse nicht erlaubt sind.</summary>
public static class SizeExtensions
{
    extension(Size size)
    {
        /// <summary>Leere Größe.</summary>
        public static Size Empty => new(double.NegativeInfinity, double.NegativeInfinity);

        /// <summary>True für <c>Size.Empty</c>.</summary>
        public bool IsEmpty => size.Width < 0.0;
    }
}

/// <summary>Leere und verrechnete Formen.</summary>
public static class GeometryExtensions
{
    private static readonly Geometry s_emptyGeometry = createEmpty();

    // Ohne Figuren: Ein leeres Rechteck ergäbe mit runden Linienenden einen Punkt.
    private static Geometry createEmpty()
    {
        StreamGeometry geometry = new();
        using (geometry.Open())
        {
        }

        return geometry;
    }

    extension(Geometry)
    {
        /// <summary>Form ohne Inhalt.</summary>
        public static Geometry Empty => s_emptyGeometry;

        /// <summary>Verrechnet zwei Formen.</summary>
        public static Geometry Combine(Geometry first, Geometry second, GeometryCombineMode mode, Transform? transform)
            => new CombinedGeometry(mode, first, second, transform);
    }
}
