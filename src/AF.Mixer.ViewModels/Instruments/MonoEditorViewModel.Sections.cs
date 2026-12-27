using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kästen der neun Module von AF Mono in Signalfluss-Reihenfolge des Model D: drei Oszillatoren, Mixer, Filter,
/// Filter- und Lautstärke-Hüllkurve, Spielweise, Ausgang. Was gerade nicht wirkt, bleibt gesperrt an seinem Platz.
/// </summary>
public sealed partial class MonoEditorViewModel
{
    // Ab hier enthält die Form einen Rechteck- oder Pulsanteil, und die Pulsbreite wirkt.
    private const double PulseShapeStart = 2.02;

    private readonly MonoControlViewModel[] _filterHead = new MonoControlViewModel[2];

    /// <summary>Kopf des Filtermoduls: Charakter und Steilheit.</summary>
    internal IReadOnlyList<MonoControlViewModel> FilterHead => _filterHead;

    /// <summary>Feste Gruppen des Mixers (Experte): Quellen · Färbung.</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> MixerGroups { get; private set; } = [];

    /// <summary>Feste Gruppen des Filters (Experte): Tiefpass · Charakter.</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> FilterGroups { get; private set; } = [];

    /// <summary>Bedingung mit Grund und Lösung an ein Bedienelement hängen (gesperrt, solange sie nicht erfüllt ist).</summary>
    internal static TControl When<TControl>(TControl control, Func<MonoSynthParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<MonoSynthParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((MonoSynthParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((MonoSynthParameters)sound));

    /// <summary>Ein Platz mit zwei Bedeutungen (LFO-Rate oder Teilung).</summary>
    internal MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<MonoSynthParameters, bool> usesAlternative, MonoControlLevel level = MonoControlLevel.Standard)
        => new(this, primary, alternative, sound => usesAlternative((MonoSynthParameters)sound), level);

    private static bool IsLadder(MonoSynthParameters sound) => sound.FilterCharacter == FilterCharacter.Ladder;

    private static bool GlideIsOn(MonoSynthParameters sound) => sound.GlideMode != GlideMode.Off;

    private static void TurnGlideOn(MonoSynthParameters sound)
    {
        sound.GlideMode = GlideMode.Always;
        if (sound.GlideMilliseconds <= 0.0)
        {
            sound.GlideMilliseconds = 80.0;
        }
    }

    private List<MonoSectionViewModel> BuildSynthSections()
    {
        List<MonoSectionViewModel> sections = [];
        for (int oscillatorIndex = 0; oscillatorIndex < 3; oscillatorIndex++)
        {
            sections.Add(BuildOscillator(oscillatorIndex));
        }

        sections.Add(BuildMixer());
        sections.Add(BuildFilter());
        sections.Add(BuildEnvelope("Mono_FilterEnvelope", sound => sound.FilterEnvelope, isFilter: true));
        sections.Add(BuildEnvelope("Mono_AmplitudeEnvelope", sound => sound.AmplitudeEnvelope, isFilter: false));
        sections.Add(BuildPlay());
        sections.Add(_vocoder.Main);
        sections.Add(BuildOutput());
        return sections;
    }

    private MonoSectionViewModel BuildOscillator(int index)
    {
        string prefix = "osc" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
        OscillatorSettings Osc(MonoSynthParameters sound) => sound.Oscillators[index];
        MonoModulationDestination pitch = (MonoModulationDestination)((int)MonoModulationDestination.Oscillator1Pitch + index);
        MonoKnobViewModel shape = new(this, "Mono_Shape", sound => MonoSynthMorph.ShapeOf(Osc(sound)), (sound, value) => Osc(sound).Shape = value,
            new MonoKnobScale(0.0, 4.0), value => ShapeName(value), mergeKey: prefix + "shape");
        List<MonoControlViewModel> controls =
        [
            // Osz 3 hat kein eigenes Formziel (das Ziel „Form“ bewegt alle drei).
            index < 2 ? shape.ModulatedAs((int)MonoModulationDestination.Oscillator1Shape + index) : shape,
            new MonoKnobViewModel(this, "Mono_Octave", sound => Osc(sound).OctaveOffset, (sound, value) => Osc(sound).OctaveOffset = (int)value,
                new MonoKnobScale(-3.0, 3.0, Step: 1.0), value => value.ToString("+0;−0;0", Culture), mergeKey: prefix + "octave"),
            new MonoKnobViewModel(this, "Mono_Semitone", sound => Osc(sound).SemitoneOffset, (sound, value) => Osc(sound).SemitoneOffset = (int)value,
                new MonoKnobScale(-12.0, 12.0, Step: 1.0), Semitones, mergeKey: prefix + "semi").ModulatedAs((int)pitch),
            new MonoKnobViewModel(this, "Mono_Fine", sound => Osc(sound).FineTuneCents, (sound, value) => Osc(sound).FineTuneCents = value,
                new MonoKnobScale(-50.0, 50.0, Step: 0.5), Cents, mergeKey: prefix + "fine"),

            // Die Pulsbreite wirkt nur, wenn die Form einen Rechteck- oder Pulsanteil hat; das Ziel bewegt alle drei.
            When(new MonoKnobViewModel(this, "Mono_PulseWidth", sound => Osc(sound).PulseWidth, (sound, value) => Osc(sound).PulseWidth = value,
                new MonoKnobScale(0.05, 0.95, Step: 0.01), Percent, mergeKey: prefix + "pw").ModulatedAs((int)MonoModulationDestination.PulseWidth),
                sound => MonoSynthMorph.ShapeOf(Osc(sound)) > PulseShapeStart, "Mono_ReasonNoPulse", "Mono_FixShapeSquare", sound => Osc(sound).Shape = 3.0),
            new MonoToggleViewModel(this, "Mono_KeyboardTracking", sound => Osc(sound).KeyboardTracking, (sound, value) => Osc(sound).KeyboardTracking = value,
                MonoControlLevel.Expert, mergeKey: prefix + "kbd"),
            new MonoToggleViewModel(this, "Mono_LowRange", sound => Osc(sound).IsLowRange, (sound, value) => Osc(sound).IsLowRange = value,
                MonoControlLevel.Expert, mergeKey: prefix + "lo"),
            When(new MonoToggleViewModel(this, "Mono_Glides", sound => Osc(sound).Glides, (sound, value) => Osc(sound).Glides = value,
                MonoControlLevel.Expert, mergeKey: prefix + "glides"), sound => GlideIsOn(sound) && sound.GlideMilliseconds > 0.0, "Mono_ReasonGlideOff", "Mono_FixGlideOn", TurnGlideOn),
        ];

        if (index == 1)
        {
            controls.Add(new MonoToggleViewModel(this, "Mono_Sync", sound => sound.Oscillator2Sync, (sound, value) => sound.Oscillator2Sync = value));
            controls.Add(new MonoKnobViewModel(this, "Mono_FmAmount", sound => sound.Oscillator2FmAmount, (sound, value) => sound.Oscillator2FmAmount = value,
                new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)MonoModulationDestination.Oscillator2Fm));
        }

        return new MonoSectionViewModel(this, "Mono_Oscillator" + (index + 1).ToString(CultureInfo.InvariantCulture), controls);
    }

    private MonoSectionViewModel BuildMixer()
    {
        MonoKnobViewModel Level(string labelKey, Func<MonoSynthParameters, double> read, Action<MonoSynthParameters, double> write, MonoModulationDestination destination)
            => new MonoKnobViewModel(this, labelKey, read, write, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)destination);
        MonoControlViewModel[] sources =
        [
            Level("Mono_Osc1Level", sound => sound.Oscillators[0].Level, (sound, value) => sound.Oscillators[0].Level = value, MonoModulationDestination.Oscillator1Level),
            Level("Mono_Osc2Level", sound => sound.Oscillators[1].Level, (sound, value) => sound.Oscillators[1].Level = value, MonoModulationDestination.Oscillator2Level),
            Level("Mono_Osc3Level", sound => sound.Oscillators[2].Level, (sound, value) => sound.Oscillators[2].Level = value, MonoModulationDestination.Oscillator3Level),
            Level("Mono_SubLevel", sound => sound.SubOscillatorLevel, (sound, value) => sound.SubOscillatorLevel = value, MonoModulationDestination.SubLevel),
            When(new MonoChoiceViewModel(this, "Mono_SubMode", sound => (int)sound.SubOscillatorMode, (sound, value) => sound.SubOscillatorMode = (SubOscillatorMode)value,
                EnumCount<SubOscillatorMode>(), EnumNames<SubOscillatorMode>()), sound => sound.SubOscillatorLevel > 0.0, "Mono_ReasonSubSilent", "Mono_FixSubLevel",
                sound => sound.SubOscillatorLevel = 0.5),
            Level("Mono_NoiseLevel", sound => sound.NoiseLevel, (sound, value) => sound.NoiseLevel = value, MonoModulationDestination.NoiseLevel),
            When(new MonoChoiceViewModel(this, "Mono_NoiseColor", sound => (int)sound.NoiseColor, (sound, value) => sound.NoiseColor = (NoiseColor)value,
                EnumCount<NoiseColor>(), EnumNames<NoiseColor>()), sound => sound.NoiseLevel > 0.0, "Mono_ReasonNoiseSilent", "Mono_FixNoiseLevel",
                sound => sound.NoiseLevel = 0.3),
        ];
        MonoControlViewModel[] coloring =
        [
            new MonoKnobViewModel(this, "Mono_Ring", sound => sound.RingModulatorLevel, (sound, value) => sound.RingModulatorLevel = value, new MonoKnobScale(0.0, 1.0), Percent),
            Level("Mono_Feedback", sound => sound.FeedbackLevel, (sound, value) => sound.FeedbackLevel = value, MonoModulationDestination.Feedback),
            Level("Mono_MixerDrive", sound => sound.MixerDrive, (sound, value) => sound.MixerDrive = value, MonoModulationDestination.MixerDrive),
            new MonoKnobViewModel(this, "Mono_Bleed", sound => sound.AnalogBleed, (sound, value) => sound.AnalogBleed = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
        ];
        MixerGroups = [("Mono_GroupSources", sources), ("Mono_GroupColoring", coloring)];
        return new MonoSectionViewModel(this, "Mono_Mixer", [.. sources, .. coloring]);
    }

    private MonoSectionViewModel BuildFilter()
    {
        // Charakter und Steilheit im Kopf (nicht mitgesperrt); die Steilheit gibt es nur beim Ladder.
        _filterHead[0] = new MonoChoiceViewModel(this, "Mono_FilterCharacter", sound => (int)sound.FilterCharacter, (sound, value) => sound.FilterCharacter = (FilterCharacter)value,
            EnumCount<FilterCharacter>(), EnumNames<FilterCharacter>());
        _filterHead[1] = When(new MonoChoiceViewModel(this, "Mono_FilterSlope", sound => SlopeIndex(sound.FilterSlope), (sound, value) => sound.FilterSlope = SlopeFromIndex(value),
            4, index => Text("Mono_Slope" + ((index + 1) * 6).ToString(CultureInfo.InvariantCulture))), IsLadder, "Mono_ReasonNotLadder", "Mono_FixLadder",
            sound => sound.FilterCharacter = FilterCharacter.Ladder);
        MonoControlViewModel[] lowPass =
        [
            new MonoKnobViewModel(this, "Mono_Cutoff", sound => sound.FilterCutoffHz, (sound, value) => sound.FilterCutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz)
                .ModulatedAs((int)MonoModulationDestination.Cutoff),
            new MonoKnobViewModel(this, "Mono_Resonance", sound => sound.FilterResonance, (sound, value) => sound.FilterResonance = value, new MonoKnobScale(0.0, 1.05), Percent)
                .ModulatedAs((int)MonoModulationDestination.Resonance),
            new MonoKnobViewModel(this, "Mono_FilterDrive", sound => sound.FilterDrive, (sound, value) => sound.FilterDrive = value, new MonoKnobScale(0.5, 8.0, true), Plain)
                .ModulatedAs((int)MonoModulationDestination.FilterDrive),
            new MonoKnobViewModel(this, "Mono_EnvelopeAmount", sound => sound.FilterEnvelopeAmountOctaves, (sound, value) => sound.FilterEnvelopeAmountOctaves = value,
                new MonoKnobScale(-6.0, 8.0, Step: 0.05), Octaves),
            new MonoKnobViewModel(this, "Mono_KeyTracking", sound => sound.FilterKeyTracking, (sound, value) => sound.FilterKeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent),
            new MonoKnobViewModel(this, "Mono_VelocityToFilter", sound => sound.VelocityToFilterOctaves, (sound, value) => sound.VelocityToFilterOctaves = value,
                new MonoKnobScale(0.0, 4.0, Step: 0.05), Octaves, MonoControlLevel.Expert),
        ];
        MonoControlViewModel[] character =
        [
            When(new MonoKnobViewModel(this, "Mono_HighPassCutoff", sound => sound.HighPassCutoffHz, (sound, value) => sound.HighPassCutoffHz = value,
                new MonoKnobScale(20.0, 8_000.0, true), Hertz).ModulatedAs((int)MonoModulationDestination.HighPassCutoff),
                sound => sound.FilterCharacter == FilterCharacter.Ms, "Mono_ReasonNotMs", "Mono_FixMs", sound => sound.FilterCharacter = FilterCharacter.Ms),
            When(new MonoKnobViewModel(this, "Mono_HighPassResonance", sound => sound.HighPassResonance, (sound, value) => sound.HighPassResonance = value,
                new MonoKnobScale(0.0, 1.0), Percent),
                sound => sound.FilterCharacter == FilterCharacter.Ms, "Mono_ReasonNotMs", "Mono_FixMs", sound => sound.FilterCharacter = FilterCharacter.Ms),
            When(new MonoKnobViewModel(this, "Mono_MultimodeMorph", sound => sound.MultimodeMorph, (sound, value) => sound.MultimodeMorph = value,
                new MonoKnobScale(0.0, 3.0), MorphName).ModulatedAs((int)MonoModulationDestination.MultimodeMorph),
                sound => sound.FilterCharacter == FilterCharacter.Multimode, "Mono_ReasonNotMultimode", "Mono_FixMultimode", sound => sound.FilterCharacter = FilterCharacter.Multimode),
            When(new MonoChoiceViewModel(this, "Mono_DualMode", sound => (int)sound.DualFilterMode, (sound, value) => sound.DualFilterMode = (DualFilterMode)value,
                EnumCount<DualFilterMode>(), EnumNames<DualFilterMode>(), MonoControlLevel.Expert), IsLadder, "Mono_ReasonNotLadder", "Mono_FixLadder",
                sound => sound.FilterCharacter = FilterCharacter.Ladder),
            When(When(new MonoKnobViewModel(this, "Mono_Spacing", sound => sound.FilterSpacingOctaves, (sound, value) => sound.FilterSpacingOctaves = value,
                new MonoKnobScale(-3.0, 3.0, Step: 0.05), Octaves, MonoControlLevel.Expert).ModulatedAs((int)MonoModulationDestination.Spacing),
                IsLadder, "Mono_ReasonNotLadder", "Mono_FixLadder", sound => sound.FilterCharacter = FilterCharacter.Ladder),
                sound => sound.DualFilterMode != DualFilterMode.Off, "Mono_ReasonDualOff", "Mono_FixDual", sound => sound.DualFilterMode = DualFilterMode.ParallelStereo),
        ];
        FilterGroups = [("Mono_GroupLowPass", lowPass), ("Mono_GroupCharacter", character)];
        return new MonoSectionViewModel(this, "Mono_Filter", [.. lowPass, .. character]);
    }

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<MonoSynthParameters, EnvelopeSettings> select, bool isFilter)
    {
        string prefix = isFilter ? "fenv." : "aenv.";
        return new MonoSectionViewModel(this, titleKey,
        [
            new MonoKnobViewModel(this, "Mono_Delay", sound => select(sound).DelayMilliseconds, (sound, value) => select(sound).DelayMilliseconds = value,
                new MonoKnobScale(0.0, 2_000.0, Step: 1.0), Milliseconds, MonoControlLevel.Expert, mergeKey: prefix + "delay"),
            new MonoKnobViewModel(this, "Mono_Attack", sound => select(sound).AttackMilliseconds, (sound, value) => select(sound).AttackMilliseconds = value,
                new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: prefix + "attack"),
            new MonoKnobViewModel(this, "Mono_Hold", sound => select(sound).HoldMilliseconds, (sound, value) => select(sound).HoldMilliseconds = value,
                new MonoKnobScale(0.0, 2_000.0, Step: 1.0), Milliseconds, MonoControlLevel.Expert, mergeKey: prefix + "hold"),
            new MonoKnobViewModel(this, "Mono_Decay", sound => select(sound).DecayMilliseconds, (sound, value) => select(sound).DecayMilliseconds = value,
                new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: prefix + "decay"),
            new MonoKnobViewModel(this, "Mono_Sustain", sound => select(sound).SustainLevel, (sound, value) => select(sound).SustainLevel = value,
                new MonoKnobScale(0.0, 1.0), Percent, mergeKey: prefix + "sustain"),
            new MonoKnobViewModel(this, "Mono_Release", sound => select(sound).ReleaseMilliseconds, (sound, value) => select(sound).ReleaseMilliseconds = value,
                new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: prefix + "release"),
            new MonoKnobViewModel(this, "Mono_Curve", sound => select(sound).Curve, (sound, value) => select(sound).Curve = value,
                new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert, mergeKey: prefix + "curve"),
            new MonoKnobViewModel(this, "Mono_KeyTimeScaling", sound => select(sound).KeyTimeScaling, (sound, value) => select(sound).KeyTimeScaling = value,
                new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert, mergeKey: prefix + "keytime"),
            new MonoToggleViewModel(this, "Mono_Loop", sound => select(sound).IsLooping, (sound, value) => select(sound).IsLooping = value,
                MonoControlLevel.Expert, mergeKey: prefix + "loop"),
        ]);
    }

    private MonoSectionViewModel BuildPlay() => new(this, "Mono_Play",
    [
        When(new MonoKnobViewModel(this, "Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value,
            new MonoKnobScale(0.0, 2_000.0, Step: 1.0), Milliseconds), GlideIsOn, "Mono_ReasonGlideModeOff", "Mono_FixGlideAlways", sound => sound.GlideMode = GlideMode.Always),
        new MonoChoiceViewModel(this, "Mono_GlideMode", sound => (int)sound.GlideMode, (sound, value) => sound.GlideMode = (GlideMode)value, EnumCount<GlideMode>(), EnumNames<GlideMode>()),
        When(new MonoChoiceViewModel(this, "Mono_GlideCurve", sound => (int)sound.GlideCurve, (sound, value) => sound.GlideCurve = (GlideCurve)value,
            EnumCount<GlideCurve>(), EnumNames<GlideCurve>(), MonoControlLevel.Expert), sound => GlideIsOn(sound) && sound.GlideMilliseconds > 0.0, "Mono_ReasonGlideOff", "Mono_FixGlideOn",
            TurnGlideOn),
        new MonoChoiceViewModel(this, "Mono_NotePriority", sound => (int)sound.NotePriority, (sound, value) => sound.NotePriority = (NotePriority)value,
            EnumCount<NotePriority>(), EnumNames<NotePriority>()),
        new MonoToggleViewModel(this, "Mono_LegatoRetrigger", sound => sound.LegatoRetriggersEnvelopes, (sound, value) => sound.LegatoRetriggersEnvelopes = value),
        new MonoToggleViewModel(this, "Mono_Duo", sound => sound.IsDuoMode, (sound, value) => sound.IsDuoMode = value),
        new MonoToggleViewModel(this, "Mono_ReleaseFollowsDecay", sound => sound.ReleaseFollowsDecay, (sound, value) => sound.ReleaseFollowsDecay = value, MonoControlLevel.Expert),
        new MonoKnobViewModel(this, "Mono_BendRange", sound => sound.PitchBendRangeSemitones, (sound, value) => sound.PitchBendRangeSemitones = value,
            new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones, MonoControlLevel.Expert),
        new MonoKnobViewModel(this, "Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
    ]);

    private MonoSectionViewModel BuildOutput() => new(this, "Mono_Output",
    [
        new MonoKnobViewModel(this, "Mono_Volume", sound => sound.OutputGainDecibels, (sound, value) => sound.OutputGainDecibels = value, new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels)
            .ModulatedAs((int)MonoModulationDestination.Amplitude),
        new MonoChoiceViewModel(this, "Mono_OutputColor", sound => (int)sound.OutputColor, (sound, value) => sound.OutputColor = (OutputColor)value, EnumCount<OutputColor>(), EnumNames<OutputColor>()),
        new MonoKnobViewModel(this, "Mono_Width", sound => sound.StereoWidth, (sound, value) => sound.StereoWidth = value, new MonoKnobScale(0.0, 1.0), Percent),
        new MonoKnobViewModel(this, "Mono_Drift", sound => sound.AnalogDriftAmount, (sound, value) => sound.AnalogDriftAmount = value, new MonoKnobScale(0.0, 1.0), Percent),
        new MonoKnobViewModel(this, "Mono_NoiseFloor", sound => sound.AnalogNoiseFloor, (sound, value) => sound.AnalogNoiseFloor = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert),
        new MonoChoiceViewModel(this, "Mono_Oversampling", sound => (int)sound.Oversampling, (sound, value) => sound.Oversampling = (OversamplingMode)value,
            EnumCount<OversamplingMode>(), EnumNames<OversamplingMode>(), MonoControlLevel.Expert),
    ]);

    // Wellenform-Morph 0 … 4: Dreieck → Sägezahn → Rechteck → schmaler Puls (Zwischenwerte als Mischung).
    private string ShapeName(double shape)
    {
        string[] names = ["Mono_ShapeTriangle", "Mono_ShapeTriSaw", "Mono_ShapeSaw", "Mono_ShapeSquare", "Mono_ShapePulse"];
        int nearest = Math.Clamp((int)Math.Round(shape), 0, names.Length - 1);
        return Math.Abs(shape - nearest) < 0.08 ? Text(names[nearest]) : shape.ToString("0.00", Culture);
    }

    private string MorphName(double morph)
    {
        string[] names = ["Mono_MorphLowPass", "Mono_MorphBandPass", "Mono_MorphHighPass", "Mono_MorphNotch"];
        int nearest = Math.Clamp((int)Math.Round(morph), 0, names.Length - 1);
        return Math.Abs(morph - nearest) < 0.08 ? Text(names[nearest]) : morph.ToString("0.00", Culture);
    }

    // Steilheiten in aufsteigender Reihenfolge 6/12/18/24 dB.
    private static int SlopeIndex(LadderFilterSlope slope) => slope switch
    {
        LadderFilterSlope.OnePole => 0,
        LadderFilterSlope.TwoPole => 1,
        LadderFilterSlope.ThreePole => 2,
        _ => 3,
    };

    private static LadderFilterSlope SlopeFromIndex(int index) => index switch
    {
        0 => LadderFilterSlope.OnePole,
        1 => LadderFilterSlope.TwoPole,
        2 => LadderFilterSlope.ThreePole,
        _ => LadderFilterSlope.FourPole,
    };
}
