using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.Engine.Automation;
using AF.Mixer.ViewModels.Automation;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichenfläche einer Automationsspur: Raster, Kurve mit Fläche, Punkte (gewählter gefüllt), Band der Modulation und
/// der Wert am Punkt unter der Maus. Bedienung: Klick setzt einen Punkt, Ziehen eines Punkts ändert Position und Wert
/// (Shift = feiner, Alt = ohne Raster), Ziehen auf freier Fläche zeichnet mit dem gewählten Werkzeug, Doppelklick löscht
/// einen Punkt, Rechtsklick wählt die Kurvenform.
/// </summary>
public sealed class AutomationLaneCanvas : TimelineElementBase
{
    /// <summary>Spur.</summary>
    public static readonly DependencyProperty LaneProperty = DependencyProperty.Register(
        nameof(Lane), typeof(AutomationLaneViewModel), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnLaneChanged));

    /// <summary>Farbe der Kurve.</summary>
    public static readonly DependencyProperty CurveBrushProperty = DependencyProperty.Register(
        nameof(CurveBrush), typeof(Brush), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Modulation (Band).</summary>
    public static readonly DependencyProperty ModulationBrushProperty = DependencyProperty.Register(
        nameof(ModulationBrush), typeof(Brush), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund der Punkte und der Wertanzeige.</summary>
    public static readonly DependencyProperty PointFillProperty = DependencyProperty.Register(
        nameof(PointFill), typeof(Brush), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Radius der Punkte.</summary>
    public static readonly DependencyProperty PointRadiusProperty = DependencyProperty.Register(
        nameof(PointRadius), typeof(double), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Deckkraft der Fläche unter der Kurve.</summary>
    public static readonly DependencyProperty AreaOpacityProperty = DependencyProperty.Register(
        nameof(AreaOpacity), typeof(double), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(0.16, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Deckkraft des Modulationsbands.</summary>
    public static readonly DependencyProperty ModulationOpacityProperty = DependencyProperty.Register(
        nameof(ModulationOpacity), typeof(double), typeof(AutomationLaneCanvas),
        new FrameworkPropertyMetadata(0.22, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Werkzeuge und Raster.</summary>
    public static readonly DependencyProperty OwnerViewProperty = DependencyProperty.Register(
        nameof(OwnerView), typeof(AutomationViewModel), typeof(AutomationLaneCanvas), new PropertyMetadata(null));

    private const double VerticalInset = 6.0;
    private const double HitRadius = 7.0;
    private const double MinimumDragDistancePixels = 4.0;
    private const double FineFactor = 0.25;

    private AutomationPointViewModel? _draggedPoint;
    private AutomationPointViewModel? _hoveredPoint;
    private Point _dragStart;
    private double _dragStartNormalized;
    private bool _isDrawing;
    private bool _hasMoved;
    private Point _drawCurrent;

    /// <summary>Erzeugt die Fläche.</summary>
    public AutomationLaneCanvas()
    {
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
    }

    /// <summary>Spur.</summary>
    public AutomationLaneViewModel? Lane
    {
        get => (AutomationLaneViewModel?)GetValue(LaneProperty);
        set => SetValue(LaneProperty, value);
    }

    /// <summary>Farbe der Kurve.</summary>
    public Brush CurveBrush
    {
        get => (Brush)GetValue(CurveBrushProperty);
        set => SetValue(CurveBrushProperty, value);
    }

    /// <summary>Farbe der Modulation.</summary>
    public Brush ModulationBrush
    {
        get => (Brush)GetValue(ModulationBrushProperty);
        set => SetValue(ModulationBrushProperty, value);
    }

    /// <summary>Hintergrund der Punkte.</summary>
    public Brush PointFill
    {
        get => (Brush)GetValue(PointFillProperty);
        set => SetValue(PointFillProperty, value);
    }

    /// <summary>Radius der Punkte.</summary>
    public double PointRadius
    {
        get => (double)GetValue(PointRadiusProperty);
        set => SetValue(PointRadiusProperty, value);
    }

    /// <summary>Deckkraft der Fläche.</summary>
    public double AreaOpacity
    {
        get => (double)GetValue(AreaOpacityProperty);
        set => SetValue(AreaOpacityProperty, value);
    }

    /// <summary>Deckkraft des Modulationsbands.</summary>
    public double ModulationOpacity
    {
        get => (double)GetValue(ModulationOpacityProperty);
        set => SetValue(ModulationOpacityProperty, value);
    }

    /// <summary>Werkzeuge und Raster.</summary>
    public AutomationViewModel? OwnerView
    {
        get => (AutomationViewModel?)GetValue(OwnerViewProperty);
        set => SetValue(OwnerViewProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, width, height));
        DrawBeatGrid(drawingContext, 0, height);
        if (Lane is not AutomationLaneViewModel lane)
        {
            return;
        }

        AutomationCurve curve = lane.CreateCurve();

        // Modulationsband um die Kurve.
        if (lane.HasModulation)
        {
            double bandHalf = lane.ModulationDepth * (height - (2 * VerticalInset)) * 0.5;
            Brush bandBrush = WithOpacity(ModulationBrush, ModulationOpacity);
            StreamGeometry band = new();
            using (StreamGeometryContext context = band.Open())
            {
                List<Point> upper = [];
                List<Point> lower = [];
                for (double x = 0; x <= width + 2; x += 3)
                {
                    double y = NormalizedToY(lane.NormalizedValueAt(PixelToBeat(x), curve));
                    upper.Add(new Point(x, Math.Max(0, y - bandHalf)));
                    lower.Add(new Point(x, Math.Min(height, y + bandHalf)));
                }

                context.BeginFigure(upper[0], isFilled: true, isClosed: true);
                context.PolyLineTo(upper, isStroked: false, isSmoothJoin: false);
                lower.Reverse();
                context.PolyLineTo(lower, isStroked: false, isSmoothJoin: false);
            }

            band.Freeze();
            drawingContext.DrawGeometry(bandBrush, null, band);
            FormattedText modulationLabel = CreateLabel(lane.ModulationText, ModulationBrush, LabelFontSize, FontWeights.SemiBold);
            drawingContext.DrawText(modulationLabel, new Point(6, 2));
        }

        // Kurve und Fläche.
        List<Point> curvePoints = [];
        for (double x = 0; x <= width + 2; x += 2)
        {
            curvePoints.Add(new Point(x, NormalizedToY(lane.NormalizedValueAt(PixelToBeat(x), curve))));
        }

        StreamGeometry area = new();
        using (StreamGeometryContext context = area.Open())
        {
            context.BeginFigure(new Point(0, height), isFilled: true, isClosed: true);
            context.PolyLineTo(curvePoints, isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(curvePoints[^1].X, height), isStroked: false, isSmoothJoin: false);
        }

        area.Freeze();
        drawingContext.DrawGeometry(WithOpacity(CurveBrush, AreaOpacity), null, area);
        StreamGeometry line = new();
        using (StreamGeometryContext context = line.Open())
        {
            context.BeginFigure(curvePoints[0], isFilled: false, isClosed: false);
            context.PolyLineTo(curvePoints, isStroked: true, isSmoothJoin: true);
        }

        line.Freeze();
        Pen curvePen = CreateFrozenPen(lane.Definition.Points.Count == 0 ? WithOpacity(CurveBrush, 0.45) : CurveBrush, 2.0);
        drawingContext.DrawGeometry(null, curvePen, line);

        // Punkte.
        Pen pointPen = CreateFrozenPen(CurveBrush, 1.6);
        foreach (AutomationPointViewModel point in lane.Points)
        {
            double x = BeatToPixel(point.Beat);
            if (x < -PointRadius || x > width + PointRadius)
            {
                continue;
            }

            double y = NormalizedToY(lane.Info.ToNormalized(point.Definition.Value + lane.Definition.TrimOffset));
            drawingContext.DrawEllipse(point.IsSelected ? CurveBrush : PointFill, pointPen, new Point(x, y), PointRadius, PointRadius);
        }

        // Vorschau beim Zeichnen.
        if (_isDrawing && _hasMoved)
        {
            Pen previewPen = new(ModulationBrush, 1.5) { DashStyle = DashStyles.Dash };
            previewPen.Freeze();
            drawingContext.DrawLine(previewPen, _dragStart, _drawCurrent);
        }

        // Wert am Punkt unter der Maus bzw. am gezogenen Punkt („Refrain +1,8 dB“).
        AutomationPointViewModel? labelPoint = _draggedPoint ?? _hoveredPoint;
        if (labelPoint is not null)
        {
            string labelText = SectionNameAt(labelPoint.Beat) is string sectionName ? sectionName + " " + labelPoint.ValueText : labelPoint.ValueText;
            FormattedText valueLabel = CreateLabel(labelText, TextBrush, LabelFontSize, FontWeights.SemiBold);
            double x = Math.Clamp(BeatToPixel(labelPoint.Beat) + 8, 2, Math.Max(2, width - valueLabel.Width - 10));
            double y = Math.Clamp(NormalizedToY(lane.Info.ToNormalized(labelPoint.Definition.Value + lane.Definition.TrimOffset)) - valueLabel.Height - 8, 2, Math.Max(2, height - valueLabel.Height - 4));
            drawingContext.DrawRoundedRectangle(PointFill, CreateFrozenPen(BarLineBrush, 1), new Rect(x - 4, y - 2, valueLabel.Width + 8, valueLabel.Height + 4), 3, 3);
            drawingContext.DrawText(valueLabel, new Point(x, y));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (Lane is not AutomationLaneViewModel lane)
        {
            return;
        }

        Focus();
        Point position = e.GetPosition(this);
        AutomationPointViewModel? hitPoint = HitTestPoint(position);
        if (e.ClickCount == 2 && hitPoint is not null)
        {
            lane.DeletePoint(hitPoint);
            _draggedPoint = null;
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        _dragStart = position;
        _drawCurrent = position;
        _hasMoved = false;
        if (hitPoint is not null)
        {
            lane.SelectedPoint = hitPoint;
            _draggedPoint = hitPoint;
            _dragStartNormalized = hitPoint.NormalizedValue;
            lane.BeginEdit();
        }
        else
        {
            _isDrawing = true;
        }

        CaptureMouse();
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (Lane is not AutomationLaneViewModel lane)
        {
            return;
        }

        Point position = e.GetPosition(this);
        if (!IsMouseCaptured)
        {
            AutomationPointViewModel? hovered = HitTestPoint(position);
            if (!ReferenceEquals(hovered, _hoveredPoint))
            {
                _hoveredPoint = hovered;
                Cursor = hovered is null ? Cursors.Cross : Cursors.Hand;
                InvalidateVisual();
            }

            return;
        }

        if (!_hasMoved && (position - _dragStart).Length < MinimumDragDistancePixels)
        {
            return;
        }

        _hasMoved = true;
        bool isFine = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        bool snaps = !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) && !isFine;
        if (_draggedPoint is not null)
        {
            double normalized = isFine
                ? _dragStartNormalized + ((YToNormalized(position.Y) - YToNormalized(_dragStart.Y)) * FineFactor)
                : YToNormalized(position.Y);
            double beat = isFine ? _draggedPoint.Beat : PixelToBeat(position.X);
            lane.MovePoint(_draggedPoint, beat, Math.Clamp(normalized, 0.0, 1.0), snaps);
            _draggedPoint = lane.SelectedPoint;
        }
        else
        {
            _drawCurrent = position;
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
        if (Lane is AutomationLaneViewModel lane)
        {
            Point position = e.GetPosition(this);
            bool snaps = !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
            if (_draggedPoint is not null)
            {
                lane.EndEdit("Edit_AutomationMove");
            }
            else if (_isDrawing && _hasMoved)
            {
                lane.DrawRange(PixelToBeat(_dragStart.X), PixelToBeat(position.X), YToNormalized(_dragStart.Y), YToNormalized(position.Y));
            }
            else if (_isDrawing)
            {
                lane.AddPoint(PixelToBeat(position.X), YToNormalized(position.Y), snaps);
                lane.EndEdit("Edit_AutomationAdd");
            }
        }

        _draggedPoint = null;
        _isDrawing = false;
        _hasMoved = false;
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseRightButtonUp(e);
        if (Lane is not AutomationLaneViewModel lane)
        {
            return;
        }

        AutomationPointViewModel? hitPoint = HitTestPoint(e.GetPosition(this));
        if (hitPoint is not null)
        {
            lane.SelectedPoint = hitPoint;
        }

        ContextMenu menu = new()
        {
            Style = (Style)FindResource("ContextMenu.Bound"),
            ItemsSource = hitPoint is null ? lane.ContextMenu : lane.ShapeMenu(hitPoint),
            PlacementTarget = this,
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
        };
        menu.IsOpen = true;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredPoint is not null)
        {
            _hoveredPoint = null;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.Key is Key.Delete or Key.Back && Lane?.SelectedPoint is AutomationPointViewModel selected)
        {
            Lane.DeletePoint(selected);
            e.Handled = true;
        }
    }

    private static void OnLaneChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        AutomationLaneCanvas canvas = (AutomationLaneCanvas)dependencyObject;
        if (changeArguments.OldValue is INotifyPropertyChanged oldLane)
        {
            oldLane.PropertyChanged -= canvas.OnLanePropertyChanged;
        }

        if (changeArguments.NewValue is INotifyPropertyChanged newLane)
        {
            newLane.PropertyChanged += canvas.OnLanePropertyChanged;
        }
    }

    private void OnLanePropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName is nameof(AutomationLaneViewModel.Version) or nameof(AutomationLaneViewModel.ModulationText)
            or nameof(AutomationLaneViewModel.ModulationDepth) or nameof(AutomationLaneViewModel.Subtitle) or null or "")
        {
            InvalidateVisual();
        }
    }

    private double NormalizedToY(double normalized) => VerticalInset + ((1.0 - Math.Clamp(normalized, 0.0, 1.0)) * Math.Max(1.0, ActualHeight - (2 * VerticalInset)));

    private double YToNormalized(double y) => Math.Clamp(1.0 - ((y - VerticalInset) / Math.Max(1.0, ActualHeight - (2 * VerticalInset))), 0.0, 1.0);

    private AutomationPointViewModel? HitTestPoint(Point position)
    {
        if (Lane is not AutomationLaneViewModel lane)
        {
            return null;
        }

        AutomationPointViewModel? best = null;
        double bestDistance = HitRadius;
        foreach (AutomationPointViewModel point in lane.Points)
        {
            double distance = (new Point(BeatToPixel(point.Beat), NormalizedToY(lane.Info.ToNormalized(point.Definition.Value + lane.Definition.TrimOffset))) - position).Length;
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = point;
            }
        }

        return best;
    }

    private string? SectionNameAt(double beat) => OwnerView?.SectionNameAt(beat);
}
