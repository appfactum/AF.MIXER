using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Mauszeiger aus Symbolen der Icon-Schrift (Radierer, Schere), weiß umrandet, damit sie auf hellem und dunklem Grund
/// sichtbar sind. Erzeugt als .cur mit eingebettetem PNG (Windows Vista und neuer).
/// </summary>
internal static class GlyphCursors
{
    private const int Size = 32;
    private static Cursor? s_eraser;
    private static Cursor? s_scissors;

    /// <summary>Radierer (Spitze unten links).</summary>
    public static Cursor Eraser => s_eraser ??= Create("", new Point(6, 26)) ?? Cursors.Cross;

    /// <summary>Schere (Schneidepunkt links).</summary>
    public static Cursor Scissors => s_scissors ??= Create("", new Point(5, 16)) ?? Cursors.Cross;

    private static Cursor? Create(string glyph, Point hotSpot)
    {
        try
        {
            FontFamily iconFont = Application.Current?.TryFindResource("FontFamily.Icons") as FontFamily ?? new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            Typeface typeface = new(iconFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            FormattedText text = new(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 22, Brushes.Black, 1.0);
            Geometry? outline = text.BuildGeometry(new Point((Size - text.Width) / 2, (Size - text.Height) / 2));
            if (outline is null)
            {
                return null;
            }

            Avalonia.Media.Imaging.RenderTargetBitmap bitmap = new(new PixelSize(Size, Size));
            using (Avalonia.Media.DrawingContext context = bitmap.CreateDrawingContext())
            {
                context.DrawGeometry(Brushes.Black, new Pen(Brushes.White, 2.5) { LineJoin = PenLineJoin.Round }, outline);
                context.DrawGeometry(Brushes.Black, null, outline);
            }

            return new Cursor(bitmap, new PixelPoint((int)hotSpot.X, (int)hotSpot.Y));
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }
}
