using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Services;

/// <summary>
/// Darstellung, solange eine Modulationsquelle gezogen wird (Vorschlag D · Landeplätze): Alles im Editor-Fenster, was
/// die Quelle nicht annehmen kann, tritt auf 50 % zurück; jedes Ziel liegt auf einer violetten Fläche mit
/// gestricheltem Rand; unter dem Zeiger wird die Fläche kräftiger, der Ring zeigt die Startstärke und ein Schild sagt,
/// was das Loslassen anlegt („LFO 1 → Cutoff · +50 %“). Schon verbundene Regler bleiben vorn, ohne Fläche. Die
/// gezogene Quelle bleibt sichtbar (gestrichelt), am Zeiger hängt eine Kopie. Felder der Signalweg-Leiste und Gruppen
/// im Detailfeld mit Zielen bleiben vorn, zeigen die Zahl ihrer Ziele („3 Ziele“) und – solange sie nicht offen sind –
/// einen gestrichelten Rahmen; verweilt der Zeiger eine halbe Sekunde darüber, öffnen sie sich.
/// </summary>
/// <remarks>
/// Zurücktreten heißt: Deckkraft halbieren – als Animation, damit nichts im Baum dauerhaft geändert wird. Flächen mit
/// eigenem Hintergrund (Kästen, Felder) bleiben stehen, nur ihr Inhalt tritt zurück; so bleibt das Layout lesbar.
/// Ziele sind die Elemente mit <see cref="ModulationDrag.IsTargetProperty"/>; die Fläche ist ihr Hintergrund für die
/// Dauer des Ziehens. Alles andere (Schild, Ring-Vorschau, Kopie, Rahmen der Quelle) zeichnet eine Schicht über dem
/// Fenster. Keine Effekte, keine Größenänderung.
/// </remarks>
internal sealed class ModulationDragSession
{
    /// <summary>Deckkraft von allem, was die Quelle nicht annimmt (als Faktor auf die eigene Deckkraft).</summary>
    internal const double RecededOpacity = 0.5;

    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(120));
    private static readonly TimeSpan DwellTime = TimeSpan.FromMilliseconds(500);
    private static readonly Color FallbackModulation = Color.FromRgb(0x8E, 0x6C, 0xEF);

    private readonly FrameworkElement _root;
    private readonly FrameworkElement _sourceElement;
    private readonly IModulationDragSource _source;
    private readonly List<UIElement> _receded = [];
    private readonly Dictionary<FrameworkElement, TargetState> _targets = [];
    private readonly Dictionary<FrameworkElement, (IModulationDropGroup Group, int Count)> _groups = [];
    private readonly DispatcherTimer _dwell;
    private readonly HashSet<DependencyObject> _keep = [];
    private readonly object? _previousAllowDrop;
    private OverlayAdorner? _overlay;
    private FrameworkElement? _hovered;
    private FrameworkElement? _hoveredGroup;
    private Point? _pointer;
    private bool _isApplied;

    private ModulationDragSession(FrameworkElement root, FrameworkElement sourceElement, IModulationDragSource source)
    {
        _root = root;
        _sourceElement = sourceElement;
        _source = source;
        _previousAllowDrop = root.ReadLocalValue(UIElement.AllowDropProperty);
        _dwell = new DispatcherTimer(DispatcherPriority.Input) { Interval = DwellTime };
        _dwell.Tick += OnDwell;
    }

    /// <summary>Das laufende Ziehen (höchstens eines).</summary>
    internal static ModulationDragSession? Current { get; private set; }

    /// <summary>Die gezogene Quelle.</summary>
    internal IModulationDragSource Source => _source;

    /// <summary>
    /// Beginnt die Darstellung für eine Quelle im Fenster ihres Elements (Inhalt des Editor-Fensters); null, wenn das
    /// Element in keinem Fenster liegt.
    /// </summary>
    internal static ModulationDragSession? Begin(FrameworkElement sourceElement, IModulationDragSource source)
    {
        Current?.End();
        if (Window.GetWindow(sourceElement) is not { Content: FrameworkElement root })
        {
            return null;
        }

        ModulationDragSession session = new(root, sourceElement, source);
        Current = session;

        // Das ganze Fenster nimmt das Ziehen entgegen: so kommen Zeigerstellung und Verlassen an, und außerhalb der Ziele
        // zeigt der Zeiger „nicht ablegen“.
        root.AllowDrop = true;
        root.AddHandler(UIElement.DragOverEvent, new DragEventHandler(session.OnRootDragOver), true);
        root.AddHandler(UIElement.DragEnterEvent, new DragEventHandler(session.OnRootDragEnter), true);
        root.AddHandler(UIElement.DragLeaveEvent, new DragEventHandler(session.OnRootDragLeave), true);
        root.AddHandler(UIElement.DropEvent, new DragEventHandler(session.OnRootDrop), false);
        session.Apply();
        return session;
    }

    /// <summary>Beendet die Darstellung: alles sofort wie vorher.</summary>
    internal void End()
    {
        _dwell.Stop();
        Restore();
        _root.RemoveHandler(UIElement.DragOverEvent, new DragEventHandler(OnRootDragOver));
        _root.RemoveHandler(UIElement.DragEnterEvent, new DragEventHandler(OnRootDragEnter));
        _root.RemoveHandler(UIElement.DragLeaveEvent, new DragEventHandler(OnRootDragLeave));
        _root.RemoveHandler(UIElement.DropEvent, new DragEventHandler(OnRootDrop));
        if (_previousAllowDrop == DependencyProperty.UnsetValue)
        {
            _root.ClearValue(UIElement.AllowDropProperty);
        }
        else
        {
            _root.SetValue(UIElement.AllowDropProperty, _previousAllowDrop);
        }

        if (ReferenceEquals(Current, this))
        {
            Current = null;
        }
    }

    /// <summary>Neu aufbauen (der Inhalt hat sich geändert, z. B. ein anderes Modul im Detailfeld).</summary>
    internal void Refresh()
    {
        if (_isApplied)
        {
            Restore();
            Apply();
        }
    }

    /// <summary>Setzt den Zeiger ohne Mausereignis (Film): wie OnRootDragOver.</summary>
    internal void MoveFilmPointer(Point pointer, FrameworkElement target)
    {
        _pointer = pointer;
        Rect bounds = target.TransformToAncestor(_root).TransformBounds(new Rect(0.0, 0.0, target.ActualWidth, target.ActualHeight));
        FrameworkElement? hovered = bounds.Contains(pointer) ? target : null;
        if (!ReferenceEquals(hovered, _hovered))
        {
            if (_hovered is not null && _targets.TryGetValue(_hovered, out TargetState? previous))
            {
                previous.ApplyBackground(_hovered, this, isHovered: false);
            }

            _hovered = hovered;
            if (hovered is not null && _targets.TryGetValue(hovered, out TargetState? current))
            {
                current.ApplyBackground(hovered, this, isHovered: true);
            }
        }

        _overlay?.InvalidateVisual();
    }

    // ===== Zurücktreten und Landeflächen =====

    private void Apply()
    {
        if (_isApplied)
        {
            return;
        }

        _isApplied = true;
        Collect(_root);
        Visit(_root);
        if (AdornerLayer.GetAdornerLayer(_root) is { } layer)
        {
            _overlay = new OverlayAdorner(this, _root);
            layer.Add(_overlay);
        }
    }

    private void Restore()
    {
        if (!_isApplied)
        {
            return;
        }

        _isApplied = false;
        foreach (UIElement element in _receded)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
        }

        foreach ((FrameworkElement element, TargetState state) in _targets)
        {
            state.RestoreBackground(element);
        }

        if (_overlay is not null)
        {
            AdornerLayer.GetAdornerLayer(_root)?.Remove(_overlay);
            _overlay = null;
        }

        _receded.Clear();
        _targets.Clear();
        _groups.Clear();
        _keep.Clear();
        _hovered = null;
        _hoveredGroup = null;
    }

    // Ziele und die Quelle finden; ihre Vorfahren bleiben stehen (nur deren übriger Inhalt tritt zurück).
    private void Collect(DependencyObject node)
    {
        if (node is UIElement { IsVisible: false })
        {
            return;
        }

        if (node is FrameworkElement element)
        {
            if (ReferenceEquals(element, _sourceElement))
            {
                KeepAncestors(element);
                return;
            }

            if (ModulationDrag.GetIsTarget(element) && element.DataContext is IModulationDropTarget target
                && target.PreviewModulation(_source) is { } preview)
            {
                _targets[element] = new TargetState(preview);
                KeepAncestors(element);
                return;
            }

            // Gruppe mit Zielen: bleibt vorn (ihr Rahmen), ihr Inhalt wird weiter durchsucht.
            if (ModulationDrag.GetIsDropGroup(element) && element.DataContext is IModulationDropGroup group && group.CountDropTargets(_source) is > 0 and var count)
            {
                _groups[element] = (group, count);
                KeepAncestors(element);
            }
        }

        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            Collect(VisualTreeHelper.GetChild(node, index));
        }
    }

    private void KeepAncestors(DependencyObject node)
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(node); parent is not null && _keep.Add(parent); parent = VisualTreeHelper.GetParent(parent))
        {
            if (ReferenceEquals(parent, _root))
            {
                break;
            }
        }
    }

    private void Visit(DependencyObject node)
    {
        if (node is UIElement { IsVisible: false })
        {
            return;
        }

        if (node is FrameworkElement element)
        {
            if (ReferenceEquals(element, _sourceElement))
            {
                return;
            }

            if (_targets.TryGetValue(element, out TargetState? state))
            {
                state.ApplyBackground(element, this, isHovered: false);
                return;
            }
        }

        if (ReferenceEquals(node, _root) || _keep.Contains(node) || (node is FrameworkElement group && _groups.ContainsKey(group)) || HasSurface(node))
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            {
                Visit(VisualTreeHelper.GetChild(node, index));
            }

            return;
        }

        if (node is UIElement leaf)
        {
            Recede(leaf);
        }
    }

    // Kästen und Felder mit eigener Fläche bleiben stehen; zurück tritt nur, was darin liegt.
    private static bool HasSurface(DependencyObject node)
    {
        if (VisualTreeHelper.GetChildrenCount(node) == 0)
        {
            return false;
        }

        return node switch
        {
            Border border => IsVisibleBrush(border.Background) || (IsVisibleBrush(border.BorderBrush) && border.BorderThickness != default),
            Panel panel => IsVisibleBrush(panel.Background),
            _ => false,
        };
    }

    private static bool IsVisibleBrush(Brush? brush) => brush is not null && brush.Opacity > 0.0 && !(brush is SolidColorBrush { Color.A: 0 });

    private void Recede(UIElement element)
    {
        double to = element.Opacity * RecededOpacity;
        DoubleAnimation fade = new(to, AppearanceService.IsMotionReduced ? new Duration(TimeSpan.Zero) : FadeDuration);
        element.BeginAnimation(UIElement.OpacityProperty, fade);
        _receded.Add(element);
    }

    // ===== Zeiger =====

    private void OnRootDragOver(object sender, DragEventArgs eventArguments)
    {
        if (!eventArguments.Data.GetDataPresent(ModulationDrag.Format))
        {
            return;
        }

        if (!_isApplied)
        {
            Apply();
        }

        _pointer = eventArguments.GetPosition(_root);
        FrameworkElement? hovered = TargetAt(eventArguments.OriginalSource as DependencyObject);
        if (!ReferenceEquals(hovered, _hovered))
        {
            if (_hovered is not null && _targets.TryGetValue(_hovered, out TargetState? previous))
            {
                previous.ApplyBackground(_hovered, this, isHovered: false);
            }

            _hovered = hovered;
            if (hovered is not null && _targets.TryGetValue(hovered, out TargetState? current))
            {
                current.ApplyBackground(hovered, this, isHovered: true);
            }
        }

        // Außerhalb der Ziele: nicht ablegen (die Ziele haben das Ereignis schon behandelt).
        if (!eventArguments.Handled)
        {
            eventArguments.Effects = DragDropEffects.None;
            eventArguments.Handled = true;
        }

        // Über einer Gruppe (nicht über einem ihrer Ziele) verweilen öffnet sie.
        FrameworkElement? hoveredGroup = hovered is null ? GroupAt(eventArguments.OriginalSource as DependencyObject) : null;
        if (!ReferenceEquals(hoveredGroup, _hoveredGroup))
        {
            _hoveredGroup = hoveredGroup;
            _dwell.Stop();
            if (hoveredGroup is not null && !_groups[hoveredGroup].Group.IsDropGroupOpen)
            {
                _dwell.Start();
            }
        }

        _overlay?.InvalidateVisual();
    }

    private void OnDwell(object? sender, EventArgs eventArguments)
    {
        _dwell.Stop();
        if (_hoveredGroup is null || !_groups.TryGetValue(_hoveredGroup, out (IModulationDropGroup Group, int Count) entry) || entry.Group.IsDropGroupOpen)
        {
            return;
        }

        entry.Group.OpenDropGroup();

        // Das Detailfeld zeigt jetzt andere Regler: neu aufbauen, sobald sie da sind.
        _root.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Refresh));
    }

    private void OnRootDragEnter(object sender, DragEventArgs eventArguments)
    {
        if (eventArguments.Data.GetDataPresent(ModulationDrag.Format) && !_isApplied)
        {
            Apply();
        }
    }

    // Verlässt der Zeiger das Fenster, kommt alles sofort zurück; beim Wiederkommen tritt es wieder zurück.
    private void OnRootDragLeave(object sender, DragEventArgs eventArguments)
    {
        Point position = eventArguments.GetPosition(_root);
        if (position.X < 0.0 || position.Y < 0.0 || position.X >= _root.ActualWidth || position.Y >= _root.ActualHeight)
        {
            _pointer = null;
            _dwell.Stop();
            Restore();
        }
    }

    private void OnRootDrop(object sender, DragEventArgs eventArguments)
    {
        if (eventArguments.Data.GetDataPresent(ModulationDrag.Format))
        {
            eventArguments.Effects = DragDropEffects.None;
            eventArguments.Handled = true;
        }
    }

    private FrameworkElement? TargetAt(DependencyObject? node)
    {
        for (DependencyObject? current = node; current is not null && !ReferenceEquals(current, _root); current = ParentOf(current))
        {
            if (current is FrameworkElement element && _targets.ContainsKey(element))
            {
                return element;
            }
        }

        return null;
    }

    private FrameworkElement? GroupAt(DependencyObject? node)
    {
        for (DependencyObject? current = node; current is not null && !ReferenceEquals(current, _root); current = ParentOf(current))
        {
            if (current is FrameworkElement element && _groups.ContainsKey(element))
            {
                return element;
            }
        }

        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject node)
        => node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    // ===== Zeichnen über dem Fenster =====

    // Eine eingefrorene Kopie: die Pinsel des Themas selbst bleiben unberührt (Akzentfarbe, Themenwechsel).
    internal Brush ResourceBrush(string key, Color fallback)
    {
        Brush brush = (_root.TryFindResource(key) as Brush)?.CloneCurrentValue() ?? new SolidColorBrush(fallback);
        brush.Freeze();
        return brush;
    }

    private void Render(DrawingContext drawingContext, Visual overlay)
    {
        Brush modulation = ResourceBrush("Brush.Modulation", FallbackModulation);
        double pixelsPerDip = VisualTreeHelper.GetDpi(overlay).PixelsPerDip;

        // Gruppen mit Zielen: gestrichelter Rahmen (nicht bei der offenen; unter dem Zeiger durchgezogen) und Zähler.
        foreach ((FrameworkElement element, (IModulationDropGroup group, int count)) in _groups)
        {
            if (BoundsOf(element) is not { } bounds)
            {
                continue;
            }

            bool isHovered = ReferenceEquals(element, _hoveredGroup);
            if (!group.IsDropGroupOpen || isHovered)
            {
                DrawGroupFrame(drawingContext, bounds, modulation, isHovered);
            }

            DrawBadge(drawingContext, bounds, group.DropTargetsText(count), count, modulation, pixelsPerDip);
        }

        // Die gezogene Quelle: gestrichelt umrandet.
        if (BoundsOf(_sourceElement) is { } source)
        {
            Pen dashed = new(modulation, 1.5) { DashStyle = new DashStyle([3.0, 2.0], 0.0) };
            drawingContext.DrawRoundedRectangle(null, dashed, Inflate(source, 2.0), 4.0, 4.0);
        }

        // Unter dem Zeiger: Vorschau auf dem Ring und Schild.
        if (_hovered is not null && _targets.TryGetValue(_hovered, out TargetState? state) && BoundsOf(_hovered) is { } target)
        {
            if (state.Preview.CanDrop)
            {
                DrawRingPreview(drawingContext, _hovered, state.Preview.Travel, modulation);
            }

            DrawTip(drawingContext, target, state.Preview.Text, modulation, pixelsPerDip);
        }

        // Kopie der Quelle am Zeiger.
        if (_pointer is { } pointer)
        {
            DrawGhost(drawingContext, pointer, modulation, pixelsPerDip);
        }
    }

    private Rect? BoundsOf(FrameworkElement element)
    {
        if (!element.IsVisible || !_root.IsAncestorOf(element))
        {
            return null;
        }

        Point topLeft = element.TranslatePoint(new Point(0.0, 0.0), _root);
        return new Rect(topLeft, new Size(element.ActualWidth, element.ActualHeight));
    }

    private static Rect Inflate(Rect rect, double amount)
    {
        rect.Inflate(amount, amount);
        return rect;
    }

    // Rahmen über der Kante des Felds: erst in der Fläche des Kastens (deckt die graue Kante), dann violett.
    private void DrawGroupFrame(DrawingContext drawingContext, Rect bounds, Brush modulation, bool isHovered)
    {
        bool isTile = bounds.Height >= 40.0;
        double radius = isTile ? 10.0 : 6.0;
        if (isTile)
        {
            drawingContext.DrawRoundedRectangle(null, new Pen(ResourceBrush("Brush.Surface.Panel", Color.FromRgb(0x1B, 0x1E, 0x24)), 1.5), Inflate(bounds, -0.75), radius, radius);
        }

        Pen pen = new(modulation, isHovered ? 2.0 : 1.0);
        if (!isHovered)
        {
            pen.DashStyle = new DashStyle([4.0, 3.0], 0.0);
        }

        drawingContext.DrawRoundedRectangle(null, pen, isHovered ? Inflate(bounds, -1.0) : Inflate(bounds, -0.5), radius, radius);
    }

    // Zähler auf der oberen Kante, rechts: „3 Ziele“; an kleinen Gruppen-Knöpfen nur die Zahl.
    private void DrawBadge(DrawingContext drawingContext, Rect bounds, string text, int count, Brush modulation, double pixelsPerDip)
    {
        bool isCompact = bounds.Height < 40.0;
        FormattedText formatted = Text(isCompact ? count.ToString(CultureInfo.CurrentCulture) : text, 9.5, FontWeights.SemiBold, ResourceBrush("Brush.On.Color", Color.FromRgb(0x1D, 0x14, 0x04)), pixelsPerDip);
        const double height = 16.0;
        double width = Math.Max(height, formatted.Width + (isCompact ? 8.0 : 12.0));
        double x = bounds.Right - width - (isCompact ? -4.0 : 6.0);
        double y = Math.Max(0.0, bounds.Top - (height / 2.0) - 1.0);
        Rect box = new(x, y, width, height);
        drawingContext.DrawRoundedRectangle(modulation, null, box, height / 2.0, height / 2.0);
        drawingContext.DrawText(formatted, new Point(x + ((width - formatted.Width) / 2.0), y + ((height - formatted.Height) / 2.0)));
    }

    // Startstärke gestrichelt auf dem 270°-Weg des Reglers, wie der Modulationsring sie zeigen wird.
    private void DrawRingPreview(DrawingContext drawingContext, FrameworkElement target, double travel, Brush modulation)
    {
        if (FindDescendant<Controls.RotaryKnob>(target) is not { } knob || !knob.IsVisible || !_root.IsAncestorOf(knob)
            || knob.Maximum <= knob.Minimum || Math.Abs(travel) < 0.005)
        {
            return;
        }

        Point center = knob.TranslatePoint(new Point(knob.ActualWidth / 2.0, knob.ActualHeight / 2.0), _root);
        // Dort, wo der Modulationsring liegt: einige Pixel außerhalb des Reglers.
        double radius = (Math.Min(knob.ActualWidth, knob.ActualHeight) / 2.0) + 2.75;
        double from = Math.Clamp((knob.Value - knob.Minimum) / (knob.Maximum - knob.Minimum), 0.0, 1.0);
        double to = Math.Clamp(from + travel, 0.0, 1.0);
        if (Math.Abs(to - from) < 0.002)
        {
            return;
        }

        StreamGeometry arc = new();
        using (StreamGeometryContext context = arc.Open())
        {
            double first = Math.Min(from, to);
            double last = Math.Max(from, to);
            context.BeginFigure(PointAt(center, radius, first), false, false);
            context.ArcTo(PointAt(center, radius, last), new Size(radius, radius), 0.0, (last - first) * 270.0 > 180.0, SweepDirection.Clockwise, true, false);
        }

        arc.Freeze();
        Pen pen = new(modulation, 2.5) { DashStyle = new DashStyle([1.2, 0.8], 0.0), DashCap = PenLineCap.Flat };
        drawingContext.DrawGeometry(null, pen, arc);
        drawingContext.DrawEllipse(modulation, null, PointAt(center, radius, to), 2.6, 2.6);
    }

    private static Point PointAt(Point center, double radius, double position)
    {
        double angle = (-135.0 + (270.0 * position)) * Math.PI / 180.0;
        return new Point(center.X + (radius * Math.Sin(angle)), center.Y - (radius * Math.Cos(angle)));
    }

    // Schild über dem Ziel (unter ihm, wenn oben kein Platz ist): violette Fläche, weiße Schrift.
    private void DrawTip(DrawingContext drawingContext, Rect target, string text, Brush modulation, double pixelsPerDip)
    {
        FormattedText formatted = Text(text, 11.0, FontWeights.SemiBold, ResourceBrush("Brush.On.Color", Color.FromRgb(0x1D, 0x14, 0x04)), pixelsPerDip);
        double width = formatted.Width + 16.0;
        const double height = 22.0;
        double x = Math.Clamp(target.Left + ((target.Width - width) / 2.0), 2.0, Math.Max(2.0, _root.ActualWidth - width - 2.0));
        double y = target.Top - height - 4.0;
        if (y < 2.0)
        {
            y = target.Bottom + 4.0;
        }

        Rect box = new(x, y, width, height);
        drawingContext.DrawRoundedRectangle(ResourceBrush("Brush.Scrim", Color.FromArgb(0x60, 0, 0, 0)), null, new Rect(box.X, box.Y + 2.0, box.Width, box.Height), 3.0, 3.0);
        drawingContext.DrawRoundedRectangle(modulation, null, box, 3.0, 3.0);
        drawingContext.DrawText(formatted, new Point(x + 8.0, y + ((height - formatted.Height) / 2.0)));
    }

    // Kopie der Quelle rechts unter dem Zeiger: Griff und Name, violetter Rand.
    private void DrawGhost(DrawingContext drawingContext, Point pointer, Brush modulation, double pixelsPerDip)
    {
        Brush text = ResourceBrush("Brush.Modulation.Text", FallbackModulation);
        FormattedText formatted = Text("⠿  " + _source.Name, 12.0, FontWeights.Normal, text, pixelsPerDip);
        double width = formatted.Width + 16.0;
        const double height = 24.0;
        Rect box = new(pointer.X + 14.0, pointer.Y + 18.0, width, height);
        drawingContext.PushOpacity(0.94);
        drawingContext.DrawRoundedRectangle(ResourceBrush("Brush.Scrim", Color.FromArgb(0x60, 0, 0, 0)), null, new Rect(box.X, box.Y + 3.0, box.Width, box.Height), 3.0, 3.0);
        drawingContext.DrawRoundedRectangle(ResourceBrush("Brush.Surface.Raised", Color.FromRgb(0x25, 0x29, 0x31)), new Pen(modulation, 1.0), box, 3.0, 3.0);
        drawingContext.DrawText(formatted, new Point(box.X + 8.0, box.Y + ((height - formatted.Height) / 2.0)));
        drawingContext.Pop();
    }

    private FormattedText Text(string text, double size, FontWeight weight, Brush brush, double pixelsPerDip)
    {
        Typeface typeface = new(TextElement.GetFontFamily(_root), FontStyles.Normal, weight, FontStretches.Normal);
        return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, size, brush, pixelsPerDip);
    }

    private static T? FindDescendant<T>(DependencyObject node)
        where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(node, index);
            if (child is T found)
            {
                return found;
            }

            if (FindDescendant<T>(child) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }

    /// <summary>Ein Ziel während des Ziehens: Vorschau und sein Hintergrund vorher.</summary>
    private sealed class TargetState(ModulationDropPreview preview)
    {
        private object? _previousBackground;
        private object? _previousBorderBrush;
        private bool _hasBackground;

        internal ModulationDropPreview Preview { get; } = preview;

        // Fläche als Hintergrund: hinter dem Regler, abgerundet, mit gestricheltem (unter dem Zeiger: durchgezogenem) Rand.
        // Schon verbundene Ziele bekommen keine Fläche.
        internal void ApplyBackground(FrameworkElement element, ModulationDragSession session, bool isHovered)
        {
            DependencyProperty? property = BackgroundPropertyOf(element);
            if (property is null || !Preview.CanDrop || element.ActualWidth < 4.0 || element.ActualHeight < 4.0)
            {
                return;
            }

            if (!_hasBackground)
            {
                _previousBackground = element.ReadLocalValue(property);
                _previousBorderBrush = element is Border ? element.ReadLocalValue(Border.BorderBrushProperty) : null;
                _hasBackground = true;
            }

            // Ein Rahmen (AF Organ: Zugriegel-Gruppen) hat seine eigene Kante – sie wird violett, die Fläche kommt ohne Strich.
            bool hasOwnEdge = element is Border { BorderThickness.Left: > 0.0 };
            element.SetValue(property, Plate(element.ActualWidth, element.ActualHeight, session, isHovered, drawsEdge: !hasOwnEdge));
            if (hasOwnEdge)
            {
                element.SetValue(Border.BorderBrushProperty, session.ResourceBrush("Brush.Modulation", FallbackModulation));
            }
        }

        internal void RestoreBackground(FrameworkElement element)
        {
            if (!_hasBackground || BackgroundPropertyOf(element) is not { } property)
            {
                return;
            }

            Reset(element, property, _previousBackground);
            if (element is Border)
            {
                Reset(element, Border.BorderBrushProperty, _previousBorderBrush);
            }

            _hasBackground = false;
        }

        private static void Reset(FrameworkElement element, DependencyProperty property, object? previous)
        {
            if (previous is null || previous == DependencyProperty.UnsetValue)
            {
                element.ClearValue(property);
            }
            else
            {
                element.SetValue(property, previous);
            }
        }

        private static DependencyProperty? BackgroundPropertyOf(FrameworkElement element) => element switch
        {
            Panel => Panel.BackgroundProperty,
            Border => Border.BackgroundProperty,
            Control => Control.BackgroundProperty,
            _ => null,
        };

        private static DrawingBrush Plate(double width, double height, ModulationDragSession session, bool isHovered, bool drawsEdge)
        {
            Brush fill = session.ResourceBrush(isHovered ? "Brush.Modulation.Strong" : "Brush.Modulation.Soft",
                isHovered ? Color.FromArgb(0x4D, 0x8E, 0x6C, 0xEF) : Color.FromArgb(0x29, 0x8E, 0x6C, 0xEF));
            Brush edge = session.ResourceBrush("Brush.Modulation", FallbackModulation);
            double thickness = isHovered ? 2.0 : 1.0;
            Pen pen = new(edge, thickness);
            if (!isHovered)
            {
                pen.DashStyle = new DashStyle([3.0, 3.0], 0.0);
            }

            double radius = Math.Min(8.0, Math.Min(width, height) / 4.0);
            Rect rect = new(thickness / 2.0, thickness / 2.0, Math.Max(0.0, width - thickness), Math.Max(0.0, height - thickness));
            GeometryDrawing drawing = new(fill, drawsEdge ? pen : null, new RectangleGeometry(rect, radius, radius));
            DrawingBrush brush = new(drawing)
            {
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0.0, 0.0, width, height),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0.0, 0.0, width, height),
            };
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>Schicht über dem Fenster-Inhalt; nimmt keine Maus.</summary>
    private sealed class OverlayAdorner : Adorner
    {
        private readonly ModulationDragSession _session;

        internal OverlayAdorner(ModulationDragSession session, UIElement root)
            : base(root)
        {
            _session = session;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext drawingContext) => _session.Render(drawingContext, this);
    }
}
