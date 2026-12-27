using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Weitere Werksklänge von AF Poly: jedes Modell ist in jeder Kategorie mindestens einmal vertreten.</summary>
public static partial class PolyPresets
{
    private static void AddMorePresets(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        AddPads(presets);
        AddBrass(presets);
        AddKeys(presets);
        AddLeads(presets);
        AddBasses(presets);
        AddSequences(presets);
        AddLayersAndEffects(presets);
        AddVocoderPresets(presets);
    }

    private static void AddPads(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("poly.ju60-eighties-pad", "Eighties Chorus Pad", "Achtziger-Fläche mit Chorus", PolyPresetCategories.Pad, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.6, pulseWidth: 0.4);
            sound.SubLevel = 0.25;
            sound.HighPassHz = PolyModels.JunoHighPassSteps[1];
            sound.FilterCutoffHz = 1_800.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 0.8;
            Envelope(sound.FilterEnvelope, 800.0, 2_000.0, 0.6, 1_200.0);
            Envelope(sound.AmplitudeEnvelope, 600.0, 1_000.0, 0.9, 1_400.0);
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.4);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Oscillator1PulseWidth, 0.4);
            Chorus(sound, PolyChorusMode.Two, 0.6);
            sound.VelocityToAmplitude = 0.2;
        }));

        presets.Add(Preset("poly.obx-warm-strings", "Warm Strings", "Warme Streicher", PolyPresetCategories.Pad, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 8.0;
            sound.FilterCutoffHz = 2_000.0;
            sound.FilterResonance = 0.1;
            sound.FilterEnvelopeOctaves = 0.7;
            sound.PanSpread = 0.7;
            Envelope(sound.FilterEnvelope, 600.0, 1_500.0, 0.7, 900.0);
            Envelope(sound.AmplitudeEnvelope, 450.0, 1_000.0, 0.9, 1_100.0);
            Chorus(sound, PolyChorusMode.Ensemble, 0.5);
            Hall(sound, 0.2);
            sound.VelocityToAmplitude = 0.2;
            sound.Vintage = 0.5;
        }));

        presets.Add(Preset("poly.p5-filter-sweep-pad", "Slow Filter Sweep", "Langsamer Filterschwung", PolyPresetCategories.Pad, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.9, 1.0).FineCents = -7.0;
            sound.FilterType = PolyFilterType.Ssm;
            sound.FilterCutoffHz = 500.0;
            sound.FilterResonance = 0.45;
            sound.FilterEnvelopeOctaves = 3.5;
            Envelope(sound.FilterEnvelope, 3_000.0, 4_000.0, 0.3, 2_500.0);
            Envelope(sound.AmplitudeEnvelope, 900.0, 1_500.0, 0.9, 2_000.0);
            Hall(sound, 0.25, 3.5);
            sound.VelocityToAmplitude = 0.2;
            sound.Vintage = 0.5;
        }));

        presets.Add(Preset("poly.jp8-glass-pad", "Glass Pad", "Glas-Fläche", PolyPresetCategories.Pad, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 0.8, 0.0, pulse: 1.0, pulseWidth: 0.2);
            Osc(sound, 1, 0.7, 0.0, triangle: 1.0).Octave = 1;
            sound.CrossModAmount = 0.15;
            sound.HighPassHz = 300.0;
            sound.FilterCutoffHz = 4_000.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 0.5;
            Envelope(sound.FilterEnvelope, 1_000.0, 2_000.0, 0.7, 2_000.0);
            Envelope(sound.AmplitudeEnvelope, 700.0, 1_500.0, 0.85, 2_200.0);
            Echo(sound, 0.15);
            Hall(sound, 0.3, 4.0);
            sound.VelocityToAmplitude = 0.3;
        }));

        presets.Add(Preset("poly.obx-binaural-choir", "Binaural Choir", "Binauraler Chor", PolyPresetCategories.Pad, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 0.6, pulse: 0.5, pulseWidth: 0.3);
            Osc(sound, 1, 0.8, 1.0).FineCents = 5.0;
            sound.FilterMode = 1.0;
            sound.FilterCutoffHz = 1_100.0;
            sound.FilterResonance = 0.5;
            sound.FilterEnvelopeOctaves = 0.6;
            sound.IsBinaural = true;
            Envelope(sound.FilterEnvelope, 900.0, 2_000.0, 0.7, 1_500.0);
            Envelope(sound.AmplitudeEnvelope, 1_000.0, 2_000.0, 0.9, 2_000.0);
            Lfo(sound, 0, WaveLfoShape.Sine, 0.25, isPerVoice: false);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Cutoff, 0.08);
            Hall(sound, 0.35, 4.0);
            sound.VelocityToAmplitude = 0.15;
            sound.Vintage = 0.7;
            sound.OutputGainDecibels = 7.0;
        }));

        presets.Add(Preset("poly.ju60-dark-pad", "Dark Juno Pad", "Dunkle Juno-Fläche", PolyPresetCategories.Pad, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.3, pulseWidth: 0.45);
            sound.SubLevel = 0.6;
            sound.FilterCutoffHz = 700.0;
            sound.FilterResonance = 0.35;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 1_500.0, 3_000.0, 0.5, 1_500.0);
            Envelope(sound.AmplitudeEnvelope, 900.0, 1_500.0, 0.9, 1_800.0);
            Chorus(sound, PolyChorusMode.One, 0.5);
            Hall(sound, 0.2);
            sound.VelocityToAmplitude = 0.2;
        }));

        presets.Add(Preset("poly.p5-vintage-pad", "Vintage Poly Pad", "Vintage-Fläche", PolyPresetCategories.Pad, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.35).FineCents = 4.0;
            sound.FilterCutoffHz = 1_400.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 700.0, 2_000.0, 0.6, 1_200.0);
            Envelope(sound.AmplitudeEnvelope, 500.0, 1_200.0, 0.9, 1_500.0);
            Lfo(sound, 0, WaveLfoShape.Triangle, 4.5, delayMilliseconds: 800.0, fadeMilliseconds: 1_200.0);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Pitch, 0.004);
            Hall(sound, 0.22);
            sound.VelocityToAmplitude = 0.2;
            sound.Vintage = 0.9;
        }));

        presets.Add(Preset("poly.jp8-wide-unison-pad", "Wide Unison Pad", "Breite Unison-Fläche", PolyPresetCategories.Pad, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.0, 1.0);
            sound.UnisonVoices = 3;
            sound.UnisonDetuneCents = 14.0;
            sound.UnisonWidth = 1.0;
            sound.VoiceCount = 32;
            sound.FilterCutoffHz = 2_400.0;
            sound.FilterResonance = 0.1;
            sound.FilterEnvelopeOctaves = 0.5;
            Envelope(sound.FilterEnvelope, 800.0, 2_000.0, 0.8, 1_500.0);
            Envelope(sound.AmplitudeEnvelope, 600.0, 1_500.0, 0.9, 1_600.0);
            Hall(sound, 0.25, 3.0);
            sound.VelocityToAmplitude = 0.2;
        }));

        presets.Add(Preset("poly.obx-pwm-pad", "PWM Pad", "PWM-Fläche", PolyPresetCategories.Pad, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.5);
            Osc(sound, 1, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.5).FineCents = 6.0;
            sound.FilterCutoffHz = 1_600.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 0.8;
            Envelope(sound.FilterEnvelope, 600.0, 1_500.0, 0.6, 1_000.0);
            Envelope(sound.AmplitudeEnvelope, 500.0, 1_200.0, 0.9, 1_300.0);
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.6);
            Lfo(sound, 1, WaveLfoShape.Sine, 0.45, isPerVoice: false);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Oscillator1PulseWidth, 0.6);
            Mod(sound, PolyModSource.Lfo2, PolyModDestination.Oscillator2PulseWidth, -0.6);
            Chorus(sound, PolyChorusMode.One, 0.3);
            sound.VelocityToAmplitude = 0.2;
        }));

        presets.Add(Preset("poly.ju60-air-pad", "Airy Juno Pad", "Luftige Juno-Fläche", PolyPresetCategories.Pad, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 0.9, 1.0, pulse: 0.3, pulseWidth: 0.3);
            sound.NoiseLevel = 0.12;
            sound.HighPassHz = PolyModels.JunoHighPassSteps[2];
            sound.FilterCutoffHz = 3_200.0;
            sound.FilterResonance = 0.25;
            sound.FilterEnvelopeOctaves = 0.5;
            Envelope(sound.FilterEnvelope, 1_500.0, 2_500.0, 0.8, 2_000.0);
            Envelope(sound.AmplitudeEnvelope, 1_200.0, 1_500.0, 0.9, 2_500.0);
            Chorus(sound, PolyChorusMode.Both, 0.5);
            Hall(sound, 0.35, 4.5);
            sound.VelocityToAmplitude = 0.15;
        }));
    }

    private static void AddBrass(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        // Fettes Oberheim-Brass: Säge und Puls im ersten Oszillator gleichphasig gemischt, zweiter Sägezahn verstimmt,
        // der Mixer übersteuert ins SEM-Filter.
        presets.Add(Preset("poly.obx-fat-brass", "Fat Brass", "Fettes Brass", PolyPresetCategories.Brass, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.7);
            Osc(sound, 1, 1.0, 1.0).FineCents = 7.0;
            sound.MixerDrive = 0.4;
            sound.FilterDrive = 0.4;
            sound.FilterCutoffHz = 600.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 45.0, 700.0, 0.45, 300.0);
            Envelope(sound.AmplitudeEnvelope, 20.0, 500.0, 0.85, 300.0);
            Hall(sound, 0.12);
            sound.VelocityToAmplitude = 0.35;
        }));

        presets.Add(Preset("poly.p5-soft-horn-brass", "Soft Horn", "Sanftes Horn", PolyPresetCategories.Brass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.7, 1.0).FineCents = 5.0;
            sound.FilterType = PolyFilterType.Ssm;
            sound.FilterCutoffHz = 450.0;
            sound.FilterResonance = 0.08;
            sound.FilterEnvelopeOctaves = 2.6;
            Envelope(sound.FilterEnvelope, 120.0, 900.0, 0.5, 350.0);
            Envelope(sound.AmplitudeEnvelope, 60.0, 600.0, 0.85, 350.0);
            Hall(sound, 0.15);
            sound.VelocityToAmplitude = 0.4;
        }));

        presets.Add(Preset("poly.jp8-stab-brass", "Jupiter Brass", "Jupiter-Brass", PolyPresetCategories.Brass, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = -8.0;
            sound.FilterCutoffHz = 600.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 3.5;
            Envelope(sound.FilterEnvelope, 25.0, 500.0, 0.4, 250.0);
            Envelope(sound.AmplitudeEnvelope, 10.0, 400.0, 0.85, 250.0);
            sound.PanSpread = 0.4;
            sound.Vintage = 0.35;
        }));

        presets.Add(Preset("poly.ju60-brass", "Juno Brass", "Juno-Brass", PolyPresetCategories.Brass, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.5, pulseWidth: 0.5);
            sound.SubLevel = 0.3;
            sound.FilterCutoffHz = 500.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 40.0, 600.0, 0.4, 300.0);
            Envelope(sound.AmplitudeEnvelope, 20.0, 500.0, 0.85, 300.0);
            Chorus(sound, PolyChorusMode.One, 0.4);
        }));

        presets.Add(Preset("poly.obx-fanfare-brass", "Fanfare", "Fanfare", PolyPresetCategories.Brass, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).Octave = 1;
            sound.Oscillators[1].FineCents = 4.0;
            sound.FilterCutoffHz = 700.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 3.2;
            sound.PanSpread = 0.6;
            Envelope(sound.FilterEnvelope, 15.0, 450.0, 0.5, 220.0);
            Envelope(sound.AmplitudeEnvelope, 6.0, 300.0, 0.9, 200.0);
            Hall(sound, 0.12);
            sound.OutputGainDecibels = -3.0;
            sound.Vintage = 0.5;
        }));

        presets.Add(Preset("poly.p5-swell-brass", "Brass Swell", "Brass-Anschwellen", PolyPresetCategories.Brass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 9.0;
            sound.FilterCutoffHz = 350.0;
            sound.FilterResonance = 0.12;
            sound.FilterEnvelopeOctaves = 3.8;
            Envelope(sound.FilterEnvelope, 700.0, 800.0, 0.7, 400.0);
            Envelope(sound.AmplitudeEnvelope, 300.0, 500.0, 0.9, 400.0);
            Mod(sound, PolyModSource.Aftertouch, PolyModDestination.Cutoff, 0.3);
            Hall(sound, 0.15);
        }));

        presets.Add(Preset("poly.jp8-unison-brass", "Unison Brass", "Unison-Brass", PolyPresetCategories.Brass, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.0, 1.0);
            sound.UnisonVoices = 4;
            sound.UnisonDetuneCents = 10.0;
            sound.UnisonWidth = 0.7;
            sound.VoiceCount = 32;
            sound.FilterCutoffHz = 650.0;
            sound.FilterResonance = 0.12;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 30.0, 600.0, 0.45, 280.0);
            Envelope(sound.AmplitudeEnvelope, 12.0, 400.0, 0.9, 280.0);
        }));
    }

    private static void AddKeys(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("poly.p5-poly-stab", "Poly Stab", "Poly-Stab", PolyPresetCategories.KeysStabs, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 7.0;
            sound.FilterCutoffHz = 900.0;
            sound.FilterResonance = 0.25;
            sound.FilterEnvelopeOctaves = 3.5;
            Envelope(sound.FilterEnvelope, 1.0, 250.0, 0.0, 200.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 550.0, 0.15, 250.0);
            Hall(sound, 0.15);
            sound.VelocityToAmplitude = 0.6;
        }));

        presets.Add(Preset("poly.ju60-house-chord", "House Chord", "House-Akkord", PolyPresetCategories.KeysStabs, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.7, pulseWidth: 0.35);
            sound.FilterCutoffHz = 1_200.0;
            sound.FilterResonance = 0.35;
            sound.FilterEnvelopeOctaves = 2.5;
            Envelope(sound.FilterEnvelope, 1.0, 300.0, 0.15, 200.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 500.0, 0.3, 250.0);
            Chorus(sound, PolyChorusMode.Two, 0.5);
            Echo(sound, 0.2);
            sound.VelocityToAmplitude = 0.5;
            sound.OutputGainDecibels = 6.0;
        }));

        presets.Add(Preset("poly.jp8-glass-keys", "Glass Keys", "Glas-Keys", PolyPresetCategories.KeysStabs, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, triangle: 1.0);
            Osc(sound, 1, 0.3, 0.0, triangle: 1.0).Semitones = 12;
            sound.CrossModAmount = 0.35;
            sound.FilterCutoffHz = 3_500.0;
            sound.FilterResonance = 0.1;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 1.0, 1_500.0, 0.2, 800.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 1_800.0, 0.2, 900.0);
            Hall(sound, 0.2);
            sound.VelocityToAmplitude = 0.6;
        }));

        presets.Add(Preset("poly.obx-clav-keys", "Funky Keys", "Funky-Keys", PolyPresetCategories.KeysStabs, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.2);
            Osc(sound, 1, 0.5, 1.0).Octave = 1;
            sound.FilterMode = 1.2;
            sound.FilterCutoffHz = 1_400.0;
            sound.FilterResonance = 0.4;
            sound.FilterEnvelopeOctaves = 2.5;
            Envelope(sound.FilterEnvelope, 1.0, 180.0, 0.1, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 350.0, 0.4, 120.0);
            sound.VelocityToAmplitude = 0.7;
            sound.FilterVelocityOctaves = 1.5;
            sound.OutputGainDecibels = 7.0;
        }));

        presets.Add(Preset("poly.p5-sync-keys", "Sync Keys", "Sync-Keys", PolyPresetCategories.KeysStabs, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0).Semitones = 5;
            Osc(sound, 1, 0.3, 1.0);
            sound.IsSynced = true;
            sound.PolyModFilterEnvelope = 0.25;
            sound.PolyModToPitch = true;
            sound.FilterCutoffHz = 1_800.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 1.5;
            Envelope(sound.FilterEnvelope, 1.0, 600.0, 0.2, 300.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 900.0, 0.3, 300.0);
            sound.VelocityToAmplitude = 0.5;
            sound.OutputGainDecibels = -2.0;
        }));

        presets.Add(Preset("poly.ju60-organ-keys", "Juno Organ", "Juno-Orgel", PolyPresetCategories.KeysStabs, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 0.8, 0.0, pulse: 1.0, pulseWidth: 0.5);
            sound.SubLevel = 0.7;
            sound.FilterCutoffHz = 2_200.0;
            sound.FilterResonance = 0.0;
            sound.FilterEnvelopeOctaves = 0.0;
            sound.IsAmplitudeGated = true;
            Chorus(sound, PolyChorusMode.Both, 0.6);
            sound.VelocityToAmplitude = 0.0;
            sound.OutputGainDecibels = -6.0;
        }));

        presets.Add(Preset("poly.jp8-bell-keys", "Cross-Mod Bell Keys", "Cross-Mod-Glocken-Keys", PolyPresetCategories.KeysStabs, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, triangle: 1.0);
            Osc(sound, 1, 0.0, 0.0, triangle: 1.0).Semitones = 7;
            sound.Oscillators[1].Octave = 1;
            sound.CrossModAmount = 0.6;
            sound.FilterCutoffHz = 5_000.0;
            sound.FilterEnvelopeOctaves = 0.0;
            Envelope(sound.AmplitudeEnvelope, 1.0, 2_500.0, 0.0, 1_500.0);
            Hall(sound, 0.25, 3.0);
            sound.VelocityToAmplitude = 0.6;
            sound.OutputGainDecibels = -2.0;
        }));

        presets.Add(Preset("poly.obx-poly-stab", "Oberheim Stab", "Oberheim-Stab", PolyPresetCategories.KeysStabs, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = -9.0;
            sound.FilterCutoffHz = 800.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 3.5;
            sound.MixerDrive = 0.25;
            Envelope(sound.FilterEnvelope, 1.0, 300.0, 0.05, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 500.0, 0.2, 200.0);
            sound.PanSpread = 0.5;
            sound.VelocityToAmplitude = 0.6;
            sound.OutputGainDecibels = -4.0;
        }));

        presets.Add(Preset("poly.p5-electric-keys", "Analog E-Piano", "Analoges E-Piano", PolyPresetCategories.KeysStabs, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, triangle: 1.0);
            Osc(sound, 1, 0.25, 0.0, pulse: 1.0, pulseWidth: 0.1).Octave = 1;
            sound.FilterCutoffHz = 1_600.0;
            sound.FilterEnvelopeOctaves = 1.5;
            Envelope(sound.FilterEnvelope, 1.0, 800.0, 0.2, 400.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 1_800.0, 0.25, 500.0);
            Lfo(sound, 0, WaveLfoShape.Sine, 4.0, isPerVoice: false);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Pan, 0.3);
            Chorus(sound, PolyChorusMode.One, 0.3);
            sound.VelocityToAmplitude = 0.7;
        }));
    }

    private static void AddLeads(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("poly.p5-whistle-lead", "Whistling Lead", "Pfeifender Lead", PolyPresetCategories.Lead, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, triangle: 1.0);
            Osc(sound, 1, 0.0, 1.0);
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 70.0;
            sound.FilterCutoffHz = 2_500.0;
            sound.FilterResonance = 0.6;
            sound.FilterEnvelopeOctaves = 0.5;
            Envelope(sound.AmplitudeEnvelope, 15.0, 300.0, 0.95, 250.0);
            Lfo(sound, 0, WaveLfoShape.Sine, 5.5, delayMilliseconds: 300.0, fadeMilliseconds: 500.0);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Pitch, 0.006);
            Echo(sound, 0.2);
        }));

        presets.Add(Preset("poly.ju60-square-lead", "Square Lead", "Rechteck-Lead", PolyPresetCategories.Lead, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.5);
            sound.SubLevel = 0.4;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.FilterCutoffHz = 1_800.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 1.5;
            Envelope(sound.FilterEnvelope, 1.0, 400.0, 0.4, 200.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 0.9, 180.0);
            Chorus(sound, PolyChorusMode.One, 0.3);
            Echo(sound, 0.18);
        }));

        presets.Add(Preset("poly.jp8-unison-lead", "Jupiter Unison Lead", "Jupiter-Unison-Lead", PolyPresetCategories.Lead, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.4).Octave = -1;
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 60.0;
            sound.UnisonVoices = 4;
            sound.UnisonDetuneCents = 12.0;
            sound.UnisonWidth = 0.6;
            sound.FilterCutoffHz = 1_800.0;
            sound.FilterResonance = 0.25;
            sound.FilterEnvelopeOctaves = 2.0;
            Envelope(sound.FilterEnvelope, 2.0, 500.0, 0.5, 300.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 0.95, 250.0);
        }));

        presets.Add(Preset("poly.obx-sync-lead", "Oberheim Sync Lead", "Oberheim-Sync-Lead", PolyPresetCategories.Lead, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0).Semitones = 12;
            Osc(sound, 1, 0.4, 1.0);
            sound.IsSynced = true;
            sound.PolyModFilterEnvelope = 0.4;
            sound.PolyModToPitch = true;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.FilterCutoffHz = 3_000.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 1.0, 1_200.0, 0.1, 300.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 400.0, 0.9, 200.0);
            Echo(sound, 0.15);
            sound.OutputGainDecibels = -3.0;
        }));

        presets.Add(Preset("poly.p5-poly-lead", "Poly Lead", "Poly-Lead", PolyPresetCategories.Lead, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 12.0;
            sound.FilterType = PolyFilterType.Ssm;
            sound.FilterCutoffHz = 1_500.0;
            sound.FilterResonance = 0.35;
            sound.FilterEnvelopeOctaves = 2.0;
            Envelope(sound.FilterEnvelope, 5.0, 700.0, 0.4, 300.0);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 0.9, 300.0);
            sound.GlideMilliseconds = 40.0;
            Echo(sound, 0.15);
        }));

        presets.Add(Preset("poly.ju60-arp-lead", "Bright Juno Lead", "Heller Juno-Lead", PolyPresetCategories.Lead, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 0.5, pulseWidth: 0.25);
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 50.0;
            sound.FilterCutoffHz = 2_800.0;
            sound.FilterResonance = 0.45;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 1.0, 500.0, 0.5, 250.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 300.0, 0.9, 200.0);
            Lfo(sound, 0, WaveLfoShape.Triangle, 6.0, delayMilliseconds: 400.0, fadeMilliseconds: 300.0);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Pitch, 0.005);
            Chorus(sound, PolyChorusMode.Two, 0.3);
            sound.OutputGainDecibels = 4.0;
        }));
    }

    private static void AddBasses(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        // Hohler Prophet-Bass: Säge und Puls im ersten Oszillator gleichphasig (kräftiger Grundton, betonte ungerade
        // Obertöne), zweiter Sägezahn eine Oktave tiefer, Curtis-Filter mit Drive.
        presets.Add(Preset("poly.p5-hollow-bass", "Hollow Bass", "Hohler Bass", PolyPresetCategories.Bass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0, pulse: 1.0);
            Osc(sound, 1, 0.7, 1.0).Octave = -1;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.MixerDrive = 0.3;
            sound.FilterDrive = 0.5;
            sound.FilterCutoffHz = 280.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 3.2;
            Envelope(sound.FilterEnvelope, 1.0, 260.0, 0.25, 140.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 700.0, 0.85, 110.0);
            sound.VelocityToAmplitude = 0.35;
        }));

        presets.Add(Preset("poly.p5-pluck-bass", "Pluck Bass", "Pluck-Bass", PolyPresetCategories.Bass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.8, 0.0, pulse: 1.0, pulseWidth: 0.5).Octave = -1;
            sound.FilterCutoffHz = 200.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 4.0;
            Envelope(sound.FilterEnvelope, 1.0, 180.0, 0.0, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 500.0, 0.3, 100.0);
            sound.VelocityToAmplitude = 0.4;
        }));

        presets.Add(Preset("poly.jp8-deep-bass", "Jupiter Bass", "Jupiter-Bass", PolyPresetCategories.Bass, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.5).Octave = -1;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.FilterCutoffHz = 250.0;
            sound.FilterResonance = 0.35;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 1.0, 300.0, 0.2, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 600.0, 0.8, 120.0);
        }));

        presets.Add(Preset("poly.obx-growl-bass", "Oberheim Bass", "Oberheim-Bass", PolyPresetCategories.Bass, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = -10.0;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.FilterCutoffHz = 300.0;
            sound.FilterResonance = 0.45;
            sound.FilterEnvelopeOctaves = 3.0;
            sound.MixerDrive = 0.4;
            Envelope(sound.FilterEnvelope, 1.0, 250.0, 0.25, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 400.0, 0.85, 120.0);
            sound.OutputGainDecibels = -4.0;
        }));

        presets.Add(Preset("poly.ju60-sub-bass", "Juno Sub Bass", "Juno-Sub-Bass", PolyPresetCategories.Bass, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 0.6, 0.0, pulse: 1.0, pulseWidth: 0.5);
            sound.SubLevel = 1.0;
            sound.SubOctaves = 1;
            sound.FilterCutoffHz = 180.0;
            sound.FilterResonance = 0.1;
            sound.FilterEnvelopeOctaves = 2.0;
            Envelope(sound.FilterEnvelope, 1.0, 200.0, 0.2, 100.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 800.0, 0.9, 100.0);
        }));

        presets.Add(Preset("poly.p5-sync-bass", "Sync Bass", "Sync-Bass", PolyPresetCategories.Bass, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0).Semitones = 7;
            Osc(sound, 1, 0.6, 0.0, pulse: 1.0, pulseWidth: 0.5).Octave = -1;
            sound.IsSynced = true;
            sound.PolyModFilterEnvelope = 0.3;
            sound.PolyModToPitch = true;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.FilterCutoffHz = 600.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 2.0;
            Envelope(sound.FilterEnvelope, 1.0, 300.0, 0.1, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 400.0, 0.8, 100.0);
            sound.OutputGainDecibels = -2.0;
        }));

        presets.Add(Preset("poly.jp8-acid-bass", "Resonant Bass", "Resonanz-Bass", PolyPresetCategories.Bass, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            sound.Oscillators[1].Level = 0.0;
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 60.0;
            sound.FilterType = PolyFilterType.Ota12;
            sound.FilterCutoffHz = 300.0;
            sound.FilterResonance = 0.75;
            sound.FilterEnvelopeOctaves = 3.5;
            Envelope(sound.FilterEnvelope, 1.0, 220.0, 0.1, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 300.0, 0.8, 100.0);
            sound.FilterVelocityOctaves = 2.0;
            sound.OutputGainDecibels = -2.0;
        }));
    }

    private static void AddSequences(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("poly.ju60-arp-pulse", "Arp Pulse", "Arp-Puls", PolyPresetCategories.Sequence, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.3);
            sound.FilterCutoffHz = 900.0;
            sound.FilterResonance = 0.4;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 1.0, 220.0, 0.05, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 450.0, 0.25, 150.0);
            Chorus(sound, PolyChorusMode.One, 0.4);
            Echo(sound, 0.25);
        }));

        presets.Add(Preset("poly.p5-gated-chords", "Gated Chords", "Gated Chords", PolyPresetCategories.Sequence, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 7.0;
            sound.FilterCutoffHz = 1_400.0;
            sound.FilterResonance = 0.2;
            sound.FilterEnvelopeOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 5.0, 800.0, 0.6, 300.0);
            Envelope(sound.AmplitudeEnvelope, 5.0, 500.0, 0.9, 300.0);
            WaveLfoSettings gate = sound.Lfos[0];
            gate.Shape = WaveLfoShape.Square;
            gate.IsTempoSynced = true;
            gate.Division = WaveSyncDivision.Sixteenth;
            gate.IsUnipolar = true;
            gate.IsPerVoice = false;
            gate.IsRetriggered = false;
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Amplitude, -1.0);
            Echo(sound, 0.15);
        }));

        presets.Add(Preset("poly.jp8-eighth-sequence", "Eighth Sequence", "Achtel-Sequenz", PolyPresetCategories.Sequence, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.5, 0.0, pulse: 1.0, pulseWidth: 0.4).Octave = 1;
            sound.FilterCutoffHz = 700.0;
            sound.FilterResonance = 0.5;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 1.0, 250.0, 0.05, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 400.0, 0.25, 120.0);
            Echo(sound, 0.3, WaveSyncDivision.Eighth, 0.4);
            sound.OutputGainDecibels = 6.0;
        }));

        presets.Add(Preset("poly.obx-sequence-stab", "Sequence Stab", "Sequenz-Stab", PolyPresetCategories.Sequence, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).Semitones = 7;
            sound.FilterCutoffHz = 900.0;
            sound.FilterResonance = 0.35;
            sound.FilterEnvelopeOctaves = 3.0;
            Envelope(sound.FilterEnvelope, 1.0, 140.0, 0.0, 100.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 400.0, 0.25, 120.0);
            sound.PanSpread = 0.8;
            Echo(sound, 0.2);
            sound.OutputGainDecibels = 4.0;
        }));

        presets.Add(Preset("poly.ju60-bubble-seq", "Bubble Sequence", "Blubber-Sequenz", PolyPresetCategories.Sequence, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            sound.SubLevel = 0.3;
            sound.FilterCutoffHz = 500.0;
            sound.FilterResonance = 0.65;
            sound.FilterEnvelopeOctaves = 2.5;
            Envelope(sound.FilterEnvelope, 1.0, 200.0, 0.05, 100.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 350.0, 0.3, 100.0);
            Mod(sound, PolyModSource.RandomPerNote, PolyModDestination.Cutoff, 0.15);
            Echo(sound, 0.25, WaveSyncDivision.Sixteenth, 0.3);
            sound.OutputGainDecibels = 6.0;
        }));

        presets.Add(Preset("poly.p5-arp-bells", "Arp Bells", "Arp-Glocken", PolyPresetCategories.Sequence, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, triangle: 1.0);
            Osc(sound, 1, 0.2, 0.0, triangle: 1.0).Semitones = 7;
            sound.PolyModOscillator = 0.35;
            sound.PolyModToPitch = true;
            sound.FilterCutoffHz = 4_000.0;
            sound.FilterEnvelopeOctaves = 0.0;
            Envelope(sound.AmplitudeEnvelope, 1.0, 600.0, 0.0, 400.0);
            Echo(sound, 0.3);
            Hall(sound, 0.2);
            sound.OutputGainDecibels = 5.0;
        }));

        presets.Add(Preset("poly.jp8-trance-gate", "Trance Gate", "Trance-Gate", PolyPresetCategories.Sequence, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 1.0, 1.0).FineCents = 10.0;
            sound.UnisonVoices = 2;
            sound.UnisonDetuneCents = 15.0;
            sound.UnisonWidth = 0.9;
            sound.VoiceCount = 32;
            sound.FilterCutoffHz = 2_000.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 0.5;
            Envelope(sound.AmplitudeEnvelope, 5.0, 500.0, 0.9, 300.0);
            WaveLfoSettings gate = sound.Lfos[0];
            gate.Shape = WaveLfoShape.Square;
            gate.IsTempoSynced = true;
            gate.Division = WaveSyncDivision.Sixteenth;
            gate.IsUnipolar = true;
            gate.IsPerVoice = false;
            gate.IsRetriggered = false;
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Amplitude, -0.9);
            Hall(sound, 0.15);
        }));

        presets.Add(Preset("poly.obx-pulse-arp", "Pulse Arp", "Puls-Arp", PolyPresetCategories.Sequence, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.25);
            Osc(sound, 1, 0.6, 0.0, pulse: 1.0, pulseWidth: 0.5).Octave = -1;
            sound.FilterMode = 0.6;
            sound.FilterCutoffHz = 1_200.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 2.5;
            Envelope(sound.FilterEnvelope, 1.0, 160.0, 0.0, 100.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 400.0, 0.25, 120.0);
            Echo(sound, 0.25, WaveSyncDivision.DottedEighth, 0.35);
            sound.OutputGainDecibels = 6.0;
        }));
    }

    private static void AddLayersAndEffects(List<(InstrumentPreset<PolyParameters> Preset, string Category)> presets)
    {
        presets.Add(Built("poly.split-obx-bass-strings", "Bass and Strings", "Bass und Streicher", PolyPresetCategories.Layers, () =>
        {
            PolyParameters sound = FindByIdentifier("poly.obx-warm-strings")!.CreateParameters();
            sound.LayerB = FindByIdentifier("poly.obx-growl-bass")!.CreateParameters();
            sound.LayerMode = PolyLayerMode.Split;
            sound.SplitNote = 53;
            return sound;
        }));

        presets.Add(Built("poly.dual-juno-pad-bells", "Pad with Bells", "Fläche mit Glocken", PolyPresetCategories.Layers, () =>
        {
            PolyParameters sound = FindByIdentifier("poly.ju60-eighties-pad")!.CreateParameters();
            sound.LayerB = FindByIdentifier("poly.jp8-glass-keys")!.CreateParameters();
            sound.LayerMode = PolyLayerMode.Dual;
            sound.LayerBalance = 0.2;
            return sound;
        }));

        presets.Add(Preset("poly.jp8-crossmod-bell", "Cross-Mod Bell", "Cross-Mod-Glocke", PolyPresetCategories.Effects, PolyModel.Jp8, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.5);
            Osc(sound, 1, 0.0, 0.0, triangle: 1.0).Semitones = 11;
            sound.Oscillators[1].Octave = 1;
            sound.CrossModAmount = 0.9;
            sound.FilterCutoffHz = 6_000.0;
            sound.FilterEnvelopeOctaves = 0.0;
            Envelope(sound.AmplitudeEnvelope, 1.0, 3_000.0, 0.0, 2_000.0);
            Hall(sound, 0.35, 5.0);
            sound.OutputGainDecibels = -4.0;
        }));

        presets.Add(Preset("poly.ju60-noise-storm", "Noise Storm", "Rausch-Sturm", PolyPresetCategories.Effects, PolyModel.Ju60, sound =>
        {
            Osc(sound, 0, 0.0, 1.0);
            sound.NoiseLevel = 1.0;
            sound.FilterCutoffHz = 900.0;
            sound.FilterResonance = 0.7;
            sound.FilterEnvelopeOctaves = 0.0;
            Envelope(sound.AmplitudeEnvelope, 350.0, 1_000.0, 0.9, 1_500.0);
            Lfo(sound, 0, WaveLfoShape.SmoothRandom, 0.6, isPerVoice: false);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Cutoff, 0.35);
            Chorus(sound, PolyChorusMode.Two, 0.6);
            Hall(sound, 0.4, 4.0);
            sound.FilterKeyTracking = 1.0;
            sound.OutputGainDecibels = 9.0;
        }));

        presets.Add(Preset("poly.obx-siren", "Siren", "Sirene", PolyPresetCategories.Effects, PolyModel.Obx, sound =>
        {
            Osc(sound, 0, 1.0, 0.0, pulse: 1.0, pulseWidth: 0.5);
            Osc(sound, 1, 0.0, 1.0);
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.FilterCutoffHz = 3_000.0;
            sound.FilterEnvelopeOctaves = 0.0;
            Envelope(sound.AmplitudeEnvelope, 20.0, 500.0, 1.0, 800.0);
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.5, isPerVoice: true);
            Mod(sound, PolyModSource.Lfo1, PolyModDestination.Pitch, 0.3);
            Echo(sound, 0.25);
            sound.OutputGainDecibels = -4.0;
        }));

        presets.Add(Preset("poly.p5-sync-sweep-fx", "Sync Sweep", "Sync-Fahrt", PolyPresetCategories.Effects, PolyModel.P5, sound =>
        {
            Osc(sound, 0, 1.0, 1.0);
            Osc(sound, 1, 0.0, 1.0);
            sound.IsSynced = true;
            sound.PolyModFilterEnvelope = 1.0;
            sound.PolyModToPitch = true;
            sound.FilterCutoffHz = 2_500.0;
            sound.FilterResonance = 0.3;
            sound.FilterEnvelopeOctaves = 0.0;
            Envelope(sound.FilterEnvelope, 2_500.0, 2_500.0, 0.0, 1_500.0);
            Envelope(sound.AmplitudeEnvelope, 10.0, 1_000.0, 0.9, 1_500.0);
            Echo(sound, 0.3);
            Hall(sound, 0.3);
            sound.OutputGainDecibels = -3.0;
        }));
    }
}
