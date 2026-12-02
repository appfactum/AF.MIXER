using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>Die neuen Werksklänge von AF Saw, nach Gruppen (alles eigene Klänge mit beschreibenden Namen).</summary>
public static partial class SawPresets
{
    private static void AddLeads(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.lead.festival", "Festival Lead", "Festival-Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.48, 0.85, 0.95);
            Stack(sound, 1, 0.45, 5, 0.3, 0.7).Octave = 1;
            Filter(sound, 9_000.0, 0.12, 0.6);
            Envelope(sound.AmplitudeEnvelope, 2.0, 350.0, 0.9, 320.0);
            Chorus(sound, PolyChorusMode.One, 0.35);
            Echo(sound, 0.16);
            Hall(sound, 0.18, 2.2);
        }));

        presets.Add(Preset("saw.lead.anthem", "Anthem", "Hymne", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.42, 0.8).Curve = SawDetuneCurve.Wide;
            Stack(sound, 1, 0.5, 7, 0.36, 0.8).Semitones = 7;
            sound.SubLevel = 0.2;
            Filter(sound, 6_500.0, 0.18, 1.0);
            Envelope(sound.FilterEnvelope, 4.0, 500.0, 0.5, 300.0);
            Envelope(sound.AmplitudeEnvelope, 4.0, 400.0, 0.9, 380.0);
            Hall(sound, 0.22, 2.8);
        }));

        presets.Add(Preset("saw.lead.glass", "Glass Lead", "Glas-Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 0.9, 5, 0.22, 0.6, 0.7).Waveform = SawWaveform.Triangle;
            Stack(sound, 1, 0.5, 3, 0.15, 0.6).Octave = 1;
            Filter(sound, 11_000.0, 0.1, 0.4, SawFilterType.LowPass12);
            Envelope(sound.AmplitudeEnvelope, 2.0, 600.0, 0.7, 450.0);
            Chorus(sound, PolyChorusMode.Two, 0.4);
            Echo(sound, 0.22, WaveSyncDivision.Eighth);
            Hall(sound, 0.2, 2.0);
        }));

        presets.Add(Preset("saw.lead.glide", "Glide Lead", "Gleit-Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.28, 0.7, 0.7);
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 90.0;
            sound.IsGlideLegatoOnly = true;
            Filter(sound, 4_500.0, 0.3, 1.4);
            sound.FilterKeyTracking = 0.5;
            Envelope(sound.FilterEnvelope, 3.0, 350.0, 0.45, 250.0);
            Envelope(sound.AmplitudeEnvelope, 3.0, 300.0, 0.95, 180.0);
            Echo(sound, 0.2, WaveSyncDivision.Eighth, 0.4);
        }));

        presets.Add(Preset("saw.lead.octave", "Octave Lead", "Oktav-Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.38, 0.8);
            Stack(sound, 1, 0.7, 7, 0.34, 0.8).Octave = 1;
            Filter(sound, 8_000.0, 0.14, 0.8);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 0.9, 260.0);
            Chorus(sound, PolyChorusMode.One, 0.3);
            Hall(sound, 0.15, 1.8);
        }));

        presets.Add(Preset("saw.lead.pulse", "Pulse Lead", "Puls-Lead", SawPresetCategories.Lead, sound =>
        {
            SawStackSettings stack = Stack(sound, 0, 1.0, 5, 0.3, 0.75);
            stack.Waveform = SawWaveform.Pulse;
            stack.PulseWidth = 0.35;
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.8);
            Mod(sound, SawModSource.Lfo1, SawModDestination.PulseWidth, 0.35);
            Filter(sound, 5_500.0, 0.22, 1.0);
            Envelope(sound.AmplitudeEnvelope, 3.0, 300.0, 0.9, 220.0);
            Echo(sound, 0.18);
        }));

        presets.Add(Preset("saw.lead.soft", "Soft Lead", "Weicher Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.25, 0.65, 0.6);
            Filter(sound, 2_200.0, 0.1, 1.2, SawFilterType.LowPass12);
            sound.FilterKeyTracking = 0.6;
            Envelope(sound.FilterEnvelope, 30.0, 600.0, 0.5, 400.0);
            Envelope(sound.AmplitudeEnvelope, 25.0, 400.0, 0.9, 400.0);
            Chorus(sound, PolyChorusMode.Both, 0.4);
            Hall(sound, 0.25, 2.6);
        }));

        presets.Add(Preset("saw.lead.edge", "Bright Edge", "Scharfe Kante", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.6, 0.9, 1.0).Curve = SawDetuneCurve.Linear;
            sound.NoiseLevel = 0.06;
            Filter(sound, 12_000.0, 0.35, 0.5);
            sound.FilterDrive = 0.45;
            Envelope(sound.AmplitudeEnvelope, 1.0, 250.0, 0.9, 200.0);
            Hall(sound, 0.12, 1.5);
        }));

        presets.Add(Preset("saw.lead.singing", "Singing Lead", "Singender Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 3, 0.18, 0.6, 0.5);
            sound.PlayMode = PolyphonicPlayMode.Mono;
            sound.GlideMilliseconds = 40.0;
            WaveLfoSettings vibrato = Lfo(sound, 0, WaveLfoShape.Sine, 5.4, true);
            vibrato.DelayMilliseconds = 250.0;
            vibrato.FadeMilliseconds = 400.0;
            Mod(sound, SawModSource.Lfo1, SawModDestination.Pitch, 0.012);
            Filter(sound, 3_800.0, 0.25, 1.2);
            sound.FilterKeyTracking = 0.7;
            Envelope(sound.AmplitudeEnvelope, 8.0, 300.0, 0.95, 250.0);
            Echo(sound, 0.22, WaveSyncDivision.Quarter, 0.3);
            Hall(sound, 0.2, 2.4);
        }));

        presets.Add(Preset("saw.lead.fifth", "Fifth Lead", "Quint-Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.8);
            Stack(sound, 1, 0.6, 5, 0.3, 0.75).Semitones = 7;
            Filter(sound, 5_000.0, 0.2, 1.3);
            Envelope(sound.FilterEnvelope, 2.0, 300.0, 0.5, 220.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 0.85, 240.0);
            Echo(sound, 0.15);
        }));
    }

    private static void AddPlucks(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.pluck.crystal", "Crystal Pluck", "Kristall-Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.3, 0.7);
            Stack(sound, 1, 0.45, 5, 0.25, 0.7).Octave = 1;
            Filter(sound, 900.0, 0.2, 4.5);
            sound.FilterKeyTracking = 0.5;
            Envelope(sound.FilterEnvelope, 1.0, 220.0, 0.0, 200.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 500.0, 0.0, 350.0);
            Echo(sound, 0.28);
            Hall(sound, 0.25, 2.4);
        }));

        presets.Add(Preset("saw.pluck.short", "Short Pluck", "Kurzer Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.25, 0.6, 0.7);
            Filter(sound, 500.0, 0.3, 4.0);
            Envelope(sound.FilterEnvelope, 1.0, 150.0, 0.0, 110.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 320.0, 0.0, 140.0);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.pluck.echo", "Echo Pluck", "Echo-Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.75);
            Filter(sound, 700.0, 0.25, 3.8);
            Envelope(sound.FilterEnvelope, 1.0, 160.0, 0.0, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 280.0, 0.0, 200.0);
            Echo(sound, 0.4, WaveSyncDivision.DottedEighth, 0.5);
            Hall(sound, 0.15, 1.8);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.pluck.soft", "Soft Pluck", "Weicher Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.22, 0.6, 0.6).Waveform = SawWaveform.Triangle;
            Stack(sound, 1, 0.4, 5, 0.2, 0.6);
            Filter(sound, 800.0, 0.1, 3.0, SawFilterType.LowPass12);
            Envelope(sound.FilterEnvelope, 4.0, 300.0, 0.0, 250.0);
            Envelope(sound.AmplitudeEnvelope, 4.0, 600.0, 0.0, 400.0);
            Chorus(sound, PolyChorusMode.One, 0.35);
            Hall(sound, 0.3, 2.6);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.pluck.hollow", "Hollow Pluck", "Hohler Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.2, 0.7).Waveform = SawWaveform.Pulse;
            Filter(sound, 650.0, 0.35, 3.6);
            Envelope(sound.FilterEnvelope, 1.0, 200.0, 0.0, 160.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 380.0, 0.0, 220.0);
            Echo(sound, 0.2, WaveSyncDivision.Eighth);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.pluck.bell", "Bell Pluck", "Glocken-Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 0.9, 3, 0.12, 0.6, 0.6).Waveform = SawWaveform.Triangle;
            SawStackSettings upper = Stack(sound, 1, 0.5, 3, 0.1, 0.6);
            upper.Waveform = SawWaveform.Triangle;
            upper.Octave = 1;
            upper.Semitones = 7;
            Filter(sound, 3_000.0, 0.1, 2.0, SawFilterType.LowPass12);
            Envelope(sound.FilterEnvelope, 1.0, 400.0, 0.0, 400.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 1_200.0, 0.0, 900.0);
            Hall(sound, 0.3, 3.0);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.pluck.wide", "Wide Pluck", "Breiter Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.5, 0.85, 1.0);
            Filter(sound, 750.0, 0.2, 4.2);
            Envelope(sound.FilterEnvelope, 1.0, 240.0, 0.1, 200.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 560.0, 0.0, 280.0);
            Chorus(sound, PolyChorusMode.Both, 0.4);
            Hall(sound, 0.2, 2.0);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.pluck.dark", "Dark Pluck", "Dunkler Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.3, 0.7);
            sound.SubLevel = 0.25;
            Filter(sound, 300.0, 0.3, 3.0);
            Envelope(sound.FilterEnvelope, 1.0, 260.0, 0.0, 200.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 450.0, 0.0, 250.0);
            Hall(sound, 0.18, 2.2);
            sound.Volume = 0.85;
        }));

        presets.Add(Preset("saw.pluck.thin", "Thin Pluck", "Dünner Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.8);
            Filter(sound, 600.0, 0.3, 3.5, SawFilterType.BandPass);
            Envelope(sound.FilterEnvelope, 1.0, 220.0, 0.0, 180.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 360.0, 0.0, 220.0);
            Echo(sound, 0.3, WaveSyncDivision.Eighth, 0.45);
            sound.Volume = 0.9;
        }));
    }

    private static void AddPads(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.pad.warm", "Warm Pad", "Warme Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.8, 0.9);
            sound.SubLevel = 0.15;
            Filter(sound, 1_400.0, 0.1, 1.0, SawFilterType.LowPass12);
            Envelope(sound.FilterEnvelope, 900.0, 1_500.0, 0.6, 1_400.0);
            Envelope(sound.AmplitudeEnvelope, 500.0, 800.0, 0.9, 1_600.0);
            Chorus(sound, PolyChorusMode.Both, 0.45);
            Hall(sound, 0.3, 3.2, 0.7);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.slow-rise", "Slow Rise", "Langsamer Aufgang", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.45, 0.9, 1.0);
            Filter(sound, 500.0, 0.15, 3.5);
            Envelope(sound.FilterEnvelope, 3_500.0, 2_000.0, 0.8, 2_000.0);
            Envelope(sound.AmplitudeEnvelope, 1_800.0, 1_000.0, 1.0, 2_200.0);
            Hall(sound, 0.35, 4.0, 0.8);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.airy", "Airy Pad", "Luftige Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 0.9, 7, 0.4, 0.85, 1.0);
            Stack(sound, 1, 0.35, 5, 0.3, 0.8).Octave = 1;
            sound.NoiseLevel = 0.12;
            sound.NoiseCutoffHz = 9_000.0;
            Filter(sound, 3_200.0, 0.08, 0.6, SawFilterType.LowPass12);
            Envelope(sound.AmplitudeEnvelope, 700.0, 900.0, 0.9, 2_000.0);
            Chorus(sound, PolyChorusMode.Ensemble, 0.5);
            Hall(sound, 0.38, 3.8, 0.75);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.dark", "Dark Pad", "Dunkle Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.3, 0.8, 0.9);
            sound.SubLevel = 0.3;
            Filter(sound, 600.0, 0.2, 0.8);
            Envelope(sound.FilterEnvelope, 1_200.0, 2_500.0, 0.5, 1_800.0);
            Envelope(sound.AmplitudeEnvelope, 800.0, 1_200.0, 0.9, 2_000.0);
            Hall(sound, 0.3, 3.5, 0.7);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.pad.moving", "Moving Pad", "Bewegte Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 1.0);
            Filter(sound, 1_500.0, 0.25, 0.5);
            Lfo(sound, 0, WaveLfoShape.Sine, 0.18);
            Mod(sound, SawModSource.Lfo1, SawModDestination.Cutoff, 0.25);
            Lfo(sound, 1, WaveLfoShape.Triangle, 0.11);
            Mod(sound, SawModSource.Lfo2, SawModDestination.StackADetune, 0.2);
            Envelope(sound.AmplitudeEnvelope, 600.0, 900.0, 0.9, 1_800.0);
            Chorus(sound, PolyChorusMode.Both, 0.4);
            Hall(sound, 0.3, 3.2);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.strings", "String Ensemble", "Streicher-Ensemble", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.28, 0.9, 0.9).Curve = SawDetuneCurve.Linear;
            Stack(sound, 1, 0.4, 5, 0.22, 0.85).Octave = 1;
            Filter(sound, 3_800.0, 0.05, 0.5, SawFilterType.LowPass12);
            sound.FilterKeyTracking = 0.4;
            Envelope(sound.AmplitudeEnvelope, 220.0, 500.0, 0.9, 700.0);
            Chorus(sound, PolyChorusMode.Ensemble, 0.55);
            Hall(sound, 0.25, 2.6);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.hollow", "Hollow Pad", "Hohle Fläche", SawPresetCategories.Pad, sound =>
        {
            SawStackSettings stack = Stack(sound, 0, 1.0, 5, 0.3, 0.8, 0.9);
            stack.Waveform = SawWaveform.Pulse;
            stack.PulseWidth = 0.4;
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.3);
            Mod(sound, SawModSource.Lfo1, SawModDestination.PulseWidth, 0.4);
            Filter(sound, 2_000.0, 0.12, 0.8, SawFilterType.LowPass12);
            Envelope(sound.AmplitudeEnvelope, 500.0, 800.0, 0.9, 1_500.0);
            Chorus(sound, PolyChorusMode.One, 0.4);
            Hall(sound, 0.3, 3.0);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.shimmer", "Shimmer Pad", "Schimmer-Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 0.9, 7, 0.38, 0.85, 1.0);
            Stack(sound, 1, 0.5, 7, 0.45, 0.9).Octave = 2;
            Filter(sound, 5_000.0, 0.1, 0.6, SawFilterType.LowPass12);
            Envelope(sound.AmplitudeEnvelope, 900.0, 1_000.0, 0.9, 2_400.0);
            Chorus(sound, PolyChorusMode.Both, 0.45);
            Echo(sound, 0.2, WaveSyncDivision.Quarter, 0.5);
            Hall(sound, 0.4, 4.5, 0.85);
            sound.Volume = 0.55;
        }));

        presets.Add(Preset("saw.pad.thin-sky", "Thin Sky", "Dünner Himmel", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.5, 0.9, 1.0);
            Filter(sound, 700.0, 0.15, 0.5, SawFilterType.HighPass);
            Envelope(sound.AmplitudeEnvelope, 800.0, 900.0, 0.9, 2_000.0);
            Chorus(sound, PolyChorusMode.Ensemble, 0.5);
            Hall(sound, 0.4, 4.0, 0.8);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.pad.fifths", "Fifth Pad", "Quint-Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.85, 0.9);
            Stack(sound, 1, 0.55, 7, 0.35, 0.85).Semitones = 7;
            Filter(sound, 1_800.0, 0.12, 1.0);
            Envelope(sound.FilterEnvelope, 1_000.0, 2_000.0, 0.6, 1_600.0);
            Envelope(sound.AmplitudeEnvelope, 600.0, 900.0, 0.9, 1_800.0);
            Hall(sound, 0.32, 3.4);
            sound.Volume = 0.6;
        }));
    }

    private static void AddBasses(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.bass.detuned", "Detuned Bass", "Verstimmter Bass", SawPresetCategories.Bass, sound =>
        {
            Stack(sound, 0, 1.0, 3, 0.45, 0.9, 0.6).Octave = -1;
            sound.SubLevel = 0.4;
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 60.0;
            Filter(sound, 900.0, 0.15, 0.6);
            Envelope(sound.AmplitudeEnvelope, 4.0, 300.0, 0.95, 180.0);
            sound.Effects.MonoBassHz = 160.0;
        }));

        presets.Add(Preset("saw.bass.sub", "Sub Bass", "Sub-Bass", SawPresetCategories.Bass, sound =>
        {
            // Der Sub trägt; darüber liegt leise ein kleiner, breiter Dreieck-Stapel, damit der Bass auch auf kleinen Boxen zu hören ist.
            Stack(sound, 0, 0.3, 3, 0.2, 0.8, 0.8).Waveform = SawWaveform.Triangle;
            sound.SubLevel = 1.0;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            Filter(sound, 900.0, 0.05, 0.3);
            Envelope(sound.AmplitudeEnvelope, 4.0, 200.0, 1.0, 120.0);
            sound.Effects.MonoBassHz = 160.0;
        }));

        presets.Add(Preset("saw.bass.saw", "Saw Bass", "Sägezahn-Bass", SawPresetCategories.Bass, sound =>
        {
            Stack(sound, 0, 1.0, 3, 0.15, 0.6, 0.4).Octave = -1;
            sound.SubLevel = 0.5;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            Filter(sound, 500.0, 0.25, 2.2);
            Envelope(sound.FilterEnvelope, 1.0, 220.0, 0.2, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 250.0, 0.85, 120.0);
            sound.Effects.MonoBassHz = 150.0;
        }));

        presets.Add(Preset("saw.bass.pluck", "Pluck Bass", "Pluck-Bass", SawPresetCategories.Bass, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.2, 0.6, 0.5).Octave = -1;
            sound.SubLevel = 0.45;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            Filter(sound, 250.0, 0.3, 3.6);
            Envelope(sound.FilterEnvelope, 1.0, 140.0, 0.0, 110.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 260.0, 0.0, 130.0);
            sound.Effects.MonoBassHz = 150.0;
            sound.Volume = 0.85;
        }));

        presets.Add(Preset("saw.bass.growl", "Growl Bass", "Knurr-Bass", SawPresetCategories.Bass, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.4, 0.9, 0.7).Octave = -1;
            sound.SubLevel = 0.4;
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 50.0;
            Filter(sound, 500.0, 0.45, 0.4);
            sound.FilterDrive = 0.5;
            WaveLfoSettings wobble = Lfo(sound, 0, WaveLfoShape.Sine, 2.0);
            wobble.IsTempoSynced = true;
            wobble.Division = WaveSyncDivision.Eighth;
            Mod(sound, SawModSource.Lfo1, SawModDestination.Cutoff, 0.35);
            Envelope(sound.AmplitudeEnvelope, 3.0, 250.0, 0.95, 150.0);
            sound.Effects.MonoBassHz = 160.0;
        }));

        presets.Add(Preset("saw.bass.wide", "Wide Bass", "Breiter Bass", SawPresetCategories.Bass, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 1.0).Octave = -1;
            sound.SubLevel = 0.5;
            Filter(sound, 1_400.0, 0.15, 1.0);
            Envelope(sound.FilterEnvelope, 2.0, 300.0, 0.4, 200.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 0.9, 200.0);
            Chorus(sound, PolyChorusMode.One, 0.3);
            sound.Effects.MonoBassHz = 220.0;
        }));

        presets.Add(Preset("saw.bass.pulse", "Pulse Bass", "Puls-Bass", SawPresetCategories.Bass, sound =>
        {
            SawStackSettings stack = Stack(sound, 0, 1.0, 3, 0.12, 0.6, 0.4);
            stack.Waveform = SawWaveform.Pulse;
            stack.PulseWidth = 0.3;
            stack.Octave = -1;
            sound.SubLevel = 0.35;
            sound.IsSubSquare = true;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            Filter(sound, 700.0, 0.3, 1.8);
            Envelope(sound.FilterEnvelope, 1.0, 180.0, 0.25, 140.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 220.0, 0.85, 120.0);
            sound.Effects.MonoBassHz = 150.0;
        }));

        presets.Add(Preset("saw.bass.rolling", "Rolling Bass", "Rollender Bass", SawPresetCategories.Bass, sound =>
        {
            Stack(sound, 0, 1.0, 3, 0.2, 0.7, 0.5).Octave = -1;
            sound.SubLevel = 0.45;
            sound.PlayMode = PolyphonicPlayMode.Mono;
            Filter(sound, 450.0, 0.3, 1.6);
            Envelope(sound.FilterEnvelope, 1.0, 150.0, 0.2, 120.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 250.0, 0.9, 120.0);
            Gate(sound, "-xxx-xxx-xxx-xxx", WaveSyncDivision.Sixteenth, 0.7, 0.2);
            sound.Effects.MonoBassHz = 150.0;
        }));
    }

    private static void AddChords(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.chords.house", "House Chords", "House-Akkorde", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.28, 0.7, 0.8);
            Filter(sound, 1_200.0, 0.2, 2.4);
            Envelope(sound.FilterEnvelope, 1.0, 260.0, 0.15, 200.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 350.0, 0.5, 220.0);
            Chorus(sound, PolyChorusMode.One, 0.35);
            Hall(sound, 0.18, 1.8);
            sound.Volume = 0.7;
        }));

        presets.Add(Preset("saw.chords.soft", "Soft Chords", "Weiche Akkorde", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.22, 0.65, 0.8);
            Filter(sound, 1_600.0, 0.08, 1.2, SawFilterType.LowPass12);
            Envelope(sound.FilterEnvelope, 10.0, 500.0, 0.4, 400.0);
            Envelope(sound.AmplitudeEnvelope, 10.0, 600.0, 0.75, 450.0);
            Chorus(sound, PolyChorusMode.Both, 0.45);
            Hall(sound, 0.25, 2.4);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.chords.brass", "Brass Stab", "Bläser-Stab", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.2, 0.7, 0.7);
            sound.SubLevel = 0.15;
            Filter(sound, 700.0, 0.15, 3.0);
            sound.FilterVelocityOctaves = 1.0;
            Envelope(sound.FilterEnvelope, 35.0, 300.0, 0.55, 200.0);
            Envelope(sound.AmplitudeEnvelope, 12.0, 300.0, 0.85, 200.0);
            Hall(sound, 0.15, 1.6);
            sound.Volume = 0.7;
        }));

        presets.Add(Preset("saw.chords.short", "Short Stab", "Kurzer Stab", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.8, 0.9);
            Filter(sound, 2_000.0, 0.2, 2.0);
            Envelope(sound.FilterEnvelope, 1.0, 190.0, 0.0, 130.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 340.0, 0.0, 160.0);
            Hall(sound, 0.2, 1.6);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("saw.chords.wide", "Wide Chords", "Breite Akkorde", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.5, 0.9, 1.0);
            Stack(sound, 1, 0.35, 5, 0.3, 0.8).Octave = 1;
            Filter(sound, 4_500.0, 0.12, 1.0);
            Envelope(sound.FilterEnvelope, 2.0, 400.0, 0.5, 300.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 500.0, 0.8, 350.0);
            Chorus(sound, PolyChorusMode.Both, 0.4);
            Hall(sound, 0.22, 2.2);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.chords.dark", "Dark Stab", "Dunkler Stab", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.8);
            sound.SubLevel = 0.3;
            Filter(sound, 450.0, 0.3, 2.6);
            Envelope(sound.FilterEnvelope, 1.0, 300.0, 0.1, 220.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 420.0, 0.4, 250.0);
            Echo(sound, 0.18, WaveSyncDivision.Eighth);
            sound.Volume = 0.75;
        }));

        presets.Add(Preset("saw.chords.fifth", "Fifth Stab", "Quint-Stab", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.8);
            Stack(sound, 1, 0.6, 7, 0.4, 0.8).Semitones = 7;
            Filter(sound, 3_000.0, 0.2, 1.6);
            Envelope(sound.FilterEnvelope, 1.0, 220.0, 0.3, 180.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 350.0, 0.55, 220.0);
            Hall(sound, 0.18, 1.8);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.chords.hard", "Hard Stab", "Harter Stab", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.6, 0.9, 1.0).Curve = SawDetuneCurve.Wide;
            sound.SubLevel = 0.25;
            sound.NoiseLevel = 0.05;
            Filter(sound, 5_000.0, 0.3, 1.2);
            sound.FilterDrive = 0.5;
            Envelope(sound.FilterEnvelope, 1.0, 200.0, 0.35, 160.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 300.0, 0.6, 200.0);
            Hall(sound, 0.14, 1.5);
            sound.Volume = 0.65;
        }));
    }

    private static void AddRhythms(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.gate.trance-1", "Trance Gate 1", "Trance-Gate 1", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.45, 0.85, 1.0);
            Filter(sound, 5_000.0, 0.15, 0.8);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 1.0, 400.0);
            Gate(sound, "x-xx-xx-x-xx-xx-");
            Echo(sound, 0.2);
            Hall(sound, 0.22, 2.4);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.gate.trance-2", "Trance Gate 2", "Trance-Gate 2", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 1.0);
            Stack(sound, 1, 0.4, 5, 0.3, 0.8).Octave = 1;
            Filter(sound, 4_000.0, 0.18, 0.8);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 1.0, 400.0);
            Gate(sound, "xx-x-xx-xx-x-xox");
            Echo(sound, 0.22);
            Hall(sound, 0.25, 2.6);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.gate.offbeat", "Offbeat Gate", "Offbeat-Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 1.0);
            Filter(sound, 3_500.0, 0.15, 0.8);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 1.0, 350.0);
            Gate(sound, "--x---x---x---x-", WaveSyncDivision.Sixteenth, 0.9, 0.2);
            Hall(sound, 0.2, 2.0);
            sound.Volume = 0.7;
        }));

        presets.Add(Preset("saw.gate.gallop", "Gallop Gate", "Galopp-Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 0.9);
            sound.SubLevel = 0.2;
            Filter(sound, 3_000.0, 0.2, 1.0);
            Envelope(sound.AmplitudeEnvelope, 3.0, 400.0, 1.0, 300.0);
            Gate(sound, "x-xxx-xxx-xxx-xx", WaveSyncDivision.Sixteenth, 0.65, 0.12);
            Hall(sound, 0.16, 1.8);
            sound.Volume = 0.7;
        }));

        presets.Add(Preset("saw.gate.stutter", "Stutter", "Stotter", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.35, 0.8, 0.9);
            Filter(sound, 6_000.0, 0.15, 0.6);
            Envelope(sound.AmplitudeEnvelope, 2.0, 300.0, 1.0, 250.0);
            Gate(sound, "xxxxxxxx", WaveSyncDivision.ThirtySecond, 0.5, 0.08);
            Echo(sound, 0.15, WaveSyncDivision.Eighth);
            sound.Volume = 0.7;
        }));

        presets.Add(Preset("saw.gate.filter", "Filter Gate", "Filter-Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 1.0);
            Filter(sound, 700.0, 0.35, 0.4);
            Envelope(sound.AmplitudeEnvelope, 10.0, 400.0, 1.0, 500.0);
            Gate(sound, "x-ox-xo-x-ox-xox", WaveSyncDivision.Sixteenth, 0.8, 0.3).Target = SawGateTarget.Filter;
            Echo(sound, 0.2);
            Hall(sound, 0.22, 2.4);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.gate.stereo", "Stereo Gate", "Stereo-Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.45, 0.9, 1.0);
            Filter(sound, 4_500.0, 0.12, 0.6);
            Envelope(sound.AmplitudeEnvelope, 8.0, 400.0, 1.0, 450.0);
            Gate(sound, "x-x-x-x-x-x-x-x-", WaveSyncDivision.Sixteenth, 0.9, 0.2).Stereo = 1.0;
            Hall(sound, 0.25, 2.6);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.gate.triplet", "Triplet Gate", "Triolen-Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 1.0);
            Filter(sound, 4_000.0, 0.15, 0.8);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 1.0, 400.0);
            Gate(sound, "xoxxoxxoxxox", WaveSyncDivision.EighthTriplet, 0.7, 0.15);
            Hall(sound, 0.22, 2.4);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.gate.swing", "Swing Gate", "Swing-Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 5, 0.3, 0.8, 0.9);
            Filter(sound, 2_500.0, 0.2, 1.0);
            Envelope(sound.AmplitudeEnvelope, 4.0, 400.0, 1.0, 300.0);
            Gate(sound, "x-xox-x-x-xox-xo", WaveSyncDivision.Sixteenth, 0.7, 0.15).Swing = 0.45;
            Chorus(sound, PolyChorusMode.One, 0.3);
            Hall(sound, 0.18, 2.0);
            sound.Volume = 0.7;
        }));

        presets.Add(Preset("saw.pump.pad", "Pump Pad", "Pump-Fläche", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.45, 0.9, 1.0);
            Filter(sound, 2_800.0, 0.1, 0.8);
            Envelope(sound.FilterEnvelope, 500.0, 1_500.0, 0.6, 1_200.0);
            Envelope(sound.AmplitudeEnvelope, 300.0, 800.0, 0.95, 1_200.0);
            Pump(sound, 0.85, 0.5);
            Chorus(sound, PolyChorusMode.Both, 0.4);
            Hall(sound, 0.25, 3.0);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.pump.chords", "Pump Chords", "Pump-Akkorde", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.5, 0.85, 1.0);
            sound.SubLevel = 0.2;
            Filter(sound, 5_500.0, 0.15, 0.8);
            Envelope(sound.AmplitudeEnvelope, 3.0, 400.0, 0.95, 300.0);
            Pump(sound, 0.9, 0.4);
            Hall(sound, 0.18, 2.0);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.pump.gate", "Pump & Gate", "Pumpen & Gate", SawPresetCategories.Rhythm, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.45, 0.85, 1.0);
            Filter(sound, 4_500.0, 0.15, 0.8);
            Envelope(sound.AmplitudeEnvelope, 5.0, 400.0, 1.0, 400.0);
            Gate(sound, "xxxxxxxxxxxxxxxx", WaveSyncDivision.Sixteenth, 0.6, 0.12);
            Pump(sound, 0.8, 0.5);
            Echo(sound, 0.18);
            Hall(sound, 0.2, 2.2);
            sound.Volume = 0.7;
        }));
    }

    private static void AddEffects(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        presets.Add(Preset("saw.fx.riser", "Riser", "Aufgang", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.5, 0.9, 1.0);
            sound.NoiseLevel = 0.2;
            Filter(sound, 400.0, 0.3, 0.0);
            Envelope(sound.ModulationEnvelope, 6_000.0, 500.0, 1.0, 400.0);
            Mod(sound, SawModSource.ModulationEnvelope, SawModDestination.Cutoff, 0.9);
            Mod(sound, SawModSource.ModulationEnvelope, SawModDestination.Pitch, 0.5);
            Envelope(sound.AmplitudeEnvelope, 2_000.0, 500.0, 1.0, 300.0);
            Hall(sound, 0.3, 3.0);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.fx.downer", "Downer", "Abgang", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.55, 0.9, 1.0);
            sound.NoiseLevel = 0.15;
            Filter(sound, 300.0, 0.25, 0.0);
            Envelope(sound.ModulationEnvelope, 1.0, 4_000.0, 0.0, 4_000.0);
            Mod(sound, SawModSource.ModulationEnvelope, SawModDestination.Cutoff, 1.0);
            Mod(sound, SawModSource.ModulationEnvelope, SawModDestination.Pitch, 0.5);
            Envelope(sound.AmplitudeEnvelope, 1.0, 4_500.0, 0.0, 3_000.0);
            Hall(sound, 0.35, 3.5);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.fx.noise-sweep", "Noise Sweep", "Rauschfahrt", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 0.0, 1, 0.0);
            sound.NoiseLevel = 1.0;
            Filter(sound, 1_200.0, 0.3, 0.0, SawFilterType.BandPass);
            WaveLfoSettings sweep = Lfo(sound, 0, WaveLfoShape.Triangle, 0.1);
            sweep.IsTempoSynced = true;
            sweep.Division = WaveSyncDivision.FourBars;
            Mod(sound, SawModSource.Lfo1, SawModDestination.Cutoff, 0.6);
            Envelope(sound.AmplitudeEnvelope, 800.0, 500.0, 1.0, 1_500.0);
            Hall(sound, 0.3, 3.0);
            sound.Volume = 1.0;
        }));

        presets.Add(Preset("saw.fx.siren", "Siren", "Sirene", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 1.0, 3, 0.2, 0.7, 0.6);
            sound.PlayMode = PolyphonicPlayMode.Mono;
            Lfo(sound, 0, WaveLfoShape.Triangle, 0.6);
            Mod(sound, SawModSource.Lfo1, SawModDestination.Pitch, 0.25);
            Filter(sound, 3_500.0, 0.3, 0.0);
            Envelope(sound.AmplitudeEnvelope, 20.0, 300.0, 1.0, 400.0);
            Echo(sound, 0.3, WaveSyncDivision.Quarter, 0.5);
            Hall(sound, 0.25, 2.6);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.fx.wobble", "Wobble", "Wobble", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.85, 0.9);
            sound.SubLevel = 0.3;
            Filter(sound, 450.0, 0.5, 0.0);
            WaveLfoSettings wobble = Lfo(sound, 0, WaveLfoShape.Sine, 4.0);
            wobble.IsTempoSynced = true;
            wobble.Division = WaveSyncDivision.EighthTriplet;
            Mod(sound, SawModSource.Lfo1, SawModDestination.Cutoff, 0.5);
            Envelope(sound.AmplitudeEnvelope, 3.0, 300.0, 1.0, 200.0);
            sound.Volume = 0.65;
        }));

        presets.Add(Preset("saw.fx.detune-drop", "Detune Drop", "Verstimmungs-Sturz", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 1.0, 9, 0.1, 0.9, 1.0);
            Filter(sound, 6_000.0, 0.15, 0.5);
            Envelope(sound.ModulationEnvelope, 1.0, 1_800.0, 0.0, 1_000.0);
            Mod(sound, SawModSource.ModulationEnvelope, SawModDestination.StackADetune, 0.9);
            Mod(sound, SawModSource.ModulationEnvelope, SawModDestination.Pitch, 0.08);
            Envelope(sound.AmplitudeEnvelope, 2.0, 600.0, 0.9, 600.0);
            Hall(sound, 0.25, 2.6);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("saw.fx.sparkle", "Random Sparkle", "Zufallsfunken", SawPresetCategories.Effects, sound =>
        {
            Stack(sound, 0, 0.9, 5, 0.3, 0.8, 1.0);
            Stack(sound, 1, 0.4, 3, 0.2, 0.7).Octave = 1;
            Filter(sound, 800.0, 0.45, 0.0, SawFilterType.BandPass);
            WaveLfoSettings random = Lfo(sound, 0, WaveLfoShape.SampleAndHold, 8.0);
            random.IsTempoSynced = true;
            random.Division = WaveSyncDivision.Sixteenth;
            Mod(sound, SawModSource.Lfo1, SawModDestination.Cutoff, 0.45);
            Mod(sound, SawModSource.Lfo1, SawModDestination.Pan, 0.5);
            Envelope(sound.AmplitudeEnvelope, 10.0, 400.0, 1.0, 600.0);
            Echo(sound, 0.3, WaveSyncDivision.DottedEighth, 0.5);
            Hall(sound, 0.3, 3.0);
            sound.Volume = 0.7;
        }));
    }
}
