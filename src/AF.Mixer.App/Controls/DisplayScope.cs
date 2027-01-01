using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Kennzeichnet ein Element als Display (Transport-Anzeige, Effekt- und Instrumentenbilder, Analyse): Es und seine
/// Kinder sehen die Farben der Displays statt der des Themas. Im dunklen Design ist das Themes/Display.xaml (dunkel
/// mit Schrift in der Akzentfarbe), im hellen Themes/Display.Light.xaml („Papier“: cremeweiß mit dunkler Schrift).
/// Die Farbschlüssel sind dieselben, die Elemente selbst müssen dafür nichts wissen.
/// </summary>
public static class DisplayScope
{
    private static readonly Uri DarkPaletteUri = new("avares://AF.Mixer/Themes/Display.axaml", UriKind.Absolute);
    private static readonly Uri LightPaletteUri = new("avares://AF.Mixer/Themes/Display.Light.axaml", UriKind.Absolute);
    private static ResourceDictionary? _palette;
    private static ResourceDictionary? _darkColors;
    private static ResourceDictionary? _lightColors;

    static DisplayScope()
    {
        // Menüs und Tooltips, die sich aus einem Display öffnen, gehören nicht zum Display: Sie bekommen die Farben des Themas.
        Avalonia.Controls.MenuBase.IsOpenProperty.Changed.AddClassHandler<ContextMenu>((menu, change) =>
        {
            if (change.NewValue is true)
            {
                OnPopupOpened(menu);
            }
        });
    }

    /// <summary>True: Das Element ist ein Display.</summary>
    public static readonly AttachedProperty<bool> IsScreenProperty = DependencyProperty.RegisterAttached<bool>(
        "IsScreen", typeof(DisplayScope), new PropertyMetadata(false, OnIsScreenChanged));

    /// <summary>
    /// Die gemeinsame Farbtafel aller Displays: ein Rahmen, in dem die dunkle oder die helle Farbdatei liegt
    /// (<see cref="UseLightColors"/>). Einträge direkt im Rahmen gehen vor – dort trägt der ThemeService die gewählte
    /// Akzentfarbe ein.
    /// </summary>
    public static ResourceDictionary Palette
    {
        get
        {
            if (_palette is null)
            {
                _palette = new ResourceDictionary();
                _palette.MergedDictionaries.Add(_darkColors ??= new SourcedDictionary { Source = DarkPaletteUri });
            }

            return _palette;
        }
    }

    /// <summary>True, solange die Displays hell („Papier“) dargestellt werden.</summary>
    public static bool IsLight { get; private set; }

    /// <summary>Schaltet alle Displays auf die helle oder die dunkle Farbdatei (folgt dem Farbschema).</summary>
    /// <param name="isLight">True: hell („Papier“).</param>
    public static void UseLightColors(bool isLight)
    {
        ResourceDictionary palette = Palette;
        ResourceDictionary wanted = isLight
            ? _lightColors ??= new SourcedDictionary { Source = LightPaletteUri }
            : _darkColors ??= new SourcedDictionary { Source = DarkPaletteUri };
        IsLight = isLight;
        if (palette.MergedDictionaries.Count == 1 && ReferenceEquals(palette.MergedDictionaries[0], wanted))
        {
            return;
        }

        // Erst die neue Datei dazu, dann die alte weg: so fehlt zu keinem Zeitpunkt ein Schlüssel.
        palette.MergedDictionaries.Add(wanted);
        while (palette.MergedDictionaries.Count > 1)
        {
            palette.MergedDictionaries.RemoveAt(0);
        }

        SharedResources.NotifyChanged(palette);
    }

    /// <summary>Liest <see cref="IsScreenProperty"/>.</summary>
    public static bool GetIsScreen(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsScreenProperty);
    }

    /// <summary>Setzt <see cref="IsScreenProperty"/>.</summary>
    public static void SetIsScreen(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsScreenProperty, value);
    }

    /// <summary>Macht ein selbst gezeichnetes Element zum Display (Aufruf im Konstruktor).</summary>
    public static void Apply(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        SetIsScreen(element, true);
    }

    /// <summary>True, wenn das Element in einem Display liegt (oder selbst eines ist).</summary>
    public static bool IsInsideScreen(DependencyObject? element)
    {
        for (DependencyObject? current = element; current is not null; current = Parent(current))
        {
            if (GetIsScreen(current))
            {
                return true;
            }
        }

        return false;
    }

    private static DependencyObject? Parent(DependencyObject element)
        => LogicalTreeHelper.GetParent(element) ?? (element is Visual ? VisualTreeHelper.GetParent(element) : null);

    private static void OnPopupOpened(ContextMenu popup)
    {
        UIElement? target = popup.PlacementTarget ?? popup.Parent as UIElement;
        Avalonia.Controls.IResourceProvider? theme = ThemeColors();
        for (int index = popup.Resources.MergedDictionaries.Count - 1; index >= 0; index--)
        {
            // Farbtafeln früherer Öffnungen entfernen (das Thema kann inzwischen gewechselt haben).
            if (IsThemeColors(popup.Resources.MergedDictionaries[index]))
            {
                popup.Resources.MergedDictionaries.RemoveAt(index);
            }
        }

        if (theme is not null && IsInsideScreen(target))
        {
            popup.Resources.MergedDictionaries.Add(new SharedResources(theme));
        }
    }

    private static Avalonia.Controls.IResourceProvider? ThemeColors()
    {
        foreach (Avalonia.Controls.IResourceProvider dictionary in Application.Current!.Resources.MergedDictionaries)
        {
            if (IsThemeColors(dictionary))
            {
                return dictionary;
            }
        }

        return null;
    }

    private static bool IsThemeColors(Avalonia.Controls.IResourceProvider dictionary)
    {
        string? source = ((dictionary as SharedResources)?.Source as SourcedDictionary ?? dictionary as SourcedDictionary)?.Source?.OriginalString;
        return source is not null && source[(source.LastIndexOf('/') + 1)..].StartsWith("Colors.", StringComparison.OrdinalIgnoreCase);
    }

    private static void OnIsScreenChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (dependencyObject is not FrameworkElement element || Avalonia.Controls.Design.IsDesignMode)
        {
            return;
        }

        if (eventArguments.NewValue is true)
        {
            if (viewOn(element, Palette) is null)
            {
                element.Resources.MergedDictionaries.Add(new SharedResources(Palette));
            }
        }
        else
        {
            if (viewOn(element, Palette) is { } view)
            {
                element.Resources.MergedDictionaries.Remove(view);
            }
        }
    }

    private static SharedResources? viewOn(FrameworkElement element, Avalonia.Controls.IResourceProvider source)
        => element.Resources.MergedDictionaries.OfType<SharedResources>().FirstOrDefault(view => ReferenceEquals(view.Source, source));
}
