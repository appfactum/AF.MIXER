using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

// Kästen des Editors von AF Materia: Regler, Auswahlen und Schalter je Modul, Modulation, Effekte und Klang-Einstellungen.
public sealed partial class MateriaEditorViewModel
{
    // ---- Bausteine ----
    internal MonoKnobViewModel Knob(string labelKey, Func<MateriaParameters, double> read, Action<MateriaParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<MateriaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((MateriaParameters)sound), (sound, value) => write((MateriaParameters)sound, value), scale, format, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((MateriaParameters)sound), mergeKey);

    internal MonoChoiceViewModel Choice(string labelKey, Func<MateriaParameters, int> read, Action<MateriaParameters, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<MateriaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((MateriaParameters)sound), (sound, value) => write((MateriaParameters)sound, value), count, name, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((MateriaParameters)sound), mergeKey);

    internal MonoToggleViewModel Toggle(string labelKey, Func<MateriaParameters, bool> read, Action<MateriaParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<MateriaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((MateriaParameters)sound), (sound, value) => write((MateriaParameters)sound, value), level, helpKey,
            isApplicable is null ? null : sound => isApplicable((MateriaParameters)sound), mergeKey);

    private MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<MateriaParameters, bool>? isApplicable = null, bool isWhole = false)
        => new(isWhole ? _whole : this, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((MateriaParameters)sound));

    private static TControl When<TControl>(TControl control, Func<MateriaParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<MateriaParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((MateriaParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((MateriaParameters)sound));

    private MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<MateriaParameters, bool> usesAlternative, bool isWhole = false)
        => new(isWhole ? _whole : this, primary, alternative, sound => usesAlternative((MateriaParameters)sound));

    private static MateriaModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => MateriaModSource.PadX,
        PadAxis.Y => MateriaModSource.PadY,
        _ => MateriaModSource.PadZ,
    };

    private string Division(int value) => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value);

    private static readonly int DivisionCount = Enum.GetValues<WaveSyncDivision>().Length;

    // ---- Klang ----
    private List<MonoSectionViewModel> BuildSynthSections() =>
    [
        Section("Materia_Strike",
        [
            Choice("Materia_StrikeKind", sound => (int)sound.Strike.Kind, (sound, value) => sound.Strike.Kind = (MateriaStrikeKind)value, EnumCount<MateriaStrikeKind>(), EnumNames<MateriaStrikeKind>(),
                helpKey: "Help_Materia_StrikeKind", mergeKey: "strike.kind"),
            Knob("Materia_Level", sound => sound.Strike.Level, (sound, value) => sound.Strike.Level = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "strike.level").ModulatedAs((int)MateriaModDestination.StrikeLevel),
            Knob("Materia_Hardness", sound => sound.Strike.Hardness, (sound, value) => sound.Strike.Hardness = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Hardness").ModulatedAs((int)MateriaModDestination.Hardness),
            Knob("Materia_Noise", sound => sound.Strike.Noise, (sound, value) => sound.Strike.Noise = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Noise").ModulatedAs((int)MateriaModDestination.StrikeNoise),
            Knob("Materia_VelocityToHardness", sound => sound.Strike.VelocityToHardness, (sound, value) => sound.Strike.VelocityToHardness = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_VelocityToHardness"),
            Knob("Materia_Bounce", sound => sound.Strike.Bounce, (sound, value) => sound.Strike.Bounce = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Bounce"),
            WhenBounce(Toggle("Materia_BounceSync", sound => sound.Strike.IsBounceSynced, (sound, value) => sound.Strike.IsBounceSynced = value, helpKey: "Help_Materia_Bounce")),
            When(Choice("Materia_BounceDivision", sound => (int)sound.Strike.BounceDivision, (sound, value) => sound.Strike.BounceDivision = (WaveSyncDivision)value, DivisionCount, Division, mergeKey: "strike.division"),
                sound => sound.Strike.Bounce > 0.0 && sound.Strike.IsBounceSynced, "Materia_ReasonBounceFree", "Materia_FixBounceSync", sound =>
                {
                    sound.Strike.Bounce = Math.Max(sound.Strike.Bounce, 0.5);
                    sound.Strike.IsBounceSynced = true;
                }),
        ]),
        Section("Materia_Friction",
        [
            Choice("Materia_FrictionKind", sound => (int)sound.Friction.Kind, (sound, value) => sound.Friction.Kind = (MateriaFrictionKind)value, EnumCount<MateriaFrictionKind>(), EnumNames<MateriaFrictionKind>(),
                helpKey: "Help_Materia_FrictionKind", mergeKey: "friction.kind"),
            Knob("Materia_Level", sound => sound.Friction.Level, (sound, value) => sound.Friction.Level = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_FrictionLevel", mergeKey: "friction.level")
                .ModulatedAs((int)MateriaModDestination.FrictionLevel),
            Knob("Materia_Pressure", sound => sound.Friction.Pressure, (sound, value) => sound.Friction.Pressure = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Pressure")
                .ModulatedAs((int)MateriaModDestination.FrictionPressure),
            Knob("Materia_Speed", sound => sound.Friction.Speed, (sound, value) => sound.Friction.Speed = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Speed")
                .ModulatedAs((int)MateriaModDestination.FrictionSpeed),
            Knob("Materia_Grain", sound => sound.Friction.Grain, (sound, value) => sound.Friction.Grain = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Grain"),
            Knob("Mono_Attack", sound => sound.Friction.Envelope.AttackMilliseconds, (sound, value) => sound.Friction.Envelope.AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: "friction.attack"),
            Knob("Mono_Decay", sound => sound.Friction.Envelope.DecayMilliseconds, (sound, value) => sound.Friction.Envelope.DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: "friction.decay"),
            Knob("Mono_Sustain", sound => sound.Friction.Envelope.SustainLevel, (sound, value) => sound.Friction.Envelope.SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "friction.sustain"),
            Knob("Mono_Release", sound => sound.Friction.Envelope.ReleaseMilliseconds, (sound, value) => sound.Friction.Envelope.ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: "friction.release"),
        ]),
        buildBody(0),
        Section("Materia_Coupling",
        [
            WhenBodyB(Knob("Materia_Amount", sound => sound.CouplingAmount, (sound, value) => sound.CouplingAmount = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Coupling")
                .ModulatedAs((int)MateriaModDestination.Coupling)),
            WhenBodyB(Knob("Materia_Balance", sound => sound.Balance, (sound, value) => sound.Balance = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Materia_Balance")
                .ModulatedAs((int)MateriaModDestination.Balance)),
            WhenBodyB(Knob("Materia_ContactA", sound => sound.ContactA, (sound, value) => sound.ContactA = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Contact")
                .ModulatedAs((int)MateriaModDestination.Contact)),
            WhenBodyB(Knob("Materia_ContactB", sound => sound.ContactB, (sound, value) => sound.ContactB = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Contact")
                .ModulatedAs((int)MateriaModDestination.Contact)),
            Knob("Materia_Sympathetic", sound => sound.Sympathetic, (sound, value) => sound.Sympathetic = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Sympathetic")
                .ModulatedAs((int)MateriaModDestination.Sympathetic),
        ]),
        buildBody(1),
        Section("Mono_Filter",
        [
            Toggle("Wave_FxOn", sound => sound.Filter.IsEnabled, (sound, value) => sound.Filter.IsEnabled = value, mergeKey: "filter.on"),
            WhenFilter(Choice("Wave_FilterType", sound => (int)sound.Filter.Type, (sound, value) => sound.Filter.Type = (WaveFilterType)value, EnumCount<WaveFilterType>(),
                index => Text("Wave_WaveFilterType_" + (WaveFilterType)index), mergeKey: "filter.type")),
            WhenFilter(Knob("Mono_Cutoff", sound => sound.Filter.CutoffHz, (sound, value) => sound.Filter.CutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz).ModulatedAs((int)MateriaModDestination.Cutoff)),
            WhenFilter(Knob("Mono_Resonance", sound => sound.Filter.Resonance, (sound, value) => sound.Filter.Resonance = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)MateriaModDestination.Resonance)),
            WhenFilter(Knob("Mono_FilterDrive", sound => (sound.Filter.Drive - 1.0) / 7.0, (sound, value) => sound.Filter.Drive = 1.0 + (value * 7.0), new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)MateriaModDestination.FilterDrive)),
            WhenFilter(Knob("Mono_EnvelopeAmount", sound => sound.Filter.EnvelopeOctaves, (sound, value) => sound.Filter.EnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves, helpKey: "Help_Materia_FilterEnvelope")),
            WhenFilter(Knob("Mono_KeyTracking", sound => sound.Filter.KeyTracking, (sound, value) => sound.Filter.KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent)),
            WhenFilter(Knob("Mono_VelocityToFilter", sound => sound.Filter.VelocityOctaves, (sound, value) => sound.Filter.VelocityOctaves = value, new MonoKnobScale(-4.0, 4.0, Step: 0.05), Octaves)),
            WhenFilter(Knob("Wave_FxMix", sound => sound.Filter.Mix, (sound, value) => sound.Filter.Mix = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "filter.mix")),
        ]),
        Section("Mono_AmplitudeEnvelope",
        [
            Knob("Mono_Attack", sound => sound.AmplitudeEnvelope.AttackMilliseconds, (sound, value) => sound.AmplitudeEnvelope.AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: "amp.attack"),
            Knob("Materia_Hold", sound => sound.AmplitudeEnvelope.HoldMilliseconds, (sound, value) => sound.AmplitudeEnvelope.HoldMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: "amp.hold"),
            Knob("Mono_Decay", sound => sound.AmplitudeEnvelope.DecayMilliseconds, (sound, value) => sound.AmplitudeEnvelope.DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: "amp.decay"),
            Knob("Mono_Sustain", sound => sound.AmplitudeEnvelope.SustainLevel, (sound, value) => sound.AmplitudeEnvelope.SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "amp.sustain"),
            Knob("Mono_Release", sound => sound.AmplitudeEnvelope.ReleaseMilliseconds, (sound, value) => sound.AmplitudeEnvelope.ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, helpKey: "Help_Materia_Release", mergeKey: "amp.release"),
            Knob("Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Voices",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value, 3, index => Text("Wave_PolyphonicPlayMode_" + (PolyphonicPlayMode)index), helpKey: "Help_Poly_PlayMode"),
            Choice("Materia_VoiceCount", sound => Math.Max(0, MateriaParameters.VoiceCounts.ToList().IndexOf(sound.VoiceCount)), (sound, value) => sound.VoiceCount = MateriaParameters.VoiceCounts[value],
                MateriaParameters.VoiceCounts.Count, index => MateriaParameters.VoiceCounts[index].ToString(Culture), mergeKey: "voices.count"),
            Knob("Materia_Unison", sound => sound.Unison, (sound, value) => sound.Unison = (int)value, new MonoKnobScale(1.0, MateriaParameters.MaximumUnison, Step: 1.0), Count, helpKey: "Help_Materia_Unison"),
            When(Knob("Materia_UnisonCents", sound => sound.UnisonCents, (sound, value) => sound.UnisonCents = value, new MonoKnobScale(0.0, 50.0, Step: 0.5), Cents, helpKey: "Help_Materia_Unison"),
                sound => sound.Unison > 1, "Materia_ReasonUnisonOff", "Materia_FixUnisonOn", sound => sound.Unison = 2),
            Knob("Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Poly_Glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, helpKey: "Help_Poly_GlideLegato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
            Knob("Materia_Humanize", sound => sound.Humanize, (sound, value) => sound.Humanize = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Humanize"),
        ]),
        Section("Mono_Output",
        [
            Knob("Mono_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)MateriaModDestination.Amplitude),
            Knob("Materia_Width", sound => sound.Width, (sound, value) => sound.Width = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Materia_Width"),
            Knob("Materia_Length", sound => sound.LengthOffset, (sound, value) => sound.LengthOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Materia_Length"),
            Knob("Materia_Brightness", sound => sound.BrightnessOffset, (sound, value) => sound.BrightnessOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Materia_Brightness"),
            Knob("Mono_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones),
        ]),
    ];

    private static TControl WhenBounce<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Strike.Bounce > 0.0, "Materia_ReasonBounceOff", "Materia_FixBounceOn", sound => sound.Strike.Bounce = 0.5);

    private static TControl WhenBodyB<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Bodies[1].IsEnabled, "Materia_ReasonBodyBOff", "Materia_FixBodyBOn", sound => sound.Bodies[1].IsEnabled = true);

    private static TControl WhenFilter<TControl>(TControl control)
        where TControl : MonoControlViewModel
        => When(control, sound => sound.Filter.IsEnabled, "Materia_ReasonFilterOff", "Materia_FixFilterOn", sound => sound.Filter.IsEnabled = true);

    private MonoSectionViewModel buildBody(int index)
    {
        string prefix = "body" + index.ToString(CultureInfo.InvariantCulture) + ".";
        int shift = index * (MateriaModDestination.MaterialB - MateriaModDestination.MaterialA);
        MateriaBodySettings Body(MateriaParameters sound) => sound.Bodies[index];
        TControl Placed<TControl>(TControl control)
            where TControl : MonoControlViewModel
            => index == 0 ? control : WhenBodyB(control);
        MonoKnobViewModel BodyKnob(string label, Func<MateriaBodySettings, double> read, Action<MateriaBodySettings, double> write, MonoKnobScale scale, Func<double, string> format, string id, MateriaModDestination destination = MateriaModDestination.None)
        {
            MonoKnobViewModel knob = Knob(label, sound => read(Body(sound)), (sound, value) => write(Body(sound), value), scale, format, helpKey: "Help_" + label, mergeKey: prefix + id);
            return Placed(destination == MateriaModDestination.None ? knob : knob.ModulatedAs((int)destination + shift));
        }

        return Section(index == 0 ? "Materia_BodyA" : "Materia_BodyB",
        [
            // Das Material steht als Regler auf der Karte und als breiter Weg unter dem Bild; im Detailfeld fehlt es darum hier.
            BodyKnob("Materia_Decay", body => body.DecaySeconds, (body, value) => body.DecaySeconds = value, new MonoKnobScale(0.03, 30.0, true), Seconds, "decay", MateriaModDestination.DecayA),
            BodyKnob("Materia_Pitch", body => body.PitchSemitones, (body, value) => body.PitchSemitones = Math.Round(value, 2), new MonoKnobScale(-36.0, 36.0, Step: 1.0), Semitones, "pitch", MateriaModDestination.PitchA),
            BodyKnob("Materia_Partials", body => body.Partials, (body, value) => body.Partials = (int)Math.Round(value), new MonoKnobScale(1.0, MateriaBodySettings.MaximumPartials, Step: 1.0), Count, "partials"),
            BodyKnob("Materia_Detune", body => body.Detune, (body, value) => body.Detune = value, new MonoKnobScale(0.0, 1.0), Percent, "detune", MateriaModDestination.DetuneA),
            BodyKnob("Materia_Position", body => body.Position, (body, value) => body.Position = value, new MonoKnobScale(0.0, 1.0), Percent, "position", MateriaModDestination.PositionA),
            BodyKnob("Materia_Damping", body => body.Damping, (body, value) => body.Damping = value, new MonoKnobScale(0.0, 1.0), Percent, "damping", MateriaModDestination.DampingA),
            BodyKnob("Materia_PickupLeft", body => body.PickupLeft, (body, value) => body.PickupLeft = value, new MonoKnobScale(0.0, 1.0), Percent, "left", MateriaModDestination.PickupA),
            BodyKnob("Materia_PickupRight", body => body.PickupRight, (body, value) => body.PickupRight = value, new MonoKnobScale(0.0, 1.0), Percent, "right", MateriaModDestination.PickupA),
            BodyKnob("Materia_Tension", body => body.Tension, (body, value) => body.Tension = value, new MonoKnobScale(0.0, 1.0), Percent, "tension"),
            BodyKnob("Materia_Rattle", body => body.Rattle, (body, value) => body.Rattle = value, new MonoKnobScale(0.0, 1.0), Percent, "rattle"),
        ]);
    }

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<MateriaParameters, EnvelopeSettings> select, string prefix, MonoControlViewModel? extra = null)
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
        BuildEnvelope("Materia_Envelope1", sound => sound.ModulationEnvelopes[0], "env1."),
        BuildEnvelope("Materia_Envelope2", sound => sound.ModulationEnvelopes[1], "env2."),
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

        // Nur für die Karten der Körper: Im Detailfeld steht das Material als breiter Weg unter dem Bild.
        Section(MaterialSectionKey,
        [
            materialKnob(0),
            materialKnob(1),
        ]),
        Section("Poly_VibratoSection",
        [
            Knob("Poly_Vibrato", sound => sound.ModWheelVibrato, (sound, value) => sound.ModWheelVibrato = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Macros",
        [
            .. Enumerable.Range(0, MateriaParameters.MacroCount).Select(index => (MonoControlViewModel)Knob("Poly_Macro" + (index + 1).ToString(CultureInfo.InvariantCulture),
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

    private const string MaterialSectionKey = "Materia_Material";

    private MonoKnobViewModel materialKnob(int index)
    {
        MonoKnobViewModel knob = Knob("Materia_Material", sound => sound.Bodies[index].Material, (sound, value) => sound.Bodies[index].Material = value, new MonoKnobScale(0.0, 1.0), Percent,
            helpKey: "Help_Materia_Material", mergeKey: "body" + index.ToString(CultureInfo.InvariantCulture) + ".material")
            .ModulatedAs((int)(index == 0 ? MateriaModDestination.MaterialA : MateriaModDestination.MaterialB));
        return index == 0 ? knob : WhenBodyB(knob);
    }

    private MonoSectionViewModel BuildLfo(int index)
    {
        string prefix = "lfo" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".";
        WaveLfoSettings Lfo(MateriaParameters sound) => sound.Lfos[index];
        return Section("Wave_Lfo" + (index + 1).ToString(CultureInfo.InvariantCulture),
        [
            Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                (int)WaveLfoShape.SmoothRandom + 1, value => Text("Wave_WaveLfoShape_" + (WaveLfoShape)value), mergeKey: prefix + "shape"),
            Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            Shared(
                Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 50.0, true), Hertz, mergeKey: prefix + "rate")
                    .ModulatedAs((int)MateriaModDestination.Lfo1Rate + index),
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
        MateriaModSource source = PadSource(axis);
        int PadSlot(MateriaParameters sound)
        {
            int found = 0;
            for (int slot = 0; slot < sound.Matrix.Length; slot++)
            {
                if (sound.Matrix[slot].Source == source && sound.Matrix[slot].Destination != MateriaModDestination.None)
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
                MateriaModDestination chosen = (MateriaModDestination)value;
                if (chosen == MateriaModDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.Matrix[slot] = new MateriaModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.Matrix, candidate => candidate.Source == MateriaModSource.None && candidate.Destination == MateriaModDestination.None);
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.Matrix[slot] = new MateriaModulationSlot { Source = source, Amount = 1.0 };
                }

                sound.Matrix[slot].Destination = chosen;
                if (sound.Matrix[slot].Amount == 0.0)
                {
                    sound.Matrix[slot].Amount = 1.0;
                }
            },
            EnumCount<MateriaModDestination>(), EnumNames<MateriaModDestination>(), helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "destination", isWhole: true);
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
                mergeKey: "fx.drive.amount").ModulatedAs((int)MateriaModDestination.FxDrive)),
            WhenDrive(Knob("Wave_DriveTone", sound => sound.Effects.Drive.Tone, (sound, value) => sound.Effects.Drive.Tone = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent,
                mergeKey: "fx.drive.tone")),
            WhenDrive(Knob("Wave_FxMix", sound => sound.Effects.Drive.Mix, (sound, value) => sound.Effects.Drive.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.drive.mix")),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Drive(((MateriaParameters)sound).Effects.Drive, Culture)),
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
                mergeKey: "fx.chorus.mix").ModulatedAs((int)MateriaModDestination.FxChorus)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((MateriaParameters)sound).Effects.Chorus, Culture)),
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
                mergeKey: "fx.delay.mix").ModulatedAs((int)MateriaModDestination.FxDelay)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Delay(((MateriaParameters)sound).Effects.Delay, Culture)),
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
                mergeKey: "fx.reverb.mix").ModulatedAs((int)MateriaModDestination.FxReverb)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((MateriaParameters)sound).Effects.Reverb, Culture)),
    ];

    // ---- Klänge: nichts Eigenes, die Stimmen stehen auf ihrer Karte ----
    private static List<MonoSectionViewModel> BuildSoundSections() => [];
}
