using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Anschlagstärke unter dem Piano-Roll: ein Balken pro Note. Klicken oder Ziehen setzt die Höhe;
/// beim Ziehen über mehrere Noten wird eine Linie „gemalt“ (z. B. für Crescendos).
/// Sind Noten ausgewählt, wirkt die Bearbeitung nur auf die Auswahl.
/// </summary>
public sealed class VelocityLane : TimelineElementBase
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(PianoRollViewModel), typeof(VelocityLane),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnEditorChanged));

    /// <summary>Balkenfarbe (Spurfarbe).</summary>
    public static readonly DependencyProperty NoteBrushProperty = DependencyProperty.Register(
        nameof(NoteBrush), typeof(Brush), typeof(VelocityLane),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe ausgewählter Balken.</summary>
    public static readonly DependencyProperty SelectedNoteBrushProperty = DependencyProperty.Register(
        nameof(SelectedNoteBrush), typeof(Brush), typeof(VelocityLane),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double StemWidth = 3.0;
    private const double HeadDiameter = 7.0;
    private const double HitDistancePixels = 8.0;

    private bool _isPainting;

    /// <summary>Erzeugt die Spur.</summary>
    public VelocityLane()
    {
        Cursor = Cursors.UpArrow;
    }

    /// <summary>Der Editor.</summary>
    public PianoRollViewModel? Editor
    {
        get => (PianoRollViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Balkenfarbe.</summary>
    public Brush NoteBrush
    {
        get => (Brush)GetValue(NoteBrushProperty);
        set => SetValue(NoteBrushProperty, value);
    }

    /// <summary>Farbe ausgewählter Balken.</summary>
    public Brush SelectedNoteBrush
    {
        get => (Brush)GetValue(SelectedNoteBrushProperty);
        set => SetValue(SelectedNoteBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double laneWidth = ActualWidth;
        double laneHeight = ActualHeight;
        drawingContext.DrawRectangle(Background, null, new Rect(0, 0, laneWidth, laneHeight));
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, laneWidth, laneHeight)));
        DrawBeatGrid(drawingContext, 0, laneHeight);

        if (Editor is { } editor)
        {
            double usableHeight = laneHeight - HeadDiameter;
            foreach (PianoNoteViewModel note in editor.Notes)
            {
                double stemX = BeatToPixel(note.StartBeat);
                if (stemX < -HeadDiameter || stemX > laneWidth + HeadDiameter)
                {
                    continue;
                }

                Brush stemBrush = note.IsSelected ? SelectedNoteBrush : NoteBrush;
                double stemTop = laneHeight - (note.Velocity * usableHeight);
                drawingContext.DrawRectangle(stemBrush, null, new Rect(stemX, stemTop, StemWidth, laneHeight - stemTop));
                drawingContext.DrawEllipse(stemBrush, null, new Point(stemX + (StemWidth / 2), stemTop), HeadDiameter / 2, HeadDiameter / 2);
            }
        }

        drawingContext.Pop();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs mouseButtonEventArguments)
    {
        base.OnMouseLeftButtonDown(mouseButtonEventArguments);
        if (Editor is not { HasClip: true } editor)
        {
            return;
        }

        _isPainting = true;
        editor.BeginGesture();
        CaptureMouse();
        PaintVelocityAt(editor, mouseButtonEventArguments.GetPosition(this));
        mouseButtonEventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs mouseEventArguments)
    {
        base.OnMouseMove(mouseEventArguments);
        if (_isPainting && Editor is { } editor)
        {
            PaintVelocityAt(editor, mouseEventArguments.GetPosition(this));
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
        if (_isPainting)
        {
            _isPainting = false;
            Editor?.CompleteGesture("Edit_Velocity");
        }
    }

    private static void OnEditorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        VelocityLane velocityLane = (VelocityLane)dependencyObject;
        if (changeArguments.OldValue is PianoRollViewModel previousEditor)
        {
            previousEditor.NotesChanged -= velocityLane.OnEditorNotesChanged;
        }

        if (changeArguments.NewValue is PianoRollViewModel newEditor)
        {
            newEditor.NotesChanged += velocityLane.OnEditorNotesChanged;
            velocityLane.ObserveItems(newEditor.Notes);
        }
    }

    private void OnEditorNotesChanged(object? sender, EventArgs eventArguments) => InvalidateVisual();

    private void PaintVelocityAt(PianoRollViewModel editor, Point mousePosition)
    {
        double usableHeight = Math.Max(1.0, ActualHeight - HeadDiameter);
        double requestedVelocity = Math.Clamp((ActualHeight - mousePosition.Y) / usableHeight, 0.01, 1.0);
        bool hasSelection = editor.HasSelection;
        foreach (PianoNoteViewModel note in editor.Notes)
        {
            bool isUnderMouse = Math.Abs(BeatToPixel(note.StartBeat) - mousePosition.X) <= HitDistancePixels;
            if (isUnderMouse && (!hasSelection || note.IsSelected))
            {
                editor.SetVelocity(note, requestedVelocity);
            }
        }
    }
}
