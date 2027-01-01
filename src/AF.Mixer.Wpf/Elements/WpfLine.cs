using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace AF.Mixer.Wpf;

/// <summary>Linie mit vier einzeln bindbaren Zahlen wie in WPF (Avalonia hat dafür zwei Punkte).</summary>
public sealed class WpfLine : Shape
{
    /// <summary>Anfang, waagerecht.</summary>
    public static readonly StyledProperty<double> X1Property = AvaloniaProperty.Register<WpfLine, double>(nameof(X1));

    /// <summary>Anfang, senkrecht.</summary>
    public static readonly StyledProperty<double> Y1Property = AvaloniaProperty.Register<WpfLine, double>(nameof(Y1));

    /// <summary>Ende, waagerecht.</summary>
    public static readonly StyledProperty<double> X2Property = AvaloniaProperty.Register<WpfLine, double>(nameof(X2));

    /// <summary>Ende, senkrecht.</summary>
    public static readonly StyledProperty<double> Y2Property = AvaloniaProperty.Register<WpfLine, double>(nameof(Y2));

    static WpfLine() => AffectsGeometry<WpfLine>(X1Property, Y1Property, X2Property, Y2Property);

    /// <summary>Anfang, waagerecht.</summary>
    public double X1
    {
        get => GetValue(X1Property);
        set => SetValue(X1Property, value);
    }

    /// <summary>Anfang, senkrecht.</summary>
    public double Y1
    {
        get => GetValue(Y1Property);
        set => SetValue(Y1Property, value);
    }

    /// <summary>Ende, waagerecht.</summary>
    public double X2
    {
        get => GetValue(X2Property);
        set => SetValue(X2Property, value);
    }

    /// <summary>Ende, senkrecht.</summary>
    public double Y2
    {
        get => GetValue(Y2Property);
        set => SetValue(Y2Property, value);
    }

    /// <inheritdoc />
    protected override Geometry CreateDefiningGeometry() => new LineGeometry(new Point(X1, Y1), new Point(X2, Y2));
}
