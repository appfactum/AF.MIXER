using static AF.Mixer.Dsp.Instruments.MonoSynth.MonoModulationDestination;
using Src = AF.Mixer.Dsp.Instruments.MonoSynth.MonoModulationSource;

namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Die weiteren Werks-Klänge des AF Mono (Etappe A6), nach Klangrolle benannt. Jeder Klang bringt eine Pad-Belegung
/// mit – eine eigene oder die seiner Kategorie (<see cref="MonoPresetKit.Finish"/>).
/// </summary>
public static partial class MonoSynthPresets
{
    private const int Eighth = 10;
    private const int Sixteenth = 13;
    private const int DottedEighth = 8;

    /// <summary>Weitere Bässe.</summary>
    public static IReadOnlyList<MonoSynthPreset> MoreBasses { get; } =
    [
        Bass("mono.round-bass", "Round Bass", "Runder Bass", () => MonoPresetKit.Sound()
            .Osc(0, 0.6, -1).Osc(1, 2.0, -1, 0.5, -4.0).Sub(0.45)
            .Filter(320.0, 0.15, 1.8).FilterEnv(1.4, 1.0, 280.0, 0.2, 150.0)
            .AmpEnv(1.0, 600.0, 0.9, 90.0).Glide(25.0).Out(-5.5, drift: 0.3)),
        Bass("mono.rubber-bass", "Rubber Bass", "Gummi-Bass", () => MonoPresetKit.Sound()
            .Osc(0, 3.0, -1, pulseWidth: 0.35).Osc(1, 2.0, -1, 0.6, 6.0)
            .Filter(140.0, 0.55, 2.4).FilterEnv(3.6, 1.0, 180.0, 0.0, 120.0)
            .AmpEnv(1.0, 450.0, 0.75, 80.0).Glide(40.0).Out(-1.0)),
        Bass("mono.pluck-bass", "Pluck Bass", "Zupf-Bass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(2, 0.0, -2, 0.5)
            .Filter(200.0, 0.3, 2.0).FilterEnv(3.0, 0.5, 140.0, 0.0, 100.0)
            .AmpEnv(0.5, 420.0, 0.2, 200.0).With(sound => sound.LegatoRetriggersEnvelopes = true).Out(2.5)),
        Bass("mono.deep-reese", "Deep Beating Bass", "Tiefer Schwebebass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 2.0, -1, 1.0, 14.0).Osc(2, 2.0, -2, 0.4, -9.0)
            .Mix(0.35).Filter(420.0, 0.2, 2.0).FilterEnv(0.6, 20.0, 800.0, 0.6, 300.0)
            .AmpEnv(4.0, 900.0, 0.95, 160.0).Glide(60.0).Out(-11.5, 0.4, OutputColor.Warm, 0.5)),
        Bass("mono.funk-pulse", "Funk Pulse Bass", "Funk-Pulsbass", () => MonoPresetKit.Sound()
            .Osc(0, 3.4, -1, pulseWidth: 0.3).Sub(0.3)
            .Filter(260.0, 0.45, 2.0).FilterEnv(2.6, 0.5, 160.0, 0.1, 90.0)
            .AmpEnv(0.5, 300.0, 0.6, 60.0).With(sound => sound.VelocityToFilterOctaves = 1.5).Out(-1.5)),
        Bass("mono.sub-thump", "Sub Thump", "Sub mit Schub", () => MonoPresetKit.Sound()
            .Sine(0, -1).Osc(1, 0.0, -1, 0.3)
            .Filter(700.0, 0.0, 1.4).FilterEnv(0.0, 1.0, 200.0, 0.0, 100.0)
            .AmpEnv(1.0, 700.0, 0.8, 110.0).Mod(2, Src.AmplitudeEnvelope, Pitch, 0.03).Out(-10.0, drift: 0.1)),
        Bass("mono.growl-bass", "Growl Bass", "Knurr-Bass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 2.6, -1, 0.8, -8.0).Mix(0.6, 0.35)
            .Filter(380.0, 0.5, 3.0, FilterCharacter.Ms).With(sound => { sound.HighPassCutoffHz = 60.0; sound.HighPassResonance = 0.3; })
            .FilterEnv(2.0, 2.0, 260.0, 0.2, 140.0).AmpEnv(1.0, 500.0, 0.85, 100.0).Glide(35.0).Out(-11.5, color: OutputColor.Tape)
            .Pad(PadAxis.X, 0, Cutoff, 0.8).Pad(PadAxis.Y, 0, Feedback, 1.0).Pad(PadAxis.Y, 1, HighPassCutoff, 0.6).Pad(PadAxis.Z, 0, Resonance, 0.8)),
        Bass("mono.wide-saw-bass", "Wide Saw Bass", "Breiter Sägezahnbass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 2.0, -1, 0.9, 11.0).Osc(2, 2.0, -1, 0.9, -11.0).Sub(0.35)
            .Filter(600.0, 0.25, 1.8).FilterEnv(1.8, 1.0, 380.0, 0.3, 180.0)
            .AmpEnv(1.0, 600.0, 0.9, 120.0).Out(-5.5, 0.7, OutputColor.Warm)),
        Bass("mono.wobble-bass", "Wobble Bass", "Wobbel-Bass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 3.0, -1, 0.7, 5.0).Sub(0.4).Mix(0.4)
            .Filter(220.0, 0.5, 2.4).AmpEnv(1.0, 500.0, 0.95, 100.0)
            .Lfo(1, MonoLfoWaveform.Sine, 4.0, Eighth, keyReset: true).Mod(0, Src.Lfo1, Cutoff, 0.4)
            .Pad(PadAxis.X, 0, Lfo1Rate, 1.0).Pad(PadAxis.Y, 0, Cutoff, 0.8).Pad(PadAxis.Y, 1, Resonance, 0.6).Pad(PadAxis.Z, 0, MixerDrive, 1.0)
            .Out(-11.5)),
        Bass("mono.octave-duo-bass", "Octave Duo Bass", "Oktav-Duo-Bass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 3.0, 0, 0.7).Osc(2, 3.0, 0, 0.4, 6.0)
            .Filter(500.0, 0.3, 1.8).FilterEnv(2.0, 1.0, 300.0, 0.3, 150.0)
            .AmpEnv(1.0, 500.0, 0.85, 100.0).With(sound => sound.IsDuoMode = true).Out(-8.5)),
        Bass("mono.smooth-bass", "Smooth Bass", "Glatter Bass", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 0.0, -1, 0.6, -5.0)
            .Filter(450.0, 0.35, 1.6, FilterCharacter.Curtis).FilterEnv(1.6, 2.0, 450.0, 0.35, 200.0)
            .AmpEnv(2.0, 700.0, 0.9, 140.0).Glide(45.0).Out(-7.5)),
    ];

    /// <summary>Weitere Solo-Klänge.</summary>
    public static IReadOnlyList<MonoSynthPreset> MoreLeads { get; } =
    [
        Lead("mono.singing-lead", "Singing Lead", "Singender Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.8, 7.0).Filter(1_800.0, 0.55, 1.6, FilterCharacter.Curtis, 0.7)
            .FilterEnv(1.0, 30.0, 600.0, 0.5, 300.0).AmpEnv(8.0, 300.0, 0.9, 320.0).Glide(80.0, GlideMode.Always)
            .Lfo(1, MonoLfoWaveform.Sine, 5.2, fadeMilliseconds: 700.0, keyReset: true).Mod(0, Src.Lfo1, Pitch, 0.009).Out(-6.5)),
        Lead("mono.square-lead", "Square Lead", "Rechteck-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 3.0).Osc(1, 3.0, 1, 0.4, -6.0).Filter(2_400.0, 0.2, 1.8, keyTracking: 0.6)
            .FilterEnv(1.2, 5.0, 300.0, 0.6, 200.0).AmpEnv(3.0, 200.0, 0.9, 180.0).Glide(40.0).Out(-13.0)),
        Lead("mono.fifth-lead", "Fifth Lead", "Quinten-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.75, 4.0, 7).Filter(1_600.0, 0.35, 1.8, keyTracking: 0.6)
            .FilterEnv(1.8, 10.0, 400.0, 0.4, 250.0).AmpEnv(4.0, 300.0, 0.85, 220.0).Glide(50.0).Out(-7.0)),
        Lead("mono.screaming-sync", "Screaming Sync", "Kreischender Sync", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.9, 0.0, 9).With(sound => sound.Oscillator2Sync = true).Mix(0.5)
            .Filter(2_200.0, 0.5, 2.6, FilterCharacter.Ms, 0.6).With(sound => { sound.HighPassCutoffHz = 250.0; sound.HighPassResonance = 0.4; })
            .FilterEnv(1.5, 5.0, 500.0, 0.4, 250.0).AmpEnv(3.0, 300.0, 0.9, 200.0)
            .Mod(0, Src.FilterEnvelope, Oscillator2Pitch, 0.4).Pad(PadAxis.X, 0, Oscillator2Pitch, 1.0).Pad(PadAxis.Y, 0, Cutoff, 0.8)
            .Pad(PadAxis.Y, 1, HighPassCutoff, 0.6).Pad(PadAxis.Z, 0, Resonance, 0.8).Out(-12.5, color: OutputColor.Tape)),
        Lead("mono.soft-flute", "Soft Flute Lead", "Weicher Flöten-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 0.0).Osc(1, 0.0, 1, 0.25, 3.0).Noise(0.12, NoiseColor.Pink).Filter(1_400.0, 0.1, 1.2, keyTracking: 0.8)
            .FilterEnv(0.8, 60.0, 400.0, 0.6, 300.0).AmpEnv(60.0, 300.0, 0.85, 260.0).Glide(60.0)
            .Lfo(1, MonoLfoWaveform.Sine, 4.6, fadeMilliseconds: 900.0).Mod(0, Src.Lfo1, Pitch, 0.006)
            .Pad(PadAxis.X, 0, Cutoff, 0.7).Pad(PadAxis.Y, 0, NoiseLevel, 0.8).Pad(PadAxis.Z, 0, Pitch, 0.04).Out(-7.0, drift: 0.5)),
        Lead("mono.brass-lead", "Brass Lead", "Blech-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.8, -6.0).Filter(700.0, 0.2, 2.0, keyTracking: 0.7)
            .FilterEnv(2.6, 60.0, 500.0, 0.45, 300.0).AmpEnv(20.0, 300.0, 0.9, 260.0).Out(-9.0)),
        Lead("mono.duo-lead", "Duo Lead", "Duo-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 3.0, 0, 0.8).Osc(2, 2.0, 0, 0.5, 5.0).Filter(1_500.0, 0.35, 1.8, keyTracking: 0.6)
            .FilterEnv(1.4, 10.0, 450.0, 0.45, 260.0).AmpEnv(4.0, 300.0, 0.9, 250.0).With(sound => sound.IsDuoMode = true).Glide(40.0).Out(-8.5)),
        Lead("mono.glide-lead", "Glide Lead", "Gleit-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.4).Osc(1, 2.4, 0, 0.7, 8.0).Filter(1_300.0, 0.4, 2.0, keyTracking: 0.7)
            .FilterEnv(1.2, 10.0, 600.0, 0.5, 300.0).AmpEnv(5.0, 300.0, 0.9, 300.0).Glide(260.0, GlideMode.Always, GlideCurve.LinearTime).Out(0.0)),
        Lead("mono.tape-lead", "Tape Lead", "Band-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 3.0, -1, 0.5, -4.0).Mix(0.4).Filter(1_700.0, 0.3, 2.2, keyTracking: 0.6)
            .FilterEnv(1.0, 5.0, 400.0, 0.5, 250.0).AmpEnv(4.0, 300.0, 0.9, 240.0).Glide(50.0).Out(-12.0, 0.3, OutputColor.Tape, 0.7)),
        Lead("mono.ring-lead", "Ring Lead", "Ring-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, 0, 0.7).Osc(1, 3.0, 0, 0.4, 0.0, 5).Mix(0.2, 0.0, 0.7).Filter(2_600.0, 0.25, 1.6, keyTracking: 0.6)
            .FilterEnv(0.8, 5.0, 300.0, 0.6, 200.0).AmpEnv(3.0, 300.0, 0.85, 220.0)
            .Pad(PadAxis.X, 0, Oscillator2Pitch, 1.0).Pad(PadAxis.Y, 0, Cutoff, 0.8).Pad(PadAxis.Z, 0, Oscillator1Level, 0.8).Out(-11.0)),
        Lead("mono.pwm-lead", "PWM Lead", "PWM-Lead", () => MonoPresetKit.Sound()
            .Osc(0, 3.0).Osc(1, 3.0, 0, 0.8, 6.0).Filter(1_900.0, 0.25, 1.6, keyTracking: 0.6)
            .FilterEnv(1.0, 5.0, 400.0, 0.55, 250.0).AmpEnv(4.0, 300.0, 0.9, 260.0)
            .Lfo(1, MonoLfoWaveform.Triangle, 0.8).Mod(0, Src.Lfo1, PulseWidth, 0.7).Out(-11.5, 0.4)),
    ];

    /// <summary>Weitere Sequenzen.</summary>
    public static IReadOnlyList<MonoSynthPreset> MoreSequences { get; } =
    [
        Sequence("mono.bouncing-sequence", "Bouncing Sequence", "Hüpfende Sequenz", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 3.0, -1, 0.5, 5.0).Filter(300.0, 0.6, 2.0).FilterEnv(3.4, 0.5, 160.0, 0.0, 100.0)
            .AmpEnv(0.5, 260.0, 0.2, 120.0).With(sound => sound.LegatoRetriggersEnvelopes = true).Out(2.5)),
        Sequence("mono.arp-pluck", "Arpeggio Pluck", "Arpeggio-Zupfer", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 3.0, 1, 0.3).Filter(500.0, 0.35, 1.6, keyTracking: 0.7).FilterEnv(3.2, 0.5, 200.0, 0.0, 150.0)
            .AmpEnv(0.5, 380.0, 0.0, 250.0).With(sound => sound.LegatoRetriggersEnvelopes = true).Out(5.5, 0.5)),
        Sequence("mono.dark-sequence", "Dark Sequence", "Dunkle Sequenz", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 2.0, -1, 0.7, -7.0).Sub(0.3).Filter(160.0, 0.45, 2.4).FilterEnv(2.6, 1.0, 220.0, 0.05, 120.0)
            .AmpEnv(1.0, 350.0, 0.3, 120.0).With(sound => sound.LegatoRetriggersEnvelopes = true).Out(1.0, color: OutputColor.Warm)),
        Sequence("mono.resonant-steps", "Resonant Steps", "Resonante Schritte", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Filter(240.0, 0.85, 1.8).FilterEnv(3.0, 0.5, 180.0, 0.05, 120.0)
            .AmpEnv(0.5, 300.0, 0.2, 100.0).Glide(30.0).With(sound => sound.VelocityToFilterOctaves = 2.0).Out(2.0)),
        Sequence("mono.glass-sequence", "Glass Sequence", "Gläserne Sequenz", () => MonoPresetKit.Sound()
            .Sine(0, 1, 0.6).Osc(1, 0.0, 0, 0.8, 3.0).With(sound => sound.Oscillator2FmAmount = 0.35)
            .Filter(4_000.0, 0.1, 1.2, keyTracking: 0.8).AmpEnv(0.5, 500.0, 0.0, 400.0)
            .Mod(2, Src.AmplitudeEnvelope, Oscillator2Fm, 0.4).With(sound => sound.LegatoRetriggersEnvelopes = true).Out(2.5, 0.6)),
        Sequence("mono.pulse-sequence", "Pulse Sequence", "Puls-Sequenz", () => MonoPresetKit.Sound()
            .Osc(0, 3.2, -1, pulseWidth: 0.35).Filter(320.0, 0.3, 1.6, keyTracking: 0.9).FilterEnv(2.4, 0.5, 150.0, 0.1, 100.0)
            .AmpEnv(0.5, 300.0, 0.7, 100.0).With(sound => sound.LegatoRetriggersEnvelopes = true)
            .Lfo(1, MonoLfoWaveform.Triangle, 0.3).Mod(0, Src.Lfo1, PulseWidth, 0.5).Out(-8.0)),
        Sequence("mono.bandpass-steps", "Bandpass Steps", "Bandpass-Schritte", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.6, 9.0).Filter(700.0, 0.45, 1.6, FilterCharacter.Multimode, 0.3)
            .With(sound => sound.MultimodeMorph = 1.0).FilterEnv(2.0, 0.5, 180.0, 0.1, 120.0)
            .AmpEnv(0.5, 300.0, 0.4, 140.0).With(sound => sound.LegatoRetriggersEnvelopes = true).Out(-1.0)),
        Sequence("mono.hollow-sequence", "Hollow Sequence", "Hohle Sequenz", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 3.0, -1, 0.6, -5.0).Filter(900.0, 0.5, 1.6, FilterCharacter.Multimode, 0.5)
            .With(sound => sound.MultimodeMorph = 3.0).FilterEnv(1.6, 0.5, 220.0, 0.2, 120.0)
            .AmpEnv(0.5, 300.0, 0.3, 120.0).With(sound => sound.LegatoRetriggersEnvelopes = true)
            .Pad(PadAxis.X, 0, Cutoff, 0.8).Pad(PadAxis.Y, 0, MultimodeMorph, -1.0).Pad(PadAxis.Z, 0, Resonance, 0.8).Out(-3.0)),
    ];

    /// <summary>Weitere Flächen und Drones.</summary>
    public static IReadOnlyList<MonoSynthPreset> MorePadsAndDrones { get; } =
    [
        PadDrone("mono.warm-swell", "Warm Swell", "Warmes Anschwellen", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.9, 9.0).Osc(2, 2.0, -1, 0.6, -6.0).Filter(700.0, 0.2, 1.6)
            .FilterEnv(1.6, 700.0, 1_500.0, 0.6, 1_200.0).AmpEnv(600.0, 1_000.0, 1.0, 1_200.0).Out(-6.5, 0.8, OutputColor.Warm, 0.6)),
        PadDrone("mono.evolving-drone", "Evolving Drone", "Wandelnder Drone", () => MonoPresetKit.Sound()
            .Osc(0, 1.0, -1).Osc(1, 2.5, -1, 0.8, 7.0).Osc(2, 3.0, 0, 0.4, -4.0).Filter(500.0, 0.45, 1.8)
            .AmpEnv(500.0, 1_000.0, 1.0, 2_000.0)
            .Lfo(1, MonoLfoWaveform.SmoothRandom, 0.15).Lfo(2, MonoLfoWaveform.Triangle, 0.07)
            .Mod(0, Src.Lfo1, Cutoff, 0.25).Mod(1, Src.Lfo2, Shape, 0.5).Out(-4.5, 0.9, drift: 0.7)),
        PadDrone("mono.dark-drone", "Dark Drone", "Dunkler Drone", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -2).Osc(1, 2.0, -2, 0.8, -12.0).Osc(2, 0.0, 0, 0.0).Sub(0.4, SubOscillatorMode.SquareTwoOctavesDown)
            .With(sound => sound.Oscillators[2].IsLowRange = true).Filter(260.0, 0.55, 2.4).AmpEnv(400.0, 1_000.0, 1.0, 2_000.0)
            .Mod(0, Src.Oscillator3, Cutoff, 0.15).Out(-5.5, 0.5, OutputColor.Tape, 0.6)),
        PadDrone("mono.wide-strings", "Wide Strings", "Breite Saiten", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 1.0, 12.0).Osc(2, 2.0, 0, 1.0, -12.0).Filter(1_800.0, 0.15, 1.4, keyTracking: 0.6)
            .FilterEnv(0.6, 400.0, 1_000.0, 0.7, 900.0).AmpEnv(450.0, 900.0, 1.0, 1_100.0)
            .Lfo(1, MonoLfoWaveform.Triangle, 5.5, fadeMilliseconds: 1_200.0).Mod(0, Src.Lfo1, Pitch, 0.004).Out(-6.5, 1.0, OutputColor.Warm, 0.6)),
        PadDrone("mono.breathing-pad", "Breathing Pad", "Atmende Fläche", () => MonoPresetKit.Sound()
            .Osc(0, 1.2).Osc(1, 2.0, 0, 0.7, 6.0).Noise(0.1, NoiseColor.Pink).Filter(600.0, 0.35, 1.6)
            .FilterEnv(2.0, 900.0, 1_400.0, 0.0, 1_000.0).With(sound => sound.FilterEnvelope.IsLooping = true)
            .AmpEnv(500.0, 1_000.0, 1.0, 1_400.0).Out(-6.5, 0.7)),
        PadDrone("mono.morph-pad", "Morph Pad", "Morph-Fläche", MorphPad),
        PadDrone("mono.vowel-pad", "Vowel Pad", "Vokal-Fläche", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.8, 7.0).Filter(800.0, 0.7, 1.4, FilterCharacter.Multimode, 0.3)
            .With(sound => sound.MultimodeMorph = 1.0).AmpEnv(400.0, 900.0, 1.0, 1_100.0)
            .Lfo(1, MonoLfoWaveform.SmoothRandom, 0.4).Mod(0, Src.Lfo1, Cutoff, 0.18)
            .Pad(PadAxis.X, 0, Cutoff, 0.7).Pad(PadAxis.Y, 0, Lfo1Rate, 1.0).Pad(PadAxis.Z, 0, Resonance, 0.6).Out(-9.5, 0.8)),
    ];

    /// <summary>Schlagzeug-Klänge.</summary>
    public static IReadOnlyList<MonoSynthPreset> PercussionPresets { get; } =
    [
        Percussion("mono.analog-kick", "Analog Kick", "Analoge Bassdrum", () => MonoPresetKit.Sound()
            .Sine(0, -1).Filter(2_000.0, 0.0, 1.8).FilterEnv(0.0, 0.5, 70.0, 0.0, 60.0)
            .AmpEnv(0.5, 380.0, 0.0, 200.0).Mod(2, Src.FilterEnvelope, Pitch, 1.0).Retrigger()
            .Pad(PadAxis.X, 0, FilterDrive, 1.0).Pad(PadAxis.Y, 0, Pitch, 0.5).Pad(PadAxis.Z, 0, NoiseLevel, 0.6).Out(-2.5, drift: 0.1)),
        Percussion("mono.analog-tom", "Analog Tom", "Analoge Tom", () => MonoPresetKit.Sound()
            .Sine(0).Osc(1, 0.0, 0, 0.3).Noise(0.05).Filter(1_500.0, 0.1, 1.6).FilterEnv(0.0, 0.5, 120.0, 0.0, 80.0)
            .AmpEnv(0.5, 500.0, 0.0, 300.0).Mod(2, Src.FilterEnvelope, Pitch, 0.4).Retrigger().Out(0.0, drift: 0.2)),
        Percussion("mono.noise-snare", "Noise Snare", "Rausch-Snare", () => MonoPresetKit.Sound()
            .Osc(0, 0.0, 0, 0.5).Noise(1.0).Filter(3_500.0, 0.25, 1.6, FilterCharacter.Multimode, 0.0)
            .With(sound => sound.MultimodeMorph = 1.4).FilterEnv(1.0, 0.5, 120.0, 0.0, 100.0)
            .AmpEnv(0.5, 220.0, 0.0, 150.0).Mod(2, Src.FilterEnvelope, Pitch, 0.3).Retrigger().Out(10.5, drift: 0.1)),
        Percussion("mono.hi-hat", "Hi-Hat", "Hi-Hat", () => MonoPresetKit.Sound()
            .Osc(0, 3.0, 2, 0.0).Noise(1.0).Filter(7_000.0, 0.3, 1.2, FilterCharacter.Multimode, 0.0)
            .With(sound => sound.MultimodeMorph = 2.0).AmpEnv(0.5, 150.0, 0.0, 90.0).Retrigger()
            .Pad(PadAxis.X, 0, Cutoff, 0.6).Pad(PadAxis.Y, 0, MultimodeMorph, -0.7).Pad(PadAxis.Z, 0, Resonance, 1.0).Out(6.0, drift: 0.0)),
        Percussion("mono.clave", "Clave", "Klangholz", () => MonoPresetKit.Sound()
            .Osc(0, 0.0, 1).Filter(2_500.0, 0.85, 1.4, keyTracking: 1.0).FilterEnv(1.0, 0.5, 70.0, 0.0, 60.0)
            .AmpEnv(0.5, 320.0, 0.0, 160.0).Retrigger().Out(5.5, drift: 0.0)),
        Percussion("mono.zap", "Zap", "Zap", () => MonoPresetKit.Sound()
            .Osc(0, 3.0).Filter(3_000.0, 0.5, 2.0).FilterEnv(2.0, 0.5, 90.0, 0.0, 80.0)
            .AmpEnv(0.5, 200.0, 0.0, 120.0).Mod(2, Src.FilterEnvelope, Pitch, 1.6).Retrigger().Out(0.0)),
    ];

    /// <summary>Effekte.</summary>
    public static IReadOnlyList<MonoSynthPreset> EffectPresets { get; } =
    [
        Effect("mono.siren", "Siren", "Sirene", () => MonoPresetKit.Sound()
            .Osc(0, 0.5).Osc(1, 2.0, 0, 0.3, 5.0).Filter(3_000.0, 0.3, 1.6).AmpEnv(20.0, 300.0, 1.0, 300.0)
            .Lfo(1, MonoLfoWaveform.Triangle, 0.5, keyReset: true).Mod(0, Src.Lfo1, Pitch, 0.25)
            .Pad(PadAxis.X, 0, Lfo1Rate, 1.0).Pad(PadAxis.Y, 0, Pitch, 1.0).Pad(PadAxis.Z, 0, Cutoff, -0.4).Out(-7.5)),
        Effect("mono.laser", "Laser", "Laser", () => MonoPresetKit.Sound()
            .Osc(0, 3.0, 1).Osc(1, 2.0, 1, 0.5, 15.0).Filter(5_000.0, 0.6, 1.8).FilterEnv(0.0, 0.5, 250.0, 0.0, 100.0)
            .AmpEnv(0.5, 350.0, 0.0, 150.0).Mod(2, Src.FilterEnvelope, Pitch, 1.5).Retrigger().Out(-0.5)),
        Effect("mono.wind", "Wind", "Wind", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, 0, 0.0).Noise(1.0, NoiseColor.Pink).Filter(900.0, 0.75, 1.4, FilterCharacter.Multimode, 0.0)
            .With(sound => sound.MultimodeMorph = 1.0).AmpEnv(500.0, 1_000.0, 1.0, 1_500.0)
            .Lfo(1, MonoLfoWaveform.SmoothRandom, 0.3).Mod(0, Src.Lfo1, Cutoff, 0.35)
            .Pad(PadAxis.X, 0, Cutoff, 0.8).Pad(PadAxis.Y, 0, Lfo1Rate, 1.0).Pad(PadAxis.Z, 0, Resonance, 0.6).Out(-5.5, 1.0)),
        Effect("mono.random-bleeps", "Random Bleeps", "Zufalls-Piepser", () => MonoPresetKit.Sound()
            .Osc(0, 3.0).Filter(1_200.0, 0.75, 1.6).AmpEnv(1.0, 300.0, 0.9, 200.0)
            .Lfo(1, MonoLfoWaveform.SampleAndHold, 8.0, Sixteenth).Mod(0, Src.Lfo1, Pitch, 0.25).Mod(1, Src.Lfo1, Cutoff, 0.3)
            .Pad(PadAxis.X, 0, Lfo1Rate, 1.0).Pad(PadAxis.Y, 0, Resonance, 0.6).Pad(PadAxis.Z, 0, Cutoff, 0.8).Out(-12.5, 0.5)),
        Effect("mono.feedback-howl", "Feedback Howl", "Rückkopplungsheulen", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1, 0.6).Mix(0.6, 0.85).Filter(900.0, 0.8, 2.6).AmpEnv(200.0, 800.0, 1.0, 900.0)
            .Lfo(1, MonoLfoWaveform.SmoothRandom, 0.5).Mod(0, Src.Lfo1, Cutoff, 0.2).Out(-12.0, 0.4, OutputColor.Tape, 0.6)),
        Effect("mono.ring-bells", "Ring Bells", "Ring-Glocken", () => MonoPresetKit.Sound()
            .Sine(0, 0, 0.8).Osc(1, 0.0, 1, 0.6, 0.0, 6).Mix(0.0, 0.0, 1.0).Filter(6_000.0, 0.1, 1.2, keyTracking: 0.8)
            .AmpEnv(0.5, 1_200.0, 0.0, 1_000.0).Retrigger()
            .Pad(PadAxis.X, 0, Oscillator2Pitch, 0.6).Pad(PadAxis.Y, 0, Cutoff, -0.8).Pad(PadAxis.Z, 0, Feedback, 0.6).Out(1.5, 0.6)),
        Effect("mono.rising-sweep", "Rising Sweep", "Aufsteigender Sweep", () => MonoPresetKit.Sound()
            .Osc(0, 2.0).Osc(1, 2.0, 0, 0.9, 10.0).Noise(0.3).Filter(150.0, 0.6, 1.8)
            .FilterEnv(6.0, 900.0, 200.0, 1.0, 600.0).AmpEnv(300.0, 300.0, 1.0, 600.0).Out(-6.5, 0.8)),
        Effect("mono.alarm", "Alarm", "Alarm", () => MonoPresetKit.Sound()
            .Osc(0, 3.0).Filter(2_500.0, 0.3, 1.8).AmpEnv(1.0, 200.0, 1.0, 100.0)
            .Lfo(1, MonoLfoWaveform.Square, 4.0, Eighth, keyReset: true).Mod(0, Src.Lfo1, Pitch, 0.08).Out(-15.0)),
        Effect("mono.bubbles", "Bubbles", "Blubbern", () => MonoPresetKit.Sound()
            .Sine(0, 1).Osc(1, 0.0, 1, 0.3).Filter(3_000.0, 0.4, 1.4).AmpEnv(5.0, 300.0, 0.9, 300.0)
            .Lfo(1, MonoLfoWaveform.SampleAndHold, 12.0).Lfo(2, MonoLfoWaveform.SawUp, 12.0)
            .Mod(0, Src.Lfo1, Pitch, 0.3).Mod(1, Src.Lfo2, Pitch, 0.1)
            .Pad(PadAxis.X, 0, Lfo1Rate, 1.0).Pad(PadAxis.X, 1, Lfo2Rate, 1.0).Pad(PadAxis.Y, 0, Pitch, 0.8).Pad(PadAxis.Z, 0, Cutoff, -0.8).Out(-9.5, 0.7)),
        Effect("mono.machine-drone", "Machine Drone", "Maschinen-Drone", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 3.0, -1, 0.7, 3.0, 7).Osc(2, 0.0, 0, 0.0).With(sound => { sound.Oscillators[2].IsLowRange = true; sound.Oscillator2FmAmount = 0.3; })
            .Mix(0.5, 0.3).Filter(500.0, 0.5, 2.2).AmpEnv(300.0, 1_000.0, 1.0, 1_500.0)
            .Lfo(1, MonoLfoWaveform.SampleAndHold, 3.0, DottedEighth).Mod(0, Src.Lfo1, Cutoff, 0.2).Mod(1, Src.Oscillator3, Oscillator2Fm, 0.3)
            .Out(-12.0, 0.5, OutputColor.Tape, 0.6)),
    ];

    private static MonoSynthPreset Bass(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), factory, MonoPresetCategories.Bass);

    private static MonoSynthPreset Lead(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), factory, MonoPresetCategories.Lead);

    private static MonoSynthPreset Sequence(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), factory, MonoPresetCategories.Sequence);

    private static MonoSynthPreset PadDrone(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), factory, MonoPresetCategories.PadDrone);

    private static MonoSynthPreset Percussion(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), factory, MonoPresetCategories.Percussion);

    private static MonoSynthPreset Effect(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), factory, MonoPresetCategories.Effects);

    private static MonoSynthParameters Retrigger(this MonoSynthParameters sound)
    {
        sound.LegatoRetriggersEnvelopes = true;
        sound.GlideMode = GlideMode.Off;
        return sound;
    }

    // Morph-Fläche: dunkel und weich (links unten), hell und offen (rechts unten), bewegt (links oben), rau (rechts oben).
    private static MonoSynthParameters MorphPad()
    {
        static MonoSynthParameters Corner(double cutoffHz, double resonance, double shape, double drive, double lfoAmount)
            => MonoPresetKit.Sound()
                .Osc(0, shape).Osc(1, shape, 0, 0.9, 9.0).Osc(2, 2.0, -1, 0.5, -5.0)
                .Filter(cutoffHz, resonance, 1.6).Mix(drive).AmpEnv(450.0, 1_000.0, 1.0, 1_300.0)
                .Lfo(1, MonoLfoWaveform.Triangle, 0.25).Mod(0, Src.Lfo1, Cutoff, lfoAmount).Out(-1.5, 0.8, OutputColor.Warm, 0.5);

        MonoSynthParameters sound = Corner(500.0, 0.2, 1.0, 0.0, 0.05);
        sound.MorphCorners =
        [
            Corner(350.0, 0.15, 0.6, 0.0, 0.03),
            Corner(3_000.0, 0.2, 2.0, 0.1, 0.05),
            Corner(700.0, 0.45, 1.4, 0.0, 0.3),
            Corner(2_200.0, 0.55, 3.0, 0.7, 0.15),
        ];
        sound.PadMode = PadMode.Morph;
        sound.PadX = 0.0;
        sound.PadY = 0.0;
        return sound.Pad(PadAxis.Z, 0, Resonance, 0.8);
    }
}
