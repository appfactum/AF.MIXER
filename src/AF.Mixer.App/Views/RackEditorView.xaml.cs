using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Views;

/// <summary>
/// Editor von AF.Rack: Kopfleiste, Modul-Browser, Rack und Tastatur. Hier liegt nur, was die Ansicht selbst betrifft:
/// Ziehen aus dem Browser (Doppelklick setzt an der nächsten freien Stelle ein) und Zoom mit Strg+Mausrad.
/// </summary>
public partial class RackEditorView : UserControl
{
    private Point _browserPressPoint;
    private RackBrowserItemViewModel? _browserPressItem;

    /// <summary>Erzeugt die Ansicht.</summary>
    public RackEditorView() => InitializeComponent();

    private RackEditorViewModel? Editor => DataContext as RackEditorViewModel;

    // Browser: Klick wählt, Doppelklick setzt ein, Ziehen beginnt nach ein paar Pixeln.
    private void onBrowserItemMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: RackBrowserItemViewModel item } element)
        {
            return;
        }

        if (Editor is { } editor)
        {
            editor.SelectedBrowserItem = item;
        }

        if (e.ClickCount == 2)
        {
            item.AddCommand.Execute(null);
            _browserPressItem = null;
            e.Handled = true;
            return;
        }

        _browserPressItem = item;
        _browserPressPoint = e.GetPosition(element);
    }

    private void onBrowserItemMouseMove(object sender, MouseEventArgs e)
    {
        if (_browserPressItem is null || e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement element)
        {
            return;
        }

        Vector moved = e.GetPosition(element) - _browserPressPoint;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        RackBrowserItemViewModel item = _browserPressItem;
        _browserPressItem = null;
        DragDrop.DoDragDrop(element, new DataObject(RackCanvas.ModuleDragFormat, item.Type), DragDropEffects.Copy);
    }

    // Strg+Mausrad zoomt das Rack.
    private void onRackMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && Editor is { } editor)
        {
            editor.Zoom += e.Delta > 0 ? 0.1 : -0.1;
            e.Handled = true;
        }
    }
}
