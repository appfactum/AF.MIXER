using System.Windows;
using System.Windows.Controls;

namespace AF.Mixer.App.Services;

/// <summary>
/// Pillenform für Rahmen: Der Eckenradius folgt der halben Höhe. Ein fester, sehr großer Radius (z. B. 999) wird von WPF
/// proportional gekürzt und ergibt bei breiten Elementen eine Ellipse statt einer Pille.
/// </summary>
public static class PillShape
{
    /// <summary>Rahmen als Pille (Radius = halbe Höhe).</summary>
    public static readonly DependencyProperty IsPillProperty = DependencyProperty.RegisterAttached(
        "IsPill", typeof(bool), typeof(PillShape), new PropertyMetadata(false, OnIsPillChanged));

    /// <summary>Liest den Wert.</summary>
    public static bool GetIsPill(DependencyObject element) => (bool)element.GetValue(IsPillProperty);

    /// <summary>Setzt den Wert.</summary>
    public static void SetIsPill(DependencyObject element, bool value) => element.SetValue(IsPillProperty, value);

    private static void OnIsPillChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not Border border)
        {
            return;
        }

        border.SizeChanged -= OnSizeChanged;
        if ((bool)e.NewValue)
        {
            border.SizeChanged += OnSizeChanged;
            Apply(border);
        }
    }

    private static void OnSizeChanged(object sender, SizeChangedEventArgs e) => Apply((Border)sender);

    private static void Apply(Border border)
    {
        double radius = Math.Max(0.0, Math.Min(border.ActualHeight, border.ActualWidth) / 2.0);
        border.CornerRadius = new CornerRadius(radius);
    }
}
