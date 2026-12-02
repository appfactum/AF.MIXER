using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>Filtertyp des Stimmenfilters (nach der Summe der Träger).</summary>
public enum FmFilterType
{
    /// <summary>Kein Filter (wie DX7).</summary>
    Off,

    /// <summary>Tiefpass 12 dB/Oktave.</summary>
    LowPass12,

    /// <summary>Tiefpass 24 dB/Oktave.</summary>
    LowPass24,

    /// <summary>Bandpass.</summary>
    BandPass,

    /// <summary>Hochpass 12 dB/Oktave.</summary>
    HighPass,

    /// <summary>Kerbfilter (Notch).</summary>
    Notch,
}

/// <summary>Wellenform von LFO 2 und 3.</summary>
public enum FmLfoWaveform
{
    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Sägezahn steigend.</summary>
    SawUp,

    /// <summary>Sägezahn fallend.</summary>
    SawDown,

    /// <summary>Rechteck.</summary>
    Square,

    /// <summary>Zufallsstufen (Sample &amp; Hold).</summary>
    SampleAndHold,

    /// <summary>Weicher Zufall (gleitet von Wert zu Wert).</summary>
    SmoothRandom,
}

/// <summary>Quelle in der Modulationsmatrix.</summary>
public enum FmModulationSource
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>Anschlagstärke 0 … 1.</summary>
    Velocity,

    /// <summary>Tastenlage: −1 (tief) … +1 (hoch), C3 = 0.</summary>
    KeyTrack,

    /// <summary>Modulationsrad 0 … 1.</summary>
    ModWheel,

    /// <summary>Tonhöhenrad −1 … +1 (bei MPE inklusive des eigenen Rads der Note).</summary>
    PitchBend,

    /// <summary>Druck 0 … 1: Kanal-Aftertouch, polyfoner Aftertouch oder MPE-Druck.</summary>
    Aftertouch,

    /// <summary>Blaswandler (CC 2) 0 … 1.</summary>
    Breath,

    /// <summary>Slide (CC 74, MPE) 0 … 1.</summary>
    Slide,

    /// <summary>LFO 1 (DX7-LFO, für alle Stimmen gemeinsam) −1 … +1.</summary>
    Lfo1,

    /// <summary>LFO 2 −1 … +1.</summary>
    Lfo2,

    /// <summary>LFO 3 −1 … +1.</summary>
    Lfo3,

    /// <summary>Modulations-Hüllkurve 1 0 … 1.</summary>
    ModEnvelope1,

    /// <summary>Modulations-Hüllkurve 2 0 … 1.</summary>
    ModEnvelope2,

    /// <summary>Zufallswert je Note −1 … +1.</summary>
    Random,

    /// <summary>Makro 1 0 … 1.</summary>
    Macro1,

    /// <summary>Makro 2 0 … 1.</summary>
    Macro2,

    /// <summary>Makro 3 0 … 1.</summary>
    Macro3,

    /// <summary>Makro 4 0 … 1.</summary>
    Macro4,

    /// <summary>Pad X 0 … 1.</summary>
    PadX,

    /// <summary>Pad Y 0 … 1.</summary>
    PadY,

    /// <summary>Pad Z (Druck) 0 … 1.</summary>
    PadZ,
}

/// <summary>Ziel in der Modulationsmatrix. Die Wirkung bei Stärke 1 steht jeweils dabei.</summary>
public enum FmModulationDestination
{
    /// <summary>Keins.</summary>
    None,

    /// <summary>Tonhöhe aller Operatoren: ±12 Halbtöne.</summary>
    Pitch,

    /// <summary>Filter-Eckfrequenz: ±8 Oktaven.</summary>
    FilterCutoff,

    /// <summary>Filter-Resonanz: ±100 %.</summary>
    FilterResonance,

    /// <summary>Lautstärke: ±36 dB (höchstens +12 dB).</summary>
    Volume,

    /// <summary>Panorama: ±100 %.</summary>
    Pan,

    /// <summary>Pegel aller Modulatoren (Helligkeit): ±48 dB.</summary>
    ModulatorLevels,

    /// <summary>Rückkopplung: ±7.</summary>
    Feedback,

    /// <summary>Tempo von LFO 2: ±4 Oktaven.</summary>
    Lfo2Rate,

    /// <summary>Tempo von LFO 3: ±4 Oktaven.</summary>
    Lfo3Rate,

    /// <summary>Pegel Operator 1: ±48 dB.</summary>
    Operator1Level,

    /// <summary>Pegel Operator 2.</summary>
    Operator2Level,

    /// <summary>Pegel Operator 3.</summary>
    Operator3Level,

    /// <summary>Pegel Operator 4.</summary>
    Operator4Level,

    /// <summary>Pegel Operator 5.</summary>
    Operator5Level,

    /// <summary>Pegel Operator 6.</summary>
    Operator6Level,

    /// <summary>Pegel Operator 7.</summary>
    Operator7Level,

    /// <summary>Pegel Operator 8.</summary>
    Operator8Level,

    /// <summary>Tonhöhe Operator 1: ±12 Halbtöne.</summary>
    Operator1Pitch,

    /// <summary>Tonhöhe Operator 2.</summary>
    Operator2Pitch,

    /// <summary>Tonhöhe Operator 3.</summary>
    Operator3Pitch,

    /// <summary>Tonhöhe Operator 4.</summary>
    Operator4Pitch,

    /// <summary>Tonhöhe Operator 5.</summary>
    Operator5Pitch,

    /// <summary>Tonhöhe Operator 6.</summary>
    Operator6Pitch,

    /// <summary>Tonhöhe Operator 7.</summary>
    Operator7Pitch,

    /// <summary>Tonhöhe Operator 8.</summary>
    Operator8Pitch,
}

/// <summary>Stimmenfilter: liegt hinter der Summe der Träger, für jede Stimme eigen.</summary>
public sealed class FmFilterSettings
{
    /// <summary>Kleinste Eckfrequenz.</summary>
    public const double MinimumCutoffHz = 20.0;

    /// <summary>Größte Eckfrequenz.</summary>
    public const double MaximumCutoffHz = 20_000.0;

    /// <summary>Filtertyp.</summary>
    public FmFilterType Type { get; set; } = FmFilterType.Off;

    /// <summary>Eckfrequenz in Hz (bei C3, ohne Modulation).</summary>
    public double CutoffHz { get; set; } = 8_000.0;

    /// <summary>Resonanz 0 … 1 (1 = kurz vor Eigenschwingung).</summary>
    public double Resonance { get; set; } = 0.2;

    /// <summary>Tastaturverfolgung 0 … 1 (1 = Eckfrequenz folgt der Tonhöhe ganz).</summary>
    public double KeyTracking { get; set; } = 0.5;

    /// <summary>Wirkung der Modulations-Hüllkurve 1 auf die Eckfrequenz −1 … +1 (±6 Oktaven).</summary>
    public double EnvelopeAmount { get; set; }

    /// <summary>Wirkung der Anschlagstärke auf die Eckfrequenz 0 … 1 (bis +4 Oktaven).</summary>
    public double VelocityAmount { get; set; }

    /// <summary>Übersteuerung vor dem Filter 0 … 1.</summary>
    public double Drive { get; set; }

    /// <summary>Tiefe Kopie.</summary>
    public FmFilterSettings Clone() => (FmFilterSettings)MemberwiseClone();

    internal void Normalize()
    {
        Type = Enum.IsDefined(Type) ? Type : FmFilterType.Off;
        CutoffHz = Math.Clamp(double.IsFinite(CutoffHz) ? CutoffHz : MaximumCutoffHz, MinimumCutoffHz, MaximumCutoffHz);
        Resonance = FmModulationMath.Clamp01(Resonance);
        KeyTracking = FmModulationMath.Clamp01(KeyTracking);
        EnvelopeAmount = FmModulationMath.ClampBipolar(EnvelopeAmount);
        VelocityAmount = FmModulationMath.Clamp01(VelocityAmount);
        Drive = FmModulationMath.Clamp01(Drive);
    }
}

/// <summary>LFO 2 oder 3: für jede Stimme eigen, frei laufend oder im Songtempo.</summary>
public sealed class FmLfoSettings
{
    /// <summary>Notenwerte für das Songtempo (Länge in Schlägen), längster zuerst.</summary>
    public static readonly double[] SyncDivisionBeats = [16.0, 8.0, 4.0, 3.0, 2.0, 1.5, 4.0 / 3.0, 1.0, 0.75, 2.0 / 3.0, 0.5, 0.375, 1.0 / 3.0, 0.25, 1.0 / 6.0, 0.125];

    /// <summary>Anzeige der Notenwerte (gleiche Reihenfolge).</summary>
    public static readonly string[] SyncDivisionNames = ["4/1", "2/1", "1/1", "1/2.", "1/2", "1/4.", "1/2T", "1/4", "1/8.", "1/4T", "1/8", "1/16.", "1/8T", "1/16", "1/16T", "1/32"];

    /// <summary>Kleinstes freies Tempo.</summary>
    public const double MinimumRateHz = 0.02;

    /// <summary>Größtes freies Tempo.</summary>
    public const double MaximumRateHz = 50.0;

    /// <summary>Wellenform.</summary>
    public FmLfoWaveform Waveform { get; set; } = FmLfoWaveform.Sine;

    /// <summary>Freies Tempo in Hz.</summary>
    public double RateHz { get; set; } = 4.0;

    /// <summary>Im Songtempo statt frei.</summary>
    public bool IsTempoSynced { get; set; }

    /// <summary>Notenwert im Songtempo (Index in <see cref="SyncDivisionBeats"/>; 7 = 1/4).</summary>
    public int SyncDivision { get; set; } = 7;

    /// <summary>Verzögerung nach dem Anschlag in Sekunden.</summary>
    public double DelaySeconds { get; set; }

    /// <summary>Einblenden nach der Verzögerung in Sekunden.</summary>
    public double FadeSeconds { get; set; }

    /// <summary>Beginnt bei jedem Anschlag neu (sonst laufen alle Stimmen im Gleichtakt weiter).</summary>
    public bool IsKeySyncOn { get; set; } = true;

    /// <summary>Startphase 0 … 1.</summary>
    public double StartPhase { get; set; }

    /// <summary>Tiefe Kopie.</summary>
    public FmLfoSettings Clone() => (FmLfoSettings)MemberwiseClone();

    /// <summary>Tempo in Hz beim angegebenen Songtempo.</summary>
    public double EffectiveRateHz(double beatsPerMinute)
        => IsTempoSynced ? Math.Max(1.0, beatsPerMinute) / 60.0 / SyncDivisionBeats[Math.Clamp(SyncDivision, 0, SyncDivisionBeats.Length - 1)] : RateHz;

    internal void Normalize()
    {
        Waveform = Enum.IsDefined(Waveform) ? Waveform : FmLfoWaveform.Sine;
        RateHz = Math.Clamp(double.IsFinite(RateHz) ? RateHz : 4.0, MinimumRateHz, MaximumRateHz);
        SyncDivision = Math.Clamp(SyncDivision, 0, SyncDivisionBeats.Length - 1);
        DelaySeconds = Math.Clamp(double.IsFinite(DelaySeconds) ? DelaySeconds : 0.0, 0.0, 10.0);
        FadeSeconds = Math.Clamp(double.IsFinite(FadeSeconds) ? FadeSeconds : 0.0, 0.0, 10.0);
        StartPhase = FmModulationMath.Clamp01(StartPhase);
    }
}

/// <summary>Modulations-Hüllkurve: Verzögerung, Anstieg, Halten, Abfall, Haltepegel, Ausklang (für jede Stimme eigen).</summary>
public sealed class FmEnvelopeSettings
{
    /// <summary>Größte Zeit einer Stufe.</summary>
    public const double MaximumSeconds = 20.0;

    /// <summary>Verzögerung in Sekunden.</summary>
    public double DelaySeconds { get; set; }

    /// <summary>Anstieg in Sekunden.</summary>
    public double AttackSeconds { get; set; } = 0.005;

    /// <summary>Halten auf dem Höchstwert in Sekunden.</summary>
    public double HoldSeconds { get; set; }

    /// <summary>Abfall zum Haltepegel in Sekunden.</summary>
    public double DecaySeconds { get; set; } = 0.4;

    /// <summary>Haltepegel 0 … 1.</summary>
    public double Sustain { get; set; } = 0.5;

    /// <summary>Ausklang nach dem Loslassen in Sekunden.</summary>
    public double ReleaseSeconds { get; set; } = 0.4;

    /// <summary>Tiefe Kopie.</summary>
    public FmEnvelopeSettings Clone() => (FmEnvelopeSettings)MemberwiseClone();

    internal void Normalize()
    {
        DelaySeconds = ClampSeconds(DelaySeconds);
        AttackSeconds = ClampSeconds(AttackSeconds);
        HoldSeconds = ClampSeconds(HoldSeconds);
        DecaySeconds = ClampSeconds(DecaySeconds);
        Sustain = FmModulationMath.Clamp01(Sustain);
        ReleaseSeconds = ClampSeconds(ReleaseSeconds);
    }

    private static double ClampSeconds(double seconds) => Math.Clamp(double.IsFinite(seconds) ? seconds : 0.0, 0.0, MaximumSeconds);
}

/// <summary>Ein Platz der Modulationsmatrix: Quelle × Stärke (× optionaler Steuerquelle) → Ziel.</summary>
public sealed class FmModulationSlot
{
    /// <summary>Quelle.</summary>
    public FmModulationSource Source { get; set; }

    /// <summary>Steuerquelle, die die Stärke skaliert (z. B. Modulationsrad für LFO → Tonhöhe); None = immer volle Stärke.</summary>
    public FmModulationSource Via { get; set; }

    /// <summary>Ziel.</summary>
    public FmModulationDestination Destination { get; set; }

    /// <summary>Stärke −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Platz wirkt (Quelle, Ziel und Stärke gesetzt).</summary>
    [JsonIgnore]
    public bool IsActive => Source != FmModulationSource.None && Destination != FmModulationDestination.None && Amount != 0.0;

    /// <summary>Tiefe Kopie.</summary>
    public FmModulationSlot Clone() => (FmModulationSlot)MemberwiseClone();

    internal void Normalize()
    {
        Source = Enum.IsDefined(Source) ? Source : FmModulationSource.None;
        Via = Enum.IsDefined(Via) ? Via : FmModulationSource.None;
        Destination = Enum.IsDefined(Destination) ? Destination : FmModulationDestination.None;
        Amount = FmModulationMath.ClampBipolar(Amount);
    }
}

/// <summary>Hilfen zum Begrenzen.</summary>
internal static class FmModulationMath
{
    public static double Clamp01(double value) => Math.Clamp(double.IsFinite(value) ? value : 0.0, 0.0, 1.0);

    public static double ClampBipolar(double value) => Math.Clamp(double.IsFinite(value) ? value : 0.0, -1.0, 1.0);
}
