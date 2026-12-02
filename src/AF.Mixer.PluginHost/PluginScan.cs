using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost;

/// <summary>Prüft eine Plugin-Datei: lädt jede Klasse, liest Parameter, Latenz und Oberfläche.</summary>
internal static class PluginScan
{
    public static PluginScanResult Scan(PluginFormat format, string path)
    {
        PluginScanResult result = new();
        using HostedModule module = HostedModule.Open(format, path);
        List<string> problems = [];
        foreach (PluginDescription candidate in module.Classes)
        {
            try
            {
                using HostedPlugin instance = module.CreateInstance(candidate.ClassId, new HostThreads());
                instance.Activate(48_000, 512);
                instance.Idle();
                PluginDescription description = instance.Description;
                instance.Deactivate();
                description.Ara = module.ReadAraInfo(candidate.ClassId);
                result.Plugins.Add(description);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                problems.Add(candidate.Name + ": " + exception.Message);
            }
        }

        if (result.Plugins.Count == 0)
        {
            result.Problem = problems.Count > 0 ? string.Join("; ", problems) : "No plugins in file.";
        }

        return result;
    }
}
