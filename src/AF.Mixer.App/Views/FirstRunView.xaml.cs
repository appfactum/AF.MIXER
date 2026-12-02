using System.IO;
using System.Windows;
using System.Windows.Controls;
using AF.Mixer.ViewModels;
using Microsoft.Win32;

namespace AF.Mixer.App.Views;

/// <summary>Ersteinrichtung (über dem Fenster).</summary>
public partial class FirstRunView : UserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    public FirstRunView()
    {
        InitializeComponent();
    }

    private void ChooseWorkFolder_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        if (DataContext is not FirstRunViewModel firstRun)
        {
            return;
        }

        OpenFolderDialog folderDialog = new() { Multiselect = false };
        if (Directory.Exists(firstRun.WorkFolder))
        {
            folderDialog.InitialDirectory = firstRun.WorkFolder;
        }

        if (folderDialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            firstRun.WorkFolder = folderDialog.FolderName;
        }
    }
}
