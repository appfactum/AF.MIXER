using Avalonia;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace System.Windows.Input;

/// <summary>Zustand einer Maustaste.</summary>
public enum MouseButtonState
{
    /// <summary>Losgelassen.</summary>
    Released,

    /// <summary>Gedrückt.</summary>
    Pressed,
}

/// <summary>Behandelt eine Mausbewegung.</summary>
public delegate void MouseEventHandler(object sender, MouseEventArgs eventArguments);

/// <summary>Behandelt eine Maustaste.</summary>
public delegate void MouseButtonEventHandler(object sender, MouseButtonEventArgs eventArguments);

/// <summary>Behandelt das Mausrad.</summary>
public delegate void MouseWheelEventHandler(object sender, MouseWheelEventArgs eventArguments);

/// <summary>Mausereignis mit der Schreibweise von WPF über dem Ereignis von Avalonia.</summary>
public class MouseEventArgs(PointerEventArgs pointerArguments) : EventArgs
{
    /// <summary>Ereignis von Avalonia.</summary>
    public PointerEventArgs PointerArguments { get; } = pointerArguments;

    /// <summary>True, wenn das Ereignis erledigt ist.</summary>
    public bool Handled
    {
        get => PointerArguments.Handled;
        set => PointerArguments.Handled = value;
    }

    /// <summary>Element, von dem das Ereignis ausging.</summary>
    public object? OriginalSource => PointerArguments.Source;

    /// <summary>Element, von dem das Ereignis ausging.</summary>
    public object? Source => PointerArguments.Source;

    /// <summary>Zeitpunkt in Millisekunden.</summary>
    public int Timestamp => unchecked((int)PointerArguments.Timestamp);

    /// <summary>Linke Maustaste.</summary>
    public MouseButtonState LeftButton => stateOf(PointerArguments.Properties.IsLeftButtonPressed);

    /// <summary>Rechte Maustaste.</summary>
    public MouseButtonState RightButton => stateOf(PointerArguments.Properties.IsRightButtonPressed);

    /// <summary>Mittlere Maustaste.</summary>
    public MouseButtonState MiddleButton => stateOf(PointerArguments.Properties.IsMiddleButtonPressed);

    /// <summary>Position des Zeigers gegenüber einem Element.</summary>
    public Point GetPosition(object? relativeTo) => PointerArguments.GetPosition(relativeTo as Visual);

    private static MouseButtonState stateOf(bool isPressed) => isPressed ? MouseButtonState.Pressed : MouseButtonState.Released;
}

/// <summary>Druck oder Loslassen einer Maustaste.</summary>
public sealed class MouseButtonEventArgs(PointerEventArgs pointerArguments, MouseButton changedButton, MouseButtonState buttonState, int clickCount)
    : MouseEventArgs(pointerArguments)
{
    /// <summary>Betroffene Taste.</summary>
    public MouseButton ChangedButton { get; } = changedButton;

    /// <summary>Neuer Zustand der Taste.</summary>
    public MouseButtonState ButtonState { get; } = buttonState;

    /// <summary>Anzahl der Klicks (2 = Doppelklick).</summary>
    public int ClickCount { get; } = clickCount;

    /// <summary>Erzeugt das Ereignis aus einem Druck.</summary>
    internal static MouseButtonEventArgs FromPressed(PointerPressedEventArgs pressed)
        => new(pressed, pressed.Properties.PointerUpdateKind.GetMouseButton(), MouseButtonState.Pressed, pressed.ClickCount);

    /// <summary>Erzeugt das Ereignis aus einem Loslassen.</summary>
    internal static MouseButtonEventArgs FromReleased(PointerReleasedEventArgs released)
        => new(released, released.InitialPressMouseButton, MouseButtonState.Released, 1);
}

/// <summary>Drehung des Mausrads (120 je Raste).</summary>
public sealed class MouseWheelEventArgs(PointerWheelEventArgs wheelArguments) : MouseEventArgs(wheelArguments)
{
    private const double UnitsPerNotch = 120.0;

    /// <summary>Drehung; positiv = nach vorn. Mit Umschalttaste legt Avalonia die Drehung auf die Querrichtung.</summary>
    public int Delta { get; } = (int)Math.Round((wheelArguments.Delta.Y != 0.0 ? wheelArguments.Delta.Y : wheelArguments.Delta.X) * UnitsPerNotch);
}
