using System.Windows;
using System.Windows.Controls;
using AF.Mixer.ViewModels.Visualizer;

namespace AF.Mixer.App.Views;

/// <summary>Ansicht des Visualizers. Code-Behind nur für das Vollbild auf dem Bildschirm, auf dem die Ansicht steht.</summary>
public partial class VisualizerView : UserControl
{
    private VisualizerViewModel? _source;

    /// <summary>Erzeugt die Ansicht.</summary>
    public VisualizerView()
    {
        InitializeComponent();
        Stage.MouseLeftButtonDown += (_, mouseEventArguments) =>
        {
            if (mouseEventArguments.ClickCount == 2)
            {
                _source?.ShowFullScreenCommand.Execute(null);
            }
        };
        DataContextChanged += (_, changeArguments) => attach(changeArguments.NewValue as VisualizerViewModel);
    }

    private void attach(VisualizerViewModel? source)
    {
        if (_source is not null)
        {
            _source.FullScreenRequested -= onFullScreenRequested;
        }

        _source = source;
        if (source is not null)
        {
            source.FullScreenRequested += onFullScreenRequested;
        }
    }

    // Hauptfenster und eigenes Fenster haben je eine Ansicht: nur die sichtbare antwortet.
    private void onFullScreenRequested(object? sender, EventArgs eventArguments)
    {
        if (IsVisible && _source is { IsFullScreen: false } source && Window.GetWindow(this) is Window owner)
        {
            new VisualizerFullScreenWindow(source, owner).Show();
        }
    }
}
