using System.Runtime.InteropServices;

namespace AF.Mixer.PluginInterop;

/// <summary>
/// Angaben eines Plugins zu ARA (Audio Random Access – das Plugin sieht die ganze Aufnahme statt nur des laufenden
/// Signals, z. B. Melodyne). Gelesen aus der ARA-Fabrik des Plugins (ARA_API, ARAInterface.h, Apache-Lizenz 2.0).
/// </summary>
public sealed class AraFactoryInfo
{
    /// <summary>ARA 2.0 (erste Fassung) – ab hier lässt sich ein Plugin in Rollen (Wiedergabe, Bearbeitung, Ansicht) binden.</summary>
    public const int Generation20Draft = 3;

    /// <summary>Kleinste gültige Größe der Fabrik-Struktur (bis einschließlich supportedPlaybackTransformationFlags).</summary>
    public const int MinimumFactorySize = 124;

    /// <summary>Niedrigste unterstützte ARA-Generation (1 = 1.0-Entwurf, 2 = 1.0, 3 = 2.0-Entwurf, 4 = 2.0, 6 = 2.3).</summary>
    public int LowestGeneration { get; set; }

    /// <summary>Höchste unterstützte ARA-Generation.</summary>
    public int HighestGeneration { get; set; }

    /// <summary>Kennung der Fabrik.</summary>
    public string FactoryId { get; set; } = string.Empty;

    /// <summary>Name des Plugins laut ARA.</summary>
    public string PluginName { get; set; } = string.Empty;

    /// <summary>Hersteller.</summary>
    public string Manufacturer { get; set; } = string.Empty;

    /// <summary>Version.</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Kennung, unter der das Plugin seinen Stand im Projekt ablegt.</summary>
    public string DocumentArchiveId { get; set; } = string.Empty;

    /// <summary>Was das Plugin aus dem Audio erkennen kann (10 Noten, 11 Zählzeiten, 20 Tempo, 21 Taktarten, 31 Stimmung, 42 Tonart, 45 Akkorde).</summary>
    public List<int> AnalyzableContentTypes { get; set; } = [];

    /// <summary>Was das Plugin bei der Wiedergabe selbst übernimmt (Bit 0: Dehnen, Bit 1: Dehnen nach Tempo, Bit 2/3: Blenden).</summary>
    public int PlaybackTransformations { get; set; }

    /// <summary>
    /// Liest die Angaben aus der Fabrik-Struktur im Speicher des Plugins (Byte-Packung 1 auf x86/x64, wie ARA sie
    /// vorgibt). Liefert null, wenn die Struktur nicht plausibel ist.
    /// </summary>
    /// <param name="factory">Zeiger auf die ARAFactory.</param>
    public static unsafe AraFactoryInfo? Read(IntPtr factory)
    {
        if (factory == IntPtr.Zero || IntPtr.Size != 8)
        {
            return null;
        }

        byte* data = (byte*)factory;
        ulong structSize = *(ulong*)data;
        if (structSize < MinimumFactorySize || structSize > 4096)
        {
            return null;
        }

        int lowest = *(int*)(data + 8);
        int highest = *(int*)(data + 12);
        if (lowest < 1 || highest < lowest || highest > 64)
        {
            return null;
        }

        AraFactoryInfo info = new()
        {
            LowestGeneration = lowest,
            HighestGeneration = highest,
            FactoryId = Text(*(IntPtr*)(data + 16)),
            PluginName = Text(*(IntPtr*)(data + 40)),
            Manufacturer = Text(*(IntPtr*)(data + 48)),
            Version = Text(*(IntPtr*)(data + 64)),
            DocumentArchiveId = Text(*(IntPtr*)(data + 80)),
            PlaybackTransformations = *(int*)(data + 120),
        };
        ulong typeCount = *(ulong*)(data + 104);
        int* types = *(int**)(data + 112);
        if (types != null && typeCount <= 64)
        {
            for (ulong index = 0; index < typeCount; index++)
            {
                info.AnalyzableContentTypes.Add(types[index]);
            }
        }

        return info;
    }

    private static string Text(IntPtr utf8) => utf8 == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUTF8(utf8) ?? string.Empty;
}
