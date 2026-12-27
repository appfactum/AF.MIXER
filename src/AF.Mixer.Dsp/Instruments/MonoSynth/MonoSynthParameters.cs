using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Wann das Portamento (Gleiten zwischen Tönen) aktiv ist.</summary>
public enum GlideMode
{
    /// <summary>Kein Gleiten.</summary>
    Off,

    /// <summary>Gleiten bei jedem neuen Ton.</summary>
    Always,

    /// <summary>Gleiten nur, wenn der neue Ton gebunden (legato) gespielt wird.</summary>
    LegatoOnly,
}

/// <summary>Form und Lage des Sub-Oszillators (folgt Oszillator 1).</summary>
public enum SubOscillatorMode
{
    /// <summary>Rechteck eine Oktave tiefer.</summary>
    SquareOneOctaveDown,

    /// <summary>Rechteck zwei Oktaven tiefer.</summary>
    SquareTwoOctavesDown,

    /// <summary>Schmaler Puls (25 %) zwei Oktaven tiefer – knurriger.</summary>
    PulseTwoOctavesDown,
}

/// <summary>Überabtastung des Klangkerns.</summary>
public enum OversamplingMode
{
    /// <summary>Vierfach (bei 88,2 kHz und mehr zweifach) – Standard.</summary>
    Standard,

    /// <summary>Zweifach (bei 88,2 kHz und mehr einfach) – spart Rechenzeit.</summary>
    Eco,
}

/// <summary>Einstellungen eines der drei Oszillatoren.</summary>
public sealed class OscillatorSettings
{
    /// <summary>Wellenform.</summary>
    public Waveform Waveform { get; set; } = Waveform.Sawtooth;

    /// <summary>Oktavlage −3 bis +3 (entspricht der Fußlage 32′ bis 2′).</summary>
    public int OctaveOffset { get; set; }

    /// <summary>Verstimmung in Halbtönen −12 bis +12.</summary>
    public int SemitoneOffset { get; set; }

    /// <summary>Feinverstimmung in Cent −50 bis +50.</summary>
    public double FineTuneCents { get; set; }

    /// <summary>Lautstärke im Mixer 0 bis 1.</summary>
    public double Level { get; set; } = 1.0;

    /// <summary>Pulsbreite 0,05 bis 0,95 (Wellenform Puls bzw. Form 3 bis 4).</summary>
    public double PulseWidth { get; set; } = 0.5;

    /// <summary>
    /// Stufenlose Wellenform 0 (Dreieck) – 1 (Haifisch) – 2 (Sägezahn) – 3 (Rechteck) – 4 (schmaler Puls).
    /// Null = aus <see cref="Waveform"/> abgeleitet (ältere Presets).
    /// </summary>
    public double? Shape { get; set; }

    /// <summary>Folgt der Tastatur (aus = feste Tonhöhe, z. B. Oszillator 3 als Modulator).</summary>
    public bool KeyboardTracking { get; set; } = true;

    /// <summary>Tieffrequenz-Bereich „LO“: sieben Oktaven tiefer, als Modulator (Model D).</summary>
    public bool IsLowRange { get; set; }

    /// <summary>Gleitet beim Portamento (je Oszillator abschaltbar).</summary>
    public bool Glides { get; set; } = true;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public OscillatorSettings Clone() => (OscillatorSettings)MemberwiseClone();
}

/// <summary>Zeiten und Pegel einer ADSR-Hüllkurve.</summary>
public sealed class EnvelopeSettings
{
    /// <summary>Anstiegszeit in ms.</summary>
    public double AttackMilliseconds { get; set; } = 3.0;

    /// <summary>Abfallzeit in ms.</summary>
    public double DecayMilliseconds { get; set; } = 400.0;

    /// <summary>Haltepegel 0 bis 1.</summary>
    public double SustainLevel { get; set; } = 0.7;

    /// <summary>Ausklingzeit in ms.</summary>
    public double ReleaseMilliseconds { get; set; } = 200.0;

    /// <summary>Verzögerung vor dem Anstieg in ms.</summary>
    public double DelayMilliseconds { get; set; }

    /// <summary>Haltezeit auf dem Spitzenpegel in ms.</summary>
    public double HoldMilliseconds { get; set; }

    /// <summary>Kurvenform 0 (linear) bis 1 (analog exponentiell).</summary>
    public double Curve { get; set; } = 1.0;

    /// <summary>
    /// Eigene Kurvenform für Abfall und Ausklang 0 … 1 (null = wie <see cref="Curve"/>). Kleinere Werte lassen den
    /// Ausklang nicht endlos auslaufen, sondern nach der eingestellten Zeit wirklich enden – wie die Hüllkurve des
    /// Juno-60, die auf ein Ziel knapp unter null zuläuft.
    /// </summary>
    public double? DecayCurve { get; set; }

    /// <summary>Wiederholt Anstieg und Abfall, solange die Taste gehalten wird.</summary>
    public bool IsLooping { get; set; }

    /// <summary>Zeiten nach Tonhöhe 0 … 1 (1 = eine Oktave höher halbiert die Zeiten).</summary>
    public double KeyTimeScaling { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public EnvelopeSettings Clone() => (EnvelopeSettings)MemberwiseClone();
}

/// <summary>
/// Alle Klangparameter von AF Mono, dem analog modellierten Mono-Synthesizer.
/// Aufbau wie beim Minimoog: drei Oszillatoren, Sub, Rauschen, Ringmodulator und Rückkopplung → Mixer mit Sättigung →
/// Ladder-Filter → Verstärker; alles bis zum Verstärker überabgetastet.
/// </summary>
public sealed class MonoSynthParameters : IPadSoundSettings
{
    /// <summary>Name eines eigenen Klangs (leer bei Werks-Presets).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs (Bass, Lead, Sequenz, Fläche, Percussion, Effekte).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Die drei Oszillatoren.</summary>
    public OscillatorSettings[] Oscillators { get; set; } =
    [
        new OscillatorSettings { Waveform = Waveform.Sawtooth, Level = 1.0 },
        new OscillatorSettings { Waveform = Waveform.Sawtooth, Level = 0.0, FineTuneCents = 7.0 },
        new OscillatorSettings { Waveform = Waveform.Pulse, Level = 0.0, OctaveOffset = -1 },
    ];

    /// <summary>Pegel des Rauschens 0 bis 1.</summary>
    public double NoiseLevel { get; set; }

    /// <summary>Farbe des Rauschens.</summary>
    public NoiseColor NoiseColor { get; set; } = NoiseColor.White;

    /// <summary>Pegel des Sub-Oszillators 0 bis 1.</summary>
    public double SubOscillatorLevel { get; set; }

    /// <summary>Form und Lage des Sub-Oszillators.</summary>
    public SubOscillatorMode SubOscillatorMode { get; set; } = SubOscillatorMode.SquareOneOctaveDown;

    /// <summary>Pegel des Ringmodulators (Oszillator 1 × Oszillator 2) 0 bis 1.</summary>
    public double RingModulatorLevel { get; set; }

    /// <summary>Rückkopplung vom Verstärker in den Mixer 0 bis 1 (Fülle bis Kreischen).</summary>
    public double FeedbackLevel { get; set; }

    /// <summary>
    /// Sättigung der Mixer-Summe 0 bis 1. 0 = sauber (Summe wird normiert), darüber übersteuern hohe Pegel den Mixer
    /// wie beim Model D.
    /// </summary>
    public double MixerDrive { get; set; }

    /// <summary>Oszillator 2 wird hart auf Oszillator 1 synchronisiert.</summary>
    public bool Oscillator2Sync { get; set; }

    /// <summary>Lineare Frequenzmodulation von Oszillator 2 durch Oszillator 1, 0 bis 1.</summary>
    public double Oscillator2FmAmount { get; set; }

    /// <summary>Überabtastung des Klangkerns.</summary>
    public OversamplingMode Oversampling { get; set; } = OversamplingMode.Standard;

    /// <summary>Grenzfrequenz des Filters in Hz.</summary>
    public double FilterCutoffHz { get; set; } = 1_200.0;

    /// <summary>Resonanz 0 bis 1.</summary>
    public double FilterResonance { get; set; } = 0.2;

    /// <summary>Eingangsverstärkung des Filters 1 bis 8 (mehr = mehr Sättigung).</summary>
    public double FilterDrive { get; set; } = 1.5;

    /// <summary>Flankensteilheit (nur Ladder).</summary>
    public LadderFilterSlope FilterSlope { get; set; } = LadderFilterSlope.FourPole;

    /// <summary>Filtercharakter: Ladder, MS, Curtis oder Multimode 12 dB.</summary>
    public FilterCharacter FilterCharacter { get; set; } = FilterCharacter.Ladder;

    /// <summary>Dual-Modus (nur Ladder): aus, zwei Tiefpässe parallel im Stereo oder Hochpass → Tiefpass.</summary>
    public DualFilterMode DualFilterMode { get; set; } = DualFilterMode.Off;

    /// <summary>
    /// Abstand im Dual-Modus in Oktaven −3 bis +3. Parallel: rechts um die Hälfte höher, links um die Hälfte tiefer.
    /// Seriell: Lage des Hochpasses relativ zum Tiefpass (negativ = darunter, 0 = Bandpass).
    /// </summary>
    public double FilterSpacingOctaves { get; set; }

    /// <summary>Grenzfrequenz des Hochpasses im MS-Charakter in Hz (20 = offen).</summary>
    public double HighPassCutoffHz { get; set; } = 20.0;

    /// <summary>Resonanz des Hochpasses im MS-Charakter 0 bis 1.</summary>
    public double HighPassResonance { get; set; }

    /// <summary>Form des Multimode-Filters: 0 Tiefpass, 1 Bandpass, 2 Hochpass, 3 Notch (stufenlos).</summary>
    public double MultimodeMorph { get; set; }

    /// <summary>Wie weit die Filter-Hüllkurve die Grenzfrequenz verschiebt, in Oktaven −6 bis +6.</summary>
    public double FilterEnvelopeAmountOctaves { get; set; } = 2.0;

    /// <summary>Tastaturverfolgung des Filters 0 bis 1 (1 = Grenzfrequenz folgt der Tonhöhe vollständig).</summary>
    public double FilterKeyTracking { get; set; } = 0.33;

    /// <summary>Hüllkurve des Filters.</summary>
    public EnvelopeSettings FilterEnvelope { get; set; } = new() { AttackMilliseconds = 2.0, DecayMilliseconds = 350.0, SustainLevel = 0.25, ReleaseMilliseconds = 220.0 };

    /// <summary>Hüllkurve der Lautstärke.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 2.0, DecayMilliseconds = 500.0, SustainLevel = 0.85, ReleaseMilliseconds = 150.0 };

    /// <summary>Gleitzeit in ms.</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Wann geglitten wird.</summary>
    public GlideMode GlideMode { get; set; } = GlideMode.LegatoOnly;

    /// <summary>Bei gebundenem Spiel die Hüllkurven nicht neu starten (klassisches Legato-Verhalten).</summary>
    public bool LegatoRetriggersEnvelopes { get; set; }

    /// <summary>Einfluss der Anschlagstärke auf die Lautstärke 0 bis 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.3;

    /// <summary>Einfluss der Anschlagstärke auf die Grenzfrequenz in Oktaven 0 bis 3.</summary>
    public double VelocityToFilterOctaves { get; set; } = 0.8;

    /// <summary>Stärke der analogen Instabilität 0 bis 1 (1 ≈ ±6 Cent Tonhöhendrift).</summary>
    public double AnalogDriftAmount { get; set; } = 0.4;

    /// <summary>Ausgangspegel in dB.</summary>
    public double OutputGainDecibels { get; set; } = -6.0;

    // ---- Hüllkurven und Spielweise (A3) ----

    /// <summary>Model-D-Schalter „Decay“: Das Ausklingen folgt der Abfallzeit statt der eigenen Release-Zeit.</summary>
    public bool ReleaseFollowsDecay { get; set; }

    /// <summary>Welche gehaltene Taste spielt.</summary>
    public NotePriority NotePriority { get; set; } = NotePriority.Last;

    /// <summary>Verlauf des Portamentos.</summary>
    public GlideCurve GlideCurve { get; set; } = GlideCurve.Exponential;

    /// <summary>Duo-Modus: Oszillator 1 spielt die tiefste, Oszillator 2 und 3 die höchste gehaltene Taste.</summary>
    public bool IsDuoMode { get; set; }

    /// <summary>Bereich des Tonhöhenrads in Halbtönen.</summary>
    public double PitchBendRangeSemitones { get; set; } = 2.0;

    // ---- Modulation (A3) ----

    /// <summary>LFO 1.</summary>
    public MonoLfoSettings Lfo1 { get; set; } = new();

    /// <summary>LFO 2.</summary>
    public MonoLfoSettings Lfo2 { get; set; } = new() { Waveform = MonoLfoWaveform.SampleAndHold, RateHz = 6.0 };

    /// <summary>Mod-Mix des Model D: 0 = Oszillator 3, 1 = Rauschen.</summary>
    public double ModMixNoise { get; set; }

    /// <summary>Modulationsrad × Mod-Mix auf die Tonhöhe, in Halbtönen bei vollem Rad.</summary>
    public double ModWheelPitchSemitones { get; set; }

    /// <summary>Modulationsrad × Mod-Mix auf die Grenzfrequenz, in Oktaven bei vollem Rad.</summary>
    public double ModWheelFilterOctaves { get; set; }

    /// <summary>Modulationsplätze: 0 und 1 sind die Mod-Busse, 2 bis 9 die Matrix.</summary>
    public MonoModulationSlot[] ModulationSlots { get; set; } = CreateModulationSlots();

    // ---- Analog und Ausgang (A3) ----

    /// <summary>Übersprechen von Oszillator 2 in Oszillator 1, 0 … 1 (Model D).</summary>
    public double AnalogBleed { get; set; }

    /// <summary>Leises Grundrauschen der Schaltung, 0 … 1.</summary>
    public double AnalogNoiseFloor { get; set; }

    /// <summary>Färbung der Ausgangsstufe.</summary>
    public OutputColor OutputColor { get; set; } = OutputColor.Clean;

    /// <summary>Stereobreite 0 … 1: Oszillator 2 und 3 leicht nach links und rechts (Bass bleibt mittig).</summary>
    public double StereoWidth { get; set; }

    // ---- X/Y-Pad (A4) ----

    /// <summary>Pad X 0 … 1.</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1.</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Mausrad) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <summary>Zuweisung oder Morph.</summary>
    public PadMode PadMode { get; set; } = PadMode.Assign;

    /// <summary>Ziele der drei Achsen (je bis zu drei).</summary>
    public PadAssignment[] PadAssignments { get; set; } = CreatePadAssignments();

    /// <summary>Verhalten beim Loslassen.</summary>
    public PadReleaseBehavior PadReleaseBehavior { get; set; } = PadReleaseBehavior.Hold;

    /// <summary>Ohne HOLD: Zeit, in der die Modulation nach dem Loslassen auf den Start (links unten) zurückläuft.</summary>
    public double PadSpringMilliseconds { get; set; } = 150.0;

    /// <summary>Was das Pad beim Drücken spielt (aus, eine Note, Tonleiter über X).</summary>
    public PadPlayMode PadPlayMode { get; set; }

    /// <summary>Tonleiter im Modus „Tonleiter“.</summary>
    public PadScale PadScale { get; set; } = PadScale.PentatonicMinor;

    /// <summary>Note, die das Pad spielt; im Tonleiter-Modus der Grundton ganz links.</summary>
    public int PadNoteNumber { get; set; } = 48;

    /// <inheritdoc />
    public PadPhysicsSettings PadPhysics { get; set; } = new();

    /// <summary>Morph-Modus: die vier Klänge in den Ecken (links unten, rechts unten, links oben, rechts oben).</summary>
    public MonoSynthParameters?[] MorphCorners { get; set; } = new MonoSynthParameters?[4];

    /// <summary>Vocoder hinter der Ausgangsstufe.</summary>
    public VocoderSettings Vocoder { get; set; } = new();

    /// <summary>Anzahl Modulationsplätze (2 Busse + 8 Matrix).</summary>
    public const int ModulationSlotCount = 10;

    /// <summary>Anzahl Pad-Ziele (3 je Achse).</summary>
    public const int PadAssignmentCount = 9;

    /// <summary>Leere Modulationsplätze.</summary>
    public static MonoModulationSlot[] CreateModulationSlots() => [.. Enumerable.Range(0, ModulationSlotCount).Select(_ => new MonoModulationSlot())];

    /// <summary>Leere Pad-Ziele, je drei für X, Y, Z.</summary>
    public static PadAssignment[] CreatePadAssignments() => [.. Enumerable.Range(0, PadAssignmentCount).Select(index => new PadAssignment { Axis = (PadAxis)(index / 3) })];

    /// <summary>Setzt ein Pad-Ziel (Achse, Platz 0–2).</summary>
    public MonoSynthParameters WithPad(PadAxis axis, int place, MonoModulationDestination destination, double amount)
    {
        PadAssignment assignment = PadAssignments[((int)axis * 3) + Math.Clamp(place, 0, 2)];
        assignment.Destination = destination;
        assignment.Amount = amount;
        return this;
    }

    /// <summary>Setzt einen Modulationsplatz.</summary>
    public MonoSynthParameters WithModulation(int slot, MonoModulationSource source, MonoModulationDestination destination, double amount, MonoModulationSource via = MonoModulationSource.None)
    {
        MonoModulationSlot target = ModulationSlots[Math.Clamp(slot, 0, ModulationSlotCount - 1)];
        target.Source = source;
        target.Via = via;
        target.Destination = destination;
        target.Amount = amount;
        return this;
    }

    /// <summary>Bringt alle Werte in gültige Bereiche und ergänzt fehlende Teile (nach dem Laden).</summary>
    public MonoSynthParameters Normalize()
    {
        static double Clamp(double value, double minimum, double maximum, double fallback)
            => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

        Name ??= string.Empty;
        Category ??= string.Empty;

        OscillatorSettings[] storedOscillators = Oscillators ?? [];
        OscillatorSettings[] oscillators = [.. Enumerable.Range(0, 3).Select(index => index < storedOscillators.Length && storedOscillators[index] is not null ? storedOscillators[index] : new OscillatorSettings { Level = 0.0 })];
        Oscillators = oscillators;
        foreach (OscillatorSettings oscillator in oscillators)
        {
            oscillator.OctaveOffset = Math.Clamp(oscillator.OctaveOffset, -3, 3);
            oscillator.SemitoneOffset = Math.Clamp(oscillator.SemitoneOffset, -12, 12);
            oscillator.FineTuneCents = Clamp(oscillator.FineTuneCents, -50.0, 50.0, 0.0);
            oscillator.Level = Clamp(oscillator.Level, 0.0, 1.0, 0.0);
            oscillator.PulseWidth = Clamp(oscillator.PulseWidth, 0.05, 0.95, 0.5);
            oscillator.Shape = oscillator.Shape is double shape ? Clamp(shape, 0.0, 4.0, 2.0) : null;
        }

        EnvelopeSettings filterEnvelope = FilterEnvelope ?? new EnvelopeSettings();
        EnvelopeSettings amplitudeEnvelope = AmplitudeEnvelope ?? new EnvelopeSettings();
        FilterEnvelope = filterEnvelope;
        AmplitudeEnvelope = amplitudeEnvelope;
        foreach (EnvelopeSettings envelope in new[] { filterEnvelope, amplitudeEnvelope })
        {
            envelope.AttackMilliseconds = Clamp(envelope.AttackMilliseconds, 0.1, 20_000.0, 2.0);
            envelope.DecayMilliseconds = Clamp(envelope.DecayMilliseconds, 1.0, 30_000.0, 300.0);
            envelope.SustainLevel = Clamp(envelope.SustainLevel, 0.0, 1.0, 0.7);
            envelope.ReleaseMilliseconds = Clamp(envelope.ReleaseMilliseconds, 1.0, 30_000.0, 200.0);
            envelope.DelayMilliseconds = Clamp(envelope.DelayMilliseconds, 0.0, 10_000.0, 0.0);
            envelope.HoldMilliseconds = Clamp(envelope.HoldMilliseconds, 0.0, 10_000.0, 0.0);
            envelope.Curve = Clamp(envelope.Curve, 0.0, 1.0, 1.0);
            envelope.KeyTimeScaling = Clamp(envelope.KeyTimeScaling, 0.0, 1.0, 0.0);
        }

        NoiseLevel = Clamp(NoiseLevel, 0.0, 1.0, 0.0);
        SubOscillatorLevel = Clamp(SubOscillatorLevel, 0.0, 1.0, 0.0);
        RingModulatorLevel = Clamp(RingModulatorLevel, 0.0, 1.0, 0.0);
        FeedbackLevel = Clamp(FeedbackLevel, 0.0, 1.0, 0.0);
        MixerDrive = Clamp(MixerDrive, 0.0, 1.0, 0.0);
        Oscillator2FmAmount = Clamp(Oscillator2FmAmount, 0.0, 1.0, 0.0);
        FilterCutoffHz = Clamp(FilterCutoffHz, 20.0, 20_000.0, 1_200.0);
        FilterResonance = Clamp(FilterResonance, 0.0, 1.05, 0.2);
        FilterDrive = Clamp(FilterDrive, 0.5, 8.0, 1.5);
        FilterSpacingOctaves = Clamp(FilterSpacingOctaves, -3.0, 3.0, 0.0);
        HighPassCutoffHz = Clamp(HighPassCutoffHz, 20.0, 8_000.0, 20.0);
        HighPassResonance = Clamp(HighPassResonance, 0.0, 1.05, 0.0);
        MultimodeMorph = Clamp(MultimodeMorph, 0.0, 3.0, 0.0);
        FilterEnvelopeAmountOctaves = Clamp(FilterEnvelopeAmountOctaves, -6.0, 6.0, 2.0);
        FilterKeyTracking = Clamp(FilterKeyTracking, 0.0, 1.0, 0.33);
        GlideMilliseconds = Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        VelocityToAmplitude = Clamp(VelocityToAmplitude, 0.0, 1.0, 0.3);
        VelocityToFilterOctaves = Clamp(VelocityToFilterOctaves, 0.0, 3.0, 0.8);
        AnalogDriftAmount = Clamp(AnalogDriftAmount, 0.0, 1.0, 0.4);
        OutputGainDecibels = Clamp(OutputGainDecibels, -36.0, 12.0, -6.0);
        PitchBendRangeSemitones = Clamp(PitchBendRangeSemitones, 0.0, 24.0, 2.0);
        MonoLfoSettings lfo1 = Lfo1 ?? new MonoLfoSettings();
        MonoLfoSettings lfo2 = Lfo2 ?? new MonoLfoSettings();
        Lfo1 = lfo1;
        Lfo2 = lfo2;
        foreach (MonoLfoSettings lfo in new[] { lfo1, lfo2 })
        {
            lfo.RateHz = Clamp(lfo.RateHz, MonoLfoSettings.MinimumRateHz, MonoLfoSettings.MaximumRateHz, 5.0);
            lfo.SyncDivision = Math.Clamp(lfo.SyncDivision, 0, Fm.FmLfoSettings.SyncDivisionBeats.Length - 1);
            lfo.FadeInMilliseconds = Clamp(lfo.FadeInMilliseconds, 0.0, 10_000.0, 0.0);
        }

        ModMixNoise = Clamp(ModMixNoise, 0.0, 1.0, 0.0);
        ModWheelPitchSemitones = Clamp(ModWheelPitchSemitones, 0.0, 12.0, 0.0);
        ModWheelFilterOctaves = Clamp(ModWheelFilterOctaves, 0.0, 5.0, 0.0);
        MonoModulationSlot[] slots = ModulationSlots ?? [];
        MonoModulationSlot[] normalizedSlots = [.. Enumerable.Range(0, ModulationSlotCount).Select(index => index < slots.Length && slots[index] is not null ? slots[index] : new MonoModulationSlot())];
        ModulationSlots = normalizedSlots;
        foreach (MonoModulationSlot slot in normalizedSlots)
        {
            slot.Amount = Clamp(slot.Amount, -1.0, 1.0, 0.0);
        }

        Vocoder = (Vocoder ?? new VocoderSettings()).Normalize();
        AnalogBleed = Clamp(AnalogBleed, 0.0, 1.0, 0.0);
        AnalogNoiseFloor = Clamp(AnalogNoiseFloor, 0.0, 1.0, 0.0);
        StereoWidth = Clamp(StereoWidth, 0.0, 1.0, 0.0);
        PadX = Clamp(PadX, 0.0, 1.0, 0.5);
        PadY = Clamp(PadY, 0.0, 1.0, 0.5);
        PadZ = Clamp(PadZ, 0.0, 1.0, 0.0);
        PadSpringMilliseconds = Clamp(PadSpringMilliseconds, 20.0, 5_000.0, 300.0);
        PadNoteNumber = Math.Clamp(PadNoteNumber, 0, 127);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        PadAssignment[] assignments = PadAssignments ?? [];
        PadAssignment[] normalizedAssignments = [.. Enumerable.Range(0, PadAssignmentCount).Select(index => index < assignments.Length && assignments[index] is not null ? assignments[index] : new PadAssignment())];
        PadAssignments = normalizedAssignments;
        for (int index = 0; index < PadAssignmentCount; index++)
        {
            normalizedAssignments[index].Axis = (PadAxis)(index / 3);
            normalizedAssignments[index].Amount = Clamp(normalizedAssignments[index].Amount, -1.0, 1.0, 0.0);
        }

        MonoSynthParameters?[] corners = MorphCorners ?? [];
        MonoSynthParameters?[] normalizedCorners = [.. Enumerable.Range(0, 4).Select(index => index < corners.Length ? corners[index] : null)];
        MorphCorners = normalizedCorners;
        foreach (MonoSynthParameters? corner in normalizedCorners)
        {
            if (corner is not null)
            {
                // Ecken enthalten keine eigenen Ecken.
                corner.MorphCorners = new MonoSynthParameters?[4];
                corner.PadMode = PadMode.Assign;
                corner.Normalize();
            }
        }

        return this;
    }

    /// <summary>Erzeugt eine tiefe Kopie, z. B. um ein Preset zu laden ohne es zu verändern.</summary>
    public MonoSynthParameters Clone()
    {
        MonoSynthParameters copy = (MonoSynthParameters)MemberwiseClone();
        copy.Oscillators = [.. Oscillators.Select(oscillator => oscillator.Clone())];
        copy.FilterEnvelope = FilterEnvelope.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        copy.Lfo1 = Lfo1.Clone();
        copy.Lfo2 = Lfo2.Clone();
        copy.ModulationSlots = [.. ModulationSlots.Select(slot => slot.Clone())];
        copy.PadAssignments = [.. PadAssignments.Select(assignment => assignment.Clone())];
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        copy.Vocoder = Vocoder.Clone();
        copy.PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Clone();
        return copy;
    }
}
