using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Export: AIFF, FLAC, Bereiche, Stems, Normalisierung und (wo ffmpeg installiert ist) MP3/Ogg/Opus.</summary>
public sealed class AudioExportTests : IDisposable
{
    private const int SampleRate = 48_000;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-export-test-" + Guid.NewGuid().ToString("N"));

    public AudioExportTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void Flac_DecodesBitExact(int bits)
    {
        float[] interleaved = TestSignal(10_000 + 123);
        string path = Path.Combine(_folder, "test.flac");
        using (FlacFileWriter writer = new(path, SampleRate, bits, new Dictionary<string, string> { ["TITLE"] = "Prüfung", ["ARTIST"] = "AF" }))
        {
            writer.WriteInterleavedSamples(interleaved.AsSpan(0, 5000));
            writer.WriteInterleavedSamples(interleaved.AsSpan(5000));
        }

        PcmQuantizer quantizer = new(bits);
        int[] expected = [.. interleaved.Select(quantizer.Quantize)];
        FlacTestDecoder.Result decoded = FlacTestDecoder.Decode(File.ReadAllBytes(path));

        Assert.Equal(SampleRate, decoded.SampleRate);
        Assert.Equal(bits, decoded.BitsPerSample);
        Assert.Equal(interleaved.Length / 2, decoded.TotalFrames);
        Assert.Equal(expected, decoded.Samples);
        Assert.Contains("TITLE=Prüfung", decoded.Comments);
        Assert.Contains("ARTIST=AF", decoded.Comments);
        Assert.True(new FileInfo(path).Length < interleaved.Length * (bits / 8), "FLAC should compress the test tone");
    }

    [Fact]
    public void Flac_HandlesSilenceAndFullScale()
    {
        float[] interleaved = new float[2 * 9000];
        for (int frame = 4096; frame < 9000; frame++)
        {
            interleaved[frame * 2] = frame % 2 == 0 ? 1f : -1f;
            interleaved[(frame * 2) + 1] = frame % 3 == 0 ? 1f : -1f;
        }

        string path = Path.Combine(_folder, "edge.flac");
        using (FlacFileWriter writer = new(path, 44_100, 24))
        {
            writer.WriteInterleavedSamples(interleaved);
        }

        PcmQuantizer quantizer = new(24);
        FlacTestDecoder.Result decoded = FlacTestDecoder.Decode(File.ReadAllBytes(path));
        Assert.Equal([.. interleaved.Select(quantizer.Quantize)], decoded.Samples);
        Assert.Equal(44_100, decoded.SampleRate);
    }

    [Fact]
    public void Flac_IsReadableByFfmpeg()
    {
        if (FindFfmpeg() is not string ffmpeg)
        {
            return;
        }

        float[] interleaved = TestSignal(30_000);
        string path = Path.Combine(_folder, "ffmpeg.flac");
        using (FlacFileWriter writer = new(path, SampleRate, 16))
        {
            writer.WriteInterleavedSamples(interleaved);
        }

        PcmQuantizer quantizer = new(16);
        short[] decoded = DecodeWithFfmpeg<short>(ffmpeg, path, "s16le", bytes => [.. Enumerable.Range(0, bytes.Length / 2).Select(index => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(index * 2)))]);
        Assert.Equal(interleaved.Select(sample => (short)quantizer.Quantize(sample)), decoded);
    }

    [Fact]
    public void Aiff_WritesBigEndianSamplesAndHeader()
    {
        string path = Path.Combine(_folder, "test.aiff");
        using (AiffFileWriter writer = new(path, 44_100, 24))
        {
            writer.WriteInterleavedSamples([0.5f, -0.5f, 0.25f, 0f]);
        }

        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal("FORM", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("AIFF", Encoding.ASCII.GetString(bytes, 8, 4));
        Assert.Equal((uint)(bytes.Length - 8), BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(4)));
        Assert.Equal(2, BinaryPrimitives.ReadInt16BigEndian(bytes.AsSpan(20)));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(22)));
        Assert.Equal(24, BinaryPrimitives.ReadInt16BigEndian(bytes.AsSpan(26)));
        Assert.Equal(AiffFileWriter.EncodeExtended(44_100), bytes.AsSpan(28, 10).ToArray());
        Assert.Equal([0x40, 0x0E, 0xAC, 0x44, 0, 0, 0, 0, 0, 0], AiffFileWriter.EncodeExtended(44_100));
        int firstSample = (bytes[54] << 16) | (bytes[55] << 8) | bytes[56];
        Assert.Equal((int)Math.Round(0.5 * 8_388_607.0), firstSample);
    }

    [Fact]
    public void Aiff_IsReadableByFfmpeg()
    {
        if (FindFfmpeg() is not string ffmpeg)
        {
            return;
        }

        float[] interleaved = TestSignal(4000);
        string path = Path.Combine(_folder, "ffmpeg.aiff");
        using (AiffFileWriter writer = new(path, SampleRate, 16))
        {
            writer.WriteInterleavedSamples(interleaved);
        }

        PcmQuantizer quantizer = new(16);
        short[] decoded = DecodeWithFfmpeg<short>(ffmpeg, path, "s16le", bytes => [.. Enumerable.Range(0, bytes.Length / 2).Select(index => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(index * 2)))]);
        Assert.Equal(interleaved.Select(sample => (short)quantizer.Quantize(sample)), decoded);
    }

    [Fact]
    public void Export_RangeHasTheLengthOfTheRange()
    {
        ProjectDocument project = CreateProject();
        AudioExportOptions options = new() { StartBeat = 4.0, EndBeat = 8.0, TailSeconds = 0.5, SampleFormat = WaveSampleFormat.Pcm16 };

        AudioExportResult result = ProjectExporter.Export(project, _folder, "Bereich", options, workerThreadCount: 0);

        ExportedAudioFile file = Assert.Single(result.Files);
        Assert.Equal(Path.Combine(_folder, "Bereich.wav"), file.FilePath);

        // 4 Schläge bei 120 BPM = 2 s + 0,5 s Ausklang.
        Assert.InRange(file.Duration.TotalSeconds, 2.49, 2.52);
        long dataBytes = new FileInfo(file.FilePath).Length - 44;
        Assert.InRange(dataBytes / 4.0 / SampleRate, 2.49, 2.52);
    }

    [Fact]
    public void Export_NormalizesToTheTarget()
    {
        ProjectDocument project = CreateProject();
        LoudnessTarget target = LoudnessTarget.Find("spotify")!;
        AudioExportOptions options = new() { Format = AudioExportFormat.Flac, EndBeat = 16.0, TailSeconds = 0.5, Normalization = target };

        ExportedAudioFile file = Assert.Single(ProjectExporter.Export(project, _folder, "Laut", options, workerThreadCount: 0).Files);

        Assert.InRange(file.IntegratedLufs, -14.6, -13.4);
        Assert.True(file.TruePeakDecibels <= -0.95, $"true peak {file.TruePeakDecibels:F2} dBTP");
        Assert.NotEqual(0.0, file.GainDecibels);
        Assert.True(File.Exists(file.FilePath));
    }

    [Fact]
    public void Export_StemsSoloEachTrackAndAreNotNormalized()
    {
        ProjectDocument project = CreateProject();
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Bass/Synth",
            PresetIdentifier = "classic-lead",
            Clips = [new MidiClipDefinition { StartBeat = 0, LengthBeats = 8, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 4, NoteNumber = 40, Velocity = 0.9 }] }],
        });
        project.Tracks.Add(new TrackDefinition { Name = "Leer" });
        AudioExportOptions options = new()
        {
            Format = AudioExportFormat.Aiff,
            EndBeat = 8.0,
            TailSeconds = 0.2,
            ExportStems = true,
            Normalization = LoudnessTarget.Find("apple-music"),
        };

        AudioExportResult result = ProjectExporter.Export(project, _folder, "Song", options, workerThreadCount: 0);

        Assert.Equal(["", "Lead", "Bass/Synth"], result.Files.Select(file => file.TrackName));
        Assert.Equal(Path.Combine(_folder, "Song - Bass_Synth.aiff"), result.Files[2].FilePath);
        Assert.All(result.Files.Skip(1), file => Assert.Equal(0.0, file.GainDecibels));
        Assert.All(result.Files, file => Assert.True(File.Exists(file.FilePath)));
        Assert.False(project.Tracks.Any(track => track.IsSoloed));
    }

    [Fact]
    public void Export_CompressedFormatWithoutEncoder_IsRejected()
    {
        AudioExportOptions options = new() { Format = AudioExportFormat.Mp3 };

        Assert.Throws<NotSupportedException>(() => ProjectExporter.Export(CreateProject(), _folder, "x", options));
    }

    [Theory]
    [InlineData(AudioExportFormat.Mp3)]
    [InlineData(AudioExportFormat.OggVorbis)]
    [InlineData(AudioExportFormat.Opus)]
    public void Export_CompressedFormatsWithFfmpeg(AudioExportFormat format)
    {
        if (FindFfmpeg() is not string ffmpeg)
        {
            return;
        }

        FfmpegAudioEncoder encoder = new(ffmpeg);
        if (!encoder.CanEncode(format))
        {
            return;
        }

        AudioExportOptions options = new() { Format = format, EndBeat = 4.0, TailSeconds = 0.2, BitrateKilobitsPerSecond = 160, Title = "Morgenlicht", Artist = "AF" };
        ExportedAudioFile file = Assert.Single(ProjectExporter.Export(CreateProject(), _folder, "Komprimiert", options, encoder, workerThreadCount: 0).Files);

        Assert.True(file.FilePath.EndsWith(options.FileExtension, StringComparison.Ordinal));
        Assert.True(new FileInfo(file.FilePath).Length > 1000);
        float[] decoded = DecodeWithFfmpeg<float>(ffmpeg, file.FilePath, "f32le", bytes => [.. Enumerable.Range(0, bytes.Length / 4).Select(index => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(index * 4)))]);
        Assert.InRange(decoded.Length / 2.0 / SampleRate, 2.0, 2.4);
        Assert.Contains(decoded, sample => Math.Abs(sample) > 0.01f);
    }

    [Fact]
    public void FfmpegEncoder_FindsConfiguredPathOrNothing()
    {
        string? found = FfmpegAudioEncoder.FindExecutable(Path.Combine(_folder, "missing"));
        Assert.True(found is null || !found.StartsWith(_folder, StringComparison.Ordinal));
        string fake = Path.Combine(_folder, OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
        File.WriteAllText(fake, string.Empty);
        Assert.Equal(fake, FfmpegAudioEncoder.FindExecutable(_folder));
        Assert.Equal(fake, FfmpegAudioEncoder.FindExecutable("\"" + fake + "\""));
    }

    [Fact]
    public void LoudnessTargets_AreKnown()
    {
        Assert.Equal(-14.0, LoudnessTarget.Find("spotify")!.IntegratedLufs);
        Assert.Equal(-16.0, LoudnessTarget.Find("Apple-Music")!.IntegratedLufs);
        Assert.Equal(-2.0, LoudnessTarget.Find("amazon-music")!.TruePeakDecibels);
        Assert.Equal(-23.0, LoudnessTarget.Find("broadcast")!.IntegratedLufs);
        Assert.Null(LoudnessTarget.Find("unknown"));
    }

    internal static string? FindFfmpeg() => FfmpegAudioEncoder.FindExecutable(null);

    private static T[] DecodeWithFfmpeg<T>(string ffmpeg, string path, string format, Func<byte[], T[]> convert)
    {
        ProcessStartInfo startInfo = new(ffmpeg) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in new[] { "-hide_banner", "-loglevel", "error", "-i", path, "-f", format, "-ac", "2", "-ar", SampleRate.ToString(System.Globalization.CultureInfo.InvariantCulture), "-" })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)!;
        using MemoryStream output = new();
        Task errorTask = process.StandardError.ReadToEndAsync();
        process.StandardOutput.BaseStream.CopyTo(output);
        process.WaitForExit();
        errorTask.Wait();
        Assert.Equal(0, process.ExitCode);
        return convert(output.ToArray());
    }

    private static float[] TestSignal(int frames)
    {
        float[] interleaved = new float[frames * 2];
        Random random = new(42);
        for (int frame = 0; frame < frames; frame++)
        {
            double time = frame / (double)SampleRate;
            interleaved[frame * 2] = (float)((0.6 * Math.Sin(2 * Math.PI * 440 * time)) + (0.05 * ((random.NextDouble() * 2) - 1)));
            interleaved[(frame * 2) + 1] = (float)((0.5 * Math.Sin(2 * Math.PI * 660 * time)) + (0.3 * Math.Sin(2 * Math.PI * 440 * time)));
        }

        return interleaved;
    }

    private static ProjectDocument CreateProject()
    {
        ProjectDocument project = new() { Name = "Export", TempoBeatsPerMinute = 120.0 };
        TrackDefinition track = new() { Name = "Lead", PresetIdentifier = "classic-lead" };
        track.Clips.Add(new MidiClipDefinition
        {
            StartBeat = 0.0,
            LengthBeats = 16.0,
            Notes = [.. Enumerable.Range(0, 16).Select(beat => new NoteDefinition { StartBeat = beat, LengthBeats = 0.8, NoteNumber = 60 + (beat % 5), Velocity = 0.8 })],
        });
        project.Tracks.Add(track);
        return project;
    }
}
