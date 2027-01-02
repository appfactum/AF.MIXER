using System.Text;

namespace AF.Mixer.Midi;

/// <summary>Form einer empfangenen System-Exclusive-Nachricht.</summary>
public enum SystemExclusiveFormat
{
    /// <summary>Klassisch: 7-Bit-Daten zwischen F0 und F7.</summary>
    SevenBit,

    /// <summary>MIDI 2.0: 8-Bit-Daten ohne Rahmen.</summary>
    EightBit,

    /// <summary>MIDI 2.0: Mixed Data Set (große Datenmengen in Blöcken).</summary>
    MixedDataSet,
}

/// <summary>Eine vollständige System-Exclusive-Nachricht.</summary>
/// <param name="Format">Form.</param>
/// <param name="Data">Daten ohne Rahmen (kein F0/F7); bei 8 Bit ab der Herstellerkennung, beim Mixed Data Set nur die Nutzdaten.</param>
/// <param name="Group">Gruppe 0 … 15.</param>
public sealed record SystemExclusiveMessage(SystemExclusiveFormat Format, byte[] Data, int Group = 0)
{
    /// <summary>Kennung „nicht kommerziell“ (Unterricht und Eigenbau).</summary>
    public const byte NonCommercialManufacturer = 0x7D;

    /// <summary>Übergreifende Nachricht ohne Echtzeit.</summary>
    public const byte UniversalNonRealTime = 0x7E;

    /// <summary>Übergreifende Nachricht in Echtzeit.</summary>
    public const byte UniversalRealTime = 0x7F;

    /// <summary>„Identity Request“ an alle Geräte: fragt Hersteller und Modell ab.</summary>
    public static byte[] IdentityRequest => [0xF0, UniversalNonRealTime, 0x7F, 0x06, 0x01, 0xF7];

    /// <summary>True für Nachrichten der MIDI Capability Inquiry (MIDI-CI).</summary>
    public bool IsCapabilityInquiry => Format == SystemExclusiveFormat.SevenBit && Data.Length >= 13 && Data[0] == UniversalNonRealTime && Data[2] == 0x0D;

    /// <summary>Daten mit Rahmen F0 … F7 (nur klassische Form).</summary>
    public byte[] ToFramedBytes()
    {
        byte[] framed = new byte[Data.Length + 2];
        framed[0] = 0xF0;
        Data.CopyTo(framed, 1);
        framed[^1] = 0xF7;
        return framed;
    }

    /// <summary>Entfernt F0 und F7, soweit vorhanden.</summary>
    public static ReadOnlySpan<byte> Unframe(ReadOnlySpan<byte> message)
    {
        if (!message.IsEmpty && message[0] == 0xF0)
        {
            message = message[1..];
        }

        return !message.IsEmpty && message[^1] == 0xF7 ? message[..^1] : message;
    }

    /// <summary>
    /// Zerlegt Bytes in einzelne klassische Nachrichten (Inhalt einer .syx-Datei). Bytes außerhalb von F0 … F7 und
    /// unvollständige Nachrichten werden übergangen; die Nachrichten behalten ihren Rahmen.
    /// </summary>
    public static IReadOnlyList<byte[]> SplitFramed(ReadOnlySpan<byte> bytes)
    {
        List<byte[]> messages = [];
        int start = -1;
        for (int position = 0; position < bytes.Length; position++)
        {
            byte current = bytes[position];
            if (current == 0xF0)
            {
                start = position;
            }
            else if (current == 0xF7 && start >= 0)
            {
                messages.Add(bytes[start..(position + 1)].ToArray());
                start = -1;
            }
            else if (current is >= 0x80 and < 0xF8)
            {
                // Ein anderes Statusbyte bricht die Nachricht ab; Echtzeitnachrichten (F8 …) dürfen dazwischen stehen.
                start = -1;
            }
        }

        return messages;
    }

    /// <summary>
    /// Liest Hex-Text („F0 43 10 … F7“, Trennzeichen beliebig); null, wenn er keine gültigen klassischen Nachrichten enthält.
    /// </summary>
    public static IReadOnlyList<byte[]>? ParseHex(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string digits = string.Concat(text.Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase).Where(character => !char.IsWhiteSpace(character) && character is not (',' or ';' or '-' or 'h' or 'H' or '$')));
        if (digits.Length < 6 || digits.Length % 2 != 0 || !digits.All(char.IsAsciiHexDigit))
        {
            return null;
        }

        byte[] bytes = Convert.FromHexString(digits);
        IReadOnlyList<byte[]> messages = SplitFramed(bytes);
        return messages.Count > 0 && messages.Sum(message => message.Length) == bytes.Length ? messages : null;
    }

    /// <summary>Bytes als Hex-Text mit Leerzeichen, auf <paramref name="maximumBytes"/> gekürzt.</summary>
    public static string ToHex(ReadOnlySpan<byte> bytes, int maximumBytes = int.MaxValue)
    {
        int count = Math.Min(bytes.Length, maximumBytes);
        StringBuilder text = new(count * 3);
        for (int position = 0; position < count; position++)
        {
            if (position > 0)
            {
                text.Append(' ');
            }

            text.Append(bytes[position].ToString("X2", CultureInfo.InvariantCulture));
        }

        return count < bytes.Length ? text.Append(" …").ToString() : text.ToString();
    }

    /// <summary>
    /// Was die Nachricht ist, z. B. „Yamaha“ oder „Identity Reply · Roland“. Unbekannte Hersteller erscheinen mit ihrer
    /// Kennung.
    /// </summary>
    public string Describe()
    {
        ReadOnlySpan<byte> data = Data;
        if (data.IsEmpty)
        {
            return string.Empty;
        }

        if (data[0] is not (UniversalNonRealTime or UniversalRealTime) || data.Length < 4)
        {
            return ManufacturerName(data);
        }

        return (data[0], data[2], data[3]) switch
        {
            (UniversalNonRealTime, 0x06, 0x01) => "Identity Request",
            (UniversalNonRealTime, 0x06, 0x02) => "Identity Reply · " + ManufacturerName(data[4..]),
            (UniversalNonRealTime, 0x09, 0x01) => "General MIDI",
            (UniversalNonRealTime, 0x09, 0x02) => "General MIDI Off",
            (UniversalNonRealTime, 0x09, 0x03) => "General MIDI 2",
            (UniversalNonRealTime, 0x0D, _) => "MIDI-CI · " + CapabilityInquiry.NameOf((CapabilityInquiryType)data[3]),
            (UniversalNonRealTime, 0x08, _) or (UniversalRealTime, 0x08, _) => "MIDI Tuning",
            (UniversalRealTime, 0x04, 0x01) => "Master Volume",
            (UniversalRealTime, 0x06, _) => "MIDI Machine Control",
            (UniversalRealTime, 0x01, _) => "MIDI Time Code",
            _ => "Universal SysEx",
        };
    }

    /// <summary>Name eines Herstellers nach seiner Kennung am Anfang der Daten.</summary>
    public static string ManufacturerName(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            return string.Empty;
        }

        if (data[0] != 0x00)
        {
            return data[0] switch
            {
                0x01 => "Sequential",
                0x04 => "Moog",
                0x0F => "Ensoniq",
                0x10 => "Oberheim",
                0x18 => "E-mu",
                0x33 => "Clavia",
                0x3E => "Waldorf",
                0x40 => "Kawai",
                0x41 => "Roland",
                0x42 => "Korg",
                0x43 => "Yamaha",
                0x44 => "Casio",
                0x47 => "Akai",
                NonCommercialManufacturer => "Non-commercial",
                byte identifier => identifier.ToString("X2", CultureInfo.InvariantCulture),
            };
        }

        if (data.Length < 3)
        {
            return ToHex(data);
        }

        return ((data[1] << 8) | data[2]) switch
        {
            0x000E => "Alesis",
            0x0066 => "Mackie",
            0x2029 => "Novation",
            0x2032 => "Behringer",
            0x2033 => "Access",
            0x203C => "Elektron",
            0x206B => "Arturia",
            0x2109 => "Native Instruments",
            _ => ToHex(data[..3]),
        };
    }
}

/// <summary>Zerlegt System-Exclusive-Nachrichten in Universal MIDI Packets.</summary>
public static class SystemExclusivePackets
{
    private const int SevenBitBytes = 6;
    private const int EightBitBytes = 13;
    private const int MixedBytes = 14;

    /// <summary>Klassische Nachricht (mit oder ohne F0/F7) als Pakete der Nachrichtenart 3.</summary>
    public static uint[] FromSevenBit(ReadOnlySpan<byte> message, int group = 0)
    {
        ReadOnlySpan<byte> data = SystemExclusiveMessage.Unframe(message);
        int packetCount = Math.Max(1, (data.Length + SevenBitBytes - 1) / SevenBitBytes);
        uint[] words = new uint[packetCount * 2];
        Span<byte> bytes = stackalloc byte[8];
        for (int packetIndex = 0; packetIndex < packetCount; packetIndex++)
        {
            ReadOnlySpan<byte> part = data.Slice(packetIndex * SevenBitBytes, Math.Min(SevenBitBytes, data.Length - (packetIndex * SevenBitBytes)));
            bytes.Clear();
            bytes[0] = (byte)(0x30 | (group & 0xF));
            bytes[1] = (byte)((StatusOf(packetIndex, packetCount) << 4) | part.Length);
            for (int position = 0; position < part.Length; position++)
            {
                bytes[2 + position] = (byte)(part[position] & 0x7F);
            }

            ToWords(bytes, words.AsSpan(packetIndex * 2, 2));
        }

        return words;
    }

    /// <summary>Nachricht mit 8-Bit-Daten als Pakete der Nachrichtenart 5.</summary>
    /// <param name="data">Daten ab der Herstellerkennung (16 Bit).</param>
    /// <param name="streamIdentifier">Kennung des Datenstroms, damit sich mehrere Nachrichten überlappen dürfen.</param>
    /// <param name="group">Gruppe.</param>
    public static uint[] FromEightBit(ReadOnlySpan<byte> data, int streamIdentifier = 0, int group = 0)
    {
        int packetCount = Math.Max(1, (data.Length + EightBitBytes - 1) / EightBitBytes);
        uint[] words = new uint[packetCount * 4];
        Span<byte> bytes = stackalloc byte[16];
        for (int packetIndex = 0; packetIndex < packetCount; packetIndex++)
        {
            ReadOnlySpan<byte> part = data.Slice(packetIndex * EightBitBytes, Math.Min(EightBitBytes, data.Length - (packetIndex * EightBitBytes)));
            bytes.Clear();
            bytes[0] = (byte)(0x50 | (group & 0xF));
            bytes[1] = (byte)((StatusOf(packetIndex, packetCount) << 4) | (part.Length + 1));
            bytes[2] = (byte)streamIdentifier;
            part.CopyTo(bytes[3..]);
            ToWords(bytes, words.AsSpan(packetIndex * 4, 4));
        }

        return words;
    }

    /// <summary>Daten als Mixed Data Set: Blöcke mit Kopf und Nutzdaten.</summary>
    /// <param name="data">Nutzdaten.</param>
    /// <param name="header">Hersteller, Gerät und zwei Unterkennungen (je 16 Bit).</param>
    /// <param name="identifier">Kennung des Datensatzes 0 … 15.</param>
    /// <param name="group">Gruppe.</param>
    /// <param name="chunkBytes">Nutzdaten je Block.</param>
    public static uint[] FromMixedDataSet(ReadOnlySpan<byte> data, (ushort Manufacturer, ushort Device, ushort SubIdentifier1, ushort SubIdentifier2) header, int identifier = 0, int group = 0, int chunkBytes = 14 * 1024)
    {
        int chunkCount = Math.Max(1, (data.Length + chunkBytes - 1) / chunkBytes);
        List<uint> words = [];
        Span<byte> bytes = stackalloc byte[16];
        Span<uint> packet = stackalloc uint[4];
        for (int chunkIndex = 0; chunkIndex < chunkCount; chunkIndex++)
        {
            ReadOnlySpan<byte> chunk = data.Slice(chunkIndex * chunkBytes, Math.Min(chunkBytes, data.Length - (chunkIndex * chunkBytes)));
            uint start = 0x5000_0000u | ((uint)(group & 0xF) << 24);
            words.Add(start | 0x0080_0000u | ((uint)(identifier & 0xF) << 16) | (uint)chunk.Length);
            words.Add(((uint)chunkCount << 16) | (uint)(chunkIndex + 1));
            words.Add(((uint)header.Manufacturer << 16) | header.Device);
            words.Add(((uint)header.SubIdentifier1 << 16) | header.SubIdentifier2);
            for (int offset = 0; offset < chunk.Length; offset += MixedBytes)
            {
                bytes.Clear();
                bytes[0] = (byte)(0x50 | (group & 0xF));
                bytes[1] = (byte)(0x90 | (identifier & 0xF));
                chunk.Slice(offset, Math.Min(MixedBytes, chunk.Length - offset)).CopyTo(bytes[2..]);
                ToWords(bytes, packet);
                words.AddRange(packet);
            }
        }

        return [.. words];
    }

    // 0 = vollständig, 1 = Anfang, 2 = Fortsetzung, 3 = Ende.
    private static int StatusOf(int packetIndex, int packetCount) => packetCount == 1 ? 0 : packetIndex == 0 ? 1 : packetIndex == packetCount - 1 ? 3 : 2;

    private static void ToWords(ReadOnlySpan<byte> bytes, Span<uint> words)
    {
        for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
        {
            words[wordIndex] = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes[(wordIndex * 4)..]);
        }
    }
}

/// <summary>
/// Setzt System-Exclusive-Nachrichten aus Paketen zusammen: 7 Bit je Gruppe, 8 Bit je Gruppe und Datenstrom, Mixed Data
/// Sets je Gruppe und Kennung. Nicht thread-sicher: je Gerät ein Sammler.
/// </summary>
public sealed class SystemExclusiveAssembler
{
    /// <summary>Größte Nachricht; was länger ist, wird verworfen (Schutz vor defekten Geräten).</summary>
    public const int MaximumBytes = 32 * 1024 * 1024;

    private readonly Dictionary<int, List<byte>> _openMessages = [];
    private readonly Dictionary<int, MixedState> _mixedSets = [];

    /// <summary>Nimmt ein Paket auf; liefert die Nachricht, sobald sie vollständig ist, sonst null.</summary>
    public SystemExclusiveMessage? Add(in UniversalMidiPacket packet)
    {
        Span<byte> bytes = stackalloc byte[16];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes, packet.Word0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes[4..], packet.Word1);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes[8..], packet.Word2);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes[12..], packet.Word3);
        int count = bytes[1] & 0xF;
        switch (packet.MessageType)
        {
            case UmpMessageType.SystemExclusive7 when count <= 6:
                return AddPart(packet.Group, packet.Status, bytes.Slice(2, count), SystemExclusiveFormat.SevenBit, packet.Group);
            case UmpMessageType.Data128 when packet.Status <= 3 && count is >= 1 and <= 14:
                return AddPart(0x1000 | (packet.Group << 8) | bytes[2], packet.Status, bytes.Slice(3, count - 1), SystemExclusiveFormat.EightBit, packet.Group);
            case UmpMessageType.Data128 when packet.Status is 8 or 9:
                return AddMixed(packet, bytes[2..]);
            default:
                return null;
        }
    }

    /// <summary>Verwirft angefangene Nachrichten.</summary>
    public void Reset()
    {
        _openMessages.Clear();
        _mixedSets.Clear();
    }

    private SystemExclusiveMessage? AddPart(int key, int status, ReadOnlySpan<byte> part, SystemExclusiveFormat format, int group)
    {
        if (status == 0)
        {
            _openMessages.Remove(key);
            return new SystemExclusiveMessage(format, part.ToArray(), group);
        }

        if (status == 1)
        {
            List<byte> started = [];
            started.AddRange(part);
            _openMessages[key] = started;
            return null;
        }

        if (!_openMessages.TryGetValue(key, out List<byte>? open) || status > 3)
        {
            return null;
        }

        open.AddRange(part);
        if (status == 3)
        {
            _openMessages.Remove(key);
            return new SystemExclusiveMessage(format, [.. open], group);
        }

        if (open.Count > MaximumBytes)
        {
            _openMessages.Remove(key);
        }

        return null;
    }

    private SystemExclusiveMessage? AddMixed(in UniversalMidiPacket packet, ReadOnlySpan<byte> payload)
    {
        int key = (packet.Group << 4) | packet.Channel;
        if (packet.Status == 8)
        {
            int chunkCount = (int)(packet.Word1 >> 16);
            int chunkNumber = (int)(packet.Word1 & 0xFFFF);
            if (chunkNumber == 1)
            {
                _mixedSets[key] = new MixedState();
            }

            if (!_mixedSets.TryGetValue(key, out MixedState? started) || chunkNumber != started.ChunkNumber + 1 || started.Remaining > 0)
            {
                _mixedSets.Remove(key);
                return null;
            }

            started.ChunkNumber = chunkNumber;
            started.ChunkCount = chunkCount;
            started.Remaining = (int)(packet.Word0 & 0xFFFF);
            return CompleteMixed(key, started, packet.Group);
        }

        if (!_mixedSets.TryGetValue(key, out MixedState? state) || state.Remaining <= 0)
        {
            return null;
        }

        int count = Math.Min(state.Remaining, payload.Length);
        state.Data.AddRange(payload[..count]);
        state.Remaining -= count;
        if (state.Data.Count > MaximumBytes)
        {
            _mixedSets.Remove(key);
            return null;
        }

        return CompleteMixed(key, state, packet.Group);
    }

    private SystemExclusiveMessage? CompleteMixed(int key, MixedState state, int group)
    {
        if (state.Remaining > 0 || state.ChunkNumber < state.ChunkCount)
        {
            return null;
        }

        _mixedSets.Remove(key);
        return new SystemExclusiveMessage(SystemExclusiveFormat.MixedDataSet, [.. state.Data], group);
    }

    private sealed class MixedState
    {
        public List<byte> Data { get; } = [];

        public int ChunkNumber { get; set; }

        public int ChunkCount { get; set; }

        public int Remaining { get; set; }
    }
}
