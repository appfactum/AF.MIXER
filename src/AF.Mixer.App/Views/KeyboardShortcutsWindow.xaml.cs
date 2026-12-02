using System.Windows.Controls;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.App.Views;

/// <summary>Übersicht aller Tastenkürzel, nach Menüs gruppiert und durchsuchbar.</summary>
public partial class KeyboardShortcutsWindow : ChromeWindow
{
    private readonly IReadOnlyList<ShortcutListEntry> _shortcuts;

    /// <summary>Erzeugt die Übersicht.</summary>
    public KeyboardShortcutsWindow(IReadOnlyList<ShortcutListEntry> shortcuts)
    {
        InitializeComponent();
        _shortcuts = shortcuts;
        ApplyFilter(string.Empty);
        Loaded += (_, _) => FilterBox.Focus();
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs changeArguments) => ApplyFilter(FilterBox.Text.Trim());

    private void ApplyFilter(string filterText)
    {
        ShortcutGroups.ItemsSource = _shortcuts
            .Where(entry => filterText.Length == 0
                || entry.Title.Contains(filterText, StringComparison.CurrentCultureIgnoreCase)
                || entry.ShortcutText.Contains(filterText, StringComparison.CurrentCultureIgnoreCase)
                || entry.GroupTitle.Contains(filterText, StringComparison.CurrentCultureIgnoreCase))
            .GroupBy(entry => entry.GroupTitle)
            .ToList();
    }
}
