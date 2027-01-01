using System.Collections;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Views;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Film;

/// <summary>Misst die Kästen aller Instrument-Fenster vor, im und nach dem Layout-Modus.</summary>
internal static class LayoutProbe
{
    private static StreamWriter s_log = null!;
    private static string s_folder = string.Empty;
    private static int s_problems;

    internal static async Task RunAsync(MainViewModel main, Window window, string folder)
    {
        s_folder = folder;
        Directory.CreateDirectory(folder);
        s_log = new StreamWriter(Path.Combine(folder, "layout.log")) { AutoFlush = true };
        new System.Threading.Thread(() =>
        {
            System.Threading.Thread.Sleep(TimeSpan.FromMinutes(20));
            Environment.Exit(3);
        }) { IsBackground = true }.Start();
        try
        {
            await Task.Delay(4000);
            foreach (InstrumentKind kind in Enum.GetValues<InstrumentKind>())
            {
                if (kind is InstrumentKind.Audio or InstrumentKind.Plugin or InstrumentKind.Sampler or InstrumentKind.ElectricPiano or InstrumentKind.Piano or InstrumentKind.Rack or InstrumentKind.Swarm or InstrumentKind.GmSynth or InstrumentKind.Pads)
                {
                    continue;
                }

                try
                {
                    await probeKindAsync(main, kind);
                }
                catch (Exception exception)
                {
                    s_log.WriteLine($"{kind}: FEHLER {exception}");
                }
            }
        }
        catch (Exception exception)
        {
            s_log.WriteLine("ABBRUCH " + exception);
        }

        s_log.WriteLine($"fertig, Auffälligkeiten: {s_problems}");
        s_log.Dispose();
        Environment.Exit(0);
    }

    private static async Task probeKindAsync(MainViewModel main, InstrumentKind kind)
    {
        s_log.WriteLine($"== {kind}");
        main.AddTrack(kind);
        await Task.Delay(1500);
        InstrumentEditorWindow? editorWindow = null;
        for (int attempt = 0; attempt < 12 && editorWindow is null; attempt++)
        {
            main.OpenInstrumentEditor(main.Tracks.Last(candidate => candidate.InstrumentKind == kind));
            await Task.Delay(1000);
            editorWindow = Application.Current.Windows.OfType<InstrumentEditorWindow>().FirstOrDefault(candidate => candidate.Editor.Track.InstrumentKind == kind);
        }

        if (editorWindow is null)
        {
            s_log.WriteLine($"kein Fenster; Editoren {main.InstrumentEditors.Count}, Fenster {string.Join(", ", Application.Current.Windows.OfType<Window>().Select(candidate => candidate.GetType().Name + " " + candidate.Title))}");
            return;
        }

        InstrumentEditorViewModel editor = editorWindow.Editor;
        double width = editorWindow.Width;
        object? page = typeof(InstrumentEditorViewModel).GetProperties().Where(property => property.Name.EndsWith("Editor", StringComparison.Ordinal))
            .Select(property => property.GetValue(editor)).FirstOrDefault(value => value?.GetType().GetProperty("Page") is not null);
        System.Reflection.PropertyInfo? pageProperty = page?.GetType().GetProperty("Page");
        IList pages = pageProperty is null ? new object[] { "-" } : Enum.GetValues(pageProperty.PropertyType);
        foreach (ComplexityLevel level in Enum.GetValues<ComplexityLevel>())
        {
            main.Complexity.SetAll(level);
            await Task.Delay(300);
            foreach (object target in pages)
            {
                if (pageProperty is not null)
                {
                    pageProperty.SetValue(page, target);
                    if (!Equals(pageProperty.GetValue(page), target))
                    {
                        continue;
                    }
                }

                foreach (double extra in new[] { 0.0, 47.0 })
                {
                    editorWindow.Width = width + extra;
                    await Task.Delay(600);
                    await measureAsync(editorWindow, editor, $"{kind}-{level}-{target}{(extra > 0 ? "-breiter" : string.Empty)}", extra == 0.0 && level != ComplexityLevel.Standard);
                }
            }
        }

        editorWindow.Close();
        await Task.Delay(300);
    }

    private static async Task measureAsync(InstrumentEditorWindow window, InstrumentEditorViewModel editor, string name, bool takesPicture)
    {
        FreeLayoutHost? host = find<FreeLayoutHost>(window).FirstOrDefault(candidate => candidate.IsVisible);
        if (host is null)
        {
            s_log.WriteLine($"{name}: kein Bereich");
            return;
        }

        ScrollViewer? scroller = null;
        for (DependencyObject? parent = host; parent is not null && scroller is null; parent = VisualTreeHelper.GetParent(parent))
        {
            scroller = parent as ScrollViewer;
        }

        Dictionary<string, Rect> before = rects(host);
        s_log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name}: Fenster {window.ActualWidth:0}x{window.ActualHeight:0}, {before.Count} Kästen, rollt {scroller?.ScrollableWidth:0.#} x {scroller?.ScrollableHeight:0.#}"));
        if (takesPicture)
        {
            shot(window, name + "-1");
        }

        editor.Layout.IsLayoutMode = true;
        await Task.Delay(500);
        Dictionary<string, Rect> during = rects(host);
        if (takesPicture)
        {
            shot(window, name + "-2");
        }

        editor.Layout.IsLayoutMode = false;
        await Task.Delay(400);
        Dictionary<string, Rect> after = rects(host);
        foreach ((string id, Rect rect) in before)
        {
            bool isAligned = new[] { rect.Left, rect.Top, rect.Right, rect.Bottom }.All(edge => Math.Abs(edge - (Math.Round(edge / 10.0) * 10.0)) < 0.6);
            bool stays = during.TryGetValue(id, out Rect inMode) && near(rect, inMode);
            bool returns = after.TryGetValue(id, out Rect later) && near(rect, later);
            s_problems += isAligned && stays && returns ? 0 : 1;
            s_log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    {id,-28} {rect.X,7:0.#} {rect.Y,7:0.#} {rect.Width,7:0.#} {rect.Height,7:0.#}{(isAligned ? string.Empty : "  NICHT IM RASTER")}{(stays ? string.Empty : $"  SPRINGT {inMode}")}{(returns ? string.Empty : $"  DANACH {later}")}"));
        }
    }

    private static bool near(Rect first, Rect second)
        => Math.Abs(first.X - second.X) < 0.6 && Math.Abs(first.Y - second.Y) < 0.6 && Math.Abs(first.Width - second.Width) < 0.6 && Math.Abs(first.Height - second.Height) < 0.6;

    private static Dictionary<string, Rect> rects(FreeLayoutHost host)
    {
        Dictionary<string, Rect> found = [];
        collect(host, "0");
        return found;

        void collect(DependencyObject parent, string path)
        {
            if (parent is FrameworkElement element && FreeLayout.GetIsItem(element))
            {
                if (element.IsVisible)
                {
                    found[FreeLayout.GetId(element) ?? path] = element.TransformToAncestor(host).TransformBounds(new Rect(element.RenderSize));
                }

                return;
            }

            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                collect(VisualTreeHelper.GetChild(parent, index), path + "/" + index.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    private static void shot(Window window, string name)
    {
        RenderTargetBitmap bitmap = new((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render((Visual)VisualTreeHelper.GetChild(window, 0));
        JpegBitmapEncoder encoder = new() { QualityLevel = 88 };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream file = File.Create(Path.Combine(s_folder, name + ".jpg"));
        encoder.Save(file);
    }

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
}
