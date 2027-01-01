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
        AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = Environment.GetEnvironmentVariable("EXERCISE") == "fast" })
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

        // Auswahlfelder: öffnen, zweiten Eintrag anklicken, Ergebnis nennen
        if (scenes.Contains("combo"))
        {
            MixerView mixer = new() { DataContext = s_main };
            BrowserView browser = new() { DataContext = s_main.Browser, Width = 300 };
            DockPanel panel = new();
            DockPanel.SetDock(browser, Dock.Right);
            panel.Children.Add(browser);
            panel.Children.Add(mixer);
            Avalonia.Controls.Window window = new() { Width = 1600, Height = 700, Content = panel };
            window.Show();
            settle();
            foreach (ComboBox combo in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<ComboBox>().Where(candidate => candidate.IsEffectivelyVisible).ToArray())
            {
                Console.WriteLine($"vorher: {combo.SelectedIndex} von {combo.ItemCount}");
                Avalonia.Point middle = Avalonia.VisualExtensions.TranslatePoint(combo, new Avalonia.Point(combo.Bounds.Width / 2, combo.Bounds.Height / 2), window)!.Value;
                window.MouseMove(middle);
                window.MouseDown(middle, Avalonia.Input.MouseButton.Left);
                window.MouseUp(middle, Avalonia.Input.MouseButton.Left);
                settle();
                Control? item = combo.ContainerFromIndex(2);
                Console.WriteLine($"offen: {combo.IsDropDownOpen}, Eintrag: {item}");
                if (item is not null && Avalonia.VisualExtensions.TranslatePoint(item, new Avalonia.Point(20, 10), window) is { } place)
                {
                    Console.WriteLine($"unter der Maus: {string.Join(" < ", Avalonia.VisualTree.VisualExtensions.GetSelfAndVisualAncestors((Visual)Avalonia.Input.InputExtensions.InputHitTest(window, place)!).Take(12).Select(visual => visual.GetType().Name))}");
                    window.MouseMove(place);
                    window.MouseDown(place, Avalonia.Input.MouseButton.Left);
                    window.MouseUp(place, Avalonia.Input.MouseButton.Left);
                    settle();
                }

                Console.WriteLine($"nachher: {combo.SelectedIndex}, offen: {combo.IsDropDownOpen}");
            }

            Environment.Exit(0);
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
                reportUnreachable(window, scene);
                using WriteableBitmap? frame = Environment.GetEnvironmentVariable("EXERCISE") is null ? window.CaptureRenderedFrame() : null;
                frame?.Save(Path.Combine(s_folder, $"step{++step:00}-{scene.Split(':')[0]}.png"), PngBitmapEncoderOptions.Default);
                if (Environment.GetEnvironmentVariable("EXERCISE") is not null)
                {
                    exercise(window, scene);
                }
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

    // Meldet Bedienelemente, die an keiner von fünf Stellen auf die Maus reagieren.
    private static void reportUnreachable(Avalonia.Controls.Window window, string name)
    {
        int checkedCount = 0;
        foreach (Control control in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Control>())
        {
            bool isInteractive = control is Button or ComboBox or Slider or TextBox or ListBoxItem or MenuItem or Avalonia.Controls.Primitives.Thumb
                || (control.Focusable && control.GetType().Namespace == "AF.Mixer.App.Controls");
            if (!isInteractive || !control.IsEffectivelyVisible || !control.IsEffectivelyEnabled || !control.IsHitTestVisible || control.Bounds.Width < 4 || control.Bounds.Height < 4
                || Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(control).OfType<Control>().Any(ancestor => !ancestor.IsHitTestVisible))
            {
                continue;
            }

            (double X, double Y)[] places = [(0.5, 0.5), (0.15, 0.5), (0.85, 0.5), (0.5, 0.2), (0.5, 0.8)];
            bool isInside = false;
            bool isReached = false;
            List<string> others = [];
            foreach ((double x, double y) in places)
            {
                if (Avalonia.VisualExtensions.TranslatePoint(control, new Avalonia.Point(control.Bounds.Width * x, control.Bounds.Height * y), window) is not { } place
                    || !new Avalonia.Rect(window.ClientSize).Contains(place) || isScrolledOut(control, place, window))
                {
                    continue;
                }

                isInside = true;
                Visual? hit = Avalonia.Input.InputExtensions.InputHitTest(window, place) as Visual;
                if (hit is not null && (hit == control || Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(control, hit)))
                {
                    isReached = true;
                    break;
                }

                others.Add(hit?.GetType().Name ?? "-");
            }

            checkedCount++;
            if (isInside && !isReached)
            {
                Console.WriteLine($"NICHT ERREICHBAR {name}: {control.GetType().Name} #{control.Name} {(control as ContentControl)?.Content} {control.DataContext?.GetType().Name} {control.Bounds} darüber: {string.Join(",", others.Distinct())}");
            }
        }

        Console.WriteLine($"{name}: {checkedCount} Bedienelemente geprüft");
    }

    // Bedient Schalter, Regler, Listen und Textfelder mit der Maus und meldet, was nicht reagiert.
    private static void exercise(Avalonia.Controls.Window window, string name)
    {
        Dictionary<string, int> counts = [];
        foreach (Control control in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Control>().OrderBy(control => control is RadioButton ? 1 : 0).ToArray())
        {
            if (control is RepeatButton || control is not (Button or Slider or TextBox or ListBoxItem or AF.Mixer.App.Controls.RotaryKnob or AF.Mixer.App.Controls.ChannelFader)
                || control.Name is "PART_MinimizeButton" or "PART_MaximizeButton" or "PART_RestoreButton" or "PART_CloseButton"
                || TopLevel.GetTopLevel(control) != window || !control.IsEffectivelyVisible || !control.IsEffectivelyEnabled || !control.IsHitTestVisible
                || Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(control).OfType<Control>().Any(ancestor => !ancestor.IsHitTestVisible)
                || Avalonia.VisualExtensions.TranslatePoint(control, new Avalonia.Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window) is not { } place
                || !new Avalonia.Rect(window.ClientSize).Contains(place) || isScrolledOut(control, place, window)
                || Avalonia.Input.InputExtensions.InputHitTest(window, place) is not Visual hit || (hit != control && !Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(control, hit)))
            {
                continue;
            }

            string kind = control.GetType().Name;
            counts[kind] = counts.GetValueOrDefault(kind) + 1;
            if (Environment.GetEnvironmentVariable("EXERCISE") == "verbose")
            {
                Console.WriteLine($"bediene {kind} {(control as ContentControl)?.Content} {Avalonia.Automation.AutomationProperties.GetName(control)} {control.DataContext?.GetType().Name} {place}");
            }

            try
            {
                bool hasReacted = true;
                switch (control)
                {
                    case RadioButton radio:
                        click(window, place);
                        hasReacted = radio.IsChecked == true || TopLevel.GetTopLevel(control) != window;
                        break;
                    case Avalonia.Controls.Primitives.ToggleButton toggle:
                        bool? before = toggle.IsChecked;
                        click(window, place);
                        hasReacted = toggle.IsChecked != before || TopLevel.GetTopLevel(control) != window;
                        if (TopLevel.GetTopLevel(control) == window && toggle.IsChecked != before)
                        {
                            click(window, place);
                        }

                        break;
                    case Button button:
                        // Nur der Klick zählt; der Befehl dahinter wird nicht ausgeführt (er öffnet Fenster oder löscht).
                        ICommand? command = button.Command;
                        bool wasClicked = false;
                        void markClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs routed)
                        {
                            wasClicked = true;
                            routed.Handled = true;
                        }

                        button.AddHandler(Button.ClickEvent, markClicked, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Direct | Avalonia.Interactivity.RoutingStrategies.Bubble);
                        window.AddHandler(Button.ClickEvent, markClicked, Avalonia.Interactivity.RoutingStrategies.Tunnel);
                        button.SetCurrentValue(Button.CommandProperty, null);
                        click(window, place);
                        window.RemoveHandler(Button.ClickEvent, markClicked);
                        button.RemoveHandler(Button.ClickEvent, markClicked);
                        if (command is not null)
                        {
                            button.SetCurrentValue(Button.CommandProperty, command);
                        }

                        hasReacted = wasClicked || TopLevel.GetTopLevel(control) != window;
                        break;
                    case Avalonia.Controls.Primitives.RangeBase range:
                        double value = range.Value;
                        double way = range.Value > (range.Minimum + range.Maximum) / 2 ? -1 : 1;
                        bool isHorizontal = range is Slider { Orientation: Avalonia.Layout.Orientation.Horizontal };
                        Avalonia.Point start = range is Slider slider && Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(slider).OfType<Avalonia.Controls.Primitives.Thumb>().FirstOrDefault() is { } thumb
                            ? Avalonia.VisualExtensions.TranslatePoint(thumb, new Avalonia.Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window) ?? place
                            : place;
                        Avalonia.Vector move = isHorizontal ? new Avalonia.Vector(way * 25, 0) : new Avalonia.Vector(0, -way * 25);
                        window.MouseMove(start);
                        window.MouseDown(start, Avalonia.Input.MouseButton.Left);
                        window.MouseMove(start + (move / 2), Avalonia.Input.RawInputModifiers.LeftMouseButton);
                        window.MouseMove(start + move, Avalonia.Input.RawInputModifiers.LeftMouseButton);
                        window.MouseUp(start + move, Avalonia.Input.MouseButton.Left);
                        Dispatcher.UIThread.RunJobs();
                        hasReacted = range.Value != value || TopLevel.GetTopLevel(control) != window;
                        break;
                    case TextBox text:
                        click(window, place);
                        hasReacted = text.IsFocused || text.IsKeyboardFocusWithin;
                        break;
                    case ListBoxItem item:
                        click(window, place);
                        hasReacted = item.IsSelected || TopLevel.GetTopLevel(control) != window;
                        break;
                }

                if (!hasReacted)
                {
                    Console.WriteLine($"OHNE WIRKUNG({Avalonia.Input.InputExtensions.InputHitTest(window, place)?.GetType().Name},{place},{(control as RadioButton)?.IsChecked},{(control.DataContext as AF.Mixer.ViewModels.Visualizer.VisualizerStyleItem)?.IsSelected}) {name}: {kind} #{control.Name} {(control as ContentControl)?.Content} {Avalonia.Automation.AutomationProperties.GetName(control)} {control.DataContext?.GetType().Name} {control.Bounds}");
                }
            }
            catch (Exception exception) when (exception.Message.Contains("IPopupImpl", StringComparison.Ordinal))
            {
                // Ohne Bildschirm gibt es keine Popups.
            }
            catch (Exception exception)
            {
                Console.WriteLine($"FEHLER {name}: {kind} {Avalonia.Automation.AutomationProperties.GetName(control)} {exception.GetType().Name}: {exception.Message} {exception.StackTrace?.Split('\n').FirstOrDefault(line => line.Contains("AF.Mixer", StringComparison.Ordinal))}");
            }
        }

        Console.WriteLine($"{name}: bedient {string.Join(", ", counts.Select(entry => entry.Value + " " + entry.Key))}");
    }

    private static void click(Avalonia.Controls.Window window, Avalonia.Point place)
    {
        window.MouseMove(place);
        window.MouseDown(place, Avalonia.Input.MouseButton.Left);
        window.MouseUp(place, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static bool isScrolledOut(Control control, Avalonia.Point place, Avalonia.Controls.Window window)
        => Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(control).Any(ancestor => ancestor.ClipToBounds
            && Avalonia.VisualExtensions.TranslatePoint(window, place, ancestor) is { } inner && !new Avalonia.Rect(ancestor.Bounds.Size).Contains(inner));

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

        if (parts[0] == "trace")
        {
            void note(object? sender, Avalonia.Interactivity.RoutedEventArgs routed)
                => Console.WriteLine($"{routed.RoutedEvent?.Name} {routed.Route} Quelle={routed.Source?.GetType().Name} behandelt={routed.Handled} gefangen={(routed as Avalonia.Input.PointerEventArgs)?.Pointer.Captured?.GetType().Name}");
            foreach (Avalonia.Interactivity.RoutedEvent routed in new Avalonia.Interactivity.RoutedEvent[] { Avalonia.Input.InputElement.PointerPressedEvent, Avalonia.Input.InputElement.PointerReleasedEvent, Avalonia.Input.InputElement.PointerCaptureLostEvent, Button.ClickEvent })
            {
                window.AddHandler(routed, (EventHandler<Avalonia.Interactivity.RoutedEventArgs>)note, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble | Avalonia.Interactivity.RoutingStrategies.Direct, handledEventsToo: true);
            }

            Avalonia.Controls.Primitives.ToggleButton? toggle = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.Primitives.ToggleButton>((Visual)Avalonia.Input.InputExtensions.InputHitTest(window, start)!);
            Console.WriteLine($"{toggle} {toggle?.IsChecked}");
            window.MouseDown(start, button);
            window.MouseUp(start, button);
            Console.WriteLine($"{toggle} {toggle?.IsChecked} noch im Fenster: {toggle is not null && TopLevel.GetTopLevel(toggle) == window}");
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

        reportUnreachable(window, name);
        using WriteableBitmap? frame = Environment.GetEnvironmentVariable("EXERCISE") is null ? window.CaptureRenderedFrame() : null;
        frame?.Save(Path.Combine(s_folder, name + ".png"), PngBitmapEncoderOptions.Default);
        if (Environment.GetEnvironmentVariable("EXERCISE") is not null)
        {
            exercise(window, name);
        }

        Console.WriteLine($"{name}: {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms, {frame?.PixelSize}");
        window.Close();
        WindowExtensions.TestWindows.Remove(window);
        Dispatcher.UIThread.RunJobs();
    }
}
