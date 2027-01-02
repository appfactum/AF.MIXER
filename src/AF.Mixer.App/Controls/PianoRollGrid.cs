using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.Model;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Notenfläche des Piano-Roll: Zeilen (Töne der Tonart hervorgehoben), Raster, Noten mit Anschlagstärke als Deckkraft.
/// Bedienung: Klick auf leere Fläche setzt eine Note (Ziehen bestimmt die Länge), Ziehen einer Note verschiebt,
/// Ziehen am rechten Rand ändert die Länge, Umschalt+Ziehen wählt mit einem Rahmen aus, Strg+Klick erweitert die
/// Auswahl, Alt schaltet das Raster ab, Esc bricht ab. Klick auf eine ausgewählte Note oder kurzer Rechtsklick öffnet die
/// Bedienkarte, Ziehen mit der rechten Taste löscht.
/// </summary>
public sealed class PianoRollGrid : TimelineElementBase
{
    /// <summary>Der Editor.</summary>
    public static readonly StyledProperty<PianoRollViewModel?> EditorProperty = DependencyProperty.Register<PianoRollGrid, PianoRollViewModel?>(
        nameof(Editor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnEditorChanged));

    /// <summary>Höhe einer Notenzeile (gebunden, damit Zoom neu zeichnet).</summary>
    public static readonly StyledProperty<double> RowHeightProperty = DependencyProperty.Register<PianoRollGrid, double>(
        nameof(RowHeight), new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Oberste sichtbare Note (gebunden, damit Scrollen neu zeichnet).</summary>
    public static readonly StyledProperty<double> TopNoteNumberProperty = DependencyProperty.Register<PianoRollGrid, double>(
        nameof(TopNoteNumber), new FrameworkPropertyMetadata(84.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Clip-Länge (gebunden, damit eine Verlängerung neu zeichnet).</summary>
    public static readonly StyledProperty<double> ClipLengthBeatsProperty = DependencyProperty.Register<PianoRollGrid, double>(
        nameof(ClipLengthBeats), new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Rasterlänge in Schlägen (gebunden).</summary>
    public static readonly StyledProperty<double> GridBeatsProperty = DependencyProperty.Register<PianoRollGrid, double>(
        nameof(GridBeats), new FrameworkPropertyMetadata(0.25, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund der Zeilen für Töne außerhalb der Tonart.</summary>
    public static readonly StyledProperty<Brush> OutOfScaleRowBrushProperty = DependencyProperty.Register<PianoRollGrid, Brush>(
        nameof(OutOfScaleRowBrush), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Rasterlinien unterhalb eines Schlags.</summary>
    public static readonly StyledProperty<Brush> SubdivisionLineBrushProperty = DependencyProperty.Register<PianoRollGrid, Brush>(
        nameof(SubdivisionLineBrush), new FrameworkPropertyMetadata(Brushes.Gainsboro, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Füllung der Noten (Spurfarbe).</summary>
    public static readonly StyledProperty<Brush> NoteBrushProperty = DependencyProperty.Register<PianoRollGrid, Brush>(
        nameof(NoteBrush), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Rahmen ausgewählter Noten.</summary>
    public static readonly StyledProperty<Brush> SelectedNoteBorderBrushProperty = DependencyProperty.Register<PianoRollGrid, Brush>(
        nameof(SelectedNoteBorderBrush), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Abdunklung des Bereichs hinter dem Clip-Ende.</summary>
    public static readonly StyledProperty<Brush> OutsideClipBrushProperty = DependencyProperty.Register<PianoRollGrid, Brush>(
        nameof(OutsideClipBrush), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Breite der Greifzone am rechten Notenrand in Pixeln.</summary>
    public static readonly StyledProperty<double> ResizeHandleWidthProperty = DependencyProperty.Register<PianoRollGrid, double>(
        nameof(ResizeHandleWidth), new PropertyMetadata(6.0));

    private const double DragThresholdPixels = 3.0;
    private const double EraseProbePixels = 4.0;
    private const double MutedNoteOpacity = 0.25;
    private bool _isRightPressed;
    private bool _opensCardOnClick;
    private Point _lastErasePoint;
    private const double MinimumVelocityOpacity = 0.45;
    private const double MinimumExpressionWidth = 8.0;
    private const double OutsideClipOpacity = 0.25;
    private const double MinimumSubdivisionSpacingPixels = 6.0;
    private const double SelectionFrameOpacity = 0.15;

    private GestureMode _gestureMode;
    private PianoNoteViewModel? _primaryNote;
    private Point _gestureStartPoint;
    private double _gestureStartBeat;
    private int _gestureStartNoteNumber;
    private Point _selectionFrameEndPoint;
    private bool _hasGestureMoved;

    /// <summary>Erzeugt die Notenfläche.</summary>
    public PianoRollGrid()
    {
        Focusable = true;
    }

    private enum GestureMode
    {
        None,
        DrawNewNote,
        MoveNotes,
        ResizeNotes,
        SelectionFrame,
        Erase,
    }

    /// <summary>Der Editor.</summary>
    public PianoRollViewModel? Editor
    {
        get => (PianoRollViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Höhe einer Notenzeile.</summary>
    public double RowHeight
    {
        get => (double)GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>Oberste sichtbare Note.</summary>
    public double TopNoteNumber
    {
        get => (double)GetValue(TopNoteNumberProperty);
        set => SetValue(TopNoteNumberProperty, value);
    }

    /// <summary>Clip-Länge in Schlägen.</summary>
    public double ClipLengthBeats
    {
        get => (double)GetValue(ClipLengthBeatsProperty);
        set => SetValue(ClipLengthBeatsProperty, value);
    }

    /// <summary>Rasterlänge in Schlägen.</summary>
    public double GridBeats
    {
        get => (double)GetValue(GridBeatsProperty);
        set => SetValue(GridBeatsProperty, value);
    }

    /// <summary>Zeilen außerhalb der Tonart.</summary>
    public Brush OutOfScaleRowBrush
    {
        get => (Brush)GetValue(OutOfScaleRowBrushProperty);
        set => SetValue(OutOfScaleRowBrushProperty, value);
    }

    /// <summary>Feine Rasterlinien.</summary>
    public Brush SubdivisionLineBrush
    {
        get => (Brush)GetValue(SubdivisionLineBrushProperty);
        set => SetValue(SubdivisionLineBrushProperty, value);
    }

    /// <summary>Notenfarbe.</summary>
    public Brush NoteBrush
    {
        get => (Brush)GetValue(NoteBrushProperty);
        set => SetValue(NoteBrushProperty, value);
    }

    /// <summary>Rahmen ausgewählter Noten.</summary>
    public Brush SelectedNoteBorderBrush
    {
        get => (Brush)GetValue(SelectedNoteBorderBrushProperty);
        set => SetValue(SelectedNoteBorderBrushProperty, value);
    }

    /// <summary>Abdunklung hinter dem Clip-Ende.</summary>
    public Brush OutsideClipBrush
    {
        get => (Brush)GetValue(OutsideClipBrushProperty);
        set => SetValue(OutsideClipBrushProperty, value);
    }

    /// <summary>Greifzone am rechten Notenrand.</summary>
    public double ResizeHandleWidth
    {
        get => (double)GetValue(ResizeHandleWidthProperty);
        set => SetValue(ResizeHandleWidthProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double gridWidth = ActualWidth;
        double gridHeight = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, gridWidth, gridHeight));
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, gridWidth, gridHeight)));

        PianoRollViewModel? editor = Editor;
        if (editor is not null)
        {
            DrawRows(drawingContext, editor, gridWidth, gridHeight);
            DrawSubdivisionLines(drawingContext, gridHeight);
        }

        DrawBeatGrid(drawingContext, 0, gridHeight);

        if (editor is not null)
        {
            DrawOutsideClipArea(drawingContext, gridWidth, gridHeight);
            DrawGhostNotes(drawingContext, editor, gridHeight);
            DrawNotes(drawingContext, editor, gridHeight);
            DrawSelectionFrame(drawingContext);
        }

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

        if (Editor is not { HasClip: true } editor)
        {
            return;
        }

        Point mousePosition = mouseButtonEventArguments.GetPosition(this);
        double mouseBeat = PixelToBeat(mousePosition.X);
        int mouseNoteNumber = editor.PixelToNoteNumber(mousePosition.Y);
        PianoNoteViewModel? noteUnderMouse = editor.FindNoteAt(mouseBeat, mouseNoteNumber);
        ModifierKeys modifierKeys = Keyboard.Modifiers;
        mouseButtonEventArguments.Handled = true;

        _gestureStartPoint = mousePosition;
        _selectionFrameEndPoint = mousePosition;
        _gestureStartBeat = mouseBeat;
        _gestureStartNoteNumber = mouseNoteNumber;
        _hasGestureMoved = false;
        _opensCardOnClick = false;

        if (noteUnderMouse is not null && (modifierKeys & ModifierKeys.Control) != 0)
        {
            editor.ToggleSelection(noteUnderMouse);
            return;
        }

        if (noteUnderMouse is null && (modifierKeys & ModifierKeys.Shift) != 0)
        {
            _gestureMode = GestureMode.SelectionFrame;
            CaptureMouse();
            return;
        }

        // Werkzeuge: Radierer löscht (auch beim Ziehen), Schere teilt, Zeiger zieht einen Rahmen (Doppelklick setzt eine Note).
        switch (editor.ActiveTool)
        {
            case PianoRollTool.Eraser:
                _gestureMode = GestureMode.Erase;
                _lastErasePoint = mousePosition;
                eraseAlong(editor, mousePosition);
                CaptureMouse();
                return;
            case PianoRollTool.Scissors:
                if (noteUnderMouse is not null)
                {
                    editor.SplitNoteAt(noteUnderMouse, mouseBeat, snapToGrid: (modifierKeys & ModifierKeys.Alt) == 0);
                }

                return;
            case PianoRollTool.Select when noteUnderMouse is null && mouseButtonEventArguments.ClickCount < 2:
                editor.ClearSelection();
                _gestureMode = GestureMode.SelectionFrame;
                CaptureMouse();
                return;
        }

        if (noteUnderMouse is null)
        {
            editor.ClearSelection();
            _primaryNote = editor.AddNoteAt(mouseBeat, mouseNoteNumber, snapToGrid: (modifierKeys & ModifierKeys.Alt) == 0);
            _gestureMode = GestureMode.DrawNewNote;
        }
        else
        {
            _opensCardOnClick = noteUnderMouse.IsSelected;
            if (!noteUnderMouse.IsSelected)
            {
                editor.SelectOnly(noteUnderMouse);
            }

            _primaryNote = noteUnderMouse;
            _gestureMode = IsOverResizeHandle(noteUnderMouse, mousePosition.X) ? GestureMode.ResizeNotes : GestureMode.MoveNotes;
            editor.BeginGesture();
        }

        if (_primaryNote is not null)
        {
            editor.StartAudition(_primaryNote.NoteNumber, _primaryNote.Velocity);
        }

        CaptureMouse();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        Point mousePosition = mouseEventArguments.GetPosition(this);
        if (Editor is not { } editor)
        {
            return;
        }

        if (_isRightPressed)
        {
            // Rechts gedrückt und gezogen: löschen, was unter der Maus liegt.
            if ((mousePosition - _gestureStartPoint).Length >= DragThresholdPixels)
            {
                _isRightPressed = false;
                _gestureMode = GestureMode.Erase;
                _lastErasePoint = _gestureStartPoint;
                eraseAlong(editor, mousePosition);
            }

            return;
        }

        if (_gestureMode == GestureMode.None)
        {
            UpdateHoverCursor(editor, mousePosition);
            editor.UpdateHover(PixelToBeat(mousePosition.X), editor.PixelToNoteNumber(mousePosition.Y));
            return;
        }

        if (_gestureMode == GestureMode.Erase)
        {
            eraseAlong(editor, mousePosition);
            return;
        }

        if (!_hasGestureMoved && (mousePosition - _gestureStartPoint).Length < DragThresholdPixels)
        {
            return;
        }

        _hasGestureMoved = true;
        bool isSnapEnabled = (Keyboard.Modifiers & ModifierKeys.Alt) == 0;
        double deltaBeats = PixelToBeat(mousePosition.X) - _gestureStartBeat;
        switch (_gestureMode)
        {
            case GestureMode.SelectionFrame:
                _selectionFrameEndPoint = mousePosition;
                editor.SelectInRange(
                    _gestureStartBeat,
                    PixelToBeat(mousePosition.X),
                    _gestureStartNoteNumber,
                    editor.PixelToNoteNumber(mousePosition.Y),
                    addToSelection: (Keyboard.Modifiers & ModifierKeys.Control) != 0);
                InvalidateVisual();
                break;
            case GestureMode.MoveNotes:
                editor.DragSelected(deltaBeats, editor.PixelToNoteNumber(mousePosition.Y) - _gestureStartNoteNumber, isSnapEnabled);
                if (_primaryNote is not null)
                {
                    editor.StartAudition(_primaryNote.NoteNumber, _primaryNote.Velocity);
                }

                break;
            case GestureMode.DrawNewNote or GestureMode.ResizeNotes:
                editor.ResizeSelected(deltaBeats, isSnapEnabled);
                break;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Editor?.ClearHover();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonUp(mouseButtonEventArguments);
        if (_gestureMode != GestureMode.None)
        {
            PianoNoteViewModel? clickedNote = _opensCardOnClick && !_hasGestureMoved ? _primaryNote : null;
            _opensCardOnClick = false;
            ReleaseMouseCapture();
            mouseButtonEventArguments.Handled = true;
            if (clickedNote is not null)
            {
                EditorCardView.ShowAtMouse(this, Editor?.CreateNoteCard(clickedNote));
            }
        }
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(RoutedEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        _isRightPressed = false;
        CompleteGesture();
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonDown(mouseButtonEventArguments);
        if (_gestureMode != GestureMode.None || Editor is not { HasClip: true } editor)
        {
            return;
        }

        Focus();
        if (!editor.DeletesOnRightClick())
        {
            // Erst beim Loslassen oder Ziehen steht fest, was gemeint ist: Karte oder Löschen.
            _isRightPressed = true;
            _gestureStartPoint = mouseButtonEventArguments.GetPosition(this);
            CaptureMouse();
            mouseButtonEventArguments.Handled = true;
            return;
        }

        Point mousePosition = mouseButtonEventArguments.GetPosition(this);
        PianoNoteViewModel? noteUnderMouse = editor.FindNoteAt(PixelToBeat(mousePosition.X), editor.PixelToNoteNumber(mousePosition.Y));
        if (noteUnderMouse is not null)
        {
            editor.DeleteNote(noteUnderMouse);
            mouseButtonEventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseRightButtonUp(mouseButtonEventArguments);
        bool isClick = _isRightPressed;
        if (!isClick && _gestureMode != GestureMode.Erase)
        {
            return;
        }

        _isRightPressed = false;
        ReleaseMouseCapture();
        mouseButtonEventArguments.Handled = true;
        if (!isClick || Editor is not { } editor)
        {
            return;
        }

        double mouseBeat = PixelToBeat(_gestureStartPoint.X);
        if (editor.FindNoteAt(mouseBeat, editor.PixelToNoteNumber(_gestureStartPoint.Y)) is { } clickedNote)
        {
            EditorCardView.ShowAtMouse(this, editor.CreateNoteCard(clickedNote));
        }
        else
        {
            EditorCardView.ShowMenuAtMouse(this, editor.BuildEmptyAreaMenu(mouseBeat));
        }
    }

    // Löscht alle Noten zwischen der letzten Stelle und der Maus (auch bei schnellem Ziehen); ein Rückgängig-Schritt.
    private void eraseAlong(PianoRollViewModel editor, Point mousePosition)
    {
        Vector path = mousePosition - _lastErasePoint;
        int probeCount = Math.Max(1, (int)Math.Ceiling(path.Length / EraseProbePixels));
        for (int probeIndex = 0; probeIndex <= probeCount; probeIndex++)
        {
            Point probe = _lastErasePoint + (path * probeIndex / probeCount);
            if (editor.FindNoteAt(PixelToBeat(probe.X), editor.PixelToNoteNumber(probe.Y)) is { } noteToErase)
            {
                editor.RemoveNoteDuringGesture(noteToErase);
            }
        }

        _lastErasePoint = mousePosition;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs keyEventArguments)
    {
        base.OnKeyDown(keyEventArguments);
        if (keyEventArguments.Key == Key.Escape && _gestureMode != GestureMode.None)
        {
            _gestureMode = GestureMode.None;
            Editor?.StopAudition();
            Editor?.CancelGesture();
            ReleaseMouseCapture();
            InvalidateVisual();
            keyEventArguments.Handled = true;
        }
    }

    private static void OnEditorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        PianoRollGrid pianoRollGrid = (PianoRollGrid)dependencyObject;
        if (changeArguments.OldValue is PianoRollViewModel previousEditor)
        {
            previousEditor.NotesChanged -= pianoRollGrid.OnEditorNotesChanged;
        }

        if (changeArguments.NewValue is PianoRollViewModel newEditor)
        {
            newEditor.NotesChanged += pianoRollGrid.OnEditorNotesChanged;
            pianoRollGrid.ObserveItems(newEditor.Notes);
        }
    }

    private void OnEditorNotesChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();

    private void CompleteGesture()
    {
        if (Editor is not { } editor || _gestureMode == GestureMode.None)
        {
            return;
        }

        GestureMode completedMode = _gestureMode;
        _gestureMode = GestureMode.None;
        _primaryNote = null;
        editor.StopAudition();
        string descriptionKey = completedMode switch
        {
            GestureMode.DrawNewNote => "Edit_AddNote",
            GestureMode.ResizeNotes => "Edit_ResizeNotes",
            GestureMode.Erase => "Edit_DeleteNotes",
            _ => "Edit_MoveNotes",
        };
        if (completedMode != GestureMode.SelectionFrame)
        {
            editor.CompleteGesture(descriptionKey);
        }

        InvalidateVisual();
    }

    private void DrawRows(DrawingContext drawingContext, PianoRollViewModel editor, double gridWidth, double gridHeight)
    {
        double rowHeight = RowHeight;
        int highestVisibleNote = Math.Min(127, (int)Math.Ceiling(TopNoteNumber));
        int lowestVisibleNote = Math.Max(0, (int)Math.Floor(TopNoteNumber - (gridHeight / rowHeight)));
        Pen octaveLinePen = CreateFrozenPen(BarLineBrush, 1.0);
        Pen rowLinePen = CreateFrozenPen(BeatLineBrush, 1.0);

        for (int noteNumber = highestVisibleNote; noteNumber >= lowestVisibleNote; noteNumber--)
        {
            double rowTop = editor.NoteToRowPosition(noteNumber) * rowHeight;
            if (!editor.IsInScale(noteNumber))
            {
                drawingContext.DrawRectangle(OutOfScaleRowBrush, null, new Rect(0, rowTop, gridWidth, rowHeight));
            }

            double lineY = Math.Round(rowTop + rowHeight) - 0.5;
            drawingContext.DrawLine(noteNumber % 12 == 0 ? octaveLinePen : rowLinePen, new Point(0, lineY), new Point(gridWidth, lineY));
        }
    }

    private void DrawSubdivisionLines(DrawingContext drawingContext, double gridHeight)
    {
        double gridBeats = GridBeats;
        if (gridBeats <= 0 || gridBeats >= 1.0 || gridBeats * PixelsPerBeat < MinimumSubdivisionSpacingPixels)
        {
            return;
        }

        Pen subdivisionPen = CreateFrozenPen(SubdivisionLineBrush, 1.0);
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        long firstLineIndex = (long)Math.Floor(firstVisibleBeat / gridBeats);
        long lastLineIndex = (long)Math.Ceiling(lastVisibleBeat / gridBeats);
        for (long lineIndex = firstLineIndex; lineIndex <= lastLineIndex; lineIndex++)
        {
            double lineBeat = lineIndex * gridBeats;
            if (Math.Abs(lineBeat - Math.Round(lineBeat)) < 1e-6)
            {
                continue;
            }

            double lineX = Math.Round(BeatToPixel(lineBeat)) + 0.5;
            drawingContext.DrawLine(subdivisionPen, new Point(lineX, 0), new Point(lineX, gridHeight));
        }
    }

    private void DrawOutsideClipArea(DrawingContext drawingContext, double gridWidth, double gridHeight)
    {
        double clipEndPixel = Math.Max(0, BeatToPixel(ClipLengthBeats));
        if (clipEndPixel < gridWidth)
        {
            drawingContext.DrawRectangle(WithOpacity(OutsideClipBrush, OutsideClipOpacity), null, new Rect(clipEndPixel, 0, gridWidth - clipEndPixel, gridHeight));
        }
    }

    private void DrawGhostNotes(DrawingContext drawingContext, PianoRollViewModel editor, double gridHeight)
    {
        double rowHeight = RowHeight;
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        foreach (GhostNote ghostNote in editor.GhostNotes)
        {
            double noteTop = editor.NoteToRowPosition(ghostNote.NoteNumber) * rowHeight;
            if (ghostNote.StartBeat > lastVisibleBeat || ghostNote.StartBeat + ghostNote.LengthBeats < firstVisibleBeat || noteTop > gridHeight || noteTop + rowHeight < 0)
            {
                continue;
            }

            Brush ghostBrush = WithOpacity(TryFindResource(ghostNote.ColorResourceKey) as Brush ?? TextBrush, 0.22);
            double left = BeatToPixel(ghostNote.StartBeat);
            double width = Math.Max(2.0, BeatToPixel(ghostNote.StartBeat + ghostNote.LengthBeats) - left);
            drawingContext.DrawRoundedRectangle(ghostBrush, null, new Rect(left, noteTop + 1, width, Math.Max(1, rowHeight - 2)), 2, 2);
        }
    }

    private void DrawNotes(DrawingContext drawingContext, PianoRollViewModel editor, double gridHeight)
    {
        double rowHeight = RowHeight;
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        Pen noteBorderPen = CreateFrozenPen(WithOpacity(TextBrush, 0.35), 1.0);
        Pen selectedNoteBorderPen = CreateFrozenPen(SelectedNoteBorderBrush, 2.0);
        Pen? expressionPen = null;
        double cornerRadius = Math.Min(BlockCornerRadius, rowHeight / 4.0);

        foreach (PianoNoteViewModel note in editor.Notes)
        {
            double noteTop = editor.NoteToRowPosition(note.NoteNumber) * rowHeight;
            if (note.StartBeat > lastVisibleBeat || note.EndBeat < firstVisibleBeat || noteTop > gridHeight || noteTop + rowHeight < 0)
            {
                continue;
            }

            double noteLeft = BeatToPixel(note.StartBeat);
            double noteWidth = Math.Max(3.0, (note.LengthBeats * PixelsPerBeat) - 1.0);
            Rect noteRectangle = new(noteLeft + 0.5, noteTop + 1.5, noteWidth, Math.Max(2.0, rowHeight - 3.0));
            double velocityOpacity = MinimumVelocityOpacity + ((1.0 - MinimumVelocityOpacity) * note.Velocity);
            // Stumme Noten bleiben sichtbar, aber deutlich blasser.
            drawingContext.DrawRoundedRectangle(
                WithOpacity(NoteBrush, note.IsMuted ? velocityOpacity * MutedNoteOpacity : velocityOpacity),
                note.IsSelected ? selectedNoteBorderPen : noteBorderPen,
                noteRectangle,
                cornerRadius,
                cornerRadius);
            if (note.Definition.Expression is { Count: > 0 } expression && noteWidth > MinimumExpressionWidth)
            {
                DrawExpression(drawingContext, expression, noteRectangle, note.LengthBeats, expressionPen ??= CreateFrozenPen(WithOpacity(TextBrush, 0.8), 1.2));
            }
        }
    }

    // Ausdruck einer Note als feine Linie in der Note: die Tonhöhe, ohne sie Druck, Klangfarbe oder Lautstärke.
    private static void DrawExpression(DrawingContext drawingContext, List<NoteExpressionPoint> expression, Rect noteRectangle, double lengthBeats, Pen pen)
    {
        NoteExpressionKind kind = expression.Exists(point => point.Kind == NoteExpressionKind.Pitch) ? NoteExpressionKind.Pitch : expression[0].Kind;
        bool isBipolar = kind is NoteExpressionKind.Pitch or NoteExpressionKind.Pan;
        double range = 1.0;
        foreach (NoteExpressionPoint point in expression)
        {
            if (point.Kind == kind && kind == NoteExpressionKind.Pitch)
            {
                // Mindestens zwei Halbtöne Ausschlag, große Gleitbewegungen passen ganz hinein.
                range = Math.Max(Math.Max(range, 2.0), Math.Abs(point.Value));
            }
        }

        double height = noteRectangle.Height - 4.0;
        Point? previous = null;
        double lastHeight = noteRectangle.Top + 2.0 + (height * (isBipolar ? 0.5 : 1.0));
        foreach (NoteExpressionPoint point in expression)
        {
            if (point.Kind != kind || point.Beat > lengthBeats)
            {
                continue;
            }

            double normalized = isBipolar ? 0.5 + (Math.Clamp(point.Value / range, -1.0, 1.0) * 0.5) : Math.Clamp(point.Value, 0.0, 1.0);
            lastHeight = noteRectangle.Top + 2.0 + (height * (1.0 - normalized));
            Point current = new(noteRectangle.Left + 1.0 + ((noteRectangle.Width - 2.0) * Math.Max(0.0, point.Beat) / lengthBeats), lastHeight);
            if (previous is { } start)
            {
                drawingContext.DrawLine(pen, start, current);
            }

            previous = current;
        }

        if (previous is { } end)
        {
            drawingContext.DrawLine(pen, end, new Point(noteRectangle.Right - 1.0, lastHeight));
        }
    }

    private void DrawSelectionFrame(DrawingContext drawingContext)
    {
        if (_gestureMode != GestureMode.SelectionFrame)
        {
            return;
        }

        Rect frameRectangle = new(_gestureStartPoint, _selectionFrameEndPoint);
        drawingContext.DrawRectangle(WithOpacity(SelectedNoteBorderBrush, SelectionFrameOpacity), CreateFrozenPen(SelectedNoteBorderBrush, 1.0), frameRectangle);
    }

    private bool IsOverResizeHandle(PianoNoteViewModel note, double mousePixelX)
    {
        double noteRightPixel = BeatToPixel(note.EndBeat);
        double noteWidthPixels = noteRightPixel - BeatToPixel(note.StartBeat);
        double handleWidth = Math.Min(ResizeHandleWidth, noteWidthPixels / 3.0);
        return mousePixelX >= noteRightPixel - handleWidth;
    }

    private void UpdateHoverCursor(PianoRollViewModel editor, Point mousePosition)
    {
        // Zeiger nach Werkzeug: Radierer und Schere immer ihr Symbol; Zeiger und Stift zeigen über Noten Verschieben/Länge.
        PianoNoteViewModel? noteUnderMouse = editor.FindNoteAt(PixelToBeat(mousePosition.X), editor.PixelToNoteNumber(mousePosition.Y));
        Cursor = editor.ActiveTool switch
        {
            PianoRollTool.Eraser => GlyphCursors.Eraser,
            PianoRollTool.Scissors => GlyphCursors.Scissors,
            _ when noteUnderMouse is not null => IsOverResizeHandle(noteUnderMouse, mousePosition.X) ? Cursors.SizeWE : Cursors.SizeAll,
            PianoRollTool.Pencil => Cursors.Pen,
            _ => Cursors.Arrow,
        };
    }
}
