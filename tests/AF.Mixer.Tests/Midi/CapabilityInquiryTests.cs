using System.Text;
using AF.Mixer.Midi;

namespace AF.Mixer.Tests.Midi;

/// <summary>MIDI-CI: Finden, Profile, Eigenschaften und Ablehnen.</summary>
public sealed class CapabilityInquiryTests
{
    private const uint DeviceMuid = 0x0123_4567;

    [Fact]
    public void Discovery_HasTheSpecifiedLayout()
    {
        List<byte[]> sent = [];
        CapabilityInquirySession session = new(sent.Add, "2.0.0");
        session.Discover();
        byte[] message = Assert.Single(sent);
        Assert.Equal([0xF0, 0x7E, 0x7F, 0x0D, 0x70, 0x02], message[..6]);
        Assert.Equal(session.Muid, CapabilityInquiry.ReadNumber(message.AsSpan(6, 4)));
        Assert.Equal([0x7F, 0x7F, 0x7F, 0x7F], message[10..14]);
        Assert.Equal(32, message.Length);
        Assert.Equal(0xF7, message[^1]);
        Assert.All(message[1..^1], value => Assert.True(value < 0x80));
        Assert.InRange(session.Muid, 1u, CapabilityInquiry.ReservedMuidStart - 1);
    }

    [Fact]
    public void Session_CollectsNameProfilesAndProperties()
    {
        FakeDevice device = new();
        CapabilityInquirySession session = new(device.Receive, "2.0.0");
        device.Answer = message => session.Handle(Message(message));
        session.Discover();

        InquiredDevice found = Assert.Single(session.Devices);
        Assert.Equal("Testwerk Modell Ä", found.DisplayName);
        Assert.Equal("SN-1", found.ProductInstance);
        Assert.Equal("Korg", found.Identity.ManufacturerName);
        DeviceProfile profile = Assert.Single(found.Profiles);
        Assert.Equal((false, CapabilityInquiry.FunctionBlock), (profile.IsEnabled, profile.DeviceIdentifier));
        Assert.Contains("DeviceInfo", found.Properties.Keys);

        session.SetProfile(found, profile, isEnabled: true);
        Assert.True(Assert.Single(session.Devices[0].Profiles).IsEnabled);

        // Das Gerät meldet sich ab.
        byte[] muid = new byte[4];
        CapabilityInquiry.WriteNumber(muid, DeviceMuid);
        session.Handle(Message(CapabilityInquiry.Build(CapabilityInquiryType.InvalidateMuid, DeviceMuid, CapabilityInquiry.BroadcastMuid, muid)));
        Assert.Empty(session.Devices);
    }

    [Fact]
    public void Session_AnswersOtherDevices_AndRefusesWhatItCannotDo()
    {
        List<CapabilityInquiryMessage> answers = [];
        CapabilityInquirySession session = new(message => answers.Add(CapabilityInquiry.Parse(SystemExclusiveMessage.Unframe(message))!), "2.0.0");

        Ask(CapabilityInquiryType.Discovery, CapabilityInquiry.DiscoveryPayload(new DeviceIdentity([0x42, 0, 0], 1, 2, [1, 0, 0, 0]), CapabilityCategories.Properties, 512, 5, isReply: false), CapabilityInquiry.BroadcastMuid);
        Assert.Equal((CapabilityInquiryType.DiscoveryReply, DeviceMuid), (answers[^1].Type, answers[^1].Destination));
        Assert.Equal(5, answers[^1].Payload[16]);

        Ask(CapabilityInquiryType.ProfileInquiry, []);
        Assert.Equal([0, 0, 0, 0], answers[^1].Payload);

        answers.Clear();
        Ask(CapabilityInquiryType.GetProperty, CapabilityInquiry.PropertyPayloads(3, "{\"resource\":\"DeviceInfo\"}", string.Empty, 512)[0]);
        PropertyChunk info = CapabilityInquiry.ReadProperty(answers[0].Payload)!;
        Assert.Equal((3, "{\"status\":200}"), (info.RequestIdentifier, info.Header));
        Assert.Contains("AF.MIXER", Encoding.ASCII.GetString(info.Body), StringComparison.Ordinal);

        Ask(CapabilityInquiryType.GetProperty, CapabilityInquiry.PropertyPayloads(4, "{\"resource\":\"X\"}", string.Empty, 512)[0]);
        Assert.Equal("{\"status\":404}", CapabilityInquiry.ReadProperty(answers[^1].Payload)!.Header);

        Ask(CapabilityInquiryType.ProcessCapabilities, []);
        Assert.Equal(CapabilityInquiryType.NotAcknowledge, answers[^1].Type);
        Assert.Equal((byte)CapabilityInquiryType.ProcessCapabilities, answers[^1].Payload[0]);

        // Nachrichten an andere bleiben unbeantwortet.
        answers.Clear();
        Ask(CapabilityInquiryType.ProfileInquiry, [], destination: 12_345);
        Assert.Empty(answers);

        void Ask(CapabilityInquiryType type, byte[] payload, uint? destination = null)
            => Assert.True(session.Handle(Message(CapabilityInquiry.Build(type, DeviceMuid, destination ?? session.Muid, payload))));
    }

    [Fact]
    public void Properties_SplitIntoChunks_AndSurviveMcoded7()
    {
        string body = new('x', 1_000);
        IReadOnlyList<byte[]> payloads = CapabilityInquiry.PropertyPayloads(1, "{\"status\":200}", body, 256);
        Assert.True(payloads.Count > 1);
        PropertyChunk[] chunks = [.. payloads.Select(payload => CapabilityInquiry.ReadProperty(payload)!)];
        Assert.Equal(body, string.Concat(chunks.Select(chunk => Encoding.ASCII.GetString(chunk.Body))));
        Assert.All(chunks, chunk => Assert.Equal(payloads.Count, chunk.ChunkCount));
        Assert.Equal(string.Empty, chunks[1].Header);
        Assert.All(payloads, payload => Assert.True(payload.Length + 15 <= 256));

        Assert.Equal([0x81, 0x02, 0xFF], CapabilityInquiry.DecodeMcoded7([0b101_0000, 0x01, 0x02, 0x7F]));
        Assert.Null(CapabilityInquiry.ReadProperty([1, 127, 127, 0, 0, 0, 0, 0, 0]));
    }

    private static SystemExclusiveMessage Message(byte[] framed) => new(SystemExclusiveFormat.SevenBit, SystemExclusiveMessage.Unframe(framed).ToArray());

    /// <summary>Ein Gerät, das auf alles antwortet, was AF.MIXER fragt.</summary>
    private sealed class FakeDevice
    {
        private static readonly byte[] profile = [0x7E, 0x21, 0x00, 0x01, 0x01];
        private bool _isEnabled;

        public Action<byte[]>? Answer { get; set; }

        public void Receive(byte[] framed)
        {
            CapabilityInquiryMessage message = CapabilityInquiry.Parse(SystemExclusiveMessage.Unframe(framed))!;
            switch (message.Type)
            {
                case CapabilityInquiryType.Discovery:
                    Reply(CapabilityInquiryType.DiscoveryReply, CapabilityInquiry.DiscoveryPayload(new DeviceIdentity([0x42, 0, 0], 9, 9, [1, 0, 0, 0]), CapabilityCategories.Profiles | CapabilityCategories.Properties, 200, 0, isReply: true));
                    break;
                case CapabilityInquiryType.EndpointInquiry:
                    Reply(CapabilityInquiryType.EndpointReply, [0, 4, 0, .. "SN-1"u8]);
                    break;
                case CapabilityInquiryType.ProfileInquiry:
                    Reply(CapabilityInquiryType.ProfileInquiryReply, _isEnabled ? [1, 0, .. profile, 0, 0] : [0, 0, 1, 0, .. profile]);
                    break;
                case CapabilityInquiryType.SetProfileOn:
                    _isEnabled = true;
                    Reply(CapabilityInquiryType.ProfileEnabled, [.. profile, 0, 0], CapabilityInquiry.BroadcastMuid);
                    break;
                case CapabilityInquiryType.PropertyCapabilities:
                    Reply(CapabilityInquiryType.PropertyCapabilitiesReply, [1, 0, 0]);
                    break;
                case CapabilityInquiryType.GetProperty:
                    PropertyChunk request = CapabilityInquiry.ReadProperty(message.Payload)!;
                    string body = request.Header.Contains("ResourceList", StringComparison.Ordinal)
                        ? "[{\"resource\":\"DeviceInfo\"}]"
                        : "{\"manufacturer\":\"Testwerk\",\"model\":\"Modell Ä\",\"note\":\"" + new string('n', 400) + "\"}";
                    foreach (byte[] payload in CapabilityInquiry.PropertyPayloads(request.RequestIdentifier, "{\"status\":200}", body, 200))
                    {
                        Reply(CapabilityInquiryType.GetPropertyReply, payload);
                    }

                    break;
            }

            void Reply(CapabilityInquiryType type, byte[] payload, uint? destination = null) => Answer?.Invoke(CapabilityInquiry.Build(type, DeviceMuid, destination ?? message.Source, payload));
        }
    }
}
