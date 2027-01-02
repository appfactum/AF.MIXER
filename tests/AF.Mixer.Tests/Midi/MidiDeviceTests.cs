using System.Collections.Concurrent;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Midi;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Midi;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.Midi;

/// <summary>MIDI-Geräte im Programm: Spuren auf Ausgängen, SysEx-Fenster, MIDI-CI und Aufnahme.</summary>
public sealed class MidiDeviceTests
{
    [Fact]
    public void Track_PlaysItsOutput_WithFullResolutionAndSystemExclusive()
    {
        FakeOutput output = new();
        using MainViewModel main = CreateMain(output, new FakeInput(), out AudioRecoveryTests.FakeAudioOutputService audio);
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        track.MidiOutputDevice = "Synth";
        track.MidiOutputChannel = 2;
        Assert.NotNull(track.Runtime.InstrumentNode.OutputFeed);

        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 61, 0.3333));
        main.SelectTrack(track);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 62, 0.3333));
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NotePitch, 62, 1.5));
        float[] buffer = new float[1_024];
        for (int block = 0; block < 4; block++)
        {
            audio.Engine!.RenderInterleaved(buffer);
        }

        Assert.True(SpinWait.SpinUntil(() => output.Packets.Any(packet => packet.Status == (int)Midi2Status.PerNotePitchBend), 2_000));
        UniversalMidiPacket on = output.Packets.Single(packet => packet.Status == (int)Midi2Status.NoteOn && packet.Data1 == 62);
        Assert.Equal(2, on.Channel);
        Assert.Equal(0.3333, MidiScaling.ToUnit16((ushort)(on.Word1 >> 16)), 4);

        // Ausgang weg: Töne enden dort, und die Spur sendet nicht mehr.
        track.MidiOutputDevice = string.Empty;
        Assert.Null(track.Runtime.InstrumentNode.OutputFeed);
        Assert.Contains(output.Packets, packet => packet.Status == (int)Midi2Status.ControlChange && packet.Data1 == 123);
    }

    [Fact]
    public void Window_ShowsMessages_SendsText_AndLoadsDx7Voices()
    {
        FakeOutput output = new();
        FakeInput input = new();
        using MainViewModel main = CreateMain(output, input, out _);
        main.SystemExclusive.Refresh();
        Assert.Equal("Synth", main.SystemExclusive.OutputName);

        byte[] bank = Dx7Sysex.CreateBankMessage([.. Dx7RomPresets.All.Take(32).Select(rom => rom.CreateVoice())]);
        input.Raise("Synth", bank);
        SystemExclusiveEntry entry = Assert.Single(main.SystemExclusive.Entries);
        Assert.Equal(("Yamaha", false), (entry.Description, entry.IsOutgoing));
        Assert.False(main.SystemExclusive.LoadVoicesCommand.CanExecute(null));
        main.SystemExclusive.SelectedEntry = entry;
        Assert.Equal(32, main.SystemExclusive.SelectedVoiceCount);
        Assert.True(main.SystemExclusive.LoadVoicesCommand.CanExecute(null));

        main.SystemExclusive.MessageText = "F0 43 20 09";
        Assert.True(main.SystemExclusive.IsMessageTextInvalid);
        Assert.False(main.SystemExclusive.SendTextCommand.CanExecute(null));
        main.SystemExclusive.MessageText = "F0 43 20 09 F7";
        main.SystemExclusive.SendTextCommand.Execute(null);
        Assert.Equal([0xF0, 0x43, 0x20, 0x09, 0xF7], output.SystemExclusive.Last().Message);
        Assert.True(main.SystemExclusive.Entries[0].IsOutgoing);

        main.SystemExclusive.OutputName = "Fehlt";
        main.SystemExclusive.IdentifyCommand.Execute(null);
        Assert.Contains("Sysex_SendFailed", main.SystemExclusive.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void CapabilityInquiry_IsAnsweredOnTheSameDevice()
    {
        FakeOutput output = new();
        FakeInput input = new();
        using MainViewModel main = CreateMain(output, input, out _);
        byte[] question = CapabilityInquiry.Build(CapabilityInquiryType.Discovery, 99, CapabilityInquiry.BroadcastMuid, CapabilityInquiry.DiscoveryPayload(new DeviceIdentity([0x42, 0, 0], 1, 1, [0, 0, 0, 1]), CapabilityCategories.Profiles, 512, 0, isReply: false));
        input.Raise("Synth", question);
        (string port, byte[] answer) = Assert.Single(output.SystemExclusive);
        Assert.Equal("Synth", port);
        Assert.Equal(CapabilityInquiryType.DiscoveryReply, CapabilityInquiry.Parse(SystemExclusiveMessage.Unframe(answer))!.Type);

        main.SystemExclusive.DiscoverCommand.Execute(null);
        uint muid = CapabilityInquiry.Parse(SystemExclusiveMessage.Unframe(answer))!.Source;
        input.Raise("Synth", CapabilityInquiry.Build(CapabilityInquiryType.DiscoveryReply, 99, muid, CapabilityInquiry.DiscoveryPayload(new DeviceIdentity([0x42, 0, 0], 1, 1, [0, 0, 0, 1]), CapabilityCategories.Profiles, 512, 0, isReply: true)));
        Assert.Equal("Korg", Assert.Single(main.SystemExclusive.Devices).Title);
    }

    private static MainViewModel CreateMain(FakeOutput output, FakeInput input, out AudioRecoveryTests.FakeAudioOutputService audio)
    {
        audio = new AudioRecoveryTests.FakeAudioOutputService();
        return new MainViewModel(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            audio,
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            input,
            midiOutputService: output);
    }

    private sealed class FakeInput : IMidiInputService
    {
        public event EventHandler<MidiInputMessage>? MessageReceived
        {
            add { }
            remove { }
        }

        public event EventHandler<MidiSystemExclusiveInput>? SystemExclusiveReceived;

        public IReadOnlyList<string> OpenDeviceNames => ["Synth"];

        public IReadOnlyList<string> RefreshAndOpenAllDevices() => OpenDeviceNames;

        public void Raise(string deviceName, byte[] framed)
            => SystemExclusiveReceived?.Invoke(this, new MidiSystemExclusiveInput(deviceName, new SystemExclusiveMessage(SystemExclusiveFormat.SevenBit, SystemExclusiveMessage.Unframe(framed).ToArray())));

        public void Dispose()
        {
        }
    }

    private sealed class FakeOutput : IMidiOutputService
    {
        public ConcurrentQueue<UniversalMidiPacket> Packets { get; } = [];

        public ConcurrentQueue<(string Port, byte[] Message)> SystemExclusive { get; } = [];

        public IReadOnlyList<string> DeviceNames => ["Synth"];

        public string OpenDeviceName => string.Empty;

        public bool Open(string deviceName) => false;

        public void Close()
        {
        }

        public void SendShortMessage(int status, int data1, int data2)
        {
        }

        void IMidiOutputService.SendSystemExclusive(byte[] message)
        {
        }

        public bool SendPackets(string portName, ReadOnlySpan<uint> words, long dueTimestamp = 0)
        {
            while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
            {
                Packets.Enqueue(packet);
            }

            return portName == "Synth";
        }

        public bool SendSystemExclusiveTo(string portName, byte[] message, long dueTimestamp = 0)
        {
            if (portName != "Synth")
            {
                return false;
            }

            SystemExclusive.Enqueue((portName, message));
            return true;
        }

        public void Dispose()
        {
        }
    }
}
