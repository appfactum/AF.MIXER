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
        TrackViewModel piano = main.Tracks[2];
        ClipViewModel verse = piano.Clips.First(clip => clip.StartBeat >= 16.0 - 1e-6);
        main.OpenClipInEditor(verse);
        await Task.Delay(1500);
        shot("dock");
        PianoRollGrid grid = find<PianoRollGrid>(window).First(candidate => candidate.IsVisible);
        s_log.WriteLine($"Notenflaeche im Dock {grid.ActualWidth:0} x {grid.ActualHeight:0}, Dock {main.DockHeight:0}");
        main.IsVelocityLaneToggleProbe();
        PianoRollViewModel roll = main.PianoRoll;
        await Task.Delay(500);

        main.ActiveView = WorkspaceView.PianoRoll;
        await Task.Delay(1500);
        grid = find<PianoRollGrid>(window).First(candidate => candidate.IsVisible);
        shot("voll");
        PianoNoteViewModel noteOf(int index) => roll.Notes.Where(note => noteAt(grid, roll, note) is { X: > 20, Y: > 20 } place && place.X < grid.ActualWidth - 380 && place.Y < grid.ActualHeight - 20).OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber).ElementAt(index);
        PianoNoteViewModel first = noteOf(2);
        int count = roll.Notes.Count;
        await clickAsync(grid.PointToScreen(noteAt(grid, roll, first)));
        state(roll, "nach 1. Klick");
        await clickAsync(grid.PointToScreen(noteAt(grid, roll, first)));
        state(roll, "nach 2. Klick (Karte erwartet)");
        shot("noten-karte");
        double before = first.Velocity;
        await dragSliderAsync(0, 0.3);
        s_log.WriteLine($"Anschlag {before:0.00} -> {first.Velocity:0.00}, Karte offen {card() is not null}");
        shot("noten-regler");
        if (card() is { } openCard)
        {
            Button edit = find<Button>(openCard).First(button => button.DataContext is ViewModels.Menus.MenuEntryViewModel { HasChildren: true });
            await clickAsync(center(edit));
            s_log.WriteLine($"Untermenue offen, Karte offen {card() is not null}");
            shot("noten-untermenue");
            MenuItem? split = allRoots().SelectMany(find<MenuItem>).FirstOrDefault(item => item.IsVisible && (item.DataContext as ViewModels.Menus.MenuEntryViewModel)?.Title == "Split in 2");
            s_log.WriteLine("Eintrag " + (split?.DataContext as ViewModels.Menus.MenuEntryViewModel)?.Title);
            if (split is not null)
            {
                await clickAsync(center(split));
            }

            s_log.WriteLine($"Noten {count} -> {roll.Notes.Count}, Karte offen {card() is not null}");
            await keyAsync(0x11, 0x5A);
            s_log.WriteLine($"nach Strg+Z {roll.Notes.Count}");
        }

        await keyAsync(0x11, 0x41);
        await clickAsync(grid.PointToScreen(noteAt(grid, roll, noteOf(4))), isRight: true);
        state(roll, "alles gewaehlt, Rechtsklick");
        shot("noten-alle");
        await keyAsync(0, 0x1B);
        s_log.WriteLine($"nach Esc Karte offen {card() is not null}, Fokus {System.Windows.Input.Keyboard.FocusedElement?.GetType().Name}");
        await keyAsync(0x11, 0x43);
        await keyAsync(0x11, 0x56);
        s_log.WriteLine($"Strg+C, Strg+V: {count} -> {roll.Notes.Count}");
        await keyAsync(0x11, 0x5A);
        s_log.WriteLine($"nach Strg+Z {roll.Notes.Count}");
        Point from = grid.PointToScreen(noteAt(grid, roll, noteOf(0)));
        Point to = grid.PointToScreen(noteAt(grid, roll, noteOf(9)));
        await dragAsync(from, to, isRight: true);
        s_log.WriteLine($"rechts gezogen: {roll.Notes.Count}, Karte offen {card() is not null}");
        await keyAsync(0x11, 0x5A);
        s_log.WriteLine($"nach Strg+Z {roll.Notes.Count}");
        await clickAsync(grid.PointToScreen(new Point(grid.ActualWidth / 2, grid.ActualHeight - 14)), isRight: true);
        shot("noten-leer");
        await keyAsync(0, 0x1B);

        // Drum-Editor
        ClipViewModel drums = main.Tracks[0].Clips.First(clip => clip.StartBeat >= 64.0 - 1e-6);
        main.OpenClipInEditor(drums);
        await Task.Delay(1500);
        DrumStepGrid steps = find<DrumStepGrid>(window).First(candidate => candidate.IsVisible);
        ViewModels.Drums.DrumEditorViewModel drumEditor = main.DrumEditor;
        (int Row, int Step) hit = Enumerable.Range(0, drumEditor.Rows.Count).SelectMany(row => Enumerable.Range(4, 20).Select(step => (row, step))).First(cell => drumEditor.HitAt(cell.row, cell.step) is not null);
        Point cellPoint((int Row, int Step) cell) => steps.PointToScreen(new Point(((cell.Step + 0.5) * drumEditor.StepBeats - drumEditor.Editor.HorizontalOffsetBeats) * drumEditor.Editor.PixelsPerBeat, (cell.Row + 0.5) * ViewModels.Drums.DrumEditorViewModel.RowHeight));
        int hits = drumEditor.Editor.Notes.Count;
        await clickAsync(cellPoint(hit), isRight: true);
        s_log.WriteLine($"Drum Rechtsklick: Karte offen {card() is not null}, Schlaege {hits} -> {drumEditor.Editor.Notes.Count}");
        shot("drum-karte");
        await dragSliderAsync(3, 0.2);
        s_log.WriteLine($"Panorama {drumEditor.HitAt(hit.Row, hit.Step)?.Pan:0.00}");
        await clickAsync(steps.PointToScreen(new Point(steps.ActualWidth - 30, 12)));
        s_log.WriteLine($"Klick daneben: Karte offen {card() is not null}, Schlaege {drumEditor.Editor.Notes.Count}");
        await dragAsync(cellPoint((hit.Row, 0)), cellPoint((hit.Row, 15)), isRight: true);
        s_log.WriteLine($"rechts gezogen: Schlaege {drumEditor.Editor.Notes.Count}");
        await keyAsync(0x11, 0x5A);
        s_log.WriteLine($"nach Strg+Z {drumEditor.Editor.Notes.Count}");

        // Audio-Editor: erst eine Aufnahme anlegen.
        string recordingPath = Path.Combine(Path.GetTempPath(), "probe.wav");
        writeTone(recordingPath);
        ClipViewModel audioClip = main.InsertAudioLoop("Aufnahme", recordingPath, 104.0, 16.0, string.Empty, newTrack: true)!;
        main.OpenClipInEditor(audioClip);
        await Task.Delay(2500);
        AudioEditorCanvas canvas = find<AudioEditorCanvas>(window).First(candidate => candidate.IsVisible);
        double middle = canvas.ActualHeight * 0.72;
        await dragAsync(canvas.PointToScreen(new Point(canvas.ActualWidth * 0.25, middle)), canvas.PointToScreen(new Point(canvas.ActualWidth * 0.55, middle)), isRight: false);
        s_log.WriteLine($"Markierung {main.AudioEditor.SelectionStartBeat:0.00} - {main.AudioEditor.SelectionEndBeat:0.00}");
        await clickAsync(canvas.PointToScreen(new Point(canvas.ActualWidth * 0.35, middle)));
        s_log.WriteLine($"Klick in Markierung: Karte offen {card() is not null}, Markierung {main.AudioEditor.SelectionStartBeat:0.00} - {main.AudioEditor.SelectionEndBeat:0.00}");
        await dragSliderAsync(0, 0.35);
        await dragSliderAsync(2, 0.8);
        s_log.WriteLine($"Punkte der Pegelkurve {audioClip.Definition.Audio!.GainPoints.Count}, Karte offen {card() is not null}");
        await Task.Delay(800);
        shot("audio-karte");
        await keyAsync(0x11, 0x58);
        s_log.WriteLine($"Strg+X: Clips {audioClip.Track.Clips.Count}, Karte offen {card() is not null}");
        await Task.Delay(500);
        shot("audio-ausgeschnitten");
        await clickAsync(find<AudioEditorCanvas>(window).First(candidate => candidate.IsVisible).PointToScreen(new Point(300, middle)), isRight: true);
        shot("audio-ganzer-clip");
        await keyAsync(0, 0x1B);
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
