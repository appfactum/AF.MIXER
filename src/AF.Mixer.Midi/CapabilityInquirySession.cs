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
/// und antwortet als Gegenstelle auf dieselben Fragen. Thread-sicher; gesendet wird über die übergebene Funktion.
/// </summary>
public sealed class CapabilityInquirySession
{
    /// <summary>Größte Nachricht, die AF.MIXER annimmt.</summary>
    public const int MaximumMessageBytes = 64 * 1024;

    private const int NotSupportedStatus = 0x01;
    private const int MalformedStatus = 0x41;
    private const int MaximumPropertyBytes = 8 * 1024 * 1024;
    private const string OwnDeviceInfo = "{\"manufacturerId\":[125,0,0],\"familyId\":[1,0],\"modelId\":[1,0],\"versionId\":[2,0,0,0],\"manufacturer\":\"Heiko Mueller, Softwareentwicklung\",\"family\":\"AF.MIXER\",\"model\":\"AF.MIXER\",\"version\":";
    private static readonly string[] knownResources = ["DeviceInfo", "ChannelList", "ProgramList"];

    private readonly Lock _gate = new();
    private readonly Action<byte[]> _send;
    private readonly string _softwareVersion;
    private readonly Dictionary<uint, InquiredDevice> _devices = [];
    private readonly Dictionary<(uint Muid, int Request), PendingRequest> _requests = [];
    private readonly Dictionary<(uint Muid, int Request), List<byte>> _inboundBodies = [];
    private int _nextRequest;

    /// <summary>Erzeugt ein Gespräch.</summary>
    /// <param name="send">Sendet eine Nachricht mit Rahmen F0 … F7.</param>
    /// <param name="softwareVersion">Eigener Softwarestand (für „DeviceInfo“).</param>
    public CapabilityInquirySession(Action<byte[]> send, string softwareVersion)
    {
        _send = send;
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

        Send(CapabilityInquiryType.Discovery, CapabilityInquiry.BroadcastMuid, CapabilityInquiry.DiscoveryPayload(OwnIdentity, CapabilityCategories.Profiles | CapabilityCategories.Properties, MaximumMessageBytes, 0, isReply: false));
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
    public bool Handle(SystemExclusiveMessage message)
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
                Send(CapabilityInquiryType.DiscoveryReply, inquiry.Source, CapabilityInquiry.DiscoveryPayload(OwnIdentity, CapabilityCategories.Profiles | CapabilityCategories.Properties, MaximumMessageBytes, outputPath, isReply: true));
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
                // AF.MIXER bietet selbst keine Profile an.
                Send(CapabilityInquiryType.ProfileInquiryReply, inquiry.Source, [0, 0, 0, 0], inquiry.DeviceIdentifier);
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
