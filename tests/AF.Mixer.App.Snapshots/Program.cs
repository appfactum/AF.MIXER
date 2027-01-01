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
        AF.Mixer.Wpf.TextLines.Initialize();
        AF.Mixer.Wpf.Selection.Initialize();
        AF.Mixer.Wpf.ThumbState.Initialize();
        LocalizationService.Instance.SetCulture(CultureInfo.GetCultureInfo("de"));
        ThemeService themeService = new();
        themeService.ApplyAppearance(AccentColor.Amber, isHighContrast: false);
        themeService.ApplyThemeMode(isLight ? ThemePreference.Light : ThemePreference.Dark);
        ContextMenu.IsOpenProperty.Changed.AddClassHandler<ContextMenu>((menu, change) => OpenMenu = menu);
        s_main = new MainViewModel(LocalizationService.Instance, themeService, new AudioRecoveryTests.FakeAudioOutputService(), new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(), new AudioRecoveryTests.FakeMidiInputService());
        s_main.AddTrack(InstrumentKind.DrumMachine);
        s_main.AddTrack(InstrumentKind.MonoSynth);
        if (scenes.Count == 0 || scenes.Contains("main"))
        {
            MainWindow window = new() { DataContext = s_main };
            capture(window, "main", 1600, 950);
        }

        // Bedienschritte am Hauptfenster: view:Name, click:x,y, double:x,y, right:x,y, hover:x,y, drag:x1,y1,x2,y2, type:Text
        if (scenes.Any(scene => scene.Contains(':')))
        {
            MainWindow window = new() { DataContext = s_main, Width = 1600, Height = 950 };
            WindowExtensions.TestWindows.Add(window);
            window.Show();
            settle();
            int step = 0;
            foreach (string scene in arguments.Skip(1).Where(candidate => candidate.Contains(':')))
            {
                perform(window, scene);
                settle();
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(s_folder, $"step{++step:00}-{scene.Split(':')[0]}.png"), PngBitmapEncoderOptions.Default);
            }

            if (Environment.GetEnvironmentVariable("TREE") is { } stepDepth)
            {
                dump(window, 0, int.Parse(stepDepth, CultureInfo.InvariantCulture));
            }

            Environment.Exit(0);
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

    private static ContextMenu? OpenMenu;

    private static void settle()
    {
        for (int round = 0; round < 12; round++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static void perform(MainWindow window, string scene)
    {
        string[] parts = scene.Split(':', 2);
        if (parts[0] == "view")
        {
            s_main.ActiveView = Enum.Parse<WorkspaceView>(parts[1]);
            return;
        }

        if (parts[0] == "key")
        {
            window.KeyPress(Enum.Parse<Avalonia.Input.Key>(parts[1]), Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.None, null);
            Console.WriteLine($"Fokus {TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()}");
            return;
        }

        if (parts[0] == "menu")
        {
            Console.WriteLine($"offen {OpenMenu?.IsOpen}, Fokus {TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()}, im Menü {OpenMenu?.IsKeyboardFocusWithin}");
            return;
        }

        if (parts[0] == "type")
        {
            window.KeyTextInput(parts[1]);
            return;
        }

        double[] numbers = [.. parts[1].Split(',').Select(number => double.Parse(number, CultureInfo.InvariantCulture))];
        Avalonia.Point start = new(numbers[0], numbers[1]);
        Avalonia.Input.MouseButton button = parts[0] == "right" ? Avalonia.Input.MouseButton.Right : Avalonia.Input.MouseButton.Left;
        window.MouseMove(start);
        if (parts[0] == "hover")
        {
            return;
        }

        window.MouseDown(start, button);
        if (parts[0] == "drag")
        {
            for (int part = 1; part <= 10; part++)
            {
                window.MouseMove(new Avalonia.Point(start.X + ((numbers[2] - start.X) * part / 10.0), start.Y + ((numbers[3] - start.Y) * part / 10.0)), Avalonia.Input.RawInputModifiers.LeftMouseButton);
                Dispatcher.UIThread.RunJobs();
            }

            start = new(numbers[2], numbers[3]);
        }

        window.MouseUp(start, button);
        if (parts[0] == "double")
        {
            window.MouseDown(start, button);
            window.MouseUp(start, button);
        }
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
