using System.Text;
using AF.Mixer.Engine.AudioCd;

namespace AF.Mixer.Audio;

/// <summary>
/// Ein CD-/DVD-/Blu-ray-Laufwerk über die Standardbefehle von Windows (DeviceIoControl): Inhaltsverzeichnis,
/// CD-Text, rohe Audio-Sektoren (CDDA), Lesegeschwindigkeit und Herstellername. Kopierschutz umgeht es nicht: Liefert
/// das Laufwerk keine Daten, meldet es einen Fehler.
/// </summary>
internal sealed unsafe partial class WindowsCdDrive : ICdSectorReader
{
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint OpenExisting = 3;
    private const uint IoctlCdromReadToc = 0x00024000;
    private const uint IoctlCdromReadTocEx = 0x00024054;
    private const uint IoctlCdromRawRead = 0x0002403E;
    private const uint IoctlCdromSetSpeed = 0x00024060;
    private const uint IoctlStorageQueryProperty = 0x002D1400;
    private const int TrackModeCdda = 2;
    private const int TocFormatCdText = 5;
    private const int MaximumSectorsPerRead = 26;

    private readonly IntPtr _handle;

    private WindowsCdDrive(string drive, IntPtr handle)
    {
        Drive = drive;
        _handle = handle;
    }

    /// <summary>Laufwerk („E:“).</summary>
    public string Drive { get; }

    /// <summary>Öffnet ein Laufwerk; null, wenn Windows es nicht hergibt.</summary>
    public static WindowsCdDrive? Open(string drive)
    {
        string letter = drive.TrimEnd('\\', ':');
        if (letter.Length != 1)
        {
            return null;
        }

        fixed (char* path = @"\\.\" + letter + ":")
        {
            IntPtr handle = CreateFileW(path, GenericRead, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            return handle == IntPtr.Zero || handle == new IntPtr(-1) ? null : new WindowsCdDrive(letter.ToUpperInvariant() + ":", handle);
        }
    }

    /// <summary>Inhaltsverzeichnis; leer ohne Disc (oder wenn das Laufwerk gerade nicht bereit ist).</summary>
    public IReadOnlyList<CdTocTrack> ReadToc()
    {
        byte[] toc = new byte[804];
        fixed (byte* output = toc)
        {
            uint returned;
            return DeviceIoControl(_handle, IoctlCdromReadToc, null, 0, output, (uint)toc.Length, &returned, IntPtr.Zero) != 0
                ? CdTocParser.Parse(toc.AsSpan(0, (int)returned))
                : [];
        }
    }

    /// <summary>CD-Text der Disc; leer, wenn sie keinen hat oder das Laufwerk ihn nicht liest.</summary>
    public CdText ReadCdText()
    {
        byte[] output = new byte[64 * 1024];
        byte* request = stackalloc byte[4];
        request[0] = TocFormatCdText;
        request[1] = 0;
        request[2] = 0;
        request[3] = 0;
        fixed (byte* buffer = output)
        {
            uint returned;
            return DeviceIoControl(_handle, IoctlCdromReadTocEx, request, 4, buffer, (uint)output.Length, &returned, IntPtr.Zero) != 0 && returned > 4
                ? CdTextParser.Parse(output.AsSpan(0, (int)returned))
                : CdText.Empty;
        }
    }

    /// <summary>Hersteller und Modell („HL-DT-ST DVDRAM GP65NB60“); leer, wenn unbekannt.</summary>
    public string ReadProductName()
    {
        byte* query = stackalloc byte[12];
        new Span<byte>(query, 12).Clear();
        byte[] output = new byte[1024];
        fixed (byte* buffer = output)
        {
            uint returned;
            if (DeviceIoControl(_handle, IoctlStorageQueryProperty, query, 12, buffer, (uint)output.Length, &returned, IntPtr.Zero) == 0 || returned < 24)
            {
                return string.Empty;
            }
        }

        // STORAGE_DEVICE_DESCRIPTOR: Versatz von Hersteller (12) und Modell (16).
        string vendor = AsciiAt(output, BitConverter.ToInt32(output, 12));
        string product = AsciiAt(output, BitConverter.ToInt32(output, 16));
        return string.Join(' ', new[] { vendor, product }.Where(part => part.Length > 0));
    }

    /// <summary>Setzt die Lesegeschwindigkeit (Vielfaches der Echtzeit; 0 = so schnell wie möglich).</summary>
    public void SetReadSpeed(int speedFactor)
    {
        byte* request = stackalloc byte[12];
        new Span<byte>(request, 12).Clear();
        ushort kilobytesPerSecond = speedFactor <= 0 ? ushort.MaxValue : (ushort)Math.Min(ushort.MaxValue - 1, speedFactor * 176);
        *(ushort*)(request + 4) = kilobytesPerSecond;
        *(ushort*)(request + 6) = ushort.MaxValue;
        uint returned;
        _ = DeviceIoControl(_handle, IoctlCdromSetSpeed, request, 12, null, 0, &returned, IntPtr.Zero);
    }

    /// <inheritdoc />
    public void ReadSectors(long firstSector, int sectorCount, Span<byte> destination)
    {
        int done = 0;
        while (done < sectorCount)
        {
            int count = Math.Min(MaximumSectorsPerRead, sectorCount - done);
            RawReadInfo info = new() { DiskOffset = (firstSector + done) * 2048L, SectorCount = (uint)count, TrackMode = TrackModeCdda };
            Span<byte> part = destination.Slice(done * CdAudioFormat.BytesPerSector, count * CdAudioFormat.BytesPerSector);
            fixed (byte* output = part)
            {
                uint returned;
                if (DeviceIoControl(_handle, IoctlCdromRawRead, &info, (uint)sizeof(RawReadInfo), output, (uint)part.Length, &returned, IntPtr.Zero) == 0)
                {
                    throw new IOException(string.Create(CultureInfo.InvariantCulture, $"The drive did not deliver sectors {firstSector + done}–{firstSector + done + count} (error {Marshal.GetLastPInvokeError()})."));
                }
            }

            done += count;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _ = CloseHandle(_handle);

    private static string AsciiAt(byte[] buffer, int offset)
    {
        if (offset <= 0 || offset >= buffer.Length)
        {
            return string.Empty;
        }

        int end = Array.IndexOf(buffer, (byte)0, offset);
        return Encoding.ASCII.GetString(buffer, offset, (end < 0 ? buffer.Length : end) - offset).Trim();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawReadInfo
    {
        public long DiskOffset;
        public uint SectorCount;
        public int TrackMode;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr CreateFileW(char* fileName, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int DeviceIoControl(IntPtr device, uint code, void* input, uint inputSize, void* output, uint outputSize, uint* returned, IntPtr overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int CloseHandle(IntPtr handle);
}
