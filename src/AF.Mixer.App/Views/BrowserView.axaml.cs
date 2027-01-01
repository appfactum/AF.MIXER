using System.Windows;
using System.Windows.Input;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>Browser: Klänge und Dateien; Einträge lassen sich auf Spuren ziehen.</summary>
public partial class BrowserView : WpfUserControl
{
    /// <summary>
    /// Browser im Spielplatz: nur Klänge und Loops mit eigenen Reitern (unabhängig vom Reiter des Browsers im
    /// Arrangement), ohne „Einfügen als“ und ohne die Knöpfe für Spuren; Klänge zieht man auf die Bühne.
    /// </summary>
    public static readonly StyledProperty<bool> IsPlaygroundModeProperty = DependencyProperty.Register<BrowserView, bool>(
        nameof(IsPlaygroundMode), new PropertyMetadata(false, (dependencyObject, _) => ((BrowserView)dependencyObject).applyPlaygroundMode()));

    private Point _dragStartPoint;

    /// <summary>Erzeugt die Ansicht.</summary>
    public BrowserView()
    {
        InitializeComponent();
    }

    /// <summary>Browser im Spielplatz (nur Klänge und Loops).</summary>
    public bool IsPlaygroundMode
    {
        get => (bool)GetValue(IsPlaygroundModeProperty);
        set => SetValue(IsPlaygroundModeProperty, value);
    }

    // Feste Sichtbarkeit statt der Bindung an den Reiter (der Reiter gilt weiter für den Browser im Arrangement).
    private void applyPlaygroundMode()
    {
        if (!IsPlaygroundMode)
        {
            return;
        }

        TabRow.Visibility = Visibility.Collapsed;
        PlaygroundTabRow.Visibility = Visibility.Visible;
        InsertAsRow.Visibility = Visibility.Collapsed;
        SoundCardButtons.Visibility = Visibility.Collapsed;
        StageDragHint.Visibility = Visibility.Visible;
        LoopInsertButton.Visibility = Visibility.Collapsed;
        LoopNewTrackButton.Visibility = Visibility.Collapsed;
        BodyDragHint.Visibility = Visibility.Visible;
        PluginsPanel.Visibility = Visibility.Collapsed;
        FilesPanel.Visibility = Visibility.Collapsed;
        applyPlaygroundTab();
    }

    // Reiter des Spielplatz-Browsers: Klänge oder Loops.
    private void applyPlaygroundTab()
    {
        bool showsSounds = PlaygroundSoundsTab.IsChecked == true;
        SoundsPanel.Visibility = showsSounds ? Visibility.Visible : Visibility.Collapsed;
        LoopsPanel.Visibility = showsSounds ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PlaygroundTab_Checked(object sender, RoutedEventArgs routedEventArguments)
    {
        // Beim Aufbau der Ansicht (InitializeComponent) ist der Spielplatz-Modus noch nicht gesetzt.
        if (IsPlaygroundMode)
        {
            applyPlaygroundTab();
        }
    }

    // Doppelklick auf einen Klang: im Arrangement auf die gewählte Spur (Tastenbindung der Zeile), im Spielplatz
    // stattdessen als neuer Klangkörper auf die Bühne – die Spur im Arrangement bleibt unberührt.
    private void SoundsPanel_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (!IsPlaygroundMode || mouseButtonEventArguments.ClickCount < 2
            || mouseButtonEventArguments.OriginalSource is not FrameworkElement { DataContext: SoundItemViewModel sound })
        {
            return;
        }

        mouseButtonEventArguments.Handled = true;
        if (Window.GetWindow(this)?.DataContext is MainViewModel main)
        {
            main.Playground.AddBodyFromSound(sound.Kind, sound.Preset.Identifier, sound.InstrumentData, sound.Name);
        }
    }

    // Doppelklick auf einen Loop: im Arrangement in die gewählte Spur, im Spielplatz stattdessen auf den gewählten
    // Klangkörper (nächster freier Platz).
    private void LoopsPanel_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (!IsPlaygroundMode || mouseButtonEventArguments.ClickCount < 2
            || mouseButtonEventArguments.OriginalSource is not FrameworkElement { DataContext: ViewModels.Loops.LoopItemViewModel loop })
        {
            return;
        }

        mouseButtonEventArguments.Handled = true;
        if (Window.GetWindow(this)?.DataContext is MainViewModel main)
        {
            if (ViewModels.Playground.PlaygroundAudioLoop.From(loop) is { } audioLoop)
            {
                main.Playground.DropAudioLoopOnSelectedBody(audioLoop);
            }
            else
            {
                main.Playground.DropLoopOnSelectedBody(loop.Generated);
            }
        }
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
            AF.Mixer.Model.DiagnosticsLog.Write("browser drag: start");
            DragDropEffects effects = DragDrop.DoDragDrop(source, data, DragDropEffects.Copy);
            AF.Mixer.Model.DiagnosticsLog.Write("browser drag: " + effects);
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
