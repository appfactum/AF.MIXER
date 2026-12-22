using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Lautstärke-Fader eines Kanalzugs (Design „Atelier“): eingelassene Mulde (Schatten oben, dunkle Kante ringsum) mit Skala beidseits des Schlitzes, Zahlen links
/// daneben, die 0-dB-Marke kräftig mit zwei Kerben in der Akzentfarbe, und eine Kappe mit Griffrillen, Schatten und
/// Mittellinie in der Spurfarbe. Unterhalb der Kappe leuchtet der Schlitz in der Spurfarbe.
/// Der Wert ist in Dezibel; die Stelle der Kappe folgt <see cref="FaderLaw"/> (um 0 dB gespreizt).
/// Bedienung: Kappe ziehen (Umschalt = fein), Klick in die Bahn = ein großer Schritt, Doppelklick = Ausgangswert,
/// Pfeiltasten, Bild auf/ab, Pos1/Ende.
/// </summary>
public sealed class ChannelFader : RangeBase
{
    /// <summary>Spurfarbe: Mittellinie der Kappe und der Schlitz unter ihr.</summary>
    public static readonly DependencyProperty TrackBrushProperty = RegisterBrush(nameof(TrackBrush), Brushes.Orange);

    /// <summary>Kleine Bauform für die Detailansicht (schmaler, weniger Zahlen).</summary>
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(ChannelFader), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Wert nach einem Doppelklick.</summary>
    public static readonly DependencyProperty DefaultValueProperty = DependencyProperty.Register(
        nameof(DefaultValue), typeof(double), typeof(ChannelFader), new PropertyMetadata(0.0));

    /// <summary>
    /// Pegel in dB, den ein LFO gerade spielt (NaN: keiner). Der Fader zeigt ihn als Marke am Schlitz mit einer feinen
    /// Spur zur Kappe; die Kappe selbst bleibt auf dem eingestellten Wert.
    /// </summary>
    public static readonly DependencyProperty LiveValueProperty = DependencyProperty.Register(
        nameof(LiveValue), typeof(double), typeof(ChannelFader), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der LFO-Marke.</summary>
    public static readonly DependencyProperty LiveBrushProperty = RegisterBrush(nameof(LiveBrush), Brushes.MediumPurple);

    /// <summary>Pegel in dB, den ein LFO gerade spielt (NaN: keiner).</summary>
    public double LiveValue
    {
        get => (double)GetValue(LiveValueProperty);
        set => SetValue(LiveValueProperty, value);
    }

    /// <summary>Farbe der LFO-Marke.</summary>
    public Brush LiveBrush
    {
        get => (Brush)GetValue(LiveBrushProperty);
        set => SetValue(LiveBrushProperty, value);
    }

    /// <summary>Fläche der Mulde.</summary>
    public static readonly DependencyProperty WellBrushProperty = RegisterBrush(nameof(WellBrush), Brushes.Black);

    /// <summary>Dunkle Kante der Mulde.</summary>
    public static readonly DependencyProperty WellEdgeBrushProperty = RegisterBrush(nameof(WellEdgeBrush), Brushes.Black);

    /// <summary>Schlitz.</summary>
    public static readonly DependencyProperty SlotBrushProperty = RegisterBrush(nameof(SlotBrush), Brushes.Black);

    /// <summary>Lange Skalenstriche.</summary>
    public static readonly DependencyProperty TickBrushProperty = RegisterBrush(nameof(TickBrush), Brushes.Gray);

    /// <summary>Kurze Skalenstriche.</summary>
    public static readonly DependencyProperty MinorTickBrushProperty = RegisterBrush(nameof(MinorTickBrush), Brushes.DimGray);

    /// <summary>0-dB-Marke und ihre Zahl.</summary>
    public static readonly DependencyProperty UnityBrushProperty = RegisterBrush(nameof(UnityBrush), Brushes.White);

    /// <summary>Kerben der 0-dB-Marke und Rahmen der angefassten Kappe.</summary>
    public static readonly DependencyProperty AccentBrushProperty = RegisterBrush(nameof(AccentBrush), Brushes.Orange);

    /// <summary>Fläche der Kappe (Verlauf).</summary>
    public static readonly DependencyProperty CapBrushProperty = RegisterBrush(nameof(CapBrush), Brushes.LightGray);

    /// <summary>Kante der Kappe.</summary>
    public static readonly DependencyProperty CapEdgeBrushProperty = RegisterBrush(nameof(CapEdgeBrush), Brushes.Black);

    /// <summary>Lichtkante oben auf der Kappe und helle Seite der Griffrillen.</summary>
    public static readonly DependencyProperty CapHighlightBrushProperty = RegisterBrush(nameof(CapHighlightBrush), Brushes.White);

    /// <summary>Dunkle Seite der Griffrillen.</summary>
    public static readonly DependencyProperty GrooveBrushProperty = RegisterBrush(nameof(GrooveBrush), Brushes.Black);

    /// <summary>Schatten unter der Kappe.</summary>
    public static readonly DependencyProperty ShadowBrushProperty = RegisterBrush(nameof(ShadowBrush), Brushes.Black);

    /// <summary>Heller Gegenschatten der Kappe (nur im Stil „Neumorphism“ sichtbar).</summary>
    public static readonly DependencyProperty LightShadowBrushProperty = DependencyProperty.Register(
        nameof(LightShadowBrush), typeof(Brush), typeof(ChannelFader), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zeichnet den Fader im Stil „Neumorphism“: weiche Kappe mit Griffmulde statt Rillen. Alle Maße bleiben.</summary>
    public static readonly DependencyProperty IsNeumorphicProperty = DependencyProperty.Register(
        nameof(IsNeumorphic), typeof(bool), typeof(ChannelFader), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Step = 0.1;
    private bool _isDragging;
    private double _dragPosition;
    private double _lastPointerY;
    private Popup? _bubble;
    private TextBlock? _bubbleText;

    static ChannelFader()
    {
        MinimumProperty.OverrideMetadata(typeof(ChannelFader), new FrameworkPropertyMetadata(FaderLaw.MinimumDecibels));
        MaximumProperty.OverrideMetadata(typeof(ChannelFader), new FrameworkPropertyMetadata(FaderLaw.MaximumDecibels));
        SmallChangeProperty.OverrideMetadata(typeof(ChannelFader), new FrameworkPropertyMetadata(0.5));
        LargeChangeProperty.OverrideMetadata(typeof(ChannelFader), new FrameworkPropertyMetadata(3.0));
        FocusableProperty.OverrideMetadata(typeof(ChannelFader), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Spurfarbe.</summary>
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    /// <summary>Kleine Bauform.</summary>
    public bool IsCompact { get => (bool)GetValue(IsCompactProperty); set => SetValue(IsCompactProperty, value); }

    /// <summary>Wert nach einem Doppelklick.</summary>
    public double DefaultValue { get => (double)GetValue(DefaultValueProperty); set => SetValue(DefaultValueProperty, value); }

    /// <summary>Fläche der Mulde.</summary>
    public Brush WellBrush { get => (Brush)GetValue(WellBrushProperty); set => SetValue(WellBrushProperty, value); }

    /// <summary>Dunkle Kante der Mulde.</summary>
    public Brush WellEdgeBrush { get => (Brush)GetValue(WellEdgeBrushProperty); set => SetValue(WellEdgeBrushProperty, value); }

    /// <summary>Schlitz.</summary>
    public Brush SlotBrush { get => (Brush)GetValue(SlotBrushProperty); set => SetValue(SlotBrushProperty, value); }

    /// <summary>Lange Skalenstriche.</summary>
    public Brush TickBrush { get => (Brush)GetValue(TickBrushProperty); set => SetValue(TickBrushProperty, value); }

    /// <summary>Kurze Skalenstriche.</summary>
    public Brush MinorTickBrush { get => (Brush)GetValue(MinorTickBrushProperty); set => SetValue(MinorTickBrushProperty, value); }

    /// <summary>0-dB-Marke.</summary>
    public Brush UnityBrush { get => (Brush)GetValue(UnityBrushProperty); set => SetValue(UnityBrushProperty, value); }

    /// <summary>Akzentfarbe.</summary>
    public Brush AccentBrush { get => (Brush)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }

    /// <summary>Fläche der Kappe.</summary>
    public Brush CapBrush { get => (Brush)GetValue(CapBrushProperty); set => SetValue(CapBrushProperty, value); }

    /// <summary>Kante der Kappe.</summary>
    public Brush CapEdgeBrush { get => (Brush)GetValue(CapEdgeBrushProperty); set => SetValue(CapEdgeBrushProperty, value); }

    /// <summary>Lichtkante der Kappe.</summary>
    public Brush CapHighlightBrush { get => (Brush)GetValue(CapHighlightBrushProperty); set => SetValue(CapHighlightBrushProperty, value); }

    /// <summary>Dunkle Seite der Griffrillen.</summary>
    public Brush GrooveBrush { get => (Brush)GetValue(GrooveBrushProperty); set => SetValue(GrooveBrushProperty, value); }

    /// <summary>Schatten unter der Kappe.</summary>
    public Brush ShadowBrush { get => (Brush)GetValue(ShadowBrushProperty); set => SetValue(ShadowBrushProperty, value); }

    /// <summary>Heller Gegenschatten der Kappe.</summary>
    public Brush? LightShadowBrush { get => (Brush?)GetValue(LightShadowBrushProperty); set => SetValue(LightShadowBrushProperty, value); }

    /// <summary>Darstellung im Stil „Neumorphism“.</summary>
    public bool IsNeumorphic { get => (bool)GetValue(IsNeumorphicProperty); set => SetValue(IsNeumorphicProperty, value); }

    private double LabelWidth => IsCompact ? 15.0 : 21.0;

    private double WellWidth => IsCompact ? 24.0 : 34.0;

    private double CapHeight => IsCompact ? 28.0 : 46.0;

    private double WellLeft => LabelWidth + 2.0;

    private double Travel => Math.Max(1.0, ActualHeight - CapHeight);

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new FaderAutomationPeer(this);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        double height = double.IsInfinity(constraint.Height) ? 220.0 : constraint.Height;
        return new Size(WellLeft + WellWidth, height);
    }

    /// <inheritdoc />
    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        InvalidateVisual();
        UpdateBubble();
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double height = ActualHeight;
        if (height < CapHeight + 8.0)
        {
            return;
        }

        bool compact = IsCompact;
        double wellLeft = WellLeft;
        double wellWidth = WellWidth;
        double capWidth = wellWidth - 4.0;
        double capHeight = CapHeight;
        double centerX = Math.Round(wellLeft + (wellWidth / 2.0));
        double top = capHeight / 2.0;
        double travel = Travel;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Ganze Fläche nimmt die Maus an (auch zwischen den Zahlen).
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, height));

        // Mulde, eingelassen: Fläche, darin oben ein Schatten (Licht von oben), ringsum eine dunkle Kante – oben kräftig,
        // nach unten schwächer, aber nirgends hell.
        Rect well = new(wellLeft, 0, wellWidth, height);
        bool isNeumorphic = IsNeumorphic;
        double wellRadius = isNeumorphic ? 8.0 : 4.0;
        drawingContext.DrawRoundedRectangle(WellBrush, null, well, wellRadius, wellRadius);
        if (isNeumorphic)
        {
            Plate.DrawInsetShadows(drawingContext, well, wellRadius, ShadowBrush, LightShadowBrush, 2.0);
        }
        else if (WellEdgeBrush is SolidColorBrush edgeBrush)
        {
            Color rim = edgeBrush.Color;
            Color faint = Color.FromArgb((byte)(rim.A * 0.45), rim.R, rim.G, rim.B);
            Color none = Color.FromArgb(0, rim.R, rim.G, rim.B);
            LinearGradientBrush innerShadow = new(Color.FromArgb((byte)(rim.A * 0.6), rim.R, rim.G, rim.B), none, new Point(0, 0), new Point(0, 6)) { MappingMode = BrushMappingMode.Absolute };
            drawingContext.DrawRoundedRectangle(innerShadow, null, new Rect(well.X, 0, well.Width, Math.Min(10.0, height)), 4, 4);
            LinearGradientBrush frame = new(rim, faint, new Point(0.5, 0), new Point(0.5, 1));
            drawingContext.DrawRoundedRectangle(null, new Pen(frame, 1.0), new Rect(well.X + 0.5, 0.5, well.Width - 1.0, height - 1.0), 4, 4);
        }

        // Skala: kurze Striche dicht am Schlitz, lange über die halbe Mulde, Zahlen links.
        double inner = compact ? 3.5 : 5.0;
        double minorLength = compact ? 3.0 : 5.0;
        Pen minorPen = new(MinorTickBrush, 1.0);
        foreach (double mark in compact ? CompactMinorMarks : MinorMarks)
        {
            double y = Math.Round(top + ((1.0 - FaderLaw.PositionOf(mark)) * travel)) + 0.5;
            drawingContext.DrawLine(minorPen, new Point(centerX - inner - minorLength, y), new Point(centerX - inner, y));
            drawingContext.DrawLine(minorPen, new Point(centerX + inner, y), new Point(centerX + inner + minorLength, y));
        }

        Typeface typeface = new(FontFamily, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
        Typeface unityTypeface = new(FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        double fontSize = compact ? 8.5 : 9.5;
        double edge = compact ? 2.5 : 3.5;
        Pen tickPen = new(TickBrush, 1.0);
        Pen unityPen = new(UnityBrush, 1.6);
        double lastLabelY = double.NegativeInfinity;
        foreach (double mark in compact ? CompactMajorMarks : MajorMarks)
        {
            bool isUnity = mark == 0.0;
            double y = Math.Round(top + ((1.0 - FaderLaw.PositionOf(mark)) * travel)) + 0.5;
            Pen pen = isUnity ? unityPen : tickPen;
            drawingContext.DrawLine(pen, new Point(well.X + edge, y), new Point(centerX - inner, y));
            drawingContext.DrawLine(pen, new Point(centerX + inner, y), new Point(well.Right - edge, y));
            if (isUnity)
            {
                double notch = compact ? 3.0 : 4.0;
                drawingContext.DrawGeometry(AccentBrush, null, Triangle(new Point(well.X, y - notch), new Point(well.X + notch, y), new Point(well.X, y + notch)));
                drawingContext.DrawGeometry(AccentBrush, null, Triangle(new Point(well.Right, y - notch), new Point(well.Right - notch, y), new Point(well.Right, y + notch)));
            }

            // Kurzer Fader: Zahlen nie übereinander, die 0 hat Vorrang vor ihren Nachbarn.
            if (!isUnity && (y - lastLabelY < fontSize + 1.0 || Math.Abs(y - (top + ((1.0 - FaderLaw.PositionOf(0.0)) * travel))) < fontSize + 1.0))
            {
                continue;
            }

            string label = mark > 0 ? "+" + mark.ToString("0", CultureInfo.InvariantCulture) : mark <= FaderLaw.MinimumDecibels ? "∞" : Math.Abs(mark).ToString("0", CultureInfo.InvariantCulture);
            FormattedText text = new(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, isUnity ? unityTypeface : typeface, fontSize, isUnity ? UnityBrush : Foreground, pixelsPerDip);
            drawingContext.DrawText(text, new Point(LabelWidth - 1.0 - text.Width, y - (text.Height / 2.0)));
            lastLabelY = y;
        }

        // Schlitz; unterhalb der Kappe in der Spurfarbe.
        double capCenterY = Math.Round(top + ((1.0 - FaderLaw.PositionOf(Value)) * travel));
        double slotWidth = compact ? 3.0 : 4.0;
        drawingContext.DrawRoundedRectangle(SlotBrush, null, new Rect(centerX - (slotWidth / 2.0), top - 5.0, slotWidth, travel + 10.0), slotWidth / 2.0, slotWidth / 2.0);
        double litWidth = slotWidth - 1.6;
        double litHeight = top + travel + 4.0 - capCenterY;
        if (litHeight > 0.5)
        {
            drawingContext.DrawRoundedRectangle(TrackBrush, null, new Rect(centerX - (litWidth / 2.0), capCenterY, litWidth, litHeight), litWidth / 2.0, litWidth / 2.0);
        }

        // LFO auf der Lautstärke: feine Spur vom eingestellten Wert zum gerade klingenden Pegel (unter der Kappe).
        double liveValue = LiveValue;
        double liveY = double.NaN;
        if (double.IsFinite(liveValue))
        {
            liveY = Math.Round(top + ((1.0 - FaderLaw.PositionOf(Math.Clamp(liveValue, Minimum, Maximum))) * travel));
            if (Math.Abs(liveY - capCenterY) >= 1.0)
            {
                drawingContext.PushOpacity(0.6);
                drawingContext.DrawRectangle(LiveBrush, null, new Rect(centerX - 1.0, Math.Min(liveY, capCenterY), 2.0, Math.Abs(liveY - capCenterY)));
                drawingContext.Pop();
            }
        }

        // Kappe
        Rect cap = new(centerX - (capWidth / 2.0), capCenterY - (capHeight / 2.0), capWidth, capHeight);
        bool isGrabbed = _isDragging || IsKeyboardFocused;
        if (isNeumorphic)
        {
            drawNeumorphicCap(drawingContext, cap, capCenterY, compact, isGrabbed);
        }
        else
        {
            drawAtelierCap(drawingContext, cap, capCenterY, compact, isGrabbed);
        }

        // Der gerade klingende Pegel als Marke über allem: ein Punkt in der Modulationsfarbe mit hellem Rand.
        if (double.IsFinite(liveY))
        {
            Pen liveOutline = new(WellBrush, 1.5);
            liveOutline.Freeze();
            drawingContext.DrawEllipse(LiveBrush, liveOutline, new Point(centerX, liveY), compact ? 3.5 : 4.5, compact ? 3.5 : 4.5);
        }
    }

    // Kappe im Atelier: Schatten, Fläche mit Verlauf, Lichtkante, Griffrillen, Mittellinie in der Spurfarbe.
    private void drawAtelierCap(DrawingContext drawingContext, Rect cap, double capCenterY, bool compact, bool isGrabbed)
    {
        Plate.DrawShadow(drawingContext, new Rect(cap.X + 1.0, cap.Y + 2.0, cap.Width - 2.0, cap.Height), 3.0, ShadowBrush, compact ? 3.0 : 4.0);
        drawingContext.DrawRoundedRectangle(CapBrush, new Pen(isGrabbed ? AccentBrush : CapEdgeBrush, isGrabbed ? 1.4 : 1.0), new Rect(cap.X + 0.5, cap.Y + 0.5, cap.Width - 1.0, cap.Height - 1.0), 3, 3);
        Pen highlightPen = new(CapHighlightBrush, 1.0);
        drawingContext.DrawLine(highlightPen, new Point(cap.X + 3.0, cap.Y + 1.5), new Point(cap.Right - 3.0, cap.Y + 1.5));
        Pen groovePen = new(GrooveBrush, 1.0);
        int grooves = compact ? 2 : 4;
        double grooveStep = compact ? 3.5 : 4.0;
        for (int groove = 1; groove <= grooves; groove++)
        {
            foreach (int sign in Signs)
            {
                double y = Math.Round(capCenterY + (sign * (2.5 + (groove * grooveStep)))) + 0.5;
                drawingContext.DrawLine(groovePen, new Point(cap.X + 3.5, y), new Point(cap.Right - 3.5, y));
                drawingContext.DrawLine(highlightPen, new Point(cap.X + 3.5, y + 1.0), new Point(cap.Right - 3.5, y + 1.0));
            }
        }

        drawingContext.PushOpacity(0.35);
        drawingContext.DrawRoundedRectangle(TrackBrush, null, new Rect(cap.X + 1.0, capCenterY - 2.5, cap.Width - 2.0, 5.0), 2, 2);
        drawingContext.Pop();
        drawingContext.DrawRoundedRectangle(TrackBrush, null, new Rect(cap.X + 2.0, capCenterY - 1.0, cap.Width - 4.0, 2.0), 1, 1);
    }

    // Kappe im Neumorphism: weiche Fläche aus Licht und Schatten, in der Mitte eine Griffmulde mit der Spurfarbe.
    private void drawNeumorphicCap(DrawingContext drawingContext, Rect cap, double capCenterY, bool compact, bool isGrabbed)
    {
        double capRadius = compact ? 6.0 : 8.0;
        Plate.DrawRaisedShadows(drawingContext, cap, capRadius, ShadowBrush, LightShadowBrush, compact ? 2.0 : 3.0);
        Rect body = isGrabbed ? new Rect(cap.X + 0.7, cap.Y + 0.7, cap.Width - 1.4, cap.Height - 1.4) : cap;
        drawingContext.DrawRoundedRectangle(CapBrush, isGrabbed ? new Pen(AccentBrush, 1.4) : null, body, capRadius, capRadius);
        double dishHalfHeight = compact ? 6.0 : 9.0;
        Rect dish = new(cap.X + 3.5, capCenterY - dishHalfHeight, cap.Width - 7.0, dishHalfHeight * 2.0);
        drawingContext.DrawRoundedRectangle(WellBrush, null, dish, 5.0, 5.0);
        Plate.DrawInsetShadows(drawingContext, dish, 5.0, ShadowBrush, LightShadowBrush, 1.5);
        drawingContext.DrawRoundedRectangle(TrackBrush, null, new Rect(cap.X + 5.0, capCenterY - 1.5, cap.Width - 10.0, 3.0), 1.5, 1.5);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (e.ClickCount == 2)
        {
            EndDrag();
            SetCurrentValue(ValueProperty, DefaultValue);
            e.Handled = true;
            return;
        }

        double pointerY = e.GetPosition(this).Y;
        double capCenterY = (CapHeight / 2.0) + ((1.0 - FaderLaw.PositionOf(Value)) * Travel);
        if (Math.Abs(pointerY - capCenterY) <= (CapHeight / 2.0) + 2.0)
        {
            _isDragging = true;
            _dragPosition = FaderLaw.PositionOf(Value);
            _lastPointerY = pointerY;
            CaptureMouse();
            InvalidateVisual();
            UpdateBubble();
        }
        else
        {
            // Klick in die Bahn: ein großer Schritt in Richtung des Zeigers (kein Sprung – das wäre im Mix riskant).
            SetCurrentValue(ValueProperty, Snap(Value + (pointerY < capCenterY ? LargeChange : -LargeChange)));
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (!_isDragging)
        {
            return;
        }

        double pointerY = e.GetPosition(this).Y;
        double factor = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.2 : 1.0;
        _dragPosition = Math.Clamp(_dragPosition - ((pointerY - _lastPointerY) / Travel * factor), 0.0, 1.0);
        _lastPointerY = pointerY;
        SetCurrentValue(ValueProperty, Snap(FaderLaw.DecibelsAt(_dragPosition)));
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        EndDrag();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        double? target = e.Key switch
        {
            Key.Up or Key.Right => Value + SmallChange,
            Key.Down or Key.Left => Value - SmallChange,
            Key.PageUp => Value + LargeChange,
            Key.PageDown => Value - LargeChange,
            Key.Home => Maximum,
            Key.End => Minimum,
            _ => null,
        };
        if (target is double value)
        {
            SetCurrentValue(ValueProperty, Snap(value));
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsKeyboardFocusedChanged(e);
        InvalidateVisual();
    }

    private static readonly double[] MajorMarks = [6, 0, -6, -12, -18, -24, -36, -48, -60];
    private static readonly double[] MinorMarks = [3, -3, -9, -15, -21, -30, -42, -54];
    private static readonly double[] CompactMajorMarks = [6, 0, -6, -12, -24, -60];
    private static readonly double[] CompactMinorMarks = [3, -3, -9, -18, -36, -48];
    private static readonly int[] Signs = [-1, 1];

    private static DependencyProperty RegisterBrush(string name, Brush fallback) => DependencyProperty.Register(
        name, typeof(Brush), typeof(ChannelFader), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    private static StreamGeometry Triangle(Point first, Point second, Point third)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(first, isFilled: true, isClosed: true);
            context.LineTo(second, isStroked: false, isSmoothJoin: false);
            context.LineTo(third, isStroked: false, isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    private double Snap(double decibels) => Math.Clamp(Math.Round(decibels / Step) * Step, Minimum, Maximum);

    private void EndDrag()
    {
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        InvalidateVisual();
        UpdateBubble();
    }

    // Wert-Blase rechts neben der Kappe, solange sie gezogen wird (dunkles Display, Rahmen in der Akzentfarbe).
    private void UpdateBubble()
    {
        if (!_isDragging)
        {
            if (_bubble is not null)
            {
                _bubble.IsOpen = false;
            }

            return;
        }

        if (_bubble is null)
        {
            _bubbleText = new TextBlock { FontSize = 11.0, FontWeight = FontWeights.SemiBold, FontFamily = FontFamily, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Border frame = new() { MinWidth = 46.0, Height = 20.0, Padding = new Thickness(6, 0, 6, 0), CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Child = _bubbleText, SnapsToDevicePixels = true };
            DisplayScope.Apply(frame);
            frame.SetResourceReference(Border.BackgroundProperty, "Brush.Display.Deep");
            frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Accent");
            _bubbleText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent.Text");
            _bubble = new Popup { PlacementTarget = this, Placement = PlacementMode.Relative, AllowsTransparency = true, IsHitTestVisible = false, Child = frame };
        }

        _bubbleText!.Text = DisplayFormat.Decibels(Value, CultureInfo.CurrentCulture);
        double capCenterY = (CapHeight / 2.0) + ((1.0 - FaderLaw.PositionOf(Value)) * Travel);
        _bubble.HorizontalOffset = WellLeft + WellWidth + 4.0;
        _bubble.VerticalOffset = capCenterY - 10.0;
        _bubble.IsOpen = true;
    }

    private sealed class FaderAutomationPeer(ChannelFader owner) : RangeBaseAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(ChannelFader);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
    }
}
