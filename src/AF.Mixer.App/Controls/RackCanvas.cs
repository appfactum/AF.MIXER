using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Das Rack von AF.Rack: zeichnet Reihen (Gruppenfelder), Module (Felder wie in den anderen Instrumenten), Regler wie
/// <see cref="RotaryKnob"/>, LCDs, Kabel und das Oszilloskop selbst und nimmt alle Bedienung entgegen – Regler drehen (Ziehen, Umschalt fein, Doppelklick Vorgabe, Mausrad),
/// Kabel ziehen (vom Ausgang immer ein neues, Stecker am Eingang umstecken oder abziehen), Module verschieben und aus
/// dem Browser ablegen, Kontextmenüs für Module, Kabel und freie Fläche. Alle Änderungen führt
/// <see cref="RackEditorViewModel"/> aus. Etwa 30-mal je Sekunde liest es LEDs, LCDs und Oszilloskop aus der Engine und
/// zeichnet nur neu, wenn sich etwas geändert hat.
/// </summary>
public sealed partial class RackCanvas : FrameworkElement
{
    /// <summary>Datenformat beim Ziehen eines Moduls aus dem Browser (Inhalt: Typname).</summary>
    public const string ModuleDragFormat = "AF.Rack.Module";

    // Frontplatten sind anderthalbmal so groß wie im Entwurf (Lage der Elemente wächst mit, ihre Größe kaum): mehr Platz
    // zwischen Reglern, Buchsen und Beschriftungen.
    private const double Scale = 1.5;
    private const double Hp = RackModuleCatalog.PixelsPerHp * Scale;
    private const double PanelHeight = RackModuleCatalog.PanelHeight * Scale;
    // Jede Reihe ist ein Gruppenfeld wie in den anderen Instrumenten (Innenabstand, kleiner Abstand zur nächsten Reihe);
    // die Module sind Felder darin mit 3 px Luft zu den Nachbarn.
    private const double RowPadding = 5.0;
    private const double RowGap = 6.0;
    private const double RackLeft = RowPadding;
    private const double ModuleGap = 3.0;
    private const double TitleHeight = 40.0;
    private const double RowPitch = PanelHeight + (2.0 * RowPadding) + RowGap;
    private const double PortRadius = 9.0;
    private const double DragThreshold = 3.0;

    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(RackEditorViewModel), typeof(RackCanvas), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, onEditorChanged));

    /// <summary>Sichtbarer Bereich (ohne Rollbalken): Das Rack füllt ihn und ist mindestens so groß wie seine Module.</summary>
    public static readonly DependencyProperty ViewportSizeProperty = DependencyProperty.Register(
        nameof(ViewportSize), typeof(Size), typeof(RackCanvas), new FrameworkPropertyMetadata(Size.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, onViewportChanged));

    private readonly DispatcherTimer _liveTimer;
    private readonly Dictionary<int, (string Text, long Tick)> _lastMoved = [];
    private RackInteraction _interaction = RackInteraction.None;
    private Point _pressPoint;
    private Point _mousePoint;
    private int _pressModuleId;
    private string _pressName = string.Empty;
    private double _pressNormalized;
    private bool _isDragging;
    private int _selectedModuleId;
    private int _enlargedScopeId;
    private (int Row, int Position, int Width)? _ghost;
    private string _hoverText = string.Empty;
    private long _liveSignature;
    private (int ModuleId, string Name) _focusedKnob;

    static RackCanvas()
    {
        FocusableProperty.OverrideMetadata(typeof(RackCanvas), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Legt das Rack an.</summary>
    public RackCanvas()
    {
        AllowDrop = true;
        ClipToBounds = true;
        _liveTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _liveTimer.Tick += (_, _) => refreshLive();
        Loaded += (_, _) => _liveTimer.Start();
        Unloaded += (_, _) => _liveTimer.Stop();
    }

    // Laufende Mausbedienung.
    private enum RackInteraction
    {
        None,
        Knob,
        CableFromOutput,
        CableFromInput,
        MovePlug,
        MoveModule,
    }

    /// <summary>Der Editor.</summary>
    public RackEditorViewModel? Editor
    {
        get => (RackEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Sichtbarer Bereich (ohne Rollbalken).</summary>
    public Size ViewportSize
    {
        get => (Size)GetValue(ViewportSizeProperty);
        set => SetValue(ViewportSizeProperty, value);
    }

    private double Zoom => Editor?.Zoom ?? 1.0;

    // Gezeichnete Breite in Rack-Koordinaten (ohne Zoom): sichtbarer Bereich oder bis zum äußersten Modul.
    private double RackWidth => RenderSize.Width > 0.0 ? RenderSize.Width / Zoom : RackPatch.DefaultRowWidthHp * Hp;

    private static double RackHeight => (RackPatch.RowCount * RowPitch) - RowGap;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        RackEditorViewModel? editor = Editor;
        int usedHp = editor is null || editor.Patch.Modules.Count == 0 ? 0
            : editor.Patch.Modules.Max(module => module.Position + (RackModuleCatalog.Find(module.Type)?.WidthHp ?? RackModuleCatalog.BlankWidthHp));
        Size viewport = ViewportSize.IsEmpty ? new Size(RackPatch.DefaultRowWidthHp * Hp * Zoom, RackHeight * Zoom) : ViewportSize;
        return new Size(Math.Max(viewport.Width, ((usedHp * Hp) + (2.0 * RackLeft)) * Zoom), Math.Max(viewport.Height, RackHeight * Zoom));
    }

    // Sichtbare Breite in HP an den Editor melden (neue Module kommen dorthin, wo man sie sieht).
    private void reportAvailableWidth()
    {
        if (Editor is { } editor && !ViewportSize.IsEmpty)
        {
            editor.AvailableWidthHp = (int)Math.Floor(((ViewportSize.Width / Zoom) - (2.0 * RackLeft)) / Hp);
        }
    }

    private static void onViewportChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args) => ((RackCanvas)owner).reportAvailableWidth();

    /// <summary>Oberkante einer Reihe.</summary>
    private static double rowTop(int row) => (row * RowPitch) + RowPadding;

    /// <summary>Reihe unter einer Höhe im Rack.</summary>
    private static int rowAt(double y) => Math.Clamp((int)Math.Floor(y / RowPitch), 0, RackPatch.RowCount - 1);

    /// <summary>Stelle eines Reglers oder einer Buchse auf der Leinwand (Film); Mitte des Moduls, wenn der Name fehlt.</summary>
    internal Point FilmPoint(int moduleId, string name)
    {
        RackModuleState? module = Editor?.Patch.Modules.FirstOrDefault(candidate => candidate.Id == moduleId);
        if (module is null || RackModuleCatalog.Find(module.Type) is not { } descriptor)
        {
            return new Point(ActualWidth / 2.0, ActualHeight / 2.0);
        }

        Rect panel = moduleRect(module);
        Point point = new(panel.X + (panel.Width / 2.0), panel.Y + (panel.Height / 2.0));
        if (descriptor.Parameters.FirstOrDefault(parameter => parameter.Name == name) is { } knob)
        {
            point = controlCenter(panel, knob.X, knob.Y);
        }
        else if (descriptor.Outputs.Concat(descriptor.Inputs).FirstOrDefault(port => port.Name == name) is { } port)
        {
            point = controlCenter(panel, port.X, port.Y);
        }

        return new Point(point.X * Zoom, point.Y * Zoom);
    }

    /// <summary>Fläche eines Moduls im Rack (ohne Zoom).</summary>
    private static Rect moduleRect(RackModuleState module)
    {
        int width = RackModuleCatalog.Find(module.Type)?.WidthHp ?? RackModuleCatalog.BlankWidthHp;
        return new Rect(RackLeft + (module.Position * Hp) + (ModuleGap / 2.0), rowTop(module.Row), (width * Hp) - ModuleGap, PanelHeight);
    }

    /// <summary>Mitte einer Buchse oder eines Reglers im Rack.</summary>
    private static Point controlCenter(Rect panel, double x, double y) => new(panel.X + 1.0 + (x * panel.Width), panel.Y + 1.0 + (y * Scale));

    // Editor gewechselt: Ereignisse umhängen.
    private static void onEditorChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
    {
        RackCanvas canvas = (RackCanvas)owner;
        if (args.OldValue is RackEditorViewModel oldEditor)
        {
            oldEditor.PatchChanged -= canvas.onPatchChanged;
            oldEditor.PropertyChanged -= canvas.onEditorPropertyChanged;
        }

        if (args.NewValue is RackEditorViewModel newEditor)
        {
            newEditor.PatchChanged += canvas.onPatchChanged;
            newEditor.PropertyChanged += canvas.onEditorPropertyChanged;
            canvas.reportAvailableWidth();
        }
    }

    private void onPatchChanged(object? sender, EventArgs args)
    {
        InvalidateMeasure();
        InvalidateVisual();
    }

    private void onEditorPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(RackEditorViewModel.Zoom))
        {
            InvalidateMeasure();
            reportAvailableWidth();
        }

        if (args.PropertyName is nameof(RackEditorViewModel.Zoom) or nameof(RackEditorViewModel.CableOpacity) or nameof(RackEditorViewModel.ShowNormals))
        {
            InvalidateVisual();
        }
    }

    // Liest LEDs, LCD-Werte und Oszilloskope; zeichnet nur neu, wenn sich etwas geändert hat.
    private void refreshLive()
    {
        RackEditorViewModel? editor = Editor;
        if (editor is null || !IsVisible)
        {
            return;
        }

        editor.RefreshLive();
        long signature = liveSignature(editor);
        if (signature != _liveSignature)
        {
            _liveSignature = signature;
            InvalidateVisual();
        }
    }

    // Prüfsumme aller live gezeigten Werte (grob gerundet), damit unveränderte Bilder nicht neu gezeichnet werden.
    private long liveSignature(RackEditorViewModel editor)
    {
        if (editor.Live is not { } live)
        {
            return 0;
        }

        long signature = 17;
        foreach (RackModuleState module in editor.Patch.Modules)
        {
            if (live.FindProcessor(module.Id) is not { } processor)
            {
                continue;
            }

            foreach (float peak in processor.OutputPeaks)
            {
                signature = (signature * 31) + (long)(peak * 8.0f);
            }

            signature = (signature * 31) + displaySignature(processor);
        }

        // Farbschema oder Akzentfarbe gewechselt: neu zeichnen.
        signature = (signature * 31) + (TryFindResource("Brush.Accent")?.GetHashCode() ?? 0) + (TryFindResource("Brush.Surface.Panel")?.GetHashCode() ?? 0) + (DisplayScope.IsLight ? 1 : 0);
        long now = global::AF.Mixer.ViewModels.Film.FilmClock.Now;
        foreach (KeyValuePair<int, (string Text, long Tick)> entry in _lastMoved)
        {
            signature = (signature * 31) + (now - entry.Value.Tick < 2_000 ? 1 : 0);
        }

        return signature;
    }

    // Anteil einer Anzeige an der Prüfsumme.
    private static long displaySignature(RackModuleProcessor processor) => processor switch
    {
        RackScopeProcessor scope => scope.WriteCount / 512,
        RackMidiProcessor midi => midi.CurrentNote,
        RackVcoProcessor vco => (long)(vco.CurrentFrequencyHz * 10.0),
        RackFilterProcessor filter => (long)(Math.Log2(Math.Max(1.0, filter.CurrentCutoffHz)) * 50.0),
        RackEnvelopeProcessor envelope => (long)(envelope.CurrentLevel * 100.0),
        RackLfoProcessor lfo => (long)(lfo.CurrentPhase * 40.0),
        RackFunctionProcessor function => (long)(function.CurrentLevel * 100.0),
        RackMixerProcessor mixer => (long)((mixer.InputPeak(0) + (mixer.InputPeak(1) * 3) + (mixer.InputPeak(2) * 7) + (mixer.InputPeak(3) * 11)) * 4.0),
        RackSequencerProcessor sequencer => sequencer.CurrentStep,
        RackMatrixSequencerProcessor matrix => (matrix.CurrentRow * 32) + matrix.CurrentStep,
        RackQuantizerProcessor quantizer => quantizer.CurrentSemitone,
        RackClockProcessor clock => (long)clock.Tempo,
        RackDelayProcessor delay => (long)delay.CurrentTimeMilliseconds,
        RackCompressorProcessor compressor => (long)(compressor.CurrentReductionDecibels * 4.0) + ((long)Math.Max(-60.0, compressor.CurrentInputDecibels) * 1_000),
        _ => 0,
    };

    // ---- Treffer ----

    // Ein getroffenes Element.
    private readonly record struct RackHit(RackHitKind Kind, RackModuleState? Module, RackModuleDescriptor? Descriptor, RackParameterDescriptor? Parameter, RackPortDescriptor? Port, RackCable? Cable);

    // Art eines Treffers.
    private enum RackHitKind
    {
        Empty,
        Module,
        Title,
        Parameter,
        Input,
        Output,
        Cable,
        Scope,
    }

    // Sucht, was unter einem Punkt (Rack-Koordinaten) liegt: Kabelstecker und Buchsen vor Reglern vor Kabeln vor Modulen.
    private RackHit hitTest(Point point)
    {
        RackEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return default;
        }

        RackModuleState? panelModule = null;
        RackModuleDescriptor? panelDescriptor = null;
        foreach (RackModuleState module in editor.Patch.Modules)
        {
            Rect panel = moduleRect(module);
            RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
            if (descriptor is null)
            {
                if (panel.Contains(point))
                {
                    panelModule = module;
                    panelDescriptor = null;
                }

                continue;
            }

            foreach (RackPortDescriptor port in descriptor.Inputs.Where(port => !port.IsHidden))
            {
                if ((controlCenter(panel, port.X, port.Y) - point).Length <= PortRadius + 2.0)
                {
                    return new RackHit(RackHitKind.Input, module, descriptor, null, port, editor.CableAt(module.Id, port.Name));
                }
            }

            foreach (RackPortDescriptor port in descriptor.Outputs.Where(port => !port.IsHidden))
            {
                if ((controlCenter(panel, port.X, port.Y) - point).Length <= PortRadius + 2.0)
                {
                    return new RackHit(RackHitKind.Output, module, descriptor, null, port, null);
                }
            }

            if (!panel.Contains(point))
            {
                continue;
            }

            foreach (RackParameterDescriptor parameter in descriptor.Parameters)
            {
                if (parameter.Control != RackControlKind.Hidden && controlBounds(panel, parameter).Contains(point))
                {
                    // Ansichten (Matrix-Sequenzer) treffen den Regler der bearbeiteten Reihe.
                    return new RackHit(RackHitKind.Parameter, module, descriptor, effectiveParameter(editor, module, descriptor, parameter), null, null);
                }
            }

            panelModule = module;
            panelDescriptor = descriptor;
        }

        RackCable? cable = cableAt(editor, point);
        if (cable is not null)
        {
            return new RackHit(RackHitKind.Cable, editor.Patch.FindModule(cable.ToModule), null, null, null, cable);
        }

        if (panelModule is not null)
        {
            Rect panel = moduleRect(panelModule);
            if (panelDescriptor?.Display == RackDisplayKind.Scope && scopeRect(panel).Contains(point))
            {
                return new RackHit(RackHitKind.Scope, panelModule, panelDescriptor, null, null, null);
            }

            return new RackHit(point.Y - panel.Y <= TitleHeight ? RackHitKind.Title : RackHitKind.Module, panelModule, panelDescriptor, null, null, null);
        }

        return default;
    }

    // Klickfläche eines Reglers.
    private static Rect controlBounds(Rect panel, RackParameterDescriptor parameter)
    {
        Point center = new(panel.X + (parameter.X * panel.Width), panel.Y + (parameter.Y * Scale));
        return parameter.Control switch
        {
            RackControlKind.Knob => new Rect(center.X - 22, center.Y - 22, 44, 44),
            RackControlKind.SmallKnob => new Rect(center.X - 16, center.Y - 16, 32, 32),
            RackControlKind.Step => new Rect(center.X - 10, center.Y - 10, 20, 20),
            RackControlKind.Segment => new Rect(center.X - (segmentCount(parameter) * segmentWidth(parameter) / 2.0), center.Y - 11, segmentCount(parameter) * segmentWidth(parameter), 22),
            _ => new Rect(center.X - (buttonWidth(panel, parameter) / 2.0), center.Y - 11, buttonWidth(panel, parameter), 22),
        };
    }

    // Breite einer Taste: eigene Breite des Reglers, sonst schmal in schmalen Modulen.
    private static double buttonWidth(Rect panel, RackParameterDescriptor parameter)
        => parameter.ButtonWidth > 0.0 ? parameter.ButtonWidth * Scale : panel.Width < 130.0 ? 46.0 : 54.0;

    // Breite einer Taste in einer Tastenreihe (Segment).
    private static double segmentWidth(RackParameterDescriptor parameter) => (parameter.ButtonWidth > 0.0 ? parameter.ButtonWidth : 24.0) * Scale;

    // Zahl der Tasten einer Tastenreihe.
    private static int segmentCount(RackParameterDescriptor parameter) => Math.Max(1, parameter.Choices.Count);

    // Taste einer Tastenreihe unter einem Punkt.
    private static int segmentAt(RackModuleState module, RackParameterDescriptor parameter, Point point)
    {
        Rect bounds = controlBounds(moduleRect(module), parameter);
        return Math.Clamp((int)Math.Floor((point.X - bounds.X) / segmentWidth(parameter)), 0, segmentCount(parameter) - 1);
    }

    // Bearbeitete Reihe eines Moduls mit Reihen: bei „Folgen“ die spielende, sonst die gewählte.
    private static int viewRow(RackEditorViewModel editor, RackModuleState module, RackModuleDescriptor descriptor)
    {
        if (descriptor.ViewRowParameter is not { } rowName)
        {
            return 0;
        }

        if (descriptor.ViewFollowParameter is { } followName && module.GetParameter(followName, 0.0) >= 0.5
            && editor.Live?.FindProcessor(module.Id) is IRackRowSource rowSource)
        {
            return rowSource.CurrentRow;
        }

        return (int)module.GetParameter(rowName, 0.0);
    }

    // Regler hinter einem Bedienelement: Ansichten zeigen und stellen den Regler der bearbeiteten Reihe.
    private static RackParameterDescriptor effectiveParameter(RackEditorViewModel editor, RackModuleState module, RackModuleDescriptor descriptor, RackParameterDescriptor parameter)
        => parameter.IsView ? descriptor.ResolveView(parameter, viewRow(editor, module, descriptor)) : parameter;

    // Bildschirm des Oszilloskops.
    private static Rect scopeRect(Rect panel) => new(panel.X + (panel.Width / 2.0) - 84.0, panel.Y + 52.0, 168.0, 160.0);

    // Kabel nahe dem Punkt (abgetastete Kurve).
    private static RackCable? cableAt(RackEditorViewModel editor, Point point)
    {
        for (int index = editor.Patch.Cables.Count - 1; index >= 0; index--)
        {
            RackCable cable = editor.Patch.Cables[index];
            if (cableEnds(editor, cable) is not { } ends)
            {
                continue;
            }

            (Point start, Point first, Point second, Point end) = bezier(ends.From, ends.To);
            for (int step = 0; step <= 32; step++)
            {
                double t = step / 32.0;
                double inverse = 1.0 - t;
                Point sample = new(
                    (inverse * inverse * inverse * start.X) + (3 * inverse * inverse * t * first.X) + (3 * inverse * t * t * second.X) + (t * t * t * end.X),
                    (inverse * inverse * inverse * start.Y) + (3 * inverse * inverse * t * first.Y) + (3 * inverse * t * t * second.Y) + (t * t * t * end.Y));
                if ((sample - point).Length <= 5.0)
                {
                    return cable;
                }
            }
        }

        return null;
    }

    // Endpunkte eines Kabels (null, wenn eine Buchse fehlt).
    private static (Point From, Point To)? cableEnds(RackEditorViewModel editor, RackCable cable)
    {
        RackModuleState? source = editor.Patch.FindModule(cable.FromModule);
        RackModuleState? target = editor.Patch.FindModule(cable.ToModule);
        if (source is null || target is null)
        {
            return null;
        }

        Point? from = portPoint(source, cable.FromPort, isInput: false);
        Point? to = portPoint(target, cable.ToPort, isInput: true);
        return from is { } fromPoint && to is { } toPoint ? (fromPoint, toPoint) : null;
    }

    // Mitte einer Buchse (unbekannte Module: Mitte der Leerplatte).
    private static Point? portPoint(RackModuleState module, string portName, bool isInput)
    {
        Rect panel = moduleRect(module);
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
        if (descriptor is null)
        {
            return new Point(panel.X + (panel.Width / 2.0), panel.Y + (PanelHeight / 2.0));
        }

        RackPortDescriptor? port = isInput
            ? descriptor.Inputs.FirstOrDefault(candidate => candidate.Name == portName)
            : descriptor.Outputs.FirstOrDefault(candidate => candidate.Name == portName);
        return port is null || port.IsHidden ? null : controlCenter(panel, port.X, port.Y);
    }

    // Kurve eines Kabels: hängt je nach Länge durch.
    private static (Point Start, Point First, Point Second, Point End) bezier(Point from, Point to)
    {
        double distance = (to - from).Length;
        double sag = 28.0 + (distance * 0.22);
        return (from, new Point(from.X, from.Y + sag), new Point(to.X, to.Y + sag), to);
    }

    // ---- Maus ----

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        RackEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        Point point = toRack(e.GetPosition(this));
        if (_enlargedScopeId != 0)
        {
            _enlargedScopeId = 0;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        RackHit hit = hitTest(point);
        _pressPoint = point;
        _mousePoint = point;
        _isDragging = false;
        _pressModuleId = hit.Module?.Id ?? 0;
        if (hit.Module is not null)
        {
            _selectedModuleId = hit.Module.Id;
        }

        switch (hit.Kind)
        {
            case RackHitKind.Parameter when hit.Parameter is { } parameter && hit.Module is { } module:
                handleParameterPress(editor, module, parameter, e.ClickCount, point);
                break;
            case RackHitKind.Output when hit.Port is { } output:
                _interaction = RackInteraction.CableFromOutput;
                _pressName = output.Name;
                break;
            case RackHitKind.Input when hit.Port is { } input:
                _interaction = hit.Cable is null ? RackInteraction.CableFromInput : RackInteraction.MovePlug;
                _pressName = input.Name;
                break;
            case RackHitKind.Scope when e.ClickCount == 2 && hit.Module is { } scopeModule:
                _enlargedScopeId = scopeModule.Id;
                break;
            case RackHitKind.Title or RackHitKind.Module when hit.Module is not null:
                _interaction = RackInteraction.MoveModule;
                break;
        }

        if (_interaction != RackInteraction.None)
        {
            CaptureMouse();
        }

        InvalidateVisual();
        e.Handled = true;
    }

    // Regler: Schalter und Auswahl wirken beim Klick, Drehregler beim Ziehen; Doppelklick setzt die Vorgabe.
    private void handleParameterPress(RackEditorViewModel editor, RackModuleState module, RackParameterDescriptor parameter, int clickCount, Point point)
    {
        double value = editor.ParameterValue(module, parameter);
        switch (parameter.Control)
        {
            case RackControlKind.Segment:
                int segment = segmentAt(module, parameter, point);
                if (RackModuleCatalog.Find(module.Type)?.ViewRowParameter == parameter.Name)
                {
                    // Reihe wählen: „Folgen“ geht aus, damit die Wahl stehen bleibt.
                    editor.SelectViewRow(module.Id, segment);
                    InvalidateVisual();
                }
                else
                {
                    setParameter(editor, module, parameter, segment);
                }

                return;
            case RackControlKind.Switch or RackControlKind.Step:
                setParameter(editor, module, parameter, value >= 0.5 ? 0.0 : 1.0);
                return;
            case RackControlKind.Choice:
                double next = value + 1.0 > parameter.Maximum ? parameter.Minimum : value + 1.0;
                setParameter(editor, module, parameter, next);
                return;
        }

        if (clickCount == 2)
        {
            setParameter(editor, module, parameter, parameter.Default);
            return;
        }

        _interaction = RackInteraction.Knob;
        _pressName = parameter.Name;
        _focusedKnob = (module.Id, parameter.Name);
        _pressNormalized = parameter.ToNormalized(value);
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        RackEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        Point point = toRack(e.GetPosition(this));
        _mousePoint = point;
        if (_interaction == RackInteraction.None)
        {
            updateHover(editor, point);
            return;
        }

        if (!_isDragging && (point - _pressPoint).Length < DragThreshold)
        {
            return;
        }

        _isDragging = true;
        if (_interaction == RackInteraction.Knob && editor.Patch.FindModule(_pressModuleId) is { } module
            && RackModuleCatalog.Find(module.Type) is { } descriptor && descriptor.FindParameter(_pressName) is int index and >= 0)
        {
            RackParameterDescriptor parameter = descriptor.Parameters[index];
            // Wie RotaryKnob: 180 Pixel für den ganzen Weg, mit Umschalt fünfmal feiner.
            double sensitivity = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 900.0 : 180.0;
            double normalized = Math.Clamp(_pressNormalized - ((point.Y - _pressPoint.Y) / sensitivity), 0.0, 1.0);
            setParameter(editor, module, parameter, parameter.FromNormalized(normalized));
        }
        else if (_interaction == RackInteraction.MoveModule)
        {
            updateGhost(editor, point, editor.Patch.FindModule(_pressModuleId));
        }

        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        RackEditorViewModel? editor = Editor;
        RackInteraction interaction = _interaction;
        _interaction = RackInteraction.None;
        ReleaseMouseCapture();
        if (editor is null)
        {
            return;
        }

        Point point = toRack(e.GetPosition(this));
        RackHit hit = hitTest(point);
        switch (interaction)
        {
            case RackInteraction.CableFromOutput when hit.Kind == RackHitKind.Input && hit.Module is { } target && hit.Port is { } input:
                editor.Connect(_pressModuleId, _pressName, target.Id, input.Name);
                break;
            case RackInteraction.CableFromInput when hit.Kind == RackHitKind.Output && hit.Module is { } source && hit.Port is { } output:
                editor.Connect(source.Id, output.Name, _pressModuleId, _pressName);
                break;
            case RackInteraction.MovePlug when _isDragging:
                if (hit.Kind == RackHitKind.Input && hit.Module is { } newTarget && hit.Port is { } newInput)
                {
                    editor.MoveCable(_pressModuleId, _pressName, newTarget.Id, newInput.Name);
                }
                else
                {
                    editor.Disconnect(_pressModuleId, _pressName);
                }

                break;
            case RackInteraction.MoveModule when _isDragging && _ghost is { } ghost:
                editor.MoveModule(_pressModuleId, ghost.Row, ghost.Position);
                break;
        }

        _ghost = null;
        _isDragging = false;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        RackEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        RackHit hit = hitTest(toRack(e.GetPosition(this)));
        if (hit.Kind != RackHitKind.Parameter || hit.Parameter is not { } parameter || hit.Module is not { } module
            || parameter.Control is not (RackControlKind.Knob or RackControlKind.SmallKnob))
        {
            base.OnMouseWheel(e);
            return;
        }

        double value = editor.ParameterValue(module, parameter);
        double steps = e.Delta / 120.0;
        double next = parameter.IsInteger
            ? value + steps
            : parameter.FromNormalized(parameter.ToNormalized(value) + (steps * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.002 : 0.01)));
        setParameter(editor, module, parameter, next);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseRightButtonUp(e);
        RackEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        Point point = toRack(e.GetPosition(this));
        RackHit hit = hitTest(point);
        ContextMenu menu = hit.Kind switch
        {
            RackHitKind.Cable when hit.Cable is { } cable => cableMenu(editor, cable),
            RackHitKind.Input when hit.Cable is { } plugged => cableMenu(editor, plugged),
            RackHitKind.Parameter when hit.Parameter is { Control: RackControlKind.Segment } segmentParameter && hit.Module is { } rowModule
                && hit.Descriptor?.ViewRowParameter == segmentParameter.Name => rowMenu(editor, rowModule, segmentAt(rowModule, segmentParameter, point)),
            RackHitKind.Empty => addMenu(editor, point),
            _ when hit.Module is { } module => moduleMenu(editor, module),
            _ => addMenu(editor, point),
        };
        menu.PlacementTarget = this;
        menu.IsOpen = true;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverText.Length > 0)
        {
            _hoverText = string.Empty;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        RackEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        // Pfeiltasten stellen den zuletzt angefassten Regler (wie RotaryKnob: 1 % je Schritt, ganze Zahlen um 1).
        double direction = e.Key switch
        {
            Key.Up or Key.Right => 1.0,
            Key.Down or Key.Left => -1.0,
            _ => 0.0,
        };
        if (direction != 0.0 && editor.Patch.FindModule(_focusedKnob.ModuleId) is { } knobModule
            && RackModuleCatalog.Find(knobModule.Type) is { } knobDescriptor && knobDescriptor.FindParameter(_focusedKnob.Name ?? string.Empty) is int knobIndex and >= 0)
        {
            RackParameterDescriptor parameter = knobDescriptor.Parameters[knobIndex];
            double value = editor.ParameterValue(knobModule, parameter);
            setParameter(editor, knobModule, parameter, parameter.IsInteger ? value + direction : parameter.FromNormalized(parameter.ToNormalized(value) + (direction * 0.01)));
            e.Handled = true;
            return;
        }

        if (_selectedModuleId == 0)
        {
            return;
        }

        if (e.Key == Key.Delete)
        {
            editor.RemoveModule(_selectedModuleId);
            _selectedModuleId = 0;
            e.Handled = true;
        }
        else if (e.Key == Key.D && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            _selectedModuleId = editor.DuplicateModule(_selectedModuleId) ?? _selectedModuleId;
            e.Handled = true;
        }
    }

    // ---- Ablegen aus dem Browser ----

    /// <inheritdoc />
    protected override void OnDragOver(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnDragOver(e);
        RackEditorViewModel? editor = Editor;
        if (editor is null || e.Data.GetData(ModuleDragFormat) is not string type || RackModuleCatalog.Find(type) is not { } descriptor)
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        RackModuleState probe = new() { Type = descriptor.Type, Id = -1 };
        updateGhost(editor, toRack(e.GetPosition(this)), probe);
        e.Effects = _ghost is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        _ghost = null;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnDrop(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnDrop(e);
        if (Editor is { } editor && e.Data.GetData(ModuleDragFormat) is string type && _ghost is { } ghost)
        {
            _selectedModuleId = editor.AddModule(type, ghost.Row, ghost.Position) ?? _selectedModuleId;
            e.Handled = true;
        }

        _ghost = null;
        InvalidateVisual();
    }

    // Platz für ein gezogenes Modul: Reihe unter der Maus, HP-Raster, mittig unter dem Zeiger.
    private void updateGhost(RackEditorViewModel editor, Point point, RackModuleState? module)
    {
        if (module is null)
        {
            _ghost = null;
            return;
        }

        int width = RackModuleCatalog.Find(module.Type)?.WidthHp ?? RackModuleCatalog.BlankWidthHp;
        int row = rowAt(point.Y);
        double grabOffset = module.Id > 0 && _interaction == RackInteraction.MoveModule ? _pressPoint.X - moduleRect(module).X : width * Hp / 2.0;
        int rowWidth = editor.RowWidthHp;
        int position = Math.Clamp((int)Math.Round((point.X - RackLeft - grabOffset) / Hp), 0, Math.Max(0, rowWidth - width));
        RackPatch probe = editor.Patch.Clone();
        RackModuleState? target = probe.FindModule(module.Id);
        if (target is null)
        {
            target = module.Clone();
            target.Id = probe.NextModuleId();
            probe.Modules.Add(target);
        }

        _ghost = RackEditorViewModel.TryPlace(probe, target, row, position, rowWidth) ? (target.Row, target.Position, width) : null;
    }

    // ---- Menüs ----

    // Kabel: Farben und Abziehen.
    private ContextMenu cableMenu(RackEditorViewModel editor, RackCable cable)
    {
        ContextMenu menu = new();
        string[] names = ["Rack_ColorRed", "Rack_ColorBlue", "Rack_ColorYellow", "Rack_ColorGreen", "Rack_ColorViolet", "Rack_ColorOrange", "Rack_ColorTeal", "Rack_ColorWhite"];
        for (int color = 0; color < names.Length; color++)
        {
            int chosen = color;
            MenuItem item = new()
            {
                Header = editor.Text(names[color]),
                IsCheckable = true,
                IsChecked = cable.Color == color,
                Icon = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = CableBrushes[color] },
            };
            item.Click += (_, _) => editor.SetCableColor(cable.ToModule, cable.ToPort, chosen);
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        MenuItem remove = new() { Header = editor.Text("Rack_RemoveCable") };
        remove.Click += (_, _) => editor.Disconnect(cable.ToModule, cable.ToPort);
        menu.Items.Add(remove);
        return menu;
    }

    // Modul: Zurücksetzen, Verdoppeln, Löschen, Hilfe.
    private ContextMenu moduleMenu(RackEditorViewModel editor, RackModuleState module)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
        ContextMenu menu = new();
        MenuItem reset = new() { Header = editor.Text("Rack_ResetModule"), IsEnabled = descriptor is not null };
        reset.Click += (_, _) => editor.ResetModule(module.Id);
        MenuItem duplicate = new() { Header = editor.Text("Rack_DuplicateModule"), InputGestureText = "Strg+D", IsEnabled = descriptor is { IsFixed: false, IsSingleton: false } };
        duplicate.Click += (_, _) => editor.DuplicateModule(module.Id);
        MenuItem remove = new() { Header = editor.Text("Rack_RemoveModule"), InputGestureText = "Entf", IsEnabled = descriptor?.IsFixed != true };
        remove.Click += (_, _) => editor.RemoveModule(module.Id);
        menu.Items.Add(reset);
        menu.Items.Add(duplicate);
        menu.Items.Add(remove);
        if (descriptor is not null)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = descriptor.Description.ForCulture(editor.Culture), IsEnabled = false });
        }

        return menu;
    }

    // Reihe eines Matrix-Sequenzers: kopieren, einfügen, leeren.
    private static ContextMenu rowMenu(RackEditorViewModel editor, RackModuleState module, int row)
    {
        string letter = RackMatrixSequencerProcessor.RowLetter(row);
        ContextMenu menu = new();
        MenuItem copy = new() { Header = string.Format(editor.Culture, editor.Text("Rack_CopyRow"), letter) };
        copy.Click += (_, _) => editor.CopyRow(module.Id, row);
        MenuItem paste = new() { Header = string.Format(editor.Culture, editor.Text("Rack_PasteRow"), letter), IsEnabled = RackEditorViewModel.CanPasteRow };
        paste.Click += (_, _) => editor.PasteRow(module.Id, row);
        MenuItem clear = new() { Header = string.Format(editor.Culture, editor.Text("Rack_ClearRow"), letter) };
        clear.Click += (_, _) => editor.ClearRow(module.Id, row);
        menu.Items.Add(copy);
        menu.Items.Add(paste);
        menu.Items.Add(clear);
        return menu;
    }

    // Freie Fläche: Module nach Gruppen einsetzen (an dieser Stelle).
    private ContextMenu addMenu(RackEditorViewModel editor, Point point)
    {
        int row = rowAt(point.Y);
        int position = Math.Clamp((int)Math.Floor((point.X - RackLeft) / Hp), 0, Math.Max(0, editor.RowWidthHp - 1));
        ContextMenu menu = new();
        foreach (RackBrowserGroupViewModel group in editor.BrowserGroups)
        {
            MenuItem groupItem = new() { Header = group.Title };
            foreach (RackBrowserItemViewModel entry in group.Items)
            {
                MenuItem item = new() { Header = entry.Name, InputGestureText = entry.WidthText };
                item.Click += (_, _) => _selectedModuleId = editor.AddModule(entry.Type, row, position) ?? _selectedModuleId;
                groupItem.Items.Add(item);
            }

            menu.Items.Add(groupItem);
        }

        return menu;
    }

    // ---- Hilfen ----

    // Mausposition → Rack-Koordinaten (ohne Zoom).
    private Point toRack(Point point) => new(point.X / Zoom, point.Y / Zoom);

    // Stellt einen Regler und merkt ihn für das LCD („zuletzt bewegt“).
    private void setParameter(RackEditorViewModel editor, RackModuleState module, RackParameterDescriptor parameter, double value)
    {
        double clamped = parameter.Clamp(value);
        editor.SetParameter(module.Id, parameter.Name, clamped);
        _lastMoved[module.Id] = (parameter.Label.ForCulture(editor.Culture) + " " + parameter.FormatValue(clamped, editor.Culture), global::AF.Mixer.ViewModels.Film.FilmClock.Now);
        InvalidateVisual();
    }

    // Hinweis unter der Maus: Regler mit Wert, Buchse mit Signal und Verbindung, Kabel mit Spannung.
    private void updateHover(RackEditorViewModel editor, Point point)
    {
        RackHit hit = hitTest(point);
        CultureInfo culture = editor.Culture;
        string text = hit.Kind switch
        {
            RackHitKind.Parameter when hit.Parameter is { } parameter && hit.Module is { } module
                => parameter.Label.ForCulture(culture) + ": " + parameter.FormatValue(editor.ParameterValue(module, parameter), culture),
            RackHitKind.Input or RackHitKind.Output when hit.Port is { } port && hit.Module is { } module
                => portHint(editor, module, port, hit.Kind == RackHitKind.Input),
            RackHitKind.Cable when hit.Cable is { } cable => cableHint(editor, cable),
            _ => string.Empty,
        };
        if (text != _hoverText)
        {
            _hoverText = text;
            InvalidateVisual();
        }
        else if (text.Length > 0)
        {
            InvalidateVisual();
        }
    }

    // Hinweis zu einer Buchse.
    private static string portHint(RackEditorViewModel editor, RackModuleState module, RackPortDescriptor port, bool isInput)
    {
        CultureInfo culture = editor.Culture;
        string signal = editor.Text("Rack_Signal_" + port.Signal.ToString());
        string direction = editor.Text(isInput ? "Rack_Input" : "Rack_Output");
        string text = port.Label.ForCulture(culture) + " · " + direction + " · " + signal;
        if (isInput && editor.CableAt(module.Id, port.Name) is { } cable && editor.Patch.FindModule(cable.FromModule) is { } source)
        {
            text += " · ← " + moduleName(source, culture);
        }
        else if (isInput && port.Normal is { } normal)
        {
            text += " · " + editor.Text("Rack_Normal") + " " + normal.Label.ForCulture(culture);
        }

        return text;
    }

    // Hinweis zu einem Kabel: von → nach mit der aktuellen Spannung.
    private static string cableHint(RackEditorViewModel editor, RackCable cable)
    {
        CultureInfo culture = editor.Culture;
        RackModuleState? source = editor.Patch.FindModule(cable.FromModule);
        RackModuleState? target = editor.Patch.FindModule(cable.ToModule);
        if (source is null || target is null)
        {
            return string.Empty;
        }

        string text = moduleName(source, culture) + " " + portLabel(source, cable.FromPort, false, culture) + " → " + moduleName(target, culture) + " " + portLabel(target, cable.ToPort, true, culture);
        if (editor.Live?.FindProcessor(cable.FromModule) is { } processor && processor.Descriptor.FindOutput(cable.FromPort) is int index and >= 0)
        {
            text += " · " + processor.Outputs[index][0].ToString("+0.00;−0.00;0.00", culture) + " V";
        }

        return text;
    }

    // Name eines Moduls.
    private static string moduleName(RackModuleState module, CultureInfo culture) => RackModuleCatalog.Find(module.Type)?.Name.ForCulture(culture) ?? module.Type;

    // Beschriftung einer Buchse.
    private static string portLabel(RackModuleState module, string portName, bool isInput, CultureInfo culture)
    {
        RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
        RackPortDescriptor? port = descriptor is null ? null
            : isInput ? descriptor.Inputs.FirstOrDefault(candidate => candidate.Name == portName)
            : descriptor.Outputs.FirstOrDefault(candidate => candidate.Name == portName);
        return port?.Label.ForCulture(culture) ?? portName;
    }
}
