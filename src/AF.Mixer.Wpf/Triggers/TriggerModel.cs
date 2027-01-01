using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Metadata;
using Avalonia.Styling;

namespace AF.Mixer.Wpf;

/// <summary>Wert, den ein Auslöser setzt, solange er zutrifft.</summary>
public sealed class Setter
{
    private AvaloniaProperty? _resolvedProperty;
    private object? _resolvedValue;
    private Type? _resolvedFor;

    /// <summary>Name des Ziels in der Vorlage; leer = das Element selbst.</summary>
    public string? TargetName { get; set; }

    /// <summary>Name der Eigenschaft oder (bei angehängten) die Eigenschaft selbst.</summary>
    public object Property { get; set; } = string.Empty;

    /// <summary>Wert: Text, Objekt, Ressource oder Bindung.</summary>
    [Content]
    [AssignBinding]
    public object? Value { get; set; }

    /// <summary>Eigenschaft und umgewandelter Wert für ein Ziel.</summary>
    internal (AvaloniaProperty Property, object? Value) Resolve(AvaloniaObject target)
    {
        Type targetType = target.GetType();
        if (_resolvedFor != targetType)
        {
            _resolvedProperty = Property as AvaloniaProperty ?? PropertyLookup.Find(targetType, (string)Property);
            _resolvedValue = Value is string text ? ValueText.Convert(text, _resolvedProperty.PropertyType) : Value;
            _resolvedFor = targetType;
        }

        return (_resolvedProperty!, _resolvedValue);
    }
}

/// <summary>Bedingung eines Auslösers mit mehreren Bedingungen.</summary>
public sealed class Condition
{
    /// <summary>Eigenschaft des Elements (oder leer, wenn <see cref="Binding"/> gesetzt ist).</summary>
    public object? Property { get; set; }

    /// <summary>Name des Elements in der Vorlage, dessen Eigenschaft gilt.</summary>
    public string? SourceName { get; set; }

    /// <summary>Bindung.</summary>
    [AssignBinding]
    public BindingBase? Binding { get; set; }

    /// <summary>Wert, bei dem die Bedingung zutrifft.</summary>
    public object? Value { get; set; }
}

/// <summary>Auslöser: Sind alle Bedingungen erfüllt, gelten seine Werte.</summary>
public abstract class TriggerBase
{
    /// <summary>Werte.</summary>
    [Content]
    public AvaloniaList<Setter> Setters { get; } = [];

    /// <summary>Bewegungen, solange der Auslöser zutrifft.</summary>
    public AvaloniaList<Pulse> Pulses { get; } = [];

    /// <summary>Alle Bedingungen.</summary>
    internal abstract IReadOnlyList<Condition> AllConditions { get; }
}

/// <summary>Auslöser auf eine Eigenschaft.</summary>
public sealed class Trigger : TriggerBase
{
    private readonly Condition _condition = new();

    /// <summary>Eigenschaft oder ihr Name.</summary>
    public object? Property
    {
        get => _condition.Property;
        set => _condition.Property = value;
    }

    /// <summary>Name des Elements in der Vorlage.</summary>
    public string? SourceName
    {
        get => _condition.SourceName;
        set => _condition.SourceName = value;
    }

    /// <summary>Wert.</summary>
    public object? Value
    {
        get => _condition.Value;
        set => _condition.Value = value;
    }

    /// <inheritdoc />
    internal override IReadOnlyList<Condition> AllConditions => field ??= [_condition];
}

/// <summary>Auslöser auf eine Bindung.</summary>
public sealed class DataTrigger : TriggerBase
{
    private readonly Condition _condition = new();

    /// <summary>Bindung.</summary>
    [AssignBinding]
    public BindingBase? Binding
    {
        get => _condition.Binding;
        set => _condition.Binding = value;
    }

    /// <summary>Wert.</summary>
    public object? Value
    {
        get => _condition.Value;
        set => _condition.Value = value;
    }

    /// <inheritdoc />
    internal override IReadOnlyList<Condition> AllConditions => field ??= [_condition];
}

/// <summary>Auslöser auf mehrere Bedingungen (Eigenschaften oder Bindungen).</summary>
public sealed class MultiTrigger : TriggerBase
{
    /// <summary>Bedingungen; alle müssen erfüllt sein.</summary>
    public AvaloniaList<Condition> Conditions { get; } = [];

    /// <inheritdoc />
    internal override IReadOnlyList<Condition> AllConditions => Conditions;
}

/// <summary>Zahl, die sich dauernd zwischen zwei Werten bewegt, solange ihr Auslöser zutrifft (Pulsieren, Wandern).</summary>
public sealed class Pulse
{
    /// <summary>Name des Ziels; leer = das Element selbst.</summary>
    public string? TargetName { get; set; }

    /// <summary>Eigenschaft.</summary>
    public string Property { get; set; } = "Opacity";

    /// <summary>Anfang.</summary>
    public double From { get; set; }

    /// <summary>Ende.</summary>
    public double To { get; set; }

    /// <summary>Dauer eines Wegs.</summary>
    public TimeSpan Duration { get; set; }

    /// <summary>True: hin und zurück; sonst beginnt jeder Weg von vorn.</summary>
    public bool AutoReverse { get; set; }

    /// <summary>Wert nach einer Laufzeit.</summary>
    internal double ValueAt(TimeSpan elapsed)
    {
        double progress = elapsed.TotalSeconds / Math.Max(0.001, Duration.TotalSeconds);
        double phase = AutoReverse ? 1.0 - Math.Abs((progress % 2.0) - 1.0) : progress % 1.0;
        return From + ((To - From) * phase);
    }
}

/// <summary>Auslöser eines Stils, einer Vorlage oder einer Datenvorlage.</summary>
public sealed class TriggerCollection : AvaloniaList<TriggerBase>
{
    /// <summary>Stil, auf dem dieser aufbaut: dessen Auslöser gelten zuerst.</summary>
    public ControlTheme? BasedOn { get; set; }

    /// <summary>Namen der Vorlage (<c>{wpf:CurrentNames}</c>).</summary>
    public INameScope? Names { get; set; }

    /// <summary>Alle Auslöser samt denen der Grundstile, diese zuerst.</summary>
    internal List<TriggerBase> Flatten()
    {
        List<TriggerBase> triggers = [];
        collect(this, triggers);
        return triggers;
    }

    private static void collect(TriggerCollection collection, List<TriggerBase> triggers)
    {
        for (ControlTheme? theme = collection.BasedOn; theme is not null; theme = theme.BasedOn)
        {
            if (ownTriggers(theme) is { } inherited)
            {
                collect(inherited, triggers);
                break;
            }
        }

        triggers.AddRange(collection);
    }

    private static TriggerCollection? ownTriggers(ControlTheme theme)
    {
        foreach (SetterBase setterBase in theme.Setters)
        {
            if (setterBase is Avalonia.Styling.Setter setter && setter.Property == Triggers.StyleProperty)
            {
                return setter.Value as TriggerCollection;
            }
        }

        return null;
    }
}

/// <summary>Markup-Erweiterung: die Namen der umgebenden Vorlage.</summary>
public sealed class CurrentNamesExtension
{
    /// <summary>Liefert den Namensbereich.</summary>
    public INameScope? ProvideValue(IServiceProvider serviceProvider) => serviceProvider.GetService(typeof(INameScope)) as INameScope;
}
