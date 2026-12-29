using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>Farben eines Bildes: dunkler und mittlerer Grund und fünf Leuchtfarben (je Stimme eine).</summary>
/// <param name="Dark">Dunkelster Ton.</param>
/// <param name="Middle">Grundton.</param>
/// <param name="Colors">Fünf Farben.</param>
public sealed record VisualColors(SKColor Dark, SKColor Middle, IReadOnlyList<SKColor> Colors)
{
    /// <summary>Farben aus Texten wie „#ff3d9a“.</summary>
    public static VisualColors Parse(string dark, string middle, params string[] colors)
        => new(SKColor.Parse(dark), SKColor.Parse(middle), [.. colors.Select(SKColor.Parse)]);

    /// <summary>Farbe einer Stimme.</summary>
    public SKColor Of(int index) => Colors[((index % Colors.Count) + Colors.Count) % Colors.Count];
}

/// <summary>Eine wählbare Farbwelt.</summary>
/// <param name="Identifier">Kennung für Projektdatei und Übersetzung; leer = die eigenen Farben des Stils.</param>
/// <param name="Dark">Dunkelster Ton.</param>
/// <param name="Middle">Grundton für dunkle Stile.</param>
/// <param name="LightMiddle">Grundton für helle Stile.</param>
/// <param name="Colors">Fünf Farben.</param>
public sealed record VisualPalette(string Identifier, string Dark, string Middle, string LightMiddle, IReadOnlyList<string> Colors)
{
    /// <summary>Alle Farbwelten; die erste („Wie der Stil“) lässt dem Stil seine eigenen Farben.</summary>
    public static IReadOnlyList<VisualPalette> All { get; } =
    [
        new(string.Empty, "#0b0524", "#3a0a55", "#f7f1e4", ["#ff3d9a", "#ffd23f", "#3dffa2", "#27e0ff", "#8f5bff"]),
        new("sunset", "#2a0a2e", "#8a2350", "#ffe3c2", ["#ff4e50", "#fc913a", "#f9d423", "#ff7eb6", "#c44bd8"]),
        new("ocean", "#031b33", "#0a4d75", "#e3f5f7", ["#0ea5e9", "#22e1c6", "#ffe08a", "#5b7cfa", "#ff8f70"]),
        new("candy", "#3b1558", "#9b3fb0", "#fff0f7", ["#ff5da2", "#ffd93d", "#45e3c4", "#5aa9ff", "#ff9a5a"]),
        new("forest", "#0d2417", "#2d5a36", "#f3f0da", ["#7cc04b", "#f2b134", "#e4572e", "#3fa796", "#d8e06a"]),
        new("gold", "#0a0805", "#33260f", "#f4e9cf", ["#ffcf5c", "#f0a53a", "#fff1c9", "#b8741a", "#e6c98a"]),
        new("mono", "#040404", "#2b2b2b", "#f2f2f2", ["#ffffff", "#b8b8b8", "#7d7d7d", "#dcdcdc", "#9c9c9c"]),
        new("arctic", "#04111d", "#17405f", "#e6f3f9", ["#d9f4ff", "#8fd3f4", "#4a9fd8", "#2f6fb0", "#b7e3e4"]),
        new("copper", "#130a07", "#4a2415", "#f6e6d6", ["#e8935a", "#c96a3c", "#f3cfa4", "#3e8e8b", "#8f4a2c"]),
        new("lavender", "#120e1f", "#3b2f63", "#efeafa", ["#b9a5f0", "#8a74d6", "#f0b7d4", "#dcdcf2", "#6f8be0"]),
        new("emerald", "#03140f", "#0d4636", "#e4f4ea", ["#2fd39a", "#12996d", "#c9f2dc", "#e3c46b", "#5fb7a8"]),
        new("amber", "#060a18", "#1a2a55", "#f8ecd8", ["#ffb347", "#ff8a1f", "#ffe2ad", "#6f9be8", "#3d5fae"]),
        new("bordeaux", "#15050a", "#541325", "#f9e8e2", ["#e0455f", "#a81d3a", "#f4b6a6", "#d9a86c", "#fbe9e2"]),
        new("pastel", "#2a2740", "#6d6a96", "#fbf7f2", ["#a8d8ea", "#f7b7c5", "#fdf0b3", "#bfe6c4", "#cdb8ec"]),
    ];

    /// <summary>Farbwelt zu einer Kennung (unbekannt: „Wie der Stil“).</summary>
    public static VisualPalette Find(string? identifier)
        => All.FirstOrDefault(palette => string.Equals(palette.Identifier, identifier, StringComparison.Ordinal)) ?? All[0];

    /// <summary>Leuchtfarbe für einen Stil als Text („#ffff3d9a“).</summary>
    public string AccentText(VisualStyle style, int index) => ColorsFor(style).Of(index).ToString();

    /// <summary>Farben für einen Stil.</summary>
    public VisualColors ColorsFor(VisualStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return Identifier.Length == 0 ? style.OwnColors : VisualColors.Parse(Dark, style.IsLight ? LightMiddle : Middle, [.. Colors]);
    }
}
