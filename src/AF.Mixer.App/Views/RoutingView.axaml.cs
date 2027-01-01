using System.Windows;
using AF.Mixer.ViewModels.Routing;

namespace AF.Mixer.App.Views;

/// <summary>
/// Routing-Ansicht (Signalfluss). Die Logik liegt im <see cref="RoutingViewModel"/> und der Zeichenfläche; hier wird nur
/// die sichtbare Fläche gemeldet und beim Öffnen einmal „Anordnen“ ausgeführt.
/// </summary>
public partial class RoutingView : WpfUserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    public RoutingView()
    {
        InitializeComponent();
        this.AddIsVisibleChangedHandler(OnIsVisibleChanged);
    }

    private RoutingViewModel? Routing => DataContext as RoutingViewModel;

    private void OnIsVisibleChanged(object sender, VisibilityChangedEventArgs changeArguments)
    {
        if (changeArguments.NewValue is true)
        {
            // Erst nach dem Layout ist die Größe der Fläche bekannt.
            Dispatcher.InvokeAsync(ArrangeForCurrentSize, DispatcherPriority.Loaded);
        }
    }

    private void ArrangeForCurrentSize()
    {
        if (Routing is { } routing && IsVisibleInTree)
        {
            ReportViewport(routing);
            routing.Arrange();
        }
    }

    private void CanvasScroller_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        if (Routing is { } routing && IsVisibleInTree)
        {
            ReportViewport(routing);
        }
    }

    private void ReportViewport(RoutingViewModel routing)
    {
        routing.ViewportWidth = CanvasScroller.ViewportWidth > 1 ? CanvasScroller.ViewportWidth : CanvasScroller.ActualWidth;
        routing.ViewportHeight = (CanvasScroller.ViewportHeight > 1 ? CanvasScroller.ViewportHeight : CanvasScroller.ActualHeight) - 12.0;
    }
}
