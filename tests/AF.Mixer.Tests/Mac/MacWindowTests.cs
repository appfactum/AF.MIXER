using AF.Mixer.PluginInterop;
using AF.Mixer.Plugins;
using AF.Mixer.Tests.Linux;
using AF.Mixer.Tests.Plugins;
using AF.Mixer.Visuals;

namespace AF.Mixer.Tests.Mac;

[Collection(nameof(LinuxDevices))]
public sealed class MacWindowTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void Vst3Editor_OpensReactsToAClickAndCloses()
    {
        string plugin = Path.Combine(PluginTestEnvironment.Folder ?? string.Empty, "AFWindow.vst3");
        output.WriteLine($"folder {PluginTestEnvironment.Folder}, host {PluginTestEnvironment.HostPath}");
        Assert.True(PluginTestEnvironment.IsAvailable, "no test plug-ins or no host");
        Assert.True(Directory.Exists(plugin), plugin);
        PluginTestEnvironment.Prepare();
        PluginDescription description = PluginScanner.ScanFileAsync(PluginFormat.Vst3, plugin, CancellationToken.None).GetAwaiter().GetResult().Plugins[0];
        Assert.True(description.HasEditor);
        using PluginSandbox sandbox = new(description, isOffline: false);
        sandbox.EnsureStarted(48_000, 512);
        Assert.True(LinuxTestTools.WaitFor(() => sandbox.IsRunning, 20.0));
        double? edited = null;
        sandbox.ParameterEdited += (identifier, value, gesture) => edited = identifier == 0 && gesture.Length == 0 ? value : edited;
        Assert.True(sandbox.OpenEditor("Testfenster 4711"), sandbox.LastEditorError);
        Thread.Sleep(1_500);
        if (Environment.GetEnvironmentVariable("AFMIXER_PICTURES") is { Length: > 0 } folder)
        {
            LinuxTestTools.Output("/usr/sbin/screencapture", "-x " + Path.Combine(folder, "plugin-fenster.png"));
        }

        // Das Fenster steht in der Mitte: Breite 360, ein Klick auf drei Viertel setzt Gain dorthin.
        string size = LinuxTestTools.Output("/usr/bin/osascript", "-e \"tell application \\\"Finder\\\" to get bounds of window of desktop\"").Trim();
        output.WriteLine("desktop " + size);
        int[] bounds = [.. size.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(part => int.Parse(part, CultureInfo.InvariantCulture))];
        if (bounds.Length == 4 && LinuxTestTools.Output("cliclick", "p").Length > 0)
        {
            bool hasReacted = false;
            for (int top = bounds[3] / 5; top < bounds[3] * 3 / 4 && !hasReacted; top += 40)
            {
                LinuxTestTools.Output("cliclick", $"c:{(bounds[2] / 2) + 90},{top}");
                hasReacted = LinuxTestTools.WaitFor(() => edited is not null, 0.4);
            }

            output.WriteLine("edited " + edited);
            Assert.InRange(edited ?? 0.0, 0.7, 0.8);
        }

        Assert.True(sandbox.IsRunning);
        sandbox.CloseEditor();
        Thread.Sleep(300);
        Assert.True(sandbox.IsRunning);
    }

    [Fact]
    public void VisualSurface_DrawsThroughCgl()
    {
        GraphicsCardContext.AcceptsSoftwareRenderers = true;
        try
        {
            using VisualSurface surface = new(usesGraphicsCard: true);
            output.WriteLine("graphics card: " + surface.IsOnGraphicsCard);
            if (!surface.IsOnGraphicsCard)
            {
                return;
            }

            VisualStyle style = VisualStyle.All[0];
            byte[] pixels = new byte[320 * 180 * 4];
            Assert.True(surface.Render(style, VisualSamples.CreateScene(style, VisualPalette.All[0]), 320, 180, pixels));
            Assert.Contains(pixels, value => value is > 40 and < 255);
        }
        finally
        {
            GraphicsCardContext.AcceptsSoftwareRenderers = false;
        }
    }
}
