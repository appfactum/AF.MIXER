using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Werksklänge der AF Organ (Etappe O6).</summary>
public sealed class AfOrganPresetTests
{
    [Fact]
    public void FortyEightSounds_InSevenCategories_KeepTheOriginalFive()
    {
        Assert.Equal(48, OrganPresets.All.Count);
        Dictionary<string, int> counts = OrganPresets.All.GroupBy(preset => OrganPresets.CategoryOf(preset.Identifier)).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(10, counts[OrganPresetCategories.Jazz]);
        Assert.Equal(8, counts[OrganPresetCategories.GospelSoul]);
        Assert.Equal(8, counts[OrganPresetCategories.RockBlues]);
        Assert.Equal(6, counts[OrganPresetCategories.BalladPop]);
        Assert.Equal(8, counts[OrganPresetCategories.Combo]);
        Assert.Equal(4, counts[OrganPresetCategories.ChurchPads]);
        Assert.Equal(4, counts[OrganPresetCategories.ModernEffects]);
        foreach (string identifier in (string[])["organ.jazz", "organ.full-gospel", "organ.rock", "organ.soft-ballad", "organ.cathedral"])
        {
            Assert.True(OrganPresets.FindByIdentifier(identifier) is not null, identifier);
        }

        Assert.Equal(48, OrganPresets.All.Select(preset => preset.Identifier).Distinct().Count());
        Assert.Equal(48, OrganPresets.All.Select(preset => preset.Name.English).Distinct().Count());
        Assert.Equal(OrganKeyboardMode.Whole, OrganPresets.JazzPercussion.CreateParameters().KeyboardMode);
        Assert.Equal(OrganKeyboardMode.Split, OrganPresets.FindByIdentifier("organ.jazz-trio")!.CreateParameters().KeyboardMode);
        Assert.Equal(48, InstrumentCatalog.PresetsFor(InstrumentKind.Organ).Count(preset => !string.IsNullOrEmpty(preset.Category)));
    }

    [Fact]
    public void FactorySounds_PeakBelowMinusOneDbfs()
    {
        List<string> loud = [];
        foreach (var preset in OrganPresets.All)
        {
            double peak = PhrasePeak(preset.Identifier);
            if (peak > 0.891)
            {
                loud.Add($"{preset.Identifier}: {20.0 * Math.Log10(peak):F1} dBFS");
            }
        }

        Assert.True(loud.Count == 0, string.Join(", ", loud));
    }

    // Messphrase wie beim Pegelabgleich (C4–E4–G4, Anschlag 0,8) über die Wiedergabe, mit Abgleich der Spur.
    private static double PhrasePeak(string presetIdentifier)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        MidiClipDefinition clip = new() { LengthBeats = 8 };
        foreach (int noteNumber in InstrumentLevelCalibration.MeasurementNotes(InstrumentKind.Organ))
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = noteNumber, Velocity = 0.8 });
        }

        project.Tracks.Add(new TrackDefinition { Name = "Measure", InstrumentKind = InstrumentKind.Organ, PresetIdentifier = presetIdentifier, Clips = [clip] });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.AppliesMacrosSynchronously = true;
        engine.StopsAtSongEnd = false;
        engine.Prepare(48_000, 512);
        engine.Play();
        float[] interleaved = new float[1024];
        double peak = 0.0;
        for (int block = 0; block < 240; block++)
        {
            engine.RenderInterleaved(interleaved);
            foreach (float sample in interleaved)
            {
                peak = Math.Max(peak, Math.Abs(sample));
            }
        }

        return peak;
    }
}
