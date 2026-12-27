namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Welche Taste ein monofoner Synth spielt, wenn mehrere gehalten werden.</summary>
public enum NotePriority
{
    /// <summary>Zuletzt gedrückte Taste.</summary>
    Last,

    /// <summary>Tiefste Taste (Minimoog).</summary>
    Lowest,

    /// <summary>Höchste Taste.</summary>
    Highest,
}

/// <summary>Verlauf des Portamentos.</summary>
public enum GlideCurve
{
    /// <summary>Exponentiell wie ein RC-Glied (Moog): schnell los, sanft ankommen.</summary>
    Exponential,

    /// <summary>Linear, jede Strecke braucht dieselbe Zeit.</summary>
    LinearTime,

    /// <summary>Linear mit fester Geschwindigkeit: die Gleitzeit gilt pro Oktave.</summary>
    LinearRate,
}

/// <summary>Färbung der Ausgangsstufe.</summary>
public enum OutputColor
{
    /// <summary>Sauber.</summary>
    Clean,

    /// <summary>Warm: sanfte Transistor-Sättigung, leicht gedämpfte Höhen.</summary>
    Warm,

    /// <summary>Band: stärkere, asymmetrische Sättigung und weichere Höhen.</summary>
    Tape,
}

/// <summary>Wellenform der LFOs von AF Mono.</summary>
public enum MonoLfoWaveform
{
    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Sägezahn steigend.</summary>
    SawUp,

    /// <summary>Sägezahn fallend.</summary>
    SawDown,

    /// <summary>Rechteck.</summary>
    Square,

    /// <summary>Zufallsstufen (Sample &amp; Hold).</summary>
    SampleAndHold,

    /// <summary>Weicher Zufall.</summary>
    SmoothRandom,
}

/// <summary>Achse des X/Y-Pads.</summary>
public enum PadAxis
{
    /// <summary>Waagerecht.</summary>
    X,

    /// <summary>Senkrecht.</summary>
    Y,

    /// <summary>Dritte Achse (Mausrad).</summary>
    Z,
}

/// <summary>Was das Pad steuert.</summary>
public enum PadMode
{
    /// <summary>Je Achse bis zu drei zugewiesene Ziele.</summary>
    Assign,

    /// <summary>Überblendung zwischen vier kompletten Klängen in den Ecken.</summary>
    Morph,
}

/// <summary>Verhalten des Pads beim Loslassen der Maus.</summary>
public enum PadReleaseBehavior
{
    /// <summary>Punkt bleibt stehen.</summary>
    Hold,

    /// <summary>Federt zur Mitte zurück.</summary>
    SpringToCenter,

    /// <summary>Federt zum Ausgangspunkt zurück.</summary>
    SpringToStart,
}

/// <summary>Quelle der Modulation.</summary>
public enum MonoModulationSource
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>LFO 1 (−1 … +1).</summary>
    Lfo1,

    /// <summary>LFO 2 (−1 … +1).</summary>
    Lfo2,

    /// <summary>Filter-Hüllkurve (0 … 1).</summary>
    FilterEnvelope,

    /// <summary>Lautstärke-Hüllkurve (0 … 1).</summary>
    AmplitudeEnvelope,

    /// <summary>Oszillator 3 als Modulator (−1 … +1).</summary>
    Oscillator3,

    /// <summary>Gefiltertes Rauschen (−1 … +1).</summary>
    Noise,

    /// <summary>Mod-Mix des Model D: Osc 3 und Rauschen gemischt (−1 … +1).</summary>
    ModMix,

    /// <summary>Anschlagstärke (0 … 1).</summary>
    Velocity,

    /// <summary>Druck/Aftertouch (0 … 1).</summary>
    Aftertouch,

    /// <summary>Modulationsrad (0 … 1).</summary>
    ModWheel,

    /// <summary>Tonhöhenrad (−1 … +1).</summary>
    PitchBend,

    /// <summary>Tastenlage (−1 … +1, C3 = 0).</summary>
    KeyTrack,

    /// <summary>Pad X (0 … 1).</summary>
    PadX,

    /// <summary>Pad Y (0 … 1).</summary>
    PadY,

    /// <summary>Pad Z (0 … 1).</summary>
    PadZ,

    /// <summary>Zufallswert je Anschlag (−1 … +1).</summary>
    RandomPerNote,

    /// <summary>Blaswandler (0 … 1).</summary>
    Breath,

    /// <summary>Pegel der Stimme (Vocoder) (0 … 1).</summary>
    VoiceLevel,

    /// <summary>Zischlaut der Stimme (0 … 1).</summary>
    VoiceUnvoiced,

    /// <summary>Tonhöhe der Stimme (−1 … +1, C4 = 0).</summary>
    VoicePitch,
}

/// <summary>Ziel der Modulation; die Menge ±1 entspricht dem angegebenen Bereich.</summary>
public enum MonoModulationDestination
{
    /// <summary>Keines.</summary>
    None,

    /// <summary>Tonhöhe aller Oszillatoren (±24 Halbtöne).</summary>
    Pitch,

    /// <summary>Tonhöhe Oszillator 1 (±24 Halbtöne).</summary>
    Oscillator1Pitch,

    /// <summary>Tonhöhe Oszillator 2 (±24 Halbtöne).</summary>
    Oscillator2Pitch,

    /// <summary>Tonhöhe Oszillator 3 (±24 Halbtöne).</summary>
    Oscillator3Pitch,

    /// <summary>Wellenform aller Oszillatoren (±2 Stufen).</summary>
    Shape,

    /// <summary>Wellenform Oszillator 1 (±2).</summary>
    Oscillator1Shape,

    /// <summary>Wellenform Oszillator 2 (±2).</summary>
    Oscillator2Shape,

    /// <summary>Pulsbreite aller Oszillatoren (±0,45).</summary>
    PulseWidth,

    /// <summary>Lineare FM Osc 1 → Osc 2 (±1).</summary>
    Oscillator2Fm,

    /// <summary>Pegel Oszillator 1 (±1).</summary>
    Oscillator1Level,

    /// <summary>Pegel Oszillator 2 (±1).</summary>
    Oscillator2Level,

    /// <summary>Pegel Oszillator 3 (±1).</summary>
    Oscillator3Level,

    /// <summary>Pegel Sub-Oszillator (±1).</summary>
    SubLevel,

    /// <summary>Pegel Rauschen (±1).</summary>
    NoiseLevel,

    /// <summary>Rückkopplung (±1).</summary>
    Feedback,

    /// <summary>Mixer-Sättigung (±1).</summary>
    MixerDrive,

    /// <summary>Grenzfrequenz (±5 Oktaven).</summary>
    Cutoff,

    /// <summary>Resonanz (±1).</summary>
    Resonance,

    /// <summary>Filter-Drive (±6).</summary>
    FilterDrive,

    /// <summary>Hochpass im MS-Charakter (±5 Oktaven).</summary>
    HighPassCutoff,

    /// <summary>Form des Multimode-Filters (±3).</summary>
    MultimodeMorph,

    /// <summary>Abstand des Dual-Ladders (±3 Oktaven).</summary>
    Spacing,

    /// <summary>Lautstärke (±1, multiplikativ).</summary>
    Amplitude,

    /// <summary>Tempo LFO 1 (±4 Oktaven).</summary>
    Lfo1Rate,

    /// <summary>Tempo LFO 2 (±4 Oktaven).</summary>
    Lfo2Rate,

    /// <summary>Formant des Vocoders (±12 Halbtöne).</summary>
    VocoderFormant,

    /// <summary>Klarheit des Vocoders (±1).</summary>
    VocoderClarity,

    /// <summary>Zischlaute des Vocoders (±1).</summary>
    VocoderUnvoiced,

    /// <summary>Original-Anteil des Vocoders (±1).</summary>
    VocoderOriginal,
}

/// <summary>Einstellungen eines LFOs.</summary>
public sealed class MonoLfoSettings
{
    /// <summary>Kleinste Frequenz.</summary>
    public const double MinimumRateHz = 0.01;

    /// <summary>Größte Frequenz (bis in den Audiobereich wie beim Subsequent 37).</summary>
    public const double MaximumRateHz = 1_000.0;

    /// <summary>Wellenform.</summary>
    public MonoLfoWaveform Waveform { get; set; } = MonoLfoWaveform.Triangle;

    /// <summary>Frequenz in Hz.</summary>
    public double RateHz { get; set; } = 5.0;

    /// <summary>Im Songtempo statt in Hz.</summary>
    public bool IsTempoSynced { get; set; }

    /// <summary>Notenwert im Tempo (Index in <see cref="Fm.FmLfoSettings.SyncDivisionBeats"/>).</summary>
    public int SyncDivision { get; set; } = 7;

    /// <summary>Beginnt bei jedem Anschlag neu.</summary>
    public bool IsKeyReset { get; set; }

    /// <summary>Einblenden nach dem Anschlag in ms.</summary>
    public double FadeInMilliseconds { get; set; }

    /// <summary>Wirksame Frequenz in Hz.</summary>
    public double EffectiveRateHz(double beatsPerMinute)
    {
        if (!IsTempoSynced)
        {
            return Math.Clamp(RateHz, MinimumRateHz, MaximumRateHz);
        }

        double[] divisions = Fm.FmLfoSettings.SyncDivisionBeats;
        double beats = divisions[Math.Clamp(SyncDivision, 0, divisions.Length - 1)];
        return Math.Max(1.0, beatsPerMinute) / 60.0 / beats;
    }

    /// <summary>Unabhängige Kopie.</summary>
    public MonoLfoSettings Clone() => (MonoLfoSettings)MemberwiseClone();
}

/// <summary>Ein Platz der Modulation: Quelle × (optional) Steuerung → Ziel mit Menge.</summary>
public sealed class MonoModulationSlot
{
    /// <summary>Quelle.</summary>
    public MonoModulationSource Source { get; set; }

    /// <summary>Steuert die Menge (z. B. Modulationsrad); None = fest.</summary>
    public MonoModulationSource Via { get; set; }

    /// <summary>Ziel.</summary>
    public MonoModulationDestination Destination { get; set; }

    /// <summary>Menge −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Wirkt (Quelle, Ziel und Menge gesetzt).</summary>
    public bool IsActive => Source != MonoModulationSource.None && Destination != MonoModulationDestination.None && Amount != 0.0;

    /// <summary>Unabhängige Kopie.</summary>
    public MonoModulationSlot Clone() => (MonoModulationSlot)MemberwiseClone();
}

/// <summary>Ein Ziel einer Pad-Achse.</summary>
public sealed class PadAssignment
{
    /// <summary>Achse.</summary>
    public PadAxis Axis { get; set; }

    /// <summary>Ziel.</summary>
    public MonoModulationDestination Destination { get; set; }

    /// <summary>Menge −1 … +1 bei voll ausgelenkter Achse.</summary>
    public double Amount { get; set; }

    /// <summary>Unabhängige Kopie.</summary>
    public PadAssignment Clone() => (PadAssignment)MemberwiseClone();
}

/// <summary>Einstellungen des X/Y-Pads, die AF Mono und AF Organ gemeinsam haben.</summary>
public interface IPadSoundSettings
{
    /// <summary>Zuweisung oder Morph.</summary>
    PadMode PadMode { get; set; }

    /// <summary>Verhalten beim Loslassen.</summary>
    PadReleaseBehavior PadReleaseBehavior { get; set; }

    /// <summary>Dauer des Zurückfederns in ms.</summary>
    double PadSpringMilliseconds { get; set; }

    /// <summary>Was das Pad spielt.</summary>
    PadPlayMode PadPlayMode { get; set; }

    /// <summary>Tonleiter.</summary>
    PadScale PadScale { get; set; }

    /// <summary>Note bzw. Grundton.</summary>
    int PadNoteNumber { get; set; }

    /// <summary>Physik-Modus: eine rollende Kugel bewegt X und Y.</summary>
    PadPhysicsSettings PadPhysics { get; set; }
}

/// <summary>Was das Pad beim Drücken spielt.</summary>
public enum PadPlayMode
{
    /// <summary>Nichts – das Pad moduliert nur.</summary>
    Off,

    /// <summary>Eine gehaltene Note (Drones, Effekte).</summary>
    Note,

    /// <summary>X wählt die Note aus einer Tonleiter über zwei Oktaven.</summary>
    Scale,

    /// <summary>X wählt einen Dreiklang aus der Tonleiter (Grundton, Terz und Quinte der Stufe).</summary>
    Chord,
}

/// <summary>Tonleitern für „Pad spielt“.</summary>
public enum PadScale
{
    /// <summary>Dur.</summary>
    Major,

    /// <summary>Natürliches Moll.</summary>
    Minor,

    /// <summary>Dur-Pentatonik.</summary>
    PentatonicMajor,

    /// <summary>Moll-Pentatonik.</summary>
    PentatonicMinor,

    /// <summary>Dorisch.</summary>
    Dorian,

    /// <summary>Blues.</summary>
    Blues,

    /// <summary>Harmonisch Moll.</summary>
    HarmonicMinor,

    /// <summary>Alle zwölf Halbtöne.</summary>
    Chromatic,
}

/// <summary>Noten des Pads im Tonleiter-Modus: X teilt sich in gleich breite Felder, eines je Tonleiterton.</summary>
public static class PadScales
{
    /// <summary>Umfang in Oktaven.</summary>
    public const int OctaveRange = 2;

    private static readonly int[] MajorSteps = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorSteps = [0, 2, 3, 5, 7, 8, 10];
    private static readonly int[] PentatonicMajorSteps = [0, 2, 4, 7, 9];
    private static readonly int[] PentatonicMinorSteps = [0, 3, 5, 7, 10];
    private static readonly int[] DorianSteps = [0, 2, 3, 5, 7, 9, 10];
    private static readonly int[] BluesSteps = [0, 3, 5, 6, 7, 10];
    private static readonly int[] HarmonicMinorSteps = [0, 2, 3, 5, 7, 8, 11];
    private static readonly int[] ChromaticSteps = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];

    /// <summary>Halbtonabstände einer Oktave.</summary>
    public static IReadOnlyList<int> Steps(PadScale scale) => scale switch
    {
        PadScale.Minor => MinorSteps,
        PadScale.PentatonicMajor => PentatonicMajorSteps,
        PadScale.PentatonicMinor => PentatonicMinorSteps,
        PadScale.Dorian => DorianSteps,
        PadScale.Blues => BluesSteps,
        PadScale.HarmonicMinor => HarmonicMinorSteps,
        PadScale.Chromatic => ChromaticSteps,
        _ => MajorSteps,
    };

    /// <summary>Anzahl der Felder (zwei Oktaven und der Grundton obendrauf).</summary>
    public static int ZoneCount(PadScale scale) => (Steps(scale).Count * OctaveRange) + 1;

    /// <summary>Feld zu einer waagerechten Lage 0 … 1.</summary>
    public static int ZoneAt(PadScale scale, double x)
    {
        int count = ZoneCount(scale);
        return Math.Clamp((int)Math.Floor(Math.Clamp(x, 0.0, 1.0) * count), 0, count - 1);
    }

    /// <summary>Halbtöne über dem Grundton für ein Feld.</summary>
    public static int OffsetOfZone(PadScale scale, int zone)
    {
        IReadOnlyList<int> steps = Steps(scale);
        int clamped = Math.Clamp(zone, 0, ZoneCount(scale) - 1);
        return ((clamped / steps.Count) * 12) + steps[clamped % steps.Count];
    }

    /// <summary>Note zu einer waagerechten Lage (Grundton = tiefste Note).</summary>
    public static int NoteAt(PadScale scale, int rootNote, double x) => Math.Clamp(rootNote + OffsetOfZone(scale, ZoneAt(scale, x)), 0, 127);

    /// <summary>
    /// Dreiklang zu einer waagerechten Lage: die Stufe unter dem Finger mit dem übernächsten und dem dritten
    /// Tonleiterton darüber (in Dur und Moll die leitereigenen Dreiklänge). Chromatisch: Dur-Dreiklang.
    /// </summary>
    public static int[] ChordAt(PadScale scale, int rootNote, double x)
    {
        int zone = ZoneAt(scale, x);
        if (scale == PadScale.Chromatic)
        {
            int note = rootNote + OffsetOfZone(scale, zone);
            return [Math.Clamp(note, 0, 127), Math.Clamp(note + 4, 0, 127), Math.Clamp(note + 7, 0, 127)];
        }

        IReadOnlyList<int> steps = Steps(scale);
        int ChordTone(int degree) => Math.Clamp(rootNote + ((degree / steps.Count) * 12) + steps[degree % steps.Count], 0, 127);
        return [ChordTone(zone), ChordTone(zone + 2), ChordTone(zone + 4)];
    }

    /// <summary>Das Feld ist ein Grundton.</summary>
    public static bool IsRootZone(PadScale scale, int zone) => zone % Steps(scale).Count == 0;
}
