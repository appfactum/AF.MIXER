using System.Windows;
using AF.Mixer.App.Controls;

namespace AF.Mixer.App.Views;

/// <summary>Dialog „Audio-Einstellungen“: Treiber, Gerät, Abtastrate, Puffergröße, exklusiver Modus, Eingang.</summary>
public partial class AudioSettingsWindow : ChromeWindow
{
    /// <summary>Erzeugt den Dialog.</summary>
    public AudioSettingsWindow()
    {
        InitializeComponent();
    }

    private void OkButton_Click(object sender, RoutedEventArgs routedEventArguments) => DialogResult = true;
}
