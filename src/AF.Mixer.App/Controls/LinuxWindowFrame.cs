using Avalonia.Controls;
using Avalonia.Input;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Was Windows am Rahmen eines Fensters von selbst kann, unter Linux und macOS: an der Titelzeile ziehen, Doppelklick zum
/// Maximieren, am Rand die Größe ändern. Das eigentliche Ziehen übernimmt die Fensterverwaltung, samt Andocken am
/// Bildschirmrand.
/// </summary>
internal static class LinuxWindowFrame
{
    private const double GripSize = 6.0;
    private const double CornerSize = 14.0;
    private const double DragDistance = 4.0;

    /// <summary>Richtet ein Fenster ein.</summary>
    /// <param name="window">Fenster mit eigenem Rahmen.</param>
    /// <param name="titleBar">Seine Titelzeile.</param>
    /// <param name="hasGrips">False: Die Ränder gehören dem System (macOS).</param>
    public static void Attach(System.Windows.Window window, InputElement titleBar, bool hasGrips)
    {
        PointerPressedEventArgs? titlePress = null;
        StandardCursorType? shownCursor = null;

        titleBar.AddHandler(InputElement.PointerPressedEvent, (_, pressed) =>
        {
            titlePress = null;
            if (!pressed.GetCurrentPoint(window).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (pressed.ClickCount == 2 && window.CanMaximize)
            {
                window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                pressed.Handled = true;
            }
            else
            {
                titlePress = pressed;
            }
        });

        // Erst ab einer kleinen Strecke: Die Fensterverwaltung verschluckt sonst das Loslassen und damit den Doppelklick.
        window.AddHandler(InputElement.PointerMovedEvent, (_, moved) =>
        {
            if (titlePress is { } press)
            {
                if (!moved.GetCurrentPoint(window).Properties.IsLeftButtonPressed)
                {
                    titlePress = null;
                }
                else if (distance(press.GetPosition(window), moved.GetPosition(window)) > DragDistance)
                {
                    titlePress = null;
                    window.BeginMoveDrag(press);
                }

                return;
            }

            if (!hasGrips)
            {
                return;
            }

            StandardCursorType? wanted = gripAt(window, moved.GetPosition(window)) is { } edge ? cursorOf(edge) : null;
            if (wanted != shownCursor)
            {
                shownCursor = wanted;
                window.Cursor = wanted is { } cursorType ? new Cursor(cursorType) : null;
            }
        }, RoutingStrategies.Tunnel);

        window.AddHandler(InputElement.PointerPressedEvent, (_, pressed) =>
        {
            if (hasGrips && pressed.GetCurrentPoint(window).Properties.IsLeftButtonPressed && gripAt(window, pressed.GetPosition(window)) is { } edge)
            {
                window.BeginResizeDrag(edge, pressed);
                pressed.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.PointerReleasedEvent, (_, _) => titlePress = null, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static double distance(Point first, Point second) => Math.Max(Math.Abs(first.X - second.X), Math.Abs(first.Y - second.Y));

    // Rand oder Ecke unter dem Zeiger; null im Inneren und bei fester Größe.
    private static WindowEdge? gripAt(System.Windows.Window window, Point position)
    {
        if (!window.CanResize || window.WindowState != WindowState.Normal)
        {
            return null;
        }

        double right = window.ClientSize.Width - position.X;
        double bottom = window.ClientSize.Height - position.Y;
        if (position.X >= GripSize && position.Y >= GripSize && right > GripSize && bottom > GripSize)
        {
            return null;
        }

        bool isLeft = position.X < CornerSize;
        bool isRight = right <= CornerSize;
        bool isTop = position.Y < CornerSize;
        bool isBottom = bottom <= CornerSize;
        return (isLeft, isRight, isTop, isBottom) switch
        {
            (true, _, true, _) => WindowEdge.NorthWest,
            (true, _, _, true) => WindowEdge.SouthWest,
            (_, true, true, _) => WindowEdge.NorthEast,
            (_, true, _, true) => WindowEdge.SouthEast,
            (true, _, _, _) => WindowEdge.West,
            (_, true, _, _) => WindowEdge.East,
            (_, _, true, _) => WindowEdge.North,
            _ => WindowEdge.South,
        };
    }

    private static StandardCursorType cursorOf(WindowEdge edge) => edge switch
    {
        WindowEdge.North => StandardCursorType.TopSide,
        WindowEdge.South => StandardCursorType.BottomSide,
        WindowEdge.West => StandardCursorType.LeftSide,
        WindowEdge.East => StandardCursorType.RightSide,
        WindowEdge.NorthWest => StandardCursorType.TopLeftCorner,
        WindowEdge.NorthEast => StandardCursorType.TopRightCorner,
        WindowEdge.SouthWest => StandardCursorType.BottomLeftCorner,
        _ => StandardCursorType.BottomRightCorner,
    };
}
