using System.Windows;
using System.Windows.Media;
using AF.Mixer.Model;

namespace AF.Mixer.App.Controls;

/// <summary>Zeigt die Form eines LFO (zwei Perioden) als Linie.</summary>
public sealed class ModulatorShapeView : FrameworkElement
{
    /// <summary>Form.</summary>
    public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(
        nameof(Shape), typeof(ModulatorShape), typeof(ModulatorShapeView),
        new FrameworkPropertyMetadata(ModulatorShape.Sine, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linienfarbe.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ModulatorShapeView),
        new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Form.</summary>
    public ModulatorShape Shape
    {
        get => (ModulatorShape)GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>Linienfarbe.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 2 || height < 2)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            int stepCount = (int)Math.Max(8, width / 2);
            for (int step = 0; step <= stepCount; step++)
            {
                double phase = 2.0 * step / stepCount;
                double fraction = phase - Math.Floor(phase);
                double value = Shape switch
                {
                    ModulatorShape.Triangle => 1.0 - (4.0 * Math.Abs(fraction - 0.5)),
                    ModulatorShape.Saw => (2.0 * fraction) - 1.0,
                    ModulatorShape.Square => fraction < 0.5 ? 1.0 : -1.0,
                    ModulatorShape.Random => (((int)Math.Floor(phase * 4) * 7919 % 13) / 6.0) - 1.0,
                    _ => Math.Sin(2.0 * Math.PI * fraction),
                };
                Point point = new(width * step / stepCount, (height / 2) - (value * (height / 2 - 3)));
                if (step == 0)
                {
                    context.BeginFigure(point, isFilled: false, isClosed: false);
                }
                else
                {
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        geometry.Freeze();
        Pen pen = new(Stroke, 2);
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }
}
