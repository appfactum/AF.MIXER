using Avalonia;
using Avalonia.Controls;

namespace System.Windows;

/// <summary>Fenster (auch das eines Popups), in dem ein Element angezeigt wird.</summary>
public sealed class PresentationSource
{
    private PresentationSource(TopLevel rootVisual) => RootVisual = rootVisual;

    /// <summary>Oberstes Element.</summary>
    public TopLevel RootVisual { get; }

    /// <summary>Handle des Fensters unter Windows, sonst 0.</summary>
    public nint Handle => OperatingSystem.IsWindows() ? RootVisual.TryGetPlatformHandle()?.Handle ?? 0 : 0;

    /// <summary>Fenster eines Elements; null, wenn es nicht angezeigt wird.</summary>
    public static PresentationSource? FromVisual(Visual visual) => TopLevel.GetTopLevel(visual) is { } root ? new PresentationSource(root) : null;

    /// <summary>Fenster eines Elements; null, wenn es nicht angezeigt wird.</summary>
    public static PresentationSource? FromDependencyObject(AvaloniaObject element) => element is Visual visual ? FromVisual(visual) : null;
}
