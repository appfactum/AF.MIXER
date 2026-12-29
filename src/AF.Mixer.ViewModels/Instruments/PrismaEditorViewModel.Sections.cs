using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

// Kästen des Editors von AF Prisma: Regler, Auswahlen und Schalter je Modul, Modulation, Effekte und Klang-Einstellungen.
public sealed partial class PrismaEditorViewModel
{
    // ---- Bausteine ----
    internal MonoKnobViewModel Knob(string labelKey, Func<PrismaParameters, double> read, Action<PrismaParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<PrismaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((PrismaParameters)sound), (sound, value) => write((PrismaParameters)sound, value), scale, format, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((PrismaParameters)sound), mergeKey);

    internal MonoChoiceViewModel Choice(string labelKey, Func<PrismaParameters, int> read, Action<PrismaParameters, int> write, int count, Func<int, string> name,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<PrismaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((PrismaParameters)sound), (sound, value) => write((PrismaParameters)sound, value), count, name, level, helpKey,
            isApplicable is null ? null : sound => isApplicable((PrismaParameters)sound), mergeKey);

    internal MonoToggleViewModel Toggle(string labelKey, Func<PrismaParameters, bool> read, Action<PrismaParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, Func<PrismaParameters, bool>? isApplicable = null, string? mergeKey = null, bool isWhole = false)
        => new(isWhole ? _whole : this, labelKey, sound => read((PrismaParameters)sound), (sound, value) => write((PrismaParameters)sound, value), level, helpKey,
            isApplicable is null ? null : sound => isApplicable((PrismaParameters)sound), mergeKey);

    private MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard,
        Func<PrismaParameters, bool>? isApplicable = null, bool isWhole = false)
        => new(isWhole ? _whole : this, titleKey, controls, level, isApplicable is null ? null : sound => isApplicable((PrismaParameters)sound));

    private static TControl When<TControl>(TControl control, Func<PrismaParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<PrismaParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((PrismaParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((PrismaParameters)sound));

    private MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<PrismaParameters, bool> usesAlternative, bool isWhole = false)
        => new(isWhole ? _whole : this, primary, alternative, sound => usesAlternative((PrismaParameters)sound));

    private static PrismaModSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => PrismaModSource.PadX,
        PadAxis.Y => PrismaModSource.PadY,
        _ => PrismaModSource.PadZ,
    };

    private string Division(int value) => Text("Wave_WaveSyncDivision_" + (WaveSyncDivision)value);

    private static readonly int DivisionCount = Enum.GetValues<WaveSyncDivision>().Length;

    private MonoKnobViewModel _positionKnob = null!;
    private MonoKnobViewModel _toneKnob = null!;

    // Die gewählte Quelle: Alle Regler der ersten Karte gelten für sie.
    private PrismaSourceSettings selected(PrismaParameters sound) => sound.Sources[_selectedSource];

    // ---- Klang ----
    private List<MonoSectionViewModel> BuildSynthSections() =>
    [
        Section("Prisma_Source",
        [
            _positionKnob = Knob("Prisma_Position", sound => selected(sound).Position, (sound, value) => selected(sound).Position = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Position", mergeKey: "source.position"),
            Knob("Prisma_Scan", sound => selected(sound).Scan, (sound, value) => selected(sound).Scan = value, new MonoKnobScale(-2.0, 2.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_Scan", mergeKey: "source.scan").ModulatedAs((int)PrismaModDestination.Scan),
            _toneKnob = Knob("Prisma_Tone", sound => selected(sound).Tone, (sound, value) => selected(sound).Tone = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Tone", mergeKey: "source.tone"),
            Knob("Prisma_Noise", sound => selected(sound).Noise, (sound, value) => selected(sound).Noise = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Noise", mergeKey: "source.noise").ModulatedAs((int)PrismaModDestination.Noise),
            Knob("Prisma_Strike", sound => selected(sound).Strike, (sound, value) => selected(sound).Strike = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Strike", mergeKey: "source.strike"),
            Knob("Prisma_Begin", sound => selected(sound).Begin, (sound, value) => selected(sound).Begin = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Begin", mergeKey: "source.begin"),
            Knob("Prisma_End", sound => selected(sound).End, (sound, value) => selected(sound).End = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_End", mergeKey: "source.end"),
            Knob("Prisma_Pitch", sound => selected(sound).PitchSemitones, (sound, value) => selected(sound).PitchSemitones = Math.Round(value), new MonoKnobScale(-36.0, 36.0, Step: 1.0), Semitones, helpKey: "Help_Prisma_Pitch", mergeKey: "source.pitch"),

            // Eigene Aufnahmen brauchen den Grundton, alle anderen kennen ihn: Beides teilt sich einen Platz.
            Shared(
                Knob("Prisma_Fine", sound => selected(sound).FineCents, (sound, value) => selected(sound).FineCents = Math.Round(value), new MonoKnobScale(-100.0, 100.0, Step: 1.0), Cents, helpKey: "Help_Prisma_Fine", mergeKey: "source.fine"),
                Knob("Prisma_RootNote", sound => selected(sound).RootNote, (sound, value) => selected(sound).RootNote = Math.Round(value), new MonoKnobScale(-1.0, 127.0, Step: 1.0), rootName, helpKey: "Help_Prisma_RootNote", mergeKey: "source.root"),
                sound => selected(sound).Kind == PrismaSourceKind.Recording),
            Knob("Prisma_Formant", sound => selected(sound).Formant, (sound, value) => selected(sound).Formant = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Formant", mergeKey: "source.formant").ModulatedAs((int)PrismaModDestination.Formant),
        ]),
        Section("Prisma_Morphing",
        [
            Knob("Prisma_Morph", sound => sound.Morph, writeMorph, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Morph", mergeKey: "morph").ModulatedAs((int)PrismaModDestination.Morph),
            Knob("Prisma_MorphPitch", sound => ReadShare(sound, PrismaMorphShare.Pitch), (sound, value) => WriteShare(sound, PrismaMorphShare.Pitch, value), new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_MorphPitch", mergeKey: "sharePitch").ModulatedAs((int)PrismaModDestination.MorphPitch),
            Knob("Prisma_MorphColor", sound => ReadShare(sound, PrismaMorphShare.Color), (sound, value) => WriteShare(sound, PrismaMorphShare.Color, value), new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_MorphColor", mergeKey: "shareColor").ModulatedAs((int)PrismaModDestination.MorphColor),
            Knob("Prisma_MorphMotion", sound => ReadShare(sound, PrismaMorphShare.Motion), (sound, value) => WriteShare(sound, PrismaMorphShare.Motion, value), new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_MorphMotion", mergeKey: "shareMotion").ModulatedAs((int)PrismaModDestination.MorphMotion),
            Knob("Prisma_MorphNoise", sound => ReadShare(sound, PrismaMorphShare.Noise), (sound, value) => WriteShare(sound, PrismaMorphShare.Noise, value), new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_MorphNoise", mergeKey: "shareNoise").ModulatedAs((int)PrismaModDestination.MorphNoise),
            Knob("Prisma_KeyToMorph", sound => sound.KeyToMorph, (sound, value) => sound.KeyToMorph = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_KeyToMorph", mergeKey: "morph.key"),
            Knob("Prisma_VelocityToMorph", sound => sound.VelocityToMorph, (sound, value) => sound.VelocityToMorph = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_VelocityToMorph", mergeKey: "morph.velocity"),
        ]),
        Section("Prisma_Refraction",
        [
            Knob("Prisma_Stretch", sound => sound.Stretch, (sound, value) => sound.Stretch = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_Stretch", mergeKey: "stretch").ModulatedAs((int)PrismaModDestination.Stretch),
            Knob("Prisma_Shift", sound => sound.Shift, (sound, value) => sound.Shift = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_Shift", mergeKey: "shift").ModulatedAs((int)PrismaModDestination.Shift),
            When(Knob("Prisma_Magnet", sound => sound.Magnet, (sound, value) => sound.Magnet = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Magnet", mergeKey: "magnet").ModulatedAs((int)PrismaModDestination.Magnet),
                sound => sound.MagnetTarget != PrismaMagnetTarget.Free, "Prisma_ReasonMagnetFree", "Prisma_FixMagnetChord", sound => sound.MagnetTarget = PrismaMagnetTarget.Chord),
            Knob("Prisma_OddEven", sound => sound.OddEven, (sound, value) => sound.OddEven = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), oddEvenName, helpKey: "Help_Prisma_OddEven", mergeKey: "oddEven").ModulatedAs((int)PrismaModDestination.OddEven),
            Knob("Prisma_Jitter", sound => sound.Jitter, (sound, value) => sound.Jitter = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Jitter", mergeKey: "jitter").ModulatedAs((int)PrismaModDestination.Jitter),
            Knob("Prisma_PartialCount", sound => sound.PartialCount, (sound, value) => sound.PartialCount = (int)Math.Round(value), new MonoKnobScale(1.0, PrismaParameters.MaximumPartials, true), Count, helpKey: "Help_Prisma_PartialCount", mergeKey: "partials"),
        ]),
        Section("Prisma_Relief",
        [
            Knob("Prisma_Cutoff", sound => sound.CutoffHz, (sound, value) => sound.CutoffHz = value, new MonoKnobScale(20.0, 20_000.0, true), Hertz, helpKey: "Help_Prisma_Cutoff", mergeKey: "cutoff").ModulatedAs((int)PrismaModDestination.Cutoff),
            Knob("Prisma_Slope", sound => sound.SlopeDecibels, (sound, value) => sound.SlopeDecibels = value, new MonoKnobScale(PrismaParameters.MinimumSlope, PrismaParameters.MaximumSlope, true), perOctave, helpKey: "Help_Prisma_Slope", mergeKey: "slope").ModulatedAs((int)PrismaModDestination.Slope),
            Knob("Prisma_Resonance", sound => sound.Resonance, (sound, value) => sound.Resonance = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Resonance", mergeKey: "resonance").ModulatedAs((int)PrismaModDestination.Resonance),
            Knob("Prisma_EnvelopeOctaves", sound => sound.EnvelopeOctaves, (sound, value) => sound.EnvelopeOctaves = value, new MonoKnobScale(-8.0, 8.0, Step: 0.05), Octaves, helpKey: "Help_Prisma_EnvelopeOctaves", mergeKey: "cutoff.envelope"),
            Knob("Prisma_KeyTracking", sound => sound.KeyTracking, (sound, value) => sound.KeyTracking = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_KeyTracking", mergeKey: "cutoff.key"),
            Knob("Prisma_VelocityOctaves", sound => sound.VelocityOctaves, (sound, value) => sound.VelocityOctaves = value, new MonoKnobScale(-4.0, 4.0, Step: 0.05), Octaves, helpKey: "Help_Prisma_VelocityOctaves", mergeKey: "cutoff.velocity"),
            Knob("Prisma_BassGuard", sound => sound.BassGuard, (sound, value) => sound.BassGuard = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_BassGuard", mergeKey: "bassGuard"),
        ]),
        Section("Prisma_Fade",
        [
            Knob("Prisma_Rise", sound => sound.Rise, (sound, value) => sound.Rise = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Rise", mergeKey: "rise").ModulatedAs((int)PrismaModDestination.Rise),
            Knob("Prisma_Damping", sound => sound.Damping, (sound, value) => sound.Damping = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Damping", mergeKey: "damping").ModulatedAs((int)PrismaModDestination.Damping),
            Knob("Prisma_Blur", sound => sound.BlurMilliseconds, (sound, value) => sound.BlurMilliseconds = value, new MonoKnobScale(0.0, 4_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Prisma_Blur", mergeKey: "blur").ModulatedAs((int)PrismaModDestination.Blur),
            Knob("Prisma_Tilt", sound => sound.Tilt, (sound, value) => sound.Tilt = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_Tilt", mergeKey: "tilt").ModulatedAs((int)PrismaModDestination.Tilt),
            Toggle("Prisma_Freeze", sound => sound.IsFrozen, (sound, value) => sound.IsFrozen = value, helpKey: "Help_Prisma_Freeze", mergeKey: "freeze"),
        ]),
        Section("Prisma_Fan",
        [
            Knob("Prisma_Spread", sound => sound.Spread, (sound, value) => sound.Spread = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Spread", mergeKey: "spread").ModulatedAs((int)PrismaModDestination.Spread),
            Knob("Prisma_Wander", sound => sound.Wander, (sound, value) => sound.Wander = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Wander", mergeKey: "wander").ModulatedAs((int)PrismaModDestination.Wander),
            Knob("Prisma_WanderHertz", sound => sound.WanderHertz, (sound, value) => sound.WanderHertz = value, new MonoKnobScale(0.02, 10.0, true), Hertz, helpKey: "Help_Prisma_WanderHertz", mergeKey: "wander.rate"),
            Knob("Prisma_Beating", sound => sound.Beating, (sound, value) => sound.Beating = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Beating", mergeKey: "beating").ModulatedAs((int)PrismaModDestination.Beating),
            Knob("Prisma_BassCenter", sound => sound.BassCenterHz, (sound, value) => sound.BassCenterHz = value, new MonoKnobScale(20.0, 1_000.0, true), Hertz, helpKey: "Help_Prisma_BassCenter", mergeKey: "bassCenter"),
        ]),
        Section("Mono_AmplitudeEnvelope",
        [
            Knob("Mono_Attack", sound => sound.AmplitudeEnvelope.AttackMilliseconds, (sound, value) => sound.AmplitudeEnvelope.AttackMilliseconds = value, new MonoKnobScale(0.5, 10_000.0, true), Milliseconds, mergeKey: "amp.attack"),
            Knob("Prisma_Hold", sound => sound.AmplitudeEnvelope.HoldMilliseconds, (sound, value) => sound.AmplitudeEnvelope.HoldMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, mergeKey: "amp.hold"),
            Knob("Mono_Decay", sound => sound.AmplitudeEnvelope.DecayMilliseconds, (sound, value) => sound.AmplitudeEnvelope.DecayMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, mergeKey: "amp.decay"),
            Knob("Mono_Sustain", sound => sound.AmplitudeEnvelope.SustainLevel, (sound, value) => sound.AmplitudeEnvelope.SustainLevel = value, new MonoKnobScale(0.0, 1.0), Percent, mergeKey: "amp.sustain"),
            Knob("Mono_Release", sound => sound.AmplitudeEnvelope.ReleaseMilliseconds, (sound, value) => sound.AmplitudeEnvelope.ReleaseMilliseconds = value, new MonoKnobScale(1.0, 20_000.0, true), Milliseconds, helpKey: "Help_Prisma_Release", mergeKey: "amp.release"),
            Knob("Mono_VelocityToAmplitude", sound => sound.VelocityToAmplitude, (sound, value) => sound.VelocityToAmplitude = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]),
        Section("Poly_Voices",
        [
            Choice("Wave_PlayMode", sound => (int)sound.PlayMode, (sound, value) => sound.PlayMode = (PolyphonicPlayMode)value, 3, index => Text("Wave_PolyphonicPlayMode_" + (PolyphonicPlayMode)index), helpKey: "Help_Poly_PlayMode"),
            Choice("Prisma_VoiceCount", sound => Math.Max(0, PrismaParameters.VoiceCounts.ToList().IndexOf(sound.VoiceCount)), (sound, value) => sound.VoiceCount = PrismaParameters.VoiceCounts[value],
                PrismaParameters.VoiceCounts.Count, index => PrismaParameters.VoiceCounts[index].ToString(Culture), mergeKey: "voices.count"),
            Knob("Prisma_Unison", sound => sound.Unison, (sound, value) => sound.Unison = (int)value, new MonoKnobScale(1.0, PrismaParameters.MaximumUnison, Step: 1.0), Count, helpKey: "Help_Prisma_Unison"),
            When(Knob("Prisma_UnisonCents", sound => sound.UnisonCents, (sound, value) => sound.UnisonCents = value, new MonoKnobScale(0.0, 50.0, Step: 0.5), Cents, helpKey: "Help_Prisma_Unison"),
                sound => sound.Unison > 1, "Prisma_ReasonUnisonOff", "Prisma_FixUnisonOn", sound => sound.Unison = 2),
            Knob("Mono_GlideTime", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = value, new MonoKnobScale(0.0, 5_000.0, Step: 1.0), Milliseconds, helpKey: "Help_Poly_Glide"),
            When(Toggle("Wave_GlideLegato", sound => sound.IsGlideLegatoOnly, (sound, value) => sound.IsGlideLegatoOnly = value, helpKey: "Help_Poly_GlideLegato"),
                sound => sound.GlideMilliseconds > 0.0, "Poly_ReasonGlideOff", "Poly_FixGlideOn", sound => sound.GlideMilliseconds = 80.0),
            When(Knob("Prisma_Scatter", sound => sound.Scatter, (sound, value) => sound.Scatter = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Scatter"),
                sound => sound.Unison > 1, "Prisma_ReasonUnisonOff", "Prisma_FixUnisonOn", sound => sound.Unison = 2),
        ]),
        Section("Mono_Output",
        [
            Knob("Mono_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.0), Percent).ModulatedAs((int)PrismaModDestination.Amplitude),
            Knob("Prisma_Width", sound => sound.Width, (sound, value) => sound.Width = value, new MonoKnobScale(0.0, 1.0), Percent, helpKey: "Help_Prisma_Width"),
            Knob("Prisma_MorphOffset", sound => sound.MorphOffset, (sound, value) => sound.MorphOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_MorphOffset", mergeKey: "offset.morphOffset"),
            Knob("Prisma_StretchOffset", sound => sound.StretchOffset, (sound, value) => sound.StretchOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_StretchOffset", mergeKey: "offset.stretchOffset"),
            Knob("Prisma_MagnetOffset", sound => sound.MagnetOffset, (sound, value) => sound.MagnetOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_MagnetOffset", mergeKey: "offset.magnetOffset"),
            Knob("Prisma_Brightness", sound => sound.BrightnessOffset, (sound, value) => sound.BrightnessOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_Brightness"),
            Knob("Prisma_DampingOffset", sound => sound.DampingOffset, (sound, value) => sound.DampingOffset = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Prisma_DampingOffset", mergeKey: "offset.damping"),
            Knob("Mono_BendRange", sound => sound.PitchBendRange, (sound, value) => sound.PitchBendRange = value, new MonoKnobScale(0.0, 24.0, Step: 1.0), Semitones),
        ]),
    ];

    private string perOctave(double value) => value.ToString("0", Culture) + " dB";

    private string oddEvenName(double value)
        => Math.Abs(value) < 0.005 ? Text("Prisma_BothKinds") : Text(value < 0.0 ? "Prisma_OddOnly" : "Prisma_EvenOnly") + " " + Percent(Math.Abs(value));

    // Grundton: −1 = selbst erkannt, dann steht der gemessene Ton dahinter.
    private string rootName(double value)
        => value >= 0.0 ? noteName(value) : selectedSpectrum() is { IsHarmonic: true } spectrum ? noteName(Math.Round(spectrum.RootNote)) + " ✓" : "–";

    private string noteName(double value) => Editing.EditGrid.NoteName((int)Math.Round(value), Culture);

    private MonoSectionViewModel BuildEnvelope(string titleKey, Func<PrismaParameters, EnvelopeSettings> select, string prefix, MonoControlViewModel? extra = null)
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
        BuildEnvelope("Prisma_Envelope1", sound => sound.ModulationEnvelopes[0], "env1."),
        BuildEnvelope("Prisma_Envelope2", sound => sound.ModulationEnvelopes[1], "env2."),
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
            .. Enumerable.Range(0, PrismaParameters.MacroCount).Select(index => (MonoControlViewModel)Knob("Poly_Macro" + (index + 1).ToString(CultureInfo.InvariantCulture),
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
        WaveLfoSettings Lfo(PrismaParameters sound) => sound.Lfos[index];
        return Section("Wave_Lfo" + (index + 1).ToString(CultureInfo.InvariantCulture),
        [
            Choice("Wave_LfoShape", sound => (int)Lfo(sound).Shape, (sound, value) => Lfo(sound).Shape = (WaveLfoShape)value,
                (int)WaveLfoShape.SmoothRandom + 1, value => Text("Wave_WaveLfoShape_" + (WaveLfoShape)value), mergeKey: prefix + "shape"),
            Toggle("Wave_LfoSync", sound => Lfo(sound).IsTempoSynced, (sound, value) => Lfo(sound).IsTempoSynced = value, mergeKey: prefix + "sync"),
            Shared(
                Knob("Wave_LfoRate", sound => Lfo(sound).RateHz, (sound, value) => Lfo(sound).RateHz = value, new MonoKnobScale(0.01, 50.0, true), Hertz, mergeKey: prefix + "rate")
                    .ModulatedAs((int)PrismaModDestination.Lfo1Rate + index),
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
        PrismaModSource source = PadSource(axis);
        int PadSlot(PrismaParameters sound)
        {
            int found = 0;
            for (int slot = 0; slot < sound.Matrix.Length; slot++)
            {
                if (sound.Matrix[slot].Source == source && sound.Matrix[slot].Destination != PrismaModDestination.None)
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
                PrismaModDestination chosen = (PrismaModDestination)value;
                if (chosen == PrismaModDestination.None)
                {
                    if (slot >= 0)
                    {
                        sound.Matrix[slot] = new PrismaModulationSlot();
                    }

                    return;
                }

                if (slot < 0)
                {
                    slot = Array.FindIndex(sound.Matrix, candidate => candidate.Source == PrismaModSource.None && candidate.Destination == PrismaModDestination.None);
                    if (slot < 0)
                    {
                        return;
                    }

                    sound.Matrix[slot] = new PrismaModulationSlot { Source = source, Amount = 1.0 };
                }

                sound.Matrix[slot].Destination = chosen;
                if (sound.Matrix[slot].Amount == 0.0)
                {
                    sound.Matrix[slot].Amount = 1.0;
                }
            },
            EnumCount<PrismaModDestination>(), EnumNames<PrismaModDestination>(), helpKey: "Help_Poly_PadAssignment", mergeKey: prefix + "destination", isWhole: true);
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
                mergeKey: "fx.drive.amount").ModulatedAs((int)PrismaModDestination.FxDrive)),
            WhenDrive(Knob("Wave_DriveTone", sound => sound.Effects.Drive.Tone, (sound, value) => sound.Effects.Drive.Tone = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent,
                mergeKey: "fx.drive.tone")),
            WhenDrive(Knob("Wave_FxMix", sound => sound.Effects.Drive.Mix, (sound, value) => sound.Effects.Drive.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.drive.mix")),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Drive(((PrismaParameters)sound).Effects.Drive, Culture)),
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
                mergeKey: "fx.chorus.mix").ModulatedAs((int)PrismaModDestination.FxChorus)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((PrismaParameters)sound).Effects.Chorus, Culture)),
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
                mergeKey: "fx.delay.mix").ModulatedAs((int)PrismaModDestination.FxDelay)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Delay(((PrismaParameters)sound).Effects.Delay, Culture)),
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
                mergeKey: "fx.reverb.mix").ModulatedAs((int)PrismaModDestination.FxReverb)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((PrismaParameters)sound).Effects.Reverb, Culture)),
    ];

    // ---- Klänge: nichts Eigenes, die Stimmen stehen auf ihrer Karte ----
    private static List<MonoSectionViewModel> BuildSoundSections() => [];
}
