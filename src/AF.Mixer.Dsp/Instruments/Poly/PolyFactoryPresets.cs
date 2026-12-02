namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Die Werksklänge von AF Poly.</summary>
public static partial class PolyPresets
{
    static partial void AddPresets(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("poly.p5-brass", "Synth Brass", "Synth-Brass", PolyPresetCategories.Brass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.9, 1.0).FineCents = 7.0;
            sound.FilterType = PolyFilterType.Curtis;
            sound.FilterCutoffHz = 700.0;
            sound.FilterResonance = 0.12;
            sound.FilterEnvelopeOctaves = 3.2;
            sound.FilterKeyTracking = 0.5;
            Envelope(sound.FilterEnvelope, 60.0, 700.0, 0.45, 300.0);
            Envelope(sound.AmplitudeEnvelope, 15.0, 400.0, 0.85, 280.0);
            sound.Vintage = 0.4;
        }));

        presets.Add(Preset("poly.p5-soft-pad", "Soft Poly Pad", "Sanfte Poly-Fläche", PolyPresetCategories.Pad, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 0.9, 0.6, pulse: 0.5, pulseWidth: 0.35);
            Osc(sound, 1, 0.8, 1.0).FineCents = -9.0;
            sound.FilterType = PolyFilterType.Ssm;
            sound.FilterCutoffHz = 1_100.0;
            sound.FilterResonance = 0.25;
            sound.FilterEnvelopeOctaves = 1.2;
            Envelope(sound.FilterEnvelope, 900.0, 2_500.0, 0.6, 1_800.0);
            Envelope(sound.AmplitudeEnvelope, 450.0, 1_500.0, 0.9, 1_600.0);
            sound.VelocityToAmplitude = 0.3;
            sound.Vintage = 0.55;
            sound.Lfos[0].RateHz = 0.35;
            sound.Matrix[0].Source = PolyModSource.Lfo1;
            sound.Matrix[0].Destination = PolyModDestination.Oscillator1PulseWidth;
            sound.Matrix[0].Amount = 0.35;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.22;
        }));

        presets.Add(Preset("poly.ju60-bass", "Juno Bass", "Juno-Bass", PolyPresetCategories.Bass, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 0.9, 1.0, pulse: 0.6, pulseWidth: 0.5);
            sound.SubLevel = 0.8;
            sound.FilterCutoffHz = 320.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 3.5;
            sound.FilterKeyTracking = 0.6;
            Envelope(sound.FilterEnvelope, 1.0, 260.0, 0.1, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 600.0, 0.75, 90.0);
            sound.Vintage = 0.2;
            sound.Effects.Chorus.Mode = PolyChorusMode.One;
            sound.Effects.Chorus.Mix = 0.35;
        }));

        presets.Add(Preset("poly.ju60-strings", "Juno Strings", "Juno-Streicher", PolyPresetCategories.Pad, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.4, pulseWidth: 0.42);
            sound.SubLevel = 0.2;
            sound.HighPassHz = PolyModels.JunoHighPassSteps[1];
            sound.FilterCutoffHz = 2_600.0;
            sound.FilterResonance = 0.05;
            sound.FilterEnvelopeOctaves = 0.6;
            Envelope(sound.FilterEnvelope, 600.0, 1_800.0, 0.7, 900.0);
            Envelope(sound.AmplitudeEnvelope, 350.0, 1_000.0, 0.9, 900.0);
            sound.VelocityToAmplitude = 0.25;
            sound.Vintage = 0.3;
            sound.Effects.Chorus.Mode = PolyChorusMode.Two;
            sound.Effects.Chorus.Mix = 0.55;
        }));

        presets.Add(Preset("poly.jp8-sync-lead", "Sync Lead", "Sync-Lead", PolyPresetCategories.Lead, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0).Semitones = 7;
            Osc(sound, 1, 0.0, 1.0);
            sound.IsSynced = true;
            sound.PolyModFilterEnvelope = 0.35;
            sound.PolyModToPitch = true;
            sound.FilterType = PolyFilterType.Ota24;
            sound.FilterCutoffHz = 2_400.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 1.5;
            Envelope(sound.FilterEnvelope, 1.0, 900.0, 0.2, 300.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 500.0, 0.9, 250.0);
            sound.VoiceCount = 8;
            sound.Vintage = 0.3;
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.Mix = 0.18;
        }));

        presets.Add(Preset("poly.jp8-silk-strings", "Silk Strings", "Seidige Streicher", PolyPresetCategories.Pad, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 0.9, 1.0);
            Osc(sound, 1, 0.9, 1.0).FineCents = 9.0;
            sound.HighPassHz = 180.0;
            sound.FilterType = PolyFilterType.Ota12;
            sound.FilterCutoffHz = 3_200.0;
            sound.FilterResonance = 0.1;
            sound.FilterEnvelopeOctaves = 0.5;
            Envelope(sound.FilterEnvelope, 700.0, 2_000.0, 0.8, 1_200.0);
            Envelope(sound.AmplitudeEnvelope, 500.0, 1_000.0, 0.95, 1_400.0);
            sound.VelocityToAmplitude = 0.2;
            sound.Vintage = 0.45;
            sound.Effects.Chorus.Mode = PolyChorusMode.Ensemble;
            sound.Effects.Chorus.Mix = 0.6;
            sound.Effects.Reverb.IsEnabled = true;
            sound.Effects.Reverb.Mix = 0.18;
        }));

        presets.Add(Preset("poly.obx-jump-brass", "Jump Brass", "Jump-Brass", PolyPresetCategories.Brass, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = -6.0;
            sound.FilterMode = 0.0;
            sound.FilterCutoffHz = 900.0;
            sound.FilterResonance = 0.25;
            sound.FilterEnvelopeOctaves = 3.0;
            sound.MixerDrive = 0.3;
            Envelope(sound.FilterEnvelope, 8.0, 350.0, 0.55, 200.0);
            Envelope(sound.AmplitudeEnvelope, 4.0, 300.0, 0.9, 180.0);
            sound.Vintage = 0.5;
        }));

        presets.Add(Preset("poly.p5-polymod-bells", "Poly-Mod Bells", "Poly-Mod-Glocken", PolyPresetCategories.KeysStabs, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 0.0, triangle: 1.0);
            Osc(sound, 1, 0.25, 0.0, triangle: 1.0).Semitones = 7;
            sound.Oscillators[1].Octave = 1;
            sound.PolyModOscillator = 0.45;
            sound.PolyModFilterEnvelope = 0.0;
            sound.PolyModToPitch = true;
            sound.FilterCutoffHz = 3_000.0;
            sound.FilterResonance = 0.0;
            sound.FilterEnvelopeOctaves = 1.5;
            Envelope(sound.FilterEnvelope, 1.0, 1_200.0, 0.0, 900.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 2_200.0, 0.0, 1_200.0);
            sound.VelocityToAmplitude = 0.6;
            sound.Vintage = 0.25;
        }));

        presets.Add(Preset("poly.p5-unison-bass", "Unison Bass", "Unison-Bass", PolyPresetCategories.Bass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.8, 0.0, pulse: 1.0, pulseWidth: 0.3).Octave = -1;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.UnisonVoices = 4;
            sound.UnisonDetuneCents = 9.0;
            sound.UnisonWidth = 0.3;
            sound.FilterType = PolyFilterType.Ssm;
            sound.FilterCutoffHz = 260.0;
            sound.FilterResonance = 0.25;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 1.0, 320.0, 0.15, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 500.0, 0.85, 90.0);
            sound.Vintage = 0.5;
        }));

        presets.Add(Preset("poly.obx-unison-lead", "Unison Lead", "Unison-Lead", PolyPresetCategories.Lead, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 5.0;
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 90.0;
            sound.UnisonVoices = 6;
            sound.UnisonDetuneCents = 14.0;
            sound.UnisonWidth = 0.8;
            sound.FilterCutoffHz = 1_600.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 1.8;
            Envelope(sound.FilterEnvelope, 5.0, 600.0, 0.4, 250.0);
            Envelope(sound.AmplitudeEnvelope, 3.0, 400.0, 0.95, 220.0);
            sound.Vintage = 0.45;
        }));

        presets.Add(Preset("poly.ju60-binaural-pad", "Wide Binaural Pad", "Breite Binaural-Fläche", PolyPresetCategories.Pad, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.5, pulseWidth: 0.4);
            sound.SubLevel = 0.15;
            sound.IsBinaural = true;
            sound.Vintage = 0.8;
            sound.FilterCutoffHz = 1_900.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 1_200.0, 2_000.0, 0.6, 1_500.0);
            Envelope(sound.AmplitudeEnvelope, 800.0, 1_500.0, 0.9, 1_800.0);
            sound.VelocityToAmplitude = 0.2;
            sound.Effects.Chorus.Mode = PolyChorusMode.One;
            sound.Effects.Chorus.Mix = 0.4;
        }));

        presets.Add(Built("poly.split-bass-pad", "Bass Left, Pad Right", "Bass links, Fläche rechts", PolyPresetCategories.Layers, () =>
        {
            PolyParameters sound = FindByIdentifier("poly.p5-soft-pad")!.CreateParameters();
            sound.LayerB = FindByIdentifier("poly.ju60-bass")!.CreateParameters();
            sound.LayerMode = PolyLayerMode.Split;
            sound.SplitNote = 55;
            return sound;
        }));

        presets.Add(Built("poly.dual-brass-strings", "Brass over Strings", "Brass über Streichern", PolyPresetCategories.Layers, () =>
        {
            PolyParameters sound = FindByIdentifier("poly.jp8-silk-strings")!.CreateParameters();
            sound.LayerB = FindByIdentifier("poly.obx-jump-brass")!.CreateParameters();
            sound.LayerMode = PolyLayerMode.Dual;
            sound.LayerBalance = -0.25;
            return sound;
        }));

        AddMorePresets(presets);
        AddJuno60Presets(presets);
    }
}
