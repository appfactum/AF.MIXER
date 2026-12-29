using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne von AF Prisma: zeigt die Bilder des <see cref="PrismaStagePainter"/> mit höchstens 40 Bildern je Sekunde.
/// Gezeichnet wird in einem Hintergrund-Thread, die Oberfläche übernimmt nur fertige Bilder; ist alles verklungen, steht
/// die Bühne still. Am Prisma ziehen verwandelt A in B, ein Strahl lässt sich allein anhören, rechts zeichnet man das Relief.
/// </summary>
public sealed class PrismaStage : FrameworkElement
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(PrismaEditorViewModel), typeof(PrismaStage), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (stage, change) => ((PrismaStage)stage).follow(change.OldValue as PrismaEditorViewModel, change.NewValue as PrismaEditorViewModel)));

    private const int MaximumPixelWidth = 1_562;
    private const double FrameSeconds = 1.0 / 40.0;
    private static readonly Brush s_ground = createGround();

    private readonly PrismaVoiceView[] _voices = new PrismaVoiceView[PrismaStagePainter.VoiceLimit];
    private readonly float[] _pitches = new float[PrismaStagePainter.VoiceLimit * PrismaStagePainter.PartialsPerVoice];
    private readonly float[] _levels = new float[PrismaStagePainter.VoiceLimit * PrismaStagePainter.PartialsPerVoice];
    private PrismaStagePainter? _painter;
    private WriteableBitmap? _bitmap;
    private Task? _drawing;
    private PrismaParameters? _shownSound;
    private PrismaStageView? _shownView;
    private TimeSpan _lastFrame;
    private bool _isHooked;
    private bool _isPressed;
    private bool _hasNewPicture;
    private bool _isViewStale;
    private PrismaEditorViewModel? _shownEditor;

    /// <summary>Erzeugt die Bühne.</summary>
    public PrismaStage()
    {
        ClipToBounds = true;
        Cursor = Cursors.Cross;
        Loaded += (_, _) => updateHook();
        Unloaded += (_, _) =>
        {
            letGo();
            unhook();
            releasePainter();
        };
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
        drawingContext.DrawRectangle(s_ground, null, new Rect(RenderSize));
        if (_bitmap is not null)
        {
            drawingContext.DrawImage(_bitmap, new Rect(RenderSize));
        }
    }

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);

        // Neues Bild in passender Größe mit dem nächsten Bildschirmbild.
        _shownSound = null;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Editor is { } editor && ActualWidth > 1.0 && ActualHeight > 1.0)
        {
            (float horizontal, float vertical) = locate(e);
            _isPressed = CaptureMouse();
            editor.PressStage(horizontal, vertical);
            if (!_isPressed)
            {
                editor.ReleaseStage();
            }
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_isPressed && Editor is { } editor)
        {
            (float horizontal, float vertical) = locate(e);
            editor.MoveStage(horizontal, vertical);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        letGo();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        letGo();
    }

    private static SolidColorBrush createGround()
    {
        SolidColorBrush brush = new(Color.FromRgb(0x0E, 0x0F, 0x13));
        brush.Freeze();
        return brush;
    }

    private (float X, float Y) locate(MouseEventArgs e)
    {
        Point point = e.GetPosition(this);
        return PrismaStagePainter.Locate(point.X / ActualWidth, point.Y / ActualHeight, ActualWidth, ActualHeight);
    }

    private void letGo()
    {
        if (_isPressed)
        {
            _isPressed = false;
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

        PrismaStagePainter painter = _painter ??= new PrismaStagePainter();
        PrismaParameters sound = editor.StageSound;
        PrismaSynthesizer? synthesizer = editor.Live;
        PrismaStageView view = _isPressed || _shownView is null || !ReferenceEquals(sound, _shownSound) || !ReferenceEquals(editor, _shownEditor) || _isViewStale ? editor.StageView : _shownView;
        int count = synthesizer?.CopyPartials(_voices, _pitches, _levels, PrismaStagePainter.PartialsPerVoice) ?? 0;
        bool isQuiet = !painter.IsMoving && count == 0 && ReferenceEquals(sound, _shownSound) && ReferenceEquals(view, _shownView);
        _lastFrame = now;
        if (isQuiet)
        {
            return;
        }

        _shownSound = sound;
        _shownView = view;
        _shownEditor = editor;
        _isViewStale = false;
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double shrink = Math.Min(1.0, MaximumPixelWidth / (ActualWidth * dpi.DpiScaleX));
        int width = Math.Max(1, (int)(ActualWidth * dpi.DpiScaleX * shrink));
        int height = Math.Max(1, (int)(ActualHeight * dpi.DpiScaleY * shrink));
        _hasNewPicture = true;
        _drawing = Task.Run(() =>
        {
            painter.Resize(width, height);
            painter.Draw(sound, view, _voices.AsSpan(0, count), _pitches, _levels, elapsedSeconds);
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

    // Neue Quelle: das nächste Bild holt die Zusätze neu.
    private void follow(PrismaEditorViewModel? previous, PrismaEditorViewModel? next)
    {
        previous?.PropertyChanged -= onEditorChanged;
        next?.PropertyChanged += onEditorChanged;
        _isViewStale = true;
    }

    private void onEditorChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArguments)
    {
        if (string.IsNullOrEmpty(eventArguments.PropertyName) || eventArguments.PropertyName == nameof(PrismaEditorViewModel.StageView))
        {
            _isViewStale = true;
        }
    }

    private void updateHook()
    {
        if (IsVisible && IsLoaded)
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
        PrismaStagePainter? painter = _painter;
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
