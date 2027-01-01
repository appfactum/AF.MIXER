using AF.Mixer.Engine.AudioCd;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Ein optisches Laufwerk über die Befehle des Linux-Kerns: Inhaltsverzeichnis, CD-Text, rohe Audio-Sektoren,
/// Lesegeschwindigkeit. Kopierschutz umgeht es nicht.
/// </summary>
internal sealed unsafe partial class OpticalDrive : ICdSectorReader
{
    private const int ReadOnlyNonBlocking = 0x800;
    private const nuint ReadAudioRequest = 0x530E;
    private const nuint SelectSpeedRequest = 0x5322;
    private const nuint DriveStatusRequest = 0x5326;
    private const nuint SendPacketRequest = 0x5393;
    private const byte ReadTocCommand = 0x43;
    private const byte CdTextFormat = 5;
    private const byte DataFromDrive = 2;
    private const int PacketTimeoutTicks = 15 * 100;
    private const int StatusNoDisc = 1;
    private const int MaximumSectorsPerRead = 26;

    private readonly int _file;

    private OpticalDrive(int file) => _file = file;

    /// <summary>Gerätedateien aller Laufwerke („/dev/sr0“).</summary>
    public static IReadOnlyList<string> DevicePaths()
    {
        try
        {
            return [.. Directory.EnumerateDirectories("/sys/block", "sr*").Select(folder => "/dev/" + Path.GetFileName(folder)).Order(StringComparer.Ordinal)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Hersteller und Modell.</summary>
    public static string ProductName(string devicePath)
    {
        string folder = "/sys/block/" + Path.GetFileName(devicePath) + "/device/";
        string name = (readText(folder + "vendor") + " " + readText(folder + "model")).Trim();
        return name.Length > 0 ? name : "CD/DVD";
    }

    /// <summary>Öffnet ein Laufwerk; null, wenn es fehlt oder der Zugriff nicht erlaubt ist (Gruppe „cdrom“).</summary>
    public static OpticalDrive? Open(string devicePath)
    {
        int file = open(devicePath, ReadOnlyNonBlocking);
        return file < 0 ? null : new OpticalDrive(file);
    }

    /// <summary>Was im Fach liegt: kein Medium, noch nicht bereit – oder null, wenn eine Disc bereit ist.</summary>
    public OpticalDiscKind? MissingDisc()
    {
        int status = ioctl(_file, DriveStatusRequest, (void*)int.MaxValue);
        return status == StatusNoDisc ? OpticalDiscKind.None : status is 2 or 3 ? OpticalDiscKind.NotReady : null;
    }

    /// <summary>Inhaltsverzeichnis; leer ohne Disc.</summary>
    public IReadOnlyList<CdTocTrack> ReadToc()
    {
        byte[] toc = new byte[804];
        return readTocFormat(0, toc) ? CdTocParser.Parse(toc.AsSpan(0, responseLength(toc))) : [];
    }

    /// <summary>CD-Text; leer, wenn die Disc keinen hat.</summary>
    public CdText ReadCdText()
    {
        byte[] text = new byte[65_532];
        return readTocFormat(CdTextFormat, text) && responseLength(text) > 4 ? CdTextParser.Parse(text.AsSpan(0, responseLength(text))) : CdText.Empty;
    }

    /// <summary>Setzt die Lesegeschwindigkeit (Vielfaches der Echtzeit; 0 = so schnell wie möglich).</summary>
    public void SetReadSpeed(int speedFactor) => _ = ioctl(_file, SelectSpeedRequest, (void*)Math.Max(0, speedFactor));

    /// <inheritdoc />
    public void ReadSectors(long firstSector, int sectorCount, Span<byte> destination)
    {
        int done = 0;
        while (done < sectorCount)
        {
            int count = Math.Min(MaximumSectorsPerRead, sectorCount - done);
            fixed (byte* output = destination.Slice(done * CdAudioFormat.BytesPerSector, count * CdAudioFormat.BytesPerSector))
            {
                ReadAudio request = new() { FirstSector = (int)(firstSector + done), AddressFormat = 1, SectorCount = count, Target = output };
                if (ioctl(_file, ReadAudioRequest, &request) < 0)
                {
                    throw new IOException(string.Create(CultureInfo.InvariantCulture, $"The drive did not deliver sectors {firstSector + done}–{firstSector + done + count} (error {Marshal.GetLastPInvokeError()})."));
                }
            }

            done += count;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _ = close(_file);

    private static int responseLength(byte[] response) => Math.Min(response.Length, ((response[0] << 8) | response[1]) + 2);

    private static string readText(string path)
    {
        try
        {
            return File.ReadAllText(path).Trim();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    // READ TOC/PMA/ATIP direkt an das Laufwerk: dieselbe Antwort, die Windows liefert, also auch dieselbe Auswertung.
    private bool readTocFormat(byte format, byte[] response)
    {
        fixed (byte* output = response)
        {
            PacketCommand packet = new() { Buffer = output, BufferLength = (uint)response.Length, Direction = DataFromDrive, IsQuiet = 1, Timeout = PacketTimeoutTicks };
            packet.Command[0] = ReadTocCommand;
            packet.Command[1] = (byte)(format == 0 ? 2 : 0);
            packet.Command[2] = format;
            packet.Command[7] = (byte)(response.Length >> 8);
            packet.Command[8] = (byte)response.Length;
            return ioctl(_file, SendPacketRequest, &packet) >= 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ReadAudio
    {
        public int FirstSector;
        public byte AddressFormat;
        public int SectorCount;
        public byte* Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PacketCommand
    {
        public fixed byte Command[12];
        public byte* Buffer;
        public uint BufferLength;
        public int Status;
        public IntPtr Sense;
        public byte Direction;
        public int IsQuiet;
        public int Timeout;
        public IntPtr Reserved;
    }

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8, SetLastError = true)]
    private static partial int open(string path, int flags);

    [LibraryImport("libc")]
    private static partial int close(int file);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int file, nuint request, void* argument);
}
