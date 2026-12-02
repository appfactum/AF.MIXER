using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace AF.Mixer.Engine.Stems;

/// <summary>
/// Lädt Modelle für die Stem-Trennung beim ersten Gebrauch und prüft sie: Größe und SHA-256 kommen aus der Dateiliste
/// von Hugging Face; stimmt eine Prüfsumme nicht, wird die Datei verworfen. Danach läuft alles offline.
/// </summary>
public sealed class StemModelStore
{
    /// <summary>Legt den Speicher in einem Ordner an.</summary>
    public StemModelStore(string root) => Root = root;

    /// <summary>Standardordner (lokale Anwendungsdaten).</summary>
    public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Models");

    /// <summary>Ordner aller Modelle.</summary>
    public string Root { get; }

    /// <summary>Ordner eines Modells.</summary>
    public string FolderOf(StemModelInfo model) => Path.Combine(Root, model?.Identifier ?? string.Empty);

    /// <summary>Pfade der Dateien eines Modells (in der Reihenfolge des Katalogs).</summary>
    public IReadOnlyList<string> FilePaths(StemModelInfo model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return [.. model.Files.Select(file => Path.Combine(FolderOf(model), file.FileName))];
    }

    /// <summary>True, wenn alle Dateien geladen und geprüft sind (Prüfvermerk vorhanden, Größe stimmt).</summary>
    public bool IsInstalled(StemModelInfo model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return FilePaths(model).All(path => File.Exists(path) && ReadCheck(path) is { } check && new FileInfo(path).Length == check.Size);
    }

    /// <summary>Belegter Platz eines Modells in Bytes (0, wenn nicht geladen).</summary>
    public long InstalledBytes(StemModelInfo model) => FilePaths(model).Where(File.Exists).Sum(path => new FileInfo(path).Length);

    /// <summary>Entfernt ein Modell.</summary>
    public void Remove(StemModelInfo model)
    {
        string folder = FolderOf(model);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Lädt ein Modell (alle Dateien) und prüft Größe und SHA-256.</summary>
    /// <exception cref="InvalidDataException">Datei fehlt in der Liste oder Prüfsumme stimmt nicht.</exception>
    public async Task InstallAsync(StemModelInfo model, HttpClient http, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(http);
        Dictionary<string, (string Sha256, long Size)> expected = await ReadTreeAsync(http, model.TreeUrl, cancellationToken).ConfigureAwait(false);
        string folder = FolderOf(model);
        Directory.CreateDirectory(folder);
        long total = model.Files.Sum(file => expected.TryGetValue(file.FileName, out (string Sha256, long Size) entry) ? entry.Size : file.ApproximateBytes);
        long done = 0;
        foreach (StemModelFile file in model.Files)
        {
            if (!expected.TryGetValue(file.FileName, out (string Sha256, long Size) check))
            {
                throw new InvalidDataException("Model file not listed: " + file.FileName);
            }

            string path = Path.Combine(folder, file.FileName);
            if (File.Exists(path) && ReadCheck(path) is { } existing && existing.Sha256 == check.Sha256 && new FileInfo(path).Length == check.Size)
            {
                done += check.Size;
                progress?.Report(total > 0 ? (double)done / total : 1.0);
                continue;
            }

            string partial = path + ".part";
            using (HttpResponseMessage response = await http.GetAsync(new Uri(model.DownloadUrl(file)), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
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
                            done += read;
                            progress?.Report(total > 0 ? Math.Min(1.0, (double)done / total) : 0.0);
                        }
                    }
                }

                string actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                long size = new FileInfo(partial).Length;
                if (actual != check.Sha256 || size != check.Size)
                {
                    File.Delete(partial);
                    throw new InvalidDataException("Checksum mismatch: " + file.FileName);
                }
            }

            File.Move(partial, path, overwrite: true);
            WriteCheck(path, check.Sha256, check.Size);
        }

        progress?.Report(1.0);
    }

    private static async Task<Dictionary<string, (string Sha256, long Size)>> ReadTreeAsync(HttpClient http, string url, CancellationToken cancellationToken)
    {
        string text = await http.GetStringAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
        Dictionary<string, (string Sha256, long Size)> entries = new(StringComparer.Ordinal);
        using JsonDocument document = JsonDocument.Parse(text);
        foreach (JsonElement entry in document.RootElement.EnumerateArray())
        {
            if (entry.TryGetProperty("path", out JsonElement path) && entry.TryGetProperty("lfs", out JsonElement lfs)
                && lfs.TryGetProperty("oid", out JsonElement oid) && lfs.TryGetProperty("size", out JsonElement size))
            {
                entries[path.GetString() ?? string.Empty] = ((oid.GetString() ?? string.Empty).ToLowerInvariant(), size.GetInt64());
            }
        }

        return entries;
    }

    private static (string Sha256, long Size)? ReadCheck(string path)
    {
        string checkPath = path + ".sha256";
        if (!File.Exists(checkPath))
        {
            return null;
        }

        string[] parts = File.ReadAllText(checkPath).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long size) ? (parts[0], size) : null;
    }

    private static void WriteCheck(string path, string sha256, long size)
        => File.WriteAllText(path + ".sha256", string.Create(CultureInfo.InvariantCulture, $"{sha256} {size}"));
}
