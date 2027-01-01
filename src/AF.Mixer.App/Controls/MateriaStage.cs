using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne von AF Materia: zeigt die Bilder des <see cref="MateriaStagePainter"/> mit höchstens 40 Bildern je Sekunde.
/// Gezeichnet wird in einem Hintergrund-Thread, die Oberfläche übernimmt nur fertige Bilder; ist alles verklungen, steht
/// die Bühne still. Ein Klick schlägt den Körper genau dort an.
/// </summary>
public sealed class MateriaStage : WpfElement
{
    /// <summary>Der Editor.</summary>
    public static readonly StyledProperty<MateriaEditorViewModel?> EditorProperty = DependencyProperty.Register<MateriaStage, MateriaEditorViewModel?>(
        nameof(Editor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const int MaximumPixelWidth = 1_562;
    private const double FrameSeconds = 1.0 / 40.0;
    private static readonly Brush s_ground = createGround();

    private readonly float[] _amplitudesA = new float[MateriaSynthesizer.StagePartials];
    private readonly float[] _amplitudesB = new float[MateriaSynthesizer.StagePartials];
    private MateriaStagePainter? _painter;
    private WriteableBitmap? _bitmap;
    private Task? _drawing;
    private MateriaParameters? _shownSound;
    private MateriaStageState _state;
    private TimeSpan _lastFrame;
    private bool _isHooked;
    private bool _isStriking;
    private bool _hasNewPicture;

    /// <summary>Erzeugt die Bühne.</summary>
    public MateriaStage()
    {
        ClipToBounds = true;
        Cursor = Cursors.Hand;
        Loaded += (_, _) => updateHook();
        Unloaded += (_, _) =>
        {
            letGo();
            unhook();
            releasePainter();
        };
        this.AddIsVisibleChangedHandler((_, _) => updateHook());
    }

    /// <summary>Der Editor.</summary>
    public MateriaEditorViewModel? Editor
    {
        get => (MateriaEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawRectangle(s_ground, null, new Rect(RenderSize));
        if (_bitmap is not null)
        {
            drawingContext.DrawImage(_bitmap, new Rect(RenderSize));
        }
    }

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedEventArgs sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);

        // Neues Bild in passender Größe mit dem nächsten Bildschirmbild.
        _shownSound = null;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Editor is { } editor && _painter is { } painter && ActualWidth > 1.0)
        {
            MateriaParameters sound = editor.StageSound;
            (bool isBodyB, double position) = painter.Locate(e.GetPosition(this).X / ActualWidth, sound.Bodies[0].Shape, sound.Bodies[1].Shape);
            _isStriking = CaptureMouse();
            editor.StrikeStage(isBodyB, position);
            if (!_isStriking)
            {
                editor.ReleaseStage();
            }
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        letGo();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(RoutedEventArgs e)
    {
        base.OnLostMouseCapture(e);
        letGo();
    }

    private static SolidColorBrush createGround()
    {
        SolidColorBrush brush = new(Color.FromRgb(0x0E, 0x0F, 0x13));
        return brush;
    }

    private void letGo()
    {
        if (_isStriking)
        {
            _isStriking = false;
            ReleaseMouseCapture();
            Editor?.ReleaseStage();
        }
    }

    private void onRendering(object? sender, EventArgs eventArguments)
    {
        if (_drawing is { IsCompleted: false } || Editor is not { } editor || ActualWidth < 10.0 || ActualHeight < 10.0)
        {
            return;
        }

        takePicture();
        TimeSpan now = eventArguments is RenderingEventArgs rendering ? rendering.RenderingTime : TimeSpan.FromMilliseconds(Environment.TickCount64);
        double elapsedSeconds = (now - _lastFrame).TotalSeconds;
        if (elapsedSeconds < FrameSeconds && _painter is not null)
        {
            return;
        }

        MateriaStagePainter painter = _painter ??= new MateriaStagePainter();
        MateriaParameters sound = editor.StageSound;
        MateriaStageState state = editor.Live?.CopyStage(_amplitudesA, _amplitudesB) ?? default;
        bool isQuiet = !painter.IsMoving && state == _state && ReferenceEquals(sound, _shownSound) && !hasLight(_amplitudesA) && !hasLight(_amplitudesB);
        _lastFrame = now;
        if (isQuiet)
        {
            return;
        }

        _shownSound = sound;
        _state = state;
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double shrink = Math.Min(1.0, MaximumPixelWidth / (ActualWidth * dpi.DpiScaleX));
        int width = Math.Max(1, (int)(ActualWidth * dpi.DpiScaleX * shrink));
        int height = Math.Max(1, (int)(ActualHeight * dpi.DpiScaleY * shrink));
        float[] amplitudesA = _amplitudesA;
        float[] amplitudesB = _amplitudesB;
        _hasNewPicture = true;
        _drawing = Task.Run(() =>
        {
            painter.Resize(width, height);
            painter.Draw(sound, amplitudesA, amplitudesB, state, elapsedSeconds);
        });
    }

    // Übernimmt das fertige Bild des Hintergrund-Threads.
    private void takePicture()
    {
        if (!_hasNewPicture || _drawing is not { IsCompletedSuccessfully: true } || _painter is not { Width: > 0 } painter)
        {
            return;
        }

        _hasNewPicture = false;
        if (_bitmap is null || _bitmap.PixelWidth != painter.Width || _bitmap.PixelHeight != painter.Height)
        {
            _bitmap = new WriteableBitmap(painter.Width, painter.Height, 96.0, 96.0, PixelFormats.Pbgra32, null);
            InvalidateVisual();
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, painter.Width, painter.Height), painter.PixelAddress, painter.RowBytes * painter.Height, painter.RowBytes);
    }

    private static bool hasLight(float[] amplitudes)
    {
        foreach (float amplitude in amplitudes)
        {
            if (amplitude > 1e-4f)
            {
                return true;
            }
        }

        return false;
    }

    private void updateHook()
    {
        if (IsVisibleInTree && IsLoaded)
        {
            if (!_isHooked)
            {
                CompositionTarget.Rendering += onRendering;
                _isHooked = true;
            }
        }
        else
        {
            unhook();
        }
    }

    private void unhook()
    {
        if (_isHooked)
        {
            CompositionTarget.Rendering -= onRendering;
            _isHooked = false;
        }
    }

    private void releasePainter()
    {
        MateriaStagePainter? painter = _painter;
        Task? drawing = _drawing;
        _painter = null;
        _drawing = null;
        _hasNewPicture = false;
        _shownSound = null;
        if (painter is null)
        {
            return;
        }

        if (drawing is { IsCompleted: false })
        {
            _ = drawing.ContinueWith(_ => painter.Dispose(), TaskScheduler.Default);
        }
        else
        {
            painter.Dispose();
        }
    }
}
