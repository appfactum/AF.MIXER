using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Help;

namespace AF.Mixer.App.Views;

/// <summary>
/// „Über AF.MIXER“: oben das Markenbild des Startbildschirms, darunter Version, Lizenz, Audio und System, die
/// verwendeten Bibliotheken – und Schaltflächen für Lizenztext, Drittanbieter-Hinweise und „Angaben kopieren“.
/// </summary>
public partial class AboutWindow : ChromeWindow
{
    private const string LicenseUrl = "https://www.gnu.org/licenses/gpl-3.0.html";
    private readonly AboutInfo _info;

    /// <summary>Erzeugt das Fenster.</summary>
    public AboutWindow()
    {
        InitializeComponent();
        Hero.Palette = BrandPalette.FromResources(TryFindResource);
        Hero.IsAnimated = !AppearanceService.IsMotionReduced;
        _info = new AboutInfo(
            RawVersion(),
            (Application.Current?.MainWindow?.DataContext as MainViewModel)?.AudioFormatText,
            RuntimeInformation.OSDescription,
            RuntimeInformation.FrameworkDescription);
        VersionText.Text = _info.Version;
        LicenseText.Text = AboutInfo.LicenseName;
        AudioText.Text = _info.AudioText;
        SystemText.Text = _info.SystemText;
        CopyrightText.Text = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty;
        ThirdPartyButton.IsEnabled = FindBesideProgram("THIRD-PARTY-NOTICES.md") is not null;
    }

    /// <summary>Version, wie der Build sie liefert (mit Commit-Anhang).</summary>
    public static string RawVersion()
        => typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(AboutWindow).Assembly.GetName().Version?.ToString()
            ?? string.Empty;

    private static string? FindBesideProgram(params string[] fileNames)
        => fileNames.Select(name => Path.Combine(AppContext.BaseDirectory, name)).FirstOrDefault(File.Exists);

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            AF.Mixer.Model.DiagnosticsLog.Write("about: " + exception.Message);
        }
    }

    // Lizenztext: die mitgelieferte Datei; fehlt sie (Entwicklerstand), der Text im Netz.
    private void OpenLicense_Click(object sender, RoutedEventArgs routedEventArguments) => Open(FindBesideProgram("LICENSE.txt", "LICENSE") ?? LicenseUrl);

    private void OpenThirdParty_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        if (FindBesideProgram("THIRD-PARTY-NOTICES.md") is { } path)
        {
            Open(path);
        }
    }

    private void CopyInfo_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        try
        {
            System.Windows.Clipboard.SetText(_info.ClipboardText);
            CopyButton.Content = LocalizationService.Instance["About_Copied"];
        }
        catch (COMException exception)
        {
            // Die Zwischenablage ist gerade von einem anderen Programm belegt.
            AF.Mixer.Model.DiagnosticsLog.Write("about: " + exception.Message);
        }
    }
}
