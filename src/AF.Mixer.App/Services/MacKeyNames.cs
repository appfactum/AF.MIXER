using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace AF.Mixer.App.Services;

/// <summary>Schreibt Tastenkürzel in Hilfetexten um, wie sie auf einer Mac-Tastatur stehen („Strg+Umschalt+E“ → „⌘⇧E“).</summary>
internal static partial class MacKeyNames
{
    private static readonly ConcurrentDictionary<string, string> s_adapted = new(StringComparer.Ordinal);

    /// <summary>Text mit den Zeichen von macOS. Jeder Text wird nur einmal umgeschrieben.</summary>
    public static string Adapt(string text) => s_adapted.GetOrAdd(text, static original => keyName().Replace(original, static match => signOf(match))
        .Replace("⌘H", "⌘⇧H", StringComparison.Ordinal)); // ⌘H gehört macOS (Ausblenden).

    private static string signOf(Match match)
    {
        string sign = match.Groups["name"].Value switch
        {
            "Strg" or "Ctrl" => "⌘",
            "Umschalt" or "Shift" => "⇧",
            "Alt" => "⌥",
            _ => "⌫",
        };

        // Vor Mausgriffen bleibt ein Trennzeichen stehen: ⌘-Klick.
        return sign + (match.Groups["mouse"].Success ? "-" : string.Empty);
    }

    // „Alt“ und „Umschalt“ nur als Teil eines Kürzels; allein stehen sie so auch auf Mac-Tastaturen.
    [GeneratedRegex(@"\b(?<name>Strg|Ctrl|Umschalt|Shift|Alt)\s?\+\s?(?=\S)(?<mouse>(?=(?:Klick|Ziehen|Mausrad|Rad|Pfeil|Doppel|click|drag|wheel|scroll|arrow|mouse|double)))?|\b(?<name>Strg|Ctrl|Entf)\b")]
    private static partial Regex keyName();
}
