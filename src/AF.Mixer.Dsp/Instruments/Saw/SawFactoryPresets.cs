namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>Die Werksklänge von AF Saw.</summary>
public static partial class SawPresets
{
    static partial void AddPresets(List<(InstrumentPreset<SawParameters> Preset, string Category)> presets)
    {
        // ---- Die vier Klänge des bisherigen Supersaw (Kennungen und Einstellungen unverändert) ----
        presets.Add(Preset("supersaw.trance-lead", "Trance Lead", "Trance-Lead", SawPresetCategories.Lead, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.4, 0.8);
            Filter(sound, 7_000.0, 0.15, 0.8);
            Envelope(sound.AmplitudeEnvelope, 3.0, 300.0, 0.9, 250.0);
        }));

        presets.Add(Preset("supersaw.huge-pad", "Huge Pad", "Riesige Fläche", SawPresetCategories.Pad, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.5, 0.9, 1.0);
            Filter(sound, 2_500.0, 0.1, 1.2);
            Envelope(sound.FilterEnvelope, 800.0, 2_000.0, 0.6, 1_500.0);
            Envelope(sound.AmplitudeEnvelope, 600.0, 1_000.0, 0.9, 1_800.0);
            sound.Volume = 0.6;
        }));

        presets.Add(Preset("supersaw.pluck", "Supersaw Pluck", "Supersaw-Pluck", SawPresetCategories.Pluck, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.3, 0.6);
            Filter(sound, 600.0, 0.25, 4.0);
            Envelope(sound.FilterEnvelope, 1.0, 180.0, 0.0, 150.0);
            Envelope(sound.AmplitudeEnvelope, 1.0, 350.0, 0.0, 200.0);
            sound.Volume = 0.8;
        }));

        presets.Add(Preset("supersaw.big-room-stab", "Big Room Stab", "Big-Room-Stab", SawPresetCategories.Chords, sound =>
        {
            Stack(sound, 0, 1.0, 7, 0.55, 0.85);
            sound.SubLevel = 0.3;
            Filter(sound, 3_500.0, 0.2, 1.5);
            Envelope(sound.FilterEnvelope, 1.0, 250.0, 0.4, 200.0);
            Envelope(sound.AmplitudeEnvelope, 2.0, 400.0, 0.6, 250.0);
            sound.Volume = 0.65;
        }));

        AddLeads(presets);
        AddPlucks(presets);
        AddPads(presets);
        AddBasses(presets);
        AddChords(presets);
        AddRhythms(presets);
        AddEffects(presets);
    }
}
