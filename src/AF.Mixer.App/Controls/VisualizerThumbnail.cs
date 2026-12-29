using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.Visuals;

namespace AF.Mixer.App.Controls;

/// <summary>Kleines Standbild eines Stils in der gewählten Farbwelt; im Hintergrund gezeichnet und behalten.</summary>
public sealed class VisualizerThumbnail : FrameworkElement
{
    /// <summary>Der Stil.</summary>
    public static readonly DependencyProperty VisualStyleSourceProperty = DependencyProperty.Register(
        nameof(VisualStyleSource), typeof(VisualStyle), typeof(VisualizerThumbnail), new FrameworkPropertyMetadata(null, (thumbnail, _) => ((VisualizerThumbnail)thumbnail).request()));

    /// <summary>Die Farbwelt.</summary>
    public static readonly DependencyProperty PaletteProperty = DependencyProperty.Register(
        nameof(Palette), typeof(VisualPalette), typeof(VisualizerThumbnail), new FrameworkPropertyMetadata(null, (thumbnail, _) => ((VisualizerThumbnail)thumbnail).request()));

    private const int PixelWidth = 320;
    private const int PixelHeight = 180;

    // Nur ein Bild zur Zeit: Beim ersten Öffnen stehen viele an, und die Musik hat Vorrang.
    private static readonly SemaphoreSlim s_drawingTurn = new(1);

    private static readonly Dictionary<(string Style, string Palette), Task<byte[]>> s_pictures = [];

    private BitmapSource? _picture;

    /// <summary>Erzeugt das Standbild; gezeichnet wird es erst, wenn es zu sehen ist.</summary>
    public VisualizerThumbnail() => IsVisibleChanged += (_, _) => request();

    /// <summary>Der Stil.</summary>
    public VisualStyle? VisualStyleSource
    {
        get => (VisualStyle?)GetValue(VisualStyleSourceProperty);
        set => SetValue(VisualStyleSourceProperty, value);
    }

    /// <summary>Die Farbwelt.</summary>
    public VisualPalette? Palette
    {
        get => (VisualPalette?)GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        Rect area = new(RenderSize);
        drawingContext.DrawRectangle(Brushes.Black, null, area);
        if (_picture is not null)
        {
            drawingContext.DrawImage(_picture, area);
        }
    }

    private static async Task<byte[]> drawAsync(VisualStyle style, VisualPalette palette)
    {
        await s_drawingTurn.WaitAsync().ConfigureAwait(false);
        try
        {
            return VisualSamples.CreateThumbnail(style, palette, PixelWidth, PixelHeight);
        }
        finally
        {
            s_drawingTurn.Release();
        }
    }

    private async void request()
    {
        if (!IsVisible || VisualStyleSource is not VisualStyle style || Palette is not VisualPalette palette)
        {
            return;
        }

        if (!s_pictures.TryGetValue((style.Identifier, palette.Identifier), out Task<byte[]>? drawing))
        {
            drawing = Task.Run(() => drawAsync(style, palette));
            s_pictures[(style.Identifier, palette.Identifier)] = drawing;
        }

        try
        {
            byte[] pixels = await drawing.ConfigureAwait(true);
            if (ReferenceEquals(style, VisualStyleSource) && ReferenceEquals(palette, Palette))
            {
                BitmapSource picture = BitmapSource.Create(PixelWidth, PixelHeight, 96.0, 96.0, PixelFormats.Bgr32, null, pixels, PixelWidth * 4);
                picture.Freeze();
                _picture = picture;
                InvalidateVisual();
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or TypeInitializationException or InvalidOperationException)
        {
            // Ohne Vorschaubild bleibt die Fläche schwarz; der Name darunter genügt zum Auswählen.
            Model.DiagnosticsLog.Write("visualizer thumbnail: " + exception.Message);
        }
    }
}
