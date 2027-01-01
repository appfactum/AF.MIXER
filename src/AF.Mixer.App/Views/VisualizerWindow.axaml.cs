using System.Windows;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Views;

/// <summary>Ausgelagerter Visualizer.</summary>
public partial class VisualizerWindow : DetachedWindow
{
    /// <summary>Erzeugt das Fenster.</summary>
    /// <param name="mainViewModel">Ansichtsmodell des Hauptfensters.</param>
    /// <param name="mainWindow">Hauptfenster; über ihm erscheint der Visualizer beim ersten Mal.</param>
    public VisualizerWindow(MainViewModel mainViewModel, Window mainWindow)
        : base(mainViewModel)
    {
        InitializeComponent();
        Attach(mainWindow, ScaledRootGrid);
    }

    /// <inheritdoc />
    protected override MixerWindowPlacement? SavedPlacement => Main.VisualizerWindowPlacement;

    /// <inheritdoc />
    protected override void SavePlacement(MixerWindowPlacement placement) => Main.RememberVisualizerWindowPlacement(placement);

    /// <inheritdoc />
    protected override void DockView() => Main.DockVisualizer(showsVisualizer: false);
}
