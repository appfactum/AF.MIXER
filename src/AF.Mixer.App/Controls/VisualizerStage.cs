using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.ViewModels.Visualizer;
using AF.Mixer.Visuals;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne des Visualizers: zeigt die Bilder des <see cref="VisualRenderWorker"/>, immer im Format 16:9 und höchstens in
/// Full HD wie das spätere Video. Gezeichnet wird in einem eigenen Thread; hier werden nur Aufträge vergeben und fertige
/// Bilder übernommen. Unsichtbar oder angehalten steht alles still.
/// </summary>
public sealed class VisualizerStage : WpfElement
{
    /// <summary>Woher Song, Klang und Stil kommen.</summary>
    public static readonly StyledProperty<VisualizerViewModel?> SourceProperty = DependencyProperty.Register<VisualizerStage, VisualizerViewModel?>(
        nameof(Source), new FrameworkPropertyMetadata(null));

    /// <summary>True: Die Bühne zeichnet nicht (das Vollbild ist offen).</summary>
    public static readonly StyledProperty<bool> IsPausedProperty = DependencyProperty.Register<VisualizerStage, bool>(
        nameof(IsPaused), new FrameworkPropertyMetadata(false, (stage, _) => ((VisualizerStage)stage).updateRunning()));

    private const double Proportion = 16.0 / 9.0;
    private const int MaximumPixelWidth = 1_920;

    private VisualRenderWorker? _worker;
    private WriteableBitmap? _bitmap;
    private TimeSpan _lastFrame;

    /// <summary>Erzeugt die Bühne.</summary>
    public VisualizerStage()
    {
        ClipToBounds = true;
        Loaded += (_, _) => updateRunning();
        Unloaded += (_, _) => stop();
        this.AddIsVisibleChangedHandler((_, _) => updateRunning());
    }

    /// <summary>Woher Song, Klang und Stil kommen.</summary>
    public VisualizerViewModel? Source
    {
        get => (VisualizerViewModel?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>True: Die Bühne zeichnet nicht.</summary>
    public bool IsPaused
    {
        get => (bool)GetValue(IsPausedProperty);
        set => SetValue(IsPausedProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        // Der Grund nimmt auch Mausklicks neben dem Bild an.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        Rect picture = pictureArea();
        drawingContext.DrawRectangle(Brushes.Black, null, picture);
        if (_bitmap is not null)
        {
            drawingContext.DrawImage(_bitmap, picture);
        }
    }

    private Rect pictureArea()
    {
        double width = Math.Min(ActualWidth, ActualHeight * Proportion);
        double height = width / Proportion;
        return new Rect((ActualWidth - width) / 2.0, (ActualHeight - height) / 2.0, width, height);
    }

    private void updateRunning()
    {
        if (IsLoaded && IsVisibleInTree && !IsPaused)
        {
            if (_worker is null)
            {
                _worker = new VisualRenderWorker();
                CompositionTarget.Rendering += onRendering;
            }
        }
        else
        {
            stop();
        }
    }

    private void stop()
    {
        if (_worker is null)
        {
            return;
        }

        CompositionTarget.Rendering -= onRendering;
        _worker.Dispose();
        _worker = null;
    }

    private void onRendering(object? sender, EventArgs eventArguments)
    {
        // WPF ruft das je Bild manchmal mehrfach auf.
        TimeSpan now = eventArguments is RenderingEventArgs rendering ? rendering.RenderingTime : TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (now == _lastFrame || _worker is not VisualRenderWorker worker)
        {
            return;
        }

        _lastFrame = now;
        worker.TakeFrame(pixels => show(pixels, worker.FrameWidth, worker.FrameHeight));
        Rect picture = pictureArea();
        if (!worker.IsIdle || Source is not VisualizerViewModel source || picture.Width < 32.0)
        {
            return;
        }

        double pixelWidth = Math.Min(MaximumPixelWidth, picture.Width * VisualTreeHelper.GetDpi(this).DpiScaleX);
        source.Fill(worker.Request);
        worker.Request.PixelWidth = (int)Math.Round(pixelWidth);
        worker.Request.PixelHeight = (int)Math.Round(pixelWidth / Proportion);
        worker.Submit();
    }

    private void show(byte[] pixels, int width, int height)
    {
        if (_bitmap is null || _bitmap.PixelWidth != width || _bitmap.PixelHeight != height)
        {
            _bitmap = new WriteableBitmap(width, height, 96.0, 96.0, PixelFormats.Bgr32, null);
            InvalidateVisual();
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
    }
}
