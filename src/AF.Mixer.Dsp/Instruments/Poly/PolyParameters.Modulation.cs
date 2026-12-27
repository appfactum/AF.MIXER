using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Quelle der Modulationsmatrix von AF Poly.</summary>
public enum PolyModSource
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>LFO 1 (mit Verzögerung und Einblenden).</summary>
    Lfo1,

    /// <summary>LFO 2.</summary>
    Lfo2,

    /// <summary>Filterhüllkurve 0 … 1.</summary>
    FilterEnvelope,

    /// <summary>Lautstärkehüllkurve 0 … 1.</summary>
    AmplitudeEnvelope,

    /// <summary>Anschlagstärke 0 … 1.</summary>
    Velocity,

    /// <summary>Tonhöhe −1 (zwei Oktaven unter C4) … +1 (zwei Oktaven darüber).</summary>
    KeyTrack,

    /// <summary>Druck auf die Taste (Kanal, polyfon oder MPE) 0 … 1.</summary>
    Aftertouch,

    /// <summary>Modulationsrad 0 … 1.</summary>
    ModWheel,

    /// <summary>Tonhöhenrad −1 … +1.</summary>
    PitchBend,

    /// <summary>Blaswandler 0 … 1.</summary>
    Breath,

    /// <summary>MPE-Slide (CC 74) 0 … 1.</summary>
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

    /// <summary>Pegel der Stimme (Vocoder) 0 … 1.</summary>
    VoiceLevel,

    /// <summary>Zischlaut der Stimme 0 … 1.</summary>
    VoiceUnvoiced,

    /// <summary>Tonhöhe der Stimme −1 (zwei Oktaven unter C4) … +1.</summary>
    VoicePitch,
}

/// <summary>Ziel der Modulationsmatrix von AF Poly.</summary>
public enum PolyModDestination
{
    /// <summary>Keines.</summary>
    None,

    /// <summary>Tonhöhe beider Oszillatoren (±24 Halbtöne).</summary>
    Pitch,

    /// <summary>Tonhöhe von Oszillator 1 (±24 Halbtöne).</summary>
    Oscillator1Pitch,

    /// <summary>Tonhöhe von Oszillator 2 (±24 Halbtöne).</summary>
    Oscillator2Pitch,

    /// <summary>Pulsbreite von Oszillator 1.</summary>
    Oscillator1PulseWidth,

    /// <summary>Pulsbreite von Oszillator 2.</summary>
    Oscillator2PulseWidth,

    /// <summary>Pegel von Oszillator 1.</summary>
    Oscillator1Level,

    /// <summary>Pegel von Oszillator 2.</summary>
    Oscillator2Level,

    /// <summary>Pegel des Sub-Oszillators.</summary>
    SubLevel,

    /// <summary>Pegel des Rauschens.</summary>
    NoiseLevel,

    /// <summary>Cross-Mod-Menge.</summary>
    CrossMod,

    /// <summary>Grenzfrequenz (±5 Oktaven).</summary>
    Cutoff,

    /// <summary>Resonanz.</summary>
    Resonance,

    /// <summary>Hochpass (±5 Oktaven).</summary>
    HighPass,

    /// <summary>Lautstärke.</summary>
    Amplitude,

    /// <summary>Panorama der Stimme.</summary>
    Pan,

    /// <summary>Tempo von LFO 1 (±4 Oktaven).</summary>
    Lfo1Rate,

    /// <summary>Tempo von LFO 2 (±4 Oktaven).</summary>
    Lfo2Rate,

    /// <summary>Unison-Verstimmung (±50 Cent).</summary>
    UnisonDetune,

    /// <summary>Menge der Poly-Mod (Hüllkurve und Oszillator 2).</summary>
    PolyModAmount,

    /// <summary>Formant des Vocoders (±12 Halbtöne).</summary>
    VocoderFormant,

    /// <summary>Klarheit des Vocoders.</summary>
    VocoderClarity,

    /// <summary>Zischlaute des Vocoders.</summary>
    VocoderUnvoiced,

    /// <summary>Original-Anteil des Vocoders.</summary>
    VocoderOriginal,
}

/// <summary>Ein Platz der Modulationsmatrix: Quelle × (optional) Via × Menge → Ziel.</summary>
public sealed class PolyModulationSlot
{
    /// <summary>Quelle.</summary>
    public PolyModSource Source { get; set; }

    /// <summary>Ziel.</summary>
    public PolyModDestination Destination { get; set; }

    /// <summary>Menge −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Zweite Quelle, mit der die Menge multipliziert wird (z. B. Modulationsrad); None = immer voll.</summary>
    public PolyModSource Via { get; set; }

    /// <summary>Der Platz wirkt (Quelle, Ziel und Menge gesetzt).</summary>
    [JsonIgnore]
    public bool IsActive => Source != PolyModSource.None && Destination != PolyModDestination.None && Amount != 0.0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PolyModulationSlot Clone() => (PolyModulationSlot)MemberwiseClone();
}

/// <summary>Art des Chorus von AF Poly.</summary>
public enum PolyChorusMode
{
    /// <summary>Aus.</summary>
    Off,

    /// <summary>Juno Chorus I: langsam, mittlere Tiefe.</summary>
    One,

    /// <summary>Juno Chorus II: langsam, tiefer.</summary>
    Two,

    /// <summary>Juno I+II: schnell und flach, wie ein leichtes Vibrato.</summary>
    Both,

    /// <summary>Ensemble für Streicherflächen: drei versetzte Verzögerungen, langsame und schnelle Bewegung.</summary>
    Ensemble,
}

/// <summary>Einstellungen des Chorus.</summary>
public sealed class PolyChorusSettings
{
    /// <summary>Art.</summary>
    public PolyChorusMode Mode { get; set; }

    /// <summary>Anteil des Effekts 0 … 1.</summary>
    public double Mix { get; set; } = 0.5;

    /// <summary>Tempo des Chorus in einem Modus in Hz (für das Bild des Effekts).</summary>
    public static double RateHz(PolyChorusMode mode) => PolyChorus.RateHz(mode);

    /// <summary>Mittlere Verzögerung und Hub des Chorus in einem Modus in ms (für das Bild des Effekts).</summary>
    public static (double Center, double Depth) DelayMilliseconds(PolyChorusMode mode) => PolyChorus.Delay(mode);

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PolyChorusSettings Clone() => (PolyChorusSettings)MemberwiseClone();
}

/// <summary>Die eingebauten Effekte: Chorus → Delay → Hall, hinter der Summe aller Stimmen.</summary>
public sealed class PolyEffectSettings
{
    /// <summary>Chorus I, II, I+II oder Ensemble.</summary>
    public PolyChorusSettings Chorus { get; set; } = new();

    /// <summary>Delay.</summary>
    public WaveDelaySettings Delay { get; set; } = new() { IsEnabled = false };

    /// <summary>Hall.</summary>
    public WaveReverbSettings Reverb { get; set; } = new() { IsEnabled = false };

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PolyEffectSettings Clone() => new() { Chorus = Chorus.Clone(), Delay = Delay.Clone(), Reverb = Reverb.Clone() };
}

/// <summary>LFOs, Matrix, Makros, MPE, Pad und Effekte von AF Poly.</summary>
public sealed partial class PolyParameters : IPadSoundSettings
{
    /// <summary>Plätze der Modulationsmatrix.</summary>
    public const int MatrixSlotCount = 16;

    /// <summary>Anzahl der Makros.</summary>
    public const int MacroCount = 6;

    /// <summary>Anzahl der LFOs.</summary>
    public const int LfoCount = 2;

    /// <summary>LFO 1 (mit Verzögerung, wie beim Jupiter) und LFO 2 (Vibrato auf dem Modulationsrad).</summary>
    public WaveLfoSettings[] Lfos { get; set; } =
    [
        new WaveLfoSettings { Shape = WaveLfoShape.Triangle, RateHz = 5.0, IsPerVoice = true, IsRetriggered = true },
        new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 5.5, IsPerVoice = false, IsRetriggered = false },
    ];

    /// <summary>
    /// Verzögerung und Einblenden gemeinsamer LFOs zählen ab der ersten Taste nach einer Pause statt je Note (Juno:
    /// ein LFO für alle Stimmen, gebunden gespielte Noten behalten das Vibrato).
    /// </summary>
    public bool IsLfoDelayShared { get; set; }

    /// <summary>Vibrato von LFO 2 über das Modulationsrad 0 … 1 (1 = ±1 Halbton bei vollem Rad).</summary>
    public double ModWheelVibrato { get; set; } = 0.25;

    /// <summary>Die 16 Plätze der Modulationsmatrix.</summary>
    public PolyModulationSlot[] Matrix { get; set; } = [.. Enumerable.Range(0, MatrixSlotCount).Select(_ => new PolyModulationSlot())];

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
    public PolyParameters?[] MorphCorners { get; set; } = new PolyParameters?[4];

    /// <summary>Bewegung 0 … 2: Faktor für alle LFO-Mengen und das Vibrato.</summary>
    public double MotionScale { get; set; } = 1.0;

    /// <summary>Breite 0 … 2: Faktor für Panorama-Streuung, Unison-Breite und Chorus.</summary>
    public double WidthScale { get; set; } = 1.0;

    /// <summary>Raum −1 … +1: mehr oder weniger Hall und Delay.</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Eingebaute Effekte.</summary>
    public PolyEffectSettings Effects { get; set; } = new();

    /// <summary>Vocoder zwischen den Stimmen und den Effekten.</summary>
    public VocoderSettings Vocoder { get; set; } = new();

    private void CloneModulation(PolyParameters copy)
    {
        copy.Lfos = [.. Lfos.Select(lfo => lfo.Clone())];
        copy.Matrix = [.. Matrix.Select(slot => slot.Clone())];
        copy.MacroValues = (double[])MacroValues.Clone();
        copy.PadPhysics = PadPhysics.Clone();
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        copy.Effects = Effects.Clone();
        copy.Vocoder = Vocoder.Clone();
    }

    private void NormalizeModulation()
    {
        WaveLfoSettings[] lfos = Lfos ?? [];
        Lfos = [.. Enumerable.Range(0, LfoCount).Select(index => index < lfos.Length && lfos[index] is { } lfo ? lfo : new WaveLfoSettings())];
        foreach (WaveLfoSettings lfo in Lfos)
        {
            lfo.Normalize();
            lfo.RateHz = Math.Clamp(lfo.RateHz, 0.01, 50.0);
        }

        ModWheelVibrato = PolyOscillatorSettings.Clamp(ModWheelVibrato, 0.0, 1.0, 0.25);
        PolyModulationSlot[] slots = Matrix ?? [];
        Matrix = [.. Enumerable.Range(0, MatrixSlotCount).Select(index => index < slots.Length && slots[index] is { } slot ? slot : new PolyModulationSlot())];
        foreach (PolyModulationSlot slot in Matrix)
        {
            slot.Source = Enum.IsDefined(slot.Source) ? slot.Source : PolyModSource.None;
            slot.Via = Enum.IsDefined(slot.Via) ? slot.Via : PolyModSource.None;
            slot.Destination = Enum.IsDefined(slot.Destination) ? slot.Destination : PolyModDestination.None;
            slot.Amount = PolyOscillatorSettings.Clamp(slot.Amount, -1.0, 1.0, 0.0);
        }

        double[] macros = MacroValues ?? [];
        MacroValues = [.. Enumerable.Range(0, MacroCount).Select(index => index < macros.Length ? PolyOscillatorSettings.Clamp(macros[index], 0.0, 1.0, 0.0) : 0.0)];
        MpePitchBendRange = PolyOscillatorSettings.Clamp(MpePitchBendRange, 0.0, 96.0, 48.0);
        PadX = PolyOscillatorSettings.Clamp(PadX, 0.0, 1.0, 0.0);
        PadY = PolyOscillatorSettings.Clamp(PadY, 0.0, 1.0, 0.0);
        PadZ = PolyOscillatorSettings.Clamp(PadZ, 0.0, 1.0, 0.0);
        PadMode = Enum.IsDefined(PadMode) ? PadMode : PadMode.Assign;
        PadReleaseBehavior = Enum.IsDefined(PadReleaseBehavior) ? PadReleaseBehavior : PadReleaseBehavior.Hold;
        PadPlayMode = Enum.IsDefined(PadPlayMode) ? PadPlayMode : PadPlayMode.Off;
        PadScale = Enum.IsDefined(PadScale) ? PadScale : PadScale.PentatonicMinor;
        PadSpringMilliseconds = PolyOscillatorSettings.Clamp(PadSpringMilliseconds, 20.0, 5_000.0, 300.0);
        PadNoteNumber = Math.Clamp(PadNoteNumber, 0, 127);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        PolyParameters?[] corners = MorphCorners ?? [];
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => index < corners.Length ? corners[index] : null)];
        foreach (PolyParameters? corner in MorphCorners)
        {
            if (corner is not null)
            {
                corner.MorphCorners = new PolyParameters?[4];
                corner.LayerB = null;
                corner.Normalize();
            }
        }

        MotionScale = PolyOscillatorSettings.Clamp(MotionScale, 0.0, 2.0, 1.0);
        WidthScale = PolyOscillatorSettings.Clamp(WidthScale, 0.0, 2.0, 1.0);
        SpaceOffset = PolyOscillatorSettings.Clamp(SpaceOffset, -1.0, 1.0, 0.0);
        PolyEffectSettings effects = Effects ?? new PolyEffectSettings();
        effects.Chorus ??= new PolyChorusSettings();
        effects.Chorus.Mode = Enum.IsDefined(effects.Chorus.Mode) ? effects.Chorus.Mode : PolyChorusMode.Off;
        effects.Chorus.Mix = PolyOscillatorSettings.Clamp(effects.Chorus.Mix, 0.0, 1.0, 0.5);
        effects.Delay = NormalizedDelay(effects.Delay);
        effects.Reverb = NormalizedReverb(effects.Reverb);
        Effects = effects;
        Vocoder = (Vocoder ?? new VocoderSettings()).Normalize();
    }

    private static WaveDelaySettings NormalizedDelay(WaveDelaySettings? delay)
    {
        WaveDelaySettings settings = delay ?? new WaveDelaySettings { IsEnabled = false };
        settings.Normalize();
        return settings;
    }

    private static WaveReverbSettings NormalizedReverb(WaveReverbSettings? reverb)
    {
        WaveReverbSettings settings = reverb ?? new WaveReverbSettings { IsEnabled = false };
        settings.Normalize();
        return settings;
    }
}
