using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Vector, Werksklänge: Gruppen, Namen, Pad und Makros, Speichern und Lautstärke.</summary>
public sealed class AfVectorPresetTests
{
    [Fact]
    public void FactoryLibrary_HasEightGroupsOfEight_WithUniqueNames()
    {
        IReadOnlyList<InstrumentPreset<VectorParameters>> all = VectorPresets.All;
        Assert.Equal(64, all.Count);
        Assert.Equal(64, all.Select(preset => preset.Identifier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(64, all.Select(preset => preset.Name.German).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(64, all.Select(preset => preset.Name.English).Distinct(StringComparer.Ordinal).Count());
        IGrouping<string, InstrumentPreset<VectorParameters>>[] groups = [.. all.GroupBy(preset => VectorPresets.CategoryOf(preset.Identifier))];
        Assert.Equal(8, groups.Length);
        Assert.All(groups, group => Assert.Equal(8, group.Count()));
        Assert.All(groups, group => Assert.StartsWith("AF Vector · ", group.Key, StringComparison.Ordinal));

        Assert.Equal(64, InstrumentCatalog.PresetsFor(InstrumentKind.Vector).Count);
        Assert.Equal("AF Vector", InstrumentCatalog.Info(InstrumentKind.Vector).Name.German);
        Assert.Equal(VectorPresets.DefaultIdentifier, InstrumentCatalog.Info(InstrumentKind.Vector).DefaultPresetIdentifier);
    }

    [Fact]
    public void EveryFactorySound_UsesPadAndMacros_AndSurvivesSaving()
    {
        foreach (InstrumentPreset<VectorParameters> preset in VectorPresets.All)
        {
            VectorParameters sound = preset.CreateParameters();
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == VectorModSource.PadX), $"{preset.Identifier}: Pad X");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == VectorModSource.PadY), $"{preset.Identifier}: Pad Y");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= VectorModSource.Macro1 and <= VectorModSource.Macro8), $"{preset.Identifier}: Makros");
            Assert.Equal(VectorSerializer.Encode(sound), VectorSerializer.Encode(VectorSerializer.TryDecode(VectorSerializer.Encode(sound))!));
        }
    }

    [Fact]
    public void EveryFactorySound_PlaysAtTheCommonLoudness()
    {
        List<string> off = [];
        foreach (InstrumentPreset<VectorParameters> preset in VectorPresets.All)
        {
            // Glocken sind am Anfang am lautesten, Flächen schwellen an: Es zählt der lautere von kurzem und gehaltenem Akkord.
            (double shortLufs, double shortPeak) = measureChord(preset, 1.0);
            (double heldLufs, double heldPeak) = measureChord(preset, 4.0);
            double loudness = Math.Max(shortLufs, heldLufs);
            double peak = Math.Max(shortPeak, heldPeak);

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
    private static (double Lufs, double PeakDecibels) measureChord(InstrumentPreset<VectorParameters> preset, double heldSeconds)
    {
        const int sampleRate = 48_000;
        const int blockSize = 480;
        VectorSynthesizer synthesizer = new(preset.CreateParameters());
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
        VectorParameters own = VectorPresets.Default.CreateParameters();
        own.Name = "Eigen";
        own.Sources[0].X = 0.31;
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Vector, PresetIdentifier = VectorPresets.DefaultIdentifier, InstrumentData = VectorSerializer.Encode(own) };
        Assert.Equal(0.31, ((VectorParameters)InstrumentFactory.CreatePresetParameters(track)).Sources[0].X);
        Assert.Contains("Eigen", InstrumentCatalog.DescribeSound(track, System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void QuickKnobs_ChangeTheSound()
    {
        foreach (string identifier in (string[])["placeX", "placeY", "speed", "depth", "sharpness", "orbit", "brightness", "space", "volume"])
        {
            Assert.Contains(VectorMacros.Definitions, definition => definition.Identifier == identifier);
            VectorParameters low = VectorPresets.Default.CreateParameters();
            VectorParameters high = VectorPresets.Default.CreateParameters();
            VectorMacros.Apply(low, (name, normal) => name == identifier ? VectorMacros.Definitions.First(definition => definition.Identifier == name).Minimum : normal);
            VectorMacros.Apply(high, (name, normal) => name == identifier ? VectorMacros.Definitions.First(definition => definition.Identifier == name).Maximum : normal);
            Assert.NotEqual(VectorSerializer.Encode(VectorSynthesizer.PrepareForPlaying(low)), VectorSerializer.Encode(VectorSynthesizer.PrepareForPlaying(high)));
        }
    }
}
