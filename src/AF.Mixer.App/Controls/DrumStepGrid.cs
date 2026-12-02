using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schritt-Raster des Drum-Editors: eine Zeile je Sound, ein Feld je Schritt über den ganzen Clip.
/// Klick setzt, Ziehen malt weiter, Klick auf ein volles Feld (oder Rechtsklick) löscht. Helligkeit = Lautstärke,
/// gestrichelter Rand = Wahrscheinlichkeit, Teilstriche = Wirbel, verschoben gezeichnet = Verschiebung.
/// Tastatur: Pfeile wandern, Eingabe setzt/löscht (die Leertaste bleibt Start/Stopp), 1 – 4 Lautstärke, R Wirbel, Entf löscht.
/// </summary>
public sealed class DrumStepGrid : TimelineElementBase
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(DrumEditorViewModel), typeof(DrumStepGrid),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnEditorChanged));

    /// <summary>Leeres Feld.</summary>
    public static readonly DependencyProperty EmptyCellBrushProperty = DependencyProperty.Register(
        nameof(EmptyCellBrush), typeof(Brush), typeof(DrumStepGrid),
        new FrameworkPropertyMetadata(Brushes.Gainsboro, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Leeres Feld auf jedem zweiten Schlag (Gruppierung der Viertel).</summary>
    public static readonly DependencyProperty AlternateEmptyCellBrushProperty = DependencyProperty.Register(
        nameof(AlternateEmptyCellBrush), typeof(Brush), typeof(DrumStepGrid),
        new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund der gewählten Zeile.</summary>
    public static readonly DependencyProperty SelectedRowBrushProperty = DependencyProperty.Register(
        nameof(SelectedRowBrush), typeof(Brush), typeof(DrumStepGrid),
        new FrameworkPropertyMetadata(Brushes.AliceBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Rahmen der Tastatur-Markierung.</summary>
    public static readonly DependencyProperty CursorBrushProperty = DependencyProperty.Register(
        nameof(CursorBrush), typeof(Brush), typeof(DrumStepGrid),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double CellInset = 1.5;
    private const double CellVerticalInset = 4.0;
    private const double CellCornerRadius = 3.0;

    private (int Row, int Step)? _hoverCell;
    private bool _isPainting;

    /// <summary>Erzeugt das Raster.</summary>
    public DrumStepGrid()
    {
        Focusable = true;
        FocusVisualStyle = null;
        Cursor = Cursors.Hand;
    }

    /// <summary>Der Editor.</summary>
    public DrumEditorViewModel? Editor
    {
        get => (DrumEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Leeres Feld.</summary>
    public Brush EmptyCellBrush
    {
        get => (Brush)GetValue(EmptyCellBrushProperty);
        set => SetValue(EmptyCellBrushProperty, value);
    }

    /// <summary>Leeres Feld auf jedem zweiten Schlag.</summary>
    public Brush AlternateEmptyCellBrush
    {
        get => (Brush)GetValue(AlternateEmptyCellBrushProperty);
        set => SetValue(AlternateEmptyCellBrushProperty, value);
    }

    /// <summary>Hintergrund der gewählten Zeile.</summary>
    public Brush SelectedRowBrush
    {
        get => (Brush)GetValue(SelectedRowBrushProperty);
        set => SetValue(SelectedRowBrushProperty, value);
    }

    /// <summary>Rahmen der Tastatur-Markierung.</summary>
    public Brush CursorBrush
    {
        get => (Brush)GetValue(CursorBrushProperty);
        set => SetValue(CursorBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double gridWidth = ActualWidth;
        double gridHeight = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, gridWidth, gridHeight));
        if (Editor is not { IsActive: true } editor)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, gridWidth, gridHeight)));
        double stepBeats = editor.StepBeats;
        double stepPixels = stepBeats * PixelsPerBeat;
        int stepCount = editor.StepCount;
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        int firstStep = Math.Max(0, (int)Math.Floor(firstVisibleBeat / stepBeats));
        int lastStep = Math.Min(stepCount - 1, (int)Math.Ceiling(lastVisibleBeat / stepBeats));
        double rowHeight = DrumEditorViewModel.RowHeight;
        Pen barLinePen = CreateFrozenPen(BarLineBrush, 1.0);
        Pen cursorPen = CreateFrozenPen(CursorBrush, 2.0);
        Pen hoverPen = CreateFrozenPen(WithOpacity(CursorBrush, 0.5), 1.0);
        int beatsPerBar = Math.Max(1, BeatsPerBar);

        for (int rowIndex = 0; rowIndex < editor.Rows.Count; rowIndex++)
        {
            DrumRowViewModel row = editor.Rows[rowIndex];
            double rowTop = rowIndex * rowHeight;
            if (rowTop > gridHeight)
            {
                break;
            }

            if (row.IsSelected)
            {
                drawingContext.DrawRectangle(SelectedRowBrush, null, new Rect(0, rowTop, gridWidth, rowHeight));
            }

            Brush rowBrush = TryFindResource(row.ColorResourceKey) as Brush ?? CursorBrush;
            Pen probabilityPen = new(rowBrush, 1.5) { DashStyle = DashStyles.Dash };
            probabilityPen.Freeze();
            Pen solidPen = CreateFrozenPen(rowBrush, 1.0);
            Pen rollPen = CreateFrozenPen(Background, 1.5);
            for (int step = firstStep; step <= lastStep; step++)
            {
                double stepStartBeat = step * stepBeats;
                double cellLeft = BeatToPixel(stepStartBeat) + CellInset;
                double cellWidth = Math.Max(1.0, stepPixels - (2.0 * CellInset));
                Rect cellRect = new(cellLeft, rowTop + CellVerticalInset, cellWidth, rowHeight - (2.0 * CellVerticalInset));
                if (editor.HitAt(rowIndex, step) is not { } hit)
                {
                    bool isAlternateBeat = ((int)Math.Floor(stepStartBeat + 1e-9) % 2) == 1;
                    drawingContext.DrawRoundedRectangle(isAlternateBeat ? AlternateEmptyCellBrush : EmptyCellBrush, null, cellRect, CellCornerRadius, CellCornerRadius);
                }
                else
                {
                    DrawHit(drawingContext, hit, cellRect, stepStartBeat, rowBrush, solidPen, probabilityPen, rollPen);
                }

                if (IsKeyboardFocused && rowIndex == editor.CursorRowIndex && step == editor.CursorStep)
                {
                    drawingContext.DrawRoundedRectangle(null, cursorPen, cellRect, CellCornerRadius, CellCornerRadius);
                }
                else if (_hoverCell is (int hoverRow, int hoverStep) && hoverRow == rowIndex && hoverStep == step)
                {
                    drawingContext.DrawRoundedRectangle(null, hoverPen, cellRect, CellCornerRadius, CellCornerRadius);
                }
            }
        }

        // Taktlinien über dem Raster, damit Takt 1, 2, 3 … deutlich getrennt sind.
        for (int beat = (int)Math.Ceiling(firstVisibleBeat); beat <= (int)Math.Floor(lastVisibleBeat); beat++)
        {
            if (beat % beatsPerBar == 0 && beat > 0 && beat * 1.0 < stepCount * stepBeats + 1e-9)
            {
                double lineX = Math.Round(BeatToPixel(beat)) + 0.5;
                drawingContext.DrawLine(barLinePen, new Point(lineX, 0), new Point(lineX, editor.Rows.Count * rowHeight));
            }
        }

        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        BeginPaintAt(mouseButtonEventArguments, erase: false);
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonDown(mouseButtonEventArguments);
        BeginPaintAt(mouseButtonEventArguments, erase: true);
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        (int Row, int Step)? cell = CellAt(mouseEventArguments.GetPosition(this));
        if (_isPainting && cell is (int row, int step))
        {
            Editor?.PaintAt(row, step);
        }

        if (cell != _hoverCell)
        {
            _hoverCell = cell;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonUp(mouseButtonEventArguments);
        EndPaint();
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonUp(mouseButtonEventArguments);
        EndPaint();
        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseLeave(mouseEventArguments);
        _hoverCell = null;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        EndPaint();
    }

    /// <inheritdoc />
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs keyboardFocusChangedEventArguments)
    {
        base.OnGotKeyboardFocus(keyboardFocusChangedEventArguments);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs keyboardFocusChangedEventArguments)
    {
        base.OnLostKeyboardFocus(keyboardFocusChangedEventArguments);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs keyEventArguments)
    {
        base.OnKeyDown(keyEventArguments);
        if (Editor is not { IsActive: true } editor || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        bool handled = true;
        switch (keyEventArguments.Key)
        {
            case Key.Left:
                editor.MoveCursor(0, -1);
                break;
            case Key.Right:
                editor.MoveCursor(0, 1);
                break;
            case Key.Up:
                editor.MoveCursor(-1, 0);
                break;
            case Key.Down:
                editor.MoveCursor(1, 0);
                break;
            case Key.Enter:
                editor.ToggleAtCursor();
                break;
            case Key.D1 or Key.NumPad1:
                editor.SetVelocityLevelAtCursor(1);
                break;
            case Key.D2 or Key.NumPad2:
                editor.SetVelocityLevelAtCursor(2);
                break;
            case Key.D3 or Key.NumPad3:
                editor.SetVelocityLevelAtCursor(3);
                break;
            case Key.D4 or Key.NumPad4:
                editor.SetVelocityLevelAtCursor(4);
                break;
            case Key.R:
                editor.CycleRollAtCursor();
                break;
            case Key.Delete or Key.Back:
                editor.DeleteAtCursor();
                break;
            case Key.Escape:
                editor.CancelPaint();
                ReleaseMouseCapture();
                break;
            default:
                handled = false;
                break;
        }

        keyEventArguments.Handled = handled;
    }

    private static void OnEditorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        DrumStepGrid grid = (DrumStepGrid)dependencyObject;
        if (changeArguments.OldValue is DrumEditorViewModel oldEditor)
        {
            oldEditor.StepsChanged -= grid.OnStepsChanged;
        }

        if (changeArguments.NewValue is DrumEditorViewModel newEditor)
        {
            newEditor.StepsChanged += grid.OnStepsChanged;
        }
    }

    private void DrawHit(DrawingContext drawingContext, PianoNoteViewModel hit, Rect cellRect, double stepStartBeat, Brush rowBrush, Pen solidPen, Pen probabilityPen, Pen rollPen)
    {
        // Verschiebung sichtbar machen: das Feld rückt um die Abweichung vom Raster.
        double nudgePixels = (hit.StartBeat - stepStartBeat) * PixelsPerBeat;
        Rect hitRect = new(cellRect.X + nudgePixels, cellRect.Y, cellRect.Width, cellRect.Height);
        double opacity = (0.35 + (0.65 * hit.Velocity)) * (hit.IsMuted ? 0.3 : 1.0);
        drawingContext.DrawRoundedRectangle(WithOpacity(rowBrush, opacity), hit.Probability < 0.999 ? probabilityPen : solidPen, hitRect, CellCornerRadius, CellCornerRadius);

        if (hit.Repeats > 1)
        {
            for (int repeatIndex = 1; repeatIndex < hit.Repeats; repeatIndex++)
            {
                double separatorX = hitRect.X + (hitRect.Width * repeatIndex / hit.Repeats);
                drawingContext.DrawLine(rollPen, new Point(separatorX, hitRect.Y + 3), new Point(separatorX, hitRect.Bottom - 3));
            }
        }

        if (hit.Probability < 0.999 && hitRect.Width >= 24)
        {
            FormattedText probabilityLabel = CreateLabel(
                string.Format(CultureInfo.CurrentCulture, "{0:0}%", hit.Probability * 100.0), TextBrush, Math.Max(8.0, LabelFontSize - 2.0), FontWeights.SemiBold);
            drawingContext.DrawText(probabilityLabel, new Point(hitRect.X + ((hitRect.Width - probabilityLabel.Width) / 2.0), hitRect.Bottom - probabilityLabel.Height));
        }
    }

    private void BeginPaintAt(MouseButtonEventArgs mouseButtonEventArguments, bool erase)
    {
        Focus();
        if (Editor is not { IsActive: true } editor || CellAt(mouseButtonEventArguments.GetPosition(this)) is not (int row, int step))
        {
            return;
        }

        _isPainting = true;
        CaptureMouse();
        editor.BeginPaint(row, step, erase);
        mouseButtonEventArguments.Handled = true;
    }

    private void EndPaint()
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

        Editor?.EndPaint();
    }

    private (int Row, int Step)? CellAt(Point position)
    {
        if (Editor is not { IsActive: true } editor)
        {
            return null;
        }

        int row = (int)Math.Floor(position.Y / DrumEditorViewModel.RowHeight);
        int step = (int)Math.Floor(PixelToBeat(position.X) / editor.StepBeats);
        return row >= 0 && row < editor.Rows.Count && step >= 0 && step < editor.StepCount ? (row, step) : null;
    }

    private void OnStepsChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();
}
