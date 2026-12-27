using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Views;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Film;

/// <summary>Bedient die Karten mit echten Mausklicks und fotografiert den Bildschirm.</summary>
internal static class CardProbe
{
    private static StreamWriter s_log = null!;
    private static string s_folder = string.Empty;
    private static int s_shot;

    internal static async Task RunAsync(MainViewModel main, Window window, string folder)
    {
        s_folder = folder;
        Directory.CreateDirectory(folder);
        s_log = new StreamWriter(Path.Combine(folder, "cards.log")) { AutoFlush = true };
        int exitCode = 0;
        try
        {
            await probeAsync(main, window);
        }
        catch (Exception exception)
        {
            s_log.WriteLine("ABBRUCH " + exception);
            exitCode = 1;
        }

        s_log.Dispose();
        Environment.Exit(exitCode);
    }

    private static async Task probeAsync(MainViewModel main, Window window)
    {
        window.WindowState = WindowState.Normal;
        window.Left = 0;
        window.Top = 0;
        window.Width = 1600;
        window.Height = 900;
        window.Activate();
        await Task.Delay(4000);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.OpenExampleProject(ExampleProjectKind.Pop);
        main.ActiveView = WorkspaceView.Arrangement;
        await Task.Delay(2500);
        main.Updates.CurrentVersion = "1.6.0";
        await main.Updates.CheckOnStartAsync();
        await Task.Delay(1500);
        s_log.WriteLine($"gefunden {main.Updates.IsUpdateAvailable}, Karte {main.Updates.IsCardOpen}, {main.Updates.TitleText}, {main.Updates.DetailText}");
        shot("update-karte");
        await keyAsync(0, 0x1B);
        await clickAsync(new Point(700, 500));
        s_log.WriteLine($"Klick daneben: Karte {main.Updates.IsCardOpen}");
        ToggleButton button = find<ToggleButton>(window).First(candidate => candidate.Name == "UpdateButton");
        await clickAsync(center(button));
        s_log.WriteLine($"Klick auf Knopf: Karte {main.Updates.IsCardOpen}");
        await clickAsync(center(button));
        s_log.WriteLine($"zweiter Klick: Karte {main.Updates.IsCardOpen}");
        main.ToggleLanguageCommand.Execute(null);
        main.Updates.IsCardOpen = true;
        await Task.Delay(1000);
        shot("update-deutsch");
        s_log.WriteLine("fertig");
    }

    private static void IsVelocityLaneToggleProbe(this MainViewModel main) => s_log.WriteLine($"Anschlag-Spur {main.PianoRoll.IsVelocityLaneVisible}");

    private static void writeTone(string path)
    {
        const int Rate = 48_000;
        int frames = Rate * 10;
        using BinaryWriter writer = new(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + (frames * 2));
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(Rate);
        writer.Write(Rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(frames * 2);
        for (int frame = 0; frame < frames; frame++)
        {
            double seconds = frame / (double)Rate;
            double envelope = Math.Exp(-3.0 * (seconds % 0.577));
            writer.Write((short)(16_000 * envelope * Math.Sin(2.0 * Math.PI * 220.0 * seconds)));
        }
    }

    private static Point noteAt(PianoRollGrid grid, PianoRollViewModel roll, PianoNoteViewModel note)
        => new((note.StartBeat + (note.LengthBeats * 0.35) - roll.HorizontalOffsetBeats) * roll.PixelsPerBeat, (roll.NoteToRowPosition(note.NoteNumber) + 0.5) * roll.RowHeight);

    private static void state(PianoRollViewModel roll, string text)
        => s_log.WriteLine($"{text}: gewaehlt {roll.Notes.Count(note => note.IsSelected)}, Karte offen {card() is not null}, Titel {(card()?.DataContext as ViewModels.Cards.EditorCardViewModel)?.Title}");

    private static async Task dragSliderAsync(int index, double fraction)
    {
        if (card() is not { } openCard)
        {
            s_log.WriteLine("Regler: keine Karte");
            return;
        }

        Slider slider = find<Slider>(openCard).ElementAt(index);
        Thumb thumb = find<Thumb>(slider).First();
        await dragAsync(center(thumb), slider.PointToScreen(new Point(slider.ActualWidth * fraction, slider.ActualHeight / 2)), isRight: false);
    }

    private static Point center(FrameworkElement element) => element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));

    private static IEnumerable<DependencyObject> allRoots() => PresentationSource.CurrentSources.OfType<PresentationSource>().Select(source => (DependencyObject)source.RootVisual).Where(root => root is not null);

    private static EditorCardView? card() => allRoots().SelectMany(find<EditorCardView>).FirstOrDefault(view => view.IsVisible);

    private static IEnumerable<TElement> find<TElement>(DependencyObject root) where TElement : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);
            if (child is TElement element)
            {
                yield return element;
            }

            foreach (TElement nested in find<TElement>(child))
            {
                yield return nested;
            }
        }
    }

    private static async Task clickAsync(Point screen, bool isRight = false)
    {
        SetCursorPos((int)screen.X, (int)screen.Y);
        await Task.Delay(120);
        mouse_event(isRight ? 0x0008u : 0x0002u, 0, 0, 0, 0);
        await Task.Delay(80);
        mouse_event(isRight ? 0x0010u : 0x0004u, 0, 0, 0, 0);
        await Task.Delay(700);
    }

    private static async Task dragAsync(Point from, Point to, bool isRight)
    {
        SetCursorPos((int)from.X, (int)from.Y);
        await Task.Delay(120);
        mouse_event(isRight ? 0x0008u : 0x0002u, 0, 0, 0, 0);
        await Task.Delay(80);
        for (int part = 1; part <= 20; part++)
        {
            SetCursorPos((int)(from.X + ((to.X - from.X) * part / 20.0)), (int)(from.Y + ((to.Y - from.Y) * part / 20.0)));
            await Task.Delay(30);
        }

        mouse_event(isRight ? 0x0010u : 0x0004u, 0, 0, 0, 0);
        await Task.Delay(500);
    }

    private static async Task keyAsync(byte modifier, byte key)
    {
        if (modifier != 0)
        {
            keybd_event(modifier, 0, 0, 0);
        }

        keybd_event(key, 0, 0, 0);
        await Task.Delay(60);
        keybd_event(key, 0, 2, 0);
        if (modifier != 0)
        {
            keybd_event(modifier, 0, 2, 0);
        }

        await Task.Delay(500);
    }

    private static void shot(string name)
    {
        const int Width = 1600;
        const int Height = 900;
        nint screen = GetDC(0);
        nint memory = CreateCompatibleDC(screen);
        nint bitmap = CreateCompatibleBitmap(screen, Width, Height);
        nint previous = SelectObject(memory, bitmap);
        BitBlt(memory, 0, 0, Width, Height, screen, 0, 0, 0x40CC0020);
        SelectObject(memory, previous);
        BitmapSource image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        JpegBitmapEncoder encoder = new() { QualityLevel = 90 };
        encoder.Frames.Add(BitmapFrame.Create(image));
        using FileStream file = File.Create(Path.Combine(s_folder, $"cards-{++s_shot:00}-{name}.jpg"));
        encoder.Save(file);
        DeleteObject(bitmap);
        DeleteDC(memory);
        _ = ReleaseDC(0, screen);
    }

    [DllImport("user32.dll")] private static extern bool SetCursorPos(int horizontal, int vertical);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint horizontal, uint vertical, uint data, nuint extra);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint context);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint context);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleBitmap(nint context, int width, int height);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint context, nint item);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(nint target, int left, int top, int width, int height, nint source, int sourceLeft, int sourceTop, uint operation);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint context);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
}
