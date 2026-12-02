using System.Net;
using System.Security.Cryptography;
using System.Text;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Stems;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class StemSeparationTests
{
    [Fact]
    public void Separator_ReassemblesAllSegments_WithoutGainBumps()
    {
        // 20 s bei 44,1 kHz: vier Abschnitte mit Überlappung, Länge kein Vielfaches.
        AudioSource song = Tone(44_100, 20.3);
        LinearModel model = new();

        StemSet stems = StemSeparator.Separate(song, model);

        Assert.Equal(song.FrameCount, stems.Drums.FrameCount);
        Assert.True(model.Calls >= 3);
        double[] shares = [0.1, 0.2, 0.3, 0.4];
        AudioSource[] outputs = [stems.Drums, stems.Bass, stems.Other, stems.Vocals];
        for (int stem = 0; stem < 4; stem++)
        {
            double error = 0.0;
            for (int frame = 0; frame < song.FrameCount; frame += 7)
            {
                error = Math.Max(error, Math.Abs(outputs[stem].Left[frame] - (shares[stem] * song.Left[frame])));
                error = Math.Max(error, Math.Abs(outputs[stem].Right[frame] - (shares[stem] * song.Right[frame])));
            }

            Assert.True(error < 1e-4, $"Stem {stem}: Abweichung {error}");
        }
    }

    [Fact]
    public void Separator_ReturnsStemsInTheSongsSampleRate_AndReportsProgress()
    {
        AudioSource song = Tone(48_000, 9.0);
        List<StemProgress> steps = [];

        StemSet stems = StemSeparator.Separate(song, new LinearModel(), new SynchronousProgress<StemProgress>(steps.Add));

        Assert.Equal(48_000.0, stems.SampleRate);
        Assert.Equal(song.FrameCount, stems.Vocals.FrameCount);
        Assert.Equal(steps.Select(step => step.Segment), Enumerable.Range(1, steps.Count));
        Assert.Equal(1.0, steps[^1].Fraction);
        Assert.True(steps.Zip(steps.Skip(1)).All(pair => pair.Second.ReadyFrames >= pair.First.ReadyFrames));
        double error = 0.0;
        for (int frame = 2_000; frame < song.FrameCount - 2_000; frame += 11)
        {
            double sum = stems.Drums.Left[frame] + stems.Bass.Left[frame] + stems.Other.Left[frame] + stems.Vocals.Left[frame];
            error = Math.Max(error, Math.Abs(sum - song.Left[frame]));
        }

        Assert.True(error < 0.01, $"Summe weicht um {error} ab");
    }

    [Fact]
    public void InProcessBackend_WritesFinalStems_ThatTheSamplerPlays_AndCancelLeavesNoParts()
    {
        using TemporaryFolder folder = new();
        string songPath = folder.WriteStereo("Song.wav", Tone(44_100, 9.0));
        string stemsFolder = StemFiles.FolderFor(songPath, StemStorageLocation.ProjectFolder, folder.Path);
        InProcessStemBackend backend = new(() => new LinearModel());

        backend.RunAsync(songPath, stemsFolder, null, CancellationToken.None).GetAwaiter().GetResult();

        Assert.True(StemFiles.HasFinalStems(stemsFolder));
        Assert.False(File.Exists(Path.Combine(stemsFolder, SamplerStems.ProgressFileName)));
        SampleData songData = SamplerZoneBuilder.LoadFile(songPath)!;
        SampleData[] stems = SamplerZoneBuilder.LoadStems(new SamplerSongSettings { FilePath = songPath, StemsFolder = stemsFolder }, songData)!;
        Assert.Equal(4, stems.Length);
        Assert.Equal(0.4, stems[(int)SamplerStem.Vocals].Samples[10_000] / songData.Samples[10_000], 3);

        string cancelled = Path.Combine(folder.Path, "Abbruch");
        using CancellationTokenSource source = new();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => InProcessStemBackend.SeparateToFolder(AudioSourceCache.Shared.Load(songPath), new LinearModel(), cancelled, null, source.Token));
        Assert.False(File.Exists(SamplerStems.PartialPath(cancelled, SamplerStem.Bass)));
        Assert.False(StemFiles.HasFinalStems(cancelled));
    }

    [Fact]
    public void PartialStems_PlayInTheFinishedPart_AndTheSongElsewhere()
    {
        using TemporaryFolder folder = new();
        AudioSource song = Tone(44_100, 4.0);
        string songPath = folder.WriteStereo("Song.wav", song);
        string stemsFolder = Path.Combine(folder.Path, "Stems");
        int half = song.FrameCount / 2;
        StemFiles.BeginPartial(stemsFolder, song.FrameCount);
        float[][] part = new float[8][];
        for (int channel = 0; channel < 8; channel++)
        {
            // Nur Bass (Ausgang 1) trägt Signal.
            part[channel] = new float[half];
            if (channel is 2 or 3)
            {
                Array.Copy(channel == 2 ? song.Left : song.Right, part[channel], half);
            }
        }

        StemFiles.AppendPartial(stemsFolder, 0, part, song.FrameCount);
        SamplerParameters parameters = new()
        {
            Mode = SamplerMode.Chops,
            Song = new SamplerSongSettings { FilePath = songPath, StemsFolder = stemsFolder, StemMask = SamplerStems.Bit(SamplerStem.Vocals) },
            Chops = [new SamplerChopSettings { Start = 0, End = half / 2 }, new SamplerChopSettings { Start = half + 1_000, End = half + 20_000 }],
        };

        SamplerPrepared prepared = SamplerZoneBuilder.Build(parameters);

        Assert.Null(prepared.Problem);
        Assert.True(prepared.Zones[0].Sample.Samples.Take(5_000).All(value => value == 0f), "fertiger Teil: nur der (leere) Gesang");
        Assert.Contains(prepared.Zones[1].Sample.Samples.Take(5_000), value => Math.Abs(value) > 0.1f);
    }

    [Fact]
    public void StemFolders_DependOnTheChosenPlace_AndOnTheSongFile()
    {
        using TemporaryFolder folder = new();
        string songPath = folder.WriteStereo("Mein Song.wav", Tone(44_100, 0.5));

        string inProject = StemFiles.FolderFor(songPath, StemStorageLocation.ProjectFolder, Path.Combine(folder.Path, "Projekt"));
        string nextToSong = StemFiles.FolderFor(songPath, StemStorageLocation.NextToSong, null);
        string shared = StemFiles.FolderFor(songPath, StemStorageLocation.SharedCache, null);
        File.SetLastWriteTimeUtc(songPath, DateTime.UtcNow.AddMinutes(5));
        string afterChange = StemFiles.FolderFor(songPath, StemStorageLocation.ProjectFolder, Path.Combine(folder.Path, "Projekt"));

        Assert.True(inProject.StartsWith(Path.Combine(folder.Path, "Projekt", "Stems", "Mein Song-"), StringComparison.Ordinal));
        Assert.Equal(Path.Combine(folder.Path, "Mein Song Stems"), nextToSong);
        Assert.True(shared.StartsWith(StemFiles.SharedCacheRoot, StringComparison.Ordinal));
        Assert.NotEqual(inProject, afterChange);
        Assert.Equal(afterChange, StemFiles.FolderFor(songPath, StemStorageLocation.ProjectFolder, Path.Combine(folder.Path, "Projekt")));
    }

    [Fact]
    public void ModelStore_DownloadsAndVerifiesChecksums_AndRejectsBrokenFiles()
    {
        using TemporaryFolder folder = new();
        byte[] model = Encoding.UTF8.GetBytes(new string('x', 200_000));
        string sha = Convert.ToHexString(SHA256.HashData(model)).ToLowerInvariant();
        StemModelInfo info = StemModelCatalog.HtDemucs;
        StemModelStore store = new(folder.Path);
        List<double> steps = [];

        using (HttpClient good = new(new FakeHub(info, model, sha)))
        {
            store.InstallAsync(info, good, new SynchronousProgress<double>(steps.Add)).GetAwaiter().GetResult();
        }

        Assert.True(store.IsInstalled(info));
        Assert.Equal(model.Length, store.InstalledBytes(info));
        Assert.Equal(1.0, steps[^1]);
        store.Remove(info);
        Assert.False(store.IsInstalled(info));

        using HttpClient broken = new(new FakeHub(info, model, new string('0', 64)));
        Assert.Throws<InvalidDataException>(() => store.InstallAsync(info, broken).GetAwaiter().GetResult());
        Assert.False(store.IsInstalled(info));
        Assert.False(File.Exists(store.FilePaths(info)[0]));
    }

    [Fact]
    public void HostMessages_RoundTrip_AndIgnoreOtherOutput()
    {
        StemHostMessage message = new("progress", 3, 27, 123_456, "DirectML");

        StemHostMessage? parsed = StemHostMessage.Parse(message.ToLine());

        Assert.Equal(message, parsed);
        Assert.Null(StemHostMessage.Parse("onnxruntime warning: something"));
        Assert.Null(StemHostMessage.Parse("{kaputt"));
        Assert.Equal(4, StemModelCatalog.HtDemucsFineTuned.Files.Count);
        Assert.True(StemModelCatalog.HtDemucsFineTuned.IsBag);
        Assert.Equal("https://huggingface.co/StemSplitio/htdemucs-onnx/resolve/main/htdemucs_fp16weights.onnx", StemModelCatalog.HtDemucs.DownloadUrl(StemModelCatalog.HtDemucs.Files[0]));
    }

    private static AudioSource Tone(int sampleRate, double seconds)
    {
        int length = (int)(seconds * sampleRate);
        float[] left = new float[length], right = new float[length];
        for (int index = 0; index < length; index++)
        {
            left[index] = (float)(0.4 * Math.Sin(2.0 * Math.PI * 220.0 * index / sampleRate));
            right[index] = (float)(0.3 * Math.Sin(2.0 * Math.PI * 330.0 * index / sampleRate));
        }

        return new AudioSource(left, right, sampleRate);
    }

    // Ersatzmodell: jeder Stem ist ein fester Anteil des Eingangs (drums 0,1, bass 0,2, other 0,3, vocals 0,4).
    private sealed class LinearModel : IStemModel
    {
        public int Calls { get; private set; }

        public void Separate(ReadOnlySpan<float> input, Span<float> output)
        {
            Calls++;
            int length = StemModelInfo.SegmentLength;
            for (int stem = 0; stem < 4; stem++)
            {
                float share = 0.1f * (stem + 1);
                for (int index = 0; index < 2 * length; index++)
                {
                    output[(stem * 2 * length) + index] = input[index] * share;
                }
            }
        }
    }

    private sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    private sealed class FakeHub(StemModelInfo model, byte[] content, string sha) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            HttpResponseMessage response = new(HttpStatusCode.OK);
            if (url == model.TreeUrl)
            {
                string file = model.Files[0].FileName;
                response.Content = new StringContent($"[{{\"type\":\"file\",\"path\":\"{file}\",\"size\":{content.Length},\"lfs\":{{\"oid\":\"{sha}\",\"size\":{content.Length}}}}}]");
            }
            else
            {
                response.Content = new ByteArrayContent(content);
            }

            return Task.FromResult(response);
        }
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-stems-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string WriteStereo(string name, AudioSource source)
        {
            string path = System.IO.Path.Combine(Path, name);
            float[] interleaved = new float[source.FrameCount * 2];
            for (int frame = 0; frame < source.FrameCount; frame++)
            {
                interleaved[2 * frame] = source.Left[frame];
                interleaved[(2 * frame) + 1] = source.Right[frame];
            }

            using WaveFileWriter writer = new(path, (int)source.SampleRate, 2);
            writer.WriteInterleavedSamples(interleaved);
            return path;
        }

        public void Dispose()
        {
            SamplerZoneBuilder.ClearCache();
            foreach (string file in Directory.GetFiles(Path, "*.wav"))
            {
                AudioSourceCache.Shared.Forget(file);
            }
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
