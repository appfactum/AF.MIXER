using Avalonia;
using Avalonia.Collections;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Windows.Input;

namespace AF.Mixer.Wpf;

/// <summary>Löst einen Befehl durch eine Taste oder die Maus aus.</summary>
public abstract class InputBinding
{
    private AvaloniaProperty? _commandSlot;
    private AvaloniaProperty? _parameterSlot;

    /// <summary>Befehl oder Bindung auf einen Befehl.</summary>
    [AssignBinding]
    public object? Command { get; set; }

    /// <summary>Angabe zum Befehl oder Bindung darauf.</summary>
    [AssignBinding]
    public object? CommandParameter { get; set; }

    /// <summary>Verbindet die Bindungen mit dem Element.</summary>
    internal void Attach(StyledElement element)
    {
        _commandSlot = bind(element, Command);
        _parameterSlot = bind(element, CommandParameter);
    }

    /// <summary>Führt den Befehl aus; true, wenn er lief.</summary>
    internal bool Execute(StyledElement element)
    {
        object? parameter = _parameterSlot is null ? CommandParameter : valueOf(element, _parameterSlot);
        if ((_commandSlot is null ? Command : valueOf(element, _commandSlot)) is not ICommand command || !command.CanExecute(parameter))
        {
            return false;
        }

        command.Execute(parameter);
        return true;
    }

    private static object? valueOf(StyledElement element, AvaloniaProperty slot)
        => element.GetValue(slot) is { } value && !ReferenceEquals(value, BindingSlots.Unset) ? value : null;

    private static AvaloniaProperty? bind(StyledElement element, object? value)
    {
        if (value is not BindingBase binding)
        {
            return null;
        }

        AttachedProperty<object?> slot = BindingSlots.Rent(element);
        element.Bind(slot, binding);
        return slot;
    }
}

/// <summary>Löst einen Befehl durch eine Taste aus.</summary>
public sealed class KeyBinding : InputBinding
{
    /// <summary>Erzeugt die Verbindung für XAML.</summary>
    public KeyBinding()
    {
    }

    /// <summary>Verbindet eine Taste mit einem Befehl.</summary>
    public KeyBinding(ICommand command, Key key, KeyModifiers modifiers)
    {
        Command = command;
        Key = key;
        Modifiers = modifiers;
    }

    /// <summary>Taste.</summary>
    public Key Key { get; set; }

    /// <summary>Zusatztasten.</summary>
    public KeyModifiers Modifiers { get; set; }
}

/// <summary>Löst einen Befehl durch die Maus aus.</summary>
public sealed class MouseBinding : InputBinding
{
    /// <summary>„LeftClick“, „LeftDoubleClick“, „RightClick“ oder „MiddleClick“.</summary>
    public string Gesture { get; set; } = "LeftClick";

    /// <summary>True, wenn der Druck gemeint ist.</summary>
    internal bool Matches(MouseButtonEventArgs pressed) => Gesture switch
    {
        "LeftDoubleClick" => pressed.ChangedButton == MouseButton.Left && pressed.ClickCount == 2,
        "RightClick" => pressed.ChangedButton == MouseButton.Right && pressed.ClickCount == 1,
        "MiddleClick" => pressed.ChangedButton == MouseButton.Middle && pressed.ClickCount == 1,
        _ => pressed.ChangedButton == MouseButton.Left && pressed.ClickCount == 1,
    };
}

/// <summary>Tasten und Mausgriffe eines Elements.</summary>
public sealed class InputBindingCollection : AvaloniaList<InputBinding>
{
}

/// <summary>Angehängte Eigenschaft für <see cref="InputBindingCollection"/> (<c>wpf:InputBindings.Items</c>).</summary>
public static class InputBindings
{
    /// <summary>Tasten und Mausgriffe.</summary>
    public static readonly AttachedProperty<InputBindingCollection?> ItemsProperty = AvaloniaProperty.RegisterAttached<InputElement, InputBindingCollection?>("Items", typeof(InputBindings));

    static InputBindings()
    {
        ItemsProperty.Changed.AddClassHandler<InputElement>((element, change) =>
        {
            if (change.NewValue is InputBindingCollection bindings)
            {
                attach(element, bindings);
            }
        });
    }

    /// <summary>Liest <see cref="ItemsProperty"/>.</summary>
    public static InputBindingCollection? GetItems(InputElement element) => element.GetValue(ItemsProperty);

    /// <summary>Setzt <see cref="ItemsProperty"/>.</summary>
    public static void SetItems(InputElement element, InputBindingCollection? value) => element.SetValue(ItemsProperty, value);

    private static void attach(InputElement element, InputBindingCollection bindings)
    {
        bindings.ForEachItem(binding => binding.Attach(element), _ => { }, () => { });

        element.AddHandler(
            InputElement.KeyDownEvent,
            (_, key) =>
            {
                foreach (InputBinding binding in bindings)
                {
                    if (binding is KeyBinding keyBinding && keyBinding.Key == key.Key && keyBinding.Modifiers == Keyboard.Normalize(key.KeyModifiers) && binding.Execute(element))
                    {
                        key.Handled = true;
                        return;
                    }
                }
            },
            element is Avalonia.Controls.TopLevel ? RoutingStrategies.Bubble : RoutingStrategies.Tunnel);
        element.AddMouseDownHandler((_, pressed) =>
        {
            foreach (InputBinding binding in bindings)
            {
                if (binding is MouseBinding mouseBinding && mouseBinding.Matches(pressed) && binding.Execute(element))
                {
                    pressed.Handled = true;
                    return;
                }
            }
        });
    }
}
