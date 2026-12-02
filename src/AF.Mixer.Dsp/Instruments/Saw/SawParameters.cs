using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>Welle eines Stapels von AF Saw.</summary>
public enum SawWaveform
{
    /// <summary>Sägezahn.</summary>
    Saw,

    /// <summary>Puls (Breite einstellbar).</summary>
    Pulse,

    /// <summary>Dreieck.</summary>
    Triangle,
}

/// <summary>Kennlinie der Verstimmung eines Stapels.</summary>
public enum SawDetuneCurve
{
    /// <summary>Klassisch: ungleiche Abstände und die gebogene Kennlinie des bekannten Supersaw-Oszillators.</summary>
    Classic,

    /// <summary>Linear: gleiche Abstände, der Regler wirkt gleichmäßig (bis ±50 Cent).</summary>
    Linear,

    /// <summary>Weit: gleiche Abstände bis ±100 Cent, für Flächen und Effekte.</summary>
    Wide,
}

/// <summary>Phase der Wellen eines Stapels beim Anschlag.</summary>
public enum SawPhaseMode
{
    /// <summary>Frei: jeder Anschlag beginnt anders (lebendig, wie beim Vorbild).</summary>
    Free,

    /// <summary>Neu: alle Wellen beginnen gleich (harter, immer gleicher Einsatz).</summary>
    Reset,
}

/// <summary>Filterart von AF Saw.</summary>
public enum SawFilterType
{
    /// <summary>Tiefpass 24 dB.</summary>
    LowPass24,

    /// <summary>Tiefpass 12 dB.</summary>
    LowPass12,

    /// <summary>Bandpass 12 dB.</summary>
    BandPass,

    /// <summary>Hochpass 12 dB.</summary>
    HighPass,
}

/// <summary>Worauf das Gate wirkt.</summary>
public enum SawGateTarget
{
    /// <summary>Lautstärke.</summary>
    Amplitude,

    /// <summary>Grenzfrequenz des Filters.</summary>
    Filter,

    /// <summary>Lautstärke und Filter.</summary>
    Both,
}

/// <summary>Wann Gate und Pumpen beginnen.</summary>
public enum SawRhythmStart
{
    /// <summary>Mit dem Takt: bei laufender Wiedergabe an der Stelle im Lied, sonst ab der ersten Taste.</summary>
    WithBar,

    /// <summary>Mit der ersten Taste nach einer Pause.</summary>
    WithNote,
}

/// <summary>Rechenaufwand des Klangkerns.</summary>
public enum SawQuality
{
    /// <summary>Sparsam: einfache Abtastrate.</summary>
    Eco,

    /// <summary>Hoch: doppelte Abtastrate, weniger Störtöne in hohen Lagen.</summary>
    High,
}

/// <summary>Ein Stapel von AF Saw: bis zu neun gegeneinander verstimmte Wellen je Stimme.</summary>
public sealed class SawStackSettings
{
    /// <summary>Höchste Zahl der Wellen je Stapel.</summary>
    public const int MaximumVoices = 9;

    /// <summary>Pegel 0 … 1 (0 = aus).</summary>
    public double Level { get; set; } = 1.0;

    /// <summary>Welle.</summary>
    public SawWaveform Waveform { get; set; } = SawWaveform.Saw;

    /// <summary>Zahl der Wellen 1 … 9.</summary>
    public int Voices { get; set; } = 7;

    /// <summary>Verstimmung 0 … 1.</summary>
    public double Detune { get; set; } = 0.35;

    /// <summary>Mischung 0 … 1: Anteil der seitlichen Wellen gegenüber der mittleren.</summary>
    public double Blend { get; set; } = 0.75;

    /// <summary>Stereobreite 0 … 1.</summary>
    public double Width { get; set; } = 0.8;

    /// <summary>Kennlinie der Verstimmung.</summary>
    public SawDetuneCurve Curve { get; set; } = SawDetuneCurve.Classic;

    /// <summary>Oktave −2 … +2.</summary>
    public int Octave { get; set; }

    /// <summary>Halbtöne −12 … +12.</summary>
    public int Semitones { get; set; }

    /// <summary>Feinstimmung in Cent −50 … +50.</summary>
    public double FineCents { get; set; }

    /// <summary>Pulsbreite 0,05 … 0,95 (nur Puls).</summary>
    public double PulseWidth { get; set; } = 0.5;

    /// <summary>Phase beim Anschlag.</summary>
    public SawPhaseMode PhaseMode { get; set; } = SawPhaseMode.Free;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public SawStackSettings Clone() => (SawStackSettings)MemberwiseClone();

    internal void Normalize()
    {
        Level = SawParameters.Clamp(Level, 0.0, 1.0, 1.0);
        Waveform = Enum.IsDefined(Waveform) ? Waveform : SawWaveform.Saw;
        Voices = Math.Clamp(Voices, 1, MaximumVoices);
        Detune = SawParameters.Clamp(Detune, 0.0, 1.0, 0.35);
        Blend = SawParameters.Clamp(Blend, 0.0, 1.0, 0.75);
        Width = SawParameters.Clamp(Width, 0.0, 1.0, 0.8);
        Curve = Enum.IsDefined(Curve) ? Curve : SawDetuneCurve.Classic;
        Octave = Math.Clamp(Octave, -2, 2);
        Semitones = Math.Clamp(Semitones, -12, 12);
        FineCents = SawParameters.Clamp(FineCents, -50.0, 50.0, 0.0);
        PulseWidth = SawParameters.Clamp(PulseWidth, 0.05, 0.95, 0.5);
        PhaseMode = Enum.IsDefined(PhaseMode) ? PhaseMode : SawPhaseMode.Free;
    }
}

/// <summary>Gate: zerhackt den Klang im Takt nach einem Muster aus bis zu 16 Schritten.</summary>
public sealed class SawGateSettings
{
    /// <summary>Höchste Zahl der Schritte.</summary>
    public const int MaximumSteps = 16;

    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Pegel der Schritte 0 … 1 (0 = Pause).</summary>
    public double[] Steps { get; set; } = [1, 0, 1, 1, 0, 1, 1, 0, 1, 0, 1, 1, 0, 1, 1, 0];

    /// <summary>Zahl der genutzten Schritte 1 … 16.</summary>
    public int StepCount { get; set; } = MaximumSteps;

    /// <summary>Länge eines Schritts.</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.Sixteenth;

    /// <summary>Tiefe 0 … 1: wie weit eine Pause den Klang absenkt.</summary>
    public double Depth { get; set; } = 1.0;

    /// <summary>Glättung 0 … 1: weiche Kanten statt harter Schnitte.</summary>
    public double Smoothing { get; set; } = 0.15;

    /// <summary>Länge 0,05 … 1: Anteil des Schritts, in dem der Klang offen ist.</summary>
    public double Length { get; set; } = 0.75;

    /// <summary>Swing 0 … 1: jeder zweite Schritt kommt später.</summary>
    public double Swing { get; set; }

    /// <summary>Stereo −1 … +1: die Schritte springen abwechselnd nach links und rechts.</summary>
    public double Stereo { get; set; }

    /// <summary>Worauf das Gate wirkt.</summary>
    public SawGateTarget Target { get; set; } = SawGateTarget.Amplitude;

    /// <summary>Beginn.</summary>
    public SawRhythmStart Start { get; set; } = SawRhythmStart.WithBar;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public SawGateSettings Clone()
    {
        SawGateSettings copy = (SawGateSettings)MemberwiseClone();
        copy.Steps = (double[])Steps.Clone();
        return copy;
    }

    internal void Normalize()
    {
        double[] steps = Steps ?? [];
        Steps = [.. Enumerable.Range(0, MaximumSteps).Select(index => index < steps.Length ? SawParameters.Clamp(steps[index], 0.0, 1.0, 0.0) : 0.0)];
        StepCount = Math.Clamp(StepCount, 1, MaximumSteps);
        Division = Enum.IsDefined(Division) ? Division : WaveSyncDivision.Sixteenth;
        Depth = SawParameters.Clamp(Depth, 0.0, 1.0, 1.0);
        Smoothing = SawParameters.Clamp(Smoothing, 0.0, 1.0, 0.15);
        Length = SawParameters.Clamp(Length, 0.05, 1.0, 0.75);
        Swing = SawParameters.Clamp(Swing, 0.0, 1.0, 0.0);
        Stereo = SawParameters.Clamp(Stereo, -1.0, 1.0, 0.0);
        Target = Enum.IsDefined(Target) ? Target : SawGateTarget.Amplitude;
        Start = Enum.IsDefined(Start) ? Start : SawRhythmStart.WithBar;
    }
}

/// <summary>Pumpen: senkt die Lautstärke im Takt ab und lässt sie wieder aufkommen (wie eine Sidechain auf die Bassdrum).</summary>
public sealed class SawPumpSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Tiefe 0 … 1.</summary>
    public double Depth { get; set; } = 0.6;

    /// <summary>Form 0 … 1: schnelles (0) bis langsames (1) Wiederaufkommen.</summary>
    public double Shape { get; set; } = 0.45;

    /// <summary>Abstand der Schläge.</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.Quarter;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public SawPumpSettings Clone() => (SawPumpSettings)MemberwiseClone();

    internal void Normalize()
    {
        Depth = SawParameters.Clamp(Depth, 0.0, 1.0, 0.6);
        Shape = SawParameters.Clamp(Shape, 0.0, 1.0, 0.45);
        Division = Enum.IsDefined(Division) ? Division : WaveSyncDivision.Quarter;
    }
}

/// <summary>Die eingebauten Effekte: Chorus → Delay → Hall, dazu Mono-Bass.</summary>
public sealed class SawEffectSettings
{
    /// <summary>Chorus.</summary>
    public PolyChorusSettings Chorus { get; set; } = new();

    /// <summary>Delay.</summary>
    public WaveDelaySettings Delay { get; set; } = new() { IsEnabled = false };

    /// <summary>Hall.</summary>
    public WaveReverbSettings Reverb { get; set; } = new() { IsEnabled = false };

    /// <summary>Mono-Bass in Hz: unterhalb dieser Frequenz ist der Klang mono (0 = aus, sonst 40 … 400).</summary>
    public double MonoBassHz { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public SawEffectSettings Clone() => new() { Chorus = Chorus.Clone(), Delay = Delay.Clone(), Reverb = Reverb.Clone(), MonoBassHz = MonoBassHz };
}

/// <summary>
/// Alle Klangparameter von AF Saw, dem Stapel-Synth: zwei Stapel verstimmter Wellen plus Sub und Rauschen, Filter mit
/// Hüllkurve, Verstärker, Gate und Pumpen im Takt, Stimmen.
/// </summary>
public sealed partial class SawParameters
{
    /// <summary>Anzahl der Stapel.</summary>
    public const int StackCount = 2;

    /// <summary>Wählbare Stimmenzahlen.</summary>
    public static IReadOnlyList<int> VoiceCounts { get; } = [8, 16, 32];

    /// <summary>Name eines eigenen Klangs (leer bei Werksklängen).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Stapel A und B.</summary>
    public SawStackSettings[] Stacks { get; set; } = [new SawStackSettings(), new SawStackSettings { Level = 0.0, Voices = 5, Detune = 0.25, Octave = 1 }];

    /// <summary>Pegel des Sub-Oszillators 0 … 1 (Sinus, hinter dem Filter).</summary>
    public double SubLevel { get; set; }

    /// <summary>Sub eine oder zwei Oktaven tiefer.</summary>
    public int SubOctaves { get; set; } = 1;

    /// <summary>Sub als Rechteck statt Sinus.</summary>
    public bool IsSubSquare { get; set; }

    /// <summary>Pegel des Rauschens 0 … 1.</summary>
    public double NoiseLevel { get; set; }

    /// <summary>Farbe des Rauschens: Tiefpass in Hz (20 000 = weiß).</summary>
    public double NoiseCutoffHz { get; set; } = 20_000.0;

    /// <summary>Filterart.</summary>
    public SawFilterType FilterType { get; set; } = SawFilterType.LowPass24;

    /// <summary>Grenzfrequenz in Hz.</summary>
    public double FilterCutoffHz { get; set; } = 6_000.0;

    /// <summary>Resonanz 0 … 1.</summary>
    public double FilterResonance { get; set; } = 0.15;

    /// <summary>Sättigung am Filtereingang 0 … 1.</summary>
    public double FilterDrive { get; set; }

    /// <summary>Stärke der Filterhüllkurve in Oktaven −8 … +8.</summary>
    public double FilterEnvelopeOctaves { get; set; } = 1.0;

    /// <summary>Tastaturverfolgung des Filters 0 … 1.</summary>
    public double FilterKeyTracking { get; set; }

    /// <summary>Anschlag auf die Grenzfrequenz in Oktaven 0 … 4.</summary>
    public double FilterVelocityOctaves { get; set; }

    /// <summary>Filterhüllkurve.</summary>
    public EnvelopeSettings FilterEnvelope { get; set; } = new() { AttackMilliseconds = 5.0, DecayMilliseconds = 400.0, SustainLevel = 0.3, ReleaseMilliseconds = 300.0 };

    /// <summary>Lautstärkehüllkurve.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 5.0, DecayMilliseconds = 300.0, SustainLevel = 0.85, ReleaseMilliseconds = 350.0 };

    /// <summary>Freie Hüllkurve (Quelle der Matrix).</summary>
    public EnvelopeSettings ModulationEnvelope { get; set; } = new() { AttackMilliseconds = 1.0, DecayMilliseconds = 250.0, SustainLevel = 0.0, ReleaseMilliseconds = 250.0 };

    /// <summary>Anschlag auf die Lautstärke 0 … 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.65;

    /// <summary>Gate.</summary>
    public SawGateSettings Gate { get; set; } = new();

    /// <summary>Pumpen.</summary>
    public SawPumpSettings Pump { get; set; } = new();

    /// <summary>Stimmenzahl (8, 16 oder 32).</summary>
    public int VoiceCount { get; set; } = 16;

    /// <summary>Spielweise: polyfon, mono oder legato.</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Glide-Zeit in ms (0 = aus).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Nur gebunden gespielte Noten gleiten.</summary>
    public bool IsGlideLegatoOnly { get; set; }

    /// <summary>Streuung 0 … 1: jede Stimme ist leicht anders gestimmt und treibt langsam.</summary>
    public double Drift { get; set; } = 0.15;

    /// <summary>Panorama-Streuung der Stimmen 0 … 1.</summary>
    public double PanSpread { get; set; }

    /// <summary>Tonhöhenrad in Halbtönen 0 … 24.</summary>
    public double PitchBendRange { get; set; } = 2.0;

    /// <summary>Rechenaufwand.</summary>
    public SawQuality Quality { get; set; } = SawQuality.High;

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.7;

    /// <summary>
    /// Pegelabgleich in dB −36 … +12: gleicht Werksklänge untereinander an. Beim Bearbeiten wandert der Abgleich des
    /// Werksklangs hierher, damit der Klang gleich laut bleibt.
    /// </summary>
    public double OutputTrimDecibels { get; set; }

    // ---- Schnellregler (Instrument-Karte, Einsteiger, Automation) ----

    /// <summary>Helligkeit −1 … +1: verschiebt die Grenzfrequenz um bis zu ±3 Oktaven.</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Einsatz −1 … +1: Faktor ¼ … 4 für die Einschwingzeit der Lautstärke.</summary>
    public double AttackOffset { get; set; }

    /// <summary>Weite 0 … 2: Faktor für die Stereobreite der Stapel, die Panorama-Streuung und den Chorus.</summary>
    public double WidthScale { get; set; } = 1.0;

    /// <summary>Rhythmus 0 … 1: Faktor für die Tiefe von Gate und Pumpen.</summary>
    public double RhythmAmount { get; set; } = 1.0;

    /// <summary>Bewegung 0 … 2: Faktor für alle LFO-Mengen und das Vibrato.</summary>
    public double MotionScale { get; set; } = 1.0;

    /// <summary>Raum −1 … +1: mehr oder weniger Hall und Delay.</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public SawParameters Clone()
    {
        SawParameters copy = (SawParameters)MemberwiseClone();
        copy.Stacks = [.. Stacks.Select(stack => stack.Clone())];
        copy.FilterEnvelope = FilterEnvelope.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        copy.ModulationEnvelope = ModulationEnvelope.Clone();
        copy.Gate = Gate.Clone();
        copy.Pump = Pump.Clone();
        CloneModulation(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche (nach dem Laden).</summary>
    public SawParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        SawStackSettings[] stacks = Stacks ?? [];
        Stacks = [.. Enumerable.Range(0, StackCount).Select(index => index < stacks.Length && stacks[index] is { } stack ? stack : new SawStackSettings { Level = index == 0 ? 1.0 : 0.0 })];
        foreach (SawStackSettings stack in Stacks)
        {
            stack.Normalize();
        }

        SubLevel = Clamp(SubLevel, 0.0, 1.0, 0.0);
        SubOctaves = Math.Clamp(SubOctaves, 1, 2);
        NoiseLevel = Clamp(NoiseLevel, 0.0, 1.0, 0.0);
        NoiseCutoffHz = Clamp(NoiseCutoffHz, 200.0, 20_000.0, 20_000.0);
        FilterType = Enum.IsDefined(FilterType) ? FilterType : SawFilterType.LowPass24;
        FilterCutoffHz = Clamp(FilterCutoffHz, 20.0, 20_000.0, 6_000.0);
        FilterResonance = Clamp(FilterResonance, 0.0, 1.0, 0.15);
        FilterDrive = Clamp(FilterDrive, 0.0, 1.0, 0.0);
        FilterEnvelopeOctaves = Clamp(FilterEnvelopeOctaves, -8.0, 8.0, 0.0);
        FilterKeyTracking = Clamp(FilterKeyTracking, 0.0, 1.0, 0.0);
        FilterVelocityOctaves = Clamp(FilterVelocityOctaves, 0.0, 4.0, 0.0);
        FilterEnvelope = NormalizeEnvelope(FilterEnvelope);
        AmplitudeEnvelope = NormalizeEnvelope(AmplitudeEnvelope);
        ModulationEnvelope = NormalizeEnvelope(ModulationEnvelope);
        VelocityToAmplitude = Clamp(VelocityToAmplitude, 0.0, 1.0, 0.65);
        (Gate ??= new SawGateSettings()).Normalize();
        (Pump ??= new SawPumpSettings()).Normalize();
        VoiceCount = VoiceCounts.OrderBy(count => Math.Abs(count - VoiceCount)).First();
        PlayMode = Enum.IsDefined(PlayMode) ? PlayMode : PolyphonicPlayMode.Poly;
        GlideMilliseconds = Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        Drift = Clamp(Drift, 0.0, 1.0, 0.15);
        PanSpread = Clamp(PanSpread, 0.0, 1.0, 0.0);
        PitchBendRange = Clamp(PitchBendRange, 0.0, 24.0, 2.0);
        Quality = Enum.IsDefined(Quality) ? Quality : SawQuality.High;
        Volume = Clamp(Volume, 0.0, 1.0, 0.7);
        OutputTrimDecibels = Clamp(OutputTrimDecibels, -36.0, 12.0, 0.0);
        BrightnessOffset = Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
        AttackOffset = Clamp(AttackOffset, -1.0, 1.0, 0.0);
        WidthScale = Clamp(WidthScale, 0.0, 2.0, 1.0);
        RhythmAmount = Clamp(RhythmAmount, 0.0, 1.0, 1.0);
        MotionScale = Clamp(MotionScale, 0.0, 2.0, 1.0);
        SpaceOffset = Clamp(SpaceOffset, -1.0, 1.0, 0.0);
        NormalizeModulation();
        return this;
    }

    internal static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

    private static EnvelopeSettings NormalizeEnvelope(EnvelopeSettings? envelope)
    {
        EnvelopeSettings settings = envelope ?? new EnvelopeSettings();
        settings.AttackMilliseconds = Clamp(settings.AttackMilliseconds, 0.5, 20_000.0, 5.0);
        settings.DecayMilliseconds = Clamp(settings.DecayMilliseconds, 1.0, 60_000.0, 300.0);
        settings.SustainLevel = Clamp(settings.SustainLevel, 0.0, 1.0, 0.7);
        settings.ReleaseMilliseconds = Clamp(settings.ReleaseMilliseconds, 1.0, 60_000.0, 300.0);
        settings.DelayMilliseconds = Clamp(settings.DelayMilliseconds, 0.0, 5_000.0, 0.0);
        settings.HoldMilliseconds = Clamp(settings.HoldMilliseconds, 0.0, 5_000.0, 0.0);
        settings.Curve = Clamp(settings.Curve, 0.0, 1.0, 1.0);
        settings.DecayCurve = settings.DecayCurve is { } decayCurve ? Clamp(decayCurve, 0.0, 1.0, settings.Curve) : null;
        settings.KeyTimeScaling = Clamp(settings.KeyTimeScaling, 0.0, 1.0, 0.0);
        return settings;
    }
}

/// <summary>Quelle der Modulationsmatrix von AF Saw.</summary>
public enum SawModSource
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>LFO 1.</summary>
    Lfo1,

    /// <summary>LFO 2.</summary>
    Lfo2,

    /// <summary>Freie Hüllkurve 0 … 1.</summary>
    ModulationEnvelope,

    /// <summary>Filterhüllkurve 0 … 1.</summary>
    FilterEnvelope,

    /// <summary>Lautstärkehüllkurve 0 … 1.</summary>
    AmplitudeEnvelope,

    /// <summary>Anschlagstärke 0 … 1.</summary>
    Velocity,

    /// <summary>Tonhöhe −1 (zwei Oktaven unter C4) … +1 (zwei Oktaven darüber).</summary>
    KeyTrack,

    /// <summary>Druck auf die Taste 0 … 1.</summary>
    Aftertouch,

    /// <summary>Modulationsrad 0 … 1.</summary>
    ModWheel,

    /// <summary>Tonhöhenrad −1 … +1.</summary>
    PitchBend,

    /// <summary>Blaswandler 0 … 1.</summary>
    Breath,

    /// <summary>MPE-Slide 0 … 1.</summary>
    Slide,

    /// <summary>Pad X 0 … 1.</summary>
    PadX,

    /// <summary>Pad Y 0 … 1.</summary>
    PadY,

    /// <summary>Pad Z (Druck) 0 … 1.</summary>
    PadZ,

    /// <summary>Makro 1 0 … 1.</summary>
    Macro1,

    /// <summary>Makro 2 0 … 1.</summary>
    Macro2,

    /// <summary>Makro 3 0 … 1.</summary>
    Macro3,

    /// <summary>Makro 4 0 … 1.</summary>
    Macro4,

    /// <summary>Makro 5 0 … 1.</summary>
    Macro5,

    /// <summary>Makro 6 0 … 1.</summary>
    Macro6,

    /// <summary>Zufall je Anschlag −1 … +1.</summary>
    RandomPerNote,

    /// <summary>Verlauf des Gates 0 (Pause) … 1 (offen).</summary>
    Gate,
}

/// <summary>Ziel der Modulationsmatrix von AF Saw.</summary>
public enum SawModDestination
{
    /// <summary>Keines.</summary>
    None,

    /// <summary>Tonhöhe beider Stapel (±24 Halbtöne).</summary>
    Pitch,

    /// <summary>Tonhöhe von Stapel A (±24 Halbtöne).</summary>
    StackAPitch,

    /// <summary>Tonhöhe von Stapel B (±24 Halbtöne).</summary>
    StackBPitch,

    /// <summary>Verstimmung von Stapel A.</summary>
    StackADetune,

    /// <summary>Verstimmung von Stapel B.</summary>
    StackBDetune,

    /// <summary>Mischung von Stapel A.</summary>
    StackABlend,

    /// <summary>Mischung von Stapel B.</summary>
    StackBBlend,

    /// <summary>Pegel von Stapel A.</summary>
    StackALevel,

    /// <summary>Pegel von Stapel B.</summary>
    StackBLevel,

    /// <summary>Stereobreite beider Stapel.</summary>
    Width,

    /// <summary>Pulsbreite beider Stapel.</summary>
    PulseWidth,

    /// <summary>Pegel des Sub-Oszillators.</summary>
    SubLevel,

    /// <summary>Pegel des Rauschens.</summary>
    NoiseLevel,

    /// <summary>Grenzfrequenz (±5 Oktaven).</summary>
    Cutoff,

    /// <summary>Resonanz.</summary>
    Resonance,

    /// <summary>Lautstärke.</summary>
    Amplitude,

    /// <summary>Panorama der Stimme.</summary>
    Pan,

    /// <summary>Tempo von LFO 1 (±4 Oktaven).</summary>
    Lfo1Rate,

    /// <summary>Tempo von LFO 2 (±4 Oktaven).</summary>
    Lfo2Rate,

    /// <summary>Tiefe des Gates.</summary>
    GateDepth,

    /// <summary>Tiefe des Pumpens.</summary>
    PumpDepth,
}

/// <summary>Ein Platz der Modulationsmatrix: Quelle × (optional) Via × Menge → Ziel.</summary>
public sealed class SawModulationSlot
{
    /// <summary>Quelle.</summary>
    public SawModSource Source { get; set; }

    /// <summary>Ziel.</summary>
    public SawModDestination Destination { get; set; }

    /// <summary>Menge −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Zweite Quelle, mit der die Menge multipliziert wird; None = immer voll.</summary>
    public SawModSource Via { get; set; }

    /// <summary>Der Platz wirkt (Quelle, Ziel und Menge gesetzt).</summary>
    [JsonIgnore]
    public bool IsActive => Source != SawModSource.None && Destination != SawModDestination.None && Amount != 0.0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public SawModulationSlot Clone() => (SawModulationSlot)MemberwiseClone();
}

/// <summary>LFOs, Matrix, Makros, MPE, Pad und Effekte von AF Saw.</summary>
public sealed partial class SawParameters : IPadSoundSettings
{
    /// <summary>Plätze der Modulationsmatrix.</summary>
    public const int MatrixSlotCount = 16;

    /// <summary>Anzahl der Makros.</summary>
    public const int MacroCount = 6;

    /// <summary>Anzahl der LFOs.</summary>
    public const int LfoCount = 2;

    /// <summary>LFO 1 (je Stimme) und LFO 2 (gemeinsam, Vibrato auf dem Modulationsrad).</summary>
    public WaveLfoSettings[] Lfos { get; set; } =
    [
        new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 2.0, IsPerVoice = false, IsRetriggered = false },
        new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 5.5, IsPerVoice = false, IsRetriggered = false },
    ];

    /// <summary>Vibrato von LFO 2 über das Modulationsrad 0 … 1 (1 = ±1 Halbton bei vollem Rad).</summary>
    public double ModWheelVibrato { get; set; } = 0.25;

    /// <summary>Die 16 Plätze der Modulationsmatrix.</summary>
    public SawModulationSlot[] Matrix { get; set; } = [.. Enumerable.Range(0, MatrixSlotCount).Select(_ => new SawModulationSlot())];

    /// <summary>Werte der sechs Makros 0 … 1 (Quellen der Matrix).</summary>
    public double[] MacroValues { get; set; } = new double[MacroCount];

    /// <summary>MPE: Kanäle 2–16 tragen je eine Note mit eigenem Tonhöhenrad, Druck und Slide.</summary>
    public bool IsMpeEnabled { get; set; }

    /// <summary>Tonhöhenrad je Note bei MPE in Halbtönen.</summary>
    public double MpePitchBendRange { get; set; } = 48.0;

    /// <summary>Pad X 0 … 1.</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1.</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Druck) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <inheritdoc />
    public PadMode PadMode { get; set; } = PadMode.Assign;

    /// <inheritdoc />
    public PadReleaseBehavior PadReleaseBehavior { get; set; } = PadReleaseBehavior.Hold;

    /// <inheritdoc />
    public double PadSpringMilliseconds { get; set; } = 300.0;

    /// <inheritdoc />
    public PadPlayMode PadPlayMode { get; set; } = PadPlayMode.Off;

    /// <inheritdoc />
    public PadScale PadScale { get; set; } = PadScale.PentatonicMinor;

    /// <inheritdoc />
    public int PadNoteNumber { get; set; } = 48;

    /// <inheritdoc />
    public PadPhysicsSettings PadPhysics { get; set; } = new();

    /// <summary>Die vier Klänge in den Ecken des Pads im Morph-Modus (links unten, rechts unten, links oben, rechts oben).</summary>
    public SawParameters?[] MorphCorners { get; set; } = new SawParameters?[4];

    /// <summary>Eingebaute Effekte.</summary>
    public SawEffectSettings Effects { get; set; } = new();

    private void CloneModulation(SawParameters copy)
    {
        copy.Lfos = [.. Lfos.Select(lfo => lfo.Clone())];
        copy.Matrix = [.. Matrix.Select(slot => slot.Clone())];
        copy.MacroValues = (double[])MacroValues.Clone();
        copy.PadPhysics = PadPhysics.Clone();
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        copy.Effects = Effects.Clone();
    }

    private void NormalizeModulation()
    {
        WaveLfoSettings[] lfos = Lfos ?? [];
        Lfos = [.. Enumerable.Range(0, LfoCount).Select(index => index < lfos.Length && lfos[index] is { } lfo ? lfo : new WaveLfoSettings { IsPerVoice = false, IsRetriggered = false })];
        foreach (WaveLfoSettings lfo in Lfos)
        {
            lfo.Normalize();
            lfo.RateHz = Math.Clamp(lfo.RateHz, 0.01, 50.0);
        }

        ModWheelVibrato = Clamp(ModWheelVibrato, 0.0, 1.0, 0.25);
        SawModulationSlot[] slots = Matrix ?? [];
        Matrix = [.. Enumerable.Range(0, MatrixSlotCount).Select(index => index < slots.Length && slots[index] is { } slot ? slot : new SawModulationSlot())];
        foreach (SawModulationSlot slot in Matrix)
        {
            slot.Source = Enum.IsDefined(slot.Source) ? slot.Source : SawModSource.None;
            slot.Via = Enum.IsDefined(slot.Via) ? slot.Via : SawModSource.None;
            slot.Destination = Enum.IsDefined(slot.Destination) ? slot.Destination : SawModDestination.None;
            slot.Amount = Clamp(slot.Amount, -1.0, 1.0, 0.0);
        }

        double[] macros = MacroValues ?? [];
        MacroValues = [.. Enumerable.Range(0, MacroCount).Select(index => index < macros.Length ? Clamp(macros[index], 0.0, 1.0, 0.0) : 0.0)];
        MpePitchBendRange = Clamp(MpePitchBendRange, 0.0, 96.0, 48.0);
        PadX = Clamp(PadX, 0.0, 1.0, 0.0);
        PadY = Clamp(PadY, 0.0, 1.0, 0.0);
        PadZ = Clamp(PadZ, 0.0, 1.0, 0.0);
        PadMode = Enum.IsDefined(PadMode) ? PadMode : PadMode.Assign;
        PadReleaseBehavior = Enum.IsDefined(PadReleaseBehavior) ? PadReleaseBehavior : PadReleaseBehavior.Hold;
        PadPlayMode = Enum.IsDefined(PadPlayMode) ? PadPlayMode : PadPlayMode.Off;
        PadScale = Enum.IsDefined(PadScale) ? PadScale : PadScale.PentatonicMinor;
        PadSpringMilliseconds = Clamp(PadSpringMilliseconds, 20.0, 5_000.0, 300.0);
        PadNoteNumber = Math.Clamp(PadNoteNumber, 0, 127);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        SawParameters?[] corners = MorphCorners ?? [];
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => index < corners.Length ? corners[index] : null)];
        foreach (SawParameters? corner in MorphCorners)
        {
            if (corner is not null)
            {
                corner.MorphCorners = new SawParameters?[4];
                corner.Normalize();
            }
        }

        SawEffectSettings effects = Effects ?? new SawEffectSettings();
        effects.Chorus ??= new PolyChorusSettings();
        effects.Chorus.Mode = Enum.IsDefined(effects.Chorus.Mode) ? effects.Chorus.Mode : PolyChorusMode.Off;
        effects.Chorus.Mix = Clamp(effects.Chorus.Mix, 0.0, 1.0, 0.5);
        effects.Delay ??= new WaveDelaySettings { IsEnabled = false };
        effects.Delay.Normalize();
        effects.Reverb ??= new WaveReverbSettings { IsEnabled = false };
        effects.Reverb.Normalize();
        effects.MonoBassHz = effects.MonoBassHz < 20.0 || !double.IsFinite(effects.MonoBassHz) ? 0.0 : Math.Clamp(effects.MonoBassHz, 40.0, 400.0);
        Effects = effects;
    }
}
