using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace System.Windows;

/// <summary>Meldet die Änderung einer Eigenschaft.</summary>
public delegate void PropertyChangedCallback(AvaloniaObject target, AvaloniaPropertyChangedEventArgs changeArguments);

/// <summary>Begrenzt den Wert einer Eigenschaft.</summary>
public delegate object? CoerceValueCallback(AvaloniaObject target, object? baseValue);

/// <summary>Wirkung einer Eigenschaft auf Zeichnen und Anordnen.</summary>
[Flags]
public enum FrameworkPropertyMetadataOptions
{
    /// <summary>Keine.</summary>
    None = 0,

    /// <summary>Neu messen.</summary>
    AffectsMeasure = 1,

    /// <summary>Neu anordnen.</summary>
    AffectsArrange = 2,

    /// <summary>Übergeordnetes Element neu messen.</summary>
    AffectsParentMeasure = 4,

    /// <summary>Übergeordnetes Element neu anordnen.</summary>
    AffectsParentArrange = 8,

    /// <summary>Neu zeichnen.</summary>
    AffectsRender = 16,

    /// <summary>Wert vererbt sich an Kinder.</summary>
    Inherits = 32,

    /// <summary>Bindet ohne Angabe in beide Richtungen.</summary>
    BindsTwoWayByDefault = 256,
}

/// <summary>Vorgabe und Verhalten einer Eigenschaft.</summary>
public class PropertyMetadata
{
    /// <summary>Erzeugt die Angaben ohne Vorgabe.</summary>
    public PropertyMetadata()
    {
    }

    /// <summary>Erzeugt die Angaben mit Vorgabe.</summary>
    public PropertyMetadata(object? defaultValue, PropertyChangedCallback? propertyChanged = null, CoerceValueCallback? coerceValue = null)
    {
        DefaultValue = defaultValue;
        PropertyChanged = propertyChanged;
        CoerceValue = coerceValue;
    }

    /// <summary>Erzeugt die Angaben nur mit Meldung.</summary>
    public PropertyMetadata(PropertyChangedCallback propertyChanged) => PropertyChanged = propertyChanged;

    /// <summary>Vorgabe.</summary>
    public object? DefaultValue { get; init; }

    /// <summary>Meldung bei Änderung.</summary>
    public PropertyChangedCallback? PropertyChanged { get; init; }

    /// <summary>Begrenzung des Werts.</summary>
    public CoerceValueCallback? CoerceValue { get; init; }

    /// <summary>Wirkung auf Zeichnen und Anordnen.</summary>
    public FrameworkPropertyMetadataOptions Options { get; init; }
}

/// <summary>Vorgabe und Verhalten mit Wirkung auf Zeichnen und Anordnen.</summary>
public sealed class FrameworkPropertyMetadata : PropertyMetadata
{
    /// <summary>Erzeugt die Angaben mit Vorgabe.</summary>
    public FrameworkPropertyMetadata(object? defaultValue, PropertyChangedCallback? propertyChanged = null, CoerceValueCallback? coerceValue = null)
        : base(defaultValue, propertyChanged, coerceValue)
    {
    }

    /// <summary>Erzeugt die Angaben nur mit Meldung.</summary>
    public FrameworkPropertyMetadata(PropertyChangedCallback propertyChanged)
        : base(propertyChanged)
    {
    }

    /// <summary>Erzeugt die Angaben mit Vorgabe und Wirkung.</summary>
    public FrameworkPropertyMetadata(object? defaultValue, FrameworkPropertyMetadataOptions options, PropertyChangedCallback? propertyChanged = null, CoerceValueCallback? coerceValue = null)
        : base(defaultValue, propertyChanged, coerceValue) => Options = options;
}

/// <summary>Meldet Eigenschaften mit der Schreibweise von WPF bei Avalonia an.</summary>
public static class DependencyProperty
{
    /// <summary>Wert „nicht gesetzt“.</summary>
    public static object UnsetValue => AvaloniaProperty.UnsetValue;

    /// <summary>Meldet eine Eigenschaft an.</summary>
    public static StyledProperty<TValue> Register<TOwner, TValue>(string name, PropertyMetadata? metadata = null)
        where TOwner : AvaloniaObject
    {
        metadata ??= new PropertyMetadata();
        StyledProperty<TValue> property = AvaloniaProperty.Register<TOwner, TValue>(
            name,
            defaultValueOf<TValue>(metadata),
            metadata.Options.HasFlag(FrameworkPropertyMetadataOptions.Inherits),
            bindingModeOf(metadata),
            validate: null,
            coerceOf<TValue>(metadata));
        observe<TOwner>(property, metadata);
        return property;
    }

    /// <summary>Meldet eine angehängte Eigenschaft an.</summary>
    public static AttachedProperty<TValue> RegisterAttached<TValue>(string name, Type ownerType, PropertyMetadata? metadata = null)
    {
        metadata ??= new PropertyMetadata();
        AttachedProperty<TValue> property = AvaloniaProperty.RegisterAttached<AvaloniaObject, TValue>(
            name,
            ownerType,
            defaultValueOf<TValue>(metadata),
            metadata.Options.HasFlag(FrameworkPropertyMetadataOptions.Inherits),
            bindingModeOf(metadata),
            validate: null,
            coerceOf<TValue>(metadata));
        observe<AvaloniaObject>(property, metadata);
        return property;
    }

    private static TValue defaultValueOf<TValue>(PropertyMetadata metadata)
        => metadata.DefaultValue is TValue typedValue ? typedValue : default!;

    private static BindingMode bindingModeOf(PropertyMetadata metadata)
        => metadata.Options.HasFlag(FrameworkPropertyMetadataOptions.BindsTwoWayByDefault) ? BindingMode.TwoWay : BindingMode.OneWay;

    private static Func<AvaloniaObject, TValue, TValue>? coerceOf<TValue>(PropertyMetadata metadata)
        => metadata.CoerceValue is { } coerceValue ? (target, baseValue) => (TValue)coerceValue(target, baseValue)! : null;

    private static void observe<TTarget>(AvaloniaProperty property, PropertyMetadata metadata)
        where TTarget : AvaloniaObject
    {
        FrameworkPropertyMetadataOptions layoutOptions = metadata.Options & ~(FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault);
        PropertyChangedCallback? propertyChanged = metadata.PropertyChanged;
        if (layoutOptions == FrameworkPropertyMetadataOptions.None && propertyChanged is null)
        {
            return;
        }

        property.Changed.AddClassHandler<TTarget>((target, changeArguments) =>
        {
            if (target is Control control)
            {
                invalidate(control, layoutOptions);
            }

            propertyChanged?.Invoke(target, changeArguments);
        });
    }

    private static void invalidate(Control control, FrameworkPropertyMetadataOptions options)
    {
        if ((options & FrameworkPropertyMetadataOptions.AffectsRender) != 0)
        {
            control.InvalidateVisual();
        }

        if ((options & FrameworkPropertyMetadataOptions.AffectsMeasure) != 0)
        {
            control.InvalidateMeasure();
        }

        if ((options & FrameworkPropertyMetadataOptions.AffectsArrange) != 0)
        {
            control.InvalidateArrange();
        }

        if (control.Parent is Control parent)
        {
            if ((options & FrameworkPropertyMetadataOptions.AffectsParentMeasure) != 0)
            {
                parent.InvalidateMeasure();
            }

            if ((options & FrameworkPropertyMetadataOptions.AffectsParentArrange) != 0)
            {
                parent.InvalidateArrange();
            }
        }
    }
}
