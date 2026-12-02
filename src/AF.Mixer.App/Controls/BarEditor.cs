using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Balken zum Zeichnen (AF Wave: Schritt-Modulator, Obertöne im Wellen-Editor). Klicken oder Ziehen setzt die Werte,
/// über mehrere Balken gezogen entsteht eine Linie; bipolar von der Mitte aus. Rechtsklick setzt einen Balken auf null.
/// </summary>
public sealed class BarEditor : FrameworkElement
{
    /// <summary>Das Modell.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(IBarEditor), typeof(BarEditor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Die Werte (zum Neuzeichnen gebunden).</summary>
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(BarEditor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Balken.</summary>
    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(
        nameof(BarBrush), typeof(Brush), typeof(BarEditor), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fläche.</summary>
    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(
        nameof(Background), typeof(Brush), typeof(BarEditor), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hilfslinien.</summary>
    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush), typeof(Brush), typeof(BarEditor), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hervorgehobener Balken (laufender Schritt; −1 = keiner) – gebunden, damit neu gezeichnet wird.</summary>
    public static readonly DependencyProperty HighlightedProperty = DependencyProperty.Register(
        nameof(Highlighted), typeof(int), typeof(BarEditor), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Inset = 6.0;
    private bool _isPainting;
    private int _lastIndex = -1;
    private double _lastValue;

    /// <summary>Erzeugt die Balken.</summary>
    public BarEditor()
    {
        Cursor = Cursors.Pen;
    }

    /// <summary>Das Modell.</summary>
    public IBarEditor? Editor
    {
        get => (IBarEditor?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Werte.</summary>
    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    /// <summary>Balken.</summary>
    public Brush BarBrush
    {
        get => (Brush)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Hilfslinien.</summary>
    public Brush GuideBrush
    {
        get => (Brush)GetValue(GuideBrushProperty);
        set => SetValue(GuideBrushProperty, value);
    }

    /// <summary>Hervorgehobener Balken.</summary>
    public int Highlighted
    {
        get => (int)GetValue(HighlightedProperty);
        set => SetValue(HighlightedProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        drawingContext.DrawRoundedRectangle(Background, null, bounds, 3, 3);
        IReadOnlyList<double>? values = Values ?? Editor?.Values;
        if (values is not { Count: > 0 } || Editor is not { } editor)
        {
            return;
        }

        double width = ActualWidth - (2 * Inset);
        double height = ActualHeight - (2 * Inset);
        double cell = width / values.Count;
        double zero = editor.IsBipolar ? Inset + (height / 2.0) : Inset + height;
        Pen guide = new(GuideBrush, 1.0) { DashStyle = DashStyles.Dash };
        guide.Freeze();
        drawingContext.PushOpacity(0.4);
        drawingContext.DrawLine(guide, new Point(Inset, zero), new Point(Inset + width, zero));
        drawingContext.Pop();
        // Beim Spielen: der laufende Schritt voll, die übrigen gedämpft, darunter eine Marke.
        int highlighted = editor.HighlightedIndex;
        for (int index = 0; index < values.Count; index++)
        {
            double value = Math.Clamp(values[index], editor.IsBipolar ? -1.0 : 0.0, 1.0);
            double top = editor.IsBipolar ? zero - (value * height / 2.0) : zero - (value * height);
            Rect bar = new(Inset + (index * cell) + 1.0, Math.Min(top, zero), Math.Max(1.0, cell - 2.0), Math.Max(1.0, Math.Abs(zero - top)));
            drawingContext.PushOpacity(highlighted < 0 ? 0.8 : index == highlighted ? 1.0 : 0.5);
            drawingContext.DrawRectangle(BarBrush, null, bar);
            drawingContext.Pop();
        }

        if (highlighted >= 0 && highlighted < values.Count)
        {
            drawingContext.DrawRectangle(BarBrush, null, new Rect(Inset + (highlighted * cell) + 1.0, Inset + height + 2.0, Math.Max(1.0, cell - 2.0), 2.0));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Editor is null)
        {
            return;
        }

        _isPainting = true;
        _lastIndex = -1;
        CaptureMouse();
        Paint(e.GetPosition(this));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_isPainting)
        {
            Paint(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_isPainting)
        {
            return;
        }

        _isPainting = false;
        ReleaseMouseCapture();
        Editor?.EndEdit();
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (Editor is not { } editor || IndexAt(e.GetPosition(this).X) is not int index)
        {
            return;
        }

        editor.SetValue(index, 0.0);
        editor.EndEdit();
        InvalidateVisual();
        e.Handled = true;
    }

    private void Paint(Point point)
    {
        if (Editor is not { } editor || IndexAt(point.X) is not int index)
        {
            return;
        }

        double height = Math.Max(1.0, ActualHeight - (2 * Inset));
        double fraction = Math.Clamp((Inset + height - point.Y) / height, 0.0, 1.0);
        double value = editor.IsBipolar ? (fraction * 2.0) - 1.0 : fraction;

        // Über mehrere Balken gezogen: die übersprungenen auf der Linie dazwischen.
        if (_lastIndex >= 0 && Math.Abs(index - _lastIndex) > 1)
        {
            int step = Math.Sign(index - _lastIndex);
            for (int between = _lastIndex + step; between != index; between += step)
            {
                double t = (double)(between - _lastIndex) / (index - _lastIndex);
                editor.SetValue(between, _lastValue + ((value - _lastValue) * t));
            }
        }

        editor.SetValue(index, value);
        _lastIndex = index;
        _lastValue = value;
        InvalidateVisual();
    }

    private int? IndexAt(double x)
    {
        int count = (Values ?? Editor?.Values)?.Count ?? 0;
        if (count == 0)
        {
            return null;
        }

        double width = Math.Max(1.0, ActualWidth - (2 * Inset));
        return Math.Clamp((int)((x - Inset) / width * count), 0, count - 1);
    }
}
