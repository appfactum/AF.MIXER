using System.Text;

namespace AF.Mixer.Midi;

/// <summary>Nachrichtenarten der MIDI Capability Inquiry (MIDI-CI 1.2).</summary>
public enum CapabilityInquiryType
{
    /// <summary>Welche Profile gibt es?</summary>
    ProfileInquiry = 0x20,

    /// <summary>Antwort: ein- und ausgeschaltete Profile.</summary>
    ProfileInquiryReply = 0x21,

    /// <summary>Profil einschalten.</summary>
    SetProfileOn = 0x22,

    /// <summary>Profil ausschalten.</summary>
    SetProfileOff = 0x23,

    /// <summary>Meldung: Profil ist ein.</summary>
    ProfileEnabled = 0x24,

    /// <summary>Meldung: Profil ist aus.</summary>
    ProfileDisabled = 0x25,

    /// <summary>Meldung: Profil ist neu.</summary>
    ProfileAdded = 0x26,

    /// <summary>Meldung: Profil ist weggefallen.</summary>
    ProfileRemoved = 0x27,

    /// <summary>Frage nach Einzelheiten eines Profils.</summary>
    ProfileDetailsInquiry = 0x28,

    /// <summary>Antwort mit Einzelheiten eines Profils.</summary>
    ProfileDetailsReply = 0x29,

    /// <summary>Daten, deren Bedeutung das Profil festlegt.</summary>
    ProfileSpecificData = 0x2F,

    /// <summary>Kann das Gerät Eigenschaften austauschen?</summary>
    PropertyCapabilities = 0x30,

    /// <summary>Antwort darauf.</summary>
    PropertyCapabilitiesReply = 0x31,

    /// <summary>Eigenschaft lesen.</summary>
    GetProperty = 0x34,

    /// <summary>Antwort: Inhalt der Eigenschaft.</summary>
    GetPropertyReply = 0x35,

    /// <summary>Eigenschaft setzen.</summary>
    SetProperty = 0x36,

    /// <summary>Antwort auf das Setzen.</summary>
    SetPropertyReply = 0x37,

    /// <summary>Änderungen einer Eigenschaft abonnieren bzw. melden.</summary>
    Subscription = 0x38,

    /// <summary>Antwort auf ein Abonnement.</summary>
    SubscriptionReply = 0x39,

    /// <summary>Hinweis zu einem laufenden Austausch.</summary>
    PropertyNotify = 0x3F,

    /// <summary>Kann das Gerät über seinen Zustand berichten?</summary>
    ProcessCapabilities = 0x40,

    /// <summary>Antwort darauf.</summary>
    ProcessCapabilitiesReply = 0x41,

    /// <summary>Bitte um einen Bericht der aktuellen Werte.</summary>
    MessageReport = 0x42,

    /// <summary>Antwort: Der Bericht folgt.</summary>
    MessageReportReply = 0x43,

    /// <summary>Ende des Berichts.</summary>
    MessageReportEnd = 0x44,

    /// <summary>Wer ist da?</summary>
    Discovery = 0x70,

    /// <summary>Antwort eines Geräts mit Hersteller und Fähigkeiten.</summary>
    DiscoveryReply = 0x71,

    /// <summary>Frage nach Angaben zum Endpunkt.</summary>
    EndpointInquiry = 0x72,

    /// <summary>Antwort mit Angaben zum Endpunkt.</summary>
    EndpointReply = 0x73,

    /// <summary>Bestätigung.</summary>
    Acknowledge = 0x7D,

    /// <summary>Kennung ist ungültig geworden.</summary>
    InvalidateMuid = 0x7E,

    /// <summary>Ablehnung.</summary>
    NotAcknowledge = 0x7F,
}

/// <summary>Was ein Gerät über MIDI-CI kann.</summary>
[Flags]
public enum CapabilityCategories
{
    /// <summary>Nichts.</summary>
    None = 0,

    /// <summary>Profile.</summary>
    Profiles = 0x04,

    /// <summary>Austausch von Eigenschaften.</summary>
    Properties = 0x08,

    /// <summary>Bericht über den Zustand.</summary>
    ProcessInquiry = 0x10,
}

/// <summary>Hersteller und Modell eines Geräts.</summary>
/// <param name="Manufacturer">Herstellerkennung (drei Byte).</param>
/// <param name="Family">Gerätefamilie.</param>
/// <param name="Model">Modell.</param>
/// <param name="Revision">Softwarestand (vier Byte).</param>
public sealed record DeviceIdentity(byte[] Manufacturer, int Family, int Model, byte[] Revision)
{
    /// <summary>Herstellername; Ein-Byte-Kennungen stehen im ersten Byte.</summary>
    public string ManufacturerName => SystemExclusiveMessage.ManufacturerName(Manufacturer);
}

/// <summary>Daten eines Eigenschaften-Austauschs (ein Teilstück).</summary>
/// <param name="RequestIdentifier">Nummer der Anfrage.</param>
/// <param name="Header">Kopf (JSON).</param>
/// <param name="ChunkCount">Zahl der Teilstücke (0 = noch unbekannt).</param>
/// <param name="ChunkNumber">Nummer dieses Teilstücks ab 1.</param>
/// <param name="Body">Inhalt dieses Teilstücks.</param>
public sealed record PropertyChunk(int RequestIdentifier, string Header, int ChunkCount, int ChunkNumber, byte[] Body);

/// <summary>Eine gelesene MIDI-CI-Nachricht: gemeinsamer Kopf und Nutzdaten.</summary>
/// <param name="Type">Art.</param>
/// <param name="DeviceIdentifier">Ziel: 0 … 15 Kanal, 0x7E Gruppe, 0x7F Funktionsblock.</param>
/// <param name="Version">Fassung des Nachrichtenformats.</param>
/// <param name="Source">Kennung (MUID) des Absenders.</param>
/// <param name="Destination">Kennung des Empfängers.</param>
/// <param name="Payload">Daten nach dem gemeinsamen Kopf.</param>
public sealed record CapabilityInquiryMessage(CapabilityInquiryType Type, int DeviceIdentifier, int Version, uint Source, uint Destination, byte[] Payload);

/// <summary>Lesen und Schreiben von MIDI-CI-Nachrichten.</summary>
public static class CapabilityInquiry
{
    /// <summary>Empfänger „alle“.</summary>
    public const uint BroadcastMuid = 0x0FFF_FFFF;

    /// <summary>Ab hier sind Kennungen reserviert.</summary>
    public const uint ReservedMuidStart = 0x0FFF_FF00;

    /// <summary>Ziel „ganzer Funktionsblock“.</summary>
    public const int FunctionBlock = 0x7F;

    /// <summary>Fassung des Nachrichtenformats von MIDI-CI 1.2.</summary>
    public const int CurrentVersion = 2;

    /// <summary>Länge einer Profilkennung.</summary>
    public const int ProfileIdentifierBytes = 5;

    private const int HeaderBytes = 13;

    /// <summary>Liest eine Nachricht (ohne F0/F7); null, wenn es keine gültige MIDI-CI-Nachricht ist.</summary>
    public static CapabilityInquiryMessage? Parse(ReadOnlySpan<byte> data)
        => data.Length >= HeaderBytes && data[0] == SystemExclusiveMessage.UniversalNonRealTime && data[2] == 0x0D
            ? new CapabilityInquiryMessage((CapabilityInquiryType)data[3], data[1], data[4], ReadNumber(data[5..9]), ReadNumber(data[9..13]), data[HeaderBytes..].ToArray())
            : null;

    /// <summary>Schreibt eine Nachricht mit Rahmen F0 … F7.</summary>
    public static byte[] Build(CapabilityInquiryType type, uint source, uint destination, ReadOnlySpan<byte> payload, int deviceIdentifier = FunctionBlock)
    {
        byte[] message = new byte[HeaderBytes + payload.Length + 2];
        message[0] = 0xF0;
        message[1] = SystemExclusiveMessage.UniversalNonRealTime;
        message[2] = (byte)deviceIdentifier;
        message[3] = 0x0D;
        message[4] = (byte)type;
        message[5] = CurrentVersion;
        WriteNumber(message.AsSpan(6, 4), source);
        WriteNumber(message.AsSpan(10, 4), destination);
        payload.CopyTo(message.AsSpan(HeaderBytes + 1));
        message[^1] = 0xF7;
        return message;
    }

    /// <summary>Nutzdaten von „Wer ist da?“ und der Antwort darauf.</summary>
    /// <param name="identity">Eigene Angaben.</param>
    /// <param name="categories">Eigene Fähigkeiten.</param>
    /// <param name="maximumMessageBytes">Größte Nachricht, die empfangen werden kann.</param>
    /// <param name="outputPath">Ausgangspfad (wird in der Antwort zurückgegeben).</param>
    /// <param name="isReply">True: mit Nummer des Funktionsblocks (0x7F = ohne).</param>
    public static byte[] DiscoveryPayload(DeviceIdentity identity, CapabilityCategories categories, int maximumMessageBytes, int outputPath, bool isReply)
    {
        ArgumentNullException.ThrowIfNull(identity);
        byte[] payload = new byte[isReply ? 18 : 17];
        identity.Manufacturer.CopyTo(payload, 0);
        WriteNumber(payload.AsSpan(3, 2), (uint)identity.Family);
        WriteNumber(payload.AsSpan(5, 2), (uint)identity.Model);
        identity.Revision.CopyTo(payload, 7);
        payload[11] = (byte)categories;
        WriteNumber(payload.AsSpan(12, 4), (uint)maximumMessageBytes);
        payload[16] = (byte)(outputPath & 0x7F);
        if (isReply)
        {
            payload[17] = 0x7F;
        }

        return payload;
    }

    /// <summary>Liest die Angaben aus „Wer ist da?“ bzw. der Antwort; null bei zu kurzen Daten.</summary>
    public static (DeviceIdentity Identity, CapabilityCategories Categories, int MaximumMessageBytes, int OutputPath)? ReadDiscovery(ReadOnlySpan<byte> payload)
        => payload.Length < 16
            ? null
            : (new DeviceIdentity(payload[..3].ToArray(), (int)ReadNumber(payload[3..5]), (int)ReadNumber(payload[5..7]), payload[7..11].ToArray()),
                (CapabilityCategories)payload[11],
                (int)ReadNumber(payload[12..16]),
                payload.Length > 16 ? payload[16] : 0);

    /// <summary>Liest ein Teilstück eines Eigenschaften-Austauschs; null bei fehlerhaften Längen.</summary>
    public static PropertyChunk? ReadProperty(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 9)
        {
            return null;
        }

        int headerLength = (int)ReadNumber(payload[1..3]);
        int position = 3 + headerLength;
        if (payload.Length < position + 6)
        {
            return null;
        }

        int dataLength = (int)ReadNumber(payload.Slice(position + 4, 2));
        return payload.Length < position + 6 + dataLength
            ? null
            : new PropertyChunk(
                payload[0],
                Encoding.ASCII.GetString(payload.Slice(3, headerLength)),
                (int)ReadNumber(payload.Slice(position, 2)),
                (int)ReadNumber(payload.Slice(position + 2, 2)),
                payload.Slice(position + 6, dataLength).ToArray());
    }

    /// <summary>
    /// Schreibt einen Eigenschaften-Austausch als Nutzdaten, geteilt auf Nachrichten bis <paramref name="maximumMessageBytes"/>.
    /// Zeichen außerhalb von ASCII werden wie in JSON üblich als \uXXXX geschrieben.
    /// </summary>
    public static IReadOnlyList<byte[]> PropertyPayloads(int requestIdentifier, string header, string body, int maximumMessageBytes)
    {
        byte[] headerBytes = Encoding.ASCII.GetBytes(EscapeJson(header));
        byte[] bodyBytes = Encoding.ASCII.GetBytes(EscapeJson(body));
        int room = Math.Clamp(maximumMessageBytes - HeaderBytes - 2 - 9 - headerBytes.Length, 64, 0x3FFF);
        int chunkCount = Math.Max(1, (bodyBytes.Length + room - 1) / room);
        List<byte[]> payloads = new(chunkCount);
        for (int chunkIndex = 0; chunkIndex < chunkCount; chunkIndex++)
        {
            // Der Kopf steht nur im ersten Teilstück.
            ReadOnlySpan<byte> chunkHeader = chunkIndex == 0 ? headerBytes : [];
            ReadOnlySpan<byte> chunk = bodyBytes.AsSpan(chunkIndex * room, Math.Min(room, bodyBytes.Length - (chunkIndex * room)));
            byte[] payload = new byte[9 + chunkHeader.Length + chunk.Length];
            payload[0] = (byte)(requestIdentifier & 0x7F);
            WriteNumber(payload.AsSpan(1, 2), (uint)chunkHeader.Length);
            chunkHeader.CopyTo(payload.AsSpan(3));
            int position = 3 + chunkHeader.Length;
            WriteNumber(payload.AsSpan(position, 2), (uint)chunkCount);
            WriteNumber(payload.AsSpan(position + 2, 2), (uint)(chunkIndex + 1));
            WriteNumber(payload.AsSpan(position + 4, 2), (uint)chunk.Length);
            chunk.CopyTo(payload.AsSpan(position + 6));
            payloads.Add(payload);
        }

        return payloads;
    }

    /// <summary>Nutzdaten einer Ablehnung oder Bestätigung.</summary>
    public static byte[] AcknowledgePayload(CapabilityInquiryType originalType, int statusCode) => [(byte)originalType, (byte)statusCode, 0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>Entpackt „Mcoded7“ (acht 7-Bit-Bytes tragen sieben 8-Bit-Bytes).</summary>
    public static byte[] DecodeMcoded7(ReadOnlySpan<byte> data)
    {
        List<byte> decoded = new(data.Length);
        for (int start = 0; start < data.Length; start += 8)
        {
            int highBits = data[start];
            for (int offset = 1; offset < 8 && start + offset < data.Length; offset++)
            {
                decoded.Add((byte)(data[start + offset] | (((highBits >> (7 - offset)) & 1) << 7)));
            }
        }

        return [.. decoded];
    }

    /// <summary>Zahl aus 7-Bit-Bytes, niederwertigstes zuerst.</summary>
    public static uint ReadNumber(ReadOnlySpan<byte> bytes)
    {
        uint value = 0;
        for (int position = bytes.Length - 1; position >= 0; position--)
        {
            value = (value << 7) | (uint)(bytes[position] & 0x7F);
        }

        return value;
    }

    /// <summary>Zahl als 7-Bit-Bytes, niederwertigstes zuerst.</summary>
    public static void WriteNumber(Span<byte> bytes, uint value)
    {
        for (int position = 0; position < bytes.Length; position++)
        {
            bytes[position] = (byte)((value >> (7 * position)) & 0x7F);
        }
    }

    /// <summary>Englischer Name einer Nachrichtenart, wie er in der Spezifikation steht.</summary>
    internal static string NameOf(CapabilityInquiryType type) => Enum.IsDefined(type) ? type.ToString() : "0x" + ((int)type).ToString("X2", CultureInfo.InvariantCulture);

    private static string EscapeJson(string text)
    {
        if (text.All(char.IsAscii))
        {
            return text;
        }

        StringBuilder escaped = new(text.Length + 16);
        foreach (char character in text)
        {
            if (char.IsAscii(character))
            {
                escaped.Append(character);
            }
            else
            {
                escaped.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
            }
        }

        return escaped.ToString();
    }
}
