using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne des Spielplatzes: jeder Klangkörper ist ein leuchtender Kreis. Links/rechts = Stereo, oben = hinten (leiser,
/// mehr Hall), unten = vorne (präsent); die Größe folgt Tiefe und Lautstärke. Um den Kreis liegen die 8 Plätze als Perlen
/// (voll = belegt, hell = läuft, Ring = wartet auf den Takt), ein Punkt läuft im Takt der Schleife herum.
/// Maus: Klick wählt, Ziehen stellt auf, Mausrad = Lautstärke, Klick auf eine Perle schaltet den Platz (Umschalt: nur
/// dieser), Doppelklick öffnet die Schleifen, Rechtsklick entfernt.
/// </summary>
public sealed class PlaygroundStage : FrameworkElement
{
    /// <summary>Der Spielplatz.</summary>
    public static readonly DependencyProperty PlaygroundProperty = DependencyProperty.Register(
        nameof(Playground), typeof(PlaygroundViewModel), typeof(PlaygroundStage),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Boden der Bühne.</summary>
    public static readonly DependencyProperty BackgroundProperty = register(nameof(Background), Brushes.Black);

    /// <summary>Füllung der Körper.</summary>
    public static readonly DependencyProperty BodyFillProperty = register(nameof(BodyFill), Brushes.DimGray);

    /// <summary>Hilfslinien.</summary>
    public static readonly DependencyProperty LineBrushProperty = register(nameof(LineBrush), Brushes.Gray);

    /// <summary>Haupttext.</summary>
    public static readonly DependencyProperty TextBrushProperty = register(nameof(TextBrush), Brushes.White);

    /// <summary>Zweittext.</summary>
    public static readonly DependencyProperty SecondaryTextBrushProperty = register(nameof(SecondaryTextBrush), Brushes.Gray);

    /// <summary>Akzent (Auswahl, wartende Plätze).</summary>
    public static readonly DependencyProperty AccentBrushProperty = register(nameof(AccentBrush), Brushes.DodgerBlue);

    /// <summary>Beschriftung oben („hinten · leiser, mehr Hall“).</summary>
    public static readonly DependencyProperty BackLabelProperty = registerText(nameof(BackLabel));

    /// <summary>Beschriftung unten („vorne · präsent“).</summary>
    public static readonly DependencyProperty FrontLabelProperty = registerText(nameof(FrontLabel));

    /// <summary>Beschriftung der Breite („links ← Stereo → rechts“).</summary>
    public static readonly DependencyProperty StereoLabelProperty = registerText(nameof(StereoLabel));

    /// <summary>Hinweis auf leerer Bühne.</summary>
    public static readonly DependencyProperty EmptyLabelProperty = registerText(nameof(EmptyLabel));

    /// <summary>Menüeintrag „Entfernen“.</summary>
    public static readonly DependencyProperty RemoveLabelProperty = registerText(nameof(RemoveLabel));

    private const double StagePadding = 56.0;
    private const double PearlRadius = 4.5;
    private const double PearlHitRadius = 9.0;
    private const double VolumeStep = 0.05;

    private PlaygroundBodyViewModel? _draggedBody;
    private Vector _dragOffset;
    private bool _isRenderingHooked;

    /// <summary>Erzeugt die Bühne.</summary>
    public PlaygroundStage()
    {
        Focusable = false;
        ClipToBounds = true;
        Loaded += (_, _) => updateRenderingHook();
        Unloaded += (_, _) => unhookRendering();
        IsVisibleChanged += (_, _) => updateRenderingHook();
    }

    /// <summary>Der Spielplatz.</summary>
    public PlaygroundViewModel? Playground
    {
        get => (PlaygroundViewModel?)GetValue(PlaygroundProperty);
        set => SetValue(PlaygroundProperty, value);
    }

    /// <summary>Boden der Bühne.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Füllung der Körper.</summary>
    public Brush BodyFill
    {
        get => (Brush)GetValue(BodyFillProperty);
        set => SetValue(BodyFillProperty, value);
    }

    /// <summary>Hilfslinien.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>Haupttext.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Zweittext.</summary>
    public Brush SecondaryTextBrush
    {
        get => (Brush)GetValue(SecondaryTextBrushProperty);
        set => SetValue(SecondaryTextBrushProperty, value);
    }

    /// <summary>Akzent.</summary>
    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>Beschriftung oben.</summary>
    public string BackLabel
    {
        get => (string)GetValue(BackLabelProperty);
        set => SetValue(BackLabelProperty, value);
    }

    /// <summary>Beschriftung unten.</summary>
    public string FrontLabel
    {
        get => (string)GetValue(FrontLabelProperty);
        set => SetValue(FrontLabelProperty, value);
    }

    /// <summary>Beschriftung der Breite.</summary>
    public string StereoLabel
    {
        get => (string)GetValue(StereoLabelProperty);
        set => SetValue(StereoLabelProperty, value);
    }

    /// <summary>Hinweis auf leerer Bühne.</summary>
    public string EmptyLabel
    {
        get => (string)GetValue(EmptyLabelProperty);
        set => SetValue(EmptyLabelProperty, value);
    }

    /// <summary>Menüeintrag „Entfernen“.</summary>
    public string RemoveLabel
    {
        get => (string)GetValue(RemoveLabelProperty);
        set => SetValue(RemoveLabelProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRoundedRectangle(Background, null, new Rect(0, 0, width, height), 8, 8);
        Rect stage = stageRect();
        if (stage.Width <= 0 || stage.Height <= 0)
        {
            return;
        }

        drawGuides(drawingContext, stage);
        if (Playground is not { } playground)
        {
            return;
        }

        if (playground.Bodies.Count == 0)
        {
            FormattedText empty = createText(EmptyLabel, SecondaryTextBrush, 14, FontWeights.Normal);
            drawingContext.DrawText(empty, new Point((width - empty.Width) / 2, (height - empty.Height) / 2));
            return;
        }

        double time = Environment.TickCount64 / 1000.0;
        // Hintere Körper zuerst, damit vordere darüber liegen.
        foreach (PlaygroundBodyViewModel body in playground.Bodies.OrderByDescending(candidate => candidate.Depth))
        {
            drawBody(drawingContext, body, stage, time);
        }
    }

    // Raster: Tiefenlinien, Mittellinie und Beschriftungen.
    private void drawGuides(DrawingContext drawingContext, Rect stage)
    {
        Pen guide = new(LineBrush, 1) { DashStyle = DashStyles.Dot };
        guide.Freeze();
        for (int line = 1; line < 4; line++)
        {
            double y = stage.Top + (stage.Height * line / 4.0);
            drawingContext.DrawLine(guide, new Point(stage.Left, y), new Point(stage.Right, y));
        }

        double centerX = stage.Left + (stage.Width / 2);
        drawingContext.DrawLine(guide, new Point(centerX, stage.Top), new Point(centerX, stage.Bottom));
        FormattedText back = createText(BackLabel, SecondaryTextBrush, 11, FontWeights.Normal);
        drawingContext.DrawText(back, new Point(centerX - (back.Width / 2), 8));
        FormattedText front = createText(FrontLabel, SecondaryTextBrush, 11, FontWeights.Normal);
        drawingContext.DrawText(front, new Point(centerX - (front.Width / 2), ActualHeight - front.Height - 8));
        FormattedText stereo = createText(StereoLabel, SecondaryTextBrush, 11, FontWeights.Normal);
        drawingContext.DrawText(stereo, new Point(12, ActualHeight - stereo.Height - 8));
    }

    private void drawBody(DrawingContext drawingContext, PlaygroundBodyViewModel body, Rect stage, double time)
    {
        Brush colorBrush = TryFindResource(body.ColorResourceKey) as Brush ?? AccentBrush;
        Color color = colorBrush is SolidColorBrush solid ? solid.Color : Colors.DodgerBlue;
        Point center = centerOf(body, stage);
        double radius = radiusOf(body, stage);

        // Leuchten nach Pegel.
        double level = Math.Clamp(body.Level, 0.0, 1.0);
        if (level > 0.01)
        {
            RadialGradientBrush glow = new(Color.FromArgb((byte)(40 + (level * 140)), color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B));
            glow.Freeze();
            double glowRadius = radius * (1.5 + (level * 0.8));
            drawingContext.DrawEllipse(glow, null, center, glowRadius, glowRadius);
        }

        if (body.IsSelected)
        {
            Pen selection = new(AccentBrush, 2) { DashStyle = DashStyles.Dash };
            drawingContext.DrawEllipse(null, selection, center, radius + 22, radius + 22);
        }

        Pen outline = new(colorBrush, body.IsSelected ? 3.5 : 2.0);
        drawingContext.DrawEllipse(BodyFill, outline, center, radius, radius);

        // Erster Buchstabe groß in der Farbe des Körpers.
        string initial = body.Name.Length > 0 ? body.Name[..1].ToUpper(CultureInfo.CurrentCulture) : "?";
        FormattedText initialText = createText(initial, colorBrush, Math.Max(12, radius * 0.8), FontWeights.SemiBold);
        drawingContext.DrawText(initialText, new Point(center.X - (initialText.Width / 2), center.Y - (initialText.Height / 2)));

        // Perlen: die 8 Plätze im Kreis, oben beginnend.
        double ringRadius = radius + 12;
        Brush dimBrush = new SolidColorBrush(Color.FromArgb(90, color.R, color.G, color.B));
        dimBrush.Freeze();
        Pen emptyPen = new(SecondaryTextBrush, 1);
        Pen queuedPen = new(AccentBrush, 2);
        bool isBlinkOn = (time % 0.5) < 0.25;
        PlaygroundSlotViewModel? leadSlot = null;
        foreach (PlaygroundSlotViewModel slot in body.Slots)
        {
            Point pearl = pearlCenter(center, ringRadius, slot.Index);
            if (!slot.HasLoop)
            {
                drawingContext.DrawEllipse(null, emptyPen, pearl, PearlRadius - 1.5, PearlRadius - 1.5);
                continue;
            }

            Brush fill = slot.IsPlaying ? (slot.IsMuted ? SecondaryTextBrush : colorBrush) : dimBrush;
            drawingContext.DrawEllipse(fill, null, pearl, PearlRadius, PearlRadius);
            if (slot.IsQueued && isBlinkOn)
            {
                drawingContext.DrawEllipse(null, queuedPen, pearl, PearlRadius + 3, PearlRadius + 3);
            }

            if (slot.IsPlaying && leadSlot is null)
            {
                leadSlot = slot;
            }
        }

        // Laufender Punkt: Stelle in der ersten laufenden Schleife.
        if (leadSlot is not null)
        {
            double angle = (leadSlot.Phase * 2 * Math.PI) - (Math.PI / 2);
            Point playhead = new(center.X + (Math.Cos(angle) * (radius - 6)), center.Y + (Math.Sin(angle) * (radius - 6)));
            drawingContext.DrawEllipse(TextBrush, null, playhead, 3, 3);
        }

        // Name und Zustand darunter.
        FormattedText name = createText(body.Name, TextBrush, 12.5, FontWeights.SemiBold);
        double textTop = center.Y + ringRadius + 8;
        drawingContext.DrawText(name, new Point(center.X - (name.Width / 2), textTop));
        if (body.StatusText.Length > 0)
        {
            FormattedText status = createText(body.StatusText, body.IsWaiting ? AccentBrush : SecondaryTextBrush, 11, FontWeights.Normal);
            drawingContext.DrawText(status, new Point(center.X - (status.Width / 2), textTop + name.Height));
        }
    }

    private Rect stageRect()
        => new(StagePadding, StagePadding * 0.7, Math.Max(0, ActualWidth - (2 * StagePadding)), Math.Max(0, ActualHeight - (StagePadding * 1.9)));

    private static Point centerOf(PlaygroundBodyViewModel body, Rect stage)
        => new(stage.Left + ((body.Pan + 1.0) / 2.0 * stage.Width), stage.Top + ((1.0 - body.Depth) * stage.Height));

    private static double radiusOf(PlaygroundBodyViewModel body, Rect stage)
    {
        double baseRadius = Math.Clamp(Math.Min(stage.Width, stage.Height) / 7.0, 18.0, 46.0);
        return baseRadius * (1.0 - (0.35 * body.Depth)) * (0.75 + (0.5 * body.Volume));
    }

    private static Point pearlCenter(Point center, double ringRadius, int slotIndex)
    {
        double angle = (slotIndex * Math.PI / 4.0) - (Math.PI / 2);
        return new Point(center.X + (Math.Cos(angle) * ringRadius), center.Y + (Math.Sin(angle) * ringRadius));
    }

    // Treffer: zuerst die Perlen (oben liegende Körper zuerst), dann die Körper.
    private (PlaygroundBodyViewModel? Body, PlaygroundSlotViewModel? Slot) hitTest(Point point)
    {
        if (Playground is not { } playground)
        {
            return (null, null);
        }

        Rect stage = stageRect();
        foreach (PlaygroundBodyViewModel body in playground.Bodies.OrderBy(candidate => candidate.Depth))
        {
            Point center = centerOf(body, stage);
            double radius = radiusOf(body, stage);
            foreach (PlaygroundSlotViewModel slot in body.Slots)
            {
                if ((pearlCenter(center, radius + 12, slot.Index) - point).Length <= PearlHitRadius)
                {
                    return (body, slot);
                }
            }

            if ((center - point).Length <= radius)
            {
                return (body, null);
            }
        }

        return (null, null);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Playground is not { } playground)
        {
            return;
        }

        Point point = e.GetPosition(this);
        (PlaygroundBodyViewModel? body, PlaygroundSlotViewModel? slot) = hitTest(point);
        if (body is null)
        {
            return;
        }

        playground.SelectedBody = body;
        if (slot is not null)
        {
            playground.ToggleSlot(slot, exclusive: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
            return;
        }

        if (e.ClickCount == 2)
        {
            playground.SelectedTab = PlaygroundTab.Loops;
            e.Handled = true;
            return;
        }

        _draggedBody = body;
        _dragOffset = centerOf(body, stageRect()) - point;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (_draggedBody is { } body && IsMouseCaptured)
        {
            Rect stage = stageRect();
            Point target = point + _dragOffset;
            body.Pan = Math.Clamp(((target.X - stage.Left) / Math.Max(1, stage.Width) * 2.0) - 1.0, -1.0, 1.0);
            body.Depth = Math.Clamp(1.0 - ((target.Y - stage.Top) / Math.Max(1, stage.Height)), 0.0, 1.0);
            return;
        }

        (PlaygroundBodyViewModel? hovered, PlaygroundSlotViewModel? slot) = hitTest(point);
        Cursor = slot is not null ? Cursors.Hand : hovered is not null ? Cursors.SizeAll : null;
        ToolTip = slot is { HasLoop: true } ? slot.KeyText + " · " + slot.Name + " · " + slot.StateText : null;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_draggedBody is not null)
        {
            _draggedBody = null;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (hitTest(e.GetPosition(this)).Body is { } body)
        {
            body.Volume = Math.Clamp(body.Volume + (e.Delta > 0 ? VolumeStep : -VolumeStep), 0.0, 1.0);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (Playground is not { } playground || hitTest(e.GetPosition(this)).Body is not { } body)
        {
            return;
        }

        playground.SelectedBody = body;
        MenuItem remove = new() { Header = RemoveLabel };
        remove.Click += (_, _) => playground.RemoveBody(body);
        ContextMenu menu = new() { PlacementTarget = this, Items = { remove } };
        if (TryFindResource("ContextMenu.Static") is Style menuStyle)
        {
            menu.Style = menuStyle;
        }

        menu.IsOpen = true;
        e.Handled = true;
    }

    // Neuzeichnen je Bildschirmbild, nur solange sichtbar.
    private void updateRenderingHook()
    {
        if (IsVisible && IsLoaded)
        {
            if (!_isRenderingHooked)
            {
                CompositionTarget.Rendering += onRendering;
                _isRenderingHooked = true;
            }
        }
        else
        {
            unhookRendering();
        }
    }

    private void unhookRendering()
    {
        if (_isRenderingHooked)
        {
            CompositionTarget.Rendering -= onRendering;
            _isRenderingHooked = false;
        }
    }

    private void onRendering(object? sender, EventArgs e) => InvalidateVisual();

    private FormattedText createText(string text, Brush brush, double fontSize, FontWeight fontWeight)
        => new(text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, fontWeight, FontStretches.Normal),
            fontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static DependencyProperty register(string name, Brush defaultBrush) => DependencyProperty.Register(
        name, typeof(Brush), typeof(PlaygroundStage), new FrameworkPropertyMetadata(defaultBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty registerText(string name) => DependencyProperty.Register(
        name, typeof(string), typeof(PlaygroundStage), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));
}
