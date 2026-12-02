using System.Buffers.Binary;
using System.Text;

namespace AF.Mixer.Engine.AudioCd;

/// <summary>Liest rohe Audio-Sektoren einer CD (CD-DA: 2352 Bytes, 588 Stereo-Frames zu 16 Bit).</summary>
public interface ICdSectorReader : IDisposable
{
    /// <summary>Liest <paramref name="sectorCount"/> Sektoren ab <paramref name="firstSector"/> (LBA) in <paramref name="destination"/>.</summary>
    /// <exception cref="IOException">Wenn das Laufwerk den Bereich nicht liefert.</exception>
    void ReadSectors(long firstSector, int sectorCount, Span<byte> destination);
}

/// <summary>Maße der Audio-CD.</summary>
public static class CdAudioFormat
{
    /// <summary>Bytes je Sektor.</summary>
    public const int BytesPerSector = 2352;

    /// <summary>Stereo-Frames je Sektor.</summary>
    public const int FramesPerSector = 588;

    /// <summary>Bytes je Stereo-Frame (2 × 16 Bit).</summary>
    public const int BytesPerFrame = 4;

    /// <summary>Abtastrate.</summary>
    public const int SampleRate = 44_100;

    /// <summary>Sektoren je Sekunde.</summary>
    public const int SectorsPerSecond = 75;

    /// <summary>Lücke vor einer zweiten Sitzung (Enhanced CD): Ein- und Auslauf der Sitzung.</summary>
    public const int SessionGapSectors = 11_400;
}

/// <summary>Ein Eintrag im Inhaltsverzeichnis.</summary>
/// <param name="Number">Titelnummer (ab 1).</param>
/// <param name="StartSector">Erster Sektor (LBA).</param>
/// <param name="SectorCount">Länge in Sektoren.</param>
/// <param name="IsAudio">Audiotitel (sonst Daten).</param>
public sealed record CdTocTrack(int Number, long StartSector, long SectorCount, bool IsAudio);

/// <summary>Liest das Inhaltsverzeichnis (CDROM_TOC von IOCTL_CDROM_READ_TOC, Adressen als Minute/Sekunde/Frame).</summary>
public static class CdTocParser
{
    private const int LeadOutTrack = 0xAA;

    /// <summary>Titel der Disc; leer, wenn die Daten kein gültiges Inhaltsverzeichnis sind.</summary>
    public static IReadOnlyList<CdTocTrack> Parse(ReadOnlySpan<byte> toc)
    {
        if (toc.Length < 4)
        {
            return [];
        }

        int length = BinaryPrimitives.ReadUInt16BigEndian(toc) + 2;
        int first = toc[2];
        int last = toc[3];
        int available = Math.Min(length, toc.Length);
        List<(int Number, long Start, bool IsAudio)> entries = [];
        for (int offset = 4; offset + 8 <= available; offset += 8)
        {
            int control = toc[offset + 1] & 0x0F;
            int number = toc[offset + 2];
            long start = ((((toc[offset + 5] * 60L) + toc[offset + 6]) * CdAudioFormat.SectorsPerSecond) + toc[offset + 7]) - 150;
            entries.Add((number, Math.Max(0, start), (control & 0x04) == 0));
            if (number == LeadOutTrack)
            {
                break;
            }
        }

        List<CdTocTrack> tracks = [];
        for (int index = 0; index + 1 < entries.Count; index++)
        {
            (int number, long start, bool isAudio) = entries[index];
            if (number < first || number > last || number == LeadOutTrack)
            {
                continue;
            }

            (int nextNumber, long nextStart, bool nextIsAudio) = entries[index + 1];
            long count = nextStart - start;
            if (isAudio && !nextIsAudio && nextNumber != LeadOutTrack && count > CdAudioFormat.SessionGapSectors)
            {
                // Enhanced CD: der letzte Audiotitel endet vor der Lücke zur Daten-Sitzung.
                count -= CdAudioFormat.SessionGapSectors;
            }

            if (count > 0)
            {
                tracks.Add(new CdTocTrack(number, start, count, isAudio));
            }
        }

        return tracks;
    }
}

/// <summary>Titel und Interpreten aus dem CD-Text (Pakete zu 18 Bytes, Block 0, ISO-8859-1).</summary>
/// <param name="AlbumTitle">Albumtitel.</param>
/// <param name="AlbumPerformer">Interpret des Albums.</param>
/// <param name="Titles">Titelnamen je Titelnummer.</param>
/// <param name="Performers">Interpreten je Titelnummer.</param>
public sealed record CdText(string AlbumTitle, string AlbumPerformer, IReadOnlyDictionary<int, string> Titles, IReadOnlyDictionary<int, string> Performers)
{
    /// <summary>Kein CD-Text.</summary>
    public static CdText Empty { get; } = new(string.Empty, string.Empty, new Dictionary<int, string>(), new Dictionary<int, string>());
}

/// <summary>Liest den CD-Text (CDROM_TOC_CD_TEXT_DATA von IOCTL_CDROM_READ_TOC_EX).</summary>
public static class CdTextParser
{
    private const int PackSize = 18;
    private const byte TitlePack = 0x80;
    private const byte PerformerPack = 0x81;

    /// <summary>
    /// Wertet die Antwort des Laufwerks aus (4 Bytes Kopf, dann Pakete). Zeichenketten sind mit 0 getrennt und laufen
    /// über Paketgrenzen; ein Tabulator steht für „wie der vorige Titel“.
    /// </summary>
    public static CdText Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 + PackSize)
        {
            return CdText.Empty;
        }

        int length = Math.Min(BinaryPrimitives.ReadUInt16BigEndian(data) + 2, data.Length);
        Dictionary<int, string> titles = Collect(data[4..length], TitlePack);
        Dictionary<int, string> performers = Collect(data[4..length], PerformerPack);
        string albumTitle = titles.Remove(0, out string? album) ? album : string.Empty;
        string albumPerformer = performers.Remove(0, out string? artist) ? artist : string.Empty;
        return new CdText(albumTitle, albumPerformer, titles, performers);
    }

    private static Dictionary<int, string> Collect(ReadOnlySpan<byte> packs, byte packType)
    {
        Dictionary<int, string> texts = [];
        List<byte> current = [];
        int track = -1;
        string previous = string.Empty;
        for (int offset = 0; offset + PackSize <= packs.Length; offset += PackSize)
        {
            ReadOnlySpan<byte> pack = packs.Slice(offset, PackSize);
            int block = (pack[3] >> 4) & 0x07;
            bool isDoubleByte = (pack[3] & 0x80) != 0;
            if (pack[0] != packType || block != 0 || isDoubleByte)
            {
                continue;
            }

            if (track < 0)
            {
                track = pack[1] & 0x7F;
            }

            foreach (byte value in pack.Slice(4, 12))
            {
                if (value != 0)
                {
                    current.Add(value);
                    continue;
                }

                string raw = Encoding.Latin1.GetString([.. current]);
                string text = raw == "\t" ? previous : raw.Trim();
                if (text.Length > 0)
                {
                    texts[track] = text;
                }

                previous = text;
                current.Clear();
                track++;
            }
        }

        return texts;
    }
}

/// <summary>Fortschritt beim Einlesen eines Bereichs.</summary>
/// <param name="Fraction">Anteil 0 … 1.</param>
/// <param name="SpeedFactor">Vielfaches der Echtzeit.</param>
/// <param name="UncertainSectors">Sektoren, die auch nach Wiederholung abwichen.</param>
public readonly record struct CdRipProgress(double Fraction, double SpeedFactor, int UncertainSectors);

/// <summary>
/// Liest einen Bereich einer Audio-CD bitgenau in eine WAV-Datei (44,1 kHz, 16 Bit, Stereo): jeden Block zweimal
/// und vergleicht; weichen die Lesungen ab, wird bis zu „Wiederholungen“-mal neu gelesen, bis zwei aufeinander
/// folgende übereinstimmen. Was danach noch abweicht, zählt als unsicher. Der Leseversatz des Laufwerks verschiebt
/// den Bereich um ganze Samples; vor dem Anfang und hinter dem Ende der Disc steht Stille.
/// </summary>
public static class CdRipper
{
    private const int ChunkSectors = 24;
    private const int CacheBustDistance = 4_096;

    /// <summary>
    /// Liest die Frames <paramref name="firstFrame"/> … <paramref name="endFrame"/> (absolut auf der Disc, ohne
    /// Versatz) und schreibt sie nach <paramref name="targetPath"/>. Liefert die Zahl der unsicheren Sektoren.
    /// </summary>
    public static int Rip(ICdSectorReader reader, long firstFrame, long endFrame, long discSectors, int readOffsetSamples, int maximumRetries,
        string targetPath, IProgress<CdRipProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentException.ThrowIfNullOrEmpty(targetPath);
        long frames = Math.Max(0, endFrame - firstFrame);
        long readStart = firstFrame + readOffsetSamples;
        long firstSector = FloorDiv(readStart, CdAudioFormat.FramesPerSector);
        long lastSector = FloorDiv(readStart + frames + CdAudioFormat.FramesPerSector - 1, CdAudioFormat.FramesPerSector);
        int skipFrames = (int)(readStart - (firstSector * CdAudioFormat.FramesPerSector));
        int uncertain = 0;
        long remaining = frames;
        Stopwatch watch = Stopwatch.StartNew();
        byte[] first = new byte[ChunkSectors * CdAudioFormat.BytesPerSector];
        byte[] second = new byte[first.Length];
        string temporaryPath = targetPath + ".part";
        try
        {
            using PcmWaveWriter writer = new(temporaryPath, CdAudioFormat.SampleRate, 2);
            for (long sector = firstSector; sector < lastSector && remaining > 0; sector += ChunkSectors)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int count = (int)Math.Min(ChunkSectors, lastSector - sector);
                Span<byte> chunk = first.AsSpan(0, count * CdAudioFormat.BytesPerSector);
                uncertain += ReadVerified(reader, sector, count, discSectors, maximumRetries, chunk, second.AsSpan(0, chunk.Length));
                int skipBytes = sector == firstSector ? skipFrames * CdAudioFormat.BytesPerFrame : 0;
                int usable = (int)Math.Min(remaining * CdAudioFormat.BytesPerFrame, chunk.Length - skipBytes);
                writer.Write(chunk.Slice(skipBytes, usable));
                remaining -= usable / CdAudioFormat.BytesPerFrame;
                double done = (frames - remaining) / (double)Math.Max(1, frames);
                double seconds = watch.Elapsed.TotalSeconds;
                double speed = seconds > 0 ? (frames - remaining) / (double)CdAudioFormat.SampleRate / seconds : 0;
                progress?.Report(new CdRipProgress(done, speed, uncertain));
            }
        }
        catch
        {
            // Abgebrochen oder Lesefehler: keine halbe Datei liegen lassen.
            File.Delete(temporaryPath);
            throw;
        }

        File.Move(temporaryPath, targetPath, overwrite: true);
        return uncertain;
    }

    // Liest einen Block mindestens zweimal (dazwischen ein Sektor weit weg, damit der Zwischenspeicher des Laufwerks
    // nicht einfach dasselbe zurückgibt); Stille außerhalb der Disc.
    private static int ReadVerified(ICdSectorReader reader, long sector, int count, long discSectors, int maximumRetries, Span<byte> result, Span<byte> check)
    {
        ReadPadded(reader, sector, count, discSectors, result);
        BustCache(reader, sector, discSectors);
        ReadPadded(reader, sector, count, discSectors, check);
        if (result.SequenceEqual(check))
        {
            return 0;
        }

        // Sektorweise wiederholen, bis zwei Lesungen hintereinander gleich sind.
        int uncertain = 0;
        Span<byte> previous = stackalloc byte[CdAudioFormat.BytesPerSector];
        Span<byte> next = stackalloc byte[CdAudioFormat.BytesPerSector];
        for (int index = 0; index < count; index++)
        {
            Span<byte> first = result.Slice(index * CdAudioFormat.BytesPerSector, CdAudioFormat.BytesPerSector);
            Span<byte> second = check.Slice(index * CdAudioFormat.BytesPerSector, CdAudioFormat.BytesPerSector);
            if (first.SequenceEqual(second))
            {
                continue;
            }

            second.CopyTo(previous);
            bool isConfirmed = false;
            for (int attempt = 0; attempt < Math.Max(1, maximumRetries); attempt++)
            {
                BustCache(reader, sector + index, discSectors);
                ReadPadded(reader, sector + index, 1, discSectors, next);
                if (next.SequenceEqual(previous))
                {
                    isConfirmed = true;
                    break;
                }

                next.CopyTo(previous);
            }

            previous.CopyTo(first);
            if (!isConfirmed)
            {
                uncertain++;
            }
        }

        return uncertain;
    }

    private static void ReadPadded(ICdSectorReader reader, long sector, int count, long discSectors, Span<byte> destination)
    {
        destination.Clear();
        long from = Math.Max(0, sector);
        long to = Math.Min(discSectors, sector + count);
        if (to > from)
        {
            int offset = (int)(from - sector) * CdAudioFormat.BytesPerSector;
            reader.ReadSectors(from, (int)(to - from), destination.Slice(offset, (int)(to - from) * CdAudioFormat.BytesPerSector));
        }
    }

    private static void BustCache(ICdSectorReader reader, long sector, long discSectors)
    {
        long away = sector + CacheBustDistance < discSectors ? sector + CacheBustDistance : sector - CacheBustDistance;
        if (away >= 0 && away < discSectors)
        {
            Span<byte> scratch = stackalloc byte[CdAudioFormat.BytesPerSector];
            reader.ReadSectors(away, 1, scratch);
        }
    }

    private static long FloorDiv(long value, long divisor) => value >= 0 ? value / divisor : -(((-value) + divisor - 1) / divisor);
}

/// <summary>Schreibt rohe 16-Bit-PCM-Daten unverändert als WAV (für bitgenaue CD-Kopien, ohne Dither).</summary>
public sealed class PcmWaveWriter : IDisposable
{
    private readonly FileStream _stream;
    private readonly int _sampleRate;
    private readonly int _channels;
    private long _dataBytes;
    private bool _isDisposed;

    /// <summary>Legt die Datei an (16 Bit).</summary>
    public PcmWaveWriter(string path, int sampleRate, int channels)
    {
        _sampleRate = sampleRate;
        _channels = channels;
        _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        WriteHeader();
    }

    /// <summary>Geschriebene Stereo-Frames.</summary>
    public long Frames => _dataBytes / (2L * _channels);

    /// <summary>Hängt PCM-Bytes an (16 Bit, verschachtelt, Little Endian).</summary>
    public void Write(ReadOnlySpan<byte> pcm)
    {
        _stream.Write(pcm);
        _dataBytes += pcm.Length;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _stream.Position = 0;
        WriteHeader();
        _stream.Dispose();
    }

    private void WriteHeader()
    {
        Span<byte> header = stackalloc byte[44];
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], (uint)Math.Min(uint.MaxValue, 36 + _dataBytes));
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header[22..], (ushort)_channels);
        BinaryPrimitives.WriteUInt32LittleEndian(header[24..], (uint)_sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(header[28..], (uint)(_sampleRate * _channels * 2));
        BinaryPrimitives.WriteUInt16LittleEndian(header[32..], (ushort)(_channels * 2));
        BinaryPrimitives.WriteUInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteUInt32LittleEndian(header[40..], (uint)Math.Min(uint.MaxValue, _dataBytes));
        _stream.Write(header);
    }
}
