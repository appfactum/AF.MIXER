using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Tests.Dsp;

public sealed class AfSamplerAnalysisTests
{
    private const int Rate = 48_000;

    [Fact]
    public void RootKey_IsFoundForSineHarmonicAndDetunedTones()
    {
        RootKeyEstimate? sine = RootKeyDetector.Detect(Tone(220.0, 1.5, harmonics: 1), Rate);
        RootKeyEstimate? piano = RootKeyDetector.Detect(Decaying(Tone(130.81, 2.0, harmonics: 6)), Rate);
        RootKeyEstimate? detuned = RootKeyDetector.Detect(Tone(446.0, 1.5, harmonics: 3), Rate);

        Assert.Equal(57, sine!.Value.Note);
        Assert.True(Math.Abs(sine.Value.Cents) < 3.0);
        Assert.Equal(48, piano!.Value.Note);
        Assert.Equal(69, detuned!.Value.Note);
        Assert.InRange(detuned.Value.Cents, 21.0, 26.0);
        Assert.Null(RootKeyDetector.Detect(new float[Rate], Rate));
    }

    [Fact]
    public void Key_IsFoundForMajorAndMinorProgressions_AndTheSmallestStepIsComputed()
    {
        float[] cMajor = Progression([[60, 64, 67], [65, 69, 72], [67, 71, 74], [60, 64, 67]]);
        float[] aMinor = Progression([[57, 60, 64], [62, 65, 69], [64, 68, 71], [57, 60, 64]]);

        KeyEstimate major = KeyDetector.Detect(cMajor, Rate)!.Value;
        KeyEstimate minor = KeyDetector.Detect(aMinor, Rate)!.Value;

        Assert.Equal((0, false), (major.RootPitchClass, major.IsMinor));
        Assert.Equal((9, true), (minor.RootPitchClass, minor.IsMinor));
        Assert.Equal("a-Moll", minor.Name);
        Assert.Equal(3, minor.SemitonesTo(new KeyEstimate(0, true, 1.0)));
        Assert.Equal(0, minor.SemitonesTo(new KeyEstimate(0, false, 1.0)));
        Assert.Equal(5, new KeyEstimate(4, true, 1.0).SemitonesTo(new KeyEstimate(9, true, 1.0)));
        Assert.Equal(-2, new KeyEstimate(2, false, 1.0).SemitonesTo(new KeyEstimate(0, false, 1.0)));
    }

    [Theory]
    [InlineData(92.0, 0.3)]
    [InlineData(128.0, 0.5)]
    public void Tempo_AndTheFirstDownbeat_AreFoundInADrumPattern(double bpm, double firstDownbeat)
    {
        float[] drums = DrumPattern(bpm, firstDownbeat, seconds: 14.0);

        TempoEstimate tempo = TempoDetector.Detect(drums, Rate)!.Value;

        double bar = 4.0 * 60.0 / bpm;
        double offset = ((tempo.FirstDownbeatSeconds - firstDownbeat) % bar + bar) % bar;
        Assert.InRange(tempo.BeatsPerMinute, bpm - 1.0, bpm + 1.0);
        Assert.True(Math.Min(offset, bar - offset) < 0.025, $"Eins bei {tempo.FirstDownbeatSeconds:0.000} s, erwartet {firstDownbeat} (+ k Takte)");
    }

    [Fact]
    public void ChopFinder_BestPlacesFindsBeatsAndDownbeats_WithoutDoubles()
    {
        const double bpm = 92.0, first = 0.3;
        float[] drums = DrumPattern(bpm, first, seconds: 14.0, melody: true);
        TempoEstimate tempo = TempoDetector.Detect(drums, Rate)!.Value;
        double beat = 60.0 / bpm * Rate;

        IReadOnlyList<ChopRegion> best = ChopFinder.Find(drums, Rate, ChopFindMode.Best, 8, tempo);

        Assert.Equal(8, best.Count);
        Assert.Equal(best.OrderBy(region => region.Start).Select(region => region.Start), best.Select(region => region.Start));
        int onDownbeat = 0;
        for (int index = 0; index < best.Count; index++)
        {
            double beats = (best[index].Start - (first * Rate)) / beat;
            Assert.True(Math.Abs(beats - Math.Round(beats)) * 60.0 / bpm < 0.03, $"Chop {index} liegt {beats:0.00} Schläge nach der Eins");
            onDownbeat += ((int)Math.Round(beats) % 4 + 4) % 4 == 0 ? 1 : 0;
            Assert.True(index == 0 || best[index].Start - best[index - 1].Start >= 0.9 * beat);
        }

        Assert.True(onDownbeat >= 4, $"nur {onDownbeat} Chops auf der Eins");
    }

    [Fact]
    public void ChopFinder_GridRandomAndEqual_FollowTheirRules()
    {
        const double bpm = 120.0;
        float[] drums = DrumPattern(bpm, 0.25, seconds: 10.0);
        TempoEstimate tempo = new(bpm, 0.25, 0.25, 1.0);
        double beat = 0.5 * Rate;

        IReadOnlyList<ChopRegion> grid = ChopFinder.Find(drums, Rate, ChopFindMode.Grid, 4, tempo, gridBeats: 2.0, fromSample: (long)(1.1 * Rate));
        IReadOnlyList<ChopRegion> random = ChopFinder.Find(drums, Rate, ChopFindMode.Random, 6, tempo, seed: 7);
        IReadOnlyList<ChopRegion> again = ChopFinder.Find(drums, Rate, ChopFindMode.Random, 6, tempo, seed: 7);
        IReadOnlyList<ChopRegion> equal = ChopFinder.Find(drums, Rate, ChopFindMode.Equal, 5, null);

        Assert.Equal([(long)(1.25 * Rate), (long)(2.25 * Rate), (long)(3.25 * Rate), (long)(4.25 * Rate)], grid.Select(region => region.Start));
        Assert.All(grid, region => Assert.Equal((long)(2 * beat), region.End - region.Start));
        Assert.Equal(random, again);
        Assert.All(random, region => Assert.Equal(0.0, ((region.Start - (0.25 * Rate)) / beat) % 1.0, 6));
        Assert.Equal(5, equal.Count);
        Assert.Equal(drums.Length, equal[^1].End);
    }

    [Fact]
    public void LoopFinder_FindsASeamlessLoopInASustainedTone_AndRejectsShortSounds()
    {
        float[] tone = Tone(220.0, 2.0, harmonics: 4);

        LoopPoints loop = LoopFinder.Find(tone, Rate)!.Value;

        Assert.True(loop.Quality > 0.99, $"Naht {loop.Quality}");
        Assert.True(loop.End - loop.Start >= LoopFinder.MinimumLoopSeconds * Rate);
        Assert.True(loop.CrossfadeLength > 0);
        Assert.Null(LoopFinder.Find(Tone(220.0, 0.3, harmonics: 1), Rate));
    }

    [Fact]
    public void ZoneMapper_SpreadsRootsOverKeys_InAllThreeFillModes_AndLayersEqualRoots()
    {
        List<ZoneSource> sources = [new("c2.wav", 48, 0, -12), new("f2.wav", 54, 0, -12), new("c3 leise.wav", 60, 0, -20), new("c3 laut.wav", 60, 0, -6)];

        List<SamplerZoneSettings> centered = SamplerZoneMapper.SpreadOverKeys(sources, ZoneFillMode.Centered);
        List<SamplerZoneSettings> up = SamplerZoneMapper.SpreadOverKeys(sources, ZoneFillMode.Up);
        List<SamplerZoneSettings> down = SamplerZoneMapper.SpreadOverKeys(sources, ZoneFillMode.Down);

        Assert.Equal([(0, 51), (52, 57), (58, 127), (58, 127)], centered.Select(zone => (zone.LowKey, zone.HighKey)));
        Assert.Equal([(0, 53), (54, 59), (60, 127), (60, 127)], up.Select(zone => (zone.LowKey, zone.HighKey)));
        Assert.Equal([(0, 48), (49, 54), (55, 127), (55, 127)], down.Select(zone => (zone.LowKey, zone.HighKey)));
        Assert.Equal(("c3 leise", 1, 63), (centered[2].Name, centered[2].LowVelocity, centered[2].HighVelocity));
        Assert.Equal(("c3 laut", 64, 127), (centered[3].Name, centered[3].LowVelocity, centered[3].HighVelocity));
        Assert.All(centered, zone => Assert.True(zone.RootKey >= zone.LowKey && zone.RootKey <= zone.HighKey));
    }

    [Fact]
    public void ZoneMapper_ReadsKeysAndVelocitiesFromNames_AndMapsChromaticallyOrOnOneKey()
    {
        Assert.Equal(((int?)49, (int?)100), SamplerZoneMapper.ParseFileName("Piano_C#3_v100"));
        Assert.Equal(((int?)60, (int?)112), SamplerZoneMapper.ParseFileName("Strings 60 ff"));
        Assert.Equal(((int?)25, (int?)null), SamplerZoneMapper.ParseFileName("Bass_Db1"));
        Assert.Equal(((int?)null, (int?)null), SamplerZoneMapper.ParseFileName("Kick hart"));

        List<SamplerZoneSettings> named = SamplerZoneMapper.FromFileNames(["Piano C3 v64.wav", "Piano C3 v127.wav", "Piano G3 v127.wav"], ZoneFillMode.Up);
        List<SamplerZoneSettings> chromatic = SamplerZoneMapper.Chromatic(["a.wav", "b.wav", "c.wav"], 36);
        List<SamplerZoneSettings> oneKey = SamplerZoneMapper.OnKey([new("laut.wav", 60, 0, -3), new("leise.wav", 60, 0, -18)], 50);

        Assert.Equal([(48, 1, 64), (48, 65, 127), (55, 1, 127)], named.Select(zone => (zone.RootKey, zone.LowVelocity, zone.HighVelocity)));
        Assert.Equal([36, 37, 38], chromatic.Select(zone => zone.RootKey));
        Assert.Equal([("leise", 50, 1, 63), ("laut", 50, 64, 127)], oneKey.Select(zone => (zone.Name, zone.RootKey, zone.LowVelocity, zone.HighVelocity)));
    }

    [Fact]
    public void FileAnalysis_AndSongAnalysis_FeedTheSamplerSettings()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-analysis-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "Ton.wav");
            using (WaveFileWriter writer = new(path, Rate, 1))
            {
                writer.WriteInterleavedSamples(Tone(261.63, 1.0, harmonics: 3));
            }

            ZoneSource source = SamplerZoneMapper.Analyze(path)!;
            SampleData song = new("Song", DrumPattern(92.0, 0.3, 12.0, melody: true), Rate);
            SamplerParameters parameters = new() { Mode = SamplerMode.Chops };
            SamplerSongAnalysis.ApplyTo(parameters.Song, SamplerSongAnalysis.Analyze(song));
            SamplerSongAnalysis.FindChops(parameters, song, ChopFindMode.Best, count: 12);

            Assert.Equal(60, source.RootKey);
            Assert.False(source.IsRootFromFile);
            Assert.InRange(parameters.Song.TempoBeatsPerMinute, 91.0, 93.0);
            Assert.True(parameters.Song.KeyRootPitchClass >= 0);
            Assert.Equal(12, parameters.Chops.Count);
            Assert.All(parameters.Chops, chop => Assert.True(chop.End > chop.Start));
        }
        finally
        {
            SamplerZoneBuilder.ClearCache();
            Directory.Delete(folder, recursive: true);
        }
    }

    private static float[] Tone(double frequency, double seconds, int harmonics)
    {
        float[] samples = new float[(int)(seconds * Rate)];
        for (int index = 0; index < samples.Length; index++)
        {
            double value = 0.0;
            for (int harmonic = 1; harmonic <= harmonics; harmonic++)
            {
                value += Math.Sin(2.0 * Math.PI * frequency * harmonic * index / Rate) / harmonic;
            }

            samples[index] = (float)(0.3 * value);
        }

        return samples;
    }

    private static float[] Decaying(float[] samples)
    {
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] *= (float)Math.Exp(-1.5 * index / Rate);
        }

        return samples;
    }

    private static float[] Progression(int[][] chords)
    {
        const double chordSeconds = 0.6;
        float[] samples = new float[(int)(((chords.Length * 3) + 1) * chordSeconds * Rate)];
        for (int repeat = 0; repeat < 3; repeat++)
        {
            for (int chordIndex = 0; chordIndex < chords.Length; chordIndex++)
            {
                int offset = (int)(((repeat * chords.Length) + chordIndex) * chordSeconds * Rate);
                foreach (int note in chords[chordIndex])
                {
                    double frequency = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
                    for (int index = 0; index < (int)(chordSeconds * Rate); index++)
                    {
                        double value = 0.0;
                        for (int harmonic = 1; harmonic <= 4; harmonic++)
                        {
                            value += Math.Sin(2.0 * Math.PI * frequency * harmonic * index / Rate) / (harmonic * harmonic);
                        }

                        samples[offset + index] += (float)(0.1 * value);
                    }
                }
            }
        }

        return samples;
    }

    // Bassdrum auf der Eins, Snare auf 2 und 4, Hi-Hat auf allen Achteln; dazu auf Wunsch eine wechselnde Melodie.
    private static float[] DrumPattern(double bpm, double firstDownbeat, double seconds, bool melody = false)
    {
        float[] samples = new float[(int)(seconds * Rate)];
        Random noise = new(3);
        double beat = 60.0 / bpm;
        for (int eighth = -8; ; eighth++)
        {
            double time = firstDownbeat + (eighth * beat / 2.0);
            if (time >= seconds)
            {
                break;
            }

            if (time < 0)
            {
                continue;
            }

            int start = (int)(time * Rate);
            int beatInBar = ((eighth / 2 % 4) + 4) % 4;
            bool onBeat = eighth % 2 == 0;
            for (int index = 0; index < (int)(0.15 * Rate) && start + index < samples.Length; index++)
            {
                double t = (double)index / Rate;
                double value = 0.08 * (noise.NextDouble() - 0.5) * Math.Exp(-t * 60.0);
                if (onBeat && beatInBar == 0)
                {
                    value += 0.8 * Math.Sin(2.0 * Math.PI * 55.0 * t) * Math.Exp(-t * 18.0);
                }
                else if (onBeat && beatInBar is 1 or 3)
                {
                    value += 0.4 * (noise.NextDouble() - 0.5) * Math.Exp(-t * 25.0);
                }

                samples[start + index] += (float)value;
            }
        }

        if (melody)
        {
            int[] notes = [69, 72, 76, 74, 71, 67, 64, 65];
            for (int bar = 0; firstDownbeat + (bar * 4 * beat) < seconds; bar++)
            {
                double frequency = 440.0 * Math.Pow(2.0, (notes[bar % notes.Length] - 69) / 12.0);
                int start = (int)((firstDownbeat + (bar * 4 * beat)) * Rate);
                for (int index = 0; index < (int)(4 * beat * Rate) && start + index < samples.Length; index++)
                {
                    samples[start + index] += (float)(0.12 * Math.Sin(2.0 * Math.PI * frequency * index / Rate));
                }
            }
        }

        return samples;
    }
}
