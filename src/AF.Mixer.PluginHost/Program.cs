using AF.Mixer.PluginHost;
using AF.Mixer.PluginInterop;

/// <summary>
/// AF.MIXER Plugin-Host (Sandbox). Ein Prozess je Plugin-Instanz; stürzt das Plugin ab, stirbt nur dieser Prozess.
///   --serve &lt;PipeName&gt;                     Betrieb für AF.MIXER
///   --scan &lt;vst3|clap&gt; &lt;Datei&gt; &lt;Bericht&gt; [erste Klasse]   Datei prüfen, Ergebnisse Zeile für Zeile schreiben
/// Der Hauptthread ist ein STA-Thread wie in üblichen Windows-Hosts: Plugin-Oberflächen (JUCE, VSTGUI …) und
/// COM/OLE-Funktionen (Ziehen und Ablegen, Dateidialoge) erwarten das.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                AF.Mixer.PluginHost.Editor.CocoaEditorWindow.PrepareProcess();
            }

            if (args.Length >= 2 && args[0] == "--serve")
            {
                using PluginServer server = new(args[1]);
                return server.Run();
            }

            if (args.Length >= 4 && args[0] == "--scan")
            {
                PluginFormat format = args[1] == "clap" ? PluginFormat.Clap : PluginFormat.Vst3;
                HostedPlugin.IsScanning = true;
                PluginScan.Run(format, args[2], args[3], args.Length > 4 ? int.Parse(args[4], CultureInfo.InvariantCulture) : 0);
                return 0;
            }

            Console.Error.WriteLine("AF.Mixer.PluginHost --serve <pipe> | --scan <vst3|clap> <file> <report> [first class]");
            return 2;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Console.Error.WriteLine(exception.GetType().Name + ": " + exception.Message);
            return 1;
        }
    }
}
