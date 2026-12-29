using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Prisma, Werksklänge: Gruppen, Namen, Pad und Makros, Speichern und Lautstärke.</summary>
public sealed class AfPrismaPresetTests
{
    [Fact]
    public void FactoryLibrary_HasEightGroupsOfEight_WithUniqueNames()
    {
        IReadOnlyList<InstrumentPreset<PrismaParameters>> all = PrismaPresets.All;
        Assert.Equal(64, all.Count);
        Assert.Equal(64, all.Select(preset => preset.Identifier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(64, all.Select(preset => preset.Name.German).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(64, all.Select(preset => preset.Name.English).Distinct(StringComparer.Ordinal).Count());
        IGrouping<string, InstrumentPreset<PrismaParameters>>[] groups = [.. all.GroupBy(preset => PrismaPresets.CategoryOf(preset.Identifier))];
        Assert.Equal(8, groups.Length);
        Assert.All(groups, group => Assert.Equal(8, group.Count()));
        Assert.All(groups, group => Assert.StartsWith("AF Prisma · ", group.Key, StringComparison.Ordinal));

        Assert.Equal(64, InstrumentCatalog.PresetsFor(InstrumentKind.Prisma).Count);
        Assert.Equal("AF Prisma", InstrumentCatalog.Info(InstrumentKind.Prisma).Name.German);
        Assert.Equal(PrismaPresets.DefaultIdentifier, InstrumentCatalog.Info(InstrumentKind.Prisma).DefaultPresetIdentifier);
    }

    [Fact]
    public void EveryFactorySound_UsesPadAndMacros_AndSurvivesSaving()
    {
        foreach (InstrumentPreset<PrismaParameters> preset in PrismaPresets.All)
        {
            PrismaParameters sound = preset.CreateParameters();
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == PrismaModSource.PadX), $"{preset.Identifier}: Pad X");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source == PrismaModSource.PadY), $"{preset.Identifier}: Pad Y");
            Assert.True(sound.Matrix.Any(slot => slot.IsActive && slot.Source is >= PrismaModSource.Macro1 and <= PrismaModSource.Macro8), $"{preset.Identifier}: Makros");
            Assert.Equal(PrismaSerializer.Encode(sound), PrismaSerializer.Encode(PrismaSerializer.TryDecode(PrismaSerializer.Encode(sound))!));
        }
    }

    [Fact]
    public void EveryFactorySound_PlaysAtTheCommonLoudness()
    {
        List<string> off = [];
        foreach (InstrumentPreset<PrismaParameters> preset in PrismaPresets.All)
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
    private static (double Lufs, double PeakDecibels) measureChord(InstrumentPreset<PrismaParameters> preset, double heldSeconds)
    {
        const int sampleRate = 48_000;
        const int blockSize = 480;
        PrismaSynthesizer synthesizer = new(preset.CreateParameters());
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
        PrismaParameters own = PrismaPresets.Default.CreateParameters();
        own.Name = "Eigen";
        own.Sources[0].Position = 0.31;
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Prisma, PresetIdentifier = PrismaPresets.DefaultIdentifier, InstrumentData = PrismaSerializer.Encode(own) };
        Assert.Equal(0.31, ((PrismaParameters)InstrumentFactory.CreatePresetParameters(track)).Sources[0].Position);
        Assert.Contains("Eigen", InstrumentCatalog.DescribeSound(track, System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void QuickKnobs_ChangeTheSound()
    {
        foreach (string identifier in (string[])["morph", "stretch", "magnet", "brightness", "damping", "spread", "space", "volume"])
        {
            Assert.Contains(PrismaMacros.Definitions, definition => definition.Identifier == identifier);
            PrismaParameters low = PrismaPresets.Default.CreateParameters();
            PrismaParameters high = PrismaPresets.Default.CreateParameters();
            PrismaMacros.Apply(low, (name, normal) => name == identifier ? PrismaMacros.Definitions.First(definition => definition.Identifier == name).Minimum : normal);
            PrismaMacros.Apply(high, (name, normal) => name == identifier ? PrismaMacros.Definitions.First(definition => definition.Identifier == name).Maximum : normal);
            Assert.NotEqual(PrismaSerializer.Encode(PrismaSynthesizer.PrepareForPlaying(low)), PrismaSerializer.Encode(PrismaSynthesizer.PrepareForPlaying(high)));
        }
    }
}
