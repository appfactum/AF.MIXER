using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>Browser: Klänge und Dateien; Einträge lassen sich auf Spuren ziehen.</summary>
public partial class BrowserView : UserControl
{
    /// <summary>
    /// Nur den Bereich Loops zeigen (Spielplatz): ohne Reiter und ohne „Einfügen als“; die übrigen Bereiche bleiben
    /// verborgen, unabhängig vom Reiter des Browsers im Arrangement.
    /// </summary>
    public static readonly DependencyProperty IsLoopsOnlyProperty = DependencyProperty.Register(
        nameof(IsLoopsOnly), typeof(bool), typeof(BrowserView), new PropertyMetadata(false, (dependencyObject, _) => ((BrowserView)dependencyObject).applyLoopsOnly()));

    private Point _dragStartPoint;

    /// <summary>Erzeugt die Ansicht.</summary>
    public BrowserView()
    {
        InitializeComponent();
    }

    /// <summary>Nur den Bereich Loops zeigen.</summary>
    public bool IsLoopsOnly
    {
        get => (bool)GetValue(IsLoopsOnlyProperty);
        set => SetValue(IsLoopsOnlyProperty, value);
    }

    // Feste Sichtbarkeit statt der Bindung an den Reiter (der Reiter gilt weiter für den Browser im Arrangement).
    private void applyLoopsOnly()
    {
        if (!IsLoopsOnly)
        {
            return;
        }

        TabRow.Visibility = Visibility.Collapsed;
        InsertAsRow.Visibility = Visibility.Collapsed;
        SoundsPanel.Visibility = Visibility.Collapsed;
        PluginsPanel.Visibility = Visibility.Collapsed;
        FilesPanel.Visibility = Visibility.Collapsed;
        LoopsPanel.Visibility = Visibility.Visible;
    }

    private void Item_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
        => _dragStartPoint = mouseButtonEventArguments.GetPosition(this);

    private void SoundItem_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: SoundItemViewModel sound } element && IsDragGesture(mouseEventArguments))
        {
            RunDrag(element, new DataObject(BrowserDragData.SoundFormat, sound));
        }
    }

    // Gespeicherte Kette ziehen: auf eine Spur oder in die Geräte-Kette.
    private void ChainItem_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.PluginBrowser.EffectChainItemViewModel chain } element && IsDragGesture(mouseEventArguments))
        {
            RunDrag(element, new DataObject(BrowserDragData.ChainFormat, chain));
        }
    }

    // Ein Effekt aus der Geräte-Kette über dem Browser: Im Reiter „Plugins“ wird er als eigene Kette gespeichert
    // (mit Umschalt die ganze Kette seiner Spur). Rahmen und Hinweis zeigen es.
    private void Browser_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        if (dragEventArguments.Data.GetData(BrowserDragData.EffectFormat) is not ViewModels.Devices.EffectViewModel effect || DataContext is not BrowserViewModel browser)
        {
            return;
        }

        bool wholeChain = (dragEventArguments.KeyStates & DragDropKeyStates.ShiftKey) != 0;
        dragEventArguments.Effects = browser.UpdateEffectDropHover(effect, wholeChain) ? DragDropEffects.Copy : DragDropEffects.None;
        dragEventArguments.Handled = true;
    }

    private void Browser_DragLeave(object sender, DragEventArgs dragEventArguments)
    {
        Point position = dragEventArguments.GetPosition(this);
        if (position.X < 0 || position.Y < 0 || position.X >= ActualWidth || position.Y >= ActualHeight)
        {
            (DataContext as BrowserViewModel)?.ClearDropHint();
        }
    }

    private void Browser_Drop(object sender, DragEventArgs dragEventArguments)
    {
        if (dragEventArguments.Data.GetData(BrowserDragData.EffectFormat) is ViewModels.Devices.EffectViewModel effect && DataContext is BrowserViewModel browser)
        {
            browser.DropEffect(effect, (dragEventArguments.KeyStates & DragDropKeyStates.ShiftKey) != 0);
            dragEventArguments.Handled = true;
        }
    }

    private void PluginItem_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.PluginBrowser.PluginItemViewModel plugin } element && IsDragGesture(mouseEventArguments))
        {
            RunDrag(element, new DataObject(BrowserDragData.PluginFormat, plugin));
        }
    }

    // Loop ziehen: Das Arrangement zeigt ihn während des Ziehens als Phantom-Clip auf der Audiospur unter der Maus.
    private void LoopItem_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.Loops.LoopItemViewModel loop } element && IsDragGesture(mouseEventArguments)
            && Window.GetWindow(this)?.DataContext is MainViewModel main)
        {
            main.Browser.Loops.BeginDrag(loop);
            RunDrag(element, new DataObject(BrowserDragData.LoopFormat, loop));
        }
    }

    private void FileItem_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: FileEntryViewModel { IsFolder: false } file } element && IsDragGesture(mouseEventArguments))
        {
            // Audio- und MIDI-Dateien zeigt das Arrangement beim Ziehen als Phantom-Clip (es beginnt damit, sobald die Maus
            // über einer Spur ist); hier endet das Phantom in jedem Fall.
            RunDrag(element, new DataObject(BrowserDragData.FileFormat, file));
        }
    }

    // Zieht einen Eintrag; danach verschwinden Phantom-Clip und Einfügemarke in jedem Fall (abgelegt oder abgebrochen).
    private void RunDrag(FrameworkElement source, DataObject data)
    {
        MainViewModel? main = Window.GetWindow(this)?.DataContext as MainViewModel;

        // Solange gezogen wird: Fenster abdunkeln, Browser und alle passenden Ablageflächen bleiben hell und gerahmt.
        BrowserDragOverlay? overlay = BrowserDragOverlay.Begin(this, BrowserDragOverlay.KindOf(data));
        try
        {
            DragDrop.DoDragDrop(source, data, DragDropEffects.Copy);
        }
        finally
        {
            overlay?.Dispose();
            main?.Browser.Loops.EndDrag();
            main?.ClearNewTrackMark();
        }
    }

    private bool IsDragGesture(MouseEventArgs mouseEventArguments)
    {
        if (mouseEventArguments.LeftButton != MouseButtonState.Pressed)
        {
            return false;
        }

        Vector distance = mouseEventArguments.GetPosition(this) - _dragStartPoint;
        return Math.Abs(distance.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(distance.Y) > SystemParameters.MinimumVerticalDragDistance;
    }
}
