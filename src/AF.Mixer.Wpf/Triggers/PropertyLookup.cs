using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using System.Collections.Concurrent;
using System.ComponentModel;

namespace AF.Mixer.Wpf;

/// <summary>Findet Eigenschaften von Avalonia nach ihrem Namen in XAML.</summary>
internal static class PropertyLookup
{
    private static readonly ConcurrentDictionary<(Type Type, string Name), AvaloniaProperty> s_cache = new();

    /// <summary>Eigenschaft eines Typs; angehängte mit ihrem Besitzer („Canvas.Left“).</summary>
    internal static AvaloniaProperty Find(Type targetType, string name) => s_cache.GetOrAdd((targetType, name), static key => find(key.Type, key.Name));

    private static AvaloniaProperty find(Type targetType, string name)
    {
        int ownerSeparator = name.LastIndexOf('.');
        string propertyName = name[(ownerSeparator + 1)..];
        if (ownerSeparator < 0)
        {
            return AvaloniaPropertyRegistry.Instance.FindRegistered(targetType, propertyName)
                ?? throw new InvalidOperationException($"Die Eigenschaft „{name}“ gibt es an {targetType.Name} nicht.");
        }

        string ownerName = name[(name.IndexOf(':') + 1)..ownerSeparator];
        foreach (AvaloniaProperty property in AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(targetType))
        {
            if (property.Name == propertyName && property.OwnerType.Name == ownerName)
            {
                return property;
            }
        }

        foreach (AvaloniaProperty property in AvaloniaPropertyRegistry.Instance.GetRegistered(targetType))
        {
            if (property.Name == propertyName)
            {
                return property;
            }
        }

        throw new InvalidOperationException($"Die Eigenschaft „{name}“ gibt es an {targetType.Name} nicht.");
    }
}

/// <summary>Wandelt Texte aus XAML in Werte um und vergleicht sie.</summary>
internal static class ValueText
{
    /// <summary>Wandelt einen Text in den Typ einer Eigenschaft um.</summary>
    internal static object? Convert(string text, Type targetType)
    {
        Type type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (type == typeof(string) || type == typeof(object))
        {
            return text;
        }

        if (type == typeof(bool))
        {
            return bool.Parse(text);
        }

        if (type == typeof(double))
        {
            return text == "Auto" ? double.NaN : double.Parse(text, CultureInfo.InvariantCulture);
        }

        if (type == typeof(int))
        {
            return int.Parse(text, CultureInfo.InvariantCulture);
        }

        if (type.IsEnum)
        {
            return Enum.Parse(type, text, ignoreCase: true);
        }

        if (type == typeof(IBrush) || type == typeof(Brush))
        {
            return Brush.Parse(text);
        }

        if (type == typeof(Color))
        {
            return Color.Parse(text);
        }

        if (type == typeof(Thickness))
        {
            return Thickness.Parse(text);
        }

        if (type == typeof(CornerRadius))
        {
            return CornerRadius.Parse(text);
        }

        if (type == typeof(Geometry))
        {
            return Geometry.Parse(text);
        }

        if (type == typeof(Cursor))
        {
            return Cursor.Parse(text);
        }

        if (type == typeof(GridLength))
        {
            return GridLength.Parse(text);
        }

        if (type == typeof(TextDecorationCollection))
        {
            return TextDecorationCollection.Parse(text);
        }

        TypeConverter converter = TypeDescriptor.GetConverter(type);
        return converter.CanConvertFrom(typeof(string)) ? converter.ConvertFromInvariantString(text) : text;
    }

    /// <summary>True, wenn ein Wert der Angabe aus XAML entspricht.</summary>
    internal static bool Matches(object? actual, object? expected)
    {
        if (ReferenceEquals(actual, BindingSlots.Unset) || actual == AvaloniaProperty.UnsetValue)
        {
            return false;
        }

        if (Equals(actual, expected))
        {
            return true;
        }

        if (actual is null || expected is null)
        {
            return false;
        }

        if (expected is string text)
        {
            return actual switch
            {
                string actualText => actualText == text,
                bool isTrue => bool.TryParse(text, out bool isExpectedTrue) && isTrue == isExpectedTrue,
                Enum => string.Equals(actual.ToString(), text, StringComparison.OrdinalIgnoreCase),
                IConvertible number => double.TryParse(text, CultureInfo.InvariantCulture, out double expectedNumber)
                    && number.ToDouble(CultureInfo.InvariantCulture) == expectedNumber,
                _ => false,
            };
        }

        return actual is IConvertible and not string && expected is IConvertible and not string && actual is not Enum && expected is not Enum
            && System.Convert.ToDouble(actual, CultureInfo.InvariantCulture) == System.Convert.ToDouble(expected, CultureInfo.InvariantCulture);
    }
}
