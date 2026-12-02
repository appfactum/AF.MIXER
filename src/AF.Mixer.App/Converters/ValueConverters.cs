using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace AF.Mixer.App.Converters;

/// <summary>Sucht einen Brush über seinen Ressourcenschlüssel (z. B. Spurfarben „Brush.Track.Green“).</summary>
[ValueConversion(typeof(string), typeof(Brush))]
public sealed class ResourceKeyToBrushConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is string resourceKey && Application.Current.TryFindResource(resourceKey) is Brush foundBrush
            ? foundBrush
            : Brushes.Gray;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Vergleicht einen Enum-Wert mit dem Parameter – für Segment-Schalter (RadioButtons).</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => Equals(value, parameter);

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? parameter : Binding.DoNothing;
}

/// <summary>Breite in Pixeln ↔ Spaltenbreite (für Bereiche, deren Breite ein Trenner zieht und das ViewModel behält).</summary>
public sealed class PixelsToGridLengthConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => new GridLength(value is double pixels && double.IsFinite(pixels) && pixels > 0.0 ? pixels : 280.0);

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is GridLength { IsAbsolute: true } length ? length.Value : Binding.DoNothing;
}

/// <summary>true → Collapsed, false → Visible (für Hinweise, die nur ohne Inhalt erscheinen).</summary>
public sealed class InverseBooleanToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility.Collapsed;
}

/// <summary>Vergleicht eine Zahl mit dem Parameter (Segmentschalter mit Index, z. B. Stufenschalter).</summary>
public sealed class IntEqualsConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is int number && int.TryParse(parameter?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int expected) && number == expected;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true && int.TryParse(parameter?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int expected) ? expected : Binding.DoNothing;
}

/// <summary>Sichtbar, wenn der Wert nicht null ist.</summary>
public sealed class NotNullToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is null ? Visibility.Collapsed : Visibility.Visible;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Zahl 0 … 1 mal Parameter (Breite eines Balkens).</summary>
public sealed class FractionToLengthConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is double fraction && double.TryParse(parameter?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double length)
            ? Math.Clamp(fraction, 0.0, 1.0) * length
            : 0.0;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Akzentfarbe als Brush für die Farbfelder der Einstellungen.</summary>
public sealed class AccentToBrushConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is ViewModels.Settings.AccentColor accent ? new SolidColorBrush(Services.AccentPalette.ColorFor(accent)) : Brushes.Transparent;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Anteil 0 … 1 mal Breite (MultiBinding: Anteil, Breite).</summary>
public sealed class FractionTimesWidthConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        => values is [double fraction, double width] ? Math.Max(0.0, fraction * width) : 0.0;

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [];
}

/// <summary>Schlag zu Pixel (MultiBinding: Schlag, Versatz in Schlägen, Pixel pro Schlag).</summary>
public sealed class BeatToPixelConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        => values is [double beat, double offset, double pixelsPerBeat] ? (beat - offset) * pixelsPerBeat : 0.0;

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [];
}

/// <summary>Länge in Schlägen × Pixel pro Schlag, abzüglich eines Abstands (Parameter, Pixel) – Breite von Blöcken auf der Zeitleiste.</summary>
public sealed class BeatsToWidthConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        double gap = parameter is string text && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 0.0;
        return values is [double lengthBeats, double pixelsPerBeat] ? Math.Max(0.0, (lengthBeats * pixelsPerBeat) - gap) : 0.0;
    }

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [];
}

/// <summary>Sichtbar, wenn der Enum-Wert dem Parameter entspricht.</summary>
public sealed class EnumEqualsToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is not null && value.Equals(parameter) ? Visibility.Visible : Visibility.Collapsed;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>True, wenn alle Werte gleich sind (MultiBinding).</summary>
public sealed class ValuesEqualConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        => values is { Length: >= 2 } && values.Skip(1).All(value => Equals(value, values[0]));

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [];
}
