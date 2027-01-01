using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace AF.Mixer.Wpf;

/// <summary>Unsichtbar, aber mit Platz (in WPF: <c>Visibility.Hidden</c>); Avalonia kennt nur sichtbar und unsichtbar.</summary>
public static class HiddenState
{
    /// <summary>True: nicht zu sehen und nicht mit der Maus zu treffen.</summary>
    public static readonly AttachedProperty<bool> IsHiddenProperty = AvaloniaProperty.RegisterAttached<Visual, bool>("IsHidden", typeof(HiddenState));

    static HiddenState()
    {
        IsHiddenProperty.Changed.AddClassHandler<Visual>((visual, change) =>
        {
            bool isHidden = change.GetNewValue<bool>();
            visual.SetValue(Visual.OpacityMaskProperty, isHidden ? Brushes.Transparent : null);
            if (visual is InputElement inputElement)
            {
                inputElement.SetValue(InputElement.IsHitTestVisibleProperty, !isHidden);
            }
        });
    }

    /// <summary>Liest <see cref="IsHiddenProperty"/>.</summary>
    public static bool GetIsHidden(Visual element) => element.GetValue(IsHiddenProperty);

    /// <summary>Setzt <see cref="IsHiddenProperty"/>.</summary>
    public static void SetIsHidden(Visual element, bool value) => element.SetValue(IsHiddenProperty, value);
}

/// <summary>Name für Zeilen und Spalten eines Rasters; Avalonia erlaubt dort kein <c>x:Name</c>.</summary>
public static class PartName
{
    /// <summary>Name.</summary>
    public static readonly AttachedProperty<string?> IsProperty = AvaloniaProperty.RegisterAttached<DefinitionBase, string?>("Is", typeof(PartName));

    /// <summary>Liest <see cref="IsProperty"/>.</summary>
    public static string? GetIs(DefinitionBase element) => element.GetValue(IsProperty);

    /// <summary>Setzt <see cref="IsProperty"/>.</summary>
    public static void SetIs(DefinitionBase element, string? value) => element.SetValue(IsProperty, value);

    /// <summary>Sucht eine Zeile oder Spalte unter einem Element.</summary>
    internal static DefinitionBase? Find(StyledElement root, string name)
    {
        foreach (ILogical logical in root.GetSelfAndLogicalDescendants())
        {
            if (logical is not Grid grid)
            {
                continue;
            }

            foreach (RowDefinition row in grid.RowDefinitions)
            {
                if (GetIs(row) == name)
                {
                    return row;
                }
            }

            foreach (ColumnDefinition column in grid.ColumnDefinitions)
            {
                if (GetIs(column) == name)
                {
                    return column;
                }
            }
        }

        return null;
    }
}
