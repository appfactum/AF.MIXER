using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels.Film;

namespace AF.Mixer.App.Film;

/// <summary>Mauszeiger im Film: findet das gezeigte Element, gleitet dorthin, zieht Modulationsquellen und meldet Kamerafahrten.</summary>
internal sealed class FilmMouse(Action<string> log)
{
    private const double PointerScale = 1.5;
    private static readonly Geometry s_arrow = Geometry.Parse("M0,0 L0,17.2 L4.1,13.4 L6.9,19.8 L9.9,18.5 L7.2,12.3 L12.6,12.1 Z");

    private FilmFocus? _focus;
    private FrameworkElement? _element;
    private FilmDrag? _drag;
    private FrameworkElement? _dragTarget;
    private Point _dragStart;
    private Point? _position;
    private double _visibility;
    private double _press;
    private double _loggedZoom = 1.0;
    private FilmFocus? _loggedFocus;
    private Window? _window;
    private int _misses;

    /// <summary>Bewegt den Zeiger um ein Bild weiter; liefert die Zeichnung oder null, wenn kein Zeiger im Bild ist.</summary>
    internal DrawingVisual? Advance(Window window, double beat, double seconds)
    {
        if (!ReferenceEquals(window, _window))
        {
            _window = window;
            _element = null;
            _focus = null;
        }

        double step = seconds;
        FilmFocus? focus = FilmPointer.Focus;
        Point? wanted = null;
        if (FilmPointer.Drag is { } drag)
        {
            wanted = pull(window, drag);
        }
        else
        {
            if (_drag is not null)
            {
                ModulationDragSession.Current?.End();
                _drag = null;
            }

            if (focus is not null)
            {
                wanted = locate(window, focus);
            }
        }

        report(window, beat, focus, wanted);
        _visibility = Math.Clamp(_visibility + ((wanted is null ? -1.0 : 1.0) * step * 5.0), 0.0, 1.0);
        _press = Math.Clamp(_press + ((FilmPointer.IsPressed ? 1.0 : -1.0) * step * 8.0), 0.0, 1.0);
        if (wanted is { } goal)
        {
            // Beim Ziehen folgt der Zeiger genau, sonst gleitet er in gut einer halben Sekunde hin.
            double share = _drag is not null || _position is null || (FilmPointer.IsPressed && focus?.Control is "RondoStage" or "MotionDrag" or "EqCurve") ? 1.0 : 1.0 - Math.Exp(-step * 6.5);
            Point from = _position ?? goal;
            _position = new Point(from.X + ((goal.X - from.X) * share), from.Y + ((goal.Y - from.Y) * share));
        }

        if (_visibility <= 0.0 || _position is not { } shown)
        {
            if (_visibility <= 0.0)
            {
                _position = null;
            }

            return null;
        }

        DrawingVisual visual = new();
        using DrawingContext context = visual.RenderOpen();
        context.PushOpacity(_visibility);
        if (_press > 0.0)
        {
            context.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(60 * _press), 0xF5, 0xAE, 0x3D)), new Pen(new SolidColorBrush(Color.FromArgb((byte)(230 * _press), 0xF5, 0xAE, 0x3D)), 2.0), shown, 9.0 + (9.0 * _press), 9.0 + (9.0 * _press));
        }

        double size = PointerScale * (1.0 - (0.1 * _press));
        context.PushTransform(new TranslateTransform(shown.X, shown.Y));
        context.PushTransform(new ScaleTransform(size, size));
        context.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1.2) { LineJoin = PenLineJoin.Round }, s_arrow);
        return visual;
    }

    private Point pull(Window window, FilmDrag drag)
    {
        if (_drag is null)
        {
            FrameworkElement? handle = find(window, element => ReferenceEquals(element.DataContext, drag.Source) && ModulationDrag.GetIsSource(element));
            _dragTarget = find(window, element => ReferenceEquals(element.DataContext, drag.Target) && ModulationDrag.GetIsTarget(element));
            log($"ZIEHEN Quelle {handle?.GetType().Name ?? "fehlt"}, Ziel {_dragTarget?.GetType().Name ?? "fehlt"}");
            if (handle is not null)
            {
                _dragStart = centerOf(window, handle, 0.5, 0.5);
                ModulationDragSession.Begin(handle, drag.Source);
            }
        }

        _drag = drag;
        if (_dragTarget is null)
        {
            return _dragStart;
        }

        Point end = centerOf(window, _dragTarget, 0.5, 0.45);
        // Leichter Bogen, wie ihn die Hand macht.
        double lift = Math.Sin(drag.Share * Math.PI) * -28.0;
        Point pointer = new(_dragStart.X + ((end.X - _dragStart.X) * drag.Share), _dragStart.Y + ((end.Y - _dragStart.Y) * drag.Share) + lift);
        if (window.Content is FrameworkElement root)
        {
            ModulationDragSession.Current?.MoveFilmPointer(window.TransformToDescendant(root)?.Transform(pointer) ?? pointer, _dragTarget);
        }

        return pointer;
    }

    private Point? locate(Window window, FilmFocus focus)
    {
        if (_focus is null || ((focus.Control.Length == 0 || focus.Control == "Knob") && !ReferenceEquals(_focus.Context, focus.Context)) || _focus.Control != focus.Control || (_focus.RackName != focus.RackName && focus.Control != "RackCanvas") || (focus.Control == "Named" && !ReferenceEquals(_focus.Context, focus.Context)) || _element is not { IsVisible: true } || !_element.IsLoaded)
        {
            _element = focus.Control switch
            {
                "RackCanvas" => find(window, element => element is RackCanvas),
                "MateriaMaterialTrack" => find(window, element => element is MateriaMaterialTrack && ReferenceEquals(element.DataContext, focus.Context)) ?? find(window, element => element is MateriaMaterialTrack),
                "SoundPad" => find(window, element => element is XyPad),
                "DrawbarPanel" => find(window, element => element is DrawbarPanel && element.ActualHeight > 80.0),
                "SamplerZoneMapView" => find(window, element => element is SamplerZoneMapView),
                "EqCurve" => find(window, element => element is EqCurveView),
                "RondoStage" => find(window, element => element is RondoStageView),
                "MotionHandle" => find(window, element => element.Name == "MotionHandle"),
                "MenuItem" => findMenuItem(focus.RackName),
                "Named" => find(window, element => element is System.Windows.Controls.Control control && (focus.Context is null || ReferenceEquals(element.DataContext, focus.Context))
                    && (((control as System.Windows.Controls.ContentControl)?.Content as string) == focus.RackName || System.Windows.Automation.AutomationProperties.GetName(element) == focus.RackName)),
                "Quelle" => find(window, element => ReferenceEquals(element.DataContext, focus.Context) && ModulationDrag.GetIsSource(element)),
                _ => find(window, element => ReferenceEquals(element.DataContext, focus.Context) && ModulationDrag.GetIsTarget(element))
                    ?? find(window, element => ReferenceEquals(element.DataContext, focus.Context)),
            };
            if (focus.Control == "Named" && focus.RackName.Length > 0)
            {
                _element?.BringIntoView();
                window.UpdateLayout();
            }

            if (_element is null && _misses++ < 40)
            {
                log($"NICHT GEFUNDEN {focus.Context?.GetType().Name} {focus.Control}");
            }
        }

        _focus = focus;
        if (_element is null)
        {
            return null;
        }

        if (focus.Control == "MotionDrag" && find(window, element => element.Name == "MotionHandle") is { } handle)
        {
            Point from = centerOf(window, handle, 0.5, 0.5);
            Point to = centerOf(window, _element, 0.5, 0.5);
            return new Point(from.X + ((to.X - from.X) * focus.Horizontal), from.Y + ((to.Y - from.Y) * focus.Horizontal) - (Math.Sin(focus.Horizontal * Math.PI) * 18.0));
        }

        if (focus.Control == "Knob")
        {
            return centerOf(window, _element, 0.5, 0.34);
        }

        if (focus.Control == "MenuItem")
        {
            Point corner = _element.PointToScreen(new Point(Math.Min(90.0, _element.ActualWidth * 0.5), _element.ActualHeight * 0.55));
            return window.PointFromScreen(corner);
        }

        if (_element is RackCanvas canvas)
        {
            return canvas.TransformToAncestor(window).Transform(canvas.FilmPoint(focus.RackModule, focus.RackName));
        }

        return centerOf(window, _element, focus.Horizontal, focus.Vertical);
    }

    // Kamerafahrt für den Schnitt: Stelle im Fenster als Anteil und Vergrößerung.
    private void report(Window window, double beat, FilmFocus? focus, Point? wanted)
    {
        double zoom = FilmPointer.Zoom;
        bool isMoved = zoom > 1.0 && focus is not null && !ReferenceEquals(focus.Context, _loggedFocus?.Context) || (focus?.RackName != _loggedFocus?.RackName && zoom > 1.0);
        if (zoom == _loggedZoom && !isMoved)
        {
            return;
        }

        Point center = wanted ?? new Point(window.ActualWidth / 2.0, window.ActualHeight / 2.0);
        if (zoom > 1.0 && wanted is null)
        {
            return;
        }

        _loggedZoom = zoom;
        _loggedFocus = focus;
        log(string.Create(CultureInfo.InvariantCulture, $"KAMERA|{beat:0.##}|{center.X / window.ActualWidth:0.###}|{center.Y / window.ActualHeight:0.###}|{zoom:0.##}"));
    }

    private static Point centerOf(Window window, FrameworkElement element, double horizontal, double vertical)
        => element.TransformToAncestor(window).Transform(new Point(element.ActualWidth * horizontal, element.ActualHeight * vertical));

    /// <summary>Öffnet oder schließt das Menü des gezeigten Knopfs.</summary>
    internal void UpdateMenu(Window window)
    {
        if (ReferenceEquals(FilmPointer.Menu, _menu))
        {
            return;
        }

        if (_openMenu is not null)
        {
            _openMenu.IsOpen = false;
            _openMenu = null;
        }

        _menu = FilmPointer.Menu;
        if (_menu is { } wanted)
        {
            FrameworkElement? button = find(window, element => element is System.Windows.Controls.Primitives.ButtonBase
                && (wanted.Context is null || ReferenceEquals(element.DataContext, wanted.Context))
                && (wanted.RackName.Length == 0 || ((element as System.Windows.Controls.ContentControl)?.Content as string) == wanted.RackName));
            if (button?.ContextMenu is { } menu)
            {
                menu.StaysOpen = true;
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                _openMenu = menu;
                log($"MENÜ {menu.Items.Count} Einträge, offen {menu.IsOpen}");
            }
            else
            {
                log("MENÜ nicht gefunden " + wanted.RackName);
            }
        }
    }

    private FilmFocus? _menu;
    private System.Windows.Controls.ContextMenu? _openMenu;

    private FrameworkElement? findMenuItem(string title)
    {
        if (_openMenu is null)
        {
            return null;
        }

        foreach (object entry in _openMenu.Items)
        {
            if (entry is global::AF.Mixer.ViewModels.Menus.MenuEntryViewModel { Title: var name } && name == title && _openMenu.ItemContainerGenerator.ContainerFromItem(entry) is System.Windows.Controls.MenuItem item)
            {
                item.Focus();
                return item;
            }
        }

        return null;
    }

    // Das größte sichtbare Element, das passt.
    private static FrameworkElement? find(DependencyObject root, Func<FrameworkElement, bool> isWanted)
    {
        FrameworkElement? best = null;
        visit(root);
        return best;

        void visit(DependencyObject node)
        {
            if (node is UIElement { IsVisible: false })
            {
                return;
            }

            if (node is FrameworkElement element && element.ActualWidth > 1.0 && isWanted(element))
            {
                if (best is null || element.ActualWidth * element.ActualHeight > best.ActualWidth * best.ActualHeight)
                {
                    best = element;
                }

                return;
            }

            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            {
                visit(VisualTreeHelper.GetChild(node, index));
            }
        }
    }
}
