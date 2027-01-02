using AF.Mixer.Midi;
using AF.Mixer.ViewModels.Midi;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.Midi;

/// <summary>Was AF.MIXER selbst über MIDI-CI anbietet: das Profil MPE und den Bericht über den Stand der Regler.</summary>
public sealed class OwnCapabilitiesTests
{
    private const uint DeviceMuid = 0x0123_4567;
    private readonly List<MidiInputMessage> _played = [];
    private readonly List<CapabilityInquiryMessage> _answers = [];
    private readonly List<object> _order = [];
    private readonly UmpInputDecoder _decoder;
    private readonly CapabilityInquirySession _session;

    /// <summary>Ein Anschluss mit Decoder und Gespräch.</summary>
    public OwnCapabilitiesTests()
    {
        _decoder = new UmpInputDecoder("Gerät", _played.Add, _ => { });
        _session = new CapabilityInquirySession(
            message =>
            {
                CapabilityInquiryMessage answer = CapabilityInquiry.Parse(SystemExclusiveMessage.Unframe(message))!;
                _answers.Add(answer);
                _order.Add(answer.Type);
            },
            "2.0.0",
            words => _order.Add(words));
    }

    [Fact]
    public void Discovery_AnnouncesProfilesPropertiesAndReports()
    {
        Ask(CapabilityInquiryType.Discovery, CapabilityInquiry.DiscoveryPayload(new DeviceIdentity([0x42, 0, 0], 1, 2, [1, 0, 0, 0]), CapabilityCategories.None, 512, 0, isReply: false));
        Assert.Equal(CapabilityCategories.Profiles | CapabilityCategories.Properties | CapabilityCategories.ProcessInquiry, CapabilityInquiry.ReadDiscovery(_answers[^1].Payload)!.Value.Categories);
    }

    [Fact]
    public void MpeProfile_IsOfferedOnChannelOne_AndSwitchesTheZone()
    {
        Ask(CapabilityInquiryType.ProfileInquiry, []);
        Assert.Equal([0, CapabilityInquiry.FunctionBlock], _answers.Select(answer => answer.DeviceIdentifier));
        Assert.Equal([0, 0, 1, 0, 0x7E, 0x31, 0, 1, 1], _answers[0].Payload);
        Assert.Equal([0, 0, 0, 0], _answers[1].Payload);

        // Einzelheiten: höchstens 16 Kanäle; Tonhöhe, Druck und dritte Dimension.
        Ask(CapabilityInquiryType.ProfileDetailsInquiry, [.. MpeProfile.Identifier, 0], deviceIdentifier: 0);
        Assert.Equal([0x7E, 0x31, 0, 1, 1, 0, 4, 0, 0, 0, 16, 0], _answers[^1].Payload);
        Ask(CapabilityInquiryType.ProfileDetailsInquiry, [.. MpeProfile.Identifier, 1], deviceIdentifier: 0);
        Assert.Equal([0x7E, 0x31, 0, 1, 1, 1, 4, 0, 0, 1, 1, 1], _answers[^1].Payload);

        // Einschalten mit Hauptkanal und drei Notenkanälen: Meldung an alle.
        Ask(CapabilityInquiryType.SetProfileOn, [.. MpeProfile.Identifier, 4, 0], deviceIdentifier: 0);
        Assert.Equal((CapabilityInquiryType.ProfileEnabled, CapabilityInquiry.BroadcastMuid, 0), (_answers[^1].Type, _answers[^1].Destination, _answers[^1].DeviceIdentifier));
        Assert.Equal([0x7E, 0x31, 0, 1, 1, 4, 0], _answers[^1].Payload);
        Assert.Equal(3, _decoder.MpeMemberChannels);
        Ask(CapabilityInquiryType.ProfileInquiry, [], deviceIdentifier: 0);
        Assert.Equal([1, 0, 0x7E, 0x31, 0, 1, 1, 0, 0], _answers[^1].Payload);

        // Das Rad eines Notenkanals gehört jetzt seiner Note (48 Halbtöne), das eines anderen Kanals allen.
        _decoder.Process(UniversalMidiPacket.NoteOn(1, 60, 0x8000));
        _decoder.Process(UniversalMidiPacket.PitchBend(1, 0xC000_0000));
        Assert.Equal((MidiInputMessageKind.NotePitch, 60), (_played[^1].Kind, _played[^1].NoteNumber));
        Assert.Equal(24.0, _played[^1].Value, 3);
        _decoder.Process(UniversalMidiPacket.PitchBend(7, 0xC000_0000));
        Assert.Equal(MidiInputMessageKind.PitchBend, _played[^1].Kind);

        // Den Bereich setzt der Hauptkanal für alle Notenkanäle.
        _decoder.Process(UniversalMidiPacket.RegisteredController(0, 0, 0, 24u << 25));
        _decoder.Process(UniversalMidiPacket.PitchBend(1, 0xFFFF_FFFF));
        Assert.Equal(24.0, _played[^1].Value, 3);

        // Ausschalten beendet klingende Noten.
        _played.Clear();
        Ask(CapabilityInquiryType.SetProfileOff, [.. MpeProfile.Identifier, 0, 0], deviceIdentifier: 0);
        Assert.Equal((CapabilityInquiryType.ProfileDisabled, 4), (_answers[^1].Type, _answers[^1].Payload[5]));
        Assert.Contains(_played, message => message.Kind == MidiInputMessageKind.NoteOff && message.NoteNumber == 60);
        Assert.Equal(0, _decoder.MpeMemberChannels);
    }

    [Fact]
    public void MpeProfile_WithoutChannelCount_TakesTheWholeZone_AndOtherProfilesAreRefused()
    {
        Ask(CapabilityInquiryType.SetProfileOn, [.. MpeProfile.Identifier], deviceIdentifier: 0);
        Assert.Equal(15, _decoder.MpeMemberChannels);

        Ask(CapabilityInquiryType.SetProfileOn, [0x7E, 0x22, 0, 1, 1, 1, 0], deviceIdentifier: 0);
        Assert.Equal(CapabilityInquiryType.NotAcknowledge, _answers[^1].Type);
        Assert.Equal([(byte)CapabilityInquiryType.SetProfileOn, 0x04, 0, 0x7E, 0x22, 0, 1, 1], _answers[^1].Payload[..8]);
        Ask(CapabilityInquiryType.SetProfileOn, [.. MpeProfile.Identifier, 4, 0], deviceIdentifier: 5);
        Assert.Equal(CapabilityInquiryType.NotAcknowledge, _answers[^1].Type);
        Assert.Equal(15, _decoder.MpeMemberChannels);
    }

    [Fact]
    public void Report_SendsTheStateBetweenBeginAndEnd()
    {
        _decoder.Process(UniversalMidiPacket.ControlChange(2, 1, 0x4000_0000));
        _decoder.Process(UniversalMidiPacket.ControlChange(2, 64, 0));
        _decoder.Process(UniversalMidiPacket.PitchBend(2, 0x9000_0000));
        _decoder.Process(UniversalMidiPacket.NoteOn(2, 60, 0x7777));
        _decoder.Process(UniversalMidiPacket.NoteOn(2, 64, 0x7777));
        _decoder.Process(UniversalMidiPacket.NoteOff(2, 64));
        _decoder.Process(UniversalMidiPacket.ChannelPressure(9, 77));

        Ask(CapabilityInquiryType.ProcessCapabilities, []);
        Assert.Equal((CapabilityInquiryType.ProcessCapabilitiesReply, 1), (_answers[^1].Type, _answers[^1].Payload[0]));

        // Nur Werte abseits der Ruhelage, alle Arten gewünscht (auch solche, die AF.MIXER nicht berichtet).
        _order.Clear();
        Ask(CapabilityInquiryType.MessageReport, [1, 7, 0, 0x3F, 0x1F]);
        Assert.Equal([CapabilityInquiryType.MessageReportReply, CapabilityInquiryType.MessageReportEnd], _answers[^2..].Select(answer => answer.Type));
        Assert.Equal([0, 0, 0x33, 0x07], _answers[^2].Payload);
        uint[] words = Assert.IsType<uint[]>(_order[1]);
        Assert.Equal(
            [
                UniversalMidiPacket.PitchBend(2, 0x9000_0000),
                UniversalMidiPacket.ControlChange(2, 1, 0x4000_0000),
                UniversalMidiPacket.NoteOn(2, 60, 0x7777),
                UniversalMidiPacket.NoteOff(2, 60),
                UniversalMidiPacket.ChannelPressure(9, 77),
            ],
            Packets(words));

        // Vollständig, ein Kanal, nur Controller.
        _order.Clear();
        Ask(CapabilityInquiryType.MessageReport, [0x7F, 0, 0, 0x02, 0], deviceIdentifier: 2);
        Assert.Equal([UniversalMidiPacket.ControlChange(2, 1, 0x4000_0000), UniversalMidiPacket.ControlChange(2, 64, 0)], Packets(Assert.IsType<uint[]>(_order[1])));
        Assert.Equal(2, _answers[^1].DeviceIdentifier);

        // Nur die Möglichkeiten: kein Wert zwischen Anfang und Ende.
        _order.Clear();
        Ask(CapabilityInquiryType.MessageReport, [0, 0, 0, 0x02, 0]);
        Assert.Equal(2, _order.Count);
    }

    [Fact]
    public void Initiator_AsksForTheState_WhenTheDeviceCanReport()
    {
        Ask(CapabilityInquiryType.DiscoveryReply, CapabilityInquiry.DiscoveryPayload(new DeviceIdentity([0x42, 0, 0], 1, 2, [1, 0, 0, 0]), CapabilityCategories.ProcessInquiry, 512, 0, isReply: true));
        Assert.Equal(CapabilityInquiryType.ProcessCapabilities, _answers[^1].Type);
        Assert.False(_session.Devices[0].SupportsMessageReport);
        Ask(CapabilityInquiryType.ProcessCapabilitiesReply, [1]);
        Assert.True(_session.Devices[0].SupportsMessageReport);

        _session.RequestReport(_session.Devices[0]);
        Assert.Equal((CapabilityInquiryType.MessageReport, DeviceMuid), (_answers[^1].Type, _answers[^1].Destination));
        Assert.Equal([0x7F, 0, 0, 0x33, 0], _answers[^1].Payload);
    }

    [Fact]
    public void State_ResetAllControllersKeepsVolume_AndNoteOffForgetsExpression()
    {
        ChannelStateMemory state = new();
        state.Process(UniversalMidiPacket.ControlChange(0, 7, 5));
        state.Process(UniversalMidiPacket.ControlChange(0, 1, 6));
        state.Process(UniversalMidiPacket.PitchBend(0, 1));
        state.Process(UniversalMidiPacket.ControlChange(0, 121, 0));
        MessageReportRequest request = new(1, ReportedChannelMessages.All, ReportedNoteMessages.All, null);
        Assert.Equal([UniversalMidiPacket.ControlChange(0, 7, 5)], Packets(state.Report(request)));

        state.Process(UniversalMidiPacket.NoteOn(0, 50, 9));
        state.Process(UniversalMidiPacket.PerNotePitchBend(0, 50, 3));
        state.Process(UniversalMidiPacket.PolyPressure(0, 50, 4));
        Assert.Equal(
            [UniversalMidiPacket.NoteOn(0, 50, 9), UniversalMidiPacket.PolyPressure(0, 50, 4), UniversalMidiPacket.PerNotePitchBend(0, 50, 3), UniversalMidiPacket.NoteOff(0, 50)],
            Packets(state.Report(request with { ChannelMessages = ReportedChannelMessages.None })));
        state.Process(UniversalMidiPacket.NoteOff(0, 50));
        Assert.Empty(state.Report(request with { ChannelMessages = ReportedChannelMessages.None }));
    }

    private static List<UniversalMidiPacket> Packets(uint[] words)
    {
        List<UniversalMidiPacket> packets = [];
        ReadOnlySpan<uint> rest = words;
        while (UniversalMidiPacket.TryRead(ref rest, out UniversalMidiPacket packet))
        {
            packets.Add(packet);
        }

        return packets;
    }

    private void Ask(CapabilityInquiryType type, byte[] payload, int deviceIdentifier = CapabilityInquiry.FunctionBlock)
        => Assert.True(_session.Handle(
            new SystemExclusiveMessage(SystemExclusiveFormat.SevenBit, SystemExclusiveMessage.Unframe(CapabilityInquiry.Build(type, DeviceMuid, _session.Muid, payload, deviceIdentifier)).ToArray()),
            _decoder));
}
