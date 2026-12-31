using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>Mitgelieferte Schriften des Visualizers.</summary>
internal static class VisualFonts
{
    private static readonly Lazy<SKTypeface> s_poster = new(() => load("Anton"));
    private static readonly Lazy<SKTypeface> s_modern = new(() => load("Inter"));
    private static readonly Lazy<SKTypeface> s_elegant = new(() => load("Elegant"));
    private static readonly Lazy<SKTypeface> s_neon = new(() => load("Monoton"));
    private static readonly Lazy<SKTypeface> s_pixel = new(() => load("PressStart2P"));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Character, IntPtr Typeface), SKTypeface> s_substitutes = new();
    private static readonly Lazy<SKTypeface> s_graffiti = new(() => load("Graffiti"));
    private static readonly Lazy<SKTypeface> s_hand = new(() => load("Caveat"));

    /// <summary>Handschrift der Sprayer (Sedgwick Ave Display).</summary>
    public static SKTypeface Graffiti => s_graffiti.Value;

    /// <summary>Schmale, fette Plakatschrift (Anton).</summary>
    public static SKTypeface Poster => s_poster.Value;

    /// <summary>Schrift einer Texteinblendung; unbekannte Kennungen ergeben die moderne.</summary>
    public static SKTypeface Of(string identifier) => identifier switch
    {
        "poster" => Poster,
        "elegant" => s_elegant.Value,
        "neon" => s_neon.Value,
        "pixel" => s_pixel.Value,
        "hand" => s_hand.Value,
        _ => s_modern.Value,
    };

    /// <summary>Die Schrift selbst oder, wenn ihr das Zeichen fehlt, eine des Systems, die es hat.</summary>
    public static SKTypeface For(string character, SKTypeface typeface)
        => s_substitutes.GetOrAdd((character, typeface.Handle), static (_, state) => find(state.character, state.typeface), (character, typeface));

    private static SKTypeface find(string character, SKTypeface typeface)
    {
        using SKFont font = new(typeface);
        return font.ContainsGlyphs(character) || !System.Text.Rune.TryGetRuneAt(character, 0, out System.Text.Rune rune)
            ? typeface
            : SKFontManager.Default.MatchCharacter(null, SKFontStyle.Bold, null, rune.Value) ?? typeface;
    }

    private static SKTypeface load(string name)
    {
        using Stream? stream = typeof(VisualFonts).Assembly.GetManifestResourceStream("AF.Mixer.Visuals.Fonts." + name + ".ttf");
        return (stream is null ? null : SKTypeface.FromStream(stream)) ?? SKTypeface.Default;
    }
}
