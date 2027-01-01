using AF.Mixer.Mac;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Setzt die drei Fensterknöpfe von macOS auf die Mitte der höheren Titelzeile von AF.MIXER. macOS legt sie bei jeder
/// Größenänderung neu an, deshalb wird danach jedes Mal nachgezogen.
/// </summary>
internal static class MacTitleBar
{
    private const int ButtonCount = 3;

    /// <summary>Richtet ein Fenster ein.</summary>
    /// <param name="window">Fenster.</param>
    /// <param name="height">Höhe seiner Titelzeile.</param>
    public static void Attach(System.Windows.Window window, double height)
    {
        void center() => Avalonia.Threading.Dispatcher.UIThread.Post(() => centerButtons(window, height), Avalonia.Threading.DispatcherPriority.Background);
        window.Opened += (_, _) => center();
        window.Activated += (_, _) => center();
        window.Deactivated += (_, _) => center();
        window.SizeChanged += (_, _) => centerButtons(window, height);
        center();
    }

    private static void centerButtons(System.Windows.Window window, double height)
    {
        // Im Vollbild blendet macOS die Titelzeile selbst ein und aus.
        if (window.WindowState == WindowState.FullScreen || window.TryGetPlatformHandle() is not { Handle: not 0 and var handle } platform)
        {
            return;
        }

        nint nativeWindow = platform.HandleDescriptor == "NSView" ? ObjectiveC.Send(handle, "window") : handle;
        nint firstButton = ObjectiveC.Send(nativeWindow, "standardWindowButton:", 0);
        nint container = firstButton == 0 ? 0 : ObjectiveC.Send(ObjectiveC.Send(firstButton, "superview"), "superview");
        if (container == 0)
        {
            return;
        }

        // Cocoa zählt von unten: Der Behälter hängt am oberen Rand.
        CocoaRectangle bar = ObjectiveC.Frame(container);
        double windowHeight = ObjectiveC.Frame(nativeWindow).Height;
        ObjectiveC.SetFrame(container, new CocoaRectangle(bar.X, windowHeight - height, bar.Width, height));
        for (int buttonNumber = 0; buttonNumber < ButtonCount; buttonNumber++)
        {
            nint button = ObjectiveC.Send(nativeWindow, "standardWindowButton:", buttonNumber);
            if (button != 0)
            {
                CocoaRectangle place = ObjectiveC.Frame(button);
                ObjectiveC.SetFrame(button, new CocoaRectangle(place.X, (height - place.Height) / 2.0, place.Width, place.Height));
            }
        }
    }
}
