using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Vocoder-Klänge von AF Poly: helle, dichte Träger, je Modell drei. Welche Stimme spricht, gehört zur Spur; ohne Wahl
/// spricht ein mitgelieferter Satz.
/// </summary>
public static partial class PolyPresets
{
    private static void AddVocoderPresets(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("poly.vocoder-machine-choir", "Machine Choir", "Chor der Maschinen", PolyPresetCategories.Vocoder, PolyModel.Jp8, sound =>
        {
            Carrier(sound, 9.0, noise: 0.05);
            Chorus(sound, PolyChorusMode.Ensemble, 0.5);
            Hall(sound, 0.2, 2.8);
            Voice(sound, bandCount: 32, width: 0.6, release: 45.0);
            Envelope(sound.AmplitudeEnvelope, 30.0, 500.0, 1.0, 500.0);
        }));

        presets.Add(Preset("poly.vocoder-robot-voice", "Robot Voice", "Roboterstimme", PolyPresetCategories.Vocoder, PolyModel.P5, sound =>
        {
            Carrier(sound, 0.0, pulse: 0.7);
            sound.Vintage = 0.0;
            Voice(sound, bandCount: 16, character: VocoderCharacter.Classic, width: 0.0, attack: 2.0, release: 14.0, clarity: 0.8);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 1.0, 60.0);
        }));

        presets.Add(Preset("poly.vocoder-whisper-strings", "Whispering Strings", "Flüsterstreicher", PolyPresetCategories.Vocoder, PolyModel.Ju60, sound =>
        {
            Carrier(sound, 6.0, noise: 0.35);
            Chorus(sound, PolyChorusMode.Two, 0.6);
            Hall(sound, 0.25, 3.2);
            Voice(sound, bandCount: 32, character: VocoderCharacter.Soft, unvoiced: 0.9, width: 0.7, release: 90.0, clarity: 0.45);
            Envelope(sound.AmplitudeEnvelope, 250.0, 800.0, 1.0, 900.0);
        }));

        presets.Add(Preset("poly.vocoder-old-school", "Old School, 12 Bands", "Alte Schule, 12 Bänder", PolyPresetCategories.Vocoder, PolyModel.Obx, sound =>
        {
            Carrier(sound, 7.0, pulse: 0.4);
            Chorus(sound, PolyChorusMode.One, 0.5);
            Voice(sound, bandCount: 12, character: VocoderCharacter.Classic, unvoiced: 0.6, width: 0.2, attack: 4.0, release: 30.0, clarity: 0.6);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 1.0, 150.0);
        }));

        presets.Add(Preset("poly.vocoder-giant", "Giant Voice", "Riesenstimme", PolyPresetCategories.Vocoder, PolyModel.Obx, sound =>
        {
            Carrier(sound, 12.0, noise: 0.08);
            sound.Oscillators[1].Octave = -1;
            sound.SubLevel = 0.5;
            Hall(sound, 0.2, 2.5);
            Voice(sound, bandCount: 20, formant: -6.0, unvoiced: 0.5, release: 40.0);
            Envelope(sound.AmplitudeEnvelope, 8.0, 500.0, 1.0, 300.0);
        }));

        presets.Add(Preset("poly.vocoder-tiny", "Tiny Voices", "Kleine Stimmen", PolyPresetCategories.Vocoder, PolyModel.Ju60, sound =>
        {
            Carrier(sound, 5.0, pulse: 0.5);
            Echo(sound, 0.15);
            Voice(sound, bandCount: 20, formant: 5.0, width: 0.6, release: 18.0);
            Envelope(sound.AmplitudeEnvelope, 3.0, 300.0, 1.0, 120.0);
        }));

        presets.Add(Preset("poly.vocoder-frozen-vowels", "Vowel Pad", "Vokalfläche", PolyPresetCategories.Vocoder, PolyModel.Jp8, sound =>
        {
            Carrier(sound, 10.0);
            Chorus(sound, PolyChorusMode.Ensemble, 0.6);
            Hall(sound, 0.35, 4.5);
            Voice(sound, bandCount: 20, character: VocoderCharacter.Soft, unvoiced: 0.25, width: 0.8, attack: 90.0, release: 700.0, clarity: 0.55);
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.12, isPerVoice: false);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.VocoderFormant, 0.15);
            Envelope(sound.AmplitudeEnvelope, 600.0, 1_000.0, 1.0, 1_800.0);
        }));

        presets.Add(Preset("poly.vocoder-dance", "Dance Hook", "Tanz-Hook", PolyPresetCategories.Vocoder, PolyModel.P5, sound =>
        {
            Carrier(sound, 11.0, noise: 0.05);
            Echo(sound, 0.18, WaveSyncDivision.DottedEighth, 0.3);
            Hall(sound, 0.12, 1.6);
            Voice(sound, bandCount: 20, unvoiced: 0.8, width: 0.5, attack: 2.0, release: 16.0, clarity: 0.85);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 1.0, 90.0);
        }));

        presets.Add(Preset("poly.vocoder-alien", "Alien Tongue", "Fremde Zunge", PolyPresetCategories.Vocoder, PolyModel.P5, sound =>
        {
            Carrier(sound, 14.0, noise: 0.1);
            sound.CrossModAmount = 0.1;
            Echo(sound, 0.2);
            Voice(sound, bandCount: 16, mapping: VocoderBandMapping.Shuffled, width: 0.8, release: 26.0, clarity: 0.8);
            Envelope(sound.AmplitudeEnvelope, 4.0, 400.0, 1.0, 250.0);
        }));

        presets.Add(Preset("poly.vocoder-mirror", "Mirror Speech", "Spiegelsprache", PolyPresetCategories.Vocoder, PolyModel.Obx, sound =>
        {
            Carrier(sound, 8.0, pulse: 0.3);
            Hall(sound, 0.25, 3.0);
            Voice(sound, bandCount: 20, mapping: VocoderBandMapping.Reversed, unvoiced: 0.4, width: 0.5, release: 60.0);
            Envelope(sound.AmplitudeEnvelope, 40.0, 500.0, 1.0, 600.0);
        }));

        presets.Add(Preset("poly.vocoder-breathing-pad", "Speaking Pad", "Sprechende Fläche", PolyPresetCategories.Vocoder, PolyModel.Ju60, sound =>
        {
            // Der Vocoder ist aus: Die Stimme öffnet das Filter, Zischlaute heben die Resonanz.
            Carrier(sound, 7.0);
            sound.Vocoder.IsEnabled = false;
            sound.Vocoder.ModulationAttackMilliseconds = 8.0;
            sound.Vocoder.ModulationReleaseMilliseconds = 160.0;
            sound.FilterCutoffHz = 500.0;
            sound.FilterResonance = 0.35;
            Mod(sound, PolyModSource.VoiceLevel, PolyModDestination.Cutoff, 0.55);
            Mod(sound, PolyModSource.VoiceUnvoiced, PolyModDestination.Resonance, 0.3);
            Chorus(sound, PolyChorusMode.Two, 0.6);
            Hall(sound, 0.3, 3.5);
            Envelope(sound.AmplitudeEnvelope, 200.0, 800.0, 1.0, 900.0);
        }));

        presets.Add(Preset("poly.vocoder-singing-keys", "Choir and Keys", "Chor mit Original", PolyPresetCategories.Vocoder, PolyModel.Jp8, sound =>
        {
            Carrier(sound, 8.0, pulse: 0.3);
            Hall(sound, 0.22, 2.8);
            Voice(sound, bandCount: 32, width: 0.6, release: 35.0, original: 0.18);
            Envelope(sound.AmplitudeEnvelope, 10.0, 600.0, 0.9, 400.0);
        }));
    }

    // Träger für einen Vocoder: zwei leicht verstimmte Sägen (oder Puls), Filter offen und ohne eigene Bewegung.
    private static void Carrier(PolyParameters sound, double detuneCents, double pulse = 0.0, double noise = 0.0)
    {
        Osc(sound, 0, 0.9, 1.0 - (pulse * 0.6), pulse: pulse, pulseWidth: 0.22);
        Osc(sound, 1, 0.8, 1.0).FineCents = detuneCents;
        sound.NoiseLevel = noise;
        sound.HighPassHz = 20.0;
        sound.FilterCutoffHz = 14_000.0;
        sound.FilterResonance = 0.0;
        sound.FilterEnvelopeOctaves = 0.0;
        sound.VelocityToAmplitude = 0.3;
        sound.Vintage = 0.35;
    }

    // Einstellungen des Vocoders.
    private static void Voice(PolyParameters sound, int bandCount = 20, VocoderCharacter character = VocoderCharacter.Clear, VocoderBandMapping mapping = VocoderBandMapping.Straight,
        double formant = 0.0, double unvoiced = 0.7, double clarity = 0.7, double width = 0.3, double attack = 3.0, double release = 22.0, double original = 0.0)
    {
        VocoderSettings vocoder = sound.Vocoder;
        vocoder.IsEnabled = true;
        vocoder.BandCount = bandCount;
        vocoder.Character = character;
        vocoder.Mapping = mapping;
        vocoder.FormantSemitones = formant;
        vocoder.Unvoiced = unvoiced;
        vocoder.Clarity = clarity;
        vocoder.Width = width;
        vocoder.AttackMilliseconds = attack;
        vocoder.ReleaseMilliseconds = release;
        vocoder.Original = original;

        // Träger mit offenem Filter sind laut: Abstand zur Vollaussteuerung.
        sound.OutputGainDecibels = character == VocoderCharacter.Soft ? -3.0 : -16.0;
    }
}
