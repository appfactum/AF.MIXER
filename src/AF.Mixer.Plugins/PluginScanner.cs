using System.Text;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>Fortschritt der Prüfung („142 VST3 geprüft …“).</summary>
/// <param name="Checked">Geprüfte Dateien.</param>
/// <param name="Total">Alle Dateien.</param>
/// <param name="CurrentName">Datei in Arbeit.</param>
/// <param name="Vst3Count">Geprüfte VST3-Dateien.</param>
/// <param name="ClapCount">Geprüfte CLAP-Dateien.</param>
public readonly record struct PluginScanProgress(int Checked, int Total, string CurrentName, int Vst3Count, int ClapCount);

/// <summary>
/// Sucht VST3- und CLAP-Dateien in den Plugin-Ordnern und prüft jede in einem eigenen Sandbox-Prozess: Ein Plugin,
/// das beim Laden abstürzt oder hängt, bringt AF.MIXER nicht zu Fall und landet in der Liste der Probleme.
/// Unveränderte Dateien werden aus dem Zwischenspeicher übernommen.
/// </summary>
public static class PluginScanner
{
    private const int PollMilliseconds = 50;
    private const int ExitGraceMilliseconds = 5_000;

    // So viele Plugins einer Datei dürfen abstürzen oder hängen, bevor der Rest ungeprüft bleibt.
    private const int MaximumRestarts = 25;

    /// <summary>
    /// So lange darf das Öffnen einer Datei dauern. Großzügig, denn manche Dateien durchsuchen beim ersten Mal selbst
    /// alle Plugins des Herstellers (WaveShell) oder fragen nach einer Lizenz.
    /// </summary>
    internal static int OpenLimitMilliseconds { get; set; } = 300_000;

    /// <summary>So lange darf ein einzelnes Plugin einer Datei brauchen.</summary>
    internal static int ClassLimitMilliseconds { get; set; } = 120_000;

    /// <summary>Standardordner des Systems je Format.</summary>
    public static IReadOnlyList<string> DefaultFolders(PluginFormat format)
    {
        string folderName = format == PluginFormat.Vst3 ? "VST3" : "CLAP";
        List<string> folders = [];
        if (OperatingSystem.IsWindows())
        {
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), folderName));
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Common", folderName));
        }
        else if (OperatingSystem.IsMacOS())
        {
            folders.Add(Path.Combine("/Library/Audio/Plug-Ins", folderName));
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library/Audio/Plug-Ins", folderName));
        }
        else
        {
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "." + folderName.ToLowerInvariant()));
            folders.Add(Path.Combine("/usr/lib", folderName.ToLowerInvariant()));
            folders.Add(Path.Combine("/usr/lib64", folderName.ToLowerInvariant()));
            folders.Add(Path.Combine("/usr/local/lib", folderName.ToLowerInvariant()));
        }

        return folders;
    }

    /// <summary>
    /// VST2-Plugins (.dll) in den üblichen Ordnern und im Registry-Eintrag „VSTPluginsPath“. AF.MIXER lädt sie nicht
    /// (nur VST3 und CLAP), meldet sie aber, damit klar ist, warum ein installiertes Plugin fehlt.
    /// </summary>
    public static IReadOnlyList<string> FindVst2Files()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string commonFiles = Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles);
        List<string> folders =
        [
            Path.Combine(programFiles, "VSTPlugins"),
            Path.Combine(programFiles, "Steinberg", "VSTPlugins"),
            Path.Combine(programFiles, "Steinberg", "Vstplugins"),
            Path.Combine(commonFiles, "VST2"),
            Path.Combine(commonFiles, "Steinberg", "VST2"),
        ];
        try
        {
            using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\VST");
            if (key?.GetValue("VSTPluginsPath") is string registered && registered.Length > 0)
            {
                folders.Add(registered);
            }
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
        }

        HashSet<string> found = new(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in folders.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists))
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*.dll", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true }))
                {
                    found.Add(file);
                    if (found.Count >= 500)
                    {
                        return [.. found];
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        return [.. found];
    }

    /// <summary>Plugin-Dateien in Ordnern (VST3-Bundles werden nicht durchsucht).</summary>
    public static IReadOnlyList<(PluginFormat Format, string Path)> FindCandidates(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        List<(PluginFormat, string)> candidates = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in folders.Where(Directory.Exists))
        {
            Walk(folder, 0);
        }

        return candidates;

        void Walk(string folder, int depth)
        {
            if (depth > 6)
            {
                return;
            }

            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return;
            }

            foreach (string entry in entries)
            {
                string extension = Path.GetExtension(entry);
                if (extension.Equals(".vst3", StringComparison.OrdinalIgnoreCase))
                {
                    if (seen.Add(entry))
                    {
                        candidates.Add((PluginFormat.Vst3, entry));
                    }
                }
                else if (extension.Equals(".clap", StringComparison.OrdinalIgnoreCase))
                {
                    if (seen.Add(entry))
                    {
                        candidates.Add((PluginFormat.Clap, entry));
                    }
                }
                else if (Directory.Exists(entry))
                {
                    Walk(entry, depth + 1);
                }
            }
        }
    }

    /// <summary>Prüft alle Kandidaten (parallel, je Datei ein Prozess).</summary>
    /// <param name="folders">Plugin-Ordner.</param>
    /// <param name="cache">Bisherige Ergebnisse.</param>
    /// <param name="force">True: auch unveränderte Dateien neu prüfen.</param>
    /// <param name="progress">Fortschritt.</param>
    /// <param name="cancellationToken">Bricht ab.</param>
    /// <param name="fileScanned">Meldet jede neu geprüfte Datei sofort (große Dateien halten die anderen nicht auf).</param>
    public static async Task<IReadOnlyList<PluginFileRecord>> ScanAsync(
        IEnumerable<string> folders,
        IReadOnlyList<PluginFileRecord> cache,
        bool force,
        IProgress<PluginScanProgress>? progress,
        CancellationToken cancellationToken,
        IProgress<PluginFileRecord>? fileScanned = null)
    {
        ArgumentNullException.ThrowIfNull(cache);
        IReadOnlyList<(PluginFormat Format, string Path)> candidates = FindCandidates(folders);
        Dictionary<string, PluginFileRecord> cached = cache.GroupBy(record => record.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        PluginFileRecord[] results = new PluginFileRecord[candidates.Count];
        int checkedCount = 0;
        int vst3Count = 0;
        int clapCount = 0;
        using SemaphoreSlim parallel = new(Math.Clamp(Environment.ProcessorCount / 2, 1, 4));
        Task[] tasks = [.. candidates.Select(async (candidate, index) =>
        {
            await parallel.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                long lastWrite = LastWriteTicks(candidate.Path);
                bool isKnown = !force && cached.TryGetValue(candidate.Path, out PluginFileRecord? known) && known.LastWriteTicks == lastWrite && known.ScanVersion >= PluginFileRecord.CurrentScanVersion && known.ProblemKind != "timeout";
                PluginFileRecord result = isKnown
                    ? cached[candidate.Path]
                    : await ScanFileAsync(candidate.Format, candidate.Path, cancellationToken, ReportClass).ConfigureAwait(false);
                result.LastWriteTicks = lastWrite;
                result.ScanVersion = PluginFileRecord.CurrentScanVersion;
                results[index] = result;
                if (!isKnown)
                {
                    fileScanned?.Report(result);
                }
            }
            finally
            {
                parallel.Release();
                int done = Interlocked.Increment(ref checkedCount);
                int vst3 = candidate.Format == PluginFormat.Vst3 ? Interlocked.Increment(ref vst3Count) : Volatile.Read(ref vst3Count);
                int clap = candidate.Format == PluginFormat.Clap ? Interlocked.Increment(ref clapCount) : Volatile.Read(ref clapCount);
                progress?.Report(new PluginScanProgress(done, candidates.Count, Path.GetFileName(candidate.Path), vst3, clap));
            }

            // Dateien mit vielen Plugins zeigen, wie weit sie sind („WaveShell.vst3 37/412“).
            void ReportClass(int classNumber, int classCount)
            {
                if (classCount > 1)
                {
                    progress?.Report(new PluginScanProgress(
                        Volatile.Read(ref checkedCount), candidates.Count, string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(candidate.Path)} {classNumber}/{classCount}"), Volatile.Read(ref vst3Count), Volatile.Read(ref clapCount)));
                }
            }
        })];
        await Task.WhenAll(tasks).ConfigureAwait(false);
        return [.. results.Where(result => result is not null)];
    }

    /// <summary>Lesbarer Grund eines Absturzes aus dem Rückgabewert des Prozesses (Windows-Ausnahmecodes).</summary>
    public static string DescribeExitCode(int exitCode) => unchecked((uint)exitCode) switch
    {
        0xC0000005 => "access violation (0xC0000005)",
        0xC0000409 => "stack buffer overrun (0xC0000409)",
        0xC00000FD => "stack overflow (0xC00000FD)",
        0xC0000374 => "heap corruption (0xC0000374)",
        0xC000001D => "illegal instruction (0xC000001D)",
        0xC0000135 => "a required DLL is missing (0xC0000135)",
        0xC0000142 => "DLL initialization failed (0xC0000142)",
        0xE06D7363 => "unhandled C++ exception (0xE06D7363)",
        0xE0434352 => "unhandled .NET exception (0xE0434352)",
        0x80000003 => "breakpoint / assertion in the plug-in (0x80000003)",
        0x40000015 => "abort() in the plug-in (0x40000015)",
        _ => "exit code " + exitCode.ToString(CultureInfo.InvariantCulture) + " (0x" + unchecked((uint)exitCode).ToString("X8", CultureInfo.InvariantCulture) + ")",
    };

    /// <summary>
    /// Prüft eine Datei im Sandbox-Prozess. Es gibt keine Zeitgrenze für die ganze Datei – eine WaveShell mit Hunderten
    /// Plugins braucht Minuten –, sondern nur für jeden Schritt. Stürzt ein Plugin ab oder antwortet es nicht, geht die
    /// Prüfung in einem neuen Prozess mit dem nächsten weiter; die anderen Plugins der Datei bleiben erhalten.
    /// </summary>
    /// <param name="format">Format.</param>
    /// <param name="path">Datei bzw. Bundle.</param>
    /// <param name="cancellationToken">Bricht die Prüfung ab.</param>
    /// <param name="classProgress">Fortschritt in der Datei: Nummer des Plugins ab 1 und Anzahl.</param>
    public static async Task<PluginFileRecord> ScanFileAsync(PluginFormat format, string path, CancellationToken cancellationToken, Action<int, int>? classProgress = null)
    {
        PluginFileRecord record = new() { Format = format, Path = path };
        List<string> problems = [];
        string problemKind = "failed";
        int firstClass = 0;
        for (int attempt = 0; attempt <= MaximumRestarts; attempt++)
        {
            ScanRun run = new(record.Plugins, problems, classProgress);
            string? stopKind = await RunScanAsync(format, path, firstClass, run, cancellationToken).ConfigureAwait(false);
            if (stopKind is null)
            {
                break;
            }

            problemKind = stopKind;
            if (run.CurrentClass < 0)
            {
                // Schon das Öffnen der Datei scheitert: ein neuer Versuch ändert daran nichts.
                break;
            }

            firstClass = run.CurrentClass + 1;
            if (firstClass >= run.ClassCount)
            {
                break;
            }
        }

        record.Problem = problems.Count == 0
            ? record.Plugins.Count == 0 ? "No plugins in file." : string.Empty
            : Shorten(string.Join("; ", problems), 600);
        record.ProblemKind = record.Plugins.Count == 0 ? problemKind : problems.Count > 0 ? "partial" : string.Empty;
        return record;
    }

    // Ein Prozess prüft ab firstClass. Liefert null, wenn er bis zum Ende kam, sonst die Art des Abbruchs.
    private static async Task<string?> RunScanAsync(PluginFormat format, string path, int firstClass, ScanRun run, CancellationToken cancellationToken)
    {
        string reportPath = Path.Combine(Path.GetTempPath(), "AFMixer.scan." + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            await File.WriteAllTextAsync(reportPath, string.Empty, cancellationToken).ConfigureAwait(false);
            ProcessStartInfo startInfo = PluginHostLocator.CreateStartInfo("--scan", format == PluginFormat.Clap ? "clap" : "vst3", path, reportPath, firstClass.ToString(CultureInfo.InvariantCulture));
            startInfo.RedirectStandardError = true;
            using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("Plugin host did not start.");
            Task<string> errorText = process.StandardError.ReadToEndAsync(CancellationToken.None);
            try
            {
                using StreamReader report = new(new FileStream(reportPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                long lastProgress = Environment.TickCount64;
                while (true)
                {
                    // Reihenfolge: erst „beendet?“ fragen, dann lesen – so fehlt die letzte Zeile nie.
                    bool hasExited = process.HasExited;
                    if (run.Read(report))
                    {
                        lastProgress = Environment.TickCount64;
                    }

                    if (run.IsComplete)
                    {
                        return null;
                    }

                    if (hasExited)
                    {
                        break;
                    }

                    int limit = run.ClassCount < 0 ? OpenLimitMilliseconds : ClassLimitMilliseconds;
                    if (Environment.TickCount64 - lastProgress > limit)
                    {
                        run.AddProblem("no answer within " + (limit / 1_000).ToString(CultureInfo.InvariantCulture) + " s");
                        return "timeout";
                    }

                    await Task.Delay(PollMilliseconds, cancellationToken).ConfigureAwait(false);
                }

                string detail = (await errorText.ConfigureAwait(false)).Trim();
                bool hasCrashed = process.ExitCode is < 0 or > 2;
                run.AddProblem((hasCrashed ? "crashed: " + DescribeExitCode(process.ExitCode) : "failed") + (detail.Length > 0 ? " – " + Shorten(detail, 300) : string.Empty));
                return hasCrashed ? "crashed" : "failed";
            }
            finally
            {
                if (run.IsComplete && !process.HasExited)
                {
                    // Dem Plugin kurz Zeit zum Aufräumen lassen.
                    using CancellationTokenSource grace = new(ExitGraceMilliseconds);
                    try
                    {
                        await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }

                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException or FileNotFoundException or UnauthorizedAccessException)
        {
            run.AddProblem(exception.Message);
            return "failed";
        }
        finally
        {
            try
            {
                File.Delete(reportPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length] + " …";

    /// <summary>Liest den Bericht eines Prüfprozesses mit, während er entsteht.</summary>
    private sealed class ScanRun(List<PluginDescription> plugins, List<string> problems, Action<int, int>? classProgress)
    {
        private readonly StringBuilder _incompleteLine = new();
        private readonly char[] _characters = new char[16_384];

        /// <summary>Anzahl der Plugins in der Datei (-1: Datei noch nicht geöffnet).</summary>
        public int ClassCount { get; private set; } = -1;

        /// <summary>Nummer des Plugins in Arbeit (-1: noch keines).</summary>
        public int CurrentClass { get; private set; } = -1;

        /// <summary>Die Prüfung kam bis zum Ende.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>Merkt ein Problem, mit der Nummer des Plugins in Arbeit.</summary>
        public void AddProblem(string text)
            => problems.Add(CurrentClass >= 0 && ClassCount > 1 ? "#" + (CurrentClass + 1).ToString(CultureInfo.InvariantCulture) + " " + text : text);

        /// <summary>Liest, was dazugekommen ist. True, wenn es etwas Neues gab.</summary>
        public bool Read(StreamReader report)
        {
            bool hasNews = false;
            int count;
            while ((count = report.Read(_characters, 0, _characters.Length)) > 0)
            {
                hasNews = true;
                ReadOnlySpan<char> rest = _characters.AsSpan(0, count);
                int lineEnd;
                while ((lineEnd = rest.IndexOf('\n')) >= 0)
                {
                    _incompleteLine.Append(rest[..lineEnd]);
                    HandleLine(_incompleteLine.ToString());
                    _incompleteLine.Clear();
                    rest = rest[(lineEnd + 1)..];
                }

                _incompleteLine.Append(rest);
            }

            return hasNews;
        }

        private void HandleLine(string line)
        {
            if (line.Length == 0)
            {
                return;
            }

            string content = line[1..];
            switch (line[0])
            {
                case PluginScanReport.Opened:
                    ClassCount = int.Parse(content, CultureInfo.InvariantCulture);
                    break;
                case PluginScanReport.Begin:
                    CurrentClass = int.Parse(content, CultureInfo.InvariantCulture);
                    classProgress?.Invoke(CurrentClass + 1, ClassCount);
                    break;
                case PluginScanReport.Found when ControlChannel.DescriptionFromJson(content) is { } description:
                    plugins.Add(description);
                    break;
                case PluginScanReport.Failed:
                    problems.Add(content);
                    break;
                case PluginScanReport.End:
                    IsComplete = true;
                    break;
            }
        }
    }

    private static long LastWriteTicks(string path)
        => Directory.Exists(path) ? Directory.GetLastWriteTimeUtc(path).Ticks : File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0;
}
