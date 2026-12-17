using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Views;

/// <summary>
/// Editor von AF.Rack: Kopfleiste, Modul-Browser und Rack. Hier liegt nur, was die Ansicht selbst betrifft: Ziehen aus
/// dem Browser (Doppelklick setzt an der nächsten freien Stelle ein), Zoom mit Strg+Mausrad und die Größe des sichtbaren
/// Bereichs, nach der sich das Rack richtet.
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

    // Sichtbarer Bereich ohne Rollbalken (immer abgezogen, damit ein erscheinender Balken die Breite nicht hin- und
    // herspringen lässt): Das Rack füllt ihn; liegen Module außerhalb, erscheinen Rollbalken.
    private void onRackScrollerSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is ScrollViewer scroller)
        {
            Rack.ViewportSize = new Size(
                Math.Max(0.0, scroller.ActualWidth - SystemParameters.VerticalScrollBarWidth - 1.0),
                Math.Max(0.0, scroller.ActualHeight - SystemParameters.HorizontalScrollBarHeight - 1.0));
        }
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
