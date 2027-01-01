using Avalonia.Automation;
using Avalonia.Automation.Peers;

namespace AF.Mixer.Wpf;

/// <summary>Ansagen für Bildschirmleser.</summary>
public static class ScreenReaderAnnouncement
{
    /// <summary>Meldet einen Text. Avalonia kennt keine freien Ansagen; der Text erscheint als Hilfetext des Fensters, den Bildschirmleser bei Änderung vorlesen.</summary>
    public static void Announce(AutomationPeer peer, string text)
    {
        if (peer is ControlAutomationPeer { Owner: { } owner })
        {
            AutomationProperties.SetLiveSetting(owner, AutomationLiveSetting.Assertive);
            AutomationProperties.SetHelpText(owner, text);
        }
    }
}
