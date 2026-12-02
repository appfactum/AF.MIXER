using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Komplette Klaviatur des virtuellen Keyboards (88 Tasten, A0 bis C8). Klick spielt eine Taste – je weiter unten
/// auf der Taste, desto kräftiger –, Ziehen gleitet über die Tasten (Glissando). Klingende Tasten leuchten, die
/// Tasten im Bereich der Computer-Tastatur tragen ihren Buchstaben, jedes C seinen Namen.
/// </summary>
public sealed class VirtualPianoKeys : FrameworkElement
{
    /// <summary>Das virtuelle Keyboard.</summary>
    public static readonly DependencyProperty KeyboardProperty = DependencyProperty.Register(
        nameof(Keyboard), typeof(VirtualKeyboardViewModel), typeof(VirtualPianoKeys), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnKeyboardChanged));

    /// <summary>Klingende Tasten.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(VirtualPianoKeys), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Markierung des Bereichs der Computer-Tastatur.</summary>
    public static readonly DependencyProperty RangeBrushProperty = DependencyProperty.Register(
        nameof(RangeBrush), typeof(Brush), typeof(VirtualPianoKeys), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    private const int WhiteKeyCount = 52;
    private const double BlackKeyWidthShare = 0.62;
    private const double BlackKeyHeightShare = 0.62;
    private static readonly bool[] IsBlackInOctave = [false, true, false, true, false, false, true, false, true, false, true, false];
    private static readonly Brush WhiteKey = Frozen(Color.FromRgb(0xFA, 0xFA, 0xF7), Color.FromRgb(0xE4, 0xE3, 0xDE));
    private static readonly Brush BlackKey = Frozen(Color.FromRgb(0x3A, 0x3A, 0x3E), Color.FromRgb(0x12, 0x12, 0x14));
    private static readonly Pen KeyEdge = FrozenPen(Color.FromRgb(0x70, 0x70, 0x70), 1.0);

    // Dezente Tastennamen: mittelgrau auf Weiß, hellgrau auf Schwarz.
    private static readonly Brush WhiteKeyLabel = FrozenSolid(Color.FromRgb(0x9A, 0x98, 0x92));
    private static readonly Brush BlackKeyLabel = FrozenSolid(Color.FromRgb(0x9E, 0x9E, 0xA6));

    private static SolidColorBrush FrozenSolid(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    private VirtualKeyboardViewModel? _subscribed;

    /// <summary>Erzeugt die Klaviatur.</summary>
    public VirtualPianoKeys()
    {
        Loaded += (_, _) => Subscribe(Keyboard);
        Unloaded += (_, _) => Subscribe(null);
        MinHeight = 70;
    }

    /// <summary>Das virtuelle Keyboard.</summary>
    public VirtualKeyboardViewModel? Keyboard
    {
        get => (VirtualKeyboardViewModel?)GetValue(KeyboardProperty);
        set => SetValue(KeyboardProperty, value);
    }

    /// <summary>Klingende Tasten.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Markierung des Bereichs der Computer-Tastatur.</summary>
    public Brush RangeBrush
    {
        get => (Brush)GetValue(RangeBrushProperty);
        set => SetValue(RangeBrushProperty, value);
    }

    private double WhiteWidth => ActualWidth / WhiteKeyCount;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => new(double.IsInfinity(availableSize.Width) ? WhiteKeyCount * 18 : availableSize.Width, 110);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        VirtualKeyboardViewModel? keyboard = Keyboard;
        double whiteWidth = WhiteWidth;
        double height = ActualHeight;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (whiteWidth <= 0 || height <= 0)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, height)));

        // Weiße Tasten.
        int whiteIndex = 0;
        for (int note = VirtualKeyboardViewModel.LowestNote; note <= VirtualKeyboardViewModel.HighestNote; note++)
        {
            if (IsBlack(note))
            {
                continue;
            }

            Rect key = new(whiteIndex * whiteWidth, 0, whiteWidth, height);
            drawingContext.DrawRoundedRectangle(keyboard?.IsSounding(note) == true ? Accent : WhiteKey, KeyEdge, new Rect(key.X + 0.5, -3, key.Width - 1, key.Height + 2.5), 2, 2);
            if (keyboard?.ComputerKeyFor(note) is { } letter)
            {
                drawingContext.DrawRectangle(RangeBrush, null, new Rect(key.X + 2, height - 5, key.Width - 4, 3));
                DrawLabel(drawingContext, letter, new Point(key.X + (key.Width / 2), height - 30), Brushes.Black, 10.5, FontWeights.SemiBold, pixelsPerDip);
            }

            // Jede Taste trägt ihren Namen (dezent); die C mit Oktave, das mittlere C hervorgehoben.
            if (note % 12 == 0)
            {
                string name = "C" + ((note / 12) - 1).ToString(CultureInfo.InvariantCulture);
                DrawLabel(drawingContext, name, new Point(key.X + (key.Width / 2), height - 14), note == 60 ? RangeBrush : Brushes.DimGray, 9, note == 60 ? FontWeights.Bold : FontWeights.Normal, pixelsPerDip);
            }
            else if (keyboard is not null && whiteWidth >= 11.0)
            {
                DrawLabel(drawingContext, keyboard.NoteName(note), new Point(key.X + (key.Width / 2), height - 14), WhiteKeyLabel, 8.5, FontWeights.Normal, pixelsPerDip);
            }

            whiteIndex++;
        }

        // Schwarze Tasten darüber.
        for (int note = VirtualKeyboardViewModel.LowestNote; note <= VirtualKeyboardViewModel.HighestNote; note++)
        {
            if (!IsBlack(note))
            {
                continue;
            }

            Rect key = BlackKeyRect(note, whiteWidth, height);
            drawingContext.DrawRoundedRectangle(keyboard?.IsSounding(note) == true ? Accent : BlackKey, KeyEdge, key, 2, 2);
            if (keyboard?.ComputerKeyFor(note) is { } letter)
            {
                drawingContext.DrawRectangle(RangeBrush, null, new Rect(key.X + 2, key.Bottom - 4, key.Width - 4, 2.5));
                DrawLabel(drawingContext, letter, new Point(key.X + (key.Width / 2), key.Bottom - 13), Brushes.White, 9.5, FontWeights.SemiBold, pixelsPerDip);
            }

            // Name der schwarzen Taste (dezent, klein): über dem Buchstaben der Computer-Taste, sonst unten auf der Taste.
            if (keyboard is not null && key.Width >= 13.0)
            {
                double labelY = keyboard.ComputerKeyFor(note) is null ? key.Bottom - 13 : key.Bottom - 26;
                DrawLabel(drawingContext, keyboard.NoteName(note), new Point(key.X + (key.Width / 2), labelY), BlackKeyLabel, 7.5, FontWeights.Normal, pixelsPerDip);
            }
        }

        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        PlayAt(e.GetPosition(this));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            PlayAt(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
        Keyboard?.ReleaseMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        Keyboard?.ReleaseMouse();
    }

    private static void OnKeyboardChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        VirtualPianoKeys piano = (VirtualPianoKeys)owner;
        if (piano.IsLoaded)
        {
            piano.Subscribe(e.NewValue as VirtualKeyboardViewModel);
        }
    }

    private static bool IsBlack(int note) => IsBlackInOctave[note % 12];

    private static int WhiteIndexOf(int note)
    {
        int index = 0;
        for (int current = VirtualKeyboardViewModel.LowestNote; current < note; current++)
        {
            if (!IsBlack(current))
            {
                index++;
            }
        }

        return index;
    }

    private static Rect BlackKeyRect(int note, double whiteWidth, double height)
    {
        // Eine schwarze Taste sitzt auf der Grenze zur nächsten weißen Taste.
        double boundary = WhiteIndexOf(note) * whiteWidth;
        double width = whiteWidth * BlackKeyWidthShare;
        return new Rect(boundary - (width / 2), 0, width, height * BlackKeyHeightShare);
    }

    private static Brush Frozen(Color top, Color bottom)
    {
        LinearGradientBrush brush = new(top, bottom, 90.0);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Color color, double thickness)
    {
        Pen pen = new(new SolidColorBrush(color), thickness);
        pen.Freeze();
        return pen;
    }

    private static void DrawLabel(DrawingContext drawingContext, string text, Point center, Brush brush, double size, FontWeight weight, double pixelsPerDip)
    {
        FormattedText formatted = new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, pixelsPerDip);
        drawingContext.DrawText(formatted, new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
    }

    private void PlayAt(Point position)
    {
        if (Keyboard is not { } keyboard || NoteAt(position) is not (int note, double share))
        {
            return;
        }

        keyboard.PressWithMouse(note, share);
    }

    // Note unter der Maus und Anteil der Höhe auf der Taste (0 oben … 1 unten = kräftiger Anschlag).
    private (int Note, double Share)? NoteAt(Point position)
    {
        double whiteWidth = WhiteWidth;
        double height = ActualHeight;
        if (whiteWidth <= 0 || height <= 0)
        {
            return null;
        }

        double y = Math.Clamp(position.Y, 0, height);
        if (y < height * BlackKeyHeightShare)
        {
            for (int note = VirtualKeyboardViewModel.LowestNote; note <= VirtualKeyboardViewModel.HighestNote; note++)
            {
                if (IsBlack(note) && BlackKeyRect(note, whiteWidth, height) is { } key && position.X >= key.Left && position.X < key.Right)
                {
                    return (note, y / key.Height);
                }
            }
        }

        int whiteIndex = Math.Clamp((int)(position.X / whiteWidth), 0, WhiteKeyCount - 1);
        int index = 0;
        for (int note = VirtualKeyboardViewModel.LowestNote; note <= VirtualKeyboardViewModel.HighestNote; note++)
        {
            if (IsBlack(note))
            {
                continue;
            }

            if (index == whiteIndex)
            {
                return (note, y / height);
            }

            index++;
        }

        return null;
    }

    private void Subscribe(VirtualKeyboardViewModel? keyboard)
    {
        if (_subscribed is not null)
        {
            _subscribed.NotesChanged -= OnNotesChanged;
        }

        _subscribed = keyboard;
        if (keyboard is not null)
        {
            keyboard.NotesChanged += OnNotesChanged;
        }
    }

    private void OnNotesChanged(object? sender, EventArgs e) => InvalidateVisual();
}
