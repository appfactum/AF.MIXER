using AF.Mixer.Dsp.Vocoder;
using static AF.Mixer.Dsp.Instruments.MonoSynth.MonoModulationDestination;
using Src = AF.Mixer.Dsp.Instruments.MonoSynth.MonoModulationSource;

namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Vocoder-Klänge des AF Mono. Welche Stimme spricht, gehört zur Spur; ohne Wahl spricht ein mitgelieferter Satz.
/// </summary>
public static partial class MonoSynthPresets
{
    /// <summary>Vocoder-Klänge.</summary>
    public static IReadOnlyList<MonoSynthPreset> VocoderPresets { get; } =
    [
        Vocoder("mono.vocoder-talking-robot", "Talking Robot", "Sprechender Roboter", () => carrier(3.6, 0.0)
            .voice(vocoder => { vocoder.BandCount = 16; vocoder.Character = VocoderCharacter.Classic; vocoder.Width = 0.0; vocoder.ReleaseMilliseconds = 14.0; })
            .AmpEnv(2.0, 300.0, 1.0, 60.0).Out(-23.0, drift: 0.0)),
        Vocoder("mono.vocoder-sung-lead", "Sung Lead", "Gesungener Lead", () => carrier(2.0, 7.0)
            .voice(vocoder => { vocoder.BandCount = 20; vocoder.PitchMode = VocoderPitchMode.Voice; vocoder.PitchOctave = 0; vocoder.PitchSnap = 0.9; })
            .AmpEnv(4.0, 300.0, 1.0, 180.0).Out(-23.0, 0.4)),
        Vocoder("mono.vocoder-hard-tune", "Hard Snap", "Hart eingerastet", () => carrier(2.0, 9.0)
            .voice(vocoder => { vocoder.BandCount = 32; vocoder.PitchMode = VocoderPitchMode.Voice; vocoder.PitchOctave = 0; vocoder.PitchSnap = 1.0; vocoder.Clarity = 0.85; })
            .AmpEnv(2.0, 300.0, 1.0, 120.0).Out(-23.0, 0.5)),
        Vocoder("mono.vocoder-electro-bass", "Electro Bass", "Electro-Bass", () => carrier(2.6, 4.0, octave: -1).Sub(0.35)
            .voice(vocoder => { vocoder.BandCount = 12; vocoder.Character = VocoderCharacter.Classic; vocoder.Unvoiced = 0.5; vocoder.Original = 0.15; vocoder.ReleaseMilliseconds = 25.0; })
            .AmpEnv(1.0, 400.0, 1.0, 80.0).Out(-23.0)),
        Vocoder("mono.vocoder-giant-bass", "Speaking Giant", "Sprechender Riese", () => carrier(2.0, 6.0, octave: -1).Sub(0.5)
            .voice(vocoder => { vocoder.FormantSemitones = -7.0; vocoder.Unvoiced = 0.4; vocoder.ReleaseMilliseconds = 45.0; })
            .AmpEnv(6.0, 400.0, 1.0, 250.0).Out(-23.0, 0.3, OutputColor.Warm)),
        Vocoder("mono.vocoder-chatterbox", "Chatterbox", "Plappermaul", () => carrier(3.0, 0.0, octave: 1)
            .voice(vocoder => { vocoder.FormantSemitones = 6.0; vocoder.ReleaseMilliseconds = 12.0; vocoder.AttackMilliseconds = 1.5; vocoder.Clarity = 0.85; })
            .AmpEnv(1.0, 200.0, 1.0, 70.0).Out(-23.0)),
        Vocoder("mono.vocoder-expressive", "Keys with Feeling", "Tasten mit Gefühl", () => carrier(2.0, 8.0).Glide(60.0)
            .voice(vocoder => { vocoder.BandCount = 20; vocoder.PitchMode = VocoderPitchMode.KeysWithExpression; vocoder.Width = 0.4; vocoder.ReleaseMilliseconds = 30.0; })
            .AmpEnv(5.0, 300.0, 1.0, 260.0).Out(-23.0, 0.4)),
        Vocoder("mono.vocoder-voice-wah", "Voice Wah", "Stimm-Wah", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, -1).Osc(1, 3.0, -1, 0.7, 6.0).Filter(260.0, 0.6, 2.2)
            .With(sound => { sound.Vocoder.ModulationAttackMilliseconds = 6.0; sound.Vocoder.ModulationReleaseMilliseconds = 110.0; })
            .Mod(0, Src.VoiceLevel, Cutoff, 0.7).Mod(1, Src.VoiceUnvoiced, NoiseLevel, 0.3)
            .AmpEnv(2.0, 400.0, 1.0, 140.0).Out(-8.0)),
        Vocoder("mono.vocoder-noise-ghost", "Ghost Whisper", "Geisterflüstern", () => MonoPresetKit.Sound()
            .Osc(0, 2.0, 0, 0.25).Noise(0.8).Filter(16_000.0, 0.0, 1.0)
            .voice(vocoder => { vocoder.BandCount = 32; vocoder.Character = VocoderCharacter.Soft; vocoder.ReleaseMilliseconds = 120.0; vocoder.Width = 0.8; })
            .AmpEnv(80.0, 500.0, 1.0, 600.0).Out(-10.0, 0.6)),
        Vocoder("mono.vocoder-scrambled", "Scrambled Radio", "Verdrehter Funk", () => carrier(4.0, 0.0).Mix(0.3)
            .voice(vocoder => { vocoder.BandCount = 12; vocoder.Mapping = VocoderBandMapping.Shuffled; vocoder.Character = VocoderCharacter.Classic; })
            .Lfo(1, MonoLfoWaveform.SampleAndHold, 6.0, Eighth).Mod(0, Src.Lfo1, VocoderFormant, 0.35)
            .AmpEnv(2.0, 300.0, 1.0, 90.0).Out(-23.0, color: OutputColor.Tape)),
    ];

    // Träger: zwei leicht verstimmte helle Wellen, Filter offen und ohne eigene Bewegung.
    private static MonoSynthParameters carrier(double shape, double detuneCents, int octave = 0)
        => MonoPresetKit.Sound().Osc(0, shape, octave).Osc(1, 2.0, octave, 0.8, detuneCents).Noise(0.03).Filter(16_000.0, 0.0, 1.0, FilterCharacter.Curtis);

    // Vocoder einschalten und einstellen.
    private static MonoSynthParameters voice(this MonoSynthParameters sound, Action<VocoderSettings> configure)
    {
        sound.Vocoder.IsEnabled = true;
        configure(sound.Vocoder);
        return sound;
    }

    // Pad: rechts wandert der Formant nach oben, oben verschwimmen die Bänder, Druck bringt Zischlaute.
    private static MonoSynthPreset Vocoder(string identifier, string english, string german, Func<MonoSynthParameters> factory)
        => new(identifier, new LocalizedName(english, german), () => factory()
            .Pad(PadAxis.X, 0, VocoderFormant, 0.5).Pad(PadAxis.Y, 0, VocoderClarity, -0.6).Pad(PadAxis.Z, 0, VocoderUnvoiced, 0.5), MonoPresetCategories.Vocoder);
}
