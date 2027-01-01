using System.Windows;
using System.Windows.Input;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.App.Services;

/// <summary>Belegt ein Fenster mit den Tastenkürzeln der Befehlstabelle (Hauptfenster und ausgelagerter Mixer).</summary>
/// <param name="window">Fenster, das die Kürzel bekommt.</param>
internal sealed class WindowShortcuts(Window window)
{
    private readonly List<ShortcutBinding> _keyBindings = [];
    private static readonly ConditionalWeakTable<Window, WindowShortcuts> s_shortcutsByWindow = [];
    private bool _isAttached;

    /// <summary>True, solange in ein Textfeld getippt wird.</summary>
    internal static bool IsTextInputFocused => Keyboard.FocusedElement is TextBoxBase or ComboBox { IsEditable: true };

    /// <summary>Ersetzt die bisherige Belegung.</summary>
    internal void Bind(IReadOnlyList<KeyboardShortcutBinding> shortcutBindings)
    {
        if (!_isAttached)
        {
            _isAttached = true;
            s_shortcutsByWindow.Add(window, this);
            window.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, onKeyDown);
        }

        _keyBindings.Clear();
        foreach (KeyboardShortcutBinding shortcutBinding in shortcutBindings)
        {
            if (!Enum.TryParse(shortcutBinding.Shortcut.KeyName, out Key key))
            {
                continue;
            }

            // Kürzel ohne Strg/Alt (Leertaste, R, Entf …) dürfen beim Tippen in Textfeldern nicht auslösen.
            // Strg+C/X/V gehören im Textfeld immer dem Text, auch wenn dort nichts markiert ist.
            bool isSuppressedWhileTyping = shortcutBinding.Shortcut.IsPlainKey || isClipboardShortcut(shortcutBinding.Shortcut);
            _keyBindings.Add(new ShortcutBinding(key, toModifierKeys(shortcutBinding.Shortcut.Modifiers), isSuppressedWhileTyping, shortcutBinding.Command));
        }
    }

    /// <summary>Führt das Kürzel eines Fensters aus, wenn der Fokus in einem Popup liegt (Bedienkarte).</summary>
    /// <param name="shortcutWindow">Fenster mit der Belegung.</param>
    /// <param name="keyEventArguments">Tastendruck.</param>
    /// <param name="isSliderFocused">True: Tasten ohne Zusatz (Pfeile) gehören dem Schieberegler, außer Entf und Rücktaste.</param>
    /// <returns>True, wenn ein Befehl lief.</returns>
    internal static bool TryExecute(Window shortcutWindow, KeyEventArgs keyEventArguments, bool isSliderFocused)
    {
        Key pressedKey = keyEventArguments.Key == Key.System ? keyEventArguments.SystemKey : keyEventArguments.Key;
        ModifierKeys modifiers = Keyboard.Modifiers;
        if (isSliderFocused && modifiers is (ModifierKeys.None or ModifierKeys.Shift) && pressedKey is not (Key.Delete or Key.Back))
        {
            return false;
        }

        return s_shortcutsByWindow.TryGetValue(shortcutWindow, out WindowShortcuts? shortcuts) && shortcuts.execute(pressedKey, modifiers);
    }

    // Wie in WPF: Passt ein Kürzel, ist die Taste verbraucht, auch wenn sein Befehl gerade nicht ausführbar ist.
    private void onKeyDown(object? sender, KeyEventArgs keyEventArguments)
    {
        ModifierKeys modifiers = Keyboard.Normalize(keyEventArguments.KeyModifiers);

        // Tastaturen von Apple haben oft nur die Rücktaste: ⌘⌫ löst aus, was sonst Strg+Entf tut.
        Key pressedKey = OperatingSystem.IsMacOS() && keyEventArguments.Key == Key.Back && modifiers != ModifierKeys.None
            && !_keyBindings.Any(keyBinding => keyBinding.IsFor(Key.Back, modifiers)) ? Key.Delete : keyEventArguments.Key;
        foreach (ShortcutBinding keyBinding in _keyBindings)
        {
            if (keyBinding.IsFor(pressedKey, modifiers))
            {
                _ = execute(pressedKey, modifiers);
                keyEventArguments.Handled = true;
                return;
            }
        }
    }

    private bool execute(Key pressedKey, ModifierKeys modifiers)
    {
        foreach (ShortcutBinding keyBinding in _keyBindings)
        {
            if (keyBinding.IsFor(pressedKey, modifiers) && keyBinding.Command.CanExecute(null))
            {
                keyBinding.Command.Execute(null);
                return true;
            }
        }

        return false;
    }

    private static bool isClipboardShortcut(ShortcutKey shortcut)
        => shortcut.Modifiers == ShortcutModifiers.Control && shortcut.KeyName is ("C" or "X" or "V");

    private static ModifierKeys toModifierKeys(ShortcutModifiers shortcutModifiers)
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

    /// <summary>Ein Kürzel; beim Tippen in Textfeldern passt es gar nicht erst, sonst käme der Buchstabe nie im Textfeld an.</summary>
    /// <param name="Key">Taste.</param>
    /// <param name="Modifiers">Zusatztasten.</param>
    /// <param name="IsSuppressedWhileTyping">True: gilt nicht, solange ein Textfeld den Fokus hat.</param>
    /// <param name="Command">Befehl.</param>
    private sealed record ShortcutBinding(Key Key, ModifierKeys Modifiers, bool IsSuppressedWhileTyping, ICommand Command)
    {
        /// <summary>True, wenn die Taste gerade dieses Kürzel auslöst.</summary>
        public bool IsFor(Key pressedKey, ModifierKeys pressedModifiers)
            => pressedKey == Key && pressedModifiers == Modifiers && !(IsSuppressedWhileTyping && IsTextInputFocused);
    }
}
