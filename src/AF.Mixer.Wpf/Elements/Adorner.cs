using Avalonia;
using Avalonia.Controls;
using AvaloniaAdornerLayer = Avalonia.Controls.Primitives.AdornerLayer;

namespace System.Windows.Documents;

/// <summary>Zeichnung über einem Element, ohne dass es sich ändert.</summary>
public abstract class Adorner : AF.Mixer.Wpf.WpfElement
{
    /// <summary>Erzeugt die Zeichnung für ein Element.</summary>
    protected Adorner(Control adornedElement) => AdornedElement = adornedElement;

    /// <summary>Element, über dem gezeichnet wird.</summary>
    public Control AdornedElement { get; }
}

/// <summary>Schicht über dem Inhalt eines Fensters.</summary>
public readonly record struct AdornerLayer(AvaloniaAdornerLayer Layer)
{
    /// <summary>Schicht, in der das Element liegt.</summary>
    public static AdornerLayer? GetAdornerLayer(Visual element)
        => AvaloniaAdornerLayer.GetAdornerLayer(element) is { } layer ? new AdornerLayer(layer) : null;

    /// <summary>Legt eine Zeichnung darüber.</summary>
    public void Add(Adorner adorner)
    {
        AvaloniaAdornerLayer.SetAdornedElement(adorner, adorner.AdornedElement);
        Layer.Children.Add(adorner);
    }

    /// <summary>Bringt die Zeichnungen wieder mit ihren Elementen zur Deckung.</summary>
    public void Update() => Layer.InvalidateArrange();

    /// <summary>Nimmt eine Zeichnung weg.</summary>
    public void Remove(Adorner adorner) => Layer.Children.Remove(adorner);
}
