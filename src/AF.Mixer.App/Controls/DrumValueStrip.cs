using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Werte der gewählten Zeile im Drum-Editor: ein Balken je Schlag, genau unter seinem Schritt. Klicken oder Ziehen
/// setzt Lautstärke, Wahrscheinlichkeit, Verschiebung (von der Mitte aus) oder Wirbel; Ziehen über mehrere Schritte
/// malt eine Linie.
/// </summary>
public sealed class DrumValueStrip : TimelineElementBase
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(DrumEditorViewModel), typeof(DrumValueStrip),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnEditorChanged));

    /// <summary>Balkenfarbe (Farbe der gewählten Zeile).</summary>
    public static readonly DependencyProperty ValueBrushProperty = DependencyProperty.Register(
        nameof(ValueBrush), typeof(Brush), typeof(DrumValueStrip),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double VerticalPadding = 8.0;
    private const double BarWidthFraction = 0.55;
    private static readonly double[] GuideFractions = [0.0, 0.5, 1.0];

    private bool _isPainting;
    private int _lastPaintedStep = -1;
    private double _lastPaintedValue;

    /// <summary>Erzeugt die Spur.</summary>
    public DrumValueStrip()
    {
        Cursor = Cursors.UpArrow;
    }

    /// <summary>Der Editor.</summary>
    public DrumEditorViewModel? Editor
    {
        get => (DrumEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Balkenfarbe.</summary>
    public Brush ValueBrush
    {
        get => (Brush)GetValue(ValueBrushProperty);
        set => SetValue(ValueBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double laneWidth = ActualWidth;
        double laneHeight = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, laneWidth, laneHeight));
        if (Editor is not { IsActive: true } editor)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, laneWidth, laneHeight)));
        double usableHeight = Math.Max(1.0, laneHeight - (2.0 * VerticalPadding));
        Pen guidePen = CreateFrozenPen(BeatLineBrush, 1.0);
        foreach (double fraction in GuideFractions)
        {
            double guideY = Math.Round(VerticalPadding + (usableHeight * (1.0 - fraction))) + 0.5;
            drawingContext.DrawLine(guidePen, new Point(0, guideY), new Point(laneWidth, guideY));
        }

        DrawBeatGrid(drawingContext, 0, laneHeight);
        double stepBeats = editor.LaneStepBeats;
        double stepPixels = stepBeats * PixelsPerBeat;
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        int firstStep = Math.Max(0, (int)Math.Floor(firstVisibleBeat / stepBeats));
        int lastStep = Math.Min(editor.LaneStepCount - 1, (int)Math.Ceiling(lastVisibleBeat / stepBeats));
        double barWidth = Math.Max(2.0, stepPixels * BarWidthFraction);
        bool isCentered = editor.ActiveLane is DrumValueLane.Nudge or DrumValueLane.Pan;
        double middleY = VerticalPadding + (usableHeight / 2.0);
        for (int step = firstStep; step <= lastStep; step++)
        {
            if (editor.LaneValue(step) is not double value)
            {
                continue;
            }

            double barLeft = BeatToPixel(step * stepBeats) + ((stepPixels - barWidth) / 2.0);
            double valueY = VerticalPadding + (usableHeight * (1.0 - Math.Clamp(value, 0.0, 1.0)));
            Rect barRect = isCentered
                ? new Rect(barLeft, Math.Min(valueY, middleY), barWidth, Math.Max(2.0, Math.Abs(middleY - valueY)))
                : new Rect(barLeft, valueY, barWidth, Math.Max(2.0, VerticalPadding + usableHeight - valueY));
            drawingContext.DrawRoundedRectangle(ValueBrush, null, barRect, 2, 2);
        }

        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        if (Editor is not { IsActive: true } editor)
        {
            return;
        }

        _isPainting = true;
        _lastPaintedStep = -1;
        CaptureMouse();
        editor.BeginLaneEdit();
        PaintAt(mouseButtonEventArguments.GetPosition(this));
        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        if (_isPainting)
        {
            PaintAt(mouseEventArguments.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonUp(mouseButtonEventArguments);
        EndPainting();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        EndPainting();
    }

    private static void OnEditorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        DrumValueStrip lane = (DrumValueStrip)dependencyObject;
        if (changeArguments.OldValue is DrumEditorViewModel oldEditor)
        {
            oldEditor.StepsChanged -= lane.OnStepsChanged;
        }

        if (changeArguments.NewValue is DrumEditorViewModel newEditor)
        {
            newEditor.StepsChanged += lane.OnStepsChanged;
        }
    }

    // Ziehen über mehrere Schritte: die übersprungenen Schritte bekommen Zwischenwerte (eine gerade Linie).
    private void PaintAt(Point position)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        double usableHeight = Math.Max(1.0, ActualHeight - (2.0 * VerticalPadding));
        double value = Math.Clamp(1.0 - ((position.Y - VerticalPadding) / usableHeight), 0.0, 1.0);
        int step = Math.Clamp((int)Math.Floor(PixelToBeat(position.X) / editor.LaneStepBeats), 0, Math.Max(0, editor.LaneStepCount - 1));
        if (_lastPaintedStep >= 0 && Math.Abs(step - _lastPaintedStep) > 1)
        {
            int direction = Math.Sign(step - _lastPaintedStep);
            for (int between = _lastPaintedStep + direction; between != step; between += direction)
            {
                double fraction = (between - _lastPaintedStep) / (double)(step - _lastPaintedStep);
                editor.SetLaneValue(between, _lastPaintedValue + ((value - _lastPaintedValue) * fraction));
            }
        }

        editor.SetLaneValue(step, value);
        _lastPaintedStep = step;
        _lastPaintedValue = value;
    }

    private void EndPainting()
    {
        if (!_isPainting)
        {
            return;
        }

        _isPainting = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        Editor?.EndLaneEdit();
    }

    private void OnStepsChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();
}
