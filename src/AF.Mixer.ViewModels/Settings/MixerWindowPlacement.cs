namespace AF.Mixer.ViewModels.Settings;

/// <summary>Lage eines ausgelagerten Fensters (Mixer, Visualizer, AF Rondo) auf dem Bildschirm (geräteunabhängige Pixel).</summary>
/// <param name="Left">Linker Rand.</param>
/// <param name="Top">Oberer Rand.</param>
/// <param name="Width">Breite im nicht maximierten Zustand.</param>
/// <param name="Height">Höhe im nicht maximierten Zustand.</param>
/// <param name="IsMaximized">True, wenn das Fenster maximiert ist.</param>
public sealed record MixerWindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximized);
