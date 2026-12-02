using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Übersicht über das ganze Stück über dem Taktlineal: alle Clips aller Spuren als kleine Balken in Spurfarbe, die
/// Song-Abschnitte als Beschriftung, die Abspielposition und ein Rahmen in Akzentfarbe für den sichtbaren Ausschnitt.
/// Rahmen ziehen blättert, ein Rand des Rahmens zoomt, ein Klick daneben springt dorthin, Doppelklick zeigt alles.
/// Das Fenster folgt dem Farbschema der Displays (dunkel bzw. „Papier“).
/// </summary>
public sealed class ArrangementOverviewView : FrameworkElement
{
    /// <summary>Das Arrangement (liefert die Momentaufnahme und nimmt Blättern und Zoomen entgegen).</summary>
    public static readonly DependencyProperty ArrangementProperty = DependencyProperty.Register(
        nameof(Arrangement), typeof(ArrangementViewModel), typeof(ArrangementOverviewView), new FrameworkPropertyMetadata(null, (target, _) => ((ArrangementOverviewView)target).RefreshSnapshot(force: true)));

    /// <summary>Linker Rand des sichtbaren Ausschnitts in Schlägen.</summary>
    public static readonly DependencyProperty HorizontalOffsetBeatsProperty = RegisterDouble(nameof(HorizontalOffsetBeats));

    /// <summary>Sichtbare Breite in Schlägen.</summary>
    public static readonly DependencyProperty VisibleBeatsProperty = RegisterDouble(nameof(VisibleBeats));

    /// <summary>Länge der Zeitleiste in Schlägen.</summary>
    public static readonly DependencyProperty TimelineLengthBeatsProperty = RegisterDouble(nameof(TimelineLengthBeats));

    /// <summary>Abspielposition in Schlägen.</summary>
    public static readonly DependencyProperty PlayheadBeatProperty = RegisterDouble(nameof(PlayheadBeat));

    /// <summary>Fenster.</summary>
    public static readonly DependencyProperty WindowBrushProperty = RegisterBrush(nameof(WindowBrush), Brushes.Black);

    /// <summary>Rahmen des sichtbaren Ausschnitts (Akzentfarbe).</summary>
    public static readonly DependencyProperty FrameBrushProperty = RegisterBrush(nameof(FrameBrush), Brushes.Orange);

    /// <summary>Beschriftung der Abschnitte.</summary>
    public static readonly DependencyProperty LabelBrushProperty = RegisterBrush(nameof(LabelBrush), Brushes.Gray);

    /// <summary>Abspielposition.</summary>
    public static readonly DependencyProperty PlayheadBrushProperty = RegisterBrush(nameof(PlayheadBrush), Brushes.White);

    private const double EdgeGrip = 5.0;
    private const double LabelHeight = 13.0;
    private static readonly Typeface LabelTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Brush DarkDimBrush = Frozen(Color.FromArgb(0x8C, 0x0B, 0x0C, 0x0F));
    private static readonly Brush LightDimBrush = Frozen(Color.FromArgb(0x99, 0xD3, 0xCF, 0xC7));
    private readonly DispatcherTimer _refreshTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private ArrangementOverview? _snapshot;
    private DragMode _dragMode;
    private double _grabOffsetBeats;
    private double _fixedEdgeBeat;

    /// <summary>Erzeugt die Übersicht.</summary>
    public ArrangementOverviewView()
    {
        Focusable = false;
        SnapsToDevicePixels = true;
        SetResourceReference(WindowBrushProperty, "Brush.Display.Background");
        SetResourceReference(FrameBrushProperty, "Brush.Accent");
        SetResourceReference(LabelBrushProperty, "Brush.Display.Label");
        SetResourceReference(PlayheadBrushProperty, "Brush.Display.Text");
        // Clips ändern sich an vielen Stellen; ein ruhiger Takt genügt und kostet fast nichts (nur bei Änderung wird gezeichnet).
        _refreshTimer.Tick += (_, _) => RefreshSnapshot(force: false);
        IsVisibleChanged += (_, _) => UpdateTimer();
        Loaded += (_, _) => UpdateTimer();
        Unloaded += (_, _) => _refreshTimer.Stop();
    }

    private enum DragMode
    {
        None,
        Move,
        LeftEdge,
        RightEdge,
    }

    /// <summary>Das Arrangement.</summary>
    public ArrangementViewModel? Arrangement { get => (ArrangementViewModel?)GetValue(ArrangementProperty); set => SetValue(ArrangementProperty, value); }

    /// <summary>Linker Rand des sichtbaren Ausschnitts in Schlägen.</summary>
    public double HorizontalOffsetBeats { get => (double)GetValue(HorizontalOffsetBeatsProperty); set => SetValue(HorizontalOffsetBeatsProperty, value); }

    /// <summary>Sichtbare Breite in Schlägen.</summary>
    public double VisibleBeats { get => (double)GetValue(VisibleBeatsProperty); set => SetValue(VisibleBeatsProperty, value); }

    /// <summary>Länge der Zeitleiste in Schlägen.</summary>
    public double TimelineLengthBeats { get => (double)GetValue(TimelineLengthBeatsProperty); set => SetValue(TimelineLengthBeatsProperty, value); }

    /// <summary>Abspielposition in Schlägen.</summary>
    public double PlayheadBeat { get => (double)GetValue(PlayheadBeatProperty); set => SetValue(PlayheadBeatProperty, value); }

    /// <summary>Fenster.</summary>
    public Brush WindowBrush { get => (Brush)GetValue(WindowBrushProperty); set => SetValue(WindowBrushProperty, value); }

    /// <summary>Rahmen des sichtbaren Ausschnitts.</summary>
    public Brush FrameBrush { get => (Brush)GetValue(FrameBrushProperty); set => SetValue(FrameBrushProperty, value); }

    /// <summary>Beschriftung der Abschnitte.</summary>
    public Brush LabelBrush { get => (Brush)GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }

    /// <summary>Abspielposition.</summary>
    public Brush PlayheadBrush { get => (Brush)GetValue(PlayheadBrushProperty); set => SetValue(PlayheadBrushProperty, value); }

    private double Length => Math.Max(1.0, TimelineLengthBeats);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 20.0 || height < 16.0)
        {
            return;
        }

        Rect area = new(0, 0, width, height);
        drawingContext.DrawRoundedRectangle(WindowBrush, null, area, 3, 3);
        drawingContext.PushClip(new RectangleGeometry(area, 3, 3));
        double length = Length;
        ArrangementOverview? snapshot = _snapshot;
        if (snapshot is not null)
        {
            DrawSections(drawingContext, snapshot, width, height, length);
            DrawClips(drawingContext, snapshot, width, height, length);
        }

        // Sichtbarer Ausschnitt: außen abgedunkelt, innen der Rahmen.
        double frameLeft = Math.Clamp(HorizontalOffsetBeats / length * width, 0.0, width);
        double frameRight = Math.Clamp((HorizontalOffsetBeats + VisibleBeats) / length * width, frameLeft + 4.0, Math.Max(frameLeft + 4.0, width));
        // Außerhalb des Ausschnitts zurückgenommen: im dunklen Fenster abgedunkelt, im hellen („Papier“) vergraut.
        Brush dimBrush = DisplayScope.IsLight ? LightDimBrush : DarkDimBrush;
        drawingContext.DrawRectangle(dimBrush, null, new Rect(0, 0, frameLeft, height));
        if (frameRight < width)
        {
            drawingContext.DrawRectangle(dimBrush, null, new Rect(frameRight, 0, width - frameRight, height));
        }

        Pen framePen = new(FrameBrush, 1.5);
        drawingContext.PushOpacity(0.10);
        drawingContext.DrawRectangle(FrameBrush, null, new Rect(frameLeft, 0, frameRight - frameLeft, height));
        drawingContext.Pop();
        drawingContext.DrawRoundedRectangle(null, framePen, new Rect(frameLeft + 0.75, 0.75, Math.Max(1.0, frameRight - frameLeft - 1.5), height - 1.5), 3, 3);

        double playheadX = Math.Round(Math.Clamp(PlayheadBeat / length, 0.0, 1.0) * width);
        drawingContext.DrawRectangle(PlayheadBrush, null, new Rect(Math.Min(playheadX, width - 1.0), 0, 1.0, height));
        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (Arrangement is not { } arrangement || ActualWidth < 20.0)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            // Doppelklick: alles zeigen.
            if (arrangement.ZoomToFitCommand.CanExecute(null))
            {
                arrangement.ZoomToFitCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        double x = e.GetPosition(this).X;
        double beat = BeatAt(x);
        _dragMode = HitTestFrame(x);
        if (_dragMode == DragMode.None)
        {
            // Klick neben dem Rahmen: Ausschnitt dorthin (Mitte unter der Maus), dann weiterziehen.
            arrangement.ScrollOverviewTo(beat - (VisibleBeats / 2.0));
            _dragMode = DragMode.Move;
        }

        _grabOffsetBeats = beat - arrangement.HorizontalOffsetBeats;
        _fixedEdgeBeat = _dragMode == DragMode.LeftEdge ? arrangement.HorizontalOffsetBeats + arrangement.VisibleBeats : arrangement.HorizontalOffsetBeats;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        double x = e.GetPosition(this).X;
        if (_dragMode == DragMode.None || Arrangement is not { } arrangement)
        {
            Cursor = HitTestFrame(x) switch
            {
                DragMode.LeftEdge or DragMode.RightEdge => Cursors.SizeWE,
                DragMode.Move => Cursors.SizeAll,
                _ => Cursors.Hand,
            };
            return;
        }

        double beat = BeatAt(x);
        switch (_dragMode)
        {
            case DragMode.Move:
                arrangement.ScrollOverviewTo(beat - _grabOffsetBeats);
                break;
            case DragMode.LeftEdge:
                arrangement.SetOverviewRange(Math.Min(beat, _fixedEdgeBeat - 1.0), _fixedEdgeBeat, keepEnd: true);
                break;
            case DragMode.RightEdge:
                arrangement.SetOverviewRange(_fixedEdgeBeat, Math.Max(beat, _fixedEdgeBeat + 1.0));
                break;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        EndDrag();
        base.OnMouseLeftButtonUp(e);
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _dragMode = DragMode.None;
        base.OnLostMouseCapture(e);
    }

    private static DependencyProperty RegisterDouble(string name) => DependencyProperty.Register(
        name, typeof(double), typeof(ArrangementOverviewView), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty RegisterBrush(string name, Brush fallback) => DependencyProperty.Register(
        name, typeof(Brush), typeof(ArrangementOverviewView), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    private static Brush Frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    private void EndDrag()
    {
        _dragMode = DragMode.None;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    private void UpdateTimer()
    {
        if (IsVisible && IsLoaded)
        {
            RefreshSnapshot(force: true);
            _refreshTimer.Start();
        }
        else
        {
            _refreshTimer.Stop();
        }
    }

    private void RefreshSnapshot(bool force)
    {
        ArrangementOverview? next = Arrangement?.CreateOverview();
        if (force || next?.Signature != _snapshot?.Signature)
        {
            _snapshot = next;
            InvalidateVisual();
        }
    }

    private double BeatAt(double x) => Math.Clamp(x / Math.Max(1.0, ActualWidth), 0.0, 1.0) * Length;

    private DragMode HitTestFrame(double x)
    {
        double width = Math.Max(1.0, ActualWidth);
        double left = HorizontalOffsetBeats / Length * width;
        double right = (HorizontalOffsetBeats + VisibleBeats) / Length * width;
        if (Math.Abs(x - left) <= EdgeGrip && right - left > EdgeGrip * 2.0)
        {
            return DragMode.LeftEdge;
        }

        if (Math.Abs(x - right) <= EdgeGrip)
        {
            return DragMode.RightEdge;
        }

        if (Math.Abs(x - left) <= EdgeGrip)
        {
            return DragMode.LeftEdge;
        }

        return x > left && x < right ? DragMode.Move : DragMode.None;
    }

    private void DrawSections(DrawingContext drawingContext, ArrangementOverview snapshot, double width, double height, double length)
    {
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Pen linePen = new(LabelBrush, 1.0);
        double nextFreeX = 0.0;
        foreach (ArrangementOverviewSection section in snapshot.Sections.OrderBy(section => section.StartBeat))
        {
            double x = Math.Round(section.StartBeat / length * width) + 0.5;
            drawingContext.PushOpacity(0.5);
            drawingContext.DrawLine(linePen, new Point(x, 0), new Point(x, height));
            drawingContext.Pop();
            if (x < nextFreeX)
            {
                // Kein Platz für die Beschriftung: nur der Strich.
                continue;
            }

            FormattedText text = new(section.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelTypeface, 9.5, LabelBrush, pixelsPerDip)
            {
                MaxTextWidth = 120.0,
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
            };
            drawingContext.DrawText(text, new Point(x + 3.0, 0.5));
            nextFreeX = x + text.Width + 10.0;
        }
    }

    private void DrawClips(DrawingContext drawingContext, ArrangementOverview snapshot, double width, double height, double length)
    {
        if (snapshot.RowCount == 0)
        {
            return;
        }

        double top = LabelHeight + 1.0;
        double pitch = Math.Clamp((height - top - 3.0) / snapshot.RowCount, 1.0, 7.0);
        double barHeight = Math.Max(1.0, pitch - 1.5);
        Dictionary<string, Brush> brushes = [];
        foreach (ArrangementOverviewClip clip in snapshot.Clips)
        {
            double y = top + (clip.Row * pitch);
            if (y + barHeight > height - 1.0)
            {
                // Sehr viele Spuren: die untersten passen nicht mehr ins Fenster.
                continue;
            }

            if (!brushes.TryGetValue(clip.ColorResourceKey, out Brush? brush))
            {
                brush = TryFindResource(clip.ColorResourceKey) as Brush ?? LabelBrush;
                brushes[clip.ColorResourceKey] = brush;
            }

            double x = clip.StartBeat / length * width;
            double clipWidth = Math.Max(1.5, (clip.LengthBeats / length * width) - 0.5);
            drawingContext.DrawRectangle(brush, null, new Rect(x, y, clipWidth, barHeight));
        }
    }
}
