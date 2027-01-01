using System.Windows;
using System.Windows.Controls;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Hülle, deren Höhe immer ein Vielfaches des Rasters der Instrument-Fenster ist. Für Zeilen ohne eigenen Kasten (Kopf mit
/// den Reitern, Umschalter): So beginnen die Kästen darunter genau auf einer Rasterlinie.
/// </summary>
public sealed class GridHeight : Decorator
{
    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        Size size = base.MeasureOverride(constraint);
        return new Size(size.Width, EditorLayoutViewModel.SnapUp(size.Height));
    }
}
