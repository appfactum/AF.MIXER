using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Mini-Klaviatur der AF Keys (A0 … C8): zeigt, welche Tasten Schicht A und welche Schicht B spielen. Im Split-Modus
/// liegt B links vom Splitpunkt (eingefärbt), eine gestrichelte Linie markiert ihn; Klicken oder Ziehen setzt ihn,
/// das Mausrad verschiebt ihn um Halbtöne. Beim Layer-Modus ist die ganze Klaviatur eingefärbt.
/// </summary>
public sealed class KeysSplitBar : FrameworkElement
{
    private const int FirstNote = 21;
    private const int LastNote = 108;

    /// <summary>Splitpunkt (erste Note von Schicht A).</summary>
    public static readonly DependencyProperty SplitNoteProperty = DependencyProperty.Register(
        nameof(SplitNote), typeof(int), typeof(KeysSplitBar),
        new FrameworkPropertyMetadata(60, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Split-Modus (Splitpunkt zu sehen und einstellbar).</summary>
    public static readonly DependencyProperty IsSplitProperty = DependencyProperty.Register(
        nameof(IsSplit), typeof(bool), typeof(KeysSplitBar), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Layer-Modus (beide Schichten auf der ganzen Klaviatur).</summary>
    public static readonly DependencyProperty IsLayeredProperty = DependencyProperty.Register(
        nameof(IsLayered), typeof(bool), typeof(KeysSplitBar), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Akzentfarbe (Bereich von B, Splitlinie).</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(KeysSplitBar), new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Weiße Tasten.</summary>
    public static readonly DependencyProperty KeyBrushProperty = DependencyProperty.Register(
        nameof(KeyBrush), typeof(Brush), typeof(KeysSplitBar), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schwarze Tasten und Linien.</summary>
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(KeysSplitBar), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    static KeysSplitBar()
    {
        FocusableProperty.OverrideMetadata(typeof(KeysSplitBar), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Splitpunkt.</summary>
    public int SplitNote
    {
        get => (int)GetValue(SplitNoteProperty);
        set => SetValue(SplitNoteProperty, value);
    }

    /// <summary>Split-Modus.</summary>
    public bool IsSplit
    {
        get => (bool)GetValue(IsSplitProperty);
        set => SetValue(IsSplitProperty, value);
    }

    /// <summary>Layer-Modus.</summary>
    public bool IsLayered
    {
        get => (bool)GetValue(IsLayeredProperty);
        set => SetValue(IsLayeredProperty, value);
    }

    /// <summary>Akzentfarbe.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Weiße Tasten.</summary>
    public Brush KeyBrush
    {
        get => (Brush)GetValue(KeyBrushProperty);
        set => SetValue(KeyBrushProperty, value);
    }

    /// <summary>Schwarze Tasten und Linien.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    private static bool IsBlack(int note) => (note % 12) is 1 or 3 or 6 or 8 or 10;

    private static int WhiteKeyCount
    {
        get
        {
            int count = 0;
            for (int note = FirstNote; note <= LastNote; note++)
            {
                if (!IsBlack(note))
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => new(double.IsInfinity(availableSize.Width) ? WhiteKeyCount * 8.0 : availableSize.Width, 30.0);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        int whiteCount = WhiteKeyCount;
        double whiteWidth = width / whiteCount;
        Pen line = new(LineBrush, 0.6);
        Brush shade = Accent.CloneCurrentValue();
        shade.Opacity = 0.28;
        shade.Freeze();

        // Weiße Tasten, die von Schicht B gespielten eingefärbt.
        int whiteIndex = 0;
        for (int note = FirstNote; note <= LastNote; note++)
        {
            if (IsBlack(note))
            {
                continue;
            }

            Rect key = new(whiteIndex * whiteWidth, 0, whiteWidth, height);
            drawingContext.DrawRectangle(KeyBrush, line, key);
            if (IsLayered || (IsSplit && note < SplitNote))
            {
                drawingContext.DrawRectangle(shade, null, key);
            }

            whiteIndex++;
        }

        // Schwarze Tasten.
        whiteIndex = 0;
        for (int note = FirstNote; note <= LastNote; note++)
        {
            if (IsBlack(note))
            {
                Rect key = new((whiteIndex * whiteWidth) - (whiteWidth * 0.32), 0, whiteWidth * 0.64, height * 0.6);
                drawingContext.DrawRectangle(LineBrush, null, key);
                if (IsLayered || (IsSplit && note < SplitNote))
                {
                    drawingContext.DrawRectangle(shade, null, key);
                }
            }
            else
            {
                whiteIndex++;
            }
        }

        if (IsSplit)
        {
            double x = XOfNote(SplitNote, whiteWidth);
            Pen marker = new(Accent, 2.0) { DashStyle = DashStyles.Dash };
            drawingContext.DrawLine(marker, new Point(x, -2), new Point(x, height + 2));
        }

        if (IsKeyboardFocused)
        {
            drawingContext.DrawRectangle(null, new Pen(Accent, 1.5), new Rect(0, 0, width, height));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (IsSplit)
        {
            CaptureMouse();
            SetFromPoint(e.GetPosition(this));
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            SetFromPoint(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);
        if (IsSplit)
        {
            SplitNote = Math.Clamp(SplitNote + (e.Delta > 0 ? 1 : -1), 28, 100);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (!IsSplit)
        {
            return;
        }

        int step = e.Key switch
        {
            Key.Left => -1,
            Key.Right => 1,
            Key.PageDown => -12,
            Key.PageUp => 12,
            _ => 0,
        };
        if (step != 0)
        {
            SplitNote = Math.Clamp(SplitNote + step, 28, 100);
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

    private static double XOfNote(int note, double whiteWidth)
    {
        int whiteIndex = 0;
        for (int current = FirstNote; current < note && current <= LastNote; current++)
        {
            if (!IsBlack(current))
            {
                whiteIndex++;
            }
        }

        return whiteIndex * whiteWidth;
    }

    private void SetFromPoint(Point point)
    {
        double whiteWidth = ActualWidth / WhiteKeyCount;
        int whiteIndex = (int)Math.Round(Math.Clamp(point.X, 0.0, ActualWidth) / whiteWidth);
        int note = FirstNote;
        int counted = 0;
        while (note < LastNote && counted < whiteIndex)
        {
            if (!IsBlack(note))
            {
                counted++;
            }

            note++;
        }

        while (IsBlack(note))
        {
            note++;
        }

        SplitNote = Math.Clamp(note, 28, 100);
    }
}
