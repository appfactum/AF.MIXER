using System.Windows;
using AF.Mixer.App.Controls;

namespace AF.Mixer.App.Views;

/// <summary>Dialog „Exportieren“: Format, Bereich, Lautheitsziel, Stems, Ziel.</summary>
public partial class ExportWindow : ChromeWindow
{
    /// <summary>Erzeugt den Dialog.</summary>
    public ExportWindow()
    {
        InitializeComponent();
    }

    private void ExportButton_Click(object sender, RoutedEventArgs routedEventArguments) => DialogResult = true;
}
