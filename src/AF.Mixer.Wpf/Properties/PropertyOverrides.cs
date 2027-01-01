using Avalonia;
using Avalonia.Data;

namespace AF.Mixer.Wpf;

/// <summary>
/// Überdeckt Eigenschaften eines Elements vorübergehend. Werte und Bindungen darunter bleiben bestehen und gelten nach
/// <see cref="Clear"/> wieder; in WPF musste man sie dafür einzeln merken.
/// </summary>
public sealed class PropertyOverrides(AvaloniaObject element)
{
    private readonly Dictionary<AvaloniaProperty, IDisposable> _values = [];

    /// <summary>Überdeckt eine Eigenschaft; ein gleicher Wert ändert nichts.</summary>
    public void Set<TValue>(StyledProperty<TValue> property, TValue value)
    {
        bool isOverridden = _values.TryGetValue(property, out IDisposable? previous);
        if (isOverridden && EqualityComparer<TValue>.Default.Equals(element.GetValue(property), value))
        {
            return;
        }

        if (element.SetValue(property, value, BindingPriority.Animation) is { } handle)
        {
            _values[property] = handle;
        }

        previous?.Dispose();
    }

    /// <summary>Gibt alle Eigenschaften wieder frei.</summary>
    public void Clear()
    {
        foreach (IDisposable value in _values.Values)
        {
            value.Dispose();
        }

        _values.Clear();
    }
}
