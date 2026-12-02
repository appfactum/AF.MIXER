using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Seite „Effekte“ von AF Wave: vier Karten in fester Reihenfolge wie in der Geräte-Kette. Ein ausgeschalteter Effekt
/// lässt seine Regler gedimmt stehen und bietet „einschalten“ an.
/// </summary>
public sealed partial class WaveEditorViewModel
{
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
                EnumCount<WaveDriveType>(), EnumNames<WaveDriveType>(), mergeKey: "fx.drive.type")),
            WhenDrive(Knob("Wave_DriveAmount", sound => sound.Effects.Drive.Amount, (sound, value) => sound.Effects.Drive.Amount = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.drive.amount", destination: WaveModDestination.FxDrive)),
            WhenDrive(Knob("Wave_DriveTone", sound => sound.Effects.Drive.Tone, (sound, value) => sound.Effects.Drive.Tone = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent,
                mergeKey: "fx.drive.tone")),
            WhenDrive(Knob("Wave_FxMix", sound => sound.Effects.Drive.Mix, (sound, value) => sound.Effects.Drive.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert, mergeKey: "fx.drive.mix")),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Drive(((WaveParameters)sound).Effects.Drive, Culture)),
        Section("Wave_FxChorus",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Chorus.IsEnabled, (sound, value) => sound.Effects.Chorus.IsEnabled = value, helpKey: "Help_Wave_FxChorus", mergeKey: "fx.chorus.on"),
            WhenChorus(Knob("Wave_ChorusRate", sound => sound.Effects.Chorus.RateHz, (sound, value) => sound.Effects.Chorus.RateHz = value, new MonoKnobScale(0.05, 8.0, true), Hertz,
                mergeKey: "fx.chorus.rate")),
            WhenChorus(Knob("Wave_ChorusDepth", sound => sound.Effects.Chorus.Depth, (sound, value) => sound.Effects.Chorus.Depth = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.chorus.depth")),
            WhenChorus(Knob("Wave_ChorusFeedback", sound => sound.Effects.Chorus.Feedback, (sound, value) => sound.Effects.Chorus.Feedback = value, new MonoKnobScale(-0.9, 0.9, Step: 0.01), SignedPercent,
                MonoControlLevel.Expert, mergeKey: "fx.chorus.feedback")),
            WhenChorus(Knob("Wave_FxMix", sound => sound.Effects.Chorus.Mix, (sound, value) => sound.Effects.Chorus.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.chorus.mix", destination: WaveModDestination.FxChorus)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Chorus(((WaveParameters)sound).Effects.Chorus, Culture)),
        Section("Wave_FxDelay",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Delay.IsEnabled, (sound, value) => sound.Effects.Delay.IsEnabled = value, helpKey: "Help_Wave_FxDelay", mergeKey: "fx.delay.on"),
            WhenDelay(Toggle("Wave_DelaySync", sound => sound.Effects.Delay.IsTempoSynced, (sound, value) => sound.Effects.Delay.IsTempoSynced = value, mergeKey: "fx.delay.sync")),

            // Zeit und Takt teilen sich einen Platz: mit Sync zählt der Takt.
            WhenDelay(Shared(
                Knob("Wave_DelayTime", sound => sound.Effects.Delay.TimeMilliseconds, (sound, value) => sound.Effects.Delay.TimeMilliseconds = value, new MonoKnobScale(1.0, 2_000.0, true), Milliseconds,
                    mergeKey: "fx.delay.time"),
                Choice("Wave_DelayDivision", sound => (int)sound.Effects.Delay.Division, (sound, value) => sound.Effects.Delay.Division = (WaveSyncDivision)value,
                    EnumCount<WaveSyncDivision>(), EnumNames<WaveSyncDivision>(), mergeKey: "fx.delay.division"),
                sound => sound.Effects.Delay.IsTempoSynced)),
            WhenDelay(Knob("Wave_DelayFeedback", sound => sound.Effects.Delay.Feedback, (sound, value) => sound.Effects.Delay.Feedback = value, new MonoKnobScale(0.0, 0.95), Percent,
                mergeKey: "fx.delay.feedback")),
            WhenDelay(Toggle("Wave_DelayPingPong", sound => sound.Effects.Delay.IsPingPong, (sound, value) => sound.Effects.Delay.IsPingPong = value, MonoControlLevel.Expert, mergeKey: "fx.delay.pingPong")),
            WhenDelay(Knob("Wave_DelayHighCut", sound => sound.Effects.Delay.HighCutHz, (sound, value) => sound.Effects.Delay.HighCutHz = value, new MonoKnobScale(1_000.0, 20_000.0, true), Hertz,
                MonoControlLevel.Expert, mergeKey: "fx.delay.highCut")),
            WhenDelay(Knob("Wave_FxMix", sound => sound.Effects.Delay.Mix, (sound, value) => sound.Effects.Delay.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.delay.mix", destination: WaveModDestination.FxDelay)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Delay(((WaveParameters)sound).Effects.Delay, Culture)),
        Section("Wave_FxReverb",
        [
            Toggle("Wave_FxOn", sound => sound.Effects.Reverb.IsEnabled, (sound, value) => sound.Effects.Reverb.IsEnabled = value, helpKey: "Help_Wave_FxReverb", mergeKey: "fx.reverb.on"),
            WhenReverb(Knob("Wave_ReverbSize", sound => sound.Effects.Reverb.Size, (sound, value) => sound.Effects.Reverb.Size = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.reverb.size")),
            WhenReverb(Knob("Wave_ReverbDecay", sound => sound.Effects.Reverb.DecaySeconds, (sound, value) => sound.Effects.Reverb.DecaySeconds = value, new MonoKnobScale(0.2, 15.0, true), Seconds,
                mergeKey: "fx.reverb.decay")),
            WhenReverb(Knob("Wave_ReverbDamping", sound => sound.Effects.Reverb.Damping, (sound, value) => sound.Effects.Reverb.Damping = value, new MonoKnobScale(0.0, 1.0), Percent,
                MonoControlLevel.Expert, mergeKey: "fx.reverb.damping")),
            WhenReverb(Knob("Wave_ReverbPreDelay", sound => sound.Effects.Reverb.PreDelayMilliseconds, (sound, value) => sound.Effects.Reverb.PreDelayMilliseconds = value,
                new MonoKnobScale(0.0, 200.0, Step: 1.0), Milliseconds, MonoControlLevel.Expert, mergeKey: "fx.reverb.preDelay")),
            WhenReverb(Knob("Wave_ReverbLowCut", sound => sound.Effects.Reverb.LowCutHz, (sound, value) => sound.Effects.Reverb.LowCutHz = value, new MonoKnobScale(20.0, 1_000.0, true), Hertz,
                MonoControlLevel.Expert, mergeKey: "fx.reverb.lowCut")),
            WhenReverb(Knob("Wave_FxMix", sound => sound.Effects.Reverb.Mix, (sound, value) => sound.Effects.Reverb.Mix = value, new MonoKnobScale(0.0, 1.0), Percent,
                mergeKey: "fx.reverb.mix", destination: WaveModDestination.FxReverb)),
        ]).WithDisplay(sound => InstrumentEffectDisplays.Reverb(((WaveParameters)sound).Effects.Reverb, Culture)),
    ];
}
