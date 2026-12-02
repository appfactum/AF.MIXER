using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Tempo;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Tempospur im Arrangement: Tempokurve (Sprünge als Treppe, gleitende Übergänge als Rampe), Punkte mit Beschriftung,
/// Taktartwechsel als Marken. Bedienung: Doppelklick auf freie Fläche fügt einen Tempowechsel ein, Ziehen eines Punkts
/// ändert Stelle und Tempo (Shift = nur Tempo, fein; Alt = ohne Raster), Doppelklick auf einen Punkt schaltet den
/// gleitenden Übergang, Entf löscht, Rechtsklick öffnet das Menü.
/// </summary>
public sealed class TempoLaneView : TimelineElementBase
{
    /// <summary>Tempospur.</summary>
    public static readonly DependencyProperty TempoTrackProperty = DependencyProperty.Register(
        nameof(TempoTrack), typeof(TempoTrackViewModel), typeof(TempoLaneView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnTempoTrackChanged));

    /// <summary>Farbe der Kurve.</summary>
    public static readonly DependencyProperty CurveBrushProperty = DependencyProperty.Register(
        nameof(CurveBrush), typeof(Brush), typeof(TempoLaneView),
        new FrameworkPropertyMetadata(Brushes.DarkOrange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund der Punkte und Beschriftungen.</summary>
    public static readonly DependencyProperty PointFillProperty = DependencyProperty.Register(
        nameof(PointFill), typeof(Brush), typeof(TempoLaneView),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Taktartmarken.</summary>
    public static readonly DependencyProperty SignatureBrushProperty = DependencyProperty.Register(
        nameof(SignatureBrush), typeof(Brush), typeof(TempoLaneView),
        new FrameworkPropertyMetadata(Brushes.SlateBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Radius der Punkte.</summary>
    public static readonly DependencyProperty PointRadiusProperty = DependencyProperty.Register(
        nameof(PointRadius), typeof(double), typeof(TempoLaneView),
        new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Deckkraft der Fläche unter der Kurve.</summary>
    public static readonly DependencyProperty AreaOpacityProperty = DependencyProperty.Register(
        nameof(AreaOpacity), typeof(double), typeof(TempoLaneView),
        new FrameworkPropertyMetadata(0.14, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double VerticalInset = 8.0;
    private const double HitRadius = 7.0;
    private const double MinimumDragDistancePixels = 3.0;
    private const double FineTempoPerPixel = 0.05;

    private TempoPointViewModel? _draggedPoint;
    private TempoPointViewModel? _hoveredPoint;
    private Point _dragStart;
    private double _dragStartTempo;
    private double _dragStartBeat;
    private bool _hasMoved;

    /// <summary>Erzeugt die Spur.</summary>
    public TempoLaneView()
    {
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
        Cursor = Cursors.Cross;
    }

    /// <summary>Tempospur.</summary>
    public TempoTrackViewModel? TempoTrack
    {
        get => (TempoTrackViewModel?)GetValue(TempoTrackProperty);
        set => SetValue(TempoTrackProperty, value);
    }

    /// <summary>Farbe der Kurve.</summary>
    public Brush CurveBrush
    {
        get => (Brush)GetValue(CurveBrushProperty);
        set => SetValue(CurveBrushProperty, value);
    }

    /// <summary>Hintergrund der Punkte.</summary>
    public Brush PointFill
    {
        get => (Brush)GetValue(PointFillProperty);
        set => SetValue(PointFillProperty, value);
    }

    /// <summary>Farbe der Taktartmarken.</summary>
    public Brush SignatureBrush
    {
        get => (Brush)GetValue(SignatureBrushProperty);
        set => SetValue(SignatureBrushProperty, value);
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

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, width, height));
        DrawBeatGrid(drawingContext, 0, height);
        if (TempoTrack is not TempoTrackViewModel tempoTrack || tempoTrack.Points.Count == 0)
        {
            return;
        }

        // Taktartwechsel als gestrichelte Marke mit Beschriftung.
        Pen signaturePen = new(SignatureBrush, 1.0) { DashStyle = DashStyles.Dash };
        signaturePen.Freeze();
        foreach (TimeSignatureMarker marker in tempoTrack.TimeSignatureMarkers)
        {
            double markerX = Math.Round(BeatToPixel(marker.Beat)) + 0.5;
            if (markerX < -40 || markerX > width + 2)
            {
                continue;
            }

            drawingContext.DrawLine(signaturePen, new Point(markerX, 0), new Point(markerX, height));
            FormattedText markerLabel = CreateLabel(marker.Text, SignatureBrush, LabelFontSize, FontWeights.SemiBold);
            drawingContext.DrawText(markerLabel, new Point(markerX + 3, height - markerLabel.Height - 2));
        }

        // Kurve: zwischen den Punkten waagerecht (Sprung) oder Rampe zum nächsten Punkt.
        List<Point> curvePoints = BuildCurve(tempoTrack, width);
        StreamGeometry area = new();
        using (StreamGeometryContext context = area.Open())
        {
            context.BeginFigure(new Point(curvePoints[0].X, height), isFilled: true, isClosed: true);
            context.PolyLineTo(curvePoints, isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(curvePoints[^1].X, height), isStroked: false, isSmoothJoin: false);
        }

        area.Freeze();
        drawingContext.DrawGeometry(WithOpacity(CurveBrush, AreaOpacity), null, area);
        StreamGeometry line = new();
        using (StreamGeometryContext context = line.Open())
        {
            context.BeginFigure(curvePoints[0], isFilled: false, isClosed: false);
            context.PolyLineTo(curvePoints, isStroked: true, isSmoothJoin: false);
        }

        line.Freeze();
        drawingContext.DrawGeometry(null, CreateFrozenPen(CurveBrush, 2.0), line);

        // Punkte mit Tempo daneben (wenn Platz ist).
        Pen pointPen = CreateFrozenPen(CurveBrush, 1.6);
        double lastLabelRight = double.NegativeInfinity;
        foreach (TempoPointViewModel point in tempoTrack.Points)
        {
            double x = BeatToPixel(point.Beat);
            if (x < -80 || x > width + PointRadius)
            {
                continue;
            }

            double y = TempoToY(tempoTrack, point.BeatsPerMinute);
            drawingContext.DrawEllipse(point.IsSelected ? CurveBrush : PointFill, pointPen, new Point(x, y), PointRadius, PointRadius);
            FormattedText label = CreateLabel(tempoTrack.PointLabel(point), TextBrush, LabelFontSize, FontWeights.Normal);
            double labelX = x + PointRadius + 3;
            if (labelX > lastLabelRight || ReferenceEquals(point, _draggedPoint) || ReferenceEquals(point, _hoveredPoint))
            {
                double labelY = Math.Clamp(y - label.Height - 2, 1, Math.Max(1, height - label.Height - 1));
                drawingContext.DrawText(label, new Point(labelX, labelY));
                lastLabelRight = labelX + label.Width + 6;
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (TempoTrack is not TempoTrackViewModel tempoTrack)
        {
            return;
        }

        Focus();
        Point position = e.GetPosition(this);
        TempoPointViewModel? hitPoint = HitTestPoint(position);
        if (e.ClickCount == 2)
        {
            if (hitPoint is not null)
            {
                tempoTrack.ToggleRamp(hitPoint);
            }
            else
            {
                tempoTrack.AddPoint(SnapBeat(PixelToBeat(position.X)));
            }

            e.Handled = true;
            return;
        }

        tempoTrack.Select(hitPoint);
        if (hitPoint is not null)
        {
            _draggedPoint = hitPoint;
            _dragStart = position;
            _dragStartTempo = hitPoint.BeatsPerMinute;
            _dragStartBeat = hitPoint.Beat;
            _hasMoved = false;
            CaptureMouse();
        }

        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (TempoTrack is not TempoTrackViewModel tempoTrack)
        {
            return;
        }

        Point position = e.GetPosition(this);
        if (!IsMouseCaptured || _draggedPoint is null)
        {
            TempoPointViewModel? hovered = HitTestPoint(position);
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
        double tempo = isFine
            ? _dragStartTempo - ((position.Y - _dragStart.Y) * FineTempoPerPixel)
            : Math.Round(YToTempo(tempoTrack, position.Y));
        double beat = isFine ? _dragStartBeat : PixelToBeat(position.X);
        if (!isFine && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            beat = SnapBeat(beat);
        }

        TempoTrackViewModel.PreviewPoint(_draggedPoint, beat, tempo);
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

        TempoPointViewModel? point = _draggedPoint;
        bool hasMoved = _hasMoved;
        _draggedPoint = null;
        _hasMoved = false;
        ReleaseMouseCapture();
        if (TempoTrack is TempoTrackViewModel tempoTrack && point is not null && hasMoved)
        {
            tempoTrack.MovePoint(point, point.Beat, point.BeatsPerMinute);
        }

        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_draggedPoint is not null && _hasMoved)
        {
            // Abgebrochen (z. B. Fensterwechsel): Vorschau verwerfen.
            _draggedPoint = null;
            _hasMoved = false;
            TempoTrack?.Reload();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseRightButtonUp(e);
        if (TempoTrack is not TempoTrackViewModel tempoTrack)
        {
            return;
        }

        Point position = e.GetPosition(this);
        TempoPointViewModel? hitPoint = HitTestPoint(position);
        if (hitPoint is not null)
        {
            tempoTrack.Select(hitPoint);
        }

        ContextMenu menu = new()
        {
            Style = (Style)FindResource("ContextMenu.Bound"),
            ItemsSource = hitPoint is null ? tempoTrack.LaneMenu(PixelToBeat(position.X)) : tempoTrack.PointMenu(hitPoint),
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
        if (e.Key is Key.Delete or Key.Back && TempoTrack is TempoTrackViewModel tempoTrack)
        {
            tempoTrack.DeleteSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _draggedPoint is not null)
        {
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    private static void OnTempoTrackChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        TempoLaneView view = (TempoLaneView)dependencyObject;
        if (changeArguments.OldValue is TempoTrackViewModel oldTrack)
        {
            oldTrack.PropertyChanged -= view.OnTempoTrackPropertyChanged;
            ((INotifyCollectionChanged)oldTrack.Points).CollectionChanged -= view.OnPointsChanged;
        }

        if (changeArguments.NewValue is TempoTrackViewModel newTrack)
        {
            newTrack.PropertyChanged += view.OnTempoTrackPropertyChanged;
            ((INotifyCollectionChanged)newTrack.Points).CollectionChanged += view.OnPointsChanged;
        }
    }

    private void OnTempoTrackPropertyChanged(object? sender, PropertyChangedEventArgs changeArguments) => InvalidateVisual();

    private void OnPointsChanged(object? sender, NotifyCollectionChangedEventArgs changeArguments) => InvalidateVisual();

    // Kurve als Polylinie über die sichtbare Breite: Treppe an Sprüngen, Rampe (linear im Tempo) zu gleitenden Punkten.
    private List<Point> BuildCurve(TempoTrackViewModel tempoTrack, double width)
    {
        List<Point> curvePoints = [];
        IList<TempoPointViewModel> points = [.. tempoTrack.Points.OrderBy(point => point.Beat)];
        double previousTempo = points[0].BeatsPerMinute;
        curvePoints.Add(new Point(Math.Min(0.0, BeatToPixel(0.0)), TempoToY(tempoTrack, previousTempo)));
        double previousX = BeatToPixel(points[0].Beat);
        for (int pointIndex = 1; pointIndex < points.Count; pointIndex++)
        {
            TempoPointViewModel point = points[pointIndex];
            double x = BeatToPixel(point.Beat);
            double y = TempoToY(tempoTrack, point.BeatsPerMinute);
            if (point.IsRamp)
            {
                curvePoints.Add(new Point(Math.Max(previousX, curvePoints[^1].X), TempoToY(tempoTrack, previousTempo)));
                curvePoints.Add(new Point(x, y));
            }
            else
            {
                curvePoints.Add(new Point(x, TempoToY(tempoTrack, previousTempo)));
                curvePoints.Add(new Point(x, y));
            }

            previousTempo = point.BeatsPerMinute;
            previousX = x;
        }

        curvePoints.Add(new Point(Math.Max(width + 2, curvePoints[^1].X), TempoToY(tempoTrack, previousTempo)));
        return curvePoints;
    }

    private double TempoToY(TempoTrackViewModel tempoTrack, double tempo)
    {
        double range = Math.Max(1.0, tempoTrack.MaximumDisplayTempo - tempoTrack.MinimumDisplayTempo);
        double normalized = Math.Clamp((tempo - tempoTrack.MinimumDisplayTempo) / range, 0.0, 1.0);
        return VerticalInset + ((1.0 - normalized) * Math.Max(1.0, ActualHeight - (2 * VerticalInset)));
    }

    private double YToTempo(TempoTrackViewModel tempoTrack, double y)
    {
        double normalized = Math.Clamp(1.0 - ((y - VerticalInset) / Math.Max(1.0, ActualHeight - (2 * VerticalInset))), 0.0, 1.0);
        return tempoTrack.MinimumDisplayTempo + (normalized * (tempoTrack.MaximumDisplayTempo - tempoTrack.MinimumDisplayTempo));
    }

    // Rastet auf Schläge der Taktart (bei weitem Zoom auf Taktanfänge).
    private double SnapBeat(double beat)
    {
        MeterMap meter = EffectiveMeter;
        double position = Math.Max(0.0, beat);
        MeterSegment segment = meter.SegmentAtBeat(position);
        if (PixelsPerBeat * segment.BeatUnitBeats < 10.0)
        {
            int bar = meter.BarAtBeat(position);
            double barStart = meter.BarStartBeat(bar);
            double nextBarStart = meter.BarStartBeat(bar + 1);
            return position - barStart < nextBarStart - position ? barStart : nextBarStart;
        }

        double unitsFromSegment = Math.Round((position - segment.StartBeat) / segment.BeatUnitBeats);
        return segment.StartBeat + (unitsFromSegment * segment.BeatUnitBeats);
    }

    private TempoPointViewModel? HitTestPoint(Point position)
    {
        if (TempoTrack is not TempoTrackViewModel tempoTrack)
        {
            return null;
        }

        TempoPointViewModel? best = null;
        double bestDistance = HitRadius;
        foreach (TempoPointViewModel point in tempoTrack.Points)
        {
            double distance = (new Point(BeatToPixel(point.Beat), TempoToY(tempoTrack, point.BeatsPerMinute)) - position).Length;
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = point;
            }
        }

        return best;
    }
}
