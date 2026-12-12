using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schmaler Fortschrittsbalken einer Platz-Karte: zeigt, wo die laufende Schleife gerade ist (zeichnet nur, solange sie
/// läuft und sichtbar ist).
/// </summary>
public sealed class PlaygroundSlotProgress : FrameworkElement
{
    /// <summary>Der Platz.</summary>
    public static readonly DependencyProperty SlotProperty = DependencyProperty.Register(
        nameof(Slot), typeof(PlaygroundSlotViewModel), typeof(PlaygroundSlotProgress),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Balkens.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(PlaygroundSlotProgress),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Spur des Balkens.</summary>
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(PlaygroundSlotProgress),
        new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isRenderingHooked;
    private bool _wasPlaying;

    /// <summary>Erzeugt den Balken.</summary>
    public PlaygroundSlotProgress()
    {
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

    /// <summary>Farbe des Balkens.</summary>
    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Spur des Balkens.</summary>
    public Brush Track
    {
        get => (Brush)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRoundedRectangle(Track, null, new Rect(0, 0, width, height), height / 2, height / 2);
        if (Slot is { IsPlaying: true } slot)
        {
            drawingContext.DrawRoundedRectangle(Fill, null, new Rect(0, 0, Math.Clamp(slot.Phase, 0.0, 1.0) * width, height), height / 2, height / 2);
        }
    }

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

    private void onRendering(object? sender, EventArgs eventArguments)
    {
        // Auch ein letztes Mal nach dem Stopp, damit der Balken leer wird.
        bool isPlaying = Slot is { IsPlaying: true };
        if (isPlaying || _wasPlaying)
        {
            InvalidateVisual();
        }

        _wasPlaying = isPlaying;
    }
}
