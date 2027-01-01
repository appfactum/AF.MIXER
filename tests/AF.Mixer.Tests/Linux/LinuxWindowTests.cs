using AF.Mixer.PluginInterop;
using AF.Mixer.Plugins;
using AF.Mixer.Tests.Plugins;
using AF.Mixer.Visuals;

namespace AF.Mixer.Tests.Linux;

[Collection(nameof(LinuxDevices))]
public sealed class LinuxWindowTests
{
    [DisplayFact]
    public void Vst3Editor_OpensReactsToAClickAndCloses()
    {
        string plugin = Path.Combine(PluginTestEnvironment.Folder ?? string.Empty, "AFWindow.vst3");
        if (!PluginTestEnvironment.IsAvailable || !Directory.Exists(plugin))
        {
            return;
        }

        PluginTestEnvironment.Prepare();
        PluginDescription description = PluginScanner.ScanFileAsync(PluginFormat.Vst3, plugin, CancellationToken.None).GetAwaiter().GetResult().Plugins[0];
        Assert.True(description.HasEditor);
        using PluginSandbox sandbox = new(description, isOffline: false);
        sandbox.EnsureStarted(48_000, 512);
        Assert.True(LinuxTestTools.WaitFor(() => sandbox.IsRunning, 20.0));
        double? edited = null;
        sandbox.ParameterEdited += (identifier, value, gesture) => edited = identifier == 0 && gesture.Length == 0 ? value : edited;
        Assert.True(sandbox.OpenEditor("Testfenster 4711"), sandbox.LastEditorError);
        string window = string.Empty;
        Assert.True(LinuxTestTools.WaitFor(() => (window = LinuxTestTools.Output("xdotool", "search --onlyvisible --name 4711").Trim()).Length > 0));

        // Klick auf drei Viertel der Breite: Das Plugin setzt Gain dorthin und meldet es.
        Assert.True(LinuxTestTools.WaitFor(() =>
        {
            LinuxTestTools.Output("xdotool", $"windowactivate --sync {window} mousemove --window {window} 270 60 sleep 0.2 click 1");
            Thread.Sleep(300);
            return edited is not null;
        }, 20.0));
        Assert.InRange(edited!.Value, 0.7, 0.8);
        sandbox.CloseEditor();
        Assert.True(LinuxTestTools.WaitFor(() => LinuxTestTools.Output("xdotool", "search --onlyvisible --name 4711").Trim().Length == 0));
    }

    [DisplayFact]
    public void ClapEditor_OfAnInstalledPluginOpensAndCloses()
    {
        // Braucht ein echtes Plugin mit eigener Oberfläche (Paket „dragonfly-reverb-clap“).
        const string plugin = "/usr/lib/clap/DragonflyHallReverb.clap";
        if (!PluginTestEnvironment.IsAvailable || !File.Exists(plugin))
        {
            return;
        }

        PluginTestEnvironment.Prepare();
        PluginDescription description = PluginScanner.ScanFileAsync(PluginFormat.Clap, plugin, CancellationToken.None).GetAwaiter().GetResult().Plugins[0];
        using PluginSandbox sandbox = new(description, isOffline: false);
        sandbox.EnsureStarted(48_000, 512);
        Assert.True(LinuxTestTools.WaitFor(() => sandbox.IsRunning, 20.0));
        Assert.True(sandbox.OpenEditor("Testfenster 4712"), sandbox.LastEditorError);
        Assert.True(LinuxTestTools.WaitFor(() => LinuxTestTools.Output("xdotool", "search --onlyvisible --name 4712").Trim().Length > 0));
        Thread.Sleep(1_000);
        Assert.True(sandbox.IsRunning);
        sandbox.CloseEditor();
        Assert.True(LinuxTestTools.WaitFor(() => LinuxTestTools.Output("xdotool", "search --onlyvisible --name 4712").Trim().Length == 0));
    }

    [Fact]
    public void VisualSurface_DrawsThroughEgl()
    {
        GraphicsCardContext.AcceptsSoftwareRenderers = true;
        try
        {
            using VisualSurface surface = new(usesGraphicsCard: true);
            if (!surface.IsOnGraphicsCard)
            {
                // Kein EGL auf diesem Rechner.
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
