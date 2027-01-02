using System.Buffers.Binary;
using AF.Mixer.Audio.Mac;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.AudioCd;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.Linux;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.Mac;

/// <summary>Test, der die virtuelle Soundkarte „BlackHole“ braucht: Was hineingeht, kommt am Eingang heraus.</summary>
public sealed class VirtualCardFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne BlackHole.</summary>
    public VirtualCardFactAttribute() => Skip = CoreAudioDevice.All().Any(device => device.Identifier == MacAudioTests.Card) ? null : "no BlackHole";
}

/// <summary>Test, der irgendein Wiedergabegerät braucht.</summary>
public sealed class OutputFactAttribute : FactAttribute
{
    /// <summary>Überspringt ohne Gerät.</summary>
    public OutputFactAttribute() => Skip = CoreAudioDevice.DefaultOutput() is null ? "no output device" : null;
}

[Collection(nameof(LinuxDevices))]
public sealed class MacAudioTests(Xunit.Abstractions.ITestOutputHelper output)
{
    internal const string Card = "BlackHole2ch_UID";
    private const int SampleRate = 48_000;

    [VirtualCardFact]
    public void Playback_ArrivesAtTheDeviceWithoutGaps()
    {
        CoreAudioDevice card = find();
        card.SetSampleRate(SampleRate);
        int frames = card.SetBufferFrames(256);
        Assert.Equal(256, frames);

        // Auf einem ausgelasteten Prüfrechner fehlt gelegentlich ein Block; einer von drei Anläufen muss lückenlos sein.
        int gap = int.MaxValue;
        for (int attempt = 0; attempt < 3 && gap > 3; attempt++)
        {
            gap = playAndMeasure(card, frames);
            output.WriteLine("gap " + gap);
        }

        Assert.InRange(gap, 0, 3);
    }

    [VirtualCardFact]
    public void Service_PlaysTheEngine_RecordsInStep_AndSwitchesTheRate()
    {
        using AudioOutputService service = new();
        Assert.Contains(service.GetAvailableDevices(AudioDriverKind.Wasapi), device => device.Identifier == Card);
        Assert.Contains(service.GetAvailableInputDevices(), device => device.Identifier == Card);
        Assert.Empty(service.GetAvailableDevices(AudioDriverKind.Asio));
        AudioDeviceCapabilities capabilities = service.QueryCapabilities(AudioDriverKind.Wasapi, Card, isExclusive: false);
        Assert.Contains(44_100, capabilities.SampleRates);
        Assert.Contains(512, capabilities.BufferSizes);
        foreach (int sampleRate in (int[])[44_100, SampleRate])
        {
            service.Configure(new AudioOutputSettings(AudioDriverKind.Wasapi, Card, 512, Card) { SampleRate = sampleRate });
            Assert.Equal(sampleRate, service.QueryDeviceSampleRate());
            PlaybackEngine engine = new(new ProjectDocument());
            engine.Prepare(sampleRate, 512);
            service.Start(engine);
            Assert.Equal(512, service.ActiveBufferSize);
            Assert.Equal(sampleRate, find().SampleRate);
            Assert.False(service.IsUsingFallbackDevice);
            Assert.Equal(2, service.InputChannelNames.Count);
            Assert.InRange(service.OutputLatencySeconds, 0.005, 0.2);
            Assert.True(LinuxTestTools.WaitFor(() => engine.LiveInput.IsReceiving));
            output.WriteLine(service.DeviceDescription + " | " + service.InputDescription);
            service.StopOutput();
            Assert.Equal(0, service.ActiveBufferSize);
        }
    }

    [VirtualCardFact]
    public void ExclusiveMode_OwnsTheDeviceAndGivesItBack()
    {
        using AudioOutputService service = new();
        service.Configure(new AudioOutputSettings(AudioDriverKind.Wasapi, Card, 256, AudioOutputSettings.NoInputDevice) { IsExclusive = true });
        PlaybackEngine engine = new(new ProjectDocument());
        engine.Prepare(SampleRate, 256);
        service.Start(engine);
        Assert.Equal(Environment.ProcessId, CoreAudio.Read(find().Number, "oink", CoreAudio.Global, -2));
        service.StopOutput();
        Assert.Equal(-1, CoreAudio.Read(find().Number, "oink", CoreAudio.Global, -2));
    }

    [OutputFact]
    public void MissingDevice_FallsBackToTheDefaultDevice()
    {
        using AudioOutputService service = new();
        service.Configure(new AudioOutputSettings(AudioDriverKind.Wasapi, "gibt-es-nicht", 1_024, AudioOutputSettings.NoInputDevice));
        PlaybackEngine engine = new(new ProjectDocument());
        engine.Prepare(service.QueryDeviceSampleRate(), 1_024);
        service.Start(engine);
        Assert.True(service.IsUsingFallbackDevice);
    }

    [VirtualCardFact]
    public void OtherProgram_IsListedAndRecorded()
    {
        string folder = Directory.CreateTempSubdirectory("afmixer-").FullName;
        string file = Path.Combine(folder, "ton.wav");
        writeSine(file, 1_000.0, 0.25f, seconds: 20);
        using Process player = Process.Start(new ProcessStartInfo("/usr/bin/afplay", [file]) { UseShellExecute = false })!;
        try
        {
            using RecordingSourceService service = new(() => string.Empty);
            if (!service.IsApplicationCaptureSupported)
            {
                return;
            }

            Assert.True(LinuxTestTools.WaitFor(() => service.GetApplications().Any(program => program.ProcessId == player.Id && program.HasAudioSession)));
            AudioApplicationInfo program = service.GetApplications().First(candidate => candidate.ProcessId == player.Id);
            Assert.Equal("afplay", program.ProgramName);
            RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Application, Identifier = program.ExecutablePath };
            using (IRecordingSourceFeed? feed = service.Open(source, SampleRate, out RecordingSourceProblem problem))
            {
                output.WriteLine($"problem {problem}, rate {feed?.SampleRate}");
                Assert.NotNull(feed);
                float peak = 0f;
                bool hasSound = LinuxTestTools.WaitFor(() => (peak = Math.Max(peak, feed.Buffer.TakeWritePeak(0))) > 0.2f, 6.0);

                // Ohne Erlaubnis des Systems kommt Stille; dann meldet es die Quelle.
                output.WriteLine($"peak {peak:0.000}, sound {hasSound}, problem {feed.Problem}");
                if (!hasSound)
                {
                    Assert.Equal(RecordingSourceProblem.Silent, feed.Problem);
                    return;
                }

                player.Kill();
                Assert.True(LinuxTestTools.WaitFor(() => feed.Problem == RecordingSourceProblem.Missing));
            }
        }
        finally
        {
            if (!player.HasExited)
            {
                player.Kill();
            }

            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public unsafe void Midi_TravelsInBothDirections()
    {
        if (CoreMidi.Client == 0)
        {
            return;
        }

        s_receivedBytes.Clear();
        uint keyboard = CoreMidi.CreateVirtualSource("Testkeyboard");
        uint display = CoreMidi.CreateVirtualDestination("Testdisplay", &collect);
        Assert.NotEqual(0u, keyboard);
        Assert.NotEqual(0u, display);
        try
        {
            using MidiInputService input = new();
            Assert.Contains("Testkeyboard", input.RefreshAndOpenAllDevices());
            List<MidiInputMessage> received = [];
            input.MessageReceived += (_, message) =>
            {
                lock (received)
                {
                    received.Add(message);
                }
            };
            byte[] packets = new byte[64];
            CoreMidi.WritePacket([0x93, 60, 127, 0xE0, 0, 96], packets);
            fixed (byte* content = packets)
            {
                Assert.Equal(0, CoreMidi.MIDIReceived(keyboard, content));
            }

            Assert.True(LinuxTestTools.WaitFor(() => received.Count == 2));
            Assert.Equal((MidiInputMessageKind.NoteOn, 60, 1.0, 3, "Testkeyboard"), (received[0].Kind, received[0].NoteNumber, received[0].Value, received[0].Channel, received[0].DeviceName));
            Assert.Equal((MidiInputMessageKind.PitchBend, 0.5), (received[1].Kind, received[1].Value));

            using MidiOutputService midiOutput = new();
            Assert.Contains("Testdisplay", midiOutput.DeviceNames);
            Assert.True(midiOutput.Open("Testdisplay"));
            midiOutput.SendShortMessage(0xB0, 7, 100);
            midiOutput.SendSystemExclusive([0xF0, 0x7D, 1, 2, 3, 0xF7]);
            Assert.True(LinuxTestTools.WaitFor(() => s_receivedBytes.Count == 9));
            Assert.Equal([0xB0, 7, 100, 0xF0, 0x7D, 1, 2, 3, 0xF7], s_receivedBytes);
        }
        finally
        {
            _ = CoreMidi.MIDIEndpointDispose(keyboard);
            _ = CoreMidi.MIDIEndpointDispose(display);
        }
    }

    [Fact]
    public void Mp3_IsWrittenWithTitleAndReadAgain()
    {
        LameEncoder encoder = new();
        if (!encoder.CanEncode(AudioExportFormat.Mp3))
        {
            output.WriteLine("LAME is missing");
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
        Assert.InRange(decoded.DurationSeconds, 2.95, 3.1);
        Assert.InRange(decoded.Left.Max(), 0.45f, 0.56f);
        Directory.Delete(folder, recursive: true);
    }

    [Theory]
    [InlineData("m4af", "aac ", "m4a")]
    [InlineData("m4af", "alac", "m4a")]
    [InlineData("AIFF", "BEI24", "aiff")]
    [InlineData("flac", "flac", "flac")]
    public void CompressedFiles_AreRead(string container, string codec, string extension)
    {
        string folder = Directory.CreateTempSubdirectory("afmixer-").FullName;
        string wave = Path.Combine(folder, "ton.wav");
        string file = Path.Combine(folder, "ton." + extension);
        writeSine(wave, 440.0, 0.5f, seconds: 2);
        using (Process converter = Process.Start(new ProcessStartInfo("/usr/bin/afconvert", ["-f", container, "-d", codec, wave, file]) { UseShellExecute = false })!)
        {
            converter.WaitForExit();
            Assert.Equal(0, converter.ExitCode);
        }

        AudioSource decoded = SoundFile.Decode(file);
        Assert.InRange(decoded.DurationSeconds, 1.95, 2.1);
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

    [Fact]
    public async Task Speech_SpeaksIntoAFile()
    {
        IReadOnlyList<SpeechVoiceInfo> parsed = SpeechService.ParseVoices("Anna                de_DE    # Hallo!\nEddy (German (Germany)) de_DE    # Hallo!\nSamantha            en_US    # Hello!\n");
        Assert.Equal(["Anna", "Eddy (German (Germany))", "Samantha"], parsed.Select(voice => voice.Identifier).Order(StringComparer.Ordinal));
        SpeechService speech = new();
        if (speech.Voices.FirstOrDefault(voice => voice.Identifier == "Samantha") is not { } samantha)
        {
            output.WriteLine("no voice, " + speech.Voices.Count);
            return;
        }

        string file = Path.Combine(Path.GetTempPath(), "afmixer-" + Guid.NewGuid().ToString("N") + ".wav");
        await speech.SpeakToFileAsync("Hello world", samantha.Identifier, file);
        AudioSource spoken = WaveFileReader.Read(file);
        File.Delete(file);
        output.WriteLine($"{speech.Voices.Count} voices, {spoken.DurationSeconds:0.00} s");
        Assert.InRange(spoken.DurationSeconds, 0.3, 4.0);
    }

    [Fact]
    public void AudioCd_IsReadFromItsVolume()
    {
        string volume = Directory.CreateTempSubdirectory("afmixer-cd-").FullName;
        File.WriteAllText(Path.Combine(volume, ".TOC.plist"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <plist version="1.0"><dict><key>Sessions</key><array><dict>
              <key>Leadout Block</key><integer>300</integer>
              <key>Track Array</key><array>
                <dict><key>Data</key><false/><key>Point</key><integer>1</integer><key>Start Block</key><integer>150</integer></dict>
                <dict><key>Data</key><false/><key>Point</key><integer>2</integer><key>Start Block</key><integer>250</integer></dict>
              </array></dict></array></dict></plist>
            """);
        writeTrack(Path.Combine(volume, "1 Audio Track.aiff"), 100, 1);
        writeTrack(Path.Combine(volume, "2 Lied.aiff"), 50, 2);
        using (OpticalDrive drive = OpticalDrive.Open(volume)!)
        {
            Assert.Equal([new CdTocTrack(1, 0, 100, true), new CdTocTrack(2, 100, 50, true)], drive.Tracks);
            Assert.Equal((string.Empty, "Lied"), (drive.TitleOf(1), drive.TitleOf(2)));
            byte[] sectors = new byte[3 * CdAudioFormat.BytesPerSector];
            drive.ReadSectors(99, 3, sectors);
            Assert.Equal([1, 2, 2], new[] { sectors[0], sectors[CdAudioFormat.BytesPerSector], sectors[^1] });
        }

        Directory.Delete(volume, recursive: true);
    }

    [Fact]
    public unsafe void Channels_AreSortedForEveryKindOfDevice()
    {
        float* left = stackalloc float[2] { 1f, 2f };
        float* right = stackalloc float[2] { 3f, 4f };
        byte* memory = stackalloc byte[8 + (2 * sizeof(AudioBuffer))];
        AudioBufferList* list = (AudioBufferList*)memory;
        list->Count = 2;
        AudioBufferList.At(list, 0) = new AudioBuffer { ChannelCount = 1, ByteCount = 8, Data = left };
        AudioBufferList.At(list, 1) = new AudioBuffer { ChannelCount = 1, ByteCount = 8, Data = right };
        float[] samples = new float[4];
        Assert.Equal(2, CoreAudioStream.Interleave(list, samples, 2));
        Assert.Equal([1f, 3f, 2f, 4f], samples);
        CoreAudioStream.Scatter([5f, 6f, 7f, 8f], 2, list);
        Assert.Equal((5f, 7f, 6f, 8f), (left[0], left[1], right[0], right[1]));
        list->Count = 1;
        CoreAudioStream.Scatter([5f, 7f, 1f, 3f], 2, list);
        Assert.Equal((6f, 2f), (left[0], left[1]));
    }

    [Fact]
    public void ProgramOfABrowserTab_IsTheBrowser()
    {
        Assert.Equal("/Applications/Safari.app", AudioProcess.ProgramOf("/Applications/Safari.app/Contents/X/Tab.app/Contents/MacOS/Tab"));
        Assert.Equal("/usr/bin/afplay", AudioProcess.ProgramOf("/usr/bin/afplay"));
    }

    private static readonly List<byte> s_receivedBytes = [];

    [UnmanagedCallersOnly]
    private static unsafe void collect(byte* packets, nint context, nint source)
    {
        uint count = *(uint*)packets;
        byte* packet = packets + 4;
        for (uint index = 0; index < count; index++)
        {
            int length = Unsafe.ReadUnaligned<ushort>(packet + 8);
            s_receivedBytes.AddRange(new ReadOnlySpan<byte>(packet + 10, length));
            packet = (byte*)(((nint)(packet + 10 + length) + 3) & ~3);
        }
    }

    private static int playAndMeasure(CoreAudioDevice card, int frames)
    {
        Action<Span<float>> sine = LinuxTestTools.Sine(440.0, SampleRate, 0.5f);
        float[] recorded = new float[SampleRate * 2 * 4];
        int position = 0;
        using CoreAudioStream capture = new(card.Number, frames, 0, null, 2, samples =>
        {
            int count = Math.Min(samples.Length, recorded.Length - position);
            samples[..count].CopyTo(recorded.AsSpan(position));
            Volatile.Write(ref position, position + count);
        });
        using CoreAudioStream playback = new(card.Number, frames, 2, samples => sine(samples), 0, null);
        playback.Start();
        capture.Start();
        Thread.Sleep(2_500);
        Assert.InRange(Volatile.Read(ref position), SampleRate * 2 * 2, recorded.Length);
        ReadOnlySpan<float> middle = recorded.AsSpan(SampleRate, SampleRate * 2);
        Assert.InRange(LinuxTestTools.LevelAt(440.0, SampleRate, middle), 0.45, 0.52);
        return longestGap(middle);
    }

    private static CoreAudioDevice find() => CoreAudioDevice.All().First(device => device.Identifier == Card);

    private static int longestGap(ReadOnlySpan<float> samples)
    {
        int gap = 0;
        int longest = 0;
        for (int index = 0; index < samples.Length; index += 2)
        {
            gap = Math.Abs(samples[index]) < 1e-5f ? gap + 1 : 0;
            longest = Math.Max(longest, gap);
        }

        return longest;
    }

    private static void writeSine(string filePath, double frequency, float level, int seconds)
    {
        float[] samples = new float[seconds * SampleRate * 2];
        LinuxTestTools.Sine(frequency, SampleRate, level)(samples);
        using WaveFileWriter writer = new(filePath, SampleRate, 2, WaveSampleFormat.Pcm16);
        writer.WriteInterleavedSamples(samples);
    }

    // Titel, wie macOS sie zeigt: AIFF-C mit den Bytes der CD.
    private static void writeTrack(string filePath, int sectorCount, byte value)
    {
        byte[] samples = new byte[sectorCount * CdAudioFormat.BytesPerSector];
        samples.AsSpan().Fill(value);
        using FileStream file = File.Create(filePath);
        file.Write("FORM\0\0\0\0AIFCFVER\0\0\0\u0004\0\0\0\0SSND"u8);
        Span<byte> size = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(size, samples.Length + 8);
        file.Write(size);
        file.Write(new byte[8]);
        file.Write(samples);
    }
}
