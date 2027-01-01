using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Film;

namespace AF.Mixer.App.Film;

/// <summary>Filmt eine Szene: Ton und Bild laufen Schritt für Schritt, unabhängig von der Rechenzeit.</summary>
internal static class FilmRecorder
{
    private const int FrameWidth = 2560;
    private const int FrameHeight = 1440;
    private const int StageWidth = 1920;
    private const int StageHeight = 1080;
    private const int FramesPerSecond = 30;
    private const int SamplesPerFrame = 48_000 / FramesPerSecond;

    private static readonly byte[] s_frame = new byte[FrameWidth * FrameHeight * 4];
    private static readonly byte[] s_piece = new byte[FrameWidth * FrameHeight * 4];
    private static StreamWriter? s_log;
    private static long s_lastFrame = Environment.TickCount64;

    /// <summary>Filmt die Szene und beendet das Programm.</summary>
    public static async Task RunAsync(MainViewModel main, Window window, FilmAudioOutput audio, string scene)
    {
        string folder = Environment.GetEnvironmentVariable("AFMIXER_FILM_OUT") ?? ".";
        if (scene == "layout")
        {
            await LayoutProbe.RunAsync(main, window, folder);
            return;
        }

        if (scene == "cards")
        {
            await CardProbe.RunAsync(main, window, folder);
            return;
        }

        double stillSeconds = double.Parse(Environment.GetEnvironmentVariable("AFMIXER_FILM_STILLS") ?? "0", CultureInfo.InvariantCulture);
        Directory.CreateDirectory(folder);
        s_log = new StreamWriter(Path.Combine(folder, scene + ".log")) { AutoFlush = true };
        int exitCode = 0;

        // Wächter: Hängt die Aufnahme zehn Minuten ohne neues Bild, endet das Programm, damit die übrigen Szenen nicht warten.
        System.Threading.Thread guard = new(() =>
        {
            while (Environment.TickCount64 - System.Threading.Volatile.Read(ref s_lastFrame) < 600_000)
            {
                System.Threading.Thread.Sleep(5_000);
            }

            File.AppendAllText(Path.Combine(folder, "spur.txt"), scene + " hängt" + Environment.NewLine);
            Environment.Exit(3);
        }) { IsBackground = true };
        guard.Start();
        try
        {
            await filmAsync(main, window, audio, scene, folder, stillSeconds);
        }
        catch (Exception exception)
        {
            s_log.WriteLine("ABBRUCH " + exception);
            exitCode = 1;
        }

        s_log.Dispose();
        Environment.Exit(exitCode);
    }

    private static async Task filmAsync(MainViewModel main, Window window, FilmAudioOutput audio, string scene, string folder, double stillSeconds)
    {
        FilmClock.IsFilming = true;
        window.WindowState = WindowState.Normal;
        place(window, 1680, 945);
        SetCursorPos(1919, 1079);
        await Task.Delay(4000);
        FilmScenes scenes = new(main, audio, assistant =>
        {
            MasterAssistantWindow assistantWindow = new() { DataContext = assistant, Owner = window };
            assistantWindow.Show();
        });
        FilmScript script = scene.StartsWith("p_", StringComparison.Ordinal) ? new PresentationFilmScenes(main, audio, assistant =>
            {
                MasterAssistantWindow assistantWindow = new() { DataContext = assistant, Owner = window };
                assistantWindow.Show();
            }).Create(scene)
            : scene.StartsWith("n_", StringComparison.Ordinal) ? new V2FilmScenes(main, audio, assistant =>
            {
                MasterAssistantWindow assistantWindow = new() { DataContext = assistant, Owner = window };
                assistantWindow.Show();
            }).Create(scene)
            : scene.StartsWith("d_", StringComparison.Ordinal) ? new SongFilmScenes(main, audio).Create(scene)
            : scene.StartsWith("v_", StringComparison.Ordinal) ? new VocoderFilmScenes(main, audio, new PromptStage(window)).Create()
            : scene.StartsWith("e_", StringComparison.Ordinal) ? new EffectFilmScenes(main, audio).Create(scene)
            : scene.StartsWith("r_", StringComparison.Ordinal) ? new RondoFilmScenes(main, audio).Create(scene)
            : scene.StartsWith("i_", StringComparison.Ordinal) ? new InstrumentFilmScenes(main, audio).Create(scene)
            : scene.StartsWith("s_", StringComparison.Ordinal) ? new SwarmFilmScenes(main, audio).Create(scene)
            : scene.StartsWith("a_", StringComparison.Ordinal)
            ? await new AudioFilmScenes(main, audio, new PromptStage(window)).CreateAsync(scene)
            : scenes.Create(scene);
        if (scene.StartsWith("e_", StringComparison.Ordinal))
        {
            main.DockHeight = FilmPointer.DockHeight;
        }

        using StreamWriter notes = new(Path.Combine(folder, scene + ".notes"));
        global::AF.Mixer.Engine.Nodes.InstrumentNode.FilmTap = (beat, played) =>
        {
            if (played.EventType is global::AF.Mixer.Dsp.MidiEventType.NoteOn or global::AF.Mixer.Dsp.MidiEventType.NoteOff)
            {
                lock (notes)
                {
                    notes.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{beat:0.#####} {played.EventType} {played.NoteNumber} {played.Velocity:0.###}"));
                }
            }
        };
        await settleAsync(3000);
        int frameCount = (int)Math.Round(script.Seconds * FramesPerSecond);
        s_log!.WriteLine($"{scene}: {frameCount} Bilder");
        using FileStream sound = File.Create(Path.Combine(folder, scene + ".f32"));
        float[] block = new float[SamplesPerFrame];
        byte[] soundBytes = new byte[SamplesPerFrame * 4];
        Process? encoder = stillSeconds > 0 ? null : startEncoder(Path.Combine(folder, scene + ".mp4"), FrameWidth, FrameHeight);
        bool hasStage = scene.StartsWith("s_", StringComparison.Ordinal) || scene is "i_swarm" or "p_13" or "r_open" or "r_outro" or "r_vary";
        bool isRondoStage = hasStage && scene.StartsWith("r_", StringComparison.Ordinal);
        FilmMouse mouse = new(message => s_log!.WriteLine(message));
        Process? stageEncoder = stillSeconds > 0 || !hasStage ? null : startEncoder(Path.Combine(folder, scene + "-stage.mp4"), StageWidth, StageHeight);
        global::AF.Mixer.ViewModels.Instruments.SwarmStageRenderer stage = new() { TrailSeconds = 0.45 };
        stage.Resize(StageWidth, StageHeight);
        byte[] stageBytes = new byte[StageWidth * StageHeight * 4];
        double previousBeat = -1.0;
        string previousTarget = string.Empty;
        Stopwatch watch = Stopwatch.StartNew();
        for (int frame = 0; frame < frameCount; frame++)
        {
            System.Threading.Volatile.Write(ref s_lastFrame, Environment.TickCount64);
            double seconds = frame / (double)FramesPerSecond;
            double beat = seconds * script.BeatsPerMinute / 60.0;
            FilmClock.FilmMilliseconds = seconds * 1000.0;
            IReadOnlyList<string> messages = script.Advance(beat, previousBeat);
            previousBeat = beat;
            foreach (string message in messages)
            {
                s_log.WriteLine($"{seconds:0.00} {message}");
            }

            // Zwei halbe Schritte: Die Anzeigen rechnen mit 60 Bildern je Sekunde.
            for (int half = 0; half < 2; half++)
            {
                FilmInput.Feed(audio.Engine!, SamplesPerFrame / 2);
                audio.Engine!.RenderInterleaved(block);
                Buffer.BlockCopy(block, 0, soundBytes, 0, soundBytes.Length);
                sound.Write(soundBytes);
                FilmClock.FilmMilliseconds = (seconds + (half * 0.5 / FramesPerSecond)) * 1000.0;
                main.RefreshFromEngine();
                if (hasStage && !isRondoStage)
                {
                    stage.Draw(main.Tracks.FirstOrDefault(track => track.Name == script.StageTrack)?.Runtime.InstrumentNode.Instrument as global::AF.Mixer.Dsp.Instruments.Swarm.SwarmSynthesizer, 0.5 / FramesPerSecond);
                }
            }

            if (stageEncoder is not null && isRondoStage)
            {
                await nextRenderingAsync();
                drawRondoStage(main.Rondo, stageBytes);
                stageEncoder.StandardInput.BaseStream.Write(stageBytes);
            }
            else if (stageEncoder is not null)
            {
                Buffer.BlockCopy(stage.Pixels, 0, stageBytes, 0, stageBytes.Length);
                drawRing(stageBytes);
                stageEncoder.StandardInput.BaseStream.Write(stageBytes);
            }

            if (!script.Pending.IsCompleted)
            {
                await Task.WhenAny(script.Pending, Task.Delay(240_000));
                s_log.WriteLine($"{seconds:0.00} gewartet, fertig: {script.Pending.IsCompleted}");
                await settleAsync(300);
            }

            bool isSwitch = script.Target != previousTarget;
            if (messages.Count > 0 && !messages[0].Contains("Note", StringComparison.Ordinal) && !messages[0].Contains("Hat", StringComparison.Ordinal) && !messages[0].Contains("Taste", StringComparison.Ordinal))
            {
                await settleAsync(isSwitch ? 900 : 350);
            }
            else if (stillSeconds <= 0)
            {
                await nextRenderingAsync();
            }

            previousTarget = script.Target;
            bool isStill = stillSeconds > 0 && frame % (int)(stillSeconds * FramesPerSecond) == FramesPerSecond / 2;
            mouse.UpdateMenu(findWindow(window, script.Target));
            DrawingVisual? pointer = mouse.Advance(findWindow(window, script.Target), beat, 1.0 / FramesPerSecond);
            if (encoder is null && !isStill)
            {
                continue;
            }

            if (isStill)
            {
                await settleAsync(200);
            }

            Window shown = findWindow(window, script.Target);
            if (isSwitch || isStill)
            {
                s_log.WriteLine($"{seconds:0.00} Fenster {shown.GetType().Name} {shown.ActualWidth:0} x {shown.ActualHeight:0}");
            }

            if (FilmPointer.Card is { } cardContext)
            {
                drawCard(shown, cardContext, pointer);
            }
            else
            {
                draw(shown, pointer);
            }

            Window? overlay = script.Overlay switch
            {
                "recording" => Application.Current.Windows.OfType<RecordingWindow>().FirstOrDefault(candidate => candidate.IsVisible),
                "prompt" => Application.Current.Windows.OfType<PromptWindow>().FirstOrDefault(candidate => candidate.IsVisible),
                "help" => Application.Current.Windows.OfType<HelpCenterWindow>().FirstOrDefault(candidate => candidate.IsVisible),
                _ => null,
            };
            if (overlay is not null)
            {
                drawOverlay(overlay, overlay is PromptWindow ? 2.3 : 1.0 / 0.65625);
            }

            if (encoder is null)
            {
                BitmapSource still = BitmapSource.Create(FrameWidth, FrameHeight, 96, 96, PixelFormats.Bgr32, null, s_frame, FrameWidth * 4);
                PngBitmapEncoder jpeg = new();
                jpeg.Frames.Add(BitmapFrame.Create(still));
                using FileStream file = File.Create(Path.Combine(folder, $"{scene}-{seconds:000.0}.png"));
                jpeg.Save(file);
                if (hasStage)
                {
                    if (isRondoStage)
                    {
                        drawRondoStage(main.Rondo, stageBytes);
                    }
                    else
                    {
                        Buffer.BlockCopy(stage.Pixels, 0, stageBytes, 0, stageBytes.Length);
                        drawRing(stageBytes);
                    }

                    JpegBitmapEncoder stageJpeg = new() { QualityLevel = 88 };
                    stageJpeg.Frames.Add(BitmapFrame.Create(BitmapSource.Create(StageWidth, StageHeight, 96, 96, PixelFormats.Bgr32, null, stageBytes, StageWidth * 4)));
                    using FileStream stageFile = File.Create(Path.Combine(folder, $"{scene}-{seconds:000.0}-stage.jpg"));
                    stageJpeg.Save(stageFile);
                }
            }
            else
            {
                encoder.StandardInput.BaseStream.Write(s_frame);
                if (frame % 300 == 0)
                {
                    s_log.WriteLine($"{seconds:0.00} Bild {frame}, {watch.Elapsed.TotalSeconds:0} s");
                }
            }
        }

        if (stageEncoder is not null)
        {
            stageEncoder.StandardInput.Close();
            stageEncoder.WaitForExit();
        }

        if (encoder is not null)
        {
            encoder.StandardInput.Close();
            encoder.WaitForExit();
            s_log.WriteLine("ffmpeg " + encoder.ExitCode);
        }

        s_log.WriteLine($"fertig nach {watch.Elapsed.TotalSeconds:0} s");
    }

    // Ring um die Stelle, an der der Schwarm gegriffen wird.
    private static void drawRing(byte[] pixels)
    {
        if (FilmPointer.Grab is not { } grabbed)
        {
            return;
        }

        double centerHorizontal = global::AF.Mixer.ViewModels.Instruments.SwarmStageRenderer.HorizontalShare(grabbed.Pan) * StageWidth;
        double centerVertical = global::AF.Mixer.ViewModels.Instruments.SwarmStageRenderer.VerticalShare(grabbed.Pitch) * StageHeight;
        for (int row = Math.Max(0, (int)centerVertical - 34); row < Math.Min(StageHeight, (int)centerVertical + 35); row++)
        {
            for (int column = Math.Max(0, (int)centerHorizontal - 34); column < Math.Min(StageWidth, (int)centerHorizontal + 35); column++)
            {
                double distance = Math.Sqrt(((column - centerHorizontal) * (column - centerHorizontal)) + ((row - centerVertical) * (row - centerVertical)));
                double strength = Math.Max(Math.Clamp(2.5 - Math.Abs(distance - 28.0), 0.0, 1.0), Math.Clamp(6.0 - distance, 0.0, 1.0));
                int offset = ((row * StageWidth) + column) * 4;
                for (int channel = 0; channel < 3; channel++)
                {
                    pixels[offset + channel] = (byte)(pixels[offset + channel] + ((255 - pixels[offset + channel]) * strength));
                }
            }
        }
    }

    private static readonly DrawingVisual s_rondoVisual = new();
    private static readonly global::AF.Mixer.App.Controls.RondoDrawingCanvas s_rondoCanvas = new(s_rondoVisual);
    private static readonly RenderTargetBitmap s_rondoBitmap = new(StageWidth, StageHeight, 96.0, 96.0, PixelFormats.Pbgra32);

    // Ringe bildfüllend: rechts im Bild, links bleibt Platz für Schrift.
    private static void drawRondoStage(global::AF.Mixer.ViewModels.Rondo.RondoViewModel rondo, byte[] pixels)
    {
        double scale = 1040.0 / Math.Max(100.0, Math.Min(rondo.Stage.Width, rondo.Stage.Height));
        using (DrawingContext context = s_rondoVisual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x18)), null, new Rect(0, 0, StageWidth, StageHeight));
            context.PushTransform(new TranslateTransform(1330.0 - (rondo.Stage.Width * scale / 2.0), 540.0 - (rondo.Stage.Height * scale / 2.0)));
            context.PushTransform(new ScaleTransform(scale, scale));
            s_rondoCanvas.Begin(context);
            rondo.Stage.Draw(s_rondoCanvas);
            s_rondoCanvas.End();
        }

        s_rondoBitmap.Clear();
        s_rondoBitmap.Render(s_rondoVisual);
        s_rondoBitmap.CopyPixels(pixels, StageWidth * 4, 0);
    }

    private static Process startEncoder(string path, int width, int height)
    {
        ProcessStartInfo info = new("ffmpeg", $"-y -v error -f rawvideo -pix_fmt bgr0 -s {width}x{height} -r {FramesPerSecond} -i - -c:v libx264 -preset veryfast -crf 15 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf scale=out_color_matrix=bt709:out_range=tv \"{path}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        return Process.Start(info)!;
    }

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int horizontal, int vertical);

    private static void place(Window window, double width, double height)
    {
        window.Left = 0;
        window.Top = 0;
        window.Width = width;
        window.Height = height;
    }

    private static Window findWindow(Window mainWindow, string target)
    {
        IEnumerable<Window> windows = Application.Current.Windows.OfType<Window>().Where(candidate => candidate.IsVisible);
        return target switch
        {
            "rondo" => windows.OfType<RondoWindow>().FirstOrDefault() ?? mainWindow,
            "mixer" => windows.OfType<MixerWindow>().FirstOrDefault() ?? mainWindow,
            "assistant" => windows.OfType<MasterAssistantWindow>().FirstOrDefault() ?? mainWindow,
            _ when target.StartsWith("editor:", StringComparison.Ordinal)
                => windows.OfType<InstrumentEditorWindow>().FirstOrDefault(editor => editor.Editor.Track.Name == target[7..]) ?? mainWindow,
            _ => mainWindow,
        };
    }

    // Kleines Fenster mittig über dem abgedunkelten Hauptfenster, wie beim Arbeiten.
    private static void drawOverlay(Window overlay, double scale)
    {
        for (int offset = 0; offset < s_frame.Length; offset++)
        {
            s_frame[offset] = (byte)(s_frame[offset] * 115 / 255);
        }

        scale = Math.Min(scale, FrameHeight * 0.94 / overlay.ActualHeight);
        int pixelWidth = (int)Math.Round(overlay.ActualWidth * scale);
        int pixelHeight = (int)Math.Round(overlay.ActualHeight * scale);
        int left = (FrameWidth - pixelWidth) / 2;
        int top = (FrameHeight - pixelHeight) / 2;
        copy(overlay, pixelWidth, pixelHeight, scale, left, top, isTransparent: false);
    }

    /// <summary>Zeigt die Namenseingabe des Programms, ohne auf sie zu warten.</summary>
    private sealed class PromptStage(Window owner) : IFilmStage
    {
        private PromptWindow? _prompt;

        /// <inheritdoc />
        public void ShowPrompt(string titleKey, string labelKey, string text, IReadOnlyList<global::AF.Mixer.ViewModels.Services.PromptChoice> choices)
        {
            global::AF.Mixer.App.Services.LocalizationService texts = global::AF.Mixer.App.Services.LocalizationService.Instance;
            List<global::AF.Mixer.ViewModels.Services.PromptChoice> translated =
                [.. choices.Select(choice => choice with { Label = texts[choice.Label], Options = [.. choice.Options.Select((option, index) => index == 0 && !option.Contains('(') ? texts[option] : option)] })];
            _prompt = new PromptWindow(texts[titleKey], texts[labelKey], text, translated) { Owner = owner };
            _prompt.Show();
        }

        /// <inheritdoc />
        public void SetPromptText(string text)
        {
            if (_prompt is not null)
            {
                _prompt.InputBox.Text = text;
                _prompt.InputBox.CaretIndex = text.Length;
            }
        }

        /// <inheritdoc />
        public void SelectPromptChoice(int box, int index)
        {
            if (_prompt is not null)
            {
                _prompt.ChoicesHost.Children.OfType<System.Windows.Controls.ComboBox>().ElementAt(box).SelectedIndex = index;
            }
        }

        /// <inheritdoc />
        public void ClosePrompt()
        {
            _prompt?.Close();
            _prompt = null;
        }
    }

    private static double s_cardWidth;

    // Nur die Karte eines Geräts, scharf vergrößert und mittig; der Rest bleibt dunkel (0x0C0E14).
    private static void drawCard(Window window, object context, Visual? pointer)
    {
        global::AF.Mixer.App.Controls.Plate? card = findPlate(window, context);
        for (int offset = 0; offset < s_frame.Length; offset += 4)
        {
            s_frame[offset] = 0x14;
            s_frame[offset + 1] = 0x0E;
            s_frame[offset + 2] = 0x0C;
        }

        if (card is null)
        {
            s_log!.WriteLine("KARTE fehlt");
            return;
        }

        if (Math.Abs(card.ActualWidth - s_cardWidth) > 0.5)
        {
            s_cardWidth = card.ActualWidth;
            double missing = 0.0;
            void measure(DependencyObject node)
            {
                if (node is System.Windows.Controls.ScrollViewer { IsVisible: true } viewer)
                {
                    missing = Math.Max(missing, viewer.ExtentHeight - viewer.ViewportHeight);
                }

                if (node is System.Windows.Controls.ScrollViewer { IsVisible: true, Content: FrameworkElement body } holder)
                {
                    s_log!.WriteLine(string.Create(CultureInfo.InvariantCulture, $"INHALT {body.DesiredSize.Height:0} in {holder.ViewportHeight:0}"));
                }

                for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
                {
                    measure(VisualTreeHelper.GetChild(node, index));
                }
            }

            measure(card);
            s_log!.WriteLine(string.Create(CultureInfo.InvariantCulture, $"KARTE {card.ActualWidth:0} x {card.ActualHeight:0}, es fehlen {missing:0}"));
        }

        const double margin = 10.0;
        double height = card.ActualHeight + (2.0 * margin);
        double scale = Math.Min(FrameHeight / height, FrameWidth / (430.0 + (2.0 * margin)));
        double width = card.ActualWidth + (2.0 * margin);
        Point corner = card.TransformToAncestor(window).Transform(new Point(-margin, -margin));
        Rect region = new(corner.X, corner.Y, width, height);
        Vector place = VisualTreeHelper.GetOffset(card);
        DrawingVisual visual = new();
        using (DrawingContext drawing = visual.RenderOpen())
        {
            Rect target = new(0.0, 0.0, width, height);
            drawing.DrawRectangle(new VisualBrush(card) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(place.X - margin, place.Y - margin, width, height), Stretch = Stretch.Fill }, null, target);
        }

        int pixelWidth = (int)(width * scale);
        int pixelHeight = (int)(height * scale);
        int left = (FrameWidth - pixelWidth) / 2;
        int top = (FrameHeight - pixelHeight) / 2;
        copy(visual, pixelWidth, pixelHeight, scale, left, top, isTransparent: true);
        if (pointer is not null)
        {
            // Der Zeiger darf über den Rand der Karte hinaus.
            double reachLeft = left / scale;
            double reachTop = top / scale;
            DrawingVisual shifted = new();
            using (DrawingContext drawing = shifted.RenderOpen())
            {
                drawing.PushTransform(new TranslateTransform(reachLeft - region.X, reachTop - region.Y));
                drawing.DrawDrawing(((DrawingVisual)pointer).Drawing);
            }

            copy(shifted, FrameWidth, FrameHeight, scale, 0, 0, isTransparent: true);
        }
    }

    private static global::AF.Mixer.App.Controls.Plate? findPlate(DependencyObject node, object context)
    {
        if (node is UIElement { IsVisible: false })
        {
            return null;
        }

        if (node is global::AF.Mixer.App.Controls.Plate plate && ReferenceEquals(plate.DataContext, context) && plate.ActualHeight > 100.0)
        {
            return plate;
        }

        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            if (findPlate(VisualTreeHelper.GetChild(node, index), context) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    // Zeichnet das Fenster scharf in Filmgröße; kleinere Fenster stehen mittig auf dunklem Grund.
    private static void draw(Window window, Visual? pointer)
    {
        bool isTall = window is MixerWindow || (window is InstrumentEditorWindow { Editor: var editor } && (editor.ShowsRackEditor || editor.ShowsGmEditor || editor.ShowsSamplerEditor));
        double wantedWidth = isTall ? 1680 : 1500;
        double wantedHeight = isTall ? 945 : 844;
        if (window is RondoWindow)
        {
            wantedWidth = 1600;
            wantedHeight = 900;
        }

        if (window is InstrumentEditorWindow or MixerWindow or RondoWindow && (window.Width != wantedWidth || window.Height != wantedHeight))
        {
            window.WindowState = WindowState.Normal;
            place(window, wantedWidth, wantedHeight);
            window.UpdateLayout();
        }

        double width = window.ActualWidth;
        double height = window.ActualHeight;
        double scale = Math.Min(FrameWidth / width, FrameHeight / height);
        bool isFull = Math.Abs((width / height) - (16.0 / 9.0)) < 0.01;
        if (!isFull)
        {
            scale *= 0.9;
        }

        int pixelWidth = Math.Min(FrameWidth, (int)Math.Round(width * scale));
        int pixelHeight = Math.Min(FrameHeight, (int)Math.Round(height * scale));
        int left = (FrameWidth - pixelWidth) / 2;
        int top = (FrameHeight - pixelHeight) / 2;
        for (int offset = 0; offset < s_frame.Length; offset += 4)
        {
            s_frame[offset] = 0x14;
            s_frame[offset + 1] = 0x0E;
            s_frame[offset + 2] = 0x0C;
        }

        copy(window, pixelWidth, pixelHeight, scale, left, top, isTransparent: false);

        Point origin = window.PointToScreen(new Point(0, 0));
        foreach (HwndSource source in PresentationSource.CurrentSources.OfType<HwndSource>().ToList())
        {
            if (source.RootVisual is FrameworkElement { IsVisible: true, ActualWidth: > 1 } root and not Window && root.GetType().Name == "PopupRoot")
            {
                Point corner = root.PointToScreen(new Point(0, 0));
                copy(root, (int)(root.ActualWidth * scale), (int)(root.ActualHeight * scale), scale,
                    left + (int)((corner.X - origin.X) * scale), top + (int)((corner.Y - origin.Y) * scale), isTransparent: true);
            }
        }

        if (pointer is not null)
        {
            copy(pointer, pixelWidth, pixelHeight, scale, left, top, isTransparent: true);
        }
    }

    private static void copy(Visual visual, int pixelWidth, int pixelHeight, double scale, int left, int top, bool isTransparent)
    {
        pixelWidth = Math.Min(pixelWidth, FrameWidth);
        pixelHeight = Math.Min(pixelHeight, FrameHeight);
        if (pixelWidth < 1 || pixelHeight < 1)
        {
            return;
        }

        RenderTargetBitmap bitmap = new(pixelWidth, pixelHeight, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        int stride = pixelWidth * 4;
        bitmap.CopyPixels(s_piece, stride, 0);
        for (int row = 0; row < pixelHeight; row++)
        {
            int targetRow = row + top;
            if (targetRow < 0 || targetRow >= FrameHeight)
            {
                continue;
            }

            if (!isTransparent)
            {
                Buffer.BlockCopy(s_piece, row * stride, s_frame, ((targetRow * FrameWidth) + left) * 4, stride);
                continue;
            }

            for (int column = 0; column < pixelWidth; column++)
            {
                int targetColumn = column + left;
                if (targetColumn < 0 || targetColumn >= FrameWidth)
                {
                    continue;
                }

                int from = (row * stride) + (column * 4);
                int to = ((targetRow * FrameWidth) + targetColumn) * 4;
                int rest = 255 - s_piece[from + 3];
                for (int channel = 0; channel < 3; channel++)
                {
                    s_frame[to + channel] = (byte)Math.Min(255, s_piece[from + channel] + (s_frame[to + channel] * rest / 255));
                }
            }
        }
    }

    // Wartet Rechenzeit ab, ohne dass Filmzeit vergeht (Fenster öffnen, Übergänge, Laden).
    private static async Task settleAsync(int milliseconds)
    {
        await Task.Delay(milliseconds);
        await nextRenderingAsync();
    }

    private static async Task nextRenderingAsync()
    {
        TaskCompletionSource completion = new();
        void onRendering(object? sender, EventArgs arguments)
        {
            CompositionTarget.Rendering -= onRendering;
            completion.TrySetResult();
        }

        CompositionTarget.Rendering += onRendering;
        await completion.Task;
        await Application.Current.Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Loaded);
    }
}
