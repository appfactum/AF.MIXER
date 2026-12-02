namespace AF.Mixer.Plugins;

/// <summary>Findet das Programm des Plugin-Host-Prozesses (liegt neben AF.MIXER).</summary>
public static class PluginHostLocator
{
    /// <summary>Fester Pfad (Tests); sonst wird neben der Anwendung gesucht.</summary>
    public static string? OverridePath { get; set; }

    /// <summary>Startinformationen für den Host mit den gegebenen Argumenten.</summary>
    public static ProcessStartInfo CreateStartInfo(params string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        string hostPath = OverridePath ?? FindNextToApplication();
        bool isDll = hostPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
        ProcessStartInfo startInfo = new(isDll ? "dotnet" : hostPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(hostPath) ?? AppContext.BaseDirectory,
        };
        if (isDll)
        {
            startInfo.ArgumentList.Add(hostPath);
        }

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    /// <summary>True, wenn der Host gefunden wird.</summary>
    public static bool IsAvailable
    {
        get
        {
            try
            {
                return File.Exists(OverridePath ?? FindNextToApplication());
            }
            catch (FileNotFoundException)
            {
                return false;
            }
        }
    }

    private static string FindNextToApplication()
    {
        string folder = AppContext.BaseDirectory;
        string executable = Path.Combine(folder, OperatingSystem.IsWindows() ? "AF.Mixer.PluginHost.exe" : "AF.Mixer.PluginHost");
        if (File.Exists(executable))
        {
            return executable;
        }

        string library = Path.Combine(folder, "AF.Mixer.PluginHost.dll");
        return File.Exists(library) ? library : throw new FileNotFoundException("AF.Mixer.PluginHost not found.", executable);
    }
}
