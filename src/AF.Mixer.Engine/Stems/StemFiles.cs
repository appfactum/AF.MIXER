using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Engine.Stems;

/// <summary>Wo die Stems eines Songs gespeichert werden.</summary>
public enum StemStorageLocation
{
    /// <summary>Im Projektordner (Ordner „Stems“), wandert mit dem Projekt.</summary>
    ProjectFolder,

    /// <summary>Neben der Originaldatei (wie Serato).</summary>
    NextToSong,

    /// <summary>In einem gemeinsamen Zwischenspeicher für alle Projekte.</summary>
    SharedCache,
}

/// <summary>
/// Dateien der Stems: am Ende je Stem eine WAV-Datei (vocals, other, bass, drums; 32 Bit Gleitkomma, Abtastrate des
/// Songs), während der Trennung Teildateien (.part, roh, 44,1 kHz, links/rechts verschränkt) und progress.json, damit
/// fertige Abschnitte schon spielen.
/// </summary>
public static class StemFiles
{
    /// <summary>Gemeinsamer Zwischenspeicher.</summary>
    public static string SharedCacheRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Stems");

    /// <summary>Ordner für die Stems eines Songs (Name + kurzer Fingerabdruck aus Pfad, Größe und Änderungszeit).</summary>
    public static string FolderFor(string songPath, StemStorageLocation location, string? projectFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(songPath);
        string fullPath = Path.GetFullPath(songPath);
        string songName = Path.GetFileNameWithoutExtension(fullPath);
        FileInfo info = new(fullPath);
        string stamp = info.Exists ? string.Create(CultureInfo.InvariantCulture, $"{info.Length}|{info.LastWriteTimeUtc.Ticks}") : string.Empty;
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath.ToUpperInvariant() + "|" + stamp)))[..8].ToLowerInvariant();
        string folderName = SafeName(songName) + "-" + hash;
        return location switch
        {
            StemStorageLocation.NextToSong => Path.Combine(Path.GetDirectoryName(fullPath) ?? string.Empty, SafeName(songName) + " Stems"),
            StemStorageLocation.ProjectFolder when !string.IsNullOrWhiteSpace(projectFolder) => Path.Combine(projectFolder, "Stems", folderName),
            _ => Path.Combine(SharedCacheRoot, folderName),
        };
    }

    /// <summary>True, wenn alle vier Stems fertig vorliegen.</summary>
    public static bool HasFinalStems(string folder)
        => Enum.GetValues<SamplerStem>().All(stem => SamplerZoneBuilder.StemFilePath(folder, stem) is not null);

    /// <summary>Schreibt die fertigen Stems und räumt Teildateien weg.</summary>
    public static void WriteFinal(StemSet stems, string folder)
    {
        ArgumentNullException.ThrowIfNull(stems);
        Directory.CreateDirectory(folder);
        IReadOnlyList<AudioSource> ordered = stems.InSamplerOrder;
        for (int stemIndex = 0; stemIndex < 4; stemIndex++)
        {
            AudioSource source = ordered[stemIndex];
            string path = Path.Combine(folder, SamplerStems.FileStem((SamplerStem)stemIndex) + ".wav");
            string temporary = path + ".tmp";
            float[] interleaved = new float[source.FrameCount * 2];
            for (int frame = 0; frame < source.FrameCount; frame++)
            {
                interleaved[2 * frame] = source.Left[frame];
                interleaved[(2 * frame) + 1] = source.Right[frame];
            }

            using (WaveFileWriter writer = new(temporary, (int)Math.Round(stems.SampleRate), 2))
            {
                writer.WriteInterleavedSamples(interleaved);
            }

            File.Move(temporary, path, overwrite: true);
        }

        DeletePartial(folder);
    }

    /// <summary>Beginnt Teildateien (leert alte).</summary>
    public static void BeginPartial(string folder, long totalFrames)
    {
        Directory.CreateDirectory(folder);
        foreach (SamplerStem stem in Enum.GetValues<SamplerStem>())
        {
            File.WriteAllBytes(SamplerStems.PartialPath(folder, stem), []);
        }

        WriteProgress(folder, 0, totalFrames);
    }

    /// <summary>
    /// Hängt einen fertigen Abschnitt an (Kanäle wie vom Modell: drums, bass, other, vocals, je links/rechts) und
    /// meldet ihn in progress.json.
    /// </summary>
    public static void AppendPartial(string folder, long from, float[][] part, long totalFrames)
    {
        ArgumentNullException.ThrowIfNull(part);
        int count = part[0].Length;
        for (int output = 0; output < 4; output++)
        {
            SamplerStem stem = StemOfOutput(output);
            byte[] bytes = new byte[count * 8];
            for (int frame = 0; frame < count; frame++)
            {
                BitConverter.TryWriteBytes(bytes.AsSpan(frame * 8, 4), part[2 * output][frame]);
                BitConverter.TryWriteBytes(bytes.AsSpan((frame * 8) + 4, 4), part[(2 * output) + 1][frame]);
            }

            using FileStream stream = new(SamplerStems.PartialPath(folder, stem), FileMode.Append, FileAccess.Write, FileShare.Read);
            stream.Write(bytes);
        }

        WriteProgress(folder, from + count, totalFrames);
    }

    /// <summary>Entfernt Teildateien und progress.json.</summary>
    public static void DeletePartial(string folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            return;
        }

        foreach (SamplerStem stem in Enum.GetValues<SamplerStem>())
        {
            File.Delete(SamplerStems.PartialPath(folder, stem));
        }

        File.Delete(Path.Combine(folder, SamplerStems.ProgressFileName));
    }

    /// <summary>Stem eines Modellausgangs (drums, bass, other, vocals).</summary>
    public static SamplerStem StemOfOutput(int output) => output switch
    {
        0 => SamplerStem.Drums,
        1 => SamplerStem.Bass,
        2 => SamplerStem.Melody,
        _ => SamplerStem.Vocals,
    };

    private static void WriteProgress(string folder, long readyFrames, long totalFrames)
    {
        string path = Path.Combine(folder, SamplerStems.ProgressFileName);
        string text = string.Create(CultureInfo.InvariantCulture, $"{{\"sampleRate\":{StemModelInfo.SampleRate},\"readyFrames\":{readyFrames},\"totalFrames\":{totalFrames}}}");
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, overwrite: true);
    }

    private static string SafeName(string name)
        => string.Concat(name.Select(character => Path.GetInvalidFileNameChars().Contains(character) || character is '/' or '\\' ? '_' : character)).Trim();
}
