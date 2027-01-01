using AF.Mixer.Audio.Linux;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.Linux;

[Collection(nameof(LinuxDevices))]
public sealed class LinuxAudioTests
{
    private const int SampleRate = 48_000;
    private const string Sink = "karte";

    [SoundServerFact]
    public void Playback_ArrivesAtTheDeviceWithoutGaps()
    {
        using PulseConnection connection = new("Test", isObserving: false);
        Action<Span<float>> sine = LinuxTestTools.Sine(440.0, SampleRate, 0.5f);
        Recording recording = new();
        using PulseStream capture = PulseStream.OpenCapture(connection, Sink + ".monitor", 2, SampleRate, 480, recording.Add);
        using (PulseStream playback = PulseStream.OpenPlayback(connection, Sink, 2, SampleRate, 1_024, samples => sine(samples)))
        {
            Assert.Equal(Sink, playback.DeviceName);
            Assert.InRange(playback.PeriodFrames, 1, 4_096);
            Thread.Sleep(2_500);
            Assert.InRange(playback.MeasuredLatencySeconds, 0.001, 0.5);
        }

        float[] middle = recording.Middle(SampleRate);
        Assert.InRange(LinuxTestTools.LevelAt(440.0, SampleRate, middle), 0.48, 0.52);
    }

    [SoundServerFact]
    public void Service_PlaysTheEngine_AndRecordsFromTheChosenInput()
    {
        using AudioOutputService service = new();
        Assert.Contains(service.GetAvailableDevices(AudioDriverKind.Wasapi), device => device.Identifier == Sink);
        service.Configure(new AudioOutputSettings(AudioDriverKind.Wasapi, Sink, 512, AudioOutputSettings.NoInputDevice));
        Assert.Equal(SampleRate, service.QueryDeviceSampleRate());
        PlaybackEngine engine = new(new ProjectDocument());
        engine.Prepare(SampleRate, 512);
        service.Start(engine);
        Assert.InRange(service.ActiveBufferSize, 1, 4_096);
        Assert.Contains("48 kHz", service.DeviceDescription, StringComparison.Ordinal);
        Assert.False(service.IsUsingFallbackDevice);
        service.StopOutput();
        Assert.Equal(0, service.ActiveBufferSize);
    }

    [SoundServerFact]
    public void MissingDevice_FallsBackToTheDefaultDevice()
    {
        using AudioOutputService service = new();
        service.Configure(new AudioOutputSettings(AudioDriverKind.Wasapi, "gibt-es-nicht", 1_024, AudioOutputSettings.NoInputDevice));
        PlaybackEngine engine = new(new ProjectDocument());
        engine.Prepare(SampleRate, 1_024);
        service.Start(engine);
        Assert.True(service.IsUsingFallbackDevice);
    }

    [SoundServerFact]
    public void DefaultDevice_ChangeIsReported()
    {
        string previous = LinuxTestTools.Output("pactl", "get-default-sink").Trim();
        using AudioOutputService service = new();
        AudioDeviceChangeKind? change = null;
        service.DevicesChanged += (_, kind) => change = kind;
        PlaybackEngine engine = new(new ProjectDocument());
        engine.Prepare(SampleRate, 1_024);
        service.Start(engine);
        try
        {
            Thread.Sleep(300);
            LinuxTestTools.Output("pactl", "set-default-sink zweite");
            Assert.True(LinuxTestTools.WaitFor(() => change == AudioDeviceChangeKind.DefaultDeviceChanged));
        }
        finally
        {
            LinuxTestTools.Output("pactl", "set-default-sink " + previous);
        }
    }

    [SoundServerFact]
    public void OtherProgram_IsListedMeteredAndRecorded()
    {
        string file = Path.Combine(Path.GetTempPath(), "afmixer-" + Guid.NewGuid().ToString("N") + ".wav");
        writeSine(file, 1_000.0, 0.25f, seconds: 20);
        using Process player = Process.Start(new ProcessStartInfo("paplay", ["-d", Sink, file]) { UseShellExecute = false })!;
        try
        {
            using RecordingSourceService service = new(() => string.Empty);
            Assert.True(LinuxTestTools.WaitFor(() => service.GetApplications().Any(program => program.ProcessId == player.Id)));
            AudioApplicationInfo program = service.GetApplications().First(candidate => candidate.ProcessId == player.Id);

            // Der Server merkt sich die Lautstärke je Programm über den letzten Lauf hinaus.
            string index = LinuxTestTools.Output("pactl", "list short sink-inputs").Split('\n')
                .Select(line => line.Split('\t')[0]).Last(entry => entry.Length > 0);
            LinuxTestTools.Output("pactl", $"set-sink-input-volume {index} 100%");
            Assert.True(LinuxTestTools.WaitFor(() => service.GetSessionPeaks().GetValueOrDefault(player.Id) > 0.2f));

            // Leiser gestellt: Die Aufnahme gleicht es aus.
            LinuxTestTools.Output("pactl", $"set-sink-input-volume {index} 50%");
            Thread.Sleep(400);
            RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Application, Identifier = program.ExecutablePath, CompensatesApplicationVolume = true };
            using (IRecordingSourceFeed feed = service.Open(source, SampleRate, out RecordingSourceProblem problem)!)
            {
                Assert.Equal(RecordingSourceProblem.None, problem);
                float[] recorded = read(feed, seconds: 2.0);

                // Der Puffer gleicht laufend die Uhren aus, die Tonhöhe schwankt also um Bruchteile: Pegel und Lücken zählen.
                (double level, int longestGap) = measure(recorded.AsSpan(SampleRate, SampleRate * 2));
                Assert.InRange(level, 0.23, 0.27);
                Assert.InRange(longestGap, 0, 24);
                player.Kill();
                Assert.True(LinuxTestTools.WaitFor(() => feed.Problem == RecordingSourceProblem.Missing));
            }

            Assert.Null(service.Open(source, SampleRate, out RecordingSourceProblem missing));
            Assert.Equal(RecordingSourceProblem.Missing, missing);
        }
        finally
        {
            if (!player.HasExited)
            {
                player.Kill();
            }

            File.Delete(file);
        }
    }

    [Fact]
    public void AlsaOutput_CallsForOneBlockPerPeriod()
    {
        int sampleCount = 0;
        using (AlsaOutput output = AlsaOutput.Open("null", 2, SampleRate, 256, samples => Interlocked.Add(ref sampleCount, samples.Length)))
        {
            Assert.Equal(256, output.PeriodFrames);
            output.Start();
            Assert.True(LinuxTestTools.WaitFor(() => Volatile.Read(ref sampleCount) >= 256 * 2 * 10));
        }

        int afterwards = sampleCount;
        Thread.Sleep(50);
        Assert.Equal(afterwards, sampleCount);
        Assert.Throws<InvalidOperationException>(() => AlsaOutput.Open("plughw:77,0", 2, SampleRate, 256, _ => { }));
    }

    [LoopbackFact]
    public void AlsaOutput_PlaysOnARealKernelDevice()
    {
        Action<Span<float>> sine = LinuxTestTools.Sine(440.0, SampleRate, 0.5f);
        string file = Path.Combine(Path.GetTempPath(), "afmixer-" + Guid.NewGuid().ToString("N") + ".wav");
        using (AlsaOutput output = AlsaOutput.Open("plughw:Loopback,0", 2, SampleRate, 256, samples => sine(samples)))
        {
            output.Start();
            LinuxTestTools.Output("arecord", $"-D plughw:Loopback,1 -f S16_LE -r {SampleRate} -c 2 -d 2 {file}");
        }

        AudioSource recorded = SoundFile.Decode(file);
        File.Delete(file);
        (double level, int longestGap) = measure(interleave(recorded, firstFrame: SampleRate / 2, frameCount: SampleRate));
        Assert.InRange(level, 0.48, 0.52);
        Assert.InRange(longestGap, 0, 3);
        Assert.Contains(SampleRate, AlsaOutput.Query("plughw:Loopback,0").SampleRates);
    }

    [JackFact]
    public void Jack_RunsAtTheServersRateAndStops()
    {
        using AudioOutputService service = new();
        Assert.Single(service.GetAvailableDevices(AudioDriverKind.Asio));
        service.Configure(new AudioOutputSettings(AudioDriverKind.Asio, "jack"));
        int sampleRate = service.QueryDeviceSampleRate();
        PlaybackEngine engine = new(new ProjectDocument());
        engine.Prepare(sampleRate, 1_024);
        service.Start(engine);
        Assert.StartsWith("JACK", service.DeviceDescription, StringComparison.Ordinal);
        Assert.Equal(LinuxTestTools.Output("jack_lsp", string.Empty).Contains(":capture_", StringComparison.Ordinal), service.InputChannelNames.Count > 0);
        Assert.Matches(@":playback_\S+\n\s+AF\.MIXER:out_1", LinuxTestTools.Output("jack_lsp", "-c"));
        Assert.True(service.InputChannelNames.Count == 0 || LinuxTestTools.WaitFor(() => engine.LiveInput.IsReceiving));
        service.StopOutput();
        Assert.DoesNotContain("AF.MIXER", LinuxTestTools.Output("jack_lsp", string.Empty), StringComparison.Ordinal);
    }

    [Fact]
    public void Mp3_IsWrittenWithTitleAndReadAgain()
    {
        SoundFile encoder = new();
        if (!encoder.CanEncode(AudioExportFormat.Mp3))
        {
            return;
        }

        string folder = Directory.CreateTempSubdirectory("afmixer-").FullName;
        string wave = Path.Combine(folder, "ton.wav");
        string mp3 = Path.Combine(folder, "ton.mp3");
        writeSine(wave, 440.0, 0.5f, seconds: 3);
        encoder.Encode(wave, mp3, new AudioExportOptions { Format = AudioExportFormat.Mp3, BitrateKilobitsPerSecond = 192, Title = "Größe", Artist = "AF" }, CancellationToken.None);
        Assert.InRange(new FileInfo(mp3).Length, 3 * 192_000 / 8 * 0.9, 3 * 192_000 / 8 * 1.15);
        AudioSource decoded = SoundFile.Decode(mp3);
        Assert.Equal(SampleRate, decoded.SampleRate);
        Assert.InRange(decoded.DurationSeconds, 2.95, 3.15);
        Assert.InRange(decoded.Left.Max(), 0.45f, 0.56f);
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void UnreadableFile_IsReportedAsInvalid()
    {
        string file = Path.GetTempFileName();
        File.WriteAllText(file, "kein Ton");
        Assert.Throws<InvalidDataException>(() => SoundFile.Decode(file));
        File.Delete(file);
    }

    [SequencerFact]
    public void Midi_TravelsFromOutputToInput()
    {
        using MidiInputService input = new();
        input.RefreshAndOpenAllDevices();
        List<MidiInputMessage> received = [];
        input.MessageReceived += (_, message) =>
        {
            lock (received)
            {
                received.Add(message);
            }
        };

        // Der Eingang von AF.MIXER ist für andere Programme sichtbar; ein zweiter Anschluss spielt hier das Keyboard.
        using AlsaSequencer keyboard = AlsaSequencer.TryOpen(isInput: false)!;
        int inputClient = int.Parse(LinuxTestTools.Output("aconnect", "-o").Split('\n').Last(line => line.Contains("'AF.MIXER'", StringComparison.Ordinal)).Split(' ', ':')[1], CultureInfo.InvariantCulture);
        Assert.True(AlsaInterop.snd_seq_connect_to(keyboard.Handle, keyboard.OwnPort, inputClient, 0) >= 0);
        MidiOutputService.Send(keyboard, 0x93, 60, 127);
        MidiOutputService.Send(keyboard, 0xE0, 0, 96);
        Assert.True(LinuxTestTools.WaitFor(() => received.Count == 2));
        Assert.Equal((MidiInputMessageKind.NoteOn, 60, 1.0, 3), (received[0].Kind, received[0].NoteNumber, received[0].Value, received[0].Channel));
        Assert.Equal((MidiInputMessageKind.PitchBend, 0.5), (received[1].Kind, received[1].Value));
    }

    private static float[] interleave(AudioSource source, int firstFrame, int frameCount)
    {
        float[] samples = new float[frameCount * 2];
        for (int frame = 0; frame < frameCount; frame++)
        {
            samples[frame * 2] = source.Left[firstFrame + frame];
            samples[(frame * 2) + 1] = source.Right[firstFrame + frame];
        }

        return samples;
    }

    private static void writeSine(string filePath, double frequency, float level, int seconds)
    {
        float[] samples = new float[seconds * SampleRate * 2];
        LinuxTestTools.Sine(frequency, SampleRate, level)(samples);
        using WaveFileWriter writer = new(filePath, SampleRate, 2, WaveSampleFormat.Pcm16);
        writer.WriteInterleavedSamples(samples);
    }

    // Scheitelwert eines Sinus aus seinem Effektivwert und längste Folge stiller Frames (linke Spur).
    private static (double Level, int LongestGap) measure(ReadOnlySpan<float> samples)
    {
        double energy = 0.0;
        int gap = 0;
        int longestGap = 0;
        for (int index = 0; index < samples.Length; index += 2)
        {
            energy += samples[index] * (double)samples[index];
            gap = Math.Abs(samples[index]) < 1e-5f ? gap + 1 : 0;
            longestGap = Math.Max(longestGap, gap);
        }

        return (Math.Sqrt(energy / (samples.Length / 2) * 2.0), longestGap);
    }

    // Liest den Puffer einer Quelle im Takt, wie es die Engine täte.
    private static float[] read(IRecordingSourceFeed feed, double seconds)
    {
        const int BlockFrames = 480;
        int blockCount = (int)(seconds * SampleRate / BlockFrames);
        float[] result = new float[blockCount * BlockFrames * 2];
        float[] channel = new float[BlockFrames];
        long start = Stopwatch.GetTimestamp();
        for (int block = 0; block < blockCount; block++)
        {
            while (Stopwatch.GetElapsedTime(start).TotalSeconds < (block + 1) * BlockFrames / (double)SampleRate)
            {
                Thread.Sleep(1);
            }

            feed.Buffer.BeginBlock(BlockFrames);
            feed.Buffer.CopyChannel(0, channel);
            for (int frame = 0; frame < BlockFrames; frame++)
            {
                result[((block * BlockFrames) + frame) * 2] = channel[frame];
            }
        }

        return result;
    }

    private sealed class Recording
    {
        private readonly List<float> _samples = [];

        public void Add(ReadOnlySpan<float> samples)
        {
            lock (_samples)
            {
                _samples.AddRange(samples);
            }
        }

        public float[] Middle(int frameCount)
        {
            lock (_samples)
            {
                int first = Math.Max(0, ((_samples.Count / 2) - frameCount) / 2) * 2;
                return [.. _samples.Skip(first).Take(frameCount * 2)];
            }
        }
    }
}
