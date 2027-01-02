using System.Windows;
using AF.Mixer.App.Controls;

namespace AF.Mixer.App.Views;

/// <summary>Fenster „MIDI-Geräte und SysEx“: Nachrichten empfangen, senden und sichern; Geräte nach ihren Fähigkeiten fragen.</summary>
public partial class SystemExclusiveWindow : ChromeWindow
{
    /// <summary>Erzeugt das Fenster.</summary>
    public SystemExclusiveWindow() => InitializeComponent();

    private void CloseButton_Click(object sender, RoutedEventArgs routedEventArguments) => Close();
}
