using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace System.Windows.Media
{
    /// <summary>Zugriff auf den Baum der angezeigten Elemente.</summary>
    public static class VisualTreeHelper
    {
        /// <summary>Auflösung des Bildschirms, auf dem das Element liegt.</summary>
        public static DpiScale GetDpi(Visual visual)
        {
            double scale = TopLevel.GetTopLevel(visual)?.RenderScaling ?? 1.0;
            return new DpiScale(scale, scale);
        }

        /// <summary>
        /// Übergeordnetes Element; über die Grenze eines Popups hinweg null, wie in WPF. Ein Fenster liegt in Avalonia noch
        /// in einer Hülle, die wieder auf das Fenster verweist – ohne diese Grenze liefe die Suche nach oben im Kreis.
        /// </summary>
        public static AvaloniaObject? GetParent(AvaloniaObject element) => element is TopLevel ? null : (element as Visual)?.GetVisualParent();

        /// <summary>Anzahl der Kinder.</summary>
        public static int GetChildrenCount(AvaloniaObject element) => element is Visual visual ? childrenOf(visual).Count : 0;

        /// <summary>Kind an einer Stelle.</summary>
        public static Visual GetChild(AvaloniaObject element, int childIndex) => childrenOf((Visual)element)[childIndex];

        private static IReadOnlyList<Visual> childrenOf(Visual visual) => (IReadOnlyList<Visual>)visual.GetVisualChildren();
    }
}

namespace System.Windows
{
    /// <summary>Zugriff auf den Baum der Elemente, wie sie in XAML stehen.</summary>
    public static class LogicalTreeHelper
    {
        /// <summary>Übergeordnetes Element.</summary>
        public static AvaloniaObject? GetParent(AvaloniaObject element) => (element as ILogical)?.GetLogicalParent() as AvaloniaObject;
    }
}
