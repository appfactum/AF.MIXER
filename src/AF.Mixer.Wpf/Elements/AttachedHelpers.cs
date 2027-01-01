using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System.Windows;

namespace AF.Mixer.Wpf;

/// <summary>Tastenkürzel als Text an einem Menüeintrag (Avalonia nimmt dort nur echte Tasten an).</summary>
public static class MenuText
{
    /// <summary>Angezeigter Text.</summary>
    public static readonly AttachedProperty<string?> GestureProperty = AvaloniaProperty.RegisterAttached<MenuItem, string?>("Gesture", typeof(MenuText));

    /// <summary>Liest <see cref="GestureProperty"/>.</summary>
    public static string? GetGesture(MenuItem element) => element.GetValue(GestureProperty);

    /// <summary>Setzt <see cref="GestureProperty"/>.</summary>
    public static void SetGesture(MenuItem element, string? value) => element.SetValue(GestureProperty, value);
}

/// <summary>Kontextmenüs: Abschalten des Rechtsklicks und Zugriff auf das Element, zu dem das Menü gehört.</summary>
public static class MenuOptions
{
    /// <summary>False: Der Rechtsklick öffnet das Menü nicht (es gehört zu einem Klick auf den Knopf).</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty = AvaloniaProperty.RegisterAttached<Control, bool>("IsEnabled", typeof(MenuOptions), defaultValue: true);

    /// <summary>True, wenn ein Menüeintrag Untereinträge hat.</summary>
    public static readonly AttachedProperty<bool> HasItemsProperty = AvaloniaProperty.RegisterAttached<MenuItem, bool>("HasItems", typeof(MenuOptions));

    static MenuOptions()
    {
        ItemsControl.ItemCountProperty.Changed.AddClassHandler<MenuItem>((item, change) => item.SetValue(HasItemsProperty, change.GetNewValue<int>() > 0));
        InputElement.ContextRequestedEvent.AddClassHandler<Control>((control, request) =>
        {
            if (!control.GetValue(IsEnabledProperty))
            {
                request.Handled = true;
                return;
            }

            // In WPF kennt ein Menü beim Öffnen sein Element; die Bindungen der Einträge verlassen sich darauf.
            if (control.ContextMenu is { } menu)
            {
                menu.PlacementTarget = control;
            }
        }, RoutingStrategies.Tunnel);
    }

    /// <summary>Liest <see cref="IsEnabledProperty"/>.</summary>
    public static bool GetIsEnabled(Control element) => element.GetValue(IsEnabledProperty);

    /// <summary>Setzt <see cref="IsEnabledProperty"/>.</summary>
    public static void SetIsEnabled(Control element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Liest <see cref="HasItemsProperty"/>.</summary>
    public static bool GetHasItems(MenuItem element) => element.GetValue(HasItemsProperty);

    /// <summary>Setzt <see cref="HasItemsProperty"/>.</summary>
    public static void SetHasItems(MenuItem element, bool value) => element.SetValue(HasItemsProperty, value);

    /// <summary>Meldet die Behandlung an (beim Programmstart).</summary>
    public static void Initialize()
    {
    }
}

/// <summary>Element, das beim Öffnen eines Fensters den Tastaturfokus bekommt.</summary>
public static class InitialFocus
{
    /// <summary>Element.</summary>
    public static readonly AttachedProperty<Control?> TargetProperty = AvaloniaProperty.RegisterAttached<Control, Control?>("Target", typeof(InitialFocus));

    static InitialFocus()
    {
        TargetProperty.Changed.AddClassHandler<Control>((_, change) =>
        {
            if (change.NewValue is Control target)
            {
                target.Loaded += (_, _) => Dispatcher.UIThread.Post(() => target.Focus(), DispatcherPriority.Input);
            }
        });
    }

    /// <summary>Liest <see cref="TargetProperty"/>.</summary>
    public static Control? GetTarget(Control element) => element.GetValue(TargetProperty);

    /// <summary>Setzt <see cref="TargetProperty"/>.</summary>
    public static void SetTarget(Control element, Control? value) => element.SetValue(TargetProperty, value);
}

/// <summary>Überträgt „Zeiger darüber“ eines Elements auf ein anderes, das selbst keine Maus annimmt.</summary>
public static class HoverSource
{
    /// <summary>Element, dessen Zeiger zählt.</summary>
    public static readonly AttachedProperty<InputElement?> OfProperty = AvaloniaProperty.RegisterAttached<Control, InputElement?>("Of", typeof(HoverSource));

    /// <summary>True, solange der Zeiger über <see cref="OfProperty"/> steht.</summary>
    public static readonly AttachedProperty<bool> IsHoveredProperty = AvaloniaProperty.RegisterAttached<Control, bool>("IsHovered", typeof(HoverSource));

    static HoverSource()
    {
        OfProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if (change.NewValue is InputElement source)
            {
                control.Bind(IsHoveredProperty, source.GetObservable(InputElement.IsPointerOverProperty));
            }
        });
    }

    /// <summary>Liest <see cref="OfProperty"/>.</summary>
    public static InputElement? GetOf(Control element) => element.GetValue(OfProperty);

    /// <summary>Setzt <see cref="OfProperty"/>.</summary>
    public static void SetOf(Control element, InputElement? value) => element.SetValue(OfProperty, value);

    /// <summary>Liest <see cref="IsHoveredProperty"/>.</summary>
    public static bool GetIsHovered(Control element) => element.GetValue(IsHoveredProperty);

    /// <summary>Setzt <see cref="IsHoveredProperty"/>.</summary>
    public static void SetIsHovered(Control element, bool value) => element.SetValue(IsHoveredProperty, value);
}

/// <summary>Zustand eines Griffs; Avalonia meldet das Ziehen nur als Ereignis.</summary>
public static class ThumbState
{
    /// <summary>True, solange der Griff gezogen wird.</summary>
    public static readonly AttachedProperty<bool> IsDraggingProperty = AvaloniaProperty.RegisterAttached<Thumb, bool>("IsDragging", typeof(ThumbState));

    static ThumbState()
    {
        Thumb.DragStartedEvent.AddClassHandler<Thumb>((thumb, _) => thumb.SetValue(IsDraggingProperty, true), handledEventsToo: true);
        Thumb.DragCompletedEvent.AddClassHandler<Thumb>((thumb, _) => thumb.SetValue(IsDraggingProperty, false), handledEventsToo: true);
    }

    /// <summary>Liest <see cref="IsDraggingProperty"/>.</summary>
    public static bool GetIsDragging(Thumb element) => element.GetValue(IsDraggingProperty);

    /// <summary>Setzt <see cref="IsDraggingProperty"/>.</summary>
    public static void SetIsDragging(Thumb element, bool value) => element.SetValue(IsDraggingProperty, value);

    /// <summary>Meldet die Behandlung an (beim Programmstart).</summary>
    public static void Initialize()
    {
    }
}

/// <summary>Menüeinträge „Ausschneiden“, „Kopieren“, „Einfügen“ und „Alles markieren“ für das Textfeld, zu dem das Menü gehört.</summary>
public static class TextEditing
{
    /// <summary>„Cut“, „Copy“, „Paste“ oder „SelectAll“.</summary>
    public static readonly AttachedProperty<string?> CommandProperty = AvaloniaProperty.RegisterAttached<MenuItem, string?>("Command", typeof(TextEditing));

    static TextEditing()
    {
        CommandProperty.Changed.AddClassHandler<MenuItem>((item, _) => item.Click += (_, _) => execute(item));
    }

    /// <summary>Liest <see cref="CommandProperty"/>.</summary>
    public static string? GetCommand(MenuItem element) => element.GetValue(CommandProperty);

    /// <summary>Setzt <see cref="CommandProperty"/>.</summary>
    public static void SetCommand(MenuItem element, string? value) => element.SetValue(CommandProperty, value);

    private static void execute(MenuItem item)
    {
        if (item.Parent is not ContextMenu { PlacementTarget: TextBox textBox })
        {
            return;
        }

        switch (GetCommand(item))
        {
            case "Cut":
                textBox.Cut();
                break;
            case "Copy":
                textBox.Copy();
                break;
            case "Paste":
                textBox.Paste();
                break;
            case "SelectAll":
                textBox.Focus();
                textBox.SelectAll();
                break;
        }
    }
}
