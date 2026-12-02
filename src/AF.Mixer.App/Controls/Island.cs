using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Design „Atelier“: Die Bereiche des Fensters sind Inseln mit leicht gerundeten Ecken auf dunklerem Grund.
/// <see cref="RadiusProperty"/> rundet ein beliebiges Element (auch eine ganze Ansicht) ab, indem es seinen Inhalt auf
/// ein gerundetes Rechteck beschneidet – die Ansicht selbst muss dafür nichts wissen und behält ihre Hintergründe.
/// </summary>
public static class Island
{
    /// <summary>Eckenradius der Insel in Pixeln (0 = nicht beschneiden).</summary>
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.RegisterAttached(
        "Radius", typeof(double), typeof(Island), new PropertyMetadata(0.0, OnRadiusChanged));

    /// <summary>Liest <see cref="RadiusProperty"/>.</summary>
    public static double GetRadius(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (double)element.GetValue(RadiusProperty);
    }

    /// <summary>Setzt <see cref="RadiusProperty"/>.</summary>
    public static void SetRadius(DependencyObject element, double value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(RadiusProperty, value);
    }

    private static void OnRadiusChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (dependencyObject is not FrameworkElement element)
        {
            return;
        }

        element.SizeChanged -= OnElementSizeChanged;
        if ((double)eventArguments.NewValue > 0)
        {
            element.SizeChanged += OnElementSizeChanged;
            UpdateClip(element);
        }
        else
        {
            element.Clip = null;
        }
    }

    private static void OnElementSizeChanged(object sender, SizeChangedEventArgs eventArguments) => UpdateClip((FrameworkElement)sender);

    private static void UpdateClip(FrameworkElement element)
    {
        double radius = GetRadius(element);
        if (radius <= 0 || element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            return;
        }

        RectangleGeometry clip = new(new Rect(0, 0, element.ActualWidth, element.ActualHeight), radius, radius);
        clip.Freeze();
        element.Clip = clip;
    }
}
