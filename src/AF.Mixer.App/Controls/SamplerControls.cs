using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Raster Taste × Anschlag des AF Sampler: jede Zone ein Rechteck (Farbe je Grundton, heller je lauter die Schicht),
/// darunter die Tasten mit den Grundtönen als Punkte. Klick auf eine Zone wählt sie und spielt ihren Grundton (je
/// höher geklickt, desto lauter); Ziehen an einer Kante ändert Tasten- bzw. Anschlagsbereich, Ziehen der Zone verschiebt
/// sie über die Tasten. Klick auf eine Taste spielt sie. Zonen einer Bibliothek lassen sich nur wählen.
/// </summary>
public sealed class SamplerZoneMapView : FrameworkElement
{
    /// <summary>Die Zonen.</summary>
    public static readonly DependencyProperty ZonesProperty = DependencyProperty.Register(
        nameof(Zones), typeof(IReadOnlyList<SamplerZoneCellViewModel>), typeof(SamplerZoneMapView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Tiefste gezeigte Taste.</summary>
    public static readonly DependencyProperty LowKeyProperty = DependencyProperty.Register(
        nameof(LowKey), typeof(int), typeof(SamplerZoneMapView), new FrameworkPropertyMetadata(36, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Höchste gezeigte Taste.</summary>
    public static readonly DependencyProperty HighKeyProperty = DependencyProperty.Register(
        nameof(HighKey), typeof(int), typeof(SamplerZoneMapView), new FrameworkPropertyMetadata(83, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gewählte Zone (Platz in der Liste; −1 = keine).</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(SamplerZoneMapView), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Taste, auf die beim Ziehen von Dateien gezeigt wird (−1 = keine).</summary>
    public static readonly DependencyProperty HighlightedKeyProperty = DependencyProperty.Register(
        nameof(HighlightedKey), typeof(int), typeof(SamplerZoneMapView), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Der Editor (wählt, ändert und spielt).</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(SamplerEditorViewModel), typeof(SamplerZoneMapView), new PropertyMetadata(null));

    private const double GutterWidth = 34;
    private const double KeyboardHeight = 58;
    private const double EdgeGrip = 5;
    private static readonly bool[] IsBlack = [false, true, false, true, false, false, true, false, true, false, true, false];

    private DragMode _dragMode;
    private SamplerZoneEdge _dragEdge;
    private int _dragZone = -1;
    private Point _pressPoint;
    private int _pendingValue;
    private int _playingKey = -1;

    private enum DragMode
    {
        None,
        Edge,
        Move,
        Keys,
    }

    /// <summary>Erstellt das Raster.</summary>
    public SamplerZoneMapView()
    {
        Focusable = true;
        MinHeight = 200;
    }

    /// <summary>Die Zonen.</summary>
    public IReadOnlyList<SamplerZoneCellViewModel>? Zones
    {
        get => (IReadOnlyList<SamplerZoneCellViewModel>?)GetValue(ZonesProperty);
        set => SetValue(ZonesProperty, value);
    }

    /// <summary>Tiefste Taste.</summary>
    public int LowKey
    {
        get => (int)GetValue(LowKeyProperty);
        set => SetValue(LowKeyProperty, value);
    }

    /// <summary>Höchste Taste.</summary>
    public int HighKey
    {
        get => (int)GetValue(HighKeyProperty);
        set => SetValue(HighKeyProperty, value);
    }

    /// <summary>Gewählte Zone.</summary>
    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Hervorgehobene Taste beim Ziehen von Dateien.</summary>
    public int HighlightedKey
    {
        get => (int)GetValue(HighlightedKeyProperty);
        set => SetValue(HighlightedKeyProperty, value);
    }

    /// <summary>Der Editor.</summary>
    public SamplerEditorViewModel? Editor
    {
        get => (SamplerEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    private int KeyCount => Math.Max(1, HighKey - LowKey + 1);

    private double KeyWidth => Math.Max(1.0, (ActualWidth - GutterWidth) / KeyCount);

    private double GridHeight => Math.Max(20.0, ActualHeight - KeyboardHeight - 4);

    /// <summary>Taste unter einem Punkt (auch im Raster); −1 außerhalb.</summary>
    public int KeyAt(Point point)
    {
        if (point.X < GutterWidth || point.X > ActualWidth)
        {
            return -1;
        }

        return Math.Clamp(LowKey + (int)((point.X - GutterWidth) / KeyWidth), LowKey, HighKey);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => new(double.IsInfinity(availableSize.Width) ? 900 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 280 : Math.Max(MinHeight, Math.Min(availableSize.Height, 320)));

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double gridHeight = GridHeight;
        double keyWidth = KeyWidth;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Brush lane = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black;
        Brush line = TryFindResource("Brush.Lane.Line") as Brush ?? Brushes.DimGray;
        Brush secondary = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Brush primary = TryFindResource("Brush.Text.Primary") as Brush ?? Brushes.White;
        Brush accent = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        Brush accentText = TryFindResource("Brush.Accent.Text") as Brush ?? Brushes.LightSteelBlue;
        Brush accentSoft = TryFindResource("Brush.Accent.Soft") as Brush ?? Brushes.DarkSlateBlue;
        Pen linePen = new(line, 1);
        drawingContext.DrawRectangle(lane, null, new Rect(GutterWidth, 0, Math.Max(0, width - GutterWidth), gridHeight));

        // Anschlags-Linien mit Beschriftung links.
        foreach (int velocity in (int[])[127, 96, 64, 32, 1])
        {
            double y = VelocityY(velocity, gridHeight);
            if (velocity is not (127 or 1))
            {
                drawingContext.DrawLine(linePen, new Point(GutterWidth, y), new Point(width, y));
            }

            FormattedText label = Label(velocity.ToString(CultureInfo.InvariantCulture), secondary, 10, pixelsPerDip);
            drawingContext.DrawText(label, new Point(GutterWidth - label.Width - 6, Math.Clamp(y - (label.Height / 2), 0, gridHeight - label.Height)));
        }

        // Oktav-Linien an jedem C.
        for (int key = LowKey; key <= HighKey; key++)
        {
            if (key % 12 == 0)
            {
                double x = GutterWidth + ((key - LowKey) * keyWidth);
                drawingContext.DrawLine(linePen, new Point(x, 0), new Point(x, gridHeight));
            }
        }

        // Zonen: Farbe je Grundton, lautere Schichten kräftiger; die gewählte mit weißem Rand.
        IReadOnlyList<SamplerZoneCellViewModel> zones = Zones ?? [];
        drawingContext.PushClip(new RectangleGeometry(new Rect(GutterWidth, 0, Math.Max(0, width - GutterWidth), gridHeight)));
        foreach (SamplerZoneCellViewModel zone in zones.OrderBy(zone => zone.Index == SelectedIndex))
        {
            (int lowKey, int highKey, int lowVelocity, int highVelocity) = DisplayedRange(zone);
            Rect rect = ZoneRect(lowKey, highKey, lowVelocity, highVelocity, keyWidth, gridHeight);
            Brush color = TryFindResource(zone.ColorKey) as Brush ?? Brushes.SlateGray;
            Brush fill = color.Clone();
            fill.Opacity = 0.35 + (0.55 * highVelocity / 127.0);
            fill.Freeze();
            bool isSelected = zone.Index == SelectedIndex;
            Pen? outline = isSelected ? new Pen(primary, 2) : zone.Trigger == SampleTrigger.Release ? new Pen(color, 1) { DashStyle = DashStyles.Dash } : null;
            drawingContext.DrawRoundedRectangle(fill, outline, rect, 2, 2);
            FormattedText text = Label(zone.Label, primary, 10, pixelsPerDip);
            if (rect.Width > text.Width + 6 && rect.Height > text.Height + 2)
            {
                drawingContext.DrawText(text, new Point(rect.X + ((rect.Width - text.Width) / 2), rect.Y + ((rect.Height - text.Height) / 2)));
            }
        }

        drawingContext.Pop();

        // Tasten: weiße und schwarze in voller Breite je Taste (wie die Spalten des Rasters), Grundtöne als Punkte.
        double keysTop = gridHeight + 4;
        Brush white = new SolidColorBrush(Color.FromRgb(0xD9, 0xDC, 0xE2));
        Brush black = new SolidColorBrush(Color.FromRgb(0x2A, 0x2F, 0x38));
        Pen keyEdge = new(TryFindResource("Brush.Surface.Base") as Brush ?? Brushes.Black, 1);
        SamplerZoneCellViewModel? selected = zones.FirstOrDefault(zone => zone.Index == SelectedIndex);
        HashSet<int> roots = [.. zones.Select(zone => zone.RootKey)];
        for (int key = LowKey; key <= HighKey; key++)
        {
            double x = GutterWidth + ((key - LowKey) * keyWidth);
            bool isBlack = IsBlack[key % 12];
            Brush keyBrush = key == _playingKey || key == HighlightedKey ? accent
                : selected is not null && key >= selected.LowKey && key <= selected.HighKey ? (isBlack ? accentSoft : accentText)
                : isBlack ? black : white;
            double keyHeight = isBlack ? KeyboardHeight * 0.64 : KeyboardHeight;
            drawingContext.DrawRectangle(keyBrush, keyEdge, new Rect(x, keysTop, Math.Max(1, keyWidth - 1), keyHeight));
            if (roots.Contains(key))
            {
                Brush dot = selected?.RootKey == key ? primary : accentText;
                drawingContext.DrawEllipse(dot, new Pen(Brushes.Black, 0.5), new Point(x + (keyWidth / 2), keysTop + 7), 3.5, 3.5);
            }

            if (key % 12 == 0)
            {
                FormattedText name = Label(SamplerEditorViewModel.NoteName(key), Brushes.Black, 9, pixelsPerDip);
                drawingContext.DrawText(name, new Point(x + 2, keysTop + KeyboardHeight - name.Height - 2));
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
        int key = KeyAt(_pressPoint);
        if (Editor is not { } editor || key < 0)
        {
            return;
        }

        CaptureMouse();
        e.Handled = true;
        if (_pressPoint.Y > GridHeight)
        {
            _dragMode = DragMode.Keys;
            Play(editor, key, 1.0 - Math.Clamp((_pressPoint.Y - GridHeight) / KeyboardHeight, 0.0, 0.85));
            return;
        }

        int velocity = VelocityAt(_pressPoint.Y);
        (int zoneIndex, SamplerZoneEdge? edge) = HitTest(_pressPoint);
        if (zoneIndex < 0)
        {
            zoneIndex = editor.ZoneAt(key, velocity);
        }

        if (zoneIndex < 0)
        {
            _dragMode = DragMode.Keys;
            Play(editor, key, velocity / 127.0);
            return;
        }

        editor.SelectedZoneIndex = zoneIndex;
        SamplerZoneCellViewModel zone = editor.Zones[zoneIndex];
        _dragZone = zoneIndex;
        if (zone.IsReadOnly)
        {
            _dragMode = DragMode.None;
        }
        else if (edge is { } grabbed)
        {
            _dragMode = DragMode.Edge;
            _dragEdge = grabbed;
            _pendingValue = EdgeValue(zone, grabbed);
            return;
        }
        else
        {
            _dragMode = DragMode.Move;
            _pendingValue = 0;
        }

        Play(editor, Math.Clamp(zone.RootKey, zone.LowKey, zone.HighKey), Math.Clamp(velocity, zone.LowVelocity, zone.HighVelocity) / 127.0);
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (!IsMouseCaptured)
        {
            (int zoneIndex, SamplerZoneEdge? edge) = point.Y <= GridHeight ? HitTest(point) : (-1, (SamplerZoneEdge?)null);
            bool isEditable = zoneIndex >= 0 && Zones is { } zones && zoneIndex < zones.Count && !zones[zoneIndex].IsReadOnly;
            Cursor = !isEditable || edge is null ? Cursors.Arrow
                : edge is SamplerZoneEdge.LowKey or SamplerZoneEdge.HighKey ? Cursors.SizeWE : Cursors.SizeNS;
            return;
        }

        if (Editor is not { } editor)
        {
            return;
        }

        switch (_dragMode)
        {
            case DragMode.Keys:
                int key = KeyAt(point);
                if (key >= 0 && key != _playingKey)
                {
                    Play(editor, key, 0.8);
                }

                break;
            case DragMode.Edge:
                _pendingValue = _dragEdge is SamplerZoneEdge.LowKey or SamplerZoneEdge.HighKey
                    ? KeyAt(new Point(Math.Clamp(point.X, GutterWidth, Math.Max(GutterWidth, ActualWidth - 1)), point.Y))
                    : VelocityAt(Math.Clamp(point.Y, 0, GridHeight));
                StopPlaying(editor);
                InvalidateVisual();
                break;
            case DragMode.Move:
                _pendingValue = (int)Math.Round((point.X - _pressPoint.X) / KeyWidth);
                if (_pendingValue != 0)
                {
                    StopPlaying(editor);
                }

                InvalidateVisual();
                break;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (Editor is { } editor)
        {
            StopPlaying(editor);
            if (_dragMode == DragMode.Edge && _dragZone >= 0)
            {
                editor.MoveZoneEdge(_dragZone, _dragEdge, _pendingValue);
            }
            else if (_dragMode == DragMode.Move && _dragZone >= 0 && _pendingValue != 0)
            {
                editor.MoveZone(_dragZone, _pendingValue);
            }
        }

        _dragMode = DragMode.None;
        _dragZone = -1;
        _pendingValue = 0;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (Editor is { } editor)
        {
            StopPlaying(editor);
        }
    }

    private static int EdgeValue(SamplerZoneCellViewModel zone, SamplerZoneEdge edge) => edge switch
    {
        SamplerZoneEdge.LowKey => zone.LowKey,
        SamplerZoneEdge.HighKey => zone.HighKey,
        SamplerZoneEdge.LowVelocity => zone.LowVelocity,
        _ => zone.HighVelocity,
    };

    private static double VelocityY(int velocity, double gridHeight) => (127 - velocity) / 126.0 * gridHeight;

    private static FormattedText Label(string text, Brush brush, double size, double pixelsPerDip)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, pixelsPerDip);

    private int VelocityAt(double y) => Math.Clamp(127 - (int)Math.Round(y / GridHeight * 126.0), 1, 127);

    private Rect ZoneRect(int lowKey, int highKey, int lowVelocity, int highVelocity, double keyWidth, double gridHeight)
    {
        double left = GutterWidth + ((lowKey - LowKey) * keyWidth) + 1;
        double right = GutterWidth + ((highKey - LowKey + 1) * keyWidth) - 1;
        double top = VelocityY(highVelocity, gridHeight) + 1;
        double bottom = VelocityY(lowVelocity, gridHeight) - 1;
        return new Rect(left, top, Math.Max(2, right - left), Math.Max(2, bottom - top));
    }

    // Während des Ziehens: der Bereich, wie er nach dem Loslassen wäre.
    private (int LowKey, int HighKey, int LowVelocity, int HighVelocity) DisplayedRange(SamplerZoneCellViewModel zone)
    {
        (int lowKey, int highKey, int lowVelocity, int highVelocity) = (zone.LowKey, zone.HighKey, zone.LowVelocity, zone.HighVelocity);
        if (zone.Index != _dragZone)
        {
            return (lowKey, highKey, lowVelocity, highVelocity);
        }

        if (_dragMode == DragMode.Move)
        {
            int delta = Math.Clamp(_pendingValue, -lowKey, 127 - highKey);
            return (lowKey + delta, highKey + delta, lowVelocity, highVelocity);
        }

        if (_dragMode == DragMode.Edge)
        {
            return _dragEdge switch
            {
                SamplerZoneEdge.LowKey => (Math.Min(_pendingValue, highKey), highKey, lowVelocity, highVelocity),
                SamplerZoneEdge.HighKey => (lowKey, Math.Max(_pendingValue, lowKey), lowVelocity, highVelocity),
                SamplerZoneEdge.LowVelocity => (lowKey, highKey, Math.Min(_pendingValue, highVelocity), highVelocity),
                _ => (lowKey, highKey, lowVelocity, Math.Max(_pendingValue, lowVelocity)),
            };
        }

        return (lowKey, highKey, lowVelocity, highVelocity);
    }

    // Zone und Kante unter dem Punkt (die gewählte Zone zuerst, damit sich ihre Kanten greifen lassen).
    private (int Zone, SamplerZoneEdge? Edge) HitTest(Point point)
    {
        IReadOnlyList<SamplerZoneCellViewModel> zones = Zones ?? [];
        double keyWidth = KeyWidth;
        double gridHeight = GridHeight;
        foreach (SamplerZoneCellViewModel zone in zones.OrderByDescending(zone => zone.Index == SelectedIndex).ThenBy(zone => zone.HighKey - zone.LowKey))
        {
            Rect rect = ZoneRect(zone.LowKey, zone.HighKey, zone.LowVelocity, zone.HighVelocity, keyWidth, gridHeight);
            Rect grip = new(rect.X - EdgeGrip, rect.Y - EdgeGrip, rect.Width + (2 * EdgeGrip), rect.Height + (2 * EdgeGrip));
            if (!grip.Contains(point))
            {
                continue;
            }

            SamplerZoneEdge? edge = Math.Abs(point.X - rect.Left) <= EdgeGrip ? SamplerZoneEdge.LowKey
                : Math.Abs(point.X - rect.Right) <= EdgeGrip ? SamplerZoneEdge.HighKey
                : Math.Abs(point.Y - rect.Top) <= EdgeGrip ? SamplerZoneEdge.HighVelocity
                : Math.Abs(point.Y - rect.Bottom) <= EdgeGrip ? SamplerZoneEdge.LowVelocity
                : null;
            if (edge is not null || rect.Contains(point))
            {
                return (zone.Index, edge);
            }
        }

        return (-1, null);
    }

    private void Play(SamplerEditorViewModel editor, int key, double velocity)
    {
        editor.PlayNote(key, velocity);
        _playingKey = key;
        InvalidateVisual();
    }

    private void StopPlaying(SamplerEditorViewModel editor)
    {
        if (_playingKey >= 0)
        {
            editor.ReleaseNote();
            _playingKey = -1;
            InvalidateVisual();
        }
    }
}

/// <summary>
/// Wellenform einer Zone: Minimum/Maximum je Spalte, abgedunkelt außerhalb des Ausschnitts, die Schleife farbig mit
/// Überblendung am Ende. Start, Ende und die Schleifenpunkte lassen sich ziehen; der Wert geht beim Loslassen ans
/// ViewModel (ein Rückgängig-Schritt; die Schleifenpunkte rasten dort im Nulldurchgang ein).
/// </summary>
public sealed class SamplerWaveformView : FrameworkElement
{
    /// <summary>Minimum/Maximum-Paare (−1 … +1).</summary>
    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks), typeof(IReadOnlyList<double>), typeof(SamplerWaveformView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beginn 0 … 1.</summary>
    public static readonly DependencyProperty StartProperty = Fraction(nameof(Start), 0.0);

    /// <summary>Ende 0 … 1.</summary>
    public static readonly DependencyProperty EndProperty = Fraction(nameof(End), 1.0);

    /// <summary>Schleifenanfang 0 … 1.</summary>
    public static readonly DependencyProperty LoopStartProperty = Fraction(nameof(LoopStart), 0.0);

    /// <summary>Schleifenende 0 … 1.</summary>
    public static readonly DependencyProperty LoopEndProperty = Fraction(nameof(LoopEnd), 1.0);

    /// <summary>Länge der Überblendung als Anteil.</summary>
    public static readonly DependencyProperty CrossfadeProperty = DependencyProperty.Register(
        nameof(Crossfade), typeof(double), typeof(SamplerWaveformView), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schleife zeigen.</summary>
    public static readonly DependencyProperty ShowsLoopProperty = DependencyProperty.Register(
        nameof(ShowsLoop), typeof(bool), typeof(SamplerWaveformView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Griffe ziehen lassen (aus bei Zonen einer Bibliothek).</summary>
    public static readonly DependencyProperty IsEditableProperty = DependencyProperty.Register(
        nameof(IsEditable), typeof(bool), typeof(SamplerWaveformView), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Grip = 7;
    private int _dragging = -1;
    private double _pending = double.NaN;

    /// <summary>Erstellt die Ansicht.</summary>
    public SamplerWaveformView()
    {
        Focusable = true;
        MinHeight = 90;
    }

    /// <summary>Minimum/Maximum-Paare.</summary>
    public IReadOnlyList<double>? Peaks
    {
        get => (IReadOnlyList<double>?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    /// <summary>Beginn.</summary>
    public double Start
    {
        get => (double)GetValue(StartProperty);
        set => SetValue(StartProperty, value);
    }

    /// <summary>Ende.</summary>
    public double End
    {
        get => (double)GetValue(EndProperty);
        set => SetValue(EndProperty, value);
    }

    /// <summary>Schleifenanfang.</summary>
    public double LoopStart
    {
        get => (double)GetValue(LoopStartProperty);
        set => SetValue(LoopStartProperty, value);
    }

    /// <summary>Schleifenende.</summary>
    public double LoopEnd
    {
        get => (double)GetValue(LoopEndProperty);
        set => SetValue(LoopEndProperty, value);
    }

    /// <summary>Überblendung.</summary>
    public double Crossfade
    {
        get => (double)GetValue(CrossfadeProperty);
        set => SetValue(CrossfadeProperty, value);
    }

    /// <summary>Schleife zeigen.</summary>
    public bool ShowsLoop
    {
        get => (bool)GetValue(ShowsLoopProperty);
        set => SetValue(ShowsLoopProperty, value);
    }

    /// <summary>Griffe ziehen lassen.</summary>
    public bool IsEditable
    {
        get => (bool)GetValue(IsEditableProperty);
        set => SetValue(IsEditableProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        Brush lane = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black;
        Brush wave = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        Brush muted = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Brush primary = TryFindResource("Brush.Text.Primary") as Brush ?? Brushes.White;
        Brush loopBrush = TryFindResource("Brush.Modulation") as Brush ?? Brushes.MediumPurple;
        drawingContext.DrawRectangle(lane, null, new Rect(0, 0, width, height));
        drawingContext.DrawLine(new Pen(muted, 0.5), new Point(0, height / 2), new Point(width, height / 2));
        (double start, double end, double loopStart, double loopEnd) = Positions();

        if (ShowsLoop)
        {
            Brush loopFill = loopBrush.Clone();
            loopFill.Opacity = 0.18;
            loopFill.Freeze();
            drawingContext.DrawRectangle(loopFill, null, new Rect(loopStart * width, 0, Math.Max(1, (loopEnd - loopStart) * width), height));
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
                    double top = (height / 2) - (peaks[(2 * column) + 1] * height * 0.46);
                    double bottom = (height / 2) - (peaks[2 * column] * height * 0.46);
                    context.BeginFigure(new Point(x, top), isFilled: false, isClosed: false);
                    context.LineTo(new Point(x, Math.Max(bottom, top + 1)), isStroked: true, isSmoothJoin: false);
                }
            }

            geometry.Freeze();
            drawingContext.DrawGeometry(null, new Pen(wave, Math.Max(1.0, width / columns)), geometry);
        }

        // Außerhalb des Ausschnitts abgedunkelt.
        Brush shade = new SolidColorBrush(Color.FromArgb(130, 0, 0, 0));
        drawingContext.DrawRectangle(shade, null, new Rect(0, 0, start * width, height));
        drawingContext.DrawRectangle(shade, null, new Rect(end * width, 0, Math.Max(0, (1 - end) * width), height));

        Pen edge = new(primary, 2);
        foreach (double position in (double[])[start, end])
        {
            double x = position * width;
            drawingContext.DrawLine(edge, new Point(x, 0), new Point(x, height));
            if (IsEditable)
            {
                drawingContext.DrawRectangle(primary, null, new Rect(x - 4, 0, 8, 8));
            }
        }

        if (ShowsLoop)
        {
            Pen loopPen = new(loopBrush, 2);
            foreach (double position in (double[])[loopStart, loopEnd])
            {
                double x = position * width;
                drawingContext.DrawLine(loopPen, new Point(x, 0), new Point(x, height));
                if (IsEditable)
                {
                    drawingContext.DrawRectangle(loopBrush, null, new Rect(x - 4, height - 8, 8, 8));
                }
            }

            // Überblendung als Kreuz vor dem Schleifenende.
            double fade = Math.Min(Crossfade, loopEnd - loopStart) * width;
            if (fade >= 2)
            {
                Pen fadePen = new(loopBrush, 1.2);
                double right = loopEnd * width;
                drawingContext.DrawLine(fadePen, new Point(right - fade, height - 12), new Point(right, height - 30));
                drawingContext.DrawLine(fadePen, new Point(right - fade, height - 30), new Point(right, height - 12));
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (!IsEditable)
        {
            return;
        }

        Point point = e.GetPosition(this);
        double width = Math.Max(1.0, ActualWidth);
        (double start, double end, double loopStart, double loopEnd) = Positions();
        double[] positions = [start, end, loopStart, loopEnd];
        int nearest = -1;
        double best = Grip;
        for (int handle = 0; handle < positions.Length; handle++)
        {
            if (handle >= 2 && !ShowsLoop)
            {
                break;
            }

            // Schleifengriffe unten, Ausschnitt oben: bei gleicher Lage entscheidet die Höhe.
            bool isLowerHalf = point.Y > ActualHeight / 2;
            double distance = Math.Abs(point.X - (positions[handle] * width)) + ((handle >= 2) == isLowerHalf ? 0 : 3);
            if (distance <= best)
            {
                best = distance;
                nearest = handle;
            }
        }

        _dragging = nearest;
        if (nearest >= 0)
        {
            CaptureMouse();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (!IsMouseCaptured || _dragging < 0)
        {
            Cursor = IsEditable && NearHandle(e.GetPosition(this)) ? Cursors.SizeWE : Cursors.Arrow;
            return;
        }

        _pending = Math.Clamp(e.GetPosition(this).X / Math.Max(1.0, ActualWidth), 0.0, 1.0);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (_dragging >= 0 && !double.IsNaN(_pending))
        {
            switch (_dragging)
            {
                case 0:
                    Start = Math.Min(_pending, End - 0.001);
                    break;
                case 1:
                    End = Math.Max(_pending, Start + 0.001);
                    break;
                case 2:
                    LoopStart = Math.Min(_pending, LoopEnd - 0.001);
                    break;
                default:
                    LoopEnd = Math.Max(_pending, LoopStart + 0.001);
                    break;
            }
        }

        _dragging = -1;
        _pending = double.NaN;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    private static DependencyProperty Fraction(string name, double defaultValue) => DependencyProperty.Register(
        name, typeof(double), typeof(SamplerWaveformView), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private (double Start, double End, double LoopStart, double LoopEnd) Positions()
    {
        double pending = double.IsNaN(_pending) ? -1 : _pending;
        return (
            _dragging == 0 && pending >= 0 ? pending : Start,
            _dragging == 1 && pending >= 0 ? pending : End,
            _dragging == 2 && pending >= 0 ? pending : LoopStart,
            _dragging == 3 && pending >= 0 ? pending : LoopEnd);
    }

    private bool NearHandle(Point point)
    {
        double width = ActualWidth;
        return Math.Abs(point.X - (Start * width)) <= Grip || Math.Abs(point.X - (End * width)) <= Grip
            || (ShowsLoop && (Math.Abs(point.X - (LoopStart * width)) <= Grip || Math.Abs(point.X - (LoopEnd * width)) <= Grip));
    }
}

/// <summary>
/// Wellenform des Songs der Art Chops. Als Übersicht der ganze Song mit Strichen je Chop und dem gezeigten Ausschnitt
/// (Klick oder Ziehen verschiebt ihn); sonst der Ausschnitt groß mit Taktraster, den Stems übereinander (wenn getrennt)
/// und den Chops als farbige Bereiche mit Nummer. Klick auf einen Chop wählt und spielt ihn, Ziehen an seinem Anfang oder
/// Ende verschiebt die Kante, „von Hand“ legt ein Klick daneben einen neuen Chop. Mausrad: blättern, mit Strg: zoomen.
/// </summary>
public sealed class SamplerSongWaveformView : FrameworkElement
{
    /// <summary>Minimum/Maximum-Paare des Songs.</summary>
    public static readonly DependencyProperty PeaksProperty = Render(nameof(Peaks), typeof(IReadOnlyList<double>), null);

    /// <summary>Beträge je Spalte für Gesang, Melodie, Bass, Drums (leer ohne Stems).</summary>
    public static readonly DependencyProperty StemPeaksProperty = Render(nameof(StemPeaks), typeof(IReadOnlyList<IReadOnlyList<double>>), null);

    /// <summary>Eingeschaltete Stems des Songs (Bit je Stem).</summary>
    public static readonly DependencyProperty StemMaskProperty = Render(nameof(StemMask), typeof(int), 0b1111);

    /// <summary>Die Chops (Pads mit Chop).</summary>
    public static readonly DependencyProperty ChopsProperty = Render(nameof(Chops), typeof(IReadOnlyList<SamplerChopPadViewModel>), null);

    /// <summary>Gewählter Chop.</summary>
    public static readonly DependencyProperty SelectedIndexProperty = Render(nameof(SelectedIndex), typeof(int), -1);

    /// <summary>Beginn des Ausschnitts 0 … 1.</summary>
    public static readonly DependencyProperty ViewStartProperty = DependencyProperty.Register(
        nameof(ViewStart), typeof(double), typeof(SamplerSongWaveformView), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Länge des Ausschnitts 0 … 1.</summary>
    public static readonly DependencyProperty ViewLengthProperty = DependencyProperty.Register(
        nameof(ViewLength), typeof(double), typeof(SamplerSongWaveformView), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Übersicht (ganzer Song, Ausschnitt als Rahmen).</summary>
    public static readonly DependencyProperty IsOverviewProperty = Render(nameof(IsOverview), typeof(bool), false);

    /// <summary>Lage der ersten Eins 0 … 1 (negativ: kein Raster).</summary>
    public static readonly DependencyProperty FirstBeatProperty = Render(nameof(FirstBeat), typeof(double), -1.0);

    /// <summary>Länge eines Schlags 0 … 1 (0: kein Raster).</summary>
    public static readonly DependencyProperty BeatLengthProperty = Render(nameof(BeatLength), typeof(double), 0.0);

    /// <summary>„Von Hand“: Klick neben einen Chop legt einen neuen an.</summary>
    public static readonly DependencyProperty IsManualProperty = Render(nameof(IsManual), typeof(bool), false);

    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(SamplerEditorViewModel), typeof(SamplerSongWaveformView), new PropertyMetadata(null));

    private const double Grip = 6;
    private static readonly string[] StemColorKeys = [.. Enumerable.Range(0, 4).Select(stem => SamplerEditorViewModel.StemColorKey((AF.Mixer.Dsp.Instruments.Sampler.SamplerStem)stem))];
    private int _dragChop = -1;
    private bool _dragIsStart;
    private double _dragPosition = double.NaN;
    private bool _isPlaying;
    private bool _isMovingView;

    /// <summary>Erstellt die Ansicht.</summary>
    public SamplerSongWaveformView()
    {
        Focusable = true;
        MinHeight = 24;
    }

    /// <summary>Minimum/Maximum-Paare.</summary>
    public IReadOnlyList<double>? Peaks
    {
        get => (IReadOnlyList<double>?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    /// <summary>Beträge der Stems.</summary>
    public IReadOnlyList<IReadOnlyList<double>>? StemPeaks
    {
        get => (IReadOnlyList<IReadOnlyList<double>>?)GetValue(StemPeaksProperty);
        set => SetValue(StemPeaksProperty, value);
    }

    /// <summary>Eingeschaltete Stems.</summary>
    public int StemMask
    {
        get => (int)GetValue(StemMaskProperty);
        set => SetValue(StemMaskProperty, value);
    }

    /// <summary>Die Chops.</summary>
    public IReadOnlyList<SamplerChopPadViewModel>? Chops
    {
        get => (IReadOnlyList<SamplerChopPadViewModel>?)GetValue(ChopsProperty);
        set => SetValue(ChopsProperty, value);
    }

    /// <summary>Gewählter Chop.</summary>
    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Beginn des Ausschnitts.</summary>
    public double ViewStart
    {
        get => (double)GetValue(ViewStartProperty);
        set => SetValue(ViewStartProperty, value);
    }

    /// <summary>Länge des Ausschnitts.</summary>
    public double ViewLength
    {
        get => (double)GetValue(ViewLengthProperty);
        set => SetValue(ViewLengthProperty, value);
    }

    /// <summary>Übersicht.</summary>
    public bool IsOverview
    {
        get => (bool)GetValue(IsOverviewProperty);
        set => SetValue(IsOverviewProperty, value);
    }

    /// <summary>Lage der ersten Eins.</summary>
    public double FirstBeat
    {
        get => (double)GetValue(FirstBeatProperty);
        set => SetValue(FirstBeatProperty, value);
    }

    /// <summary>Länge eines Schlags.</summary>
    public double BeatLength
    {
        get => (double)GetValue(BeatLengthProperty);
        set => SetValue(BeatLengthProperty, value);
    }

    /// <summary>Von Hand.</summary>
    public bool IsManual
    {
        get => (bool)GetValue(IsManualProperty);
        set => SetValue(IsManualProperty, value);
    }

    /// <summary>Der Editor.</summary>
    public SamplerEditorViewModel? Editor
    {
        get => (SamplerEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    private double RangeStart => IsOverview ? 0.0 : ViewStart;

    private double RangeLength => IsOverview ? 1.0 : Math.Max(0.001, ViewLength);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Brush lane = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black;
        Brush line = TryFindResource("Brush.Lane.Line") as Brush ?? Brushes.DimGray;
        Brush border = TryFindResource("Brush.Border") as Brush ?? Brushes.Gray;
        Brush secondary = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Brush primary = TryFindResource("Brush.Text.Primary") as Brush ?? Brushes.White;
        Brush accent = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        drawingContext.DrawRectangle(lane, null, new Rect(0, 0, width, height));
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));

        // Taktraster (nur im großen Ausschnitt): Takte kräftiger mit Nummer, Schläge fein.
        if (!IsOverview && BeatLength > 0 && FirstBeat >= 0 && BeatLength * width / RangeLength >= 4)
        {
            Pen barPen = new(border, 1);
            Pen beatPen = new(line, 1);
            int firstBeat = (int)Math.Floor((RangeStart - FirstBeat) / BeatLength);
            int lastBeat = (int)Math.Ceiling((RangeStart + RangeLength - FirstBeat) / BeatLength);
            for (int beat = firstBeat; beat <= lastBeat; beat++)
            {
                double x = X(FirstBeat + (beat * BeatLength), width);
                bool isBar = ((beat % 4) + 4) % 4 == 0;
                drawingContext.DrawLine(isBar ? barPen : beatPen, new Point(x, 0), new Point(x, height));
                if (isBar && beat >= 0)
                {
                    FormattedText number = SamplerZoneMapViewLabel((beat / 4 + 1).ToString(CultureInfo.InvariantCulture), secondary, 10, pixelsPerDip);
                    drawingContext.DrawText(number, new Point(x + 3, 1));
                }
            }
        }

        DrawWave(drawingContext, width, height, accent);
        DrawChops(drawingContext, width, height, primary, pixelsPerDip);

        if (IsOverview)
        {
            // Gezeigter Ausschnitt als Rahmen.
            Pen frame = new(accent, 1.5);
            drawingContext.DrawRectangle(null, frame, new Rect(ViewStart * width, 0.75, Math.Max(3, ViewLength * width), height - 1.5));
        }

        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        Point point = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
        if (IsOverview)
        {
            _isMovingView = true;
            MoveViewTo(point.X);
            return;
        }

        if (Editor is not { } editor)
        {
            return;
        }

        double fraction = Fraction(point.X);
        (int edgeChop, bool isStart) = EdgeAt(point.X);
        if (edgeChop >= 0)
        {
            _dragChop = edgeChop;
            _dragIsStart = isStart;
            _dragPosition = fraction;
            editor.SelectedChopIndex = edgeChop;
            return;
        }

        int chop = editor.ChopAtFraction(fraction);
        if (chop >= 0)
        {
            editor.PlayChop(chop, 0.85);
            _isPlaying = true;
        }
        else if (IsManual)
        {
            editor.AddChopAt(fraction);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (!IsMouseCaptured)
        {
            Cursor = !IsOverview && EdgeAt(point.X).Chop >= 0 ? Cursors.SizeWE : IsOverview ? Cursors.Hand : Cursors.Arrow;
            return;
        }

        if (_isMovingView)
        {
            MoveViewTo(point.X);
        }
        else if (_dragChop >= 0)
        {
            _dragPosition = Fraction(Math.Clamp(point.X, 0, ActualWidth));
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (Editor is { } editor)
        {
            if (_dragChop >= 0 && !double.IsNaN(_dragPosition))
            {
                editor.MoveChopEdge(_dragChop, _dragIsStart, _dragPosition);
            }

            if (_isPlaying)
            {
                editor.ReleaseNote();
            }
        }

        _dragChop = -1;
        _dragPosition = double.NaN;
        _isPlaying = false;
        _isMovingView = false;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);
        if (IsOverview)
        {
            return;
        }

        double steps = e.Delta / 120.0;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            // Zoomen um die Mausposition.
            double anchor = Fraction(e.GetPosition(this).X);
            double length = Math.Clamp(ViewLength * Math.Pow(0.8, steps), 0.01, 1.0);
            double relative = (anchor - ViewStart) / Math.Max(0.001, ViewLength);
            ViewLength = length;
            ViewStart = Math.Clamp(anchor - (relative * length), 0.0, Math.Max(0.0, 1.0 - length));
        }
        else
        {
            ViewStart = Math.Clamp(ViewStart - (steps * ViewLength * 0.15), 0.0, Math.Max(0.0, 1.0 - ViewLength));
        }

        e.Handled = true;
    }

    private static DependencyProperty Render(string name, Type type, object? defaultValue) => DependencyProperty.Register(
        name, type, typeof(SamplerSongWaveformView), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    private static FormattedText SamplerZoneMapViewLabel(string text, Brush brush, double size, double pixelsPerDip)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, pixelsPerDip);

    private double X(double fraction, double width) => (fraction - RangeStart) / RangeLength * width;

    private double Fraction(double x) => RangeStart + (Math.Clamp(x / Math.Max(1.0, ActualWidth), 0.0, 1.0) * RangeLength);

    private void MoveViewTo(double x)
    {
        double center = Math.Clamp(x / Math.Max(1.0, ActualWidth), 0.0, 1.0);
        ViewStart = Math.Clamp(center - (ViewLength / 2.0), 0.0, Math.Max(0.0, 1.0 - ViewLength));
    }

    // Kante eines Chops unter der Maus (der gewählte zuerst).
    private (int Chop, bool IsStart) EdgeAt(double x)
    {
        double width = ActualWidth;
        foreach (SamplerChopPadViewModel chop in (Chops ?? []).OrderByDescending(chop => chop.Index == SelectedIndex))
        {
            if (Math.Abs(X(chop.StartFraction, width) - x) <= Grip)
            {
                return (chop.Index, true);
            }

            if (chop.Index == SelectedIndex && Math.Abs(X(chop.EndFraction, width) - x) <= Grip)
            {
                return (chop.Index, false);
            }
        }

        return (-1, false);
    }

    private void DrawWave(DrawingContext drawingContext, double width, double height, Brush accent)
    {
        double middle = height / 2;
        double scale = height * 0.46;
        IReadOnlyList<IReadOnlyList<double>> stems = StemPeaks ?? [];
        if (stems.Count == 4 && stems[0].Count > 0)
        {
            // Stems übereinander und gespiegelt: Drums innen, darüber Bass, Melodie, Gesang; ausgeschaltete fehlen.
            int columns = stems[0].Count;
            int first = Math.Max(0, (int)Math.Floor(RangeStart * columns));
            int last = Math.Min(columns - 1, (int)Math.Ceiling((RangeStart + RangeLength) * columns));
            double maxSum = 1e-6;
            for (int column = first; column <= last; column++)
            {
                maxSum = Math.Max(maxSum, stems[0][column] + stems[1][column] + stems[2][column] + stems[3][column]);
            }

            double[] lower = new double[last - first + 1];
            foreach (int stem in (int[])[3, 2, 1, 0])
            {
                if ((StemMask & (1 << stem)) == 0)
                {
                    continue;
                }

                Brush brush = (TryFindResource(StemColorKeys[stem]) as Brush ?? Brushes.Gray).Clone();
                brush.Opacity = 0.85;
                brush.Freeze();
                StreamGeometry geometry = new();
                using (StreamGeometryContext context = geometry.Open())
                {
                    for (int column = first; column <= last; column++)
                    {
                        double x = X((column + 0.5) / columns, width);
                        double from = lower[column - first] / maxSum * scale;
                        double to = (lower[column - first] + stems[stem][column]) / maxSum * scale;
                        context.BeginFigure(new Point(x, middle - to), isFilled: false, isClosed: false);
                        context.LineTo(new Point(x, middle - from), isStroked: true, isSmoothJoin: false);
                        context.BeginFigure(new Point(x, middle + from), isFilled: false, isClosed: false);
                        context.LineTo(new Point(x, middle + to), isStroked: true, isSmoothJoin: false);
                        lower[column - first] += stems[stem][column];
                    }
                }

                geometry.Freeze();
                drawingContext.DrawGeometry(null, new Pen(brush, Math.Max(1.0, width / Math.Max(1, last - first + 1))), geometry);
            }

            return;
        }

        if (Peaks is not { Count: >= 2 } peaks)
        {
            return;
        }

        int count = peaks.Count / 2;
        int start = Math.Max(0, (int)Math.Floor(RangeStart * count));
        int end = Math.Min(count - 1, (int)Math.Ceiling((RangeStart + RangeLength) * count));
        StreamGeometry wave = new();
        using (StreamGeometryContext context = wave.Open())
        {
            for (int column = start; column <= end; column++)
            {
                double x = X((column + 0.5) / count, width);
                double top = middle - (peaks[(2 * column) + 1] * scale);
                double bottom = middle - (peaks[2 * column] * scale);
                context.BeginFigure(new Point(x, top), isFilled: false, isClosed: false);
                context.LineTo(new Point(x, Math.Max(bottom, top + 1)), isStroked: true, isSmoothJoin: false);
            }
        }

        wave.Freeze();
        drawingContext.DrawGeometry(null, new Pen(accent, Math.Max(1.0, width / Math.Max(1, end - start + 1))), wave);
    }

    private void DrawChops(DrawingContext drawingContext, double width, double height, Brush primary, double pixelsPerDip)
    {
        foreach (SamplerChopPadViewModel chop in Chops ?? [])
        {
            Brush color = TryFindResource(chop.ColorKey) as Brush ?? Brushes.Orange;
            bool isSelected = chop.Index == SelectedIndex;
            double start = chop.StartFraction;
            double end = chop.EndFraction;
            if (chop.Index == _dragChop && !double.IsNaN(_dragPosition))
            {
                (start, end) = _dragIsStart ? (Math.Min(_dragPosition, end), end) : (start, Math.Max(_dragPosition, start));
            }

            double left = X(start, width);
            double right = X(end, width);
            if (IsOverview)
            {
                drawingContext.DrawRectangle(color, null, new Rect(left, 0, 1.5, Math.Min(6, height)));
                continue;
            }

            if (isSelected)
            {
                Brush fill = color.Clone();
                fill.Opacity = 0.22;
                fill.Freeze();
                drawingContext.DrawRectangle(fill, null, new Rect(left, 0, Math.Max(1, right - left), height));
                drawingContext.DrawLine(new Pen(color, 1.2) { DashStyle = DashStyles.Dash }, new Point(right, 0), new Point(right, height));
            }

            drawingContext.DrawLine(new Pen(color, isSelected ? 2 : 1.2), new Point(left, 0), new Point(left, height));
            FormattedText number = SamplerZoneMapViewLabel(chop.Number.ToString(CultureInfo.InvariantCulture), Brushes.Black, 10, pixelsPerDip);
            Rect tag = new(left, height - number.Height - 4, number.Width + 8, number.Height + 2);
            drawingContext.DrawRoundedRectangle(color, isSelected ? new Pen(primary, 1.5) : null, tag, 2, 2);
            drawingContext.DrawText(number, new Point(left + 4, height - number.Height - 3));
        }
    }
}

/// <summary>
/// Tasten der Art Chops: jeder Chop auf seiner Taste in seiner Farbe (Chop 1 = C1 …), der gewählte mit weißem Rand, der
/// Bereich des Tastatur-Modus hell hinterlegt. Klick spielt die Taste (je weiter unten, desto lauter).
/// </summary>
public sealed class SamplerChopKeysView : FrameworkElement
{
    /// <summary>Alle 32 Pads.</summary>
    public static readonly DependencyProperty ChopsProperty = DependencyProperty.Register(
        nameof(Chops), typeof(IReadOnlyList<SamplerChopPadViewModel>), typeof(SamplerChopKeysView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gewählter Chop.</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(SamplerChopKeysView), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Taste des ersten Chops.</summary>
    public static readonly DependencyProperty BaseNoteProperty = DependencyProperty.Register(
        nameof(BaseNote), typeof(int), typeof(SamplerChopKeysView), new FrameworkPropertyMetadata(24, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Tastatur-Modus an (Bereich zeigen).</summary>
    public static readonly DependencyProperty ShowsKeyboardRangeProperty = DependencyProperty.Register(
        nameof(ShowsKeyboardRange), typeof(bool), typeof(SamplerChopKeysView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Tiefste Taste des Tastatur-Modus.</summary>
    public static readonly DependencyProperty KeyboardLowProperty = DependencyProperty.Register(
        nameof(KeyboardLow), typeof(int), typeof(SamplerChopKeysView), new FrameworkPropertyMetadata(60, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Höchste Taste des Tastatur-Modus.</summary>
    public static readonly DependencyProperty KeyboardHighProperty = DependencyProperty.Register(
        nameof(KeyboardHigh), typeof(int), typeof(SamplerChopKeysView), new FrameworkPropertyMetadata(96, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(SamplerEditorViewModel), typeof(SamplerChopKeysView), new PropertyMetadata(null));

    private static readonly bool[] IsBlack = [false, true, false, true, false, false, true, false, true, false, true, false];
    private int _playingKey = -1;

    /// <summary>Erstellt die Tasten.</summary>
    public SamplerChopKeysView()
    {
        Focusable = true;
        MinHeight = 44;
    }

    /// <summary>Alle Pads.</summary>
    public IReadOnlyList<SamplerChopPadViewModel>? Chops
    {
        get => (IReadOnlyList<SamplerChopPadViewModel>?)GetValue(ChopsProperty);
        set => SetValue(ChopsProperty, value);
    }

    /// <summary>Gewählter Chop.</summary>
    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Taste des ersten Chops.</summary>
    public int BaseNote
    {
        get => (int)GetValue(BaseNoteProperty);
        set => SetValue(BaseNoteProperty, value);
    }

    /// <summary>Tastatur-Modus an.</summary>
    public bool ShowsKeyboardRange
    {
        get => (bool)GetValue(ShowsKeyboardRangeProperty);
        set => SetValue(ShowsKeyboardRangeProperty, value);
    }

    /// <summary>Tiefste Taste des Tastatur-Modus.</summary>
    public int KeyboardLow
    {
        get => (int)GetValue(KeyboardLowProperty);
        set => SetValue(KeyboardLowProperty, value);
    }

    /// <summary>Höchste Taste des Tastatur-Modus.</summary>
    public int KeyboardHigh
    {
        get => (int)GetValue(KeyboardHighProperty);
        set => SetValue(KeyboardHighProperty, value);
    }

    /// <summary>Der Editor.</summary>
    public SamplerEditorViewModel? Editor
    {
        get => (SamplerEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    private int LowNote => BaseNote - (BaseNote % 12);

    private int HighNote
    {
        get
        {
            int high = Math.Max(BaseNote + 31, ShowsKeyboardRange ? KeyboardHigh : 0);
            return Math.Min(127, high + (11 - (high % 12)));
        }
    }

    private int WhiteCount
    {
        get
        {
            int count = 0;
            for (int note = LowNote; note <= HighNote; note++)
            {
                count += IsBlack[note % 12] ? 0 : 1;
            }

            return Math.Max(1, count);
        }
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double whiteWidth = ActualWidth / WhiteCount;
        double height = ActualHeight;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Brush whiteKey = new SolidColorBrush(Color.FromRgb(0xD9, 0xDC, 0xE2));
        Brush blackKey = new SolidColorBrush(Color.FromRgb(0x22, 0x26, 0x2D));
        Brush range = TryFindResource("Brush.Accent.Soft") as Brush ?? Brushes.LightSteelBlue;
        Brush accent = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        Pen edge = new(new SolidColorBrush(Color.FromRgb(0x12, 0x14, 0x18)), 1);
        Pen selected = new(Brushes.White, 2);
        foreach (bool drawBlack in (bool[])[false, true])
        {
            for (int note = LowNote; note <= HighNote; note++)
            {
                if (IsBlack[note % 12] != drawBlack)
                {
                    continue;
                }

                Rect rect = KeyRect(note, whiteWidth, height);
                SamplerChopPadViewModel? chop = ChopOf(note);
                Brush fill = note == _playingKey ? accent
                    : chop is { HasChop: true } ? Shade(TryFindResource(chop.ColorKey) as Brush ?? Brushes.Orange, drawBlack ? 0.6 : 1.0)
                    : ShowsKeyboardRange && note >= KeyboardLow && note <= KeyboardHigh ? range
                    : drawBlack ? blackKey : whiteKey;
                drawingContext.DrawRectangle(fill, chop?.Index == SelectedIndex && chop.HasChop ? selected : edge, rect);
                if (!drawBlack && note % 12 == 0)
                {
                    FormattedText name = new(SamplerEditorViewModel.NoteName(note), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9, Brushes.Black, pixelsPerDip);
                    drawingContext.DrawText(name, new Point(rect.X + ((rect.Width - name.Width) / 2), height - name.Height - 2));
                }
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        Point point = e.GetPosition(this);
        if (Editor is not { } editor || NoteAt(point) is not int note)
        {
            return;
        }

        double velocity = 0.35 + (0.65 * Math.Clamp(point.Y / Math.Max(1.0, ActualHeight), 0.0, 1.0));
        if (ChopOf(note) is { HasChop: true } chop)
        {
            editor.PlayChop(chop.Index, velocity);
        }
        else
        {
            editor.PlayNote(note, velocity);
        }

        _playingKey = note;
        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        Editor?.ReleaseNote();
        _playingKey = -1;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    private static Brush Shade(Brush brush, double factor)
    {
        if (factor >= 0.999 || brush is not SolidColorBrush solid)
        {
            return brush;
        }

        Color color = solid.Color;
        SolidColorBrush shaded = new(Color.FromRgb((byte)(color.R * factor), (byte)(color.G * factor), (byte)(color.B * factor)));
        shaded.Freeze();
        return shaded;
    }

    private SamplerChopPadViewModel? ChopOf(int note)
    {
        int index = note - BaseNote;
        return Chops is { } chops && index >= 0 && index < chops.Count ? chops[index] : null;
    }

    private Rect KeyRect(int note, double whiteWidth, double height)
    {
        int whites = 0;
        for (int key = LowNote; key < note; key++)
        {
            whites += IsBlack[key % 12] ? 0 : 1;
        }

        return IsBlack[note % 12]
            ? new Rect((whites * whiteWidth) - (whiteWidth * 0.32), 0, whiteWidth * 0.64, height * 0.6)
            : new Rect(whites * whiteWidth, 0, Math.Max(1, whiteWidth - 1), height);
    }

    private int? NoteAt(Point point)
    {
        double whiteWidth = ActualWidth / WhiteCount;
        double height = ActualHeight;
        for (int note = LowNote; note <= HighNote; note++)
        {
            if (IsBlack[note % 12] && KeyRect(note, whiteWidth, height).Contains(point))
            {
                return note;
            }
        }

        for (int note = LowNote; note <= HighNote; note++)
        {
            if (!IsBlack[note % 12] && KeyRect(note, whiteWidth, height).Contains(point))
            {
                return note;
            }
        }

        return null;
    }
}

/// <summary>
/// X/Y-Pad der Seite Klang des AF Sampler: vier Ecken (links unten, rechts unten, links oben, rechts oben) mit ihren
/// Namen, der Punkt zeigt die Lage. Ziehen setzt die Lage (0 … 1, oben = 1); Pfeiltasten schieben sie fein. Solange
/// der Morph nicht läuft, ist der Punkt hohl und die Fläche gedimmt.
/// </summary>
public sealed class SamplerMorphPadView : FrameworkElement
{
    /// <summary>Lage waagerecht (0 … 1).</summary>
    public static readonly DependencyProperty XProperty = DependencyProperty.Register(
        nameof(X), typeof(double), typeof(SamplerMorphPadView), new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Lage senkrecht (0 unten … 1 oben).</summary>
    public static readonly DependencyProperty YProperty = DependencyProperty.Register(
        nameof(Y), typeof(double), typeof(SamplerMorphPadView), new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Namen der vier Ecken.</summary>
    public static readonly DependencyProperty CornerNamesProperty = DependencyProperty.Register(
        nameof(CornerNames), typeof(IReadOnlyList<string>), typeof(SamplerMorphPadView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Der Morph läuft (alle Ecken belegt, eingeschaltet).</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(SamplerMorphPadView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isDragging;

    /// <summary>Erzeugt das Pad.</summary>
    public SamplerMorphPadView()
    {
        Focusable = true;
        Cursor = Cursors.Cross;
        ClipToBounds = true;
    }

    /// <summary>Lage waagerecht.</summary>
    public double X
    {
        get => (double)GetValue(XProperty);
        set => SetValue(XProperty, value);
    }

    /// <summary>Lage senkrecht.</summary>
    public double Y
    {
        get => (double)GetValue(YProperty);
        set => SetValue(YProperty, value);
    }

    /// <summary>Namen der Ecken.</summary>
    public IReadOnlyList<string>? CornerNames
    {
        get => (IReadOnlyList<string>?)GetValue(CornerNamesProperty);
        set => SetValue(CornerNamesProperty, value);
    }

    /// <summary>Der Morph läuft.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 20 || height < 20)
        {
            return;
        }

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Brush lane = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black;
        Brush line = TryFindResource("Brush.Lane.Line") as Brush ?? Brushes.DimGray;
        Brush border = TryFindResource("Brush.Border") as Brush ?? Brushes.Gray;
        Brush secondary = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Brush accent = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        Brush accentSoft = TryFindResource("Brush.Accent.Soft") as Brush ?? Brushes.DarkSlateBlue;
        Rect area = new(0.5, 0.5, width - 1, height - 1);
        drawingContext.DrawRoundedRectangle(lane, new Pen(IsKeyboardFocused ? accent : border, 1), area, 3, 3);
        Pen gridPen = new(line, 1);
        for (int step = 1; step < 4; step++)
        {
            double gx = Math.Round(width * step / 4.0) + 0.5;
            double gy = Math.Round(height * step / 4.0) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(gx, 4), new Point(gx, height - 4));
            drawingContext.DrawLine(gridPen, new Point(4, gy), new Point(width - 4, gy));
        }

        IReadOnlyList<string> names = CornerNames ?? [];
        for (int index = 0; index < 4 && index < names.Count; index++)
        {
            FormattedText text = new(names[index], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, secondary, pixelsPerDip)
            {
                MaxTextWidth = Math.Max(10, (width / 2) - 12),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
            };
            bool right = index is 1 or 3;
            bool top = index >= 2;
            double tx = right ? width - 8 - text.Width : 8;
            double ty = top ? 6 : height - 6 - text.Height;
            drawingContext.DrawText(text, new Point(tx, ty));
        }

        Point point = new(Math.Clamp(X, 0, 1) * width, (1 - Math.Clamp(Y, 0, 1)) * height);
        if (IsActive)
        {
            drawingContext.DrawEllipse(accentSoft, null, point, 18, 18);
            drawingContext.DrawEllipse(accent, new Pen(lane, 2), point, 7, 7);
        }
        else
        {
            drawingContext.DrawEllipse(null, new Pen(secondary, 2), point, 6, 6);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        _isDragging = CaptureMouse();
        MoveTo(e.GetPosition(this));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (_isDragging)
        {
            MoveTo(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _isDragging = false;
        ReleaseMouseCapture();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _isDragging = false;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.1 : 0.02;
        switch (e.Key)
        {
            case Key.Left:
                X = Math.Clamp(X - step, 0, 1);
                break;
            case Key.Right:
                X = Math.Clamp(X + step, 0, 1);
                break;
            case Key.Up:
                Y = Math.Clamp(Y + step, 0, 1);
                break;
            case Key.Down:
                Y = Math.Clamp(Y - step, 0, 1);
                break;
            default:
                return;
        }

        e.Handled = true;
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

    private void MoveTo(Point position)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        X = Math.Round(Math.Clamp(position.X / ActualWidth, 0, 1), 3);
        Y = Math.Round(Math.Clamp(1 - (position.Y / ActualHeight), 0, 1), 3);
    }
}
