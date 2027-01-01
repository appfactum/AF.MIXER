using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Menus;

/// <summary>Zusatztasten eines Tastenkürzels.</summary>
[Flags]
public enum ShortcutModifiers
{
    /// <summary>Keine.</summary>
    None = 0,

    /// <summary>Strg.</summary>
    Control = 1,

    /// <summary>Umschalt.</summary>
    Shift = 2,

    /// <summary>Alt.</summary>
    Alt = 4,
}

/// <summary>
/// Ein Tastenkürzel, unabhängig von WPF beschrieben. <see cref="KeyName"/> ist der Name der Taste wie in
/// <c>System.Windows.Input.Key</c> („S“, „D1“, „Space“, „OemPlus“ …). Aus derselben Beschreibung entstehen die
/// Tastenbelegung des Fensters, die Anzeige im Menü und die Anzeige in den Tooltips – sie können nicht auseinanderlaufen.
/// </summary>
/// <param name="KeyName">Name der Taste.</param>
/// <param name="Modifiers">Zusatztasten.</param>
public readonly record struct ShortcutKey(string KeyName, ShortcutModifiers Modifiers = ShortcutModifiers.None)
{
    /// <summary>True, wenn das Kürzel ohne Strg und Alt auskommt (wird in Textfeldern nicht ausgelöst).</summary>
    public bool IsPlainKey => (Modifiers & (ShortcutModifiers.Control | ShortcutModifiers.Alt)) == 0;

    /// <summary>Strg + Taste.</summary>
    public static ShortcutKey Control(string keyName) => new(keyName, ShortcutModifiers.Control);

    /// <summary>Strg + Umschalt + Taste.</summary>
    public static ShortcutKey ControlShift(string keyName) => new(keyName, ShortcutModifiers.Control | ShortcutModifiers.Shift);

    /// <summary>Umschalt + Taste.</summary>
    public static ShortcutKey Shift(string keyName) => new(keyName, ShortcutModifiers.Shift);

    /// <summary>Alt + Taste.</summary>
    public static ShortcutKey Alt(string keyName) => new(keyName, ShortcutModifiers.Alt);

    /// <summary>Text für Menü und Tooltip in der aktuellen Sprache, z. B. „Strg+Umschalt+S“ oder „Ctrl+Shift+S“.</summary>
    public string ToDisplayText(ILocalizationService localizationService)
    {
        List<string> parts = [];
        if (Modifiers.HasFlag(ShortcutModifiers.Control))
        {
            parts.Add(localizationService["Key_Control"]);
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Shift))
        {
            parts.Add(localizationService["Key_Shift"]);
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Alt))
        {
            parts.Add(localizationService["Key_Alt"]);
        }

        parts.Add(KeyDisplayName(localizationService));

        // Die Zeichen von macOS stehen ohne Plus nebeneinander: ⌘⇧E.
        return string.Join(localizationService["Key_Control"] == "⌘" ? string.Empty : "+", parts);
    }

    /// <summary>Speicherform unabhängig von der Sprache („Control+Shift+K“).</summary>
    public string ToStorageText()
    {
        List<string> parts = [];
        if (Modifiers.HasFlag(ShortcutModifiers.Control))
        {
            parts.Add("Control");
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(ShortcutModifiers.Alt))
        {
            parts.Add("Alt");
        }

        parts.Add(KeyName);
        return string.Join("+", parts);
    }

    /// <summary>Liest die Speicherform; false bei ungültigem Text.</summary>
    public static bool TryParse(string? text, out ShortcutKey shortcut)
    {
        shortcut = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        ShortcutModifiers modifiers = ShortcutModifiers.None;
        for (int partIndex = 0; partIndex < parts.Length - 1; partIndex++)
        {
            modifiers |= parts[partIndex] switch
            {
                "Control" or "Ctrl" => ShortcutModifiers.Control,
                "Shift" => ShortcutModifiers.Shift,
                "Alt" => ShortcutModifiers.Alt,
                _ => (ShortcutModifiers)(-1),
            };
            if ((int)modifiers < 0)
            {
                return false;
            }
        }

        if (parts.Length == 0 || parts[^1].Length == 0)
        {
            return false;
        }

        shortcut = new ShortcutKey(parts[^1], modifiers);
        return true;
    }

    private string KeyDisplayName(ILocalizationService localizationService) => KeyName switch
    {
        "Space" => localizationService["Key_Space"],
        "Home" => localizationService["Key_Home"],
        "End" => localizationService["Key_End"],
        "Delete" => localizationService["Key_Delete"],
        "Back" => localizationService["Key_Backspace"],
        "Enter" or "Return" => localizationService["Key_Enter"],
        "Escape" => localizationService["Key_Escape"],
        "Up" => "↑",
        "Down" => "↓",
        "Left" => "←",
        "Right" => "→",
        "OemPlus" or "Add" => "+",
        "OemMinus" or "Subtract" => "−",
        "OemComma" => ",",
        "OemPeriod" => ".",
        _ when KeyName.Length == 2 && KeyName[0] == 'D' && char.IsDigit(KeyName[1]) => KeyName[1..],
        _ => KeyName,
    };
}
