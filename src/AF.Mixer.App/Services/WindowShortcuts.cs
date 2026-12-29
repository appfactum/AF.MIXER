using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.App.Services;

/// <summary>Belegt ein Fenster mit den Tastenkürzeln der Befehlstabelle (Hauptfenster und ausgelagerter Mixer).</summary>
/// <param name="window">Fenster, das die Kürzel bekommt.</param>
internal sealed class WindowShortcuts(Window window)
{
    private readonly List<InputBinding> _keyBindings = [];

    /// <summary>True, solange in ein Textfeld getippt wird.</summary>
    internal static bool IsTextInputFocused => Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    /// <summary>Ersetzt die bisherige Belegung.</summary>
    internal void Bind(IReadOnlyList<KeyboardShortcutBinding> shortcutBindings)
    {
        foreach (InputBinding previousKeyBinding in _keyBindings)
        {
            window.InputBindings.Remove(previousKeyBinding);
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
            InputBinding keyBinding = new(shortcutBinding.Command, new ShortcutGesture(key, toModifierKeys(shortcutBinding.Shortcut.Modifiers), isSuppressedWhileTyping));
            window.InputBindings.Add(keyBinding);
            _keyBindings.Add(keyBinding);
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

        foreach (InputBinding keyBinding in shortcutWindow.InputBindings)
        {
            if (keyBinding.Gesture is ShortcutGesture gesture && gesture.IsFor(pressedKey, modifiers) && keyBinding.Command?.CanExecute(keyBinding.CommandParameter) == true)
            {
                keyBinding.Command.Execute(keyBinding.CommandParameter);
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

    /// <summary>
    /// Ein Kürzel, das beim Tippen in Textfeldern gar nicht erst passt. Den Befehl zu sperren genügt nicht: WPF verschluckt
    /// eine Taste, sobald ihr Kürzel passt, auch wenn der Befehl nicht ausführbar ist – der Buchstabe käme nie im Textfeld an.
    /// </summary>
    /// <param name="key">Taste.</param>
    /// <param name="modifiers">Zusatztasten.</param>
    /// <param name="isSuppressedWhileTyping">True: gilt nicht, solange ein Textfeld den Fokus hat.</param>
    private sealed class ShortcutGesture(Key key, ModifierKeys modifiers, bool isSuppressedWhileTyping) : InputGesture
    {
        /// <inheritdoc />
        public override bool Matches(object targetElement, InputEventArgs inputEventArgs)
            => inputEventArgs is KeyEventArgs keyEventArguments
                && IsFor(keyEventArguments.Key == Key.System ? keyEventArguments.SystemKey : keyEventArguments.Key, Keyboard.Modifiers);

        /// <summary>True, wenn die Taste gerade dieses Kürzel auslöst.</summary>
        public bool IsFor(Key pressedKey, ModifierKeys pressedModifiers)
            => pressedKey == key && pressedModifiers == modifiers && !(isSuppressedWhileTyping && IsTextInputFocused);
    }
}
