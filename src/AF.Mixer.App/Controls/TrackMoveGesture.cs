using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Spuren mit der Maus umordnen – die gemeinsame Geste für Arrangement (Zeilen untereinander) und Mixer (Kanalzüge
/// nebeneinander). Ein Zug beginnt auf einer freien Stelle des Spurkopfs bzw. Kanalzugs (nicht auf Knöpfen, Reglern
/// oder Textfeldern) und erst nach ein paar Pixeln, damit ein Klick ein Klick bleibt. Während des Ziehens folgt ein
/// Schild mit Farbe und Namen der Spur dem Mauszeiger, die Liste rollt am Rand mit, und das ViewModel setzt die
/// Marken an der Ablagestelle. Esc oder Loslassen an einer Stelle ohne Marke bricht ab.
/// </summary>
internal sealed class TrackMoveGesture
{
    private readonly FrameworkElement _owner;
    private readonly Func<MainViewModel?> _main;
    private readonly Func<ItemsControl?> _rows;
    private readonly Func<ScrollViewer?> _scroller;
    private readonly bool _isVertical;
    private readonly bool _adoptRouting;
    private Point? _pressedAt;
    private TrackViewModel? _pressedTrack;
    private UIElement? _captured;
    private Popup? _ghost;
    private TextBlock? _ghostName;
    private TextBlock? _ghostHint;
    private Border? _ghostColor;
    private bool _isDragging;
    private bool _isOverBrowser;

    /// <summary>Richtet die Geste für eine Ansicht ein.</summary>
    /// <param name="owner">Die Ansicht (Bezug für Mauskoordinaten und Ressourcen).</param>
    /// <param name="main">Liefert das Hauptfenster-ViewModel.</param>
    /// <param name="rows">Liefert die Liste der Zeilen bzw. Kanalzüge.</param>
    /// <param name="scroller">Liefert den Rollbereich um die Liste (rollt am Rand mit).</param>
    /// <param name="isVertical">Zeilen untereinander (Arrangement) statt nebeneinander (Mixer).</param>
    /// <param name="adoptRouting">Die Spur übernimmt den Ausgang der Stelle, an die sie fällt (Arrangement).</param>
    public TrackMoveGesture(FrameworkElement owner, Func<MainViewModel?> main, Func<ItemsControl?> rows, Func<ScrollViewer?> scroller, bool isVertical, bool adoptRouting)
    {
        _owner = owner;
        _main = main;
        _rows = rows;
        _scroller = scroller;
        _isVertical = isVertical;
        _adoptRouting = adoptRouting;
    }

    /// <summary>Maustaste gedrückt auf einem Spurkopf bzw. Kanalzug: merkt sich die Stelle (noch kein Zug).</summary>
    public void Press(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = null;
        _pressedTrack = null;
        if (sender is FrameworkElement { DataContext: TrackViewModel track } element && e.ClickCount == 1 && !StartsOnControl(e.OriginalSource as DependencyObject, element))
        {
            _pressedAt = e.GetPosition(_owner);
            _pressedTrack = track;
        }
    }

    /// <summary>Maus bewegt: beginnt nach ein paar Pixeln den Zug und führt ihn fort.</summary>
    public void Move(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            if (_isDragging)
            {
                Finish(commit: false);
            }

            _pressedAt = null;
            return;
        }

        Point position = e.GetPosition(_owner);
        if (!_isDragging)
        {
            if (_pressedAt is not Point start || _pressedTrack is null || _main() is not { } main || sender is not UIElement element)
            {
                return;
            }

            Vector distance = position - start;
            if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance + 2 && Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance + 2)
            {
                return;
            }

            _isDragging = true;
            _captured = element;
            main.BeginTrackMove(_pressedTrack);
            element.CaptureMouse();
            ShowGhost(_pressedTrack);
        }

        if (Keyboard.IsKeyDown(Key.Escape))
        {
            Finish(commit: false);
            return;
        }

        Track(position);
        e.Handled = true;
    }

    /// <summary>Maustaste losgelassen: legt die Spur an der markierten Stelle ab.</summary>
    public void Release(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = null;
        if (_isDragging)
        {
            Finish(commit: true);
            e.Handled = true;
        }
    }

    /// <summary>Mausfang verloren (Fenster gewechselt …): bricht ab.</summary>
    public void LostCapture()
    {
        if (_isDragging)
        {
            Finish(commit: false, releaseCapture: false);
        }
    }

    // Knöpfe, Regler und Textfelder behalten ihre eigene Mausbedienung.
    private static bool StartsOnControl(DependencyObject? source, DependencyObject boundary)
    {
        for (DependencyObject? current = source; current is not null && !ReferenceEquals(current, boundary); current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (current is ButtonBase or TextBoxBase or RangeBase or Thumb or RotaryKnob or MeterBridge or ComboBox)
            {
                return true;
            }
        }

        return false;
    }

    private void Track(Point position)
    {
        if (_main() is not { } main || _rows() is not { } rows)
        {
            return;
        }

        AutoScroll(position);
        Point inRows = _owner.TranslatePoint(position, rows);
        double along = _isVertical ? inRows.Y : inRows.X;
        object? targetRow = null;
        TrackDropPlacement placement = TrackDropPlacement.After;
        double lastEnd = 0.0;
        bool found = false;
        foreach (object item in rows.Items)
        {
            if (rows.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement container || !container.IsVisible)
            {
                continue;
            }

            Point origin = container.TranslatePoint(default, rows);
            double start = _isVertical ? origin.Y : origin.X;
            double size = _isVertical ? container.ActualHeight : container.ActualWidth;
            lastEnd = start + size;
            if (found || along >= lastEnd)
            {
                continue;
            }

            // Erste Zeile, deren Ende hinter dem Zeiger liegt (auch wenn er über der ersten Zeile steht).
            found = true;
            double fraction = size <= 0.0 ? 0.0 : Math.Clamp((along - start) / size, 0.0, 1.0);
            targetRow = item;
            placement = item is ArrangementBusRowViewModel busRow
                ? fraction < 0.3 ? TrackDropPlacement.Before : fraction > 0.7 && !busRow.IsExpanded ? TrackDropPlacement.After : TrackDropPlacement.Into
                : fraction < 0.5 ? TrackDropPlacement.Before : TrackDropPlacement.After;
        }

        // Über dem Browser (Reiter „Klänge“): Der Klang der Spur lässt sich dort speichern – die Spur bleibt, wo sie ist.
        if (_pressedTrack is { } carried && BrowserUnderMouse() is { } browser && browser.UpdateTrackDropHover(carried))
        {
            main.UpdateTrackMove(carried, TrackDropPlacement.None, _adoptRouting);
            _isOverBrowser = true;
            Mouse.OverrideCursor = Cursors.Hand;
            MoveGhost(position, string.Empty);
            return;
        }

        if (_isOverBrowser)
        {
            _isOverBrowser = false;
            main.Browser.ClearDropHint();
        }

        // Hinter der letzten Zeile: ans Ende der Liste.
        bool isValid = found ? main.UpdateTrackMove(targetRow, placement, _adoptRouting) : main.UpdateTrackMove(null, TrackDropPlacement.After, _adoptRouting);
        Mouse.OverrideCursor = isValid ? (_isVertical ? Cursors.SizeNS : Cursors.SizeWE) : Cursors.No;
        MoveGhost(position, main.TrackMoveHint);
    }

    // Nahe am Rand rollt die Liste in diese Richtung.
    private void AutoScroll(Point position)
    {
        if (_scroller() is not { } scroller)
        {
            return;
        }

        Point inScroller = _owner.TranslatePoint(position, scroller);
        const double edge = 28.0;
        const double step = 14.0;
        if (_isVertical)
        {
            if (inScroller.Y < edge)
            {
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset - step);
            }
            else if (inScroller.Y > scroller.ActualHeight - edge)
            {
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset + step);
            }
        }
        else if (inScroller.X < edge)
        {
            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - step);
        }
        else if (inScroller.X > scroller.ActualWidth - edge)
        {
            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset + step);
        }
    }

    private BrowserViewModel? BrowserUnderMouse()
    {
        Window? window = Window.GetWindow(_owner);
        return window is null ? null : Services.BrowserDropZone.Find(window, Mouse.GetPosition(window))?.Browser;
    }

    private void Finish(bool commit, bool releaseCapture = true)
    {
        // Über dem Browser losgelassen: Klang speichern statt die Spur zu verschieben.
        TrackViewModel? carried = _pressedTrack;
        bool dropsOnBrowser = commit && _isDragging && _isOverBrowser && carried is not null;
        _isOverBrowser = false;
        _main()?.Browser.ClearDropHint();
        if (dropsOnBrowser)
        {
            commit = false;
        }

        _isDragging = false;
        _pressedAt = null;
        _pressedTrack = null;
        Mouse.OverrideCursor = null;
        if (_ghost is not null)
        {
            _ghost.IsOpen = false;
        }

        UIElement? captured = _captured;
        _captured = null;
        if (releaseCapture && captured is { IsMouseCaptured: true })
        {
            captured.ReleaseMouseCapture();
        }

        _main()?.EndTrackMove(commit);
        if (dropsOnBrowser && _main() is { } main)
        {
            main.Browser.DropTrack(carried!);
        }
    }

    // Schild am Mauszeiger: Farbstreifen, Name der Spur, darunter – wenn sich der Ausgang ändert – das neue Ziel.
    private void ShowGhost(TrackViewModel track)
    {
        if (_ghost is null)
        {
            _ghostColor = new Border { Width = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 8, 0) };
            _ghostName = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 180 };
            _ghostHint = new TextBlock { FontSize = 11, Margin = new Thickness(0, 1, 0, 0) };
            _ghostName.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text.Primary");
            _ghostHint.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent.Text");
            StackPanel texts = new() { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(_ghostName);
            texts.Children.Add(_ghostHint);
            DockPanel content = new();
            DockPanel.SetDock(_ghostColor, Dock.Left);
            content.Children.Add(_ghostColor);
            content.Children.Add(texts);
            Plate plate = new() { Padding = new Thickness(8, 6, 12, 6), CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Margin = new Thickness(8), Child = content, Opacity = 0.96 };
            plate.SetResourceReference(Border.BackgroundProperty, "Brush.Depth.Card");
            plate.SetResourceReference(Border.BorderBrushProperty, "Brush.Accent");
            plate.SetResourceReference(Plate.ShadowBrushProperty, "Brush.Depth.Shadow");
            Plate.SetShadowDepth(plate, 6.0);
            _ghost = new Popup { PlacementTarget = _owner, Placement = PlacementMode.Relative, AllowsTransparency = true, IsHitTestVisible = false, Child = plate };
        }

        _ghostName!.Text = track.Name;
        _ghostColor!.Background = _owner.TryFindResource(track.ColorResourceKey) as Brush ?? Brushes.Gray;
        _ghost.IsOpen = true;
    }

    private void MoveGhost(Point position, string hint)
    {
        if (_ghost is null || _ghostHint is null)
        {
            return;
        }

        _ghostHint.Text = hint;
        _ghostHint.Visibility = string.IsNullOrEmpty(hint) ? Visibility.Collapsed : Visibility.Visible;
        _ghost.HorizontalOffset = position.X + 6.0;
        _ghost.VerticalOffset = position.Y + 4.0;
    }
}
