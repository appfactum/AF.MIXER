using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>Grundwellenform eines Operators.</summary>
public enum FmWaveform
{
    /// <summary>Sinus (wie DX7).</summary>
    Sine,

    /// <summary>Sinus mit 12-Bit-Auflösung (rauer, wie frühe Digitalgeräte).</summary>
    Sine12Bit,

    /// <summary>Sinus mit 8-Bit-Auflösung.</summary>
    Sine8Bit,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Sägezahn (bandbegrenzt).</summary>
    Saw,

    /// <summary>Rechteck (bandbegrenzt).</summary>
    Square,

    /// <summary>Spektralform „Alle“: alle Obertöne, Breite über Skirt (Skirt 7 ≈ Sägezahn).</summary>
    SpectralAll,

    /// <summary>Spektralform „Ungerade“: nur ungerade Obertöne (Skirt 7 ≈ Rechteck).</summary>
    SpectralOdd,

    /// <summary>Spektralform „Resonanz“: Obertöne um eine verschiebbare Spitze (Resonanz), Breite über Skirt.</summary>
    SpectralResonant,

    /// <summary>Grundton und 2. Oberton.</summary>
    Additive12,

    /// <summary>Grundton und 3. Oberton.</summary>
    Additive13,

    /// <summary>Grundton und 5. Oberton.</summary>
    Additive15,

    /// <summary>Obertöne 1 bis 5 gleich laut.</summary>
    Additive12345,

    /// <summary>Weißes Rauschen.</summary>
    Noise,

    /// <summary>Zufallsstufen, je Periode ein neuer Wert (Sample &amp; Hold).</summary>
    NoiseSampleAndHold,
}

/// <summary>Anschlagkurve: wie die Anschlagstärke der Tasten auf den Klang wirkt.</summary>
public enum FmVelocityCurve
{
    /// <summary>Unverändert.</summary>
    Normal,

    /// <summary>Weich: leichter Anschlag klingt schon kräftig.</summary>
    Soft,

    /// <summary>Hart: volle Stärke erst bei festem Anschlag.</summary>
    Hard,

    /// <summary>Fest: jede Note gleich stark (80 %).</summary>
    Fixed,
}

/// <summary>Was ein Operator mit den Signalen der Operatoren macht, die auf ihn zeigen.</summary>
public enum FmOperatorMode
{
    /// <summary>Frequenzmodulation (Phasenmodulation) wie DX7.</summary>
    FrequencyModulation,

    /// <summary>Ringmodulation: eigene Welle mal Eingang.</summary>
    RingModulation,

    /// <summary>Filter: der Eingang läuft durch einen Tiefpass, dessen Eckfrequenz der Operatorfrequenz folgt.</summary>
    Filter,

    /// <summary>Filter-FM: die eigene Welle läuft durch einen Tiefpass, dessen Eckfrequenz der Eingang moduliert.</summary>
    FilterFm,

    /// <summary>Wavefolder: eigene Welle plus Eingang werden gefaltet (mehr Obertöne mit mehr Pegel).</summary>
    WaveFolder,
}

/// <summary>Ein Operator: DX7-Parameter plus Wellenform, Modus und Panorama.</summary>
public sealed class FmOperatorSettings
{
    /// <summary>Operator rechnet mit (aus = stumm und ohne Wirkung).</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Hörbar (Träger) – sein Ausgang geht in die Summe.</summary>
    public bool IsCarrier { get; set; }

    /// <summary>Hüllkurven-Raten R1–R4 (0–99).</summary>
    public int[] Rates { get; set; } = [99, 99, 99, 99];

    /// <summary>Hüllkurven-Pegel L1–L4 (0–99).</summary>
    public int[] Levels { get; set; } = [99, 99, 99, 0];

    /// <summary>Ausgangspegel 0–99.</summary>
    public int OutputLevel { get; set; }

    /// <summary>Anschlagempfindlichkeit 0–7.</summary>
    public int VelocitySensitivity { get; set; }

    /// <summary>Empfindlichkeit für Lautstärke-Modulation des LFO 0–3.</summary>
    public int AmplitudeModulationSensitivity { get; set; }

    /// <summary>Ratenskalierung 0–7.</summary>
    public int RateScaling { get; set; }

    /// <summary>Trennpunkt der Pegelskalierung 0–99 (39 = C3).</summary>
    public int BreakPoint { get; set; } = 39;

    /// <summary>Tiefe links 0–99.</summary>
    public int LeftDepth { get; set; }

    /// <summary>Tiefe rechts 0–99.</summary>
    public int RightDepth { get; set; }

    /// <summary>Kurve links 0–3 (−LIN, −EXP, +EXP, +LIN).</summary>
    public int LeftCurve { get; set; }

    /// <summary>Kurve rechts 0–3.</summary>
    public int RightCurve { get; set; }

    /// <summary>Feste Frequenz statt Verhältnis zur Tonhöhe.</summary>
    public bool IsFixedFrequency { get; set; }

    /// <summary>Grobwert 0–31 (Verhältnis: 0 = 0,5; fest: 1/10/100/1000 Hz).</summary>
    public int Coarse { get; set; } = 1;

    /// <summary>Feinwert 0–99.</summary>
    public int Fine { get; set; }

    /// <summary>Verstimmung 0–14 (7 = keine).</summary>
    public int Detune { get; set; } = 7;

    /// <summary>Wellenform.</summary>
    public FmWaveform Waveform { get; set; } = FmWaveform.Sine;

    /// <summary>Breite der Spektralform 0–7.</summary>
    public int Skirt { get; set; } = 3;

    /// <summary>Lage der Spitze der Resonanz-Form 0–7.</summary>
    public int Resonance { get; set; }

    /// <summary>Operator-Modus.</summary>
    public FmOperatorMode Mode { get; set; } = FmOperatorMode.FrequencyModulation;

    /// <summary>Stärke des Modus 0–1: Resonanz (Filter), Eckfrequenz über dem Grundton (Filter-FM), Faltung (Wavefolder).</summary>
    public double ModeAmount { get; set; } = 0.3;

    /// <summary>Panorama −1 (links) … +1 (rechts); nur für Träger.</summary>
    public double Pan { get; set; }

    /// <summary>Verhältnis zur Tonhöhe (ohne Verstimmung), z. B. 1,00 oder 14,00.</summary>
    [JsonIgnore]
    public double Ratio => (Coarse == 0 ? 0.5 : Coarse) * (1.0 + (Fine / 100.0));

    /// <summary>Feste Frequenz in Hz.</summary>
    [JsonIgnore]
    public double FixedFrequencyHz => Math.Pow(10.0, (Coarse & 3) + (Fine / 100.0));

    /// <summary>Tiefe Kopie.</summary>
    public FmOperatorSettings Clone()
    {
        FmOperatorSettings copy = (FmOperatorSettings)MemberwiseClone();
        copy.Rates = (int[])Rates.Clone();
        copy.Levels = (int[])Levels.Clone();
        return copy;
    }
}

/// <summary>
/// Ein Klang des FM-Synthesizers mit bis zu acht Operatoren: freie Modulationsmatrix (jeder Operator kann jeden
/// modulieren), eine DX7-Rückkopplungsschleife, Tonhöhen-Hüllkurve und LFO wie beim DX7.
/// DX7-Voices werden verlustfrei übernommen (<see cref="FromDx7"/>) und klingen wie zuvor.
/// </summary>
/// <remarks>
/// Berechnet wird von Operator 8 nach 1. Moduliert ein Operator einen mit kleinerer Nummer, wirkt sein Wert aus
/// demselben Sample (wie beim DX7); zeigt eine Verbindung auf einen Operator mit gleicher oder größerer Nummer,
/// wirkt der Wert des vorigen Samples.
/// </remarks>
public sealed partial class FmPatch
{
    /// <summary>Anzahl Operatoren.</summary>
    public const int OperatorCount = 8;

    /// <summary>Größte Modulationstiefe einer Verbindung (1 = DX7).</summary>
    public const double MaximumModulationDepth = 2.0;

    /// <summary>Plätze der Modulationsmatrix.</summary>
    public const int ModulationSlotCount = 16;

    /// <summary>Anzahl Makros.</summary>
    public const int MacroCount = 4;

    /// <summary>Name.</summary>
    public string Name { get; set; } = "INIT";

    /// <summary>Kennung der zuletzt angewendeten Algorithmus-Vorlage („dx7.5“, „fm8.pairs“); leer = frei verändert.</summary>
    public string AlgorithmIdentifier { get; set; } = string.Empty;

    /// <summary>Operatoren 1–8 (Index 0 = Operator 1).</summary>
    public FmOperatorSettings[] Operators { get; set; } = CreateOperators();

    /// <summary>Modulationstiefen: Index (Modulator − 1) · 8 + (Ziel − 1); 0 = keine Verbindung, 1 = DX7.</summary>
    public double[] ModulationDepths { get; set; } = new double[OperatorCount * OperatorCount];

    /// <summary>Operator, dessen Ausgang zurückgeführt wird (1–8).</summary>
    public int FeedbackSource { get; set; } = 6;

    /// <summary>Operator, in dessen Phase die Rückkopplung eingeht (1–8).</summary>
    public int FeedbackTarget { get; set; } = 6;

    /// <summary>Rückkopplung 0–7 (DX7-Skala; Zwischenwerte erlaubt).</summary>
    public double FeedbackAmount { get; set; }

    /// <summary>Tonhöhen-Hüllkurve: Raten R1–R4 (0–99).</summary>
    public int[] PitchRates { get; set; } = [99, 99, 99, 99];

    /// <summary>Tonhöhen-Hüllkurve: Pegel L1–L4 (0–99, 50 = keine Verstimmung).</summary>
    public int[] PitchLevels { get; set; } = [50, 50, 50, 50];

    /// <summary>Phasen der Operatoren bei jedem Anschlag auf null.</summary>
    public bool IsOscillatorKeySyncOn { get; set; } = true;

    /// <summary>LFO-Tempo 0–99.</summary>
    public int LfoSpeed { get; set; } = 35;

    /// <summary>LFO-Verzögerung 0–99.</summary>
    public int LfoDelay { get; set; }

    /// <summary>LFO-Tonhöhentiefe 0–99.</summary>
    public int LfoPitchDepth { get; set; }

    /// <summary>LFO-Lautstärketiefe 0–99.</summary>
    public int LfoAmplitudeDepth { get; set; }

    /// <summary>LFO beginnt bei jedem Anschlag neu.</summary>
    public bool IsLfoKeySyncOn { get; set; } = true;

    /// <summary>LFO-Wellenform 0 Dreieck, 1 Säge ab, 2 Säge auf, 3 Rechteck, 4 Sinus, 5 S&amp;H.</summary>
    public int LfoWaveform { get; set; } = 4;

    /// <summary>Empfindlichkeit für Tonhöhen-Modulation 0–7.</summary>
    public int PitchModulationSensitivity { get; set; } = 3;

    /// <summary>
    /// Lautstärke des Klangs in dB (−48 … +24). Werks-Presets werden über den Pegelabgleich der Spur angepasst;
    /// sobald ein Preset bearbeitet oder als eigenes gespeichert wird, steht der Abgleich hier im Klang.
    /// </summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Transponierung in Halbtönen (0 = C3 spielt C3).</summary>
    public int TransposeSemitones { get; set; }

    /// <summary>Stimmenfilter hinter der Summe der Träger.</summary>
    public FmFilterSettings Filter { get; set; } = new();

    /// <summary>LFO 2 (je Stimme).</summary>
    public FmLfoSettings Lfo2 { get; set; } = new();

    /// <summary>LFO 3 (je Stimme).</summary>
    public FmLfoSettings Lfo3 { get; set; } = new() { RateHz = 0.5, Waveform = FmLfoWaveform.Triangle };

    /// <summary>Modulations-Hüllkurve 1 (auch für das Filter).</summary>
    public FmEnvelopeSettings ModEnvelope1 { get; set; } = new();

    /// <summary>Modulations-Hüllkurve 2.</summary>
    public FmEnvelopeSettings ModEnvelope2 { get; set; } = new();

    /// <summary>Modulationsmatrix (16 Plätze).</summary>
    public FmModulationSlot[] ModulationSlots { get; set; } = CreateSlots();

    /// <summary>Werte der Makros 1–4 (0 … 1); Quellen in der Matrix.</summary>
    public double[] MacroValues { get; set; } = new double[MacroCount];

    /// <summary>Bereich des Tonhöhenrads in Halbtönen (0–24; DX7: 2).</summary>
    public int PitchBendRange { get; set; } = 2;

    /// <summary>MPE: jede Note auf eigenem Kanal mit eigenem Tonhöhenrad, Druck und Slide.</summary>
    public bool IsMpeEnabled { get; set; }

    /// <summary>Bereich des Tonhöhenrads je Note bei MPE in Halbtönen (Standard 48).</summary>
    public int MpePitchBendRange { get; set; } = 48;

    /// <summary>Spielweise: polyfon, mono oder legato.</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Stimmen je Note (Unisono) 1–8.</summary>
    public int UnisonVoices { get; set; } = 1;

    /// <summary>Verstimmung der Unisono-Stimmen in Cent (Abstand der äußeren Stimmen, 0–100).</summary>
    public double UnisonDetuneCents { get; set; } = 14.0;

    /// <summary>Stereobreite der Unisono-Stimmen 0 … 1.</summary>
    public double UnisonSpread { get; set; } = 0.6;

    /// <summary>Portamento: Gleitzeit zur neuen Tonhöhe in Sekunden (0 = aus).</summary>
    public double PortamentoSeconds { get; set; }

    /// <summary>Portamento nur bei gebunden gespielten Noten.</summary>
    public bool IsPortamentoLegatoOnly { get; set; }

    /// <summary>Anschlagkurve.</summary>
    public FmVelocityCurve VelocityCurve { get; set; } = FmVelocityCurve.Normal;

    /// <summary>Vintage 0 … 1: leichte Tonhöhendrift, gröbere Wandlung (wie 12-Bit) und sanfte Höhendämpfung.</summary>
    public double VintageAmount { get; set; }

    /// <summary>Operator (1–8).</summary>
    public FmOperatorSettings Operator(int operatorNumber) => Operators[operatorNumber - 1];

    /// <summary>Modulationstiefe von <paramref name="modulator"/> auf <paramref name="target"/> (beide 1–8).</summary>
    public double ModulationDepth(int modulator, int target) => ModulationDepths[((modulator - 1) * OperatorCount) + target - 1];

    /// <summary>Setzt eine Modulationstiefe (0 löscht die Verbindung).</summary>
    public void SetModulationDepth(int modulator, int target, double depth)
        => ModulationDepths[((modulator - 1) * OperatorCount) + target - 1] = Math.Clamp(double.IsFinite(depth) ? depth : 0.0, 0.0, MaximumModulationDepth);

    /// <summary>
    /// True, wenn der Klang Obertöne über einen Sinus hinaus erzeugt (Wellenformen, Ring, Filter, Wavefolder):
    /// dann rechnet der Synthesizer doppelt so schnell und filtert Spiegelfrequenzen heraus.
    /// </summary>
    [JsonIgnore]
    public bool NeedsOversampling => Operators.Any(op => op.IsEnabled
        && (op.Waveform is not (FmWaveform.Sine or FmWaveform.Noise or FmWaveform.NoiseSampleAndHold) || op.Mode != FmOperatorMode.FrequencyModulation));

    /// <summary>Anzahl hörbarer, eingeschalteter Operatoren.</summary>
    [JsonIgnore]
    public int CarrierCount => Operators.Count(op => op.IsEnabled && op.IsCarrier);

    /// <summary>Tiefe Kopie.</summary>
    public FmPatch Clone()
    {
        FmPatch copy = (FmPatch)MemberwiseClone();
        copy.Operators = [.. Operators.Select(op => op.Clone())];
        copy.ModulationDepths = (double[])ModulationDepths.Clone();
        copy.PitchRates = (int[])PitchRates.Clone();
        copy.PitchLevels = (int[])PitchLevels.Clone();
        copy.Filter = Filter.Clone();
        copy.Lfo2 = Lfo2.Clone();
        copy.Lfo3 = Lfo3.Clone();
        copy.ModEnvelope1 = ModEnvelope1.Clone();
        copy.ModEnvelope2 = ModEnvelope2.Clone();
        copy.ModulationSlots = [.. ModulationSlots.Select(slot => slot.Clone())];
        copy.MacroValues = (double[])MacroValues.Clone();
        ClonePad(copy);
        return copy;
    }

    /// <summary>Bringt alle Werte in ihren gültigen Bereich (nach dem Laden einer Datei).</summary>
    public FmPatch Normalize()
    {
        if (Operators is not { Length: OperatorCount })
        {
            FmOperatorSettings[] operators = CreateOperators();
            for (int index = 0; index < Math.Min(OperatorCount, Operators?.Length ?? 0); index++)
            {
                operators[index] = Operators![index] ?? new FmOperatorSettings();
            }

            Operators = operators;
        }

        if (ModulationDepths is not { Length: OperatorCount * OperatorCount })
        {
            double[] depths = new double[OperatorCount * OperatorCount];
            ModulationDepths?.AsSpan(0, Math.Min(depths.Length, ModulationDepths.Length)).CopyTo(depths);
            ModulationDepths = depths;
        }

        for (int index = 0; index < ModulationDepths.Length; index++)
        {
            ModulationDepths[index] = Math.Clamp(double.IsFinite(ModulationDepths[index]) ? ModulationDepths[index] : 0.0, 0.0, MaximumModulationDepth);
        }

        foreach (FmOperatorSettings op in Operators)
        {
            op.Rates = ClampStages(op.Rates, 99, 99);
            op.Levels = ClampStages(op.Levels, 99, 0);
            op.OutputLevel = Math.Clamp(op.OutputLevel, 0, 99);
            op.VelocitySensitivity = Math.Clamp(op.VelocitySensitivity, 0, 7);
            op.AmplitudeModulationSensitivity = Math.Clamp(op.AmplitudeModulationSensitivity, 0, 3);
            op.RateScaling = Math.Clamp(op.RateScaling, 0, 7);
            op.BreakPoint = Math.Clamp(op.BreakPoint, 0, 99);
            op.LeftDepth = Math.Clamp(op.LeftDepth, 0, 99);
            op.RightDepth = Math.Clamp(op.RightDepth, 0, 99);
            op.LeftCurve = Math.Clamp(op.LeftCurve, 0, 3);
            op.RightCurve = Math.Clamp(op.RightCurve, 0, 3);
            op.Coarse = Math.Clamp(op.Coarse, 0, 31);
            op.Fine = Math.Clamp(op.Fine, 0, 99);
            op.Detune = Math.Clamp(op.Detune, 0, 14);
            op.Skirt = Math.Clamp(op.Skirt, 0, 7);
            op.Resonance = Math.Clamp(op.Resonance, 0, 7);
            op.ModeAmount = Math.Clamp(double.IsFinite(op.ModeAmount) ? op.ModeAmount : 0.0, 0.0, 1.0);
            op.Pan = Math.Clamp(double.IsFinite(op.Pan) ? op.Pan : 0.0, -1.0, 1.0);
            op.Waveform = Enum.IsDefined(op.Waveform) ? op.Waveform : FmWaveform.Sine;
            op.Mode = Enum.IsDefined(op.Mode) ? op.Mode : FmOperatorMode.FrequencyModulation;
        }

        PitchRates = ClampStages(PitchRates, 99, 99);
        PitchLevels = ClampStages(PitchLevels, 99, 50);
        FeedbackSource = Math.Clamp(FeedbackSource, 1, OperatorCount);
        FeedbackTarget = Math.Clamp(FeedbackTarget, 1, OperatorCount);
        FeedbackAmount = Math.Clamp(double.IsFinite(FeedbackAmount) ? FeedbackAmount : 0.0, 0.0, 7.0);
        LfoSpeed = Math.Clamp(LfoSpeed, 0, 99);
        LfoDelay = Math.Clamp(LfoDelay, 0, 99);
        LfoPitchDepth = Math.Clamp(LfoPitchDepth, 0, 99);
        LfoAmplitudeDepth = Math.Clamp(LfoAmplitudeDepth, 0, 99);
        LfoWaveform = Math.Clamp(LfoWaveform, 0, 5);
        PitchModulationSensitivity = Math.Clamp(PitchModulationSensitivity, 0, 7);
        TransposeSemitones = Math.Clamp(TransposeSemitones, -48, 48);
        Name ??= string.Empty;
        AlgorithmIdentifier ??= string.Empty;
        Filter ??= new FmFilterSettings();
        Filter.Normalize();
        Lfo2 ??= new FmLfoSettings();
        Lfo2.Normalize();
        Lfo3 ??= new FmLfoSettings();
        Lfo3.Normalize();
        ModEnvelope1 ??= new FmEnvelopeSettings();
        ModEnvelope1.Normalize();
        ModEnvelope2 ??= new FmEnvelopeSettings();
        ModEnvelope2.Normalize();
        if (ModulationSlots is not { Length: ModulationSlotCount })
        {
            FmModulationSlot[] slots = CreateSlots();
            for (int index = 0; index < Math.Min(ModulationSlotCount, ModulationSlots?.Length ?? 0); index++)
            {
                slots[index] = ModulationSlots![index] ?? new FmModulationSlot();
            }

            ModulationSlots = slots;
        }

        for (int index = 0; index < ModulationSlotCount; index++)
        {
            ModulationSlots[index] ??= new FmModulationSlot();
            ModulationSlots[index].Normalize();
        }

        if (MacroValues is not { Length: MacroCount })
        {
            double[] macros = new double[MacroCount];
            MacroValues?.AsSpan(0, Math.Min(MacroCount, MacroValues.Length)).CopyTo(macros);
            MacroValues = macros;
        }

        for (int index = 0; index < MacroCount; index++)
        {
            MacroValues[index] = FmModulationMath.Clamp01(MacroValues[index]);
        }

        VolumeDecibels = Math.Clamp(double.IsFinite(VolumeDecibels) ? Math.Round(VolumeDecibels, 2) : 0.0, -48.0, 24.0);
        PlayMode = Enum.IsDefined(PlayMode) ? PlayMode : PolyphonicPlayMode.Poly;
        UnisonVoices = Math.Clamp(UnisonVoices, 1, 8);
        UnisonDetuneCents = Math.Clamp(double.IsFinite(UnisonDetuneCents) ? UnisonDetuneCents : 0.0, 0.0, 100.0);
        UnisonSpread = FmModulationMath.Clamp01(UnisonSpread);
        PortamentoSeconds = Math.Clamp(double.IsFinite(PortamentoSeconds) ? PortamentoSeconds : 0.0, 0.0, 5.0);
        VelocityCurve = Enum.IsDefined(VelocityCurve) ? VelocityCurve : FmVelocityCurve.Normal;
        VintageAmount = FmModulationMath.Clamp01(VintageAmount);
        PitchBendRange = Math.Clamp(PitchBendRange, 0, 24);
        MpePitchBendRange = Math.Clamp(MpePitchBendRange, 0, 96);
        NormalizePad();
        return this;
    }

    /// <summary>
    /// Übernimmt eine DX7-Voice: Operatoren 1–6 mit allen Werten, Algorithmus als Matrix (Tiefe 1),
    /// Operatoren 7 und 8 aus.
    /// </summary>
    public static FmPatch FromDx7(Dx7VoiceData voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        FmPatch patch = new() { Name = voice.Name.Trim() };
        for (int operatorNumber = 1; operatorNumber <= Dx7VoiceData.OperatorCount; operatorNumber++)
        {
            FmOperatorSettings op = patch.Operator(operatorNumber);
            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                op.Rates[stageIndex] = voice.OperatorParameter(operatorNumber, Dx7VoiceData.RateOffset + stageIndex);
                op.Levels[stageIndex] = voice.OperatorParameter(operatorNumber, Dx7VoiceData.LevelOffset + stageIndex);
            }

            op.OutputLevel = voice.OperatorParameter(operatorNumber, Dx7VoiceData.OutputLevelOffset);
            op.VelocitySensitivity = voice.OperatorParameter(operatorNumber, Dx7VoiceData.VelocitySensitivityOffset);
            op.AmplitudeModulationSensitivity = voice.OperatorParameter(operatorNumber, Dx7VoiceData.AmplitudeModulationSensitivityOffset);
            op.RateScaling = voice.OperatorParameter(operatorNumber, Dx7VoiceData.RateScalingOffset);
            op.BreakPoint = voice.OperatorParameter(operatorNumber, Dx7VoiceData.BreakPointOffset);
            op.LeftDepth = voice.OperatorParameter(operatorNumber, Dx7VoiceData.LeftDepthOffset);
            op.RightDepth = voice.OperatorParameter(operatorNumber, Dx7VoiceData.RightDepthOffset);
            op.LeftCurve = voice.OperatorParameter(operatorNumber, Dx7VoiceData.LeftCurveOffset);
            op.RightCurve = voice.OperatorParameter(operatorNumber, Dx7VoiceData.RightCurveOffset);
            op.IsFixedFrequency = voice.OperatorParameter(operatorNumber, Dx7VoiceData.OscillatorModeOffset) == 1;
            op.Coarse = voice.OperatorParameter(operatorNumber, Dx7VoiceData.FrequencyCoarseOffset);
            op.Fine = voice.OperatorParameter(operatorNumber, Dx7VoiceData.FrequencyFineOffset);
            op.Detune = voice.OperatorParameter(operatorNumber, Dx7VoiceData.DetuneOffset);
        }

        patch.Operator(7).IsEnabled = false;
        patch.Operator(8).IsEnabled = false;
        FmAlgorithms.Dx7(voice.AlgorithmNumber).ApplyTo(patch);
        patch.FeedbackAmount = voice[Dx7VoiceData.FeedbackIndex];
        for (int stageIndex = 0; stageIndex < 4; stageIndex++)
        {
            patch.PitchRates[stageIndex] = voice[Dx7VoiceData.PitchRateIndex + stageIndex];
            patch.PitchLevels[stageIndex] = voice[Dx7VoiceData.PitchLevelIndex + stageIndex];
        }

        patch.IsOscillatorKeySyncOn = voice[Dx7VoiceData.OscillatorKeySyncIndex] != 0;
        patch.LfoSpeed = voice[Dx7VoiceData.LfoSpeedIndex];
        patch.LfoDelay = voice[Dx7VoiceData.LfoDelayIndex];
        patch.LfoPitchDepth = voice[Dx7VoiceData.LfoPitchModulationDepthIndex];
        patch.LfoAmplitudeDepth = voice[Dx7VoiceData.LfoAmplitudeModulationDepthIndex];
        patch.IsLfoKeySyncOn = voice[Dx7VoiceData.LfoKeySyncIndex] != 0;
        patch.LfoWaveform = voice[Dx7VoiceData.LfoWaveformIndex];
        patch.PitchModulationSensitivity = voice[Dx7VoiceData.PitchModulationSensitivityIndex];
        patch.TransposeSemitones = voice[Dx7VoiceData.TransposeIndex] - 24;
        return patch;
    }

    private static int[] ClampStages(int[]? stages, int maximum, int fallback)
    {
        int[] clamped = new int[4];
        for (int stageIndex = 0; stageIndex < 4; stageIndex++)
        {
            clamped[stageIndex] = stages is not null && stageIndex < stages.Length ? Math.Clamp(stages[stageIndex], 0, maximum) : fallback;
        }

        return clamped;
    }

    /// <summary>Erster freier Platz der Matrix (−1, wenn alle belegt).</summary>
    public int FirstFreeModulationSlot()
    {
        for (int index = 0; index < ModulationSlots.Length; index++)
        {
            FmModulationSlot slot = ModulationSlots[index];
            if (slot.Source == FmModulationSource.None && slot.Destination == FmModulationDestination.None)
            {
                return index;
            }
        }

        return -1;
    }

    private static FmModulationSlot[] CreateSlots()
    {
        FmModulationSlot[] slots = new FmModulationSlot[ModulationSlotCount];
        for (int index = 0; index < ModulationSlotCount; index++)
        {
            slots[index] = new FmModulationSlot();
        }

        return slots;
    }

    private static FmOperatorSettings[] CreateOperators()
    {
        FmOperatorSettings[] operators = new FmOperatorSettings[OperatorCount];
        for (int index = 0; index < OperatorCount; index++)
        {
            operators[index] = new FmOperatorSettings();
        }

        return operators;
    }
}
