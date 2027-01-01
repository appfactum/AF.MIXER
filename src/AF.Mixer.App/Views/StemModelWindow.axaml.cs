using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels.Stems;

namespace AF.Mixer.App.Views;

/// <summary>
/// Dialog „Modell für Stems laden“; die Logik liegt im ViewModel. Schließt sich, sobald das ViewModel ein Modell
/// bereitgestellt hat oder abgebrochen wurde; „Wählen …“ zeigt hier den Dateidialog für eine eigene ONNX-Datei.
/// </summary>
public partial class StemModelWindow : ChromeWindow
{
    private readonly StemModelDialogViewModel _dialog;

    /// <summary>Erzeugt den Dialog.</summary>
    public StemModelWindow(StemModelDialogViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        InitializeComponent();
        _dialog = dialog;
        DataContext = dialog;
        dialog.CloseRequested += OnCloseRequested;
        dialog.ChooseCustomFile = () =>
        {
            if (new FileDialogService(LocalizationService.Instance).ShowOpenModelFileDialog(Title) is { } path)
            {
                dialog.SetCustomFile(path);
            }
        };
        Closing += (_, _) =>
        {
            // Schließen per Fenster-Knopf während des Ladens bricht es ab.
            if (dialog.IsDownloading)
            {
                dialog.CancelCommand.Execute(null);
            }
        };
        Closed += (_, _) => dialog.CloseRequested -= OnCloseRequested;
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        if (IsLoaded)
        {
            DialogResult = _dialog.Result;
        }
    }

    private void OnLicenseLink(object sender, RoutedEventArgs e)
    {
        if ((sender as StyledElement)?.DataContext is not ViewModels.Stems.StemModelDialogViewModel { LicenseUrl: { Length: > 0 } address })
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }

        e.Handled = true;
    }
}
