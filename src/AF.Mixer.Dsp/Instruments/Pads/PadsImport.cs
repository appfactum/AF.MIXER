using System.Text.RegularExpressions;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Ergebnis eines Imports.</summary>
/// <param name="AssignedPads">Belegte Pads (Nummern 0 … 63).</param>
/// <param name="SkippedFiles">Dateien, die nicht passten oder nicht lesbar waren.</param>
public sealed record PadsImportResult(IReadOnlyList<int> AssignedPads, int SkippedFiles);

/// <summary>
/// Bringt Samples auf die Pads: eine WAV-Datei auf ein Pad, einen Ordner auf mehrere Pads (gleich benannte Dateien mit
/// Nummer – „Snare_v1“, „Snare_v2“ oder „Hat_rr1“ – werden Ebenen eines Pads nach Anschlag bzw. reihum; erkannte
/// Namen wie Kick, Snare oder Hi-Hat landen auf ihrem Pad nach General MIDI) und SFZ-Kits (Regionen je Note mit
/// Anschlagbereichen und Wechselfolgen). Außerhalb des Echtzeit-Threads.
/// </summary>
public static partial class PadsImport
{
    /// <summary>Endungen, die als Sample gelten.</summary>
    public static IReadOnlyList<string> SampleExtensions { get; } = [".wav", ".aif", ".aiff", ".flac", ".mp3", ".ogg", ".m4a", ".wma"];

    /// <summary>Die Datei ist ein Sample (nach der Endung).</summary>
    public static bool IsSampleFile(string? path) => SampleExtensions.Contains(Path.GetExtension(path ?? string.Empty), StringComparer.OrdinalIgnoreCase);

    // Erkannte Namen → Pad nach General MIDI (Bank A).
    private static readonly (string[] Words, int Note)[] s_namedPads =
    [
        (["kick", "bd", "bassdrum", "bass drum"], 36),
        (["rim", "sidestick", "side stick"], 37),
        (["clap", "cp"], 39),
        (["snare", "sd", "snr"], 38),
        (["open hat", "openhat", "open hh", "oh", "hat open", "hh open", "ohh"], 46),
        (["pedal", "phh"], 44),
        (["hat", "hh", "hihat", "hi-hat", "chh", "ch"], 42),
        (["low tom", "lowtom", "tom low", "lt", "floor"], 41),
        (["mid tom", "midtom", "tom mid", "mt"], 45),
        (["high tom", "hightom", "tom high", "ht", "tom"], 48),
        (["crash", "cymbal", "cy"], 49),
        (["ride", "rd"], 51),
        (["cowbell", "cb", "bell"], 56),
        (["shaker", "shk", "maracas"], 70),
        (["tamb", "tambourine"], 54),
        (["conga"], 63),
        (["bongo"], 61),
        (["perc", "fx"], 52),
    ];

    /// <summary>Legt eine Audiodatei als einzige Ebene auf ein Pad (Name aus der Datei).</summary>
    public static bool ImportFile(PadsParameters kit, int padIndex, string path)
    {
        ArgumentNullException.ThrowIfNull(kit);
        if ((uint)padIndex >= PadsParameters.PadCount || PadSamples.LoadFile(path) is null)
        {
            return false;
        }

        PadSettings pad = kit.Pads[padIndex];
        pad.Name = Path.GetFileNameWithoutExtension(path);
        pad.Layers = [new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }];
        pad.LayerMode = PadLayerMode.Velocity;
        return true;
    }

    /// <summary>
    /// Verteilt die WAV-Dateien eines Ordners auf die Pads ab <paramref name="firstPad"/> (sie werden überschrieben);
    /// erkannte Namen landen – wenn <paramref name="mapByName"/> – auf ihrem Pad nach General MIDI, sofern es frei ist.
    /// Nummern ohne Kennung („Kick 01“, „Kick 02“) sind verschiedene Klänge, „_v1“/„_rr1“ Ebenen eines Pads.
    /// </summary>
    public static PadsImportResult ImportFolder(PadsParameters kit, string folder, int firstPad = 0, bool mapByName = true)
    {
        ArgumentNullException.ThrowIfNull(kit);
        if (!Directory.Exists(folder))
        {
            return new PadsImportResult([], 0);
        }

        string[] files = [.. Directory.EnumerateFiles(folder)
            .Where(file => SampleExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)];
        int skipped = 0;
        List<(string Stem, bool IsRoundRobin, List<(int Number, string Path)> Files)> groups = [];
        foreach (string file in files)
        {
            if (PadSamples.LoadFile(file) is null)
            {
                skipped++;
                continue;
            }

            (string stem, bool isRoundRobin, int number) = SplitName(Path.GetFileNameWithoutExtension(file));
            int existing = groups.FindIndex(group => group.Stem.Equals(stem, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0 && groups[existing].Files.Count < PadsParameters.MaximumLayers)
            {
                groups[existing].Files.Add((number, file));
            }
            else
            {
                groups.Add((stem, isRoundRobin, [(number, file)]));
            }
        }

        // Pads vor dem ersten Ziel-Pad bleiben unberührt, ab ihm wird überschrieben.
        bool[] used = [.. Enumerable.Range(0, PadsParameters.PadCount).Select(index => index < firstPad)];
        List<int> assigned = [];
        List<(string Stem, bool IsRoundRobin, List<(int Number, string Path)> Files)> unplaced = [];
        foreach (var group in groups)
        {
            int padIndex = mapByName && NamedNote(group.Stem) is int note ? note - PadsParameters.FirstNote : -1;
            if (padIndex >= firstPad && padIndex < PadsParameters.PadCount && !used[padIndex])
            {
                Assign(kit, padIndex, group.Stem, group.IsRoundRobin, group.Files);
                used[padIndex] = true;
                assigned.Add(padIndex);
            }
            else
            {
                unplaced.Add(group);
            }
        }

        int next = Math.Clamp(firstPad, 0, PadsParameters.PadCount);
        foreach (var group in unplaced)
        {
            while (next < PadsParameters.PadCount && used[next])
            {
                next++;
            }

            if (next >= PadsParameters.PadCount)
            {
                skipped += group.Files.Count;
                continue;
            }

            Assign(kit, next, group.Stem, group.IsRoundRobin, group.Files);
            used[next] = true;
            assigned.Add(next);
        }

        assigned.Sort();
        return new PadsImportResult(assigned, skipped);
    }

    /// <summary>
    /// Liest ein SFZ-Kit: jede Region, deren Tasten ein Pad treffen (Noten 36–99), wird Ebene dieses Pads – mit
    /// Anschlagbereich, Pegel, Panorama und Stimmung; Wechselfolgen (seq_length) werden „reihum“, Gruppen mit
    /// off_by werden Choke-Gruppen.
    /// </summary>
    public static PadsImportResult ImportSfz(PadsParameters kit, string sfzPath)
    {
        ArgumentNullException.ThrowIfNull(kit);
        if (!File.Exists(sfzPath))
        {
            return new PadsImportResult([], 0);
        }

        Dictionary<SampleData, string> paths = new(ReferenceEqualityComparer.Instance);
        SampleData Load(string path)
        {
            SampleData data = WaveFileReader.Read(path);
            paths[data] = path;
            PadSamples.Store("file:" + path, new PadSample(Path.GetFileNameWithoutExtension(path), data.Samples, data.RightSamples, data.SampleRate));
            return data;
        }

        SfzInstrument instrument;
        try
        {
            string text = File.ReadAllText(sfzPath);
            string baseDirectory = Path.GetDirectoryName(Path.GetFullPath(sfzPath)) ?? string.Empty;
            instrument = SfzReader.Parse(text, baseDirectory, Path.GetFileNameWithoutExtension(sfzPath), Load);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new PadsImportResult([], 0);
        }

        SortedSet<int> assigned = [];
        Dictionary<int, int> chokeGroups = [];
        int skipped = instrument.MissingSampleCount + instrument.UnsupportedSampleCount;
        foreach (SampleZone zone in instrument.Zones)
        {
            if (!paths.TryGetValue(zone.Sample, out string? path))
            {
                skipped++;
                continue;
            }

            int low = Math.Max(zone.LowKey, PadsParameters.FirstNote);
            int high = Math.Min(zone.HighKey, PadsParameters.FirstNote + PadsParameters.PadCount - 1);
            if (low > high)
            {
                skipped++;
                continue;
            }

            for (int note = low; note <= high; note++)
            {
                int padIndex = note - PadsParameters.FirstNote;
                PadSettings pad = kit.Pads[padIndex];
                if (!assigned.Contains(padIndex))
                {
                    pad.Layers = [];
                    pad.Name = Path.GetFileNameWithoutExtension(path);
                    pad.LayerMode = PadLayerMode.Velocity;
                    pad.ChokeGroup = 0;
                    assigned.Add(padIndex);
                }

                if (pad.Layers.Count >= PadsParameters.MaximumLayers)
                {
                    skipped++;
                    continue;
                }

                if (zone.SequenceLength > 1)
                {
                    pad.LayerMode = PadLayerMode.RoundRobin;
                }

                long length = Math.Max(1, zone.Sample.Samples.Length);
                pad.Layers.Add(new PadLayerSettings
                {
                    Source = PadLayerSource.File,
                    FilePath = path,
                    LevelDecibels = zone.VolumeDecibels,
                    Pan = Math.Clamp(zone.Pan, -1.0, 1.0),
                    TuneSemitones = Math.Clamp(((note - zone.RootKey) * zone.KeyTrackingCents / 100.0) + (zone.TuneCents / 100.0), -24.0, 24.0),
                    VelocityLow = Math.Clamp(zone.LowVelocity, 1, 127),
                    VelocityHigh = Math.Clamp(zone.HighVelocity, 1, 127),
                    StartFraction = Math.Clamp(zone.StartIndex / (double)length, 0.0, 1.0),
                    EndFraction = zone.EndIndex > zone.StartIndex ? Math.Clamp(zone.EndIndex / (double)length, 0.0, 1.0) : 1.0,
                });

                // Gruppen, die sich gegenseitig abschalten (Hi-Hats), werden eine Choke-Gruppe.
                if (zone.GroupNumber > 0 && zone.OffByGroupNumber > 0)
                {
                    if (!chokeGroups.TryGetValue(zone.GroupNumber, out int choke) && !chokeGroups.TryGetValue(zone.OffByGroupNumber, out choke))
                    {
                        choke = chokeGroups.Values.Distinct().Count() < PadsParameters.ChokeGroupCount ? chokeGroups.Values.Distinct().Count() + 1 : 0;
                    }

                    if (choke > 0)
                    {
                        chokeGroups[zone.GroupNumber] = choke;
                        chokeGroups[zone.OffByGroupNumber] = choke;
                    }

                    pad.ChokeGroup = choke;
                }
            }
        }

        // Gruppen der Gegenseite (die nur andere abschalten) gehören in dieselbe Choke-Gruppe.
        foreach (SampleZone zone in instrument.Zones)
        {
            if (zone.GroupNumber > 0 && chokeGroups.TryGetValue(zone.GroupNumber, out int choke))
            {
                for (int note = Math.Max(zone.LowKey, PadsParameters.FirstNote); note <= Math.Min(zone.HighKey, PadsParameters.FirstNote + PadsParameters.PadCount - 1); note++)
                {
                    kit.Pads[note - PadsParameters.FirstNote].ChokeGroup = choke;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(kit.Name))
        {
            kit.Name = instrument.Name;
        }

        return new PadsImportResult([.. assigned], skipped);
    }

    /// <summary>Pad nach General MIDI für einen Namen (z. B. „Kick 02“ → 36); null, wenn nichts erkannt wird.</summary>
    public static int? NamedNote(string name)
    {
        string normalized = " " + SeparatorPattern().Replace(name.ToLowerInvariant(), " ").Trim() + " ";
        foreach ((string[] words, int note) in s_namedPads)
        {
            foreach (string word in words)
            {
                if (word.Length <= 3 ? normalized.Contains(" " + word + " ", StringComparison.Ordinal) : normalized.Contains(word, StringComparison.Ordinal))
                {
                    return note;
                }
            }
        }

        return null;
    }

    // Name ohne Ebenen-Nummer: „Snare_v2“ → („Snare“, nach Anschlag, 2); „Hat-rr3“ → („Hat“, reihum, 3).
    internal static (string Stem, bool IsRoundRobin, int Number) SplitName(string name)
    {
        Match match = LayerSuffixPattern().Match(name);
        if (!match.Success)
        {
            return (name, false, 0);
        }

        string stem = name[..match.Index];
        bool isRoundRobin = match.Groups["kind"].Value.Equals("rr", StringComparison.OrdinalIgnoreCase);
        int number = int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture);
        return (stem, isRoundRobin, number);
    }

    private static void Assign(PadsParameters kit, int padIndex, string stem, bool isRoundRobin, List<(int Number, string Path)> files)
    {
        files.Sort((first, second) => first.Number.CompareTo(second.Number));
        PadSettings pad = kit.Pads[padIndex];
        pad.Name = stem.Trim(' ', '_', '-');
        pad.LayerMode = files.Count > 1 && isRoundRobin ? PadLayerMode.RoundRobin : PadLayerMode.Velocity;
        pad.Layers = [];
        for (int index = 0; index < files.Count; index++)
        {
            // Nach Anschlag: gleich breite Bereiche, leiseste Datei unten.
            int low = 1 + (index * 127 / files.Count);
            int high = (index + 1) * 127 / files.Count;
            pad.Layers.Add(new PadLayerSettings
            {
                Source = PadLayerSource.File,
                FilePath = files[index].Path,
                VelocityLow = pad.LayerMode == PadLayerMode.Velocity ? low : 1,
                VelocityHigh = pad.LayerMode == PadLayerMode.Velocity ? high : 127,
            });
        }

        if (pad.Name.Length == 0)
        {
            pad.Name = Path.GetFileNameWithoutExtension(files[0].Path);
        }

        if (NamedNote(pad.Name) is 42 or 44 or 46)
        {
            pad.ChokeGroup = 1;
        }
    }

    [GeneratedRegex(@"[ _\-.]+")]
    private static partial Regex SeparatorPattern();

    [GeneratedRegex(@"[ _\-]+(?<kind>vel|v|rr)[ _\-]*(?<number>\d{1,3})$", RegexOptions.IgnoreCase)]
    private static partial Regex LayerSuffixPattern();
}
