using AF.Mixer.Mac;

namespace AF.Mixer.PluginHost;

/// <summary>Plugins sind unter macOS Ordner (Bundles); hier findet sich die Programmdatei darin.</summary>
internal static class MacBundle
{
    /// <summary>Programmdatei eines Bundles; ein Pfad auf eine einzelne Datei bleibt, wie er ist.</summary>
    /// <exception cref="FileNotFoundException">Das Bundle hat keine Programmdatei.</exception>
    public static string ExecutablePath(string path)
    {
        if (!Directory.Exists(path))
        {
            return path;
        }

        nint bundle = CoreFoundation.NewBundle(path);
        string executable = CoreFoundation.ExecutablePath(bundle);
        CoreFoundation.Release(bundle);
        if (File.Exists(executable))
        {
            return executable;
        }

        // Ohne (gültige) Info.plist: die erste Datei im üblichen Ordner.
        string folder = Path.Combine(path, "Contents", "MacOS");
        return (Directory.Exists(folder) ? Directory.EnumerateFiles(folder).FirstOrDefault() : null) ?? throw new FileNotFoundException("No binary in plug-in bundle.", path);
    }
}
