using System.Windows;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schaltflächen zentrieren ihren Inhalt und machen ihn so groß wie nötig. Mit <see cref="FillsProperty"/> füllt der
/// Inhalt stattdessen die ganze Schaltfläche – nötig, wenn etwas am Rand der Schaltfläche stehen soll (die
/// Abspiel-Linie am unteren Rand eines Slots, einer Beispiel-Schaltfläche), statt unter dem Text zu kleben.
/// </summary>
public static class ButtonContent
{
    /// <summary>Der Inhalt füllt die Schaltfläche.</summary>
    public static readonly DependencyProperty FillsProperty = DependencyProperty.RegisterAttached(
        "Fills", typeof(bool), typeof(ButtonContent), new FrameworkPropertyMetadata(false));

    /// <summary>Liest <see cref="FillsProperty"/>.</summary>
    public static bool GetFills(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(FillsProperty);
    }

    /// <summary>Setzt <see cref="FillsProperty"/>.</summary>
    public static void SetFills(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(FillsProperty, value);
    }
}
