using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>
/// Arrangement-Ansicht. Code-Behind nur für Eingaben, die reine Darstellung betreffen:
/// Strg+Mausrad zoomt um die Mausposition, Umschalt+Mausrad blättert horizontal.
/// </summary>
public partial class ArrangementView : UserControl
{
    private const double WheelZoomFactor = 1.15;
    private const double WheelScrollViewportFraction = 0.15;

    /// <summary>Erzeugt die Ansicht.</summary>
    public ArrangementView()
    {
        InitializeComponent();
    }

    private System.Windows.Threading.DispatcherTimer? _externalLoopDragTimer;
    private bool _isExternalLoopDrag;
    private ViewModels.Launcher.LauncherSlotViewModel? _slotDropTarget;

    private ArrangementViewModel? ViewModel => DataContext as ArrangementViewModel;

    private void Ruler_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        if (ViewModel is not null)
        {
            ViewModel.ViewportWidthPixels = sizeChangedEventArguments.NewSize.Width;
        }
    }

    private MainViewModel? Main => Window.GetWindow(this)?.DataContext as MainViewModel;

    // Spuren per Ziehen am Spurkopf umordnen (gemeinsame Geste mit dem Mixer); hier gehört der Ausgang zur Stelle.
    private Controls.TrackMoveGesture TrackMove => _trackMove ??= new Controls.TrackMoveGesture(this, () => Main, () => RowsList, () => RowsScroller, isVertical: true, adoptRouting: true);

    private Controls.TrackMoveGesture? _trackMove;

    private void TrackHeader_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseArguments) => TrackMove.Press(sender, mouseArguments);

    private void TrackHeader_MouseMove(object sender, MouseEventArgs mouseArguments) => TrackMove.Move(sender, mouseArguments);

    private void TrackHeader_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs mouseArguments) => TrackMove.Release(sender, mouseArguments);

    private void TrackHeader_LostMouseCapture(object sender, MouseEventArgs mouseArguments) => TrackMove.LostCapture();

    // Breite der Spurköpfe am rechten Rand ziehen.
    private void TrackHeaderThumb_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs dragArguments)
    {
        if (Main is MainViewModel main)
        {
            main.TrackHeaderWidth += dragArguments.HorizontalChange;
        }
    }

    private void TrackHeaderThumb_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs dragArguments) => Main?.CommitTrackHeaderWidth();

    // Breite der Launcher-Spalte am rechten Rand ziehen.
    private void LauncherWidthThumb_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs dragArguments)
    {
        if (Main is MainViewModel main)
        {
            main.LauncherColumnWidth += dragArguments.HorizontalChange;
        }
    }

    private void LauncherWidthThumb_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs dragArguments) => Main?.CommitLauncherColumnWidth();

    // Solo im Spurkopf: schaltet das Solo aller anderen Spuren aus; mit Strg bleiben sie (mehrere Spuren solo).
    private void TrackSolo_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        if (sender is System.Windows.Controls.Primitives.ToggleButton { IsChecked: true, DataContext: TrackViewModel track }
            && (Keyboard.Modifiers & ModifierKeys.Control) == 0
            && Window.GetWindow(this)?.DataContext is MainViewModel main)
        {
            main.SoloOnly(track);
        }
    }

    private void LauncherSlot_MouseDoubleClick(object sender, MouseButtonEventArgs mouseArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel slot })
        {
            slot.EditCommand.Execute(null);
            mouseArguments.Handled = true;
        }
    }

    // Kopf einer Bus-Zeile angeklickt: die Geräte-Kette zeigt die Effekte dieses Busses (das Ereignis bleibt unverbraucht).
    private void BusRowHeader_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseArguments)
    {
        if (sender is FrameworkElement { DataContext: ArrangementBusRowViewModel { Channel.DeviceTarget: { } target } })
        {
            Main?.SelectMixerChannel(target);
        }
    }

    private Point _slotPressPosition;
    private ViewModels.Launcher.LauncherSlotViewModel? _pressedSlot;

    // Ein belegter Slot wird gezogen: in eine Spur des Arrangements oder auf einen anderen Slot (jeweils eine Kopie).
    // Ein Klick ohne Bewegung startet den Clip wie bisher.
    private void LauncherSlot_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseArguments)
    {
        _pressedSlot = sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel { HasClip: true } slot } ? slot : null;
        _slotPressPosition = mouseArguments.GetPosition(this);
    }

    private void LauncherSlot_PreviewMouseMove(object sender, MouseEventArgs mouseArguments)
    {
        if (_pressedSlot is not { Definition: { } filled } slot || mouseArguments.LeftButton != MouseButtonState.Pressed
            || sender is not FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel pressed } source || !ReferenceEquals(pressed, slot))
        {
            return;
        }

        Vector moved = mouseArguments.GetPosition(this) - _slotPressPosition;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _pressedSlot = null;
        ViewModel?.BeginLauncherClipDrag(filled.Clip);
        try
        {
            DragDrop.DoDragDrop(source, new DataObject(BrowserDragData.LauncherSlotFormat, slot), DragDropEffects.Copy);
        }
        finally
        {
            ViewModel?.EndLoopDrag();
            SetSlotDropTarget(null);
        }

        mouseArguments.Handled = true;
    }

    // Loop oder Datei aus dem Browser über einem Slot: Der Slot zeigt sich als Ziel, wenn der Loop auf diese Spur passt
    // (Audiospur: immer; Instrument-Spur: Loops mit Noten).
    private void LauncherSlot_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        // Ein anderer Slot wird gezogen: Ziel ist jeder andere Slot einer Spur derselben Art.
        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel overSlot } && BrowserDragData.LauncherSlot(dragEventArguments.Data) is { Definition: { } carried } sourceSlot)
        {
            ViewModel?.UpdateLoopDrag(null, 0.0);
            bool canCopy = !ReferenceEquals(sourceSlot, overSlot) && ViewModels.Launcher.ClipLauncherViewModel.CanReceive(overSlot, carried.Clip);
            SetSlotDropTarget(canCopy ? overSlot : null);
            dragEventArguments.Effects = canCopy ? DragDropEffects.Copy : DragDropEffects.None;
            dragEventArguments.Handled = true;
            return;
        }

        if (sender is not FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel slot } || Main is not { } main
            || BrowserDragData.LoopItem(dragEventArguments.Data, main) is not { } loop)
        {
            return;
        }

        // Über dem Slot gibt es weder Phantom-Clip noch Einfügemarke.
        ViewModel?.UpdateLoopDrag(null, 0.0);
        main.ClearNewTrackMark();
        bool fits = ViewModels.Loops.LoopBrowserViewModel.FitsSlot(loop, slot);
        SetSlotDropTarget(fits ? slot : null);
        dragEventArguments.Effects = fits ? DragDropEffects.Copy : DragDropEffects.None;
        dragEventArguments.Handled = true;
    }

    private void LauncherSlot_DragLeave(object sender, DragEventArgs dragEventArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel slot } && ReferenceEquals(_slotDropTarget, slot))
        {
            SetSlotDropTarget(null);
        }
    }

    private void LauncherSlot_Drop(object sender, DragEventArgs dragEventArguments)
    {
        SetSlotDropTarget(null);
        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel targetSlot } && Main is { } owner
            && BrowserDragData.LauncherSlot(dragEventArguments.Data) is { } sourceSlot)
        {
            owner.ClipLauncher.CopySlot(sourceSlot, targetSlot);
            dragEventArguments.Handled = true;
            return;
        }

        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSlotViewModel slot } && Main is { } main
            && BrowserDragData.LoopItem(dragEventArguments.Data, main) is { } loop)
        {
            EndExternalLoopDrag();
            main.Browser.Loops.EndDrag();
            _ = main.Browser.Loops.DropOnSlotAsync(loop, slot);
            dragEventArguments.Handled = true;
        }
    }

    private void SetSlotDropTarget(ViewModels.Launcher.LauncherSlotViewModel? slot)
    {
        if (ReferenceEquals(_slotDropTarget, slot))
        {
            return;
        }

        if (_slotDropTarget is not null)
        {
            _slotDropTarget.IsDropTarget = false;
        }

        _slotDropTarget = slot;
        if (slot is not null)
        {
            slot.IsDropTarget = true;
        }
    }

    // Szene umbenennen: F2 auf den Szenenknopf (oder Rechtsklick → Umbenennen).
    private void SceneButton_KeyDown(object sender, KeyEventArgs keyArguments)
    {
        if (keyArguments.Key == Key.F2 && sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSceneViewModel scene })
        {
            scene.BeginRenameCommand.Execute(null);
            keyArguments.Handled = true;
        }
    }

    // Eingabefeld erscheint: Fokus hinein, alles markiert.
    private void SceneNameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs visibilityArguments)
    {
        if (sender is TextBox { IsVisible: true } textBox)
        {
            textBox.Dispatcher.BeginInvoke(() =>
            {
                textBox.Focus();
                textBox.SelectAll();
            });
        }
    }

    private void SceneNameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs focusArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSceneViewModel scene })
        {
            scene.CommitRenameCommand.Execute(null);
        }
    }

    // Szene umbenennen: Doppelklick auf den Szenenknopf.
    private void SceneButton_MouseDoubleClick(object sender, MouseButtonEventArgs mouseArguments)
    {
        if (sender is FrameworkElement { DataContext: ViewModels.Launcher.LauncherSceneViewModel scene })
        {
            scene.BeginRenameCommand.Execute(null);
            mouseArguments.Handled = true;
        }
    }

    // Tempofeld der Tempospur: Enter übernimmt, Escape verwirft die Eingabe.
    private void TempoBox_KeyDown(object sender, KeyEventArgs keyArguments)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        if (keyArguments.Key == Key.Enter)
        {
            textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            textBox.SelectAll();
            keyArguments.Handled = true;
        }
        else if (keyArguments.Key == Key.Escape)
        {
            textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
            keyArguments.Handled = true;
        }
    }

    private void TrackNameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs focusArguments)
    {
        if (sender is FrameworkElement { DataContext: TrackViewModel track })
        {
            track.CommitRenameCommand.Execute(null);
        }
    }

    // Rechtsklick ins Lineal: Abschnitt an dieser Stelle bearbeiten oder einen einfügen.
    private void Ruler_ContextMenuRequestedAtBeat(object? sender, double beat)
    {
        if (DataContext is not ArrangementViewModel arrangement)
        {
            return;
        }

        IReadOnlyList<ViewModels.Menus.MenuEntryViewModel> entries = arrangement.SectionMenuAt(beat);
        if (entries.Count == 0)
        {
            return;
        }

        ContextMenu menu = new()
        {
            Style = (Style)FindResource("ContextMenu.Bound"),
            ItemsSource = entries,
            PlacementTarget = Ruler,
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
        };
        menu.IsOpen = true;
    }

    // Klang oder Datei aus dem Browser (oder dem Explorer) auf eine Spur ziehen: Klang der Spur ersetzen.
    private void TrackRow_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        // Clip aus dem Clip-Launcher: Spuren seiner Art zeigen ihn als Phantom an der Stelle, an der er landet.
        if (BrowserDragData.LauncherSlot(dragEventArguments.Data) is not null)
        {
            bool fits = ViewModel is { } slotArrangement && sender is FrameworkElement { DataContext: TrackViewModel slotTarget } slotRow
                && slotArrangement.UpdateLoopDrag(slotTarget, LaneBeatAt(slotRow, dragEventArguments), (dragEventArguments.KeyStates & DragDropKeyStates.AltKey) == 0);
            dragEventArguments.Effects = fits ? DragDropEffects.Copy : DragDropEffects.None;
            dragEventArguments.Handled = true;
            return;
        }

        // Loop aus dem Browser: Die Audiospur unter der Maus zeigt ihn als Phantom-Clip an der Stelle, an der er landet
        // (am Raster; mit Alt frei). Instrument-Spuren nehmen keine Loops auf.
        // An der oberen oder unteren Kante einer Zeile: Dort entsteht eine neue Spur zwischen den Spuren (Einfügemarke).
        if (Main is { } owner && sender is FrameworkElement { DataContext: TrackViewModel edgeTrack } edgeRow)
        {
            TrackDropPlacement edge = BrowserDragData.CanAddAsNewTrack(dragEventArguments.Data) ? EdgePlacement(edgeRow, dragEventArguments) : TrackDropPlacement.None;
            if (edge != TrackDropPlacement.None)
            {
                ViewModel?.UpdateLoopDrag(null, 0.0);
                WatchExternalLoopDrag(always: true);
                owner.ShowNewTrackMark(edgeTrack, edge);
                dragEventArguments.Effects = DragDropEffects.Copy;
                dragEventArguments.Handled = true;
                return;
            }

            owner.ClearNewTrackMark();
        }

        // Dasselbe gilt für Audio- und einspurige MIDI-Dateien aus dem Datei-Reiter oder dem Explorer: Für sie beginnt das
        // Phantom hier, sobald die Maus zum ersten Mal über einer Spur ist.
        if (ViewModel is { } arrangement && Main is { } main && sender is FrameworkElement { DataContext: TrackViewModel loopTarget } row
            && BrowserDragData.LoopItem(dragEventArguments.Data, main) is { } draggedLoop)
        {
            if (arrangement.LoopDrag is null)
            {
                main.Browser.Loops.BeginDrag(draggedLoop, BrowserDragData.IsSoundFile(dragEventArguments.Data));
                _isExternalLoopDrag = BrowserDragData.Loop(dragEventArguments.Data) is null;
            }

            WatchExternalLoopDrag();
            bool isSnapEnabled = (dragEventArguments.KeyStates & DragDropKeyStates.AltKey) == 0;
            bool isAccepted = arrangement.UpdateLoopDrag(loopTarget, LaneBeatAt(row, dragEventArguments), isSnapEnabled);
            if (isAccepted || arrangement.LoopDrag is not { IsSoundFile: true })
            {
                dragEventArguments.Effects = isAccepted ? DragDropEffects.Copy : DragDropEffects.None;
                dragEventArguments.Handled = true;
                return;
            }

            // WAV über einer Instrument-Spur: kein Clip, die Spur lädt die Datei als Klang (wie bisher).
        }

        dragEventArguments.Effects = BrowserDragData.CanAccept(dragEventArguments.Data) ? DragDropEffects.Copy : DragDropEffects.None;
        dragEventArguments.Handled = true;
    }

    // Die Maus verlässt die Zeile: Das Phantom verschwindet (die nächste Zeile zeigt es wieder).
    private void TrackRow_DragLeave(object sender, DragEventArgs dragEventArguments)
    {
        if (ViewModel is { LoopDrag: { Target: { } target } } arrangement && sender is FrameworkElement { DataContext: TrackViewModel track } row
            && ReferenceEquals(target, track))
        {
            Point position = dragEventArguments.GetPosition(row);
            if (position.X < 0 || position.Y < 0 || position.X >= row.ActualWidth || position.Y >= row.ActualHeight)
            {
                arrangement.UpdateLoopDrag(null, 0.0);
            }
        }

        if (Main is { } main && sender is FrameworkElement { DataContext: TrackViewModel { MoveDrop: not TrackDropPlacement.None } } markedRow && !main.IsTrackMoveActive)
        {
            Point position = dragEventArguments.GetPosition(markedRow);
            if (position.X < 0 || position.Y < 0 || position.X >= markedRow.ActualWidth || position.Y >= markedRow.ActualHeight)
            {
                main.ClearNewTrackMark();
            }
        }
    }

    // Dateien aus dem Explorer: Bricht der Nutzer das Ziehen ab oder verlässt er das Fenster, erfährt das Arrangement es
    // nur dadurch, dass keine Meldung mehr kommt – dann verschwindet das Phantom nach kurzer Zeit von selbst.
    private void WatchExternalLoopDrag(bool always = false)
    {
        if (!_isExternalLoopDrag && !always)
        {
            return;
        }

        _externalLoopDragTimer ??= CreateExternalLoopDragTimer();
        _externalLoopDragTimer.Stop();
        _externalLoopDragTimer.Start();
    }

    private System.Windows.Threading.DispatcherTimer CreateExternalLoopDragTimer()
    {
        System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(450) };
        timer.Tick += (_, _) =>
        {
            bool wasExternal = _isExternalLoopDrag;
            EndExternalLoopDrag();
            Main?.ClearNewTrackMark();
            if (wasExternal)
            {
                Main?.Browser.Loops.EndDrag();
            }
        };
        return timer;
    }

    private void EndExternalLoopDrag()
    {
        _externalLoopDragTimer?.Stop();
        _isExternalLoopDrag = false;
    }

    // Obere/untere Kante einer Zeile (je 9 px): Ablegen dort legt eine neue Spur vor bzw. hinter dieser Spur an.
    private static TrackDropPlacement EdgePlacement(FrameworkElement row, DragEventArgs dragEventArguments)
    {
        const double EdgeHeight = 9.0;
        double y = dragEventArguments.GetPosition(row).Y;
        return y < EdgeHeight ? TrackDropPlacement.Before
            : y > row.ActualHeight - EdgeHeight ? TrackDropPlacement.After
            : TrackDropPlacement.None;
    }

    // Schlag unter der Maus, gemessen an der Clip-Fläche der Zeile (links davon: ihr sichtbarer Anfang).
    private static double LaneBeatAt(FrameworkElement row, DragEventArgs dragEventArguments)
    {
        TrackLaneView? lane = FindLane(row);
        return lane is null ? 0.0 : lane.BeatAtPixel(Math.Max(0.0, dragEventArguments.GetPosition(lane).X));
    }

    private static TrackLaneView? FindLane(DependencyObject parent)
    {
        for (int index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, index);
            if (child is TrackLaneView lane)
            {
                return lane;
            }

            if (FindLane(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private void TrackRow_Drop(object sender, DragEventArgs dragEventArguments)
    {
        if (sender is not FrameworkElement { DataContext: TrackViewModel track } || Main is not MainViewModel main)
        {
            return;
        }

        // Clip aus dem Clip-Launcher: eine Kopie landet genau dort, wo das Phantom steht.
        if (BrowserDragData.LauncherSlot(dragEventArguments.Data) is { } launcherSlot)
        {
            double slotBeat = ViewModel?.LoopDrag is { Target: { } phantomTarget, StartBeat: var phantomBeat } && ReferenceEquals(phantomTarget, track)
                ? phantomBeat
                : LaneBeatAt((FrameworkElement)sender, dragEventArguments);
            ViewModel?.EndLoopDrag();
            ViewModels.Launcher.ClipLauncherViewModel.DropSlotOnTrack(launcherSlot, track, slotBeat);
            dragEventArguments.Handled = true;
            return;
        }

        // An der Kante abgelegt: neue Spur vor bzw. hinter dieser Spur (im selben Gruppenbus).
        TrackDropPlacement edge = BrowserDragData.CanAddAsNewTrack(dragEventArguments.Data) ? EdgePlacement((FrameworkElement)sender, dragEventArguments) : TrackDropPlacement.None;
        if (edge != TrackDropPlacement.None)
        {
            EndExternalLoopDrag();
            main.Browser.Loops.EndDrag();
            main.ClearNewTrackMark();
            main.SetNewTrackPlacement(track, edge);
            dragEventArguments.Handled = BrowserDragData.AddAsNewTrack(dragEventArguments.Data, main);
            return;
        }

        main.ClearNewTrackMark();
        if (BrowserDragData.LoopItem(dragEventArguments.Data, main) is { } loop
            && (track.IsAudioTrack || loop.HasMidi || !BrowserDragData.IsSoundFile(dragEventArguments.Data)))
        {
            // Ablegen genau dort, wo das Phantom steht.
            double startBeat = ViewModel?.LoopDrag is { Target: { } target, StartBeat: var beat } && ReferenceEquals(target, track)
                ? beat
                : LaneBeatAt((FrameworkElement)sender, dragEventArguments);
            EndExternalLoopDrag();
            main.Browser.Loops.EndDrag();
            _ = main.Browser.Loops.DropAsync(loop, track, startBeat);
            dragEventArguments.Handled = true;
            return;
        }

        EndExternalLoopDrag();
        main.Browser.Loops.EndDrag();

        dragEventArguments.Handled = BrowserDragData.ApplyToTrack(dragEventArguments.Data, main, track);
    }

        private void RootGrid_PreviewMouseWheel(object sender, MouseWheelEventArgs mouseWheelEventArguments)
    {
        if (ViewModel is null)
        {
            return;
        }

        double wheelDirection = Math.Sign(mouseWheelEventArguments.Delta);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            double mousePixelX = Math.Max(0.0, mouseWheelEventArguments.GetPosition(Ruler).X);
            ViewModel.ZoomAround(mousePixelX, wheelDirection > 0 ? WheelZoomFactor : 1.0 / WheelZoomFactor);
            mouseWheelEventArguments.Handled = true;
        }
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            ViewModel.ScrollByViewportFraction(-wheelDirection * WheelScrollViewportFraction);
            mouseWheelEventArguments.Handled = true;
        }
    }
}
