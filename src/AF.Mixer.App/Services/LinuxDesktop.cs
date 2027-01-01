using System.ComponentModel;

namespace AF.Mixer.App.Services;

/// <summary>Kleine Dienste des Linux-Desktops: Dateiverwaltung und Klangeinstellungen. Fehlt ein Programm, geschieht nichts.</summary>
internal static class LinuxDesktop
{
    // Klangeinstellungen der verbreiteten Desktops; das erste vorhandene Programm zählt.
    private static readonly (string Program, string[] Arguments)[] s_soundSettings =
    [
        ("pavucontrol", []),
        ("pavucontrol-qt", []),
        ("gnome-control-center", ["sound"]),
        ("systemsettings", ["kcm_pulseaudio"]),
        ("cinnamon-settings", ["sound"]),
        ("mate-volume-control", []),
    ];

    /// <summary>Öffnet die Klangeinstellungen.</summary>
    public static void OpenSoundSettings()
    {
        foreach ((string program, string[] arguments) in s_soundSettings)
        {
            if (start(program, arguments) is { } process)
            {
                process.Dispose();
                return;
            }
        }
    }

    /// <summary>Zeigt eine Datei markiert in der Dateiverwaltung; kann diese das nicht, wenigstens ihren Ordner.</summary>
    public static void ShowInFileManager(string filePath)
        => _ = Task.Run(async () =>
        {
            // Kommas trennen bei dbus-send Listeneinträge.
            string address = new Uri(filePath).AbsoluteUri.Replace(",", "%2C", StringComparison.Ordinal);
            using Process? request = start("dbus-send",
            [
                "--session", "--print-reply", "--dest=org.freedesktop.FileManager1", "--type=method_call", "/org/freedesktop/FileManager1",
                "org.freedesktop.FileManager1.ShowItems", "array:string:" + address, "string:",
            ]);
            if (request is not null)
            {
                await request.WaitForExitAsync().ConfigureAwait(false);
            }

            if (request is not { ExitCode: 0 })
            {
                start("xdg-open", [Path.GetDirectoryName(filePath) ?? "/"])?.Dispose();
            }
        });

    private static Process? start(string program, string[] arguments)
    {
        try
        {
            ProcessStartInfo startInfo = new(program) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            return Process.Start(startInfo);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
