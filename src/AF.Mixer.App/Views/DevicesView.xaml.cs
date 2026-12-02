using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;

namespace AF.Mixer.App.Views;

/// <summary>Geräte-Kette im Dock. Ein im Inspektor angeklickter Effekt wird in den sichtbaren Bereich gerollt.</summary>
public partial class DevicesView : UserControl
{
    private DevicesViewModel? _observedDevices;

    /// <summary>Erzeugt die Ansicht.</summary>
    public DevicesView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_observedDevices is not null)
            {
                _observedDevices.PropertyChanged -= OnDevicesPropertyChanged;
            }

            _observedDevices = DataContext as DevicesViewModel;
            if (_observedDevices is not null)
            {
                _observedDevices.PropertyChanged += OnDevicesPropertyChanged;
            }
        };
    }

    // Doppelklick auf den Kopf der Instrument-Karte öffnet das Instrument-Fenster.
    private void InstrumentCardHeader_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs mouseEventArguments)
    {
        if (mouseEventArguments.ClickCount == 2 && sender is FrameworkElement { DataContext: InstrumentCardViewModel card } && card.OpenWindowCommand?.CanExecute(null) == true)
        {
            card.OpenWindowCommand.Execute(null);
            mouseEventArguments.Handled = true;
        }
    }

    private void OnDevicesPropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName == nameof(DevicesViewModel.HighlightedEffect) && _observedDevices?.HighlightedEffect is EffectViewModel effect)
        {
            // Nach dem Umschalten auf den Reiter ist das Layout erst im nächsten Durchlauf fertig.
            Dispatcher.BeginInvoke(() => FindEffectElement(this, effect)?.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void PluginDropZone_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        bool canAccept = BrowserDragData.FitsChain(dragEventArguments.Data);
        dragEventArguments.Effects = canAccept ? DragDropEffects.Copy : DragDropEffects.None;
        if (sender is System.Windows.Controls.Border zone)
        {
            zone.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty, canAccept ? "Brush.Accent" : "Brush.Border");
        }

        dragEventArguments.Handled = true;
    }

    private void PluginDropZone_DragLeave(object sender, DragEventArgs dragEventArguments)
    {
        if (sender is System.Windows.Controls.Border zone)
        {
            zone.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty, "Brush.Border");
        }
    }

    private void PluginDropZone_Drop(object sender, DragEventArgs dragEventArguments)
    {
        PluginDropZone_DragLeave(sender, dragEventArguments);
        if (Window.GetWindow(this)?.DataContext is MainViewModel main && _observedDevices?.SelectedTarget is DeviceTargetViewModel target)
        {
            dragEventArguments.Handled = BrowserDragData.ApplyPluginToTarget(dragEventArguments.Data, main, target);
        }
    }

    private static FrameworkElement? FindEffectElement(DependencyObject parent, EffectViewModel effect)
    {
        for (int childIndex = 0; childIndex < VisualTreeHelper.GetChildrenCount(parent); childIndex++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, childIndex);
            if (child is FrameworkElement { Name: "EffectCard", DataContext: EffectViewModel candidate } element && ReferenceEquals(candidate, effect))
            {
                return element;
            }

            if (FindEffectElement(child, effect) is FrameworkElement found)
            {
                return found;
            }
        }

        return null;
    }

    // ---- Effekte per Ziehen umordnen ----

    private const string EffectDragFormat = BrowserDragData.EffectFormat;
    private Point? _effectDragStart;

    private void EffectDragHandle_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseEventArguments)
        => _effectDragStart = mouseEventArguments.GetPosition(this);

    private void EffectDragHandle_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (_effectDragStart is not Point start || mouseEventArguments.LeftButton != MouseButtonState.Pressed
            || sender is not FrameworkElement { DataContext: EffectViewModel effect } handle)
        {
            return;
        }

        Vector distance = mouseEventArguments.GetPosition(this) - start;
        if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _effectDragStart = null;
        // „Kopieren“ erlaubt dem Browser, den Effekt (mit Umschalt: die ganze Kette) als eigene Kette zu speichern.
        try
        {
            DragDrop.DoDragDrop(handle, new DataObject(EffectDragFormat, effect), DragDropEffects.Move | DragDropEffects.Copy);
        }
        finally
        {
            (Window.GetWindow(this)?.DataContext as MainViewModel)?.Browser.ClearDropHint();
        }
    }

    private void EffectCard_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        bool canDrop = sender is FrameworkElement { DataContext: EffectViewModel destination }
            && dragEventArguments.Data.GetData(EffectDragFormat) is EffectViewModel dragged
            && dragged.CanMoveTo(destination);
        dragEventArguments.Effects = canDrop ? DragDropEffects.Move : DragDropEffects.None;
        if (sender is Border card)
        {
            card.Opacity = canDrop ? 0.6 : 1.0;
        }

        if (dragEventArguments.Data.GetDataPresent(EffectDragFormat))
        {
            dragEventArguments.Handled = true;
        }
    }

    private void EffectCard_DragLeave(object sender, DragEventArgs dragEventArguments)
    {
        if (sender is Border card)
        {
            card.ClearValue(OpacityProperty);
        }
    }

    private void EffectCard_Drop(object sender, DragEventArgs dragEventArguments)
    {
        EffectCard_DragLeave(sender, dragEventArguments);
        if (sender is FrameworkElement { DataContext: EffectViewModel destination }
            && dragEventArguments.Data.GetData(EffectDragFormat) is EffectViewModel dragged)
        {
            dragged.MoveTo(destination);
            dragEventArguments.Handled = true;
        }
    }
}
