using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace AF.Mixer.App.Services;

/// <summary>
/// Gibt einem Element die Tastatur, sobald es sichtbar wird (z. B. das Suchfeld einer aufklappenden Liste), damit man
/// sofort tippen oder mit ↑ ↓ blättern kann.
/// </summary>
public static class FocusWhenShown
{
    /// <summary>Beim Sichtbarwerden fokussieren.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(FocusWhenShown), new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>Liest <see cref="IsEnabledProperty"/>.</summary>
    public static bool GetIsEnabled(DependencyObject element) => element is not null && (bool)element.GetValue(IsEnabledProperty);

    /// <summary>Setzt <see cref="IsEnabledProperty"/>.</summary>
    public static void SetIsEnabled(DependencyObject element, bool value) => element?.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (element is not UIElement target || eventArguments.NewValue is not true)
        {
            return;
        }

        target.IsVisibleChanged += (_, visible) =>
        {
            if (visible.NewValue is true)
            {
                target.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    target.Focus();
                    Keyboard.Focus(target);
                }));
            }
        };
    }
}
