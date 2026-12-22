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
    private readonly List<KeyBinding> _keyBindings = [];

    /// <summary>True, solange in ein Textfeld getippt wird.</summary>
    internal static bool IsTextInputFocused => Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    /// <summary>Ersetzt die bisherige Belegung.</summary>
    internal void Bind(IReadOnlyList<KeyboardShortcutBinding> shortcutBindings)
    {
        foreach (KeyBinding previousKeyBinding in _keyBindings)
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
            ICommand command = shortcutBinding.Shortcut.IsPlainKey
                ? new SuppressedWhileTypingCommand(shortcutBinding.Command)
                : shortcutBinding.Command;

            // Eigenschaften statt Konstruktor: der Konstruktor von KeyGesture lehnt Buchstaben ohne Zusatztaste ab.
            KeyBinding keyBinding = new() { Command = command, Key = key, Modifiers = toModifierKeys(shortcutBinding.Shortcut.Modifiers) };
            window.InputBindings.Add(keyBinding);
            _keyBindings.Add(keyBinding);
        }
    }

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

    /// <summary>Leitet einen Befehl weiter, sperrt ihn aber, solange in ein Textfeld getippt wird.</summary>
    private sealed class SuppressedWhileTypingCommand(ICommand innerCommand) : ICommand
    {
        /// <inheritdoc />
        public event EventHandler? CanExecuteChanged
        {
            add => innerCommand.CanExecuteChanged += value;
            remove => innerCommand.CanExecuteChanged -= value;
        }

        /// <inheritdoc />
        public bool CanExecute(object? parameter) => !IsTextInputFocused && innerCommand.CanExecute(parameter);

        /// <inheritdoc />
        public void Execute(object? parameter) => innerCommand.Execute(parameter);
    }
}
