using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kästen der elf Felder und der Leiste des FM-Synth. Was gerade nicht wirkt, bleibt gesperrt an seinem Platz und nennt
/// Grund und Lösung: OP 7 und 8 in einer DX7-Vorlage, ein ausgeschalteter Operator, Modus ohne Eingang, Skirt ohne
/// Spektralwelle, das Filter aus, die Rückkopplungs-Route bei Stärke 0, Unisono mit einer Stimme, Glide-Legato ohne Glide,
/// MPE-Bereich ohne MPE. Ratio und Frequenz (Fest an/aus), LFO-Tempo und Takt (Songtempo) teilen sich je einen Platz.
/// </summary>
public sealed partial class FmEditorViewModel
{
    private const string TwoStacksIdentifier = "fm8.two-stacks";

    /// <summary>Algorithmus: Stärke der Rückkopplung, von und auf welchen Operator.</summary>
    internal MonoSectionViewModel AlgorithmSection { get; private set; } = null!;

    /// <summary>Die acht Operatoren (Index 0 = OP 1).</summary>
    internal IReadOnlyList<MonoSectionViewModel> OperatorSections { get; private set; } = [];

    /// <summary>Kopf je Operator: An, Welle, Modus (Experte).</summary>
    internal IReadOnlyList<IReadOnlyList<MonoControlViewModel>> OperatorHeads { get; private set; } = [];

    /// <summary>Feste Gruppen je Operator (Experte): Frequenz · Hüllkurve · Skalierung · Klang.</summary>
    internal IReadOnlyList<IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)>> OperatorGroups { get; private set; } = [];

    /// <summary>Stimmenfilter (Typ im Kopf).</summary>
    internal MonoSectionViewModel FilterSection { get; private set; } = null!;

    /// <summary>Kopf des Filters: der Typ (nicht mitgesperrt – mit ihm schaltet man es ein).</summary>
    internal IReadOnlyList<MonoControlViewModel> FilterHead { get; private set; } = [];

    /// <summary>Ausgang und Stimmen.</summary>
    internal MonoSectionViewModel OutputSection { get; private set; } = null!;

    /// <summary>Feste Gruppen des Ausgangs (Experte): Ausgang · Stimmen.</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> OutputGroups { get; private set; } = [];

    /// <summary>Tonhöhen-Hüllkurve (DX7): vier Raten, vier Pegel.</summary>
    internal MonoSectionViewModel PitchEnvelopeSection { get; private set; } = null!;

    /// <summary>Modulations-Hüllkurven 1 und 2.</summary>
    internal IReadOnlyList<MonoSectionViewModel> ModEnvelopeSections { get; private set; } = [];

    /// <summary>LFO 1 (DX7), LFO 2 und LFO 3.</summary>
    internal IReadOnlyList<MonoSectionViewModel> LfoSections { get; private set; } = [];

    /// <summary>Pad-Modus, Loslassen, Federn.</summary>
    internal MonoSectionViewModel PadSection { get; private set; } = null!;

    /// <summary>Alle Kästen (zum Auffrischen).</summary>
    internal IReadOnlyList<MonoSectionViewModel> AllSections { get; private set; } = [];

    /// <summary>Kein anderer Operator moduliert diesen (dann hat sein Modus nichts zu bearbeiten).</summary>
    internal static bool HasInput(FmPatch sound, int number)
        => Enumerable.Range(1, FmPatch.OperatorCount).Any(modulator => sound.ModulationDepth(modulator, number) > 0.0 && sound.Operator(modulator).IsEnabled)
            || (sound.FeedbackTarget == number && sound.FeedbackAmount > 0.0);

    /// <summary>Der Operator gehört zur Verschaltung: Träger, moduliert einen anderen oder führt die Rückkopplung.</summary>
    internal static bool IsWired(FmPatch sound, int number)
        => sound.Operator(number).IsCarrier
            || Enumerable.Range(1, FmPatch.OperatorCount).Any(target => target != number && sound.ModulationDepth(number, target) > 0.0)
            || (sound.FeedbackSource == number && sound.FeedbackAmount > 0.0 && sound.FeedbackTarget != number);

    /// <summary>Wendet eine Vorlage an (Verbindungen, Träger, Rückkopplungs-Route).</summary>
    internal static void ApplyTemplate(FmPatch sound, string identifier)
    {
        if (FmAlgorithms.Find(identifier) is { } algorithm)
        {
            algorithm.ApplyTo(sound);
        }
    }

    private static bool IsSpectral(FmWaveform waveform) => waveform is FmWaveform.SpectralAll or FmWaveform.SpectralOdd or FmWaveform.SpectralResonant;

    private static int Round(double value, int maximum) => (int)Math.Round(Math.Clamp(value, 0.0, maximum));

    private void BuildSections()
    {
        MonoKnobViewModel feedbackAmount = Knob("Fm_FeedbackAmount", sound => sound.FeedbackAmount, (sound, value) => sound.FeedbackAmount = Math.Round(value, 1),
            new MonoKnobScale(0.0, 7.0, Step: 0.1), value => value.ToString("0.#", Culture), helpKey: "Help_FmFeedback", mergeKey: "feedback",
            destination: FmModulationDestination.Feedback);
        string[] operatorNames = [.. Enumerable.Range(1, FmPatch.OperatorCount).Select(number => "OP " + number.ToString(CultureInfo.InvariantCulture))];
        static bool FeedbackOn(FmPatch sound) => sound.FeedbackAmount > 0.0;
        static void FeedbackThree(FmPatch sound) => sound.FeedbackAmount = 3.0;
        AlgorithmSection = Section("Fm_Algorithm",
        [
            feedbackAmount,
            When(Choice("Fm_FeedbackFrom", sound => sound.FeedbackSource - 1, (sound, value) => sound.FeedbackSource = value + 1, FmPatch.OperatorCount, index => operatorNames[index],
                helpKey: "Help_FmFeedback", mergeKey: "feedbackSource"), FeedbackOn, "Fm_ReasonFeedbackOff", "Fm_FixFeedbackThree", FeedbackThree),
            When(Choice("Fm_FeedbackTo", sound => sound.FeedbackTarget - 1, (sound, value) => sound.FeedbackTarget = value + 1, FmPatch.OperatorCount, index => operatorNames[index],
                helpKey: "Help_FmFeedback", mergeKey: "feedbackTarget"), FeedbackOn, "Fm_ReasonFeedbackOff", "Fm_FixFeedbackThree", FeedbackThree),
        ]);

        List<MonoSectionViewModel> operators = [];
        List<IReadOnlyList<MonoControlViewModel>> heads = [];
        List<IReadOnlyList<(string, IReadOnlyList<MonoControlViewModel>)>> groups = [];
        for (int number = 1; number <= FmPatch.OperatorCount; number++)
        {
            operators.Add(BuildOperator(number, out IReadOnlyList<MonoControlViewModel> head, out IReadOnlyList<(string, IReadOnlyList<MonoControlViewModel>)> operatorGroups));
            heads.Add(head);
            groups.Add(operatorGroups);
        }

        OperatorSections = operators;
        OperatorHeads = heads;
        OperatorGroups = groups;

        BuildFilter();
        BuildOutput();
        BuildStripSections();

        AllSections = [AlgorithmSection, .. OperatorSections, FilterSection, OutputSection, PitchEnvelopeSection, .. ModEnvelopeSections, .. LfoSections, PadSection];
    }

    private MonoSectionViewModel BuildOperator(int number, out IReadOnlyList<MonoControlViewModel> head, out IReadOnlyList<(string, IReadOnlyList<MonoControlViewModel>)> groups)
    {
        string prefix = "op" + number.ToString(CultureInfo.InvariantCulture) + ".";
        FmModulationDestination levelDestination = FmModulationDestination.Operator1Level + (number - 1);
        FmModulationDestination pitchDestination = FmModulationDestination.Operator1Pitch + (number - 1);
        FmOperatorSettings Op(FmPatch sound) => sound.Operator(number);
        MonoKnobViewModel Whole(string key, Func<FmOperatorSettings, int> read, Action<FmOperatorSettings, int> write, int maximum, Func<double, string> format,
            MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, FmModulationDestination destination = FmModulationDestination.None)
            => Knob(key, sound => read(Op(sound)), (sound, value) => write(Op(sound), Round(value, maximum)), new MonoKnobScale(0.0, maximum, Step: 1.0), format, level, helpKey,
                prefix + key, destination);

        // Frequenz: Ratio (Grob) und Frequenz (fest) teilen sich einen Platz; Fein gilt in beiden.
        MonoKnobViewModel ratio = Whole("Fm_OpRatio", op => op.Coarse, (op, value) => op.Coarse = value, 31, value => RatioText(number, value), helpKey: "Help_FmFrequency",
            destination: pitchDestination);
        MonoKnobViewModel frequency = Knob("Fm_OpFrequency", sound => (Op(sound).Coarse & 3) + (Op(sound).Fine / 100.0), (sound, value) =>
            {
                double clamped = Math.Clamp(value, 0.0, 3.99);
                int decade = (int)Math.Floor(clamped);
                Op(sound).Coarse = decade;
                Op(sound).Fine = Round((clamped - decade) * 100.0, 99);
            }, new MonoKnobScale(0.0, 3.99, Step: 0.01), value => Hertz(Math.Pow(10.0, value)), helpKey: "Help_FmFrequency", mergeKey: prefix + "frequency",
            destination: pitchDestination);
        MonoKnobViewModel level = Whole("Fm_OpLevel", op => op.OutputLevel, (op, value) => op.OutputLevel = value, 99, Count, helpKey: "Help_FmLevel", destination: levelDestination);
        MonoSharedSlotViewModel ratioSlot = Shared(ratio, frequency, sound => Op(sound).IsFixedFrequency);
        MonoKnobViewModel fine = Whole("Fm_OpFine", op => op.Fine, (op, value) => op.Fine = value, 99, Count, helpKey: "Help_FmFrequency");
        MonoKnobViewModel detune = Knob("Fm_OpDetune", sound => Op(sound).Detune - 7, (sound, value) => Op(sound).Detune = (int)Math.Round(Math.Clamp(value, -7.0, 7.0)) + 7,
            new MonoKnobScale(-7.0, 7.0, Step: 1.0), SignedCount, helpKey: "Help_FmFrequency", mergeKey: prefix + "detune");
        MonoToggleViewModel fixedFrequency = Toggle("Fm_OpFixed", sound => Op(sound).IsFixedFrequency, (sound, value) => Op(sound).IsFixedFrequency = value, helpKey: "Help_FmFrequency",
            mergeKey: prefix + "fixed");
        MonoKnobViewModel velocity = Whole("Fm_OpVelocity", op => op.VelocitySensitivity, (op, value) => op.VelocitySensitivity = value, 7, Count, helpKey: "Help_FmSensitivity");
        MonoKnobViewModel rateScaling = Whole("Fm_OpRateScaling", op => op.RateScaling, (op, value) => op.RateScaling = value, 7, Count, helpKey: "Help_FmSensitivity");
        MonoKnobViewModel pan = Knob("Fm_OpPan", sound => Op(sound).Pan, (sound, value) => Op(sound).Pan = Math.Round(value, 2), new MonoKnobScale(-1.0, 1.0, Step: 0.01), PanText,
            helpKey: "Help_FmPan", mergeKey: prefix + "pan");

        // Experte: alle acht Werte der Hüllkurve, Skalierung, Modus-Stärke, Spektralform, LFO-Empfindlichkeit.
        MonoKnobViewModel[] rates = [.. Enumerable.Range(0, 4).Select(stage => Whole("Fm_OpRate" + (stage + 1).ToString(CultureInfo.InvariantCulture), op => op.Rates[stage],
            (op, value) => op.Rates[stage] = value, 99, Count, MonoControlLevel.Expert, "Help_FmEnvelope"))];
        MonoKnobViewModel[] levels = [.. Enumerable.Range(0, 4).Select(stage => Whole("Fm_OpLevel" + (stage + 1).ToString(CultureInfo.InvariantCulture), op => op.Levels[stage],
            (op, value) => op.Levels[stage] = value, 99, Count, MonoControlLevel.Expert, "Help_FmEnvelope"))];
        MonoKnobViewModel breakPoint = Whole("Fm_OpBreakPoint", op => op.BreakPoint, (op, value) => op.BreakPoint = value, 99, BreakPointText, MonoControlLevel.Expert, "Help_FmScaling");
        MonoKnobViewModel leftDepth = Whole("Fm_OpLeftDepth", op => op.LeftDepth, (op, value) => op.LeftDepth = value, 99, Count, MonoControlLevel.Expert, "Help_FmScaling");
        MonoKnobViewModel rightDepth = Whole("Fm_OpRightDepth", op => op.RightDepth, (op, value) => op.RightDepth = value, 99, Count, MonoControlLevel.Expert, "Help_FmScaling");
        Func<int, string> curveNames = index => Text("FmEditor_Curve" + index.ToString(CultureInfo.InvariantCulture));
        MonoChoiceViewModel leftCurve = Choice("Fm_OpLeftCurve", sound => Op(sound).LeftCurve, (sound, value) => Op(sound).LeftCurve = value, 4, curveNames, MonoControlLevel.Expert,
            "Help_FmScaling", prefix + "leftCurve");
        MonoChoiceViewModel rightCurve = Choice("Fm_OpRightCurve", sound => Op(sound).RightCurve, (sound, value) => Op(sound).RightCurve = value, 4, curveNames, MonoControlLevel.Expert,
            "Help_FmScaling", prefix + "rightCurve");
        MonoKnobViewModel amplitudeSensitivity = Whole("Fm_OpAms", op => op.AmplitudeModulationSensitivity, (op, value) => op.AmplitudeModulationSensitivity = value, 3, Count,
            MonoControlLevel.Expert, "Help_FmSensitivity");
        MonoKnobViewModel modeAmount = Knob("Fm_OpModeAmount", sound => Op(sound).ModeAmount, (sound, value) => Op(sound).ModeAmount = Math.Round(value, 3),
            new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert, "Help_FmMode", prefix + "modeAmount")
            .LabeledBy(sound => "FmModeAmount_" + ((FmPatch)sound).Operator(number).Mode);
        When(modeAmount, sound => HasInput(sound, number), "Fm_ReasonNoInput");
        When(modeAmount, sound => Op(sound).Mode is not (FmOperatorMode.FrequencyModulation or FmOperatorMode.RingModulation), "Fm_ReasonModeWithoutAmount", "Fm_FixModeFilter",
            sound => Op(sound).Mode = FmOperatorMode.Filter);
        MonoKnobViewModel skirt = When(Whole("Fm_OpSkirt", op => op.Skirt, (op, value) => op.Skirt = value, 7, Count, MonoControlLevel.Expert, "Help_FmSkirt"),
            sound => IsSpectral(Op(sound).Waveform), "Fm_ReasonNotSpectral", "Fm_FixSpectralAll", sound => Op(sound).Waveform = FmWaveform.SpectralAll);
        MonoKnobViewModel resonance = When(Whole("Fm_OpResonance", op => op.Resonance, (op, value) => op.Resonance = value, 7, Count, MonoControlLevel.Expert, "Help_FmSkirt"),
            sound => Op(sound).Waveform == FmWaveform.SpectralResonant, "Fm_ReasonNotResonant", "Fm_FixSpectralResonant", sound => Op(sound).Waveform = FmWaveform.SpectralResonant);

        MonoSectionViewModel section = Section("Fm_Operator" + number.ToString(CultureInfo.InvariantCulture),
        [
            level, ratioSlot, fine, detune, fixedFrequency, velocity, rateScaling, pan,
            .. rates, .. levels, breakPoint, leftDepth, leftCurve, rightDepth, rightCurve, amplitudeSensitivity, modeAmount, skirt, resonance,
        ]);
        if (number > 6)
        {
            // OP 7 und 8: in einer DX7-Vorlage nicht verschaltet.
            When(section, sound => IsWired(sound, number), "Fm_ReasonNotWired", "Fm_FixTwoStacks", sound => ApplyTemplate(sound, TwoStacksIdentifier));
        }

        When(section, sound => Op(sound).IsEnabled, "Fm_ReasonOperatorOff", "Fm_FixOperatorOn", sound => Op(sound).IsEnabled = true);

        // Kopf: An (nicht mitgesperrt), Welle; Modus im Experten-Modus.
        TControl LikeSection<TControl>(TControl control)
            where TControl : MonoControlViewModel
        {
            if (number > 6)
            {
                When(control, sound => IsWired(sound, number), "Fm_ReasonNotWired", "Fm_FixTwoStacks", sound => ApplyTemplate(sound, TwoStacksIdentifier));
            }

            return When(control, sound => Op(sound).IsEnabled, "Fm_ReasonOperatorOff", "Fm_FixOperatorOn", sound => Op(sound).IsEnabled = true);
        }

        MonoChoiceViewModel mode = LikeSection(Choice("Fm_OpMode", sound => (int)Op(sound).Mode, (sound, value) => Op(sound).Mode = (FmOperatorMode)value,
            Enum.GetValues<FmOperatorMode>().Length, Names("FmMode_", Enum.GetValues<FmOperatorMode>()), MonoControlLevel.Expert, "Help_FmMode", prefix + "mode"));
        When(mode, sound => HasInput(sound, number), "Fm_ReasonNoInput");
        head =
        [
            Toggle("Fm_OpOn", sound => Op(sound).IsEnabled, (sound, value) => Op(sound).IsEnabled = value, helpKey: "Help_FmEnabled", mergeKey: prefix + "enabled"),
            LikeSection(Choice("Fm_OpWave", sound => (int)Op(sound).Waveform, (sound, value) => Op(sound).Waveform = (FmWaveform)value,
                Enum.GetValues<FmWaveform>().Length, Names("FmWave_", Enum.GetValues<FmWaveform>()), helpKey: "Help_FmWaveform", mergeKey: prefix + "waveform")),
            mode,
        ];
        groups =
        [
            ("Fm_GroupFrequency", [level, ratioSlot, fine, detune, fixedFrequency]),
            ("Fm_GroupEnvelope", [.. rates, .. levels]),
            ("Fm_GroupScaling", [breakPoint, leftDepth, leftCurve, rightDepth, rightCurve, rateScaling]),
            ("Fm_GroupSound", [modeAmount, pan, skirt, resonance, amplitudeSensitivity, velocity]),
        ];
        return section;
    }

    private void BuildFilter()
    {
        static bool FilterOn(FmPatch sound) => sound.Filter.Type != FmFilterType.Off;
        FilterHead =
        [
            Choice("Fm_FilterType", sound => (int)sound.Filter.Type, (sound, value) => sound.Filter.Type = (FmFilterType)value, Enum.GetValues<FmFilterType>().Length,
                Names("FmFilter_", Enum.GetValues<FmFilterType>()), helpKey: "Help_FmFilterType", mergeKey: "filter.type"),
        ];
        FilterSection = When(Section("Fm_Filter",
        [
            Knob("Fm_FilterCutoff", sound => sound.Filter.CutoffHz, (sound, value) => sound.Filter.CutoffHz = value,
                new MonoKnobScale(FmFilterSettings.MinimumCutoffHz, FmFilterSettings.MaximumCutoffHz, true), Hertz, helpKey: "Help_FmFilter", mergeKey: "filter.cutoff",
                destination: FmModulationDestination.FilterCutoff),
            Knob("Fm_FilterResonance", sound => sound.Filter.Resonance, (sound, value) => sound.Filter.Resonance = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_FmFilter",
                mergeKey: "filter.resonance", destination: FmModulationDestination.FilterResonance),
            Knob("Fm_FilterEnvelope", sound => sound.Filter.EnvelopeAmount, (sound, value) => sound.Filter.EnvelopeAmount = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01),
                value => FmKnobScales.FormatSigned(value * 6.0, "0.0", Culture) + " " + Text("FmUnit_Octaves"), helpKey: "Help_FmFilter", mergeKey: "filter.envelope"),
            Knob("Fm_FilterVelocity", sound => sound.Filter.VelocityAmount, (sound, value) => sound.Filter.VelocityAmount = value, new MonoKnobScale(0.0, 1.0), Percent,
                helpKey: "Help_FmFilter", mergeKey: "filter.velocity"),
            Knob("Fm_FilterKeyTracking", sound => sound.Filter.KeyTracking, (sound, value) => sound.Filter.KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent,
                helpKey: "Help_FmFilter", mergeKey: "filter.keyTracking"),
            Knob("Fm_FilterDrive", sound => sound.Filter.Drive, (sound, value) => sound.Filter.Drive = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_FmFilter",
                mergeKey: "filter.drive"),
        ]), FilterOn, "Fm_ReasonFilterOff", "Fm_FixFilterLowPass24", sound => sound.Filter.Type = FmFilterType.LowPass24);
    }

    private void BuildOutput()
    {
        static bool UnisonOn(FmPatch sound) => sound.UnisonVoices > 1;
        static void UnisonTwo(FmPatch sound) => sound.UnisonVoices = 2;
        MonoControlViewModel[] output =
        [
            Knob("Fm_Volume", sound => sound.VolumeDecibels, (sound, value) => sound.VolumeDecibels = Math.Round(value, 1), new MonoKnobScale(-24.0, 12.0, Step: 0.1), Decibels,
                helpKey: "Help_FmVolume", mergeKey: "volume", destination: FmModulationDestination.Volume),
            Knob("Fm_Transpose", sound => sound.TransposeSemitones, (sound, value) => sound.TransposeSemitones = (int)Math.Round(value), new MonoKnobScale(-24.0, 24.0, Step: 1.0), Semitones,
                helpKey: "Help_FmTranspose", mergeKey: "transpose", destination: FmModulationDestination.Pitch),
            Choice("Fm_VelocityCurve", sound => (int)sound.VelocityCurve, (sound, value) => sound.VelocityCurve = (FmVelocityCurve)value, Enum.GetValues<FmVelocityCurve>().Length,
                Names("FmVelocity_", Enum.GetValues<FmVelocityCurve>()), helpKey: "Help_FmVelocityCurve", mergeKey: "velocityCurve"),
            Knob("Fm_Vintage", sound => sound.VintageAmount, (sound, value) => sound.VintageAmount = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_FmVintage",
                mergeKey: "vintage"),
            Toggle("Fm_OscSync", sound => sound.IsOscillatorKeySyncOn, (sound, value) => sound.IsOscillatorKeySyncOn = value, MonoControlLevel.Expert, "Help_FmOscSync", "oscSync"),
        ];
        MonoControlViewModel[] voices =
        [
            Choice("Fm_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value, Enum.GetValues<PolyphonicPlayMode>().Length,
                Names("FmPlay_", Enum.GetValues<PolyphonicPlayMode>()), helpKey: "Help_FmPlayMode", mergeKey: "playMode"),
            Knob("Fm_Unison", sound => sound.UnisonVoices, (sound, value) => sound.UnisonVoices = (int)Math.Round(value), new MonoKnobScale(1.0, 8.0, Step: 1.0), Count,
                helpKey: "Help_FmUnison", mergeKey: "unison"),
            When(Knob("Fm_UnisonDetune", sound => sound.UnisonDetuneCents, (sound, value) => sound.UnisonDetuneCents = value, new MonoKnobScale(0.0, 100.0, Step: 0.5),
                value => value.ToString("0.#", Culture) + " ct", MonoControlLevel.Expert, "Help_FmUnison", "unisonDetune"), UnisonOn, "Poly_ReasonUnisonOne", "Fm_FixUnisonTwo", UnisonTwo),
            When(Knob("Fm_UnisonSpread", sound => sound.UnisonSpread, (sound, value) => sound.UnisonSpread = value, new MonoKnobScale(0.0, 1.0), Percent, MonoControlLevel.Expert,
                "Help_FmUnison", "unisonSpread"), UnisonOn, "Poly_ReasonUnisonOne", "Fm_FixUnisonTwo", UnisonTwo),
            Knob("Fm_Glide", sound => FmKnobScales.KnobFromSeconds(sound.PortamentoSeconds, 5.0), (sound, value) => sound.PortamentoSeconds = FmKnobScales.SecondsFromKnob(value, 5.0),
                new MonoKnobScale(0.0, 1.0, Step: 0.005), value => Milliseconds(FmKnobScales.SecondsFromKnob(value, 5.0)), helpKey: "Help_FmPortamento", mergeKey: "glide"),
            When(Toggle("Fm_GlideLegato", sound => sound.IsPortamentoLegatoOnly, (sound, value) => sound.IsPortamentoLegatoOnly = value, MonoControlLevel.Expert, "Help_FmPortamento",
                "glideLegato"), sound => sound.PortamentoSeconds > 0.0, "Poly_ReasonGlideOff", "Fm_FixGlideOn", sound => sound.PortamentoSeconds = 0.05),
            Knob("Fm_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = (int)Math.Round(value), new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones,
                helpKey: "Help_FmExpression", mergeKey: "bendRange"),
            Toggle("Fm_Mpe", sound => sound.IsMpeEnabled, (sound, value) => sound.IsMpeEnabled = value, MonoControlLevel.Expert, "Help_FmMpe", "mpe"),
            When(Knob("Fm_MpeBendRange", sound => sound.MpePitchBendRange, (sound, value) => sound.MpePitchBendRange = (int)Math.Round(value), new MonoKnobScale(0.0, 96.0, Step: 1.0),
                Semitones, MonoControlLevel.Expert, "Help_FmMpe", "mpeBendRange"), sound => sound.IsMpeEnabled, "Poly_ReasonMpeOff", "Fm_FixMpeOn", sound => sound.IsMpeEnabled = true),
        ];
        OutputGroups = [("Fm_GroupOutput", output), ("Fm_GroupVoices", voices)];
        OutputSection = Section("Fm_Output", [.. output, .. voices]);
    }

    private void BuildStripSections()
    {
        // Tonhöhen-Hüllkurve wie beim DX7: vier Raten, vier Pegel (50 = keine Verstimmung).
        PitchEnvelopeSection = Section("Fm_PitchEnvelope",
        [
            .. Enumerable.Range(0, 4).Select(stage => (MonoControlViewModel)Knob("Fm_PitchRate" + (stage + 1).ToString(CultureInfo.InvariantCulture), sound => sound.PitchRates[stage],
                (sound, value) => sound.PitchRates[stage] = Round(value, 99), new MonoKnobScale(0.0, 99.0, Step: 1.0), Count, helpKey: "Help_FmPitchEnvelope",
                mergeKey: "pitchRate" + stage.ToString(CultureInfo.InvariantCulture))),
            .. Enumerable.Range(0, 4).Select(stage => (MonoControlViewModel)Knob("Fm_PitchLevel" + (stage + 1).ToString(CultureInfo.InvariantCulture), sound => sound.PitchLevels[stage] - 50,
                (sound, value) => sound.PitchLevels[stage] = Round(value + 50.0, 99), new MonoKnobScale(-50.0, 49.0, Step: 1.0), SignedCount, helpKey: "Help_FmPitchEnvelope",
                mergeKey: "pitchLevel" + stage.ToString(CultureInfo.InvariantCulture))),
        ]);

        MonoSectionViewModel ModEnvelope(int index)
        {
            string key = "Fm_ModEnvelope" + (index + 1).ToString(CultureInfo.InvariantCulture);
            string prefix = "env" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
            FmEnvelopeSettings Envelope(FmPatch sound) => index == 0 ? sound.ModEnvelope1 : sound.ModEnvelope2;
            MonoKnobViewModel Time(string labelKey, Func<FmEnvelopeSettings, double> read, Action<FmEnvelopeSettings, double> write)
                => Knob(labelKey, sound => FmKnobScales.KnobFromSeconds(read(Envelope(sound)), FmEnvelopeSettings.MaximumSeconds),
                    (sound, value) => write(Envelope(sound), FmKnobScales.SecondsFromKnob(value, FmEnvelopeSettings.MaximumSeconds)), new MonoKnobScale(0.0, 1.0, Step: 0.002),
                    value => Seconds(FmKnobScales.SecondsFromKnob(value, FmEnvelopeSettings.MaximumSeconds)), helpKey: "Help_FmModEnvelope", mergeKey: prefix + labelKey);
            return Section(key,
            [
                Time("Fm_EnvDelay", envelope => envelope.DelaySeconds, (envelope, value) => envelope.DelaySeconds = value),
                Time("Fm_EnvAttack", envelope => envelope.AttackSeconds, (envelope, value) => envelope.AttackSeconds = value),
                Time("Fm_EnvHold", envelope => envelope.HoldSeconds, (envelope, value) => envelope.HoldSeconds = value),
                Time("Fm_EnvDecay", envelope => envelope.DecaySeconds, (envelope, value) => envelope.DecaySeconds = value),
                Knob("Fm_EnvSustain", sound => Envelope(sound).Sustain, (sound, value) => Envelope(sound).Sustain = value, new MonoKnobScale(0.0, 1.0), Percent,
                    helpKey: "Help_FmModEnvelope", mergeKey: prefix + "sustain"),
                Time("Fm_EnvRelease", envelope => envelope.ReleaseSeconds, (envelope, value) => envelope.ReleaseSeconds = value),
            ]);
        }

        ModEnvelopeSections = [ModEnvelope(0), ModEnvelope(1)];

        // LFO 1 wie beim DX7 (für alle Stimmen gemeinsam, Werte 0–99).
        MonoSectionViewModel lfo1 = Section("Fm_Lfo1",
        [
            Choice("Fm_LfoWave", sound => sound.LfoWaveform, (sound, value) => sound.LfoWaveform = value, 6,
                index => Text("FmEditor_LfoWave" + index.ToString(CultureInfo.InvariantCulture)), helpKey: "Help_FmLfo", mergeKey: "lfo1.wave"),
            Knob("Fm_LfoSpeed", sound => sound.LfoSpeed, (sound, value) => sound.LfoSpeed = Round(value, 99), new MonoKnobScale(0.0, 99.0, Step: 1.0),
                value => (0.0628 * Math.Exp(0.06733 * value)).ToString("0.00", Culture) + " Hz", helpKey: "Help_FmLfo", mergeKey: "lfo1.speed"),
            Knob("Fm_LfoDelay", sound => sound.LfoDelay, (sound, value) => sound.LfoDelay = Round(value, 99), new MonoKnobScale(0.0, 99.0, Step: 1.0), Count, helpKey: "Help_FmLfo",
                mergeKey: "lfo1.delay"),
            Knob("Fm_LfoPitchDepth", sound => sound.LfoPitchDepth, (sound, value) => sound.LfoPitchDepth = Round(value, 99), new MonoKnobScale(0.0, 99.0, Step: 1.0), Count,
                helpKey: "Help_FmLfo", mergeKey: "lfo1.pitch"),
            Knob("Fm_LfoAmplitudeDepth", sound => sound.LfoAmplitudeDepth, (sound, value) => sound.LfoAmplitudeDepth = Round(value, 99), new MonoKnobScale(0.0, 99.0, Step: 1.0), Count,
                helpKey: "Help_FmLfo", mergeKey: "lfo1.amplitude"),
            Knob("Fm_LfoPitchSensitivity", sound => sound.PitchModulationSensitivity, (sound, value) => sound.PitchModulationSensitivity = Round(value, 7),
                new MonoKnobScale(0.0, 7.0, Step: 1.0), Count, helpKey: "Help_FmLfo", mergeKey: "lfo1.pms"),
            Toggle("Fm_LfoKeySync", sound => sound.IsLfoKeySyncOn, (sound, value) => sound.IsLfoKeySyncOn = value, helpKey: "Help_FmLfo", mergeKey: "lfo1.sync"),
        ]);

        MonoSectionViewModel Lfo(int number)
        {
            string key = "Fm_Lfo" + number.ToString(CultureInfo.InvariantCulture);
            string prefix = "lfo" + number.ToString(CultureInfo.InvariantCulture) + ".";
            FmLfoSettings Settings(FmPatch sound) => number == 2 ? sound.Lfo2 : sound.Lfo3;
            MonoKnobViewModel Time(string labelKey, Func<FmLfoSettings, double> read, Action<FmLfoSettings, double> write)
                => Knob(labelKey, sound => FmKnobScales.KnobFromSeconds(read(Settings(sound)), 10.0), (sound, value) => write(Settings(sound), FmKnobScales.SecondsFromKnob(value, 10.0)),
                    new MonoKnobScale(0.0, 1.0, Step: 0.002), value => Seconds(FmKnobScales.SecondsFromKnob(value, 10.0)), helpKey: "Help_FmLfo2", mergeKey: prefix + labelKey);
            MonoKnobViewModel rate = Knob("Fm_Lfo2Rate", sound => Settings(sound).RateHz, (sound, value) => Settings(sound).RateHz = value,
                new MonoKnobScale(FmLfoSettings.MinimumRateHz, FmLfoSettings.MaximumRateHz, true), Hertz, helpKey: "Help_FmLfo2", mergeKey: prefix + "rate",
                destination: number == 2 ? FmModulationDestination.Lfo2Rate : FmModulationDestination.Lfo3Rate);
            MonoChoiceViewModel division = Choice("Fm_Lfo2Division", sound => Settings(sound).SyncDivision, (sound, value) => Settings(sound).SyncDivision = value,
                FmLfoSettings.SyncDivisionNames.Length, index => FmLfoSettings.SyncDivisionNames[index], helpKey: "Help_FmTempoSync", mergeKey: prefix + "division");
            return Section(key,
            [
                Choice("Fm_LfoWave", sound => (int)Settings(sound).Waveform, (sound, value) => Settings(sound).Waveform = (FmLfoWaveform)value, Enum.GetValues<FmLfoWaveform>().Length,
                    Names("FmLfoWave_", Enum.GetValues<FmLfoWaveform>()), helpKey: "Help_FmLfo2", mergeKey: prefix + "wave"),
                Shared(rate, division, sound => Settings(sound).IsTempoSynced),
                Toggle("Fm_Lfo2Sync", sound => Settings(sound).IsTempoSynced, (sound, value) => Settings(sound).IsTempoSynced = value, helpKey: "Help_FmTempoSync",
                    mergeKey: prefix + "sync"),
                Time("Fm_Lfo2Delay", lfo => lfo.DelaySeconds, (lfo, value) => lfo.DelaySeconds = value),
                Time("Fm_Lfo2Fade", lfo => lfo.FadeSeconds, (lfo, value) => lfo.FadeSeconds = value),
                Toggle("Fm_LfoKeySync", sound => Settings(sound).IsKeySyncOn, (sound, value) => Settings(sound).IsKeySyncOn = value, helpKey: "Help_FmLfo2", mergeKey: prefix + "keySync"),
                Knob("Fm_Lfo2Phase", sound => Settings(sound).StartPhase, (sound, value) => Settings(sound).StartPhase = value, new MonoKnobScale(0.0, 1.0),
                    value => Math.Round(value * 360.0).ToString(CultureInfo.InvariantCulture) + "°", helpKey: "Help_FmLfo2", mergeKey: prefix + "phase"),
            ], number == 3 ? MonoControlLevel.Expert : MonoControlLevel.Standard);
        }

        LfoSections = [lfo1, Lfo(2), Lfo(3)];

        PadSection = Section("Fm_PadSettings",
        [
            Choice("Mono_PadModeChoice", sound => (int)sound.PadMode, (sound, value) => sound.PadMode = (PadMode)value, Enum.GetValues<PadMode>().Length,
                Names("Mono_PadMode_", Enum.GetValues<PadMode>()), helpKey: "Help_Fm_PadMode", mergeKey: "pad.mode"),
            Choice("Mono_PadRelease", sound => (int)sound.PadReleaseBehavior, (sound, value) => sound.PadReleaseBehavior = (PadReleaseBehavior)value,
                Enum.GetValues<PadReleaseBehavior>().Length, Names("Mono_PadReleaseBehavior_", Enum.GetValues<PadReleaseBehavior>()), mergeKey: "pad.release"),
            When(Knob("Mono_PadSpring", sound => sound.PadSpringMilliseconds, (sound, value) => sound.PadSpringMilliseconds = value, new MonoKnobScale(20.0, 2_000.0, true),
                value => Seconds(value / 1_000.0), mergeKey: "pad.spring"), sound => sound.PadReleaseBehavior != PadReleaseBehavior.Hold, "Poly_ReasonPadHolds", "Poly_FixPadSpring",
                sound => sound.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter),
        ]);
    }

    // „14,00“: Verhältnis aus Grob (0 = 0,5) und Fein.
    private string RatioText(int number, double coarse)
        => (Math.Max(0.5, Math.Round(coarse)) * (1.0 + (_effectiveSound.Operator(number).Fine / 100.0))).ToString("0.00", Culture);

    // „C3“ (Knickpunkt 0 = A-1).
    private static string BreakPointText(double value)
    {
        int noteNumber = (int)Math.Round(value) + 21;
        string[] names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
        return names[noteNumber % 12] + ((noteNumber / 12) - 2).ToString(CultureInfo.InvariantCulture);
    }

    // Bedienelemente und Kästen neu lesen (Werte, Sperren, Ringe).
    private void RefreshControls()
    {
        foreach (MonoSectionViewModel section in AllSections)
        {
            section.Refresh();
        }

        foreach (MonoControlViewModel control in OperatorHeads.SelectMany(head => head).Concat(FilterHead))
        {
            control.Refresh();
        }
    }
}
