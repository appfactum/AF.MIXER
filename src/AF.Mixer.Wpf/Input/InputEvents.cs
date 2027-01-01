using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Windows;
using System.Windows.Input;

namespace AF.Mixer.Wpf;

/// <summary>Behandelt die Änderung der Sichtbarkeit.</summary>
public delegate void VisibilityChangedHandler(object sender, VisibilityChangedEventArgs eventArguments);

/// <summary>Neue Sichtbarkeit eines Elements (samt seiner übergeordneten Elemente).</summary>
public sealed class VisibilityChangedEventArgs(bool isVisible) : EventArgs
{
    /// <summary>True, wenn das Element jetzt zu sehen ist.</summary>
    public object NewValue { get; } = isVisible;

    /// <summary>Vorheriger Zustand.</summary>
    public object OldValue { get; } = !isVisible;
}

/// <summary>Behandelt ein Tastenereignis.</summary>
public delegate void WpfKeyEventHandler(object sender, KeyEventArgs eventArguments);

/// <summary>
/// Maus-, Tasten- und Sichtbarkeitsereignisse von WPF für beliebige Elemente von Avalonia. In XAML als
/// <c>wpf:InputEvents.MouseLeftButtonDown="…"</c>, im Quelltext als Erweiterungsmethode.
/// </summary>
public static class InputEvents
{
    private const RoutingStrategies Preview = RoutingStrategies.Tunnel;
    private const RoutingStrategies Bubble = RoutingStrategies.Bubble;

    /// <summary>Druck einer beliebigen Maustaste, von außen nach innen.</summary>
    public static void AddPreviewMouseDownHandler(this Interactive element, MouseButtonEventHandler handler) => addPressed(element, handler, Preview, MouseButton.None);

    /// <summary>Druck der linken Taste, von außen nach innen.</summary>
    public static void AddPreviewMouseLeftButtonDownHandler(this Interactive element, MouseButtonEventHandler handler) => addPressed(element, handler, Preview, MouseButton.Left);

    /// <summary>Druck der linken Taste.</summary>
    public static void AddMouseLeftButtonDownHandler(this Interactive element, MouseButtonEventHandler handler) => addPressed(element, handler, Bubble, MouseButton.Left);

    /// <summary>Druck einer beliebigen Maustaste.</summary>
    public static void AddMouseDownHandler(this Interactive element, MouseButtonEventHandler handler) => addPressed(element, handler, Bubble, MouseButton.None);

    /// <summary>Loslassen der linken Taste, von außen nach innen.</summary>
    public static void AddPreviewMouseLeftButtonUpHandler(this Interactive element, MouseButtonEventHandler handler) => addReleased(element, handler, Preview, MouseButton.Left);

    /// <summary>Loslassen der linken Taste.</summary>
    public static void AddMouseLeftButtonUpHandler(this Interactive element, MouseButtonEventHandler handler) => addReleased(element, handler, Bubble, MouseButton.Left);

    /// <summary>Loslassen der rechten Taste.</summary>
    public static void AddMouseRightButtonUpHandler(this Interactive element, MouseButtonEventHandler handler) => addReleased(element, handler, Bubble, MouseButton.Right);

    /// <summary>Mausbewegung, von außen nach innen.</summary>
    public static void AddPreviewMouseMoveHandler(this Interactive element, MouseEventHandler handler)
        => element.AddHandler(InputElement.PointerMovedEvent, (sender, moved) => handler(sender!, new MouseEventArgs(moved)), Preview);

    /// <summary>Mausbewegung.</summary>
    public static void AddMouseMoveHandler(this Interactive element, MouseEventHandler handler)
        => element.AddHandler(InputElement.PointerMovedEvent, (sender, moved) => handler(sender!, new MouseEventArgs(moved)), Bubble);

    /// <summary>Der Zeiger kommt auf das Element.</summary>
    public static void AddMouseEnterHandler(this Interactive element, MouseEventHandler handler)
        => element.AddHandler(InputElement.PointerEnteredEvent, (sender, entered) => handler(sender!, new MouseEventArgs(entered)), RoutingStrategies.Direct);

    /// <summary>Der Zeiger verlässt das Element.</summary>
    public static void AddMouseLeaveHandler(this Interactive element, MouseEventHandler handler)
        => element.AddHandler(InputElement.PointerExitedEvent, (sender, exited) => handler(sender!, new MouseEventArgs(exited)), RoutingStrategies.Direct);

    /// <summary>Mausrad, von außen nach innen.</summary>
    public static void AddPreviewMouseWheelHandler(this Interactive element, MouseWheelEventHandler handler)
        => element.AddHandler(InputElement.PointerWheelChangedEvent, (sender, wheel) => handler(sender!, new MouseWheelEventArgs(wheel)), Preview);

    /// <summary>Mausrad.</summary>
    public static void AddMouseWheelHandler(this Interactive element, MouseWheelEventHandler handler)
        => element.AddHandler(InputElement.PointerWheelChangedEvent, (sender, wheel) => handler(sender!, new MouseWheelEventArgs(wheel)), Bubble);

    /// <summary>Doppelklick.</summary>
    public static void AddMouseDoubleClickHandler(this Interactive element, MouseButtonEventHandler handler)
        => element.AddHandler(
            InputElement.PointerPressedEvent,
            (sender, pressed) =>
            {
                if (pressed.ClickCount == 2)
                {
                    handler(sender!, MouseButtonEventArgs.FromPressed(pressed));
                }
            },
            Bubble,
            handledEventsToo: true);

    /// <summary>Das Element hält die Maus nicht mehr fest.</summary>
    public static void AddLostMouseCaptureHandler(this Interactive element, EventHandler<RoutedEventArgs> handler)
        => element.AddHandler(InputElement.PointerCaptureLostEvent, (sender, lost) => handler(sender, lost), RoutingStrategies.Direct | Bubble);

    /// <summary>Taste gedrückt, von außen nach innen.</summary>
    public static void AddPreviewKeyDownHandler(this Interactive element, WpfKeyEventHandler handler)
        => element.AddHandler(InputElement.KeyDownEvent, (sender, key) => handler(sender!, key), Preview);

    /// <summary>Taste losgelassen, von außen nach innen.</summary>
    public static void AddPreviewKeyUpHandler(this Interactive element, WpfKeyEventHandler handler)
        => element.AddHandler(InputElement.KeyUpEvent, (sender, key) => handler(sender!, key), Preview);

    /// <summary>Das Element oder eines darin erhält den Tastaturfokus.</summary>
    public static void AddGotKeyboardFocusHandler(this Interactive element, EventHandler<RoutedEventArgs> handler)
        => element.AddHandler(InputElement.GotFocusEvent, (sender, focus) => handler(sender, focus), Bubble);

    /// <summary>Das Element oder eines darin verliert den Tastaturfokus.</summary>
    public static void AddLostKeyboardFocusHandler(this Interactive element, EventHandler<RoutedEventArgs> handler)
        => element.AddHandler(InputElement.LostFocusEvent, (sender, focus) => handler(sender, focus), Bubble);

    /// <summary>Gezogenes kommt auf das Element, von außen nach innen.</summary>
    public static void AddPreviewDragEnterHandler(this Interactive element, EventHandler<DragEventArgs> handler)
        => element.AddHandler(DragDrop.DragEnterEvent, handler, Preview | Bubble);

    /// <summary>Gezogenes verlässt das Element, von außen nach innen.</summary>
    public static void AddPreviewDragLeaveHandler(this Interactive element, EventHandler<DragEventArgs> handler)
        => element.AddHandler(DragDrop.DragLeaveEvent, handler, Preview | Bubble);

    /// <summary>Ein Schalter wurde eingeschaltet.</summary>
    public static void AddCheckedHandler(this ToggleButton element, EventHandler<RoutedEventArgs> handler)
        => element.IsCheckedChanged += (sender, changed) =>
        {
            if (element.IsChecked == true)
            {
                handler(sender, changed);
            }
        };

    /// <summary>Ein Schalter wurde ausgeschaltet.</summary>
    public static void AddUncheckedHandler(this ToggleButton element, EventHandler<RoutedEventArgs> handler)
        => element.IsCheckedChanged += (sender, changed) =>
        {
            if (element.IsChecked == false)
            {
                handler(sender, changed);
            }
        };

    /// <summary>Ein Kontextmenü soll sich öffnen.</summary>
    public static void AddContextMenuOpeningHandler(this Interactive element, EventHandler<ContextRequestedEventArgs> handler)
        => element.AddHandler(InputElement.ContextRequestedEvent, handler, Preview);

    /// <summary>Der Datenkontext hat sich geändert; meldet auch den vorherigen.</summary>
    public static void AddDataContextChangedHandler(this StyledElement element, EventHandler<AvaloniaPropertyChangedEventArgs> handler)
        => element.PropertyChanged += (sender, change) =>
        {
            if (change.Property == StyledElement.DataContextProperty)
            {
                handler(sender, change);
            }
        };

    /// <summary>Das Element wird samt seiner übergeordneten Elemente sichtbar oder unsichtbar.</summary>
    public static void AddIsVisibleChangedHandler(this Visual element, VisibilityChangedHandler handler)
    {
        bool wasVisible = element.IsVisibleInTree;
        void Report()
        {
            bool isVisible = element.IsVisibleInTree;
            if (isVisible != wasVisible)
            {
                wasVisible = isVisible;
                handler(element, new VisibilityChangedEventArgs(isVisible));
            }
        }

        AddEffectiveVisibilityChanged(element, (_, _) => Report());
        element.AttachedToVisualTree += (_, _) => Report();
        element.DetachedFromVisualTree += (_, _) => Report();
    }

    private static void addPressed(Interactive element, MouseButtonEventHandler handler, RoutingStrategies routes, MouseButton button)
        => element.AddHandler(
            InputElement.PointerPressedEvent,
            (sender, pressed) =>
            {
                MouseButtonEventArgs mouseArguments = MouseButtonEventArgs.FromPressed(pressed);
                if (button == MouseButton.None || mouseArguments.ChangedButton == button)
                {
                    handler(sender!, mouseArguments);
                }
            },
            routes);

    private static void addReleased(Interactive element, MouseButtonEventHandler handler, RoutingStrategies routes, MouseButton button)
        => element.AddHandler(
            InputElement.PointerReleasedEvent,
            (sender, released) =>
            {
                MouseButtonEventArgs mouseArguments = MouseButtonEventArgs.FromReleased(released);
                if (mouseArguments.ChangedButton == button)
                {
                    handler(sender!, mouseArguments);
                }
            },
            routes);

    // Avalonia meldet die Sichtbarkeit samt übergeordneter Elemente nur intern.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "add_IsEffectivelyVisibleChanged")]
    private static extern void AddEffectiveVisibilityChanged(Visual visual, EventHandler? handler);
}
