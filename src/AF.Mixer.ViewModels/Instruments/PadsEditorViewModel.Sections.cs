using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Pads;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Regler und Kästen des Editors von AF Pads.</summary>
public sealed partial class PadsEditorViewModel
{
    // Länge: bis 4 s mit Hüllkurve; ganz rechts „natürlich“ (ohne Hüllkurve, das Sample klingt aus).
    private const double NaturalLength = 4_000.0;

    /// <summary>Kanalzüge aller 64 Pads (Seite „Mischen“).</summary>
    public IReadOnlyList<PadsChannelViewModel> Channels { get; private set; } = [];

    /// <summary>Kanalzüge der Pads der gewählten Bank.</summary>
    public IReadOnlyList<PadsChannelViewModel> BankChannels => [.. Channels.Skip(_selectedBank * PadsParameters.PadsPerBank).Take(PadsParameters.PadsPerBank)];

    /// <summary>Die vier Busse.</summary>
    public IReadOnlyList<PadsBusViewModel> Buses { get; private set; } = [];

    /// <summary>Summen-Effekt.</summary>
    public PadsEffectSlotViewModel MasterEffect { get; }

    // ---- Bausteine ----

    private MonoKnobViewModel PadKnob(string labelKey, Func<PadSettings, double> read, Action<PadSettings, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, Func<PadSettings, bool>? isApplicable = null, string? mergeKey = null)
        => new(_padEditor, labelKey, sound => read((PadSettings)sound), (sound, value) => write((PadSettings)sound, value), scale, format, level, null,
            isApplicable is null ? null : sound => isApplicable((PadSettings)sound), mergeKey);

    private MonoChoiceViewModel PadChoice(string labelKey, Func<PadSettings, int> read, Action<PadSettings, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, Func<PadSettings, bool>? isApplicable = null)
        => new(_padEditor, labelKey, sound => read((PadSettings)sound), (sound, value) => write((PadSettings)sound, value), count, name, level, null,
            isApplicable is null ? null : sound => isApplicable((PadSettings)sound), "choice." + labelKey);

    private MonoToggleViewModel PadToggle(string labelKey, Func<PadSettings, bool> read, Action<PadSettings, bool> write, MonoControlLevel level = MonoControlLevel.Standard)
        => new(_padEditor, labelKey, sound => read((PadSettings)sound), (sound, value) => write((PadSettings)sound, value), level, null, null, null);

    private static MonoSectionViewModel Section(ISoundEditor editor, string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<object, bool>? isApplicable = null)
        => new(editor, titleKey, controls, level, isApplicable);

    // ---- Einsteiger ----

    private List<MonoKnobViewModel> BuildBeginnerKnobs() =>
    [
        PadKnob("Pads_Pitch", pad => pad.TuneSemitones, (pad, value) => pad.TuneSemitones = Math.Round(value), new MonoKnobScale(-24.0, 24.0, Step: 1.0), Semitones),
        PadKnob("Pads_Length", PadLength, SetPadLength, new MonoKnobScale(10.0, NaturalLength, true), LengthText),
        PadKnob("Pads_Brightness", PadBrightness, SetPadBrightness, new MonoKnobScale(100.0, 20_000.0, true), BrightnessText),
        PadKnob("Pads_Level", pad => pad.LevelDecibels, (pad, value) => pad.LevelDecibels = value, new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels),
    ];

    private static double PadLength(PadSettings pad) => pad.EnvelopeMode == PadEnvelopeMode.Off ? NaturalLength : pad.DecayMilliseconds;

    private static void SetPadLength(PadSettings pad, double value)
    {
        if (value >= NaturalLength * 0.98)
        {
            pad.EnvelopeMode = PadEnvelopeMode.Off;
            return;
        }

        if (pad.EnvelopeMode == PadEnvelopeMode.Off)
        {
            pad.EnvelopeMode = PadEnvelopeMode.Ahd;
            pad.AttackMilliseconds = 0.5;
            pad.HoldMilliseconds = 0.0;
        }

        pad.DecayMilliseconds = value;
    }

    private static double PadBrightness(PadSettings pad) => pad.FilterType == PadFilterType.LowPass ? pad.CutoffHz : 20_000.0;

    private static void SetPadBrightness(PadSettings pad, double value)
    {
        if (value >= 19_500.0)
        {
            if (pad.FilterType == PadFilterType.LowPass)
            {
                pad.FilterType = PadFilterType.Off;
            }

            return;
        }

        pad.FilterType = PadFilterType.LowPass;
        pad.CutoffHz = value;
    }

    // ---- Module der Seite Pads (kompakte Oberfläche, Variante B) ----

    // Ein Regler mit Bedingung über das Pad (Grund und Ein-Klick-Lösung).
    private static TControl Needs<TControl>(TControl control, Func<PadSettings, bool> isMet, string reasonKey, string? fixKey = null, Action<PadSettings>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((PadSettings)sound), reasonKey, fixKey, fix is null ? null : sound => fix((PadSettings)sound));

    private static PadLayerSettings? LayerOf(PadSettings pad, int layer) => layer < pad.Layers.Count ? pad.Layers[layer] : null;

    // Regler der gewählten Ebene über das Pad (so können Lösungen auch Ebenen-Wahl und Ebenen des Pads ändern).
    private MonoKnobViewModel LayerKnob(string labelKey, Func<PadLayerSettings, double> read, Action<PadLayerSettings, double> write, double fallback, MonoKnobScale scale,
        Func<double, string> format, MonoControlLevel level = MonoControlLevel.Standard)
        => PadKnob(labelKey, pad => LayerOf(pad, _selectedLayer) is { } layer ? read(layer) : fallback, (pad, value) =>
        {
            if (LayerOf(pad, _selectedLayer) is { } layer)
            {
                write(layer, value);
            }
        }, scale, format, level, mergeKey: "layer." + labelKey);

    private MonoChoiceViewModel LayerChoice(string labelKey, Func<PadLayerSettings, int> read, Action<PadLayerSettings, int> write, int count, Func<int, string> name)
        => PadChoice(labelKey, pad => LayerOf(pad, _selectedLayer) is { } layer ? read(layer) : 0, (pad, value) =>
        {
            if (LayerOf(pad, _selectedLayer) is { } layer)
            {
                write(layer, value);
            }
        }, count, name);

    private bool IsSynthLayer(PadSettings pad) => LayerOf(pad, _selectedLayer) is { Source: PadLayerSource.Synth };

    // Lösung „+ Synth-Ebene“: hängt eine Synth-Ebene an und wählt sie danach.
    private void AddSynthLayer(PadSettings pad)
    {
        if (pad.Layers.Count >= PadsParameters.MaximumLayers)
        {
            return;
        }

        pad.Layers.Add(PadsKits.Synth(DrumSoundKind.Kick, DrumCircuitStyle.ClassicAnalog));
        _pendingLayerSelection = pad.Layers.Count - 1;
    }

    // Spielen: Choke-Gruppe, Wiedergabe und Spielweise.
    private MonoSectionViewModel BuildPlaySection()
    {
        static bool HasChoke(PadSettings pad) => pad.ChokeGroup > 0;
        static void SetChoke(PadSettings pad) => pad.ChokeGroup = 1;
        static bool IsGraceArticulation(PadSettings pad) => pad.Articulation is PadArticulation.Flam or PadArticulation.Drag;
        static void SetFlam(PadSettings pad) => pad.Articulation = PadArticulation.Flam;
        return Section(_padEditor, "Pads_SectionPlay",
        [
            PadChoice("Pads_ChokeGroup", pad => pad.ChokeGroup, (pad, value) => pad.ChokeGroup = value, PadsParameters.ChokeGroupCount + 1,
                index => index == 0 ? Text("Pads_ChokeNone") : "C" + index.ToString(CultureInfo.InvariantCulture)),
            Needs(PadChoice("Pads_ChokeMode", pad => (int)pad.ChokeMode, (pad, value) => pad.ChokeMode = (PadChokeMode)value, EnumCount<PadChokeMode>(), EnumNames<PadChokeMode>()),
                HasChoke, "Pads_ReasonNoChoke", "Pads_FixChoke", SetChoke),
            Needs(Needs(PadKnob("Pads_ChokeFade", pad => pad.ChokeFadeMilliseconds, (pad, value) => pad.ChokeFadeMilliseconds = value, new MonoKnobScale(3.0, 2_000.0, true), Milliseconds),
                HasChoke, "Pads_ReasonNoChoke", "Pads_FixChoke", SetChoke),
                pad => pad.ChokeMode == PadChokeMode.Fade, "Pads_ReasonChokeCut", "Pads_FixChokeFade", pad => pad.ChokeMode = PadChokeMode.Fade),
            PadChoice("Pads_PlayMode", pad => (int)pad.PlayMode, (pad, value) => pad.PlayMode = (PadPlayMode)value, EnumCount<PadPlayMode>(), EnumNames<PadPlayMode>()),
            PadChoice("Pads_Articulation", pad => (int)pad.Articulation, (pad, value) => pad.Articulation = (PadArticulation)value, EnumCount<PadArticulation>(), EnumNames<PadArticulation>()),
            Needs(PadKnob("Pads_FlamTime", pad => pad.FlamMilliseconds, (pad, value) => pad.FlamMilliseconds = value, new MonoKnobScale(5.0, 80.0), Milliseconds),
                IsGraceArticulation, "Pads_ReasonNoFlam", "Pads_FixFlam", SetFlam),
            Needs(PadChoice("Pads_RollDivision", pad => Math.Max(0, Array.IndexOf(RollDivisions, pad.RollDivision)), (pad, value) => pad.RollDivision = RollDivisions[value], RollDivisions.Length,
                index => "1/" + RollDivisions[index].ToString(CultureInfo.InvariantCulture)),
                pad => pad.Articulation == PadArticulation.Roll, "Pads_ReasonNoRoll", "Pads_FixRoll", pad => pad.Articulation = PadArticulation.Roll),
            PadToggle("Pads_Reverse", pad => pad.IsReversed, (pad, value) => pad.IsReversed = value),
            Needs(PadKnob("Pads_GraceLevel", pad => pad.GraceLevel, (pad, value) => pad.GraceLevel = value, new MonoKnobScale(0.1, 1.0), Percent, MonoControlLevel.Expert),
                IsGraceArticulation, "Pads_ReasonNoFlam", "Pads_FixFlam", SetFlam),
            PadKnob("Pads_NoteNumber", pad => pad.NoteNumber, (pad, value) => pad.NoteNumber = (int)Math.Round(value), new MonoKnobScale(0.0, 127.0, Step: 1.0),
                value => NoteName((int)Math.Round(value)), MonoControlLevel.Expert),
        ]);
    }

    private static readonly int[] RollDivisions = [16, 24, 32, 48, 64];

    // Ebenen: Regler der gewählten Ebene; Synth-Regler nur bei Synth-Ebenen, Anschlagsbereiche nur „Nach Anschlag“.
    private MonoSectionViewModel BuildLayerSection()
    {
        static bool ByVelocity(PadSettings pad) => pad.LayerMode == PadLayerMode.Velocity;
        static void SetByVelocity(PadSettings pad) => pad.LayerMode = PadLayerMode.Velocity;
        MonoSectionViewModel section = Section(_padEditor, "Pads_SectionLayers",
        [
            LayerKnob("Pads_LayerLevel", layer => layer.LevelDecibels, (layer, value) => layer.LevelDecibels = value, 0.0, new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels),
            LayerKnob("Pads_LayerTune", layer => layer.TuneSemitones, (layer, value) => layer.TuneSemitones = value, 0.0, new MonoKnobScale(-24.0, 24.0, Step: 0.01), SemitonesFine),
            LayerKnob("Pads_LayerPan", layer => layer.Pan, (layer, value) => layer.Pan = value, 0.0, new MonoKnobScale(-1.0, 1.0, Step: 0.01), PanText),
            Needs(LayerKnob("Pads_VelocityLow", layer => layer.VelocityLow, (layer, value) => layer.VelocityLow = (int)Math.Round(value), 1.0, new MonoKnobScale(1.0, 127.0, Step: 1.0), Count, MonoControlLevel.Expert),
                ByVelocity, "Pads_ReasonNotByVelocity", "Pads_FixByVelocity", SetByVelocity),
            Needs(LayerKnob("Pads_VelocityHigh", layer => layer.VelocityHigh, (layer, value) => layer.VelocityHigh = (int)Math.Round(value), 127.0, new MonoKnobScale(1.0, 127.0, Step: 1.0), Count, MonoControlLevel.Expert),
                ByVelocity, "Pads_ReasonNotByVelocity", "Pads_FixByVelocity", SetByVelocity),
            Needs(LayerKnob("Pads_Stretch", layer => layer.StretchFactor, (layer, value) => layer.StretchFactor = value, 1.0, new MonoKnobScale(0.25, 4.0, true), value => (value * 100.0).ToString("0", Culture) + " %"),
                pad => !IsSynthLayer(pad), "Pads_ReasonSynthStretch"),
            Needs(LayerChoice("Pads_SynthKind", layer => (int)layer.SynthKind, (layer, value) => layer.SynthKind = (DrumSoundKind)value, EnumCount<DrumSoundKind>(),
                index => DrumKitPresets.SoundName((DrumSoundKind)index).ForCulture(Culture)), IsSynthLayer, "Pads_ReasonNotSynth", "Pads_FixAddSynthLayer", AddSynthLayer),
            Needs(LayerChoice("Pads_SynthStyle", layer => (int)layer.SynthStyle, (layer, value) => layer.SynthStyle = (DrumCircuitStyle)value, EnumCount<DrumCircuitStyle>(), EnumNames<DrumCircuitStyle>()),
                IsSynthLayer, "Pads_ReasonNotSynth", "Pads_FixAddSynthLayer", AddSynthLayer),
            Needs(LayerKnob("Pads_SynthTune", layer => layer.SynthTune, (layer, value) => layer.SynthTune = value, 0.0, new MonoKnobScale(-24.0, 24.0, Step: 0.1), SemitonesFine),
                IsSynthLayer, "Pads_ReasonNotSynth", "Pads_FixAddSynthLayer", AddSynthLayer),
            Needs(LayerKnob("Pads_SynthDecay", layer => layer.SynthDecay, (layer, value) => layer.SynthDecay = value, 1.0, new MonoKnobScale(0.2, 4.0, true), value => (value * 100.0).ToString("0", Culture) + " %"),
                IsSynthLayer, "Pads_ReasonNotSynth", "Pads_FixAddSynthLayer", AddSynthLayer),
            Needs(LayerKnob("Pads_SynthTone", layer => layer.SynthTone, (layer, value) => layer.SynthTone = value, 0.5, new MonoKnobScale(0.0, 1.0), Percent),
                IsSynthLayer, "Pads_ReasonNotSynth", "Pads_FixAddSynthLayer", AddSynthLayer),
        ]);
        return RequiresSound(section);
    }

    // Ein leeres Pad sperrt alle klingenden Module (Lösung: eine Synth-Ebene).
    private MonoSectionViewModel RequiresSound(MonoSectionViewModel section)
        => section.Requires(sound => ((PadSettings)sound).HasSound, "Pads_ReasonEmptyPad", "Pads_FixAddSynthLayer", sound => AddSynthLayer((PadSettings)sound));

    private MonoSectionViewModel BuildPitchSection() => RequiresSound(Section(_padEditor, "Pads_SectionPitch",
    [
        PadKnob("Pads_Pitch", pad => pad.TuneSemitones, (pad, value) => pad.TuneSemitones = Math.Round(value), new MonoKnobScale(-36.0, 36.0, Step: 1.0), Semitones)
            .ModulatedAs((int)PadModulationTarget.Pitch),
        PadKnob("Pads_Fine", pad => pad.FineCents, (pad, value) => pad.FineCents = value, new MonoKnobScale(-100.0, 100.0, Step: 1.0), Cents, MonoControlLevel.Expert),
    ]));

    private MonoSectionViewModel BuildFilterSection()
    {
        MonoSectionViewModel section = Section(_padEditor, "Pads_SectionFilter",
        [
            PadKnob("Pads_Cutoff", pad => pad.CutoffHz, (pad, value) => pad.CutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz).ModulatedAs((int)PadModulationTarget.Cutoff),
            PadKnob("Pads_Resonance", pad => pad.Resonance, (pad, value) => pad.Resonance = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PadModulationTarget.Resonance),
        ]);
        section.Requires(sound => ((PadSettings)sound).FilterType != PadFilterType.Off, "Pads_ReasonFilterOff", "Pads_FixFilterLowPass",
            sound => ((PadSettings)sound).FilterType = PadFilterType.LowPass);
        return RequiresSound(section);
    }

    private MonoSectionViewModel BuildCharacterSection() => RequiresSound(Section(_padEditor, "Pads_SectionCharacter",
    [
        PadKnob("Pads_Drive", pad => pad.Drive, (pad, value) => pad.Drive = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PadModulationTarget.Drive),
        PadKnob("Pads_BitDepth", pad => pad.BitDepth == 0 ? 16 : pad.BitDepth, (pad, value) => pad.BitDepth = value >= 16 ? 0 : (int)Math.Round(value), new MonoKnobScale(2.0, 16.0, Step: 1.0),
            value => value >= 16 ? Text("Pads_BitsOff") : Count(value) + " Bit"),
    ]));

    // Hüllkurve: Anstieg, Halten ↔ Haltepegel (ein Platz), Länge, Ausklingen.
    private MonoSectionViewModel BuildEnvelopeSection()
    {
        static bool HasEnvelope(PadSettings pad) => pad.EnvelopeMode != PadEnvelopeMode.Off;
        static void SetAhd(PadSettings pad) => pad.EnvelopeMode = PadEnvelopeMode.Ahd;
        MonoKnobViewModel hold = PadKnob("Pads_Hold", pad => pad.HoldMilliseconds, (pad, value) => pad.HoldMilliseconds = value, new MonoKnobScale(0.0, 2_000.0), Milliseconds);
        MonoKnobViewModel sustain = PadKnob("Pads_Sustain", pad => pad.SustainLevel, (pad, value) => pad.SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent);
        MonoSharedSlotViewModel holdOrSustain = Needs(new MonoSharedSlotViewModel(_padEditor, hold, sustain, sound => ((PadSettings)sound).EnvelopeMode == PadEnvelopeMode.Adsr),
            HasEnvelope, "Pads_ReasonEnvelopeOff", "Pads_FixEnvelopeAhd", SetAhd);
        return RequiresSound(Section(_padEditor, "Pads_SectionEnvelope",
        [
            Needs(PadKnob("Pads_Attack", pad => pad.AttackMilliseconds, (pad, value) => pad.AttackMilliseconds = value, new MonoKnobScale(0.1, 2_000.0, true), Milliseconds),
                HasEnvelope, "Pads_ReasonEnvelopeOff", "Pads_FixEnvelopeAhd", SetAhd),
            holdOrSustain,
            Needs(PadKnob("Pads_Decay", pad => pad.DecayMilliseconds, (pad, value) => pad.DecayMilliseconds = value, new MonoKnobScale(10.0, 10_000.0, true), Milliseconds)
                .ModulatedAs((int)PadModulationTarget.Length), HasEnvelope, "Pads_ReasonEnvelopeOff", "Pads_FixEnvelopeAhd", SetAhd),
            Needs(PadKnob("Pads_Release", pad => pad.ReleaseMilliseconds, (pad, value) => pad.ReleaseMilliseconds = value, new MonoKnobScale(1.0, 5_000.0, true), Milliseconds),
                pad => pad.PlayMode != PadPlayMode.OneShot, "Pads_ReasonOneShotRelease", "Pads_FixPlayGate", pad => pad.PlayMode = PadPlayMode.Gate),
        ]));
    }

    // Effekte: die zwei Plätze des Pads (Art); ihre Regler zeigt das Bild im Detailfeld.
    private MonoSectionViewModel BuildEffectsSection()
    {
        IReadOnlyList<string> kinds = PadsMixing.PadEffectKinds;
        MonoChoiceViewModel Slot(int slot) => PadChoice("Pads_Effect" + (slot + 1).ToString(CultureInfo.InvariantCulture),
            pad => slot < pad.Effects.Count ? kinds.ToList().IndexOf(pad.Effects[slot].Kind) + 1 : 0,
            (pad, value) =>
            {
                if (value == 0)
                {
                    if (slot < pad.Effects.Count)
                    {
                        pad.Effects.RemoveAt(slot);
                    }

                    return;
                }

                PadEffectSettings effect = PadsMixing.Effect(kinds[value - 1]);
                if (slot < pad.Effects.Count)
                {
                    pad.Effects[slot] = effect;
                }
                else
                {
                    pad.Effects.Add(effect);
                }
            }, kinds.Count + 1, index => index == 0 ? Text("Pads_EffectNone") : Dsp.Effects.EffectCatalog.Find(kinds[index - 1])?.Name.ForCulture(Culture) ?? kinds[index - 1]);
        return Section(_padEditor, "Pads_SectionEffects", [Slot(0), Needs(Slot(1), pad => pad.Effects.Count > 0, "Pads_ReasonFirstEffect")]);
    }

    // Ausgang: Pegel, Panorama, Ziel und Sends.
    private MonoSectionViewModel BuildOutputSection() => Section(_padEditor, "Pads_SectionOutput",
    [
        PadKnob("Pads_Level", pad => pad.LevelDecibels, (pad, value) => pad.LevelDecibels = value, new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels).ModulatedAs((int)PadModulationTarget.Level),
        PadKnob("Pads_Pan", pad => pad.Pan, (pad, value) => pad.Pan = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), PanText).ModulatedAs((int)PadModulationTarget.Pan),
        PadChoice("Pads_OutputBus", pad => pad.OutputBus, (pad, value) => pad.OutputBus = value, PadsParameters.BusCount + 1,
            index => index == 0 ? Text("Pads_OutputSum") : string.Format(Culture, Text("Pads_BusName"), index)),
        .. Enumerable.Range(0, PadsParameters.BusCount).Select(bus => (MonoControlViewModel)new MonoKnobViewModel(_padEditor, "Pads_Send" + (bus + 1).ToString(CultureInfo.InvariantCulture),
            sound => ((PadSettings)sound).Sends[bus], (sound, value) => ((PadSettings)sound).Sends[bus] = value, new MonoKnobScale(0.0, 1.0), Percent,
            MonoControlLevel.Standard, "Help_Pads_Send", null, null)),
    ]);

    // Köpfe der Detailfelder (nicht mitgesperrt: mit ihnen schaltet man das Modul ein).
    private List<MonoControlViewModel> BuildHeads() =>
    [
        PadChoice("Pads_LayerMode", pad => (int)pad.LayerMode, (pad, value) => pad.LayerMode = (PadLayerMode)value, EnumCount<PadLayerMode>(), EnumNames<PadLayerMode>()),
        PadChoice("Pads_FilterType", pad => (int)pad.FilterType, (pad, value) => pad.FilterType = (PadFilterType)value, EnumCount<PadFilterType>(), EnumNames<PadFilterType>()),
        PadChoice("Pads_EnvelopeMode", pad => (int)pad.EnvelopeMode, (pad, value) => pad.EnvelopeMode = (PadEnvelopeMode)value, EnumCount<PadEnvelopeMode>(), EnumNames<PadEnvelopeMode>()),
        PadToggle("Pads_Mute", pad => pad.IsMuted, (pad, value) => pad.IsMuted = value),
        PadToggle("Pads_Solo", pad => pad.IsSoloed, (pad, value) => pad.IsSoloed = value),
    ];

    // ---- Quellen der Leiste (Modulation des Pads) ----

    private static PadModulationSettings ModulationOf(PadSettings pad) => pad.Modulation ?? DefaultModulation;

    private static readonly PadModulationSettings DefaultModulation = new();

    private MonoKnobViewModel ModulationKnob(string labelKey, Func<PadModulationSettings, double> read, Action<PadModulationSettings, double> write, MonoKnobScale scale,
        Func<double, string> format, MonoControlLevel level = MonoControlLevel.Standard)
        => PadKnob(labelKey, pad => read(ModulationOf(pad)), (pad, value) => write(pad.EnsureModulation(), value), scale, format, level, mergeKey: "mod." + labelKey);

    private MonoSectionViewModel BuildVelocitySection() => Section(_padEditor, "Pads_SectionVelocity",
    [
        PadKnob("Pads_VelocityToLevel", pad => pad.VelocityToLevel, (pad, value) => pad.VelocityToLevel = value, new MonoKnobScale(0.0, 1.0), Percent),
        PadKnob("Pads_VelocityToFilter", pad => pad.VelocityToFilter, (pad, value) => pad.VelocityToFilter = value, new MonoKnobScale(0.0, 4.0, Step: 0.05), Octaves),
    ]);

    private MonoSectionViewModel BuildModEnvelopeSection() => Section(_padEditor, "Pads_SectionModEnvelope",
    [
        ModulationKnob("Pads_ModAttack", modulation => modulation.EnvelopeAttackMilliseconds, (modulation, value) => modulation.EnvelopeAttackMilliseconds = value,
            new MonoKnobScale(0.0, 2_000.0), Milliseconds),
        ModulationKnob("Pads_ModDecay", modulation => modulation.EnvelopeDecayMilliseconds, (modulation, value) => modulation.EnvelopeDecayMilliseconds = value,
            new MonoKnobScale(5.0, 5_000.0, true), Milliseconds),
        ModulationKnob("Pads_ModCurve", modulation => modulation.EnvelopeCurve, (modulation, value) => modulation.EnvelopeCurve = value, new MonoKnobScale(0.0, 1.0), Percent),
    ]);

    // LFO: Welle, Sync, Tempo ↔ Takt (ein Platz), Neustart, Phase, Einblenden.
    private MonoSectionViewModel BuildLfoSection()
    {
        MonoKnobViewModel rate = ModulationKnob("Pads_LfoRate", modulation => modulation.LfoRateHertz, (modulation, value) => modulation.LfoRateHertz = value,
            new MonoKnobScale(0.05, 40.0, true), value => value.ToString(value >= 10.0 ? "0.0" : "0.00", Culture) + " Hz");
        MonoChoiceViewModel division = PadChoice("Pads_LfoDivision", pad => Dsp.Effects.NoteDivisions.IndexOf(ModulationOf(pad).LfoDivisionBeats),
            (pad, value) => pad.EnsureModulation().LfoDivisionBeats = Dsp.Effects.NoteDivisions.BeatsAt(value), Dsp.Effects.NoteDivisions.All.Count,
            index => Dsp.Effects.NoteDivisions.All[index].Name.ForCulture(Culture));
        return Section(_padEditor, "Pads_SectionLfo",
        [
            PadChoice("Pads_LfoShape", pad => (int)ModulationOf(pad).LfoShape, (pad, value) => pad.EnsureModulation().LfoShape = (PadLfoShape)value, EnumCount<PadLfoShape>(), EnumNames<PadLfoShape>()),
            PadToggle("Pads_LfoSync", pad => ModulationOf(pad).LfoIsSynced, (pad, value) => pad.EnsureModulation().LfoIsSynced = value),
            new MonoSharedSlotViewModel(_padEditor, rate, division, sound => ModulationOf((PadSettings)sound).LfoIsSynced),
            PadToggle("Pads_LfoRetrigger", pad => ModulationOf(pad).LfoRetrigger, (pad, value) => pad.EnsureModulation().LfoRetrigger = value),
            ModulationKnob("Pads_LfoPhase", modulation => modulation.LfoPhase, (modulation, value) => modulation.LfoPhase = value, new MonoKnobScale(0.0, 1.0), value => (value * 360.0).ToString("0", Culture) + "°"),
            ModulationKnob("Pads_LfoDelay", modulation => modulation.LfoDelayMilliseconds, (modulation, value) => modulation.LfoDelayMilliseconds = value, new MonoKnobScale(0.0, 2_000.0), Milliseconds),
        ]);
    }

    // ---- Mischen ----

    private List<PadsChannelViewModel> BuildChannels() =>
    [
        .. Enumerable.Range(0, PadsParameters.PadCount).Select(pad =>
        {
            ChannelEditor editor = new(this, pad);
            List<MonoControlViewModel> controls =
            [
                new MonoKnobViewModel(editor, "Pads_Level", sound => ((PadSettings)sound).LevelDecibels, (sound, value) => ((PadSettings)sound).LevelDecibels = value,
                    new MonoKnobScale(-36.0, 12.0, Step: 0.1), Decibels, MonoControlLevel.Standard, null, null, null),
                new MonoKnobViewModel(editor, "Pads_Pan", sound => ((PadSettings)sound).Pan, (sound, value) => ((PadSettings)sound).Pan = value,
                    new MonoKnobScale(-1.0, 1.0, Step: 0.01), PanText, MonoControlLevel.Standard, null, null, null),
                new MonoChoiceViewModel(editor, "Pads_OutputBus", sound => ((PadSettings)sound).OutputBus, (sound, value) => ((PadSettings)sound).OutputBus = value,
                    PadsParameters.BusCount + 1, index => index == 0 ? Text("Pads_OutputSum") : string.Format(Culture, Text("Pads_BusName"), index), MonoControlLevel.Standard, null, null, null),
                .. Enumerable.Range(0, PadsParameters.BusCount).Select(bus => (MonoControlViewModel)new MonoKnobViewModel(editor, "Pads_Send" + (bus + 1).ToString(CultureInfo.InvariantCulture),
                    sound => ((PadSettings)sound).Sends[bus], (sound, value) => ((PadSettings)sound).Sends[bus] = value, new MonoKnobScale(0.0, 1.0), Percent,
                    MonoControlLevel.Standard, "Help_Pads_Send", null, null)),
            ];
            List<PadsEffectSlotViewModel> effects = [.. Enumerable.Range(0, PadSettings.MaximumEffects).Select(slot =>
                new PadsEffectSlotViewModel(this, "pad" + pad.ToString(CultureInfo.InvariantCulture) + ".fx" + slot.ToString(CultureInfo.InvariantCulture), kit => kit.Pads[pad].Effects, slot, PadsMixing.PadEffectKinds))];
            return new PadsChannelViewModel(this, pad, controls, effects);
        }),
    ];

    private List<PadsBusViewModel> BuildBuses() =>
    [
        .. Enumerable.Range(0, PadsParameters.BusCount).Select(bus =>
        {
            BusEditor editor = new(this, bus);
            List<MonoControlViewModel> controls =
            [
                new MonoKnobViewModel(editor, "Pads_Level", sound => ((PadsBusSettings)sound).LevelDecibels, (sound, value) => ((PadsBusSettings)sound).LevelDecibels = value,
                    new MonoKnobScale(-60.0, 12.0, Step: 0.1), Decibels, MonoControlLevel.Standard, "Help_Pads_BusLevel", null, null),
                new MonoKnobViewModel(editor, "Pads_Pan", sound => ((PadsBusSettings)sound).Pan, (sound, value) => ((PadsBusSettings)sound).Pan = value,
                    new MonoKnobScale(-1.0, 1.0, Step: 0.01), PanText, MonoControlLevel.Standard, "Help_Pads_BusPan", null, null),
                new MonoToggleViewModel(editor, "Pads_Mute", sound => ((PadsBusSettings)sound).IsMuted, (sound, value) => ((PadsBusSettings)sound).IsMuted = value,
                    MonoControlLevel.Standard, "Help_Pads_BusMute", null, null),
            ];
            List<PadsEffectSlotViewModel> effects = [.. Enumerable.Range(0, PadsBusSettings.MaximumEffects).Select(slot =>
                new PadsEffectSlotViewModel(this, "bus" + bus.ToString(CultureInfo.InvariantCulture) + ".fx" + slot.ToString(CultureInfo.InvariantCulture), kit => kit.Buses[bus].Effects, slot, PadsMixing.BusEffectKinds))];
            return new PadsBusViewModel(this, bus, controls, effects);
        }),
    ];

    // ---- Formatierung ----

    internal string Hertz(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString(value >= 10_000.0 ? "0.0" : "0.00", Culture) + " kHz"
        : value.ToString(value >= 100.0 ? "0" : "0.0", Culture) + " Hz";

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string LengthText(double value) => value >= NaturalLength * 0.98 ? Text("Pads_LengthNatural") : Milliseconds(value);

    internal string BrightnessText(double value) => value >= 19_500.0 ? Text("Pads_BrightnessOpen") : Hertz(value);

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Octaves(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " " + Text("Mono_UnitOctaves");

    internal string Semitones(double value) => value.ToString("+0;−0;0", Culture) + " " + Text("Mono_UnitSemitones");

    internal string SemitonesFine(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " " + Text("Mono_UnitSemitones");

    internal string Cents(double value) => value.ToString("+0;−0;0", Culture) + " ct";

    internal string Decibels(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " dB";

    internal string Count(double value) => value.ToString("0", Culture);

    internal string PanText(double value) => Math.Abs(value) < 0.005 ? "C" : (value < 0 ? "L " : "R ") + (Math.Abs(value) * 100.0).ToString("0", Culture);

    internal string EnumName<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Text("Pads_" + typeof(TEnum).Name + "_" + value.ToString());

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => EnumName((TEnum)Enum.ToObject(typeof(TEnum), index));

    internal static int EnumCount<TEnum>()
        where TEnum : struct, Enum
        => Enum.GetValues<TEnum>().Length;

    // Bearbeiter eines Pad-Kanals (Seite „Mischen“).
    private sealed class ChannelEditor(PadsEditorViewModel owner, int padIndex) : ISoundEditor
    {
        public object EditedSound => owner._kit.Pads[padIndex];

        public object ReferenceEditedSound => owner._referenceKit.Pads[padIndex];

        public bool IsExpert => owner.IsExpert;

        public string Text(string key) => owner.Text(key);

        public void ChangeSound(string mergeKey, Action<object> apply)
            => owner.ChangeKit("channel" + padIndex.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, kit => apply(kit.Pads[padIndex]));
    }

    // Bearbeiter eines Busses.
    private sealed class BusEditor(PadsEditorViewModel owner, int bus) : ISoundEditor
    {
        public object EditedSound => owner._kit.Buses[bus];

        public object ReferenceEditedSound => owner._referenceKit.Buses[bus];

        public bool IsExpert => owner.IsExpert;

        public string Text(string key) => owner.Text(key);

        public void ChangeSound(string mergeKey, Action<object> apply)
            => owner.ChangeKit("bus" + bus.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, kit => apply(kit.Buses[bus]));
    }
}
