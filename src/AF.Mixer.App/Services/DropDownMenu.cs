using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace AF.Mixer.App.Services;

/// <summary>
/// Angehängte Eigenschaft: Ein Klick auf den Knopf öffnet sein Kontextmenü direkt darunter
/// (für „Klang ▾“ und „+ Spur“). So bleibt das Menü in XAML beschrieben und an das ViewModel gebunden.
/// </summary>
public static class DropDownMenu
{
    /// <summary>Kontextmenü bei Klick öffnen.</summary>
    public static readonly DependencyProperty OpensOnClickProperty = DependencyProperty.RegisterAttached(
        "OpensOnClick", typeof(bool), typeof(DropDownMenu), new PropertyMetadata(false, OnOpensOnClickChanged));

    /// <summary>Liest den Wert.</summary>
    public static bool GetOpensOnClick(DependencyObject element) => (bool)element.GetValue(OpensOnClickProperty);

    /// <summary>Setzt den Wert.</summary>
    public static void SetOpensOnClick(DependencyObject element, bool value) => element.SetValue(OpensOnClickProperty, value);

    private static void OnOpensOnClickChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        if (dependencyObject is not ButtonBase button)
        {
            return;
        }

        button.Click -= OpenContextMenu;
        if (changeArguments.NewValue is true)
        {
            button.Click += OpenContextMenu;
        }
    }

    private static void OpenContextMenu(object sender, RoutedEventArgs routedEventArguments)
    {
        if (sender is ButtonBase { ContextMenu: { } contextMenu } button)
        {
            contextMenu.PlacementTarget = button;
            contextMenu.Placement = PlacementMode.Bottom;
            contextMenu.DataContext = button.DataContext;
            // Inhalt beim Öffnen neu lesen (z. B. Ausgabegeräte, die inzwischen angesteckt wurden).
            contextMenu.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.UpdateTarget();
            contextMenu.IsOpen = true;
        }
    }
}
