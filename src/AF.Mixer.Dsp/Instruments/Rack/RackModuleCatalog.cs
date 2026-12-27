using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Alle Modultypen von AF.Rack mit Reglern, Buchsen und Lage auf der Frontplatte (Höhe 278 Pixel bei 11 Pixel je HP:
/// Titel oben, LCD 32–72, große Regler bei 100, kleine bei 150, Eingänge bei 202, Ausgänge bei 256 im hellen Feld).
/// </summary>
public static class RackModuleCatalog
{
    /// <summary>Typ des MIDI-Moduls.</summary>
    public const string MidiType = "midi";

    /// <summary>Typ des Ausgangsmoduls.</summary>
    public const string OutputType = "output";

    /// <summary>Typ des Makro-Moduls.</summary>
    public const string MacroType = "macro";

    /// <summary>Breite eines unbekannten Moduls (Leerplatz).</summary>
    public const int BlankWidthHp = 4;

    /// <summary>Höhe einer Frontplatte in Pixeln (Maßstab 1).</summary>
    public const double PanelHeight = 278.0;

    /// <summary>Pixel je HP (Maßstab 1).</summary>
    public const double PixelsPerHp = 11.0;

    private const double KnobRowLarge = 100.0;
    private const double KnobRowSmall = 150.0;
    private const double InputRow = 202.0;
    private const double OutputRow = 256.0;

    private static readonly RackNormal MidiPitchNormal = new(MidiType, "pitch", 0.0, new("← MIDI", "← MIDI"));
    private static readonly RackNormal MidiGateNormal = new(MidiType, "gate", 0.0, new("← MIDI", "← MIDI"));

    private static readonly Lazy<IReadOnlyList<RackModuleDescriptor>> AllDescriptors = new(createAll);
    private static readonly Lazy<Dictionary<string, RackModuleDescriptor>> ByType = new(() => AllDescriptors.Value.ToDictionary(descriptor => descriptor.Type, StringComparer.Ordinal));

    /// <summary>Alle Modultypen in der Reihenfolge des Browsers.</summary>
    public static IReadOnlyList<RackModuleDescriptor> All => AllDescriptors.Value;

    /// <summary>Sucht einen Modultyp (null = unbekannt).</summary>
    public static RackModuleDescriptor? Find(string? type) => type is not null && ByType.Value.TryGetValue(type, out RackModuleDescriptor? descriptor) ? descriptor : null;

    /// <summary>Name einer Browser-Gruppe.</summary>
    public static LocalizedName GroupName(RackModuleGroup group) => group switch
    {
        RackModuleGroup.System => new("System", "System"),
        RackModuleGroup.Sources => new("Sources", "Klangquellen"),
        RackModuleGroup.Filters => new("Filters", "Filter"),
        RackModuleGroup.Amplifiers => new("Amplifiers & mixers", "Verstärker & Mischer"),
        RackModuleGroup.Modulation => new("Modulation", "Modulation"),
        RackModuleGroup.Sequencing => new("Sequencing", "Sequenzen"),
        RackModuleGroup.Effects => new("Effects", "Effekte"),
        _ => new("Tools", "Werkzeuge"),
    };

    // Kurzschreibweisen für die Beschreibungen.
    private static RackParameterDescriptor knob(string name, string english, string german, double minimum, double maximum, double defaultValue, RackValueFormat format, double x, double y, bool isLarge = false)
        => new(name, new(english, german), minimum, maximum, defaultValue, isLarge ? RackControlKind.Knob : RackControlKind.SmallKnob, format, x, y);

    private static RackParameterDescriptor logKnob(string name, string english, string german, double minimum, double maximum, double defaultValue, RackValueFormat format, double x, double y, bool isLarge = false)
        => knob(name, english, german, minimum, maximum, defaultValue, format, x, y, isLarge) with { IsLogarithmic = true };

    private static RackParameterDescriptor toggle(string name, string english, string german, bool defaultValue, double x, double y)
        => new(name, new(english, german), 0.0, 1.0, defaultValue ? 1.0 : 0.0, RackControlKind.Switch, RackValueFormat.Plain, x, y) { IsInteger = true };

    private static RackParameterDescriptor choice(string name, string english, string german, int defaultIndex, double x, double y, params LocalizedName[] choices)
        => new(name, new(english, german), 0.0, choices.Length - 1, defaultIndex, RackControlKind.Choice, RackValueFormat.Choice, x, y) { IsInteger = true, Choices = choices };

    private static RackPortDescriptor port(string name, string english, string german, RackSignalType signal, double x, double y, RackNormal? normal = null)
        => new(name, new(english, german), signal, x, y) { Normal = normal };

    private static LocalizedName[] same(params string[] labels) => [.. labels.Select(label => new LocalizedName(label, label))];

    // Erzeugt alle Beschreibungen (einmal, beim ersten Zugriff).
    private static List<RackModuleDescriptor> createAll()
    {
        List<RackModuleDescriptor> all = [];

        all.Add(new RackModuleDescriptor(
            MidiType, new("MIDI", "MIDI"), RackModuleGroup.System, 8,
            [
                knob("glide", "Glide", "Glide", 0.0, 2_000.0, 0.0, RackValueFormat.Milliseconds, 0.5, KnobRowLarge),
                choice("priority", "Priority", "Priorität", 0, 0.28, 140.0, new("Last", "Letzte"), new("Lowest", "Tiefste"), new("Highest", "Höchste")),
                toggle("legato", "Legato", "Legato", false, 0.72, 140.0),
                new RackParameterDescriptor("bendRange", new("Bend range", "Bend-Bereich"), 0.0, 24.0, 2.0, RackControlKind.Hidden, RackValueFormat.Semitones, 0.5, 0.0) { IsInteger = true },
            ],
            [],
            [
                port("pitch", "Pitch", "Ton", RackSignalType.Pitch, 0.28, 186.0),
                port("gate", "Gate", "Gate", RackSignalType.Gate, 0.72, 186.0),
                port("velocity", "Velo", "Velo", RackSignalType.Control, 0.28, 220.0),
                port("trigger", "Trig", "Trig", RackSignalType.Gate, 0.72, 220.0),
                port("mod", "Mod", "Mod", RackSignalType.Control, 0.28, OutputRow - 2.0),
                port("bend", "Bend", "Bend", RackSignalType.Control, 0.72, OutputRow - 2.0),
            ],
            descriptor => new RackMidiProcessor(descriptor))
        {
            Display = RackDisplayKind.Midi,
            OutputZoneTop = 160.0,
            IsFixed = true,
            Description = new("Keyboard and MIDI input: pitch (1 V/oct), gate, trigger, velocity, mod wheel or aftertouch, bend.", "Tastatur und MIDI: Tonhöhe (1 V/Okt), Gate, Trigger, Anschlag, Modulationsrad oder Aftertouch, Bend."),
        });

        all.Add(new RackModuleDescriptor(
            OutputType, new("Output", "Ausgang"), RackModuleGroup.System, 6,
            [knob("level", "Level", "Pegel", 0.0, 1.5, 1.0, RackValueFormat.Percent, 0.5, 62.0, isLarge: true)],
            [
                port("left", "L", "L", RackSignalType.Audio, 0.27, InputRow),
                port("right", "R", "R", RackSignalType.Audio, 0.73, InputRow, new RackNormal(null, null, 0.0, new("← L", "← L"))),
            ],
            [
                port("monitorLeft", "Left", "Links", RackSignalType.Audio, 0.0, 0.0) with { IsHidden = true },
                port("monitorRight", "Right", "Rechts", RackSignalType.Audio, 0.0, 0.0) with { IsHidden = true },
            ],
            descriptor => new RackOutputProcessor(descriptor))
        {
            OutputZoneTop = 0.0,
            IsFixed = true,
            Description = new("Rack output: ±10 V is full scale. R follows L without a cable.", "Ausgang des Racks: ±10 V ergeben Vollaussteuerung. R folgt ohne Kabel L."),
        });

        all.Add(new RackModuleDescriptor(
            MacroType, new("Macros", "Makro"), RackModuleGroup.System, 8,
            [
                knob("m1", "M1", "M1", 0.0, 1.0, 0.5, RackValueFormat.Percent, 0.3, 64.0, isLarge: true),
                knob("m2", "M2", "M2", 0.0, 1.0, 0.5, RackValueFormat.Percent, 0.7, 64.0, isLarge: true),
                knob("m3", "M3", "M3", 0.0, 1.0, 0.5, RackValueFormat.Percent, 0.3, 128.0, isLarge: true),
                knob("m4", "M4", "M4", 0.0, 1.0, 0.5, RackValueFormat.Percent, 0.7, 128.0, isLarge: true),
            ],
            [],
            [
                port("m1", "M1", "M1", RackSignalType.Control, 0.3, 206.0),
                port("m2", "M2", "M2", RackSignalType.Control, 0.72, 206.0),
                port("m3", "M3", "M3", RackSignalType.Control, 0.3, OutputRow - 2.0),
                port("m4", "M4", "M4", RackSignalType.Control, 0.72, OutputRow - 2.0),
            ],
            descriptor => new RackMacroProcessor(descriptor))
        {
            OutputZoneTop = 178.0,
            IsSingleton = true,
            Description = new("Four knobs as 0–10 V control voltages – the instrument's macros (also on the instrument card and in the Playground).", "Vier Regler als Steuerspannung 0–10 V – die Makros des Instruments (auch auf der Instrumentkarte und im Spielplatz)."),
        });

        all.Add(new RackModuleDescriptor(
            "vco", new("VCO", "VCO"), RackModuleGroup.Sources, 10,
            [
                knob("octave", "Octave", "Oktave", -3.0, 3.0, 0.0, RackValueFormat.Octaves, 0.28, KnobRowLarge, isLarge: true) with { IsInteger = true },
                knob("fine", "Fine", "Fein", -1.0, 1.0, 0.0, RackValueFormat.Semitones, 0.72, KnobRowLarge, isLarge: true),
                knob("fm", "FM", "FM", -1.0, 1.0, 0.0, RackValueFormat.BipolarPercent, 0.28, KnobRowSmall),
                knob("pulseWidth", "PW", "PW", 0.05, 0.95, 0.5, RackValueFormat.Percent, 0.72, KnobRowSmall),
            ],
            [
                port("pitch", "1V/Oct", "1V/Okt", RackSignalType.Pitch, 0.2, InputRow, MidiPitchNormal),
                port("fm", "FM", "FM", RackSignalType.Control, 0.5, InputRow),
                port("pulseWidth", "PW", "PW", RackSignalType.Control, 0.8, InputRow),
            ],
            [
                port("sine", "Sine", "Sinus", RackSignalType.Audio, 0.14, OutputRow),
                port("triangle", "Tri", "Dreieck", RackSignalType.Audio, 0.38, OutputRow),
                port("saw", "Saw", "Säge", RackSignalType.Audio, 0.62, OutputRow),
                port("pulse", "Pulse", "Puls", RackSignalType.Audio, 0.86, OutputRow),
            ],
            descriptor => new RackVcoProcessor(descriptor))
        {
            Display = RackDisplayKind.Oscillator,
            Description = new("Voltage-controlled oscillator: sine, triangle, saw and pulse. FM: 1 octave per volt at full amount.", "Spannungsgesteuerter Oszillator: Sinus, Dreieck, Sägezahn und Puls. FM: 1 Oktave je Volt bei vollem Weg."),
        });

        all.Add(new RackModuleDescriptor(
            "noise", new("Noise", "Rauschen"), RackModuleGroup.Sources, 4,
            [],
            [],
            [
                port("white", "White", "Weiß", RackSignalType.Audio, 0.5, 150.0),
                port("pink", "Pink", "Rosa", RackSignalType.Audio, 0.5, 203.0),
                port("red", "Red", "Rot", RackSignalType.Audio, 0.5, OutputRow),
            ],
            descriptor => new RackNoiseProcessor(descriptor))
        {
            OutputZoneTop = 120.0,
            Description = new("White, pink and red noise – for percussion, wind and random modulation.", "Weißes, rosa und rotes Rauschen – für Perkussion, Wind und zufällige Modulation."),
        });

        all.Add(new RackModuleDescriptor(
            RackInstrument.VoiceModuleType, new("Voice", "Stimme"), RackModuleGroup.Sources, 13,
            [
                knob("level", "Level", "Pegel", -24.0, 24.0, 0.0, RackValueFormat.Decibels, 0.3, KnobRowLarge, isLarge: true),
                knob("leveling", "Leveling", "Angleichen", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.7, KnobRowLarge, isLarge: true),
            ],
            [
                port("start", "Start", "Start", RackSignalType.Gate, 0.3, InputRow),
                port("speed", "Speed", "Tempo", RackSignalType.Control, 0.7, InputRow),
            ],
            [
                port("audio", "Audio", "Audio", RackSignalType.Audio, 0.13, OutputRow),
                port("level", "Level", "Pegel", RackSignalType.Control, 0.38, OutputRow),
                port("gate", "Gate", "Gate", RackSignalType.Gate, 0.63, OutputRow),
                port("pitch", "Pitch", "Ton", RackSignalType.Pitch, 0.87, OutputRow),
            ],
            descriptor => new RackVoiceProcessor(descriptor))
        {
            Display = RackDisplayKind.Voice,
            Description = new("The voice of this track: another track, the microphone, a recording or a spoken sentence – with level, gate and pitch as control voltages. A recording starts with each key or at Start; 1 V at Speed doubles its tempo.", "Die Stimme dieser Spur: eine andere Spur, das Mikrofon, eine Aufnahme oder ein gesprochener Satz – mit Pegel, Gate und Tonhöhe als Steuerspannung. Eine Aufnahme beginnt mit jeder Taste oder an „Start“; 1 V an „Tempo“ verdoppelt ihre Geschwindigkeit."),
        });

        all.Add(new RackModuleDescriptor(
            "ladder", new("Ladder VCF", "Ladder-VCF"), RackModuleGroup.Filters, 10,
            [
                logKnob("cutoff", "Cutoff", "Cutoff", 20.0, 20_000.0, 1_000.0, RackValueFormat.Hertz, 0.28, KnobRowLarge, isLarge: true),
                knob("resonance", "Resonance", "Resonanz", 0.0, 1.0, 0.2, RackValueFormat.Percent, 0.72, KnobRowLarge, isLarge: true),
                knob("drive", "Drive", "Drive", 0.0, 1.0, 0.0, RackValueFormat.Percent, 0.2, KnobRowSmall),
                knob("cv1", "CV1", "CV1", -1.0, 1.0, 0.5, RackValueFormat.BipolarPercent, 0.5, KnobRowSmall),
                knob("cv2", "CV2", "CV2", -1.0, 1.0, 0.0, RackValueFormat.BipolarPercent, 0.8, KnobRowSmall),
            ],
            [
                port("audio", "Audio", "Audio", RackSignalType.Audio, 0.2, InputRow),
                port("cv1", "CV1", "CV1", RackSignalType.Pitch, 0.5, InputRow, MidiPitchNormal),
                port("cv2", "CV2", "CV2", RackSignalType.Control, 0.8, InputRow),
            ],
            [port("lowpass", "Lowpass", "Tiefpass", RackSignalType.Audio, 0.5, OutputRow)],
            descriptor => new RackLadderFilterProcessor(descriptor))
        {
            Display = RackDisplayKind.Filter,
            Description = new("24 dB transistor ladder low-pass with warm drive. CV amounts: 100 % = 1 octave per volt; CV1 tracks the keyboard without a cable.", "Transistor-Leiter-Tiefpass mit 24 dB und warmem Drive. CV-Wege: 100 % = 1 Oktave je Volt; CV1 folgt ohne Kabel der Tastatur."),
        });

        all.Add(new RackModuleDescriptor(
            "multimode", new("Multimode VCF", "Multimode-VCF"), RackModuleGroup.Filters, 10,
            [
                logKnob("cutoff", "Cutoff", "Cutoff", 20.0, 20_000.0, 1_000.0, RackValueFormat.Hertz, 0.28, KnobRowLarge, isLarge: true),
                knob("resonance", "Resonance", "Resonanz", 0.0, 1.0, 0.2, RackValueFormat.Percent, 0.72, KnobRowLarge, isLarge: true),
                knob("mode", "Mode", "Form", 0.0, 3.0, 0.0, RackValueFormat.Choice, 0.2, KnobRowSmall) with { Choices = [new("LP", "TP"), new("BP", "BP"), new("HP", "HP"), new("Notch", "Kerbe")] },
                knob("cv1", "CV1", "CV1", -1.0, 1.0, 0.5, RackValueFormat.BipolarPercent, 0.5, KnobRowSmall),
                knob("cv2", "CV2", "CV2", -1.0, 1.0, 0.0, RackValueFormat.BipolarPercent, 0.8, KnobRowSmall),
            ],
            [
                port("audio", "Audio", "Audio", RackSignalType.Audio, 0.2, InputRow),
                port("cv1", "CV1", "CV1", RackSignalType.Pitch, 0.5, InputRow, MidiPitchNormal),
                port("cv2", "CV2", "CV2", RackSignalType.Control, 0.8, InputRow),
            ],
            [port("out", "Out", "Out", RackSignalType.Audio, 0.5, OutputRow)],
            descriptor => new RackMultimodeFilterProcessor(descriptor))
        {
            Display = RackDisplayKind.Filter,
            Description = new("12 dB state-variable filter, morphing low-pass → band-pass → high-pass → notch.", "State-Variable-Filter mit 12 dB, stufenlos Tiefpass → Bandpass → Hochpass → Kerbe."),
        });

        all.Add(new RackModuleDescriptor(
            "vca", new("VCA", "VCA"), RackModuleGroup.Amplifiers, 4,
            [knob("level", "Level", "Pegel", 0.0, 1.0, 0.0, RackValueFormat.Percent, 0.5, 62.0)],
            [
                port("audio", "Audio", "Audio", RackSignalType.Audio, 0.5, 140.0),
                port("cv", "CV", "CV", RackSignalType.Control, 0.5, InputRow),
            ],
            [port("out", "Out", "Out", RackSignalType.Audio, 0.5, OutputRow)],
            descriptor => new RackVcaProcessor(descriptor))
        {
            Description = new("Voltage-controlled amplifier: gain = level + CV / 10 V.", "Spannungsgesteuerter Verstärker: Verstärkung = Pegel + CV / 10 V."),
        });

        all.Add(new RackModuleDescriptor(
            "mixer", new("Mixer", "Mischer"), RackModuleGroup.Amplifiers, 8,
            [
                knob("level1", "1", "1", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.3, 96.0),
                knob("level2", "2", "2", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.7, 96.0),
                knob("level3", "3", "3", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.3, 146.0),
                knob("level4", "4", "4", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.7, 146.0),
            ],
            [
                port("in1", "1", "1", RackSignalType.Audio, 0.14, InputRow),
                port("in2", "2", "2", RackSignalType.Audio, 0.38, InputRow),
                port("in3", "3", "3", RackSignalType.Audio, 0.62, InputRow),
                port("in4", "4", "4", RackSignalType.Audio, 0.86, InputRow),
            ],
            [
                port("sum", "Sum", "Summe", RackSignalType.Audio, 0.3, OutputRow),
                port("inverted", "Inverted", "Invers", RackSignalType.Audio, 0.72, OutputRow),
            ],
            descriptor => new RackMixerProcessor(descriptor))
        {
            Display = RackDisplayKind.Mixer,
            Description = new("Four-channel mixer for audio and CV. Levels add up like an analog mixer; above 10 V it saturates softly.", "Mischer mit vier Kanälen für Audio und CV. Die Pegel addieren sich wie im analogen Mischer; über 10 V sättigt er weich."),
        });

        all.Add(new RackModuleDescriptor(
            "attenuator", new("Attenuverter", "Abschwächer"), RackModuleGroup.Amplifiers, 6,
            [
                knob("a", "A ±", "A ±", -1.0, 1.0, 0.5, RackValueFormat.BipolarPercent, 0.5, 62.0),
                knob("b", "B ±", "B ±", -1.0, 1.0, 0.5, RackValueFormat.BipolarPercent, 0.5, 116.0),
            ],
            [
                port("a", "A", "A", RackSignalType.Control, 0.3, InputRow, new RackNormal(null, null, 10.0, new("10 V", "10 V"))),
                port("b", "B", "B", RackSignalType.Control, 0.72, InputRow, new RackNormal(null, null, 10.0, new("10 V", "10 V"))),
            ],
            [
                port("a", "A", "A", RackSignalType.Control, 0.3, OutputRow),
                port("b", "B", "B", RackSignalType.Control, 0.72, OutputRow),
            ],
            descriptor => new RackAttenuatorProcessor(descriptor))
        {
            Description = new("Two attenuverters (−100 to +100 %). Without a cable the input is 10 V, so the knob sets a fixed voltage.", "Zwei Abschwächer/Invertierer (−100 bis +100 %). Ohne Kabel liegen 10 V an – der Regler stellt dann eine feste Spannung ein."),
        });

        all.Add(new RackModuleDescriptor(
            "adsr", new("ADSR", "ADSR"), RackModuleGroup.Modulation, 8,
            [
                logKnob("attack", "A", "A", 1.0, 10_000.0, 5.0, RackValueFormat.Milliseconds, 0.3, 96.0),
                logKnob("decay", "D", "D", 1.0, 10_000.0, 300.0, RackValueFormat.Milliseconds, 0.7, 96.0),
                knob("sustain", "S", "S", 0.0, 1.0, 0.6, RackValueFormat.Percent, 0.3, 146.0),
                logKnob("release", "R", "R", 1.0, 10_000.0, 300.0, RackValueFormat.Milliseconds, 0.7, 146.0),
            ],
            [
                port("gate", "Gate", "Gate", RackSignalType.Gate, 0.3, InputRow, MidiGateNormal),
                port("retrigger", "Retrig", "Retrig", RackSignalType.Gate, 0.72, InputRow),
            ],
            [
                port("envelope", "Env", "Hülle", RackSignalType.Control, 0.3, OutputRow),
                port("inverted", "Inverted", "Invers", RackSignalType.Control, 0.72, OutputRow),
            ],
            descriptor => new RackEnvelopeProcessor(descriptor))
        {
            Display = RackDisplayKind.Envelope,
            Description = new("Envelope 0–10 V with analog curves. Gate comes from MIDI without a cable.", "Hüllkurve 0–10 V mit analogem Verlauf. Das Gate kommt ohne Kabel vom MIDI-Modul."),
        });

        all.Add(new RackModuleDescriptor(
            "lfo", new("LFO", "LFO"), RackModuleGroup.Modulation, 8,
            [
                logKnob("rate", "Rate", "Rate", 0.02, 40.0, 2.0, RackValueFormat.Hertz, 0.5, KnobRowLarge, isLarge: true),
                toggle("sync", "Sync", "Takt", false, 0.5, 146.0),
            ],
            [
                port("rate", "Rate", "Rate", RackSignalType.Control, 0.27, InputRow),
                port("reset", "Reset", "Reset", RackSignalType.Gate, 0.73, InputRow),
            ],
            [
                port("sine", "Sine", "Sinus", RackSignalType.Control, 0.27, OutputRow),
                port("pulse", "Pulse", "Puls", RackSignalType.Control, 0.73, OutputRow),
            ],
            descriptor => new RackLfoProcessor(descriptor))
        {
            Display = RackDisplayKind.Lfo,
            Description = new("Low-frequency oscillator ±5 V. With Sync the rate is a note value of the song tempo.", "Langsamer Oszillator ±5 V. Mit „Takt“ ist die Rate ein Notenwert zum Songtempo."),
        });

        all.Add(new RackModuleDescriptor(
            "function", new("Function", "Funktion"), RackModuleGroup.Modulation, 8,
            [
                logKnob("rise", "Rise", "Rise", 1.0, 10_000.0, 100.0, RackValueFormat.Milliseconds, 0.3, KnobRowLarge, isLarge: true),
                logKnob("fall", "Fall", "Fall", 1.0, 10_000.0, 300.0, RackValueFormat.Milliseconds, 0.7, KnobRowLarge, isLarge: true),
                knob("curve", "Curve", "Kurve", -1.0, 1.0, 0.0, RackValueFormat.BipolarPercent, 0.3, KnobRowSmall),
                toggle("cycle", "Cycle", "Cycle", false, 0.7, KnobRowSmall),
            ],
            [
                port("signal", "Signal", "Signal", RackSignalType.Control, 0.3, InputRow),
                port("trigger", "Trig", "Trig", RackSignalType.Gate, 0.72, InputRow),
            ],
            [
                port("out", "Out", "Out", RackSignalType.Control, 0.3, OutputRow),
                port("end", "End", "Ende", RackSignalType.Gate, 0.72, OutputRow),
            ],
            descriptor => new RackFunctionProcessor(descriptor))
        {
            Display = RackDisplayKind.Function,
            Description = new("Rise/fall function generator: envelope on trigger, LFO with Cycle, slew limiter for a signal.", "Anstieg/Abfall-Generator: Hüllkurve per Trigger, LFO mit „Cycle“, Slew-Begrenzer für ein Signal."),
        });

        all.Add(new RackModuleDescriptor(
            "clock", new("Clock", "Clock"), RackModuleGroup.Sequencing, 6,
            [knob("division", "Division", "Teiler", 0.0, 3.0, 2.0, RackValueFormat.Choice, 0.5, KnobRowLarge) with { IsInteger = true, Choices = same(RackClockProcessor.DivisionLabels) }],
            [],
            [
                port("double", "×2", "×2", RackSignalType.Gate, 0.5, 160.0),
                port("base", "1", "1", RackSignalType.Gate, 0.5, 207.0),
                port("quarter", "/4", "/4", RackSignalType.Gate, 0.5, OutputRow),
            ],
            descriptor => new RackClockProcessor(descriptor))
        {
            Display = RackDisplayKind.Clock,
            OutputZoneTop = 134.0,
            Description = new("Clock in song tempo: the base note value, twice as fast and a quarter as fast. Follows the song position.", "Takt im Songtempo: der Grundwert, doppelt so schnell und ein Viertel so schnell. Folgt der Stelle im Lied."),
        });

        List<RackParameterDescriptor> sequencerParameters = [];
        int[] defaultSteps = [0, 12, 7, 3, 0, 12, 10, 7];
        for (int step = 0; step < RackSequencerProcessor.StepCount; step++)
        {
            string number = (step + 1).ToString(CultureInfo.InvariantCulture);
            sequencerParameters.Add(knob("step" + number, number, number, -12.0, 24.0, defaultSteps[step], RackValueFormat.Semitones, ((step % 4) + 0.5) / 4.0, 96.0 + (step / 4 * 46.0)) with { IsInteger = true });
        }

        for (int step = 0; step < RackSequencerProcessor.StepCount; step++)
        {
            string number = (step + 1).ToString(CultureInfo.InvariantCulture);
            sequencerParameters.Add(new RackParameterDescriptor("gate" + number, new("Gate " + number, "Gate " + number), 0.0, 1.0, 1.0, RackControlKind.Step, RackValueFormat.Plain, (step + 0.5) / 8.0, 182.0) { IsInteger = true });
        }

        sequencerParameters.Add(choice("length", "Length", "Länge", 7, 0.125, 208.0, [.. Enumerable.Range(1, 8).Select(length => new LocalizedName(length.ToString(CultureInfo.InvariantCulture) + " st", length.ToString(CultureInfo.InvariantCulture) + " Sch"))]));
        sequencerParameters.Add(choice("direction", "Direction", "Richtung", 0, 0.375, 208.0, new("Fwd", "Vor"), new("Back", "Rück"), new("Pend", "Pendel"), new("Rand", "Zufall")));
        sequencerParameters.Add(choice("mode", "Mode", "Betrieb", 0, 0.625, 208.0, new("Free", "Frei"), new("Key", "Taste")));
        sequencerParameters.Add(choice("rate", "Rate", "Takt", 1, 0.875, 208.0, same(RackSequencerProcessor.RateLabels)));
        all.Add(new RackModuleDescriptor(
            "sequencer", new("Sequencer", "Sequenzer"), RackModuleGroup.Sequencing, 16,
            sequencerParameters,
            [
                port("clock", "Clock", "Clock", RackSignalType.Gate, 0.12, OutputRow),
                port("reset", "Reset", "Reset", RackSignalType.Gate, 0.32, OutputRow),
                port("transpose", "Transpose", "Transponieren", RackSignalType.Pitch, 0.0, 0.0, MidiPitchNormal) with { IsHidden = true },
                port("run", "Run", "Lauf", RackSignalType.Gate, 0.0, 0.0, MidiGateNormal) with { IsHidden = true },
            ],
            [
                port("pitch", "Pitch", "Ton", RackSignalType.Pitch, 0.6, OutputRow),
                port("gate", "Gate", "Gate", RackSignalType.Gate, 0.86, OutputRow),
            ],
            descriptor => new RackSequencerProcessor(descriptor))
        {
            Display = RackDisplayKind.Sequencer,
            OutputZoneLeft = 0.46,
            Description = new("8-step sequencer. Mode Key: runs while a key is held, restarts on each new key and is transposed by it (C4 = as set).", "Sequenzer mit acht Schritten. Betrieb „Taste“: läuft, solange eine Taste gehalten wird, beginnt bei jedem Anschlag neu und wird von ihr transponiert (C4 = wie eingestellt)."),
        });

        all.Add(createMatrixSequencer());

        string[] noteNames = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
        all.Add(new RackModuleDescriptor(
            "quantizer", new("Quantizer", "Quantisierer"), RackModuleGroup.Sequencing, 6,
            [
                knob("transpose", "Transp.", "Transp.", -12.0, 12.0, 0.0, RackValueFormat.Semitones, 0.5, 92.0) with { IsInteger = true },
                choice("scale", "Scale", "Tonleiter", 2, 0.5, 136.0, new("Chrom", "Chrom"), new("Major", "Dur"), new("Minor", "Moll"), new("Pent+", "Pent+"), new("Pent−", "Pent−"), new("Dorian", "Dorisch"), new("Phryg", "Phryg")),
                choice("root", "Root", "Grundton", 9, 0.5, 160.0, same(noteNames)),
            ],
            [port("cv", "CV", "CV", RackSignalType.Control, 0.5, InputRow)],
            [port("pitch", "Pitch", "Tonhöhe", RackSignalType.Pitch, 0.5, OutputRow)],
            descriptor => new RackQuantizerProcessor(descriptor))
        {
            Display = RackDisplayKind.Quantizer,
            Description = new("Rounds a voltage to the nearest note of a scale (1 V/oct).", "Rundet eine Spannung auf den nächsten Ton einer Tonleiter (1 V/Okt)."),
        });

        all.Add(new RackModuleDescriptor(
            "sampleHold", new("Sample & Hold", "Sample & Hold"), RackModuleGroup.Sequencing, 4,
            [],
            [
                port("signal", "Signal", "Signal", RackSignalType.Control, 0.5, 120.0, new RackNormal(null, null, 0.0, new("← Noise", "← Rauschen"))),
                port("trigger", "Trig", "Trig", RackSignalType.Gate, 0.5, InputRow - 12.0),
            ],
            [port("out", "Out", "Out", RackSignalType.Control, 0.5, OutputRow)],
            descriptor => new RackSampleHoldProcessor(descriptor))
        {
            PanelName = new("S & H", "S & H"),
            Description = new("Holds the input on each trigger – without a cable random voltages from internal noise.", "Hält bei jedem Trigger den Eingang fest – ohne Kabel zufällige Spannungen aus internem Rauschen."),
        });

        all.Add(new RackModuleDescriptor(
            "wavefolder", new("Wavefolder", "Wavefolder"), RackModuleGroup.Effects, 6,
            [
                knob("fold", "Fold", "Falten", 0.0, 1.0, 0.3, RackValueFormat.Percent, 0.5, KnobRowLarge, isLarge: true),
                knob("symmetry", "Symmetry", "Symmetrie", -1.0, 1.0, 0.0, RackValueFormat.BipolarPercent, 0.5, KnobRowSmall),
            ],
            [
                port("audio", "Audio", "Audio", RackSignalType.Audio, 0.3, InputRow),
                port("fold", "Fold", "Falten", RackSignalType.Control, 0.72, InputRow),
            ],
            [port("out", "Out", "Out", RackSignalType.Audio, 0.5, OutputRow)],
            descriptor => new RackWavefolderProcessor(descriptor))
        {
            Display = RackDisplayKind.Wavefolder,
            Description = new("West-coast wavefolder: folds the waveform back for bright, glassy overtones.", "Wavefolder im Westküsten-Stil: faltet die Welle zurück – helle, gläserne Obertöne."),
        });

        all.Add(new RackModuleDescriptor(
            "ringmod", new("Ring Mod", "Ringmod"), RackModuleGroup.Effects, 4,
            [],
            [
                port("x", "X", "X", RackSignalType.Audio, 0.5, 120.0),
                port("y", "Y", "Y", RackSignalType.Audio, 0.5, InputRow - 12.0),
            ],
            [port("out", "Out", "Out", RackSignalType.Audio, 0.5, OutputRow)],
            descriptor => new RackRingModulatorProcessor(descriptor))
        {
            Description = new("Ring modulator: multiplies two signals – bells, metal and robot voices.", "Ringmodulator: multipliziert zwei Signale – Glocken, Metall und Roboterstimmen."),
        });

        all.Add(new RackModuleDescriptor(
            "delay", new("Delay", "Delay"), RackModuleGroup.Effects, 8,
            [
                logKnob("time", "Time", "Zeit", 1.0, 2_000.0, 375.0, RackValueFormat.Milliseconds, 0.3, KnobRowLarge, isLarge: true),
                knob("feedback", "Feedback", "Feedback", 0.0, 0.95, 0.4, RackValueFormat.Percent, 0.7, KnobRowLarge, isLarge: true),
                knob("mix", "Mix", "Mix", 0.0, 1.0, 0.3, RackValueFormat.Percent, 0.3, KnobRowSmall),
                toggle("sync", "Sync", "Takt", false, 0.7, KnobRowSmall),
            ],
            [
                port("audio", "Audio", "Audio", RackSignalType.Audio, 0.3, InputRow),
                port("time", "Time", "Zeit", RackSignalType.Control, 0.72, InputRow),
            ],
            [port("out", "Out", "Out", RackSignalType.Audio, 0.5, OutputRow)],
            descriptor => new RackDelayProcessor(descriptor))
        {
            Display = RackDisplayKind.Delay,
            Description = new("Echo up to 2 s with feedback, in ms or synced to the song tempo.", "Echo bis 2 s mit Rückkopplung, in ms oder im Songtempo."),
        });

        all.Add(new RackModuleDescriptor(
            "compressor", new("Compressor", "Compressor"), RackModuleGroup.Effects, 18,
            [
                knob("ratio", "Ratio", "Ratio", 0.0, 1.0, 0.25, RackValueFormat.Ratio, 0.15, 96.0, isLarge: true),
                knob("threshold", "Threshold", "Schwelle", -30.0, 17.0, 0.0, RackValueFormat.Decibels, 0.42, 96.0, isLarge: true),
                knob("gain", "Gain", "Gain", -30.0, 20.0, 0.0, RackValueFormat.GainDecibels, 0.69, 96.0, isLarge: true),
                toggle("warm", "Warm", "Warm", false, 0.9, 84.0) with { ButtonWidth = 30.0 },
                toggle("bypass", "Bypass", "Bypass", false, 0.9, 110.0) with { ButtonWidth = 30.0 },
                logKnob("attack", "Attack", "Attack", 1.0, 500.0, 15.0, RackValueFormat.Milliseconds, 0.12, KnobRowSmall),
                logKnob("release", "Release", "Release", 5.0, 3_500.0, 150.0, RackValueFormat.Milliseconds, 0.32, KnobRowSmall),
                logKnob("cutoff", "SC Filter", "SC-Filter", 10.0, 9_000.0, 10.0, RackValueFormat.Hertz, 0.52, KnobRowSmall),
                choice("filter", "Filter", "Filter", 1, 0.72, KnobRowSmall, new("LP", "TP"), new("HP", "HP")) with { ButtonWidth = 26.0 },
            ],
            [
                port("sidechain", "SC In", "SC In", RackSignalType.Audio, 0.1, InputRow),
                port("gain", "Gain", "Gain", RackSignalType.Control, 0.3, InputRow),
                port("attack", "Atk", "Atk", RackSignalType.Control, 0.5, InputRow),
                port("release", "Rel", "Rel", RackSignalType.Control, 0.7, InputRow),
                port("cutoff", "Cutoff", "Cutoff", RackSignalType.Control, 0.9, InputRow),
                port("left", "L", "L", RackSignalType.Audio, 0.1, OutputRow),
                port("right", "R", "R", RackSignalType.Audio, 0.27, OutputRow, new RackNormal(null, null, 0.0, new("← L", "← L"))),
            ],
            [
                port("envelope", "Env", "Env", RackSignalType.Control, 0.55, OutputRow),
                port("leftOut", "L", "L", RackSignalType.Audio, 0.73, OutputRow),
                port("rightOut", "R", "R", RackSignalType.Audio, 0.9, OutputRow),
            ],
            descriptor => new RackCompressorProcessor(descriptor))
        {
            Display = RackDisplayKind.Compressor,
            OutputZoneTop = 234.0,
            OutputZoneLeft = 0.42,
            Description = new(
                "Stereo compressor with side-chain filter: ratio from off through limiting into over-compression, Warm saturation, bypass, gain-reduction output. With Gain off, the Gain CV turns it into a stereo VCA.",
                "Stereo-Kompressor mit Seitenketten-Filter: Ratio von Aus über Limit bis in die Überkompression, Warm-Sättigung, Bypass, Ausgang der Pegelreduktion. Mit Gain auf Aus macht die Gain-CV ihn zum Stereo-VCA."),
        });

        all.Add(new RackModuleDescriptor(
            "vocoder", new("Vocoder", "Vocoder"), RackModuleGroup.Effects, 28,
            [
                knob("formant", "Formant", "Formant", -12.0, 12.0, 0.0, RackValueFormat.Semitones, 0.08, KnobRowLarge, isLarge: true),
                knob("unvoiced", "S sounds", "S-Laute", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.25, KnobRowLarge, isLarge: true),
                knob("clarity", "Clarity", "Klarheit", 0.0, 1.0, 0.7, RackValueFormat.Percent, 0.42, KnobRowLarge, isLarge: true),
                logKnob("attack", "Attack", "Attack", 0.5, 200.0, 3.0, RackValueFormat.Milliseconds, 0.58, KnobRowLarge, isLarge: true),
                logKnob("release", "Release", "Release", 5.0, 2_000.0, 22.0, RackValueFormat.Milliseconds, 0.75, KnobRowLarge, isLarge: true),
                knob("width", "Width", "Breite", 0.0, 1.0, 0.3, RackValueFormat.Percent, 0.92, KnobRowLarge, isLarge: true),
                choice("bands", "Bands", "Bänder", 3, 0.14, KnobRowSmall, same([.. VocoderSettings.BandCounts.Select(count => count.ToString(CultureInfo.InvariantCulture))])) with { ButtonWidth = 40.0 },
                choice("character", "Filter", "Filter", 0, 0.38, KnobRowSmall, new("Clear", "Klar"), new("Classic", "Klassisch"), new("Soft", "Weich")) with { ButtonWidth = 60.0 },
                choice("mapping", "Bands order", "Bandfolge", 0, 0.62, KnobRowSmall, new("Straight", "Gerade"), new("Reversed", "Gedreht"), new("Shuffled", "Gemischt")) with { ButtonWidth = 60.0 },
                toggle("hold", "Hold", "Halten", false, 0.86, KnobRowSmall) with { ButtonWidth = 44.0 },
            ],
            [
                port("left", "Carrier L", "Träger L", RackSignalType.Audio, 0.1, InputRow),
                port("right", "R", "R", RackSignalType.Audio, 0.26, InputRow, new RackNormal(null, null, 0.0, new("← L", "← L"))),
                port("voice", "Voice", "Stimme", RackSignalType.Audio, 0.42, InputRow),
                port("formant", "Formant", "Formant", RackSignalType.Control, 0.58, InputRow),
                port("clarity", "Clarity", "Klarheit", RackSignalType.Control, 0.74, InputRow),
                port("hold", "Hold", "Halten", RackSignalType.Gate, 0.9, InputRow),
            ],
            [
                port("left", "L", "L", RackSignalType.Audio, 0.1, OutputRow),
                port("right", "R", "R", RackSignalType.Audio, 0.26, OutputRow),
                port("unvoiced", "S gate", "S-Gate", RackSignalType.Gate, 0.42, OutputRow),
                port("low", "Lows", "Tiefen", RackSignalType.Control, 0.58, OutputRow),
                port("middle", "Mids", "Mitten", RackSignalType.Control, 0.74, OutputRow),
                port("high", "Highs", "Höhen", RackSignalType.Control, 0.9, OutputRow),
            ],
            descriptor => new RackVocoderProcessor(descriptor))
        {
            Display = RackDisplayKind.Vocoder,
            Description = new("Vocoder: the voice shapes the carrier in 8 to 40 bands. Any signal can be carrier or voice. S sounds, lows, mids and highs of the voice come out as control voltages. Formant: 1 V = 12 semitones.", "Vocoder: Die Stimme formt den Träger in 8 bis 40 Bändern. Jedes Signal kann Träger oder Stimme sein. S-Laute, Tiefen, Mitten und Höhen der Stimme gibt es als Steuerspannung. Formant: 1 V = 12 Halbtöne."),
        });

        all.Add(new RackModuleDescriptor(
            "scope", new("Oscilloscope", "Oszilloskop"), RackModuleGroup.Utilities, 12,
            [
                logKnob("time", "Time", "Zeit", 1.0, 2_000.0, 20.0, RackValueFormat.Milliseconds, 0.2, 180.0),
                logKnob("height", "Height", "Höhe", 1.0, 12.0, 6.0, RackValueFormat.Volts, 0.5, 180.0),
                choice("trigger", "Trigger", "Trigger", 0, 0.8, 180.0, new("Auto", "Auto"), new("Edge", "Flanke"), new("Free", "Frei")),
            ],
            [port("signal", "Signal", "Signal", RackSignalType.Audio, 0.28, 240.0, new RackNormal(OutputType, "monitorLeft", 0.0, new("← Output", "← Ausgang")))],
            [port("through", "Thru", "Durch", RackSignalType.Audio, 0.74, 240.0)],
            descriptor => new RackScopeProcessor(descriptor))
        {
            Display = RackDisplayKind.Scope,
            OutputZoneTop = 212.0,
            OutputZoneLeft = 0.5,
            Description = new("Shows the rack output – or any signal you patch into Signal. Double-click to enlarge.", "Zeigt das Ausgangssignal des Racks – oder jedes Signal, das in „Signal“ steckt. Doppelklick vergrößert."),
        });

        return all;
    }

    // Matrix-Sequenzer (32 HP): vier Reihen zu 16 Schritten; Regler und Gate-Tasten zeigen die bearbeitete Reihe.
    private static RackModuleDescriptor createMatrixSequencer()
    {
        const double Scale = 1.5;
        int[][] defaultSteps =
        [
            [0, 12, 7, 3, 0, 10, 7, 12, 0, 12, 7, 3, 5, 15, 12, 10],
            [0, 0, 12, 0, 7, 0, 10, 0, 0, 0, 12, 0, 5, 0, 3, 0],
            [0, 3, 7, 10, 12, 15, 19, 22, 24, 22, 19, 15, 12, 10, 7, 3],
            [-12, 0, -12, 0, -5, 7, -7, 5, -12, 0, -12, 0, -2, 10, -5, 7],
        ];
        List<RackParameterDescriptor> parameters = [];
        for (int step = 0; step < RackMatrixSequencerProcessor.StepCount; step++)
        {
            string number = (step + 1).ToString(CultureInfo.InvariantCulture);
            parameters.Add(knob("view" + number, number, number, -12.0, 24.0, 0.0, RackValueFormat.Semitones, ((step % 8) + 0.5) / 8.0, (step < 8 ? 182.0 : 252.0) / Scale)
                with { IsInteger = true, ViewOf = "step#" + number });
        }

        for (int step = 0; step < RackMatrixSequencerProcessor.StepCount; step++)
        {
            string number = (step + 1).ToString(CultureInfo.InvariantCulture);
            parameters.Add(new RackParameterDescriptor("viewGate" + number, new("Gate " + number, "Gate " + number), 0.0, 1.0, 1.0, RackControlKind.Step, RackValueFormat.Plain, (step + 0.5) / 16.0, 298.0 / Scale)
            { IsInteger = true, ViewOf = "gate#" + number });
        }

        for (int row = 0; row < RackMatrixSequencerProcessor.RowCount; row++)
        {
            string letter = RackMatrixSequencerProcessor.RowLetter(row);
            for (int step = 0; step < RackMatrixSequencerProcessor.StepCount; step++)
            {
                string number = (step + 1).ToString(CultureInfo.InvariantCulture);
                parameters.Add(new RackParameterDescriptor("step" + letter + number, new(letter + number, letter + number), -12.0, 24.0, defaultSteps[row][step], RackControlKind.Hidden, RackValueFormat.Semitones, 0.5, 0.0) { IsInteger = true });
                parameters.Add(new RackParameterDescriptor("gate" + letter + number, new("Gate " + letter + number, "Gate " + letter + number), 0.0, 1.0, 1.0, RackControlKind.Hidden, RackValueFormat.Plain, 0.5, 0.0) { IsInteger = true });
            }
        }

        parameters.Add(new RackParameterDescriptor("editRow", new("Row", "Reihe"), 0.0, 3.0, 0.0, RackControlKind.Segment, RackValueFormat.Choice, 99.0 / 525.0, 136.0 / Scale)
        { IsInteger = true, Choices = same("A", "B", "C", "D"), ButtonWidth = 40.0 / Scale });
        parameters.Add(toggle("follow", "Follow", "Folgen", false, 228.0 / 525.0, 136.0 / Scale) with { ButtonWidth = 64.0 / Scale });
        parameters.Add(choice("rowMode", "Rows", "Reihen", 0, 410.0 / 525.0, 136.0 / Scale,
            new("Manual", "Manuell"), new("Chain A–B", "Kette A–B"), new("Chain A–C", "Kette A–C"), new("Chain A–D", "Kette A–D"), new("CV", "CV"), new("Key", "Taste")) with { ButtonWidth = 96.0 / Scale });
        parameters.Add(choice("length", "Length", "Länge", 15, 36.0 / 525.0, 334.0 / Scale,
            [.. Enumerable.Range(1, 16).Select(length => new LocalizedName(length.ToString(CultureInfo.InvariantCulture) + " st", length.ToString(CultureInfo.InvariantCulture) + " Sch"))]));
        parameters.Add(choice("direction", "Direction", "Richtung", 0, 98.0 / 525.0, 334.0 / Scale, new("Fwd", "Vor"), new("Back", "Rück"), new("Pend", "Pendel"), new("Rand", "Zufall")));
        parameters.Add(choice("mode", "Mode", "Betrieb", 1, 160.0 / 525.0, 334.0 / Scale, new("Free", "Frei"), new("Key", "Taste")));
        parameters.Add(choice("rate", "Rate", "Takt", 1, 222.0 / 525.0, 334.0 / Scale, same(RackSequencerProcessor.RateLabels)));

        double zoneLeft = 0.58;
        double outputStart = (5.0 + (zoneLeft * 515.0) + 34.0) / 525.0;
        return new RackModuleDescriptor(
            "matrixSequencer", new("Matrix Sequencer", "Matrix-Sequenzer"), RackModuleGroup.Sequencing, 32,
            parameters,
            [
                port("clock", "Clock", "Clock", RackSignalType.Gate, 32.0 / 525.0, OutputRow),
                port("reset", "Reset", "Reset", RackSignalType.Gate, 94.0 / 525.0, OutputRow),
                port("row", "Row", "Reihe", RackSignalType.Control, 156.0 / 525.0, OutputRow),
                port("next", "Next", "Weiter", RackSignalType.Gate, 218.0 / 525.0, OutputRow),
                port("transpose", "Transpose", "Transponieren", RackSignalType.Pitch, 0.0, 0.0, MidiPitchNormal) with { IsHidden = true },
                port("run", "Run", "Lauf", RackSignalType.Gate, 0.0, 0.0, MidiGateNormal) with { IsHidden = true },
            ],
            [
                port("pitch", "Pitch", "Ton", RackSignalType.Pitch, outputStart, OutputRow),
                port("gate", "Gate", "Gate", RackSignalType.Gate, outputStart + (66.0 / 525.0), OutputRow),
                port("end", "End", "Ende", RackSignalType.Gate, outputStart + (132.0 / 525.0), OutputRow),
            ],
            descriptor => new RackMatrixSequencerProcessor(descriptor))
        {
            Display = RackDisplayKind.Matrix,
            DisplayHeight = 78.0 / Scale,
            OutputZoneTop = 352.0 / Scale,
            OutputZoneLeft = zoneLeft,
            ViewRowParameter = "editRow",
            ViewFollowParameter = "follow",
            Description = new(
                "16 steps in four rows A–D. Switch rows by hand, as a chain, by CV or with the key's octave; the knobs show the row being edited.",
                "16 Schritte in vier Reihen A–D. Reihen wechseln von Hand, als Kette, per CV oder mit der Oktave der Taste; die Regler zeigen die bearbeitete Reihe."),
        };
    }
}
