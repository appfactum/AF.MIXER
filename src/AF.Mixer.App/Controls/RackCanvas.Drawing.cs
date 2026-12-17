using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichnen des Racks im Stil der übrigen Instrumente: jede Reihe ein Gruppenfeld, jedes Modul ein Feld wie die Module
/// von AF Saw und AF Poly (gewählt: Akzentrahmen auf zarter Akzentfläche), Regler wie <see cref="RotaryKnob"/>, LCDs und
/// Ausgangsfelder in den Farben der Displays. Die Farben kommen aus dem Thema (folgen hellem und dunklem Design und der
/// Akzentfarbe).
/// </summary>
public sealed partial class RackCanvas
{
    /// <summary>Kabelfarben der Palette (Rot, Blau, Gelb, Grün, Violett, Orange, Türkis, Weiß).</summary>
    public static readonly Brush[] CableBrushes =
    [
        frozen("#e5484d"), frozen("#3d8bfd"), frozen("#d9a400"), frozen("#30a46c"),
        frozen("#8e6cef"), frozen("#e8833a"), frozen("#0e9f8e"), frozen("#e9ebef"),
    ];

    private const double KnobSweepDegrees = 270.0;

    private static readonly Brush JackOuterBrush = frozen("#b7bec9");
    private static readonly Brush JackRingBrush = frozen("#3a3f48");
    private static readonly Brush JackHoleBrush = frozen("#07080a");
    private static readonly Pen CableShadowPen = frozenPen("#73000000", 6.0, PenLineCap.Round);
    private static readonly Pen PlugPen = frozenPen("#101318", 1.5);
    private static readonly Brush SignalAudio = frozen("#e8833a");
    private static readonly Brush SignalControl = frozen("#3d8bfd");
    private static readonly Brush SignalPitch = frozen("#30a46c");
    private static readonly Brush SignalGate = frozen("#d9a400");
    private static readonly Brush FallbackDark = frozen("#1b1e24");
    private static readonly Brush FallbackLight = frozen("#e9ebef");

    private readonly Dictionary<(string Text, double Size, Typeface Face, Brush Brush), FormattedText> _textCache = [];
    private readonly Dictionary<Color, SolidColorBrush> _displayBrushes = [];
    private readonly Dictionary<(Brush Brush, double Thickness), Pen> _pens = [];

    /// <summary>Farbe des Signalpunkts an einer Buchse.</summary>
    public static Brush SignalBrush(RackSignalType signal) => signal switch
    {
        RackSignalType.Audio => SignalAudio,
        RackSignalType.Pitch => SignalPitch,
        RackSignalType.Gate => SignalGate,
        _ => SignalControl,
    };

    // ---- Farben und Schriften aus dem Thema ----

    private Typeface SansFace => new(TryFindResource("FontFamily.Sans") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private Typeface SansBoldFace => new(TryFindResource("FontFamily.Sans") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private Typeface MonoFace => new(TryFindResource("FontFamily.Mono") as FontFamily ?? new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private Brush DisplayBackground => displayBrush("Color.Surface.Lane", "#14110d");

    private Brush DisplayInk => displayBrush("Color.Accent.Text", "#f5a524");

    private Brush DisplayFill => displayBrush("Color.Accent", "#e8833a");

    private Brush DisplayGrid => displayBrush("Color.Lane.Line", "#2a2620");

    private Brush DisplayText => displayBrush("Color.Text.Primary", "#e9ebef");

    // Pinsel aus dem Thema (folgt hellem/dunklem Design und Akzentfarbe).
    private Brush themeBrush(string key) => TryFindResource(key) as Brush ?? (key.Contains("Text", StringComparison.Ordinal) ? FallbackLight : FallbackDark);

    // Schriftgröße aus dem Thema.
    private double fontSize(string key, double fallback) => TryFindResource(key) is double size ? size : fallback;

    // Farbe der Displays (dunkel oder „Papier“, mit der Akzentfarbe), wie sie DisplayScope den LCDs der Instrumente gibt.
    private Brush displayBrush(string colorKey, string fallback)
    {
        Color color = DisplayScope.Palette.Contains(colorKey) && DisplayScope.Palette[colorKey] is Color paletteColor
            ? paletteColor
            : (Color)ColorConverter.ConvertFromString(fallback);
        if (!_displayBrushes.TryGetValue(color, out SolidColorBrush? brush))
        {
            brush = new SolidColorBrush(color);
            brush.Freeze();
            _displayBrushes[color] = brush;
        }

        return brush;
    }

    // Stift aus dem Zwischenspeicher (Pinsel aus dem Thema wechseln nur mit dem Thema).
    private Pen penOf(Brush brush, double thickness)
    {
        if (!_pens.TryGetValue((brush, thickness), out Pen? pen))
        {
            // Nicht einfrieren: das würde den Pinsel aus dem Thema mit einfrieren.
            pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            if (_pens.Count > 256)
            {
                _pens.Clear();
            }

            _pens[(brush, thickness)] = pen;
        }

        return pen;
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        RackEditorViewModel? editor = Editor;
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (editor is null)
        {
            return;
        }

        RackPatch patch = editor.Patch;
        drawingContext.PushTransform(new ScaleTransform(Zoom, Zoom));
        for (int row = 0; row < RackPatch.RowCount; row++)
        {
            drawRowPanel(drawingContext, row);
        }

        bool isCableDrag = _isDragging && _interaction is RackInteraction.CableFromOutput or RackInteraction.CableFromInput or RackInteraction.MovePlug;
        foreach (RackModuleState module in patch.Modules)
        {
            drawModule(drawingContext, editor, module, isCableDrag);
        }

        if (_ghost is { } ghost)
        {
            Rect ghostRect = new(RackLeft + (ghost.Position * Hp) + (ModuleGap / 2.0), rowTop(ghost.Row), (ghost.Width * Hp) - ModuleGap, PanelHeight);
            drawingContext.PushOpacity(0.25);
            drawingContext.DrawRoundedRectangle(themeBrush("Brush.Accent"), null, ghostRect, 5, 5);
            drawingContext.Pop();
            drawingContext.DrawRoundedRectangle(null, penOf(themeBrush("Brush.Accent"), 2.0), ghostRect, 5, 5);
        }

        if (editor.ShowNormals)
        {
            drawNormals(drawingContext, editor);
        }

        drawingContext.PushOpacity(editor.CableOpacity);
        RackCable? hovered = _interaction == RackInteraction.None ? cableAt(editor, _mousePoint) : null;
        foreach (RackCable cable in patch.Cables)
        {
            bool isMovingPlug = _isDragging && _interaction == RackInteraction.MovePlug && cable.ToModule == _pressModuleId && cable.ToPort == _pressName;
            if (!isMovingPlug && cableEnds(editor, cable) is { } ends)
            {
                drawCable(drawingContext, ends.From, ends.To, CableBrushes[Math.Clamp(cable.Color, 0, CableBrushes.Length - 1)], ReferenceEquals(cable, hovered));
            }
        }

        drawingContext.Pop();
        drawDraggedCable(drawingContext, editor);
        drawEnlargedScope(drawingContext, editor);
        drawHint(drawingContext);
        drawingContext.Pop();
    }

    // Gruppenfeld einer Reihe (wie Border.RaisedGroup: vertiefte Fläche mit Kanten oben und unten).
    private void drawRowPanel(DrawingContext drawingContext, int row)
    {
        Rect area = new(0, row * RowPitch, RackWidth, PanelHeight + (2.0 * RowPadding));
        drawingContext.DrawRoundedRectangle(themeBrush("Brush.Depth.Well"), null, area, 5, 5);
        Pen edge = penOf(themeBrush("Brush.Depth.Inset.Edge"), 1.0);
        drawingContext.DrawLine(edge, new Point(area.X + 5.0, area.Y + 0.5), new Point(area.Right - 5.0, area.Y + 0.5));
        drawingContext.DrawLine(edge, new Point(area.X + 5.0, area.Bottom - 0.5), new Point(area.Right - 5.0, area.Bottom - 0.5));
    }

    // Ein Modul als Feld mit allen Bedienelementen.
    private void drawModule(DrawingContext drawingContext, RackEditorViewModel editor, RackModuleState module, bool isCableDrag)
    {
        Rect panel = moduleRect(module);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
        CultureInfo culture = editor.Culture;
        double caption = fontSize("FontSize.Caption", 11.0);
        if (descriptor is null)
        {
            drawingContext.DrawRoundedRectangle(null, dashedPen(themeBrush("Brush.Border")), panel, 5, 5);
            drawCentered(drawingContext, module.Type, caption, SansFace, themeBrush("Brush.Text.Secondary"), new Point(panel.X + (panel.Width / 2.0), panel.Y + (PanelHeight / 2.0)));
            return;
        }

        bool isSelected = module.Id == _selectedModuleId;
        drawingContext.DrawRoundedRectangle(
            themeBrush(isSelected ? "Brush.Accent.Soft" : "Brush.Surface.Panel"),
            isSelected ? penOf(themeBrush("Brush.Accent"), 2.0) : penOf(themeBrush("Brush.Border"), 1.0),
            isSelected ? new Rect(panel.X + 1.0, panel.Y + 1.0, panel.Width - 2.0, panel.Height - 2.0) : new Rect(panel.X + 0.5, panel.Y + 0.5, panel.Width - 1.0, panel.Height - 1.0),
            5, 5);
        drawCentered(drawingContext, descriptor.PanelName.ForCulture(culture), fontSize("FontSize.Overline", 11.0) + 1.0, SansBoldFace,
            themeBrush(isSelected ? "Brush.Text.Primary" : "Brush.Text.Secondary"), new Point(panel.X + (panel.Width / 2.0), panel.Y + 22.0));
        if (descriptor.OutputZoneTop > 0.0 && descriptor.Outputs.Any(port => !port.IsHidden))
        {
            // Patchfeld der Ausgänge: Fläche der Displays, helle Schrift.
            double left = panel.X + 5.0 + (descriptor.OutputZoneLeft * (panel.Width - 10.0));
            double top = descriptor.OutputZoneTop * Scale;
            drawingContext.DrawRoundedRectangle(DisplayBackground, null, new Rect(left, panel.Y + top, panel.Right - 5.0 - left, PanelHeight - top - 16.0), 3, 3);
        }

        RackModuleProcessor? processor = editor.Live?.FindProcessor(module.Id);
        if (descriptor.Display == RackDisplayKind.Scope)
        {
            drawScope(drawingContext, scopeRect(panel), module, descriptor, processor as RackScopeProcessor, culture, isLarge: false);
        }
        else if (descriptor.Display != RackDisplayKind.None)
        {
            double lcdHeight = descriptor.DisplayHeight > 0.0 ? descriptor.DisplayHeight * Scale : 62.0;
            drawLcd(drawingContext, new Rect(panel.X + 8.0, panel.Y + 42.0, panel.Width - 16.0, lcdHeight), editor, module, descriptor, processor);
        }

        if (module.Type == RackModuleCatalog.OutputType)
        {
            drawOutputLeds(drawingContext, panel, processor);
        }

        int viewedRow = viewRow(editor, module, descriptor);
        int playingRow = processor is IRackRowSource rowSource ? rowSource.CurrentRow : -1;
        foreach (RackParameterDescriptor parameter in descriptor.Parameters)
        {
            if (parameter.Control != RackControlKind.Hidden)
            {
                // Ansichten zeigen den Regler der bearbeiteten Reihe.
                RackParameterDescriptor shown = parameter.IsView ? descriptor.ResolveView(parameter, viewedRow) : parameter;
                drawParameter(drawingContext, panel, shown, editor.ParameterValue(module, shown), culture, isCurrentStep(processor, shown), playingRow);
            }
        }

        foreach (RackPortDescriptor port in descriptor.Inputs)
        {
            if (!port.IsHidden)
            {
                bool isPatched = editor.CableAt(module.Id, port.Name) is not null;
                drawPort(drawingContext, panel, port, isInput: true, culture, isPatched ? null : port.Normal?.Label.ForCulture(culture), 0f, dragHighlight(isCableDrag, isInput: true), isInOutputZone(descriptor, port));
            }
        }

        for (int index = 0; index < descriptor.Outputs.Count; index++)
        {
            RackPortDescriptor port = descriptor.Outputs[index];
            if (!port.IsHidden)
            {
                float level = processor is not null && index < processor.OutputPeaks.Length ? processor.OutputPeaks[index] : 0f;
                drawPort(drawingContext, panel, port, isInput: false, culture, null, level, dragHighlight(isCableDrag, isInput: false), isInZone: true);
            }
        }
    }

    // Liegt eine Buchse im Patchfeld der Ausgänge (dann helle Schrift)?
    private static bool isInOutputZone(RackModuleDescriptor descriptor, RackPortDescriptor port)
        => descriptor.OutputZoneTop > 0.0 && port.Y > descriptor.OutputZoneTop && port.X >= descriptor.OutputZoneLeft;

    // Beim Kabelziehen: passende Buchsen leuchten, die anderen treten zurück (null = kein Ziehen).
    private bool? dragHighlight(bool isCableDrag, bool isInput)
    {
        if (!isCableDrag)
        {
            return null;
        }

        bool wantsInput = _interaction is RackInteraction.CableFromOutput or RackInteraction.MovePlug;
        return wantsInput == isInput;
    }

    // Laufender Schritt des Sequenzers: seine Gate-Taste bekommt einen Rahmen.
    private static bool isCurrentStep(RackModuleProcessor? processor, RackParameterDescriptor parameter) => parameter.Control == RackControlKind.Step && processor switch
    {
        RackSequencerProcessor sequencer => parameter.Name == "gate" + (sequencer.CurrentStep + 1).ToString(CultureInfo.InvariantCulture),

        // Matrix: nur, wenn die gezeigte Reihe gerade spielt.
        RackMatrixSequencerProcessor matrix => matrix.CurrentStep >= 0
            && parameter.Name == "gate" + RackMatrixSequencerProcessor.RowLetter(matrix.CurrentRow) + (matrix.CurrentStep + 1).ToString(CultureInfo.InvariantCulture),
        _ => false,
    };

    // Ein Regler (Beschriftung oben, Wert unten wie in den Feldern der Instrumente), Schalter, Auswahl oder Schritt.
    private void drawParameter(DrawingContext drawingContext, Rect panel, RackParameterDescriptor parameter, double value, CultureInfo culture, bool isCurrent, int playingRow)
    {
        Point center = new(panel.X + (parameter.X * panel.Width), panel.Y + (parameter.Y * Scale));
        double caption = fontSize("FontSize.Caption", 11.0);
        switch (parameter.Control)
        {
            case RackControlKind.Knob or RackControlKind.SmallKnob:
                bool isLarge = parameter.Control == RackControlKind.Knob;
                double size = isLarge ? 38.0 : 28.0;
                drawKnob(drawingContext, center, size, isLarge ? 3.0 : 2.5, parameter.ToNormalized(value), parameter.Minimum < 0.0 && parameter.Maximum > 0.0);
                drawCentered(drawingContext, parameter.Label.ForCulture(culture), caption, SansFace, themeBrush("Brush.Text.Secondary"), new Point(center.X, center.Y - (size / 2.0) - 8.0));
                drawCentered(drawingContext, parameter.FormatValue(value, culture), fontSize("FontSize.Value", 11.0) - 0.5, MonoFace, themeBrush("Brush.Text.Secondary"), new Point(center.X, center.Y + (size / 2.0) + 8.0));
                break;
            case RackControlKind.Switch or RackControlKind.Choice:
                bool isOn = parameter.Control == RackControlKind.Switch && value >= 0.5;
                Rect button = new(center.X - (buttonWidth(panel, parameter) / 2.0), center.Y - 10.0, buttonWidth(panel, parameter), 20.0);
                drawingContext.DrawRoundedRectangle(themeBrush(isOn ? "Brush.Accent" : "Brush.Surface.Raised"), isOn ? null : penOf(themeBrush("Brush.Border"), 1.0), button, 4, 4);
                string text = parameter.Control == RackControlKind.Switch ? parameter.Label.ForCulture(culture) : parameter.FormatValue(value, culture);
                drawCentered(drawingContext, text, caption, SansBoldFace, themeBrush(isOn ? "Brush.On.Accent" : "Brush.Text.Primary"), center);
                break;
            case RackControlKind.Segment:
                // Tastenreihe: gewählte Taste in der Akzentfarbe, die spielende Reihe mit grüner LED.
                double width = segmentWidth(parameter);
                int count = segmentCount(parameter);
                for (int segment = 0; segment < count; segment++)
                {
                    bool isSelected = segment == (int)Math.Round(value);
                    Rect key = new(center.X - (count * width / 2.0) + (segment * width) + 1.5, center.Y - 10.0, width - 3.0, 20.0);
                    drawingContext.DrawRoundedRectangle(themeBrush(isSelected ? "Brush.Accent" : "Brush.Surface.Raised"), isSelected ? null : penOf(themeBrush("Brush.Border"), 1.0), key, 4, 4);
                    drawCentered(drawingContext, parameter.FormatValue(segment, culture), caption, SansBoldFace, themeBrush(isSelected ? "Brush.On.Accent" : "Brush.Text.Primary"), new Point(key.X + (key.Width / 2.0), center.Y));
                    if (segment == playingRow)
                    {
                        drawingContext.DrawEllipse(themeBrush("Brush.Status.Ok"), penOf(themeBrush("Brush.Surface.Panel"), 1.0), new Point(key.Right - 4.0, key.Y + 4.0), 3.0, 3.0);
                    }
                }

                break;
            case RackControlKind.Step:
                Rect step = new(center.X - 8.0, center.Y - 8.0, 16.0, 16.0);
                drawingContext.DrawRoundedRectangle(themeBrush(value >= 0.5 ? "Brush.Accent" : "Brush.Surface.Raised"), penOf(themeBrush("Brush.Border"), 1.0), step, 3, 3);
                if (isCurrent)
                {
                    drawingContext.DrawRoundedRectangle(null, penOf(themeBrush("Brush.Text.Primary"), 1.5), new Rect(step.X - 2.5, step.Y - 2.5, 21, 21), 4, 4);
                }

                break;
        }
    }

    // Regler wie RotaryKnob: Kappe mit Schatten, Verlauf, Fase und Kante, darum der Stellweg (Rahmenfarbe) und der Wert
    // (Akzentfarbe, bipolar von der Mitte), dazu der Zeiger in der Akzentfarbe.
    private void drawKnob(DrawingContext drawingContext, Point center, double size, double ring, double normalized, bool isBipolar)
    {
        double capRadius = (size / 2.0) - ring;
        Brush edge = themeBrush("Brush.Relief.Knob.Edge");
        drawingContext.DrawEllipse(edge, null, new Point(center.X, center.Y + 1.5), capRadius, capRadius);
        drawingContext.DrawEllipse(themeBrush("Brush.Surface.Raised"), null, center, capRadius, capRadius);
        drawingContext.DrawEllipse(themeBrush("Brush.Relief.Knob"), null, center, capRadius, capRadius);
        if (size >= 26.0)
        {
            drawingContext.DrawEllipse(null, penOf(themeBrush("Brush.Relief.Knob.Bevel"), 1.0), center, capRadius - 1.6, capRadius - 1.6);
        }

        drawingContext.DrawEllipse(null, penOf(edge, 1.0), center, capRadius - 0.5, capRadius - 0.5);

        double radius = (size - ring) / 2.0;
        double angle = (Math.Clamp(normalized, 0.0, 1.0) * KnobSweepDegrees) - (KnobSweepDegrees / 2.0);
        double start = isBipolar ? 0.0 : -KnobSweepDegrees / 2.0;
        drawArc(drawingContext, center, radius, -KnobSweepDegrees / 2.0, KnobSweepDegrees / 2.0, penOf(themeBrush("Brush.Border"), ring));
        drawArc(drawingContext, center, radius, Math.Min(start, angle), Math.Max(start, angle), penOf(themeBrush("Brush.Accent"), ring));

        // Zeiger: 3 px breit, 4 px unter dem oberen Rand, mit dem Wert gedreht.
        drawingContext.PushTransform(new RotateTransform(angle, center.X, center.Y));
        drawingContext.DrawRoundedRectangle(themeBrush("Brush.Accent"), null, new Rect(center.X - 1.5, center.Y - (size / 2.0) + 4.0, 3.0, Math.Min(10.0, size * 0.3)), 1.5, 1.5);
        drawingContext.Pop();
    }

    // Kreisbogen (0° = oben, im Uhrzeigersinn).
    private static void drawArc(DrawingContext drawingContext, Point center, double radius, double fromDegrees, double toDegrees, Pen pen)
    {
        if (toDegrees - fromDegrees < 0.5)
        {
            return;
        }

        Point pointAt(double degrees)
        {
            double radians = degrees * Math.PI / 180.0;
            return new Point(center.X + (radius * Math.Sin(radians)), center.Y - (radius * Math.Cos(radians)));
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(pointAt(fromDegrees), isFilled: false, isClosed: false);
            context.ArcTo(pointAt(toDegrees), new Size(radius, radius), 0.0, toDegrees - fromDegrees > 180.0, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    // Eine Buchse: Beschriftung, Buchse, Signalpunkt, Normalverbindung, LED am Ausgang.
    private void drawPort(DrawingContext drawingContext, Rect panel, RackPortDescriptor port, bool isInput, CultureInfo culture, string? normalLabel, float level, bool? highlight, bool isInZone)
    {
        Point center = controlCenter(panel, port.X, port.Y);
        double caption = fontSize("FontSize.Caption", 11.0);
        Brush labelBrush = isInZone ? DisplayText : themeBrush("Brush.Text.Secondary");
        drawCentered(drawingContext, port.Label.ForCulture(culture), caption, isInput ? SansFace : SansBoldFace, labelBrush, new Point(center.X, center.Y - 21.0));
        if (highlight == true)
        {
            drawingContext.PushOpacity(0.35);
            drawingContext.DrawEllipse(themeBrush("Brush.Accent"), null, center, 14.0, 14.0);
            drawingContext.Pop();
        }

        drawingContext.DrawEllipse(JackOuterBrush, null, center, 9.0, 9.0);
        drawingContext.DrawEllipse(JackRingBrush, null, center, 6.0, 6.0);
        drawingContext.DrawEllipse(JackHoleBrush, null, center, 4.0, 4.0);
        drawingContext.DrawRoundedRectangle(SignalBrush(port.Signal), null, new Rect(center.X + 7.0, center.Y - 11.0, 6.0, 6.0), 3, 3);
        if (!string.IsNullOrEmpty(normalLabel))
        {
            drawCentered(drawingContext, normalLabel, caption - 0.5, SansFace, isInZone ? DisplayInk : themeBrush("Brush.Accent.Text"), new Point(center.X, center.Y + 20.0));
        }

        if (!isInput && level > 0.05f)
        {
            // LED am Ausgang: Helligkeit nach der Spitzenspannung (10 V = voll).
            drawingContext.PushOpacity(Math.Clamp(level / 10.0, 0.15, 1.0));
            drawingContext.DrawEllipse(SignalBrush(port.Signal), null, new Point(center.X - 10.0, center.Y - 9.0), 2.5, 2.5);
            drawingContext.Pop();
        }

        if (highlight == false)
        {
            drawingContext.PushOpacity(0.6);
            drawingContext.DrawEllipse(themeBrush("Brush.Surface.Panel"), null, center, 10.0, 10.0);
            drawingContext.Pop();
        }
    }

    // Drei LEDs des Ausgangs: Signal (ab 1 V), kräftig (ab 5 V), nahe Vollaussteuerung (ab 9 V, gelb).
    private void drawOutputLeds(DrawingContext drawingContext, Rect panel, RackModuleProcessor? processor)
    {
        double peak = processor is null ? 0.0 : Math.Max(processor.OutputPeaks[RackOutputProcessor.LeftMonitorOutput], processor.OutputPeaks[RackOutputProcessor.RightMonitorOutput]);
        (double X, double Threshold, Brush Brush)[] leds = [(0.3, 1.0, SignalPitch), (0.5, 5.0, SignalPitch), (0.7, 9.0, SignalGate)];
        foreach ((double x, double threshold, Brush brush) in leds)
        {
            Point center = new(panel.X + (x * panel.Width), panel.Y + (104.0 * Scale));
            drawingContext.DrawEllipse(peak >= threshold ? brush : themeBrush("Brush.Surface.Raised"), penOf(themeBrush("Brush.Border"), 1.0), center, 3.5, 3.5);
        }
    }

    // Ein Kabel mit Schatten und Steckern (hervorgehoben: breiter mit Schein).
    private static void drawCable(DrawingContext drawingContext, Point from, Point to, Brush brush, bool isHighlighted)
    {
        (Point start, Point first, Point second, Point end) = bezier(from, to);
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(start, isFilled: false, isClosed: false);
            context.BezierTo(first, second, end, isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        if (isHighlighted)
        {
            Pen glow = new(brush, 10.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            drawingContext.PushOpacity(0.3);
            drawingContext.DrawGeometry(null, glow, geometry);
            drawingContext.Pop();
        }

        drawingContext.DrawGeometry(null, CableShadowPen, geometry);
        drawingContext.DrawGeometry(null, new Pen(brush, isHighlighted ? 5.0 : 4.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geometry);
        drawingContext.DrawEllipse(brush, PlugPen, from, 6.5, 6.5);
        drawingContext.DrawEllipse(brush, PlugPen, to, 6.5, 6.5);
    }

    // Gestrichelte Normalverbindungen (ohne Kabel) von festen Modulen.
    private void drawNormals(DrawingContext drawingContext, RackEditorViewModel editor)
    {
        Pen normalPen = dashedPen(themeBrush("Brush.Accent.Text"));
        foreach (RackModuleState module in editor.Patch.Modules)
        {
            RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
            if (descriptor is null)
            {
                continue;
            }

            foreach (RackPortDescriptor port in descriptor.Inputs.Where(port => !port.IsHidden && port.Normal?.ModuleType is not null))
            {
                RackModuleState? source = editor.Patch.Modules.FirstOrDefault(candidate => candidate.Type == port.Normal!.ModuleType);
                if (source is null || editor.CableAt(module.Id, port.Name) is not null || portPoint(source, port.Normal!.Port!, isInput: false) is not { } from)
                {
                    continue;
                }

                (Point start, Point first, Point second, Point end) = bezier(from, controlCenter(moduleRect(module), port.X, port.Y));
                StreamGeometry geometry = new();
                using (StreamGeometryContext context = geometry.Open())
                {
                    context.BeginFigure(start, isFilled: false, isClosed: false);
                    context.BezierTo(first, second, end, isStroked: true, isSmoothJoin: true);
                }

                drawingContext.DrawGeometry(null, normalPen, geometry);
            }
        }
    }

    // Kabel, das gerade gezogen wird (vom Startpunkt zur Maus).
    private void drawDraggedCable(DrawingContext drawingContext, RackEditorViewModel editor)
    {
        if (!_isDragging || editor.Patch.FindModule(_pressModuleId) is not { } module)
        {
            return;
        }

        Brush brush = CableBrushes[(editor.Patch.Cables.Count == 0 ? 0 : editor.Patch.Cables[^1].Color + 1) % CableBrushes.Length];
        switch (_interaction)
        {
            case RackInteraction.CableFromOutput when portPoint(module, _pressName, isInput: false) is { } from:
                drawCable(drawingContext, from, _mousePoint, brush, isHighlighted: false);
                break;
            case RackInteraction.CableFromInput when portPoint(module, _pressName, isInput: true) is { } to:
                drawCable(drawingContext, _mousePoint, to, brush, isHighlighted: false);
                break;
            case RackInteraction.MovePlug when editor.CableAt(module.Id, _pressName) is { } cable
                && editor.Patch.FindModule(cable.FromModule) is { } source && portPoint(source, cable.FromPort, isInput: false) is { } origin:
                drawCable(drawingContext, origin, _mousePoint, CableBrushes[Math.Clamp(cable.Color, 0, CableBrushes.Length - 1)], isHighlighted: false);
                break;
        }
    }

    // Hinweis neben der Maus (Farben eines Tooltips).
    private void drawHint(DrawingContext drawingContext)
    {
        if (_hoverText.Length == 0 || _interaction != RackInteraction.None)
        {
            return;
        }

        FormattedText text = formatted(_hoverText, fontSize("FontSize.Small", 12.0), SansFace, themeBrush("Brush.Text.Primary"));
        double x = Math.Max(4.0, Math.Min(_mousePoint.X + 14.0, RackWidth - text.Width - 16.0));
        double y = _mousePoint.Y + 18.0;
        drawingContext.DrawRoundedRectangle(themeBrush("Brush.Surface.Raised"), penOf(themeBrush("Brush.Border"), 1.0), new Rect(x, y, text.Width + 14.0, text.Height + 8.0), 5, 5);
        drawingContext.DrawText(text, new Point(x + 7.0, y + 4.0));
    }

    // Text mittig um einen Punkt.
    private void drawCentered(DrawingContext drawingContext, string text, double size, Typeface face, Brush brush, Point center)
    {
        if (text.Length == 0)
        {
            return;
        }

        FormattedText formattedText = formatted(text, size, face, brush);
        drawingContext.DrawText(formattedText, new Point(center.X - (formattedText.Width / 2.0), center.Y - (formattedText.Height / 2.0)));
    }

    // Formatierter Text aus dem Zwischenspeicher.
    private FormattedText formatted(string text, double size, Typeface face, Brush brush)
    {
        (string, double, Typeface, Brush) key = (text, size, face, brush);
        if (!_textCache.TryGetValue(key, out FormattedText? formattedText))
        {
            if (_textCache.Count > 4_000)
            {
                _textCache.Clear();
            }

            formattedText = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            _textCache[key] = formattedText;
        }

        return formattedText;
    }

    // ---- Feste Pinsel ----

    private static SolidColorBrush frozen(string color)
    {
        SolidColorBrush brush = new((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen frozenPen(string color, double thickness, PenLineCap cap = PenLineCap.Flat)
    {
        Pen pen = new(frozen(color), thickness) { StartLineCap = cap, EndLineCap = cap };
        pen.Freeze();
        return pen;
    }

    // Gestrichelter Stift (nicht eingefroren, der Pinsel kommt aus dem Thema).
    private static Pen dashedPen(Brush brush) => new(brush, 1.5) { DashStyle = new DashStyle([4.0, 3.0], 0.0) };
}
