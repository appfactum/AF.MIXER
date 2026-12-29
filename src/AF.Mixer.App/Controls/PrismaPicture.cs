using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>Bild im Detailfeld von AF Prisma: Spektrum, Morph, Brechung, Ausklang oder Fächer. Zeichnet nur nach Änderungen neu.</summary>
public sealed class PrismaPicture : FrameworkElement
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(PrismaEditorViewModel), typeof(PrismaPicture), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (picture, _) => ((PrismaPicture)picture).updateHook()));

    private PrismaEditorViewModel? _followed;

    /// <summary>Erzeugt das Bild.</summary>
    public PrismaPicture()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => updateHook();
        Unloaded += (_, _) => follow(null);
        IsVisibleChanged += (_, _) => updateHook();
    }

    /// <summary>Der Editor.</summary>
    public PrismaEditorViewModel? Editor
    {
        get => (PrismaEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Editor is not { DetailPicture: { } picture } editor || ActualWidth < 4.0 || ActualHeight < 4.0)
        {
            return;
        }

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        int width = Math.Clamp((int)(ActualWidth * dpi.DpiScaleX), 1, 2_048);
        int height = Math.Clamp((int)(ActualHeight * dpi.DpiScaleY), 1, 2_048);
        uint[] pixels = PrismaDetailPainter.Draw(picture, editor.Sound, editor.Spectra, editor.SelectedSource, editor.Text("Prisma_Before"), editor.Text("Prisma_After"), width, height);
        BitmapSource bitmap = BitmapSource.Create(width, height, 96.0, 96.0, PixelFormats.Pbgra32, null, pixels, width * sizeof(uint));
        bitmap.Freeze();
        drawingContext.DrawImage(bitmap, new Rect(RenderSize));
    }

    // Hört nur zu, solange das Bild zu sehen ist: Der Editor lebt länger als seine Ansicht.
    private void updateHook()
    {
        follow(IsLoaded && IsVisible ? Editor : null);
        InvalidateVisual();
    }

    private void follow(PrismaEditorViewModel? next)
    {
        if (ReferenceEquals(_followed, next))
        {
            return;
        }

        _followed?.PropertyChanged -= onEditorChanged;
        next?.PropertyChanged += onEditorChanged;
        _followed = next;
    }

    private void onEditorChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName is nameof(PrismaEditorViewModel.StageView) or nameof(PrismaEditorViewModel.DetailPicture))
        {
            InvalidateVisual();
        }
    }
}
