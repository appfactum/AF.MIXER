using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

// Kästen des Editors von AF Saw: Regler, Auswahlen und Schalter je Modul, Modulation, Effekte und Klang-Einstellungen.
public sealed partial class SawEditorViewModel
{
    /// <summary>
    /// Muster des Gates zur Auswahl (Zeichen: „x“ voll, „o“ halb, „-“ Pause). Platz 0 ist „Aus“ (das Gate ruht, die Schritte
    /// bleiben), Platz 1 „Eigenes“ (eingeschaltet mit den Schritten, wie sie sind).
    /// </summary>
    internal static readonly (string NameKey, string Steps)[] GatePatterns =
    [
        ("Saw_GatePattern_Off", string.Empty),
        ("Saw_GatePattern_Custom", string.Empty),
        ("Saw_GatePattern_Eighths", "x-x-x-x-x-x-x-x-"),
        ("Saw_GatePattern_Offbeat", "--x---x---x---x-"),
        ("Saw_GatePattern_Trance1", "xxx-xxx-xxx-xx-x"),
        ("Saw_GatePattern_Trance2", "xx-xx-xxxx-xx-xx"),
        ("Saw_GatePattern_Trance3", "x-xx-xx-x-xx-xx-"),
        ("Saw_GatePattern_Gallop", "x-xxx-xxx-xxx-xx"),
        ("Saw_GatePattern_Syncopated", "x--x--x-x--x--x-"),
        ("Saw_GatePattern_Stutter", "xxxx----xxxx--xx"),
        ("Saw_GatePattern_Wave", "xo-oxo-oxo-oxo-o"),
    ];

    // ---- Bausteine ----
    internal MonoKnobViewModel Knob(string labelKey, Func<SawParameters, double> read, Action<SawParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<SawParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((SawParameters)sound), (sound, value) => write((SawParameters)sound, value), scale, format, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((SawParameters)sound), mergeKey);

    internal MonoChoiceViewModel Choice(string labelKey, Func<SawParameters, int> read, Action<SawParameters, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<SawParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((SawParameters)sound), (sound, value) => write((SawParameters)sound, value), count, name, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((SawParameters)sound), mergeKey);

    internal MonoToggleViewModel Toggle(string labelKey, Func<SawParameters, bool> read, Action<SawParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<SawParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((SawParameters)sound), (sound, value) => write((SawParameters)sound, value), level, helpKey,
            isApplicable is null ? null : sound => isApplicable((SawParameters)sound), mergeKey);

    private MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<SawParameters, bool>? isApplicable = null, bool isWhole = false)
        => new(isWhole ? _whole : this, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((SawParameters)sound));

    private static TControl When<TControl>(TControl control, Func<SawParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<SawParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((SawParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((SawParameters)sound));

    private MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<SawParameters, bool> usesAlternative, bool isWhole = false)
        => new(isWhole ? _whole : this, primary, alternative, sound => usesAlternative((SawParameters)sound));

    private static SawModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => SawModSource.PadX,
        PadAxis.Y => SawModSource.PadY,
        _ => SawModSource.PadZ,
    };

    private string Division(int value) => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value);

    private static readonly int DivisionCount = Enum.GetValues<WaveSyncDivision>().Length;

    // ---- Synth ----
    private List<MonoSectionViewModel> BuildSynthSections() =>
    [
        BuildStack(0),
        BuildStack(1),
        Section("Saw_SubNoise",
        [
            Knob("Mono_SubLevel", sound => sound.SubLevel, (sound, value) => sound.SubLevel = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Sub").ModulatedAs((int)SawModDestination.SubLevel),
            Choice("Poly_SubOctaves", sound => sound.SubOctaves - 1, (sound, value) => sound.SubOctaves = value + 1, 2,
                index => Text(index == 0 ? "Poly_SubOneOctave" : "Poly_SubTwoOctaves")),
            Toggle("Saw_SubSquare", sound => sound.IsSubSquare, (sound, value) => sound.IsSubSquare = value, helpKey: "Help_Saw_Sub"),
            Knob("Mono_NoiseLevel", sound => sound.NoiseLevel, (sound, value) => sound.NoiseLevel = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)SawModDestination.NoiseLevel),
            When(Knob("Saw_NoiseColor", sound => sound.NoiseCutoffHz, (sound, value) => sound.NoiseCutoffHz = value, new MonoKnobScale(200.0, 20_000.0, true), Hertz),
                sound => sound.NoiseLevel > 0.0, "Saw_ReasonNoiseOff", "Saw_FixNoiseOn", sound => sound.NoiseLevel = 0.2),
        ]),
        Section("Mono_Filter",
        [
            Choice("Saw_FilterType", sound => (int)sound.FilterType, (sound, value) => sound.FilterType = (SawFilterType)value,
                EnumCount<SawFilterType>(), EnumNames<SawFilterType>(), helpKey: "Help_Saw_Filter"),
            Knob("Mono_Cutoff", sound => sound.FilterCutoffHz, (sound, value) => sound.FilterCutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz).ModulatedAs((int)SawModDestination.Cutoff),
            Knob("Mono_Resonance", sound => sound.FilterResonance, (sound, value) => sound.FilterResonance = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)SawModDestination.Resonance),
            Knob("Mono_FilterDrive", sound => sound.FilterDrive, (sound, value) => sound.FilterDrive = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Mono_KeyTracking", sound => sound.FilterKeyTracking, (sound, value) => sound.FilterKeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
            Knob("Mono_VelocityToFilter", sound => sound.FilterVelocityOctaves, (sound, value) => sound.FilterVelocityOctaves = value, new MonoKnobScale(0.0, 4.0, Step: 0.05), Octaves, MonoControlLevel.Expert),
        ]),
        BuildEnvelope("Mono_FilterEnvelope", sound => sound.FilterEnvelope, "fenv.",
            Knob("Mono_EnvelopeAmount", sound => sound.FilterEnvelopeOctaves, (sound, value) => sound.FilterEnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves)),
        BuildEnvelope("Mono_AmplitudeEnvelope", sound => sound.AmplitudeEnvelope, "aenv."),
        BuildGate(),
        Section("Saw_Pump",
        [
            Toggle("Wave_FxOn", sound => sound.Pump.IsEnabled, (sound, value) => sound.Pump.IsEnabled = value, helpKey: "Help_Saw_Pump", mergeKey: "pump.on"),
            WhenPump(Knob("Saw_PumpDepth", sound => sound.Pump.Depth, (sound, value) => sound.Pump.Depth = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Pump").ModulatedAs((int)SawModDestination.PumpDepth)),
            WhenPump(Knob("Saw_PumpShape", sound => sound.Pump.Shape, (sound, value) => sound.Pump.Shape = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Pump")),
            WhenPump(Choice("Saw_RhythmDivision", sound => (int)sound.Pump.Division, (sound, value) => sound.Pump.Division = (WaveSyncDivision)value, DivisionCount, Division, mergeKey: "pump.division")),
        ]),
        Section("Poly_Voices",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value,
                3, index => Text("Wave_PolyphonicPlayMode_" + (PolyphonicPlayMode)index), helpKey: "Help_Poly_PlayMode"),
            Knob("Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Poly_Glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, MonoControlLevel.Expert, helpKey: "Help_Poly_GlideLegato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
            Knob("Saw_Drift", sound => sound.Drift, (sound, value) => sound.Drift = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Drift"),
            Knob("Poly_PanSpread", sound => sound.PanSpread, (sound, value) => sound.PanSpread = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)SawModDestination.Pan),
        ]),
        Section("Mono_Output",
        [
            Knob("Saw_WidthScale", sound => sound.WidthScale, (sound, value) => sound.WidthScale = value, new MonoKnobScale(0.0, 2.0), Percent, helpKey: "Help_Saw_WidthScale"),
            Knob("Mono_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)SawModDestination.Amplitude),
            Knob("Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Mono_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones, MonoControlLevel.Expert),
        ]),
    ];

    private static TControl WhenPump<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Pump.IsEnabled, "Saw_ReasonPumpOff", "Saw_FixPumpOn", sound => sound.Pump.IsEnabled = true);

    private static TControl WhenGate<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Gate.IsEnabled, "Saw_ReasonGateOff", "Saw_FixGateOn", sound => sound.Gate.IsEnabled = true);

    private MonoSectionViewModel BuildStack(int index)
    {
        string prefix = "stack" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
        bool isFirst = index == 0;
        SawStackSettings Stack(SawParameters sound) => sound.Stacks[index];
        return Section(isFirst ? "Saw_StackA" : "Saw_StackB",
        [
            Choice("Saw_Waveform", sound => (int)Stack(sound).Waveform, (sound, value) => Stack(sound).Waveform = (SawWaveform)value,
                EnumCount<SawWaveform>(), EnumNames<SawWaveform>(), helpKey: "Help_Saw_Waveform", mergeKey: prefix + "wave"),
            Knob("Saw_StackVoices", sound => Stack(sound).Voices, (sound, value) => Stack(sound).Voices = (int)value, new MonoKnobScale(1.0, SawStackSettings.MaximumVoices, Step: 1.0), Count,
                helpKey: "Help_Saw_StackVoices", mergeKey: prefix + "voices"),
            Knob("Saw_Detune", sound => Stack(sound).Detune, (sound, value) => Stack(sound).Detune = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Detune", mergeKey: prefix + "detune")
                .ModulatedAs((int)(isFirst ? SawModDestination.StackADetune : SawModDestination.StackBDetune)),
            Knob("Saw_Blend", sound => Stack(sound).Blend, (sound, value) => Stack(sound).Blend = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Blend", mergeKey: prefix + "blend")
                .ModulatedAs((int)(isFirst ? SawModDestination.StackABlend : SawModDestination.StackBBlend)),
            Knob("Saw_Width", sound => Stack(sound).Width, (sound, value) => Stack(sound).Width = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Width", mergeKey: prefix + "width")
                .ModulatedAs((int)SawModDestination.Width),
            Knob("Saw_Level", sound => Stack(sound).Level, (sound, value) => Stack(sound).Level = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "level")
                .ModulatedAs((int)(isFirst ? SawModDestination.StackALevel : SawModDestination.StackBLevel)),
            Choice("Saw_Curve", sound => (int)Stack(sound).Curve, (sound, value) => Stack(sound).Curve = (SawDetuneCurve)value,
                EnumCount<SawDetuneCurve>(), EnumNames<SawDetuneCurve>(), helpKey: "Help_Saw_Curve", mergeKey: prefix + "curve"),
            Knob("Saw_Pitch", sound => (Stack(sound).Octave * 12) + Stack(sound).Semitones, (sound, value) =>
                {
                    // Ganze Oktaven und der Rest in Halbtönen (z. B. +19 = eine Oktave und eine Quinte).
                    int semitones = (int)Math.Round(value);
                    int octave = Math.Clamp((int)Math.Truncate(semitones / 12.0), -2, 2);
                    Stack(sound).Octave = octave;
                    Stack(sound).Semitones = semitones - (octave * 12);
                },
                new MonoKnobScale(-24.0, 24.0, Step: 1.0), Semitones, helpKey: "Help_Saw_Pitch", mergeKey: prefix + "pitch"),
            Knob("Mono_Fine", sound => Stack(sound).FineCents, (sound, value) => Stack(sound).FineCents = value, new MonoKnobScale(-50.0, 50.0, Step: 0.5), Cents, mergeKey: prefix + "fine")
                .ModulatedAs((int)(isFirst ? SawModDestination.StackAPitch : SawModDestination.StackBPitch)),

            // Zehnter Platz: die Phase – bei der Pulswelle stattdessen ihre Breite.
            Shared(
                Choice("Saw_Phase", sound => (int)Stack(sound).PhaseMode, (sound, value) => Stack(sound).PhaseMode = (SawPhaseMode)value,
                    EnumCount<SawPhaseMode>(), EnumNames<SawPhaseMode>(), helpKey: "Help_Saw_Phase", mergeKey: prefix + "phase"),
                Knob("Mono_PulseWidth", sound => Stack(sound).PulseWidth, (sound, value) => Stack(sound).PulseWidth = value, new MonoKnobScale(0.05, 0.95, Step: 0.01), Percent,
                    helpKey: "Help_Saw_PulseWidth", mergeKey: prefix + "pw").ModulatedAs((int)SawModDestination.PulseWidth),
                sound => Stack(sound).Waveform == SawWaveform.Pulse),
        ]);
    }

    private MonoSectionViewModel BuildGate() => Section("Saw_Gate",
    [
        // Ein eigener Schalter fehlt mit Absicht (zehn Plätze wie im Entwurf): „Aus“ steht in der Muster-Auswahl.
        Choice("Saw_GatePattern", GatePatternIndex, (sound, value) =>
            {
                sound.Gate.IsEnabled = value > 0;
                if (value > 1)
                {
                    string pattern = GatePatterns[value].Steps;
                    sound.Gate.Steps = [.. Enumerable.Range(0, SawGateSettings.MaximumSteps).Select(index => pattern[index] switch { 'x' => 1.0, 'o' => 0.55, _ => 0.0 })];
                    sound.Gate.StepCount = SawGateSettings.MaximumSteps;
                }
            },
            GatePatterns.Length, index => Text(GatePatterns[index].NameKey), helpKey: "Help_Saw_GatePattern", mergeKey: "gate.pattern"),
        WhenGate(Knob("Saw_GateSteps", sound => sound.Gate.StepCount, (sound, value) => sound.Gate.StepCount = (int)value, new MonoKnobScale(1.0, SawGateSettings.MaximumSteps, Step: 1.0), Count, mergeKey: "gate.count")),
        WhenGate(Choice("Saw_RhythmDivision", sound => (int)sound.Gate.Division, (sound, value) => sound.Gate.Division = (WaveSyncDivision)value, DivisionCount, Division, mergeKey: "gate.division")),
        WhenGate(Knob("Saw_GateDepth", sound => sound.Gate.Depth, (sound, value) => sound.Gate.Depth = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_Gate").ModulatedAs((int)SawModDestination.GateDepth)),
        WhenGate(Knob("Saw_GateSmoothing", sound => sound.Gate.Smoothing, (sound, value) => sound.Gate.Smoothing = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Saw_GateSmoothing")),
        WhenGate(Choice("Saw_GateTarget", sound => (int)sound.Gate.Target, (sound, value) => sound.Gate.Target = (SawGateTarget)value,
            EnumCount<SawGateTarget>(), EnumNames<SawGateTarget>(), helpKey: "Help_Saw_GateTarget", mergeKey: "gate.target")),
        WhenGate(Knob("Saw_GateLength", sound => sound.Gate.Length, (sound, value) => sound.Gate.Length = value, new MonoKnobScale(0.05, 1.0), Percent)),
        WhenGate(Knob("Saw_GateSwing", sound => sound.Gate.Swing, (sound, value) => sound.Gate.Swing = value, new MonoKnobScale(0.0, 1.0), Percent)),
        WhenGate(Knob("Saw_GateStereo", sound => sound.Gate.Stereo, (sound, value) => sound.Gate.Stereo = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Saw_GateStereo")),
        WhenGate(Choice("Saw_GateStart", sound => (int)sound.Gate.Start, (sound, value) => sound.Gate.Start = (SawRhythmStart)value,
            EnumCount<SawRhythmStart>(), EnumNames<SawRhythmStart>(), helpKey: "Help_Saw_GateStart", mergeKey: "gate.start")),
    ]);

    // Platz des Musters: 0 „Aus“, sonst das Muster, das genau den Schritten entspricht, oder 1 („Eigenes“).
    private static int GatePatternIndex(SawParameters sound)
    {
        if (!sound.Gate.IsEnabled)
        {
            return 0;
        }

        if (sound.Gate.StepCount != SawGateSettings.MaximumSteps)
        {
            return 1;
        }

        for (int pattern = 2; pattern < GatePatterns.Length; pattern++)
        {
            string steps = GatePatterns[pattern].Steps;
            bool matches = true;
            for (int index = 0; index < steps.Length && matches; index++)
            {
                double expected = steps[index] switch { 'x' => 1.0, 'o' => 0.55, _ => 0.0 };
                matches = Math.Abs(sound.Gate.Steps[index] - expected) < 0.005;
            }

            if (matches)
            {
                return pattern;
            }
        }

        return 1;
    }

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<SawParameters, EnvelopeSettings> select, string prefix, MonoControlViewModel? extra = null)
    {
        List<MonoControlViewModel> controls =
        [
            Knob("Mono_Attack", sound => select(sound).AttackMilliseconds, (sound, value) => select(sound).AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: prefix + "attack"),
            Knob("Mono_Decay", sound => select(sound).DecayMilliseconds, (sound, value) => select(sound).DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: prefix + "decay"),
            Knob("Mono_Sustain", sound => select(sound).SustainLevel, (sound, value) => select(sound).SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "sustain"),
            Knob("Mono_Release", sound => select(sound).ReleaseMilliseconds, (sound, value) => select(sound).ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: prefix + "release"),
        ];
        if (extra is not null)
        {
            controls.Add(extra);
        }

        controls.Add(Knob("Mono_Curve", sound => select(sound).Curve, (sound, value) => select(sound).Curve = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert, "Help_Poly_Curve", mergeKey: prefix + "curve"));
        return Section(titleKey, controls);
    }

    // ---- Modulation ----
    private List<MonoSectionViewModel> BuildModulationSections() =>
    [
        BuildLfo(0),
        BuildLfo(1),
        BuildEnvelope("Saw_ModEnvelope", sound => sound.ModulationEnvelope, "menv."),
        Section("Poly_VibratoSection",
        [
            Knob("Poly_Vibrato", sound => sound.ModWheelVibrato, (sound, value) => sound.ModWheelVibrato = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Macros",
        [
            .. Enumerable.Range(0, SawParameters.MacroCount).Select(index => (MonoControlViewModel)Knob("Poly_Macro" + (index + 1).ToString(CultureInfo.InvariantCulture),
                sound => sound.MacroValues[index], (sound, value) => sound.MacroValues[index] = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Poly_Macros",
                mergeKey: "macro" + index.ToString(CultureInfo.InvariantCulture), isWhole: true)),
        ], isWhole: true),
        Section("Wave_Mpe",
        [
            Toggle("Wave_Mpe", sound => sound.IsMpeEnabled, (sound, value) => sound.IsMpeEnabled = value, helpKey: "Help_Poly_Mpe", isWhole: true),
            When(Knob("Wave_MpeBendRange", sound => sound.MpePitchBendRange, (sound, value) => sound.MpePitchBendRange = value, new MonoKnobScale(0.0, 96.0, Step: 1.0), Semitones,
                MonoControlLevel.Expert, "Help_Poly_Mpe", isWhole: true), sound => sound.IsMpeEnabled, "Poly_ReasonMpeOff", "Poly_FixMpeOn", sound => sound.IsMpeEnabled = true),
        ], isWhole: true),
        Section("Mono_PadSettings",
        [
            Choice("Mono_PadModeChoice", sound => (int)sound.PadMode, (sound, value) => sound.PadMode = (PadMode)value,
                Enum.GetValues<PadMode>().Length, index => Text("Mono_PadMode_" + (PadMode)index), mergeKey: "pad.mode", isWhole: true),
            When(Knob("Mono_PadSpring", sound => sound.PadSpringMilliseconds, (sound, value) => sound.PadSpringMilliseconds = value,
                new MonoKnobScale(20.0, 3_000.0, true), Milliseconds, mergeKey: "pad.spring", isWhole: true),
                sound => sound.PadReleaseBehavior != PadReleaseBehavior.Hold, "Poly_ReasonPadHolds", "Poly_FixPadSpring", sound => sound.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter),
        ], isWhole: true),
    ];

    private MonoSectionViewModel BuildLfo(int index)
    {
        string prefix = "lfo" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
        WaveLfoSettings Lfo(SawParameters sound) => sound.Lfos[index];
        return Section(index == 0 ? "Wave_Lfo1" : "Wave_Lfo2",
        [
            Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                (int)WaveLfoShape.SmoothRandom + 1, value => Text("Wave_WaveLfoShape_" + (WaveLfoShape)value), mergeKey: prefix + "shape"),
            Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            Shared(
                Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 50.0, true), Hertz, mergeKey: prefix + "rate")
                    .ModulatedAs((int)(index == 0 ? SawModDestination.Lfo1Rate : SawModDestination.Lfo2Rate)),
                Choice("Wave_LfoDivision", sound => (int)Lfo(sound).Division, (sound, value) => Lfo(sound).Division = (WaveSyncDivision)value, DivisionCount, Division, mergeKey: prefix + "division"),
                sound => Lfo(sound).IsTempoSynced),
            Knob("Wave_LfoDelay", sound => Lfo(sound).DelayMilliseconds, (sound, value) => Lfo(sound).DelayMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: prefix + "delay"),
            Knob("Wave_LfoFade", sound => Lfo(sound).FadeMilliseconds, (sound, value) => Lfo(sound).FadeMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: prefix + "fade"),
            Toggle("Wave_LfoPerVoice", sound => Lfo(sound).IsPerVoice, (sound, value) => Lfo(sound).IsPerVoice = value, MonoControlLevel.Expert, mergeKey: prefix + "perVoice"),
            When(Toggle("Wave_LfoRetrigger", sound => Lfo(sound).IsRetriggered, (sound, value) => Lfo(sound).IsRetriggered = value, MonoControlLevel.Expert,
                mergeKey: prefix + "retrigger"), sound => Lfo(sound).IsPerVoice, "Poly_ReasonLfoNotPerVoice", "Poly_FixLfoPerVoice", sound => Lfo(sound).IsPerVoice = true),
        ]);
    }

    private MonoPadAssignmentViewModel CreatePadAssignment(int assignmentIndex)
    {
        PadAxis axis = (PadAxis)(assignmentIndex / 3);
        int place = assignmentIndex % 3;
        string prefix = "pad" + assignmentIndex.ToString(CultureInfo.InvariantCulture) + ".";
        SawModSource source = PadSource(axis);
        int PadSlot(SawParameters sound)
        {
            int found = 0;
            for (int slot = 0; slot < sound.Matrix.Length; slot++)
            {
                if (sound.Matrix[slot].Source == source && sound.Matrix[slot].Destination != SawModDestination.None)
                {
                    if (found == place)
                    {
                        return slot;
                    }

                    found++;
                }
            }

            return -1;
        }

        MonoChoiceViewModel destination = Choice("Mono_Destination", sound => PadSlot(sound) is int slot and >= 0 ? (int)sound.Matrix[slot].Destination : 0,
            (sound, value) =>
            {
                int slot = PadSlot(sound);
                SawModDestination chosen = (SawModDestination)value;
                if (chosen == SawModDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.Matrix[slot] = new SawModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.Matrix, candidate => candidate.Source == SawModSource.None && candidate.Destination == SawModDestination.None);
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.Matrix[slot] = new SawModulationSlot { Source = source, Amount = 1.0 };
                }

                sound.Matrix[slot].Destination = chosen;
                if (sound.Matrix[slot].Amount == 0.0)
                {
                    sound.Matrix[slot].Amount = 1.0;
                }
            },
            EnumCount<SawModDestination>(), EnumNames<SawModDestination>(), helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "destination", isWhole: true);
        MonoKnobViewModel amount = Knob("Mono_Amount", sound => PadSlot(sound) is int slot and >= 0 ? sound.Matrix[slot].Amount : 0.0,
            (sound, value) =>
            {
                if (PadSlot(sound) is int slot and >= 0)
                {
                    sound.Matrix[slot].Amount = value;
                }
            },
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "amount", isWhole: true);
        return new MonoPadAssignmentViewModel(assignmentIndex, destination, amount);
    }

    // ---- Effekte ----
    private static TControl WhenDelay<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Effects.Delay.IsEnabled, "Poly_ReasonDelayOff", "Poly_FixDelayOn", sound => sound.Effects.Delay.IsEnabled = true);

    private static TControl WhenReverb<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Effects.Reverb.IsEnabled, "Poly_ReasonReverbOff", "Poly_FixReverbOn", sound => sound.Effects.Reverb.IsEnabled = true);

    private List<MonoSectionViewModel> BuildEffectSections() =>
    [
        Section("Wave_FxChorus",
        [
            // Schalter im Kopf des Geräts: „Aus“ ist bei diesem Chorus ein Modus.
            Toggle("Wave_FxOn", sound => sound.Effects.Chorus.Mode != PolyChorusMode.Off,
                (sound, value) => sound.Effects.Chorus.Mode = !value ? PolyChorusMode.Off : sound.Effects.Chorus.Mode == PolyChorusMode.Off ? PolyChorusMode.One : sound.Effects.Chorus.Mode,
                helpKey: "Help_Poly_ChorusMode", mergeKey: "chorus.on", isWhole: true),
            Choice("Poly_ChorusMode", sound => (int)sound.Effects.Chorus.Mode, (sound, value) => sound.Effects.Chorus.Mode = (PolyChorusMode)value,
                Enum.GetValues<PolyChorusMode>().Length, index => Text("Poly_PolyChorusMode_" + (PolyChorusMode)index), isWhole: true),
            When(Knob("Wave_FxMix", sound => sound.Effects.Chorus.Mix, (sound, value) => sound.Effects.Chorus.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                helpKey: "Help_Poly_ChorusMix", mergeKey: "chorus.mix", isWhole: true),
                sound => sound.Effects.Chorus.Mode != PolyChorusMode.Off, "Poly_ReasonChorusOff", "Poly_FixChorusOn", sound => sound.Effects.Chorus.Mode = PolyChorusMode.One),
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((SawParameters)sound).Effects.Chorus, Culture)),
        Section("Wave_FxDelay",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Delay.IsEnabled, (sound, value) => sound.Effects.Delay.IsEnabled = value, helpKey: "Help_Poly_Delay", mergeKey: "delay.on", isWhole: true),
            WhenDelay(Toggle("Wave_DelaySync", sound => sound.Effects.Delay.IsTempoSynced, (sound, value) => sound.Effects.Delay.IsTempoSynced = value, mergeKey: "delay.sync", isWhole: true)),
            WhenDelay(Shared(
                Knob("Wave_DelayTime", sound => sound.Effects.Delay.TimeMilliseconds, (sound, value) => sound.Effects.Delay.TimeMilliseconds = value, new MonoKnobScale(1.0, 2_000.0, true), Milliseconds,
                    mergeKey: "delay.time", isWhole: true),
                Choice("Wave_DelayDivision", sound => (int)sound.Effects.Delay.Division, (sound, value) => sound.Effects.Delay.Division = (WaveSyncDivision)value, DivisionCount, Division,
                    mergeKey: "delay.division", isWhole: true),
                sound => sound.Effects.Delay.IsTempoSynced, isWhole: true)),
            WhenDelay(Knob("Wave_DelayFeedback", sound => sound.Effects.Delay.Feedback, (sound, value) => sound.Effects.Delay.Feedback = value, new MonoKnobScale(0.0, 0.95), Percent, mergeKey: "delay.feedback", isWhole: true)),
            WhenDelay(Toggle("Wave_DelayPingPong", sound => sound.Effects.Delay.IsPingPong, (sound, value) => sound.Effects.Delay.IsPingPong = value, mergeKey: "delay.pingPong", isWhole: true)),
            WhenDelay(Knob("Wave_DelayHighCut", sound => sound.Effects.Delay.HighCutHz, (sound, value) => sound.Effects.Delay.HighCutHz = value, new MonoKnobScale(1_000.0, 20_000.0, true), Hertz,
                MonoControlLevel.Expert, mergeKey: "delay.highCut", isWhole: true)),
            WhenDelay(Knob("Wave_FxMix", sound => sound.Effects.Delay.Mix, (sound, value) => sound.Effects.Delay.Mix = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "delay.mix", isWhole: true)),
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.Delay(((SawParameters)sound).Effects.Delay, Culture)),
        Section("Wave_FxReverb",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Reverb.IsEnabled, (sound, value) => sound.Effects.Reverb.IsEnabled = value, helpKey: "Help_Poly_Reverb", mergeKey: "reverb.on", isWhole: true),
            WhenReverb(Knob("Wave_ReverbSize", sound => sound.Effects.Reverb.Size, (sound, value) => sound.Effects.Reverb.Size = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "reverb.size", isWhole: true)),
            WhenReverb(Knob("Wave_ReverbDecay", sound => sound.Effects.Reverb.DecaySeconds, (sound, value) => sound.Effects.Reverb.DecaySeconds = value, new MonoKnobScale(0.2, 20.0, true), Seconds, mergeKey: "reverb.decay", isWhole: true)),
            WhenReverb(Knob("Wave_ReverbDamping", sound => sound.Effects.Reverb.Damping, (sound, value) => sound.Effects.Reverb.Damping = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert, mergeKey: "reverb.damping", isWhole: true)),
            WhenReverb(Knob("Wave_ReverbPreDelay", sound => sound.Effects.Reverb.PreDelayMilliseconds, (sound, value) => sound.Effects.Reverb.PreDelayMilliseconds = value, new MonoKnobScale(0.0, 200.0, Step: 1.0), Milliseconds,
                MonoControlLevel.Expert, mergeKey: "reverb.preDelay", isWhole: true)),
            WhenReverb(Knob("Wave_ReverbLowCut", sound => sound.Effects.Reverb.LowCutHz, (sound, value) => sound.Effects.Reverb.LowCutHz = value, new MonoKnobScale(20.0, 1_000.0, true), Hertz,
                MonoControlLevel.Expert, mergeKey: "reverb.lowCut", isWhole: true)),
            WhenReverb(Knob("Wave_FxMix", sound => sound.Effects.Reverb.Mix, (sound, value) => sound.Effects.Reverb.Mix = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "reverb.mix", isWhole: true)),
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((SawParameters)sound).Effects.Reverb, Culture)),
        Section("Saw_MonoBass",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.MonoBassHz >= 20.0, (sound, value) => sound.Effects.MonoBassHz = value ? 120.0 : 0.0, helpKey: "Help_Saw_MonoBass", mergeKey: "monoBass.on", isWhole: true),
            When(Knob("Saw_MonoBassFrequency", sound => Math.Max(40.0, sound.Effects.MonoBassHz), (sound, value) => sound.Effects.MonoBassHz = value, new MonoKnobScale(40.0, 400.0, true), Hertz,
                helpKey: "Help_Saw_MonoBass", mergeKey: "monoBass.hz", isWhole: true),
                sound => sound.Effects.MonoBassHz >= 20.0, "Saw_ReasonMonoBassOff", "Saw_FixMonoBassOn", sound => sound.Effects.MonoBassHz = 120.0),
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.MonoBass(Math.Max(40.0, ((SawParameters)sound).Effects.MonoBassHz), Culture)),
    ];

    // ---- Klänge: Stimmen und Güte ----
    private List<MonoSectionViewModel> BuildSoundSections() =>
    [
        Section("Poly_VoiceSettings",
        [
            Choice("Poly_VoiceCount", sound => SawParameters.VoiceCounts.ToList().IndexOf(sound.VoiceCount), (sound, value) => sound.VoiceCount = SawParameters.VoiceCounts[value],
                SawParameters.VoiceCounts.Count, index => SawParameters.VoiceCounts[index].ToString(CultureInfo.InvariantCulture), isWhole: true),
            Choice("Saw_Quality", sound => (int)sound.Quality, (sound, value) => sound.Quality = (SawQuality)value,
                EnumCount<SawQuality>(), EnumNames<SawQuality>(), helpKey: "Help_Saw_Quality", isWhole: true),
        ], isWhole: true),
    ];
}
