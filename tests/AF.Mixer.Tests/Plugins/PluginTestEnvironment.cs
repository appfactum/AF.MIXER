using AF.Mixer.Plugins;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Tests.Plugins;

/// <summary>
/// Baut die Testplugins (tests/native) mit dem C-Compiler des Systems und findet den Plugin-Host.
/// Ohne Compiler (z. B. Windows ohne Build-Werkzeuge) werden die Plugin-Tests übersprungen.
/// </summary>
internal static class PluginTestEnvironment
{
    private static readonly Lazy<string?> PluginFolder = new(Build);

    public static string? Folder => PluginFolder.Value;

    public static bool IsAvailable => Folder is not null && HostPath is not null;

    public static string? HostPath { get; } = FindHost();

    public static string ClapPath => Path.Combine(Folder!, "AFTest.clap");

    /// <summary>Sammeldatei mit 40 Plugins: Nr. 7 stürzt beim Laden ab, Nr. 11 antwortet nie.</summary>
    public static string ShellPath => Path.Combine(Folder!, "AFShell.clap");

    public static string Vst3Path => Path.Combine(Folder!, "AFTest.vst3");

    public static void Prepare()
    {
        PluginHostLocator.OverridePath = HostPath;
    }

    public static PluginDescription Describe(PluginFormat format, string classId)
    {
        Prepare();
        PluginFileRecord record = PluginScanner.ScanFileAsync(format, format == PluginFormat.Clap ? ClapPath : Vst3Path, CancellationToken.None).GetAwaiter().GetResult();
        return record.Plugins.First(plugin => plugin.ClassId.Equals(classId, StringComparison.OrdinalIgnoreCase));
    }

    private static string? RepositoryRoot()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "tests", "native", "build.sh")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        if (folder is null)
        {
            // Hilfsprojekt außerhalb des Repositorys: bekannter Nachbarordner.
            string sibling = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "afmixer"));
            folder = File.Exists(Path.Combine(sibling, "tests", "native", "build.sh")) ? sibling : null;
        }

        return folder;
    }

    private static string? FindHost()
    {
        string local = Path.Combine(AppContext.BaseDirectory, "AF.Mixer.PluginHost.dll");
        if (File.Exists(local) && File.Exists(Path.Combine(AppContext.BaseDirectory, "AF.Mixer.PluginHost.runtimeconfig.json")))
        {
            return local;
        }

        string? root = RepositoryRoot();
        if (root is null)
        {
            return null;
        }

        foreach (string configuration in new[] { "Release", "Debug" })
        {
            string candidate = Path.Combine(root, "src", "AF.Mixer.PluginHost", "bin", configuration, "net10.0", "AF.Mixer.PluginHost.dll");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? Build()
    {
        if (OperatingSystem.IsWindows() || RepositoryRoot() is not string root)
        {
            return null;
        }

        string output = Path.Combine(Path.GetTempPath(), "afmixer-test-plugins-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo("sh", [Path.Combine(root, "tests", "native", "build.sh"), output]) { UseShellExecute = false, RedirectStandardError = true });
            if (process is null)
            {
                return null;
            }

            process.WaitForExit(120_000);
            return process.ExitCode == 0 && File.Exists(Path.Combine(output, "AFTest.clap")) ? output : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
