using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne von AF Schwarm: zeigt das Bild von <see cref="SwarmStageRenderer"/> (jeder Lichtpunkt eine Stimme) mit jedem
/// Bildschirmbild neu, solange sie sichtbar ist. Mit gedrückter Maustaste zieht man den Schwarm; losgelassen fliegt er
/// zurück zum Akkord.
/// </summary>
public sealed class SwarmStage : FrameworkElement
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(SwarmEditorViewModel), typeof(SwarmStage), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hinweis in der Mitte, solange nichts klingt.</summary>
    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(
        nameof(Hint), typeof(string), typeof(SwarmStage), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LabelWidth = 30.0;
    private const int MaximumPixelWidth = 1_600;
    private static readonly Brush s_labelBrush = frozen(Color.FromRgb(0x8A, 0x86, 0x7E));
    private static readonly Brush s_hintBrush = frozen(Color.FromRgb(0xAA, 0xA5, 0x9C));
    private static readonly Brush s_groundBrush = frozen(Color.FromRgb(0x07, 0x08, 0x0C));

    private readonly SwarmStageRenderer _renderer = new();
    private WriteableBitmap? _bitmap;
    private TimeSpan _lastFrame;
    private bool _isRenderingHooked;
    private bool _isGrabbing;
    private bool _wasLit;

    /// <summary>Erzeugt die Bühne.</summary>
    public SwarmStage()
    {
        ClipToBounds = true;
        Cursor = Cursors.Hand;
        Loaded += (_, _) => updateRenderingHook();
        Unloaded += (_, _) =>
        {
            letGo();
            unhookRendering();
        };
        IsVisibleChanged += (_, _) => updateRenderingHook();
    }

    /// <summary>Der Editor.</summary>
    public SwarmEditorViewModel? Editor
    {
        get => (SwarmEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Hinweis in der Mitte, solange nichts klingt.</summary>
    public string Hint
    {
        get => (string)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    private double StageWidth => Math.Max(1.0, ActualWidth - LabelWidth);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawRectangle(s_groundBrush, null, new Rect(RenderSize));
        if (ActualWidth < LabelWidth + 10.0 || ActualHeight < 10.0)
        {
            return;
        }

        if (_bitmap is not null)
        {
            drawingContext.DrawImage(_bitmap, new Rect(LabelWidth, 0.0, StageWidth, ActualHeight));
        }

        if (global::AF.Mixer.ViewModels.Film.FilmPointer.Grab is { } grabbed)
        {
            Point center = new(LabelWidth + (SwarmStageRenderer.HorizontalShare(grabbed.Pan) * StageWidth), SwarmStageRenderer.VerticalShare(grabbed.Pitch) * ActualHeight);
            drawingContext.DrawEllipse(null, new Pen(Brushes.White, 2.0), center, 13.0, 13.0);
            drawingContext.DrawEllipse(Brushes.White, null, center, 3.0, 3.0);
        }

        for (int octave = 1; octave <= 7; octave++)
        {
            FormattedText label = text("C" + octave.ToString(CultureInfo.InvariantCulture), 11.0, s_labelBrush);
            double center = SwarmStageRenderer.VerticalShare((octave + 1) * 12) * ActualHeight;
            drawingContext.DrawText(label, new Point(6.0, center - (label.Height / 2.0)));
        }

        if (!_wasLit && !string.IsNullOrEmpty(Hint))
        {
            FormattedText hint = text(Hint, 14.0, s_hintBrush);
            drawingContext.DrawText(hint, new Point(LabelWidth + ((StageWidth - hint.Width) / 2.0), (ActualHeight - hint.Height) / 2.0));
        }
    }

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        resizeBitmap();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _isGrabbing = CaptureMouse();
        Cursor = Cursors.SizeAll;
        grab(e.GetPosition(this));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_isGrabbing)
        {
            grab(e.GetPosition(this));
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

    private void grab(Point point) => Editor?.GrabStage(
        SwarmStageRenderer.PitchAt(Math.Clamp(point.Y / Math.Max(1.0, ActualHeight), 0.0, 1.0)),
        SwarmStageRenderer.PanAt((point.X - LabelWidth) / StageWidth));

    private void letGo()
    {
        if (!_isGrabbing)
        {
            return;
        }

        _isGrabbing = false;
        Cursor = Cursors.Hand;
        ReleaseMouseCapture();
        Editor?.ReleaseStage();
    }

    // Bild in Bildschirmpixeln, bei sehr großen Fenstern begrenzt (das Bild ist weich, WPF streckt es).
    private void resizeBitmap()
    {
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double pixelWidth = StageWidth * dpi.DpiScaleX;
        double pixelHeight = Math.Max(1.0, ActualHeight * dpi.DpiScaleY);
        double shrink = Math.Min(1.0, MaximumPixelWidth / pixelWidth);
        _renderer.Resize((int)Math.Max(1.0, pixelWidth * shrink), (int)Math.Max(1.0, pixelHeight * shrink));
        _bitmap = new WriteableBitmap(_renderer.Width, _renderer.Height, 96.0, 96.0, PixelFormats.Bgr32, null);
        copyPixels();
        InvalidateVisual();
    }

    private void copyPixels() => _bitmap?.WritePixels(new Int32Rect(0, 0, _renderer.Width, _renderer.Height), _renderer.Pixels, _renderer.Width * sizeof(uint), 0);

    private void onRendering(object? sender, EventArgs eventArguments)
    {
        TimeSpan now = eventArguments is RenderingEventArgs rendering ? rendering.RenderingTime : TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (global::AF.Mixer.ViewModels.Film.FilmClock.IsFilming)
        {
            now = TimeSpan.FromMilliseconds(global::AF.Mixer.ViewModels.Film.FilmClock.FilmMilliseconds);
        }

        if (now == _lastFrame || _bitmap is null)
        {
            return;
        }

        double elapsedSeconds = (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        _renderer.Draw(Editor?.Live, elapsedSeconds);
        bool isLit = _renderer.HasLight;
        if (isLit || _wasLit)
        {
            // Das Bild zeigt sich ohne neues OnRender; nur der Hinweis braucht eines.
            copyPixels();
            if (global::AF.Mixer.ViewModels.Film.FilmClock.IsFilming)
            {
                InvalidateVisual();
            }
        }

        if (isLit != _wasLit)
        {
            _wasLit = isLit;
            InvalidateVisual();
        }
    }

    private void updateRenderingHook()
    {
        if (IsVisible && IsLoaded)
        {
            if (!_isRenderingHooked)
            {
                CompositionTarget.Rendering += onRendering;
                _isRenderingHooked = true;
            }
        }
        else
        {
            unhookRendering();
        }
    }

    private void unhookRendering()
    {
        if (_isRenderingHooked)
        {
            CompositionTarget.Rendering -= onRendering;
            _isRenderingHooked = false;
        }
    }

    private FormattedText text(string content, double fontSize, Brush brush) => new(
        content, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), fontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static SolidColorBrush frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }
}
