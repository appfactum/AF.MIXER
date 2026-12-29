using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

// Kästen des Editors von AF Nebula: Regler, Auswahlen und Schalter je Modul, Modulation, Effekte und Klang-Einstellungen.
public sealed partial class NebulaEditorViewModel
{
    // ---- Bausteine ----
    internal MonoKnobViewModel Knob(string labelKey, Func<NebulaParameters, double> read, Action<NebulaParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<NebulaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((NebulaParameters)sound), (sound, value) => write((NebulaParameters)sound, value), scale, format, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((NebulaParameters)sound), mergeKey);

    internal MonoChoiceViewModel Choice(string labelKey, Func<NebulaParameters, int> read, Action<NebulaParameters, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<NebulaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((NebulaParameters)sound), (sound, value) => write((NebulaParameters)sound, value), count, name, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((NebulaParameters)sound), mergeKey);

    internal MonoToggleViewModel Toggle(string labelKey, Func<NebulaParameters, bool> read, Action<NebulaParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<NebulaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((NebulaParameters)sound), (sound, value) => write((NebulaParameters)sound, value), level, helpKey,
            isApplicable is null ? null : sound => isApplicable((NebulaParameters)sound), mergeKey);

    private MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<NebulaParameters, bool>? isApplicable = null, bool isWhole = false)
        => new(isWhole ? _whole : this, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((NebulaParameters)sound));

    private static TControl When<TControl>(TControl control, Func<NebulaParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<NebulaParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((NebulaParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((NebulaParameters)sound));

    private MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<NebulaParameters, bool> usesAlternative, bool isWhole = false)
        => new(isWhole ? _whole : this, primary, alternative, sound => usesAlternative((NebulaParameters)sound));

    private static NebulaModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => NebulaModSource.PadX,
        PadAxis.Y => NebulaModSource.PadY,
        _ => NebulaModSource.PadZ,
    };

    private string Division(int value) => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value);

    private static readonly int DivisionCount = Enum.GetValues<WaveSyncDivision>().Length;

    private MonoKnobViewModel _levelKnob = null!;
    private MonoKnobViewModel _positionKnob = null!;
    private MonoKnobViewModel _sizeKnob = null!;
    private MonoKnobViewModel _densityKnob = null!;

    // Die gewählte Wolke: Alle Regler der ersten fünf Karten gelten für sie.
    private NebulaCloudSettings selected(NebulaParameters sound) => sound.Clouds[_selectedCloud];

    // ---- Klang ----
    private List<MonoSectionViewModel> BuildSynthSections() =>
    [
        Section("Nebula_Recording",
        [
            _levelKnob = Knob("Nebula_Level", sound => selected(sound).Level, (sound, value) => selected(sound).Level = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Level", mergeKey: "cloud.level"),
            Knob("Nebula_Gain", sound => selected(sound).GainDecibels, (sound, value) => selected(sound).GainDecibels = value, new MonoKnobScale(-24.0, 24.0, Step: 0.1), Decibels, helpKey: "Help_Nebula_Gain", mergeKey: "cloud.gain"),
            Knob("Nebula_Begin", sound => selected(sound).Begin, (sound, value) => selected(sound).Begin = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Begin", mergeKey: "cloud.begin"),
            Knob("Nebula_End", sound => selected(sound).End, (sound, value) => selected(sound).End = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_End", mergeKey: "cloud.end"),
            When(Knob("Nebula_RootNote", sound => selected(sound).RootNote, (sound, value) => selected(sound).RootNote = Math.Round(value), new MonoKnobScale(-1.0, 127.0, Step: 1.0), rootName, helpKey: "Help_Nebula_RootNote", mergeKey: "cloud.root"),
                sound => selected(sound).Source != NebulaSourceKind.Live, "Nebula_ReasonLiveRoot"),
            Knob("Nebula_Pan", sound => selected(sound).Pan, (sound, value) => selected(sound).Pan = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_Pan", mergeKey: "cloud.pan"),
        ]),
        Section("Nebula_Place",
        [
            _positionKnob = Knob("Nebula_Position", sound => selected(sound).Position, (sound, value) => selected(sound).Position = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Position", mergeKey: "cloud.position"),
            Knob("Nebula_Scan", sound => selected(sound).Scan, (sound, value) => selected(sound).Scan = value, new MonoKnobScale(-2.0, 2.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_Scan", mergeKey: "cloud.scan").ModulatedAs((int)NebulaModDestination.Scan),
            Knob("Nebula_Spray", sound => selected(sound).Spray, (sound, value) => selected(sound).Spray = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Spray", mergeKey: "cloud.spray").ModulatedAs((int)NebulaModDestination.Spray),
            When(Knob("Nebula_Texture", sound => selected(sound).Texture, (sound, value) => selected(sound).Texture = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Texture", mergeKey: "cloud.texture").ModulatedAs((int)NebulaModDestination.Texture),
                sound => sound.Order == NebulaOrder.Timbre, "Nebula_ReasonOrderTime", "Nebula_FixOrderTimbre", sound => sound.Order = NebulaOrder.Timbre),
            Knob("Nebula_NoteOffset", sound => selected(sound).NoteOffset, (sound, value) => selected(sound).NoteOffset = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_NoteOffset", mergeKey: "cloud.noteOffset"),
            Knob("Nebula_KeyToPosition", sound => selected(sound).KeyToPosition, (sound, value) => selected(sound).KeyToPosition = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_KeyToPosition", mergeKey: "cloud.keyToPosition"),
            Knob("Nebula_VelocityToPosition", sound => selected(sound).VelocityToPosition, (sound, value) => selected(sound).VelocityToPosition = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_VelocityToPosition", mergeKey: "cloud.velocityToPosition"),
        ]),
        Section("Nebula_Grains",
        [
            _sizeKnob = Knob("Nebula_Size", sound => selected(sound).SizeMilliseconds, (sound, value) => selected(sound).SizeMilliseconds = value, new MonoKnobScale(NebulaCloudSettings.MinimumSize, NebulaCloudSettings.MaximumSize, true), Milliseconds, helpKey: "Help_Nebula_Size", mergeKey: "cloud.size"),
            Shared(
                _densityKnob = Knob("Nebula_Density", sound => selected(sound).Density, (sound, value) => selected(sound).Density = value, new MonoKnobScale(NebulaCloudSettings.MinimumDensity, NebulaCloudSettings.MaximumDensity, true), perSecond, helpKey: "Help_Nebula_Density", mergeKey: "cloud.density"),
                Choice("Nebula_Density", sound => (int)selected(sound).Division, (sound, value) => selected(sound).Division = (WaveSyncDivision)value, DivisionCount, Division, helpKey: "Help_Nebula_Division", mergeKey: "cloud.division"),
                sound => selected(sound).Flow == NebulaFlow.Beat),
            When(Knob("Nebula_Unrest", sound => selected(sound).Unrest, (sound, value) => selected(sound).Unrest = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Unrest", mergeKey: "cloud.unrest"),
                sound => selected(sound).Flow == NebulaFlow.Flowing, "Nebula_ReasonNotFlowing", "Nebula_FixFlowing", sound => selected(sound).Flow = NebulaFlow.Flowing),
            Knob("Nebula_Softness", sound => selected(sound).Softness, (sound, value) => selected(sound).Softness = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Softness", mergeKey: "cloud.softness").ModulatedAs((int)NebulaModDestination.Softness),
            Knob("Nebula_Tilt", sound => selected(sound).Tilt, (sound, value) => selected(sound).Tilt = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_Tilt", mergeKey: "cloud.tilt").ModulatedAs((int)NebulaModDestination.Tilt),
            Knob("Nebula_Chance", sound => selected(sound).Chance, (sound, value) => selected(sound).Chance = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Chance", mergeKey: "cloud.chance"),
        ]),
        Section("Nebula_Tuning",
        [
            Knob("Nebula_Pitch", sound => selected(sound).PitchSemitones, (sound, value) => selected(sound).PitchSemitones = Math.Round(value), new MonoKnobScale(-36.0, 36.0, Step: 1.0), Semitones, helpKey: "Help_Nebula_Pitch", mergeKey: "cloud.pitch").ModulatedAs((int)NebulaModDestination.Pitch),
            Knob("Nebula_Fine", sound => selected(sound).FineCents, (sound, value) => selected(sound).FineCents = Math.Round(value), new MonoKnobScale(-100.0, 100.0, Step: 1.0), Cents, helpKey: "Help_Nebula_Fine", mergeKey: "cloud.fine"),
            Knob("Nebula_KeyTracking", sound => selected(sound).KeyTracking, (sound, value) => selected(sound).KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_KeyTracking", mergeKey: "cloud.keyTracking"),
            When(Knob("Nebula_Tracking", sound => selected(sound).Tracking, (sound, value) => selected(sound).Tracking = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Tracking", mergeKey: "cloud.tracking"),
                sound => selected(sound).Tuning == NebulaTuning.Tuned, "Nebula_ReasonNotTuned", "Nebula_FixTuned", sound => selected(sound).Tuning = NebulaTuning.Tuned),
            When(Knob("Nebula_Formant", sound => selected(sound).Formant, (sound, value) => selected(sound).Formant = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Formant", mergeKey: "cloud.formant").ModulatedAs((int)NebulaModDestination.Formant),
                sound => selected(sound).Tuning == NebulaTuning.InPhase, "Nebula_ReasonNotInPhase", "Nebula_FixInPhase", sound => selected(sound).Tuning = NebulaTuning.InPhase),
            Knob("Nebula_Core", sound => selected(sound).Core, (sound, value) => selected(sound).Core = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Core", mergeKey: "cloud.core").ModulatedAs((int)NebulaModDestination.Core),
        ]),
        Section("Nebula_Scattering",
        [
            Knob("Nebula_IntervalChance", sound => selected(sound).IntervalChance, (sound, value) => selected(sound).IntervalChance = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_IntervalChance", mergeKey: "cloud.interval").ModulatedAs((int)NebulaModDestination.Interval),
            When(Knob("Nebula_DetuneCents", sound => selected(sound).DetuneCents, (sound, value) => selected(sound).DetuneCents = value, new MonoKnobScale(0.0, 100.0, Step: 0.5), Cents, helpKey: "Help_Nebula_DetuneCents", mergeKey: "cloud.detune").ModulatedAs((int)NebulaModDestination.Detune),
                sound => selected(sound).Tuning != NebulaTuning.InPhase, "Nebula_ReasonInPhase", "Nebula_FixTuned", sound => selected(sound).Tuning = NebulaTuning.Tuned),
            Knob("Nebula_Reverse", sound => selected(sound).Reverse, (sound, value) => selected(sound).Reverse = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Reverse", mergeKey: "cloud.reverse").ModulatedAs((int)NebulaModDestination.Reverse),
            Knob("Nebula_Spread", sound => selected(sound).Spread, (sound, value) => selected(sound).Spread = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Spread", mergeKey: "cloud.spread").ModulatedAs((int)NebulaModDestination.Spread),
            Knob("Nebula_LevelScatter", sound => selected(sound).LevelScatter, (sound, value) => selected(sound).LevelScatter = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_LevelScatter", mergeKey: "cloud.levelScatter"),
            Knob("Nebula_FilterScatter", sound => selected(sound).FilterScatter, (sound, value) => selected(sound).FilterScatter = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_FilterScatter", mergeKey: "cloud.filterScatter"),
        ]),
        Section("Mono_Filter",
        [
            Toggle("Wave_FxOn", sound => sound.Filter.IsEnabled, (sound, value) => sound.Filter.IsEnabled = value, mergeKey: "filter.on"),
            WhenFilter(Choice("Wave_FilterType", sound => (int)sound.Filter.Type, (sound, value) => sound.Filter.Type = (WaveFilterType)value, EnumCount<WaveFilterType>(),
                index => Text("Wave_WaveFilterType_" + (WaveFilterType)index), mergeKey: "filter.type")),
            WhenFilter(Knob("Mono_Cutoff", sound => sound.Filter.CutoffHz, (sound, value) => sound.Filter.CutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz).ModulatedAs((int)NebulaModDestination.Cutoff)),
            WhenFilter(Knob("Mono_Resonance", sound => sound.Filter.Resonance, (sound, value) => sound.Filter.Resonance = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)NebulaModDestination.Resonance)),
            WhenFilter(Knob("Mono_FilterDrive", sound => (sound.Filter.Drive - 1.0) / 7.0, (sound, value) => sound.Filter.Drive = 1.0 + (value * 7.0), new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)NebulaModDestination.FilterDrive)),
            WhenFilter(Knob("Mono_EnvelopeAmount", sound => sound.Filter.EnvelopeOctaves, (sound, value) => sound.Filter.EnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves, helpKey: "Help_Nebula_FilterEnvelope")),
            WhenFilter(Knob("Mono_KeyTracking", sound => sound.Filter.KeyTracking, (sound, value) => sound.Filter.KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent)),
            WhenFilter(Knob("Mono_VelocityToFilter", sound => sound.Filter.VelocityOctaves, (sound, value) => sound.Filter.VelocityOctaves = value, new MonoKnobScale(-4.0, 4.0, Step: 0.05), Octaves)),
            WhenFilter(Knob("Wave_FilterMorph", sound => sound.Filter.Morph, (sound, value) => sound.Filter.Morph = value, new MonoKnobScale(0.0, 3.0), morphName, helpKey: "Help_Nebula_FilterMorph", mergeKey: "filter.morph")),
            WhenFilter(Knob("Wave_FxMix", sound => sound.Filter.Mix, (sound, value) => sound.Filter.Mix = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "filter.mix")),
        ]),
        Section("Mono_AmplitudeEnvelope",
        [
            Knob("Mono_Attack", sound => sound.AmplitudeEnvelope.AttackMilliseconds, (sound, value) => sound.AmplitudeEnvelope.AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: "amp.attack"),
            Knob("Nebula_Hold", sound => sound.AmplitudeEnvelope.HoldMilliseconds, (sound, value) => sound.AmplitudeEnvelope.HoldMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: "amp.hold"),
            Knob("Mono_Decay", sound => sound.AmplitudeEnvelope.DecayMilliseconds, (sound, value) => sound.AmplitudeEnvelope.DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: "amp.decay"),
            Knob("Mono_Sustain", sound => sound.AmplitudeEnvelope.SustainLevel, (sound, value) => sound.AmplitudeEnvelope.SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "amp.sustain"),
            Knob("Mono_Release", sound => sound.AmplitudeEnvelope.ReleaseMilliseconds, (sound, value) => sound.AmplitudeEnvelope.ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, helpKey: "Help_Nebula_Release", mergeKey: "amp.release"),
            Knob("Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Voices",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value, 3, index => Text("Wave_PolyphonicPlayMode_" + (PolyphonicPlayMode)index), helpKey: "Help_Poly_PlayMode"),
            Choice("Nebula_VoiceCount", sound => Math.Max(0, NebulaParameters.VoiceCounts.ToList().IndexOf(sound.VoiceCount)), (sound, value) => sound.VoiceCount = NebulaParameters.VoiceCounts[value],
                NebulaParameters.VoiceCounts.Count, index => NebulaParameters.VoiceCounts[index].ToString(Culture), mergeKey: "voices.count"),
            Knob("Nebula_Unison", sound => sound.Unison, (sound, value) => sound.Unison = (int)value, new MonoKnobScale(1.0, NebulaParameters.MaximumUnison, Step: 1.0), Count, helpKey: "Help_Nebula_Unison"),
            When(Knob("Nebula_UnisonCents", sound => sound.UnisonCents, (sound, value) => sound.UnisonCents = value, new MonoKnobScale(0.0, 50.0, Step: 0.5), Cents, helpKey: "Help_Nebula_Unison"),
                sound => sound.Unison > 1, "Nebula_ReasonUnisonOff", "Nebula_FixUnisonOn", sound => sound.Unison = 2),
            Knob("Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Poly_Glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, helpKey: "Help_Poly_GlideLegato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
            When(Knob("Nebula_Scatter", sound => sound.Scatter, (sound, value) => sound.Scatter = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Scatter"),
                sound => sound.Unison > 1, "Nebula_ReasonUnisonOff", "Nebula_FixUnisonOn", sound => sound.Unison = 2),
            Knob("Nebula_GrainLimit", sound => sound.GrainLimit, (sound, value) => sound.GrainLimit = (int)value, new MonoKnobScale(NebulaParameters.MinimumGrainLimit, NebulaParameters.MaximumGrainLimit, Step: NebulaParameters.MinimumGrainLimit), Count, helpKey: "Help_Nebula_GrainLimit"),
        ]),
        Section("Mono_Output",
        [
            Knob("Mono_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)NebulaModDestination.Amplitude),
            Knob("Nebula_Width", sound => sound.Width, (sound, value) => sound.Width = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Nebula_Width"),
            Knob("Nebula_ScanOffset", sound => sound.ScanOffset, (sound, value) => sound.ScanOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_ScanOffset"),
            Knob("Nebula_SizeOffset", sound => sound.SizeOffset, (sound, value) => sound.SizeOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_SizeOffset"),
            Knob("Nebula_DensityOffset", sound => sound.DensityOffset, (sound, value) => sound.DensityOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_DensityOffset"),
            Knob("Nebula_Brightness", sound => sound.BrightnessOffset, (sound, value) => sound.BrightnessOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Nebula_Brightness"),
            Knob("Mono_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones),
        ]),
    ];

    private string morphName(double morph)
    {
        string[] names = ["Mono_MorphLowPass", "Mono_MorphBandPass", "Mono_MorphHighPass", "Mono_MorphNotch"];
        int nearest = Math.Clamp((int)Math.Round(morph), 0, names.Length - 1);
        return Math.Abs(morph - nearest) < 0.08 ? Text(names[nearest]) : morph.ToString("0.00", Culture);
    }

    private string perSecond(double value) => value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " /s";

    // Grundton: −1 = selbst erkannt, dann steht der gemessene Ton dahinter.
    private string rootName(double value)
    {
        if (value >= 0.0)
        {
            return noteName(value);
        }

        double found = selectedRecording()?.RootNote ?? double.NaN;
        return double.IsNaN(found) ? "–" : noteName(Math.Round(found)) + " ✓";
    }

    private string noteName(double value) => Editing.EditGrid.NoteName((int)Math.Round(value), Culture);

    private static TControl WhenFilter<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Filter.IsEnabled, "Nebula_ReasonFilterOff", "Nebula_FixFilterOn", sound => sound.Filter.IsEnabled = true);

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<NebulaParameters, EnvelopeSettings> select, string prefix, MonoControlViewModel? extra = null)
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

        controls.Add(Knob("Mono_Curve", sound => select(sound).Curve, (sound, value) => select(sound).Curve = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Poly_Curve", mergeKey: prefix + "curve"));
        return Section(titleKey, controls);
    }

    // ---- Modulation ----
    private List<MonoSectionViewModel> BuildModulationSections() =>
    [
        BuildEnvelope("Nebula_Envelope1", sound => sound.ModulationEnvelopes[0], "env1."),
        BuildEnvelope("Nebula_Envelope2", sound => sound.ModulationEnvelopes[1], "env2."),
        BuildLfo(0),
        BuildLfo(1),
        BuildLfo(2),
        Section("Wave_StepModulator",
        [
            Knob("Wave_StepLength", sound => sound.Steps.Length, (sound, value) => sound.Steps.Length = (int)value, new MonoKnobScale(1.0, 16.0, Step: 1.0), Count, mergeKey: "steps.length"),
            Choice("Wave_StepDivision", sound => (int)sound.Steps.Division, (sound, value) => sound.Steps.Division = (WaveSyncDivision)value, DivisionCount, Division, mergeKey: "steps.division"),
            Knob("Wave_StepGlide", sound => sound.Steps.Glides.Take(sound.Steps.Length).DefaultIfEmpty(0.0).Average(), (sound, value) => Array.Fill(sound.Steps.Glides, value), new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "steps.glide"),
            Toggle("Wave_StepPerVoice", sound => sound.Steps.IsPerVoice, (sound, value) => sound.Steps.IsPerVoice = value, mergeKey: "steps.perVoice"),
        ]),

        Section("Poly_VibratoSection",
        [
            Knob("Poly_Vibrato", sound => sound.ModWheelVibrato, (sound, value) => sound.ModWheelVibrato = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Macros",
        [
            .. Enumerable.Range(0, NebulaParameters.MacroCount).Select(index => (MonoControlViewModel)Knob("Poly_Macro" + (index + 1).ToString(CultureInfo.InvariantCulture),
                sound => sound.MacroValues[index], (sound, value) => sound.MacroValues[index] = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Poly_Macros",
                mergeKey: "macro" + index.ToString(CultureInfo.InvariantCulture), isWhole: true)),
        ], isWhole: true),
        Section("Wave_Mpe",
        [
            Toggle("Wave_Mpe", sound => sound.IsMpeEnabled, (sound, value) => sound.IsMpeEnabled = value, helpKey: "Help_Poly_Mpe", isWhole: true),
            When(Knob("Wave_MpeBendRange", sound => sound.MpePitchBendRange, (sound, value) => sound.MpePitchBendRange = value, new MonoKnobScale(0.0, 96.0, Step: 1.0), Semitones,
                helpKey: "Help_Poly_Mpe", isWhole: true), sound => sound.IsMpeEnabled, "Poly_ReasonMpeOff", "Poly_FixMpeOn", sound => sound.IsMpeEnabled = true),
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
        WaveLfoSettings Lfo(NebulaParameters sound) => sound.Lfos[index];
        return Section("Wave_Lfo" + (index + 1).ToString(CultureInfo.InvariantCulture),
        [
            Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                (int)WaveLfoShape.SmoothRandom + 1, value => Text("Wave_WaveLfoShape_" + (WaveLfoShape)value), mergeKey: prefix + "shape"),
            Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            Shared(
                Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 50.0, true), Hertz, mergeKey: prefix + "rate")
                    .ModulatedAs((int)NebulaModDestination.Lfo1Rate + index),
                Choice("Wave_LfoDivision", sound => (int)Lfo(sound).Division, (sound, value) => Lfo(sound).Division = (WaveSyncDivision)value, DivisionCount, Division, mergeKey: prefix + "division"),
                sound => Lfo(sound).IsTempoSynced),
            Knob("Wave_LfoDelay", sound => Lfo(sound).DelayMilliseconds, (sound, value) => Lfo(sound).DelayMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: prefix + "delay"),
            Knob("Wave_LfoFade", sound => Lfo(sound).FadeMilliseconds, (sound, value) => Lfo(sound).FadeMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: prefix + "fade"),
            Toggle("Wave_LfoPerVoice", sound => Lfo(sound).IsPerVoice, (sound, value) => Lfo(sound).IsPerVoice = value, mergeKey: prefix + "perVoice"),
            When(Toggle("Wave_LfoRetrigger", sound => Lfo(sound).IsRetriggered, (sound, value) => Lfo(sound).IsRetriggered = value, MonoControlLevel.Expert,
                mergeKey: prefix + "retrigger"), sound => Lfo(sound).IsPerVoice, "Poly_ReasonLfoNotPerVoice", "Poly_FixLfoPerVoice", sound => Lfo(sound).IsPerVoice = true),
        ]);
    }

    private MonoPadAssignmentViewModel CreatePadAssignment(int assignmentIndex)
    {
        PadAxis axis = (PadAxis)(assignmentIndex / 3);
        int place = assignmentIndex % 3;
        string prefix = "pad" + assignmentIndex.ToString(CultureInfo.InvariantCulture) + ".";
        NebulaModSource source = PadSource(axis);
        int PadSlot(NebulaParameters sound)
        {
            int found = 0;
            for (int slot = 0; slot < sound.Matrix.Length; slot++)
            {
                if (sound.Matrix[slot].Source == source && sound.Matrix[slot].Destination != NebulaModDestination.None)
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
                NebulaModDestination chosen = (NebulaModDestination)value;
                if (chosen == NebulaModDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.Matrix[slot] = new NebulaModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.Matrix, candidate => candidate.Source == NebulaModSource.None && candidate.Destination == NebulaModDestination.None);
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.Matrix[slot] = new NebulaModulationSlot { Source = source, Amount = 1.0 };
                }

                sound.Matrix[slot].Destination = chosen;
                if (sound.Matrix[slot].Amount == 0.0)
                {
                    sound.Matrix[slot].Amount = 1.0;
                }
            },
            EnumCount<NebulaModDestination>(), EnumNames<NebulaModDestination>(), helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "destination", isWhole: true);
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
    private static TControl WhenDrive<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Effects.Drive.IsEnabled, "Wave_ReasonDriveOff", "Wave_FixDriveOn", sound => sound.Effects.Drive.IsEnabled = true);

    private static TControl WhenChorus<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Effects.Chorus.IsEnabled, "Wave_ReasonChorusOff", "Wave_FixChorusOn", sound => sound.Effects.Chorus.IsEnabled = true);

    private static TControl WhenDelay<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Effects.Delay.IsEnabled, "Poly_ReasonDelayOff", "Poly_FixDelayOn", sound => sound.Effects.Delay.IsEnabled = true);

    private static TControl WhenReverb<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Effects.Reverb.IsEnabled, "Poly_ReasonReverbOff", "Poly_FixReverbOn", sound => sound.Effects.Reverb.IsEnabled = true);

    private List<MonoSectionViewModel> BuildEffectSections() =>
    [
        Section("Wave_FxDrive",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Drive.IsEnabled, (sound, value) => sound.Effects.Drive.IsEnabled = value, helpKey: "Help_Wave_FxDrive", mergeKey: "fx.drive.on"),
            WhenDrive(Choice("Wave_DriveType", sound => (int)sound.Effects.Drive.Type, (sound, value) => sound.Effects.Drive.Type = (WaveDriveType)value,
                EnumCount<WaveDriveType>(), index => Text("Wave_WaveDriveType_" + (WaveDriveType)index), mergeKey: "fx.drive.type")),
            WhenDrive(Knob("Wave_DriveAmount", sound => sound.Effects.Drive.Amount, (sound, value) => sound.Effects.Drive.Amount = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.drive.amount").ModulatedAs((int)NebulaModDestination.FxDrive)),
            WhenDrive(Knob("Wave_DriveTone", sound => sound.Effects.Drive.Tone, (sound, value) => sound.Effects.Drive.Tone = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent,
                mergeKey: "fx.drive.tone")),
            WhenDrive(Knob("Wave_FxMix", sound => sound.Effects.Drive.Mix, (sound, value) => sound.Effects.Drive.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.drive.mix")),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Drive(((NebulaParameters)sound).Effects.Drive, Culture)),
        Section("Wave_FxChorus",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Chorus.IsEnabled, (sound, value) => sound.Effects.Chorus.IsEnabled = value, helpKey: "Help_Wave_FxChorus", mergeKey: "fx.chorus.on"),
            WhenChorus(Knob("Wave_ChorusRate", sound => sound.Effects.Chorus.RateHz, (sound, value) => sound.Effects.Chorus.RateHz = value, new MonoKnobScale(0.05, 8.0, true), Hertz,
                mergeKey: "fx.chorus.rate")),
            WhenChorus(Knob("Wave_ChorusDepth", sound => sound.Effects.Chorus.Depth, (sound, value) => sound.Effects.Chorus.Depth = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.chorus.depth")),
            WhenChorus(Knob("Wave_ChorusFeedback", sound => sound.Effects.Chorus.Feedback, (sound, value) => sound.Effects.Chorus.Feedback = value, new MonoKnobScale(-0.9, 0.9, Step: 0.01), SignedPercent,
                mergeKey: "fx.chorus.feedback")),
            WhenChorus(Knob("Wave_FxMix", sound => sound.Effects.Chorus.Mix, (sound, value) => sound.Effects.Chorus.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.chorus.mix").ModulatedAs((int)NebulaModDestination.FxChorus)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((NebulaParameters)sound).Effects.Chorus, Culture)),
        Section("Wave_FxDelay",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Delay.IsEnabled, (sound, value) => sound.Effects.Delay.IsEnabled = value, helpKey: "Help_Wave_FxDelay", mergeKey: "fx.delay.on"),
            WhenDelay(Toggle("Wave_DelaySync", sound => sound.Effects.Delay.IsTempoSynced, (sound, value) => sound.Effects.Delay.IsTempoSynced = value, mergeKey: "fx.delay.sync")),

            // Zeit und Takt teilen sich einen Platz: mit Sync zählt der Takt.
            WhenDelay(Shared(
                Knob("Wave_DelayTime", sound => sound.Effects.Delay.TimeMilliseconds, (sound, value) => sound.Effects.Delay.TimeMilliseconds = value, new MonoKnobScale(1.0, 2_000.0, true), Milliseconds,
                    mergeKey: "fx.delay.time"),
                Choice("Wave_DelayDivision", sound => (int)sound.Effects.Delay.Division, (sound, value) => sound.Effects.Delay.Division = (WaveSyncDivision)value,
                    DivisionCount, Division, mergeKey: "fx.delay.division"),
                sound => sound.Effects.Delay.IsTempoSynced)),
            WhenDelay(Knob("Wave_DelayFeedback", sound => sound.Effects.Delay.Feedback, (sound, value) => sound.Effects.Delay.Feedback = value, new MonoKnobScale(0.0, 0.95), Percent,
                mergeKey: "fx.delay.feedback")),
            WhenDelay(Toggle("Wave_DelayPingPong", sound => sound.Effects.Delay.IsPingPong, (sound, value) => sound.Effects.Delay.IsPingPong = value, mergeKey: "fx.delay.pingPong")),
            WhenDelay(Knob("Wave_DelayHighCut", sound => sound.Effects.Delay.HighCutHz, (sound, value) => sound.Effects.Delay.HighCutHz = value, new MonoKnobScale(1_000.0, 20_000.0, true), Hertz,
                mergeKey: "fx.delay.highCut")),
            WhenDelay(Knob("Wave_FxMix", sound => sound.Effects.Delay.Mix, (sound, value) => sound.Effects.Delay.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.delay.mix").ModulatedAs((int)NebulaModDestination.FxDelay)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Delay(((NebulaParameters)sound).Effects.Delay, Culture)),
        Section("Wave_FxReverb",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Reverb.IsEnabled, (sound, value) => sound.Effects.Reverb.IsEnabled = value, helpKey: "Help_Wave_FxReverb", mergeKey: "fx.reverb.on"),
            WhenReverb(Knob("Wave_ReverbSize", sound => sound.Effects.Reverb.Size, (sound, value) => sound.Effects.Reverb.Size = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.reverb.size")),
            WhenReverb(Knob("Wave_ReverbDecay", sound => sound.Effects.Reverb.DecaySeconds, (sound, value) => sound.Effects.Reverb.DecaySeconds = value, new MonoKnobScale(0.2, 15.0, true), Seconds,
                mergeKey: "fx.reverb.decay")),
            WhenReverb(Knob("Wave_ReverbDamping", sound => sound.Effects.Reverb.Damping, (sound, value) => sound.Effects.Reverb.Damping = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.reverb.damping")),
            WhenReverb(Knob("Wave_ReverbPreDelay", sound => sound.Effects.Reverb.PreDelayMilliseconds, (sound, value) => sound.Effects.Reverb.PreDelayMilliseconds = value,
                new MonoKnobScale(0.0, 200.0, Step: 1.0), Milliseconds, mergeKey: "fx.reverb.preDelay")),
            WhenReverb(Knob("Wave_ReverbLowCut", sound => sound.Effects.Reverb.LowCutHz, (sound, value) => sound.Effects.Reverb.LowCutHz = value, new MonoKnobScale(20.0, 1_000.0, true), Hertz,
                mergeKey: "fx.reverb.lowCut")),
            WhenReverb(Knob("Wave_FxMix", sound => sound.Effects.Reverb.Mix, (sound, value) => sound.Effects.Reverb.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.reverb.mix").ModulatedAs((int)NebulaModDestination.FxReverb)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((NebulaParameters)sound).Effects.Reverb, Culture)),
    ];

    // ---- Klänge: nichts Eigenes, die Stimmen stehen auf ihrer Karte ----
    private static List<MonoSectionViewModel> BuildSoundSections() => [];
}
