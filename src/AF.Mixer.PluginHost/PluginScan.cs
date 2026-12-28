using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost;

/// <summary>Prüft eine Plugin-Datei: lädt jede Klasse, liest Parameter, Latenz und Oberfläche.</summary>
internal static class PluginScan
{
    /// <summary>
    /// Prüft die Klassen ab <paramref name="firstClass"/> und schreibt jedes Ergebnis sofort in den Bericht
    /// (<see cref="PluginScanReport"/>).
    /// </summary>
    /// <param name="format">Format.</param>
    /// <param name="path">Datei bzw. Bundle.</param>
    /// <param name="reportPath">Datei des Berichts (von AF.MIXER angelegt).</param>
    /// <param name="firstClass">Nummer der ersten Klasse (größer 0 nach einem Absturz: die Prüfung geht dahinter weiter).</param>
    public static void Run(PluginFormat format, string path, string reportPath, int firstClass)
    {
        using FileStream stream = new(reportPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        using StreamWriter report = new(stream) { AutoFlush = true, NewLine = "\n" };
        HostedModule module;
        try
        {
            module = HostedModule.Open(format, path);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Grund nicht verlieren: AF.MIXER zeigt ihn in der Liste „Probleme“.
            WriteLine(report, PluginScanReport.Failed, exception.GetType().Name + ": " + exception.Message);
            WriteLine(report, PluginScanReport.End, string.Empty);
            return;
        }

        using (module)
        {
            IReadOnlyList<PluginDescription> classes = module.Classes;
            WriteLine(report, PluginScanReport.Opened, classes.Count.ToString(CultureInfo.InvariantCulture));
            for (int classIndex = firstClass; classIndex < classes.Count; classIndex++)
            {
                WriteLine(report, PluginScanReport.Begin, classIndex.ToString(CultureInfo.InvariantCulture));
                try
                {
                    using HostedPlugin instance = module.CreateInstance(classes[classIndex].ClassId, new HostThreads());
                    instance.Activate(48_000, 512);
                    instance.Idle();
                    PluginDescription description = instance.Description;
                    instance.Deactivate();
                    description.Ara = module.ReadAraInfo(classes[classIndex].ClassId);
                    WriteLine(report, PluginScanReport.Found, ControlChannel.ToJson(description));
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    WriteLine(report, PluginScanReport.Failed, classes[classIndex].Name + ": " + exception.Message);
                }
            }

            // Vor dem Entladen: Manche Plugins stürzen erst dabei ab, das Ergebnis steht dann schon fest.
            WriteLine(report, PluginScanReport.End, string.Empty);
        }
    }

    private static void WriteLine(StreamWriter report, char kind, string text)
        => report.WriteLine(kind + text.ReplaceLineEndings(" "));
}
