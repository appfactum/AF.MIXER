using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Die übrigen Werksklänge von AF Wave (Etappe W6): zusammen rund 64 Klänge in sieben Kategorien. Jeder Klang bekommt
/// – falls er keine eigene hat – eine Pad-Belegung (X → Position, Y → Helligkeit bzw. zweite Welle) und vier Makros.
/// </summary>
public static partial class WavePresets
{
    private static void AddMorePresets(List<(InstrumentPreset<WaveParameters> Preset, string Category)> presets)
    {
        AddBasses(presets);
        AddLeads(presets);
        AddPads(presets);
        AddKeys(presets);
        AddMotion(presets);
        AddTextures(presets);
        AddEffects(presets);
    }

    private static void AddBasses(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string bass = WavePresetCategories.Bass;
        presets.Add(Preset("wave.sub-foundation", "Sub Foundation", "Sub-Fundament", bass, sound =>
        {
            Osc(sound, 0, "analog.sine-tri", position: 0.25, level: 0.8).Octave = -1;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.6;
            Filter(sound, 0, WaveFilterType.Ladder24, 420.0, 0.15, envelope: 1.5);
            Envelope(sound, 1, 2.0, 220.0, 0.2, 120.0);
            Envelope(sound, 0, 2.0, 400.0, 1.0, 140.0);
            Mono(sound, 35.0);
        }));
        presets.Add(Preset("wave.growl", "Growl", "Knurren", bass, sound =>
        {
            sound.OutputGainDecibels = -8.0;
            Osc(sound, 0, "vocal.aeiou-male", position: 0.2, level: 0.8, unison: 2, detune: 12.0).Octave = -1;
            Osc(sound, 1, "analog.basic", position: 0.667, level: 0.4).Octave = -1;
            Filter(sound, 0, WaveFilterType.Ladder12, 900.0, 0.35, drive: 2.5);
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.Eighth;
            sound.Lfos[0].Shape = WaveLfoShape.Triangle;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.6);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Filter1Cutoff, 0.25);
            sound.Effects.Drive.IsEnabled = true;
            sound.Effects.Drive.Amount = 0.4;
            Envelope(sound, 0, 2.0, 300.0, 1.0, 150.0);
            Mono(sound, 20.0);
        }));
        presets.Add(Preset("wave.formant-bass", "Formant Bass", "Formant-Bass", bass, sound =>
        {
            Osc(sound, 0, "vocal.wow", position: 0.0, level: 0.85).Octave = -1;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.4;
            Steps(sound, WaveSyncDivision.Sixteenth, [0.0, 0.6, 0.3, 1.0, 0.0, 0.8, 0.4, 0.2], glide: 0.4);
            sound.Modulate(WaveModSource.StepModulator, WaveModDestination.PositionA, 0.9);
            Filter(sound, 0, WaveFilterType.Ladder12, 2_500.0, 0.2);
            Envelope(sound, 0, 2.0, 300.0, 1.0, 120.0);
            Mono(sound, 25.0);
        }));
        presets.Add(Preset("wave.fm-bass", "FM Bass", "FM-Bass", bass, sound =>
        {
            Osc(sound, 0, "fm.1-1", position: 0.15, level: 0.8).Octave = -1;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.45;
            Envelope(sound, 1, 1.0, 180.0, 0.0, 100.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.6);
            sound.Modulate(WaveModSource.Velocity, WaveModDestination.PositionA, 0.2);
            Envelope(sound, 0, 1.0, 500.0, 0.8, 120.0);
            Mono(sound, 0.0);
        }));
        presets.Add(Preset("wave.acid-wave", "Acid Wave", "Acid-Welle", bass, sound =>
        {
            Osc(sound, 0, "analog.saw-square", position: 0.1, level: 0.8).Octave = -1;
            Filter(sound, 0, WaveFilterType.Ladder24, 260.0, 0.72, envelope: 4.0, drive: 2.0);
            Envelope(sound, 1, 1.0, 230.0, 0.0, 120.0);
            sound.Filters[0].VelocityOctaves = 1.0;
            sound.Effects.Drive.IsEnabled = true;
            sound.Effects.Drive.Type = WaveDriveType.Tube;
            sound.Effects.Drive.Amount = 0.3;
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.12;
            Envelope(sound, 0, 1.0, 300.0, 0.9, 90.0);
            Mono(sound, 60.0);
        }));
        presets.Add(Preset("wave.digital-bass", "Digital Bass", "Digital-Bass", bass, sound =>
        {
            WaveOscillatorSettings oscillator = Osc(sound, 0, "digital.ppg-3", position: 0.3, level: 0.85);
            oscillator.Octave = -1;
            oscillator.IsStepped = true;
            oscillator.Character = WaveCharacter.Bits12;
            Filter(sound, 0, WaveFilterType.Ladder12, 1_400.0, 0.3, envelope: 2.0);
            Envelope(sound, 1, 1.0, 260.0, 0.1, 120.0);
            Envelope(sound, 0, 1.0, 400.0, 0.9, 110.0);
            Mono(sound, 15.0);
        }));
        presets.Add(Preset("wave.pluck-bass", "Pluck Bass", "Zupf-Bass", bass, sound =>
        {
            sound.OutputGainDecibels = 2.0;
            Osc(sound, 0, "analog.basic", position: 0.667, level: 0.8, unison: 2, detune: 8.0).Octave = -1;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.35;
            Filter(sound, 0, WaveFilterType.Ladder24, 220.0, 0.25, envelope: 3.5);
            Envelope(sound, 1, 1.0, 160.0, 0.0, 100.0);
            Envelope(sound, 0, 1.0, 900.0, 0.0, 150.0);
        }));
        presets.Add(Preset("wave.hollow-bass", "Hollow Bass", "Hohler Bass", bass, sound =>
        {
            Osc(sound, 0, "additive.hollow", position: 0.5, level: 0.85).Octave = -1;
            Filter(sound, 0, WaveFilterType.CombPlus, 110.0, 0.5);
            sound.Filters[0].KeyTracking = 1.0;
            sound.Filters[0].Mix = 0.6;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.4;
            Envelope(sound, 0, 2.0, 400.0, 1.0, 140.0);
            Mono(sound, 20.0);
        }));
        presets.Add(Preset("wave.reese-classic", "Classic Reese", "Klassischer Reese", bass, sound =>
        {
            Osc(sound, 0, "analog.basic", position: 0.667, level: 0.6).Octave = -1;
            WaveOscillatorSettings second = Osc(sound, 1, "analog.basic", position: 0.667, level: 0.6);
            second.Octave = -1;
            second.FineCents = 14.0;
            sound.Oscillators[0].FineCents = -14.0;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.4;
            Filter(sound, 0, WaveFilterType.Ladder24, 650.0, 0.2, drive: 1.5);
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Chorus.Mix = 0.25;
            Envelope(sound, 0, 3.0, 400.0, 1.0, 180.0);
            Mono(sound, 40.0);
        }));
        presets.Add(Preset("wave.neuro", "Neuro Bass", "Neuro-Bass", bass, sound =>
        {
            sound.OutputGainDecibels = -11.0;
            Osc(sound, 0, "analog.phased-saw", position: 0.4, level: 0.7).Octave = -1;
            Osc(sound, 1, "fm.cascade", position: 0.6, level: 0.4).Octave = -1;
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.SixteenthTriplet;
            sound.Lfos[0].Shape = WaveLfoShape.SampleAndHold;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.45);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionB, 0.3);
            Filter(sound, 0, WaveFilterType.Ms, 1_200.0, 0.35, drive: 2.0);
            sound.Effects.Drive.IsEnabled = true;
            sound.Effects.Drive.Type = WaveDriveType.Clipper;
            sound.Effects.Drive.Amount = 0.35;
            Envelope(sound, 0, 2.0, 300.0, 1.0, 120.0);
            Mono(sound, 15.0);
        }));
        presets.Add(Preset("wave.sync-bass", "Sync Bass", "Sync-Bass", bass, sound =>
        {
            Osc(sound, 0, "analog.sync", position: 0.0, level: 0.8).Octave = -1;
            Envelope(sound, 1, 1.0, 300.0, 0.15, 120.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.8);
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.4;
            Filter(sound, 0, WaveFilterType.Ladder12, 2_000.0, 0.15);
            Envelope(sound, 0, 1.0, 400.0, 0.9, 120.0);
            Mono(sound, 10.0);
        }));
        presets.Add(Preset("wave.808-wave", "Wave 808", "Welle 808", bass, sound =>
        {
            Osc(sound, 0, "analog.sine-tri", position: 0.05, level: 0.9).Octave = -1;
            Envelope(sound, 1, 0.5, 70.0, 0.0, 60.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.Pitch, 0.5);
            sound.Effects.Drive.IsEnabled = true;
            sound.Effects.Drive.Amount = 0.25;
            Envelope(sound, 0, 0.5, 1_400.0, 0.0, 400.0);
            Mono(sound, 0.0);
        }));
        presets.Add(Preset("wave.chip-bass", "Chip Bass", "Chip-Bass", bass, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            WaveOscillatorSettings oscillator = Osc(sound, 0, "digital.chip-pulse", position: 0.4, level: 0.7);
            oscillator.Octave = -1;
            oscillator.IsStepped = true;
            oscillator.Character = WaveCharacter.Bits8;
            Envelope(sound, 0, 0.5, 250.0, 0.7, 60.0);
            Mono(sound, 0.0);
        }));
    }

    private static void AddLeads(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string lead = WavePresetCategories.Lead;
        presets.Add(Preset("wave.glass-lead", "Glass Lead", "Gläserner Lead", lead, sound =>
        {
            Osc(sound, 0, "additive.glass", position: 0.3, level: 0.7, unison: 3, detune: 7.0);
            Osc(sound, 1, "fm.2-1", position: 0.2, level: 0.35).Octave = 1;
            Vibrato(sound, 0.003);
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.2;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.18;
            Envelope(sound, 0, 5.0, 400.0, 0.85, 350.0);
            Legato(sound, 45.0);
        }));
        presets.Add(Preset("wave.supersaw-anthem", "Supersaw Anthem", "Supersaw-Hymne", lead, sound =>
        {
            WaveOscillatorSettings saw = Osc(sound, 0, "analog.basic", position: 0.667, level: 0.6, unison: 9, detune: 30.0);
            saw.UnisonWidth = 1.0;
            Osc(sound, 1, "analog.basic", position: 0.667, level: 0.35, unison: 5, detune: 22.0).Octave = 1;
            Filter(sound, 0, WaveFilterType.Ladder12, 6_000.0, 0.1);
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Chorus.Mix = 0.3;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.25;
            Envelope(sound, 0, 4.0, 400.0, 0.9, 400.0);
        }));
        presets.Add(Preset("wave.chip-lead", "Chip Lead", "Chip-Lead", lead, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            WaveOscillatorSettings oscillator = Osc(sound, 0, "digital.chip-pulse", position: 0.3, level: 0.7);
            oscillator.IsStepped = true;
            oscillator.Character = WaveCharacter.Bits8;
            Vibrato(sound, 0.006, delayMilliseconds: 250.0);
            Envelope(sound, 0, 1.0, 200.0, 0.8, 80.0);
            Legato(sound, 30.0);
        }));
        presets.Add(Preset("wave.fm-lead", "FM Lead", "FM-Lead", lead, sound =>
        {
            Osc(sound, 0, "fm.2-1", position: 0.25, level: 0.75, unison: 2, detune: 6.0);
            sound.Modulate(WaveModSource.ModWheel, WaveModDestination.PositionA, 0.6);
            sound.Modulate(WaveModSource.Velocity, WaveModDestination.PositionA, 0.2);
            Vibrato(sound, 0.004, delayMilliseconds: 300.0);
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.15;
            Envelope(sound, 0, 3.0, 300.0, 0.9, 200.0);
            Legato(sound, 35.0);
        }));
        presets.Add(Preset("wave.screamer", "Formant Screamer", "Formant-Kreischer", lead, sound =>
        {
            Osc(sound, 0, "vocal.formant-sweep", position: 0.4, level: 0.75, unison: 3, detune: 10.0);
            Osc(sound, 1, "analog.basic", position: 0.667, level: 0.3);
            sound.Modulate(WaveModSource.Aftertouch, WaveModDestination.PositionA, 0.5);
            sound.Modulate(WaveModSource.ModWheel, WaveModDestination.PositionA, 0.4);
            sound.Effects.Drive.IsEnabled = true;
            sound.Effects.Drive.Amount = 0.45;
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.15;
            Envelope(sound, 0, 2.0, 300.0, 0.9, 220.0);
            Legato(sound, 40.0);
        }));
        presets.Add(Preset("wave.soft-lead", "Soft Lead", "Weicher Lead", lead, sound =>
        {
            Osc(sound, 0, "analog.sine-tri", position: 0.6, level: 0.8);
            Osc(sound, 1, "additive.flutes", position: 0.5, level: 0.3).Octave = 1;
            Vibrato(sound, 0.004, delayMilliseconds: 400.0);
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.25;
            Envelope(sound, 0, 30.0, 400.0, 0.9, 400.0);
            Legato(sound, 60.0);
        }));
        presets.Add(Preset("wave.bit-lead", "Bit Lead", "Bit-Lead", lead, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "digital.bits-saw", position: 0.1, level: 0.75);
            Envelope(sound, 1, 1.0, 600.0, 0.3, 200.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.6);
            Filter(sound, 0, WaveFilterType.Ladder12, 5_000.0, 0.2);
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.2;
            Envelope(sound, 0, 1.0, 300.0, 0.85, 160.0);
            Legato(sound, 25.0);
        }));
    }

    private static void AddPads(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string pad = WavePresetCategories.Pad;
        presets.Add(Preset("wave.wandering-pad", "Wandering Pad", "Wandernde Fläche", pad, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "vocal.choir", position: 0.3, level: 0.6, unison: 5, detune: 14.0);
            Osc(sound, 1, "analog.pwm", position: 0.4, level: 0.4, unison: 3, detune: 10.0);
            SlowLfo(sound, 0, 0.11, WaveLfoShape.SmoothRandom);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.4);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionB, -0.3);
            PadEnvelope(sound, 900.0, 1_800.0);
            Space(sound, 0.3, chorus: true);
        }));
        presets.Add(Preset("wave.dark-drift", "Dark Drift", "Dunkle Drift", pad, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "analog.square-filter", position: 0.15, level: 0.7, unison: 5, detune: 12.0);
            Osc(sound, 1, "texture.rumble", position: 0.4, level: 0.25);
            Filter(sound, 0, WaveFilterType.Ladder24, 700.0, 0.3);
            SlowLfo(sound, 0, 0.07, WaveLfoShape.Sine);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Filter1Cutoff, 0.25);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.3);
            PadEnvelope(sound, 1_400.0, 2_400.0);
            Space(sound, 0.32);
        }));
        presets.Add(Preset("wave.glass-pad", "Glass Pad", "Glas-Fläche", pad, sound =>
        {
            Osc(sound, 0, "additive.glass", position: 0.4, level: 0.55, unison: 5, detune: 10.0);
            Osc(sound, 1, "additive.octaves", position: 0.7, level: 0.35).Octave = 1;
            SlowLfo(sound, 0, 0.2, WaveLfoShape.Triangle);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.35);
            PadEnvelope(sound, 600.0, 2_000.0);
            Space(sound, 0.35, decay: 4.5);
        }));
        presets.Add(Preset("wave.aah-choir", "Aah Choir", "Aah-Chor", pad, sound =>
        {
            Osc(sound, 0, "vocal.aah-pad", position: 0.4, level: 0.7, unison: 5, detune: 12.0).UnisonWidth = 1.0;
            Vibrato(sound, 0.002, delayMilliseconds: 500.0);
            PadEnvelope(sound, 500.0, 1_200.0);
            Space(sound, 0.3, chorus: true);
        }));
        presets.Add(Preset("wave.ooh-pad", "Ooh Pad", "Uuh-Fläche", pad, sound =>
        {
            Osc(sound, 0, "vocal.ooh-pad", position: 0.3, level: 0.7, unison: 5, detune: 10.0);
            SlowLfo(sound, 0, 0.15, WaveLfoShape.Sine);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.3);
            PadEnvelope(sound, 700.0, 1_500.0);
            Space(sound, 0.3);
        }));
        presets.Add(Preset("wave.strings-pad", "Wave Strings", "Wellen-Streicher", pad, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "additive.strings", position: 0.5, level: 0.6, unison: 7, detune: 16.0).UnisonWidth = 1.0;
            Osc(sound, 1, "analog.basic", position: 0.667, level: 0.25, unison: 3, detune: 12.0).Octave = 1;
            Filter(sound, 0, WaveFilterType.Ladder12, 4_000.0, 0.1, keyTracking: 0.4);
            PadEnvelope(sound, 350.0, 1_000.0);
            Space(sound, 0.25, chorus: true);
        }));
        presets.Add(Preset("wave.ppg-pad", "PPG Pad", "PPG-Fläche", pad, sound =>
        {
            sound.OutputGainDecibels = -1.0;
            WaveOscillatorSettings oscillator = Osc(sound, 0, "digital.ppg-5", position: 0.2, level: 0.65, unison: 3, detune: 9.0);
            oscillator.IsStepped = true;
            oscillator.Character = WaveCharacter.Bits8;
            Osc(sound, 1, "digital.ppg-2", position: 0.6, level: 0.35).Character = WaveCharacter.Bits12;
            Filter(sound, 0, WaveFilterType.Ladder12, 2_800.0, 0.2);
            SlowLfo(sound, 0, 0.18, WaveLfoShape.Triangle);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.6);
            PadEnvelope(sound, 400.0, 1_400.0);
            Space(sound, 0.28, chorus: true);
        }));
        presets.Add(Preset("wave.warm-pad", "Warm Pad", "Warme Fläche", pad, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "analog.basic", position: 0.55, level: 0.6, unison: 5, detune: 14.0);
            Osc(sound, 1, "analog.sine-tri", position: 0.8, level: 0.4).Octave = -1;
            Filter(sound, 0, WaveFilterType.Ladder24, 900.0, 0.15, envelope: 1.5, keyTracking: 0.5);
            Envelope(sound, 1, 900.0, 1_500.0, 0.5, 1_200.0);
            PadEnvelope(sound, 600.0, 1_600.0);
            Space(sound, 0.25, chorus: true);
        }));
        presets.Add(Preset("wave.evolving", "Evolving Pad", "Wandelnde Fläche", pad, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "additive.cluster", position: 0.3, level: 0.6, unison: 5, detune: 10.0);
            Osc(sound, 1, "additive.tilt", position: 0.5, level: 0.35);
            SlowLfo(sound, 0, 0.3, WaveLfoShape.Chaos);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.4);
            SlowLfo(sound, 1, 0.09, WaveLfoShape.Sine);
            sound.Modulate(WaveModSource.Lfo2, WaveModDestination.PositionB, 0.5);
            PadEnvelope(sound, 1_200.0, 2_200.0);
            Space(sound, 0.35, decay: 5.0);
        }));
    }

    private static void AddKeys(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string keys = WavePresetCategories.KeysPluck;
        presets.Add(Preset("wave.wave-pluck", "Wave Pluck", "Wellen-Pluck", keys, sound =>
        {
            sound.OutputGainDecibels = 2.0;
            Osc(sound, 0, "analog.saw-filter", position: 0.0, level: 0.75, unison: 3, detune: 8.0);
            Envelope(sound, 1, 1.0, 260.0, 0.0, 200.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.8);
            sound.Modulate(WaveModSource.Velocity, WaveModDestination.PositionA, 0.15);
            Envelope(sound, 0, 1.0, 1_000.0, 0.0, 300.0);
            Space(sound, 0.15, delay: true);
        }));
        presets.Add(Preset("wave.mallet", "Mallet", "Schlägel", keys, sound =>
        {
            Osc(sound, 0, "fm.1-4", position: 0.35, level: 0.8);
            Envelope(sound, 1, 0.5, 120.0, 0.0, 100.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.4);
            Envelope(sound, 0, 0.5, 900.0, 0.0, 500.0);
            Space(sound, 0.18);
        }));
        presets.Add(Preset("wave.8bit-keys", "8-Bit Keys", "8-Bit-Keys", keys, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            WaveOscillatorSettings oscillator = Osc(sound, 0, "digital.bitcrush", position: 0.6, level: 0.7);
            oscillator.IsStepped = true;
            oscillator.Character = WaveCharacter.Bits8;
            Envelope(sound, 0, 0.5, 500.0, 0.3, 150.0);
            Space(sound, 0.1, delay: true);
        }));
        presets.Add(Preset("wave.e-piano", "Wave Piano", "Wellen-Piano", keys, sound =>
        {
            Osc(sound, 0, "fm.tine", position: 0.3, level: 0.8);
            sound.Modulate(WaveModSource.Velocity, WaveModDestination.PositionA, 0.6);
            Envelope(sound, 1, 1.0, 900.0, 0.2, 400.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.3);
            sound.VelocityToAmplitude = 0.8;
            Envelope(sound, 0, 1.0, 2_500.0, 0.0, 500.0);
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Chorus.Mix = 0.25;
            Space(sound, 0.15);
        }));
        presets.Add(Preset("wave.harp", "Harp Pluck", "Harfen-Pluck", keys, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "additive.harmonics", position: 0.6, level: 0.8);
            Envelope(sound, 1, 1.0, 800.0, 0.0, 400.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.PositionA, 0.4);
            Envelope(sound, 0, 1.0, 1_600.0, 0.0, 900.0);
            Space(sound, 0.25);
        }));
        presets.Add(Preset("wave.marimba", "Wave Marimba", "Wellen-Marimba", keys, sound =>
        {
            sound.OutputGainDecibels = 0.0;
            Osc(sound, 0, "additive.octaves", position: 0.2, level: 0.85);
            Osc(sound, 1, "fm.4-1", position: 0.3, level: 0.25);
            Envelope(sound, 0, 0.5, 900.0, 0.0, 300.0);
            Space(sound, 0.15);
        }));
        presets.Add(Preset("wave.clav", "Wave Clav", "Wellen-Clav", keys, sound =>
        {
            sound.OutputGainDecibels = 0.0;
            Osc(sound, 0, "analog.pwm-narrow", position: 0.4, level: 0.8);
            Filter(sound, 0, WaveFilterType.Ladder12, 1_500.0, 0.3, envelope: 2.5);
            sound.Filters[0].VelocityOctaves = 1.5;
            Envelope(sound, 1, 0.5, 200.0, 0.2, 80.0);
            Envelope(sound, 0, 0.5, 400.0, 0.4, 60.0);
        }));
    }

    private static void AddMotion(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string motion = WavePresetCategories.Motion;
        presets.Add(Preset("wave.wave-sequence", "Wave Sequence", "Wellen-Sequenz", motion, sound =>
        {
            Osc(sound, 0, "digital.random-steps", position: 0.0, level: 0.65, unison: 3, detune: 8.0);
            Steps(sound, WaveSyncDivision.Sixteenth, [0.0, 0.25, 0.5, 0.75, 1.0, 0.75, 0.125, 0.625, 0.375, 0.875, 0.0, 0.5, 0.25, 1.0, 0.5, 0.75]);
            sound.Modulate(WaveModSource.StepModulator, WaveModDestination.PositionA, 1.0);
            Filter(sound, 0, WaveFilterType.Ladder12, 3_000.0, 0.2);
            PadEnvelope(sound, 20.0, 600.0);
            Space(sound, 0.2, delay: true);
        }));
        presets.Add(Preset("wave.gate-pad", "Gate Pad", "Gate-Fläche", motion, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "analog.basic", position: 0.6, level: 0.6, unison: 7, detune: 18.0);
            sound.Lfos[0].Shape = WaveLfoShape.Square;
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.Sixteenth;
            sound.Lfos[0].IsUnipolar = true;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Volume, -0.9);
            Filter(sound, 0, WaveFilterType.Ladder12, 3_500.0, 0.15);
            PadEnvelope(sound, 50.0, 800.0);
            Space(sound, 0.22);
        }));
        presets.Add(Preset("wave.rhythmic-formant", "Rhythmic Formant", "Rhythmischer Formant", motion, sound =>
        {
            Osc(sound, 0, "vocal.aeiou-female", position: 0.0, level: 0.7, unison: 3, detune: 9.0);
            Steps(sound, WaveSyncDivision.Eighth, [0.0, 0.5, 1.0, 0.25, 0.75, 0.0, 1.0, 0.5], glide: 0.6);
            sound.Modulate(WaveModSource.StepModulator, WaveModDestination.PositionA, 1.0);
            PadEnvelope(sound, 30.0, 700.0);
            Space(sound, 0.2, delay: true);
        }));
        presets.Add(Preset("wave.morph-keys", "Morph Keys", "Morph-Keys", motion, sound =>
        {
            Osc(sound, 0, "analog.basic", position: 0.3, level: 0.75, unison: 3, detune: 8.0);
            Envelope(sound, 0, 2.0, 1_200.0, 0.5, 500.0);
            Space(sound, 0.2);

            // Morph-Modus: vier Klänge in den Ecken (weich, hell, Glocke, Chor) – das Pad überblendet zwischen ihnen.
            (string Table, double Position, double Cutoff)[] corners =
            [
                ("analog.basic", 0.1, 900.0),
                ("analog.basic", 0.667, 6_000.0),
                ("fm.bell", 0.5, 3_000.0),
                ("vocal.aah-pad", 0.5, 4_000.0),
            ];
            sound.PadMode = PadMode.Morph;
            sound.PadX = 0.0;
            sound.PadY = 0.0;
            for (int index = 0; index < corners.Length; index++)
            {
                WaveParameters corner = sound.Clone();
                corner.PadMode = PadMode.Assign;
                corner.MorphCorners = new WaveParameters?[4];
                corner.Oscillators[0].Table = corners[index].Table;
                corner.Oscillators[0].Position = corners[index].Position;
                Filter(corner, 0, WaveFilterType.Ladder12, corners[index].Cutoff, 0.15);
                sound.MorphCorners[index] = corner;
            }
        }));
        presets.Add(Preset("wave.pulse-motion", "Pulse Motion", "Puls-Bewegung", motion, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "analog.pwm", position: 0.3, level: 0.7, unison: 3, detune: 10.0);
            sound.Lfos[0].Shape = WaveLfoShape.Triangle;
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.OneBar;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.5);
            sound.Lfos[1].Shape = WaveLfoShape.Sine;
            sound.Lfos[1].IsTempoSynced = true;
            sound.Lfos[1].Division = WaveSyncDivision.Quarter;
            Filter(sound, 0, WaveFilterType.Ladder12, 2_000.0, 0.3);
            sound.Modulate(WaveModSource.Lfo2, WaveModDestination.Filter1Cutoff, 0.2);
            PadEnvelope(sound, 40.0, 700.0);
            Space(sound, 0.2, chorus: true);
        }));
        presets.Add(Preset("wave.spectral-steps", "Spectral Steps", "Spektral-Schritte", motion, sound =>
        {
            WaveOscillatorSettings oscillator = Osc(sound, 0, "digital.binary", position: 0.0, level: 0.7);
            oscillator.IsStepped = true;
            Steps(sound, WaveSyncDivision.Sixteenth, [0.1, 0.9, 0.3, 0.6, 0.0, 1.0, 0.45, 0.75]);
            sound.Modulate(WaveModSource.StepModulator, WaveModDestination.PositionA, 1.0);
            PadEnvelope(sound, 10.0, 500.0);
            Space(sound, 0.18, delay: true);
        }));
    }

    private static void AddTextures(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string texture = WavePresetCategories.Texture;
        presets.Add(Preset("wave.noise-wind", "Noise Wind", "Rausch-Wind", texture, sound =>
        {
            sound.OutputGainDecibels = 6.0;
            Osc(sound, 0, "texture.wind", position: 0.3, level: 0.7);
            SlowLfo(sound, 0, 0.12, WaveLfoShape.SmoothRandom);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.6);
            Filter(sound, 0, WaveFilterType.Multimode, 7_000.0, 0.2);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Filter1Cutoff, 0.3);
            PadEnvelope(sound, 500.0, 2_000.0);
            Space(sound, 0.35);
        }));
        presets.Add(Preset("wave.metal-breath", "Metal Breath", "Metall-Atem", texture, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "texture.metal", position: 0.4, level: 0.5);
            Osc(sound, 1, "texture.breath", position: 0.5, level: 0.5);
            SlowLfo(sound, 0, 0.2, WaveLfoShape.Triangle);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionB, 0.4);
            PadEnvelope(sound, 800.0, 1_600.0);
            Space(sound, 0.3);
        }));
        presets.Add(Preset("wave.spectral-fog", "Spectral Fog", "Spektral-Nebel", texture, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "texture.mist", position: 0.4, level: 0.65, unison: 3, detune: 8.0).WithWarp(0, WaveWarpType.SpectralSmear, 0.5);
            SlowLfo(sound, 0, 0.1, WaveLfoShape.Sine);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Warp1A, 0.3);
            PadEnvelope(sound, 600.0, 2_500.0);
            Space(sound, 0.38, decay: 5.0);
        }));
        presets.Add(Preset("wave.ocean", "Ocean", "Ozean", texture, sound =>
        {
            sound.OutputGainDecibels = 9.0;
            Osc(sound, 0, "texture.tide", position: 0.0, level: 0.7);
            SlowLfo(sound, 0, 0.08, WaveLfoShape.Sine);
            sound.Lfos[0].IsUnipolar = true;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 1.0);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Volume, 0.3);
            PadEnvelope(sound, 600.0, 3_000.0);
            Space(sound, 0.3);
        }));
        presets.Add(Preset("wave.shimmer-air", "Shimmer Air", "Schimmernde Luft", texture, sound =>
        {
            sound.OutputGainDecibels = 1.0;
            Osc(sound, 0, "texture.shimmer", position: 0.3, level: 0.6);
            Osc(sound, 1, "additive.glass", position: 0.6, level: 0.3).Octave = 1;
            SlowLfo(sound, 0, 0.25, WaveLfoShape.Triangle);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.5);
            PadEnvelope(sound, 500.0, 2_000.0);
            Space(sound, 0.4, decay: 5.5);
        }));
        presets.Add(Preset("wave.dust-cloud", "Dust Cloud", "Staubwolke", texture, sound =>
        {
            sound.OutputGainDecibels = 7.0;
            Osc(sound, 0, "texture.dust", position: 0.3, level: 0.55);
            Osc(sound, 1, "texture.grain", position: 0.5, level: 0.45);
            SlowLfo(sound, 0, 0.6, WaveLfoShape.SampleAndHold);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.4);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionB, -0.4);
            PadEnvelope(sound, 400.0, 1_500.0);
            Space(sound, 0.3);
        }));
    }

    private static void AddEffects(List<(InstrumentPreset<WaveParameters>, string)> presets)
    {
        const string effects = WavePresetCategories.Effects;
        presets.Add(Preset("wave.laser", "Laser", "Laser", effects, sound =>
        {
            sound.OutputGainDecibels = -2.0;
            Osc(sound, 0, "analog.basic", position: 0.667, level: 0.7);
            Envelope(sound, 1, 0.5, 260.0, 0.0, 200.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.Pitch, 1.0);
            Filter(sound, 0, WaveFilterType.Disperser, 1_500.0, 0.7);
            Envelope(sound, 0, 0.5, 900.0, 0.15, 250.0);
            Space(sound, 0.2, delay: true);
        }));
        presets.Add(Preset("wave.riser", "Riser", "Riser", effects, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "analog.basic", position: 0.667, level: 0.5, unison: 7, detune: 25.0);
            sound.Noise.IsEnabled = true;
            sound.Noise.Level = 0.25;
            Envelope(sound, 1, 3_000.0, 100.0, 1.0, 500.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.Pitch, 0.5);
            Filter(sound, 0, WaveFilterType.Ladder12, 300.0, 0.4, envelope: 5.0);
            Envelope(sound, 0, 900.0, 100.0, 1.0, 600.0);
            Space(sound, 0.35);
        }));
        presets.Add(Preset("wave.crash-down", "Crash Down", "Absturz", effects, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "analog.saw-square", position: 0.3, level: 0.6, unison: 5, detune: 20.0);
            sound.Noise.IsEnabled = true;
            sound.Noise.Color = NoiseColor.Pink;
            sound.Noise.Level = 0.35;
            Envelope(sound, 1, 1.0, 2_000.0, 0.0, 800.0);
            sound.Modulate(WaveModSource.Envelope2, WaveModDestination.Pitch, 0.5);
            Filter(sound, 0, WaveFilterType.Ladder12, 400.0, 0.3, envelope: 5.0);
            Envelope(sound, 0, 1.0, 2_200.0, 0.0, 800.0);
            Space(sound, 0.35);
        }));
        presets.Add(Preset("wave.radio", "Radio Static", "Funk-Störung", effects, sound =>
        {
            sound.OutputGainDecibels = -3.0;
            Osc(sound, 0, "texture.static", position: 0.3, level: 0.5);
            Osc(sound, 1, "fm.ratio-sweep", position: 0.5, level: 0.5).WithWarp(0, WaveWarpType.Ring, 0.6, WaveModulatorSource.OscillatorA);
            SlowLfo(sound, 0, 3.0, WaveLfoShape.SampleAndHold);
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionB, 0.6);
            Filter(sound, 0, WaveFilterType.Multimode, 1_800.0, 0.5, morph: 1.0);
            PadEnvelope(sound, 20.0, 400.0);
            Space(sound, 0.15);
        }));
    }

    // ---- Bausteine ----

    private static void Filter(WaveParameters sound, int index, WaveFilterType type, double cutoff, double resonance, double envelope = 0.0, double drive = 1.0, double keyTracking = 0.3, double morph = 0.0)
    {
        WaveFilterSettings filter = sound.Filters[index];
        filter.IsEnabled = true;
        filter.Type = type;
        filter.CutoffHz = cutoff;
        filter.Resonance = resonance;
        filter.EnvelopeIndex = 1;
        filter.EnvelopeOctaves = envelope;
        filter.Drive = drive;
        filter.KeyTracking = keyTracking;
        filter.Morph = morph;
    }

    private static void Envelope(WaveParameters sound, int index, double attack, double decay, double sustain, double release)
    {
        EnvelopeSettings envelope = sound.Envelopes[index];
        envelope.AttackMilliseconds = attack;
        envelope.DecayMilliseconds = decay;
        envelope.SustainLevel = sustain;
        envelope.ReleaseMilliseconds = release;
    }

    private static void PadEnvelope(WaveParameters sound, double attack, double release) => Envelope(sound, 0, attack, 1_000.0, 0.9, release);

    private static void Mono(WaveParameters sound, double glide)
    {
        sound.PlayMode = PolyphonicPlayMode.Mono;
        sound.GlideMilliseconds = glide;
        sound.IsGlideLegatoOnly = true;
    }

    private static void Legato(WaveParameters sound, double glide)
    {
        sound.PlayMode = PolyphonicPlayMode.Legato;
        sound.GlideMilliseconds = glide;
        sound.IsGlideLegatoOnly = true;
    }

    private static void Vibrato(WaveParameters sound, double depth, double delayMilliseconds = 0.0)
    {
        WaveLfoSettings lfo = sound.Lfos[1];
        lfo.Shape = WaveLfoShape.Sine;
        lfo.RateHz = 5.5;
        lfo.DelayMilliseconds = delayMilliseconds;
        lfo.FadeMilliseconds = delayMilliseconds > 0.0 ? 400.0 : 0.0;
        sound.Modulate(WaveModSource.Lfo2, WaveModDestination.Pitch, depth);
    }

    private static void SlowLfo(WaveParameters sound, int index, double rate, WaveLfoShape shape)
    {
        WaveLfoSettings lfo = sound.Lfos[index];
        lfo.Shape = shape;
        lfo.RateHz = rate;
        lfo.IsPerVoice = false;
    }

    private static void Steps(WaveParameters sound, WaveSyncDivision division, double[] values, double glide = 0.0)
    {
        WaveStepModulatorSettings steps = sound.StepModulator;
        steps.Division = division;
        steps.Length = values.Length;
        for (int index = 0; index < values.Length; index++)
        {
            steps.Values[index] = values[index];
            steps.Glides[index] = glide;
        }
    }

    private static void Space(WaveParameters sound, double reverb, bool chorus = false, bool delay = false, double decay = 2.4)
    {
        sound.Effects.Reverb.IsEnabled = true;
        sound.Effects.Reverb.Mix = reverb;
        sound.Effects.Reverb.DecaySeconds = decay;
        if (chorus)
        {
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Chorus.Mix = 0.3;
        }

        if (delay)
        {
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.18;
        }
    }

    // Jeder Werksklang bekommt eine Pad-Belegung und vier Makros, falls er keine eigenen hat.
    private static void AddPerformanceControls(WaveParameters sound)
    {
        bool usesPad = sound.Matrix.Any(slot => slot.IsActive && slot.Source is WaveModSource.PadX or WaveModSource.PadY);
        if (!usesPad && sound.PadMode == PadMode.Assign)
        {
            sound.Modulate(WaveModSource.PadX, WaveModDestination.PositionA, 0.5);
            WaveModDestination y = sound.Filters[0].IsEnabled ? WaveModDestination.Filter1Cutoff
                : sound.Oscillators[1].IsEnabled ? WaveModDestination.PositionB
                : WaveModDestination.DetuneA;
            sound.Modulate(WaveModSource.PadY, y, y == WaveModDestination.Filter1Cutoff ? 0.4 : 0.5);
        }

        if (sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= WaveModSource.Macro1 and <= WaveModSource.Macro8))
        {
            return;
        }

        bool hasWarp = sound.Oscillators[0].Warps[0].Type != WaveWarpType.None;
        sound.Modulate(WaveModSource.Macro1, WaveModDestination.PositionA, 0.5);
        sound.Modulate(WaveModSource.Macro2, hasWarp ? WaveModDestination.Warp1A : WaveModDestination.DetuneA, 0.5);
        sound.Modulate(WaveModSource.Macro3, sound.Filters[0].IsEnabled ? WaveModDestination.Filter1Resonance : WaveModDestination.LevelB, 0.4);
        sound.Modulate(WaveModSource.Macro4, WaveModDestination.FxReverb, 0.4);
    }
}
