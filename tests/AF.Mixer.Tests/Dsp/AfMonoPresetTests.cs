using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Werks-Bibliothek des AF Mono (Etappe A6).</summary>
public sealed class AfMonoPresetTests
{
    private const double SampleRate = 48_000.0;

    [Fact]
    public void Library_Has76SoundsInSevenCategories()
    {
        IReadOnlyList<MonoSynthPreset> all = MonoSynthPresets.All;
        Assert.Equal(76, all.Count);
        Assert.Equal(all.Count, all.Select(preset => preset.Identifier).Distinct().Count());
        Assert.Equal(all.Count, all.Select(preset => preset.Name.English).Distinct().Count());
        Assert.Equal(all.Count, all.Select(preset => preset.Name.German).Distinct().Count());
        Dictionary<string, int> counts = all.GroupBy(preset => preset.Category).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(18, counts[MonoPresetCategories.Bass]);
        Assert.Equal(14, counts[MonoPresetCategories.Lead]);
        Assert.Equal(10, counts[MonoPresetCategories.Sequence]);
        Assert.Equal(8, counts[MonoPresetCategories.PadDrone]);
        Assert.Equal(6, counts[MonoPresetCategories.Percussion]);
        Assert.Equal(10, counts[MonoPresetCategories.Effects]);
        Assert.Equal(10, counts[MonoPresetCategories.Vocoder]);
        Assert.All(all, preset => Assert.True(preset.Identifier.StartsWith("mono.", StringComparison.Ordinal)));
    }

    [Fact]
    public void EveryPreset_BringsAPadAssignment()
    {
        foreach (MonoSynthPreset preset in MonoSynthPresets.All)
        {
            MonoSynthParameters sound = preset.CreateParameters();
            bool hasAxes = sound.PadMode == PadMode.Morph
                || sound.PadAssignments.Any(assignment => assignment.Axis == PadAxis.X && assignment.Destination != MonoModulationDestination.None);
            Assert.True(hasAxes, preset.Identifier);
            Assert.Contains(sound.PadAssignments, assignment => assignment.Axis == PadAxis.Z && assignment.Destination != MonoModulationDestination.None);
        }
    }

    [Fact]
    public void Catalog_ShowsCategories()
    {
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(InstrumentKind.MonoSynth);
        Assert.Equal(76, presets.Count);
        Assert.All(presets, preset => Assert.False(string.IsNullOrEmpty(preset.Category)));
    }

    [Fact]
    public void EveryPreset_SoundsAndStaysFinite_AlsoWithThePadAtTheEdge()
    {
        List<string> problems = [];
        foreach (MonoSynthPreset preset in MonoSynthPresets.All)
        {
            foreach ((double x, double y, double z) in (ReadOnlySpan<(double, double, double)>)[(-1.0, -1.0, -1.0), (1.0, 1.0, 1.0)])
            {
                MonoSynthParameters sound = preset.CreateParameters();
                if (x >= 0.0)
                {
                    sound.PadX = x;
                    sound.PadY = y;
                    sound.PadZ = z;
                }

                (double peak, double rms, bool isFinite) = Play(MonoSynthMorph.Resolve(sound));
                if (!isFinite || peak > 8.0)
                {
                    problems.Add($"{preset.Identifier} @{x}: peak {peak:F2}");
                }
                else if (rms < 1e-3)
                {
                    problems.Add($"{preset.Identifier} @{x}: silent ({rms:E1})");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(", ", problems));
    }

    private static (double Peak, double Rms, bool IsFinite) Play(MonoSynthParameters sound)
    {
        MonoSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, 512);
        synthesizer.SetTempo(120.0);
        float[] left = new float[512];
        float[] right = new float[512];
        double peak = 0.0;
        double sum = 0.0;
        int count = 0;
        bool isFinite = true;
        for (int block = 0; block < 180; block++)
        {
            if (block == 0)
            {
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
            }
            else if (block == 20)
            {
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 55, 0.8f));
            }
            else if (block == 120)
            {
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 48, 0f));
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 55, 0f));
            }

            synthesizer.Render(left, right);
            for (int index = 0; index < left.Length; index++)
            {
                isFinite &= float.IsFinite(left[index]) && float.IsFinite(right[index]);
                peak = Math.Max(peak, Math.Max(Math.Abs(left[index]), Math.Abs(right[index])));
                sum += left[index] * (double)left[index];
                count++;
            }
        }

        return (peak, Math.Sqrt(sum / count), isFinite);
    }
}
