using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Klangkarte von AF Vector: zeigt die Bilder des <see cref="VectorStagePainter"/> mit höchstens 40 Bildern je Sekunde.
/// Gezeichnet wird in einem Hintergrund-Thread, die Oberfläche übernimmt nur fertige Bilder; ist alles verklungen, steht
/// die Bühne still. Ziehen verschiebt eine Quelle, ein Klick auf eine freie Stelle spielt dort, „Weg zeichnen“ nimmt den
/// nächsten Strich als Weg.
/// </summary>
public sealed class VectorStage : WpfElement
{
    /// <summary>Der Editor.</summary>
    public static readonly StyledProperty<VectorEditorViewModel?> EditorProperty = DependencyProperty.Register<VectorStage, VectorEditorViewModel?>(
        nameof(Editor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (stage, change) => ((VectorStage)stage).follow(change.OldValue as VectorEditorViewModel, change.NewValue as VectorEditorViewModel)));

    private const int MaximumPixelWidth = 1_562;
    private const double FrameSeconds = 1.0 / 40.0;
    private static readonly Brush s_ground = createGround();

    private readonly VectorTraveller[] _travellers = new VectorTraveller[VectorSynthesizer.MaximumVoices];
    private readonly float[] _weights = new float[VectorParameters.SourceCount];
    private readonly float[] _harmonics = new float[VectorSynthesizer.StageHarmonics];
    private VectorStagePainter? _painter;
    private WriteableBitmap? _bitmap;
    private Task? _drawing;
    private VectorParameters? _shownSound;
    private VectorStageView? _shownView;
    private TimeSpan _lastFrame;
    private bool _isHooked;
    private bool _isPressed;
    private bool _hasNewPicture;
    private bool _isViewStale;
    private VectorEditorViewModel? _shownEditor;

    /// <summary>Erzeugt die Bühne.</summary>
    public VectorStage()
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
        this.AddIsVisibleChangedHandler((_, _) => updateHook());
    }

    /// <summary>Der Editor.</summary>
    public VectorEditorViewModel? Editor
    {
        get => (VectorEditorViewModel?)GetValue(EditorProperty);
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
        if (Editor is { } editor && ActualWidth > 1.0 && ActualHeight > 1.0)
        {
            VectorPoint place = locate(e);
            _isPressed = CaptureMouse();
            editor.PressStage(place.X, place.Y, e.ClickCount == 2);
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
            VectorPoint place = locate(e);
            editor.MoveStage(place.X, place.Y);
        }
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

    private VectorPoint locate(MouseEventArgs e)
    {
        Point point = e.GetPosition(this);
        return VectorStagePainter.Locate(point.X / ActualWidth, point.Y / ActualHeight, ActualWidth, ActualHeight);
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

        VectorStagePainter painter = _painter ??= new VectorStagePainter();
        VectorParameters sound = editor.StageSound;
        VectorStageView view = _isPressed || _shownView is null || !ReferenceEquals(sound, _shownSound) || !ReferenceEquals(editor, _shownEditor) || _isViewStale ? editor.StageView : _shownView;
        int count = editor.Live?.CopyStage(_travellers, _weights, _harmonics) ?? 0;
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
            painter.Draw(sound, _travellers.AsSpan(0, count), _weights, _harmonics, view, elapsedSeconds);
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

    // Neue Auswahl, neuer Name oder gezeichneter Punkt: das nächste Bild holt die Zusätze neu.
    private void follow(VectorEditorViewModel? previous, VectorEditorViewModel? next)
    {
        previous?.PropertyChanged -= onEditorChanged;
        next?.PropertyChanged += onEditorChanged;
        _isViewStale = true;
    }

    private void onEditorChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArguments)
    {
        if (string.IsNullOrEmpty(eventArguments.PropertyName) || eventArguments.PropertyName == nameof(VectorEditorViewModel.StageView))
        {
            _isViewStale = true;
        }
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
        VectorStagePainter? painter = _painter;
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
