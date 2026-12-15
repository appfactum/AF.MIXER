using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AF.Mixer.App.Controls;
using AF.Mixer.App.Services;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Views;

/// <summary>
/// Spielplatz: Bühne mit Klangkörpern, Energie, Szenen und die Reiter Spielen · Loops · Sequenz, rechts der Browser mit
/// den Loops. Hier liegen die Mausgesten (Spielfläche, Platz-Karten ziehen und ablegen, Kontextmenüs, „+“ halten) und
/// das Übersetzen der Tasten; die Tastatur gibt das Hauptfenster über <see cref="TranslateKey"/> an das ViewModel.
/// </summary>
public partial class PlaygroundView : UserControl
{
    /// <summary>Datenformat für eine gezogene Platz-Karte (verschieben, mit Strg kopieren).</summary>
    private const string SlotFormat = "AF.Mixer.PlaygroundSlot";

    // „+“ länger als so lange gehalten: Aufbau statt +10 %.
    private static readonly TimeSpan HoldForBuildUp = TimeSpan.FromMilliseconds(400);

    private readonly DispatcherTimer _buildUpTimer;
    private PlaygroundKeyViewModel? _mouseKey;
    private PlaygroundSlotViewModel? _pressedSlot;
    private bool _wasDoubleClick;
    private Point _pressPoint;
    private bool _isEnergyUpPressed;

    /// <summary>Erzeugt die Ansicht.</summary>
    public PlaygroundView()
    {
        InitializeComponent();
        _buildUpTimer = new DispatcherTimer { Interval = HoldForBuildUp };
        _buildUpTimer.Tick += onBuildUpTimer;
    }

    private PlaygroundViewModel? ViewModel => DataContext as PlaygroundViewModel;

    /// <summary>
    /// Übersetzt eine WPF-Taste in den neutralen Namen des Spielplatzes („Y“, „F3“, „D4“, „PageUp“, „Enter“ …);
    /// null für Tasten, die der Spielplatz nicht kennt.
    /// </summary>
    public static string? TranslateKey(Key key) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString(),
        >= Key.F1 and <= Key.F9 => key.ToString(),
        >= Key.D1 and <= Key.D9 => key.ToString(),
        >= Key.NumPad1 and <= Key.NumPad9 => "D" + (key - Key.NumPad1 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
        Key.Space => "Space",
        Key.Tab => "Tab",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        Key.Enter => "Enter",
        Key.Left => "Left",
        Key.Right => "Right",
        Key.Up => "Up",
        Key.Down => "Down",
        Key.Delete => "Delete",
        Key.Back => "Back",
        _ => null,
    };

    // ===== Szenen =====

    private void Scene_MouseLeftButtonUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundSceneViewModel scene })
        {
            ViewModel?.StartScene(scene.Index);
            mouseEventArguments.Handled = true;
        }
    }

    // ===== Energie: „+“ kurz = +10 %, halten = Aufbau, loslassen = Drop =====

    private void EnergyUp_MouseDown(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        _isEnergyUpPressed = true;
        _buildUpTimer.Start();
        EnergyUpButton.CaptureMouse();
        mouseEventArguments.Handled = true;
    }

    private void EnergyUp_MouseUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        finishEnergyUp(isReleased: true);
        mouseEventArguments.Handled = true;
    }

    private void EnergyUp_LostMouseCapture(object sender, MouseEventArgs mouseEventArguments) => finishEnergyUp(isReleased: false);

    private void onBuildUpTimer(object? sender, EventArgs eventArguments)
    {
        _buildUpTimer.Stop();
        if (_isEnergyUpPressed)
        {
            ViewModel?.SetBuildingUp(true);
        }
    }

    private void finishEnergyUp(bool isReleased)
    {
        if (!_isEnergyUpPressed)
        {
            return;
        }

        _isEnergyUpPressed = false;
        bool wasHolding = !_buildUpTimer.IsEnabled;
        _buildUpTimer.Stop();
        if (EnergyUpButton.IsMouseCaptured)
        {
            EnergyUpButton.ReleaseMouseCapture();
        }

        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (viewModel.IsBuildingUp)
        {
            viewModel.SetBuildingUp(false);
        }
        else if (isReleased && !wasHolding)
        {
            viewModel.EnergyUpCommand.Execute(null);
        }
    }

    // ===== Bühne: Menü eines Klangkörpers =====

    private void Stage_BodyMenuRequested(object? sender, PlaygroundBodyViewModel body)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        LocalizationService localization = LocalizationService.Instance;
        ContextMenu menu = new() { PlacementTarget = Stage, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        if (TryFindResource("ContextMenu.Static") is Style menuStyle)
        {
            menu.Style = menuStyle;
        }

        menu.Items.Add(menuItem(localization["Play_MenuShowInstrument"], () => viewModel.ShowInstrumentCommand.Execute(body)));

        // „Loop leeren“: Untermenü mit den belegten Plätzen.
        MenuItem clearOne = menuItem(localization["Play_MenuClearLoop"], null);
        foreach (PlaygroundSlotViewModel slot in body.Slots.Where(candidate => candidate.HasLoop))
        {
            PlaygroundSlotViewModel target = slot;
            clearOne.Items.Add(menuItem(slot.KeyText + " · " + slot.Name, () => viewModel.ClearSlot(target)));
        }

        clearOne.IsEnabled = clearOne.Items.Count > 0;
        menu.Items.Add(clearOne);
        MenuItem clearAll = menuItem(localization["Play_MenuClearAll"], () => viewModel.ClearAllSlots(body));
        clearAll.IsEnabled = clearOne.IsEnabled;
        menu.Items.Add(clearAll);
        menu.Items.Add(new Separator());
        menu.Items.Add(menuItem(localization["Play_RemoveBody"], () => viewModel.RemoveBody(body)));
        menu.IsOpen = true;
    }

    private MenuItem menuItem(string header, Action? action)
    {
        MenuItem item = new() { Header = header };
        if (TryFindResource("MenuItem.Static") is Style itemStyle)
        {
            item.Style = itemStyle;
        }

        if (action is not null)
        {
            item.Click += (_, _) => action();
        }

        return item;
    }

    // ===== Tempo: Mausrad wie im Hauptfenster (Umschalt = 0,1 BPM) =====

    private void Tempo_PreviewMouseWheel(object sender, MouseWheelEventArgs wheelEventArguments)
    {
        if (Window.GetWindow(this)?.DataContext is MainViewModel main)
        {
            double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.1 : 1.0;
            main.ChangeTempo(main.Project.TempoBeatsPerMinute + (Math.Sign(wheelEventArguments.Delta) * step));
            wheelEventArguments.Handled = true;
        }
    }

    // ===== Spielfläche: Klick spielt, Ziehen gleitet, Höhe im Feld = Anschlag =====

    private void SurfaceKey_MouseDown(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundKeyViewModel key } element)
        {
            pressKey(key, element, mouseEventArguments);
            mouseEventArguments.Handled = true;
        }
    }

    private void SurfaceKey_MouseUp(object sender, MouseButtonEventArgs mouseEventArguments) => releaseMouseKey();

    private void SurfaceKey_MouseEnter(object sender, MouseEventArgs mouseEventArguments)
    {
        if (mouseEventArguments.LeftButton == MouseButtonState.Pressed && _mouseKey is not null
            && sender is FrameworkElement { DataContext: PlaygroundKeyViewModel key } element)
        {
            pressKey(key, element, mouseEventArguments);
        }
    }

    private void SurfaceKey_MouseLeave(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundKeyViewModel key } && ReferenceEquals(key, _mouseKey))
        {
            ViewModel?.PlayKey(key.Index, false);
            if (mouseEventArguments.LeftButton != MouseButtonState.Pressed)
            {
                _mouseKey = null;
            }
        }
    }

    private void pressKey(PlaygroundKeyViewModel key, FrameworkElement element, MouseEventArgs mouseEventArguments)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (_mouseKey is { } previous && !ReferenceEquals(previous, key))
        {
            viewModel.PlayKey(previous.Index, false);
        }

        // Oben im Feld kräftig, unten leise.
        double height = Math.Max(1.0, element.ActualHeight);
        double velocity = 0.3 + (0.7 * Math.Clamp(1.0 - (mouseEventArguments.GetPosition(element).Y / height), 0.0, 1.0));
        _mouseKey = key;
        viewModel.PlayKey(key.Index, true, velocity);
    }

    private void releaseMouseKey()
    {
        if (_mouseKey is { } key)
        {
            ViewModel?.PlayKey(key.Index, false);
            _mouseKey = null;
        }
    }

    // ===== Platz-Karten: Klick schaltet, Strg+Klick nur dieser, Doppelklick bearbeitet, Ziehen verschiebt =====

    private void SlotCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is not FrameworkElement { DataContext: PlaygroundSlotViewModel slot })
        {
            return;
        }

        _pressPoint = mouseEventArguments.GetPosition(this);
        _pressedSlot = slot;
        _wasDoubleClick = mouseEventArguments.ClickCount == 2;
    }

    private void SlotCard_MouseMove(object sender, MouseEventArgs mouseEventArguments)
    {
        if (sender is FrameworkElement { DataContext: PlaygroundSlotViewModel slot } element && ReferenceEquals(slot, _pressedSlot) && slot.HasLoop
            && isDragGesture(mouseEventArguments))
        {
            _pressedSlot = null;
            DragDrop.DoDragDrop(element, new DataObject(SlotFormat, slot), DragDropEffects.Move | DragDropEffects.Copy);
        }
    }

    private void SlotCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is not FrameworkElement { DataContext: PlaygroundSlotViewModel slot } || !ReferenceEquals(slot, _pressedSlot) || _wasDoubleClick)
        {
            _pressedSlot = null;
            return;
        }

        _pressedSlot = null;
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        // Klick öffnet den Loop im Editor daneben; Strg+Klick startet ihn allein (die anderen hören auf).
        if (slot.HasLoop && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            viewModel.ToggleSlot(slot, exclusive: true);
        }
        else
        {
            viewModel.EditSlot(slot);
        }

        mouseEventArguments.Handled = true;
    }

    private void SlotCard_MouseRightButtonUp(object sender, MouseButtonEventArgs mouseEventArguments)
    {
        if (sender is not FrameworkElement { DataContext: PlaygroundSlotViewModel slot } element || ViewModel is not { } viewModel)
        {
            return;
        }

        LocalizationService localization = LocalizationService.Instance;
        ContextMenu menu = new() { PlacementTarget = element, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        if (TryFindResource("ContextMenu.Static") is Style menuStyle)
        {
            menu.Style = menuStyle;
        }

        menu.Items.Add(menuItem(localization[slot.HasLoop ? "Play_SlotEdit" : "Play_SlotDraw"], () => viewModel.EditSlot(slot)));
        if (slot.HasLoop)
        {
            menu.Items.Add(menuItem(localization["Play_SlotMute"], () => viewModel.ToggleMuteSlotCommand.Execute(slot)));
            menu.Items.Add(menuItem(localization["Play_SlotEnergy"], () => viewModel.CycleEnergyThresholdCommand.Execute(slot)));
            menu.Items.Add(menuItem(localization["Play_SlotKeep"], () => viewModel.SaveToMyLoops(slot)));
            menu.Items.Add(new Separator());
            menu.Items.Add(menuItem(localization["Play_SlotClear"], () => viewModel.ClearSlot(slot)));
        }

        menu.IsOpen = true;
        mouseEventArguments.Handled = true;
    }

    private void SlotCard_DragOver(object sender, DragEventArgs dragEventArguments)
    {
        dragEventArguments.Effects = DragDropEffects.None;
        if (sender is FrameworkElement { DataContext: PlaygroundSlotViewModel slot })
        {
            if (dragEventArguments.Data.GetData(SlotFormat) is PlaygroundSlotViewModel source && !ReferenceEquals(source, slot) && ReferenceEquals(source.Body, slot.Body))
            {
                dragEventArguments.Effects = (dragEventArguments.KeyStates & DragDropKeyStates.ControlKey) != 0 ? DragDropEffects.Copy : DragDropEffects.Move;
            }
            else if (BrowserDragData.Loop(dragEventArguments.Data) is { IsAudio: true } || PlaygroundStage.AudioFiles(dragEventArguments.Data).Length > 0)
            {
                dragEventArguments.Effects = slot.Body.IsAudio ? DragDropEffects.Copy : DragDropEffects.None;
            }
            else if (BrowserDragData.Loop(dragEventArguments.Data) is { Generated: { } loop } && !slot.Body.IsAudio && loop.InstrumentKind.IsDrumKit() == slot.Body.IsDrumKit)
            {
                dragEventArguments.Effects = DragDropEffects.Copy;
            }
        }

        dragEventArguments.Handled = true;
    }

    private void SlotCard_Drop(object sender, DragEventArgs dragEventArguments)
    {
        if (sender is not FrameworkElement { DataContext: PlaygroundSlotViewModel slot } || ViewModel is not { } viewModel)
        {
            return;
        }

        if (dragEventArguments.Data.GetData(SlotFormat) is PlaygroundSlotViewModel source)
        {
            viewModel.MoveSlot(source, slot, isCopy: (dragEventArguments.KeyStates & DragDropKeyStates.ControlKey) != 0);
        }
        else if (PlaygroundStage.AudioFiles(dragEventArguments.Data) is { Length: > 0 } files)
        {
            viewModel.ImportAudioFiles(files, slot.Body, slot);
        }
        else if (PlaygroundAudioLoop.From(BrowserDragData.Loop(dragEventArguments.Data)) is { } audioLoop)
        {
            viewModel.DropAudioLoop(slot.Body, audioLoop, slot);
        }
        else if (BrowserDragData.Loop(dragEventArguments.Data) is { Generated: { } loop })
        {
            viewModel.DropLoop(slot.Body, loop, slot);
        }

        dragEventArguments.Handled = true;
    }

    private bool isDragGesture(MouseEventArgs mouseEventArguments)
    {
        if (mouseEventArguments.LeftButton != MouseButtonState.Pressed)
        {
            return false;
        }

        Vector distance = mouseEventArguments.GetPosition(this) - _pressPoint;
        return Math.Abs(distance.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(distance.Y) > SystemParameters.MinimumVerticalDragDistance;
    }
}
