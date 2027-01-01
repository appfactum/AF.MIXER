namespace AF.Mixer.App;

/// <summary>Einstieg des Programms.</summary>
internal static class Program
{
    /// <summary>Startet die Oberfläche.</summary>
    [STAThread]
    public static int Main(string[] arguments) => Avalonia.ClassicDesktopStyleApplicationLifetimeExtensions.StartWithClassicDesktopLifetime(
        BuildApplication(), arguments, lifetime => lifetime.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose);

    /// <summary>Stellt die Oberfläche zusammen (auch für die Bildprüfung).</summary>
    public static AppBuilder BuildApplication() => AppBuilder.Configure<App>().UsePlatformDetect();
}
