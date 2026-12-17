using System.Security.Cryptography;
using System.Text;
using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Engine.Samples;

/// <summary>Eine Datei der VCSL: Pfad (relativ zur VCSL), Größe und Git-Prüfsumme (SHA-1 des Blobs).</summary>
/// <param name="Path">Pfad mit „/“.</param>
/// <param name="Size">Größe in Bytes.</param>
/// <param name="Sha1">SHA-1 des Git-Blobs (40 Hex-Zeichen, klein).</param>
public readonly record struct VcslManifestEntry(string Path, long Size, string Sha1);

/// <summary>Ein Paket der VCSL, das sich einzeln laden lässt.</summary>
/// <param name="Identifier">Kennung („keys“).</param>
/// <param name="Name">Name.</param>
/// <param name="Description">Inhalt in einem Satz.</param>
public sealed record VcslPackage(string Identifier, LocalizedName Name, LocalizedName Description);

/// <summary>Die Pakete der VCSL in der Reihenfolge der Einstellungen.</summary>
public static class VcslPackages
{
    /// <summary>Klaviere und Tasten.</summary>
    public const string Keys = "keys";

    /// <summary>Konzertflügel (groß, eigenes Paket).</summary>
    public const string ConcertGrand = "concert-grand";

    /// <summary>Mallets und Glocken.</summary>
    public const string Mallets = "mallets";

    /// <summary>Orchester- und Weltinstrumente.</summary>
    public const string Orchestra = "orchestra";

    /// <summary>Schlagzeug und Percussion (Kits für AF Pads).</summary>
    public const string Percussion = "percussion";

    /// <summary>Alle Pakete.</summary>
    public static IReadOnlyList<VcslPackage> All { get; } =
    [
        new(Keys, new("Pianos & keys", "Klaviere & Tasten"),
            new("Upright and grand piano, harpsichord, TX81Z FM piano and Clavisynth for the AF Sampler.", "Klavier, Flügel, Cembalo, TX81Z FM-Piano und Clavisynth für den AF Sampler.")),
        new(Percussion, new("Drums & percussion", "Schlagzeug & Percussion"),
            new("Two kits for AF Pads: an acoustic kit and world percussion (cajon, congas, bongos, darbuka …).", "Zwei Kits für AF Pads: ein Akustik-Kit und Weltpercussion (Cajon, Congas, Bongos, Darbuka …).")),
        new(Mallets, new("Mallets & bells", "Mallets & Glocken"),
            new("Vibraphone, marimba, xylophone, glockenspiel, tubular bells, hand chimes, kalimba and wine glasses.", "Vibraphon, Marimba, Xylophon, Glockenspiel, Röhrenglocken, Handglocken, Kalimba und Weingläser.")),
        new(Orchestra, new("Orchestral & world", "Orchester & Welt"),
            new("Concert and folk harp, tenor saxophone, recorder, pipe organ, harmonica, ocarina, đàn tranh and strumstick.", "Konzert- und Volksharfe, Tenorsaxophon, Blockflöte, Pfeifenorgel, Mundharmonika, Okarina, Đàn tranh und Strumstick.")),
        new(ConcertGrand, new("Concert grand (Steinway B)", "Konzertflügel (Steinway B)"),
            new("A Steinway B with three velocity layers – large, therefore a package of its own.", "Ein Steinway B mit drei Anschlagsstufen – groß, deshalb ein eigenes Paket.")),
    ];

    /// <summary>Paket zu einer Kennung; null, wenn es keins ist.</summary>
    public static VcslPackage? Find(string? identifier) => All.FirstOrDefault(package => package.Identifier == identifier);
}

/// <summary>
/// Lädt Pakete der Versilian Community Sample Library (VCSL, CC0) von GitHub: aus einem festen Stand des Repositorys
/// (<see cref="Commit"/>), Datei für Datei, mit Prüfung von Größe und Git-Prüfsumme. Abgebrochene Ladevorgänge setzen
/// fort (fertige Dateien bleiben). Danach läuft alles offline.
/// </summary>
public sealed class VcslLibrary
{
    /// <summary>Stand des Repositorys sgossner/VCSL, aus dem geladen wird.</summary>
    public const string Commit = "c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e";

    /// <summary>Adresse der Rohdateien dieses Stands.</summary>
    public const string RawBaseUrl = "https://raw.githubusercontent.com/sgossner/VCSL/" + Commit + "/";

    /// <summary>Seite des Projekts (Lizenz CC0).</summary>
    public const string ProjectUrl = "https://github.com/sgossner/VCSL";

    private const int ParallelDownloads = 4;
    private const string InstalledMarkerSuffix = ".installed";

    private readonly IReadOnlyList<VcslManifestEntry> _manifest;

    /// <summary>Legt die Bibliothek im Standardordner an (<see cref="VcslSounds.LibraryRoot"/>).</summary>
    public VcslLibrary()
        : this(VcslSounds.LibraryRoot)
    {
    }

    /// <summary>Legt die Bibliothek in einem Ordner an (der Ordner der VCSL selbst, z. B. …\Samples\vcsl).</summary>
    /// <param name="root">Ordner der VCSL.</param>
    /// <param name="manifest">Dateiliste (Tests geben eine eigene; sonst die mitgelieferte).</param>
    public VcslLibrary(string root, IReadOnlyList<VcslManifestEntry>? manifest = null)
    {
        Root = root;
        _manifest = manifest ?? VcslManifest.Entries;
    }

    /// <summary>Ordner der VCSL.</summary>
    public string Root { get; }

    /// <summary>
    /// Dateien eines Pakets: alle WAV-Dateien direkt in den Ordnern seiner Sampler-Klänge und die Dateien seiner Kits.
    /// </summary>
    public IReadOnlyList<VcslManifestEntry> FilesOf(VcslPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        IReadOnlyList<string> paths = VcslSounds.PathsOf(package.Identifier);
        HashSet<string> files = [.. paths.Where(path => !path.EndsWith('/'))];
        string[] folders = [.. paths.Where(path => path.EndsWith('/'))];
        return [.. _manifest.Where(entry => files.Contains(entry.Path)
            || folders.Any(folder => entry.Path.StartsWith(folder, StringComparison.Ordinal) && !entry.Path.AsSpan(folder.Length).Contains('/')))];
    }

    /// <summary>Größe eines Pakets in Bytes.</summary>
    public long SizeOf(VcslPackage package) => FilesOf(package).Sum(entry => entry.Size);

    /// <summary>True, wenn ein Paket vollständig geladen ist.</summary>
    public bool IsInstalled(VcslPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return File.Exists(markerPath(package));
    }

    /// <summary>Belegter Platz eines Pakets in Bytes (auch teilweise geladen).</summary>
    public long InstalledBytes(VcslPackage package) => FilesOf(package).Select(entry => pathOf(entry)).Where(File.Exists).Sum(path => new FileInfo(path).Length);

    /// <summary>Entfernt die Dateien eines Pakets.</summary>
    public void Remove(VcslPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        File.Delete(markerPath(package));
        foreach (VcslManifestEntry entry in FilesOf(package))
        {
            string path = pathOf(entry);
            File.Delete(path);
            File.Delete(path + ".part");
            deleteEmptyFolders(Path.GetDirectoryName(path));
        }
    }

    /// <summary>
    /// Lädt ein Paket: fehlende Dateien parallel, jede geprüft (Größe, SHA-1 des Git-Blobs); stimmt eine nicht, wird sie
    /// verworfen und der Vorgang bricht ab. Fortschritt 0 … 1 nach Bytes.
    /// </summary>
    /// <exception cref="InvalidDataException">Eine Datei ist beschädigt angekommen.</exception>
    public async Task InstallAsync(VcslPackage package, HttpClient http, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(http);
        IReadOnlyList<VcslManifestEntry> files = FilesOf(package);
        long total = Math.Max(1, files.Sum(entry => entry.Size));
        long done = 0;
        List<VcslManifestEntry> missing = [];
        foreach (VcslManifestEntry entry in files)
        {
            string path = pathOf(entry);
            if (File.Exists(path) && new FileInfo(path).Length == entry.Size)
            {
                done += entry.Size;
            }
            else
            {
                missing.Add(entry);
            }
        }

        progress?.Report((double)done / total);
        ParallelOptions options = new() { MaxDegreeOfParallelism = ParallelDownloads, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(missing, options, async (entry, token) =>
        {
            await downloadAsync(entry, http, read =>
            {
                long now = Interlocked.Add(ref done, read);
                progress?.Report(Math.Min(1.0, (double)now / total));
            }, token).ConfigureAwait(false);
        }).ConfigureAwait(false);

        Directory.CreateDirectory(Root);
        await File.WriteAllTextAsync(markerPath(package), Commit, cancellationToken).ConfigureAwait(false);
        progress?.Report(1.0);
    }

    /// <summary>SHA-1 eines Git-Blobs („blob Größe\0“ + Inhalt) als Hex-Text.</summary>
    public static string GitBlobSha1(ReadOnlySpan<byte> content)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"blob {content.Length}\0")));
        hash.AppendData(content);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>Adresse einer Datei (jeder Pfadabschnitt maskiert, „#“ und Leerzeichen eingeschlossen).</summary>
    public static Uri DownloadUri(VcslManifestEntry entry)
        => new(RawBaseUrl + string.Join('/', entry.Path.Split('/').Select(Uri.EscapeDataString)));

    // Eine Datei laden: in „.part“ schreiben, prüfen, dann umbenennen.
    private async Task downloadAsync(VcslManifestEntry entry, HttpClient http, Action<int> reportRead, CancellationToken cancellationToken)
    {
        string path = pathOf(entry);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string partial = path + ".part";
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"blob {entry.Size}\0")));
        long size = 0;
        try
        {
            using HttpResponseMessage response = await http.GetAsync(DownloadUri(entry), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (body.ConfigureAwait(false))
            {
                FileStream target = new(partial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
                await using (target.ConfigureAwait(false))
                {
                    byte[] buffer = new byte[1 << 16];
                    int read;
                    while ((read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        hash.AppendData(buffer, 0, read);
                        await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        size += read;
                        reportRead(read);
                    }
                }
            }
        }
        catch
        {
            // Abgebrochen oder fehlgeschlagen: keine halbe Datei liegen lassen.
            File.Delete(partial);
            throw;
        }

        if (size != entry.Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != entry.Sha1)
        {
            File.Delete(partial);
            throw new InvalidDataException("Checksum mismatch: " + entry.Path);
        }

        File.Move(partial, path, overwrite: true);
    }

    private string pathOf(VcslManifestEntry entry) => Path.Combine(Root, entry.Path.Replace('/', Path.DirectorySeparatorChar));

    private string markerPath(VcslPackage package) => MarkerPath(Root, package.Identifier);

    /// <summary>Vermerk „vollständig geladen“ eines Pakets.</summary>
    public static string MarkerPath(string root, string package) => Path.Combine(root, "." + package + InstalledMarkerSuffix);

    // Leere Ordner bis zum Bibliotheksordner entfernen.
    private void deleteEmptyFolders(string? folder)
    {
        string root = Path.GetFullPath(Root);
        while (!string.IsNullOrEmpty(folder) && Path.GetFullPath(folder).Length > root.Length && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
            folder = Path.GetDirectoryName(folder);
        }
    }
}
