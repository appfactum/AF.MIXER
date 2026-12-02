using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Saw, Werksklänge: Namen, Kategorien, Spielhilfen und Pegel-Abgleich.</summary>
public sealed class AfSawPresetTests
{
    [Fact]
    public void EveryFactorySound_HasNamesCategoryPadAndMacros()
    {
        foreach (InstrumentPreset<SawParameters> preset in SawPresets.All)
        {
            SawParameters sound = preset.CreateParameters();
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.German), preset.Identifier);
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.English), preset.Identifier);
            Assert.StartsWith("AF Saw · ", SawPresets.CategoryOf(preset.Identifier), StringComparison.Ordinal);
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == SawModSource.PadX), $"{preset.Identifier}: pad X");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == SawModSource.PadY), $"{preset.Identifier}: pad Y");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= SawModSource.Macro1 and <= SawModSource.Macro6), $"{preset.Identifier}: macros");
        }

        IReadOnlyList<InstrumentPresetInfo> catalog = InstrumentCatalog.PresetsFor(InstrumentKind.Supersaw);
        Assert.Equal(SawPresets.All.Count, catalog.Count);
        Assert.Equal("AF Saw", InstrumentCatalog.Info(InstrumentKind.Supersaw).Name.German);
        Assert.Equal(SawPresets.DefaultIdentifier, InstrumentCatalog.Info(InstrumentKind.Supersaw).DefaultPresetIdentifier);
    }

    [Fact]
    public void EveryFactorySound_PlaysAtTheCommonLoudness()
    {
        List<string> off = [];
        foreach (InstrumentPreset<SawParameters> preset in SawPresets.All)
        {
            TrackDefinition track = new() { InstrumentKind = InstrumentKind.Supersaw, PresetIdentifier = preset.Identifier };
            double trim = InstrumentLevelCalibration.TrimDecibels(track);
            double measured = InstrumentLevelCalibration.MeasurePhraseLoudness(InstrumentKind.Supersaw, preset.Identifier);
            double peak = PeakDecibels(preset.Identifier);
            Console.WriteLine($"AF Saw level [\"{preset.Identifier}\"] = {InstrumentLevelCalibration.TargetLufs - (measured - trim):F1}, // gemessen {measured - trim:F1} LUFS; Spitze ohne Abgleich {peak - trim:F1} dBFS");
            if (peak > -2.5)
            {
                off.Add($"{preset.Identifier}: Spitze {peak:F1} dBFS");
            }

            // Sehr kurze Klänge (Plucks) sind im Abgleich begrenzt, damit ihre Spitze nicht übersteuert: sie dürfen leiser sein.
            if (measured - InstrumentLevelCalibration.TargetLufs > 1.5 || measured - InstrumentLevelCalibration.TargetLufs < -3.0)
            {
                off.Add($"{preset.Identifier}: {measured:F1} LUFS");
            }
        }

        Assert.True(off.Count == 0, string.Join("; ", off));
    }

    [Fact]
    public void FactoryLibrary_HasSixtySoundsInSevenGroups_AndKeepsTheFourOldOnes()
    {
        IReadOnlyList<InstrumentPreset<SawParameters>> all = SawPresets.All;
        Assert.InRange(all.Count, 60, 80);
        Assert.Equal(all.Count, all.Select(preset => preset.Identifier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(preset => preset.Name.German).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(preset => preset.Name.English).Distinct(StringComparer.Ordinal).Count());

        // Die vier Klänge des bisherigen Supersaw stehen weiter vorn – alte Projekte finden sie unter ihrer Kennung.
        Assert.Equal(["supersaw.trance-lead", "supersaw.huge-pad", "supersaw.pluck", "supersaw.big-room-stab"], all.Take(4).Select(preset => preset.Identifier).ToArray());

        string[] groups = [SawPresetCategories.Lead, SawPresetCategories.Pluck, SawPresetCategories.Pad, SawPresetCategories.Bass, SawPresetCategories.Chords, SawPresetCategories.Rhythm, SawPresetCategories.Effects];
        foreach (string group in groups)
        {
            Assert.True(all.Count(preset => SawPresets.CategoryOf(preset.Identifier) == group) >= 7, group);
        }

        foreach (InstrumentPreset<SawParameters> preset in all)
        {
            SawParameters sound = preset.CreateParameters();
            string group = SawPresets.CategoryOf(preset.Identifier);
            if (group == SawPresetCategories.Rhythm)
            {
                Assert.True(sound.Gate.IsEnabled || sound.Pump.IsEnabled, preset.Identifier);
            }

            if (group == SawPresetCategories.Bass)
            {
                // Bässe bleiben unten mittig, damit sie auf jeder Anlage tragen.
                Assert.True(sound.Effects.MonoBassHz >= 100.0, preset.Identifier);
            }

            if (sound.Gate.IsEnabled)
            {
                Assert.Contains(sound.Gate.Steps.Take(sound.Gate.StepCount), step => step > 0.0);
            }

            // Jeder Klang übersteht Speichern und Laden unverändert.
            Assert.Equal(SawSerializer.Encode(sound), SawSerializer.Encode(SawSerializer.TryDecode(SawSerializer.Encode(sound))!));
        }
    }

    // Spitzenpegel des Mess-Akkords (mit Abgleich), in dBFS.
    private static double PeakDecibels(string presetIdentifier)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        MidiClipDefinition clip = new() { LengthBeats = 8 };
        foreach (int noteNumber in InstrumentLevelCalibration.MeasurementNotes(InstrumentKind.Supersaw))
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = noteNumber, Velocity = 0.8 });
        }

        project.Tracks.Add(new TrackDefinition { Name = "Measure", InstrumentKind = InstrumentKind.Supersaw, PresetIdentifier = presetIdentifier, Clips = [clip] });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.AppliesMacrosSynchronously = true;
        engine.StopsAtSongEnd = false;
        engine.Prepare(48_000, 256);
        engine.Play();
        float[] interleaved = new float[512];
        float peak = 1e-9f;
        for (int block = 0; block < 48_000 * 3 / 256; block++)
        {
            engine.RenderInterleaved(interleaved);
            foreach (float sample in interleaved)
            {
                peak = Math.Max(peak, Math.Abs(sample));
            }
        }

        return 20.0 * Math.Log10(peak);
    }

    [Fact]
    public void OwnSounds_AreStoredOnTheTrack_AndPlayWithoutTrim()
    {
        SawParameters own = SawPresets.Default.CreateParameters();
        own.Name = "Eigen";
        own.Stacks[0].Detune = 0.9;
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Supersaw, PresetIdentifier = SawPresets.DefaultIdentifier, InstrumentData = SawSerializer.Encode(own) };

        SawParameters created = (SawParameters)InstrumentFactory.CreatePresetParameters(track);
        Assert.Equal(0.9, created.Stacks[0].Detune);
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(track));
        Assert.Contains("Eigen", InstrumentCatalog.DescribeSound(track, System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}
