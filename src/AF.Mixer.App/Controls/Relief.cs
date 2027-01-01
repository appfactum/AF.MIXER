using System.Windows;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Angehängte Eigenschaft für den 3D-Stil „Feine Kappe“: Stile setzen <see cref="ReliefKind"/>,
/// die Vorlage von Button.Base zeigt danach Verlauf und Lichtkante oder lässt sie weg; gedrückt sinkt ein erhabener Knopf ein.
/// So bekommen nur Bedienelemente mit eigener Fläche ein Relief, Text- und Symbolknöpfe bleiben flach.
/// </summary>
public static class Relief
{
    /// <summary>Art des Reliefs; Standard: flach.</summary>
    public static readonly AttachedProperty<ReliefKind> KindProperty = DependencyProperty.RegisterAttached<ReliefKind>(
        "Kind", typeof(Relief), new FrameworkPropertyMetadata(ReliefKind.None));

    /// <summary>Liest den Wert.</summary>
    public static ReliefKind GetKind(DependencyObject element) => (ReliefKind)element.GetValue(KindProperty);

    /// <summary>Setzt den Wert.</summary>
    public static void SetKind(DependencyObject element, ReliefKind value) => element.SetValue(KindProperty, value);
}
