using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Wellenanzeige von AF Wave: die Wellen der Tabelle als gestaffelter 3D-Stapel (hinten blass, vorne kräftig), die
/// gespielte Welle in der Akzentfarbe mit allen Warps. Waagerecht ziehen verschiebt die Position, das Mausrad wählt die
/// Tabelle, ein Doppelklick öffnet den Wellen-Editor. Im Leisten-Modus (<see cref="IsStrip"/>) stehen die Wellen
/// nebeneinander; ein Klick wählt eine.
/// </summary>
public sealed class WavetableDisplay : FrameworkElement
{
    /// <summary>Wellen des Stapels (je ein Punkte-Array, Werte −1 … 1).</summary>
    public static readonly DependencyProperty FramesProperty = DependencyProperty.Register(
        nameof(Frames), typeof(IReadOnlyList<float[]>), typeof(WavetableDisplay), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Die gespielte Welle (hervorgehoben).</summary>
    public static readonly DependencyProperty CurrentWaveProperty = DependencyProperty.Register(
        nameof(CurrentWave), typeof(IReadOnlyList<float>), typeof(WavetableDisplay), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Position 0 … 1 zum Ziehen (schreibbar).</summary>
    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position), typeof(double), typeof(WavetableDisplay),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gezeigte Position 0 … 1 (mit Modulation, für die hervorgehobene Lage im Stapel).</summary>
    public static readonly DependencyProperty DisplayPositionProperty = DependencyProperty.Register(
        nameof(DisplayPosition), typeof(double), typeof(WavetableDisplay), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Leiste statt Stapel (Wellen-Editor).</summary>
    public static readonly DependencyProperty IsStripProperty = DependencyProperty.Register(
        nameof(IsStrip), typeof(bool), typeof(WavetableDisplay), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gewählte Welle der Leiste (schreibbar).</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(WavetableDisplay),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Mausrad nach oben.</summary>
    public static readonly DependencyProperty NextCommandProperty = DependencyProperty.Register(
        nameof(NextCommand), typeof(ICommand), typeof(WavetableDisplay), new PropertyMetadata(null));

    /// <summary>Mausrad nach unten.</summary>
    public static readonly DependencyProperty PreviousCommandProperty = DependencyProperty.Register(
        nameof(PreviousCommand), typeof(ICommand), typeof(WavetableDisplay), new PropertyMetadata(null));

    /// <summary>Doppelklick.</summary>
    public static readonly DependencyProperty OpenCommandProperty = DependencyProperty.Register(
        nameof(OpenCommand), typeof(ICommand), typeof(WavetableDisplay), new PropertyMetadata(null));

    /// <summary>Fläche.</summary>
    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(
        nameof(Background), typeof(Brush), typeof(WavetableDisplay), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gespielte Welle.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(WavetableDisplay), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Übrige Wellen.</summary>
    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush), typeof(Brush), typeof(WavetableDisplay), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Anfang der Positions-Bahn (eingestellte Position, 0 … 1); NaN ohne Bahn.</summary>
    public static readonly DependencyProperty BandFromProperty = DependencyProperty.Register(
        nameof(BandFrom), typeof(double), typeof(WavetableDisplay), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Ende der Positions-Bahn (Position plus volle Modulation); NaN ohne Bahn.</summary>
    public static readonly DependencyProperty BandToProperty = DependencyProperty.Register(
        nameof(BandTo), typeof(double), typeof(WavetableDisplay), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Positions-Bahn (die der Quelle).</summary>
    public static readonly DependencyProperty BandBrushProperty = DependencyProperty.Register(
        nameof(BandBrush), typeof(Brush), typeof(WavetableDisplay), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Inset = 8.0;
    private const double DepthX = 0.28;
    private const double DepthY = 0.42;
    private bool _isDragging;
    private double _dragStartX;
    private double _dragStartPosition;

    /// <summary>Erzeugt die Anzeige.</summary>
    public WavetableDisplay()
    {
        Focusable = true;
        FocusVisualStyle = null;
        Cursor = Cursors.SizeWE;
    }

    /// <summary>Wellen.</summary>
    public IReadOnlyList<float[]>? Frames
    {
        get => (IReadOnlyList<float[]>?)GetValue(FramesProperty);
        set => SetValue(FramesProperty, value);
    }

    /// <summary>
    /// Gespielte Welle. Bewusst als Liste statt Array: Eigenschaften vom Typ Array lassen sich in Vorlagen nicht setzen
    /// (WPF-Fehler MC4102 „PropertyArrayStart“).
    /// </summary>
    public IReadOnlyList<float>? CurrentWave
    {
        get => (IReadOnlyList<float>?)GetValue(CurrentWaveProperty);
        set => SetValue(CurrentWaveProperty, value);
    }

    /// <summary>Position.</summary>
    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Gezeigte Position.</summary>
    public double DisplayPosition
    {
        get => (double)GetValue(DisplayPositionProperty);
        set => SetValue(DisplayPositionProperty, value);
    }

    /// <summary>Leiste.</summary>
    public bool IsStrip
    {
        get => (bool)GetValue(IsStripProperty);
        set => SetValue(IsStripProperty, value);
    }

    /// <summary>Gewählte Welle.</summary>
    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Mausrad nach oben.</summary>
    public ICommand? NextCommand
    {
        get => (ICommand?)GetValue(NextCommandProperty);
        set => SetValue(NextCommandProperty, value);
    }

    /// <summary>Mausrad nach unten.</summary>
    public ICommand? PreviousCommand
    {
        get => (ICommand?)GetValue(PreviousCommandProperty);
        set => SetValue(PreviousCommandProperty, value);
    }

    /// <summary>Doppelklick.</summary>
    public ICommand? OpenCommand
    {
        get => (ICommand?)GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Gespielte Welle.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Übrige Wellen.</summary>
    public Brush GuideBrush
    {
        get => (Brush)GetValue(GuideBrushProperty);
        set => SetValue(GuideBrushProperty, value);
    }

    /// <summary>Anfang der Positions-Bahn.</summary>
    public double BandFrom
    {
        get => (double)GetValue(BandFromProperty);
        set => SetValue(BandFromProperty, value);
    }

    /// <summary>Ende der Positions-Bahn.</summary>
    public double BandTo
    {
        get => (double)GetValue(BandToProperty);
        set => SetValue(BandToProperty, value);
    }

    /// <summary>Farbe der Positions-Bahn.</summary>
    public Brush? BandBrush
    {
        get => (Brush?)GetValue(BandBrushProperty);
        set => SetValue(BandBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        drawingContext.DrawRoundedRectangle(Background, null, bounds, 3, 3);
        if (Frames is not { Count: > 0 } frames || ActualWidth < 4 * Inset || ActualHeight < 4 * Inset)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(bounds, 6, 6));
        if (IsStrip)
        {
            DrawStrip(drawingContext, frames);
        }
        else
        {
            DrawStack(drawingContext, frames);
        }

        drawingContext.Pop();
        if (IsKeyboardFocused)
        {
            drawingContext.DrawRoundedRectangle(null, new Pen(Accent, 1.5), new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2)), 3, 3);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (e.ClickCount == 2)
        {
            if (OpenCommand?.CanExecute(null) == true)
            {
                OpenCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        if (IsStrip)
        {
            SelectAt(e.GetPosition(this).X);
            e.Handled = true;
            return;
        }

        _isDragging = true;
        _dragStartX = e.GetPosition(this).X;
        _dragStartPosition = Position;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsStrip && e.LeftButton == MouseButtonState.Pressed)
        {
            SelectAt(e.GetPosition(this).X);
            return;
        }

        if (!_isDragging)
        {
            return;
        }

        double width = Math.Max(1.0, ActualWidth - (2 * Inset));
        double sensitivity = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.2 : 1.0;
        Position = Math.Clamp(_dragStartPosition + ((e.GetPosition(this).X - _dragStartX) / width * sensitivity), 0.0, 1.0);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        ICommand? command = e.Delta > 0 ? NextCommand : PreviousCommand;
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.005 : 0.02;
        switch (e.Key)
        {
            case Key.Left when !IsStrip:
                Position = Math.Clamp(Position - step, 0.0, 1.0);
                break;
            case Key.Right when !IsStrip:
                Position = Math.Clamp(Position + step, 0.0, 1.0);
                break;
            case Key.Left:
                SelectedIndex = Math.Max(0, SelectedIndex - 1);
                break;
            case Key.Right:
                SelectedIndex = Math.Min((Frames?.Count ?? 1) - 1, SelectedIndex + 1);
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

    // Stapel: hintere Wellen nach rechts oben versetzt und blasser; die gespielte Lage hervorgehoben.
    private void DrawStack(DrawingContext drawingContext, IReadOnlyList<float[]> frames)
    {
        double width = ActualWidth - (2 * Inset);
        double height = ActualHeight - (2 * Inset);
        double waveWidth = width * (1.0 - DepthX);
        double waveHeight = height * (1.0 - DepthY) * 0.5;
        int count = frames.Count;
        double current = Math.Clamp(DisplayPosition, 0.0, 1.0) * (count - 1);
        for (int index = count - 1; index >= 0; index--)
        {
            double depth = count == 1 ? 0.0 : (double)index / (count - 1);
            double left = Inset + (depth * width * DepthX);
            double middle = Inset + height - waveHeight - (depth * height * DepthY);
            double nearness = 1.0 - Math.Min(1.0, Math.Abs(index - current) / 3.0);
            Pen pen = new(GuideBrush, 1.0);
            pen.Freeze();
            drawingContext.PushOpacity(0.18 + (0.25 * (1.0 - depth)) + (0.35 * nearness));
            drawingContext.DrawGeometry(null, pen, WaveGeometry(frames[index], left, middle, waveWidth, waveHeight));
            drawingContext.Pop();
        }

        // Positions-Bahn: links am Stapel entlang die Achse der Position, darauf der Weg, den die Modulation die Position
        // führt (in der Farbe der Quelle), und ein Punkt auf der gerade gespielten Lage.
        if (BandBrush is { } bandBrush && double.IsFinite(BandFrom) && double.IsFinite(BandTo))
        {
            Point AxisAt(double position)
            {
                double depth = Math.Clamp(position, 0.0, 1.0);
                return new Point(Inset - 3.0 + (depth * width * DepthX), Inset + height - waveHeight - (depth * height * DepthY));
            }

            Pen axis = new(GuideBrush, 1.0);
            axis.Freeze();
            drawingContext.PushOpacity(0.5);
            drawingContext.DrawLine(axis, AxisAt(0.0), AxisAt(1.0));
            drawingContext.Pop();
            Pen band = new(bandBrush, 4.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            band.Freeze();
            drawingContext.PushOpacity(0.85);
            drawingContext.DrawLine(band, AxisAt(BandFrom), AxisAt(BandTo));
            drawingContext.Pop();
            drawingContext.DrawEllipse(Accent, null, AxisAt(DisplayPosition), 3.5, 3.5);
        }

        // Die gespielte Welle (mit Warps) auf ihrer Lage im Stapel, mit weichem Schein.
        if (CurrentWave is { Count: > 1 } wave)
        {
            double depth = count == 1 ? 0.0 : current / (count - 1);
            double left = Inset + (depth * width * DepthX);
            double middle = Inset + height - waveHeight - (depth * height * DepthY);
            Geometry geometry = WaveGeometry(wave, left, middle, waveWidth, waveHeight);
            Pen glow = new(Accent, 6.0) { LineJoin = PenLineJoin.Round };
            glow.Freeze();
            drawingContext.PushOpacity(0.18);
            drawingContext.DrawGeometry(null, glow, geometry);
            drawingContext.Pop();
            Pen line = new(Accent, 2.0) { LineJoin = PenLineJoin.Round };
            line.Freeze();
            drawingContext.DrawGeometry(null, line, geometry);
        }
    }

    // Leiste: alle Wellen nebeneinander, die gewählte hervorgehoben.
    private void DrawStrip(DrawingContext drawingContext, IReadOnlyList<float[]> frames)
    {
        double width = ActualWidth - (2 * Inset);
        double height = ActualHeight - (2 * Inset);
        double cellWidth = width / frames.Count;
        int selected = Math.Clamp(SelectedIndex, 0, frames.Count - 1);
        drawingContext.PushOpacity(0.25);
        drawingContext.DrawRectangle(Accent, null, new Rect(Inset + (selected * cellWidth), Inset, Math.Max(1.0, cellWidth), height));
        drawingContext.Pop();
        for (int index = 0; index < frames.Count; index++)
        {
            Pen pen = new(index == selected ? Accent : GuideBrush, index == selected ? 1.5 : 1.0);
            pen.Freeze();
            drawingContext.DrawGeometry(null, pen, WaveGeometry(frames[index], Inset + (index * cellWidth) + 1.0, Inset + (height / 2.0), Math.Max(1.0, cellWidth - 2.0), height * 0.42));
        }
    }

    private void SelectAt(double x)
    {
        int count = Frames?.Count ?? 0;
        if (count == 0)
        {
            return;
        }

        double width = Math.Max(1.0, ActualWidth - (2 * Inset));
        SelectedIndex = Math.Clamp((int)((x - Inset) / width * count), 0, count - 1);
    }

    private static StreamGeometry WaveGeometry(IReadOnlyList<float> wave, double left, double middle, double width, double halfHeight)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(left, middle - (wave[0] * halfHeight)), false, false);
            for (int index = 1; index < wave.Count; index++)
            {
                double x = left + (width * index / (wave.Count - 1));
                context.LineTo(new Point(x, middle - (Math.Clamp(wave[index], -1.2f, 1.2f) * halfHeight)), true, false);
            }
        }

        geometry.Freeze();
        return geometry;
    }
}
