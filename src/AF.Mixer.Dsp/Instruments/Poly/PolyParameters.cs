using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Modell von AF Poly: stellt Oszillatoren, Filter und Hüllkurvenform auf eine der großen Poly-Schulen ein.</summary>
public enum PolyModel
{
    /// <summary>P-5 nach dem Prophet-5: zwei VCOs mit mischbaren Wellen, Curtis- oder SSM-Filter, Poly-Mod.</summary>
    P5,

    /// <summary>JU-60 nach dem Juno-60: ein DCO mit Säge, Puls, Sub und Rauschen gleichzeitig, OTA-Filter, Hochpass.</summary>
    Ju60,

    /// <summary>JP-8 nach dem Jupiter-8: zwei VCOs mit Cross-Mod und Sync, Hochpass vor dem OTA-Filter 12 oder 24 dB.</summary>
    Jp8,

    /// <summary>OB-X nach dem Oberheim OB-X: zwei VCOs mit Sync, SEM-Mehrmodenfilter 12 dB, knackige Hüllkurven.</summary>
    Obx,
}

/// <summary>Filtermodell von AF Poly.</summary>
public enum PolyFilterType
{
    /// <summary>Curtis 24 dB (CEM 3320, Prophet-5 Rev3): glatt, offen, behält den Bass.</summary>
    Curtis,

    /// <summary>SSM 24 dB (SSM 2040, Prophet-5 Rev1/2): cremig, sättigt früher, singt bei Resonanz.</summary>
    Ssm,

    /// <summary>OTA 24 dB (IR3109, Juno und Jupiter): schlank, der Bass wird mit der Resonanz dünner.</summary>
    Ota24,

    /// <summary>OTA 12 dB (Jupiter-8): Ausgang nach der zweiten Stufe, Rückkopplung weiter von der vierten.</summary>
    Ota12,

    /// <summary>SEM 12 dB (Oberheim): Zustandsvariablenfilter, stufenlos Tiefpass, Bandpass, Hochpass, Kerbe.</summary>
    Sem,
}

/// <summary>Bauart der Oszillatoren.</summary>
public enum PolyOscillatorModel
{
    /// <summary>Spannungsgesteuert: jede Stimme leicht anders gestimmt, langsame Drift.</summary>
    Vco,

    /// <summary>Digital gesteuert (Juno): fast keine Streuung der Stimmung, Filter und Hüllkurven streuen weiter.</summary>
    Dco,
}

/// <summary>Ein Oszillator von AF Poly: Dreieck, Sägezahn und Puls gleichzeitig mischbar.</summary>
public sealed class PolyOscillatorSettings
{
    /// <summary>Pegel im Mixer 0 … 1 (0 = aus).</summary>
    public double Level { get; set; } = 1.0;

    /// <summary>Anteil Sägezahn 0 … 1.</summary>
    public double Saw { get; set; } = 1.0;

    /// <summary>Anteil Dreieck 0 … 1.</summary>
    public double Triangle { get; set; }

    /// <summary>Anteil Puls 0 … 1.</summary>
    public double Pulse { get; set; }

    /// <summary>Pulsbreite 0,05 … 0,95 (0,5 = Rechteck).</summary>
    public double PulseWidth { get; set; } = 0.5;

    /// <summary>
    /// Puls umgekehrt zum Sägezahn (Juno: ein Komparator am Sägezahn, der Puls ist im späten Teil der Rampe oben).
    /// Allein klingt der Puls gleich; zusammen mit dem Sägezahn werden die ungeraden Obertöne stärker statt schwächer.
    /// </summary>
    public bool IsPulseInverted { get; set; }

    /// <summary>Oktave −2 … +2.</summary>
    public int Octave { get; set; }

    /// <summary>Halbtöne −12 … +12.</summary>
    public int Semitones { get; set; }

    /// <summary>Feinstimmung in Cent −50 … +50.</summary>
    public double FineCents { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PolyOscillatorSettings Clone() => (PolyOscillatorSettings)MemberwiseClone();

    internal void Normalize()
    {
        Level = Clamp(Level, 0.0, 1.0, 1.0);
        Saw = Clamp(Saw, 0.0, 1.0, 1.0);
        Triangle = Clamp(Triangle, 0.0, 1.0, 0.0);
        Pulse = Clamp(Pulse, 0.0, 1.0, 0.0);
        PulseWidth = Clamp(PulseWidth, 0.05, 0.95, 0.5);
        Octave = Math.Clamp(Octave, -2, 2);
        Semitones = Math.Clamp(Semitones, -12, 12);
        FineCents = Clamp(FineCents, -50.0, 50.0, 0.0);
    }

    internal static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}

/// <summary>
/// Alle Klangparameter von AF Poly, dem analogen Poly-Synth: zwei Oszillatoren plus Sub und Rauschen, Mixer mit
/// Sättigung, Hochpass, Hauptfilter mit Resonanz, zwei Hüllkurven, Stimmen mit Vintage-Streuung.
/// </summary>
public sealed partial class PolyParameters
{
    /// <summary>Anzahl der Oszillatoren.</summary>
    public const int OscillatorCount = 2;

    /// <summary>Tiefste Grenzfrequenz in Hz (der Regler beginnt bei 20 Hz; darunter nur in Klängen nach Klangtabellen).</summary>
    public const double MinimumCutoffHz = 4.0;

    /// <summary>Höchste Grenzfrequenz in Hz (der Regler endet bei 20 kHz; darüber ist das Filter ganz offen wie am Juno bei VCF FREQ 10).</summary>
    public const double MaximumCutoffHz = 36_000.0;

    /// <summary>Größte Menge der Filterhüllkurve in Oktaven (der Juno-60 erreicht etwa zwölf).</summary>
    public const double MaximumEnvelopeOctaves = 12.0;

    /// <summary>Wählbare Stimmenzahlen.</summary>
    public static IReadOnlyList<int> VoiceCounts { get; } = [8, 16, 32];

    /// <summary>Name eines eigenen Klangs (leer bei Werks-Presets).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Modell, von dem der Klang ausgeht.</summary>
    public PolyModel Model { get; set; } = PolyModel.P5;

    /// <summary>Bauart der Oszillatoren (VCO streut, DCO bleibt stabil).</summary>
    public PolyOscillatorModel OscillatorModel { get; set; } = PolyOscillatorModel.Vco;

    /// <summary>Oszillator 1 (Prophet: A) und 2 (B).</summary>
    public PolyOscillatorSettings[] Oscillators { get; set; } =
    [
        new PolyOscillatorSettings(),
        new PolyOscillatorSettings { Level = 0.0, FineCents = 7.0 },
    ];

    /// <summary>Sync: Oszillator 1 startet mit jeder Schwingung von Oszillator 2 neu.</summary>
    public bool IsSynced { get; set; }

    /// <summary>Cross-Mod 0 … 1: Oszillator 2 moduliert die Frequenz von Oszillator 1 (linear, im Audiotakt).</summary>
    public double CrossModAmount { get; set; }

    /// <summary>Poly-Mod: Menge der Filterhüllkurve −1 … +1.</summary>
    public double PolyModFilterEnvelope { get; set; }

    /// <summary>Poly-Mod: Menge von Oszillator 2 0 … 1 (im Audiotakt).</summary>
    public double PolyModOscillator { get; set; }

    /// <summary>Poly-Mod wirkt auf die Tonhöhe von Oszillator 1 (bis 4 Oktaven).</summary>
    public bool PolyModToPitch { get; set; }

    /// <summary>Poly-Mod wirkt auf die Pulsbreite von Oszillator 1.</summary>
    public bool PolyModToPulseWidth { get; set; }

    /// <summary>Poly-Mod wirkt auf die Grenzfrequenz.</summary>
    public bool PolyModToFilter { get; set; }

    /// <summary>Pegel des Sub-Oszillators (Rechteck unter Oszillator 1) 0 … 1.</summary>
    public double SubLevel { get; set; }

    /// <summary>Sub eine oder zwei Oktaven tiefer.</summary>
    public int SubOctaves { get; set; } = 1;

    /// <summary>Pegel des Rauschens 0 … 1 (der Regler); bis 2 für Klänge nach Klangtabellen (Juno: NOISE 10 ist so laut wie der Puls).</summary>
    public double NoiseLevel { get; set; }

    /// <summary>Höchster Pegel des Rauschens.</summary>
    public const double MaximumNoiseLevel = 2.0;

    /// <summary>Tiefpass (6 dB/Oktave) hinter dem Rauschgenerator in Hz; 20 000 = weißes Rauschen. Der Juno-60 dämpft sein Rauschen ab etwa 5 kHz.</summary>
    public double NoiseCutoffHz { get; set; } = 20_000.0;

    /// <summary>
    /// Der Mixer addiert die Quellen, statt ihre Summe auf den Pegel einer Quelle zu bringen (Juno: Sägezahn, Puls, Sub
    /// und Rauschen zusammen sind lauter als eines allein und fahren das Filter stärker an).
    /// </summary>
    public bool IsMixerSumming { get; set; }

    /// <summary>Sättigung des Mixers 0 … 1 (0 = sauber).</summary>
    public double MixerDrive { get; set; }

    /// <summary>Hochpass ohne Resonanz vor dem Filter in Hz (bis 10 Hz = aus).</summary>
    public double HighPassHz { get; set; } = 10.0;

    /// <summary>Filtermodell.</summary>
    public PolyFilterType FilterType { get; set; } = PolyFilterType.Curtis;

    /// <summary>Grenzfrequenz in Hz.</summary>
    public double FilterCutoffHz { get; set; } = 2_000.0;

    /// <summary>Resonanz 0 … 1 (ab etwa 0,96 schwingt das Filter selbst).</summary>
    public double FilterResonance { get; set; } = 0.15;

    /// <summary>Modus des SEM-Filters 0 … 3: Tiefpass (0), Bandpass (1), Hochpass (2), Kerbe (3), stufenlos.</summary>
    public double FilterMode { get; set; }

    /// <summary>Eingangssättigung des Filters 0 … 1.</summary>
    public double FilterDrive { get; set; }

    /// <summary>
    /// Reserve des Filters in dB 0 … 24: Das Signal läuft um so viel leiser durch das Filter und wird danach wieder
    /// angehoben. Resonanz und Selbstschwingung werden dadurch im Verhältnis zu den Oszillatoren lauter, bevor die
    /// Kennlinie sie begrenzt (Juno-60: eine resonierende Grundwelle steht deutlich über dem ungefilterten Ton).
    /// </summary>
    public double FilterHeadroomDecibels { get; set; }

    /// <summary>Stärke der Filterhüllkurve in Oktaven −8 … +8.</summary>
    public double FilterEnvelopeOctaves { get; set; } = 3.0;

    /// <summary>Tastaturverfolgung des Filters 0 … 1 (0,5 = halb, 1 = ganz).</summary>
    public double FilterKeyTracking { get; set; } = 0.5;

    /// <summary>Anschlag auf die Grenzfrequenz in Oktaven 0 … 4 (um die mittlere Anschlagstärke).</summary>
    public double FilterVelocityOctaves { get; set; } = 1.0;

    /// <summary>Filterhüllkurve.</summary>
    public EnvelopeSettings FilterEnvelope { get; set; } = new() { AttackMilliseconds = 2.0, DecayMilliseconds = 500.0, SustainLevel = 0.3, ReleaseMilliseconds = 300.0, Curve = 0.85 };

    /// <summary>Lautstärkehüllkurve.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 2.0, DecayMilliseconds = 600.0, SustainLevel = 0.8, ReleaseMilliseconds = 300.0, Curve = 0.85 };

    /// <summary>Verstärker als Orgel-Gate statt mit Hüllkurve.</summary>
    public bool IsAmplitudeGated { get; set; }

    /// <summary>Anschlag auf die Lautstärke 0 … 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.5;

    /// <summary>Stimmenzahl (8, 16 oder 32).</summary>
    public int VoiceCount { get; set; } = 16;

    /// <summary>Zuteilung neuer Noten.</summary>
    public VoiceAllocation VoiceAssignment { get; set; } = VoiceAllocation.Rotate;

    /// <summary>
    /// Vintage 0 … 1: feste Streuung je Stimme bei Stimmung (bis ±8 Cent), Grenzfrequenz (bis ±1/6 Oktave) und
    /// Hüllkurvenzeiten (bis ±10 %), dazu langsame Drift. 0 = alle Stimmen gleich.
    /// </summary>
    public double Vintage { get; set; } = 0.35;

    /// <summary>Tonhöhenrad in Halbtönen 0 … 24.</summary>
    public double PitchBendRange { get; set; } = 2.0;

    /// <summary>Ausgangspegel in dB.</summary>
    public double OutputGainDecibels { get; set; }

    // ---- Schnellregler (Instrument-Karte, Automation) ----

    /// <summary>Helligkeit −1 … +1: verschiebt die Grenzfrequenz um bis zu ±3 Oktaven.</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Wärme −1 … +1: mehr Sättigung in Mixer und Filter, weniger Höhen (negativ: sauberer).</summary>
    public double WarmthOffset { get; set; }

    /// <summary>Länge: Faktor für die Ausklingzeiten 0,25 … 4.</summary>
    public double ReleaseScale { get; set; } = 1.0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PolyParameters Clone()
    {
        PolyParameters copy = (PolyParameters)MemberwiseClone();
        copy.Oscillators = [.. Oscillators.Select(oscillator => oscillator.Clone())];
        copy.FilterEnvelope = FilterEnvelope.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        CloneMore(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche (nach dem Laden).</summary>
    public PolyParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        if (!Enum.IsDefined(Model))
        {
            Model = PolyModel.P5;
        }

        if (!Enum.IsDefined(OscillatorModel))
        {
            OscillatorModel = PolyOscillatorModel.Vco;
        }

        if (!Enum.IsDefined(FilterType))
        {
            FilterType = PolyFilterType.Curtis;
        }

        if (!Enum.IsDefined(VoiceAssignment))
        {
            VoiceAssignment = VoiceAllocation.Rotate;
        }

        PolyOscillatorSettings[] oscillators = Oscillators ?? [];
        Oscillators = [.. Enumerable.Range(0, OscillatorCount).Select(index => index < oscillators.Length && oscillators[index] is { } oscillator ? oscillator : new PolyOscillatorSettings { Level = 0.0 })];
        foreach (PolyOscillatorSettings oscillator in Oscillators)
        {
            oscillator.Normalize();
        }

        SubLevel = PolyOscillatorSettings.Clamp(SubLevel, 0.0, 1.0, 0.0);
        SubOctaves = Math.Clamp(SubOctaves, 1, 2);
        NoiseLevel = PolyOscillatorSettings.Clamp(NoiseLevel, 0.0, MaximumNoiseLevel, 0.0);
        NoiseCutoffHz = PolyOscillatorSettings.Clamp(NoiseCutoffHz, 200.0, 20_000.0, 20_000.0);
        MixerDrive = PolyOscillatorSettings.Clamp(MixerDrive, 0.0, 1.0, 0.0);
        HighPassHz = PolyOscillatorSettings.Clamp(HighPassHz, 10.0, 4_000.0, 10.0);

        // Unter 20 Hz (dem Weg des Reglers) nur für Klänge, die das Filter erst mit der Hüllkurve öffnen (Juno: VCF FREQ 0).
        FilterCutoffHz = PolyOscillatorSettings.Clamp(FilterCutoffHz, MinimumCutoffHz, MaximumCutoffHz, 2_000.0);
        FilterResonance = PolyOscillatorSettings.Clamp(FilterResonance, 0.0, 1.0, 0.0);
        FilterDrive = PolyOscillatorSettings.Clamp(FilterDrive, 0.0, 1.0, 0.0);
        FilterHeadroomDecibels = PolyOscillatorSettings.Clamp(FilterHeadroomDecibels, 0.0, 24.0, 0.0);
        FilterMode = PolyOscillatorSettings.Clamp(FilterMode, 0.0, 3.0, 0.0);
        CrossModAmount = PolyOscillatorSettings.Clamp(CrossModAmount, 0.0, 1.0, 0.0);
        PolyModFilterEnvelope = PolyOscillatorSettings.Clamp(PolyModFilterEnvelope, -1.0, 1.0, 0.0);
        PolyModOscillator = PolyOscillatorSettings.Clamp(PolyModOscillator, 0.0, 1.0, 0.0);
        FilterEnvelopeOctaves = PolyOscillatorSettings.Clamp(FilterEnvelopeOctaves, -MaximumEnvelopeOctaves, MaximumEnvelopeOctaves, 0.0);
        FilterKeyTracking = PolyOscillatorSettings.Clamp(FilterKeyTracking, 0.0, 1.0, 0.5);
        FilterVelocityOctaves = PolyOscillatorSettings.Clamp(FilterVelocityOctaves, 0.0, 4.0, 0.0);
        FilterEnvelope = NormalizeEnvelope(FilterEnvelope);
        AmplitudeEnvelope = NormalizeEnvelope(AmplitudeEnvelope);
        VelocityToAmplitude = PolyOscillatorSettings.Clamp(VelocityToAmplitude, 0.0, 1.0, 0.5);
        VoiceCount = VoiceCounts.OrderBy(count => Math.Abs(count - VoiceCount)).First();
        Vintage = PolyOscillatorSettings.Clamp(Vintage, 0.0, 1.0, 0.0);
        PitchBendRange = PolyOscillatorSettings.Clamp(PitchBendRange, 0.0, 24.0, 2.0);
        OutputGainDecibels = PolyOscillatorSettings.Clamp(OutputGainDecibels, -36.0, 12.0, 0.0);
        BrightnessOffset = PolyOscillatorSettings.Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
        WarmthOffset = PolyOscillatorSettings.Clamp(WarmthOffset, -1.0, 1.0, 0.0);
        ReleaseScale = PolyOscillatorSettings.Clamp(ReleaseScale, 0.25, 4.0, 1.0);
        NormalizeMore();
        return this;
    }

    private static EnvelopeSettings NormalizeEnvelope(EnvelopeSettings? envelope)
    {
        EnvelopeSettings settings = envelope ?? new EnvelopeSettings();
        settings.AttackMilliseconds = PolyOscillatorSettings.Clamp(settings.AttackMilliseconds, 0.5, 20_000.0, 2.0);
        settings.DecayMilliseconds = PolyOscillatorSettings.Clamp(settings.DecayMilliseconds, 1.0, 60_000.0, 500.0);
        settings.SustainLevel = PolyOscillatorSettings.Clamp(settings.SustainLevel, 0.0, 1.0, 0.7);
        settings.ReleaseMilliseconds = PolyOscillatorSettings.Clamp(settings.ReleaseMilliseconds, 1.0, 60_000.0, 300.0);
        settings.DelayMilliseconds = PolyOscillatorSettings.Clamp(settings.DelayMilliseconds, 0.0, 5_000.0, 0.0);
        settings.HoldMilliseconds = PolyOscillatorSettings.Clamp(settings.HoldMilliseconds, 0.0, 5_000.0, 0.0);
        settings.Curve = PolyOscillatorSettings.Clamp(settings.Curve, 0.0, 1.0, 0.85);
        settings.DecayCurve = settings.DecayCurve is { } decayCurve ? PolyOscillatorSettings.Clamp(decayCurve, 0.0, 1.0, settings.Curve) : null;
        settings.KeyTimeScaling = PolyOscillatorSettings.Clamp(settings.KeyTimeScaling, 0.0, 1.0, 0.0);
        return settings;
    }

    partial void CloneMore(PolyParameters copy);

    partial void NormalizeMore();
}
