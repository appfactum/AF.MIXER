using System.Buffers.Binary;
using System.Text;

namespace AF.Mixer.Midi;

/// <summary>Ein Paket an einer Stelle der Clip-Datei.</summary>
/// <param name="Tick">Position in Ticks ab Clip-Anfang.</param>
/// <param name="Packet">Paket.</param>
public readonly record struct TimedPacket(long Tick, UniversalMidiPacket Packet);

/// <summary>
/// MIDI-Clip-Datei (SMF2, Endung .midi2): die Dateiform von MIDI 2.0. Enthält Pakete in voller Auflösung mit Zeitabständen;
/// dazu Tempo, Taktart und Name.
/// </summary>
public sealed class MidiClipFile
{
    /// <summary>Dateiendung.</summary>
    public const string Extension = ".midi2";

    /// <summary>Größte Datei, die gelesen wird (64 MB).</summary>
    public const int MaximumFileBytes = 64 * 1024 * 1024;

    private const int MaximumDelta = 0xF_FFFF;
    private static readonly byte[] signature = "SMF2CLIP"u8.ToArray();

    /// <summary>Erzeugt eine leere Clip-Datei.</summary>
    public MidiClipFile(int ticksPerQuarter = 960) => TicksPerQuarter = ticksPerQuarter;

    /// <summary>Zeitbasis in Ticks je Viertelnote.</summary>
    public int TicksPerQuarter { get; }

    /// <summary>Pakete (beliebige Reihenfolge; beim Schreiben wird nach Zeit sortiert).</summary>
    public List<TimedPacket> Packets { get; } = [];

    /// <summary>Ende des Clips in Ticks (mindestens das letzte Ereignis).</summary>
    public long EndTick { get; set; }

    /// <summary>True, wenn die Daten mit der Kennung einer Clip-Datei beginnen.</summary>
    public static bool IsClipFile(ReadOnlySpan<byte> data) => data.StartsWith(signature);

    /// <summary>Liest eine Datei.</summary>
    /// <exception cref="InvalidDataException">Wenn die Datei keine gültige Clip-Datei ist.</exception>
    public static MidiClipFile Load(string filePath)
        => new FileInfo(filePath).Length > MaximumFileBytes ? throw new InvalidDataException("The MIDI clip file is too large.") : Parse(File.ReadAllBytes(filePath));

    /// <summary>Liest eine Datei aus Bytes.</summary>
    /// <exception cref="InvalidDataException">Wenn die Daten keine gültige Clip-Datei sind.</exception>
    public static MidiClipFile Parse(ReadOnlySpan<byte> data)
    {
        if (!IsClipFile(data))
        {
            throw new InvalidDataException("Not a MIDI clip file (SMF2CLIP missing).");
        }

        ReadOnlySpan<byte> body = data[signature.Length..];
        uint[] buffer = new uint[body.Length / 4];
        for (int wordIndex = 0; wordIndex < buffer.Length; wordIndex++)
        {
            buffer[wordIndex] = BinaryPrimitives.ReadUInt32BigEndian(body[(wordIndex * 4)..]);
        }

        ReadOnlySpan<uint> words = buffer;
        int ticksPerQuarter = 0;
        long tick = 0;
        bool isStarted = false;
        List<TimedPacket> packets = [];
        while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
        {
            if (packet.MessageType == UmpMessageType.Utility)
            {
                if (packet.Status == 3 && ticksPerQuarter == 0)
                {
                    ticksPerQuarter = (int)(packet.Word0 & 0xFFFF);
                }
                else if (packet.Status == 4)
                {
                    tick += packet.Word0 & MaximumDelta;
                }

                continue;
            }

            if (packet.MessageType == UmpMessageType.Stream)
            {
                int status = (int)((packet.Word0 >> 16) & 0x3FF);
                if (status == 0x20)
                {
                    // Anfang des Clips: Die Zeit zählt ab hier.
                    isStarted = true;
                    tick = 0;
                }
                else if (status == 0x21)
                {
                    break;
                }

                continue;
            }

            // Was vor dem Anfang steht, richtet das Gerät ein und gilt ab Position 0.
            packets.Add(new TimedPacket(isStarted ? tick : 0, packet));
        }

        if (ticksPerQuarter == 0)
        {
            throw new InvalidDataException("The MIDI clip file has no time base.");
        }

        MidiClipFile file = new(ticksPerQuarter) { EndTick = tick };
        file.Packets.AddRange(packets);
        return file;
    }

    /// <summary>Schreibt die Datei.</summary>
    public void Save(string filePath) => File.WriteAllBytes(filePath, ToBytes());

    /// <summary>Wandelt die Datei in Bytes.</summary>
    public byte[] ToBytes()
    {
        List<uint> words = [0x0040_0000u, 0x0030_0000u | (uint)(TicksPerQuarter & 0xFFFF), 0x0040_0000u, 0xF020_0000u, 0, 0, 0];
        long previousTick = 0;
        Span<uint> buffer = stackalloc uint[UniversalMidiPacket.MaximumWords];
        foreach (TimedPacket timed in Packets.OrderBy(timed => timed.Tick))
        {
            AddDelta(words, Math.Max(0, timed.Tick - previousTick));
            previousTick = Math.Max(previousTick, timed.Tick);
            int count = timed.Packet.CopyTo(buffer);
            words.AddRange(buffer[..count]);
        }

        AddDelta(words, Math.Max(0, EndTick - previousTick));
        words.AddRange([0xF021_0000u, 0, 0, 0]);

        byte[] bytes = new byte[signature.Length + (words.Count * 4)];
        signature.CopyTo(bytes, 0);
        for (int wordIndex = 0; wordIndex < words.Count; wordIndex++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(signature.Length + (wordIndex * 4)), words[wordIndex]);
        }

        return bytes;
    }

    /// <summary>Text als Flex-Data-Nachrichten (je zwölf Byte), z. B. der Name des Clips (Bank 1, Status 3).</summary>
    public static IEnumerable<UniversalMidiPacket> TextPackets(int statusBank, int status, string text, int group = 0)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int packetCount = Math.Max(1, (bytes.Length + 11) / 12);
        byte[] part = new byte[12];
        for (int packetIndex = 0; packetIndex < packetCount; packetIndex++)
        {
            Array.Clear(part);
            bytes.AsSpan(packetIndex * 12, Math.Min(12, bytes.Length - (packetIndex * 12))).CopyTo(part);
            int form = packetCount == 1 ? 0 : packetIndex == 0 ? 1 : packetIndex == packetCount - 1 ? 3 : 2;
            yield return new UniversalMidiPacket(
                UniversalMidiPacket.FlexHeader(statusBank, status, group, form),
                BinaryPrimitives.ReadUInt32BigEndian(part),
                BinaryPrimitives.ReadUInt32BigEndian(part.AsSpan(4)),
                BinaryPrimitives.ReadUInt32BigEndian(part.AsSpan(8)));
        }
    }

    /// <summary>Text einer Flex-Data-Nachricht (ein Teilstück, als Bytes ohne Füllnullen).</summary>
    public static byte[] TextBytes(in UniversalMidiPacket packet)
    {
        byte[] bytes = new byte[12];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, packet.Word1);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), packet.Word2);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), packet.Word3);
        int length = Array.IndexOf(bytes, (byte)0);
        return length < 0 ? bytes : bytes[..length];
    }

    private static void AddDelta(List<uint> words, long delta)
    {
        // Lange Pausen in mehreren Schritten: Dazwischen steht ein leeres Hilfspaket.
        while (delta > MaximumDelta)
        {
            words.Add(0x0040_0000u | MaximumDelta);
            words.Add(0u);
            delta -= MaximumDelta;
        }

        words.Add(0x0040_0000u | (uint)delta);
    }
}
