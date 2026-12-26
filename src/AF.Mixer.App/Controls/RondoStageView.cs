using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Rondo;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Bühne von AF Rondo: zeichnet <see cref="RondoStageRenderer"/> und reicht Maus und Tastatur an das Fenster-Modell. Sie
/// gibt auch den Takt für das ganze Fenster vor (einmal je Bildschirmbild); steht alles still, wird nichts gezeichnet.
/// </summary>
public sealed class RondoStageView : FrameworkElement
{
    /// <summary>Das Fenster-Modell.</summary>
    public static readonly DependencyProperty RondoProperty = DependencyProperty.Register(
        nameof(Rondo), typeof(RondoViewModel), typeof(RondoStageView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onRondoChanged));

    /// <summary>Weniger Bewegung.</summary>
    public static readonly DependencyProperty ReducesMotionProperty = DependencyProperty.Register(
        nameof(ReducesMotion), typeof(bool), typeof(RondoStageView), new FrameworkPropertyMetadata(false));

    private static readonly SolidColorBrush s_groundBrush = createGround();

    private readonly RondoDrawingCanvas _canvas;
    private TimeSpan _lastFrame;
    private bool _isHooked;
    private bool _isDragging;

    /// <summary>Erzeugt die Bühne.</summary>
    public RondoStageView()
    {
        _canvas = new RondoDrawingCanvas(this);
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Hand;
        Loaded += (_, _) => updateHook();
        Unloaded += (_, _) => updateHook();
        IsVisibleChanged += (_, _) => updateHook();
    }

    /// <summary>Das Fenster-Modell.</summary>
    public RondoViewModel? Rondo
    {
        get => (RondoViewModel?)GetValue(RondoProperty);
        set => SetValue(RondoProperty, value);
    }

    /// <summary>Weniger Bewegung.</summary>
    public bool ReducesMotion
    {
        get => (bool)GetValue(ReducesMotionProperty);
        set => SetValue(ReducesMotionProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawRoundedRectangle(s_groundBrush, null, new Rect(RenderSize), 8.0, 8.0);
        if (Rondo is RondoViewModel rondo)
        {
            _canvas.Begin(drawingContext);
            rondo.Stage.Draw(_canvas);
            _canvas.End();
        }

        if (IsKeyboardFocused)
        {
            drawingContext.DrawRoundedRectangle(null, new Pen(TryFindResource("Brush.Accent") as Brush ?? Brushes.Orange, 1.5), new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2)), 6, 6);
        }
    }

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        Rondo?.ResizeStage(ActualWidth, ActualHeight);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _canvas.ForgetTexts();
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        Point position = e.GetPosition(this);
        if (Rondo?.BeginStageDrag(position.X, position.Y) == true)
        {
            _isDragging = CaptureMouse();
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        Point position = e.GetPosition(this);
        if (_isDragging)
        {
            Rondo?.DragStage(position.X, position.Y);
        }
        else
        {
            Rondo?.HoverStage(position.X, position.Y);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        endDrag();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        endDrag();
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Rondo?.LeaveStage();
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseRightButtonUp(e);
        Point position = e.GetPosition(this);
        IReadOnlyList<MenuEntryViewModel> entries = Rondo?.BuildStepMenu(position.X, position.Y) ?? [];
        if (entries.Count == 0)
        {
            return;
        }

        System.Windows.Controls.ContextMenu menu = new() { ItemsSource = entries, PlacementTarget = this, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        if (TryFindResource("ContextMenu.Bound") is Style menuStyle)
        {
            menu.Style = menuStyle;
        }

        menu.IsOpen = true;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (Rondo is not RondoViewModel rondo || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left:
                rondo.MoveCursor(0, -1);
                break;
            case Key.Right:
                rondo.MoveCursor(0, 1);
                break;
            case Key.PageUp:
                rondo.MoveCursor(-1, 0);
                break;
            case Key.PageDown:
                rondo.MoveCursor(1, 0);
                break;
            case Key.Up:
                rondo.NudgeCursor(1);
                break;
            case Key.Down:
                rondo.NudgeCursor(-1);
                break;
            case Key.Enter:
                rondo.NudgeCursor(0);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);

    private void endDrag()
    {
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        ReleaseMouseCapture();
        Rondo?.EndStageDrag();
    }

    private static void onRondoChanged(DependencyObject element, DependencyPropertyChangedEventArgs changeArguments)
    {
        RondoStageView view = (RondoStageView)element;
        if (changeArguments.OldValue is RondoViewModel previous)
        {
            previous.StageChanged -= view.onStageChanged;
        }

        if (changeArguments.NewValue is RondoViewModel next)
        {
            next.StageChanged += view.onStageChanged;
            next.ResizeStage(view.ActualWidth, view.ActualHeight);
        }
    }

    private void onStageChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();

    private void onRendering(object? sender, EventArgs eventArguments)
    {
        TimeSpan now = eventArguments is RenderingEventArgs rendering ? rendering.RenderingTime : TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (global::AF.Mixer.ViewModels.Film.FilmClock.IsFilming)
        {
            now = TimeSpan.FromMilliseconds(1.0 + global::AF.Mixer.ViewModels.Film.FilmClock.FilmMilliseconds);
        }

        if (now == _lastFrame || Rondo is not RondoViewModel rondo)
        {
            return;
        }

        double elapsedSeconds = _lastFrame == TimeSpan.Zero ? 0.016 : (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        if (rondo.Tick(elapsedSeconds, ReducesMotion))
        {
            InvalidateVisual();
        }
    }

    private void updateHook()
    {
        bool shouldRun = IsVisible && IsLoaded;
        if (shouldRun == _isHooked)
        {
            return;
        }

        _isHooked = shouldRun;
        if (shouldRun)
        {
            _lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += onRendering;
        }
        else
        {
            CompositionTarget.Rendering -= onRendering;
        }
    }

    private static SolidColorBrush createGround()
    {
        SolidColorBrush brush = new(Color.FromRgb(0x10, 0x13, 0x18));
        brush.Freeze();
        return brush;
    }
}

/// <summary>Vorschau von AF Rondo: Die kommenden Töne laufen auf die Jetzt-Linie zu.</summary>
public sealed class RondoPreviewView : FrameworkElement
{
    /// <summary>Das Fenster-Modell.</summary>
    public static readonly DependencyProperty RondoProperty = DependencyProperty.Register(
        nameof(Rondo), typeof(RondoViewModel), typeof(RondoPreviewView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onRondoChanged));

    private static readonly SolidColorBrush s_groundBrush = new(Color.FromRgb(0x10, 0x13, 0x18));

    private readonly RondoDrawingCanvas _canvas;
    private double _drawnBeat = double.NaN;
    private bool _isHooked;

    /// <summary>Erzeugt die Vorschau.</summary>
    public RondoPreviewView()
    {
        _canvas = new RondoDrawingCanvas(this);
        ClipToBounds = true;
        Loaded += (_, _) => updateHook();
        Unloaded += (_, _) => updateHook();
        IsVisibleChanged += (_, _) => updateHook();
    }

    /// <summary>Das Fenster-Modell.</summary>
    public RondoViewModel? Rondo
    {
        get => (RondoViewModel?)GetValue(RondoProperty);
        set => SetValue(RondoProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawRoundedRectangle(s_groundBrush, null, new Rect(RenderSize), 8.0, 8.0);
        if (Rondo is not RondoViewModel rondo)
        {
            return;
        }

        _drawnBeat = rondo.ClipBeat;
        rondo.Preview.Width = ActualWidth;
        rondo.Preview.Height = ActualHeight;
        _canvas.Begin(drawingContext);
        rondo.Preview.Draw(_canvas, _drawnBeat);
        _canvas.End();
    }

    /// <inheritdoc />
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _canvas.ForgetTexts();
        InvalidateVisual();
    }

    private static void onRondoChanged(DependencyObject element, DependencyPropertyChangedEventArgs changeArguments)
    {
        RondoPreviewView view = (RondoPreviewView)element;
        if (changeArguments.OldValue is RondoViewModel previous)
        {
            previous.StageChanged -= view.onStageChanged;
        }

        if (changeArguments.NewValue is RondoViewModel next)
        {
            next.StageChanged += view.onStageChanged;
        }
    }

    private void onStageChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();

    private void onRendering(object? sender, EventArgs eventArguments)
    {
        // NaN = steht; NaN ist nie gleich NaN, daher Equals.
        if (Rondo is RondoViewModel rondo && !rondo.ClipBeat.Equals(_drawnBeat))
        {
            InvalidateVisual();
        }
    }

    private void updateHook()
    {
        bool shouldRun = IsVisible && IsLoaded;
        if (shouldRun == _isHooked)
        {
            return;
        }

        _isHooked = shouldRun;
        if (shouldRun)
        {
            CompositionTarget.Rendering += onRendering;
        }
        else
        {
            CompositionTarget.Rendering -= onRendering;
        }
    }
}

/// <summary>Kleines Bild eines Musters (Variationen, Stammbaum).</summary>
public sealed class RondoThumbnailView : FrameworkElement
{
    /// <summary>Das Muster.</summary>
    public static readonly DependencyProperty PatternProperty = DependencyProperty.Register(
        nameof(Pattern), typeof(AF.Mixer.Model.RondoPattern), typeof(RondoThumbnailView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly RondoDrawingCanvas _canvas;

    /// <summary>Erzeugt das Bild.</summary>
    public RondoThumbnailView()
    {
        _canvas = new RondoDrawingCanvas(this);
        IsHitTestVisible = false;
    }

    /// <summary>Das Muster.</summary>
    public AF.Mixer.Model.RondoPattern? Pattern
    {
        get => (AF.Mixer.Model.RondoPattern?)GetValue(PatternProperty);
        set => SetValue(PatternProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double size = Math.Min(ActualWidth, ActualHeight);
        if (Pattern is null || size < 8.0)
        {
            return;
        }

        drawingContext.PushTransform(new TranslateTransform((ActualWidth - size) / 2.0, (ActualHeight - size) / 2.0));
        _canvas.Begin(drawingContext);
        RondoThumbnail.Draw(_canvas, Pattern, size);
        _canvas.End();
        drawingContext.Pop();
    }
}
