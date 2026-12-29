using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

// Kästen des Editors von AF Vector: Regler, Auswahlen und Schalter je Modul, Modulation, Effekte und Klang-Einstellungen.
public sealed partial class VectorEditorViewModel
{
    // ---- Bausteine ----
    internal MonoKnobViewModel Knob(string labelKey, Func<VectorParameters, double> read, Action<VectorParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<VectorParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((VectorParameters)sound), (sound, value) => write((VectorParameters)sound, value), scale, format, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((VectorParameters)sound), mergeKey);

    internal MonoChoiceViewModel Choice(string labelKey, Func<VectorParameters, int> read, Action<VectorParameters, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<VectorParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((VectorParameters)sound), (sound, value) => write((VectorParameters)sound, value), count, name, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((VectorParameters)sound), mergeKey);

    internal MonoToggleViewModel Toggle(string labelKey, Func<VectorParameters, bool> read, Action<VectorParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<VectorParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((VectorParameters)sound), (sound, value) => write((VectorParameters)sound, value), level, helpKey,
            isApplicable is null ? null : sound => isApplicable((VectorParameters)sound), mergeKey);

    private MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<VectorParameters, bool>? isApplicable = null, bool isWhole = false)
        => new(isWhole ? _whole : this, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((VectorParameters)sound));

    private static TControl When<TControl>(TControl control, Func<VectorParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<VectorParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((VectorParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((VectorParameters)sound));

    private MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<VectorParameters, bool> usesAlternative, bool isWhole = false)
        => new(isWhole ? _whole : this, primary, alternative, sound => usesAlternative((VectorParameters)sound));

    private static VectorModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => VectorModSource.PadX,
        PadAxis.Y => VectorModSource.PadY,
        _ => VectorModSource.PadZ,
    };

    private string Division(int value) => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value);

    private static readonly int DivisionCount = Enum.GetValues<WaveSyncDivision>().Length;

    private static readonly double[] s_barChoices = [0.25, 0.5, 1.0, 2.0, 4.0, 8.0, 16.0];

    private MonoKnobViewModel _positionKnob = null!;
    private MonoKnobViewModel _levelKnob = null!;

    // Die gewählte Quelle: Alle Regler der Karten „Quelle“ und „Wellenfolge“ gelten für sie.
    private VectorSourceSettings selected(VectorParameters sound) => sound.Sources[_selectedSource];

    // ---- Klang ----
    private List<MonoSectionViewModel> BuildSynthSections() =>
    [
        Section("Vector_Source",
        [
            _positionKnob = Knob("Vector_Position", sound => selected(sound).Position, (sound, value) => selected(sound).Position = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Position", mergeKey: "source.position"),
            _levelKnob = Knob("Vector_Level", sound => selected(sound).Level, (sound, value) => selected(sound).Level = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Level", mergeKey: "source.level"),
            Knob("Vector_Reach", sound => selected(sound).Reach, (sound, value) => selected(sound).Reach = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Reach", mergeKey: "source.reach"),
            Knob("Vector_Pitch", sound => selected(sound).PitchSemitones, (sound, value) => selected(sound).PitchSemitones = Math.Round(value), new MonoKnobScale(-36.0, 36.0, Step: 1.0), Semitones, helpKey: "Help_Vector_Pitch", mergeKey: "source.pitch"),
            Knob("Vector_Fine", sound => selected(sound).FineCents, (sound, value) => selected(sound).FineCents = Math.Round(value), new MonoKnobScale(-100.0, 100.0, Step: 1.0), Cents, helpKey: "Help_Vector_Fine", mergeKey: "source.fine"),
            Knob("Vector_FilterOffset", sound => selected(sound).FilterOffset, (sound, value) => selected(sound).FilterOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Vector_FilterOffset", mergeKey: "source.filter"),
            Knob("Vector_Space", sound => selected(sound).Space, (sound, value) => selected(sound).Space = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Space", mergeKey: "source.space")
                .ModulatedAs((int)VectorModDestination.Space),
            Knob("Vector_Pan", sound => selected(sound).Pan, (sound, value) => selected(sound).Pan = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Vector_Pan", mergeKey: "source.pan"),
            Knob("Vector_VelocityToLevel", sound => selected(sound).VelocityToLevel, (sound, value) => selected(sound).VelocityToLevel = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_VelocityToLevel", mergeKey: "source.velocity"),

            // Phase und Grundton teilen sich einen Platz: Eine Aufnahme hat keine Phase, aber einen Grundton.
            Shared(
                Knob("Vector_Phase", sound => selected(sound).Phase, (sound, value) => selected(sound).Phase = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Phase", mergeKey: "source.phase"),
                Knob("Vector_RootNote", sound => selected(sound).RootNote, (sound, value) => selected(sound).RootNote = (int)Math.Round(value), new MonoKnobScale(0.0, 127.0, Step: 1.0), noteName, helpKey: "Help_Vector_RootNote", mergeKey: "source.root"),
                sound => selected(sound).Kind == VectorSourceKind.Recording),
        ]),
        Section("Vector_Sequence",
        [
            WhenSequence(Choice("Vector_StepDivision", sound => (int)selected(sound).Sequence.Division, (sound, value) => selected(sound).Sequence.Division = (WaveSyncDivision)value, DivisionCount, Division, helpKey: "Help_Vector_StepDivision", mergeKey: "sequence.division")),
            WhenSequence(Knob("Vector_StepCount", sound => selected(sound).Sequence.Length, (sound, value) => selected(sound).Sequence.Length = (int)Math.Round(value), new MonoKnobScale(2.0, VectorSequenceSettings.MaximumSteps, Step: 1.0), Count, helpKey: "Help_Vector_StepCount", mergeKey: "sequence.length")),
            WhenSequence(Choice("Vector_StepContent", sound => (int)selected(sound).Sequence.Content, (sound, value) => selected(sound).Sequence.Content = (VectorSequenceContent)value, EnumCount<VectorSequenceContent>(), EnumNames<VectorSequenceContent>(), helpKey: "Help_Vector_StepContent", mergeKey: "sequence.content")),
            WhenSequence(Knob("Vector_Crossfade", sound => selected(sound).Sequence.Crossfade, (sound, value) => selected(sound).Sequence.Crossfade = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Crossfade", mergeKey: "sequence.crossfade")),
            WhenSequence(Knob("Vector_Chance", sound => selected(sound).Sequence.Chance, (sound, value) => selected(sound).Sequence.Chance = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Chance", mergeKey: "sequence.chance")),
            WhenSequence(Knob("Vector_Swing", sound => selected(sound).Sequence.Swing, (sound, value) => selected(sound).Sequence.Swing = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Swing", mergeKey: "sequence.swing")),
        ]),
        Section("Vector_Map",
        [
            Knob("Vector_CenterX", sound => sound.CenterX, (sound, value) => sound.CenterX = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Center", mergeKey: "map.x").ModulatedAs((int)VectorModDestination.PlaceX),
            Knob("Vector_CenterY", sound => sound.CenterY, (sound, value) => sound.CenterY = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Center", mergeKey: "map.y").ModulatedAs((int)VectorModDestination.PlaceY),
            Knob("Vector_Sharpness", sound => sound.Sharpness, (sound, value) => sound.Sharpness = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Sharpness").ModulatedAs((int)VectorModDestination.Sharpness),
            Knob("Vector_Depth", sound => sound.Depth, (sound, value) => sound.Depth = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Depth").ModulatedAs((int)VectorModDestination.Depth),
            Knob("Vector_KeyToX", sound => sound.KeyToX, (sound, value) => sound.KeyToX = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Vector_KeyToX"),
            Knob("Vector_VelocityToY", sound => sound.VelocityToY, (sound, value) => sound.VelocityToY = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Vector_VelocityToY"),
        ]),
        Section("Vector_Path",
        [
            WhenPath(Shared(
                Knob("Vector_Duration", sound => sound.Path.DurationSeconds, (sound, value) => sound.Path.DurationSeconds = value, new MonoKnobScale(0.1, 60.0, true), Seconds, helpKey: "Help_Vector_Duration", mergeKey: "path.seconds").ModulatedAs((int)VectorModDestination.PathSpeed),
                Choice("Vector_Duration", sound => nearestBars(sound.Path.DurationBars), (sound, value) => sound.Path.DurationBars = s_barChoices[value], s_barChoices.Length, barsText, helpKey: "Help_Vector_Duration", mergeKey: "path.bars"),
                sound => sound.Path.IsTempoSynced)),
            WhenPath(Toggle("Vector_PathSync", sound => sound.Path.IsTempoSynced, (sound, value) => sound.Path.IsTempoSynced = value, helpKey: "Help_Vector_PathSync", mergeKey: "path.sync")),
            WhenPath(Choice("Vector_PathEnd", sound => (int)sound.Path.End, (sound, value) => sound.Path.End = (VectorPathEnd)value, EnumCount<VectorPathEnd>(), EnumNames<VectorPathEnd>(), helpKey: "Help_Vector_PathEnd", mergeKey: "path.end")),
            When(WhenPath(Knob("Vector_LoopStart", sound => sound.Path.LoopStart + 1, (sound, value) => sound.Path.LoopStart = (int)Math.Round(value) - 1, new MonoKnobScale(1.0, 16.0, Step: 1.0), Count, helpKey: "Help_Vector_LoopStart", mergeKey: "path.loop")),
                sound => sound.Path.End == VectorPathEnd.Loop, "Vector_ReasonNoLoop", "Vector_FixLoop", sound => sound.Path.End = VectorPathEnd.Loop),
            WhenPath(Knob("Vector_Smoothness", sound => sound.Path.Smoothness, (sound, value) => sound.Path.Smoothness = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Smoothness", mergeKey: "path.smooth")),
            When(WhenPath(Knob("Vector_Spread", sound => sound.Path.Spread, (sound, value) => sound.Path.Spread = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Spread", mergeKey: "path.spread")),
                sound => sound.Path.Scope == VectorPathScope.Note, "Vector_ReasonSharedPath", "Vector_FixPerNote", sound => sound.Path.Scope = VectorPathScope.Note),
            WhenPath(Choice("Vector_TimeGrid", sound => (int)sound.Path.TimeGrid, (sound, value) => sound.Path.TimeGrid = (VectorTimeGrid)value, EnumCount<VectorTimeGrid>(), EnumNames<VectorTimeGrid>(), helpKey: "Help_Vector_TimeGrid", mergeKey: "path.grid")),
            Toggle("Vector_Snap", sound => sound.Path.SnapsToSources, (sound, value) => sound.Path.SnapsToSources = value, helpKey: "Help_Vector_Snap", mergeKey: "path.snap"),
        ]),
        Section("Vector_Orbit",
        [
            Knob("Vector_OrbitSize", sound => sound.Orbit.Size, (sound, value) => sound.Orbit.Size = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_OrbitSize", mergeKey: "orbit.size").ModulatedAs((int)VectorModDestination.OrbitSize),
            WhenOrbit(Knob("Vector_OrbitRate", sound => sound.Orbit.RateHz, (sound, value) => sound.Orbit.RateHz = value, new MonoKnobScale(0.02, 20.0, true), Hertz, helpKey: "Help_Vector_OrbitRate", mergeKey: "orbit.rate").ModulatedAs((int)VectorModDestination.OrbitSpeed)),
            WhenOrbit(Knob("Vector_Oval", sound => sound.Orbit.Oval, (sound, value) => sound.Orbit.Oval = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Oval", mergeKey: "orbit.oval")),
            WhenOrbit(Knob("Vector_Rotation", sound => sound.Orbit.Rotation, (sound, value) => sound.Orbit.Rotation = value, new MonoKnobScale(0.0, 1.0), value => Math.Round(value * 360.0).ToString("0", Culture) + "°", helpKey: "Help_Vector_Rotation", mergeKey: "orbit.rotation")),
        ]),
        Section("Mono_Filter",
        [
            Toggle("Wave_FxOn", sound => sound.Filter.IsEnabled, (sound, value) => sound.Filter.IsEnabled = value, mergeKey: "filter.on"),
            WhenFilter(Choice("Wave_FilterType", sound => (int)sound.Filter.Type, (sound, value) => sound.Filter.Type = (WaveFilterType)value, EnumCount<WaveFilterType>(),
                index => Text("Wave_WaveFilterType_" + (WaveFilterType)index), mergeKey: "filter.type")),
            WhenFilter(Knob("Mono_Cutoff", sound => sound.Filter.CutoffHz, (sound, value) => sound.Filter.CutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz).ModulatedAs((int)VectorModDestination.Cutoff)),
            WhenFilter(Knob("Mono_Resonance", sound => sound.Filter.Resonance, (sound, value) => sound.Filter.Resonance = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)VectorModDestination.Resonance)),
            WhenFilter(Knob("Mono_FilterDrive", sound => (sound.Filter.Drive - 1.0) / 7.0, (sound, value) => sound.Filter.Drive = 1.0 + (value * 7.0), new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)VectorModDestination.FilterDrive)),
            WhenFilter(Knob("Mono_EnvelopeAmount", sound => sound.Filter.EnvelopeOctaves, (sound, value) => sound.Filter.EnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves, helpKey: "Help_Vector_FilterEnvelope")),
            WhenFilter(Knob("Mono_KeyTracking", sound => sound.Filter.KeyTracking, (sound, value) => sound.Filter.KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent)),
            WhenFilter(Knob("Mono_VelocityToFilter", sound => sound.Filter.VelocityOctaves, (sound, value) => sound.Filter.VelocityOctaves = value, new MonoKnobScale(-4.0, 4.0, Step: 0.05), Octaves)),
            WhenFilter(Knob("Wave_FilterMorph", sound => sound.Filter.Morph, (sound, value) => sound.Filter.Morph = value, new MonoKnobScale(0.0, 3.0), morphName, helpKey: "Help_Vector_FilterMorph", mergeKey: "filter.morph")),
            WhenFilter(Knob("Wave_FxMix", sound => sound.Filter.Mix, (sound, value) => sound.Filter.Mix = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "filter.mix")),
        ]),
        Section("Mono_AmplitudeEnvelope",
        [
            Knob("Mono_Attack", sound => sound.AmplitudeEnvelope.AttackMilliseconds, (sound, value) => sound.AmplitudeEnvelope.AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: "amp.attack"),
            Knob("Vector_Hold", sound => sound.AmplitudeEnvelope.HoldMilliseconds, (sound, value) => sound.AmplitudeEnvelope.HoldMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: "amp.hold"),
            Knob("Mono_Decay", sound => sound.AmplitudeEnvelope.DecayMilliseconds, (sound, value) => sound.AmplitudeEnvelope.DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: "amp.decay"),
            Knob("Mono_Sustain", sound => sound.AmplitudeEnvelope.SustainLevel, (sound, value) => sound.AmplitudeEnvelope.SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "amp.sustain"),
            Knob("Mono_Release", sound => sound.AmplitudeEnvelope.ReleaseMilliseconds, (sound, value) => sound.AmplitudeEnvelope.ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, helpKey: "Help_Vector_Release", mergeKey: "amp.release"),
            Knob("Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Voices",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value, 3, index => Text("Wave_PolyphonicPlayMode_" + (PolyphonicPlayMode)index), helpKey: "Help_Poly_PlayMode"),
            Choice("Vector_VoiceCount", sound => Math.Max(0, VectorParameters.VoiceCounts.ToList().IndexOf(sound.VoiceCount)), (sound, value) => sound.VoiceCount = VectorParameters.VoiceCounts[value],
                VectorParameters.VoiceCounts.Count, index => VectorParameters.VoiceCounts[index].ToString(Culture), mergeKey: "voices.count"),
            Knob("Vector_Unison", sound => sound.Unison, (sound, value) => sound.Unison = (int)value, new MonoKnobScale(1.0, VectorParameters.MaximumUnison, Step: 1.0), Count, helpKey: "Help_Vector_Unison"),
            When(Knob("Vector_UnisonCents", sound => sound.UnisonCents, (sound, value) => sound.UnisonCents = value, new MonoKnobScale(0.0, 50.0, Step: 0.5), Cents, helpKey: "Help_Vector_Unison"),
                sound => sound.Unison > 1, "Vector_ReasonUnisonOff", "Vector_FixUnisonOn", sound => sound.Unison = 2),
            Knob("Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Poly_Glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, helpKey: "Help_Poly_GlideLegato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
            When(Knob("Vector_Scatter", sound => sound.Scatter, (sound, value) => sound.Scatter = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Scatter"),
                sound => sound.Unison > 1, "Vector_ReasonUnisonOff", "Vector_FixUnisonOn", sound => sound.Unison = 2),
            Knob("Vector_Drift", sound => sound.Drift, (sound, value) => sound.Drift = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Drift"),
        ]),
        Section("Mono_Output",
        [
            Knob("Mono_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)VectorModDestination.Amplitude),
            Knob("Vector_Width", sound => sound.Width, (sound, value) => sound.Width = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Vector_Width"),
            Knob("Vector_Tempo", sound => sound.SpeedOffset, (sound, value) => sound.SpeedOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Vector_Tempo"),
            Knob("Vector_Brightness", sound => sound.BrightnessOffset, (sound, value) => sound.BrightnessOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Vector_Brightness"),
            Knob("Mono_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones),
        ]),
    ];

    private TControl WhenSequence<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => selected(sound).Sequence.Mode != VectorSequenceMode.Off, "Vector_ReasonSequenceOff", "Vector_FixSequenceOn", sound => selected(sound).Sequence.Mode = VectorSequenceMode.Forward);

    private static TControl WhenPath<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Path.Shape != VectorPathShape.Still, "Vector_ReasonPathStill", "Vector_FixPathOn", sound => sound.Path.Shape = VectorPathShape.Eight);

    private static TControl WhenOrbit<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Orbit.Size > 0.0, "Vector_ReasonOrbitOff", "Vector_FixOrbitOn", sound => sound.Orbit.Size = 0.3);

    private string morphName(double morph)
    {
        string[] names = ["Mono_MorphLowPass", "Mono_MorphBandPass", "Mono_MorphHighPass", "Mono_MorphNotch"];
        int nearest = Math.Clamp((int)Math.Round(morph), 0, names.Length - 1);
        return Math.Abs(morph - nearest) < 0.08 ? Text(names[nearest]) : morph.ToString("0.00", Culture);
    }

    private static int nearestBars(double bars)
    {
        int nearest = 0;
        for (int index = 1; index < s_barChoices.Length; index++)
        {
            nearest = Math.Abs(s_barChoices[index] - bars) < Math.Abs(s_barChoices[nearest] - bars) ? index : nearest;
        }

        return nearest;
    }

    private string barsText(int index) => s_barChoices[index] switch
    {
        0.25 => "¼ " + Text("Vector_Bar"),
        0.5 => "½ " + Text("Vector_Bar"),
        1.0 => "1 " + Text("Vector_Bar"),
        double bars => bars.ToString("0", Culture) + " " + Text("Vector_Bars"),
    };

    private string noteName(double value) => Editing.EditGrid.NoteName((int)Math.Round(value), Culture);

    private static TControl WhenFilter<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Filter.IsEnabled, "Vector_ReasonFilterOff", "Vector_FixFilterOn", sound => sound.Filter.IsEnabled = true);

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<VectorParameters, EnvelopeSettings> select, string prefix, MonoControlViewModel? extra = null)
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
        BuildEnvelope("Vector_Envelope1", sound => sound.ModulationEnvelopes[0], "env1."),
        BuildEnvelope("Vector_Envelope2", sound => sound.ModulationEnvelopes[1], "env2."),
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
            .. Enumerable.Range(0, VectorParameters.MacroCount).Select(index => (MonoControlViewModel)Knob("Poly_Macro" + (index + 1).ToString(CultureInfo.InvariantCulture),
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
        WaveLfoSettings Lfo(VectorParameters sound) => sound.Lfos[index];
        return Section("Wave_Lfo" + (index + 1).ToString(CultureInfo.InvariantCulture),
        [
            Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                (int)WaveLfoShape.SmoothRandom + 1, value => Text("Wave_WaveLfoShape_" + (WaveLfoShape)value), mergeKey: prefix + "shape"),
            Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            Shared(
                Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 50.0, true), Hertz, mergeKey: prefix + "rate")
                    .ModulatedAs((int)VectorModDestination.Lfo1Rate + index),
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
        VectorModSource source = PadSource(axis);
        int PadSlot(VectorParameters sound)
        {
            int found = 0;
            for (int slot = 0; slot < sound.Matrix.Length; slot++)
            {
                if (sound.Matrix[slot].Source == source && sound.Matrix[slot].Destination != VectorModDestination.None)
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
                VectorModDestination chosen = (VectorModDestination)value;
                if (chosen == VectorModDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.Matrix[slot] = new VectorModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.Matrix, candidate => candidate.Source == VectorModSource.None && candidate.Destination == VectorModDestination.None);
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.Matrix[slot] = new VectorModulationSlot { Source = source, Amount = 1.0 };
                }

                sound.Matrix[slot].Destination = chosen;
                if (sound.Matrix[slot].Amount == 0.0)
                {
                    sound.Matrix[slot].Amount = 1.0;
                }
            },
            EnumCount<VectorModDestination>(), EnumNames<VectorModDestination>(), helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "destination", isWhole: true);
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
                mergeKey: "fx.drive.amount").ModulatedAs((int)VectorModDestination.FxDrive)),
            WhenDrive(Knob("Wave_DriveTone", sound => sound.Effects.Drive.Tone, (sound, value) => sound.Effects.Drive.Tone = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent,
                mergeKey: "fx.drive.tone")),
            WhenDrive(Knob("Wave_FxMix", sound => sound.Effects.Drive.Mix, (sound, value) => sound.Effects.Drive.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.drive.mix")),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Drive(((VectorParameters)sound).Effects.Drive, Culture)),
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
                mergeKey: "fx.chorus.mix").ModulatedAs((int)VectorModDestination.FxChorus)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((VectorParameters)sound).Effects.Chorus, Culture)),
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
                mergeKey: "fx.delay.mix").ModulatedAs((int)VectorModDestination.FxDelay)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Delay(((VectorParameters)sound).Effects.Delay, Culture)),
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
                mergeKey: "fx.reverb.mix").ModulatedAs((int)VectorModDestination.FxReverb)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((VectorParameters)sound).Effects.Reverb, Culture)),
    ];

    // ---- Klänge: nichts Eigenes, die Stimmen stehen auf ihrer Karte ----
    private static List<MonoSectionViewModel> BuildSoundSections() => [];
}
