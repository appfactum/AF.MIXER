using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Engine.Stems;

/// <summary>Eine Datei eines Modells, wie sie auf Hugging Face liegt.</summary>
/// <param name="FileName">Dateiname.</param>
/// <param name="ApproximateBytes">Ungefähre Größe (für die Anzeige vor dem Laden).</param>
/// <param name="StemIndex">Bei einem Bündel aus Spezialmodellen: welchen Stem diese Datei liefert; sonst −1 (alle).</param>
public sealed record StemModelFile(string FileName, long ApproximateBytes, int StemIndex = -1);

/// <summary>Ein Modell zum Trennen in Stems.</summary>
/// <param name="Identifier">Kennung (Ordnername).</param>
/// <param name="Name">Name.</param>
/// <param name="Note">Kurzbeschreibung.</param>
/// <param name="Repository">Hugging-Face-Repository (leer bei eigenen Dateien).</param>
/// <param name="Files">Dateien.</param>
/// <param name="LicenseNote">Herkunft und Lizenz, vor dem Laden gezeigt.</param>
/// <param name="LicenseUrl">Seite mit dem Lizenzvermerk.</param>
public sealed record StemModelInfo(string Identifier, LocalizedName Name, LocalizedName Note, string Repository, IReadOnlyList<StemModelFile> Files, LocalizedName LicenseNote, string LicenseUrl)
{
    /// <summary>Abtastrate des Modells.</summary>
    public const int SampleRate = 44_100;

    /// <summary>Länge eines Abschnitts in Samples (7,8 s).</summary>
    public const int SegmentLength = 343_980;

    /// <summary>Reihenfolge der Ausgänge: drums, bass, other, vocals (wie HTDemucs).</summary>
    public static IReadOnlyList<string> OutputOrder { get; } = ["drums", "bass", "other", "vocals"];

    /// <summary>Ungefähre Größe aller Dateien.</summary>
    public long ApproximateBytes => Files.Sum(file => file.ApproximateBytes);

    /// <summary>True, wenn das Modell aus einem Bündel von Spezialmodellen besteht (je Stem eines).</summary>
    public bool IsBag => Files.Count > 1;

    /// <summary>Adresse einer Datei zum Laden.</summary>
    public string DownloadUrl(StemModelFile file) => $"https://huggingface.co/{Repository}/resolve/main/{Uri.EscapeDataString(file?.FileName ?? string.Empty)}";

    /// <summary>Adresse der Dateiliste mit Prüfsummen (SHA-256 der großen Dateien).</summary>
    public string TreeUrl => $"https://huggingface.co/api/models/{Repository}/tree/main";
}

/// <summary>Die angebotenen Modelle.</summary>
public static class StemModelCatalog
{
    private static readonly LocalizedName DemucsLicense = new(
        "Origin: Meta, Demucs v4 (HTDemucs), exported to ONNX by StemSplit. Code MIT. The weights are labelled MIT on Hugging Face; the author earlier called them \"for research purposes\" – please read the note.",
        "Herkunft: Meta, Demucs v4 (HTDemucs), als ONNX von StemSplit. Code MIT. Die Gewichte sind auf Hugging Face als MIT gekennzeichnet; der Autor nannte sie früher „für Forschungszwecke“ – bitte den Vermerk lesen.");

    /// <summary>HTDemucs v4 (empfohlen): ein Modell für alle vier Stems.</summary>
    public static StemModelInfo HtDemucs { get; } = new(
        "htdemucs",
        new("HTDemucs v4 – recommended", "HTDemucs v4 – empfohlen"),
        new("4 stems: vocals, melody, bass, drums", "4 Stems: Gesang, Melodie, Bass, Drums"),
        "StemSplitio/htdemucs-onnx",
        [new StemModelFile("htdemucs_fp16weights.onnx", 166L * 1024 * 1024)],
        DemucsLicense,
        "https://huggingface.co/adefossez/HTDemucs/discussions/1");

    /// <summary>HTDemucs FT: vier Spezialmodelle, beste Qualität, etwa viermal langsamer.</summary>
    public static StemModelInfo HtDemucsFineTuned { get; } = new(
        "htdemucs_ft",
        new("HTDemucs FT – best quality", "HTDemucs FT – beste Qualität"),
        new("four specialist models, about 4× slower", "vier Spezialmodelle, etwa 4× langsamer"),
        "StemSplitio/htdemucs-ft-onnx",
        [
            new StemModelFile("htdemucs_ft_drums.onnx", 316L * 1024 * 1024, 0),
            new StemModelFile("htdemucs_ft_bass.onnx", 316L * 1024 * 1024, 1),
            new StemModelFile("htdemucs_ft_other.onnx", 316L * 1024 * 1024, 2),
            new StemModelFile("htdemucs_ft_vocals.onnx", 316L * 1024 * 1024, 3),
        ],
        DemucsLicense,
        "https://huggingface.co/adefossez/HTDemucs/discussions/1");

    /// <summary>Alle Modelle zum Laden.</summary>
    public static IReadOnlyList<StemModelInfo> All { get; } = [HtDemucs, HtDemucsFineTuned];

    /// <summary>Modell nach Kennung.</summary>
    public static StemModelInfo? Find(string identifier) => All.FirstOrDefault(model => model.Identifier == identifier);
}
