using System.Windows;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;

namespace AF.Mixer.App.Views;

/// <summary>Ja/Nein-Rückfrage. „Nein“ ist vorausgewählt, damit Eingabe nichts versehentlich löscht.</summary>
public partial class ConfirmWindow : ChromeWindow
{
    /// <summary>Erzeugt die Rückfrage.</summary>
    /// <param name="title">Fenstertitel.</param>
    /// <param name="message">Text der Rückfrage.</param>
    /// <param name="isNotice">True: nur eine Meldung zum Bestätigen (ein Knopf „OK“).</param>
    public ConfirmWindow(string title, string message, bool isNotice = false)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        if (isNotice)
        {
            NoButton.Visibility = Visibility.Collapsed;
            YesButton.Content = LocalizationService.Instance["Dialog_Ok"];
            YesButton.IsDefault = true;
            YesButton.IsCancel = true;
        }
    }

    private void YesButton_Click(object sender, RoutedEventArgs routedEventArguments) => DialogResult = true;
}
