using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Drums;

using AF.Mixer.App.Views;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schritt-Raster des Drum-Editors: eine Zeile je Sound, ein Feld je Schritt über den ganzen Clip.
/// Klick setzt, Ziehen malt weiter, Klick auf ein volles Feld (oder Rechtsklick) löscht. Helligkeit = Lautstärke,
/// gestrichelter Rand = Wahrscheinlichkeit, Teilstriche = Wirbel, verschoben gezeichnet = Verschiebung.
/// Zeilen mit eigener Länge: Wiederholungen sind blass, ein Strich markiert jeden neuen Durchlauf, ein Punkt Ausnahmen, ein
/// leerer Rahmen ausgelassene Schläge. Alt+Klick wirkt nur an dieser Stelle; das Ende des Musters lässt sich ziehen.
/// Auswahl: Umschalt+Ziehen zieht einen Rahmen, Umschalt+Klick nimmt einen Schlag auf oder heraus; im Auswahlwerkzeug (V)
/// genügt Ziehen bzw. Klicken. Ausgewählte Schläge lassen sich ziehen (senkrecht in andere Sounds), mit Alt oder Strg kopiert.
/// Tastatur: Pfeile wandern, Eingabe setzt/löscht (die Leertaste bleibt Start/Stopp), 1 – 4 Lautstärke, R Wirbel,
/// Entf löscht (Auswahl oder Markierung), Strg+C/X/V/D/A, Strg+Pfeile verschieben die Auswahl, V/B Werkzeug, Esc hebt auf.
/// Leuchtende Felder zeichnet <see cref="DrumHintLayer"/> darüber; unter der Maus spielt ihr Schlag zur Probe mit.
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

    /// <summary>Rahmen ausgewählter Schläge.</summary>
    public static readonly DependencyProperty SelectionBrushProperty = DependencyProperty.Register(
        nameof(SelectionBrush), typeof(Brush), typeof(DrumStepGrid),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double CellInset = 1.5;
    private const double CellVerticalInset = 4.0;
    private const double CellCornerRadius = 3.0;
    private const double RepeatedOpacity = 0.4;
    private const double LengthHandlePixels = 5.0;

    private (int Row, int Step)? _hoverCell;
    private bool _isPainting;
    private bool _opensCardOnClick;
    private bool _consumesAltRelease;
    private (int Row, int Step)? _rightPressCell;
    private DragKind _dragKind;
    private (int Row, int Step) _pressCell;
    private (int Row, int Step) _dragCell;
    private double _pressBeat;
    private double _dragBeat;
    private bool _hasDragged;
    private bool _isAddingToSelection;
    private int _lengthDragRow = -1;
    private int _lengthHoverRow = -1;

    /// <summary>Was ein Ziehen mit der linken Maustaste gerade tut.</summary>
    private enum DragKind
    {
        /// <summary>Nichts.</summary>
        None,

        /// <summary>Auswahlrahmen.</summary>
        Band,

        /// <summary>Ausgewählte Schläge verschieben oder kopieren.</summary>
        Move,
    }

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

    /// <summary>Rahmen ausgewählter Schläge.</summary>
    public Brush SelectionBrush
    {
        get => (Brush)GetValue(SelectionBrushProperty);
        set => SetValue(SelectionBrushProperty, value);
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
        double gridEndBeat = editor.StepCount * editor.StepBeats;
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        double rowHeight = DrumEditorViewModel.RowHeight;
        Pen barLinePen = CreateFrozenPen(BarLineBrush, 1.0);
        Pen cursorPen = CreateFrozenPen(CursorBrush, 2.0);
        Pen hoverPen = CreateFrozenPen(WithOpacity(CursorBrush, 0.5), 1.0);
        Pen selectionPen = CreateFrozenPen(SelectionBrush, 2.0);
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

            // Jede Zeile kann ihr eigenes Raster haben.
            double stepBeats = editor.RowStepBeats(rowIndex);
            double stepPixels = stepBeats * PixelsPerBeat;
            int firstStep = Math.Max(0, (int)Math.Floor(firstVisibleBeat / stepBeats));
            int lastStep = Math.Min(editor.RowStepCount(rowIndex) - 1, (int)Math.Ceiling(lastVisibleBeat / stepBeats));
            Brush rowBrush = TryFindResource(row.ColorResourceKey) as Brush ?? CursorBrush;
            Pen probabilityPen = new(rowBrush, 1.5) { DashStyle = DashStyles.Dash };
            probabilityPen.Freeze();
            Pen solidPen = CreateFrozenPen(rowBrush, 1.0);
            Pen rollPen = CreateFrozenPen(Background, 1.5);
            double? ownLength = editor.RowLengthBeats(rowIndex);
            Pen silentPen = CreateFrozenPen(WithOpacity(rowBrush, 0.55), 1.0);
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
                    if (ownLength is not null && editor.IsSilentCell(rowIndex, step))
                    {
                        Rect silentRect = cellRect;
                        silentRect.Inflate(-1.0, -1.0);
                        drawingContext.DrawRoundedRectangle(null, silentPen, silentRect, CellCornerRadius, CellCornerRadius);
                    }
                }
                else
                {
                    bool isRepeated = ownLength is double patternLength && stepStartBeat >= patternLength - 1e-6;
                    DrawHit(drawingContext, hit, cellRect, stepStartBeat, rowBrush, isRepeated ? null : solidPen, probabilityPen, rollPen, isRepeated ? RepeatedOpacity : 1.0);
                    if (ownLength is not null && editor.IsOnlyHereCell(rowIndex, step))
                    {
                        drawingContext.DrawEllipse(SelectionBrush, null, new Point(cellRect.Right - 5.0, cellRect.Top + 5.0), 2.0, 2.0);
                    }

                    if (hit.IsSelected)
                    {
                        Rect selectionRect = cellRect;
                        selectionRect.Inflate(-1.0, -1.0);
                        drawingContext.DrawRoundedRectangle(null, selectionPen, selectionRect, CellCornerRadius, CellCornerRadius);
                    }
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
            if (beat % beatsPerBar == 0 && beat > 0 && beat < gridEndBeat + 1e-9)
            {
                double lineX = Math.Round(BeatToPixel(beat)) + 0.5;
                drawingContext.DrawLine(barLinePen, new Point(lineX, 0), new Point(lineX, editor.Rows.Count * rowHeight));
            }
        }

        drawPatternEnds(drawingContext, editor, lastVisibleBeat);
        drawDragFeedback(drawingContext, editor);
        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        Focus();
        if (EditorCardView.DismissesWithThisClick())
        {
            mouseButtonEventArguments.Handled = true;
            return;
        }

        if (Editor is not { IsActive: true } editor || CellAt(mouseButtonEventArguments.GetPosition(this)) is not (int row, int step) cell)
        {
            return;
        }

        if (lengthHandleRowAt(mouseButtonEventArguments.GetPosition(this)) is int handleRow and >= 0)
        {
            _lengthDragRow = handleRow;
            CaptureMouse();
            editor.BeginLengthDrag(handleRow);
            mouseButtonEventArguments.Handled = true;
            return;
        }

        bool isShiftPressed = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        if (isShiftPressed)
        {
            // Umschalt: Rahmen (zusätzlich zur Auswahl); ohne Ziehen nimmt der Klick einen Schlag auf oder heraus.
            beginDrag(DragKind.Band, cell, addToSelection: true);
        }
        else if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0 && editor.RowLengthBeats(row) is not null && !editor.IsHitSelected(row, step))
        {
            BeginPaintAt(mouseButtonEventArguments, erase: false, onlyThisPass: true);
            return;
        }
        else if (editor.IsHitSelected(row, step))
        {
            beginDrag(DragKind.Move, cell, addToSelection: false);
            _opensCardOnClick = true;
        }
        else if (editor.IsSelectMode)
        {
            if (editor.HitAt(row, step) is not null)
            {
                editor.SelectOnly(row, step);
                beginDrag(DragKind.Move, cell, addToSelection: false);
            }
            else
            {
                beginDrag(DragKind.Band, cell, addToSelection: false);
            }
        }
        else
        {
            BeginPaintAt(mouseButtonEventArguments, erase: false);
            return;
        }

        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonDown(mouseButtonEventArguments);
        if (Editor is not { IsActive: true } editor || editor.DeletesOnRightClick || _dragKind != DragKind.None || _isPainting)
        {
            BeginPaintAt(mouseButtonEventArguments, erase: true);
            return;
        }

        Focus();
        if (CellAt(mouseButtonEventArguments.GetPosition(this)) is (int, int) cell)
        {
            // Erst beim Loslassen oder Ziehen steht fest, was gemeint ist: Karte oder Löschen.
            _rightPressCell = cell;
            CaptureMouse();
            mouseButtonEventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        Point mousePosition = mouseEventArguments.GetPosition(this);
        if (_lengthDragRow >= 0)
        {
            Editor?.DragLengthTo(PixelToBeat(mousePosition.X));
            return;
        }

        int lengthHoverRow = _isPainting || _dragKind != DragKind.None ? -1 : lengthHandleRowAt(mousePosition);
        if (lengthHoverRow != _lengthHoverRow)
        {
            _lengthHoverRow = lengthHoverRow;
            Cursor = lengthHoverRow >= 0 ? Cursors.SizeWE : Cursors.Hand;
            InvalidateVisual();
        }

        if (_dragKind != DragKind.None && Editor is { } dragEditor)
        {
            _dragBeat = PixelToBeat(mousePosition.X);
            (int Row, int Step) dragCell = clampedCellAt(mousePosition, dragEditor);
            if (dragCell != _dragCell)
            {
                _dragCell = dragCell;
                _hasDragged |= dragCell != _pressCell;
                InvalidateVisual();
            }
        }

        (int Row, int Step)? cell = CellAt(mouseEventArguments.GetPosition(this));
        if (_rightPressCell is (int pressRow, int pressStep) && cell is not null && cell != _rightPressCell && Editor is { } erasingEditor)
        {
            _rightPressCell = null;
            _isPainting = true;
            erasingEditor.BeginPaint(pressRow, pressStep, erase: true);
        }

        if (_isPainting && cell is (int row, int step))
        {
            Editor?.PaintAt(row, step);
        }

        if (_dragKind == DragKind.None && !_isPainting && lengthHoverRow < 0 && cell is (int hintRow, int hintStep))
        {
            Editor?.TryHintAt(hintRow, hintStep);
        }
        else
        {
            Editor?.EndHintTrial();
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
        endLengthDrag();
        completeDrag();
        EndPaint();
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonUp(mouseButtonEventArguments);
        (int Row, int Step)? clickedCell = _rightPressCell;
        _rightPressCell = null;
        EndPaint();
        if (clickedCell is (int clickedRow, int clickedStep) && Editor is { } editor)
        {
            ReleaseMouseCapture();
            if (editor.CreateHitCard(clickedRow, clickedStep) is { } card)
            {
                EditorCardView.ShowAtMouse(this, card);
            }
            else
            {
                EditorCardView.ShowMenuAtMouse(this, editor.BuildEmptyCellMenu(clickedRow, clickedStep));
            }
        }

        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseLeave(mouseEventArguments);
        _hoverCell = null;
        _lengthHoverRow = -1;
        Editor?.EndHintTrial();
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        _rightPressCell = null;
        endLengthDrag();
        cancelDrag();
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
        if (Editor is not { IsActive: true } editor)
        {
            return;
        }

        // Alt während des Ziehens heißt „kopieren“ – es darf nicht das Hauptmenü aktivieren.
        if (keyEventArguments.Key == Key.System && (_dragKind == DragKind.Move || _isPainting))
        {
            keyEventArguments.Handled = true;
            return;
        }

        ModifierKeys modifierKeys = Keyboard.Modifiers;
        keyEventArguments.Handled = modifierKeys switch
        {
            ModifierKeys.None => handlePlainKey(editor, keyEventArguments.Key),
            ModifierKeys.Control => handleControlKey(editor, keyEventArguments.Key),
            _ => false,
        };
    }

    /// <inheritdoc />
    protected override void OnKeyUp(KeyEventArgs keyEventArguments)
    {
        base.OnKeyUp(keyEventArguments);
        if (keyEventArguments.Key == Key.System && (_dragKind == DragKind.Move || _isPainting || _consumesAltRelease))
        {
            keyEventArguments.Handled = true;
            _consumesAltRelease = false;
        }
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

    private void DrawHit(DrawingContext drawingContext, PianoNoteViewModel hit, Rect cellRect, double stepStartBeat, Brush rowBrush, Pen? solidPen, Pen probabilityPen, Pen rollPen, double visibility)
    {
        // Verschiebung sichtbar machen: das Feld rückt um die Abweichung vom Raster.
        double nudgePixels = (hit.StartBeat - stepStartBeat) * PixelsPerBeat;
        Rect hitRect = new(cellRect.X + nudgePixels, cellRect.Y, cellRect.Width, cellRect.Height);
        double opacity = (0.35 + (0.65 * hit.Velocity)) * (hit.IsMuted ? 0.3 : 1.0) * visibility;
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

    private void BeginPaintAt(MouseButtonEventArgs mouseButtonEventArguments, bool erase, bool onlyThisPass = false)
    {
        Focus();
        if (Editor is not { IsActive: true } editor || CellAt(mouseButtonEventArguments.GetPosition(this)) is not (int row, int step))
        {
            return;
        }

        _isPainting = true;
        CaptureMouse();
        // Alt gehört dann zu diesem Klick und öffnet beim Loslassen nicht das Hauptmenü.
        _consumesAltRelease = onlyThisPass;
        editor.BeginPaint(row, step, erase, onlyThisPass);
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

    private bool handlePlainKey(DrumEditorViewModel editor, Key key)
    {
        switch (key)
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
            case Key.V:
                editor.IsSelectMode = true;
                break;
            case Key.B:
                editor.IsSelectMode = false;
                break;
            case Key.Delete or Key.Back:
                editor.DeleteSelectionOrCursor();
                break;
            case Key.Escape:
                if (_lengthDragRow >= 0)
                {
                    _lengthDragRow = -1;
                    editor.CancelLengthDrag();
                    ReleaseMouseCapture();
                }
                else if (_dragKind != DragKind.None || _isPainting)
                {
                    cancelDrag();
                    editor.CancelPaint();
                    ReleaseMouseCapture();
                }
                else if (editor.HasHitSelection)
                {
                    editor.ClearSelection();
                }
                else
                {
                    editor.ShowsHints = false;
                }

                break;
            default:
                return false;
        }

        return true;
    }

    private static bool handleControlKey(DrumEditorViewModel editor, Key key)
    {
        switch (key)
        {
            case Key.C:
                editor.CopySelection();
                return true;
            case Key.X:
                editor.CutSelection();
                return true;
            case Key.V:
                editor.PasteAtCursor();
                return true;
            case Key.D:
                editor.DuplicateSelection();
                return true;
            case Key.A:
                editor.SelectAllHits();
                return true;
            case Key.Left or Key.Right or Key.Up or Key.Down when editor.HasHitSelection:
                // Ohne Platz (Rand des Rasters) bleibt alles, wo es ist – die Taste ist trotzdem verbraucht.
                editor.MoveSelection(key == Key.Up ? -1 : key == Key.Down ? 1 : 0, key == Key.Left ? -1 : key == Key.Right ? 1 : 0, copy: false);
                return true;
            default:
                return false;
        }
    }

    private void beginDrag(DragKind dragKind, (int Row, int Step) cell, bool addToSelection)
    {
        _dragKind = dragKind;
        _opensCardOnClick = false;
        _pressCell = cell;
        _dragCell = cell;
        _pressBeat = PixelToBeat(Mouse.GetPosition(this).X);
        _dragBeat = _pressBeat;
        _hasDragged = false;
        _isAddingToSelection = addToSelection;
        CaptureMouse();
        InvalidateVisual();
    }

    private void completeDrag()
    {
        DragKind dragKind = _dragKind;
        if (dragKind == DragKind.None || Editor is not { } editor)
        {
            return;
        }

        _dragKind = DragKind.None;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        (int pressRow, int pressStep) = _pressCell;
        (int dragRow, int dragStep) = _dragCell;
        if (dragKind == DragKind.Band)
        {
            if (!_hasDragged && _isAddingToSelection)
            {
                editor.ToggleHitSelection(pressRow, pressStep);
            }
            else if (!_hasDragged)
            {
                editor.SelectOnly(pressRow, pressStep);
            }
            else
            {
                editor.SelectRange(pressRow, pressStep, dragRow, dragStep, _isAddingToSelection);
            }
        }
        else if (_hasDragged)
        {
            bool copy = (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Control)) != 0;
            editor.MoveSelectionByBeats(dragRow - pressRow, dragBeatDelta(editor), copy);
        }
        else
        {
            // Klick ohne Ziehen: War der Schlag schon ausgewählt, öffnet sich die Karte für die ganze Auswahl.
            if (_opensCardOnClick)
            {
                EditorCardView.ShowAtMouse(this, editor.CreateHitCard(pressRow, pressStep));
            }
            else
            {
                editor.SelectOnly(pressRow, pressStep);
            }
        }

        InvalidateVisual();
    }

    private void cancelDrag()
    {
        if (_dragKind == DragKind.None)
        {
            return;
        }

        _dragKind = DragKind.None;
        InvalidateVisual();
    }

    // Rahmen oder Vorschau der wandernden Schläge (gestrichelt; rot getönt, wenn sie das Raster verlassen würden).
    private void drawDragFeedback(DrawingContext drawingContext, DrumEditorViewModel editor)
    {
        if (_dragKind == DragKind.None || !_hasDragged)
        {
            return;
        }

        double rowHeight = DrumEditorViewModel.RowHeight;
        Pen dashedPen = new(CursorBrush, 1.5) { DashStyle = DashStyles.Dash };
        dashedPen.Freeze();
        if (_dragKind == DragKind.Band)
        {
            (int pressRow, int pressStep) = _pressCell;
            (int dragRow, int dragStep) = _dragCell;
            double left = BeatToPixel(Math.Min(editor.StepStartBeat(pressRow, pressStep), editor.StepStartBeat(dragRow, dragStep)));
            double right = BeatToPixel(Math.Max(editor.StepStartBeat(pressRow, pressStep + 1), editor.StepStartBeat(dragRow, dragStep + 1)));
            Rect bandRect = new(left, Math.Min(pressRow, dragRow) * rowHeight, Math.Max(1.0, right - left), (Math.Abs(dragRow - pressRow) + 1) * rowHeight);
            drawingContext.DrawRectangle(WithOpacity(CursorBrush, 0.12), dashedPen, bandRect);
            return;
        }

        int rowDelta = _dragCell.Row - _pressCell.Row;
        double beatDelta = dragBeatDelta(editor);
        if (editor.MoveTargets(rowDelta, beatDelta) is { } targets)
        {
            Brush ghostBrush = WithOpacity(CursorBrush, 0.35);
            foreach ((PianoNoteViewModel _, int targetRow, int targetStep) in targets)
            {
                drawGhost(ghostBrush, targetRow, editor.StepStartBeat(targetRow, targetStep), editor.RowStepBeats(targetRow));
            }

            return;
        }

        Brush blockedBrush = WithOpacity(Brushes.Red, 0.25);
        for (int rowIndex = 0; rowIndex < editor.Rows.Count; rowIndex++)
        {
            for (int step = 0; step < editor.RowStepCount(rowIndex); step++)
            {
                if (editor.IsHitSelected(rowIndex, step))
                {
                    drawGhost(blockedBrush, rowIndex + rowDelta, editor.StepStartBeat(rowIndex, step) + beatDelta, editor.RowStepBeats(rowIndex));
                }
            }
        }

        void drawGhost(Brush brush, int rowIndex, double startBeat, double stepBeats)
        {
            Rect ghostRect = new(
                BeatToPixel(startBeat) + CellInset,
                (rowIndex * rowHeight) + CellVerticalInset,
                Math.Max(1.0, (stepBeats * PixelsPerBeat) - (2.0 * CellInset)),
                rowHeight - (2.0 * CellVerticalInset));
            drawingContext.DrawRoundedRectangle(brush, dashedPen, ghostRect, CellCornerRadius, CellCornerRadius);
        }
    }

    // Neue Durchläufe als dünner Strich, das Ende des Musters als Griff (ohne eigene Länge erst unter der Maus).
    private void drawPatternEnds(DrawingContext drawingContext, DrumEditorViewModel editor, double lastVisibleBeat)
    {
        double rowHeight = DrumEditorViewModel.RowHeight;
        double gridEndBeat = editor.StepCount * editor.StepBeats;
        for (int rowIndex = 0; rowIndex < editor.Rows.Count; rowIndex++)
        {
            double? ownLength = editor.RowLengthBeats(rowIndex);
            bool isActive = rowIndex == _lengthHoverRow || rowIndex == _lengthDragRow;
            if (ownLength is null && !isActive)
            {
                continue;
            }

            Brush rowBrush = TryFindResource(editor.Rows[rowIndex].ColorResourceKey) as Brush ?? CursorBrush;
            double rowTop = rowIndex * rowHeight;
            double patternEnd = ownLength ?? gridEndBeat;
            Pen passPen = CreateFrozenPen(WithOpacity(rowBrush, 0.6), 1.0);
            for (double passStart = 2.0 * patternEnd; passStart < Math.Min(gridEndBeat, lastVisibleBeat + 1.0) - 1e-6; passStart += patternEnd)
            {
                double passX = Math.Round(BeatToPixel(passStart)) + 0.5;
                drawingContext.DrawLine(passPen, new Point(passX, rowTop + 3.0), new Point(passX, rowTop + rowHeight - 3.0));
            }

            double handleX = BeatToPixel(patternEnd);
            Rect handleRect = new(handleX - (isActive ? 2.0 : 1.0), rowTop + 2.0, isActive ? 4.0 : 2.0, rowHeight - 4.0);
            drawingContext.DrawRoundedRectangle(rowBrush, null, handleRect, 1.0, 1.0);
            if (rowIndex == _lengthDragRow)
            {
                FormattedText lengthLabel = CreateLabel(editor.LengthText(patternEnd, editor.RowStepBeats(rowIndex)), TextBrush, LabelFontSize, FontWeights.SemiBold);
                Rect labelRect = new(Math.Max(2.0, handleX - lengthLabel.Width - 14.0), rowTop + ((rowHeight - lengthLabel.Height) / 2.0) - 2.0, lengthLabel.Width + 8.0, lengthLabel.Height + 4.0);
                drawingContext.DrawRoundedRectangle(Background, CreateFrozenPen(rowBrush, 1.0), labelRect, CellCornerRadius, CellCornerRadius);
                drawingContext.DrawText(lengthLabel, new Point(labelRect.X + 4.0, labelRect.Y + 2.0));
            }
        }
    }

    // Zeile, deren Musterende unter der Maus liegt, sonst −1.
    private int lengthHandleRowAt(Point position)
    {
        if (Editor is not { IsActive: true } editor)
        {
            return -1;
        }

        int rowIndex = (int)Math.Floor(position.Y / DrumEditorViewModel.RowHeight);
        if (rowIndex < 0 || rowIndex >= editor.Rows.Count)
        {
            return -1;
        }

        double handleX = BeatToPixel(editor.RowLengthBeats(rowIndex) ?? (editor.StepCount * editor.StepBeats));
        return Math.Abs(position.X - handleX) <= LengthHandlePixels ? rowIndex : -1;
    }

    private void endLengthDrag()
    {
        if (_lengthDragRow < 0)
        {
            return;
        }

        _lengthDragRow = -1;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        Editor?.EndLengthDrag();
        InvalidateVisual();
    }

    // Zelle unter der Maus, beim Ziehen auf das Raster begrenzt.
    private static (int Row, int Step) clampCell(DrumEditorViewModel editor, int row, int step)
        => (Math.Clamp(row, 0, Math.Max(0, editor.Rows.Count - 1)), Math.Clamp(step, 0, Math.Max(0, editor.RowStepCount(row) - 1)));

    private (int Row, int Step) clampedCellAt(Point position, DrumEditorViewModel editor)
    {
        int row = Math.Clamp((int)Math.Floor(position.Y / DrumEditorViewModel.RowHeight), 0, Math.Max(0, editor.Rows.Count - 1));
        return clampCell(editor, row, (int)Math.Floor(PixelToBeat(position.X) / editor.RowStepBeats(row)));
    }

    // Weg beim Ziehen, eingerastet auf das Raster der Zeile, in der es begann.
    private double dragBeatDelta(DrumEditorViewModel editor)
    {
        double stepBeats = editor.RowStepBeats(_pressCell.Row);
        return (Math.Floor(_dragBeat / stepBeats) - Math.Floor(_pressBeat / stepBeats)) * stepBeats;
    }

    private (int Row, int Step)? CellAt(Point position)
    {
        if (Editor is not { IsActive: true } editor)
        {
            return null;
        }

        int row = (int)Math.Floor(position.Y / DrumEditorViewModel.RowHeight);
        int step = (int)Math.Floor(PixelToBeat(position.X) / editor.RowStepBeats(row));
        return row >= 0 && row < editor.Rows.Count && step >= 0 && step < editor.RowStepCount(row) ? (row, step) : null;
    }

    private void OnStepsChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();
}
