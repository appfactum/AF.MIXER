using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Die Kästen des Editors von AF Poly.</summary>
public sealed partial class PolyEditorViewModel
{
    // ---- Bausteine ----

    internal MonoKnobViewModel Knob(string labelKey, Func<PolyParameters, double> read, Action<PolyParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<PolyParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((PolyParameters)sound), (sound, value) => write((PolyParameters)sound, value), scale, format, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((PolyParameters)sound), mergeKey);

    internal MonoChoiceViewModel Choice(string labelKey, Func<PolyParameters, int> read, Action<PolyParameters, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<PolyParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((PolyParameters)sound), (sound, value) => write((PolyParameters)sound, value), count, name, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((PolyParameters)sound), mergeKey);

    internal MonoToggleViewModel Toggle(string labelKey, Func<PolyParameters, bool> read, Action<PolyParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<PolyParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((PolyParameters)sound), (sound, value) => write((PolyParameters)sound, value), level, helpKey,
            isApplicable is null ? null : sound => isApplicable((PolyParameters)sound), mergeKey);

    private MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<PolyParameters, bool>? isApplicable = null, bool isWhole = false)
        => new(isWhole ? _whole : this, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((PolyParameters)sound));

    /// <summary>Bedingung mit Grund und Lösung an ein Bedienelement hängen (gesperrt, solange sie nicht erfüllt ist).</summary>
    private static TControl When<TControl>(TControl control, Func<PolyParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<PolyParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((PolyParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((PolyParameters)sound));

    /// <summary>Bedingung mit Grund und Lösung an einen Kasten hängen.</summary>
    private static MonoSectionViewModel When(MonoSectionViewModel section, Func<PolyParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<PolyParameters>? fix = null)
        => section.Requires(sound => isMet((PolyParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((PolyParameters)sound));

    /// <summary>Ein Platz mit zwei Bedeutungen (Rate oder Takt).</summary>
    private MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<PolyParameters, bool> usesAlternative, bool isWhole = false)
        => new(isWhole ? _whole : this, primary, alternative, sound => usesAlternative((PolyParameters)sound));

    private const string OneOscillatorReason = "Poly_ReasonOneOscillator";

    private static void AddLayerBTo(PolyParameters sound)
    {
        if (sound.LayerB is null)
        {
            PolyParameters second = sound.Clone();
            second.Name = string.Empty;
            sound.LayerB = second;
        }

        sound.LayerMode = PolyLayerMode.Dual;
    }

    // Kein zweiter VCO beim JU-60 – außer der Experte mischt die Teile frei.
    private bool HasSecondOscillator(PolyParameters sound) => IsExpert || sound.Model != PolyModel.Ju60;

    private static PolyModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => PolyModSource.PadX,
        PadAxis.Y => PolyModSource.PadY,
        _ => PolyModSource.PadZ,
    };

    // ---- Synth ----

    private List<MonoSectionViewModel> BuildSynthSections() =>
    [
        BuildOscillator(0),
        BuildOscillator(1),
        When(Section("Poly_BetweenOscillators",
        [
            Toggle("Mono_Sync", sound => sound.IsSynced, (sound, value) => sound.IsSynced = value, helpKey: "Help_Poly_Sync"),
            Knob("Poly_CrossMod", sound => sound.CrossModAmount, (sound, value) => sound.CrossModAmount = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.CrossMod),
            Knob("Poly_PolyModEnvelope", sound => sound.PolyModFilterEnvelope, (sound, value) => sound.PolyModFilterEnvelope = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent).ModulatedAs((int)PolyModDestination.PolyModAmount),
            Knob("Poly_PolyModOscillator", sound => sound.PolyModOscillator, (sound, value) => sound.PolyModOscillator = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
            Toggle("Poly_PolyModToPitch", sound => sound.PolyModToPitch, (sound, value) => sound.PolyModToPitch = value, MonoControlLevel.Expert),
            Toggle("Poly_PolyModToPulseWidth", sound => sound.PolyModToPulseWidth, (sound, value) => sound.PolyModToPulseWidth = value, MonoControlLevel.Expert),
            Toggle("Poly_PolyModToFilter", sound => sound.PolyModToFilter, (sound, value) => sound.PolyModToFilter = value, MonoControlLevel.Expert),
        ]), HasSecondOscillator, OneOscillatorReason),
        Section("Mono_Mixer",
        [
            Knob("Mono_Osc1Level", sound => sound.Oscillators[0].Level, (sound, value) => sound.Oscillators[0].Level = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.Oscillator1Level),
            When(Knob("Mono_Osc2Level", sound => sound.Oscillators[1].Level, (sound, value) => sound.Oscillators[1].Level = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.Oscillator2Level), HasSecondOscillator, OneOscillatorReason),
            Knob("Mono_SubLevel", sound => sound.SubLevel, (sound, value) => sound.SubLevel = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.SubLevel),
            Choice("Poly_SubOctaves", sound => sound.SubOctaves - 1, (sound, value) => sound.SubOctaves = value + 1, 2,
                index => Text(index == 0 ? "Poly_SubOneOctave" : "Poly_SubTwoOctaves"), MonoControlLevel.Expert),
            Knob("Mono_NoiseLevel", sound => sound.NoiseLevel, (sound, value) => sound.NoiseLevel = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.NoiseLevel),
            Knob("Mono_MixerDrive", sound => sound.MixerDrive, (sound, value) => sound.MixerDrive = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
        ]),
        Section("Mono_Filter",
        [
            Choice("Poly_FilterType", sound => (int)sound.FilterType, (sound, value) => sound.FilterType = (PolyFilterType)value,
                EnumCount<PolyFilterType>(), EnumNames<PolyFilterType>(), MonoControlLevel.Expert),
            Knob("Mono_Cutoff", sound => sound.FilterCutoffHz, (sound, value) => sound.FilterCutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz).ModulatedAs((int)PolyModDestination.Cutoff),
            Knob("Mono_Resonance", sound => sound.FilterResonance, (sound, value) => sound.FilterResonance = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.Resonance),
            Knob("Mono_EnvelopeAmount", sound => sound.FilterEnvelopeOctaves, (sound, value) => sound.FilterEnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves),
            Knob("Poly_HighPass", sound => sound.HighPassHz, (sound, value) => sound.HighPassHz = value, new MonoKnobScale(10.0, 4_000.0, true), HighPassText).ModulatedAs((int)PolyModDestination.HighPass),
            When(Knob("Poly_FilterMode", sound => sound.FilterMode, (sound, value) => sound.FilterMode = value, new MonoKnobScale(0.0, 3.0), SemModeName),
                sound => sound.FilterType == PolyFilterType.Sem, "Poly_ReasonSemOnly", "Poly_FixSemFilter", sound => sound.FilterType = PolyFilterType.Sem),
            Knob("Mono_KeyTracking", sound => sound.FilterKeyTracking, (sound, value) => sound.FilterKeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
            Knob("Mono_VelocityToFilter", sound => sound.FilterVelocityOctaves, (sound, value) => sound.FilterVelocityOctaves = value, new MonoKnobScale(0.0, 4.0, Step: 0.05), Octaves, MonoControlLevel.Expert),
            Knob("Mono_FilterDrive", sound => sound.FilterDrive, (sound, value) => sound.FilterDrive = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
        ]),
        BuildEnvelope("Mono_FilterEnvelope", sound => sound.FilterEnvelope, "fenv."),
        BuildEnvelope("Mono_AmplitudeEnvelope", sound => sound.AmplitudeEnvelope, "aenv."),
        Section("Poly_Voices",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value,
                3, index => Text("Wave_PolyphonicPlayMode_" + (PolyphonicPlayMode)index), helpKey: "Help_Poly_PlayMode"),
            Knob("Wave_Unison", sound => sound.UnisonVoices, (sound, value) => sound.UnisonVoices = (int)value, new MonoKnobScale(1.0, PolyParameters.MaximumUnisonVoices, Step: 1.0), Count, helpKey: "Help_Poly_Unison"),
            When(Knob("Wave_Detune", sound => sound.UnisonDetuneCents, (sound, value) => sound.UnisonDetuneCents = value, new MonoKnobScale(0.0, 50.0, Step: 0.5), Cents,
                helpKey: "Help_Poly_UnisonDetune").ModulatedAs((int)PolyModDestination.UnisonDetune), sound => sound.UnisonVoices > 1, "Poly_ReasonUnisonOne", "Poly_FixUnisonTwo", sound => sound.UnisonVoices = 2),
            When(Knob("Wave_UnisonWidth", sound => sound.UnisonWidth, (sound, value) => sound.UnisonWidth = value, new MonoKnobScale(0.0, 1.0), Percent,
                helpKey: "Help_Poly_UnisonWidth"), sound => sound.UnisonVoices > 1, "Poly_ReasonUnisonOne", "Poly_FixUnisonTwo", sound => sound.UnisonVoices = 2),
            Knob("Poly_Vintage", sound => sound.Vintage, (sound, value) => sound.Vintage = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Poly_PanSpread", sound => sound.PanSpread, (sound, value) => sound.PanSpread = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PolyModDestination.Pan),
            Toggle("Poly_Binaural", sound => sound.IsBinaural, (sound, value) => sound.IsBinaural = value),
            Knob("Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Poly_Glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, MonoControlLevel.Expert, helpKey: "Help_Poly_GlideLegato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
            Choice("Poly_OscillatorModel", sound => (int)sound.OscillatorModel, (sound, value) => sound.OscillatorModel = (PolyOscillatorModel)value,
                EnumCount<PolyOscillatorModel>(), EnumNames<PolyOscillatorModel>(), MonoControlLevel.Expert),
        ]),
        _vocoder.Main,
        Section("Mono_Output",
        [
            Knob("Mono_Volume", sound => sound.OutputGainDecibels, (sound, value) => sound.OutputGainDecibels = value, new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels).ModulatedAs((int)PolyModDestination.Amplitude),
            Knob("Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Mono_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones, MonoControlLevel.Expert),
        ]),
    ];

    private MonoSectionViewModel BuildOscillator(int index)
    {
        string prefix = "osc" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
        PolyOscillatorSettings Osc(PolyParameters sound) => sound.Oscillators[index];
        MonoSectionViewModel section = Section(index == 0 ? "Mono_Oscillator1" : "Mono_Oscillator2",
        [
            Knob("Poly_Saw", sound => Osc(sound).Saw, (sound, value) => Osc(sound).Saw = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "saw"),
            Knob("Poly_Pulse", sound => Osc(sound).Pulse, (sound, value) => Osc(sound).Pulse = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "pulse"),
            Knob("Poly_Triangle", sound => Osc(sound).Triangle, (sound, value) => Osc(sound).Triangle = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "triangle"),
            When(Knob("Mono_PulseWidth", sound => Osc(sound).PulseWidth, (sound, value) => Osc(sound).PulseWidth = value, new MonoKnobScale(0.05, 0.95, Step: 0.01), Percent,
                mergeKey: prefix + "pw").ModulatedAs((int)(index == 0 ? PolyModDestination.Oscillator1PulseWidth : PolyModDestination.Oscillator2PulseWidth)), sound => Osc(sound).Pulse > 0.0, "Poly_ReasonPulseOff", "Poly_FixPulseOn", sound => Osc(sound).Pulse = 0.5),
            Knob("Mono_Octave", sound => Osc(sound).Octave, (sound, value) => Osc(sound).Octave = (int)value, new MonoKnobScale(-2.0, 2.0, Step: 1.0),
                value => value.ToString("+0;−0;0", Culture), MonoControlLevel.Expert, mergeKey: prefix + "octave"),
            Knob("Mono_Semitone", sound => Osc(sound).Semitones, (sound, value) => Osc(sound).Semitones = (int)value, new MonoKnobScale(-12.0, 12.0, Step: 1.0), Semitones,
                MonoControlLevel.Expert, mergeKey: prefix + "semi"),
            Knob("Mono_Fine", sound => Osc(sound).FineCents, (sound, value) => Osc(sound).FineCents = value, new MonoKnobScale(-50.0, 50.0, Step: 0.5), Cents,
                index == 0 ? MonoControlLevel.Expert : MonoControlLevel.Standard, mergeKey: prefix + "fine")
                .ModulatedAs((int)(index == 0 ? PolyModDestination.Oscillator1Pitch : PolyModDestination.Oscillator2Pitch)),
        ]);
        return index == 0 ? section : When(section, HasSecondOscillator, OneOscillatorReason);
    }

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<PolyParameters, EnvelopeSettings> select, string prefix)
    {
        List<MonoControlViewModel> controls =
        [
            Knob("Mono_Attack", sound => select(sound).AttackMilliseconds, (sound, value) => select(sound).AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: prefix + "attack"),
            Knob("Mono_Decay", sound => select(sound).DecayMilliseconds, (sound, value) => select(sound).DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: prefix + "decay"),
            Knob("Mono_Sustain", sound => select(sound).SustainLevel, (sound, value) => select(sound).SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "sustain"),
            Knob("Mono_Release", sound => select(sound).ReleaseMilliseconds, (sound, value) => select(sound).ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: prefix + "release"),
            Knob("Mono_Curve", sound => select(sound).Curve, (sound, value) => select(sound).Curve = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert, "Help_Poly_Curve", mergeKey: prefix + "curve"),
        ];
        if (prefix == "aenv.")
        {
            controls.Add(Toggle("Poly_Gate", sound => sound.IsAmplitudeGated, (sound, value) => sound.IsAmplitudeGated = value, MonoControlLevel.Expert));
        }

        return Section(titleKey, controls);
    }

    // ---- Modulation ----

    private List<MonoSectionViewModel> BuildModulationSections() =>
    [
        BuildLfo(0),
        BuildLfo(1),
        .. _vocoder.StripSections,
        Section("Poly_VibratoSection",
        [
            Knob("Poly_Vibrato", sound => sound.ModWheelVibrato, (sound, value) => sound.ModWheelVibrato = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Macros",
        [
            .. Enumerable.Range(0, PolyParameters.MacroCount).Select(index => (MonoControlViewModel)Knob("Poly_Macro" + (index + 1).ToString(CultureInfo.InvariantCulture),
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
        WaveLfoSettings Lfo(PolyParameters sound) => sound.Lfos[index];
        return Section(index == 0 ? "Wave_Lfo1" : "Wave_Lfo2",
        [
            Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                (int)WaveLfoShape.SmoothRandom + 1, value => Text("Wave_WaveLfoShape_" + (WaveLfoShape)value), mergeKey: prefix + "shape"),
            Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            Shared(
                Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 50.0, true), Hertz, mergeKey: prefix + "rate")
                    .ModulatedAs((int)(index == 0 ? PolyModDestination.Lfo1Rate : PolyModDestination.Lfo2Rate)),
                Choice("Wave_LfoDivision", sound => (int)Lfo(sound).Division, (sound, value) => Lfo(sound).Division = (WaveSyncDivision)value,
                    Enum.GetValues<WaveSyncDivision>().Length, value => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value), mergeKey: prefix + "division"),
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
        PolyModSource source = PadSource(axis);
        int PadSlot(PolyParameters sound)
        {
            int found = 0;
            for (int slot = 0; slot < sound.Matrix.Length; slot++)
            {
                if (sound.Matrix[slot].Source == source && sound.Matrix[slot].Destination != PolyModDestination.None)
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
                PolyModDestination chosen = (PolyModDestination)value;
                if (chosen == PolyModDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.Matrix[slot] = new PolyModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.Matrix, candidate => candidate.Source == PolyModSource.None && candidate.Destination == PolyModDestination.None);
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.Matrix[slot] = new PolyModulationSlot { Source = source, Amount = 1.0 };
                }

                sound.Matrix[slot].Destination = chosen;
                if (sound.Matrix[slot].Amount == 0.0)
                {
                    sound.Matrix[slot].Amount = 1.0;
                }
            },
            EnumCount<PolyModDestination>(), EnumNames<PolyModDestination>(), helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "destination", isWhole: true);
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

    private static bool DelayOn(PolyParameters sound) => sound.Effects.Delay.IsEnabled;

    private static bool ReverbOn(PolyParameters sound) => sound.Effects.Reverb.IsEnabled;

    private static TControl WhenDelay<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, DelayOn, "Poly_ReasonDelayOff", "Poly_FixDelayOn", sound => sound.Effects.Delay.IsEnabled = true);

    private static TControl WhenReverb<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, ReverbOn, "Poly_ReasonReverbOff", "Poly_FixReverbOn", sound => sound.Effects.Reverb.IsEnabled = true);

    private List<MonoSectionViewModel> BuildEffectSections() =>
    [
        Section("Wave_FxChorus",
        [
            // Schalter im Kopf des Geräts: „Aus“ ist bei diesem Chorus ein Modus.
            Toggle("Wave_FxOn", sound => sound.Effects.Chorus.Mode != PolyChorusMode.Off,
                (sound, value) => sound.Effects.Chorus.Mode = !value ? PolyChorusMode.Off : sound.Effects.Chorus.Mode == PolyChorusMode.Off ? PolyChorusMode.One : sound.Effects.Chorus.Mode,
                helpKey: "Help_Poly_ChorusMode", mergeKey: "chorus.on", isWhole: true),
            Choice("Poly_ChorusMode", sound => (int)sound.Effects.Chorus.Mode, (sound, value) => sound.Effects.Chorus.Mode = (PolyChorusMode)value,
                EnumCount<PolyChorusMode>(), EnumNames<PolyChorusMode>(), isWhole: true),
            When(Knob("Wave_FxMix", sound => sound.Effects.Chorus.Mix, (sound, value) => sound.Effects.Chorus.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                helpKey: "Help_Poly_ChorusMix", mergeKey: "chorus.mix", isWhole: true),
                sound => sound.Effects.Chorus.Mode != PolyChorusMode.Off, "Poly_ReasonChorusOff", "Poly_FixChorusOn", sound => sound.Effects.Chorus.Mode = PolyChorusMode.One),
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((PolyParameters)sound).Effects.Chorus, Culture)),
        Section("Wave_FxDelay",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Delay.IsEnabled, (sound, value) => sound.Effects.Delay.IsEnabled = value, helpKey: "Help_Poly_Delay", mergeKey: "delay.on", isWhole: true),
            WhenDelay(Toggle("Wave_DelaySync", sound => sound.Effects.Delay.IsTempoSynced, (sound, value) => sound.Effects.Delay.IsTempoSynced = value, mergeKey: "delay.sync", isWhole: true)),
            WhenDelay(Shared(
                Knob("Wave_DelayTime", sound => sound.Effects.Delay.TimeMilliseconds, (sound, value) => sound.Effects.Delay.TimeMilliseconds = value, new MonoKnobScale(1.0, 2_000.0, true), Milliseconds,
                    mergeKey: "delay.time", isWhole: true),
                Choice("Wave_DelayDivision", sound => (int)sound.Effects.Delay.Division, (sound, value) => sound.Effects.Delay.Division = (WaveSyncDivision)value,
                    Enum.GetValues<WaveSyncDivision>().Length, value => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value), mergeKey: "delay.division", isWhole: true),
                sound => sound.Effects.Delay.IsTempoSynced, isWhole: true)),
            WhenDelay(Knob("Wave_DelayFeedback", sound => sound.Effects.Delay.Feedback, (sound, value) => sound.Effects.Delay.Feedback = value, new MonoKnobScale(0.0, 0.95), Percent, mergeKey: "delay.feedback", isWhole: true)),
            WhenDelay(Toggle("Wave_DelayPingPong", sound => sound.Effects.Delay.IsPingPong, (sound, value) => sound.Effects.Delay.IsPingPong = value, mergeKey: "delay.pingPong", isWhole: true)),
            WhenDelay(Knob("Wave_DelayHighCut", sound => sound.Effects.Delay.HighCutHz, (sound, value) => sound.Effects.Delay.HighCutHz = value, new MonoKnobScale(1_000.0, 20_000.0, true), Hertz,
                MonoControlLevel.Expert, mergeKey: "delay.highCut", isWhole: true)),
            WhenDelay(Knob("Wave_FxMix", sound => sound.Effects.Delay.Mix, (sound, value) => sound.Effects.Delay.Mix = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "delay.mix", isWhole: true)),
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.Delay(((PolyParameters)sound).Effects.Delay, Culture)),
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
        ], isWhole: true).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((PolyParameters)sound).Effects.Reverb, Culture)),
    ];

    // ---- Klänge: Ebenen und Stimmen ----

    private static TControl WhenLayerB<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.LayerB is not null, "Poly_ReasonNoLayerB", "Poly_FixAddLayerB", AddLayerBTo);

    private List<MonoSectionViewModel> BuildSoundSections() =>
    [
        Section("Poly_Layers",
        [
            WhenLayerB(Choice("Poly_LayerMode", sound => (int)sound.LayerMode, (sound, value) => sound.LayerMode = (PolyLayerMode)value,
                EnumCount<PolyLayerMode>(), EnumNames<PolyLayerMode>(), isWhole: true)),
            When(WhenLayerB(Knob("Poly_SplitNote", sound => sound.SplitNote, (sound, value) => sound.SplitNote = (int)value, new MonoKnobScale(24.0, 96.0, Step: 1.0), NoteName, isWhole: true)),
                sound => sound.LayerMode == PolyLayerMode.Split, "Poly_ReasonNotSplit", "Poly_FixSplit", sound => sound.LayerMode = PolyLayerMode.Split),
            When(WhenLayerB(Knob("Poly_LayerBalance", sound => sound.LayerBalance, (sound, value) => sound.LayerBalance = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, isWhole: true)),
                sound => sound.LayerMode != PolyLayerMode.Off, "Poly_ReasonLayersOff", "Poly_FixDual", sound => sound.LayerMode = PolyLayerMode.Dual),
        ], isWhole: true),
        Section("Poly_VoiceSettings",
        [
            Choice("Poly_VoiceCount", sound => PolyParameters.VoiceCounts.ToList().IndexOf(sound.VoiceCount), (sound, value) => sound.VoiceCount = PolyParameters.VoiceCounts[value],
                PolyParameters.VoiceCounts.Count, index => PolyParameters.VoiceCounts[index].ToString(CultureInfo.InvariantCulture), isWhole: true),
            Choice("Poly_VoiceAssignment", sound => (int)sound.VoiceAssignment, (sound, value) => sound.VoiceAssignment = (VoiceAllocation)value,
                EnumCount<VoiceAllocation>(), EnumNames<VoiceAllocation>(), MonoControlLevel.Expert, isWhole: true),
        ], isWhole: true),
    ];

    private string HighPassText(double value) => value <= 10.5 ? Text("Poly_HighPassOff") : Hertz(value);

    private string SemModeName(double mode)
    {
        string[] names = ["Mono_MorphLowPass", "Mono_MorphBandPass", "Mono_MorphHighPass", "Mono_MorphNotch"];
        int nearest = Math.Clamp((int)Math.Round(mode), 0, names.Length - 1);
        return Math.Abs(mode - nearest) < 0.08 ? Text(names[nearest]) : mode.ToString("0.00", Culture);
    }
}
