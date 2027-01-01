using AF.Mixer.App.Services;
using AF.Mixer.App.Views;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Globalization;
using System.Windows;
using System.Windows.Input;

namespace AF.Mixer.App.Snapshots;

/// <summary>Zeichnet Fenster der Oberfläche in Bilddateien: <c>Snapshots &lt;Ordner&gt; [light] [Szene …]</c>.</summary>
internal static class Program
{
    private static string s_folder = string.Empty;
    private static MainViewModel s_main = null!;

    /// <summary>Einstieg.</summary>
    [STAThread]
    public static void Main(string[] arguments)
    {
        s_folder = arguments[0];
        Directory.CreateDirectory(s_folder);
        HashSet<string> scenes = [.. arguments.Skip(1)];
        bool isLight = scenes.Remove("light");
        AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .LogToTrace(Avalonia.Logging.LogEventLevel.Warning).SetupWithoutStarting();
        System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(Path.Combine(s_folder, "avalonia.log")));
        System.Diagnostics.Trace.AutoFlush = true;
        Mouse.Initialize();
        AF.Mixer.Wpf.MenuOptions.Initialize();
        AF.Mixer.Wpf.ThumbState.Initialize();
        LocalizationService.Instance.SetCulture(CultureInfo.GetCultureInfo("de"));
        ThemeService themeService = new();
        themeService.ApplyAppearance(AccentColor.Amber, isHighContrast: false);
        themeService.ApplyThemeMode(isLight ? ThemePreference.Light : ThemePreference.Dark);
        s_main = new MainViewModel(LocalizationService.Instance, themeService, new AudioRecoveryTests.FakeAudioOutputService(), new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(), new AudioRecoveryTests.FakeMidiInputService());
        s_main.AddTrack(InstrumentKind.DrumMachine);
        s_main.AddTrack(InstrumentKind.MonoSynth);
        if (scenes.Count == 0 || scenes.Contains("main"))
        {
            MainWindow window = new() { DataContext = s_main };
            capture(window, "main", 1600, 950);
        }

        foreach (InstrumentKind kind in Enum.GetValues<InstrumentKind>())
        {
            if (kind is InstrumentKind.Audio or InstrumentKind.Plugin || (scenes.Count > 0 && !scenes.Contains(kind.ToString())))
            {
                continue;
            }

            try
            {
                s_main.AddTrack(kind);
                TrackViewModel track = s_main.Tracks.Last(candidate => candidate.InstrumentKind == kind);
                s_main.OpenInstrumentEditor(track);
                if (s_main.InstrumentEditors.LastOrDefault(candidate => candidate.Track == track) is { } editor)
                {
                    capture(new InstrumentEditorWindow(editor, s_main), kind.ToString(), 0, 0);
                }
                else
                {
                    Console.WriteLine($"{kind}: kein Editor");
                }
            }
            catch (Exception exception)
            {
                Console.WriteLine($"{kind}: {exception}");
            }
        }

        Environment.Exit(0);
    }

    private static void dump(Visual visual, int level, int depth)
    {
        Console.WriteLine($"{new string(' ', level)}{visual.GetType().Name} #{(visual as Control)?.Name} {visual.Bounds} sichtbar={visual.IsVisible}");
        if (level < depth)
        {
            foreach (Visual child in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(visual))
            {
                dump(child, level + 1, depth);
            }
        }
    }

    private static void capture(Avalonia.Controls.Window window, string name, double width, double height)
    {
        if (width > 0)
        {
            window.Width = width;
            window.Height = height;
        }

        WindowExtensions.TestWindows.Add(window);
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        window.Show();
        for (int round = 0; round < 12; round++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        if (Environment.GetEnvironmentVariable("TREE") is { } depth)
        {
            dump(window, 0, int.Parse(depth, CultureInfo.InvariantCulture));
        }

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(s_folder, name + ".png"), PngBitmapEncoderOptions.Default);
        Console.WriteLine($"{name}: {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms, {frame?.PixelSize}");
        window.Close();
        WindowExtensions.TestWindows.Remove(window);
        Dispatcher.UIThread.RunJobs();
    }
}
