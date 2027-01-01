using Avalonia.Media;

namespace System.Windows.Media
{
    /// <summary>Gemessener Text mit der Schreibweise von WPF (zusätzliche Angabe der Bildpunkte je Einheit).</summary>
    public sealed class FormattedText : Avalonia.Media.FormattedText
    {
        /// <summary>Erzeugt den Text; <paramref name="pixelsPerDip"/> braucht Avalonia nicht, es misst unabhängig vom Bildschirm.</summary>
        public FormattedText(string text, CultureInfo culture, FlowDirection flowDirection, Typeface typeface, double fontSize, IBrush? foreground, double pixelsPerDip)
            : base(text, culture, flowDirection, typeface, fontSize, foreground)
        {
        }
    }

    /// <summary>Auflösung des Bildschirms.</summary>
    public readonly record struct DpiScale(double DpiScaleX, double DpiScaleY)
    {
        /// <summary>Bildpunkte je Einheit (1,0 = 96 dpi).</summary>
        public double PixelsPerDip => DpiScaleY;
    }
}

namespace System.Windows
{
    /// <summary>Schriftstärken unter ihren WPF-Namen.</summary>
    public static class FontWeights
    {
        /// <summary>Leicht.</summary>
        public static FontWeight Light => FontWeight.Light;

        /// <summary>Normal.</summary>
        public static FontWeight Normal => FontWeight.Normal;

        /// <summary>Mittel. Segoe UI hat diesen Schnitt nicht: WPF nimmt dann den normalen, Avalonia nähme den halbfetten.</summary>
        public static FontWeight Medium => FontWeight.Normal;

        /// <summary>Halbfett.</summary>
        public static FontWeight SemiBold => FontWeight.SemiBold;

        /// <summary>Fett.</summary>
        public static FontWeight Bold => FontWeight.Bold;

        /// <summary>Sehr fett.</summary>
        public static FontWeight Black => FontWeight.Black;
    }

    /// <summary>Schriftlagen unter ihren WPF-Namen.</summary>
    public static class FontStyles
    {
        /// <summary>Gerade.</summary>
        public static FontStyle Normal => FontStyle.Normal;

        /// <summary>Kursiv.</summary>
        public static FontStyle Italic => FontStyle.Italic;
    }

    /// <summary>Schriftbreiten unter ihren WPF-Namen.</summary>
    public static class FontStretches
    {
        /// <summary>Normal.</summary>
        public static FontStretch Normal => FontStretch.Normal;

        /// <summary>Schmal.</summary>
        public static FontStretch Condensed => FontStretch.Condensed;
    }
}
