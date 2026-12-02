using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

/// <summary>Werksklänge des AF Sampler (Schritt 7): aus den eigenen Instrumenten gesampelt, zwei Werks-Songs zum Zerlegen.</summary>
public sealed class SamplerFactorySoundsTests
{
    [Fact]
    public void Catalog_ListsTheFactorySounds_WithValidSourcesAndGaplessZones()
    {
        IReadOnlyList<SamplerFactorySound> all = SamplerFactorySounds.All;
        Assert.Equal(18, all.Count);
        Assert.Equal(all.Count, all.Select(sound => sound.Identifier).Distinct().Count());
        Assert.Equal(all.Select(sound => sound.Identifier), InstrumentCatalog.PresetsFor(InstrumentKind.Sampler).Select(preset => preset.Identifier));
        Assert.All(InstrumentCatalog.PresetsFor(InstrumentKind.Sampler), preset => Assert.False(string.IsNullOrEmpty(preset.Category)));
        Assert.Equal(2, all.Count(sound => sound.Song is not null));

        foreach (SamplerFactorySound sound in all.Where(sound => sound.Song is null))
        {
            Assert.Contains(InstrumentCatalog.PresetsFor(sound.Source), preset => preset.Identifier == sound.SourcePreset);
            SamplerParameters parameters = SamplerFactorySounds.CreateParameters(sound);
            Assert.Equal(SamplerMode.Zones, parameters.Mode);
            Assert.Equal(sound.RootNotes.Count * sound.Velocities.Count, parameters.Zones.Count);
            for (int layer = 0; layer < sound.Velocities.Count; layer++)
            {
                List<SamplerZoneSettings> zones = [.. parameters.Zones.Where(zone => zone.FilePath.EndsWith("/" + layer.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)).OrderBy(zone => zone.LowKey)];
                Assert.Equal(0, zones[0].LowKey);
                Assert.Equal(127, zones[^1].HighKey);
                for (int index = 0; index < zones.Count; index++)
                {
                    Assert.InRange(zones[index].RootKey, zones[index].LowKey, zones[index].HighKey);
                    Assert.True(SamplerZoneBuilder.IsFactoryPath(zones[index].FilePath));
                    if (index > 0)
                    {
                        Assert.Equal(zones[index - 1].HighKey + 1, zones[index].LowKey);
                    }
                }
            }

            if (sound.Loops)
            {
                Assert.All(parameters.Zones, zone => Assert.True(zone.LoopMode == SampleLoopMode.Sustain && zone.LoopEnd > zone.LoopStart));
            }
        }
    }

    [Fact]
    public void Load_RendersTheNoteAtItsPitch_AndWritesTheCache()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-factory-" + Guid.NewGuid().ToString("N"));
        string previous = SamplerFactorySounds.CacheFolder;
        SamplerFactorySounds.CacheFolder = folder;
        try
        {
            SamplerFactorySound vibes = SamplerFactorySounds.FindByIdentifier("sampler.vibes")!;
            string path = SamplerFactorySounds.SamplePath(vibes, 60, 0);
            SampleData data = SamplerFactorySounds.Load(path)!;
            Assert.Equal(SamplerFactorySounds.SampleRate, data.SampleRate);
            Assert.NotNull(data.RightSamples);
            Assert.True(data.Samples.Length > SamplerFactorySounds.SampleRate * 2);
            Assert.True(data.Samples.Length <= (vibes.HoldSeconds + vibes.TailSeconds) * SamplerFactorySounds.SampleRate);
            Assert.InRange(data.Samples.Max(Math.Abs), 0.05f, 1.0f);
            Assert.InRange(Fundamental(data.Samples, 4_410, 8_192), 261.63 * 0.97, 261.63 * 1.03);
            Assert.Single(Directory.GetFiles(folder, "*.wav"));

            // Zweites Mal aus der Datei, gleiche Länge; unbekannte Pfade liefern nichts.
            SampleData cached = SamplerFactorySounds.Load(path)!;
            Assert.Equal(data.Samples.Length, cached.Samples.Length);
            Assert.Equal(data.Samples[10_000], cached.Samples[10_000], 4);
            Assert.Null(SamplerFactorySounds.Load(SamplerFactorySounds.SamplePath(vibes, 61, 0)));
            Assert.Null(SamplerFactorySounds.Load(SamplerZoneBuilder.FactoryScheme + "sampler.unknown/60/0"));
            Assert.Null(SamplerFactorySounds.Load("C:/Samples/vibes.wav"));
            Assert.True(ReferenceEquals(vibes, SamplerFactorySounds.SoundOf(path)));
        }
        finally
        {
            SamplerFactorySounds.CacheFolder = previous;
            SamplerZoneBuilder.ClearCache();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void TrackWithAFactorySound_PlaysWithoutLoadProblem_AndShowsItsName()
    {
        string previous = SamplerFactorySounds.CacheFolder;
        SamplerFactorySounds.CacheFolder = string.Empty;
        try
        {
            TrackDefinition track = new() { InstrumentKind = InstrumentKind.Sampler, PresetIdentifier = "sampler.koto" };
            InstrumentCreationResult result = InstrumentFactory.Create(track);
            Assert.Null(result.LoadProblem);
            IInstrument sampler = result.Instrument;
            sampler.Prepare(44_100, 256);
            sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.8f));
            float[] left = new float[22_050];
            float[] right = new float[22_050];
            for (int position = 0; position < left.Length; position += 256)
            {
                int count = Math.Min(256, left.Length - position);
                sampler.Render(left.AsSpan(position, count), right.AsSpan(position, count));
            }

            Assert.True(Math.Sqrt(left.Average(sample => sample * (double)sample)) > 0.01);
            Assert.Equal("Gesampeltes Koto", InstrumentCatalog.DescribeSound(track, CultureInfo.GetCultureInfo("de-DE")));
            Assert.Equal("Sampled Koto", InstrumentCatalog.SamplerSoundName(track, CultureInfo.GetCultureInfo("en")));

            // Bearbeitet (eigene Daten): der Name kommt weiter vom Werksklang.
            SamplerParameters edited = SamplerFactorySounds.CreateParameters(SamplerFactorySounds.FindByIdentifier("sampler.koto")!);
            edited.Tone.TransposeSemitones = 2;
            track.InstrumentData = SamplerSerializer.Encode(edited);
            Assert.Equal("Gesampeltes Koto", InstrumentCatalog.DescribeSound(track, CultureInfo.GetCultureInfo("de-DE")));
            Assert.Equal(2.0, ((SamplerParameters)InstrumentFactory.CreatePresetParameters(track)).Tone.TransposeSemitones);

            // Eine geladene Bibliothek geht dem Werksklang vor.
            TrackDefinition library = new() { InstrumentKind = InstrumentKind.Sampler, PresetIdentifier = "sampler.koto", SoundFilePath = "C:/Libs/missing.sf2" };
            Assert.Equal(SamplerMode.Zones, ((SamplerParameters)InstrumentFactory.CreatePresetParameters(library)).Mode);
            Assert.Empty(((SamplerParameters)InstrumentFactory.CreatePresetParameters(library)).Zones);
        }
        finally
        {
            SamplerFactorySounds.CacheFolder = previous;
            SamplerZoneBuilder.ClearCache();
        }
    }

    [Fact]
    public void ChopKits_HaveTheirSongTempoKeyAndSixteenChops_AndExportTheSong()
    {
        string previous = SamplerFactorySounds.CacheFolder;
        SamplerFactorySounds.CacheFolder = string.Empty;
        string project = Path.Combine(Path.GetTempPath(), "afmixer-factory-project-" + Guid.NewGuid().ToString("N"));
        try
        {
            SamplerParameters breaks = SamplerFactorySounds.CreateParameters(SamplerFactorySounds.FindByIdentifier("sampler.break-chops")!);
            Assert.Equal(SamplerMode.Chops, breaks.Mode);
            Assert.Equal(16, breaks.Chops.Count);
            Assert.Equal(130.0, breaks.Song.TempoBeatsPerMinute);
            Assert.Equal(-1, breaks.Song.KeyRootPitchClass);
            SampleData breakSong = SamplerZoneBuilder.LoadFile(breaks.Song.FilePath)!;
            Assert.InRange(breakSong.Samples.Length, (8 * 60.0 / 130.0 * 44_100) - 1, (8 * 60.0 / 130.0 * 44_100) + 1);
            Assert.InRange(breaks.Chops[^1].End, breakSong.Samples.Length - 2, breakSong.Samples.Length + 2);

            SamplerParameters soul = SamplerFactorySounds.CreateParameters(SamplerFactorySounds.FindByIdentifier("sampler.soul-chops")!);
            Assert.Equal(16, soul.Chops.Count);
            Assert.Equal((9, true), (soul.Song.KeyRootPitchClass, soul.Song.IsMinor));
            SamplerPrepared prepared = SamplerZoneBuilder.Build(soul);
            Assert.Equal(16, prepared.Zones.Count);
            Assert.Null(prepared.Problem);

            string exported = SamplerFactorySounds.ExportSong(soul.Song.FilePath, project)!;
            Assert.Equal(Path.Combine(project, "Samples", "Soul Song Chops 86.wav"), exported);
            Assert.Equal(SamplerZoneBuilder.LoadFile(soul.Song.FilePath)!.Samples.Length, WaveFileReader.Read(exported).Samples.Length);
            Assert.Null(SamplerFactorySounds.ExportSong(SamplerFactorySounds.SamplePath(SamplerFactorySounds.FindByIdentifier("sampler.vibes")!, 60, 0), project));
        }
        finally
        {
            SamplerFactorySounds.CacheFolder = previous;
            SamplerZoneBuilder.ClearCache();
            if (Directory.Exists(project))
            {
                Directory.Delete(project, recursive: true);
            }
        }
    }

    [Fact]
    public void FactorySounds_AreLevelMatched_LikeTheOtherFactoryPresets()
    {
        string previous = SamplerFactorySounds.CacheFolder;
        SamplerFactorySounds.CacheFolder = string.Empty;
        try
        {
            // Stichprobe aus vier Instrumenten (Flügel, Orgel mit Schleife, Mono-Lead, FM-Glocken); alle liegen bei −20 LUFS.
            foreach (string identifier in new[] { "sampler.grand", "sampler.organ", "sampler.sync-lead", "sampler.vibes" })
            {
                double loudness = InstrumentLevelCalibration.MeasurePhraseLoudness(InstrumentKind.Sampler, identifier);
                Assert.True(Math.Abs(loudness - InstrumentLevelCalibration.TargetLufs) <= 1.0, identifier + ": " + loudness.ToString("F1", CultureInfo.InvariantCulture) + " LUFS");
            }
        }
        finally
        {
            SamplerFactorySounds.CacheFolder = previous;
            SamplerZoneBuilder.ClearCache();
        }
    }

    // Grundfrequenz über die Autokorrelation (60 … 1000 Hz).
    private static double Fundamental(float[] samples, int start, int length)
    {
        const int Rate = 44_100;
        int bestLag = 0;
        double best = double.MinValue;
        for (int lag = Rate / 1_000; lag <= Rate / 60; lag++)
        {
            double sum = 0;
            for (int index = start; index < start + length; index++)
            {
                sum += samples[index] * samples[index + lag];
            }

            if (sum > best)
            {
                best = sum;
                bestLag = lag;
            }
        }

        return Rate / (double)bestLag;
    }
}
