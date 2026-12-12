using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Raster des Sequenz-Editors (wie im Entwurf): links die Zeilen (nur Töne der Tonart, Akkordtöne hell, unten „Grundton“;
/// Schlagzeug: Klänge), rechts die Sechzehntel auf dunklem Grund mit Taktstrich, Noten als abgerundete Balken in der
/// Farbe des Klangkörpers (blasser = leiser), der weiße Strich läuft im Takt, der Tastatur-Cursor ist blau gerahmt.
/// Darunter drei Bahnen: Anschlag (Balken, ziehen), Wahrscheinlichkeit (Klick: 100 → 75 → 50 → 25 %) und Gleiten (Klick).
/// Klick setzt oder löscht, Ziehen verschiebt (nach oben/unten = Tonhöhe), am rechten Rand ziehen = Länge.
/// </summary>
public sealed class PlaygroundSequenceGrid : FrameworkElement
{
    /// <summary>Der Sequenz-Editor.</summary>
    public static readonly DependencyProperty SequenceProperty = DependencyProperty.Register(
        nameof(Sequence), typeof(PlaygroundSequenceViewModel), typeof(PlaygroundSequenceGrid),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onSequenceChanged));

    /// <summary>Grund des Rasters und der Bahnen.</summary>
    public static readonly DependencyProperty GridBackgroundProperty = register(nameof(GridBackground), Brushes.Black);

    /// <summary>Feine Linien (Zeilen, Sechzehntel).</summary>
    public static readonly DependencyProperty LineBrushProperty = register(nameof(LineBrush), Brushes.DimGray);

    /// <summary>Kräftigere Linien (Viertel) und Taktstrich.</summary>
    public static readonly DependencyProperty BeatLineBrushProperty = register(nameof(BeatLineBrush), Brushes.Gray);

    /// <summary>Haupttext und laufender Strich.</summary>
    public static readonly DependencyProperty TextBrushProperty = register(nameof(TextBrush), Brushes.White);

    /// <summary>Zweittext.</summary>
    public static readonly DependencyProperty SecondaryTextBrushProperty = register(nameof(SecondaryTextBrush), Brushes.Gray);

    /// <summary>Tastatur-Cursor und Gleiten-Schrift.</summary>
    public static readonly DependencyProperty AccentTextBrushProperty = register(nameof(AccentTextBrush), Brushes.LightBlue);

    /// <summary>Grund der Gleiten-Marken.</summary>
    public static readonly DependencyProperty AccentSoftBrushProperty = register(nameof(AccentSoftBrush), Brushes.DarkBlue);

    /// <summary>Grund der Wahrscheinlichkeits-Marken.</summary>
    public static readonly DependencyProperty ChipBrushProperty = register(nameof(ChipBrush), Brushes.DimGray);

    /// <summary>Beschriftung der Bahn Anschlag.</summary>
    public static readonly DependencyProperty VelocityLabelProperty = registerText(nameof(VelocityLabel));

    /// <summary>Beschriftung der Bahn Wahrscheinlichkeit.</summary>
    public static readonly DependencyProperty ProbabilityLabelProperty = registerText(nameof(ProbabilityLabel));

    /// <summary>Beschriftung der Bahn Gleiten.</summary>
    public static readonly DependencyProperty GlideLabelProperty = registerText(nameof(GlideLabel));

    /// <summary>Text der Gleiten-Marke („gleitet“).</summary>
    public static readonly DependencyProperty GlideMarkProperty = registerText(nameof(GlideMark));

    private const double LabelWidth = 92.0;
    private const double LabelGap = 8.0;
    private const double LaneHeight = 40.0;
    private const double LaneGap = 8.0;
    private const double MaximumRowHeight = 26.0;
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
        Focusable = true;
        FocusVisualStyle = null;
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

    /// <summary>Grund des Rasters und der Bahnen.</summary>
    public Brush GridBackground
    {
        get => (Brush)GetValue(GridBackgroundProperty);
        set => SetValue(GridBackgroundProperty, value);
    }

    /// <summary>Feine Linien.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>Kräftigere Linien und Taktstrich.</summary>
    public Brush BeatLineBrush
    {
        get => (Brush)GetValue(BeatLineBrushProperty);
        set => SetValue(BeatLineBrushProperty, value);
    }

    /// <summary>Haupttext und laufender Strich.</summary>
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

    /// <summary>Tastatur-Cursor und Gleiten-Schrift.</summary>
    public Brush AccentTextBrush
    {
        get => (Brush)GetValue(AccentTextBrushProperty);
        set => SetValue(AccentTextBrushProperty, value);
    }

    /// <summary>Grund der Gleiten-Marken.</summary>
    public Brush AccentSoftBrush
    {
        get => (Brush)GetValue(AccentSoftBrushProperty);
        set => SetValue(AccentSoftBrushProperty, value);
    }

    /// <summary>Grund der Wahrscheinlichkeits-Marken.</summary>
    public Brush ChipBrush
    {
        get => (Brush)GetValue(ChipBrushProperty);
        set => SetValue(ChipBrushProperty, value);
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

    /// <summary>Text der Gleiten-Marke.</summary>
    public string GlideMark
    {
        get => (string)GetValue(GlideMarkProperty);
        set => SetValue(GlideMarkProperty, value);
    }

    // ===== Maße =====

    private double gridLeft() => LabelWidth + LabelGap;

    private double gridWidth() => Math.Max(1, ActualWidth - gridLeft());

    private double rowHeight() => Sequence is { Rows.Count: > 0 } sequence
        ? Math.Min(MaximumRowHeight, Math.Max(10, (ActualHeight - (3 * (LaneHeight + LaneGap))) / sequence.Rows.Count))
        : MaximumRowHeight;

    private double gridHeight() => (Sequence?.Rows.Count ?? 0) * rowHeight();

    private double stepWidth() => Sequence is { StepCount: > 0 } sequence ? gridWidth() / sequence.StepCount : 1;

    private double laneTop(int lane) => gridHeight() + LaneGap + (lane * (LaneHeight + LaneGap));

    // ===== Zeichnen =====

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (Sequence is not { HasSlot: true, Rows.Count: > 0 } sequence)
        {
            return;
        }

        Brush noteBrush = (sequence.Body is { } body ? TryFindResource(body.ColorResourceKey) as Brush : null) ?? AccentTextBrush;
        Color noteColor = noteBrush is SolidColorBrush solid ? solid.Color : Colors.Teal;
        double left = gridLeft();
        double width = gridWidth();
        double cell = stepWidth();
        double row = rowHeight();
        double height = gridHeight();
        int steps = sequence.StepCount;

        // Grund mit runden Ecken; Akkordtöne leicht in der Farbe des Körpers.
        drawingContext.PushClip(new RectangleGeometry(new Rect(left, 0, width, height), 10, 10));
        drawingContext.DrawRectangle(GridBackground, null, new Rect(left, 0, width, height));
        SolidColorBrush chordBand = new(Color.FromArgb(26, noteColor.R, noteColor.G, noteColor.B));
        chordBand.Freeze();
        Pen rowPen = new(LineBrush, 1);
        foreach (PlaygroundSequenceRow sequenceRow in sequence.Rows)
        {
            double top = sequenceRow.Index * row;
            if (sequenceRow.IsChordTone || sequenceRow.IsRoot)
            {
                drawingContext.DrawRectangle(chordBand, null, new Rect(left, top, width, row));
            }

            drawingContext.DrawLine(rowPen, new Point(left, top + row), new Point(left + width, top + row));
        }

        // Senkrechte: Sechzehntel fein, Viertel kräftiger, Taktstrich breit.
        Pen sixteenth = new(LineBrush, 1);
        Pen quarter = new(BeatLineBrush, 1);
        Pen bar = new(SecondaryTextBrush, 2);
        for (int step = 1; step < steps; step++)
        {
            double x = left + (step * cell);
            Pen pen = step % PlaygroundSequenceViewModel.StepsPerBar == 0 ? bar : step % 4 == 0 ? quarter : sixteenth;
            drawingContext.PushOpacity(pen == bar ? 0.6 : 0.8);
            drawingContext.DrawLine(pen, new Point(x, 0), new Point(x, height));
            drawingContext.Pop();
        }

        // Noten.
        foreach (PlaygroundSequenceNoteViewModel note in sequence.Notes)
        {
            bool isDragged = ReferenceEquals(note, _dragNote) && _hasMoved;
            int noteRow = isDragged && _dragMode == DragMode.Move ? _dragRow : note.Row;
            int noteStep = isDragged && _dragMode == DragMode.Move ? _dragStep : note.Step;
            int length = isDragged && _dragMode == DragMode.Resize ? _dragLength : note.LengthSteps;
            double inset = Math.Min(4, row * 0.15);
            Rect rect = new(left + (noteStep * cell) + 2, (noteRow * row) + inset, Math.Max(3, (length * cell) - 4), Math.Max(3, row - (2 * inset)));
            drawingContext.PushOpacity(0.45 + (0.55 * note.Velocity));
            drawingContext.DrawRoundedRectangle(noteBrush, null, rect, 6, 6);
            drawingContext.Pop();
        }

        // Tastatur-Cursor.
        drawingContext.DrawRoundedRectangle(null, new Pen(AccentTextBrush, 2), new Rect(left + (sequence.CursorStep * cell) + 1, (sequence.CursorRow * row) + 1, Math.Max(2, cell - 2), Math.Max(2, row - 2)), 6, 6);

        // Laufender Strich.
        if (sequence.Slot is { IsPlaying: true } slot)
        {
            double x = left + (slot.Phase * width);
            drawingContext.PushOpacity(0.85);
            drawingContext.DrawLine(new Pen(TextBrush, 2), new Point(x, 0), new Point(x, height));
            drawingContext.Pop();
        }

        drawingContext.Pop();

        // Zeilennamen rechtsbündig.
        foreach (PlaygroundSequenceRow sequenceRow in sequence.Rows)
        {
            bool isStrong = sequenceRow.IsChordTone || sequenceRow.IsRoot || !sequenceRow.IsInScale;
            FormattedText label = createText(sequenceRow.Name, sequenceRow.IsInScale ? (isStrong ? TextBrush : SecondaryTextBrush) : AccentTextBrush, Math.Min(12, Math.Max(9, row * 0.5)), FontWeights.SemiBold);
            drawingContext.DrawText(label, new Point(LabelWidth - label.Width, (sequenceRow.Index * row) + ((row - label.Height) / 2)));
        }

        drawLanes(drawingContext, sequence, noteBrush, left, width, cell);
    }

    private void drawLanes(DrawingContext drawingContext, PlaygroundSequenceViewModel sequence, Brush noteBrush, double left, double width, double cell)
    {
        string[] labels = [VelocityLabel, ProbabilityLabel, GlideLabel];
        for (int lane = 0; lane < 3; lane++)
        {
            double top = laneTop(lane);
            drawingContext.DrawRoundedRectangle(GridBackground, null, new Rect(left, top, width, LaneHeight), 8, 8);
            FormattedText label = createText(labels[lane], SecondaryTextBrush, 11.5, FontWeights.Normal);
            drawingContext.DrawText(label, new Point(LabelWidth - label.Width, top + ((LaneHeight - label.Height) / 2)));
        }

        double velocityTop = laneTop(0);
        double probabilityTop = laneTop(1);
        double glideTop = laneTop(2);
        foreach (PlaygroundSequenceNoteViewModel note in sequence.Notes)
        {
            double x = left + (note.Step * cell);

            // Anschlag: schmaler Balken.
            double velocityHeight = Math.Round(note.Velocity * 30);
            drawingContext.DrawRoundedRectangle(noteBrush, null, new Rect(x + 6, velocityTop + LaneHeight - 4 - velocityHeight, 8, velocityHeight), 3, 3);

            // Wahrscheinlichkeit: Säule, deren Höhe den Wert zeigt; unter 100 % mit Zahl.
            double probabilityHeight = Math.Round(note.Probability * 30);
            FormattedText? probabilityText = note.ProbabilityText.Length > 0 ? createText(note.ProbabilityText, TextBrush, 10.5, FontWeights.Medium) : null;
            double chipWidth = Math.Max(12, (probabilityText?.Width ?? 0) + 6);
            drawingContext.PushOpacity(note.Probability < 0.999 ? 1.0 : 0.6);
            drawingContext.DrawRoundedRectangle(ChipBrush, null, new Rect(x + 4, probabilityTop + LaneHeight - 4 - probabilityHeight, chipWidth, probabilityHeight), 3, 3);
            drawingContext.Pop();
            if (probabilityText is not null)
            {
                drawingContext.DrawText(probabilityText, new Point(x + 7, probabilityTop + LaneHeight - 4 - probabilityText.Height));
            }

            // Gleiten: Marke „gleitet“.
            if (note.Glides)
            {
                FormattedText glide = createText(GlideMark, AccentTextBrush, 11, FontWeights.SemiBold);
                Rect pill = new(x + 4, glideTop + 10, glide.Width + 16, Math.Max(18, glide.Height + 4));
                drawingContext.DrawRoundedRectangle(AccentSoftBrush, null, pill, pill.Height / 2, pill.Height / 2);
                drawingContext.DrawText(glide, new Point(pill.Left + 8, pill.Top + ((pill.Height - glide.Height) / 2)));
            }
        }
    }

    // ===== Maus =====

    private int stepAt(double x) => Sequence is { } sequence ? Math.Clamp((int)Math.Floor((x - gridLeft()) / stepWidth()), 0, Math.Max(0, sequence.StepCount - 1)) : 0;

    private int rowAt(double y) => Sequence is { } sequence ? Math.Clamp((int)Math.Floor(y / rowHeight()), 0, Math.Max(0, sequence.Rows.Count - 1)) : 0;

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
        if (point.X < gridLeft())
        {
            return;
        }

        int step = stepAt(point.X);
        _pressPoint = point;
        _hasMoved = false;
        if (point.Y < gridHeight())
        {
            int row = rowAt(point.Y);
            if (noteAt(row, step) is { } note)
            {
                double noteEnd = gridLeft() + ((note.Step + note.LengthSteps) * stepWidth());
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
        else if (point.Y >= laneTop(0) && point.Y < laneTop(0) + LaneHeight)
        {
            _dragMode = DragMode.Velocity;
            CaptureMouse();
            paintVelocity(point);
        }
        else if (point.Y >= laneTop(1) && point.Y < laneTop(1) + LaneHeight && noteStartingNear(step) is { } probabilityNote)
        {
            sequence.CycleProbability(probabilityNote);
        }
        else if (point.Y >= laneTop(2) && point.Y < laneTop(2) + LaneHeight && noteStartingNear(step) is { } glideNote)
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
            Cursor = point.Y < gridHeight() && point.X >= gridLeft() && noteAt(rowAt(point.Y), stepAt(point.X)) is { } hovered
                     && gridLeft() + ((hovered.Step + hovered.LengthSteps) * stepWidth()) - point.X <= ResizeGrip ? Cursors.SizeWE : Cursors.Hand;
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
            int deltaSteps = (int)Math.Round((point.X - _pressPoint.X) / stepWidth());
            int deltaRows = (int)Math.Round((point.Y - _pressPoint.Y) / rowHeight());
            _dragStep = Math.Clamp(_dragNote.Step + deltaSteps, 0, Math.Max(0, (Sequence?.StepCount ?? 1) - 1));
            _dragRow = Math.Clamp(_dragNote.Row + deltaRows, 0, Math.Max(0, (Sequence?.Rows.Count ?? 1) - 1));
        }
        else
        {
            _dragLength = Math.Max(1, (int)Math.Round((point.X - gridLeft()) / stepWidth()) - _dragNote.Step);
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
            double velocity = (laneTop(0) + LaneHeight - 4 - point.Y) / 30.0;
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

    // Für den laufenden Strich neu zeichnen, solange die Schleife läuft – und einmal danach.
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
