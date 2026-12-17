using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Kleine Tastatur unter dem Rack (drei Oktaven ab C2): Drücken spielt die Note auf der Spur, Ziehen über die Tasten
/// gleitet legato weiter, Loslassen beendet sie. Die gerade klingende Note des MIDI-Moduls ist hervorgehoben.
/// </summary>
public sealed class RackKeyStrip : FrameworkElement
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(RackEditorViewModel), typeof(RackKeyStrip), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const int FirstNote = 36;
    private const int WhiteKeyCount = 21;
    private const double WhiteKeyWidth = 22.0;
    private const double KeyHeight = 56.0;
    private static readonly bool[] IsBlackKey = [false, true, false, true, false, false, true, false, true, false, true, false];
    private static readonly Brush WhiteBrush = frozen("#eef0f3");
    private static readonly Brush BlackBrush = frozen("#1b1e24");
    private static readonly Brush PressedBrush = frozen("#2f6feb");
    private static readonly Pen KeyPen = frozenPen("#9aa1ad");
    private int _playingNote = -1;
    private int _shownNote = -1;

    /// <summary>Legt die Tastatur an.</summary>
    public RackKeyStrip()
    {
        Width = WhiteKeyCount * WhiteKeyWidth;
        Height = KeyHeight;
        Loaded += (_, _) => CompositionTarget.Rendering += onRendering;
        Unloaded += (_, _) => CompositionTarget.Rendering -= onRendering;
    }

    /// <summary>Der Editor.</summary>
    public RackEditorViewModel? Editor
    {
        get => (RackEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        int whiteIndex = 0;
        for (int note = FirstNote; note < FirstNote + 36; note++)
        {
            if (!IsBlackKey[note % 12])
            {
                Rect key = new(whiteIndex * WhiteKeyWidth, 0, WhiteKeyWidth - 1.0, KeyHeight);
                drawingContext.DrawRoundedRectangle(note == _shownNote || note == _playingNote ? PressedBrush : WhiteBrush, KeyPen, key, 3, 3);
                whiteIndex++;
            }
        }

        whiteIndex = 0;
        for (int note = FirstNote; note < FirstNote + 36; note++)
        {
            if (IsBlackKey[note % 12])
            {
                Rect key = new((whiteIndex * WhiteKeyWidth) - 7.0, 0, 14.0, KeyHeight * 0.6);
                drawingContext.DrawRoundedRectangle(note == _shownNote || note == _playingNote ? PressedBrush : BlackBrush, null, key, 2, 2);
            }
            else
            {
                whiteIndex++;
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        play(noteAt(e.GetPosition(this)));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
        {
            int note = noteAt(e.GetPosition(this));
            if (note != _playingNote)
            {
                play(note);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
        if (_playingNote >= 0)
        {
            Editor?.PlayNote(_playingNote, isNoteOn: false);
            _playingNote = -1;
            InvalidateVisual();
        }
    }

    // Zeigt die klingende Note des MIDI-Moduls (auch aus Clips und der MIDI-Tastatur).
    private void onRendering(object? sender, EventArgs args)
    {
        int sounding = Editor?.Live?.CurrentPlan?.Midi?.CurrentNote ?? -1;
        if (sounding != _shownNote)
        {
            _shownNote = sounding;
            InvalidateVisual();
        }
    }

    // Spielt eine Note (die vorige endet im Editor).
    private void play(int note)
    {
        if (note < 0)
        {
            return;
        }

        Editor?.PlayNote(note, isNoteOn: true);
        _playingNote = note;
        InvalidateVisual();
    }

    // Note unter dem Punkt: schwarze Tasten im oberen Teil zuerst.
    private static int noteAt(Point point)
    {
        if (point.X < 0 || point.Y < 0 || point.Y > KeyHeight)
        {
            return -1;
        }

        int whiteIndex = Math.Clamp((int)(point.X / WhiteKeyWidth), 0, WhiteKeyCount - 1);
        int octave = whiteIndex / 7;
        int[] whiteSemitones = [0, 2, 4, 5, 7, 9, 11];
        int note = FirstNote + (octave * 12) + whiteSemitones[whiteIndex % 7];
        if (point.Y < KeyHeight * 0.6)
        {
            double offset = point.X - (whiteIndex * WhiteKeyWidth);
            if (offset < 7.0 && note > FirstNote && IsBlackKey[(note - 1) % 12])
            {
                return note - 1;
            }

            if (offset > WhiteKeyWidth - 7.0 && IsBlackKey[(note + 1) % 12])
            {
                return note + 1;
            }
        }

        return note;
    }

    private static SolidColorBrush frozen(string color)
    {
        SolidColorBrush brush = new((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen frozenPen(string color)
    {
        Pen pen = new(frozen(color), 1.0);
        pen.Freeze();
        return pen;
    }
}
