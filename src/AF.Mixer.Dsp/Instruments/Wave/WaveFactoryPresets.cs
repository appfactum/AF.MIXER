namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Die Werksklänge von AF Wave.</summary>
public static partial class WavePresets
{
    static partial void AddPresets(List<(InstrumentPreset<WaveParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("wave.basic", "Basic Wave", "Grundwelle", WavePresetCategories.KeysPluck, sound =>
        {
            Osc(sound, 0, "analog.basic", position: 0.6, unison: 3, detune: 8.0);
            sound.Envelopes[0].ReleaseMilliseconds = 300.0;
        }));
        presets.Add(Preset("wave.wide-saw", "Wide Saw", "Breite Säge", WavePresetCategories.Lead, sound =>
        {
            Osc(sound, 0, "analog.basic", position: 0.667, unison: 7, detune: 24.0).UnisonWidth = 1.0;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.35;
        }));
        presets.Add(Preset("wave.drawbar-keys", "Drawbar Keys", "Zugriegel-Keys", WavePresetCategories.KeysPluck, sound =>
        {
            Osc(sound, 0, "additive.drawbars", position: 0.5);
            sound.Envelopes[0].AttackMilliseconds = 2.0;
            sound.Envelopes[0].SustainLevel = 1.0;
            sound.Envelopes[0].ReleaseMilliseconds = 120.0;
        }));
        presets.Add(Preset("wave.pwm-strings", "PWM Strings", "PWM-Streicher", WavePresetCategories.Pad, sound =>
        {
            Osc(sound, 0, "analog.pwm", position: 0.4, level: 0.7, unison: 5, detune: 14.0).UnisonPositionSpread = 0.5;
            Osc(sound, 1, "additive.spectral-saw", position: 0.2, level: 0.5, unison: 3, detune: 10.0).Octave = 1;
            sound.Envelopes[0].AttackMilliseconds = 450.0;
            sound.Envelopes[0].ReleaseMilliseconds = 900.0;
            sound.Envelopes[0].SustainLevel = 0.9;
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Chorus.Mix = 0.5;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.22;
        }));
        presets.Add(Preset("wave.sync-lead", "Sync Screamer", "Sync-Kreischer", WavePresetCategories.Lead, sound =>
        {
            Osc(sound, 0, "analog.basic", position: 0.667, unison: 3, detune: 10.0).WithWarp(0, WaveWarpType.Sync, 0.45);
            Osc(sound, 1, "analog.basic", position: 1.0, level: 0.4).Octave = -1;
            sound.Envelopes[0].ReleaseMilliseconds = 220.0;
            sound.GlideMilliseconds = 40.0;
            sound.IsGlideLegatoOnly = true;
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.18;
        }));
        presets.Add(Preset("wave.fm-bell", "Digital Bell", "Digital-Glocke", WavePresetCategories.KeysPluck, sound =>
        {
            WaveOscillatorSettings carrier = Osc(sound, 0, "analog.basic", position: 0.0, level: 0.9);
            carrier.WithWarp(0, WaveWarpType.Fm, 0.35, WaveModulatorSource.OscillatorB);
            WaveOscillatorSettings modulator = Osc(sound, 1, "analog.basic", position: 0.0, level: 0.0);
            modulator.IsEnabled = false;
            modulator.IsRatioMode = true;
            modulator.Ratio = 3.5;
            sound.Envelopes[0].AttackMilliseconds = 1.0;
            sound.Envelopes[0].DecayMilliseconds = 1_800.0;
            sound.Envelopes[0].SustainLevel = 0.0;
            sound.Envelopes[0].ReleaseMilliseconds = 1_200.0;
        }));
        presets.Add(Preset("wave.spectral-shimmer", "Spectral Shimmer", "Spektral-Schimmer", WavePresetCategories.Pad, sound =>
        {
            WaveOscillatorSettings shimmer = Osc(sound, 0, "additive.harmonics", position: 0.8, level: 0.7, unison: 5, detune: 12.0);
            shimmer.WithWarp(0, WaveWarpType.SpectralSmear, 0.6).WithWarp(1, WaveWarpType.FormantShift, 0.3);
            Osc(sound, 1, "additive.bells", position: 0.3, level: 0.35).Octave = 1;
            sound.Envelopes[0].AttackMilliseconds = 900.0;
            sound.Envelopes[0].SustainLevel = 0.9;
            sound.Envelopes[0].ReleaseMilliseconds = 1_800.0;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.DecaySeconds = 4.0;
            sound.Effects.Reverb.Mix = 0.35;
        }));
        presets.Add(Preset("wave.ppg-choir", "PPG Choir", "PPG-Chor", WavePresetCategories.Pad, sound =>
        {
            WaveOscillatorSettings choir = Osc(sound, 0, "additive.odd-even", position: 0.35, level: 0.7, unison: 3, detune: 9.0);
            choir.Character = WaveCharacter.Bits8;
            choir.IsStepped = true;
            Osc(sound, 1, "additive.drawbars", position: 0.6, level: 0.4).Character = WaveCharacter.Bits12;
            sound.Envelopes[0].AttackMilliseconds = 250.0;
            sound.Envelopes[0].SustainLevel = 0.85;
            sound.Envelopes[0].ReleaseMilliseconds = 700.0;
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.25;
        }));
        presets.Add(Preset("wave.wobble-reese", "Wobble Reese", "Wobble-Reese", WavePresetCategories.Bass, sound =>
        {
            Osc(sound, 0, "analog.basic", position: 0.667, level: 0.7, unison: 2, detune: 22.0).Octave = -1;
            Osc(sound, 1, "analog.saw-filter", position: 0.5, level: 0.5, unison: 2, detune: 30.0).Octave = -1;
            sound.Sub.IsEnabled = true;
            sound.Sub.Level = 0.5;
            WaveFilterSettings filter = sound.Filters[0];
            filter.IsEnabled = true;
            filter.Type = WaveFilterType.Ladder24;
            filter.CutoffHz = 180.0;
            filter.Resonance = 0.45;
            filter.Drive = 2.0;
            sound.StepModulator.Length = 8;
            sound.StepModulator.Division = WaveSyncDivision.Eighth;
            double[] steps = [1.0, 0.2, 0.7, -0.2, 1.0, 0.4, 0.9, -0.5];
            for (int step = 0; step < steps.Length; step++)
            {
                sound.StepModulator.Values[step] = steps[step];
                sound.StepModulator.Glides[step] = 0.35;
            }

            sound.Modulate(WaveModSource.StepModulator, WaveModDestination.Filter1Cutoff, 0.55);
            sound.Modulate(WaveModSource.StepModulator, WaveModDestination.PositionB, 0.3);
            sound.Modulate(WaveModSource.ModWheel, WaveModDestination.Filter1Resonance, 0.4);
            sound.Envelopes[0].ReleaseMilliseconds = 160.0;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.GlideMilliseconds = 30.0;
            sound.IsGlideLegatoOnly = true;
            sound.Effects.Drive.IsEnabled = true;
            sound.Effects.Drive.Amount = 0.35;
        }));
        presets.Add(Preset("wave.vowel-lead", "Vowel Lead", "Vokal-Lead", WavePresetCategories.Lead, sound =>
        {
            sound.OutputGainDecibels = 0.0;
            Osc(sound, 0, "analog.basic", position: 0.667, level: 0.8, unison: 3, detune: 9.0);
            Osc(sound, 1, "analog.pwm", position: 0.3, level: 0.35).Semitones = 7;
            WaveFilterSettings filter = sound.Filters[0];
            filter.IsEnabled = true;
            filter.Type = WaveFilterType.Formant;
            filter.CutoffHz = 700.0;
            filter.Resonance = 0.55;
            filter.KeyTracking = 0.3;
            sound.Lfos[0].Shape = WaveLfoShape.Triangle;
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.Half;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Filter1Morph, 0.45);
            sound.Lfos[1].RateHz = 5.5;
            sound.Lfos[1].DelayMilliseconds = 350.0;
            sound.Lfos[1].FadeMilliseconds = 400.0;
            sound.Modulate(WaveModSource.Lfo2, WaveModDestination.Pitch, 0.004);
            sound.Modulate(WaveModSource.Aftertouch, WaveModDestination.Filter1Morph, 0.4);
            sound.Envelopes[0].ReleaseMilliseconds = 260.0;
            sound.GlideMilliseconds = 50.0;
            sound.IsGlideLegatoOnly = true;
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Division = WaveSyncDivision.Quarter;
            sound.Effects.Delay.Mix = 0.15;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.15;
        }));
        presets.Add(Preset("wave.drift-pad", "Drift Pad", "Drift-Fläche", WavePresetCategories.Motion, sound =>
        {
            sound.OutputGainDecibels = 0.0;
            Osc(sound, 0, "analog.shark", position: 0.2, level: 0.6, unison: 5, detune: 16.0).UnisonPositionSpread = 0.4;
            Osc(sound, 1, "additive.spectral-saw", position: 0.5, level: 0.4, unison: 3, detune: 11.0).Octave = 1;
            WaveFilterSettings filter = sound.Filters[0];
            filter.IsEnabled = true;
            filter.Type = WaveFilterType.Ms;
            filter.CutoffHz = 1_400.0;
            filter.Resonance = 0.25;
            filter.KeyTracking = 0.5;
            WaveFilterSettings phaser = sound.Filters[1];
            phaser.IsEnabled = true;
            phaser.Type = WaveFilterType.Phaser;
            phaser.CutoffHz = 900.0;
            phaser.Resonance = 0.4;
            phaser.Mix = 0.5;
            sound.Lfos[0].Shape = WaveLfoShape.SmoothRandom;
            sound.Lfos[0].RateHz = 0.25;
            sound.Lfos[0].IsPerVoice = false;
            sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.35);
            sound.Lfos[1].Shape = WaveLfoShape.Sine;
            sound.Lfos[1].RateHz = 0.13;
            sound.Lfos[1].IsPerVoice = false;
            sound.Modulate(WaveModSource.Lfo2, WaveModDestination.Filter2Cutoff, 0.5);
            sound.Modulate(WaveModSource.Lfo2, WaveModDestination.Filter1Cutoff, 0.15);
            sound.Modulate(WaveModSource.RandomPerNote, WaveModDestination.PositionB, 0.25);
            sound.Envelopes[0].AttackMilliseconds = 1_100.0;
            sound.Envelopes[0].SustainLevel = 0.9;
            sound.Envelopes[0].ReleaseMilliseconds = 2_200.0;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Size = 0.8;
            sound.Effects.Reverb.Mix = 0.3;
        }));
        presets.Add(Preset("wave.physics-pad", "Rolling Ball", "Rollende Kugel", WavePresetCategories.Motion, sound =>
        {
            // Physik-Modus: jede Note stößt die Kugel an; sie rollt in die Mulde zurück und fährt dabei durch die Tabelle.
            Osc(sound, 0, "analog.sync", position: 0.3, level: 0.7, unison: 3, detune: 10.0);
            Osc(sound, 1, "additive.harmonics", position: 0.5, level: 0.35).Octave = 1;
            WaveFilterSettings filter = sound.Filters[0];
            filter.IsEnabled = true;
            filter.Type = WaveFilterType.Ladder12;
            filter.CutoffHz = 900.0;
            filter.Resonance = 0.3;
            filter.KeyTracking = 0.4;
            sound.PadX = 0.5;
            sound.PadY = 0.5;
            sound.PadPhysics.IsEnabled = true;
            sound.PadPhysics.IsLaunchedOnNote = true;
            sound.PadPhysics.BumpHeight = -0.6;
            sound.PadPhysics.Friction = 0.35;
            sound.PadPhysics.LaunchSpeed = 0.55;
            sound.PadPhysics.LaunchSpread = 0.6;
            sound.Modulate(WaveModSource.PadX, WaveModDestination.PositionA, 0.5);
            sound.Modulate(WaveModSource.PadY, WaveModDestination.Filter1Cutoff, 0.35);
            sound.Modulate(WaveModSource.PadDistance, WaveModDestination.FxReverb, 0.3);
            sound.Envelopes[0].AttackMilliseconds = 40.0;
            sound.Envelopes[0].SustainLevel = 0.85;
            sound.Envelopes[0].ReleaseMilliseconds = 900.0;
            sound.Effects.Chorus.IsEnabled = true;
            sound.Effects.Chorus.Mix = 0.3;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.2;
        }));

        AddMorePresets(presets);
    }
}
