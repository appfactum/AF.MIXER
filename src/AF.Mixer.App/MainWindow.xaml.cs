using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.App;

/// <summary>
/// Hauptfenster. Code-Behind nur für Bildwiederholung der Anzeigen, Computer-Tastatur, Tastenkürzel
/// (aus der Befehlstabelle des ViewModels) und das Aktualisieren der Menüs beim Öffnen.
/// </summary>
public partial class MainWindow : ChromeWindow
{
    private readonly List<KeyBinding> _generatedKeyBindings = [];
    private readonly ShortcutHintGesture _shortcutHintGesture = new();
    // Normale Priorität: Die Bildwiederholung der Anzeigen darf den Takt nicht verdrängen.
    private readonly System.Windows.Threading.DispatcherTimer _shortcutHintTimer = new(System.Windows.Threading.DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(50) };

    /// <summary>Erzeugt das Fenster.</summary>
    public MainWindow()
    {
        InitializeComponent();
        CompositionTarget.Rendering += RefreshDisplayedEngineState;
        Closed += (_, _) => CompositionTarget.Rendering -= RefreshDisplayedEngineState;
        DataContextChanged += OnDataContextChanged;
        _shortcutHintTimer.Tick += (_, _) => ShowShortcutHintsWhenHeld();
        // Ein Mausklick bricht ab: Alt+Klick und Alt+Ziehen bleiben, was sie sind.
        AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => CancelShortcutHints()), true);
    }

    /// <summary>Wurzel des Fensterinhalts; wird für die Oberflächengröße skaliert.</summary>
    public FrameworkElement ScaledRoot => ScaledRootGrid;

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.OldValue is MainViewModel oldViewModel)
        {
            oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            oldViewModel.CommandPalette.PropertyChanged -= OnCommandPalettePropertyChanged;
            oldViewModel.ClippingAnnounced -= OnClippingAnnounced;
        }

        if (changeArguments.NewValue is MainViewModel newViewModel)
        {
            newViewModel.PropertyChanged += OnViewModelPropertyChanged;
            newViewModel.CommandPalette.PropertyChanged += OnCommandPalettePropertyChanged;
            newViewModel.ClippingAnnounced += OnClippingAnnounced;
        }

        BindKeyboardShortcuts();
        ApplyDockHeight();
        ApplyRightPanelWidth();
        ApplyInspectorWidth();
        AttachInstrumentEditors(changeArguments.NewValue as MainViewModel);
        AttachRecordingWindows(changeArguments.NewValue as MainViewModel);
    }

    // Rechte Seite: Browser mit gespeicherter Breite, Coach mit fester Breite, sonst ausgeblendet.
    private void ApplyRightPanelWidth()
    {
        if (ViewModel is not MainViewModel mainViewModel)
        {
            return;
        }

        bool isResizable = mainViewModel.IsBrowserPanelVisible || mainViewModel.IsHistoryPanelVisible;
        RightPanelColumn.Width = isResizable
            ? new GridLength(mainViewModel.BrowserWidth)
            : mainViewModel.IsCoachPanelVisible ? new GridLength((double)FindResource("Size.Coach")) : new GridLength(0);
        RightPanelSplitter.Visibility = isResizable ? Visibility.Visible : Visibility.Collapsed;
    }

    // Linke Seite: Inspektor mit gespeicherter Breite; ausgeblendet ohne Breite.
    private void ApplyInspectorWidth()
    {
        if (ViewModel is not MainViewModel mainViewModel)
        {
            return;
        }

        InspectorColumn.Width = mainViewModel.IsInspectorVisible ? new GridLength(mainViewModel.InspectorWidth) : new GridLength(0);
    }

    private void InspectorSplitter_DragCompleted(object sender, DragCompletedEventArgs dragCompletedEventArguments)
    {
        if (ViewModel is MainViewModel mainViewModel)
        {
            mainViewModel.InspectorWidth = InspectorColumn.ActualWidth;
            ApplyInspectorWidth();
        }
    }

    private void RightPanelSplitter_DragCompleted(object sender, DragCompletedEventArgs dragCompletedEventArguments)
    {
        if (ViewModel is MainViewModel mainViewModel)
        {
            mainViewModel.BrowserWidth = RightPanelColumn.ActualWidth;
            ApplyRightPanelWidth();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs changeArguments)
    {
        switch (changeArguments.PropertyName)
        {
            case nameof(MainViewModel.KeyboardShortcuts):
                BindKeyboardShortcuts();
                break;
            case nameof(MainViewModel.DockHeight) or nameof(MainViewModel.SimpleMixHeight) or nameof(MainViewModel.IsDockVisible) or nameof(MainViewModel.IsSimpleMixVisible):
                ApplyDockHeight();
                break;
            case nameof(MainViewModel.BrowserWidth) or nameof(MainViewModel.IsBrowserPanelVisible) or nameof(MainViewModel.IsCoachPanelVisible)
                or nameof(MainViewModel.IsHistoryPanelVisible):
                ApplyRightPanelWidth();
                break;
            case nameof(MainViewModel.InspectorWidth) or nameof(MainViewModel.IsInspectorVisible):
                ApplyInspectorWidth();
                break;
            case null or "":
                ApplyDockHeight();
                ApplyRightPanelWidth();
                ApplyInspectorWidth();
                break;
        }
    }

    // Übersteuerung für Screenreader ansagen (Einstellungen → Barrierefreiheit).
    private void OnClippingAnnounced(object? sender, string announcement)
    {
        if ((UIElementAutomationPeer.FromElement(this) ?? UIElementAutomationPeer.CreatePeerForElement(this)) is AutomationPeer windowPeer)
        {
            windowPeer.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, announcement, "AF.Mixer.Clipping");
        }
    }

    // Die Zeile unter dem Arrangement: Dock oder einfacher Mix, beide mit ziehbarer (gespeicherter) Höhe.
    private void ApplyDockHeight()
    {
        if (ViewModel is MainViewModel mainViewModel)
        {
            DockRow.Height = new GridLength(mainViewModel.IsDockVisible ? mainViewModel.DockHeight : mainViewModel.SimpleMixHeight);
        }
    }

    private void DockSplitter_DragCompleted(object sender, DragCompletedEventArgs dragCompletedEventArguments)
    {
        if (ViewModel is MainViewModel mainViewModel)
        {
            if (mainViewModel.IsDockVisible)
            {
                mainViewModel.DockHeight = DockRow.ActualHeight;
            }
            else
            {
                mainViewModel.SimpleMixHeight = DockRow.ActualHeight;
            }

            ApplyDockHeight();
        }
    }

    // „Vollbild ↗“: der aktive Dock-Reiter im Vollbild (Mixer, Geräte-Kette, Piano-Roll).
    private void DockFullscreen_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        if (ViewModel is not MainViewModel mainViewModel)
        {
            return;
        }

        if (mainViewModel.IsDockPianoRollActive && mainViewModel.ShowEditorCommand.CanExecute(null))
        {
            mainViewModel.ShowEditorCommand.Execute(null);
        }
        else if (mainViewModel.IsDockDeviceChainActive)
        {
            mainViewModel.ShowDeviceChainFullscreenCommand.Execute(null);
        }
        else if (mainViewModel.IsDockAutomationActive)
        {
            mainViewModel.ShowAutomationCommand.Execute(null);
        }
        else
        {
            mainViewModel.ShowMixerCommand.Execute(null);
        }
    }

    private void ArrangementArea_PreviewMouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => ViewModel?.NotifyEditFocus(EditFocus.Arrangement);

    private void DockMixer_PreviewMouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => ViewModel?.NotifyEditFocus(EditFocus.Arrangement);

    // Mausrad auf dem Tempo: ±1 BPM, mit Umschalttaste ±0,1.
    private void Tempo_PreviewMouseWheel(object sender, MouseWheelEventArgs wheelEventArguments)
    {
        if (ViewModel is MainViewModel mainViewModel)
        {
            double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.1 : 1.0;
            mainViewModel.ChangeTempo(mainViewModel.Project.TempoBeatsPerMinute + (Math.Sign(wheelEventArguments.Delta) * step));
            wheelEventArguments.Handled = true;
        }
    }

    private void DockDevices_PreviewMouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => ViewModel?.NotifyEditFocus(EditFocus.DeviceChain);

    private void DockPianoRoll_PreviewMouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => ViewModel?.NotifyEditFocus(EditFocus.PianoRoll);

    // Klang oder Datei auf freie Fläche des Arrangements: neue Spur.
    private void ArrangementArea_Drop(object sender, DragEventArgs dragEventArguments)
    {
        if (!dragEventArguments.Handled && ViewModel is MainViewModel mainViewModel)
        {
            dragEventArguments.Handled = Services.BrowserDragData.AddAsNewTrack(dragEventArguments.Data, mainViewModel);
        }
    }

    // Strg+K öffnet die Befehlssuche: Fokus ins Suchfeld.
    private void OnCommandPalettePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs changeArguments)
    {
        if (changeArguments.PropertyName == nameof(CommandPaletteViewModel.IsOpen) && ViewModel?.CommandPalette.IsOpen == true && !CommandSearchBox.IsKeyboardFocusWithin)
        {
            Dispatcher.BeginInvoke(() =>
            {
                CommandSearchBox.Focus();
                CommandSearchBox.SelectAll();
            });
        }
    }

    private void CommandSearchBox_PreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if (ViewModel?.CommandPalette is not CommandPaletteViewModel palette)
        {
            return;
        }

        switch (keyEventArguments.Key)
        {
            case Key.Down:
                palette.MoveSelectionCommand.Execute(1);
                keyEventArguments.Handled = true;
                break;
            case Key.Up:
                palette.MoveSelectionCommand.Execute(-1);
                keyEventArguments.Handled = true;
                break;
            case Key.Enter:
                palette.ExecuteSelectedCommand.Execute(null);
                Keyboard.ClearFocus();
                FocusManager.SetFocusedElement(this, this);
                keyEventArguments.Handled = true;
                break;
            case Key.Escape:
                palette.CloseCommand.Execute(null);
                Keyboard.ClearFocus();
                keyEventArguments.Handled = true;
                break;
        }
    }

    private void CommandSearchBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs focusEventArguments)
    {
        if (ViewModel?.CommandPalette is CommandPaletteViewModel palette)
        {
            palette.IsOpen = true;
        }
    }

    private void CommandSearchBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs focusEventArguments)
    {
        // Klick in die Ergebnisliste behält die Liste offen; sonst schließen.
        if (ViewModel?.CommandPalette is CommandPaletteViewModel palette && !IsInside(focusEventArguments.NewFocus as DependencyObject, CommandResults))
        {
            palette.CloseCommand.Execute(null);
        }
    }

    private void CommandResults_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (ViewModel?.CommandPalette is CommandPaletteViewModel palette && CommandResults.SelectedItem is CommandPaletteEntry entry)
        {
            palette.ExecuteEntryCommand.Execute(entry);
        }
    }

    private static bool IsInside(DependencyObject? element, DependencyObject container)
    {
        for (DependencyObject? current = element; current is not null; current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, container))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTextInputFocused => Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    private static bool IsPlainKey() => (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0;

    private void BindKeyboardShortcuts()
    {
        foreach (KeyBinding generatedKeyBinding in _generatedKeyBindings)
        {
            InputBindings.Remove(generatedKeyBinding);
        }

        _generatedKeyBindings.Clear();
        if (ViewModel is not MainViewModel mainViewModel)
        {
            return;
        }

        foreach (KeyboardShortcutBinding shortcutBinding in mainViewModel.KeyboardShortcuts)
        {
            if (!Enum.TryParse(shortcutBinding.Shortcut.KeyName, out Key key))
            {
                continue;
            }

            // Kürzel ohne Strg/Alt (Leertaste, R, Entf …) dürfen beim Tippen in Textfeldern nicht auslösen.
            ICommand command = shortcutBinding.Shortcut.IsPlainKey
                ? new SuppressedWhileTypingCommand(shortcutBinding.Command, () => IsTextInputFocused)
                : shortcutBinding.Command;

            // Eigenschaften statt Konstruktor: der Konstruktor von KeyGesture lehnt Buchstaben ohne Zusatztaste ab.
            KeyBinding keyBinding = new() { Command = command, Key = key, Modifiers = ToModifierKeys(shortcutBinding.Shortcut.Modifiers) };
            InputBindings.Add(keyBinding);
            _generatedKeyBindings.Add(keyBinding);
        }
    }

    private static ShortcutModifiers ToShortcutModifiers(ModifierKeys modifierKeys)
    {
        ShortcutModifiers shortcutModifiers = ShortcutModifiers.None;
        if (modifierKeys.HasFlag(ModifierKeys.Control))
        {
            shortcutModifiers |= ShortcutModifiers.Control;
        }

        if (modifierKeys.HasFlag(ModifierKeys.Shift))
        {
            shortcutModifiers |= ShortcutModifiers.Shift;
        }

        if (modifierKeys.HasFlag(ModifierKeys.Alt))
        {
            shortcutModifiers |= ShortcutModifiers.Alt;
        }

        return shortcutModifiers;
    }

    private static ModifierKeys ToModifierKeys(ShortcutModifiers shortcutModifiers)
    {
        ModifierKeys modifierKeys = ModifierKeys.None;
        if (shortcutModifiers.HasFlag(ShortcutModifiers.Control))
        {
            modifierKeys |= ModifierKeys.Control;
        }

        if (shortcutModifiers.HasFlag(ShortcutModifiers.Shift))
        {
            modifierKeys |= ModifierKeys.Shift;
        }

        if (shortcutModifiers.HasFlag(ShortcutModifiers.Alt))
        {
            modifierKeys |= ModifierKeys.Alt;
        }

        return modifierKeys;
    }

    private void RefreshDisplayedEngineState(object? sender, EventArgs eventArguments) => ViewModel?.RefreshFromEngine();

    private void MainMenuBar_SubmenuOpened(object sender, RoutedEventArgs routedEventArguments)
    {
        // Inhalt beim Öffnen frisch erzeugen: „Rückgängig: …“, Häkchen, Spurliste und kontextabhängige Einträge.
        if (routedEventArguments.OriginalSource is MenuItem { DataContext: MenuEntryViewModel openedEntry })
        {
            openedEntry.RefreshDynamicChildren();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        TrackShortcutHintKey(keyEventArguments);
        // Einstellungen → Tastenkürzel: die nächste Tastenkombination wird aufgenommen statt ausgeführt.
        if (ViewModel is MainViewModel { SettingsPage.IsRecordingShortcut: true } recordingViewModel)
        {
            Key pressedKey = keyEventArguments.Key == Key.System ? keyEventArguments.SystemKey : keyEventArguments.Key;
            keyEventArguments.Handled = recordingViewModel.SettingsPage.HandleRecordedKey(pressedKey.ToString(), ToShortcutModifiers(Keyboard.Modifiers));
            return;
        }

        // Spielplatz: die Tastatur spielt die Bühne (Y … K, Leertaste, Tab, F1–F8, 1–9, Bild auf/ab, Strg+R).
        if (ViewModel is MainViewModel { IsPlaygroundActive: true } playgroundOwner && !IsTextInputFocused
            && (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) == 0
            && Views.PlaygroundView.TranslateKey(keyEventArguments.Key) is { } playgroundKey
            && playgroundOwner.Playground.HandleKeyDown(playgroundKey, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), Keyboard.Modifiers.HasFlag(ModifierKeys.Control), keyEventArguments.IsRepeat))
        {
            keyEventArguments.Handled = true;
            return;
        }

        if (ViewModel is not MainViewModel mainViewModel || !IsPlainKey() || IsTextInputFocused)
        {
            return;
        }

        // Computer-Tastatur als Klavier: nur Tasten ohne Strg/Alt – Tastenkürzel bleiben erhalten.
        if (mainViewModel.HandleComputerKeyDown(keyEventArguments.Key.ToString()))
        {
            keyEventArguments.Handled = true;
            return;
        }

        // Leertaste startet/stoppt immer – auch wenn gerade ein Knopf den Fokus hat (der würde sonst erneut klicken).
        if (keyEventArguments.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && !IsMenuOpen())
        {
            if (mainViewModel.TogglePlaybackCommand.CanExecute(null))
            {
                mainViewModel.TogglePlaybackCommand.Execute(null);
            }

            keyEventArguments.Handled = true;
        }
    }

    private bool IsMenuOpen() => MainMenuBar.Items.OfType<object>()
        .Select(item => MainMenuBar.ItemContainerGenerator.ContainerFromItem(item))
        .OfType<MenuItem>()
        .Any(menuItem => menuItem.IsSubmenuOpen);

    private void Window_PreviewKeyUp(object sender, KeyEventArgs keyEventArguments)
    {
        if (IsAltKey(keyEventArguments))
        {
            _shortcutHintTimer.Stop();
            bool wasShowing = _shortcutHintGesture.AltReleased();
            ShortcutHints.Hide();
            if (wasShowing)
            {
                // Sonst spränge beim Loslassen der Fokus in die Menüleiste.
                keyEventArguments.Handled = true;
                return;
            }
        }

        if (ViewModel is MainViewModel { IsPlaygroundActive: true } playgroundOwner
            && Views.PlaygroundView.TranslateKey(keyEventArguments.Key) is { } playgroundKey
            && playgroundOwner.Playground.HandleKeyUp(playgroundKey))
        {
            keyEventArguments.Handled = true;
            return;
        }

        if (ViewModel is MainViewModel mainViewModel)
        {
            keyEventArguments.Handled = mainViewModel.HandleComputerKeyUp(keyEventArguments.Key.ToString());
        }
    }

    private void Window_Deactivated(object? sender, EventArgs eventArguments)
    {
        CancelShortcutHints();
        ViewModel?.ReleaseComputerKeyboard();
        ViewModel?.Playground.ReleaseKeyboard();
    }

    private static bool IsAltKey(KeyEventArgs keyEventArguments)
        => (keyEventArguments.Key == Key.System ? keyEventArguments.SystemKey : keyEventArguments.Key) is Key.LeftAlt or Key.RightAlt;

    // Alt allein gedrückt halten blendet die Tastenkürzel ein; jede andere Taste bricht ab (auch AltGr = Strg+Alt).
    private void TrackShortcutHintKey(KeyEventArgs keyEventArguments)
    {
        if (ViewModel is not MainViewModel { AppSettings.ShowShortcutHints: true, SettingsPage.IsRecordingShortcut: false })
        {
            return;
        }

        if (IsAltKey(keyEventArguments) && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            // Auch Tastenwiederholungen zählen (die Erkennung ignoriert sie, solange sie schon wartet oder zeigt):
            // so hängt nichts daran, ob der allererste Tastendruck hier ankommt.
            _shortcutHintGesture.AltPressed(Environment.TickCount64);
            if (!_shortcutHintGesture.IsShowing)
            {
                _shortcutHintTimer.Start();
            }

            return;
        }

        CancelShortcutHints();
    }

    private void ShowShortcutHintsWhenHeld()
    {
        if (!_shortcutHintGesture.IsWaiting || (Keyboard.Modifiers & ModifierKeys.Alt) == 0)
        {
            _shortcutHintTimer.Stop();
            if (!_shortcutHintGesture.IsShowing)
            {
                _shortcutHintGesture.Cancel();
            }

            return;
        }

        if (_shortcutHintGesture.Tick(Environment.TickCount64) && ViewModel is MainViewModel mainViewModel)
        {
            _shortcutHintTimer.Stop();
            // Wie die Super-Tipps: zuerst die Befehlskennung am Element (auch an Umschaltern ohne Command), sonst sein Command.
            ShortcutHints.Show(ScaledRootGrid, element =>
            {
                string commandIdentifier = Services.ContextHelp.GetCommandId(element);
                return commandIdentifier.Length > 0
                    ? mainViewModel.ShortcutTextForIdentifier(commandIdentifier)
                    : element is ICommandSource commandSource ? mainViewModel.ShortcutTextFor(commandSource.Command) : string.Empty;
            });
        }
    }

    private void CancelShortcutHints()
    {
        _shortcutHintTimer.Stop();
        _shortcutHintGesture.Cancel();
        ShortcutHints.Hide();
    }

    /// <summary>Leitet einen Befehl weiter, sperrt ihn aber, solange in ein Textfeld getippt wird.</summary>
    private sealed class SuppressedWhileTypingCommand(ICommand innerCommand, Func<bool> isTyping) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => innerCommand.CanExecuteChanged += value;
            remove => innerCommand.CanExecuteChanged -= value;
        }

        public bool CanExecute(object? parameter) => !isTyping() && innerCommand.CanExecute(parameter);

        public void Execute(object? parameter) => innerCommand.Execute(parameter);
    }
}
