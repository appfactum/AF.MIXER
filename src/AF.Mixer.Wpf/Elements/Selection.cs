using System.Collections;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace AF.Mixer.Wpf;

/// <summary>
/// Auswahl in Listen beim Wechsel der Einträge wie in WPF. Avalonia hebt die Auswahl dabei kurz auf und meldet das an
/// die gebundene Eigenschaft (null oder −1), auch wenn der Eintrag in der neuen Liste wieder vorkommt; war die alte Liste
/// leer, bleibt die Auswahl ganz verloren. WPF meldet nur, was nach dem Wechsel wirklich gewählt ist.
/// </summary>
public static class Selection
{
    private static SelectingItemsControl? s_current;
    private static bool s_isInitialized;

    /// <summary>Umwandler für gebundene Auswahlen: hält Zwischenstände beim Wechsel der Liste zurück.</summary>
    public static IValueConverter Keep { get; } = new KeepConverter();

    /// <summary>Meldet die Behandlung für alle Auswahllisten an (einmal beim Programmstart).</summary>
    public static void Initialize()
    {
        if (s_isInitialized)
        {
            return;
        }

        s_isInitialized = true;
        // WPF rollt die Auswahl nicht von selbst ins Bild; in Avalonia verschöbe das auch die Seite um die Liste herum.
        SelectingItemsControl.AutoScrollToSelectedItemProperty.OverrideDefaultValue<ListBox>(false);
        // Die Prüfung des neuen Werts läuft vor dem Wechsel, das Ereignis danach.
        ItemsControl.ItemsSourceProperty.OverrideMetadata<SelectingItemsControl>(new StyledPropertyMetadata<IEnumerable?>(coerce: beginChange));
        ItemsControl.ItemsSourceProperty.Changed.AddClassHandler<SelectingItemsControl>((control, _) => endChange(control));
    }

    private static IEnumerable? beginChange(AvaloniaObject element, IEnumerable? items)
    {
        if (element is SelectingItemsControl control && !ReferenceEquals(control.ItemsSource, items))
        {
            s_current = control;
        }

        return items;
    }

    private static void endChange(SelectingItemsControl control)
    {
        if (control.SelectedIndex < 0 && control.ItemCount > 0)
        {
            refresh(control, SelectingItemsControl.SelectedIndexProperty);
            refresh(control, SelectingItemsControl.SelectedItemProperty);
            refresh(control, SelectingItemsControl.SelectedValueProperty);
        }

        s_current = null;
        if (control.SelectedIndex < 0 && control.ItemCount > 0
            && BindingOperations.GetBindingExpressionBase(control, SelectingItemsControl.SelectedItemProperty) is { } binding)
        {
            // Der gewählte Eintrag kommt nicht mehr vor: das ist das Ergebnis, das auch WPF meldet. Erst nach dem laufenden
            // Schritt, weil beim Wechsel des ganzen Datenkontexts die Auswahl gleich noch nachkommt.
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () =>
                {
                    if (control.SelectedIndex < 0 && control.ItemCount > 0)
                    {
                        binding.UpdateSource();
                    }
                },
                Avalonia.Threading.DispatcherPriority.Send);
        }
    }

    private static void refresh(SelectingItemsControl control, AvaloniaProperty property)
        => BindingOperations.GetBindingExpressionBase(control, property)?.UpdateTarget();

    private sealed class KeepConverter : IValueConverter
    {
        /// <inheritdoc />
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value;

        /// <inheritdoc />
        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => s_current is not null && value is null or -1 ? BindingOperations.DoNothing : value;
    }
}
