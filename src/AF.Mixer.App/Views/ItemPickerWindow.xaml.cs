using System.Windows;
using AF.Mixer.App.Controls;
using System.Windows.Controls;
using System.Windows.Input;

namespace AF.Mixer.App.Views;

/// <summary>Auswahl aus einer Liste mit Suchfeld (Voices einer DX7-Bank, Presets einer SoundFont).</summary>
public partial class ItemPickerWindow : ChromeWindow
{
    private readonly IReadOnlyList<string> _items;

    /// <summary>Erzeugt den Dialog.</summary>
    public ItemPickerWindow(string title, IReadOnlyList<string> items, int initiallySelectedIndex)
    {
        InitializeComponent();
        _items = items;
        Title = title;
        ApplyFilter(string.Empty);
        if (initiallySelectedIndex >= 0 && initiallySelectedIndex < items.Count)
        {
            ItemList.SelectedIndex = initiallySelectedIndex;
            ItemList.ScrollIntoView(ItemList.SelectedItem);
        }
    }

    /// <summary>Position des gewählten Eintrags in der ursprünglichen Liste.</summary>
    public int SelectedItemIndex { get; private set; } = -1;

    private void ApplyFilter(string filterText)
    {
        ItemList.ItemsSource = _items
            .Select((itemText, itemIndex) => new PickerItem(itemIndex, itemText))
            .Where(item => filterText.Length == 0 || item.Text.Contains(filterText, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        if (ItemList.Items.Count > 0 && ItemList.SelectedIndex < 0)
        {
            ItemList.SelectedIndex = 0;
        }
    }

    private void Accept()
    {
        if (ItemList.SelectedItem is PickerItem selectedItem)
        {
            SelectedItemIndex = selectedItem.Index;
            DialogResult = true;
        }
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs textChangedEventArguments) => ApplyFilter(FilterBox.Text.Trim());

    private void FilterBox_PreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        // Pfeiltasten im Suchfeld bewegen die Auswahl in der Liste.
        if (keyEventArguments.Key is Key.Down or Key.Up && ItemList.Items.Count > 0)
        {
            int direction = keyEventArguments.Key == Key.Down ? 1 : -1;
            ItemList.SelectedIndex = Math.Clamp(ItemList.SelectedIndex + direction, 0, ItemList.Items.Count - 1);
            ItemList.ScrollIntoView(ItemList.SelectedItem);
            keyEventArguments.Handled = true;
        }
    }

    private void ItemList_MouseDoubleClick(object sender, MouseButtonEventArgs mouseButtonEventArguments) => Accept();

    private void OkButton_Click(object sender, RoutedEventArgs routedEventArguments) => Accept();

    private sealed record PickerItem(int Index, string Text)
    {
        public override string ToString() => Text;
    }
}
