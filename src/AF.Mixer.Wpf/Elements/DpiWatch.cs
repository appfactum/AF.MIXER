using Avalonia;
using Avalonia.Controls;

namespace AF.Mixer.Wpf;

/// <summary>Meldet, wenn ein Element auf einen Bildschirm mit anderer Auflösung kommt.</summary>
public static class DpiWatch
{
    /// <summary>Ruft <paramref name="changed"/> bei jeder Änderung der Auflösung auf, solange das Element angezeigt wird.</summary>
    public static void WhenDpiChanges(this Control element, Action changed)
    {
        TopLevel? watched = null;
        void OnScalingChanged(object? sender, EventArgs eventArguments) => changed();
        element.AttachedToVisualTree += (_, _) =>
        {
            watched = TopLevel.GetTopLevel(element);
            if (watched is not null)
            {
                watched.ScalingChanged += OnScalingChanged;
            }
        };
        element.DetachedFromVisualTree += (_, _) =>
        {
            if (watched is not null)
            {
                watched.ScalingChanged -= OnScalingChanged;
                watched = null;
            }
        };
    }
}
