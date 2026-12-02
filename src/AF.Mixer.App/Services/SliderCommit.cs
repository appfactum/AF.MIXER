using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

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
    public static readonly DependencyProperty OnReleaseProperty = DependencyProperty.RegisterAttached(
        "OnRelease", typeof(bool), typeof(SliderCommit), new PropertyMetadata(false, OnOnReleaseChanged));

    private static readonly DependencyProperty IsDraggingProperty = DependencyProperty.RegisterAttached(
        "IsDragging", typeof(bool), typeof(SliderCommit), new PropertyMetadata(false));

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

        slider.RemoveHandler(Thumb.DragStartedEvent, (DragStartedEventHandler)OnDragStarted);
        slider.RemoveHandler(Thumb.DragCompletedEvent, (DragCompletedEventHandler)OnDragCompleted);
        slider.ValueChanged -= OnValueChanged;
        if (e.NewValue is true)
        {
            slider.AddHandler(Thumb.DragStartedEvent, (DragStartedEventHandler)OnDragStarted);
            slider.AddHandler(Thumb.DragCompletedEvent, (DragCompletedEventHandler)OnDragCompleted);
            slider.ValueChanged += OnValueChanged;
        }
    }

    private static void OnDragStarted(object sender, DragStartedEventArgs e) => ((Slider)sender).SetValue(IsDraggingProperty, true);

    private static void OnDragCompleted(object sender, DragCompletedEventArgs e)
    {
        Slider slider = (Slider)sender;
        slider.SetValue(IsDraggingProperty, false);
        Commit(slider);
    }

    private static void OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        Slider slider = (Slider)sender;
        if (!(bool)slider.GetValue(IsDraggingProperty))
        {
            Commit(slider);
        }
    }

    private static void Commit(Slider slider) => BindingOperations.GetBindingExpression(slider, RangeBase.ValueProperty)?.UpdateSource();
}
