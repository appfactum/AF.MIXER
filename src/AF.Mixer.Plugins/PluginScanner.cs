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
    private const int TimeoutMilliseconds = 30_000;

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
    public static async Task<IReadOnlyList<PluginFileRecord>> ScanAsync(
        IEnumerable<string> folders,
        IReadOnlyList<PluginFileRecord> cache,
        bool force,
        IProgress<PluginScanProgress>? progress,
        CancellationToken cancellationToken)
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
                results[index] = !force && cached.TryGetValue(candidate.Path, out PluginFileRecord? known) && known.LastWriteTicks == lastWrite && known.ScanVersion >= PluginFileRecord.CurrentScanVersion && known.ProblemKind != "timeout"
                    ? known
                    : await ScanFileAsync(candidate.Format, candidate.Path, cancellationToken).ConfigureAwait(false);
                results[index].LastWriteTicks = lastWrite;
                results[index].ScanVersion = PluginFileRecord.CurrentScanVersion;
            }
            finally
            {
                parallel.Release();
                int done = Interlocked.Increment(ref checkedCount);
                int vst3 = candidate.Format == PluginFormat.Vst3 ? Interlocked.Increment(ref vst3Count) : Volatile.Read(ref vst3Count);
                int clap = candidate.Format == PluginFormat.Clap ? Interlocked.Increment(ref clapCount) : Volatile.Read(ref clapCount);
                progress?.Report(new PluginScanProgress(done, candidates.Count, Path.GetFileName(candidate.Path), vst3, clap));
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

    /// <summary>Prüft eine Datei im Sandbox-Prozess.</summary>
    public static async Task<PluginFileRecord> ScanFileAsync(PluginFormat format, string path, CancellationToken cancellationToken)
    {
        PluginFileRecord record = new() { Format = format, Path = path };
        string output = Path.Combine(Path.GetTempPath(), "AFMixer.scan." + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            ProcessStartInfo startInfo = PluginHostLocator.CreateStartInfo("--scan", format == PluginFormat.Clap ? "clap" : "vst3", path, output);
            startInfo.RedirectStandardError = true;
            using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("Plugin host did not start.");
            Task<string> errorText = process.StandardError.ReadToEndAsync(cancellationToken);
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeoutMilliseconds);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                cancellationToken.ThrowIfCancellationRequested();
                record.Problem = "timeout";
                record.ProblemKind = "timeout";
                return record;
            }

            if (process.ExitCode != 0 || !File.Exists(output))
            {
                bool hasCrashed = process.ExitCode is < 0 or > 2 || !File.Exists(output);
                string detail = (await errorText.ConfigureAwait(false)).Trim();
                record.Problem = (hasCrashed ? "crashed: " + DescribeExitCode(process.ExitCode) : "failed")
                    + (detail.Length > 0 ? " – " + detail[..Math.Min(detail.Length, 300)] : string.Empty);
                record.ProblemKind = hasCrashed ? "crashed" : "failed";
                return record;
            }

            PluginScanResult? result = ControlChannel.ScanResultFromJson(await File.ReadAllTextAsync(output, cancellationToken).ConfigureAwait(false));
            record.Plugins = result?.Plugins ?? [];
            record.Problem = result?.Problem ?? "failed";
            record.ProblemKind = record.Plugins.Count == 0 ? "failed" : string.Empty;
            return record;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException or FileNotFoundException)
        {
            record.Problem = exception.Message;
            record.ProblemKind = "failed";
            return record;
        }
        finally
        {
            try
            {
                File.Delete(output);
            }
            catch (IOException)
            {
            }
        }
    }

    private static long LastWriteTicks(string path)
        => Directory.Exists(path) ? Directory.GetLastWriteTimeUtc(path).Ticks : File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0;
}
