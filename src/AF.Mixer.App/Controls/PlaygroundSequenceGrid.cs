using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Raster des Sequenz-Editors im Spielplatz: links die Zeilen (nur Töne der Tonart, Schlagzeug: Klänge), rechts die
/// Sechzehntel. Klick setzt oder löscht, Ziehen verschiebt (auch in der Höhe), Ziehen am rechten Rand ändert die Länge.
/// Darunter die Bahnen Anschlag (ziehen), Wahrscheinlichkeit (Klick: 100 → 75 → 50 → 25 %) und Gleiten (Klick).
/// </summary>
public sealed class PlaygroundSequenceGrid : FrameworkElement
{
    /// <summary>Der Sequenz-Editor.</summary>
    public static readonly DependencyProperty SequenceProperty = DependencyProperty.Register(
        nameof(Sequence), typeof(PlaygroundSequenceViewModel), typeof(PlaygroundSequenceGrid),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onSequenceChanged));

    /// <summary>Hintergrund.</summary>
    public static readonly DependencyProperty BackgroundProperty = register(nameof(Background), Brushes.Black);

    /// <summary>Hervorgehobene Zeilen (Grundton, Akkordtöne).</summary>
    public static readonly DependencyProperty HighlightBrushProperty = register(nameof(HighlightBrush), Brushes.DimGray);

    /// <summary>Rasterlinien.</summary>
    public static readonly DependencyProperty LineBrushProperty = register(nameof(LineBrush), Brushes.Gray);

    /// <summary>Haupttext.</summary>
    public static readonly DependencyProperty TextBrushProperty = register(nameof(TextBrush), Brushes.White);

    /// <summary>Zweittext.</summary>
    public static readonly DependencyProperty SecondaryTextBrushProperty = register(nameof(SecondaryTextBrush), Brushes.Gray);

    /// <summary>Akzent (Cursor, Laufpunkt).</summary>
    public static readonly DependencyProperty AccentBrushProperty = register(nameof(AccentBrush), Brushes.DodgerBlue);

    /// <summary>Beschriftung der Bahn Anschlag.</summary>
    public static readonly DependencyProperty VelocityLabelProperty = registerText(nameof(VelocityLabel));

    /// <summary>Beschriftung der Bahn Wahrscheinlichkeit.</summary>
    public static readonly DependencyProperty ProbabilityLabelProperty = registerText(nameof(ProbabilityLabel));

    /// <summary>Beschriftung der Bahn Gleiten.</summary>
    public static readonly DependencyProperty GlideLabelProperty = registerText(nameof(GlideLabel));

    private const double LabelWidth = 72.0;
    private const double VelocityLaneHeight = 44.0;
    private const double SmallLaneHeight = 20.0;
    private const double LaneGap = 6.0;
    private const double ResizeGrip = 6.0;

    private DragMode _dragMode;
    private PlaygroundSequenceNoteViewModel? _dragNote;
    private int _dragRow;
    private int _dragStep;
    private int _dragLength;
    private Point _pressPoint;
    private bool _hasMoved;
    private bool _isRenderingHooked;
    private bool _wasPlaying;

    /// <summary>Was ein Ziehen gerade tut.</summary>
    private enum DragMode
    {
        /// <summary>Nichts.</summary>
        None,

        /// <summary>Note verschieben.</summary>
        Move,

        /// <summary>Länge ändern.</summary>
        Resize,

        /// <summary>Anschlag malen.</summary>
        Velocity,
    }

    /// <summary>Erzeugt das Raster.</summary>
    public PlaygroundSequenceGrid()
    {
        ClipToBounds = true;
        Cursor = Cursors.Hand;
        Loaded += (_, _) => updateRenderingHook();
        Unloaded += (_, _) => unhookRendering();
        IsVisibleChanged += (_, _) => updateRenderingHook();
    }

    /// <summary>Der Sequenz-Editor.</summary>
    public PlaygroundSequenceViewModel? Sequence
    {
        get => (PlaygroundSequenceViewModel?)GetValue(SequenceProperty);
        set => SetValue(SequenceProperty, value);
    }

    /// <summary>Hintergrund.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Hervorgehobene Zeilen.</summary>
    public Brush HighlightBrush
    {
        get => (Brush)GetValue(HighlightBrushProperty);
        set => SetValue(HighlightBrushProperty, value);
    }

    /// <summary>Rasterlinien.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>Haupttext.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Zweittext.</summary>
    public Brush SecondaryTextBrush
    {
        get => (Brush)GetValue(SecondaryTextBrushProperty);
        set => SetValue(SecondaryTextBrushProperty, value);
    }

    /// <summary>Akzent.</summary>
    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>Beschriftung der Bahn Anschlag.</summary>
    public string VelocityLabel
    {
        get => (string)GetValue(VelocityLabelProperty);
        set => SetValue(VelocityLabelProperty, value);
    }

    /// <summary>Beschriftung der Bahn Wahrscheinlichkeit.</summary>
    public string ProbabilityLabel
    {
        get => (string)GetValue(ProbabilityLabelProperty);
        set => SetValue(ProbabilityLabelProperty, value);
    }

    /// <summary>Beschriftung der Bahn Gleiten.</summary>
    public string GlideLabel
    {
        get => (string)GetValue(GlideLabelProperty);
        set => SetValue(GlideLabelProperty, value);
    }

    // ===== Maße =====

    private double gridHeight => Math.Max(0, ActualHeight - VelocityLaneHeight - (2 * SmallLaneHeight) - (3 * LaneGap));

    private double stepWidth => Sequence is { StepCount: > 0 } sequence ? Math.Max(1, (ActualWidth - LabelWidth) / sequence.StepCount) : 1;

    private double rowHeight => Sequence is { Rows.Count: > 0 } sequence ? gridHeight / sequence.Rows.Count : 1;

    private double velocityTop => gridHeight + LaneGap;

    private double probabilityTop => velocityTop + VelocityLaneHeight + LaneGap;

    private double glideTop => probabilityTop + SmallLaneHeight + LaneGap;

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, width, ActualHeight));
        if (Sequence is not { HasSlot: true, Rows.Count: > 0 } sequence)
        {
            return;
        }

        Brush noteBrush = (sequence.Body is { } body ? TryFindResource(body.ColorResourceKey) as Brush : null) ?? AccentBrush;
        double cellWidth = stepWidth;
        double cellHeight = rowHeight;
        double fontSize = Math.Clamp(cellHeight * 0.6, 8.0, 12.0);

        // Zeilen: Grundton und Akkordtöne hell, Fremdtöne gedämpft.
        foreach (PlaygroundSequenceRow row in sequence.Rows)
        {
            double top = row.Index * cellHeight;
            if (row.IsRoot || row.IsChordTone)
            {
                drawingContext.PushOpacity(row.IsRoot ? 0.9 : 0.5);
                drawingContext.DrawRectangle(HighlightBrush, null, new Rect(LabelWidth, top, width - LabelWidth, cellHeight));
                drawingContext.Pop();
            }

            if (cellHeight >= 9)
            {
                FormattedText label = createText(row.Name, row.IsInScale ? (row.IsRoot ? TextBrush : SecondaryTextBrush) : AccentBrush, fontSize, row.IsRoot ? FontWeights.SemiBold : FontWeights.Normal);
                drawingContext.DrawText(label, new Point(6, top + ((cellHeight - label.Height) / 2)));
            }
        }

        // Senkrechte Linien: Takt stark, Viertel mittel, Sechzehntel fein.
        Pen barPen = new(LineBrush, 1.5);
        Pen beatPen = new(LineBrush, 0.8);
        Pen stepPen = new(LineBrush, 0.3);
        for (int step = 0; step <= sequence.StepCount; step++)
        {
            double x = LabelWidth + (step * cellWidth);
            Pen pen = step % PlaygroundSequenceViewModel.StepsPerBar == 0 ? barPen : step % 4 == 0 ? beatPen : stepPen;
            drawingContext.DrawLine(pen, new Point(x, 0), new Point(x, ActualHeight));
        }

        // Noten.
        foreach (PlaygroundSequenceNoteViewModel note in sequence.Notes)
        {
            bool isDragged = ReferenceEquals(note, _dragNote) && _hasMoved;
            int row = isDragged && _dragMode == DragMode.Move ? _dragRow : note.Row;
            int step = isDragged && _dragMode == DragMode.Move ? _dragStep : note.Step;
            int length = isDragged && _dragMode == DragMode.Resize ? _dragLength : note.LengthSteps;
            Rect rect = new(LabelWidth + (step * cellWidth) + 1, (row * cellHeight) + 1, Math.Max(3, (length * cellWidth) - 2), Math.Max(2, cellHeight - 2));
            drawingContext.PushOpacity(0.35 + (0.65 * note.Velocity));
            Pen? outline = note.Probability < 0.999 ? new Pen(TextBrush, 1) { DashStyle = DashStyles.Dash } : null;
            drawingContext.DrawRoundedRectangle(noteBrush, outline, rect, 3, 3);
            drawingContext.Pop();
            if (note.Glides)
            {
                drawingContext.DrawLine(new Pen(TextBrush, 1.5), new Point(rect.Right - 4, rect.Bottom - 2), new Point(rect.Right + 4, rect.Top + 2));
            }

            // Bahnen.
            double barHeight = note.Velocity * (VelocityLaneHeight - 4);
            drawingContext.DrawRectangle(noteBrush, null, new Rect(LabelWidth + (note.Step * cellWidth) + 2, velocityTop + VelocityLaneHeight - barHeight, Math.Max(2, cellWidth - 4), barHeight));
            if (note.ProbabilityText.Length > 0)
            {
                FormattedText probability = createText(note.ProbabilityText, TextBrush, 9.5, FontWeights.Normal);
                drawingContext.DrawText(probability, new Point(LabelWidth + (note.Step * cellWidth) + 2, probabilityTop + 3));
            }

            if (note.Glides)
            {
                drawingContext.DrawEllipse(noteBrush, null, new Point(LabelWidth + ((note.Step + 0.5) * cellWidth), glideTop + (SmallLaneHeight / 2)), 4, 4);
            }
        }

        // Bahnbeschriftungen und Trennlinien.
        drawLane(drawingContext, velocityTop, VelocityLaneHeight, VelocityLabel);
        drawLane(drawingContext, probabilityTop, SmallLaneHeight, ProbabilityLabel);
        drawLane(drawingContext, glideTop, SmallLaneHeight, GlideLabel);

        // Tastatur-Cursor.
        Pen cursorPen = new(AccentBrush, 2);
        drawingContext.DrawRectangle(null, cursorPen, new Rect(LabelWidth + (sequence.CursorStep * cellWidth), sequence.CursorRow * cellHeight, cellWidth, cellHeight));

        // Laufpunkt der Schleife.
        if (sequence.Slot is { IsPlaying: true } slot)
        {
            double x = LabelWidth + (slot.Phase * (width - LabelWidth));
            drawingContext.DrawLine(new Pen(AccentBrush, 2), new Point(x, 0), new Point(x, gridHeight));
        }
    }

    private void drawLane(DrawingContext drawingContext, double top, double height, string label)
    {
        drawingContext.DrawLine(new Pen(LineBrush, 1), new Point(0, top - (LaneGap / 2)), new Point(ActualWidth, top - (LaneGap / 2)));
        FormattedText text = createText(label, SecondaryTextBrush, 10, FontWeights.Normal);
        drawingContext.DrawText(text, new Point(6, top + ((height - text.Height) / 2)));
    }

    // ===== Maus =====

    private int stepAt(double x) => Sequence is { } sequence ? Math.Clamp((int)Math.Floor((x - LabelWidth) / stepWidth), 0, Math.Max(0, sequence.StepCount - 1)) : 0;

    private int rowAt(double y) => Sequence is { } sequence ? Math.Clamp((int)Math.Floor(y / rowHeight), 0, Math.Max(0, sequence.Rows.Count - 1)) : 0;

    private PlaygroundSequenceNoteViewModel? noteAt(int row, int step)
        => Sequence?.Notes.FirstOrDefault(note => note.Row == row && step >= note.Step && step < note.Step + note.LengthSteps);

    private PlaygroundSequenceNoteViewModel? noteStartingNear(int step)
        => Sequence?.Notes.Where(note => step >= note.Step && step < note.Step + note.LengthSteps).OrderBy(note => note.Step).FirstOrDefault();

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Sequence is not { HasSlot: true } sequence)
        {
            return;
        }

        Focus();
        Point point = e.GetPosition(this);
        if (point.X < LabelWidth)
        {
            return;
        }

        int step = stepAt(point.X);
        _pressPoint = point;
        _hasMoved = false;
        if (point.Y < gridHeight)
        {
            int row = rowAt(point.Y);
            if (noteAt(row, step) is { } note)
            {
                double noteEnd = LabelWidth + ((note.Step + note.LengthSteps) * stepWidth);
                _dragMode = noteEnd - point.X <= ResizeGrip ? DragMode.Resize : DragMode.Move;
                _dragNote = note;
                _dragRow = note.Row;
                _dragStep = note.Step;
                _dragLength = note.LengthSteps;
                CaptureMouse();
            }
            else
            {
                sequence.Toggle(row, step);
            }
        }
        else if (point.Y >= velocityTop && point.Y < velocityTop + VelocityLaneHeight)
        {
            _dragMode = DragMode.Velocity;
            CaptureMouse();
            paintVelocity(point);
        }
        else if (point.Y >= probabilityTop && point.Y < probabilityTop + SmallLaneHeight && noteStartingNear(step) is { } probabilityNote)
        {
            sequence.CycleProbability(probabilityNote);
        }
        else if (point.Y >= glideTop && point.Y < glideTop + SmallLaneHeight && noteStartingNear(step) is { } glideNote)
        {
            sequence.ToggleGlide(glideNote);
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (!IsMouseCaptured || _dragMode == DragMode.None)
        {
            Cursor = point.Y < gridHeight && noteAt(rowAt(point.Y), stepAt(point.X)) is { } hovered
                     && LabelWidth + ((hovered.Step + hovered.LengthSteps) * stepWidth) - point.X <= ResizeGrip ? Cursors.SizeWE : Cursors.Hand;
            return;
        }

        if (_dragMode == DragMode.Velocity)
        {
            paintVelocity(point);
            return;
        }

        if ((point - _pressPoint).Length > 3)
        {
            _hasMoved = true;
        }

        if (_dragNote is null || !_hasMoved)
        {
            return;
        }

        if (_dragMode == DragMode.Move)
        {
            int deltaSteps = (int)Math.Round((point.X - _pressPoint.X) / stepWidth);
            int deltaRows = (int)Math.Round((point.Y - _pressPoint.Y) / rowHeight);
            _dragStep = Math.Clamp(_dragNote.Step + deltaSteps, 0, Math.Max(0, (Sequence?.StepCount ?? 1) - 1));
            _dragRow = Math.Clamp(_dragNote.Row + deltaRows, 0, Math.Max(0, (Sequence?.Rows.Count ?? 1) - 1));
        }
        else
        {
            _dragLength = Math.Max(1, (int)Math.Round((point.X - LabelWidth) / stepWidth) - _dragNote.Step);
        }

        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured)
        {
            return;
        }

        ReleaseMouseCapture();
        if (Sequence is { } sequence && _dragNote is { } note)
        {
            if (!_hasMoved)
            {
                // Klick ohne Ziehen auf eine Note: löschen.
                sequence.Toggle(note.Row, note.Step);
            }
            else if (_dragMode == DragMode.Move && (_dragRow != note.Row || _dragStep != note.Step))
            {
                sequence.Move(note, _dragRow, _dragStep);
            }
            else if (_dragMode == DragMode.Resize && _dragLength != note.LengthSteps)
            {
                sequence.SetLength(note, _dragLength);
            }
        }

        _dragMode = DragMode.None;
        _dragNote = null;
        _hasMoved = false;
        e.Handled = true;
    }

    private void paintVelocity(Point point)
    {
        if (Sequence is { } sequence && noteStartingNear(stepAt(point.X)) is { } note)
        {
            double velocity = (velocityTop + VelocityLaneHeight - point.Y) / (VelocityLaneHeight - 4);
            sequence.SetVelocity(note, velocity);
        }
    }

    // ===== Aktualisierung =====

    private static void onSequenceChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        PlaygroundSequenceGrid grid = (PlaygroundSequenceGrid)dependencyObject;
        if (eventArguments.OldValue is PlaygroundSequenceViewModel oldSequence)
        {
            oldSequence.PropertyChanged -= grid.onSequencePropertyChanged;
        }

        if (eventArguments.NewValue is PlaygroundSequenceViewModel newSequence)
        {
            newSequence.PropertyChanged += grid.onSequencePropertyChanged;
        }
    }

    private void onSequencePropertyChanged(object? sender, PropertyChangedEventArgs eventArguments) => InvalidateVisual();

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

    // Nur für den Laufpunkt neu zeichnen, wenn die Schleife läuft.
    private void onRendering(object? sender, EventArgs eventArguments)
    {
        bool isPlaying = Sequence?.Slot is { IsPlaying: true };
        if (isPlaying || _wasPlaying)
        {
            InvalidateVisual();
        }

        _wasPlaying = isPlaying;
    }

    private FormattedText createText(string text, Brush brush, double fontSize, FontWeight fontWeight)
        => new(text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, fontWeight, FontStretches.Normal),
            fontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static DependencyProperty register(string name, Brush defaultBrush) => DependencyProperty.Register(
        name, typeof(Brush), typeof(PlaygroundSequenceGrid), new FrameworkPropertyMetadata(defaultBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty registerText(string name) => DependencyProperty.Register(
        name, typeof(string), typeof(PlaygroundSequenceGrid), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));
}
