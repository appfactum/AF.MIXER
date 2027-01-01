using System.Windows.Media;
using Avalonia.Media;

namespace AF.Mixer.App;

/// <summary>Einstieg des Programms.</summary>
internal static class Program
{
    // Muss zu StartupWMClass im Startmenü-Eintrag passen, damit die Leiste das richtige Symbol zeigt.
    private const string LinuxWindowClass = "af-mixer";
    private const string FontFolder = "avares://AF.Mixer/Assets/Fonts#";

    /// <summary>Startet die Oberfläche.</summary>
    [STAThread]
    public static int Main(string[] arguments)
    {
        if (!OperatingSystem.IsWindows())
        {
            createUserFolders();
        }

        return Avalonia.ClassicDesktopStyleApplicationLifetimeExtensions.StartWithClassicDesktopLifetime(
            BuildApplication(), arguments, lifetime => lifetime.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose);
    }

    /// <summary>Stellt die Oberfläche zusammen (auch für die Bildprüfung).</summary>
    public static AppBuilder BuildApplication()
    {
        AppBuilder builder = AppBuilder.Configure<App>().UsePlatformDetect();
        return OperatingSystem.IsLinux() ? builder.With(linuxWindows()).With(bundledFonts())
            : OperatingSystem.IsMacOS() ? builder.With(bundledFonts())
            : builder;
    }

    // Die Titelzeile zeichnet das Programm selbst; die Fensterverwaltung soll keine zweite darübersetzen.
    private static X11PlatformOptions linuxWindows() => new()
    {
        WmClass = LinuxWindowClass,
#pragma warning disable AVALONIA_X11_CSD // Noch als Versuch gekennzeichnet; ohne diesen Schalter gäbe es zwei Titelzeilen.
        EnableDrawnDecorations = true,
#pragma warning restore AVALONIA_X11_CSD
    };

    // Schriften, die Windows mitbringt, kommen unter Linux und macOS aus dem Programm – mit denselben Maßen.
    private static FontManagerOptions bundledFonts()
    {
        FontFamily text = new(FontFolder + "AF Sans");
        FontFamily mono = new(FontFolder + "AF Mono");
        FontFamily symbols = new(FontFolder + "AF Symbols");
        return new FontManagerOptions
        {
            DefaultFamilyName = FontFolder + "AF Sans",
            FontFamilyMappings = new Dictionary<string, FontFamily>
            {
                ["Inter"] = text,
                ["Segoe UI"] = text,
                ["Space Grotesk"] = text,
                ["JetBrains Mono"] = mono,
                ["Cascadia Mono"] = mono,
                ["Consolas"] = mono,
                ["Segoe Fluent Icons"] = symbols,
                ["Segoe MDL2 Assets"] = symbols,
            },
        };
    }

    // .NET meldet Ordner, die es noch nicht gibt (frisches Benutzerkonto), als leeren Pfad; gebraucht werden diese drei.
    private static void createUserFolders()
    {
        foreach (Environment.SpecialFolder folder in (Environment.SpecialFolder[])[
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.MyDocuments])
        {
            _ = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.Create);
        }
    }
}
