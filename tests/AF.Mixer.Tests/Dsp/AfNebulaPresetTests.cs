using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Nebula, Werksklänge: Gruppen, Namen, Pad und Makros, Speichern und Lautstärke.</summary>
public sealed class AfNebulaPresetTests
{
    [Fact]
    public void FactoryLibrary_HasEightGroupsOfEight_WithUniqueNames()
    {
        IReadOnlyList<InstrumentPreset<NebulaParameters>> all = NebulaPresets.All;
        Assert.Equal(64, all.Count);
        Assert.Equal(64, all.Select(preset => preset.Identifier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(64, all.Select(preset => preset.Name.German).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(64, all.Select(preset => preset.Name.English).Distinct(StringComparer.Ordinal).Count());
        IGrouping<string, InstrumentPreset<NebulaParameters>>[] groups = [.. all.GroupBy(preset => NebulaPresets.CategoryOf(preset.Identifier))];
        Assert.Equal(8, groups.Length);
        Assert.All(groups, group => Assert.Equal(8, group.Count()));
        Assert.All(groups, group => Assert.StartsWith("AF Nebula · ", group.Key, StringComparison.Ordinal));

        Assert.Equal(64, InstrumentCatalog.PresetsFor(InstrumentKind.Nebula).Count);
        Assert.Equal("AF Nebula", InstrumentCatalog.Info(InstrumentKind.Nebula).Name.German);
        Assert.Equal(NebulaPresets.DefaultIdentifier, InstrumentCatalog.Info(InstrumentKind.Nebula).DefaultPresetIdentifier);
    }

    [Fact]
    public void EveryFactorySound_UsesPadAndMacros_AndSurvivesSaving()
    {
        foreach (InstrumentPreset<NebulaParameters> preset in NebulaPresets.All)
        {
            NebulaParameters sound = preset.CreateParameters();
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == NebulaModSource.PadX), $"{preset.Identifier}: Pad X");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == NebulaModSource.PadY), $"{preset.Identifier}: Pad Y");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= NebulaModSource.Macro1 and <= NebulaModSource.Macro8), $"{preset.Identifier}: Makros");
            Assert.Equal(NebulaSerializer.Encode(sound), NebulaSerializer.Encode(NebulaSerializer.TryDecode(NebulaSerializer.Encode(sound))!));
        }
    }

    [Fact]
    public void EveryFactorySound_PlaysAtTheCommonLoudness()
    {
        List<string> off = [];
        foreach (InstrumentPreset<NebulaParameters> preset in NebulaPresets.All)
        {
            // Lauteste Stelle eines gehaltenen Akkords: Das erfasst Anschlag, Anschwellen und Ausklang.
            (double loudness, double peak) = measureChord(preset, 4.0);

            // Sehr kurze Schläge begrenzt ihre Spitze: Sie dürfen leiser sein, aber nicht übersteuern.
            bool isPeakLimited = peak > -4.0;
            double difference = loudness - InstrumentLevelCalibration.TargetLufs;
            if (difference > 1.0 || peak > -2.0 || (difference < -1.0 && !isPeakLimited))
            {
                off.Add($"{preset.Identifier}: {loudness:F1} LUFS, Spitze {peak:F1} dBFS");
            }
        }

        Assert.True(off.Count == 0, string.Join("; ", off));
    }

    // Lautheit (momentan, höchster Wert) und Spitze eines C-Dur-Akkords, gehalten für die angegebene Zeit.
    private static (double Lufs, double PeakDecibels) measureChord(InstrumentPreset<NebulaParameters> preset, double heldSeconds)
    {
        const int sampleRate = 48_000;
        const int blockSize = 480;
        NebulaSynthesizer synthesizer = new(preset.CreateParameters());
        synthesizer.Prepare(sampleRate, blockSize);
        LoudnessMeter meter = new();
        meter.Prepare(sampleRate);
        float[] left = new float[blockSize];
        float[] right = new float[blockSize];
        (double loudest, float peak) = (-99.0, 1e-9f);
        int releaseBlock = (int)(heldSeconds * sampleRate / blockSize);
        for (int block = 0; block < releaseBlock + 100; block++)
        {
            if (block == 0 || block == releaseBlock)
            {
                foreach (int note in (int[])[60, 64, 67])
                {
                    synthesizer.HandleEvent(new MidiEvent(0, block == 0 ? MidiEventType.NoteOn : MidiEventType.NoteOff, note, block == 0 ? 0.8f : 0f));
                }
            }

            Array.Clear(left);
            Array.Clear(right);
            synthesizer.Render(left, right);
            meter.Process(left, right);
            loudest = Math.Max(loudest, meter.MomentaryLufs);
            for (int frame = 0; frame < blockSize; frame++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(left[frame]), Math.Abs(right[frame])));
            }
        }

        return (loudest, 20.0 * Math.Log10(peak));
    }

    [Fact]
    public void OwnSounds_AreStoredOnTheTrack()
    {
        NebulaParameters own = NebulaPresets.Default.CreateParameters();
        own.Name = "Eigen";
        own.Clouds[0].Position = 0.31;
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Nebula, PresetIdentifier = NebulaPresets.DefaultIdentifier, InstrumentData = NebulaSerializer.Encode(own) };
        Assert.Equal(0.31, ((NebulaParameters)InstrumentFactory.CreatePresetParameters(track)).Clouds[0].Position);
        Assert.Contains("Eigen", InstrumentCatalog.DescribeSound(track, System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void QuickKnobs_ChangeTheSound()
    {
        foreach (string identifier in (string[])["position", "scan", "spray", "size", "density", "brightness", "space", "volume"])
        {
            Assert.Contains(NebulaMacros.Definitions, definition => definition.Identifier == identifier);
            NebulaParameters low = NebulaPresets.Default.CreateParameters();
            NebulaParameters high = NebulaPresets.Default.CreateParameters();
            NebulaMacros.Apply(low, (name, normal) => name == identifier ? NebulaMacros.Definitions.First(definition => definition.Identifier == name).Minimum : normal);
            NebulaMacros.Apply(high, (name, normal) => name == identifier ? NebulaMacros.Definitions.First(definition => definition.Identifier == name).Maximum : normal);
            Assert.NotEqual(NebulaSerializer.Encode(NebulaSynthesizer.PrepareForPlaying(low)), NebulaSerializer.Encode(NebulaSynthesizer.PrepareForPlaying(high)));
        }
    }
}
