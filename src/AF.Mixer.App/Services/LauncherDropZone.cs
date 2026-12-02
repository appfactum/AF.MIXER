using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Launcher;

namespace AF.Mixer.App.Services;

/// <summary>
/// Findet den Slot des Clip-Launchers unter einem Punkt des Fensters – für das Ziehen eines Clips aus einer Spur, bei
/// dem die Maus von der Spur gefangen ist und der Slot deshalb keine eigenen Mausereignisse bekommt.
/// </summary>
public static class LauncherDropZone
{
    /// <summary>Der Slot unter dem Punkt; null, wenn dort keiner liegt.</summary>
    public static LauncherSlotViewModel? Find(Window? window, Point position)
    {
        if (window is null)
        {
            return null;
        }

        for (DependencyObject? current = window.InputHitTest(position) as DependencyObject; current is not null;
             current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (current is FrameworkElement { DataContext: LauncherSlotViewModel slot })
            {
                return slot;
            }

            if (current is FrameworkElement { DataContext: AF.Mixer.ViewModels.TrackViewModel or AF.Mixer.ViewModels.MainViewModel })
            {
                // Schon über den Slot hinaus (Spurzeile, Fenster): hier liegt keiner.
                return null;
            }
        }

        return null;
    }
}
