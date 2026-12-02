using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Werksklänge und Werkstabellen von AF Wave (Etappe W6).</summary>
public sealed class AfWavePresetTests
{
    [Fact]
    public void Library_Has64SoundsInSevenCategories_And120Tables()
    {
        Assert.Equal(64, WavePresets.All.Count);
        Dictionary<string, int> expected = new()
        {
            [WavePresetCategories.Bass] = 14,
            [WavePresetCategories.Lead] = 10,
            [WavePresetCategories.Pad] = 12,
            [WavePresetCategories.KeysPluck] = 10,
            [WavePresetCategories.Motion] = 8,
            [WavePresetCategories.Texture] = 6,
            [WavePresetCategories.Effects] = 4,
        };
        foreach ((string category, int count) in expected)
        {
            Assert.Equal(count, WavePresets.All.Count(preset => WavePresets.CategoryOf(preset.Identifier) == category));
        }

        Assert.Equal(WavePresets.All.Count, WavePresets.All.Select(preset => preset.Identifier).Distinct().Count());
        Assert.Equal(120, WavetableFactoryTables.All.Count);
        Assert.Equal(120, WavetableFactoryTables.All.Select(info => info.Identifier).Distinct().Count());
        foreach (string family in (string[])[WavetableFamilies.Analog, WavetableFamilies.Additive, WavetableFamilies.Vocal, WavetableFamilies.Fm, WavetableFamilies.Digital, WavetableFamilies.Texture])
        {
            Assert.True(WavetableFactoryTables.All.Count(info => info.Family == family) >= 17, family);
        }
    }

    [Fact]
    public void EverySound_UsesFactoryTables_AndHasPadAndMacros()
    {
        foreach (InstrumentPreset<WaveParameters> preset in WavePresets.All)
        {
            WaveParameters sound = preset.CreateParameters();
            foreach (WaveOscillatorSettings oscillator in sound.Oscillators.Where(oscillator => oscillator.IsEnabled))
            {
                Assert.True(WavetableFactoryTables.Find(oscillator.Table) is not null, $"{preset.Identifier}: {oscillator.Table}");
            }

            bool hasPad = sound.PadMode == PadMode.Morph || sound.Matrix.Any(slot => slot.IsActive && slot.Source is WaveModSource.PadX or WaveModSource.PadY);
            Assert.True(hasPad, $"{preset.Identifier}: pad");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= WaveModSource.Macro1 and <= WaveModSource.Macro8), $"{preset.Identifier}: macros");
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.German), preset.Identifier);
        }
    }

    [Fact]
    public void Peaks_StayBelowMinusOneDbfs_WithTheLevelTrim()
    {
        foreach (InstrumentPreset<WaveParameters> preset in WavePresets.All)
        {
            ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
            MidiClipDefinition clip = new() { LengthBeats = 8 };
            foreach (int note in InstrumentLevelCalibration.MeasurementNotes(InstrumentKind.Wavetable))
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = note, Velocity = 1.0 });
            }

            project.Tracks.Add(new TrackDefinition { Name = "Peak", InstrumentKind = InstrumentKind.Wavetable, PresetIdentifier = preset.Identifier, Clips = [clip] });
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

            Assert.True(peak < 0.891, $"{preset.Identifier}: peak {20.0 * Math.Log10(peak):F1} dBFS");
        }
    }
}
