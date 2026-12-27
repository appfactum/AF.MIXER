using System.Globalization;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Farbe eines Elements im Bild einer Effektkarte; die Ansicht setzt sie in die Tokens des Themes um.</summary>
public enum DisplayInk
{
    /// <summary>Rasterlinien (lane-line).</summary>
    Grid,

    /// <summary>Hauptkurve (accent-text).</summary>
    Curve,

    /// <summary>Fläche unter der Hauptkurve (accent).</summary>
    Fill,

    /// <summary>Weiche Fläche (accent-soft), z. B. das Spektrum hinter dem EQ.</summary>
    FillSoft,

    /// <summary>Akzent (Schwellen-Linien, Abspielmarke).</summary>
    Accent,

    /// <summary>Eingang, Bezugslinien, Beschriftungen (text-secondary).</summary>
    Secondary,

    /// <summary>Text und Live-Punkt (text-primary).</summary>
    Primary,

    /// <summary>Pegelreduktion als Fläche oder Linie (status-warn).</summary>
    Reduction,

    /// <summary>Pegelreduktion als Zahl (status-warn-text).</summary>
    ReductionText,

    /// <summary>Bewegung durch einen LFO (modulation).</summary>
    Modulation,

    /// <summary>Bewegung als Linie oder Zahl (modulation-text).</summary>
    ModulationText,

    /// <summary>Gestimmt, im grünen Bereich (status-ok).</summary>
    Good,

    /// <summary>Gestimmt als Schrift (status-ok-text).</summary>
    GoodText,

    /// <summary>Zweite Reihe (track-teal).</summary>
    Teal,

    /// <summary>Dritte Reihe (track-amber).</summary>
    Amber,

    /// <summary>Rahmen und Skalen (border).</summary>
    Border,

    /// <summary>Hinterlegung (surface-panel).</summary>
    Panel,
}

/// <summary>Art einer Form im Bild.</summary>
public enum DisplayShapeKind
{
    /// <summary>Linienzug durch die Punkte.</summary>
    Line,

    /// <summary>Fläche zwischen Linienzug und <see cref="DisplayShape.BaseY"/>.</summary>
    Area,

    /// <summary>Rechteck von Punkt 0 (oben links) bis Punkt 1 (unten rechts).</summary>
    Rectangle,

    /// <summary>Punkt mit <see cref="DisplayShape.Thickness"/> als Radius in px.</summary>
    Dot,

    /// <summary>Geschlossene Fläche durch die Punkte (Dreieck, Zeiger).</summary>
    Polygon,
}

/// <summary>Ausrichtung einer Beschriftung an ihrem Punkt.</summary>
public enum DisplayAnchor
{
    /// <summary>Text beginnt am Punkt.</summary>
    Start,

    /// <summary>Text mittig über dem Punkt.</summary>
    Middle,

    /// <summary>Text endet am Punkt.</summary>
    End,
}

/// <summary>In welche Richtung sich ein Griff ziehen lässt.</summary>
public enum DisplayDragAxes
{
    /// <summary>Waagerecht.</summary>
    Horizontal,

    /// <summary>Senkrecht.</summary>
    Vertical,

    /// <summary>In beide Richtungen.</summary>
    Both,
}

/// <summary>Punkt in normierten Koordinaten (0…1; Y = 0 oben).</summary>
/// <param name="X">Waagerecht, 0 links.</param>
/// <param name="Y">Senkrecht, 0 oben.</param>
public readonly record struct DisplayPoint(double X, double Y);

/// <summary>Eine Form im Bild.</summary>
/// <param name="Kind">Art.</param>
/// <param name="Ink">Farbe.</param>
/// <param name="Points">Punkte (normiert).</param>
/// <param name="Thickness">Strichstärke in px (Punkt: Radius).</param>
/// <param name="IsDashed">Gestrichelt.</param>
/// <param name="Opacity">Deckkraft 0…1.</param>
/// <param name="BaseY">Grundlinie einer Fläche (normiert).</param>
/// <param name="CornerRadius">Eckenradius eines Rechtecks in px.</param>
public sealed record DisplayShape(DisplayShapeKind Kind, DisplayInk Ink, IReadOnlyList<DisplayPoint> Points, double Thickness = 1.8, bool IsDashed = false,
    double Opacity = 1.0, double BaseY = 1.0, double CornerRadius = 0.0);

/// <summary>Eine Beschriftung im Bild.</summary>
/// <param name="Text">Text.</param>
/// <param name="X">Position (normiert).</param>
/// <param name="Y">Grundlinie (normiert).</param>
/// <param name="Ink">Farbe.</param>
/// <param name="Anchor">Ausrichtung.</param>
/// <param name="IsValue">Zahlen in Mono-Schrift.</param>
/// <param name="HasBackdrop">Mit Hinterlegung, wenn der Text über Kurven liegt.</param>
/// <param name="Size">Schriftgröße in px (kleinste erlaubte 10,5).</param>
/// <param name="IsBold">Fett.</param>
public sealed record DisplayLabel(string Text, double X, double Y, DisplayInk Ink = DisplayInk.Secondary, DisplayAnchor Anchor = DisplayAnchor.Start,
    bool IsValue = true, bool HasBackdrop = false, double Size = 10.5, bool IsBold = false);

/// <summary>Ein Griff, mit dem man einen Wert im Bild zieht.</summary>
/// <param name="Identifier">Kennung (an <see cref="EffectDisplay.Drag"/>).</param>
/// <param name="X">Position (normiert).</param>
/// <param name="Y">Position (normiert).</param>
/// <param name="Axes">Richtung.</param>
/// <param name="Radius">Radius in px.</param>
public sealed record DisplayHandle(string Identifier, double X, double Y, DisplayDragAxes Axes, double Radius = 5.0);

/// <summary>Das ganze Bild: Formen von hinten nach vorn, Beschriftungen, Griffe und ein Satz für Screenreader.</summary>
/// <param name="Shapes">Formen.</param>
/// <param name="Labels">Beschriftungen.</param>
/// <param name="Handles">Griffe.</param>
/// <param name="Description">Was das Bild zeigt, in Worten.</param>
public sealed record DisplayScene(IReadOnlyList<DisplayShape> Shapes, IReadOnlyList<DisplayLabel> Labels, IReadOnlyList<DisplayHandle> Handles, string Description)
{
    /// <summary>Leeres Bild.</summary>
    public static DisplayScene Empty { get; } = new([], [], [], string.Empty);
}

/// <summary>Was gerade klingt: Verlauf der Pegel, Spektrum, Stellung der LFOs, Stimmgerät (UI-Thread).</summary>
public sealed class EffectLiveState
{
    /// <summary>Anzahl der Werte im Verlauf (rund vier Sekunden bei 30 Bildern je Sekunde).</summary>
    public const int HistoryLength = 120;

    private readonly double[] _input = new double[HistoryLength];
    private readonly double[] _output = new double[HistoryLength];
    private readonly double[] _reduction = new double[HistoryLength];
    private readonly bool[] _open = new bool[HistoryLength];
    private int _next;

    /// <summary>Erzeugt einen leeren Verlauf.</summary>
    public EffectLiveState()
    {
        Array.Fill(_input, EffectMeter.SilenceDecibels);
        Array.Fill(_output, EffectMeter.SilenceDecibels);
    }

    /// <summary>True, sobald seit dem Öffnen etwas gemessen wurde.</summary>
    public bool HasMeasurements { get; private set; }

    /// <summary>Letzter Eingangspegel in dB.</summary>
    public double InputDecibels => _input[(_next + HistoryLength - 1) % HistoryLength];

    /// <summary>Letzte Pegelreduktion in dB (positiv).</summary>
    public double ReductionDecibels => _reduction[(_next + HistoryLength - 1) % HistoryLength];

    /// <summary>Spektrum des Eingangs in dB an <see cref="EffectViewModel.CurveFrequencies"/> (leer: keins).</summary>
    public IReadOnlyList<double> Spectrum { get; set; } = [];

    /// <summary>Pegel je Band (Multiband) in dB.</summary>
    public double[] BandLevels { get; } = [EffectMeter.SilenceDecibels, EffectMeter.SilenceDecibels, EffectMeter.SilenceDecibels];

    /// <summary>Pegelreduktion je Band (Multiband) in dB.</summary>
    public double[] BandReductions { get; } = new double[3];

    /// <summary>Stellung des LFO 0…1 (Chorus, Phaser; NaN: keine).</summary>
    public double LfoPhase { get; set; } = double.NaN;

    /// <summary>Frequenz, auf der der LFO das Filter gerade hält (NaN: keine).</summary>
    public double CurrentCutoffHertz { get; set; } = double.NaN;

    /// <summary>Position im Takt (Pump; NaN: keine).</summary>
    public double BeatPosition { get; set; } = double.NaN;

    /// <summary>Wirkende Menge des Build-ups 0…1 (NaN: keine).</summary>
    public double CurrentAmount { get; set; } = double.NaN;

    /// <summary>Pegel der Stimme je Band 0…1 (Vocoder; leer: keine).</summary>
    public IReadOnlyList<double> VoiceBands { get; set; } = [];

    /// <summary>Die Stimme zischt gerade (Vocoder).</summary>
    public bool IsVoiceUnvoiced { get; set; }

    /// <summary>True während der Wiedergabe.</summary>
    public bool IsPlaying { get; set; }

    /// <summary>Tempo in Schlägen je Minute (für Echo ohne Takt).</summary>
    public double Tempo { get; set; } = 120.0;

    /// <summary>Erkannte Note des Stimmgeräts (null: kein klarer Ton).</summary>
    public PitchReading? Pitch { get; set; }

    /// <summary>Verlauf des Eingangs, ältester Wert zuerst.</summary>
    public IReadOnlyList<double> InputHistory => Ordered(_input);

    /// <summary>Verlauf des Ausgangs, ältester Wert zuerst.</summary>
    public IReadOnlyList<double> OutputHistory => Ordered(_output);

    /// <summary>Verlauf der Pegelreduktion, ältester Wert zuerst.</summary>
    public IReadOnlyList<double> ReductionHistory => Ordered(_reduction);

    /// <summary>Verlauf „Gate offen“, ältester Wert zuerst.</summary>
    public IReadOnlyList<bool> OpenHistory => Ordered(_open);

    /// <summary>Hängt einen Messwert an den Verlauf.</summary>
    public void Push(double inputDecibels, double outputDecibels, double reductionDecibels, bool isOpen = true)
    {
        _input[_next] = inputDecibels;
        _output[_next] = outputDecibels;
        _reduction[_next] = Math.Max(0.0, reductionDecibels);
        _open[_next] = isOpen;
        _next = (_next + 1) % HistoryLength;
        HasMeasurements = true;
    }

    private T[] Ordered<T>(T[] ring)
    {
        T[] ordered = new T[HistoryLength];
        for (int index = 0; index < HistoryLength; index++)
        {
            ordered[index] = ring[(_next + index) % HistoryLength];
        }

        return ordered;
    }
}

/// <summary>Was ein Bild zum Zeichnen braucht: Werte der Parameter, Sprache und was gerade klingt.</summary>
/// <param name="Value">Aktueller Wert eines Parameters (mit Automation).</param>
/// <param name="Info">Beschreibung eines Parameters (null: unbekannt).</param>
/// <param name="Culture">Sprache für Zahlen und Texte.</param>
/// <param name="Live">Messwerte (UI-Thread).</param>
public sealed record EffectDisplayContext(Func<string, double> Value, Func<string, EffectParameterInfo?> Info, CultureInfo Culture, EffectLiveState Live)
{
    /// <summary>Werte zu Beginn eines Zugs (null: kein Zug); damit bleibt die Achse beim Ziehen stehen.</summary>
    public IReadOnlyDictionary<string, double>? DragStart { get; init; }

    /// <summary>Text in der aktuellen Sprache.</summary>
    public string Text(string english, string german) => new Dsp.Instruments.LocalizedName(english, german).ForCulture(Culture);

    /// <summary>Wert wie unter dem Regler („−18 dB“).</summary>
    public string Format(string identifier) => Info(identifier)?.Format(Value(identifier), Culture) ?? string.Empty;

    /// <summary>Begrenzt einen Wert auf den Bereich des Parameters.</summary>
    public double Clamp(string identifier, double value) => Info(identifier)?.Clamp(value) ?? value;

    /// <summary>Zahl mit echtem Minuszeichen.</summary>
    public string Number(double value, string format) => (value < 0 ? "−" : string.Empty) + Math.Abs(value).ToString(format, Culture);
}

/// <summary>Baut ein Bild in den Maßen der Karte (272 × 160 px) und rechnet in normierte Koordinaten um.</summary>
public sealed class DisplaySceneBuilder
{
    /// <summary>Breite, mit der die Bilder entworfen sind.</summary>
    public const double Width = 272.0;

    /// <summary>Höhe, mit der die Bilder entworfen sind.</summary>
    public const double Height = 160.0;

    private readonly List<DisplayShape> _shapes = [];
    private readonly List<DisplayLabel> _labels = [];
    private readonly List<DisplayHandle> _handles = [];

    /// <summary>Linienzug (Punkte in px).</summary>
    public void Line(IEnumerable<(double X, double Y)> points, DisplayInk ink, double thickness = 1.8, bool isDashed = false, double opacity = 1.0)
        => _shapes.Add(new DisplayShape(DisplayShapeKind.Line, ink, Normalize(points), thickness, isDashed, opacity));

    /// <summary>Fläche zwischen Linienzug und Grundlinie (px).</summary>
    public void Area(IEnumerable<(double X, double Y)> points, double baseY, DisplayInk ink, double opacity)
        => _shapes.Add(new DisplayShape(DisplayShapeKind.Area, ink, Normalize(points), 0.0, false, opacity, baseY / Height));

    /// <summary>Geschlossene Fläche (px).</summary>
    public void Polygon(IEnumerable<(double X, double Y)> points, DisplayInk ink, double opacity = 1.0)
        => _shapes.Add(new DisplayShape(DisplayShapeKind.Polygon, ink, Normalize(points), 0.0, false, opacity));

    /// <summary>Rechteck (px).</summary>
    public void Rectangle(double x, double y, double width, double height, DisplayInk ink, double opacity = 1.0, double cornerRadius = 0.0)
    {
        if (width <= 0.0 || height <= 0.0)
        {
            return;
        }

        _shapes.Add(new DisplayShape(DisplayShapeKind.Rectangle, ink, [new(x / Width, y / Height), new((x + width) / Width, (y + height) / Height)], 0.0, false, opacity, 1.0, cornerRadius));
    }

    /// <summary>Waagerechte Linie (px).</summary>
    public void HorizontalLine(double y, double x0, double x1, DisplayInk ink = DisplayInk.Grid, double thickness = 1.0, bool isDashed = false, double opacity = 1.0)
        => Line([(x0, y), (x1, y)], ink, thickness, isDashed, opacity);

    /// <summary>Senkrechte Linie (px).</summary>
    public void VerticalLine(double x, double y0, double y1, DisplayInk ink = DisplayInk.Grid, double thickness = 1.0, bool isDashed = false, double opacity = 1.0)
        => Line([(x, y0), (x, y1)], ink, thickness, isDashed, opacity);

    /// <summary>Punkt (px, Radius in px).</summary>
    public void Dot(double x, double y, DisplayInk ink = DisplayInk.Primary, double radius = 3.5)
        => _shapes.Add(new DisplayShape(DisplayShapeKind.Dot, ink, [new(x / Width, y / Height)], radius));

    /// <summary>Beschriftung (px).</summary>
    public void Label(string text, double x, double y, DisplayInk ink = DisplayInk.Secondary, DisplayAnchor anchor = DisplayAnchor.Start, bool isValue = true,
        bool hasBackdrop = false, double size = 10.5, bool isBold = false)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _labels.Add(new DisplayLabel(text, x / Width, y / Height, ink, anchor, isValue, hasBackdrop, size, isBold));
        }
    }

    /// <summary>Griff (px).</summary>
    public void Handle(string identifier, double x, double y, DisplayDragAxes axes, double radius = 5.0)
        => _handles.Add(new DisplayHandle(identifier, Math.Clamp(x, 0.0, Width) / Width, Math.Clamp(y, 0.0, Height) / Height, axes, radius));

    /// <summary>Das fertige Bild.</summary>
    public DisplayScene Build(string description) => new([.. _shapes], [.. _labels], [.. _handles], description);

    private static DisplayPoint[] Normalize(IEnumerable<(double X, double Y)> points)
        => [.. points.Select(point => new DisplayPoint(point.X / Width, point.Y / Height))];
}

/// <summary>
/// Bild einer Effektart: zeichnet aus den Werten der Parameter (und beim Abspielen aus den Messwerten), was der Effekt
/// tut, und rechnet das Ziehen eines Griffs in Parameterwerte zurück. Koordinaten in px der Karte (272 × 160).
/// </summary>
public abstract class EffectDisplay
{
    /// <summary>True, wenn das Bild beim Abspielen zeigt, was gerade passiert (pro Bild neu zeichnen).</summary>
    public virtual bool IsLive => false;

    /// <summary>True, wenn das Bild das Spektrum des Eingangs braucht.</summary>
    public virtual bool UsesSpectrum => false;

    /// <summary>Zeichnet das Bild.</summary>
    public abstract DisplayScene Build(EffectDisplayContext context);

    /// <summary>Neue Werte, wenn ein Griff an die Stelle (px) gezogen wird; leer, wenn der Griff unbekannt ist.</summary>
    public virtual IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context) => new Dictionary<string, double>();

    /// <summary>Parameter, die ein Griff stellt (Doppelklick setzt sie auf den Standard).</summary>
    public virtual IReadOnlyList<string> ParametersOf(string handle) => [];
}
