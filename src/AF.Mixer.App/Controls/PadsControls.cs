using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Wellenform von AF Pads: Minimum/Maximum je Spalte, darüber der Ausschnitt (Start und Ende als ziehbare Linien –
/// das ViewModel rastet sie im Nulldurchgang ein), Grenzen der Stücke und vorgeschlagene Ausschnitte. Ein Klick ohne
/// Ziehen meldet die Stelle (manuelles Zerlegen).
/// </summary>
public sealed class PadWaveformView : FrameworkElement
{
    /// <summary>Minimum/Maximum-Paare (−1 … +1).</summary>
    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks), typeof(IReadOnlyList<double>), typeof(PadWaveformView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beginn des Ausschnitts 0 … 1.</summary>
    public static readonly DependencyProperty StartProperty = DependencyProperty.Register(
        nameof(Start), typeof(double), typeof(PadWaveformView), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Ende des Ausschnitts 0 … 1.</summary>
    public static readonly DependencyProperty EndProperty = DependencyProperty.Register(
        nameof(End), typeof(double), typeof(PadWaveformView), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Grenzen der Stücke 0 … 1 (Seite „Zerlegen“).</summary>
    public static readonly DependencyProperty MarkersProperty = DependencyProperty.Register(
        nameof(Markers), typeof(IReadOnlyList<double>), typeof(PadWaveformView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Vorgeschlagene Ausschnitte (Beginn, Ende) 0 … 1.</summary>
    public static readonly DependencyProperty RegionsProperty = DependencyProperty.Register(
        nameof(Regions), typeof(IReadOnlyList<(double Start, double End)>), typeof(PadWaveformView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Start und Ende zeigen und ziehen lassen.</summary>
    public static readonly DependencyProperty ShowsRangeProperty = DependencyProperty.Register(
        nameof(ShowsRange), typeof(bool), typeof(PadWaveformView), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Wird bei einem Klick ohne Ziehen mit der Stelle 0 … 1 aufgerufen.</summary>
    public static readonly DependencyProperty ClickedProperty = DependencyProperty.Register(
        nameof(Clicked), typeof(Action<double>), typeof(PadWaveformView), new PropertyMetadata(null));

    /// <summary>Ein Stück lässt sich aus der Wellenform ziehen (Daten: Nummer des Stücks, ab 0).</summary>
    public static readonly DependencyProperty DragsSegmentsProperty = DependencyProperty.Register(
        nameof(DragsSegments), typeof(bool), typeof(PadWaveformView), new FrameworkPropertyMetadata(false));

    /// <summary>Nummern der Stücke oben an ihren Grenzen.</summary>
    public static readonly DependencyProperty ShowsSegmentNumbersProperty = DependencyProperty.Register(
        nameof(ShowsSegmentNumbers), typeof(bool), typeof(PadWaveformView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Format beim Ziehen eines Stücks (auch aus den Nummern unter der Wellenform).</summary>
    public const string SliceDragFormat = "AF.Mixer.PadsSlice";

    /// <summary>Gezogene Grenze (Nummer in <see cref="Markers"/>, neue Stelle 0 … 1); null = Grenzen fest.</summary>
    public static readonly DependencyProperty MarkerMovedProperty = DependencyProperty.Register(
        nameof(MarkerMoved), typeof(Action<int, double>), typeof(PadWaveformView), new PropertyMetadata(null));

    /// <summary>Grenzen fest (z. B. Stücke einer Bibliothek): kein Ziehen, keine Griffe.</summary>
    public static readonly DependencyProperty AreMarkersFixedProperty = DependencyProperty.Register(
        nameof(AreMarkersFixed), typeof(bool), typeof(PadWaveformView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double MarkerGrabPixels = 6.0;

    private int _dragging = -1;
    private int _draggingMarker = -1;
    private Point _pressPoint;
    private double _pendingValue = double.NaN;
    private bool _hasDraggedSegment;

    /// <summary>Erstellt das Element.</summary>
    public PadWaveformView()
    {
        Focusable = true;
        Cursor = Cursors.Arrow;
    }

    /// <summary>Minimum/Maximum-Paare.</summary>
    public IReadOnlyList<double>? Peaks
    {
        get => (IReadOnlyList<double>?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    /// <summary>Beginn 0 … 1.</summary>
    public double Start
    {
        get => (double)GetValue(StartProperty);
        set => SetValue(StartProperty, value);
    }

    /// <summary>Ende 0 … 1.</summary>
    public double End
    {
        get => (double)GetValue(EndProperty);
        set => SetValue(EndProperty, value);
    }

    /// <summary>Grenzen der Stücke.</summary>
    public IReadOnlyList<double>? Markers
    {
        get => (IReadOnlyList<double>?)GetValue(MarkersProperty);
        set => SetValue(MarkersProperty, value);
    }

    /// <summary>Vorgeschlagene Ausschnitte.</summary>
    public IReadOnlyList<(double Start, double End)>? Regions
    {
        get => (IReadOnlyList<(double Start, double End)>?)GetValue(RegionsProperty);
        set => SetValue(RegionsProperty, value);
    }

    /// <summary>Start und Ende zeigen.</summary>
    public bool ShowsRange
    {
        get => (bool)GetValue(ShowsRangeProperty);
        set => SetValue(ShowsRangeProperty, value);
    }

    /// <summary>Klick ohne Ziehen.</summary>
    public Action<double>? Clicked
    {
        get => (Action<double>?)GetValue(ClickedProperty);
        set => SetValue(ClickedProperty, value);
    }

    /// <summary>Stücke lassen sich herausziehen.</summary>
    public bool DragsSegments
    {
        get => (bool)GetValue(DragsSegmentsProperty);
        set => SetValue(DragsSegmentsProperty, value);
    }

    /// <summary>Nummern der Stücke zeigen.</summary>
    public bool ShowsSegmentNumbers
    {
        get => (bool)GetValue(ShowsSegmentNumbersProperty);
        set => SetValue(ShowsSegmentNumbersProperty, value);
    }

    /// <summary>Grenzen ziehbar: meldet die gezogene Grenze beim Loslassen.</summary>
    public Action<int, double>? MarkerMoved
    {
        get => (Action<int, double>?)GetValue(MarkerMovedProperty);
        set => SetValue(MarkerMovedProperty, value);
    }

    /// <summary>Grenzen fest (kein Ziehen).</summary>
    public bool AreMarkersFixed
    {
        get => (bool)GetValue(AreMarkersFixedProperty);
        set => SetValue(AreMarkersFixedProperty, value);
    }

    private bool CanMoveMarkers => MarkerMoved is not null && !AreMarkersFixed && !ShowsRange;

    // Grenze unter dem Mauszeiger (nicht die am Anfang); −1: keine.
    private int MarkerNear(double x)
    {
        if (!CanMoveMarkers)
        {
            return -1;
        }

        IReadOnlyList<double> markers = Markers ?? [];
        double width = Math.Max(1.0, ActualWidth);
        int nearest = -1;
        double nearestDistance = MarkerGrabPixels;
        for (int index = 0; index < markers.Count; index++)
        {
            double distance = Math.Abs((markers[index] * width) - x);
            if (markers[index] > 0 && distance <= nearestDistance)
            {
                nearest = index;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>Nummer des Stücks an einer Stelle (0 … 1), nach den Grenzen; −1 ohne Grenzen.</summary>
    public int SegmentAt(double fraction)
    {
        IReadOnlyList<double> markers = Markers ?? [];
        if (markers.Count == 0)
        {
            return -1;
        }

        int index = markers.Count(marker => marker <= fraction + 1e-9) - 1;
        return Math.Clamp(index, 0, markers.Count - 1);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        Brush background = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black;
        Brush wave = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        Brush muted = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Brush marker = TryFindResource("Brush.Status.Warn.Text") as Brush ?? Brushes.Orange;
        drawingContext.DrawRectangle(background, null, new Rect(0, 0, width, height));
        drawingContext.DrawLine(new Pen(muted, 0.5), new Point(0, height / 2), new Point(width, height / 2));

        foreach ((double regionStart, double regionEnd) in Regions ?? [])
        {
            Brush region = new SolidColorBrush(Color.FromArgb(48, 255, 196, 0));
            drawingContext.DrawRectangle(region, null, new Rect(regionStart * width, 0, Math.Max(1, (regionEnd - regionStart) * width), height));
        }

        if (Peaks is { Count: >= 2 } peaks)
        {
            int columns = peaks.Count / 2;
            StreamGeometry geometry = new();
            using (StreamGeometryContext context = geometry.Open())
            {
                for (int column = 0; column < columns; column++)
                {
                    double x = (column + 0.5) * width / columns;
                    double top = (height / 2) - (peaks[(2 * column) + 1] * height * 0.48);
                    double bottom = (height / 2) - (peaks[2 * column] * height * 0.48);
                    context.BeginFigure(new Point(x, top), isFilled: false, isClosed: false);
                    context.LineTo(new Point(x, Math.Max(bottom, top + 1)), isStroked: true, isSmoothJoin: false);
                }
            }

            geometry.Freeze();
            drawingContext.DrawGeometry(null, new Pen(wave, Math.Max(1.0, width / columns)), geometry);
        }

        if (ShowsRange)
        {
            // Außerhalb des Ausschnitts abgedunkelt; Start und Ende als Linien mit Griff.
            Brush shade = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
            double start = _dragging == 0 && !double.IsNaN(_pendingValue) ? _pendingValue : Start;
            double end = _dragging == 1 && !double.IsNaN(_pendingValue) ? _pendingValue : End;
            drawingContext.DrawRectangle(shade, null, new Rect(0, 0, start * width, height));
            drawingContext.DrawRectangle(shade, null, new Rect(end * width, 0, Math.Max(0, (1 - end) * width), height));
            Pen edge = new(TryFindResource("Brush.Text.Primary") as Brush ?? Brushes.White, 2);
            foreach (double position in (double[])[start, end])
            {
                double x = position * width;
                drawingContext.DrawLine(edge, new Point(x, 0), new Point(x, height));
                drawingContext.DrawRectangle(edge.Brush, null, new Rect(x - 4, 0, 8, 8));
            }
        }

        IReadOnlyList<double> markers = Markers ?? [];
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double MarkerX(int index) => (index == _draggingMarker && !double.IsNaN(_pendingValue) ? _pendingValue : markers[index]) * width;
        for (int index = 0; index < markers.Count; index++)
        {
            double x = MarkerX(index);
            drawingContext.DrawLine(new Pen(marker, index == _draggingMarker ? 2.5 : 1.5), new Point(x, 0), new Point(x, height));
            if (CanMoveMarkers && markers[index] > 0)
            {
                // Griff oben: zeigt, dass die Grenze ziehbar ist.
                drawingContext.DrawRectangle(marker, null, new Rect(x - 3, 0, 6, 6));
            }

            double next = index + 1 < markers.Count ? MarkerX(index + 1) : width;
            if (ShowsSegmentNumbers && next - x >= 14)
            {
                FormattedText number = new((index + 1).ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, marker, pixelsPerDip);
                drawingContext.DrawText(number, new Point(x + 3, 2));
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        _pressPoint = e.GetPosition(this);
        double width = Math.Max(1.0, ActualWidth);
        if (ShowsRange)
        {
            double toStart = Math.Abs(_pressPoint.X - (Start * width));
            double toEnd = Math.Abs(_pressPoint.X - (End * width));
            _dragging = Math.Min(toStart, toEnd) <= 8 ? (toStart <= toEnd ? 0 : 1) : -1;
        }
        else
        {
            _draggingMarker = MarkerNear(_pressPoint.X);
        }

        _hasDraggedSegment = false;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (!IsMouseCaptured)
        {
            Cursor = MarkerNear(e.GetPosition(this).X) >= 0 ? Cursors.SizeWE : Cursors.Arrow;
        }

        if (IsMouseCaptured && _draggingMarker >= 0)
        {
            // Grenze ziehen: nur zeichnen; die neue Stelle geht beim Loslassen ans ViewModel.
            if (Math.Abs(e.GetPosition(this).X - _pressPoint.X) >= 3 || !double.IsNaN(_pendingValue))
            {
                _pendingValue = Math.Clamp(e.GetPosition(this).X / Math.Max(1.0, ActualWidth), 0.0, 1.0);
                InvalidateVisual();
            }

            return;
        }

        if (IsMouseCaptured && _dragging < 0 && DragsSegments && e.LeftButton == MouseButtonState.Pressed
            && (e.GetPosition(this) - _pressPoint).Length > 8 && SegmentAt(_pressPoint.X / Math.Max(1.0, ActualWidth)) is >= 0 and var segment)
        {
            // Ein Stück aus der Wellenform auf ein Pad ziehen.
            _hasDraggedSegment = true;
            ReleaseMouseCapture();
            DragDrop.DoDragDrop(this, new DataObject(SliceDragFormat, segment), DragDropEffects.Copy);
            return;
        }

        if (!IsMouseCaptured || _dragging < 0)
        {
            return;
        }

        // Während des Ziehens nur zeichnen; der Wert geht beim Loslassen ans ViewModel (ein Rückgängig-Schritt).
        _pendingValue = Math.Clamp(e.GetPosition(this).X / Math.Max(1.0, ActualWidth), 0.0, 1.0);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        Point point = e.GetPosition(this);
        double fraction = Math.Clamp(point.X / Math.Max(1.0, ActualWidth), 0.0, 1.0);
        if (_draggingMarker >= 0 && !double.IsNaN(_pendingValue))
        {
            int movedMarker = _draggingMarker;
            double movedTo = _pendingValue;
            _draggingMarker = -1;
            _pendingValue = double.NaN;
            ReleaseMouseCapture();
            MarkerMoved?.Invoke(movedMarker, movedTo);
            InvalidateVisual();
            return;
        }

        if (_dragging == 0 && !double.IsNaN(_pendingValue))
        {
            Start = Math.Min(_pendingValue, End - 0.001);
        }
        else if (_dragging == 1 && !double.IsNaN(_pendingValue))
        {
            End = Math.Max(_pendingValue, Start + 0.001);
        }
        else if (!_hasDraggedSegment && Math.Abs(point.X - _pressPoint.X) < 3)
        {
            Clicked?.Invoke(fraction);
        }

        _dragging = -1;
        _draggingMarker = -1;
        _pendingValue = double.NaN;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_draggingMarker >= 0)
        {
            _draggingMarker = -1;
            _pendingValue = double.NaN;
            InvalidateVisual();
        }
    }
}

/// <summary>
/// Klangkarte: jeder Klang ein Punkt (Farbe und Form je Art). Überstreichen meldet den nächsten Punkt (spielt ihn an),
/// Klick legt ihn auf das gewählte Pad, Ziehen auf ein Pad legt ihn dort ab.
/// </summary>
public sealed class SoundMapView : FrameworkElement
{
    /// <summary>Die Punkte.</summary>
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(IReadOnlyList<PadsMapPointViewModel>), typeof(SoundMapView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Überstrichener Punkt.</summary>
    public static readonly DependencyProperty HoveredProperty = DependencyProperty.Register(
        nameof(Hovered), typeof(PadsMapPointViewModel), typeof(SoundMapView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Vergrößerung (1 = ganze Karte, bis 12-fach); Mausrad zoomt um den Mauszeiger.</summary>
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
        nameof(Zoom), typeof(double), typeof(SoundMapView),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (dependencyObject, _) => ((SoundMapView)dependencyObject).ClampCenter(), (_, value) => Math.Clamp((double)value, MinimumZoom, MaximumZoom)));

    /// <summary>Kleinste Vergrößerung (ganze Karte).</summary>
    public const double MinimumZoom = 1.0;

    /// <summary>Größte Vergrößerung.</summary>
    public const double MaximumZoom = 12.0;

    private Point _pressPoint;
    private PadsMapPointViewModel? _pressedPoint;
    private bool _isPanning;
    private Point _panLast;

    // Mitte des sichtbaren Ausschnitts in Kartenkoordinaten (0 … 1, y nach oben).
    private double _centerX = 0.5;
    private double _centerY = 0.5;

    /// <summary>Erstellt die Karte.</summary>
    public SoundMapView()
    {
        ClipToBounds = true;
    }

    /// <summary>Vergrößerung.</summary>
    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    // Kartenpunkt → Bildpunkt im sichtbaren Ausschnitt.
    private Point ToScreen(double mapX, double mapY)
        => new((((mapX - _centerX) * Zoom) + 0.5) * ActualWidth, (0.5 - ((mapY - _centerY) * Zoom)) * ActualHeight);

    // Der Ausschnitt bleibt in der Karte.
    private void ClampCenter()
    {
        double half = 0.5 / Zoom;
        _centerX = Math.Clamp(_centerX, half, 1.0 - half);
        _centerY = Math.Clamp(_centerY, half, 1.0 - half);
    }

    /// <summary>Die Punkte.</summary>
    public IReadOnlyList<PadsMapPointViewModel>? Points
    {
        get => (IReadOnlyList<PadsMapPointViewModel>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    /// <summary>Überstrichener Punkt.</summary>
    public PadsMapPointViewModel? Hovered
    {
        get => (PadsMapPointViewModel?)GetValue(HoveredProperty);
        set => SetValue(HoveredProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRectangle(TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black, null, new Rect(0, 0, width, height));
        foreach (PadsMapPointViewModel point in Points ?? [])
        {
            if (!point.IsVisible)
            {
                continue;
            }

            Brush brush = TryFindResource(point.ColorKey) as Brush ?? Brushes.Gray;
            Point center = ToScreen(point.X, point.Y);
            if (center.X < -8 || center.Y < -8 || center.X > width + 8 || center.Y > height + 8)
            {
                continue;
            }

            double radius = ReferenceEquals(point, Hovered) ? 7 : 4;
            if ((int)point.Category % 2 == 0)
            {
                drawingContext.DrawEllipse(brush, null, center, radius, radius);
            }
            else
            {
                drawingContext.DrawRectangle(brush, null, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
            }
        }

        if (Hovered is { } hovered)
        {
            FormattedText text = new(hovered.Name + " · " + hovered.CategoryName, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 12, TryFindResource("Brush.Text.Primary") as Brush ?? Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            Point hoveredCenter = ToScreen(hovered.X, hovered.Y);
            double x = Math.Clamp(hoveredCenter.X + 10, 0, Math.Max(0, width - text.Width));
            double y = Math.Clamp(hoveredCenter.Y - 20, 0, Math.Max(0, height - text.Height));
            drawingContext.DrawText(text, new Point(x, y));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        Point position = e.GetPosition(this);
        if (_isPanning)
        {
            // Ausschnitt verschieben: Die Karte folgt der Maus.
            _centerX -= (position.X - _panLast.X) / Math.Max(1.0, ActualWidth) / Zoom;
            _centerY += (position.Y - _panLast.Y) / Math.Max(1.0, ActualHeight) / Zoom;
            _panLast = position;
            ClampCenter();
            InvalidateVisual();
            return;
        }

        PadsMapPointViewModel? nearest = Nearest(position);
        if (!ReferenceEquals(nearest, Hovered))
        {
            Hovered = nearest;
        }

        Cursor = nearest is null && Zoom > MinimumZoom + 1e-6 ? Cursors.SizeAll : Cursors.Arrow;
        if (e.LeftButton == MouseButtonState.Pressed && _pressedPoint is not null && (position - _pressPoint).Length > 6)
        {
            // Gedrückt auf einem Klang: auf ein Pad ziehen.
            PadsMapPointViewModel dragged = _pressedPoint;
            _pressedPoint = null;
            DragDrop.DoDragDrop(this, new DataObject(typeof(PadsMapPointViewModel), dragged), DragDropEffects.Copy);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);
        Point position = e.GetPosition(this);
        double width = Math.Max(1.0, ActualWidth);
        double height = Math.Max(1.0, ActualHeight);

        // Der Kartenpunkt unter dem Mauszeiger bleibt, wo er ist.
        double mapX = _centerX + (((position.X / width) - 0.5) / Zoom);
        double mapY = _centerY + ((0.5 - (position.Y / height)) / Zoom);
        double zoom = Math.Clamp(Zoom * (e.Delta > 0 ? 1.25 : 0.8), MinimumZoom, MaximumZoom);
        _centerX = mapX - (((position.X / width) - 0.5) / zoom);
        _centerY = mapY - ((0.5 - (position.Y / height)) / zoom);
        Zoom = zoom;
        ClampCenter();
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _isPanning = false;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        _pressPoint = e.GetPosition(this);
        _pressedPoint = Nearest(_pressPoint);
        if (_pressedPoint is null && Zoom > MinimumZoom + 1e-6)
        {
            // Gedrückt auf freier Fläche: Ausschnitt verschieben.
            _isPanning = true;
            _panLast = _pressPoint;
            CaptureMouse();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (_isPanning)
        {
            _isPanning = false;
            ReleaseMouseCapture();
            return;
        }

        if ((e.GetPosition(this) - _pressPoint).Length < 4 && _pressedPoint is { } point)
        {
            point.AssignCommand.Execute(null);
        }

        _pressedPoint = null;
    }

    private PadsMapPointViewModel? Nearest(Point position)
    {
        double width = Math.Max(1.0, ActualWidth);
        double height = Math.Max(1.0, ActualHeight);
        PadsMapPointViewModel? best = null;
        double bestDistance = 14 * 14;
        foreach (PadsMapPointViewModel point in Points ?? [])
        {
            if (!point.IsVisible)
            {
                continue;
            }

            Point screen = ToScreen(point.X, point.Y);
            double dx = screen.X - position.X;
            double dy = screen.Y - position.Y;
            double distance = (dx * dx) + (dy * dy);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = point;
            }
        }

        return best;
    }
}

/// <summary>
/// Hüllkurve eines Pads zum Ziehen (AHD oder ADSR): Anstieg, Halten bzw. Länge mit Haltepegel und – bei Gate und Schleife –
/// Ausklingen als Punkte. Waagerecht die Zeit (Wurzel-Achse, damit kurze und lange Zeiten zugleich lesbar sind), beim ADSR
/// senkrecht der Haltepegel. Dahinter grau das Sample, wie es ohne Hüllkurve ausklingt. Umschalttaste = fein.
/// </summary>
public sealed class PadsEnvelopeEditor : FrameworkElement
{
    /// <summary>Die Hüllkurve des gewählten Pads.</summary>
    public static readonly DependencyProperty DisplayProperty = DependencyProperty.Register(
        nameof(Display), typeof(PadsEnvelopeDisplayViewModel), typeof(PadsEnvelopeEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Kennung des Zustands: ändert sie sich, wird neu gezeichnet.</summary>
    public static readonly DependencyProperty SignatureProperty = DependencyProperty.Register(
        nameof(Signature), typeof(string), typeof(PadsEnvelopeEditor),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linie.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(PadsEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.RoyalBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fläche unter der Linie.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(PadsEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.AliceBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Füllung der Griffe.</summary>
    public static readonly DependencyProperty HandleFillProperty = DependencyProperty.Register(
        nameof(HandleFill), typeof(Brush), typeof(PadsEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hilfslinien, Beschriftung und das Sample dahinter.</summary>
    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush), typeof(Brush), typeof(PadsEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double PaddingX = 12.0;
    private const double PaddingY = 14.0;
    private const double HandleRadius = 5.5;

    // Gezogener Griff (0 = Anstieg, 1 = Halten, 2 = Länge/Haltepegel, 3 = Ausklingen) und gemerkter Zeitmaßstab.
    private int _dragHandle = -1;
    private double _dragTimeScale = 1.0;

    /// <summary>Die Hüllkurve.</summary>
    public PadsEnvelopeDisplayViewModel? Display
    {
        get => (PadsEnvelopeDisplayViewModel?)GetValue(DisplayProperty);
        set => SetValue(DisplayProperty, value);
    }

    /// <summary>Kennung des Zustands.</summary>
    public string Signature
    {
        get => (string)GetValue(SignatureProperty);
        set => SetValue(SignatureProperty, value);
    }

    /// <summary>Linie.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Griffe.</summary>
    public Brush HandleFill
    {
        get => (Brush)GetValue(HandleFillProperty);
        set => SetValue(HandleFillProperty, value);
    }

    /// <summary>Hilfslinien.</summary>
    public Brush GuideBrush
    {
        get => (Brush)GetValue(GuideBrushProperty);
        set => SetValue(GuideBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (Display is not { } display || ActualWidth < 40 || ActualHeight < 30)
        {
            return;
        }

        // Das Sample dahinter (Spitzen über die ganze Breite).
        Pen samplePen = new(GuideBrush, 1);
        samplePen.Freeze();
        IReadOnlyList<double> peaks = display.Waveform;
        double middle = ActualHeight / 2.0;
        double half = (ActualHeight / 2.0) - PaddingY;
        int columns = peaks.Count / 2;
        drawingContext.PushOpacity(0.35);
        for (int column = 0; column < columns; column += 2)
        {
            double x = PaddingX + (column / (double)Math.Max(1, columns - 1) * (ActualWidth - (2 * PaddingX)));
            drawingContext.DrawLine(samplePen, new Point(x, middle - (peaks[(2 * column) + 1] * half)), new Point(x, middle - (peaks[2 * column] * half)));
        }

        drawingContext.Pop();
        if (display.IsOff)
        {
            return;
        }

        List<(Point Point, int Handle)> points = ScreenPoints(display, out _);
        StreamGeometry area = new();
        using (StreamGeometryContext context = area.Open())
        {
            double bottom = ActualHeight - PaddingY;
            context.BeginFigure(new Point(points[0].Point.X, bottom), isFilled: true, isClosed: true);
            foreach ((Point point, _) in points)
            {
                context.LineTo(point, isStroked: true, isSmoothJoin: true);
            }

            context.LineTo(new Point(points[^1].Point.X, bottom), isStroked: false, isSmoothJoin: false);
        }

        area.Freeze();
        Pen linePen = new(Stroke, 2);
        linePen.Freeze();
        drawingContext.PushOpacity(0.25);
        drawingContext.DrawGeometry(Fill, null, area);
        drawingContext.Pop();
        drawingContext.DrawGeometry(null, linePen, area);

        Typeface typeface = new("Segoe UI");
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach ((Point point, int handle) in points.Where(item => item.Handle >= 0))
        {
            double radius = handle == _dragHandle ? HandleRadius + 1.5 : HandleRadius;
            drawingContext.DrawEllipse(HandleFill, linePen, point, radius, radius);
            string label = handle switch
            {
                0 => "A",
                1 => "H",
                2 => display.IsAdsr ? "D·S" : "L",
                _ => "R",
            };
            FormattedText text = new(label, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 10, GuideBrush, pixelsPerDip);
            drawingContext.DrawText(text, new Point(point.X - (text.Width / 2), Math.Max(0, point.Y - 20)));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Display is not { IsOff: false } display)
        {
            return;
        }

        List<(Point Point, int Handle)> points = ScreenPoints(display, out double timeScale);
        Point position = e.GetPosition(this);
        int nearest = -1;
        double nearestDistance = 14.0;
        foreach ((Point point, int handle) in points.Where(item => item.Handle >= 0))
        {
            double distance = (point - position).Length;
            if (distance < nearestDistance)
            {
                nearest = handle;
                nearestDistance = distance;
            }
        }

        if (nearest < 0)
        {
            return;
        }

        _dragHandle = nearest;
        _dragTimeScale = timeScale;
        CaptureMouse();
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragHandle < 0 || Display is not { } display)
        {
            return;
        }

        List<(Point Point, int Handle)> points = ScreenPoints(display, out _);
        int pointIndex = points.FindIndex(item => item.Handle == _dragHandle);
        if (pointIndex <= 0)
        {
            return;
        }

        // Dauer des Abschnitts aus dem Abstand zum vorigen Punkt (gleicher Zeitmaßstab wie beim Anfassen).
        Point position = e.GetPosition(this);
        double usableWidth = Math.Max(1, ActualWidth - (2 * PaddingX));
        double previousMilliseconds = Math.Pow((points[pointIndex - 1].Point.X - PaddingX) / usableWidth * _dragTimeScale, 2.0);
        double newMilliseconds = Math.Pow((Math.Max(points[pointIndex - 1].Point.X, position.X) - PaddingX) / usableWidth * _dragTimeScale, 2.0);
        double milliseconds = Math.Max(0.1, newMilliseconds - previousMilliseconds);
        double usableHeight = Math.Max(1, ActualHeight - (2 * PaddingY));
        double level = Math.Clamp((ActualHeight - PaddingY - position.Y) / usableHeight, 0.0, 1.0);
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
        {
            double current = _dragHandle switch
            {
                0 => display.AttackMilliseconds,
                1 => display.HoldMilliseconds,
                2 => display.DecayMilliseconds,
                _ => display.ReleaseMilliseconds,
            };
            milliseconds = current + ((milliseconds - current) * 0.2);
            level = display.SustainLevel + ((level - display.SustainLevel) * 0.2);
        }

        display.SetPoint(_dragHandle, milliseconds, level);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragHandle >= 0)
        {
            _dragHandle = -1;
            ReleaseMouseCapture();
            InvalidateVisual();
        }
    }

    // Punkte der Linie in Bildschirmkoordinaten mit ihrem Griff (−1 = keiner).
    private List<(Point Point, int Handle)> ScreenPoints(PadsEnvelopeDisplayViewModel display, out double timeScale)
    {
        List<(double Milliseconds, double Level, int Handle)> stages = [(0.0, 0.0, -1), (display.AttackMilliseconds, 1.0, 0)];
        double time = display.AttackMilliseconds;
        if (display.IsAdsr)
        {
            time += display.DecayMilliseconds;
            stages.Add((time, display.SustainLevel, 2));
            double sustain = Math.Max(50.0, time * 0.5);
            time += sustain;
            stages.Add((time, display.SustainLevel, -1));
            if (display.UsesRelease)
            {
                time += display.ReleaseMilliseconds;
                stages.Add((time, 0.0, 3));
            }
        }
        else
        {
            time += display.HoldMilliseconds;
            stages.Add((time, 1.0, 1));
            time += display.DecayMilliseconds;
            stages.Add((time, 0.0, 2));
        }

        timeScale = _dragHandle >= 0 ? _dragTimeScale : Math.Sqrt(Math.Max(1.0, time)) * 1.08;
        double usableWidth = Math.Max(1, ActualWidth - (2 * PaddingX));
        double usableHeight = Math.Max(1, ActualHeight - (2 * PaddingY));
        double scale = timeScale;
        return [.. stages.Select(stage => (new Point(
            PaddingX + Math.Min(usableWidth, Math.Sqrt(stage.Milliseconds) / scale * usableWidth),
            ActualHeight - PaddingY - (stage.Level * usableHeight)), stage.Handle))];
    }
}

/// <summary>
/// Legt Kinder nach Anteilen aus (Anschlagskarte, Zeitstrahl der Spielweise): links und Breite als Anteil der Breite, Höhe
/// als Anteil der Höhe (unten bündig).
/// </summary>
public sealed class FractionPanel : System.Windows.Controls.Panel
{
    /// <summary>Linke Kante 0 … 1.</summary>
    public static readonly DependencyProperty LeftProperty = DependencyProperty.RegisterAttached(
        "Left", typeof(double), typeof(FractionPanel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    /// <summary>Breite 0 … 1.</summary>
    public static readonly DependencyProperty WidthProperty = DependencyProperty.RegisterAttached(
        "Width", typeof(double), typeof(FractionPanel), new FrameworkPropertyMetadata(0.1, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    /// <summary>Höhe 0 … 1 (unten bündig).</summary>
    public static readonly DependencyProperty HeightProperty = DependencyProperty.RegisterAttached(
        "Height", typeof(double), typeof(FractionPanel), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    /// <summary>Linke Kante lesen.</summary>
    public static double GetLeft(UIElement element) => (double)element.GetValue(LeftProperty);

    /// <summary>Linke Kante setzen.</summary>
    public static void SetLeft(UIElement element, double value) => element.SetValue(LeftProperty, value);

    /// <summary>Breite lesen.</summary>
    public static double GetWidth(UIElement element) => (double)element.GetValue(WidthProperty);

    /// <summary>Breite setzen.</summary>
    public static void SetWidth(UIElement element, double value) => element.SetValue(WidthProperty, value);

    /// <summary>Höhe lesen.</summary>
    public static double GetHeight(UIElement element) => (double)element.GetValue(HeightProperty);

    /// <summary>Höhe setzen.</summary>
    public static void SetHeight(UIElement element, double value) => element.SetValue(HeightProperty, value);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        Size bounded = new(double.IsInfinity(availableSize.Width) ? 200 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 40 : availableSize.Height);
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(bounded.Width * Math.Clamp(GetWidth(child), 0.0, 1.0), bounded.Height * Math.Clamp(GetHeight(child), 0.0, 1.0)));
        }

        return bounded;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            double width = finalSize.Width * Math.Clamp(GetWidth(child), 0.0, 1.0);
            double height = finalSize.Height * Math.Clamp(GetHeight(child), 0.0, 1.0);
            double left = Math.Clamp(GetLeft(child), 0.0, 1.0) * finalSize.Width;
            child.Arrange(new Rect(Math.Min(left, Math.Max(0.0, finalSize.Width - width)), finalSize.Height - height, Math.Max(1.0, width), Math.Max(1.0, height)));
        }

        return finalSize;
    }
}
