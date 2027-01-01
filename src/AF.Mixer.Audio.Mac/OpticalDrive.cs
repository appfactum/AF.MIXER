using System.Buffers.Binary;
using System.Xml.Linq;
using AF.Mixer.Engine.AudioCd;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Eine Audio-CD unter macOS. Das System bindet sie als Volume ein und zeigt jeden Titel als AIFF-Datei mit den
/// unveränderten Samples; das Inhaltsverzeichnis liegt daneben. Gelesen wird aus diesen Dateien.
/// </summary>
internal sealed class OpticalDrive : ICdSectorReader
{
    private const string AudioCdFileSystem = "cddafs";
    private const string TocFileName = ".TOC.plist";

    // Adressen im Inhaltsverzeichnis beginnen mit den zwei Sekunden Vorlauf der Disc.
    private const int LeadInSectors = 150;

    private readonly string _volume;
    private readonly Dictionary<int, (FileStream File, long DataPosition)> _files = [];

    private OpticalDrive(string volume)
    {
        _volume = volume;
        Tracks = ReadToc(volume);
    }

    /// <summary>Titel der Disc.</summary>
    public IReadOnlyList<CdTocTrack> Tracks { get; }

    /// <summary>Name der Disc; leer, wenn macOS keinen kennt.</summary>
    public string DiscName => Path.GetFileName(_volume) is { } name && !name.StartsWith("Audio CD", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("Audio-CD", StringComparison.OrdinalIgnoreCase) ? name : string.Empty;

    /// <summary>Volumes aller eingelegten Audio-CDs.</summary>
    public static IReadOnlyList<string> Volumes()
    {
        try
        {
            return [.. DriveInfo.GetDrives().Where(drive => fileSystemOf(drive) == AudioCdFileSystem).Select(drive => drive.Name).Order(StringComparer.Ordinal)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Öffnet eine Disc; null, wenn sie nicht (mehr) da ist.</summary>
    public static OpticalDrive? Open(string volume) => Directory.Exists(volume) ? new OpticalDrive(volume) : null;

    /// <summary>Titelname laut Datei („3 Name.aiff“); leer bei den Platzhaltern von macOS („3 Audio Track.aiff“).</summary>
    public string TitleOf(int trackNumber)
    {
        string name = Path.GetFileNameWithoutExtension(pathOf(trackNumber) ?? string.Empty);
        int start = name.IndexOf(' ', StringComparison.Ordinal);
        string title = start < 0 ? string.Empty : name[(start + 1)..].Trim();
        return title is "Audio Track" or "Audiotitel" or "Audio-Track" or "Audiospur" ? string.Empty : title;
    }

    /// <inheritdoc />
    public void ReadSectors(long firstSector, int sectorCount, Span<byte> destination)
    {
        destination[..(sectorCount * CdAudioFormat.BytesPerSector)].Clear();
        for (int done = 0; done < sectorCount;)
        {
            long sector = firstSector + done;
            CdTocTrack? track = Tracks.FirstOrDefault(candidate => sector >= candidate.StartSector && sector < candidate.StartSector + candidate.SectorCount);
            if (track is null)
            {
                // Zwischen den Titeln oder außerhalb: still.
                done++;
                continue;
            }

            int count = (int)Math.Min(sectorCount - done, track.StartSector + track.SectorCount - sector);
            (FileStream file, long dataPosition) = open(track.Number);
            file.Position = dataPosition + ((sector - track.StartSector) * CdAudioFormat.BytesPerSector);
            _ = file.ReadAtLeast(destination.Slice(done * CdAudioFormat.BytesPerSector, count * CdAudioFormat.BytesPerSector), count * CdAudioFormat.BytesPerSector, throwOnEndOfStream: false);
            done += count;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach ((FileStream file, _) in _files.Values)
        {
            file.Dispose();
        }

        _files.Clear();
    }

    /// <summary>Liest das Inhaltsverzeichnis eines Volumes; leer, wenn es fehlt.</summary>
    internal static IReadOnlyList<CdTocTrack> ReadToc(string volume)
    {
        try
        {
            XElement? root = XDocument.Load(Path.Combine(volume, TocFileName)).Root?.Element("dict");
            List<CdTocTrack> tracks = [];
            foreach (XElement session in valueOf(root, "Sessions")?.Elements("dict") ?? [])
            {
                long leadOut = number(valueOf(session, "Leadout Block"));
                List<(int Number, long Start, bool IsAudio)> entries = [.. (valueOf(session, "Track Array")?.Elements("dict") ?? [])
                    .Select(track => ((int)number(valueOf(track, "Point")), number(valueOf(track, "Start Block")), valueOf(track, "Data")?.Name.LocalName != "true"))];
                for (int index = 0; index < entries.Count; index++)
                {
                    long end = index + 1 < entries.Count ? entries[index + 1].Start : leadOut;
                    tracks.Add(new CdTocTrack(entries[index].Number, entries[index].Start - LeadInSectors, Math.Max(0, end - entries[index].Start), entries[index].IsAudio));
                }
            }

            return tracks;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Xml.XmlException or FormatException)
        {
            return [];
        }
    }

    private static string fileSystemOf(DriveInfo drive)
    {
        try
        {
            return drive.DriveFormat;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private static XElement? valueOf(XElement? dictionary, string key)
        => dictionary?.Elements("key").FirstOrDefault(element => element.Value == key)?.ElementsAfterSelf().FirstOrDefault();

    private static long number(XElement? element) => element is null ? 0 : long.Parse(element.Value, CultureInfo.InvariantCulture);

    private string? pathOf(int trackNumber)
    {
        string prefix = trackNumber.ToString(CultureInfo.InvariantCulture) + " ";
        return Directory.EnumerateFiles(_volume, "*.aiff").FirstOrDefault(path => Path.GetFileName(path).StartsWith(prefix, StringComparison.Ordinal));
    }

    private (FileStream File, long DataPosition) open(int trackNumber)
    {
        if (_files.TryGetValue(trackNumber, out (FileStream File, long DataPosition) opened))
        {
            return opened;
        }

        FileStream file = File.OpenRead(pathOf(trackNumber) ?? throw new IOException("Track " + trackNumber.ToString(CultureInfo.InvariantCulture) + " is missing."));
        opened = (file, findSamples(file));
        _files[trackNumber] = opened;
        return opened;
    }

    // Sucht den Abschnitt mit den Samples (AIFF-C, Byte-Reihenfolge wie auf der CD).
    private static long findSamples(FileStream file)
    {
        Span<byte> header = stackalloc byte[8];
        file.Position = 12;
        while (file.ReadAtLeast(header, 8, throwOnEndOfStream: false) == 8)
        {
            uint size = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
            if (header[..4].SequenceEqual("SSND"u8))
            {
                file.ReadExactly(header);
                return file.Position + BinaryPrimitives.ReadUInt32BigEndian(header);
            }

            file.Position += size + (size & 1);
        }

        throw new IOException("The track contains no samples.");
    }
}
