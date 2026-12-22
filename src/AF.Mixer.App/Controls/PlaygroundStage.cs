using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Services;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne des Spielplatzes (wie im Entwurf): ein Boden mit Lichtkegel und Tiefenlinien; jeder Klangkörper ist ein Kern mit
/// Lichthof. Um den Kern liegt für jeden laufenden Loop ein Ring mit 16 Perlen (hell = Note), der weiße Punkt läuft im Takt
/// auf dem äußeren Ring; ein wartender Loop zeigt den Countdown als Bogen. Gefüllter Kern = es klingt, weißer Rand =
/// gewählt. Links/rechts = Stereo, oben = hinten (leiser, mehr Hall), unten = vorne; die Größe folgt Tiefe und Lautstärke.
/// Maus: Klick wählt, Ziehen stellt auf, Mausrad = Lautstärke, Doppelklick öffnet die Loops, Rechtsklick das Menü.
/// Loops aus dem Browser lassen sich auf einen Körper ziehen (nächster freier Platz); Instrumente aus der Leiste auf die
/// Bühne.
/// </summary>
public sealed class PlaygroundStage : FrameworkElement
{
    /// <summary>Datenformat für ein Instrument aus der Leiste unter der Bühne.</summary>
    public const string DockItemFormat = "AF.Mixer.PlaygroundDockItem";

    /// <summary>Der Spielplatz.</summary>
    public static readonly DependencyProperty PlaygroundProperty = DependencyProperty.Register(
        nameof(Playground), typeof(PlaygroundViewModel), typeof(PlaygroundStage),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Boden der Bühne (außen).</summary>
    public static readonly DependencyProperty BackgroundProperty = register(nameof(Background), Brushes.Black);

    /// <summary>Lichtkegel in der Mitte des Bodens.</summary>
    public static readonly DependencyProperty FloorLightProperty = register(nameof(FloorLight), Brushes.DimGray);

    /// <summary>Leerer Kern (es klingt nichts).</summary>
    public static readonly DependencyProperty BodyFillProperty = register(nameof(BodyFill), Brushes.DimGray);

    /// <summary>Tiefenlinien.</summary>
    public static readonly DependencyProperty LineBrushProperty = register(nameof(LineBrush), Brushes.Gray);

    /// <summary>Haupttext, weißer Rand und laufender Punkt.</summary>
    public static readonly DependencyProperty TextBrushProperty = register(nameof(TextBrush), Brushes.White);

    /// <summary>Zweittext und leere Perlen.</summary>
    public static readonly DependencyProperty SecondaryTextBrushProperty = register(nameof(SecondaryTextBrush), Brushes.Gray);

    /// <summary>Akzent (Ablageziele).</summary>
    public static readonly DependencyProperty AccentBrushProperty = register(nameof(AccentBrush), Brushes.DodgerBlue);

    /// <summary>Beschriftung oben („hinten · leiser, mehr Hall“).</summary>
    public static readonly DependencyProperty BackLabelProperty = registerText(nameof(BackLabel));

    /// <summary>Beschriftung unten („vorne · präsent“).</summary>
    public static readonly DependencyProperty FrontLabelProperty = registerText(nameof(FrontLabel));

    /// <summary>Beschriftung der Breite („links ← Stereo → rechts“).</summary>
    public static readonly DependencyProperty StereoLabelProperty = registerText(nameof(StereoLabel));

    /// <summary>Hinweis auf leerer Bühne.</summary>
    public static readonly DependencyProperty EmptyLabelProperty = registerText(nameof(EmptyLabel));

    /// <summary>Abstand der unteren Beschriftungen vom Rand (Platz für die Leiste).</summary>
    public static readonly DependencyProperty BottomInsetProperty = DependencyProperty.Register(
        nameof(BottomInset), typeof(double), typeof(PlaygroundStage), new FrameworkPropertyMetadata(76.0, FrameworkPropertyMetadataOptions.AffectsRender));

    // Maße in Einheiten eines Körpers (Kasten 240 × 240 wie im Entwurf).
    private const double BoxUnits = 240.0;
    private const double FirstRingUnits = 66.0;
    private const double RingStepUnits = 22.0;
    private const double HaloUnits = 70.0;
    private const double CoreUnits = 30.0;
    private const double SelectedCoreUnits = 34.0;
    private const double CountdownUnits = 44.0;
    private const double DropRingUnits = 160.0;
    private const double HitUnits = 100.0;
    private const double KranzInnerUnits = 124.0;
    private const double KranzOuterUnits = 148.0;
    private const double SegmentGapDegrees = 3.0;
    private const double DragThreshold = 4.0;
    private const double VolumeStep = 0.05;

    private PlaygroundBodyViewModel? _draggedBody;
    private Vector _dragOffset;
    private PlaygroundBodyViewModel? _hoverBody;
    private PlaygroundSlotViewModel? _hoverSlot;
    private PlaygroundSlotViewModel? _pressedSlot;
    private bool _isCorePressed;
    private bool _hasDragged;
    private Point _pressPoint;
    private PlaygroundBodyViewModel? _dropBody;
    private PlaygroundSlotViewModel? _dropSlot;
    private GeneratedLoopDefinition? _dragOverLoop;
    private bool _isRenderingHooked;

    /// <summary>Erzeugt die Bühne.</summary>
    public PlaygroundStage()
    {
        Focusable = false;
        ClipToBounds = true;
        AllowDrop = true;
        Loaded += (_, _) => updateRenderingHook();
        Unloaded += (_, _) => unhookRendering();
        IsVisibleChanged += (_, _) => updateRenderingHook();
    }

    /// <summary>Rechtsklick auf einen Körper: die Ansicht zeigt das Menü (Instrument zeigen, Loops leeren, Entfernen).</summary>
    public event EventHandler<PlaygroundBodyViewModel>? BodyMenuRequested;

    /// <summary>Der Spielplatz.</summary>
    public PlaygroundViewModel? Playground
    {
        get => (PlaygroundViewModel?)GetValue(PlaygroundProperty);
        set => SetValue(PlaygroundProperty, value);
    }

    /// <summary>Boden der Bühne (außen).</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Lichtkegel in der Mitte des Bodens.</summary>
    public Brush FloorLight
    {
        get => (Brush)GetValue(FloorLightProperty);
        set => SetValue(FloorLightProperty, value);
    }

    /// <summary>Leerer Kern.</summary>
    public Brush BodyFill
    {
        get => (Brush)GetValue(BodyFillProperty);
        set => SetValue(BodyFillProperty, value);
    }

    /// <summary>Tiefenlinien.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>Haupttext, weißer Rand und laufender Punkt.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Zweittext und leere Perlen.</summary>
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

    /// <summary>Abstand der unteren Beschriftungen vom Rand.</summary>
    public double BottomInset
    {
        get => (double)GetValue(BottomInsetProperty);
        set => SetValue(BottomInsetProperty, value);
    }

    // ===== Zeichnen =====

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        drawFloor(drawingContext, width, height);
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

        // Während ein Loop aus dem Browser gezogen wird: Ablageziele zeigen (auch bevor der Zeiger die Bühne erreicht).
        LoopItemViewModel? browserLoop = (Window.GetWindow(this)?.DataContext as MainViewModel)?.Browser?.Loops.DraggedLoop;
        bool isLoopDrag = _dragOverLoop is not null || browserLoop is not null;
        GeneratedLoopDefinition? draggedLoop = _dragOverLoop ?? browserLoop?.Generated;
        bool isAudioDrag = browserLoop is { IsAudio: true };
        double time = global::AF.Mixer.ViewModels.Film.FilmClock.Now / 1000.0;

        // Hintere Körper zuerst, damit vordere darüber liegen.
        foreach (PlaygroundBodyViewModel body in playground.Bodies.OrderByDescending(candidate => candidate.Depth))
        {
            bool accepts = isLoopDrag && (isAudioDrag ? PlaygroundViewModel.CanAcceptAudioLoop(body) : PlaygroundViewModel.CanAcceptLoop(body, draggedLoop));
            drawBody(drawingContext, body, time, isLoopDrag, accepts);
        }
    }

    // Boden: Lichtkegel, drei Tiefenellipsen, Bodenlinie, Beschriftungen.
    private void drawFloor(DrawingContext drawingContext, double width, double height)
    {
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, width, height));
        if (FloorLight is SolidColorBrush light && Background is SolidColorBrush floor)
        {
            RadialGradientBrush glow = new(light.Color, floor.Color)
            {
                Center = new Point(0.5, 0.7),
                GradientOrigin = new Point(0.5, 0.7),
                RadiusX = 0.7,
                RadiusY = 0.6,
            };
            glow.Freeze();
            drawingContext.DrawRectangle(glow, null, new Rect(0, 0, width, height));
        }

        Pen line = new(LineBrush, 1.5);
        line.Freeze();
        double scaleX = width / 1000.0;
        double scaleY = height / 600.0;
        drawingContext.DrawEllipse(null, line, new Point(500 * scaleX, 430 * scaleY), 470 * scaleX, 150 * scaleY);
        drawingContext.DrawEllipse(null, line, new Point(500 * scaleX, 400 * scaleY), 340 * scaleX, 105 * scaleY);
        drawingContext.DrawEllipse(null, line, new Point(500 * scaleX, 375 * scaleY), 210 * scaleX, 62 * scaleY);
        drawingContext.DrawLine(line, new Point(40 * scaleX, height - (10 * scaleY)), new Point(width - (40 * scaleX), height - (10 * scaleY)));

        FormattedText back = createText(BackLabel, SecondaryTextBrush, 12, FontWeights.Normal);
        drawingContext.DrawText(back, new Point(20, 16));
        FormattedText front = createText(FrontLabel, SecondaryTextBrush, 12, FontWeights.Normal);
        drawingContext.DrawText(front, new Point(20, height - BottomInset - front.Height));
        FormattedText stereo = createText(StereoLabel, SecondaryTextBrush, 12, FontWeights.Normal);
        drawingContext.DrawText(stereo, new Point(width - stereo.Width - 20, height - BottomInset - stereo.Height));
    }

    private void drawBody(DrawingContext drawingContext, PlaygroundBodyViewModel body, double time, bool isLoopDrag, bool acceptsDrop)
    {
        Brush colorBrush = TryFindResource(body.ColorResourceKey) as Brush ?? AccentBrush;
        Color color = colorBrush is SolidColorBrush solid ? solid.Color : Colors.DodgerBlue;
        Point center = centerOf(body);
        double unit = boxSizeOf(body) / BoxUnits;
        List<PlaygroundSlotViewModel> rings = [.. body.Slots.Where(slot => slot.IsPlaying && slot.HasLoop).Take(PlaygroundDefinition.MaximumActiveSlots)];
        bool isPlaying = rings.Count > 0;

        // Ziehen aus dem Browser: Körper ohne freien Platz (oder unpassend) treten zurück.
        bool isDimmed = isLoopDrag && !acceptsDrop;
        if (isDimmed)
        {
            drawingContext.PushOpacity(0.35);
        }

        // Lichthof: pulsiert sanft, heller wenn es klingt und mit dem Pegel.
        double pulse = 0.775 + (0.225 * Math.Sin(time * Math.PI));
        double haloOpacity = (isPlaying ? 0.9 : 0.35) * pulse * (0.75 + (0.25 * Math.Clamp(body.Level * 2, 0.0, 1.0)));
        RadialGradientBrush halo = new()
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(242, color.R, color.G, color.B), 0.0),
                new GradientStop(Color.FromArgb(89, color.R, color.G, color.B), 0.55),
                new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0),
            },
        };
        halo.Freeze();
        drawingContext.PushOpacity(haloOpacity);
        drawingContext.DrawEllipse(halo, null, center, HaloUnits * unit, HaloUnits * unit);
        drawingContext.Pop();

        // Ein Ring je laufendem Loop, 16 Perlen: hell = Note.
        for (int ringIndex = 0; ringIndex < rings.Count; ringIndex++)
        {
            PlaygroundSlotViewModel slot = rings[ringIndex];
            double radius = (FirstRingUnits + (ringIndex * RingStepUnits)) * unit;
            Pen track = new(colorBrush, 1.5);
            if (slot.IsMuted)
            {
                track.DashStyle = new DashStyle([2.0, 3.3], 0);
            }

            drawingContext.PushOpacity(slot.IsMuted ? 0.25 : 0.45);
            drawingContext.DrawEllipse(null, track, center, radius, radius);
            drawingContext.Pop();
            PlaygroundRingStep[] steps = PlaygroundRingSteps.Of(slot.Definition, 16);
            drawingContext.PushOpacity(slot.IsMuted ? 0.3 : 1.0);
            for (int step = 0; step < steps.Length; step++)
            {
                double angle = (step / 16.0 * 2 * Math.PI) - (Math.PI / 2);
                Point dot = new(center.X + (Math.Cos(angle) * radius), center.Y + (Math.Sin(angle) * radius));
                if (steps[step].IsOn)
                {
                    drawingContext.DrawEllipse(colorBrush, null, dot, 6 * unit, 6 * unit);
                }
                else
                {
                    drawingContext.PushOpacity(0.6);
                    drawingContext.DrawEllipse(SecondaryTextBrush, null, dot, 2.2 * unit, 2.2 * unit);
                    drawingContext.Pop();
                }
            }

            drawingContext.Pop();
        }

        // Laufender Punkt auf dem äußeren Ring.
        if (isPlaying)
        {
            PlaygroundSlotViewModel outer = rings[^1];
            double radius = (FirstRingUnits + ((rings.Count - 1) * RingStepUnits)) * unit;
            double angle = (outer.Phase * 2 * Math.PI) - (Math.PI / 2);
            drawingContext.DrawEllipse(TextBrush, null, new Point(center.X + (Math.Cos(angle) * radius), center.Y + (Math.Sin(angle) * radius)), 5 * unit, 5 * unit);
        }

        // Wartet ein Loop auf seinen Einsatz: Countdown als Bogen um den Kern.
        if (body.Slots.FirstOrDefault(slot => slot.IsQueued) is { } waiting)
        {
            PlaygroundRingView.drawArc(drawingContext, center, CountdownUnits * unit, waiting.Countdown, new Pen(colorBrush, 3 * Math.Max(0.6, unit)));
        }

        // Platz-Kranz (Maus darüber, gewählt oder Ablageziel): 8 Segmente mit Nummern.
        if (isKranzVisible(body) || acceptsDrop)
        {
            drawKranz(drawingContext, body, center, unit, colorBrush, color, time);
        }

        // Kern: gefüllt, wenn es klingt; gewählt mit weißem Rand; atmet leicht im Takt. Darin ▶ (starten) oder ■ (stoppen).
        double breathe = isPlaying ? 1.0 + (0.04 * Math.Sin(time * 4 * Math.PI)) : 1.0;
        bool isEmphasized = body.IsSelected || ReferenceEquals(body, _hoverBody);
        double coreRadius = (isEmphasized ? SelectedCoreUnits : CoreUnits) * unit * breathe;
        Pen coreStroke = new(isEmphasized ? TextBrush : colorBrush, (isEmphasized ? 3 : 2) * Math.Max(0.7, unit));
        drawingContext.DrawEllipse(isPlaying ? colorBrush : BodyFill, coreStroke, center, coreRadius, coreRadius);
        drawCoreGlyph(drawingContext, body, center, unit, colorBrush, isPlaying, isEmphasized, time);

        // Name und Zustand unten im Kasten.
        // Ist der Kranz offen, rutschen Name und Zustand unter ihn.
        FormattedText name = createText(body.Name, TextBrush, 14, FontWeights.SemiBold);
        FormattedText status = createText(body.StatusText, SecondaryTextBrush, 11.5, FontWeights.Normal);
        double nameTop = isKranzVisible(body) || acceptsDrop
            ? center.Y + ((KranzOuterUnits + 6) * unit)
            : center.Y + (BoxUnits / 2 * unit) + 6 - name.Height - status.Height;
        drawingContext.DrawText(name, new Point(center.X - (name.Width / 2), nameTop));
        drawingContext.DrawText(status, new Point(center.X - (status.Width / 2), nameTop + name.Height));

        if (isDimmed)
        {
            drawingContext.Pop();
        }

        // Ablageziel: gestrichelter Rahmen; unter dem Zeiger kräftig und leicht getönt.
        if (acceptsDrop)
        {
            bool isHot = ReferenceEquals(body, _dropBody);
            Pen frame = new(AccentBrush, isHot ? 3 : 2);
            if (!isHot)
            {
                frame.DashStyle = DashStyles.Dash;
            }
            else
            {
                drawingContext.PushOpacity(0.14);
                drawingContext.DrawEllipse(AccentBrush, null, center, DropRingUnits * unit, DropRingUnits * unit);
                drawingContext.Pop();
            }

            drawingContext.DrawEllipse(null, frame, center, DropRingUnits * unit, DropRingUnits * unit);
        }
    }

    // Kranz: leer = gestrichelt, belegt = blass, gewählt = voll mit hellem Rand, wartend = Akzent blinkend.
    private void drawKranz(DrawingContext drawingContext, PlaygroundBodyViewModel body, Point center, double unit, Brush colorBrush, Color color, double time)
    {
        bool isBlinkOn = (time % 0.5) < 0.3;
        SolidColorBrush filledBrush = new(Color.FromArgb(89, color.R, color.G, color.B));
        filledBrush.Freeze();
        Brush accentSoft = TryFindResource("Brush.Accent.Soft") as Brush ?? Brushes.Transparent;
        Brush accentText = TryFindResource("Brush.Accent.Text") as Brush ?? AccentBrush;
        Brush onColor = TryFindResource("Brush.Surface.Base") as Brush ?? Brushes.Black;
        foreach (PlaygroundSlotViewModel slot in body.Slots)
        {
            bool isSelected = slot.HasLoop && slot.Definition.IsActive;
            bool isHovered = ReferenceEquals(slot, _hoverSlot) || ReferenceEquals(slot, _dropSlot);
            Brush? fill;
            Pen stroke;
            Brush textBrush;
            if (slot.IsQueued)
            {
                fill = accentSoft;
                stroke = new Pen(accentText, 2) { DashStyle = new DashStyle([2.5, 1.5], 0) };
                textBrush = accentText;
            }
            else if (isSelected)
            {
                fill = colorBrush;
                stroke = new Pen(TextBrush, 1.5);
                textBrush = onColor;
            }
            else if (slot.HasLoop)
            {
                fill = filledBrush;
                stroke = new Pen(colorBrush, 1);
                textBrush = TextBrush;
            }
            else
            {
                fill = null;
                stroke = new Pen(SecondaryTextBrush, 1.5) { DashStyle = new DashStyle([2.5, 2.5], 0) };
                textBrush = SecondaryTextBrush;
            }

            if (isHovered)
            {
                stroke = new Pen(AccentBrush, 2.5);
            }

            double from = (slot.Index * 45.0) + SegmentGapDegrees;
            double to = ((slot.Index + 1) * 45.0) - SegmentGapDegrees;
            double opacity = slot.IsQueued && !isBlinkOn ? 0.6 : slot.IsMuted && isSelected ? 0.5 : 1.0;
            drawingContext.PushOpacity(opacity);
            drawingContext.DrawGeometry(fill, stroke, segmentGeometry(center, KranzInnerUnits * unit, KranzOuterUnits * unit, from, to));
            double middle = ((from + to) / 2.0 - 90.0) * Math.PI / 180.0;
            double labelRadius = (KranzInnerUnits + KranzOuterUnits) / 2.0 * unit;
            FormattedText label = createMonoText((slot.Index + 1).ToString(CultureInfo.InvariantCulture), textBrush, Math.Max(8.5, 11 * Math.Min(1.0, unit * 1.1)));
            drawingContext.DrawText(label, new Point(center.X + (Math.Cos(middle) * labelRadius) - (label.Width / 2), center.Y + (Math.Sin(middle) * labelRadius) - (label.Height / 2)));
            drawingContext.Pop();
        }
    }

    // ▶ zum Starten, ■ zum Stoppen; wartet der Einsatz, blinkt das Symbol im Akzent.
    private void drawCoreGlyph(DrawingContext drawingContext, PlaygroundBodyViewModel body, Point center, double unit, Brush colorBrush, bool isPlaying, bool isEmphasized, double time)
    {
        bool showsStop = body.IsPlayingOrStarting;
        bool isStarting = showsStop && !isPlaying;
        Brush accentText = TryFindResource("Brush.Accent.Text") as Brush ?? AccentBrush;
        Brush glyphBrush = isPlaying ? (TryFindResource("Brush.Surface.Base") as Brush ?? Brushes.Black)
            : isStarting ? accentText
            : isEmphasized ? TextBrush
            : colorBrush;
        double opacity = isStarting && (time % 0.5) >= 0.3 ? 0.45 : 1.0;
        double scale = unit * (isEmphasized ? 1.0 : 0.8);
        drawingContext.PushOpacity(opacity);
        if (showsStop && !isStarting)
        {
            drawingContext.DrawRoundedRectangle(glyphBrush, null, new Rect(center.X - (12 * scale), center.Y - (12 * scale), 24 * scale, 24 * scale), 4 * scale, 4 * scale);
        }
        else
        {
            StreamGeometry triangle = new();
            using (StreamGeometryContext context = triangle.Open())
            {
                context.BeginFigure(new Point(center.X - (8 * scale), center.Y - (14 * scale)), true, true);
                context.LineTo(new Point(center.X - (8 * scale), center.Y + (14 * scale)), true, false);
                context.LineTo(new Point(center.X + (16 * scale), center.Y), true, false);
            }

            triangle.Freeze();
            drawingContext.DrawGeometry(glyphBrush, null, triangle);
        }

        if (body.IsAudio)
        {
            // Audio-Körper: kleine Welle unter dem Symbol.
            StreamGeometry wave = new();
            using (StreamGeometryContext context = wave.Open())
            {
                double waveY = center.Y + (24 * scale);
                context.BeginFigure(new Point(center.X - (14 * scale), waveY), false, false);
                for (int step = 1; step <= 16; step++)
                {
                    double x = center.X - (14 * scale) + (step * 28 * scale / 16);
                    context.LineTo(new Point(x, waveY - (Math.Sin(step * Math.PI / 4) * 4 * scale)), true, true);
                }
            }

            wave.Freeze();
            Pen wavePen = new(glyphBrush, Math.Max(1.0, 1.6 * scale));
            wavePen.Freeze();
            drawingContext.DrawGeometry(null, wavePen, wave);
        }

        drawingContext.Pop();
    }

    // Ringsegment von „from“ bis „to“ Grad (0 = oben, im Uhrzeigersinn).
    private static StreamGeometry segmentGeometry(Point center, double inner, double outer, double from, double to)
    {
        static Point at(Point center, double radius, double degrees)
        {
            double radians = (degrees - 90.0) * Math.PI / 180.0;
            return new Point(center.X + (radius * Math.Cos(radians)), center.Y + (radius * Math.Sin(radians)));
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(at(center, outer, from), true, true);
            context.ArcTo(at(center, outer, to), new Size(outer, outer), 0, false, SweepDirection.Clockwise, true, false);
            context.LineTo(at(center, inner, to), true, false);
            context.ArcTo(at(center, inner, from), new Size(inner, inner), 0, false, SweepDirection.Counterclockwise, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    // Kranz sichtbar: gewählter Körper oder Maus darüber.
    private bool isKranzVisible(PlaygroundBodyViewModel body) => body.IsSelected || ReferenceEquals(body, _hoverBody);

    // ===== Lage =====

    private Rect stageRect() => new(70, 70, Math.Max(1, ActualWidth - 140), Math.Max(1, ActualHeight - 70 - BottomInset - 50));

    private Point centerOf(PlaygroundBodyViewModel body)
    {
        Rect stage = stageRect();
        return new Point(stage.Left + ((body.Pan + 1.0) / 2.0 * stage.Width), stage.Top + ((1.0 - body.Depth) * stage.Height));
    }

    // Kastengröße wie im Entwurf: vorne bis 250, hinten ab 170 Pixel; die Lautstärke macht ihn etwas größer oder kleiner.
    private double boxSizeOf(PlaygroundBodyViewModel body)
    {
        double size = (250.0 - (80.0 * body.Depth)) * (0.85 + (0.3 * body.Volume));
        double limit = Math.Max(90.0, Math.Min(ActualWidth, ActualHeight) * 0.5);
        return Math.Min(size, limit);
    }

    private PlaygroundBodyViewModel? hitTest(Point point) => hitDetail(point, includeKranz: true).Body;

    // Was unter dem Zeiger liegt: ein Segment des Kranzes, der Kern oder der Körper (vordere zuerst).
    private (PlaygroundBodyViewModel? Body, PlaygroundSlotViewModel? Slot, bool IsCore) hitDetail(Point point, bool includeKranz, bool forceKranz = false)
    {
        if (Playground is not { } playground)
        {
            return (null, null, false);
        }

        foreach (PlaygroundBodyViewModel body in playground.Bodies.OrderBy(candidate => candidate.Depth))
        {
            double unit = boxSizeOf(body) / BoxUnits;
            Vector offset = point - centerOf(body);
            double distance = offset.Length;
            if (includeKranz && (forceKranz || isKranzVisible(body)) && distance >= (KranzInnerUnits - 4) * unit && distance <= (KranzOuterUnits + 4) * unit)
            {
                double degrees = (Math.Atan2(offset.Y, offset.X) * 180.0 / Math.PI) + 90.0;
                degrees = ((degrees % 360.0) + 360.0) % 360.0;
                return (body, body.Slots[Math.Clamp((int)(degrees / 45.0), 0, body.Slots.Count - 1)], false);
            }

            if (distance <= (SelectedCoreUnits + 6) * unit)
            {
                return (body, null, true);
            }

            if (distance <= HitUnits * unit)
            {
                return (body, null, false);
            }
        }

        return (null, null, false);
    }

    // Stelle auf der Bühne → Stereo (−1 … 1) und Tiefe (0 vorne … 1 hinten).
    private void pointToPlacement(Point point, out double pan, out double depth)
    {
        Rect stage = stageRect();
        pan = Math.Clamp(((point.X - stage.Left) / stage.Width * 2.0) - 1.0, -1.0, 1.0);
        depth = Math.Clamp(1.0 - ((point.Y - stage.Top) / stage.Height), 0.0, 1.0);
    }

    // ===== Maus =====

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Playground is not { } playground)
        {
            return;
        }

        Point point = e.GetPosition(this);
        (PlaygroundBodyViewModel? body, PlaygroundSlotViewModel? slot, bool isCore) = hitDetail(point, includeKranz: true);
        if (body is null)
        {
            return;
        }

        playground.SelectedBody = body;
        _pressPoint = point;
        _hasDragged = false;
        _pressedSlot = null;
        _isCorePressed = false;
        if (slot is not null)
        {
            if (e.ClickCount == 2)
            {
                // Doppelklick: den ersten Klick zurücknehmen und den Platz bearbeiten (leer: zeichnen).
                if (slot.HasLoop)
                {
                    playground.ToggleSlot(slot, exclusive: false);
                }

                playground.EditSlot(slot);
            }
            else
            {
                _pressedSlot = slot;
                CaptureMouse();
            }

            e.Handled = true;
            return;
        }

        if (e.ClickCount == 2 && !isCore)
        {
            playground.SelectedTab = PlaygroundTab.Sequence;
            e.Handled = true;
            return;
        }

        _isCorePressed = isCore && e.ClickCount == 1;
        _draggedBody = body;
        _dragOffset = centerOf(body) - point;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (IsMouseCaptured && (point - _pressPoint).Length > DragThreshold)
        {
            _hasDragged = true;
        }

        if (_draggedBody is { } body && IsMouseCaptured)
        {
            if (_hasDragged)
            {
                pointToPlacement(point + _dragOffset, out double pan, out double depth);
                body.Pan = pan;
                body.Depth = depth;
            }

            return;
        }

        if (IsMouseCaptured)
        {
            return;
        }

        // Maus darüber: Kranz zeigen; ist er schon sichtbar, zählt auch sein Bereich außerhalb des Körpers.
        (PlaygroundBodyViewModel? hovered, PlaygroundSlotViewModel? slot, bool isCore) = hitDetail(point, includeKranz: true);
        _hoverBody = hovered;
        _hoverSlot = slot;
        Cursor = slot is not null || isCore ? Cursors.Hand : hovered is not null ? Cursors.SizeAll : null;
        ToolTip = slot is not null ? slot.KeyText + " · " + (slot.HasLoop ? slot.Name + " · " + slot.StateText : slot.Name)
            : hovered is null ? null
            : hovered.Name + " · " + hovered.SoundText;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!IsMouseCaptured)
        {
            _hoverBody = null;
            _hoverSlot = null;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured)
        {
            return;
        }

        ReleaseMouseCapture();
        PlaygroundViewModel? playground = Playground;
        if (!_hasDragged && playground is not null)
        {
            if (_pressedSlot is { } slot)
            {
                // Klick auf ein Segment: Platz wählen oder abwählen, Strg: nur dieser.
                if (slot.HasLoop)
                {
                    playground.ToggleSlot(slot, exclusive: Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                }
            }
            else if (_isCorePressed && _draggedBody is { } body)
            {
                // Klick auf den Kern: Instrument starten oder stoppen.
                playground.ToggleRunning(body);
            }
        }

        _draggedBody = null;
        _pressedSlot = null;
        _isCorePressed = false;
        _hasDragged = false;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (hitTest(e.GetPosition(this)) is { } body)
        {
            body.Volume = Math.Clamp(body.Volume + (e.Delta > 0 ? VolumeStep : -VolumeStep), 0.0, 1.0);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (Playground is not { } playground || hitTest(e.GetPosition(this)) is not { } body)
        {
            return;
        }

        playground.SelectedBody = body;
        BodyMenuRequested?.Invoke(this, body);
        e.Handled = true;
    }

    // ===== Ziehen und Ablegen =====

    /// <inheritdoc />
    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        e.Effects = DragDropEffects.None;
        _dropBody = null;
        _dragOverLoop = null;
        if (e.Data.GetDataPresent(DockItemFormat))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else if (e.Data.GetData(BrowserDragData.SoundFormat) is SoundItemViewModel sound)
        {
            // Klang aus dem Browser: nur eingebaute Instrumente, die auf den Spielplatz dürfen.
            e.Effects = PlaygroundViewModel.CanPlaceSound(sound.Kind) ? DragDropEffects.Copy : DragDropEffects.None;
        }
        else if (BrowserDragData.Loop(e.Data) is { IsAudio: true } || AudioFiles(e.Data).Length > 0)
        {
            // Audio-Loop oder Audiodatei aus dem Explorer: auf einen Audio-Körper mit freiem Platz oder auf freie Fläche
            // (neuer Audio-Körper).
            _dropSlot = null;
            (PlaygroundBodyViewModel? body, PlaygroundSlotViewModel? slot, _) = hitDetail(e.GetPosition(this), includeKranz: true, forceKranz: true);
            if (body is null || PlaygroundViewModel.CanAcceptAudioLoop(body))
            {
                _dropBody = body;
                _dropSlot = slot;
                e.Effects = DragDropEffects.Copy;
            }
        }
        else if (BrowserDragData.Loop(e.Data) is { } loop)
        {
            _dragOverLoop = loop.Generated;
            _dropSlot = null;
            (PlaygroundBodyViewModel? body, PlaygroundSlotViewModel? slot, _) = hitDetail(e.GetPosition(this), includeKranz: true, forceKranz: true);
            if (body is not null && PlaygroundViewModel.CanAcceptLoop(body, loop.Generated))
            {
                _dropBody = body;
                _dropSlot = slot;
                e.Effects = DragDropEffects.Copy;
            }
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        _dropBody = null;
        _dropSlot = null;
        _dragOverLoop = null;
    }

    /// <inheritdoc />
    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        PlaygroundBodyViewModel? target = _dropBody;
        PlaygroundSlotViewModel? targetSlot = _dropSlot;
        _dropBody = null;
        _dropSlot = null;
        _dragOverLoop = null;
        if (Playground is not { } playground)
        {
            return;
        }

        if (e.Data.GetData(DockItemFormat) is PlaygroundDockItem item)
        {
            // Instrument dort aufstellen, wo es losgelassen wurde.
            if (playground.AddBody(item.Kind) is { } added)
            {
                pointToPlacement(e.GetPosition(this), out double pan, out double depth);
                added.Pan = pan;
                added.Depth = depth;
            }

            e.Handled = true;
            return;
        }

        if (e.Data.GetData(BrowserDragData.SoundFormat) is SoundItemViewModel sound)
        {
            // Klang aus dem Browser: passendes Instrument mit diesem Klang dort aufstellen, wo er losgelassen wurde.
            if (playground.AddBodyFromSound(sound.Kind, sound.Preset.Identifier, sound.InstrumentData, sound.Name) is { } placed)
            {
                pointToPlacement(e.GetPosition(this), out double pan, out double depth);
                placed.Pan = pan;
                placed.Depth = depth;
            }

            e.Handled = true;
            return;
        }

        if (AudioFiles(e.Data) is { Length: > 0 } files)
        {
            // Audiodateien aus dem Explorer: zu den eigenen Loops und auf den Audio-Körper (oder einen neuen an dieser Stelle).
            pointToPlacement(e.GetPosition(this), out double pan, out double depth);
            PlaygroundBodyViewModel? audioTarget = target ?? hitTest(e.GetPosition(this));
            playground.ImportAudioFiles(files, audioTarget is { IsAudio: true } ? audioTarget : null, targetSlot, pan, depth);
            e.Handled = true;
            return;
        }

        if (PlaygroundAudioLoop.From(BrowserDragData.Loop(e.Data)) is { } audioLoop)
        {
            if ((target ?? hitTest(e.GetPosition(this))) is { } audioBody)
            {
                playground.DropAudioLoop(audioBody, audioLoop, ReferenceEquals(targetSlot?.Body, audioBody) ? targetSlot : null);
            }
            else
            {
                pointToPlacement(e.GetPosition(this), out double pan, out double depth);
                playground.PlaceAudioLoop(audioLoop, pan, depth);
            }

            e.Handled = true;
            return;
        }

        if (BrowserDragData.Loop(e.Data) is { Generated: { } loop } && (target ?? hitTest(e.GetPosition(this))) is { } body
            && PlaygroundViewModel.CanAcceptLoop(body, loop))
        {
            playground.DropLoop(body, loop, ReferenceEquals(targetSlot?.Body, body) ? targetSlot : null);
            e.Handled = true;
        }
    }

    /// <summary>Audiodateien in einem Ablegen aus dem Explorer (leer: keine).</summary>
    internal static string[] AudioFiles(IDataObject data)
        => data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] paths
            ? [.. paths.Where(LoopLibrary.IsAudioFile)]
            : [];

    // ===== Neuzeichnen je Bildschirmbild, nur solange sichtbar =====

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

    private void onRendering(object? sender, EventArgs eventArguments) => InvalidateVisual();

    private FormattedText createMonoText(string text, Brush brush, double fontSize)
        => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("JetBrains Mono, Consolas"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            fontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private FormattedText createText(string text, Brush brush, double fontSize, FontWeight fontWeight)
        => new(text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, fontWeight, FontStretches.Normal),
            fontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static DependencyProperty register(string name, Brush defaultBrush) => DependencyProperty.Register(
        name, typeof(Brush), typeof(PlaygroundStage), new FrameworkPropertyMetadata(defaultBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty registerText(string name) => DependencyProperty.Register(
        name, typeof(string), typeof(PlaygroundStage), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));
}
