using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace AF.Mixer.Wpf;

/// <summary>Macht aus einer Zahl einen ringsum gleichen Rand; WPF wandelt das in Bindungen von selbst um.</summary>
public sealed class UniformThicknessConverter : IValueConverter
{
    /// <summary>Gemeinsame Instanz.</summary>
    public static UniformThicknessConverter Instance { get; } = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is double thickness ? new Thickness(thickness) : BindingOperations.DoNothing;

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}
