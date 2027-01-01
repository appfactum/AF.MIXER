using System.Windows;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Views;

/// <summary>Ausgelagerter Mixer mit Geräte-Kette.</summary>
public partial class MixerWindow : DetachedWindow
{
    /// <summary>Erzeugt das Fenster.</summary>
    /// <param name="mainViewModel">Ansichtsmodell des Hauptfensters.</param>
    /// <param name="mainWindow">Hauptfenster; über ihm erscheint der Mixer beim ersten Mal.</param>
    public MixerWindow(MainViewModel mainViewModel, Window mainWindow)
        : base(mainViewModel)
    {
        InitializeComponent();
        Attach(mainWindow, ScaledRootGrid);
    }

    /// <inheritdoc />
    protected override MixerWindowPlacement? SavedPlacement => Main.MixerWindowPlacement;

    /// <inheritdoc />
    protected override void SavePlacement(MixerWindowPlacement placement) => Main.RememberMixerWindowPlacement(placement);

    /// <inheritdoc />
    protected override void DockView() => Main.DockMixer(showsMixer: false);

    /// <inheritdoc />
    protected override void OnActiveChanged(bool isActive) => Main.IsMixerWindowActive = isActive;
}
