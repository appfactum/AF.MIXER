using System.Windows;

namespace AF.Mixer.App.Services;

/// <summary>
/// Für Schieberegler, deren Wert die Oberfläche selbst verändert (Größe der Oberfläche, Schriftgröße): Der Wert wird
/// erst übernommen, wenn die Maus losgelassen wird. Würde er schon beim Ziehen gelten, verschöbe sich der Regler unter
/// der Maus und liefe davon. Klicks auf die Bahn und Tasten übernehmen sofort.
/// Die Bindung von <see cref="RangeBase.Value"/> muss dafür <c>UpdateSourceTrigger=Explicit</c> haben.
/// </summary>
public static class SliderCommit
{
    /// <summary>Schaltet das Übernehmen beim Loslassen ein.</summary>
    public static readonly AttachedProperty<bool> OnReleaseProperty = DependencyProperty.RegisterAttached<bool>(
        "OnRelease", typeof(SliderCommit), new PropertyMetadata(false, OnOnReleaseChanged));

    private static readonly AttachedProperty<bool> IsDraggingProperty = DependencyProperty.RegisterAttached<bool>(
        "IsDragging", typeof(SliderCommit), new PropertyMetadata(false));

    /// <summary>Liest <see cref="OnReleaseProperty"/>.</summary>
    public static bool GetOnRelease(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(OnReleaseProperty);
    }

    /// <summary>Setzt <see cref="OnReleaseProperty"/>.</summary>
    public static void SetOnRelease(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(OnReleaseProperty, value);
    }

    private static void OnOnReleaseChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        if (owner is not Slider slider)
        {
            return;
        }

        slider.RemoveHandler(Thumb.DragStartedEvent, OnDragStarted);
        slider.RemoveHandler(Thumb.DragCompletedEvent, OnDragCompleted);
        slider.ValueChanged -= OnValueChanged;
        if (e.NewValue is true)
        {
            slider.AddHandler(Thumb.DragStartedEvent, OnDragStarted);
            slider.AddHandler(Thumb.DragCompletedEvent, OnDragCompleted);
            slider.ValueChanged += OnValueChanged;
        }
    }

    private static void OnDragStarted(object? sender, DragStartedEventArgs e) => ((Slider)sender!).SetValue(IsDraggingProperty, true);

    private static void OnDragCompleted(object? sender, DragCompletedEventArgs e)
    {
        Slider slider = (Slider)sender!;
        slider.SetValue(IsDraggingProperty, false);
        Commit(slider);
    }

    private static void OnValueChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        Slider slider = (Slider)sender!;
        if (!(bool)slider.GetValue(IsDraggingProperty))
        {
            Commit(slider);
        }
    }

    private static void Commit(Slider slider) => slider.GetBindingExpression(RangeBase.ValueProperty)?.UpdateSource();
}
