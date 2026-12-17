using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>Zeichnen des Racks: Schienen, Frontplatten, Regler, Buchsen, Kabel und Hinweise.</summary>
public sealed partial class RackCanvas
{
    /// <summary>Kabelfarben der Palette (Rot, Blau, Gelb, Grün, Violett, Orange, Türkis, Weiß).</summary>
    public static readonly Brush[] CableBrushes =
    [
        frozen("#e5484d"), frozen("#3d8bfd"), frozen("#d9a400"), frozen("#30a46c"),
        frozen("#8e6cef"), frozen("#e8833a"), frozen("#0e9f8e"), frozen("#e9ebef"),
    ];

    private static readonly Brush RackBackground = frozen("#0f1115");
    private static readonly Brush PanelBrush = frozenGradient("#30353e", "#272b33");
    private static readonly Pen PanelPen = frozenPen("#3b414c", 1.0);
    private static readonly Pen SelectedPen = frozenPen("#2f6feb", 2.0);
    private static readonly Brush RailBrush = frozenGradient("#5d6470", "#3b414c");
    private static readonly Brush RailHoleBrush = frozen("#1b1e24");
    private static readonly Brush TitleBrush = frozen("#e9ebef");
    private static readonly Brush LabelBrush = frozen("#c4c9d2");
    private static readonly Brush OutputLabelBrush = frozen("#1b1f27");
    private static readonly Brush NormalLabelBrush = frozen("#8fb4ff");
    private static readonly Brush OutputZoneBrush = frozen("#d6dae0");
    private static readonly Brush KnobBrush = frozenRadial("#59606c", "#2a2f37");
    private static readonly Pen KnobPen = frozenPen("#101318", 1.5);
    private static readonly Pen PointerPen = frozenPen("#f1f3f6", 2.0, PenLineCap.Round);
    private static readonly Brush JackOuterBrush = frozen("#b7bec9");
    private static readonly Brush JackRingBrush = frozen("#3a3f48");
    private static readonly Brush JackHoleBrush = frozen("#07080a");
    private static readonly Brush ButtonOffBrush = frozen("#3a404b");
    private static readonly Brush ButtonOnBrush = frozen("#2f6feb");
    private static readonly Brush StepOnBrush = frozen("#d9a400");
    private static readonly Pen StepPen = frozenPen("#14171c", 1.0);
    private static readonly Brush WhiteBrush = frozen("#ffffff");
    private static readonly Pen CableShadowPen = frozenPen("#73000000", 6.0, PenLineCap.Round);
    private static readonly Pen PlugPen = frozenPen("#101318", 1.5);
    private static readonly Pen GhostPen = frozenDashedPen("#2f6feb", 2.0);
    private static readonly Brush GhostBrush = frozen("#332f6feb");
    private static readonly Pen BlankPen = frozenDashedPen("#3a404b", 1.0);
    private static readonly Brush HintBackground = frozen("#ee1b1e24");
    private static readonly Pen HintPen = frozenPen("#2f343d", 1.0);
    private static readonly Brush DimBrush = frozen("#99101318");
    private static readonly Brush GlowBrush = frozen("#552f6feb");
    private static readonly Typeface LabelFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface BoldFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface TitleFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface MonoFace = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly Dictionary<(string Text, double Size, Typeface Face, Brush Brush), FormattedText> _textCache = [];

    /// <summary>Farbe des Signalpunkts an einer Buchse.</summary>
    public static Brush SignalBrush(RackSignalType signal) => signal switch
    {
        RackSignalType.Audio => SignalAudio,
        RackSignalType.Pitch => SignalPitch,
        RackSignalType.Gate => SignalGate,
        _ => SignalControl,
    };

    private static readonly Brush SignalAudio = frozen("#e8833a");
    private static readonly Brush SignalControl = frozen("#3d8bfd");
    private static readonly Brush SignalPitch = frozen("#30a46c");
    private static readonly Brush SignalGate = frozen("#d9a400");

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        RackEditorViewModel? editor = Editor;
        drawingContext.DrawRectangle(RackBackground, null, new Rect(RenderSize));
        if (editor is null)
        {
            return;
        }

        RackPatch patch = editor.Patch;
        drawingContext.PushTransform(new ScaleTransform(Zoom, Zoom));
        for (int rail = 0; rail <= RackPatch.RowCount; rail++)
        {
            drawRail(drawingContext, rail * (PanelHeight + RailHeight));
        }

        bool isCableDrag = _isDragging && _interaction is RackInteraction.CableFromOutput or RackInteraction.CableFromInput or RackInteraction.MovePlug;
        foreach (RackModuleState module in patch.Modules)
        {
            drawModule(drawingContext, editor, module, isCableDrag);
        }

        if (_ghost is { } ghost)
        {
            Rect ghostRect = new(ghost.Position * Hp, rowTop(ghost.Row), (ghost.Width * Hp) - 2.0, PanelHeight);
            drawingContext.DrawRoundedRectangle(GhostBrush, GhostPen, ghostRect, 3, 3);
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

    // Schiene zwischen den Reihen.
    private void drawRail(DrawingContext drawingContext, double top)
    {
        double width = RackWidth;
        drawingContext.DrawRoundedRectangle(RailBrush, null, new Rect(0, top, width, RailHeight), 2, 2);
        for (double x = 22.0; x < width - 4.0; x += Hp * 4.0)
        {
            drawingContext.DrawEllipse(RailHoleBrush, null, new Point(x, top + 5.0), 2.0, 2.0);
        }
    }

    // Eine Frontplatte mit allen Bedienelementen.
    private void drawModule(DrawingContext drawingContext, RackEditorViewModel editor, RackModuleState module, bool isCableDrag)
    {
        Rect panel = moduleRect(module);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
        CultureInfo culture = editor.Culture;
        if (descriptor is null)
        {
            drawingContext.DrawRoundedRectangle(null, BlankPen, panel, 3, 3);
            drawCentered(drawingContext, module.Type, 10.5, LabelFace, LabelBrush, new Point(panel.X + (panel.Width / 2.0), panel.Y + (PanelHeight / 2.0)));
            return;
        }

        bool isSelected = module.Id == _selectedModuleId;
        drawingContext.DrawRoundedRectangle(PanelBrush, isSelected ? SelectedPen : PanelPen, panel, 3, 3);
        drawCentered(drawingContext, descriptor.Name.ForCulture(culture).ToUpper(culture), 12.0, TitleFace, TitleBrush, new Point(panel.X + (panel.Width / 2.0), panel.Y + 22.0));
        if (descriptor.OutputZoneTop > 0.0 && descriptor.Outputs.Any(port => !port.IsHidden))
        {
            double left = panel.X + 4.0 + (descriptor.OutputZoneLeft * (panel.Width - 8.0));
            double top = descriptor.OutputZoneTop * Scale;
            drawingContext.DrawRoundedRectangle(OutputZoneBrush, null, new Rect(left, panel.Y + top, panel.Right - 4.0 - left, PanelHeight - top - 16.0), 4, 4);
        }

        RackModuleProcessor? processor = editor.Live?.FindProcessor(module.Id);
        if (descriptor.Display == RackDisplayKind.Scope)
        {
            drawScope(drawingContext, scopeRect(panel), module, descriptor, processor as RackScopeProcessor, culture, isLarge: false);
        }
        else if (descriptor.Display != RackDisplayKind.None)
        {
            drawLcd(drawingContext, new Rect(panel.X + 8.0, panel.Y + 46.0, panel.Width - 16.0, 62.0), editor, module, descriptor, processor);
        }

        if (module.Type == RackModuleCatalog.OutputType)
        {
            drawOutputLeds(drawingContext, panel, processor);
        }

        foreach (RackParameterDescriptor parameter in descriptor.Parameters)
        {
            if (parameter.Control != RackControlKind.Hidden)
            {
                drawParameter(drawingContext, panel, parameter, editor.ParameterValue(module, parameter), culture, isCurrentStep(processor, parameter));
            }
        }

        for (int index = 0; index < descriptor.Inputs.Count; index++)
        {
            RackPortDescriptor port = descriptor.Inputs[index];
            if (!port.IsHidden)
            {
                bool isPatched = editor.CableAt(module.Id, port.Name) is not null;
                drawPort(drawingContext, panel, port, isInput: true, culture, isPatched ? null : port.Normal?.Label.ForCulture(culture), 0f, dragHighlight(isCableDrag, isInput: true));
            }
        }

        for (int index = 0; index < descriptor.Outputs.Count; index++)
        {
            RackPortDescriptor port = descriptor.Outputs[index];
            if (!port.IsHidden)
            {
                float level = processor is not null && index < processor.OutputPeaks.Length ? processor.OutputPeaks[index] : 0f;
                drawPort(drawingContext, panel, port, isInput: false, culture, null, level, dragHighlight(isCableDrag, isInput: false));
            }
        }
    }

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

    // Laufender Schritt des Sequenzers: seine Gate-Taste leuchtet heller.
    private static bool isCurrentStep(RackModuleProcessor? processor, RackParameterDescriptor parameter)
        => processor is RackSequencerProcessor sequencer && parameter.Control == RackControlKind.Step
            && parameter.Name == "gate" + (sequencer.CurrentStep + 1).ToString(CultureInfo.InvariantCulture);

    // Ein Regler, Schalter, eine Auswahl oder ein Schritt.
    private void drawParameter(DrawingContext drawingContext, Rect panel, RackParameterDescriptor parameter, double value, CultureInfo culture, bool isCurrent)
    {
        Point center = new(panel.X + (parameter.X * panel.Width), panel.Y + (parameter.Y * Scale));
        switch (parameter.Control)
        {
            case RackControlKind.Knob or RackControlKind.SmallKnob:
                double radius = parameter.Control == RackControlKind.Knob ? 20.0 : 14.0;
                drawingContext.DrawEllipse(KnobBrush, KnobPen, center, radius - 0.75, radius - 0.75);
                double angle = (-135.0 + (parameter.ToNormalized(value) * 270.0) - 90.0) * Math.PI / 180.0;
                drawingContext.DrawLine(PointerPen, center, new Point(center.X + (Math.Cos(angle) * (radius - 4.0)), center.Y + (Math.Sin(angle) * (radius - 4.0))));
                drawCentered(drawingContext, parameter.Label.ForCulture(culture), 11.0, LabelFace, LabelBrush, new Point(center.X, center.Y + radius + 10.0));
                break;
            case RackControlKind.Switch:
                Rect switchRect = new(center.X - (buttonWidth(panel) / 2.0), center.Y - 10.0, buttonWidth(panel), 20.0);
                drawingContext.DrawRoundedRectangle(value >= 0.5 ? ButtonOnBrush : ButtonOffBrush, null, switchRect, 4, 4);
                drawCentered(drawingContext, parameter.Label.ForCulture(culture), 11.0, BoldFace, WhiteBrush, center);
                break;
            case RackControlKind.Choice:
                Rect choiceRect = new(center.X - (buttonWidth(panel) / 2.0), center.Y - 10.0, buttonWidth(panel), 20.0);
                drawingContext.DrawRoundedRectangle(ButtonOffBrush, null, choiceRect, 4, 4);
                drawCentered(drawingContext, parameter.FormatValue(value, culture), 11.0, BoldFace, WhiteBrush, center);
                break;
            case RackControlKind.Step:
                Brush stepBrush = value >= 0.5 ? StepOnBrush : ButtonOffBrush;
                Rect stepRect = new(center.X - 8.0, center.Y - 8.0, 16.0, 16.0);
                drawingContext.DrawRoundedRectangle(stepBrush, StepPen, stepRect, 3, 3);
                if (isCurrent)
                {
                    drawingContext.DrawRoundedRectangle(null, frozenPen("#ffffff", 1.5), new Rect(stepRect.X - 2, stepRect.Y - 2, 20, 20), 4, 4);
                }

                break;
        }
    }

    // Eine Buchse: Beschriftung, Buchse, Signalpunkt, Normalverbindung, LED am Ausgang.
    private void drawPort(DrawingContext drawingContext, Rect panel, RackPortDescriptor port, bool isInput, CultureInfo culture, string? normalLabel, float level, bool? highlight)
    {
        Point center = controlCenter(panel, port.X, port.Y);
        drawCentered(drawingContext, port.Label.ForCulture(culture), 11.0, isInput ? LabelFace : BoldFace, isInput ? LabelBrush : OutputLabelBrush, new Point(center.X, center.Y - 21.0));
        if (highlight == true)
        {
            drawingContext.DrawEllipse(GlowBrush, null, center, 14.0, 14.0);
        }

        drawingContext.DrawEllipse(JackOuterBrush, null, center, 9.0, 9.0);
        drawingContext.DrawEllipse(JackRingBrush, null, center, 6.0, 6.0);
        drawingContext.DrawEllipse(JackHoleBrush, null, center, 4.0, 4.0);
        drawingContext.DrawRoundedRectangle(SignalBrush(port.Signal), null, new Rect(center.X + 7.0, center.Y - 11.0, 6.0, 6.0), 3, 3);
        if (!string.IsNullOrEmpty(normalLabel))
        {
            drawCentered(drawingContext, normalLabel, 10.5, LabelFace, NormalLabelBrush, new Point(center.X, center.Y + 20.0));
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
            drawingContext.DrawEllipse(DimBrush, null, center, 10.0, 10.0);
        }
    }

    // Drei LEDs des Ausgangs: Signal (ab 1 V), kräftig (ab 5 V), nahe Vollaussteuerung (ab 9 V, gelb).
    private static void drawOutputLeds(DrawingContext drawingContext, Rect panel, RackModuleProcessor? processor)
    {
        double peak = processor is null ? 0.0 : Math.Max(processor.OutputPeaks[RackOutputProcessor.LeftMonitorOutput], processor.OutputPeaks[RackOutputProcessor.RightMonitorOutput]);
        (double X, double Threshold, string Color)[] leds = [(0.3, 1.0, "#30a46c"), (0.5, 5.0, "#30a46c"), (0.7, 9.0, "#f5a524")];
        foreach ((double x, double threshold, string color) in leds)
        {
            Point center = new(panel.X + (x * panel.Width), panel.Y + (104.0 * Scale));
            drawingContext.DrawEllipse(peak >= threshold ? frozen(color) : ButtonOffBrush, null, center, 3.0, 3.0);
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

    // Gestrichelte Normalverbindungen (ohne Kabel) von festen Modulen und Spannungen.
    private static void drawNormals(DrawingContext drawingContext, RackEditorViewModel editor)
    {
        Pen normalPen = frozenDashedPen("#8fb4ff", 1.6);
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

    // Hinweis neben der Maus.
    private void drawHint(DrawingContext drawingContext)
    {
        if (_hoverText.Length == 0 || _interaction != RackInteraction.None)
        {
            return;
        }

        FormattedText text = formatted(_hoverText, 11.0, LabelFace, TitleBrush);
        double x = Math.Min(_mousePoint.X + 14.0, RackWidth - text.Width - 12.0);
        double y = _mousePoint.Y + 18.0;
        drawingContext.DrawRoundedRectangle(HintBackground, HintPen, new Rect(x, y, text.Width + 12.0, text.Height + 6.0), 4, 4);
        drawingContext.DrawText(text, new Point(x + 6.0, y + 3.0));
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

    // ---- Pinsel ----

    private static SolidColorBrush frozen(string color)
    {
        SolidColorBrush brush = new((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush frozenGradient(string top, string bottom)
    {
        LinearGradientBrush brush = new((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90.0);
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush frozenRadial(string inner, string outer)
    {
        RadialGradientBrush brush = new((Color)ColorConverter.ConvertFromString(inner), (Color)ColorConverter.ConvertFromString(outer))
        {
            GradientOrigin = new Point(0.35, 0.3),
            Center = new Point(0.4, 0.35),
        };
        brush.Freeze();
        return brush;
    }

    private static Pen frozenPen(string color, double thickness, PenLineCap cap = PenLineCap.Flat)
    {
        Pen pen = new(frozen(color), thickness) { StartLineCap = cap, EndLineCap = cap };
        pen.Freeze();
        return pen;
    }

    private static Pen frozenDashedPen(string color, double thickness)
    {
        Pen pen = new(frozen(color), thickness) { DashStyle = new DashStyle([4.0, 3.0], 0.0) };
        pen.Freeze();
        return pen;
    }
}
