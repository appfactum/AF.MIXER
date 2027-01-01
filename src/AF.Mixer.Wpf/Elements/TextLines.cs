using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AF.Mixer.Wpf;

/// <summary>
/// Zeilenhöhe und Kantenglättung wie in WPF: nur ganze Pixel. Avalonia rundet immer auf; ohne diese Anpassung wird jede Zeile
/// einen Pixel höher, Listen und Menüs wachsen und ragen über ihren Platz hinaus.
/// </summary>
public static class TextLines
{
    private static readonly Dictionary<(Typeface Typeface, double Size), double> s_heights = [];
    private static readonly AttachedProperty<AppliedHeight?> s_appliedProperty = AvaloniaProperty.RegisterAttached<TextBlock, AppliedHeight?>("AppliedHeight", typeof(TextLines));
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

        if (text.GetValue(s_appliedProperty) is { } applied)
        {
            if (applied.Height.Equals(height))
            {
                return;
            }

            applied.Entry?.Dispose();
        }

        // Geringer Vorrang: Eine am Element gesetzte Zeilenhöhe gilt weiter.
        text.SetValue(s_appliedProperty, new AppliedHeight(height, text.SetValue(TextBlock.LineHeightProperty, height, Avalonia.Data.BindingPriority.Style)));
    }

    // WPF nimmt bei gerundeter Anordnung nur die ganzen Pixel einer Zeile (im Vergleichslauf nachgemessen).
    private static double measure(Typeface typeface, double size)
    {
        double exact = natural(typeface, size);
        double whole = Math.Floor(exact + 0.001);
        return whole < exact ? whole : double.NaN;
    }

    private sealed record AppliedHeight(double Height, IDisposable? Entry);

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

/// <summary>
/// Mehrzeiliger Text mit Auslassungspunkten: kürzt nur in der Breite. Avalonia kürzt schon, wenn der letzten Zeile ein
/// Bruchteil eines Pixels in der Höhe fehlt; WPF zeigt sie.
/// </summary>
public class WpfWrappedText : TextBlock
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(TextBlock);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => double.IsInfinity(MaxHeight) ? base.MeasureOverride(availableSize.WithHeight(double.PositiveInfinity)) : base.MeasureOverride(availableSize);

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Size arranged = base.ArrangeOverride(double.IsInfinity(MaxHeight) ? finalSize.WithHeight(Math.Max(finalSize.Height, TextLayout.Height)) : finalSize);
        return arranged.WithHeight(finalSize.Height);
    }
}
