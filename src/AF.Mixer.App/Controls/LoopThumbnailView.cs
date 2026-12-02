using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Loops;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Kleines Bild eines Loops in der Liste des Browsers: Noten als Balken oder die Wellenform als Säulen, in einem dunklen
/// Fenster (in beiden Designs dunkel). Beim Vorhören leuchtet das Bild in der Akzentfarbe.
/// </summary>
public sealed class LoopThumbnailView : FrameworkElement
{
    /// <summary>Das Bild; null zeichnet nur das leere Fenster mit einer Mittellinie.</summary>
    public static readonly DependencyProperty ThumbnailProperty = DependencyProperty.Register(
        nameof(Thumbnail), typeof(LoopThumbnail), typeof(LoopThumbnailView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>True, solange der Loop vorgehört wird.</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(LoopThumbnailView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fenster.</summary>
    public static readonly DependencyProperty WindowBrushProperty = RegisterBrush(nameof(WindowBrush), Brushes.Black);

    /// <summary>Noten und Säulen in Ruhe.</summary>
    public static readonly DependencyProperty MarkBrushProperty = RegisterBrush(nameof(MarkBrush), Brushes.Gray);

    /// <summary>Noten und Säulen beim Vorhören (Akzentfarbe).</summary>
    public static readonly DependencyProperty ActiveBrushProperty = RegisterBrush(nameof(ActiveBrush), Brushes.Orange);

    private const double Inset = 3.0;

    /// <summary>Erzeugt das Bild.</summary>
    public LoopThumbnailView()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        SetResourceReference(WindowBrushProperty, "Brush.Display.Background");
        SetResourceReference(MarkBrushProperty, "Brush.Display.Label");
        SetResourceReference(ActiveBrushProperty, "Brush.Accent");
    }

    /// <summary>Das Bild.</summary>
    public LoopThumbnail? Thumbnail { get => (LoopThumbnail?)GetValue(ThumbnailProperty); set => SetValue(ThumbnailProperty, value); }

    /// <summary>True, solange der Loop vorgehört wird.</summary>
    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }

    /// <summary>Fenster.</summary>
    public Brush WindowBrush { get => (Brush)GetValue(WindowBrushProperty); set => SetValue(WindowBrushProperty, value); }

    /// <summary>Noten und Säulen in Ruhe.</summary>
    public Brush MarkBrush { get => (Brush)GetValue(MarkBrushProperty); set => SetValue(MarkBrushProperty, value); }

    /// <summary>Noten und Säulen beim Vorhören.</summary>
    public Brush ActiveBrush { get => (Brush)GetValue(ActiveBrushProperty); set => SetValue(ActiveBrushProperty, value); }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => new((LoopThumbnail.PeakCount * 2.0) + (Inset * 2.0), double.IsInfinity(availableSize.Height) ? 26.0 : Math.Min(26.0, availableSize.Height));

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 12.0 || height < 10.0)
        {
            return;
        }

        drawingContext.DrawRoundedRectangle(WindowBrush, null, new Rect(0, 0, width, height), 3, 3);
        double innerWidth = width - (Inset * 2.0);
        double innerHeight = height - (Inset * 2.0);
        Brush brush = IsActive ? ActiveBrush : MarkBrush;
        LoopThumbnail? thumbnail = Thumbnail;
        if (thumbnail is null)
        {
            // Noch nicht gelesen oder nicht lesbar: ruhige Mittellinie statt leerer Fläche.
            drawingContext.DrawRectangle(MarkBrush, null, new Rect(Inset, Math.Round(height / 2.0), innerWidth, 1.0));
            return;
        }

        if (thumbnail.IsNotes)
        {
            const double NoteHeight = 3.0;
            foreach (LoopThumbnailNote note in thumbnail.Notes)
            {
                double x = Inset + (note.Start * innerWidth);
                double noteWidth = Math.Min(Math.Max(2.0, (note.Length * innerWidth) - 1.0), Inset + innerWidth - x);
                double y = Inset + ((1.0 - note.Row) * (innerHeight - NoteHeight));
                drawingContext.DrawRoundedRectangle(brush, null, new Rect(x, Math.Round(y), Math.Max(1.0, noteWidth), NoteHeight), 1, 1);
            }

            return;
        }

        double step = innerWidth / thumbnail.Peaks.Count;
        for (int column = 0; column < thumbnail.Peaks.Count; column++)
        {
            double barHeight = Math.Max(1.0, thumbnail.Peaks[column] * innerHeight);
            drawingContext.DrawRectangle(brush, null, new Rect(Inset + (column * step), (height - barHeight) / 2.0, Math.Max(1.0, step - 1.0), barHeight));
        }
    }

    private static DependencyProperty RegisterBrush(string name, Brush fallback) => DependencyProperty.Register(
        name, typeof(Brush), typeof(LoopThumbnailView), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));
}
