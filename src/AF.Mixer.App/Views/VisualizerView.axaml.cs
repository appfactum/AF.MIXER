using System.Windows;
using System.ComponentModel;
using System.Windows.Input;
using AF.Mixer.ViewModels.Visualizer;

namespace AF.Mixer.App.Views;

/// <summary>Ansicht des Visualizers. Code-Behind nur für das Vollbild auf dem Bildschirm, auf dem die Ansicht steht.</summary>
public partial class VisualizerView : WpfUserControl
{
    private const double MinimumStageWidth = 260.0;

    private VisualizerViewModel? _source;

    /// <summary>Erzeugt die Ansicht.</summary>
    public VisualizerView()
    {
        InitializeComponent();
        Stage.AddMouseLeftButtonDownHandler((_, mouseEventArguments) =>
        {
            if (mouseEventArguments.ClickCount == 2)
            {
                _source?.ShowFullScreenCommand.Execute(null);
            }
        });

        // Die Stile stehen in einer Reihe: Das Mausrad blättert sie waagerecht.
        StyleStrip.AddPreviewMouseWheelHandler((_, wheelEventArguments) =>
        {
            StyleStrip.ScrollToHorizontalOffset(StyleStrip.HorizontalOffset - wheelEventArguments.Delta);
            wheelEventArguments.Handled = true;
        });
        SizeChanged += (_, _) => applyPanelWidth();
        this.AddDataContextChangedHandler((_, changeArguments) => attach(changeArguments.NewValue as VisualizerViewModel));
    }

    private void attach(VisualizerViewModel? source)
    {
        if (_source is not null)
        {
            _source.FullScreenRequested -= onFullScreenRequested;
            _source.PropertyChanged -= onSourcePropertyChanged;
        }

        _source = source;
        if (source is not null)
        {
            source.FullScreenRequested += onFullScreenRequested;
            source.PropertyChanged += onSourcePropertyChanged;
            applyPanelWidth();
        }
    }

    private void onSourcePropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName == nameof(VisualizerViewModel.PanelWidth))
        {
            applyPanelWidth();
        }
    }

    // In einem schmalen Fenster behält die Bühne ihren Platz; die gemerkte Breite gilt wieder, sobald sie passt.
    private void applyPanelWidth()
    {
        if (_source is not null)
        {
            this.Named<Avalonia.Controls.ColumnDefinition>("PanelColumn").MaxWidth = Math.Clamp(ActualWidth - MinimumStageWidth, VisualizerViewModel.MinimumPanelWidth, VisualizerViewModel.MaximumPanelWidth);
            this.Named<Avalonia.Controls.ColumnDefinition>("PanelColumn").Width = new GridLength(_source.PanelWidth);
        }
    }

    private void PanelSplitter_DragCompleted(object sender, DragCompletedEventArgs dragCompletedEventArguments)
    {
        if (_source is not null)
        {
            _source.PanelWidth = this.Named<Avalonia.Controls.ColumnDefinition>("PanelColumn").ActualWidth;
        }
    }

    // Doppelklick auf den Trenner: zurück zur üblichen Breite.
    private void PanelSplitter_MouseDoubleClick(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (_source is not null)
        {
            _source.PanelWidth = VisualizerViewModel.DefaultPanelWidth;
            applyPanelWidth();
        }
    }

    // Hauptfenster und eigenes Fenster haben je eine Ansicht: nur die sichtbare antwortet.
    private void onFullScreenRequested(object? sender, EventArgs eventArguments)
    {
        if (IsVisibleInTree && _source is { IsFullScreen: false } source && Window.GetWindow(this) is Window owner)
        {
            new VisualizerFullScreenWindow(source, owner).Show();
        }
    }
}
