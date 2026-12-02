using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Senkrechte Klaviatur links neben dem Piano-Roll. Zeilen passen exakt zu den Notenzeilen;
/// jedes C ist beschriftet, Töne der Tonart sind markiert. Klicken und Ziehen spielt die Töne an.
/// </summary>
public sealed class PianoKeyboard : FrameworkElement
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(PianoRollViewModel), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnEditorChanged));

    /// <summary>Hervorhebung der Töne des aktuellen Akkords (wie im Akkord-Helfer).</summary>
    public static readonly DependencyProperty ChordToneBrushProperty = DependencyProperty.Register(
        nameof(ChordToneBrush), typeof(Brush), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(Brushes.LightBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zeilenhöhe (gebunden).</summary>
    public static readonly DependencyProperty RowHeightProperty = DependencyProperty.Register(
        nameof(RowHeight), typeof(double), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Oberste sichtbare Note (gebunden).</summary>
    public static readonly DependencyProperty TopNoteNumberProperty = DependencyProperty.Register(
        nameof(TopNoteNumber), typeof(double), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(84.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der weißen Tasten.</summary>
    public static readonly DependencyProperty WhiteKeyBrushProperty = DependencyProperty.Register(
        nameof(WhiteKeyBrush), typeof(Brush), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der schwarzen Tasten.</summary>
    public static readonly DependencyProperty BlackKeyBrushProperty = DependencyProperty.Register(
        nameof(BlackKeyBrush), typeof(Brush), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Trennlinien.</summary>
    public static readonly DependencyProperty KeyBorderBrushProperty = DependencyProperty.Register(
        nameof(KeyBorderBrush), typeof(Brush), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beschriftung.</summary>
    public static readonly DependencyProperty LabelBrushProperty = DependencyProperty.Register(
        nameof(LabelBrush), typeof(Brush), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Markierung der Töne der Tonart (schmaler Streifen am rechten Rand).</summary>
    public static readonly DependencyProperty ScaleMarkerBrushProperty = DependencyProperty.Register(
        nameof(ScaleMarkerBrush), typeof(Brush), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schriftgröße der Beschriftung.</summary>
    public static readonly DependencyProperty LabelFontSizeProperty = DependencyProperty.Register(
        nameof(LabelFontSize), typeof(double), typeof(PianoKeyboard),
        new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double BlackKeyWidthFraction = 0.62;
    private const double ScaleMarkerWidth = 3.0;
    private static readonly bool[] IsBlackKeyByPitchClass = [false, true, false, true, false, false, true, false, true, false, true, false];

    private bool _isPlaying;

    /// <summary>Der Editor.</summary>
    public PianoRollViewModel? Editor
    {
        get => (PianoRollViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Zeilenhöhe.</summary>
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

    /// <summary>Weiße Tasten.</summary>
    public Brush WhiteKeyBrush
    {
        get => (Brush)GetValue(WhiteKeyBrushProperty);
        set => SetValue(WhiteKeyBrushProperty, value);
    }

    /// <summary>Schwarze Tasten.</summary>
    public Brush BlackKeyBrush
    {
        get => (Brush)GetValue(BlackKeyBrushProperty);
        set => SetValue(BlackKeyBrushProperty, value);
    }

    /// <summary>Trennlinien.</summary>
    public Brush KeyBorderBrush
    {
        get => (Brush)GetValue(KeyBorderBrushProperty);
        set => SetValue(KeyBorderBrushProperty, value);
    }

    /// <summary>Beschriftung.</summary>
    public Brush LabelBrush
    {
        get => (Brush)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Hervorhebung der Akkordtöne.</summary>
    public Brush ChordToneBrush
    {
        get => (Brush)GetValue(ChordToneBrushProperty);
        set => SetValue(ChordToneBrushProperty, value);
    }

    /// <summary>Markierung der Tonart.</summary>
    public Brush ScaleMarkerBrush
    {
        get => (Brush)GetValue(ScaleMarkerBrushProperty);
        set => SetValue(ScaleMarkerBrushProperty, value);
    }

    /// <summary>Schriftgröße.</summary>
    public double LabelFontSize
    {
        get => (double)GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double keyboardWidth = ActualWidth;
        double keyboardHeight = ActualHeight;
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, keyboardWidth, keyboardHeight)));
        drawingContext.DrawRectangle(WhiteKeyBrush, null, new Rect(0, 0, keyboardWidth, keyboardHeight));
        if (Editor is not { } editor)
        {
            drawingContext.Pop();
            return;
        }

        double rowHeight = RowHeight;
        Pen keyBorderPen = new(KeyBorderBrush, 1.0);
        keyBorderPen.Freeze();
        int highestVisibleNote = Math.Min(127, (int)Math.Ceiling(TopNoteNumber));
        int lowestVisibleNote = Math.Max(0, (int)Math.Floor(TopNoteNumber - (keyboardHeight / rowHeight)));
        Typeface labelTypeface = new(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        for (int noteNumber = highestVisibleNote; noteNumber >= lowestVisibleNote; noteNumber--)
        {
            double rowTop = editor.NoteToRowPosition(noteNumber) * rowHeight;
            int pitchClass = noteNumber % 12;
            bool isDrumLayout = editor.IsDrumTrack;

            // Töne des aktuellen Akkords (Akkord-Helfer) farbig hinterlegen.
            if (!isDrumLayout && editor.IsCurrentChordTone(noteNumber))
            {
                drawingContext.DrawRectangle(ChordToneBrush, null, new Rect(0, rowTop, keyboardWidth - ScaleMarkerWidth, rowHeight));
            }

            // Drum-Spuren: keine Klaviertasten, sondern eine Liste der Instrumente.
            if (!isDrumLayout && IsBlackKeyByPitchClass[pitchClass])
            {
                drawingContext.DrawRectangle(BlackKeyBrush, null, new Rect(0, rowTop, keyboardWidth * BlackKeyWidthFraction, rowHeight));
            }

            if (editor.IsInScale(noteNumber))
            {
                drawingContext.DrawRectangle(ScaleMarkerBrush, null, new Rect(keyboardWidth - ScaleMarkerWidth, rowTop + 1, ScaleMarkerWidth, rowHeight - 2));
            }

            bool isOctaveStart = pitchClass == 0;
            bool isWhiteKeyBoundary = isDrumLayout || pitchClass is 0 or 5;
            if (isOctaveStart || isWhiteKeyBoundary)
            {
                double lineY = Math.Round(rowTop + rowHeight) - 0.5;
                drawingContext.DrawLine(keyBorderPen, new Point(0, lineY), new Point(keyboardWidth, lineY));
            }

            string? customLabel = editor.NoteLabel(noteNumber);
            if ((isOctaveStart || customLabel is not null) && rowHeight >= LabelFontSize)
            {
                FormattedText noteLabel = new(
                    customLabel ?? EditGrid.NoteName(noteNumber, CultureInfo.CurrentUICulture),
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    labelTypeface,
                    LabelFontSize,
                    LabelBrush,
                    pixelsPerDip);
                noteLabel.MaxTextWidth = Math.Max(1, keyboardWidth - ScaleMarkerWidth - 6);
                noteLabel.MaxLineCount = 1;
                noteLabel.Trimming = TextTrimming.CharacterEllipsis;
                drawingContext.DrawText(noteLabel, new Point(Math.Max(2, keyboardWidth - ScaleMarkerWidth - noteLabel.Width - 4), rowTop + ((rowHeight - noteLabel.Height) / 2)));
            }
        }

        drawingContext.DrawLine(keyBorderPen, new Point(keyboardWidth - 0.5, 0), new Point(keyboardWidth - 0.5, keyboardHeight));
        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        if (Editor is not { } editor)
        {
            return;
        }

        _isPlaying = true;
        CaptureMouse();
        editor.StartAudition(editor.PixelToNoteNumber(mouseButtonEventArguments.GetPosition(this).Y));
        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        if (_isPlaying && Editor is { } editor)
        {
            editor.StartAudition(editor.PixelToNoteNumber(mouseEventArguments.GetPosition(this).Y));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonUp(mouseButtonEventArguments);
        ReleaseMouseCapture();
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs mouseEventArguments)
    {
        base.OnLostMouseCapture(mouseEventArguments);
        _isPlaying = false;
        Editor?.StopAudition();
    }

    private static void OnEditorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        PianoKeyboard keyboard = (PianoKeyboard)dependencyObject;
        if (changeArguments.OldValue is PianoRollViewModel oldEditor)
        {
            oldEditor.CurrentChordChanged -= keyboard.OnCurrentChordChanged;
        }

        if (changeArguments.NewValue is PianoRollViewModel newEditor)
        {
            newEditor.CurrentChordChanged += keyboard.OnCurrentChordChanged;
        }
    }

    private void OnCurrentChordChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();
}
