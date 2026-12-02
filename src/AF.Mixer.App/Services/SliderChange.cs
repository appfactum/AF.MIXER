using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace AF.Mixer.App.Services;

/// <summary>
/// Meldet Beginn und Ende einer Schieberegler-Bewegung an Befehle des ViewModels – damit eine ganze Bewegung ein einziger
/// Rückgängig-Schritt wird (Klicks und Tasten bleiben eigene Schritte).
/// </summary>
public static class SliderChange
{
    /// <summary>Befehl beim Greifen des Reglers.</summary>
    public static readonly DependencyProperty BeginCommandProperty = DependencyProperty.RegisterAttached(
        "BeginCommand", typeof(ICommand), typeof(SliderChange), new PropertyMetadata(null, OnCommandChanged));

    /// <summary>Befehl beim Loslassen des Reglers.</summary>
    public static readonly DependencyProperty EndCommandProperty = DependencyProperty.RegisterAttached(
        "EndCommand", typeof(ICommand), typeof(SliderChange), new PropertyMetadata(null, OnCommandChanged));

    private static readonly DependencyProperty IsAttachedProperty = DependencyProperty.RegisterAttached(
        "IsAttached", typeof(bool), typeof(SliderChange), new PropertyMetadata(false));

    /// <summary>Liest den Beginn-Befehl.</summary>
    public static ICommand? GetBeginCommand(DependencyObject element) => (ICommand?)element?.GetValue(BeginCommandProperty);

    /// <summary>Setzt den Beginn-Befehl.</summary>
    public static void SetBeginCommand(DependencyObject element, ICommand? value) => element?.SetValue(BeginCommandProperty, value);

    /// <summary>Liest den Ende-Befehl.</summary>
    public static ICommand? GetEndCommand(DependencyObject element) => (ICommand?)element?.GetValue(EndCommandProperty);

    /// <summary>Setzt den Ende-Befehl.</summary>
    public static void SetEndCommand(DependencyObject element, ICommand? value) => element?.SetValue(EndCommandProperty, value);

    private static void OnCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (element is not Slider slider || (bool)slider.GetValue(IsAttachedProperty))
        {
            return;
        }

        slider.SetValue(IsAttachedProperty, true);
        slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => Execute(GetBeginCommand(slider))));
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => Execute(GetEndCommand(slider))));
    }

    private static void Execute(ICommand? command)
    {
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }
}
