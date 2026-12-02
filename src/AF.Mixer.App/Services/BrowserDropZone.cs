using System.Windows;
using System.Windows.Media;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Services;

/// <summary>
/// Der Browser als Ablageziel für Dinge, die im Arrangement mit gefangener Maus gezogen werden (Clips, Spuren): Diese
/// Züge laufen nicht über das Ziehen und Ablegen von Windows, deshalb wird der Browser über die Mausposition gesucht.
/// </summary>
public static class BrowserDropZone
{
    /// <summary>Der Browser unter einer Fensterposition und – im Datei-Reiter – der Eintrag unter der Maus.</summary>
    /// <returns>Modell des Browsers und Eintrag; null, wenn die Maus nicht über dem Browser ist.</returns>
    public static (BrowserViewModel Browser, FileEntryViewModel? Entry)? Find(Window? window, Point position)
    {
        if (window is null)
        {
            return null;
        }

        FileEntryViewModel? entry = null;
        for (DependencyObject? current = window.InputHitTest(position) as DependencyObject; current is not null;
             current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (entry is null && current is FrameworkElement { DataContext: FileEntryViewModel file })
            {
                entry = file;
            }

            if (current is BrowserView { DataContext: BrowserViewModel browser })
            {
                return (browser, entry);
            }
        }

        return null;
    }
}
