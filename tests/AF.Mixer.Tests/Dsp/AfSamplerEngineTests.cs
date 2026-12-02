using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

public sealed class AfSamplerEngineTests
{
    private const int Rate = 48_000;

    [Fact]
    public void Serializer_RoundTripsZonesChopsAndSong_AndClampsValues()
    {
        SamplerParameters parameters = new()
        {
            Mode = SamplerMode.Chops,
            Name = "Mein Klang",
            Volume = 3.0,
            Zones = [new SamplerZoneSettings { FilePath = "a.wav", LowKey = 50, HighKey = 40, RootKey = 55, LoopMode = SampleLoopMode.Sustain, LoopCrossfadeMilliseconds = 30, Trigger = SampleTrigger.Release, IsReverse = true }],
            Song = new SamplerSongSettings { FilePath = "song.mp3", TempoBeatsPerMinute = 92, KeyRootPitchClass = 9, IsMinor = true, StemsFolder = "stems", StemMask = 0b1110 },
            Chops = [new SamplerChopSettings { Start = 100, End = 50, StemMask = 0b0100, IsOneShot = true, TransposeSemitones = 99 }],
            KeyboardModeChop = 0,
        };

        string text = SamplerSerializer.Encode(parameters);
        SamplerParameters decoded = SamplerSerializer.TryDecode(text)!;

        Assert.True(text.StartsWith(SamplerSerializer.Prefix, StringComparison.Ordinal));
        Assert.NotNull(decoded);
        Assert.Equal(SamplerMode.Chops, decoded.Mode);
        Assert.Equal("Mein Klang", decoded.Name);
        Assert.Equal(1.0, decoded.Volume);
        Assert.Equal(50, decoded.Zones[0].HighKey);
        Assert.Equal(SampleTrigger.Release, decoded.Zones[0].Trigger);
        Assert.True(decoded.Zones[0].IsReverse);
        Assert.Equal(9, decoded.Song.KeyRootPitchClass);
        Assert.Equal(0b1110, decoded.Song.StemMask);
        Assert.Equal(101, decoded.Chops[0].End);
        Assert.Equal(24.0, decoded.Chops[0].TransposeSemitones);
        Assert.Equal(0, decoded.KeyboardModeChop);
        Assert.Null(SamplerSerializer.TryDecode("afsampler1:{kaputt"));
        Assert.Null(SamplerSerializer.TryDecode("afpads1:{}"));
    }

    [Fact]
    public void OldSamplerTrack_LoadsItsFileUnchanged_AndCatalogCallsItAfSampler()
    {
        using TemporaryFolder folder = new();
        string path = folder.WriteWave("Glocke.wav", Sine(440.0, 1.0, 0.5));
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Sampler, SoundFilePath = path };

        InstrumentCreationResult result = InstrumentFactory.Create(track);
        float[] rendered = Render(result.Instrument, 69, 1.0f, 0.5, 0.6);

        Assert.True(result.Instrument is Sampler);
        Assert.Null(result.LoadProblem);
        Assert.True(Rms(rendered, 0.1, 0.4) > 0.05);
        Assert.Equal("AF Sampler", InstrumentCatalog.Info(InstrumentKind.Sampler).Name.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("Glocke", InstrumentCatalog.SamplerSoundName(track, CultureInfo.InvariantCulture));
        Assert.Equal("no-file", InstrumentFactory.Create(new TrackDefinition { InstrumentKind = InstrumentKind.Sampler }).LoadProblem);
    }

    [Fact]
    public void OwnZone_SpreadOverKeys_PlaysWithMatchingPitch_AndStaysSilentOutside()
    {
        using TemporaryFolder folder = new();
        string path = folder.WriteWave("A4.wav", Sine(440.0, 1.0, 0.5));
        SamplerParameters parameters = new() { Zones = [new SamplerZoneSettings { FilePath = path, LowKey = 60, HighKey = 84, RootKey = 69 }] };
        TrackDefinition track = TrackFor(parameters);

        float[] octaveUp = Render(InstrumentFactory.Create(track).Instrument, 81, 1.0f, 0.4, 0.45);
        float[] outside = Render(InstrumentFactory.Create(track).Instrument, 90, 1.0f, 0.4, 0.45);

        Assert.True(Goertzel(octaveUp, 0.05, 0.35, 880.0) > Goertzel(octaveUp, 0.05, 0.35, 440.0) * 20.0);
        Assert.True(Rms(outside, 0.05, 0.35) < 1e-6);
    }

    [Fact]
    public void VelocityLayers_PickTheSampleByVelocity()
    {
        using TemporaryFolder folder = new();
        string soft = folder.WriteWave("leise.wav", Sine(440.0, 1.0, 0.5));
        string hard = folder.WriteWave("laut.wav", Sine(660.0, 1.0, 0.5));
        SamplerParameters parameters = new()
        {
            Zones =
            [
                new SamplerZoneSettings { FilePath = soft, LowKey = 69, HighKey = 69, RootKey = 69, LowVelocity = 1, HighVelocity = 60 },
                new SamplerZoneSettings { FilePath = hard, LowKey = 69, HighKey = 69, RootKey = 69, LowVelocity = 61, HighVelocity = 127 },
            ],
        };

        float[] softNote = Render(InstrumentFactory.Create(TrackFor(parameters)).Instrument, 69, 0.3f, 0.4, 0.45);
        float[] hardNote = Render(InstrumentFactory.Create(TrackFor(parameters)).Instrument, 69, 0.9f, 0.4, 0.45);

        Assert.True(Goertzel(softNote, 0.05, 0.35, 440.0) > Goertzel(softNote, 0.05, 0.35, 660.0) * 20.0);
        Assert.True(Goertzel(hardNote, 0.05, 0.35, 660.0) > Goertzel(hardNote, 0.05, 0.35, 440.0) * 20.0);
    }

    [Fact]
    public void ReleaseZone_SoundsOnlyAfterTheKeyIsLetGo()
    {
        SampleZone attack = new() { Sample = Data(Sine(440.0, 2.0, 0.5)), RootKey = 69, ReleaseSeconds = 0.02 };
        SampleZone release = new() { Sample = Data(Sine(1_500.0, 0.3, 0.5)), RootKey = 69, Trigger = SampleTrigger.Release, LoopMode = SampleLoopMode.OneShot, ReleaseSeconds = 0.02 };
        attack.ClampPositions();
        release.ClampPositions();

        float[] rendered = Render(new Sampler([attack, release]), 69, 1.0f, 0.5, 0.8);

        Assert.True(Goertzel(rendered, 0.1, 0.45, 1_500.0) < Goertzel(rendered, 0.1, 0.45, 440.0) * 0.01);
        Assert.True(Goertzel(rendered, 0.55, 0.75, 1_500.0) > 0.05);
    }

    [Fact]
    public void LoopCrossfade_RemovesTheJumpAtTheLoopPoint()
    {
        // 441 Hz mit einer Schleife, deren Länge kein Vielfaches der Periode ist: ohne Überblendung ein Sprung.
        float[] tone = Sine(441.0, 1.0, 0.5);
        double JumpWith(long crossfadeLength)
        {
            SampleZone zone = new() { Sample = Data(tone), RootKey = 69, LoopMode = SampleLoopMode.Continuous, LoopStartIndex = 20_000, LoopEndIndex = 20_000 + 4_844, LoopCrossfadeLength = crossfadeLength };
            zone.ClampPositions();
            float[] rendered = Render(new Sampler([zone]), 69, 1.0f, 1.5, 1.5);
            double largest = 0.0;
            for (int index = (int)(0.6 * Rate); index < rendered.Length - 1; index++)
            {
                largest = Math.Max(largest, Math.Abs(rendered[index + 1] - rendered[index]));
            }

            return largest;
        }

        double hard = JumpWith(0);
        double smooth = JumpWith(960);

        Assert.True(hard > 0.1, $"Sprung ohne Überblendung {hard}");
        Assert.True(smooth < hard * 0.4, $"mit Überblendung {smooth}, ohne {hard}");
    }

    [Fact]
    public void ReverseZone_PlaysTheSampleBackwards()
    {
        using TemporaryFolder folder = new();
        float[] decaying = Sine(440.0, 1.0, 0.8);
        for (int index = 0; index < decaying.Length; index++)
        {
            decaying[index] *= (float)Math.Exp(-5.0 * index / Rate);
        }

        string path = folder.WriteWave("Abklang.wav", decaying);
        SamplerParameters parameters = new() { Zones = [new SamplerZoneSettings { FilePath = path, LowKey = 69, HighKey = 69, RootKey = 69, IsReverse = true }] };

        float[] rendered = Render(InstrumentFactory.Create(TrackFor(parameters)).Instrument, 69, 1.0f, 1.2, 1.2);

        Assert.True(Rms(rendered, 0.8, 0.95) > Rms(rendered, 0.05, 0.2) * 5.0);
    }

    [Fact]
    public void Chops_PlayTheirStemsOnTheirKeys()
    {
        using TemporaryFolder folder = new();
        (string songPath, string stemsFolder) = WriteSongWithStems(folder);
        SamplerParameters parameters = new()
        {
            Mode = SamplerMode.Chops,
            Song = new SamplerSongSettings { FilePath = songPath, StemsFolder = stemsFolder },
            Chops =
            [
                new SamplerChopSettings { Start = 0, End = Rate },
                new SamplerChopSettings { Start = 0, End = Rate, StemMask = SamplerStems.Bit(SamplerStem.Bass) },
            ],
        };

        InstrumentCreationResult result = InstrumentFactory.Create(TrackFor(parameters));
        float[] whole = Render(result.Instrument, 24, 1.0f, 0.5, 0.5);
        float[] bassOnly = Render(InstrumentFactory.Create(TrackFor(parameters)).Instrument, 25, 1.0f, 0.5, 0.5);

        Assert.Null(result.LoadProblem);
        Assert.True(Goertzel(whole, 0.05, 0.45, 1_000.0) > 0.05);
        Assert.True(Goertzel(whole, 0.05, 0.45, 110.0) > 0.05);
        Assert.True(Goertzel(bassOnly, 0.05, 0.45, 110.0) > 0.05);
        Assert.True(Goertzel(bassOnly, 0.05, 0.45, 1_000.0) < Goertzel(bassOnly, 0.05, 0.45, 110.0) * 0.01);
    }

    [Fact]
    public void Chops_SongStemSwitch_MutesAStemInEveryChop_AndKeyboardModePlaysChromatically()
    {
        using TemporaryFolder folder = new();
        (string songPath, string stemsFolder) = WriteSongWithStems(folder);
        SamplerParameters parameters = new()
        {
            Mode = SamplerMode.Chops,
            Song = new SamplerSongSettings { FilePath = songPath, StemsFolder = stemsFolder, StemMask = SamplerStems.AllStems & ~SamplerStems.Bit(SamplerStem.Vocals) },
            Chops = [new SamplerChopSettings { Start = 0, End = Rate, StemMask = SamplerStems.Bit(SamplerStem.Vocals) | SamplerStems.Bit(SamplerStem.Bass) }],
            KeyboardModeChop = 0,
            KeyboardModeRootNote = 60,
        };

        float[] chop = Render(InstrumentFactory.Create(TrackFor(parameters)).Instrument, 24, 1.0f, 0.5, 0.5);
        float[] octaveUp = Render(InstrumentFactory.Create(TrackFor(parameters)).Instrument, 72, 1.0f, 0.4, 0.4);

        Assert.True(Goertzel(chop, 0.05, 0.45, 1_000.0) < Goertzel(chop, 0.05, 0.45, 110.0) * 0.01);
        Assert.True(Goertzel(octaveUp, 0.05, 0.2, 220.0) > Goertzel(octaveUp, 0.05, 0.2, 110.0) * 10.0);
    }

    [Fact]
    public void MissingFilesAndStems_AreReported_AndTheSongStillPlays()
    {
        using TemporaryFolder folder = new();
        (string songPath, _) = WriteSongWithStems(folder);
        SamplerParameters zonesMissing = new() { Zones = [new SamplerZoneSettings { FilePath = Path.Combine(folder.Path, "fehlt.wav") }] };
        SamplerParameters stemsMissing = new()
        {
            Mode = SamplerMode.Chops,
            Song = new SamplerSongSettings { FilePath = songPath, StemsFolder = Path.Combine(folder.Path, "nicht-da") },
            Chops = [new SamplerChopSettings { Start = 0, End = Rate, StemMask = SamplerStems.Bit(SamplerStem.Bass) }],
        };

        InstrumentCreationResult withoutStems = InstrumentFactory.Create(TrackFor(stemsMissing));
        float[] rendered = Render(withoutStems.Instrument, 24, 1.0f, 0.4, 0.4);

        Assert.Equal("missing:1", InstrumentFactory.Create(TrackFor(zonesMissing)).LoadProblem);
        Assert.Equal("stems-missing", withoutStems.LoadProblem);
        Assert.True(Goertzel(rendered, 0.05, 0.35, 1_000.0) > 0.05);
    }

    [Fact]
    public void MonoMode_PlaysOneChopAtATime()
    {
        using TemporaryFolder folder = new();
        (string songPath, _) = WriteSongWithStems(folder);
        SamplerParameters parameters = new()
        {
            Mode = SamplerMode.Chops,
            IsMonophonic = true,
            Song = new SamplerSongSettings { FilePath = songPath },
            Chops = [new SamplerChopSettings { Start = 0, End = Rate, IsOneShot = true }, new SamplerChopSettings { Start = Rate / 2, End = Rate, IsOneShot = true }],
        };
        Sampler sampler = (Sampler)InstrumentFactory.Create(TrackFor(parameters)).Instrument;
        sampler.Prepare(Rate, 256);
        float[] left = new float[256];
        float[] right = new float[256];

        sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 24, 1.0f));
        sampler.Render(left, right);
        sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 25, 1.0f));
        sampler.Render(left, right);

        Assert.Equal(1, sampler.ActiveVoiceCount);
    }

    [Fact]
    public void SfzReader_ReadsReleaseZonesCurvesCrossfadesAndFilterTypes()
    {
        const string sfz = "<group> fil_type=hpf_2p cutoff=500\n"
            + "<region> sample=a.wav key=60 amp_velcurve_64=0.25 xfin_lovel=10 xfin_hivel=40 loop_mode=loop_continuous loop_start=1000 loop_end=20000 loop_crossfade=0.01\n"
            + "<region> sample=a.wav key=60 trigger=release\n";
        SampleData Load(string path) => Data(Sine(440.0, 0.5, 0.5));

        SfzInstrument instrument = SfzReader.Parse(sfz, "/tmp", "Test", Load);
        SampleZone first = instrument.Zones[0];
        SampleZone second = instrument.Zones[1];

        Assert.Equal(2, instrument.Zones.Count);
        Assert.Equal(SampleFilterType.HighPass, first.FilterType);
        Assert.Equal(SampleTrigger.Attack, first.Trigger);
        Assert.Equal(SampleTrigger.Release, second.Trigger);
        Assert.Equal(480, first.LoopCrossfadeLength);
        Assert.NotNull(first.VelocityCurve);
        float[] curve = first.VelocityCurve!;
        Assert.Equal(0.25f, curve[64], 3);
        Assert.Equal(0.0, first.VelocityGain(10, 10 / 127f), 3);
        Assert.Equal(1.0, first.VelocityGain(127, 1.0f), 3);
        Assert.True(first.VelocityGain(25, 25 / 127f) < curve[25]);
    }

    [Fact]
    public void SfzExport_WritesAnInstrumentThatReadsBackWithTheSameMap()
    {
        using TemporaryFolder folder = new();
        string low = folder.WriteWave("C3.wav", Sine(261.63, 0.5, 0.5));
        string high = folder.WriteWave("C4.wav", Sine(523.25, 0.5, 0.5));
        SamplerParameters parameters = new()
        {
            Zones =
            [
                new SamplerZoneSettings { FilePath = low, LowKey = 36, HighKey = 54, RootKey = 48, LoopMode = SampleLoopMode.Sustain, LoopStart = 1_000, LoopEnd = 20_000, LoopCrossfadeMilliseconds = 10 },
                new SamplerZoneSettings { FilePath = high, LowKey = 55, HighKey = 72, RootKey = 60, LowVelocity = 40, Trigger = SampleTrigger.Release },
            ],
        };
        string target = Path.Combine(folder.Path, "Export");
        Directory.CreateDirectory(target);

        string sfzPath = SamplerExporter.ExportSfz(parameters, target, "Mein Klavier");
        SfzInstrument read = SfzReader.Read(sfzPath);

        Assert.True(File.Exists(sfzPath));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(target, "Mein Klavier samples"), "*.wav").Length);
        Assert.Equal(2, read.Zones.Count);
        Assert.Equal((36, 54, 48.0), (read.Zones[0].LowKey, read.Zones[0].HighKey, read.Zones[0].RootKey));
        Assert.Equal(SampleLoopMode.Sustain, read.Zones[0].LoopMode);
        Assert.Equal(1_000, read.Zones[0].LoopStartIndex);
        Assert.Equal(20_000, read.Zones[0].LoopEndIndex);
        Assert.Equal(480, read.Zones[0].LoopCrossfadeLength);
        Assert.Equal((55, 72, 60.0, 40), (read.Zones[1].LowKey, read.Zones[1].HighKey, read.Zones[1].RootKey, read.Zones[1].LowVelocity));
        Assert.Equal(SampleTrigger.Release, read.Zones[1].Trigger);
    }

    [Fact]
    public void VolumeMacro_ChangesTheSamplerVolume()
    {
        SamplerParameters parameters = new() { Volume = 0.8 };
        TrackDefinition track = TrackFor(parameters);
        track.InstrumentMacros = new Dictionary<string, double> { ["volume"] = 40.0 };

        SamplerParameters applied = (SamplerParameters)InstrumentFactory.CreateParameters(track);

        Assert.Equal(0.4, applied.Volume, 6);
    }

    private static TrackDefinition TrackFor(SamplerParameters parameters)
        => new() { InstrumentKind = InstrumentKind.Sampler, InstrumentData = SamplerSerializer.Encode(parameters) };

    // Song aus vier Stems: Gesang 1000 Hz, Melodie 660 Hz, Bass 110 Hz, Drums 2500 Hz.
    private static (string SongPath, string StemsFolder) WriteSongWithStems(TemporaryFolder folder)
    {
        float[][] stems = [Sine(1_000.0, 1.0, 0.15), Sine(660.0, 1.0, 0.15), Sine(110.0, 1.0, 0.15), Sine(2_500.0, 1.0, 0.15)];
        string stemsFolder = Path.Combine(folder.Path, "Stems");
        Directory.CreateDirectory(stemsFolder);
        float[] mix = new float[stems[0].Length];
        for (int stemIndex = 0; stemIndex < 4; stemIndex++)
        {
            folder.WriteWave(Path.Combine("Stems", SamplerStems.FileStem((SamplerStem)stemIndex) + ".wav"), stems[stemIndex]);
            for (int index = 0; index < mix.Length; index++)
            {
                mix[index] += stems[stemIndex][index];
            }
        }

        return (folder.WriteWave("Song.wav", mix), stemsFolder);
    }

    private static SampleData Data(float[] samples) => new("Test", samples, Rate);

    private static float[] Sine(double frequency, double seconds, double amplitude)
    {
        float[] samples = new float[(int)(seconds * Rate)];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (float)(amplitude * Math.Sin(2.0 * Math.PI * frequency * index / Rate));
        }

        return samples;
    }

    private static float[] Render(IInstrument instrument, int note, float velocity, double holdSeconds, double totalSeconds)
    {
        instrument.Prepare(Rate, 256);
        int total = (int)(totalSeconds * Rate);
        int releaseFrame = (int)(holdSeconds * Rate);
        float[] left = new float[total];
        float[] right = new float[total];
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, velocity));
        bool isReleased = false;
        for (int position = 0; position < total; position += 256)
        {
            if (!isReleased && position >= releaseFrame)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
                isReleased = true;
            }

            int count = Math.Min(256, total - position);
            instrument.Render(left.AsSpan(position, count), right.AsSpan(position, count));
        }

        return left;
    }

    private static double Rms(float[] samples, double fromSeconds, double toSeconds)
    {
        int from = (int)(fromSeconds * Rate), to = Math.Min(samples.Length, (int)(toSeconds * Rate));
        double sum = 0.0;
        for (int index = from; index < to; index++)
        {
            sum += samples[index] * samples[index];
        }

        return Math.Sqrt(sum / Math.Max(1, to - from));
    }

    private static double Goertzel(float[] samples, double fromSeconds, double toSeconds, double frequency)
    {
        int from = (int)(fromSeconds * Rate), to = Math.Min(samples.Length, (int)(toSeconds * Rate));
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequency / Rate);
        double previous = 0.0, beforePrevious = 0.0;
        for (int index = from; index < to; index++)
        {
            double current = samples[index] + (coefficient * previous) - beforePrevious;
            beforePrevious = previous;
            previous = current;
        }

        double power = (previous * previous) + (beforePrevious * beforePrevious) - (coefficient * previous * beforePrevious);
        return Math.Sqrt(Math.Max(0.0, power)) / Math.Max(1, to - from) * 2.0;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-sampler-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string WriteWave(string name, float[] samples)
        {
            string path = System.IO.Path.Combine(Path, name);
            using WaveFileWriter writer = new(path, Rate, 1);
            writer.WriteInterleavedSamples(samples);
            return path;
        }

        public void Dispose()
        {
            SamplerZoneBuilder.ClearCache();
            SampleLibraryCache.Clear();
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
