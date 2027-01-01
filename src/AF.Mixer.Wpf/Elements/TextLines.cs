using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AF.Mixer.Wpf;

/// <summary>
/// Zeilenhöhe und Kantenglättung wie in WPF: auf ganze Pixel gerundet. Avalonia rundet immer auf; ohne diese Anpassung wird jede Zeile mit
/// 13er-Schrift einen Pixel höher, Listen und Menüs wachsen und ragen über ihren Platz hinaus.
/// </summary>
public static class TextLines
{
    private static readonly Dictionary<(Typeface Typeface, double Size), double> s_heights = [];
    private static bool s_isInitialized;

    /// <summary>Meldet die Anpassung für alle Textfelder an (einmal beim Programmstart).</summary>
    public static void Initialize()
    {
        if (s_isInitialized)
        {
            return;
        }

        s_isInitialized = true;
        // Kantenglättung in Graustufen wie in der WPF-Fassung (sonst farbige Ränder und fettere Schrift), auch in Popups.
        Avalonia.Controls.Primitives.TemplatedControl.TemplateAppliedEvent.AddClassHandler<TopLevel>(
            (topLevel, _) => TextOptions.SetTextRenderingMode(topLevel, TextRenderingMode.Antialias));
        TextBlock.FontSizeProperty.Changed.AddClassHandler<TextBlock>((text, _) => update(text));
        TextBlock.TextTrimmingProperty.Changed.AddClassHandler<TextBlock>((text, _) => update(text));
        TextBlock.TextWrappingProperty.Changed.AddClassHandler<TextBlock>((text, _) => update(text));
        TextBlock.FontFamilyProperty.Changed.AddClassHandler<TextBlock>((text, _) => update(text));
        TextBlock.FontWeightProperty.Changed.AddClassHandler<TextBlock>((text, _) => update(text));
    }

    private static void update(TextBlock text)
    {
        Typeface typeface = new(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        ref double height = ref CollectionsMarshal.GetValueRefOrAddDefault(s_heights, (typeface, text.FontSize), out bool isKnown);
        if (!isKnown)
        {
            height = measure(typeface, text.FontSize);
        }

        // Mehrzeilig mit Auslassungspunkten: Avalonia kürzt schon, wenn der letzten Zeile ein Bruchteil eines Pixels fehlt;
        // WPF zeigt sie. Die Höhe ohne Bruchteil gibt ihr den Platz.
        if (text.TextWrapping != TextWrapping.NoWrap && text.TextTrimming != TextTrimming.None && double.IsNaN(height))
        {
            text.SetValue(TextBlock.LineHeightProperty, Math.Floor(natural(typeface, text.FontSize)), Avalonia.Data.BindingPriority.Style);
            return;
        }

        // Geringster Vorrang: Eine im Stil oder am Element gesetzte Zeilenhöhe gilt weiter.
        text.SetValue(TextBlock.LineHeightProperty, height, Avalonia.Data.BindingPriority.Style);
    }

    // Nur wenn die natürliche Höhe abgerundet wird, ist eine feste Höhe nötig; sonst bleibt es bei der Schrift.
    private static double measure(Typeface typeface, double size)
    {
        double exact = natural(typeface, size);
        double rounded = Math.Round(exact);
        return rounded < exact ? rounded : double.NaN;
    }

    private static double natural(Typeface typeface, double size)
    {
        if (size <= 0.0 || !FontManager.Current.TryGetGlyphTypeface(typeface, out GlyphTypeface? glyphs))
        {
            return double.NaN;
        }

        FontMetrics metrics = glyphs.Metrics;
        return metrics.LineSpacing * size / metrics.DesignEmHeight;
    }
}
