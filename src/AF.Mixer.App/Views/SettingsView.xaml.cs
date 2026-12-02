using System.Windows;
using System.Windows.Controls;
using AF.Mixer.ViewModels;
using Microsoft.Win32;

namespace AF.Mixer.App.Views;

/// <summary>Einstellungsseite.</summary>
public partial class SettingsView : UserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    public SettingsView()
    {
        InitializeComponent();
    }

    private void AddLoopFolder_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        OpenFolderDialog folderDialog = new() { Multiselect = false };
        if (folderDialog.ShowDialog(Window.GetWindow(this)) == true && DataContext is MainViewModel main)
        {
            main.SettingsPage.AddLoopFolderCommand.Execute(folderDialog.FolderName);
        }
    }

    private void ChooseProjectsFolder_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        OpenFolderDialog folderDialog = new() { Multiselect = false };
        if (folderDialog.ShowDialog(Window.GetWindow(this)) == true && DataContext is MainViewModel main)
        {
            main.SettingsPage.ProjectsFolder = folderDialog.FolderName;
        }
    }

    private void AddPluginFolder_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        OpenFolderDialog folderDialog = new() { Multiselect = false };
        if (folderDialog.ShowDialog(Window.GetWindow(this)) == true && DataContext is MainViewModel main)
        {
            main.SettingsPage.AddPluginFolderCommand.Execute(folderDialog.FolderName);
        }
    }

    private void AddFolder_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        OpenFolderDialog folderDialog = new() { Multiselect = false };
        if (folderDialog.ShowDialog(Window.GetWindow(this)) == true && DataContext is MainViewModel main)
        {
            main.SettingsPage.AddSoundFolderCommand.Execute(folderDialog.FolderName);
        }
    }
}
