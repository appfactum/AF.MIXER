using System.Text;
using System.Text.Json;

namespace AF.Mixer.Midi;

/// <summary>Ein Profil eines Geräts.</summary>
/// <param name="Identifier">Kennung (fünf Byte).</param>
/// <param name="DeviceIdentifier">Geltungsbereich: 0 … 15 Kanal, 0x7E Gruppe, 0x7F Funktionsblock.</param>
/// <param name="IsEnabled">Eingeschaltet.</param>
public sealed record DeviceProfile(byte[] Identifier, int DeviceIdentifier, bool IsEnabled)
{
    /// <summary>Kennung als Hex-Text.</summary>
    public string IdentifierText => SystemExclusiveMessage.ToHex(Identifier);
}

/// <summary>Ein über MIDI-CI gefundenes Gerät mit allem, was es über sich verrät.</summary>
/// <param name="Muid">Kennung für die Dauer der Verbindung.</param>
/// <param name="Identity">Hersteller und Modell.</param>
/// <param name="Categories">Fähigkeiten.</param>
/// <param name="MaximumMessageBytes">Größte Nachricht, die das Gerät annimmt.</param>
public sealed record InquiredDevice(uint Muid, DeviceIdentity Identity, CapabilityCategories Categories, int MaximumMessageBytes)
{
    /// <summary>Seriennummer bzw. Produktkennung (leer, wenn nicht genannt).</summary>
    public string ProductInstance { get; init; } = string.Empty;

    /// <summary>Profile.</summary>
    public IReadOnlyList<DeviceProfile> Profiles { get; init; } = [];

    /// <summary>Das Gerät schickt auf Wunsch den Stand seiner Regler.</summary>
    public bool SupportsMessageReport { get; init; }

    /// <summary>Gelesene Eigenschaften: Name der Ressource und Inhalt (JSON).</summary>
    public IReadOnlyDictionary<string, string> Properties { get; init; } = new Dictionary<string, string>();

    /// <summary>Name aus den Eigenschaften des Geräts, sonst der Hersteller.</summary>
    public string DisplayName
    {
        get
        {
            if (Properties.TryGetValue("DeviceInfo", out string? information))
            {
                try
                {
                    using JsonDocument document = JsonDocument.Parse(information);
                    string maker = Text(document.RootElement, "manufacturer");
                    string model = Text(document.RootElement, "model");
                    string name = (maker + " " + model).Trim();
                    if (name.Length > 0)
                    {
                        return name;
                    }
                }
                catch (JsonException)
                {
                    // Unlesbare Angaben: Herstellername genügt.
                }
            }

            return Identity.ManufacturerName;
        }
    }

    private static string Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
}

/// <summary>
/// Gespräch über MIDI-CI mit den Geräten an einem Anschluss. Fragt als Auslöser Hersteller, Profile und Eigenschaften ab
/// und antwortet als Gegenstelle auf dieselben Fragen. Selbst bietet AF.MIXER das Profil MPE an und berichtet über den Stand
/// der Regler (Process Inquiry). Thread-sicher; gesendet wird über die übergebene Funktion.
/// </summary>
public sealed class CapabilityInquirySession
{
    /// <summary>Größte Nachricht, die AF.MIXER annimmt.</summary>
    public const int MaximumMessageBytes = 64 * 1024;

    private const int NotSupportedStatus = 0x01;
    private const int UnsupportedProfileStatus = 0x04;
    private const int MalformedStatus = 0x41;
    private const int FullReport = 0x7F;
    private const int MaximumPropertyBytes = 8 * 1024 * 1024;
    private const string OwnDeviceInfo = "{\"manufacturerId\":[125,0,0],\"familyId\":[1,0],\"modelId\":[1,0],\"versionId\":[2,0,0,0],\"manufacturer\":\"Heiko Mueller, Softwareentwicklung\",\"family\":\"AF.MIXER\",\"model\":\"AF.MIXER\",\"version\":";
    private static readonly string[] knownResources = ["DeviceInfo", "ChannelList", "ProgramList"];

    private readonly Lock _gate = new();
    private readonly Action<byte[]> _send;
    private readonly Action<uint[]>? _sendPackets;
    private readonly string _softwareVersion;
    private readonly Dictionary<uint, InquiredDevice> _devices = [];
    private readonly Dictionary<(uint Muid, int Request), PendingRequest> _requests = [];
    private readonly Dictionary<(uint Muid, int Request), List<byte>> _inboundBodies = [];
    private int _nextRequest;

    /// <summary>Erzeugt ein Gespräch.</summary>
    /// <param name="send">Sendet eine Nachricht mit Rahmen F0 … F7.</param>
    /// <param name="softwareVersion">Eigener Softwarestand (für „DeviceInfo“).</param>
    /// <param name="sendPackets">Sendet Kanalnachrichten an dasselbe Gerät; ohne sie gibt es keine Berichte über den Zustand.</param>
    public CapabilityInquirySession(Action<byte[]> send, string softwareVersion, Action<uint[]>? sendPackets = null)
    {
        _send = send;
        _sendPackets = sendPackets;
        _softwareVersion = softwareVersion;
        Muid = NewMuid();
    }

    /// <summary>Eigene Kennung für diese Sitzung (zufällig).</summary>
    public uint Muid { get; private set; }

    /// <summary>Die gefundenen Geräte.</summary>
    public IReadOnlyList<InquiredDevice> Devices
    {
        get
        {
            lock (_gate)
            {
                return [.. _devices.Values];
            }
        }
    }

    /// <summary>Angaben zu einem Gerät haben sich geändert (Thread des MIDI-Eingangs).</summary>
    public event EventHandler? DevicesChanged;

    private CapabilityCategories OwnCategories => CapabilityCategories.Profiles | CapabilityCategories.Properties | (_sendPackets is null ? CapabilityCategories.None : CapabilityCategories.ProcessInquiry);

    private static DeviceIdentity OwnIdentity => new([SystemExclusiveMessage.NonCommercialManufacturer, 0, 0], 1, 1, [2, 0, 0, 0]);

    /// <summary>Fragt, welche Geräte da sind; die Antworten füllen <see cref="Devices"/>.</summary>
    public void Discover()
    {
        lock (_gate)
        {
            _devices.Clear();
            _requests.Clear();
            _inboundBodies.Clear();
        }

        Send(CapabilityInquiryType.Discovery, CapabilityInquiry.BroadcastMuid, CapabilityInquiry.DiscoveryPayload(OwnIdentity, OwnCategories, MaximumMessageBytes, 0, isReply: false));
    }

    /// <summary>Meldet die eigene Kennung ab (beim Schließen des Anschlusses).</summary>
    public void Leave()
    {
        byte[] own = new byte[4];
        CapabilityInquiry.WriteNumber(own, Muid);
        Send(CapabilityInquiryType.InvalidateMuid, CapabilityInquiry.BroadcastMuid, own);
    }

    /// <summary>Schaltet ein Profil eines Geräts ein oder aus; das Gerät bestätigt mit einer Meldung.</summary>
    public void SetProfile(InquiredDevice device, DeviceProfile profile, bool isEnabled)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(profile);

        // Kanalzahl: ein Kanal bei einem Kanalprofil, sonst 0.
        byte[] payload = [.. profile.Identifier, (byte)(isEnabled && profile.DeviceIdentifier < 16 ? 1 : 0), 0];
        Send(isEnabled ? CapabilityInquiryType.SetProfileOn : CapabilityInquiryType.SetProfileOff, device.Muid, payload, profile.DeviceIdentifier);
    }

    /// <summary>
    /// Bittet ein Gerät um den Stand seiner Regler. Die Werte kommen als gewöhnliche Kanalnachrichten an und wirken wie
    /// eben bewegt; gehaltene Noten werden nicht angefordert.
    /// </summary>
    public void RequestReport(InquiredDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        Send(CapabilityInquiryType.MessageReport, device.Muid, [FullReport, 0, 0, (byte)ReportedChannelMessages.All, 0]);
    }

    /// <summary>Liest eine Eigenschaft eines Geräts; der Inhalt erscheint in <see cref="InquiredDevice.Properties"/>.</summary>
    public void RequestProperty(uint deviceMuid, string resource)
    {
        int request;
        lock (_gate)
        {
            if (!_devices.ContainsKey(deviceMuid))
            {
                return;
            }

            request = NextRequest();
            _requests[(deviceMuid, request)] = new PendingRequest(resource);
        }

        Send(CapabilityInquiryType.GetProperty, deviceMuid, CapabilityInquiry.PropertyPayloads(request, "{\"resource\":" + JsonSerializer.Serialize(resource) + "}", string.Empty, 512)[0]);
    }

    /// <summary>Setzt eine Eigenschaft eines Geräts (JSON).</summary>
    public void SetProperty(uint deviceMuid, string resource, string json)
    {
        int request;
        int maximumBytes;
        lock (_gate)
        {
            if (!_devices.TryGetValue(deviceMuid, out InquiredDevice? device))
            {
                return;
            }

            request = NextRequest();
            maximumBytes = device.MaximumMessageBytes;
        }

        foreach (byte[] payload in CapabilityInquiry.PropertyPayloads(request, "{\"resource\":" + JsonSerializer.Serialize(resource) + "}", json, maximumBytes))
        {
            Send(CapabilityInquiryType.SetProperty, deviceMuid, payload);
        }
    }

    /// <summary>Verarbeitet eine empfangene Nachricht; false, wenn sie nicht zu MIDI-CI gehört.</summary>
    /// <param name="message">Die Nachricht.</param>
    /// <param name="host">Was sich am Anschluss berichten und umstellen lässt; null = nichts.</param>
    public bool Handle(SystemExclusiveMessage message, ICapabilityInquiryHost? host = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!message.IsCapabilityInquiry || CapabilityInquiry.Parse(message.Data) is not { } inquiry)
        {
            return false;
        }

        if (inquiry.Source == Muid)
        {
            // Dieselbe Kennung bei einem anderen Gerät (oder das eigene Echo): neue Kennung, wenn jemand sie benutzt.
            if (inquiry.Type == CapabilityInquiryType.DiscoveryReply)
            {
                Leave();
                Muid = NewMuid();
            }

            return true;
        }

        if (inquiry.Destination != Muid && inquiry.Destination != CapabilityInquiry.BroadcastMuid)
        {
            return true;
        }

        switch (inquiry.Type)
        {
            case CapabilityInquiryType.Discovery:
                int outputPath = CapabilityInquiry.ReadDiscovery(inquiry.Payload)?.OutputPath ?? 0;
                Send(CapabilityInquiryType.DiscoveryReply, inquiry.Source, CapabilityInquiry.DiscoveryPayload(OwnIdentity, OwnCategories, MaximumMessageBytes, outputPath, isReply: true));
                break;
            case CapabilityInquiryType.DiscoveryReply:
                AcceptDevice(inquiry);
                break;
            case CapabilityInquiryType.InvalidateMuid when inquiry.Payload.Length >= 4:
                RemoveDevice(CapabilityInquiry.ReadNumber(inquiry.Payload.AsSpan(0, 4)));
                break;
            case CapabilityInquiryType.EndpointInquiry:
                byte[] instance = Encoding.ASCII.GetBytes("AF.MIXER");
                Send(CapabilityInquiryType.EndpointReply, inquiry.Source, [0, (byte)instance.Length, 0, .. instance]);
                break;
            case CapabilityInquiryType.EndpointReply:
                ReadEndpoint(inquiry);
                break;
            case CapabilityInquiryType.ProfileInquiry:
                answerProfileInquiry(inquiry, host);
                break;
            case CapabilityInquiryType.SetProfileOn or CapabilityInquiryType.SetProfileOff:
                switchOwnProfile(inquiry, host);
                break;
            case CapabilityInquiryType.ProfileDetailsInquiry:
                answerProfileDetails(inquiry, host);
                break;
            case CapabilityInquiryType.ProcessCapabilities when host is not null && _sendPackets is not null:
                // Bit 0: Bericht über den Stand der Regler.
                Send(CapabilityInquiryType.ProcessCapabilitiesReply, inquiry.Source, [1]);
                break;
            case CapabilityInquiryType.MessageReport when host is not null && _sendPackets is not null && inquiry.Payload.Length >= 5:
                sendReport(inquiry, host, _sendPackets);
                break;
            case CapabilityInquiryType.ProcessCapabilitiesReply when inquiry.Payload.Length > 0:
                Change(inquiry.Source, device => device with { SupportsMessageReport = (inquiry.Payload[0] & 1) != 0 });
                break;
            case CapabilityInquiryType.ProfileInquiryReply:
                ReadProfiles(inquiry);
                break;
            case CapabilityInquiryType.ProfileEnabled or CapabilityInquiryType.ProfileDisabled or CapabilityInquiryType.ProfileAdded or CapabilityInquiryType.ProfileRemoved:
                UpdateProfile(inquiry);
                break;
            case CapabilityInquiryType.PropertyCapabilities:
                // Eine Anfrage zur Zeit, Fassung 0.0 des Austauschs.
                Send(CapabilityInquiryType.PropertyCapabilitiesReply, inquiry.Source, [1, 0, 0]);
                break;
            case CapabilityInquiryType.PropertyCapabilitiesReply:
                RequestProperty(inquiry.Source, "ResourceList");
                break;
            case CapabilityInquiryType.GetProperty:
                AnswerProperty(inquiry);
                break;
            case CapabilityInquiryType.GetPropertyReply:
                ReadPropertyReply(inquiry);
                break;
            case CapabilityInquiryType.SetProperty or CapabilityInquiryType.Subscription:
                RefuseProperty(inquiry);
                break;
            case CapabilityInquiryType.NotAcknowledge or CapabilityInquiryType.Acknowledge or CapabilityInquiryType.SetPropertyReply or CapabilityInquiryType.SubscriptionReply
                or CapabilityInquiryType.PropertyNotify or CapabilityInquiryType.ProcessCapabilitiesReply or CapabilityInquiryType.MessageReportReply or CapabilityInquiryType.MessageReportEnd
                or CapabilityInquiryType.ProfileDetailsReply or CapabilityInquiryType.ProfileSpecificData:
                break;
            default:
                // Fragen, die AF.MIXER nicht beantwortet, ausdrücklich ablehnen – sonst wartet das Gerät vergeblich.
                if (inquiry.Destination == Muid)
                {
                    Send(CapabilityInquiryType.NotAcknowledge, inquiry.Source, CapabilityInquiry.AcknowledgePayload(inquiry.Type, NotSupportedStatus), inquiry.DeviceIdentifier);
                }

                break;
        }

        return true;
    }

    private static uint NewMuid() => (uint)Random.Shared.NextInt64(1, CapabilityInquiry.ReservedMuidStart);

    private void Send(CapabilityInquiryType type, uint destination, byte[] payload, int deviceIdentifier = CapabilityInquiry.FunctionBlock)
        => _send(CapabilityInquiry.Build(type, Muid, destination, payload, deviceIdentifier));

    private int NextRequest() => _nextRequest = (_nextRequest + 1) & 0x7F;

    private void AcceptDevice(CapabilityInquiryMessage inquiry)
    {
        if (CapabilityInquiry.ReadDiscovery(inquiry.Payload) is not { } discovery)
        {
            return;
        }

        lock (_gate)
        {
            _devices[inquiry.Source] = new InquiredDevice(inquiry.Source, discovery.Identity, discovery.Categories, Math.Max(128, discovery.MaximumMessageBytes));
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
        if (inquiry.Version >= CapabilityInquiry.CurrentVersion)
        {
            Send(CapabilityInquiryType.EndpointInquiry, inquiry.Source, [0]);
        }

        if (discovery.Categories.HasFlag(CapabilityCategories.Profiles))
        {
            Send(CapabilityInquiryType.ProfileInquiry, inquiry.Source, []);
        }

        if (discovery.Categories.HasFlag(CapabilityCategories.Properties))
        {
            Send(CapabilityInquiryType.PropertyCapabilities, inquiry.Source, [1, 0, 0]);
        }

        if (discovery.Categories.HasFlag(CapabilityCategories.ProcessInquiry))
        {
            Send(CapabilityInquiryType.ProcessCapabilities, inquiry.Source, []);
        }
    }

    // MPE liegt auf Kanal 1. Wer den ganzen Funktionsblock fragt, bekommt erst die Antwort des Kanals, dann die des Blocks.
    private void answerProfileInquiry(CapabilityInquiryMessage inquiry, ICapabilityInquiryHost? host)
    {
        bool asksEverything = inquiry.DeviceIdentifier == CapabilityInquiry.FunctionBlock;
        if (host is not null && (asksEverything || inquiry.DeviceIdentifier == MpeProfile.ManagerChannel))
        {
            byte[] payload = host.MpeMemberChannels > 0 ? [1, 0, .. MpeProfile.Identifier, 0, 0] : [0, 0, 1, 0, .. MpeProfile.Identifier];
            Send(CapabilityInquiryType.ProfileInquiryReply, inquiry.Source, payload, MpeProfile.ManagerChannel);
            if (!asksEverything)
            {
                return;
            }
        }

        Send(CapabilityInquiryType.ProfileInquiryReply, inquiry.Source, [0, 0, 0, 0], inquiry.DeviceIdentifier);
    }

    private void switchOwnProfile(CapabilityInquiryMessage inquiry, ICapabilityInquiryHost? host)
    {
        if (host is null || inquiry.DeviceIdentifier != MpeProfile.ManagerChannel || !MpeProfile.Matches(inquiry.Payload))
        {
            refuseProfile(inquiry);
            return;
        }

        int previousChannels = host.MpeMemberChannels > 0 ? host.MpeMemberChannels + 1 : 0;
        bool turnsOn = inquiry.Type == CapabilityInquiryType.SetProfileOn;
        int channels = previousChannels;
        if (turnsOn)
        {
            // Die Kanalzahl zählt den Hauptkanal mit; ältere Geräte nennen keine, dann gilt die größte Zone.
            int requested = inquiry.Payload.Length >= 7 ? (int)CapabilityInquiry.ReadNumber(inquiry.Payload.AsSpan(5, 2)) : 0;
            channels = requested < 2 ? MpeProfile.MaximumChannels : Math.Min(requested, MpeProfile.MaximumChannels);
        }

        host.SetMpeZone(turnsOn ? channels - 1 : 0);
        Send(
            turnsOn ? CapabilityInquiryType.ProfileEnabled : CapabilityInquiryType.ProfileDisabled,
            CapabilityInquiry.BroadcastMuid,
            [.. MpeProfile.Identifier, (byte)channels, 0],
            MpeProfile.ManagerChannel);
    }

    private void answerProfileDetails(CapabilityInquiryMessage inquiry, ICapabilityInquiryHost? host)
    {
        const int ChannelCountTarget = 0;
        const int FeaturesTarget = 1;
        int target = inquiry.Payload.Length > CapabilityInquiry.ProfileIdentifierBytes ? inquiry.Payload[CapabilityInquiry.ProfileIdentifierBytes] : -1;
        if (host is null || inquiry.DeviceIdentifier != MpeProfile.ManagerChannel || !MpeProfile.Matches(inquiry.Payload) || target is not (ChannelCountTarget or FeaturesTarget))
        {
            refuseProfile(inquiry);
            return;
        }

        int channels = host.MpeMemberChannels > 0 ? host.MpeMemberChannels + 1 : 0;
        ReadOnlySpan<byte> details = target == ChannelCountTarget ? [(byte)channels, 0, MpeProfile.MaximumChannels, 0] : MpeProfile.SupportedFeatures;
        Send(CapabilityInquiryType.ProfileDetailsReply, inquiry.Source, [.. MpeProfile.Identifier, (byte)target, (byte)details.Length, 0, .. details], inquiry.DeviceIdentifier);
    }

    // Ablehnung mit der Kennung des Profils in den Einzelheiten.
    private void refuseProfile(CapabilityInquiryMessage inquiry)
    {
        byte[] payload = CapabilityInquiry.AcknowledgePayload(inquiry.Type, UnsupportedProfileStatus);
        inquiry.Payload.AsSpan(0, Math.Min(CapabilityInquiry.ProfileIdentifierBytes, inquiry.Payload.Length)).CopyTo(payload.AsSpan(3));
        Send(CapabilityInquiryType.NotAcknowledge, inquiry.Source, payload, inquiry.DeviceIdentifier);
    }

    // Process Inquiry: Anfang mit den Arten, die wirklich kommen, dann die Werte als Kanalnachrichten, dann das Ende.
    private void sendReport(CapabilityInquiryMessage inquiry, ICapabilityInquiryHost host, Action<uint[]> sendPackets)
    {
        MessageReportRequest request = new(
            inquiry.Payload[0],
            (ReportedChannelMessages)inquiry.Payload[3] & ReportedChannelMessages.All,
            (ReportedNoteMessages)inquiry.Payload[4] & ReportedNoteMessages.All,
            inquiry.DeviceIdentifier < 16 ? inquiry.DeviceIdentifier : null);
        Send(CapabilityInquiryType.MessageReportReply, inquiry.Source, [0, 0, (byte)request.ChannelMessages, (byte)request.NoteMessages], inquiry.DeviceIdentifier);
        uint[] report = host.Report(request);
        if (report.Length > 0)
        {
            sendPackets(report);
        }

        Send(CapabilityInquiryType.MessageReportEnd, inquiry.Source, [], inquiry.DeviceIdentifier);
    }

    private void RemoveDevice(uint muid)
    {
        bool isRemoved;
        lock (_gate)
        {
            isRemoved = _devices.Remove(muid);
        }

        if (isRemoved)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ReadEndpoint(CapabilityInquiryMessage inquiry)
    {
        ReadOnlySpan<byte> payload = inquiry.Payload;
        if (payload.Length < 3 || payload[0] != 0)
        {
            return;
        }

        int length = Math.Min((int)CapabilityInquiry.ReadNumber(payload[1..3]), payload.Length - 3);
        string instance = Encoding.ASCII.GetString(payload.Slice(3, length));
        Change(inquiry.Source, device => device with { ProductInstance = instance });
    }

    private void ReadProfiles(CapabilityInquiryMessage inquiry)
    {
        List<DeviceProfile> profiles = [];
        int position = 0;
        foreach (bool isEnabled in (ReadOnlySpan<bool>)[true, false])
        {
            if (inquiry.Payload.Length < position + 2)
            {
                break;
            }

            int count = (int)CapabilityInquiry.ReadNumber(inquiry.Payload.AsSpan(position, 2));
            position += 2;
            for (int profileIndex = 0; profileIndex < count && position + CapabilityInquiry.ProfileIdentifierBytes <= inquiry.Payload.Length; profileIndex++)
            {
                profiles.Add(new DeviceProfile(inquiry.Payload.AsSpan(position, CapabilityInquiry.ProfileIdentifierBytes).ToArray(), inquiry.DeviceIdentifier, isEnabled));
                position += CapabilityInquiry.ProfileIdentifierBytes;
            }
        }

        // Jeder Kanal antwortet einzeln: nur die Profile desselben Geltungsbereichs ersetzen.
        Change(inquiry.Source, device => device with { Profiles = [.. device.Profiles.Where(profile => profile.DeviceIdentifier != inquiry.DeviceIdentifier), .. profiles] });
    }

    private void UpdateProfile(CapabilityInquiryMessage inquiry)
    {
        if (inquiry.Payload.Length < CapabilityInquiry.ProfileIdentifierBytes)
        {
            return;
        }

        byte[] identifier = inquiry.Payload[..CapabilityInquiry.ProfileIdentifierBytes];
        Change(inquiry.Source, device =>
        {
            List<DeviceProfile> profiles = [.. device.Profiles];
            int index = profiles.FindIndex(profile => profile.DeviceIdentifier == inquiry.DeviceIdentifier && profile.Identifier.AsSpan().SequenceEqual(identifier));
            if (inquiry.Type == CapabilityInquiryType.ProfileRemoved)
            {
                if (index >= 0)
                {
                    profiles.RemoveAt(index);
                }
            }
            else
            {
                DeviceProfile updated = new(identifier, inquiry.DeviceIdentifier, inquiry.Type == CapabilityInquiryType.ProfileEnabled);
                if (index >= 0)
                {
                    profiles[index] = updated;
                }
                else
                {
                    profiles.Add(updated);
                }
            }

            return device with { Profiles = profiles };
        });
    }

    private void AnswerProperty(CapabilityInquiryMessage inquiry)
    {
        if (CapabilityInquiry.ReadProperty(inquiry.Payload) is not { } chunk)
        {
            Send(CapabilityInquiryType.NotAcknowledge, inquiry.Source, CapabilityInquiry.AcknowledgePayload(inquiry.Type, MalformedStatus));
            return;
        }

        (int status, string body) = ResourceOf(chunk.Header) switch
        {
            "ResourceList" => (200, "[{\"resource\":\"DeviceInfo\"}]"),
            "DeviceInfo" => (200, OwnDeviceInfo + JsonSerializer.Serialize(_softwareVersion) + "}"),
            _ => (404, string.Empty),
        };
        int maximumBytes;
        lock (_gate)
        {
            maximumBytes = _devices.TryGetValue(inquiry.Source, out InquiredDevice? device) ? device.MaximumMessageBytes : 512;
        }

        foreach (byte[] payload in CapabilityInquiry.PropertyPayloads(chunk.RequestIdentifier, "{\"status\":" + status.ToString(CultureInfo.InvariantCulture) + "}", body, maximumBytes))
        {
            Send(CapabilityInquiryType.GetPropertyReply, inquiry.Source, payload);
        }
    }

    // AF.MIXER hat keine Eigenschaften, die sich setzen oder abonnieren lassen.
    private void RefuseProperty(CapabilityInquiryMessage inquiry)
    {
        if (CapabilityInquiry.ReadProperty(inquiry.Payload) is { } chunk && chunk.ChunkNumber >= chunk.ChunkCount)
        {
            CapabilityInquiryType reply = inquiry.Type == CapabilityInquiryType.SetProperty ? CapabilityInquiryType.SetPropertyReply : CapabilityInquiryType.SubscriptionReply;
            Send(reply, inquiry.Source, CapabilityInquiry.PropertyPayloads(chunk.RequestIdentifier, "{\"status\":405}", string.Empty, 512)[0]);
        }
    }

    private void ReadPropertyReply(CapabilityInquiryMessage inquiry)
    {
        if (CapabilityInquiry.ReadProperty(inquiry.Payload) is not { } chunk)
        {
            return;
        }

        (uint, int) key = (inquiry.Source, chunk.RequestIdentifier);
        string resource;
        string body;
        lock (_gate)
        {
            if (!_requests.TryGetValue(key, out PendingRequest? request))
            {
                return;
            }

            if (chunk.ChunkNumber <= 1)
            {
                request.Header = chunk.Header;
                _inboundBodies[key] = [];
            }

            if (!_inboundBodies.TryGetValue(key, out List<byte>? bytes) || bytes.Count + chunk.Body.Length > MaximumPropertyBytes)
            {
                _requests.Remove(key);
                _inboundBodies.Remove(key);
                return;
            }

            bytes.AddRange(chunk.Body);
            if (chunk.ChunkCount == 0 || chunk.ChunkNumber < chunk.ChunkCount)
            {
                return;
            }

            _requests.Remove(key);
            _inboundBodies.Remove(key);
            if (HeaderValue(request.Header, "status") is { } status && !status.StartsWith('2'))
            {
                return;
            }

            byte[] content = [.. bytes];
            resource = request.Resource;
            body = Encoding.UTF8.GetString(string.Equals(HeaderValue(request.Header, "mutualEncoding"), "Mcoded7", StringComparison.OrdinalIgnoreCase) ? CapabilityInquiry.DecodeMcoded7(content) : content);
        }

        Change(inquiry.Source, device => device with { Properties = new Dictionary<string, string>(device.Properties) { [resource] = body } });
        if (resource == "ResourceList")
        {
            foreach (string known in knownResources.Where(known => body.Contains('"' + known + '"', StringComparison.Ordinal)))
            {
                RequestProperty(inquiry.Source, known);
            }
        }
    }

    private void Change(uint muid, Func<InquiredDevice, InquiredDevice> change)
    {
        lock (_gate)
        {
            if (!_devices.TryGetValue(muid, out InquiredDevice? device))
            {
                return;
            }

            _devices[muid] = change(device);
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string ResourceOf(string header) => HeaderValue(header, "resource") ?? string.Empty;

    private static string? HeaderValue(string header, string name)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(header);
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty(name, out JsonElement value) ? value.ToString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class PendingRequest(string resource)
    {
        public string Resource { get; } = resource;

        public string Header { get; set; } = string.Empty;
    }
}
