using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Routing;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichenfläche der Routing-Ansicht: Knoten in Spalten (Eingänge → Spuren → Busse → Master → Ausgänge) und
/// Verbindungen als Kurven (Hauptweg durchgezogen mit Pfeil, Send gestrichelt, Sidechain gepunktet, Eingang dünn).
/// Knoten ziehen = verschieben, vom rechten Rand ziehen = verbinden, Klick auf eine Linie = wählen, Entf = trennen,
/// Doppelklick auf einen Knoten = Kanal im Mixer öffnen.
/// </summary>
public sealed class RoutingCanvas : FrameworkElement
{
    /// <summary>Ansicht.</summary>
    public static readonly DependencyProperty RoutingProperty = DependencyProperty.Register(
        nameof(Routing), typeof(RoutingViewModel), typeof(RoutingCanvas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnRoutingChanged));

    /// <summary>Fläche der Knoten.</summary>
    public static readonly DependencyProperty NodeFillProperty = Register(nameof(NodeFill), Brushes.White);

    /// <summary>Rahmen der Knoten.</summary>
    public static readonly DependencyProperty NodeBorderProperty = Register(nameof(NodeBorder), Brushes.LightGray);

    /// <summary>Text.</summary>
    public static readonly DependencyProperty TextBrushProperty = Register(nameof(TextBrush), Brushes.Black);

    /// <summary>Zweite Zeile, Spaltenüberschriften, Hauptweg.</summary>
    public static readonly DependencyProperty SecondaryTextBrushProperty = Register(nameof(SecondaryTextBrush), Brushes.Gray);

    /// <summary>Akzent (Auswahl, Send).</summary>
    public static readonly DependencyProperty AccentBrushProperty = Register(nameof(AccentBrush), Brushes.RoyalBlue);

    /// <summary>Sidechain.</summary>
    public static readonly DependencyProperty SidechainBrushProperty = Register(nameof(SidechainBrush), Brushes.DarkOrange);

    /// <summary>Hintergrund der Beschriftungen an den Linien.</summary>
    public static readonly DependencyProperty LabelFillProperty = Register(nameof(LabelFill), Brushes.White);

    /// <summary>Schriftgröße.</summary>
    public static readonly DependencyProperty LabelFontSizeProperty = DependencyProperty.Register(
        nameof(LabelFontSize), typeof(double), typeof(RoutingCanvas), new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double HandleRadius = 5.0;
    private const double HandleHitRadius = 9.0;
    private const double LineHitDistance = 6.0;
    private const double MinimumDragDistancePixels = 3.0;
    private const double ColumnTitleTop = 8.0;

    private readonly List<INotifyPropertyChanged> _observedNodes = [];
    private RoutingNodeViewModel? _movingNode;
    private RoutingNodeViewModel? _connectingNode;
    private Point _dragStart;
    private Point _dragCurrent;
    private Vector _moveOffset;
    private bool _hasMoved;

    /// <summary>Erzeugt die Fläche.</summary>
    public RoutingCanvas()
    {
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
    }

    /// <summary>Ansicht.</summary>
    public RoutingViewModel? Routing
    {
        get => (RoutingViewModel?)GetValue(RoutingProperty);
        set => SetValue(RoutingProperty, value);
    }

    /// <summary>Fläche der Knoten.</summary>
    public Brush NodeFill
    {
        get => (Brush)GetValue(NodeFillProperty);
        set => SetValue(NodeFillProperty, value);
    }

    /// <summary>Rahmen der Knoten.</summary>
    public Brush NodeBorder
    {
        get => (Brush)GetValue(NodeBorderProperty);
        set => SetValue(NodeBorderProperty, value);
    }

    /// <summary>Text.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Zweite Zeile, Hauptweg.</summary>
    public Brush SecondaryTextBrush
    {
        get => (Brush)GetValue(SecondaryTextBrushProperty);
        set => SetValue(SecondaryTextBrushProperty, value);
    }

    /// <summary>Akzent.</summary>
    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>Sidechain.</summary>
    public Brush SidechainBrush
    {
        get => (Brush)GetValue(SidechainBrushProperty);
        set => SetValue(SidechainBrushProperty, value);
    }

    /// <summary>Hintergrund der Beschriftungen.</summary>
    public Brush LabelFill
    {
        get => (Brush)GetValue(LabelFillProperty);
        set => SetValue(LabelFillProperty, value);
    }

    /// <summary>Schriftgröße.</summary>
    public double LabelFontSize
    {
        get => (double)GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => Routing is RoutingViewModel routing ? new Size(routing.CanvasWidth, routing.CanvasHeight) : new Size(0, 0);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (Routing is not RoutingViewModel routing)
        {
            return;
        }

        foreach ((double x, string title) in routing.ColumnTitles)
        {
            drawingContext.DrawText(CreateText(title.ToUpper(CultureInfo.CurrentCulture), SecondaryTextBrush, LabelFontSize - 1, FontWeights.SemiBold), new Point(x, ColumnTitleTop));
        }

        foreach (RoutingConnectionViewModel connection in routing.Connections)
        {
            DrawConnection(drawingContext, connection);
        }

        foreach (RoutingNodeViewModel node in routing.Nodes)
        {
            DrawNode(drawingContext, node);
        }

        if (_connectingNode is not null && _hasMoved)
        {
            Pen previewPen = new(AccentBrush, 2) { DashStyle = DashStyles.Dash };
            previewPen.Freeze();
            drawingContext.DrawGeometry(null, previewPen, Bezier(OutputPort(_connectingNode), _dragCurrent));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (Routing is not RoutingViewModel routing)
        {
            return;
        }

        Focus();
        Point position = e.GetPosition(this);
        _dragStart = position;
        _dragCurrent = position;
        _hasMoved = false;
        RoutingNodeViewModel? handleNode = routing.Nodes.LastOrDefault(node => node.CanStartConnection && (OutputPort(node) - position).Length <= HandleHitRadius);
        RoutingNodeViewModel? hitNode = HitTestNode(position);
        if (handleNode is not null)
        {
            _connectingNode = handleNode;
            CaptureMouse();
        }
        else if (hitNode is not null)
        {
            if (e.ClickCount == 2)
            {
                routing.OpenInMixer(hitNode);
                e.Handled = true;
                return;
            }

            routing.SelectedNode = hitNode;
            _movingNode = hitNode;
            _moveOffset = position - new Point(hitNode.X, hitNode.Y);
            CaptureMouse();
        }
        else
        {
            routing.SelectedConnection = HitTestConnection(position);
            if (routing.SelectedConnection is null)
            {
                routing.SelectedNode = null;
            }
        }

        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (Routing is not RoutingViewModel routing)
        {
            return;
        }

        Point position = e.GetPosition(this);
        if (!IsMouseCaptured)
        {
            bool isOverHandle = routing.Nodes.Any(node => node.CanStartConnection && (OutputPort(node) - position).Length <= HandleHitRadius);
            Cursor = isOverHandle ? Cursors.Cross : HitTestNode(position) is not null ? Cursors.SizeAll : HitTestConnection(position) is not null ? Cursors.Hand : null;
            return;
        }

        if (!_hasMoved && (position - _dragStart).Length < MinimumDragDistancePixels)
        {
            return;
        }

        _hasMoved = true;
        _dragCurrent = position;
        if (_movingNode is not null)
        {
            routing.MoveNode(_movingNode, position.X - _moveOffset.X, position.Y - _moveOffset.Y);
        }

        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured)
        {
            return;
        }

        ReleaseMouseCapture();
        if (Routing is RoutingViewModel routing)
        {
            if (_movingNode is not null && _hasMoved)
            {
                routing.CommitNodePosition(_movingNode);
                InvalidateMeasure();
            }
            else if (_connectingNode is not null && _hasMoved && HitTestNode(e.GetPosition(this)) is RoutingNodeViewModel destination)
            {
                RoutingNodeViewModel source = _connectingNode;
                _connectingNode = null;
                routing.Connect(source, destination);
            }
        }

        _movingNode = null;
        _connectingNode = null;
        _hasMoved = false;
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.Key is Key.Delete or Key.Back && Routing?.DeleteSelectedCommand.CanExecute(null) == true)
        {
            Routing.DeleteSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static DependencyProperty Register(string name, Brush defaultBrush) => DependencyProperty.Register(
        name, typeof(Brush), typeof(RoutingCanvas), new FrameworkPropertyMetadata(defaultBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    private static void OnRoutingChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        RoutingCanvas canvas = (RoutingCanvas)dependencyObject;
        if (changeArguments.OldValue is RoutingViewModel oldRouting)
        {
            oldRouting.Nodes.CollectionChanged -= canvas.OnCollectionChanged;
            oldRouting.Connections.CollectionChanged -= canvas.OnCollectionChanged;
            oldRouting.PropertyChanged -= canvas.OnItemChanged;
        }

        if (changeArguments.NewValue is RoutingViewModel newRouting)
        {
            newRouting.Nodes.CollectionChanged += canvas.OnCollectionChanged;
            newRouting.Connections.CollectionChanged += canvas.OnCollectionChanged;
            newRouting.PropertyChanged += canvas.OnItemChanged;
        }

        canvas.ObserveItems();
    }

    private static Point OutputPort(RoutingNodeViewModel node) => new(node.X + RoutingNodeViewModel.NodeWidth, node.Y + (RoutingNodeViewModel.NodeHeight / 2));

    private static Point InputPort(RoutingNodeViewModel node) => new(node.X, node.Y + (RoutingNodeViewModel.NodeHeight / 2));

    private static Geometry Bezier(Point start, Point end)
    {
        double handle = Math.Max(40.0, Math.Abs(end.X - start.X) / 2.0);
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(start, isFilled: false, isClosed: false);
            context.BezierTo(new Point(start.X + handle, start.Y), new Point(end.X - handle, end.Y), end, isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point BezierPoint(Point start, Point end, double t)
    {
        double handle = Math.Max(40.0, Math.Abs(end.X - start.X) / 2.0);
        Point control1 = new(start.X + handle, start.Y);
        Point control2 = new(end.X - handle, end.Y);
        double u = 1 - t;
        return new Point(
            (u * u * u * start.X) + (3 * u * u * t * control1.X) + (3 * u * t * t * control2.X) + (t * t * t * end.X),
            (u * u * u * start.Y) + (3 * u * u * t * control1.Y) + (3 * u * t * t * control2.Y) + (t * t * t * end.Y));
    }

    private static double DistanceToSegment(Point point, Point segmentStart, Point segmentEnd)
    {
        Vector segment = segmentEnd - segmentStart;
        double lengthSquared = segment.LengthSquared;
        if (lengthSquared < 1e-9)
        {
            return (point - segmentStart).Length;
        }

        double t = Math.Clamp(((point - segmentStart) * segment) / lengthSquared, 0.0, 1.0);
        return (point - (segmentStart + (t * segment))).Length;
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs changeArguments)
    {
        ObserveItems();
        InvalidateMeasure();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (sender is RoutingViewModel && changeArguments.PropertyName is nameof(RoutingViewModel.CanvasWidth) or nameof(RoutingViewModel.CanvasHeight))
        {
            InvalidateMeasure();
        }

        InvalidateVisual();
    }

    private void ObserveItems()
    {
        foreach (INotifyPropertyChanged item in _observedNodes)
        {
            item.PropertyChanged -= OnItemChanged;
        }

        _observedNodes.Clear();
        if (Routing is RoutingViewModel routing)
        {
            foreach (INotifyPropertyChanged item in routing.Nodes.Cast<INotifyPropertyChanged>().Concat(routing.Connections))
            {
                item.PropertyChanged += OnItemChanged;
                _observedNodes.Add(item);
            }
        }

        InvalidateVisual();
    }

    private void DrawConnection(DrawingContext drawingContext, RoutingConnectionViewModel connection)
    {
        Point start = OutputPort(connection.Source);
        Point end = InputPort(connection.Destination);
        double thickness = connection.IsSelected ? 3.0 : connection.Kind == RoutingConnectionKind.Input ? 1.2 : 1.6;
        Pen pen = connection.Kind switch
        {
            RoutingConnectionKind.Send => new Pen(AccentBrush, thickness) { DashStyle = new DashStyle([5, 4], 0) },
            RoutingConnectionKind.Sidechain or RoutingConnectionKind.Voice => new Pen(SidechainBrush, thickness) { DashStyle = new DashStyle([2, 3], 0) },
            RoutingConnectionKind.Input => new Pen(NodeBorder, thickness + 0.4),
            _ => new Pen(SecondaryTextBrush, thickness),
        };
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, Bezier(start, end));
        if (connection.Kind == RoutingConnectionKind.Main)
        {
            StreamGeometry arrow = new();
            using (StreamGeometryContext context = arrow.Open())
            {
                context.BeginFigure(end, isFilled: true, isClosed: true);
                context.LineTo(new Point(end.X - 8, end.Y - 4), isStroked: false, isSmoothJoin: false);
                context.LineTo(new Point(end.X - 8, end.Y + 4), isStroked: false, isSmoothJoin: false);
            }

            arrow.Freeze();
            drawingContext.DrawGeometry(SecondaryTextBrush, null, arrow);
        }

        if (connection.Label.Length > 0)
        {
            Point middle = BezierPoint(start, end, 0.5);
            Brush labelBrush = connection.Kind is RoutingConnectionKind.Sidechain or RoutingConnectionKind.Voice ? SidechainBrush : AccentBrush;
            FormattedText label = CreateText(connection.Label, labelBrush, LabelFontSize - 1, FontWeights.SemiBold);
            Rect labelRect = new(middle.X - (label.Width / 2) - 4, middle.Y - (label.Height / 2) - 1, label.Width + 8, label.Height + 2);
            drawingContext.DrawRoundedRectangle(LabelFill, null, labelRect, 3, 3);
            drawingContext.DrawText(label, new Point(labelRect.X + 4, labelRect.Y + 1));
        }
    }

    private void DrawNode(DrawingContext drawingContext, RoutingNodeViewModel node)
    {
        Rect bounds = new(node.X, node.Y, RoutingNodeViewModel.NodeWidth, RoutingNodeViewModel.NodeHeight);
        Pen borderPen = new(node.IsSelected ? AccentBrush : NodeBorder, node.IsSelected ? 2 : 1);
        borderPen.Freeze();
        drawingContext.DrawRoundedRectangle(NodeFill, borderPen, bounds, 4, 4);
        Brush colorBrush = TryFindResource(node.ColorResourceKey) as Brush ?? SecondaryTextBrush;
        drawingContext.DrawRoundedRectangle(colorBrush, null, new Rect(bounds.X + 8, bounds.Y + 10, 4, bounds.Height - 20), 2, 2);
        double textLeft = bounds.X + 20;
        double textWidth = bounds.Width - 34;
        FormattedText title = CreateText(node.Title, TextBrush, LabelFontSize, FontWeights.SemiBold);
        title.MaxTextWidth = Math.Max(10, textWidth);
        title.MaxLineCount = 1;
        title.Trimming = TextTrimming.CharacterEllipsis;
        drawingContext.DrawText(title, new Point(textLeft, bounds.Y + 6));
        if (node.Subtitle.Length > 0)
        {
            FormattedText subtitle = CreateText(node.Subtitle, SecondaryTextBrush, LabelFontSize - 1.5, FontWeights.Normal);
            subtitle.MaxTextWidth = Math.Max(10, textWidth);
            subtitle.MaxLineCount = 1;
            subtitle.Trimming = TextTrimming.CharacterEllipsis;
            drawingContext.DrawText(subtitle, new Point(textLeft, bounds.Y + 25));
        }

        if (node.Kind != RoutingNodeKind.Input)
        {
            drawingContext.DrawEllipse(NodeFill, new Pen(NodeBorder, 1.2), InputPort(node), HandleRadius - 1, HandleRadius - 1);
        }

        if (node.CanStartConnection)
        {
            drawingContext.DrawEllipse(AccentBrush, null, OutputPort(node), HandleRadius, HandleRadius);
        }
    }

    private RoutingNodeViewModel? HitTestNode(Point position)
        => Routing?.Nodes.LastOrDefault(node => new Rect(node.X, node.Y, RoutingNodeViewModel.NodeWidth, RoutingNodeViewModel.NodeHeight).Contains(position));

    private RoutingConnectionViewModel? HitTestConnection(Point position)
    {
        if (Routing is not RoutingViewModel routing)
        {
            return null;
        }

        RoutingConnectionViewModel? best = null;
        double bestDistance = LineHitDistance;
        foreach (RoutingConnectionViewModel connection in routing.Connections)
        {
            Point start = OutputPort(connection.Source);
            Point end = InputPort(connection.Destination);
            Point previous = start;
            for (int step = 1; step <= 24; step++)
            {
                Point current = BezierPoint(start, end, step / 24.0);
                double distance = DistanceToSegment(position, previous, current);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = connection;
                }

                previous = current;
            }
        }

        return best;
    }

    private FormattedText CreateText(string text, Brush brush, double fontSize, FontWeight fontWeight)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, fontWeight, FontStretches.Normal),
            Math.Max(8.0, fontSize), brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
