using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace System.Windows.Input;

/// <summary>
/// Zustand von Maus und Tastatur, wie ihn WPF jederzeit liefert. Avalonia kennt ihn nur innerhalb von Ereignissen;
/// deshalb hört diese Klasse an jedem Fenster mit. Unter Windows kommen Zeiger und Umschalttasten direkt vom System.
/// </summary>
public static partial class Mouse
{
    private static readonly HashSet<Key> s_pressedKeys = [];
    private static PointerEventArgs? s_lastPointerArguments;
    private static TopLevel? s_lastTopLevel;
    private static Point s_lastPosition;
    private static KeyModifiers s_trackedModifiers;
    private static bool s_isInitialized;

    /// <summary>Element, das die Maus mit <c>CaptureMouse</c> festhält.</summary>
    public static Control? Captured { get; internal set; }

    /// <summary>Letzter Tastendruck; Avalonia verlangt ihn für das Ziehen und Ablegen.</summary>
    internal static PointerPressedEventArgs? LastPressed { get; private set; }

    /// <summary>Zeiger der letzten Mausbewegung.</summary>
    internal static IPointer? LastPointer => s_lastPointerArguments?.Pointer;

    /// <summary>Mitgehörte Umschalttasten.</summary>
    internal static KeyModifiers TrackedModifiers => s_trackedModifiers;

    /// <summary>Element unter dem Zeiger.</summary>
    public static object? DirectlyOver => s_lastTopLevel is { IsPointerOver: true } topLevel ? topLevel.InputHitTest(GetPosition(topLevel), enabledElementsOnly: false) : null;

    /// <summary>Linke Maustaste.</summary>
    public static MouseButtonState LeftButton => stateOf(0x01, s_lastPointerArguments?.Properties.IsLeftButtonPressed);

    /// <summary>Rechte Maustaste.</summary>
    public static MouseButtonState RightButton => stateOf(0x02, s_lastPointerArguments?.Properties.IsRightButtonPressed);

    /// <summary>Mittlere Maustaste.</summary>
    public static MouseButtonState MiddleButton => stateOf(0x04, s_lastPointerArguments?.Properties.IsMiddleButtonPressed);

    /// <summary>Mauszeiger, der über allen Fenstern gilt (null = keiner).</summary>
    public static Cursor? OverrideCursor
    {
        get;
        set
        {
            field = value;
            foreach (Window window in WindowExtensions.OpenWindows)
            {
                window.SetCurrentValue(InputElement.CursorProperty, value);
            }
        }
    }

    /// <summary>Meldet das Mithören an (einmal beim Programmstart).</summary>
    public static void Initialize()
    {
        if (s_isInitialized)
        {
            return;
        }

        s_isInitialized = true;
        const RoutingStrategies First = RoutingStrategies.Tunnel;
        InputElement.PointerMovedEvent.AddClassHandler<TopLevel>((topLevel, moved) => track(topLevel, moved), First, handledEventsToo: true);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((topLevel, pressed) => trackPressed(topLevel, pressed), First, handledEventsToo: true);
        InputElement.PointerReleasedEvent.AddClassHandler<TopLevel>((topLevel, released) => track(topLevel, released), First, handledEventsToo: true);
        InputElement.PointerWheelChangedEvent.AddClassHandler<TopLevel>((topLevel, wheel) => track(topLevel, wheel), First, handledEventsToo: true);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((_, pressed) => releaseImplicitCapture(pressed), RoutingStrategies.Bubble, handledEventsToo: true);
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, key) => trackKey(key, isDown: true), First, handledEventsToo: true);
        InputElement.KeyUpEvent.AddClassHandler<TopLevel>((_, key) => trackKey(key, isDown: false), First, handledEventsToo: true);
        DragDrop.DragOverEvent.AddClassHandler<TopLevel>((topLevel, drag) => trackDrag(topLevel, drag), First, handledEventsToo: true);
    }

    /// <summary>Position des Zeigers gegenüber einem Element.</summary>
    public static Point GetPosition(object? relativeTo)
    {
        if (relativeTo is not Visual visual || TopLevel.GetTopLevel(visual) is not { } topLevel)
        {
            return s_lastPosition;
        }

        if (OperatingSystem.IsWindows() && topLevel.TryGetPlatformHandle() is { Handle: not 0 } && GetCursorPos(out ScreenPoint cursor))
        {
            return visual.PointToClient(new PixelPoint(cursor.X, cursor.Y));
        }

        if (ReferenceEquals(topLevel, s_lastTopLevel) || s_lastTopLevel is null)
        {
            return topLevel.TranslatePoint(s_lastPosition, visual) ?? s_lastPosition;
        }

        return visual.PointToClient(s_lastTopLevel.PointToScreen(s_lastPosition));
    }

    /// <summary>Hält die Maus mit einem Element fest oder gibt sie frei (null).</summary>
    public static bool Capture(Control? element)
    {
        if (element is null)
        {
            Captured?.ReleaseMouseCapture();
            return true;
        }

        return element.CaptureMouse();
    }

    /// <summary>True, wenn die Taste gerade gedrückt ist.</summary>
    internal static bool IsKeyPressed(Key key) => s_pressedKeys.Contains(key);

    private static void track(TopLevel topLevel, PointerEventArgs pointerArguments)
    {
        s_lastPointerArguments = pointerArguments;
        s_lastTopLevel = topLevel;
        s_lastPosition = pointerArguments.GetPosition(topLevel);
        s_trackedModifiers = Keyboard.Normalize(pointerArguments.KeyModifiers);
    }

    private static void trackPressed(TopLevel topLevel, PointerPressedEventArgs pressed)
    {
        LastPressed = pressed;
        track(topLevel, pressed);
    }

    private static void trackDrag(TopLevel topLevel, DragEventArgs drag)
    {
        s_lastTopLevel = topLevel;
        s_lastPosition = drag.GetPosition(topLevel);
        s_trackedModifiers = Keyboard.Normalize(drag.KeyModifiers);
    }

    private static void trackKey(KeyEventArgs key, bool isDown)
    {
        s_trackedModifiers = Keyboard.Normalize(key.KeyModifiers);
        if (isDown)
        {
            KeyArgumentExtensions.LastKeyWasRepeat = !s_pressedKeys.Add(key.Key);
        }
        else
        {
            s_pressedKeys.Remove(key.Key);
            if (OperatingSystem.IsMacOS() && key.Key is Key.LWin or Key.RWin)
            {
                // Solange die Befehlstaste gedrückt ist, meldet macOS das Loslassen anderer Tasten nicht.
                s_pressedKeys.Clear();
            }
        }
    }

    // Avalonia hält die Maus nach jedem Druck beim getroffenen Element fest, WPF nicht. Für eigene Steuerelemente, die
    // nicht ausdrücklich festhalten, wird das zurückgenommen; die Schaltflächen von Avalonia brauchen es.
    private static void releaseImplicitCapture(PointerPressedEventArgs pressed)
    {
        if (Captured is null && pressed.Pointer.Captured is AF.Mixer.Wpf.IWpfElement and Visual element && !isPartOfPressable(element))
        {
            pressed.Pointer.Capture(null);
        }
    }

    // Bilder und Symbole in einer Schaltfläche: Ohne das Festhalten käme dort kein Klick an.
    private static bool isPartOfPressable(Visual element)
    {
        for (Visual? parent = element.GetVisualParent(); parent is not null; parent = parent.GetVisualParent())
        {
            if (parent is Button or ComboBox or Avalonia.Controls.Primitives.Thumb)
            {
                return true;
            }
        }

        return false;
    }

    private static MouseButtonState stateOf(int virtualKey, bool? isTrackedAsPressed)
    {
        bool isPressed = OperatingSystem.IsWindows() && s_lastTopLevel?.TryGetPlatformHandle() is { Handle: not 0 }
            ? GetAsyncKeyState(virtualKey) < 0
            : isTrackedAsPressed == true;
        return isPressed ? MouseButtonState.Pressed : MouseButtonState.Released;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out ScreenPoint position);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        internal int X;
        internal int Y;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);
}

/// <summary>Zustand der Tastatur.</summary>
public static partial class Keyboard
{
    private const int ShiftKey = 0x10;
    private const int ControlKey = 0x11;
    private const int AltKey = 0x12;
    private const int LeftWindowsKey = 0x5B;
    private const int RightWindowsKey = 0x5C;

    /// <summary>
    /// Umschalttasten so, wie das Programm sie kennt: Unter macOS übernimmt die Befehlstaste (⌘) die Aufgaben von Strg.
    /// </summary>
    public static KeyModifiers Normalize(KeyModifiers modifiers)
        => OperatingSystem.IsMacOS() && (modifiers & KeyModifiers.Meta) != 0 ? (modifiers & ~KeyModifiers.Meta) | KeyModifiers.Control : modifiers;

    /// <summary>Gedrückte Umschalttasten.</summary>
    public static KeyModifiers Modifiers
    {
        get
        {
            if (!OperatingSystem.IsWindows())
            {
                return Mouse.TrackedModifiers;
            }

            KeyModifiers modifiers = KeyModifiers.None;
            if (GetKeyState(ShiftKey) < 0)
            {
                modifiers |= KeyModifiers.Shift;
            }

            if (GetKeyState(ControlKey) < 0)
            {
                modifiers |= KeyModifiers.Control;
            }

            if (GetKeyState(AltKey) < 0)
            {
                modifiers |= KeyModifiers.Alt;
            }

            if (GetKeyState(LeftWindowsKey) < 0 || GetKeyState(RightWindowsKey) < 0)
            {
                modifiers |= KeyModifiers.Meta;
            }

            return modifiers;
        }
    }

    /// <summary>Element mit dem Tastaturfokus.</summary>
    public static IInputElement? FocusedElement
    {
        get
        {
            foreach (Window window in WindowExtensions.OpenWindows)
            {
                if (window.IsActive)
                {
                    return window.FocusManager?.GetFocusedElement();
                }
            }

            return null;
        }
    }

    /// <summary>True, wenn eine Taste gedrückt ist.</summary>
    public static bool IsKeyDown(Key key) => Mouse.IsKeyPressed(key);

    /// <summary>Gibt einem Element den Tastaturfokus.</summary>
    public static IInputElement? Focus(IInputElement? element)
    {
        (element as InputElement)?.Focus();
        return FocusedElement;
    }

    /// <summary>Nimmt den Tastaturfokus weg.</summary>
    public static void ClearFocus()
    {
        if (FocusedElement is Visual focused && TopLevel.GetTopLevel(focused) is { } topLevel)
        {
            topLevel.Focus();
        }
    }

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int virtualKey);
}

/// <summary>Angaben von WPF, die den Tastenereignissen von Avalonia fehlen.</summary>
public static class KeyArgumentExtensions
{
    /// <summary>True, wenn der letzte Tastendruck eine Wiederholung war.</summary>
    internal static bool LastKeyWasRepeat { get; set; }

    extension(KeyEventArgs keyArguments)
    {
        /// <summary>True, solange die Taste gehalten wird und sich wiederholt.</summary>
        public bool IsRepeat => LastKeyWasRepeat;

        /// <summary>Taste zusammen mit Alt; Avalonia meldet sie immer unter <c>Key</c>.</summary>
        public Key SystemKey => keyArguments.Key;

        /// <summary>Element, von dem das Ereignis ausging.</summary>
        public object? OriginalSource => keyArguments.Source;
    }
}

/// <summary>Mauszeiger unter ihren WPF-Namen.</summary>
public static class Cursors
{
    /// <summary>Pfeil.</summary>
    public static Cursor Arrow { get; } = new(StandardCursorType.Arrow);

    /// <summary>Hand.</summary>
    public static Cursor Hand { get; } = new(StandardCursorType.Hand);

    /// <summary>Fadenkreuz.</summary>
    public static Cursor Cross { get; } = new(StandardCursorType.Cross);

    /// <summary>Waagerecht.</summary>
    public static Cursor SizeWE { get; } = new(StandardCursorType.SizeWestEast);

    /// <summary>Senkrecht.</summary>
    public static Cursor SizeNS { get; } = new(StandardCursorType.SizeNorthSouth);

    /// <summary>Alle Richtungen.</summary>
    public static Cursor SizeAll { get; } = new(StandardCursorType.SizeAll);

    /// <summary>Schräg, links oben nach rechts unten.</summary>
    public static Cursor SizeNWSE { get; } = new(StandardCursorType.TopLeftCorner);

    /// <summary>Schräg, rechts oben nach links unten.</summary>
    public static Cursor SizeNESW { get; } = new(StandardCursorType.TopRightCorner);

    /// <summary>Pfeil nach oben.</summary>
    public static Cursor UpArrow { get; } = new(StandardCursorType.UpArrow);

    /// <summary>Stift; Avalonia hat keinen, das Fadenkreuz kommt ihm am nächsten.</summary>
    public static Cursor Pen { get; } = new(StandardCursorType.Cross);

    /// <summary>Verboten.</summary>
    public static Cursor No { get; } = new(StandardCursorType.No);

    /// <summary>Warten.</summary>
    public static Cursor Wait { get; } = new(StandardCursorType.Wait);

    /// <summary>Waagerecht rollen.</summary>
    public static Cursor ScrollWE { get; } = new(StandardCursorType.SizeWestEast);

    /// <summary>Kein Zeiger.</summary>
    public static Cursor None { get; } = new(StandardCursorType.None);

    /// <summary>Textmarke.</summary>
    public static Cursor IBeam { get; } = new(StandardCursorType.Ibeam);
}
