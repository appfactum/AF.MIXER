using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Werksklänge von AF Poly (Etappe P5).</summary>
public sealed class AfPolyPresetTests
{
    [Fact]
    public void Library_Has78SoundsInNineCategories_EveryModelInEveryCategory()
    {
        Assert.Equal(78 + 66, PolyPresets.All.Count);
        Assert.Equal(66, PolyPresets.All.Count(preset => PolyPresets.CategoryOf(preset.Identifier) == PolyPresetCategories.Juno60));
        Assert.Equal(PolyPresets.All.Count, PolyPresets.All.Select(preset => preset.Identifier).Distinct().Count());
        Dictionary<string, int> expected = new()
        {
            [PolyPresetCategories.Pad] = 14,
            [PolyPresetCategories.Brass] = 9,
            [PolyPresetCategories.KeysStabs] = 10,
            [PolyPresetCategories.Lead] = 8,
            [PolyPresetCategories.Bass] = 9,
            [PolyPresetCategories.Sequence] = 8,
            [PolyPresetCategories.Layers] = 4,
            [PolyPresetCategories.Effects] = 4,
            [PolyPresetCategories.Vocoder] = 12,
        };
        foreach ((string category, int count) in expected)
        {
            InstrumentPreset<PolyParameters>[] sounds = [.. PolyPresets.All.Where(preset => PolyPresets.CategoryOf(preset.Identifier) == category)];
            Assert.Equal(count, sounds.Length);
            foreach (PolyModel model in PolyModels.All)
            {
                Assert.True(sounds.Any(preset => preset.CreateParameters().Model == model), $"{category}: no {model}");
            }
        }

        Assert.All(PolyPresets.All.Where(preset => PolyPresets.CategoryOf(preset.Identifier) == PolyPresetCategories.Layers),
            preset => Assert.True(preset.CreateParameters().HasSecondLayer, preset.Identifier));
    }

    [Fact]
    public void EverySound_HasPadAndMacros_AndANameInBothLanguages()
    {
        foreach (InstrumentPreset<PolyParameters> preset in PolyPresets.All)
        {
            PolyParameters sound = preset.CreateParameters();
            bool hasPad = sound.PadMode == PadMode.Morph || sound.Matrix.Any(slot => slot.IsActive && slot.Source is PolyModSource.PadX or PolyModSource.PadY);
            Assert.True(hasPad, $"{preset.Identifier}: pad");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= PolyModSource.Macro1 and <= PolyModSource.Macro6), $"{preset.Identifier}: macros");
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.German), preset.Identifier);
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.English), preset.Identifier);
            Assert.True(PolyLevelTrims.TrimDecibels.ContainsKey(preset.Identifier), $"{preset.Identifier}: no level trim");
        }
    }

    [Fact]
    public void Peaks_StayBelowMinusOneDbfs_WithTheLevelTrim()
    {
        List<string> loud = [];
        foreach (InstrumentPreset<PolyParameters> preset in PolyPresets.All)
        {
            ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
            MidiClipDefinition clip = new() { LengthBeats = 8 };
            foreach (int note in InstrumentLevelCalibration.MeasurementNotes(InstrumentKind.Poly))
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = note, Velocity = 1.0 });
            }

            project.Tracks.Add(new TrackDefinition { Name = "Peak", InstrumentKind = InstrumentKind.Poly, PresetIdentifier = preset.Identifier, Clips = [clip] });
            using PlaybackEngine engine = new(project, workerThreadCount: 0);
            engine.AppliesMacrosSynchronously = true;
            engine.StopsAtSongEnd = false;
            engine.Prepare(48_000, 512);
            engine.Play();
            float[] interleaved = new float[1_024];
            double peak = 0.0;
            for (int block = 0; block < 48_000 * 3 / 512; block++)
            {
                engine.RenderInterleaved(interleaved);
                foreach (float sample in interleaved)
                {
                    peak = Math.Max(peak, Math.Abs(sample));
                }
            }

            Console.WriteLine($"AF Poly peak {preset.Identifier}: {20.0 * Math.Log10(peak):F1} dBFS");
            if (peak >= 0.891)
            {
                loud.Add($"{preset.Identifier} {20.0 * Math.Log10(peak):F1} dBFS");
            }
        }

        Assert.True(loud.Count == 0, "too loud: " + string.Join(", ", loud));
    }
}
