using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Leuchtende Felder des Drum-Editors: leere Felder, auf denen ein Schlag passen würde, als Neon-Umriss in der Farbe ihrer
/// Zeile. Das Glimmen ist eine Animation der Deckkraft dieser Ebene; neu gezeichnet wird nur, wenn sich die Felder ändern.
/// Das Feld unter der Maus ist gefüllt, solange sein Schlag zur Probe mitspielt.
/// </summary>
public sealed class DrumHintLayer : TimelineElementBase
{
    /// <summary>Der Editor.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(DrumEditorViewModel), typeof(DrumHintLayer),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onEditorChanged));

    private const double CellInset = 2.5;
    private const double CellVerticalInset = 5.0;
    private const double CellCornerRadius = 3.0;
    private const double DimmestOpacity = 0.55;
    private const double PulseSeconds = 1.1;
    private const int PulseFramesPerSecond = 24;

    // Schein von außen nach innen: Breite und Deckkraft der übereinanderliegenden Umrisse.
    private static readonly (double Thickness, double Opacity)[] GlowStrokes = [(9.0, 0.10), (6.0, 0.18), (3.5, 0.32), (1.6, 1.0)];

    private bool _isPulsing;

    /// <summary>Der Editor.</summary>
    public DrumEditorViewModel? Editor
    {
        get => (DrumEditorViewModel?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Erzeugt die Ebene.</summary>
    public DrumHintLayer()
    {
        IsVisibleChanged += (_, _) => updatePulse();
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Editor is not { IsActive: true, Hints.Count: > 0 } editor)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
        for (int rowIndex = 0; rowIndex < editor.Rows.Count; rowIndex++)
        {
            DrumRowViewModel row = editor.Rows[rowIndex];
            foreach (DrumHint hint in editor.Hints)
            {
                if (hint.NoteNumber == row.NoteNumber)
                {
                    drawHint(drawingContext, hint, rowIndex, editor.RowStepBeats(rowIndex), TryFindResource(row.ColorResourceKey) as Brush ?? TextBrush, hint == editor.TrialHint);
                }
            }
        }

        drawingContext.Pop();
    }

    private void drawHint(DrawingContext drawingContext, DrumHint hint, int rowIndex, double stepBeats, Brush rowBrush, bool isOnTrial)
    {
        Rect cellRect = new(
            BeatToPixel(hint.StartBeat) + CellInset, (rowIndex * DrumEditorViewModel.RowHeight) + CellVerticalInset,
            Math.Max(1.0, (stepBeats * PixelsPerBeat) - (2.0 * CellInset)), DrumEditorViewModel.RowHeight - (2.0 * CellVerticalInset));
        if (cellRect.Right < 0.0 || cellRect.Left > ActualWidth)
        {
            return;
        }

        drawingContext.DrawRoundedRectangle(WithOpacity(rowBrush, isOnTrial ? 0.35 + (0.65 * hint.Velocity) : 0.16), null, cellRect, CellCornerRadius, CellCornerRadius);
        foreach ((double thickness, double opacity) in GlowStrokes)
        {
            drawingContext.DrawRoundedRectangle(null, CreateFrozenPen(WithOpacity(rowBrush, opacity), thickness), cellRect, CellCornerRadius, CellCornerRadius);
        }
    }

    private static void onEditorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        DrumHintLayer layer = (DrumHintLayer)dependencyObject;
        if (changeArguments.OldValue is DrumEditorViewModel oldEditor)
        {
            oldEditor.HintsChanged -= layer.onHintsChanged;
        }

        if (changeArguments.NewValue is DrumEditorViewModel newEditor)
        {
            newEditor.HintsChanged += layer.onHintsChanged;
        }

        layer.updatePulse();
    }

    private void onHintsChanged(object? sender, EventArgs eventArguments)
    {
        updatePulse();
        InvalidateVisual();
    }

    // Glimmt nur, wenn etwas leuchtet und zu sehen ist; ohne Animationen in Windows leuchten die Felder ruhig. Das Feld
    // unter der Maus steht in voller Helligkeit.
    private void updatePulse()
    {
        bool shouldPulse = IsVisible && SystemParameters.ClientAreaAnimation && Editor is { Hints.Count: > 0, TrialHint: null };
        if (shouldPulse == _isPulsing)
        {
            return;
        }

        _isPulsing = shouldPulse;
        if (!shouldPulse)
        {
            BeginAnimation(OpacityProperty, null);
            return;
        }

        DoubleAnimation pulse = new(1.0, DimmestOpacity, TimeSpan.FromSeconds(PulseSeconds))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Timeline.SetDesiredFrameRate(pulse, PulseFramesPerSecond);
        pulse.Freeze();
        BeginAnimation(OpacityProperty, pulse);
    }
}
