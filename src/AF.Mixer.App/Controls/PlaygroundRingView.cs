using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>Ein Schritt eines Rings: belegt, Anschlag und (für die Höhe) mittlere Tonhöhe 0 … 1.</summary>
/// <param name="IsOn">Eine Note beginnt in diesem Schritt.</param>
/// <param name="Velocity">Größter Anschlag 0 … 1.</param>
/// <param name="Pitch">Tonhöhe im Bereich der Schleife 0 (tief) … 1 (hoch).</param>
internal readonly record struct PlaygroundRingStep(bool IsOn, double Velocity, double Pitch);

/// <summary>Gemeinsame Rechnung für die Ringe auf der Bühne, in den Platz-Karten und in der Sequenz-Vorschau.</summary>
internal static class PlaygroundRingSteps
{
    /// <summary>Schritte eines Loops: der Loop wird gleichmäßig auf <paramref name="stepCount"/> Perlen verteilt.</summary>
    public static PlaygroundRingStep[] Of(PlaygroundSlotDefinition slot, int stepCount)
    {
        PlaygroundRingStep[] steps = new PlaygroundRingStep[Math.Max(1, stepCount)];
        double length = Math.Max(0.25, slot.LengthBeats);
        int lowest = int.MaxValue;
        int highest = int.MinValue;
        foreach (NoteDefinition note in slot.Notes)
        {
            lowest = Math.Min(lowest, note.NoteNumber);
            highest = Math.Max(highest, note.NoteNumber);
        }

        double span = Math.Max(1, highest - lowest);
        foreach (NoteDefinition note in slot.Notes)
        {
            int step = (int)Math.Floor(note.StartBeat / length * steps.Length);
            if ((uint)step >= (uint)steps.Length)
            {
                continue;
            }

            PlaygroundRingStep previous = steps[step];
            double pitch = (note.NoteNumber - lowest) / span;
            steps[step] = new PlaygroundRingStep(true, Math.Max(previous.Velocity, note.Velocity), previous.IsOn ? Math.Max(previous.Pitch, pitch) : pitch);
        }

        return steps;
    }

    /// <summary>Perlen für einen Loop in der Vorschau: 16 je Takt, höchstens 32.</summary>
    public static int PreviewStepCount(PlaygroundSlotDefinition slot) => Math.Clamp(slot.Bars * 16, 16, 32);
}

/// <summary>
/// Ein Loop als Ring (wie auf der Bühne): jede Perle ist ein Schritt, belegte Perlen leuchten in der Farbe des
/// Klangkörpers, der weiße Punkt läuft im Takt herum, ein wartender Loop zeigt den Countdown als Bogen. In der Vorschau
/// des Sequenz-Editors liegen höhere Töne weiter außen, größere Perlen sind kräftiger, und in der Mitte sitzt der Kern.
/// </summary>
public sealed class PlaygroundRingView : FrameworkElement
{
    /// <summary>Der Platz.</summary>
    public static readonly DependencyProperty SlotProperty = DependencyProperty.Register(
        nameof(Slot), typeof(PlaygroundSlotViewModel), typeof(PlaygroundRingView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, onSlotChanged));

    /// <summary>Vorschau-Darstellung (Tonhöhe nach außen, Kern in der Mitte).</summary>
    public static readonly DependencyProperty IsPreviewProperty = DependencyProperty.Register(
        nameof(IsPreview), typeof(bool), typeof(PlaygroundRingView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Leere Perlen.</summary>
    public static readonly DependencyProperty DotBrushProperty = DependencyProperty.Register(
        nameof(DotBrush), typeof(Brush), typeof(PlaygroundRingView), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Laufender Punkt.</summary>
    public static readonly DependencyProperty PlayheadBrushProperty = DependencyProperty.Register(
        nameof(PlayheadBrush), typeof(Brush), typeof(PlaygroundRingView), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Countdown eines wartenden Loops.</summary>
    public static readonly DependencyProperty CountdownBrushProperty = DependencyProperty.Register(
        nameof(CountdownBrush), typeof(Brush), typeof(PlaygroundRingView), new FrameworkPropertyMetadata(Brushes.LightBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isRenderingHooked;
    private bool _wasMoving;

    /// <summary>Erzeugt den Ring.</summary>
    public PlaygroundRingView()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => updateRenderingHook();
        Unloaded += (_, _) => unhookRendering();
        IsVisibleChanged += (_, _) => updateRenderingHook();
    }

    /// <summary>Der Platz.</summary>
    public PlaygroundSlotViewModel? Slot
    {
        get => (PlaygroundSlotViewModel?)GetValue(SlotProperty);
        set => SetValue(SlotProperty, value);
    }

    /// <summary>Vorschau-Darstellung.</summary>
    public bool IsPreview
    {
        get => (bool)GetValue(IsPreviewProperty);
        set => SetValue(IsPreviewProperty, value);
    }

    /// <summary>Leere Perlen.</summary>
    public Brush DotBrush
    {
        get => (Brush)GetValue(DotBrushProperty);
        set => SetValue(DotBrushProperty, value);
    }

    /// <summary>Laufender Punkt.</summary>
    public Brush PlayheadBrush
    {
        get => (Brush)GetValue(PlayheadBrushProperty);
        set => SetValue(PlayheadBrushProperty, value);
    }

    /// <summary>Countdown eines wartenden Loops.</summary>
    public Brush CountdownBrush
    {
        get => (Brush)GetValue(CountdownBrushProperty);
        set => SetValue(CountdownBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Slot is not { } slot)
        {
            return;
        }

        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 4)
        {
            return;
        }

        Point center = new(ActualWidth / 2, ActualHeight / 2);
        Brush color = TryFindResource(slot.Body.ColorResourceKey) as Brush ?? CountdownBrush;
        double ringRadius = size * 0.375;
        Pen track = new(color, 1.5);
        drawingContext.PushOpacity(IsPreview ? 0.4 : 0.35);
        drawingContext.DrawEllipse(null, track, center, ringRadius, ringRadius);
        drawingContext.Pop();

        if (slot.HasLoop)
        {
            int stepCount = IsPreview ? PlaygroundRingSteps.PreviewStepCount(slot.Definition) : 16;
            PlaygroundRingStep[] steps = PlaygroundRingSteps.Of(slot.Definition, stepCount);
            for (int step = 0; step < steps.Length; step++)
            {
                double angle = (step / (double)steps.Length * 2 * Math.PI) - (Math.PI / 2);
                PlaygroundRingStep info = steps[step];
                double radius = IsPreview && info.IsOn ? size * (0.3125 + (0.15 * info.Pitch)) : ringRadius;
                Point dot = new(center.X + (Math.Cos(angle) * radius), center.Y + (Math.Sin(angle) * radius));
                if (info.IsOn)
                {
                    double dotRadius = IsPreview ? size * (0.0156 + (0.0156 * info.Velocity)) : size * 0.05;
                    drawingContext.DrawEllipse(color, null, dot, dotRadius, dotRadius);
                }
                else
                {
                    drawingContext.DrawEllipse(DotBrush, null, dot, size * (IsPreview ? 0.0075 : 0.019), size * (IsPreview ? 0.0075 : 0.019));
                }
            }
        }

        if (IsPreview)
        {
            drawingContext.DrawEllipse(color, null, center, size * 0.1375, size * 0.1375);
        }

        if (slot.IsPlaying)
        {
            double angle = (slot.Phase * 2 * Math.PI) - (Math.PI / 2);
            Point playhead = new(center.X + (Math.Cos(angle) * ringRadius), center.Y + (Math.Sin(angle) * ringRadius));
            drawingContext.DrawEllipse(PlayheadBrush, null, playhead, size * 0.044, size * 0.044);
        }

        if (slot.IsQueued)
        {
            drawArc(drawingContext, center, size * 0.225, slot.Countdown, new Pen(CountdownBrush, 3));
        }
    }

    /// <summary>Zeichnet einen Bogen von oben im Uhrzeigersinn (Anteil 0 … 1).</summary>
    internal static void drawArc(DrawingContext drawingContext, Point center, double radius, double fraction, Pen pen)
    {
        fraction = Math.Clamp(fraction, 0.0, 0.999);
        if (fraction <= 0.001)
        {
            return;
        }

        double angle = (fraction * 2 * Math.PI) - (Math.PI / 2);
        Point start = new(center.X, center.Y - radius);
        Point end = new(center.X + (Math.Cos(angle) * radius), center.Y + (Math.Sin(angle) * radius));
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(start, false, false);
            context.ArcTo(end, new Size(radius, radius), 0, fraction > 0.5, SweepDirection.Clockwise, true, false);
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private static void onSlotChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        PlaygroundRingView view = (PlaygroundRingView)dependencyObject;
        if (eventArguments.OldValue is PlaygroundSlotViewModel oldSlot)
        {
            oldSlot.PropertyChanged -= view.onSlotPropertyChanged;
        }

        if (eventArguments.NewValue is PlaygroundSlotViewModel newSlot)
        {
            newSlot.PropertyChanged += view.onSlotPropertyChanged;
        }
    }

    private void onSlotPropertyChanged(object? sender, PropertyChangedEventArgs eventArguments) => InvalidateVisual();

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

    // Nur neu zeichnen, solange sich etwas bewegt (laufender Punkt, Countdown) – und einmal danach.
    private void onRendering(object? sender, EventArgs eventArguments)
    {
        bool isMoving = Slot is { } slot && (slot.IsPlaying || slot.IsQueued);
        if (isMoving || _wasMoving)
        {
            InvalidateVisual();
        }

        _wasMoving = isMoving;
    }
}
