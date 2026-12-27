namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>Art eines Signals (Farbpunkt an der Buchse, Spannungsbereich).</summary>
public enum RackSignalType
{
    /// <summary>Audio, etwa ±5 V.</summary>
    Audio,

    /// <summary>Steuerspannung, 0 bis 10 V oder ±5 V.</summary>
    Control,

    /// <summary>Tonhöhe, 1 V je Oktave (0 V = C4).</summary>
    Pitch,

    /// <summary>Gate oder Trigger, 0 oder 10 V.</summary>
    Gate,
}

/// <summary>Bedienelement eines Reglers auf der Frontplatte.</summary>
public enum RackControlKind
{
    /// <summary>Großer Drehregler.</summary>
    Knob,

    /// <summary>Kleiner Drehregler.</summary>
    SmallKnob,

    /// <summary>Schalter (an/aus) als Taste.</summary>
    Switch,

    /// <summary>Taste, die reihum durch die Auswahl schaltet (zeigt den Wert).</summary>
    Choice,

    /// <summary>Kleine Schritt-Taste (Gate eines Sequenzerschritts).</summary>
    Step,

    /// <summary>Nebeneinanderliegende Tasten, eine je Eintrag der Auswahl (z. B. Reihen A–D).</summary>
    Segment,

    /// <summary>Ohne Bedienelement (nur über das LCD oder das Kontextmenü).</summary>
    Hidden,
}

/// <summary>Darstellung eines Reglerwerts.</summary>
public enum RackValueFormat
{
    /// <summary>Zahl ohne Einheit.</summary>
    Plain,

    /// <summary>Prozent (Wert 0 bis 1).</summary>
    Percent,

    /// <summary>Bipolar in Prozent (Wert −1 bis +1).</summary>
    BipolarPercent,

    /// <summary>Hertz.</summary>
    Hertz,

    /// <summary>Millisekunden.</summary>
    Milliseconds,

    /// <summary>Dezibel (Pegel, Schwelle).</summary>
    Decibels,

    /// <summary>Dezibel; ganz links „Aus“ (stumm).</summary>
    GainDecibels,

    /// <summary>Ratio eines Kompressors (Stellung 0 bis 1, siehe <see cref="RackCompressorProcessor.ReductionSlope"/>).</summary>
    Ratio,

    /// <summary>Halbtöne.</summary>
    Semitones,

    /// <summary>Oktaven.</summary>
    Octaves,

    /// <summary>Volt.</summary>
    Volts,

    /// <summary>Eintrag der Auswahl.</summary>
    Choice,
}

/// <summary>Art der LCD-Anzeige eines Moduls.</summary>
public enum RackDisplayKind
{
    /// <summary>Keine Anzeige.</summary>
    None,

    /// <summary>MIDI: Note und Anschlag.</summary>
    Midi,

    /// <summary>Oszillator: Wellenform, Note und Cent.</summary>
    Oscillator,

    /// <summary>Filter: Frequenzgang und Grenzfrequenz.</summary>
    Filter,

    /// <summary>Hüllkurve mit laufendem Punkt.</summary>
    Envelope,

    /// <summary>Funktionsgenerator: Anstieg und Abfall.</summary>
    Function,

    /// <summary>LFO: Wellenform und Rate.</summary>
    Lfo,

    /// <summary>Mischer: vier Pegelbalken.</summary>
    Mixer,

    /// <summary>Quantisierer: zwölf Halbtöne.</summary>
    Quantizer,

    /// <summary>Clock: Tempo.</summary>
    Clock,

    /// <summary>Sequenzer: acht Balken, aktueller Schritt.</summary>
    Sequencer,

    /// <summary>Matrix-Sequenzer: vier Reihen zu 16 Schritten, Spielkopf, Reihe in Bearbeitung.</summary>
    Matrix,

    /// <summary>Kompressor: Kennlinie, Pegel der Seitenkette und Pegelreduktion.</summary>
    Compressor,

    /// <summary>Delay: Zeit.</summary>
    Delay,

    /// <summary>Wavefolder: Kennlinie.</summary>
    Wavefolder,

    /// <summary>Oszilloskop (großer Bildschirm).</summary>
    Scope,

    /// <summary>Stimme: Pegel und Tonhöhe.</summary>
    Voice,

    /// <summary>Vocoder: Pegel der Stimme je Band.</summary>
    Vocoder,
}

/// <summary>Gruppe im Modul-Browser.</summary>
public enum RackModuleGroup
{
    /// <summary>MIDI, Ausgang, Makros.</summary>
    System,

    /// <summary>Oszillatoren und Rauschen.</summary>
    Sources,

    /// <summary>Filter.</summary>
    Filters,

    /// <summary>Verstärker, Mischer, Abschwächer.</summary>
    Amplifiers,

    /// <summary>Hüllkurven, LFOs, Funktionen.</summary>
    Modulation,

    /// <summary>Clock, Sequenzer, Quantisierer, Sample &amp; Hold.</summary>
    Sequencing,

    /// <summary>Wavefolder, Ringmodulator, Delay.</summary>
    Effects,

    /// <summary>Oszilloskop.</summary>
    Utilities,
}

/// <summary>
/// Beschreibung eines Reglers. Werte stehen in der Einheit des Reglers (Hz, ms, …); <see cref="ToNormalized"/> bildet sie
/// auf den Drehweg 0 bis 1 ab (logarithmisch für Frequenzen und Zeiten).
/// </summary>
/// <param name="Name">Stabiler Name (Patchdatei).</param>
/// <param name="Label">Beschriftung.</param>
/// <param name="Minimum">Kleinster Wert.</param>
/// <param name="Maximum">Größter Wert.</param>
/// <param name="Default">Vorgabe (Doppelklick).</param>
/// <param name="Control">Bedienelement.</param>
/// <param name="Format">Darstellung des Werts.</param>
/// <param name="X">Mitte waagrecht als Anteil der Modulbreite.</param>
/// <param name="Y">Mitte senkrecht in Pixeln (Modulhöhe 278).</param>
public sealed record RackParameterDescriptor(
    string Name, LocalizedName Label, double Minimum, double Maximum, double Default, RackControlKind Control, RackValueFormat Format, double X, double Y)
{
    /// <summary>Logarithmischer Drehweg (Frequenzen, Zeiten; Minimum größer als null).</summary>
    public bool IsLogarithmic { get; init; }

    /// <summary>Nur ganze Zahlen (Oktaven, Halbtöne, Auswahl).</summary>
    public bool IsInteger { get; init; }

    /// <summary>Einträge einer Auswahl (Wert = Index).</summary>
    public IReadOnlyList<LocalizedName> Choices { get; init; } = [];

    /// <summary>Hilfetext (Tooltip).</summary>
    public LocalizedName Help { get; init; }

    /// <summary>Breite einer Taste (Schalter, Auswahl, Segment) in Pixeln des Entwurfs; 0 = Standard.</summary>
    public double ButtonWidth { get; init; }

    /// <summary>
    /// Ansicht auf einen anderen Regler je Reihe: Muster des Namens mit „#“ für die Reihe (A–D), z. B. „step#1“. Solche
    /// Bedienelemente werden nicht gespeichert; sie zeigen und stellen den Regler der gerade bearbeiteten Reihe.
    /// </summary>
    public string? ViewOf { get; init; }

    /// <summary>True für Ansichten auf Regler einer Reihe (<see cref="ViewOf"/>).</summary>
    public bool IsView => ViewOf is not null;

    /// <summary>True für Werte, die geglättet werden (stetige Drehregler).</summary>
    public bool IsSmoothed => !IsInteger && Control is RackControlKind.Knob or RackControlKind.SmallKnob or RackControlKind.Hidden;

    /// <summary>Begrenzt einen Wert auf den Bereich (NaN → Vorgabe, ganze Zahlen gerundet).</summary>
    public double Clamp(double value)
    {
        if (!double.IsFinite(value))
        {
            return Default;
        }

        double clamped = Math.Clamp(value, Minimum, Maximum);
        return IsInteger ? Math.Round(clamped) : clamped;
    }

    /// <summary>Wert → Drehweg 0 bis 1.</summary>
    public double ToNormalized(double value)
    {
        double clamped = Clamp(value);
        if (Maximum <= Minimum)
        {
            return 0.0;
        }

        return IsLogarithmic
            ? Math.Log(clamped / Minimum) / Math.Log(Maximum / Minimum)
            : (clamped - Minimum) / (Maximum - Minimum);
    }

    /// <summary>Drehweg 0 bis 1 → Wert.</summary>
    public double FromNormalized(double normalized)
    {
        double position = Math.Clamp(double.IsFinite(normalized) ? normalized : 0.0, 0.0, 1.0);
        double value = IsLogarithmic
            ? Minimum * Math.Pow(Maximum / Minimum, position)
            : Minimum + ((Maximum - Minimum) * position);
        return Clamp(value);
    }

    /// <summary>Wert als Text mit Einheit.</summary>
    public string FormatValue(double value, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        double clamped = Clamp(value);
        return Format switch
        {
            RackValueFormat.Percent => (clamped * 100.0).ToString("0", culture) + " %",
            RackValueFormat.BipolarPercent => (clamped * 100.0).ToString("+0;−0;0", culture) + " %",
            RackValueFormat.Hertz => clamped >= 1_000.0 ? (clamped / 1_000.0).ToString("0.0#", culture) + " kHz" : clamped.ToString(clamped < 10.0 ? "0.00" : "0", culture) + " Hz",
            RackValueFormat.Milliseconds => clamped >= 1_000.0 ? (clamped / 1_000.0).ToString("0.0#", culture) + " s" : clamped.ToString(clamped < 10.0 ? "0.0" : "0", culture) + " ms",
            RackValueFormat.Semitones => clamped.ToString(IsInteger ? "+0;−0;0" : "+0.00;−0.00;0", culture) + (culture.TwoLetterISOLanguageName == "de" ? " HT" : " st"),
            RackValueFormat.Octaves => clamped.ToString("+0;−0;0", culture) + (culture.TwoLetterISOLanguageName == "de" ? " Okt" : " oct"),
            RackValueFormat.Volts => clamped.ToString("+0.00;−0.00;0", culture) + " V",
            RackValueFormat.Decibels => clamped.ToString("+0.0;−0.0;0", culture) + " dB",
            RackValueFormat.GainDecibels => clamped <= Minimum + 0.01 ? (culture.TwoLetterISOLanguageName == "de" ? "Aus" : "Off") : clamped.ToString("+0.0;−0.0;0", culture) + " dB",
            RackValueFormat.Ratio => RackCompressorProcessor.FormatRatio(clamped, culture),
            RackValueFormat.Choice => Choices.Count > 0 ? Choices[Math.Clamp((int)clamped, 0, Choices.Count - 1)].ForCulture(culture) : clamped.ToString("0", culture),
            _ => clamped.ToString(IsInteger ? "0" : "0.00", culture),
        };
    }
}

/// <summary>Normalverbindung eines Eingangs ohne Kabel: eine feste Spannung oder ein Ausgang eines festen Moduls.</summary>
/// <param name="ModuleType">Typ des Quellmoduls (null = feste Spannung).</param>
/// <param name="Port">Ausgang des Quellmoduls.</param>
/// <param name="Volts">Feste Spannung, wenn kein Quellmodul genannt ist.</param>
/// <param name="Label">Kurzer Hinweis unter der Buchse („← MIDI“).</param>
public sealed record RackNormal(string? ModuleType, string? Port, double Volts, LocalizedName Label);

/// <summary>Beschreibung einer Buchse.</summary>
/// <param name="Name">Stabiler Name (Patchdatei).</param>
/// <param name="Label">Beschriftung.</param>
/// <param name="Signal">Signalart.</param>
/// <param name="X">Mitte waagrecht als Anteil der Modulbreite.</param>
/// <param name="Y">Mitte senkrecht in Pixeln.</param>
public sealed record RackPortDescriptor(string Name, LocalizedName Label, RackSignalType Signal, double X, double Y)
{
    /// <summary>Normalverbindung ohne Kabel (null = 0 V).</summary>
    public RackNormal? Normal { get; init; }

    /// <summary>Unsichtbarer Ausgang (nur für Normalverbindungen, etwa das Ausgangssignal fürs Oszilloskop).</summary>
    public bool IsHidden { get; init; }

    /// <summary>Hilfetext (Tooltip).</summary>
    public LocalizedName Help { get; init; }
}

/// <summary>
/// Beschreibung eines Modultyps: Name, Breite, Regler, Buchsen, Anzeige und Hilfe. Die Frontplatte wird daraus
/// gezeichnet; die Klangerzeugung liefert <see cref="CreateProcessor"/>.
/// </summary>
public sealed class RackModuleDescriptor
{
    private readonly Func<RackModuleDescriptor, RackModuleProcessor> _processorFactory;
    private readonly Dictionary<string, int> _parameterIndex;
    private readonly Dictionary<string, int> _inputIndex;
    private readonly Dictionary<string, int> _outputIndex;

    /// <summary>Erzeugt die Beschreibung.</summary>
    public RackModuleDescriptor(
        string type,
        LocalizedName name,
        RackModuleGroup group,
        int widthHp,
        IReadOnlyList<RackParameterDescriptor> parameters,
        IReadOnlyList<RackPortDescriptor> inputs,
        IReadOnlyList<RackPortDescriptor> outputs,
        Func<RackModuleDescriptor, RackModuleProcessor> processorFactory)
    {
        Type = type;
        Name = name;
        Group = group;
        WidthHp = widthHp;
        Parameters = parameters;
        Inputs = inputs;
        Outputs = outputs;
        _processorFactory = processorFactory;
        _parameterIndex = indexOf(parameters.Select(parameter => parameter.Name));
        _inputIndex = indexOf(inputs.Select(port => port.Name));
        _outputIndex = indexOf(outputs.Select(port => port.Name));
        if (inputs.Count > 64)
        {
            throw new ArgumentException("Too many inputs.", nameof(inputs));
        }
    }

    /// <summary>Stabiler Typname (Patchdatei).</summary>
    public string Type { get; }

    /// <summary>Angezeigter Name.</summary>
    public LocalizedName Name { get; }

    /// <summary>Gruppe im Browser.</summary>
    public RackModuleGroup Group { get; }

    /// <summary>Titel auf der Frontplatte, wenn der Name dafür zu lang ist (sonst der Name).</summary>
    public LocalizedName PanelName
    {
        get => field.English is null ? Name : field;
        init;
    }

    /// <summary>Breite in HP.</summary>
    public int WidthHp { get; }

    /// <summary>Regler in fester Reihenfolge.</summary>
    public IReadOnlyList<RackParameterDescriptor> Parameters { get; }

    /// <summary>Eingänge.</summary>
    public IReadOnlyList<RackPortDescriptor> Inputs { get; }

    /// <summary>Ausgänge.</summary>
    public IReadOnlyList<RackPortDescriptor> Outputs { get; }

    /// <summary>LCD-Anzeige.</summary>
    public RackDisplayKind Display { get; init; }

    /// <summary>Oberkante des hellen Ausgangsfelds in Pixeln (0 = kein Feld).</summary>
    public double OutputZoneTop { get; init; } = 230.0;

    /// <summary>Höhe des LCDs in Pixeln des Entwurfs (0 = Standard).</summary>
    public double DisplayHeight { get; init; }

    /// <summary>Regler, der die bearbeitete Reihe wählt (Matrix-Sequenzer), oder null.</summary>
    public string? ViewRowParameter { get; init; }

    /// <summary>Schalter „Folgen“: die bearbeitete Reihe folgt der spielenden (<see cref="IRackRowSource"/>), oder null.</summary>
    public string? ViewFollowParameter { get; init; }

    /// <summary>
    /// Regler hinter einer Ansicht (<see cref="RackParameterDescriptor.IsView"/>) für eine Reihe (0 = A); andere Regler
    /// unverändert.
    /// </summary>
    public RackParameterDescriptor ResolveView(RackParameterDescriptor parameter, int row)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        if (parameter.ViewOf is not { } pattern)
        {
            return parameter;
        }

        int index = FindParameter(pattern.Replace("#", ((char)('A' + Math.Clamp(row, 0, 25))).ToString(), StringComparison.Ordinal));

        // Der echte Regler im Kleid der Ansicht: Name und Wertebereich von ihm, Bedienelement, Lage und Beschriftung von ihr.
        return index >= 0 ? Parameters[index] with { Control = parameter.Control, X = parameter.X, Y = parameter.Y, Label = parameter.Label } : parameter;
    }

    /// <summary>Linke Kante des Ausgangsfelds als Anteil der Breite.</summary>
    public double OutputZoneLeft { get; init; }

    /// <summary>Fest eingebaut (MIDI, Ausgang): nicht löschbar, nur einmal vorhanden.</summary>
    public bool IsFixed { get; init; }

    /// <summary>Höchstens einmal im Rack (Makro).</summary>
    public bool IsSingleton { get; init; }

    /// <summary>Kurze Beschreibung (Browser, Hilfe).</summary>
    public LocalizedName Description { get; init; }

    /// <summary>Erzeugt die Klangerzeugung des Moduls.</summary>
    public RackModuleProcessor CreateProcessor() => _processorFactory(this);

    /// <summary>Index eines Reglers oder −1.</summary>
    public int FindParameter(string name) => _parameterIndex.TryGetValue(name, out int index) ? index : -1;

    /// <summary>Index eines Eingangs oder −1.</summary>
    public int FindInput(string name) => _inputIndex.TryGetValue(name, out int index) ? index : -1;

    /// <summary>Index eines Ausgangs oder −1.</summary>
    public int FindOutput(string name) => _outputIndex.TryGetValue(name, out int index) ? index : -1;

    /// <summary>Neues Modul mit Vorgabewerten.</summary>
    public RackModuleState CreateState(int moduleId, int row, int position)
    {
        RackModuleState state = new() { Type = Type, Id = moduleId, Row = row, Position = position };
        foreach (RackParameterDescriptor parameter in Parameters.Where(parameter => !parameter.IsView))
        {
            state.Parameters[parameter.Name] = parameter.Default;
        }

        return state;
    }

    /// <summary>Begrenzt gespeicherte Werte, ergänzt fehlende und entfernt unbekannte.</summary>
    public void NormalizeParameters(Dictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (string key in values.Keys.ToArray())
        {
            if (FindParameter(key) is int index && (index < 0 || Parameters[index].IsView))
            {
                values.Remove(key);
            }
        }

        foreach (RackParameterDescriptor parameter in Parameters.Where(parameter => !parameter.IsView))
        {
            values[parameter.Name] = parameter.Clamp(values.TryGetValue(parameter.Name, out double value) ? value : parameter.Default);
        }
    }

    // Name → Index (Namen sind je Liste eindeutig).
    private static Dictionary<string, int> indexOf(IEnumerable<string> names)
    {
        Dictionary<string, int> index = new(StringComparer.Ordinal);
        foreach (string name in names)
        {
            index.Add(name, index.Count);
        }

        return index;
    }
}
