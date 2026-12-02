using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Algorithmus-Diagramm des FM-Editors: Operatoren als Kästchen (Träger unten, Akzentrahmen), Verbindungen als Linien
/// (gestrichelt: Wert aus dem vorigen Sample), die Rückkopplung als Schleife. Klick auf einen Operator wählt ihn.
/// </summary>
public sealed class FmAlgorithmView : FrameworkElement
{
    /// <summary>Knoten.</summary>
    public static readonly DependencyProperty NodesProperty = DependencyProperty.Register(
        nameof(Nodes), typeof(IReadOnlyList<FmDiagramNode>), typeof(FmAlgorithmView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Verbindungen.</summary>
    public static readonly DependencyProperty EdgesProperty = DependencyProperty.Register(
        nameof(Edges), typeof(IReadOnlyList<FmDiagramEdge>), typeof(FmAlgorithmView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Befehl beim Klick auf einen Operator (Parameter: Nummer).</summary>
    public static readonly DependencyProperty SelectCommandProperty = DependencyProperty.Register(
        nameof(SelectCommand), typeof(ICommand), typeof(FmAlgorithmView), new PropertyMetadata(null));

    /// <summary>Farbe der Linien und Modulator-Rahmen.</summary>
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(FmAlgorithmView), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Akzentfarbe (Träger, Auswahl, Rückkopplung).</summary>
    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(FmAlgorithmView), new FrameworkPropertyMetadata(Brushes.RoyalBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Füllung der Kästchen.</summary>
    public static readonly DependencyProperty NodeFillProperty = DependencyProperty.Register(
        nameof(NodeFill), typeof(Brush), typeof(FmAlgorithmView), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Füllung des gewählten Kästchens.</summary>
    public static readonly DependencyProperty SelectedFillProperty = DependencyProperty.Register(
        nameof(SelectedFill), typeof(Brush), typeof(FmAlgorithmView), new FrameworkPropertyMetadata(Brushes.AliceBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schriftfarbe.</summary>
    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush), typeof(Brush), typeof(FmAlgorithmView), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double NodeWidth = 34.0;
    private const double NodeHeight = 24.0;
    private const double Margin = 10.0;
    private const double OutputBarHeight = 16.0;

    /// <summary>Knoten.</summary>
    public IReadOnlyList<FmDiagramNode>? Nodes
    {
        get => (IReadOnlyList<FmDiagramNode>?)GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    /// <summary>Verbindungen.</summary>
    public IReadOnlyList<FmDiagramEdge>? Edges
    {
        get => (IReadOnlyList<FmDiagramEdge>?)GetValue(EdgesProperty);
        set => SetValue(EdgesProperty, value);
    }

    /// <summary>Befehl beim Klick auf einen Operator.</summary>
    public ICommand? SelectCommand
    {
        get => (ICommand?)GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    /// <summary>Linienfarbe.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>Akzentfarbe.</summary>
    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>Füllung der Kästchen.</summary>
    public Brush NodeFill
    {
        get => (Brush)GetValue(NodeFillProperty);
        set => SetValue(NodeFillProperty, value);
    }

    /// <summary>Füllung des gewählten Kästchens.</summary>
    public Brush SelectedFill
    {
        get => (Brush)GetValue(SelectedFillProperty);
        set => SetValue(SelectedFillProperty, value);
    }

    /// <summary>Schriftfarbe.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        IReadOnlyList<FmDiagramNode>? nodes = Nodes;
        if (nodes is null || nodes.Count == 0 || ActualWidth < NodeWidth * 2 || ActualHeight < NodeHeight * 3)
        {
            return;
        }

        Dictionary<int, Rect> boxes = nodes.ToDictionary(node => node.Number, BoxFor);
        Pen linePen = Frozen(new Pen(LineBrush, 1.4));
        Pen delayedPen = Frozen(new Pen(LineBrush, 1.2) { DashStyle = DashStyles.Dash });
        Pen accentPen = Frozen(new Pen(AccentBrush, 1.6));

        // Ausgang unten und die Linien der Träger dorthin.
        double outputTop = ActualHeight - Margin - OutputBarHeight;
        drawingContext.DrawRoundedRectangle(NodeFill, linePen, new Rect(Margin, outputTop, ActualWidth - (2 * Margin), OutputBarHeight), 3, 3);
        foreach (FmDiagramNode node in nodes.Where(node => node.IsCarrier && node.IsEnabled))
        {
            Rect box = boxes[node.Number];
            drawingContext.DrawLine(linePen, new Point(box.Left + (box.Width / 2), box.Bottom), new Point(box.Left + (box.Width / 2), outputTop));
        }

        foreach (FmDiagramEdge edge in Edges ?? Array.Empty<FmDiagramEdge>())
        {
            if (!boxes.TryGetValue(edge.Modulator, out Rect from) || !boxes.TryGetValue(edge.Target, out Rect to))
            {
                continue;
            }

            if (edge.IsFeedback || edge.Modulator == edge.Target)
            {
                DrawLoop(drawingContext, from, to, edge.IsFeedback ? accentPen : delayedPen);
                continue;
            }

            Point start = new(from.Left + (from.Width / 2), from.Bottom);
            Point end = new(to.Left + (to.Width / 2), to.Top);
            bool isBelow = to.Top > from.Bottom;
            if (!isBelow)
            {
                // Ziel liegt nicht darunter: seitlich herum, gestrichelt (Wert aus dem vorigen Sample).
                start = new Point(from.Right, from.Top + (from.Height / 2));
                end = new Point(to.Right, to.Top + (to.Height / 2));
            }

            Pen pen = edge.Target >= edge.Modulator ? delayedPen : linePen;
            if (Math.Abs(edge.Depth - 1.0) > 0.01)
            {
                pen = Frozen(new Pen(pen.Brush, Math.Clamp(edge.Depth * 1.4, 0.6, 3.0)) { DashStyle = pen.DashStyle });
            }

            if (isBelow)
            {
                drawingContext.DrawLine(pen, start, end);
            }
            else
            {
                double sideX = Math.Max(start.X, end.X) + 10;
                drawingContext.DrawGeometry(null, pen, Geometry.Parse(string.Create(CultureInfo.InvariantCulture,
                    $"M{start.X},{start.Y} L{sideX},{start.Y} L{sideX},{end.Y} L{end.X},{end.Y}")));
            }

            DrawArrowHead(drawingContext, end, isBelow ? new Vector(0, 1) : new Vector(-1, 0), pen.Brush);
        }

        Typeface typeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (FmDiagramNode node in nodes)
        {
            Rect box = boxes[node.Number];
            Brush border = node.IsSelected || node.IsCarrier ? AccentBrush : LineBrush;
            Pen boxPen = Frozen(new Pen(border, node.IsSelected ? 2.4 : 1.4));
            drawingContext.PushOpacity(node.IsEnabled ? 1.0 : 0.4);
            drawingContext.DrawRoundedRectangle(node.IsSelected ? SelectedFill : NodeFill, boxPen, box, 3, 3);
            FormattedText label = new(node.Number.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 12, TextBrush, pixelsPerDip);
            drawingContext.DrawText(label, new Point(box.Left + ((box.Width - label.Width) / 2), box.Top + ((box.Height - label.Height) / 2)));
            drawingContext.Pop();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Point position = e.GetPosition(this);
        FmDiagramNode? hit = Nodes?.FirstOrDefault(node => BoxFor(node).Contains(position));
        if (hit is not null && SelectCommand?.CanExecute(hit.Number) == true)
        {
            SelectCommand.Execute(hit.Number);
            e.Handled = true;
        }
    }

    private static Pen Frozen(Pen pen)
    {
        pen.Freeze();
        return pen;
    }

    private static void DrawArrowHead(DrawingContext drawingContext, Point tip, Vector direction, Brush brush)
    {
        direction.Normalize();
        Vector side = new(-direction.Y, direction.X);
        Point back = tip - (direction * 6);
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(tip, isFilled: true, isClosed: true);
            context.LineTo(back + (side * 3.5), isStroked: true, isSmoothJoin: false);
            context.LineTo(back - (side * 3.5), isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(brush, null, geometry);
    }

    // Schleife rechts am Kästchen: von der Quelle (rechte Seite) hoch und auf das Ziel zurück.
    private static void DrawLoop(DrawingContext drawingContext, Rect from, Rect to, Pen pen)
    {
        double rightX = Math.Max(from.Right, to.Right) + 9;
        double topY = Math.Min(from.Top, to.Top) - 7;
        Point start = new(from.Right, from.Top + (from.Height / 2));
        Point end = new(to.Left + (to.Width * 0.7), to.Top);
        drawingContext.DrawGeometry(null, pen, Geometry.Parse(string.Create(CultureInfo.InvariantCulture,
            $"M{start.X},{start.Y} L{rightX},{start.Y} L{rightX},{topY} L{end.X},{topY} L{end.X},{end.Y}")));
        DrawArrowHead(drawingContext, end, new Vector(0, 1), pen.Brush);
    }

    private Rect BoxFor(FmDiagramNode node)
    {
        double usableWidth = Math.Max(0, ActualWidth - (2 * Margin) - NodeWidth - 18);
        double usableHeight = Math.Max(0, ActualHeight - (2 * Margin) - NodeHeight - OutputBarHeight - 16);
        double left = Margin + (node.X * usableWidth);
        double top = Margin + 6 + (node.Y * usableHeight);
        return new Rect(left, top, NodeWidth, NodeHeight);
    }
}
