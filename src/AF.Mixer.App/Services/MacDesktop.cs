using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Services;

/// <summary>Verbindet das Programm mit macOS: Finder, Systemeinstellungen, Programm-Menü, Öffnen per Doppelklick.</summary>
internal static class MacDesktop
{
    private const string OpenProgram = "/usr/bin/open";

    /// <summary>Zeigt eine Datei markiert im Finder.</summary>
    public static void ShowInFinder(string filePath) => open("-R", filePath);

    /// <summary>Öffnet „Datenschutz &amp; Sicherheit › Mikrofon“.</summary>
    public static void OpenMicrophoneSettings() => open("x-apple.systempreferences:com.apple.preference.security?Privacy_Microphone");

    /// <summary>Richtet das Programm-Menü ein und öffnet Projekte, die im Finder doppelt angeklickt werden.</summary>
    public static void Integrate(Application application, MainViewModel mainViewModel)
    {
        NativeMenuItem about = new();
        about.Click += (_, _) => mainViewModel.ShowAboutCommand.Execute(null);
        NativeMenuItem settings = new() { Gesture = new Avalonia.Input.KeyGesture(Avalonia.Input.Key.OemComma, Avalonia.Input.KeyModifiers.Meta) };
        settings.Click += (_, _) => mainViewModel.ShowSettingsCommand.Execute(null);
        void applyTexts()
        {
            about.Header = LocalizationService.Instance["Menu_About"];
            settings.Header = LocalizationService.Instance["Menu_Settings"];
        }

        applyTexts();
        LocalizationService.Instance.CultureChanged += (_, _) => applyTexts();
        NativeMenu.SetMenu(application, new NativeMenu { about, new NativeMenuItemSeparator(), settings });

        if (application.TryGetFeature<IActivatableLifetime>() is { } lifetime)
        {
            lifetime.Activated += (_, activated) =>
            {
                if (activated is FileActivatedEventArgs { Files: [{ } file, ..] } && file.TryGetLocalPath() is { } path
                    && path.EndsWith(Model.ProjectSerializer.FileExtension, StringComparison.OrdinalIgnoreCase))
                {
                    _ = mainViewModel.OpenProjectFileAsync(path);
                }
            };
        }
    }

    private static void open(params string[] arguments)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(OpenProgram, arguments) { UseShellExecute = false })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Ohne das Programm bleibt es beim Hinweis im Fenster.
        }
    }
}
