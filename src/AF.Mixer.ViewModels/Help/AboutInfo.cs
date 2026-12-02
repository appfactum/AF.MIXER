namespace AF.Mixer.ViewModels.Help;

/// <summary>
/// Angaben für „Über AF.MIXER“ und den Startbildschirm: Version ohne Build-Anhang, dazu Audio und System – auch als
/// Text zum Kopieren in eine Fehlermeldung.
/// </summary>
public sealed class AboutInfo
{
    /// <summary>Der Leitspruch – in allen Sprachen gleich.</summary>
    public const string Slogan = "Let's make some noise...";

    /// <summary>Kurzbezeichnung der Lizenz.</summary>
    public const string LicenseName = "GPL-3.0-or-later";

    /// <summary>Erzeugt die Angaben.</summary>
    /// <param name="rawVersion">Version, wie der Build sie liefert („0.1.0+abc123“).</param>
    /// <param name="audioText">Audioformat („48 kHz · 256 Samples · 5,3 ms“) oder der Hinweis, dass kein Audio läuft.</param>
    /// <param name="operatingSystem">Betriebssystem.</param>
    /// <param name="runtime">Laufzeitumgebung („.NET 10.0.0“).</param>
    public AboutInfo(string? rawVersion, string? audioText, string? operatingSystem, string? runtime)
    {
        Version = DisplayVersion(rawVersion);
        FullVersion = string.IsNullOrWhiteSpace(rawVersion) ? Version : rawVersion.Trim();
        AudioText = audioText?.Trim() ?? string.Empty;
        SystemText = string.Join(" · ", new[] { operatingSystem?.Trim(), runtime?.Trim() }.Where(part => !string.IsNullOrEmpty(part)));
    }

    /// <summary>Version für die Anzeige („0.1.0“).</summary>
    public string Version { get; }

    /// <summary>Version mit Build-Anhang (für Fehlermeldungen).</summary>
    public string FullVersion { get; }

    /// <summary>Audioformat.</summary>
    public string AudioText { get; }

    /// <summary>Betriebssystem und Laufzeit.</summary>
    public string SystemText { get; }

    /// <summary>Alle Angaben als Text zum Kopieren (eine Zeile je Angabe, ohne Übersetzung – für Fehlermeldungen).</summary>
    public string ClipboardText => string.Join(Environment.NewLine,
        "AF.MIXER " + FullVersion,
        "License: " + LicenseName,
        "Audio: " + (AudioText.Length > 0 ? AudioText : "-"),
        "System: " + (SystemText.Length > 0 ? SystemText : "-"));

    /// <summary>Der Build hängt den Commit an („1.0.0+abc123“) – für die Anzeige reicht die Version.</summary>
    /// <param name="rawVersion">Version, wie der Build sie liefert.</param>
    public static string DisplayVersion(string? rawVersion)
    {
        string version = rawVersion?.Trim() ?? string.Empty;
        int separator = version.IndexOf('+', StringComparison.Ordinal);
        return separator > 0 ? version[..separator] : version;
    }
}
