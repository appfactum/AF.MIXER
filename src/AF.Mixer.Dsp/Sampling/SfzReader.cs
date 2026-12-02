using System.Text.RegularExpressions;

namespace AF.Mixer.Dsp.Sampling;

/// <summary>Ergebnis des Lesens einer SFZ-Datei.</summary>
/// <param name="Name">Name (Dateiname).</param>
/// <param name="Zones">Zonen.</param>
/// <param name="MissingSampleCount">Anzahl nicht gefundener Samples.</param>
/// <param name="UnsupportedSampleCount">Anzahl Samples in nicht unterstützten Formaten (z. B. FLAC, OGG).</param>
public sealed record SfzInstrument(string Name, IReadOnlyList<SampleZone> Zones, int MissingSampleCount, int UnsupportedSampleCount);

/// <summary>
/// Liest SFZ-Instrumente (offenes Textformat, viele freie Bibliotheken): Ebenen &lt;control&gt;, &lt;global&gt;,
/// &lt;master&gt;, &lt;group&gt;, &lt;region&gt; mit Vererbung; Tasten (auch als Notennamen), Anschlag, Grundton, Stimmung,
/// Lautstärke, Panorama, Schleifen mit Überblendung, Lautstärke-Hüllkurve, Filter (Tief-, Hoch-, Bandpass),
/// Anschlagskurven und -überblendungen, Gruppen/off_by, Wechselfolgen, Zufallsauswahl und Zonen beim Loslassen
/// (trigger=release). Samples sind WAV; andere Formate (FLAC, AIFF …) liest <see cref="ExternalSampleLoader"/>.
/// </summary>
public static partial class SfzReader
{
    /// <summary>Liest Samples, die nicht WAV sind (von der Engine gesetzt); ohne Leser zählen sie als nicht unterstützt.</summary>
    public static Func<string, SampleData?>? ExternalSampleLoader { get; set; }

    /// <summary>Liest eine SFZ-Datei; die Samples werden relativ zu ihr gesucht.</summary>
    public static SfzInstrument Read(string sfzFilePath)
    {
        string sfzText = File.ReadAllText(sfzFilePath);
        string baseDirectory = Path.GetDirectoryName(Path.GetFullPath(sfzFilePath)) ?? string.Empty;
        return Parse(sfzText, baseDirectory, Path.GetFileNameWithoutExtension(sfzFilePath), WaveFileReader.Read);
    }

    /// <summary>Wertet SFZ-Text aus (für Tests mit eigener Sample-Ladefunktion).</summary>
    public static SfzInstrument Parse(string sfzText, string baseDirectory, string instrumentName, Func<string, SampleData> loadSample)
    {
        string textWithoutComments = BlockCommentPattern().Replace(LineCommentPattern().Replace(sfzText, string.Empty), string.Empty);
        Dictionary<string, string> controlOpcodes = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> globalOpcodes = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> masterOpcodes = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> groupOpcodes = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string>? regionOpcodes = null;
        Dictionary<string, string> currentOpcodes = globalOpcodes;
        List<Dictionary<string, string>> regions = [];

        foreach (Match tokenMatch in TokenPattern().Matches(textWithoutComments))
        {
            if (tokenMatch.Groups["header"].Success)
            {
                string headerName = tokenMatch.Groups["header"].Value.ToLowerInvariant();
                if (regionOpcodes is not null)
                {
                    regions.Add(regionOpcodes);
                    regionOpcodes = null;
                }

                switch (headerName)
                {
                    case "control":
                        currentOpcodes = controlOpcodes;
                        break;
                    case "global":
                        globalOpcodes.Clear();
                        masterOpcodes.Clear();
                        groupOpcodes.Clear();
                        currentOpcodes = globalOpcodes;
                        break;
                    case "master":
                        masterOpcodes.Clear();
                        groupOpcodes.Clear();
                        currentOpcodes = masterOpcodes;
                        break;
                    case "group":
                        groupOpcodes.Clear();
                        currentOpcodes = groupOpcodes;
                        break;
                    case "region":
                        regionOpcodes = new Dictionary<string, string>(globalOpcodes, StringComparer.OrdinalIgnoreCase);
                        CopyInto(masterOpcodes, regionOpcodes);
                        CopyInto(groupOpcodes, regionOpcodes);
                        currentOpcodes = regionOpcodes;
                        break;
                    default:
                        currentOpcodes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        break;
                }

                continue;
            }

            currentOpcodes[tokenMatch.Groups["opcode"].Value] = tokenMatch.Groups["value"].Value.Trim();
        }

        if (regionOpcodes is not null)
        {
            regions.Add(regionOpcodes);
        }

        string defaultPath = controlOpcodes.TryGetValue("default_path", out string? configuredPath) ? NormalizePath(configuredPath) : string.Empty;
        Dictionary<string, SampleData?> loadedSamples = new(StringComparer.OrdinalIgnoreCase);
        List<SampleZone> zones = [];
        int missingSampleCount = 0;
        int unsupportedSampleCount = 0;

        foreach (Dictionary<string, string> region in regions)
        {
            if (!region.TryGetValue("sample", out string? samplePathValue) || samplePathValue.StartsWith('*'))
            {
                continue;
            }

            string samplePath = Path.GetFullPath(Path.Combine(baseDirectory, defaultPath, NormalizePath(samplePathValue)));
            if (!loadedSamples.TryGetValue(samplePath, out SampleData? sampleData))
            {
                sampleData = null;
                if (!Path.GetExtension(samplePath).Equals(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    sampleData = File.Exists(samplePath) && ExternalSampleLoader is { } externalLoader ? externalLoader(samplePath) : null;
                    if (sampleData is null)
                    {
                        unsupportedSampleCount++;
                    }
                }
                else
                {
                    try
                    {
                        sampleData = loadSample(samplePath);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        missingSampleCount++;
                    }
                }

                loadedSamples[samplePath] = sampleData;
            }

            if (sampleData is not null)
            {
                zones.Add(CreateZone(region, sampleData));
            }
        }

        return new SfzInstrument(instrumentName, zones, missingSampleCount, unsupportedSampleCount);
    }

    /// <summary>Notenname oder Zahl → MIDI-Note (c4 = 60, c#4/db4 = 61).</summary>
    public static int ParseNote(string noteText)
    {
        string trimmedText = noteText.Trim();
        if (int.TryParse(trimmedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int noteNumber))
        {
            return Math.Clamp(noteNumber, 0, 127);
        }

        Match noteMatch = NoteNamePattern().Match(trimmedText);
        if (!noteMatch.Success)
        {
            return 60;
        }

        int pitchClass = char.ToLowerInvariant(noteMatch.Groups["letter"].Value[0]) switch
        {
            'c' => 0,
            'd' => 2,
            'e' => 4,
            'f' => 5,
            'g' => 7,
            'a' => 9,
            _ => 11,
        };
        string accidental = noteMatch.Groups["accidental"].Value;
        pitchClass += accidental is "#" or "♯" ? 1 : accidental is "b" or "♭" ? -1 : 0;
        int octaveNumber = int.Parse(noteMatch.Groups["octave"].Value, CultureInfo.InvariantCulture);
        return Math.Clamp(((octaveNumber + 1) * 12) + pitchClass, 0, 127);
    }

    private static SampleZone CreateZone(Dictionary<string, string> region, SampleData sampleData)
    {
        double Number(string opcode, double defaultValue)
            => region.TryGetValue(opcode, out string? valueText) && double.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedValue)
                ? parsedValue
                : defaultValue;
        int Note(string opcode, int defaultValue) => region.TryGetValue(opcode, out string? valueText) ? ParseNote(valueText) : defaultValue;

        int keyNote = Note("key", -1);
        int lowKey = Note("lokey", keyNote >= 0 ? keyNote : 0);
        int highKey = Note("hikey", keyNote >= 0 ? keyNote : 127);
        int rootKey = Note("pitch_keycenter", keyNote >= 0 ? keyNote : sampleData.RootKeyFromFile ?? 60);
        string loopModeText = region.TryGetValue("loop_mode", out string? loopModeValue) ? loopModeValue.ToLowerInvariant() : string.Empty;
        long loopStart = (long)Number("loop_start", Number("loopstart", sampleData.LoopFromFile?.Start ?? 0));
        long loopEnd = (long)Number("loop_end", Number("loopend", (sampleData.LoopFromFile?.End ?? 0) - 1)) + 1;
        SampleLoopMode loopMode = loopModeText switch
        {
            "one_shot" => SampleLoopMode.OneShot,
            "loop_continuous" => SampleLoopMode.Continuous,
            "loop_sustain" => SampleLoopMode.Sustain,
            "no_loop" => SampleLoopMode.NoLoop,
            _ => sampleData.LoopFromFile is not null ? SampleLoopMode.Continuous : SampleLoopMode.NoLoop,
        };
        double resonanceDecibels = Number("resonance", 0.0);
        string triggerText = region.TryGetValue("trigger", out string? triggerValue) ? triggerValue.ToLowerInvariant() : "attack";
        string filterText = region.TryGetValue("fil_type", out string? filterValue) ? filterValue.ToLowerInvariant() : "lpf_2p";

        SampleZone zone = new()
        {
            Sample = sampleData,
            StartIndex = (long)Number("offset", 0),
            EndIndex = region.ContainsKey("end") ? (long)Number("end", 0) + 1 : 0,
            LoopStartIndex = loopStart,
            LoopEndIndex = loopEnd,
            LoopMode = loopMode,
            LowKey = lowKey,
            HighKey = highKey,
            LowVelocity = (int)Number("lovel", 0),
            HighVelocity = (int)Number("hivel", 127),
            RootKey = rootKey,
            TuneCents = Number("tune", 0) + (Number("transpose", 0) * 100.0),
            KeyTrackingCents = Number("pitch_keytrack", 100),
            VolumeDecibels = Number("volume", 0),
            Pan = Math.Clamp(Number("pan", 0) / 100.0, -1.0, 1.0),
            VelocityTracking = Math.Clamp(Number("amp_veltrack", 100) / 100.0, 0.0, 1.0),
            DelaySeconds = Number("ampeg_delay", 0),
            AttackSeconds = Math.Max(0.001, Number("ampeg_attack", 0.001)),
            HoldSeconds = Number("ampeg_hold", 0),
            DecaySeconds = Math.Max(0.001, Number("ampeg_decay", 0.001)),
            SustainLevel = Math.Clamp(Number("ampeg_sustain", 100) / 100.0, 0.0, 1.0),
            ReleaseSeconds = Math.Max(0.01, Number("ampeg_release", 0.05)),
            FilterCutoffHz = Number("cutoff", 0),
            FilterQuality = Math.Max(0.5, 0.707 * Math.Pow(10.0, resonanceDecibels / 20.0)),
            GroupNumber = (int)Number("group", 0),
            OffByGroupNumber = (int)Number("off_by", 0),
            SequenceLength = Math.Max(1, (int)Number("seq_length", 1)),
            SequencePosition = Math.Max(1, (int)Number("seq_position", 1)),
            LowRandom = Number("lorand", 0),
            HighRandom = Number("hirand", 1.0),
            Trigger = triggerText is "release" or "release_key" ? SampleTrigger.Release : SampleTrigger.Attack,
            FilterType = filterText.StartsWith("hpf", StringComparison.Ordinal) ? SampleFilterType.HighPass
                : filterText.StartsWith("bpf", StringComparison.Ordinal) ? SampleFilterType.BandPass : SampleFilterType.LowPass,
            LoopCrossfadeLength = (long)(Number("loop_crossfade", 0) * sampleData.SampleRate),
            VelocityCurve = VelocityCurveOf(region),
            CrossfadeInLowVelocity = (int)Number("xfin_lovel", 0),
            CrossfadeInHighVelocity = (int)Number("xfin_hivel", 0),
            CrossfadeOutLowVelocity = (int)Number("xfout_lovel", 127),
            CrossfadeOutHighVelocity = (int)Number("xfout_hivel", 127),
        };
        if (zone.HighRandom >= 1.0)
        {
            zone.HighRandom = 1.000001;
        }

        zone.ClampPositions();
        return zone;
    }

    // amp_velcurve_N: Punkte der Pegelkurve über den Anschlag, dazwischen linear; fehlende Enden 0 → 0 und 127 → 1.
    private static float[]? VelocityCurveOf(Dictionary<string, string> region)
    {
        SortedDictionary<int, double> points = [];
        foreach ((string opcode, string value) in region)
        {
            if (opcode.StartsWith("amp_velcurve_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(opcode.AsSpan("amp_velcurve_".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int velocity)
                && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double level))
            {
                points[Math.Clamp(velocity, 0, 127)] = Math.Clamp(level, 0.0, 1.0);
            }
        }

        if (points.Count == 0)
        {
            return null;
        }

        points.TryAdd(0, 0.0);
        points.TryAdd(127, 1.0);
        float[] curve = new float[128];
        int[] keys = [.. points.Keys];
        for (int pointIndex = 0; pointIndex < keys.Length - 1; pointIndex++)
        {
            int from = keys[pointIndex], to = keys[pointIndex + 1];
            for (int velocity = from; velocity <= to; velocity++)
            {
                double position = to == from ? 0.0 : (double)(velocity - from) / (to - from);
                curve[velocity] = (float)(points[from] + ((points[to] - points[from]) * position));
            }
        }

        return curve;
    }

    private static void CopyInto(Dictionary<string, string> sourceOpcodes, Dictionary<string, string> targetOpcodes)
    {
        foreach ((string opcode, string value) in sourceOpcodes)
        {
            targetOpcodes[opcode] = value;
        }
    }

    private static string NormalizePath(string pathText) => pathText.Trim().Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

    [GeneratedRegex(@"//[^\r\n]*")]
    private static partial Regex LineCommentPattern();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockCommentPattern();

    // Ein Wert reicht bis zum nächsten Opcode („name=“) oder Header – Pfade dürfen Leerzeichen enthalten.
    [GeneratedRegex(@"<(?<header>\w+)>|(?<opcode>[A-Za-z0-9_]+)=(?<value>.*?)(?=\s+[A-Za-z0-9_]+=|\s*<|\s*$)", RegexOptions.Singleline)]
    private static partial Regex TokenPattern();

    [GeneratedRegex(@"^(?<letter>[a-gA-G])(?<accidental>[#b♯♭]?)(?<octave>-?\d+)$")]
    private static partial Regex NoteNamePattern();
}
