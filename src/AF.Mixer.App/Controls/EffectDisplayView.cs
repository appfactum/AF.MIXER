using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Devices;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bild einer Effektkarte: zeichnet ein <see cref="DisplayScene"/> in den Farben des Themes (Formen, Beschriftungen,
/// Griffe) und lässt die Griffe ziehen. Doppelklick setzt einen Griff auf den Standard. Tastatur: Pfeile verschieben
/// den gewählten Griff (Umschalt: weiter), Bild auf/ab wählt den Griff, Entf setzt ihn zurück.
/// </summary>
public sealed class EffectDisplayView : FrameworkElement
{
    /// <summary>Das Bild.</summary>
    public static readonly DependencyProperty SceneProperty = DependencyProperty.Register(
        nameof(Scene), typeof(DisplayScene), typeof(EffectDisplayView), new FrameworkPropertyMetadata(DisplayScene.Empty, FrameworkPropertyMetadataOptions.AffectsRender, OnSceneChanged));

    /// <summary>Die Effektkarte, an die gezogene Griffe gehen.</summary>
    public static readonly DependencyProperty EffectProperty = DependencyProperty.Register(
        nameof(Effect), typeof(EffectViewModel), typeof(EffectDisplayView), new FrameworkPropertyMetadata(null));

    private const double HandleHitSlop = 5.0;
    private const double CornerRadius = 4.0;

    private DisplayHandle? _draggedHandle;
    private Vector _grabOffset;
    private string? _selectedHandle;
    private string? _hoveredHandle;

    /// <summary>Erzeugt das Bild.</summary>
    public EffectDisplayView()
    {
        Focusable = true;
        FocusVisualStyle = null;
        SnapsToDevicePixels = true;
        ClipToBounds = true;
    }

    /// <summary>Das Bild.</summary>
    public DisplayScene Scene
    {
        get => (DisplayScene)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    /// <summary>Die Effektkarte.</summary>
    public EffectViewModel? Effect
    {
        get => (EffectViewModel?)GetValue(EffectProperty);
        set => SetValue(EffectProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        Brush lane = BrushFor("Brush.Surface.Lane", Brushes.Black);
        bool isLight = lane is SolidColorBrush { Color: var laneColor } && ((0.299 * laneColor.R) + (0.587 * laneColor.G) + (0.114 * laneColor.B)) > 128.0;
        drawingContext.DrawRoundedRectangle(lane, null, new Rect(0, 0, width, height), CornerRadius, CornerRadius);
        DisplayScene scene = Scene ?? DisplayScene.Empty;
        foreach (DisplayShape shape in scene.Shapes)
        {
            DrawShape(drawingContext, shape, width, height, isLight);
        }

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (DisplayLabel label in scene.Labels)
        {
            DrawLabel(drawingContext, label, width, height, lane, pixelsPerDip);
        }

        Brush accent = BrushFor("Brush.Accent", Brushes.DodgerBlue);
        Pen ring = new(BrushFor("Brush.On.Accent", Brushes.White), 2.0);
        Pen focusRing = new(accent, 1.5);
        foreach (DisplayHandle handle in scene.Handles)
        {
            Point center = new(handle.X * width, handle.Y * height);
            double radius = handle.Radius + (handle.Identifier == _hoveredHandle || handle.Identifier == _draggedHandle?.Identifier ? 1.0 : 0.0);
            drawingContext.DrawEllipse(accent, ring, center, radius, radius);
            if (IsKeyboardFocused && handle.Identifier == SelectedHandle(scene)?.Identifier)
            {
                drawingContext.DrawEllipse(null, focusRing, center, radius + 4.0, radius + 4.0);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        Point position = e.GetPosition(this);
        if (HandleAt(position) is not { } handle || Effect is not { } effect)
        {
            return;
        }

        _selectedHandle = handle.Identifier;
        if (e.ClickCount == 2)
        {
            effect.ResetDisplayHandle(handle.Identifier);
            e.Handled = true;
            return;
        }

        _draggedHandle = handle;
        _grabOffset = new Point(handle.X * ActualWidth, handle.Y * ActualHeight) - position;
        effect.BeginDisplayDrag();
        CaptureMouse();
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        Point position = e.GetPosition(this);
        if (_draggedHandle is { } handle && Effect is { } effect && ActualWidth > 0 && ActualHeight > 0)
        {
            Point target = position + _grabOffset;
            double x = handle.Axes == DisplayDragAxes.Vertical ? handle.X : Math.Clamp(target.X / ActualWidth, 0.0, 1.0);
            double y = handle.Axes == DisplayDragAxes.Horizontal ? handle.Y : Math.Clamp(target.Y / ActualHeight, 0.0, 1.0);
            effect.DragDisplayHandle(handle.Identifier, x, y);
            e.Handled = true;
            return;
        }

        DisplayHandle? hovered = HandleAt(position);
        string? hoveredIdentifier = hovered?.Identifier;
        Cursor = hovered?.Axes switch
        {
            DisplayDragAxes.Horizontal => Cursors.SizeWE,
            DisplayDragAxes.Vertical => Cursors.SizeNS,
            DisplayDragAxes.Both => Cursors.SizeAll,
            _ => null,
        };
        if (hoveredIdentifier != _hoveredHandle)
        {
            _hoveredHandle = hoveredIdentifier;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (_draggedHandle is not null)
        {
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_draggedHandle is not null)
        {
            _draggedHandle = null;
            Effect?.EndDisplayDrag();
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredHandle is not null)
        {
            _hoveredHandle = null;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        DisplayScene scene = Scene ?? DisplayScene.Empty;
        if (Effect is not { } effect || SelectedHandle(scene) is not { } handle || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 8.0 : 1.0;
        (double dx, double dy) = e.Key switch
        {
            Key.Left => (-step, 0.0),
            Key.Right => (step, 0.0),
            Key.Up => (0.0, -step),
            Key.Down => (0.0, step),
            _ => (0.0, 0.0),
        };
        if (handle.Axes == DisplayDragAxes.Horizontal)
        {
            dy = 0.0;
        }
        else if (handle.Axes == DisplayDragAxes.Vertical)
        {
            dx = 0.0;
        }

        if (dx != 0.0 || dy != 0.0)
        {
            effect.BeginDisplayDrag();
            effect.DragDisplayHandle(handle.Identifier, Math.Clamp(handle.X + (dx / ActualWidth), 0.0, 1.0), Math.Clamp(handle.Y + (dy / ActualHeight), 0.0, 1.0));
            effect.EndDisplayDrag();
            e.Handled = true;
        }
        else if (e.Key is Key.PageDown or Key.PageUp && scene.Handles.Count > 1)
        {
            int index = IndexOf(scene, handle.Identifier);
            int next = (index + (e.Key == Key.PageDown ? 1 : scene.Handles.Count - 1)) % scene.Handles.Count;
            _selectedHandle = scene.Handles[next].Identifier;
            InvalidateVisual();
            e.Handled = true;
        }
        else if (e.Key is Key.Delete or Key.Back)
        {
            effect.ResetDisplayHandle(handle.Identifier);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    private static void OnSceneChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        EffectDisplayView view = (EffectDisplayView)dependencyObject;
        DisplayScene scene = changeArguments.NewValue as DisplayScene ?? DisplayScene.Empty;
        view.SetValue(AutomationProperties.NameProperty, scene.Description);
        if (view._draggedHandle is { } dragged && scene.Handles.FirstOrDefault(handle => handle.Identifier == dragged.Identifier) is { } moved)
        {
            // Die Achse eines Zugs bleibt die des Griffs zu Beginn; nur die Position folgt dem neuen Bild.
            view._draggedHandle = dragged with { X = dragged.Axes == DisplayDragAxes.Vertical ? moved.X : dragged.X, Y = dragged.Axes == DisplayDragAxes.Horizontal ? moved.Y : dragged.Y };
        }
    }

    private static int IndexOf(DisplayScene scene, string identifier)
    {
        for (int index = 0; index < scene.Handles.Count; index++)
        {
            if (scene.Handles[index].Identifier == identifier)
            {
                return index;
            }
        }

        return 0;
    }

    private DisplayHandle? SelectedHandle(DisplayScene scene)
        => scene.Handles.FirstOrDefault(handle => handle.Identifier == _selectedHandle) ?? scene.Handles.FirstOrDefault();

    private DisplayHandle? HandleAt(Point position)
    {
        DisplayScene scene = Scene ?? DisplayScene.Empty;
        DisplayHandle? best = null;
        double bestDistance = double.MaxValue;
        foreach (DisplayHandle handle in scene.Handles)
        {
            double distance = (new Point(handle.X * ActualWidth, handle.Y * ActualHeight) - position).Length;
            if (distance <= handle.Radius + HandleHitSlop && distance < bestDistance)
            {
                best = handle;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void DrawShape(DrawingContext drawingContext, DisplayShape shape, double width, double height, bool isLight)
    {
        if (shape.Points.Count == 0)
        {
            return;
        }

        Brush brush = BrushFor(shape.Ink);
        double opacity = shape.Opacity;
        if (isLight && shape.Ink == DisplayInk.Secondary && shape.Kind is DisplayShapeKind.Area or DisplayShapeKind.Rectangle)
        {
            // Im hellen Theme wirkt der graue Eingang sonst zu schwer.
            opacity *= 0.6;
        }

        drawingContext.PushOpacity(Math.Clamp(opacity, 0.0, 1.0));
        Point At(DisplayPoint point) => new(point.X * width, point.Y * height);
        switch (shape.Kind)
        {
            case DisplayShapeKind.Line when shape.Points.Count > 1:
                Pen pen = new(brush, shape.Thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                if (shape.IsDashed)
                {
                    pen.DashStyle = new DashStyle([3.0 / shape.Thickness, 3.0 / shape.Thickness], 0.0);
                    pen.StartLineCap = PenLineCap.Flat;
                    pen.EndLineCap = PenLineCap.Flat;
                }

                drawingContext.DrawGeometry(null, pen, Polyline(shape.Points.Select(At), isClosed: false));
                break;
            case DisplayShapeKind.Area when shape.Points.Count > 1:
                List<Point> area = [.. shape.Points.Select(At)];
                area.Add(new Point(area[^1].X, shape.BaseY * height));
                area.Add(new Point(area[0].X, shape.BaseY * height));
                drawingContext.DrawGeometry(brush, null, Polyline(area, isClosed: true));
                break;
            case DisplayShapeKind.Polygon when shape.Points.Count > 2:
                drawingContext.DrawGeometry(brush, null, Polyline(shape.Points.Select(At), isClosed: true));
                break;
            case DisplayShapeKind.Rectangle when shape.Points.Count > 1:
                Rect rectangle = new(At(shape.Points[0]), At(shape.Points[1]));
                drawingContext.DrawRoundedRectangle(brush, null, rectangle, shape.CornerRadius, shape.CornerRadius);
                break;
            case DisplayShapeKind.Dot:
                drawingContext.DrawEllipse(brush, null, At(shape.Points[0]), shape.Thickness, shape.Thickness);
                break;
        }

        drawingContext.Pop();
    }

    private void DrawLabel(DrawingContext drawingContext, DisplayLabel label, double width, double height, Brush lane, double pixelsPerDip)
    {
        FontFamily family = TryFindResource(label.IsValue ? "FontFamily.Mono" : "FontFamily.Sans") as FontFamily ?? new FontFamily("Segoe UI");
        Typeface typeface = new(family, FontStyles.Normal, label.IsBold ? FontWeights.Bold : label.IsValue ? FontWeights.Medium : FontWeights.Normal, FontStretches.Normal);
        FormattedText formatted = new(label.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, label.Size, BrushFor(label.Ink), pixelsPerDip);
        double x = label.X * width;
        double left = label.Anchor switch
        {
            DisplayAnchor.Middle => x - (formatted.Width / 2.0),
            DisplayAnchor.End => x - formatted.Width,
            _ => x,
        };
        double top = (label.Y * height) - formatted.Baseline;
        if (label.HasBackdrop)
        {
            drawingContext.PushOpacity(0.88);
            drawingContext.DrawRoundedRectangle(lane, null, new Rect(left - 4, top - 1, formatted.Width + 8, formatted.Height + 2), 2, 2);
            drawingContext.Pop();
        }

        drawingContext.DrawText(formatted, new Point(left, top));
    }

    private static StreamGeometry Polyline(IEnumerable<Point> points, bool isClosed)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            bool isFirst = true;
            foreach (Point point in points)
            {
                if (isFirst)
                {
                    context.BeginFigure(point, isFilled: isClosed, isClosed: isClosed);
                    isFirst = false;
                }
                else
                {
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private Brush BrushFor(DisplayInk ink) => ink switch
    {
        DisplayInk.Grid => BrushFor("Brush.Lane.Line", Brushes.DimGray),
        DisplayInk.Curve => BrushFor("Brush.Accent.Text", Brushes.CornflowerBlue),
        DisplayInk.Fill => BrushFor("Brush.Accent", Brushes.DodgerBlue),
        DisplayInk.FillSoft => BrushFor("Brush.Accent.Soft", Brushes.LightSteelBlue),
        DisplayInk.Accent => BrushFor("Brush.Accent", Brushes.DodgerBlue),
        DisplayInk.Primary => BrushFor("Brush.Text.Primary", Brushes.White),
        DisplayInk.Reduction => BrushFor("Brush.Status.Warn", Brushes.Orange),
        DisplayInk.ReductionText => BrushFor("Brush.Status.Warn.Text", Brushes.Orange),
        DisplayInk.Modulation => BrushFor("Brush.Modulation", Brushes.MediumPurple),
        DisplayInk.ModulationText => BrushFor("Brush.Modulation.Text", Brushes.MediumPurple),
        DisplayInk.Good => BrushFor("Brush.Status.Ok", Brushes.SeaGreen),
        DisplayInk.GoodText => BrushFor("Brush.Status.Ok.Text", Brushes.SeaGreen),
        DisplayInk.Teal => BrushFor("Brush.Track.Teal", Brushes.Teal),
        DisplayInk.Amber => BrushFor("Brush.Track.Amber", Brushes.Goldenrod),
        DisplayInk.Border => BrushFor("Brush.Border", Brushes.Gray),
        DisplayInk.Panel => BrushFor("Brush.Surface.Panel", Brushes.Black),
        _ => BrushFor("Brush.Text.Secondary", Brushes.Gray),
    };

    private Brush BrushFor(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
}
