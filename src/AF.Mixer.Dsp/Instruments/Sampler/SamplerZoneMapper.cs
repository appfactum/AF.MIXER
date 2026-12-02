using System.Globalization;
using System.Text.RegularExpressions;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>Wie Zonen beim Verteilen bis zum nächsten Grundton gefüllt werden.</summary>
public enum ZoneFillMode
{
    /// <summary>Je zur Hälfte nach unten und oben.</summary>
    Centered,

    /// <summary>Vom Grundton nach oben bis vor den nächsten.</summary>
    Up,

    /// <summary>Vom Grundton nach unten bis nach dem vorigen.</summary>
    Down,
}

/// <summary>Eine Datei mit erkanntem Grundton und Pegel, bereit zum Verteilen.</summary>
/// <param name="FilePath">Datei.</param>
/// <param name="RootKey">Grundton (MIDI-Note).</param>
/// <param name="TuneCents">Korrektur in Cent (negativ zur Abweichung, damit der Grundton sauber klingt).</param>
/// <param name="LoudnessDecibels">Pegel (für die Reihenfolge der Anschlagsschichten).</param>
/// <param name="Velocity">Anschlag aus dem Dateinamen (obere Grenze der Schicht) oder null.</param>
/// <param name="IsRootFromFile">True, wenn der Grundton aus der Datei (WAV „smpl“) oder dem Namen stammt.</param>
public sealed record ZoneSource(string FilePath, int RootKey, double TuneCents, double LoudnessDecibels, int? Velocity = null, bool IsRootFromFile = false);

/// <summary>
/// Legt Dateien als Zonen auf Tasten – die vier Ablageflächen der Seite Sample: auf eine Taste, über Tasten verteilen
/// (Grundton erkennen, Zonen bis zum Nachbarn füllen, gleiche Grundtöne werden Anschlagsschichten nach Pegel),
/// chromatisch ab einer Taste und nach den Dateinamen.
/// </summary>
public static partial class SamplerZoneMapper
{
    /// <summary>Untersucht eine Datei: Grundton (aus der Datei, sonst erkannt) und Pegel; null, wenn sie nicht lesbar ist.</summary>
    public static ZoneSource? Analyze(string filePath)
    {
        SampleData? data = SamplerZoneBuilder.LoadFile(filePath);
        if (data is null)
        {
            return null;
        }

        float[] mono = AudioFeatures.Mono(data.Samples, data.RightSamples);
        (int? nameKey, int? nameVelocity) = ParseFileName(Path.GetFileNameWithoutExtension(filePath));
        double loudness = AudioFeatures.RmsDecibels(mono, 0, Math.Min(mono.Length, data.SampleRate));
        if (data.RootKeyFromFile is { } fileRoot)
        {
            return new ZoneSource(filePath, fileRoot, 0.0, loudness, nameVelocity, IsRootFromFile: true);
        }

        RootKeyEstimate? detected = RootKeyDetector.Detect(mono, data.SampleRate);
        if (detected is { IsPitchClassOnly: false } estimate)
        {
            return new ZoneSource(filePath, estimate.Note, -estimate.Cents, loudness, nameVelocity);
        }

        return new ZoneSource(filePath, nameKey ?? detected?.Note ?? 60, 0.0, loudness, nameVelocity, IsRootFromFile: nameKey is not null);
    }

    /// <summary>Alle Dateien auf eine Taste; mehrere werden Anschlagsschichten nach Pegel (Grundton = diese Taste).</summary>
    public static List<SamplerZoneSettings> OnKey(IReadOnlyList<ZoneSource> sources, int key)
    {
        ArgumentNullException.ThrowIfNull(sources);
        List<ZoneSource> ordered = [.. sources.OrderBy(source => source.Velocity ?? 0).ThenBy(source => source.LoudnessDecibels)];
        List<SamplerZoneSettings> zones = [];
        for (int index = 0; index < ordered.Count; index++)
        {
            (int low, int high) = VelocityRange(ordered, index);
            zones.Add(Zone(ordered[index], key, key, key, low, high, 0.0));
        }

        return zones;
    }

    /// <summary>
    /// Über Tasten verteilen: jede Datei auf ihren Grundton, Zonen bis zum Nachbarn gefüllt; gleiche Grundtöne werden
    /// Anschlagsschichten (nach dem Anschlag im Namen, sonst nach dem Pegel).
    /// </summary>
    public static List<SamplerZoneSettings> SpreadOverKeys(IReadOnlyList<ZoneSource> sources, ZoneFillMode mode, int lowestKey = 0, int highestKey = 127)
    {
        ArgumentNullException.ThrowIfNull(sources);
        List<IGrouping<int, ZoneSource>> groups = [.. sources.GroupBy(source => source.RootKey).OrderBy(group => group.Key)];
        List<SamplerZoneSettings> zones = [];
        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            int root = groups[groupIndex].Key;
            int previous = groupIndex > 0 ? groups[groupIndex - 1].Key : -1;
            int next = groupIndex < groups.Count - 1 ? groups[groupIndex + 1].Key : -1;
            (int low, int high) = mode switch
            {
                ZoneFillMode.Up => (groupIndex == 0 ? lowestKey : root, next < 0 ? highestKey : next - 1),
                ZoneFillMode.Down => (previous < 0 ? lowestKey : previous + 1, groupIndex == groups.Count - 1 ? highestKey : root),
                _ => (previous < 0 ? lowestKey : ((previous + root) / 2) + 1, next < 0 ? highestKey : (root + next) / 2),
            };
            List<ZoneSource> layers = [.. groups[groupIndex].OrderBy(source => source.Velocity ?? 0).ThenBy(source => source.LoudnessDecibels)];
            for (int layerIndex = 0; layerIndex < layers.Count; layerIndex++)
            {
                (int lowVelocity, int highVelocity) = VelocityRange(layers, layerIndex);
                zones.Add(Zone(layers[layerIndex], Math.Clamp(low, 0, 127), Math.Clamp(Math.Max(low, high), 0, 127), root, lowVelocity, highVelocity, layers[layerIndex].TuneCents));
            }
        }

        return zones;
    }

    /// <summary>Chromatisch: eine Datei je Taste ab <paramref name="startKey"/>, ohne Analyse (Grundton = Taste).</summary>
    public static List<SamplerZoneSettings> Chromatic(IReadOnlyList<string> files, int startKey)
    {
        ArgumentNullException.ThrowIfNull(files);
        List<SamplerZoneSettings> zones = [];
        for (int index = 0; index < files.Count && startKey + index <= 127; index++)
        {
            int key = startKey + index;
            zones.Add(Zone(new ZoneSource(files[index], key, 0.0, 0.0), key, key, key, 1, 127, 0.0));
        }

        return zones;
    }

    /// <summary>Aus den Dateinamen: Taste („C3“, „F#2“, „60“) und Anschlag („v100“, „pp“ … „ff“); dann wie Verteilen.</summary>
    public static List<SamplerZoneSettings> FromFileNames(IReadOnlyList<string> files, ZoneFillMode mode)
    {
        ArgumentNullException.ThrowIfNull(files);
        List<ZoneSource> sources = [];
        foreach (string file in files)
        {
            (int? key, int? velocity) = ParseFileName(Path.GetFileNameWithoutExtension(file));
            sources.Add(new ZoneSource(file, key ?? 60, 0.0, velocity ?? 0, velocity, IsRootFromFile: key is not null));
        }

        return SpreadOverKeys(sources, mode);
    }

    /// <summary>Liest Taste und Anschlag aus einem Dateinamen (C4 = 60); null, was nicht vorkommt.</summary>
    public static (int? Key, int? Velocity) ParseFileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int? key = null, velocity = null;
        Match note = NotePattern().Match(name);
        if (note.Success)
        {
            int pitchClass = char.ToUpperInvariant(note.Groups["letter"].Value[0]) switch
            {
                'C' => 0,
                'D' => 2,
                'E' => 4,
                'F' => 5,
                'G' => 7,
                'A' => 9,
                _ => 11,
            };
            string accidental = note.Groups["accidental"].Value;
            pitchClass += accidental is "#" or "s" ? 1 : accidental == "b" ? -1 : 0;
            int octave = int.Parse(note.Groups["octave"].Value, CultureInfo.InvariantCulture);
            key = Math.Clamp(((octave + 1) * 12) + pitchClass, 0, 127);
        }

        Match velocityMatch = VelocityPattern().Match(name);
        if (velocityMatch.Success)
        {
            velocity = Math.Clamp(int.Parse(velocityMatch.Groups["value"].Value, CultureInfo.InvariantCulture), 1, 127);
        }
        else
        {
            Match dynamic = DynamicPattern().Match(name);
            if (dynamic.Success)
            {
                velocity = dynamic.Groups["dynamic"].Value.ToLowerInvariant() switch
                {
                    "ppp" => 16,
                    "pp" => 32,
                    "p" => 48,
                    "mp" => 64,
                    "mf" => 80,
                    "f" => 96,
                    "ff" => 112,
                    _ => 127,
                };
            }
        }

        if (key is null && NumberPattern().Match(name) is { Success: true } number
            && int.TryParse(number.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int midi) && midi is >= 0 and <= 127)
        {
            key = midi;
        }

        return (key, velocity);
    }

    // Schicht i von n: nach dem Anschlag im Namen (obere Grenze), sonst gleichmäßig aufgeteilt.
    private static (int Low, int High) VelocityRange(List<ZoneSource> layers, int index)
    {
        if (layers.All(layer => layer.Velocity is not null))
        {
            int low = index == 0 ? 1 : layers[index - 1].Velocity!.Value + 1;
            int high = index == layers.Count - 1 ? 127 : layers[index].Velocity!.Value;
            return (Math.Clamp(low, 1, 127), Math.Clamp(Math.Max(low, high), 1, 127));
        }

        int count = layers.Count;
        return (1 + (index * 127 / count), (index + 1) * 127 / count);
    }

    private static SamplerZoneSettings Zone(ZoneSource source, int lowKey, int highKey, int rootKey, int lowVelocity, int highVelocity, double tuneCents) => new()
    {
        Name = Path.GetFileNameWithoutExtension(source.FilePath),
        FilePath = source.FilePath,
        LowKey = lowKey,
        HighKey = highKey,
        RootKey = rootKey,
        LowVelocity = lowVelocity,
        HighVelocity = highVelocity,
        TuneCents = tuneCents,
    };

    [GeneratedRegex(@"(?<![A-Za-z])(?<letter>[A-Ga-g])(?<accidental>#|b|s)?(?<octave>-?\d)(?!\d)")]
    private static partial Regex NotePattern();

    [GeneratedRegex(@"(?<![A-Za-z])[vV](?<value>\d{1,3})(?!\d)")]
    private static partial Regex VelocityPattern();

    [GeneratedRegex(@"(?<![A-Za-z])(?<dynamic>ppp|pp|mp|mf|ff|fff|p|f)(?![A-Za-z])", RegexOptions.IgnoreCase)]
    private static partial Regex DynamicPattern();

    [GeneratedRegex(@"(?<!\d)(?<value>\d{2,3})(?!\d)")]
    private static partial Regex NumberPattern();
}
