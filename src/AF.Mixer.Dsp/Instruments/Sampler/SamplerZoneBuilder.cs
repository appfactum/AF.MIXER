using System.Collections.Concurrent;
using System.Globalization;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>
/// Baut aus einem Klang des AF Sampler die Zonen für die Wiedergabe: eigene Zonen aus Dateien, SF2/SFZ-Bibliotheken
/// und Chops aus einem Song mit seinen Stems. Lädt Dateien (einmal je Datei) – außerhalb des Audio-Threads aufrufen.
/// </summary>
public static class SamplerZoneBuilder
{
    /// <summary>Einblenden am Anfang eines Chops, damit der Schnitt nicht knackt.</summary>
    public const double ChopFadeInMilliseconds = 1.0;

    /// <summary>Ausblenden am Ende eines Chops.</summary>
    public const double ChopFadeOutMilliseconds = 4.0;

    private static readonly ConcurrentDictionary<string, CachedFile> s_files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Vorsilbe der Werks-Samples („afmixer-factory:sampler.grand/60/0“): keine Datei, sondern von AF.MIXER gerechnet.</summary>
    public const string FactoryScheme = "afmixer-factory:";

    /// <summary>Liest Formate außer WAV (AIFF, FLAC, MP3 …); von der Engine gesetzt. Ohne Leser nur WAV.</summary>
    public static Func<string, SampleData?>? ExternalLoader { get; set; }

    /// <summary>Rechnet Werks-Samples (<see cref="FactoryScheme"/>); von der Engine gesetzt.</summary>
    public static Func<string, SampleData?>? FactoryLoader { get; set; }

    /// <summary>Der Pfad ist ein Werks-Sample (keine Datei).</summary>
    public static bool IsFactoryPath(string? path) => path?.StartsWith(FactoryScheme, StringComparison.Ordinal) == true;

    /// <summary>Leert den Zwischenspeicher der Dateien.</summary>
    public static void ClearCache() => s_files.Clear();

    /// <summary>Liest eine Audiodatei (zwischengespeichert, solange sie sich nicht ändert); null, wenn sie fehlt oder unlesbar ist.</summary>
    public static SampleData? LoadFile(string path)
    {
        if (IsFactoryPath(path))
        {
            return LoadFactory(path);
        }

        // Heruntergeladene Bibliotheken (VCSL): Pfad im Bibliotheksordner.
        path = LibrarySamplePaths.Resolve(path);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        DateTime stamp = File.GetLastWriteTimeUtc(path);
        if (s_files.TryGetValue(path, out CachedFile? cached) && cached.Stamp == stamp)
        {
            return cached.Data;
        }

        SampleData? data = null;
        try
        {
            if (Path.GetExtension(path).Equals(".wav", StringComparison.OrdinalIgnoreCase))
            {
                data = WaveFileReader.Read(path);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or EndOfStreamException)
        {
            data = null;
        }

        if (data is null && ExternalLoader is { } loader)
        {
            try
            {
                data = loader(path);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException)
            {
                data = null;
            }
        }

        if (data is not null)
        {
            s_files[path] = new CachedFile(stamp, data);
        }

        return data;
    }

    // Werks-Samples: einmal rechnen (bzw. aus dem Zwischenspeicher der Engine lesen), danach im Speicher.
    private static SampleData? LoadFactory(string path)
    {
        if (s_files.TryGetValue(path, out CachedFile? cached))
        {
            return cached.Data;
        }

        SampleData? data = null;
        try
        {
            data = FactoryLoader?.Invoke(path);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            data = null;
        }

        if (data is not null)
        {
            s_files[path] = new CachedFile(DateTime.MinValue, data);
        }

        return data;
    }

    /// <summary>Baut die Zonen eines Klangs.</summary>
    public static SamplerPrepared Build(SamplerParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        SamplerPrepared prepared = parameters.Mode == SamplerMode.Chops ? BuildChops(parameters) : BuildZones(parameters);
        bool needsStretching = prepared.Zones.Any(zone => zone.PitchMode != SamplerPitchMode.Repitch);
        return needsStretching ? prepared with { Stretchers = new SamplerStretcherPool(SamplerStretcherPool.DefaultSize) } : prepared;
    }

    /// <summary>Pfad der Datei eines Stems im Stem-Ordner (WAV oder FLAC); null, wenn es keine gibt.</summary>
    public static string? StemFilePath(string stemsFolder, SamplerStem stem)
    {
        if (string.IsNullOrWhiteSpace(stemsFolder) || !Directory.Exists(stemsFolder))
        {
            return null;
        }

        foreach (string extension in (string[])[".wav", ".flac"])
        {
            string path = Path.Combine(stemsFolder, SamplerStems.FileStem(stem) + extension);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Die vier Stems eines Songs; null, wenn sie fehlen oder nicht zum Song passen.</summary>
    public static SampleData[]? LoadStems(SamplerSongSettings song, SampleData songData)
    {
        ArgumentNullException.ThrowIfNull(song);
        ArgumentNullException.ThrowIfNull(songData);
        SampleData[] stems = new SampleData[4];
        for (int stemIndex = 0; stemIndex < 4; stemIndex++)
        {
            string? path = StemFilePath(song.StemsFolder, (SamplerStem)stemIndex);
            SampleData? stem = path is null ? null : LoadFile(path);
            if (stem is null || stem.SampleRate != songData.SampleRate || Math.Abs(stem.Samples.Length - songData.Samples.Length) > songData.SampleRate)
            {
                return LoadPartialStems(song.StemsFolder, songData);
            }

            stems[stemIndex] = stem;
        }

        return stems;
    }

    /// <summary>
    /// Stems einer laufenden Trennung: die fertigen Abschnitte aus den Teildateien (nur, wenn der Song die Abtastrate
    /// der Trennung hat); null, wenn keine Trennung läuft.
    /// </summary>
    public static SampleData[]? LoadPartialStems(string stemsFolder, SampleData songData)
    {
        ArgumentNullException.ThrowIfNull(songData);
        string progressPath = Path.Combine(stemsFolder ?? string.Empty, SamplerStems.ProgressFileName);
        if (string.IsNullOrWhiteSpace(stemsFolder) || !File.Exists(progressPath))
        {
            return null;
        }

        try
        {
            using System.Text.Json.JsonDocument progress = System.Text.Json.JsonDocument.Parse(File.ReadAllText(progressPath));
            int rate = progress.RootElement.GetProperty("sampleRate").GetInt32();
            long ready = progress.RootElement.GetProperty("readyFrames").GetInt64();
            if (rate != songData.SampleRate || ready <= 0)
            {
                return null;
            }

            int frames = (int)Math.Min(ready, songData.Samples.Length);
            SampleData[] stems = new SampleData[4];
            byte[] bytes = new byte[frames * 8];
            for (int stemIndex = 0; stemIndex < 4; stemIndex++)
            {
                using FileStream stream = new(SamplerStems.PartialPath(stemsFolder, (SamplerStem)stemIndex), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                stream.ReadExactly(bytes);
                float[] left = new float[frames], right = new float[frames];
                for (int frame = 0; frame < frames; frame++)
                {
                    left[frame] = BitConverter.ToSingle(bytes, frame * 8);
                    right[frame] = BitConverter.ToSingle(bytes, (frame * 8) + 4);
                }

                stems[stemIndex] = new SampleData(SamplerStems.FileStem((SamplerStem)stemIndex), left, rate, right);
            }

            return stems;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or EndOfStreamException)
        {
            return null;
        }
    }

    /// <summary>
    /// Ausschnitt eines Songs mit den eingeschalteten Stems (alle oder keine Stems: der Song selbst).
    /// </summary>
    public static SampleData Segment(SampleData song, SampleData[]? stems, long start, long end, int stemMask, string name)
    {
        ArgumentNullException.ThrowIfNull(song);
        int length = (int)Math.Clamp(end - start, 1, Math.Max(1, song.Samples.Length - start));
        int from = (int)Math.Clamp(start, 0, Math.Max(0, song.Samples.Length - 1));
        length = Math.Min(length, song.Samples.Length - from);
        bool isStereo = song.RightSamples is not null;
        float[] left = new float[length];
        float[]? right = isStereo ? new float[length] : null;
        if (stems is null || (stemMask & SamplerStems.AllStems) == SamplerStems.AllStems)
        {
            Array.Copy(song.Samples, from, left, 0, length);
            if (right is not null)
            {
                Array.Copy(song.RightSamples!, from, right, 0, length);
            }
        }
        else
        {
            for (int stemIndex = 0; stemIndex < stems.Length; stemIndex++)
            {
                if (!SamplerStems.IsOn(stemMask, (SamplerStem)stemIndex))
                {
                    continue;
                }

                SampleData stem = stems[stemIndex];
                int available = Math.Max(0, Math.Min(length, stem.Samples.Length - from));
                for (int index = 0; index < available; index++)
                {
                    left[index] += stem.Samples[from + index];
                    if (right is not null)
                    {
                        right[index] += (stem.RightSamples ?? stem.Samples)[from + index];
                    }
                }
            }
        }

        return new SampleData(name, left, song.SampleRate, right);
    }

    /// <summary>Spiegelt einen Ausschnitt (Rückwärts).</summary>
    public static SampleData Reverse(SampleData data, long start, long end)
    {
        ArgumentNullException.ThrowIfNull(data);
        int from = (int)Math.Clamp(start, 0, Math.Max(0, data.Samples.Length - 1));
        int to = (int)Math.Clamp(end <= 0 ? data.Samples.Length : end, from + 1, data.Samples.Length);
        float[] left = data.Samples[from..to];
        Array.Reverse(left);
        float[]? right = null;
        if (data.RightSamples is { } rightSource)
        {
            right = rightSource[from..to];
            Array.Reverse(right);
        }

        return new SampleData(data.Name, left, data.SampleRate, right);
    }

    private static SamplerPrepared BuildZones(SamplerParameters parameters)
    {
        if (parameters.Zones.Count == 0)
        {
            return BuildLibrary(parameters.LibraryPath, parameters.LibraryPresetIndex);
        }

        List<SampleZone> zones = [];
        int missing = 0;
        foreach (SamplerZoneSettings settings in parameters.Zones)
        {
            SampleData? data = LoadFile(settings.FilePath);
            if (data is null)
            {
                missing++;
                continue;
            }

            zones.Add(CreateZone(settings, data, parameters));
        }

        return new SamplerPrepared(zones, missing > 0 ? "missing:" + missing.ToString(CultureInfo.InvariantCulture) : null);
    }

    private static SamplerPrepared BuildLibrary(string libraryPath, int presetIndex)
    {
        if (string.IsNullOrWhiteSpace(libraryPath))
        {
            return new SamplerPrepared([], "no-file");
        }

        try
        {
            SampleLibrary library = SampleLibraryCache.Get(libraryPath);
            int index = Math.Clamp(presetIndex, 0, Math.Max(0, library.Presets.Count - 1));
            int libraryPresetIndex = library.Presets.Count > 0 ? library.Presets[index].Index : 0;
            IReadOnlyList<SampleZone> zones = library.CreateZones(libraryPresetIndex);
            string? problem = zones.Count == 0 ? "no-zones" : string.IsNullOrEmpty(library.WarningText) ? null : library.WarningText;
            return new SamplerPrepared(zones, problem);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or EndOfStreamException)
        {
            return new SamplerPrepared([], exception.Message);
        }
    }

    private static SampleZone CreateZone(SamplerZoneSettings settings, SampleData data, SamplerParameters parameters)
    {
        double rate = data.SampleRate;
        long start = settings.Start;
        long end = settings.End;
        SampleLoopMode loopMode = settings.LoopMode;
        long loopStart = settings.LoopStart;
        long loopEnd = settings.LoopEnd;
        if (settings.IsReverse)
        {
            data = Reverse(data, start, end);
            start = 0;
            end = 0;
            loopMode = loopMode == SampleLoopMode.OneShot ? SampleLoopMode.OneShot : SampleLoopMode.NoLoop;
            loopStart = 0;
            loopEnd = 0;
        }

        SampleZone zone = new()
        {
            Sample = data,
            StartIndex = start,
            EndIndex = end,
            LoopMode = loopMode,
            LoopStartIndex = loopStart,
            LoopEndIndex = loopEnd,
            LoopCrossfadeLength = (long)(settings.LoopCrossfadeMilliseconds * 0.001 * rate),
            LowKey = settings.LowKey,
            HighKey = settings.HighKey,
            LowVelocity = settings.LowVelocity,
            HighVelocity = settings.HighVelocity,
            RootKey = settings.RootKey,
            TuneCents = settings.TuneCents,
            VolumeDecibels = settings.VolumeDecibels,
            Pan = settings.Pan,
            VelocityTracking = parameters.VelocitySensitivity,
            AttackSeconds = Math.Max(0.0005, parameters.AttackMilliseconds * 0.001),
            DecaySeconds = Math.Max(0.001, parameters.DecayMilliseconds * 0.001),
            SustainLevel = parameters.SustainLevel,
            ReleaseSeconds = Math.Max(0.001, parameters.ReleaseMilliseconds * 0.001),
            GroupNumber = settings.Group,
            OffByGroupNumber = settings.OffByGroup,
            SequenceLength = settings.SequenceLength,
            SequencePosition = settings.SequencePosition,
            Trigger = settings.Trigger,
            PitchMode = settings.PitchMode,
            FadeInLength = (long)(settings.FadeInMilliseconds * 0.001 * rate),
            FadeOutLength = (long)(settings.FadeOutMilliseconds * 0.001 * rate),
        };
        zone.ClampPositions();
        return zone;
    }

    private static SamplerPrepared BuildChops(SamplerParameters parameters)
    {
        SamplerSongSettings song = parameters.Song;
        if (string.IsNullOrWhiteSpace(song.FilePath))
        {
            return new SamplerPrepared([], "no-file");
        }

        SampleData? songData = LoadFile(song.FilePath);
        if (songData is null)
        {
            return new SamplerPrepared([], "missing:1");
        }

        SampleData[]? stems = string.IsNullOrEmpty(song.StemsFolder) ? null : LoadStems(song, songData);
        // Während einer Trennung (Fortschrittsdatei da) fehlen die Stems nicht, sie kommen noch: bis dahin spielt der Song.
        bool isSeparating = !string.IsNullOrEmpty(song.StemsFolder) && File.Exists(Path.Combine(song.StemsFolder, SamplerStems.ProgressFileName));
        string? problem = !string.IsNullOrEmpty(song.StemsFolder) && stems is null && !isSeparating ? "stems-missing" : null;
        List<SampleZone> zones = [];
        for (int chopIndex = 0; chopIndex < parameters.Chops.Count; chopIndex++)
        {
            SamplerChopSettings chop = parameters.Chops[chopIndex];
            if (chop.IsEmpty)
            {
                continue;
            }

            int key = parameters.ChopBaseNote + chopIndex;
            // Während der Trennung: Chops hinter dem fertigen Teil spielen den Song (ohne Stem-Auswahl).
            SampleData[]? chopStems = stems is not null && chop.End <= stems.Min(stem => stem.Samples.Length) ? stems : null;
            SampleData data = ChopData(songData, chopStems, song, chop, chopIndex);
            // Chops behalten ihre Länge, wenn Tonart oder Tempo sich ändern (wie Serato); ans Projekttempo nur, wenn gewünscht.
            SamplerPitchMode padMode = song.FollowsProjectTempo && song.TempoBeatsPerMinute > 0.0 ? SamplerPitchMode.ProjectTempo : SamplerPitchMode.KeepTempo;
            zones.Add(CreateChopZone(chop, data, key, key, key, parameters, padMode));
            if (chopIndex == parameters.KeyboardModeChop)
            {
                SamplerPitchMode keyboardMode = parameters.KeyboardModePitchMode == SamplerPitchMode.ProjectTempo && !(song.TempoBeatsPerMinute > 0.0) ? SamplerPitchMode.KeepTempo : parameters.KeyboardModePitchMode;
                zones.Add(CreateChopZone(chop, data, parameters.KeyboardModeLowNote, parameters.KeyboardModeHighNote, parameters.KeyboardModeRootNote, parameters, keyboardMode));
            }
        }

        return new SamplerPrepared(zones, problem);
    }

    private static SampleData ChopData(SampleData songData, SampleData[]? stems, SamplerSongSettings song, SamplerChopSettings chop, int chopIndex)
    {
        string name = "Chop " + (chopIndex + 1).ToString(CultureInfo.InvariantCulture);
        SampleData data = Segment(songData, stems, chop.Start, chop.End, song.StemMask & chop.StemMask, name);
        return chop.IsReverse ? Reverse(data, 0, 0) : data;
    }

    private static SampleZone CreateChopZone(SamplerChopSettings chop, SampleData data, int lowKey, int highKey, int rootKey, SamplerParameters parameters, SamplerPitchMode pitchMode)
    {
        double rate = data.SampleRate;
        SamplerSongSettings song = parameters.Song;
        double keyShift = song.FollowsProjectKey ? song.ProjectKeyShiftSemitones : 0.0;
        SampleZone zone = new()
        {
            Sample = data,
            LowKey = Math.Clamp(lowKey, 0, 127),
            HighKey = Math.Clamp(highKey, 0, 127),
            RootKey = rootKey,
            TuneCents = (chop.TransposeSemitones + keyShift) * 100.0,
            PitchMode = pitchMode,
            OriginalTempoBeatsPerMinute = song.TempoBeatsPerMinute,
            SpeedFactor = chop.TempoFactor,
            LoopMode = chop.IsOneShot ? SampleLoopMode.OneShot : SampleLoopMode.NoLoop,
            VolumeDecibels = chop.VolumeDecibels,
            VelocityTracking = parameters.VelocitySensitivity,
            AttackSeconds = Math.Max(0.0005, chop.AttackMilliseconds * 0.001),
            DecaySeconds = 0.001,
            SustainLevel = 1.0,
            ReleaseSeconds = Math.Max(0.001, chop.ReleaseMilliseconds * 0.001),
            FilterCutoffHz = chop.FilterCutoffHz,
            FilterQuality = 0.707 + (chop.FilterResonance * 7.3),
            FadeInLength = (long)(ChopFadeInMilliseconds * 0.001 * rate),
            FadeOutLength = (long)(ChopFadeOutMilliseconds * 0.001 * rate),
        };
        zone.ClampPositions();
        return zone;
    }

    private sealed record CachedFile(DateTime Stamp, SampleData Data);
}
