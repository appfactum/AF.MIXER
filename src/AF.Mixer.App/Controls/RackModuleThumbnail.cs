using System.Windows;
using System.Windows.Media;
using AF.Mixer.Dsp.Instruments.Rack;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Miniatur eines Moduls für den Modul-Browser: Feld in der Breite des Moduls (HP), mit Titelstrich, LCD, Reglern,
/// Tasten, Buchsen und Ausgangsfeld an ihren Plätzen – in den Farben des Racks, nur verkleinert. Die Höhe gibt der
/// Aufrufer vor, die Breite folgt daraus.
/// </summary>
public sealed class RackModuleThumbnail : FrameworkElement
{
    /// <summary>Der Modultyp.</summary>
    public static readonly DependencyProperty DescriptorProperty = DependencyProperty.Register(
        nameof(Descriptor), typeof(RackModuleDescriptor), typeof(RackModuleThumbnail),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush JackBrush = frozen("#b7bec9");
    private static readonly Brush JackHoleBrush = frozen("#07080a");

    /// <summary>Der Modultyp.</summary>
    public RackModuleDescriptor? Descriptor
    {
        get => (RackModuleDescriptor?)GetValue(DescriptorProperty);
        set => SetValue(DescriptorProperty, value);
    }

    // Maßstab: Höhe der Miniatur zur Höhe der Frontplatte im Entwurf.
    private double PanelScale => (double.IsNaN(Height) || Height <= 0.0 ? 56.0 : Height) / RackModuleCatalog.PanelHeight;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double height = double.IsNaN(Height) || Height <= 0.0 ? 56.0 : Height;
        int widthHp = Descriptor?.WidthHp ?? RackModuleCatalog.BlankWidthHp;
        return new Size(Math.Max(6.0, ((widthHp * RackModuleCatalog.PixelsPerHp) - 2.0) * PanelScale), height);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        RackModuleDescriptor? descriptor = Descriptor;
        if (descriptor is null)
        {
            return;
        }

        double scale = PanelScale;
        Rect panel = new(0.5, 0.5, RenderSize.Width - 1.0, RenderSize.Height - 1.0);
        Brush border = brush("Brush.Border");
        Brush accent = brush("Brush.Accent");
        Brush display = displayBrush("Color.Surface.Lane", "#14110d");
        Brush ink = displayBrush("Color.Accent.Text", "#f5a524");
        drawingContext.DrawRoundedRectangle(brush("Brush.Surface.Panel"), new Pen(border, 1.0), panel, 2.5, 2.5);

        // Titelstrich statt Schrift (zu klein zum Lesen).
        double titleWidth = Math.Min(panel.Width * 0.6, 26.0);
        drawingContext.DrawRoundedRectangle(brush("Brush.Text.Secondary"), null, new Rect((RenderSize.Width - titleWidth) / 2.0, 13.0 * scale, titleWidth, Math.Max(1.5, 4.0 * scale)), 1, 1);

        if (descriptor.OutputZoneTop > 0.0 && descriptor.Outputs.Any(port => !port.IsHidden))
        {
            double left = 3.0 * scale + (descriptor.OutputZoneLeft * (panel.Width - (6.0 * scale)));
            double top = descriptor.OutputZoneTop * scale;
            drawingContext.DrawRoundedRectangle(display, null, new Rect(left, top, panel.Width - left - (3.0 * scale), RenderSize.Height - top - (9.0 * scale)), 1.5, 1.5);
        }

        if (descriptor.Display != RackDisplayKind.None)
        {
            Rect lcd = descriptor.Display == RackDisplayKind.Scope
                ? new Rect((RenderSize.Width / 2.0) - (56.0 * scale), 34.0 * scale, 112.0 * scale, 107.0 * scale)
                : new Rect(5.0 * scale, 28.0 * scale, panel.Width - (10.0 * scale), (descriptor.DisplayHeight > 0.0 ? descriptor.DisplayHeight : 41.0) * scale);
            drawingContext.DrawRoundedRectangle(display, null, lcd, 1.5, 1.5);
            StreamGeometry wave = new();
            using (StreamGeometryContext context = wave.Open())
            {
                context.BeginFigure(new Point(lcd.X + 2.0, lcd.Y + (lcd.Height * 0.5)), isFilled: false, isClosed: false);
                for (int step = 1; step <= 16; step++)
                {
                    double x = lcd.X + 2.0 + ((lcd.Width - 4.0) * step / 16.0);
                    context.LineTo(new Point(x, lcd.Y + (lcd.Height * (0.5 - (0.3 * Math.Sin(step / 16.0 * 2.0 * Math.PI))))), isStroked: true, isSmoothJoin: true);
                }
            }

            drawingContext.DrawGeometry(null, new Pen(ink, 1.0), wave);
        }

        double width = panel.Width;
        foreach (RackParameterDescriptor parameter in descriptor.Parameters)
        {
            Point center = new(parameter.X * width, parameter.Y * scale);
            switch (parameter.Control)
            {
                case RackControlKind.Knob or RackControlKind.SmallKnob:
                    double radius = (parameter.Control == RackControlKind.Knob ? 13.0 : 9.5) * scale;
                    drawingContext.DrawEllipse(brush("Brush.Surface.Raised"), new Pen(border, 0.8), center, radius, radius);
                    drawingContext.DrawEllipse(accent, null, new Point(center.X, center.Y - (radius * 0.55)), Math.Max(0.7, radius * 0.22), Math.Max(0.7, radius * 0.22));
                    break;
                case RackControlKind.Switch or RackControlKind.Choice:
                    double buttonWidth = (parameter.ButtonWidth > 0.0 ? parameter.ButtonWidth : 32.0) * scale;
                    drawingContext.DrawRoundedRectangle(brush("Brush.Surface.Raised"), new Pen(border, 0.8), new Rect(center.X - (buttonWidth / 2.0), center.Y - (6.0 * scale), buttonWidth, 12.0 * scale), 1, 1);
                    break;
                case RackControlKind.Segment:
                    // Tasten nebeneinander, die erste gewählt.
                    int segmentCount = Math.Max(1, parameter.Choices.Count);
                    double segmentWidth = (parameter.ButtonWidth > 0.0 ? parameter.ButtonWidth : 24.0) * scale;
                    for (int segment = 0; segment < segmentCount; segment++)
                    {
                        double segmentLeft = center.X - (segmentCount * segmentWidth / 2.0) + (segment * segmentWidth);
                        drawingContext.DrawRoundedRectangle(segment == 0 ? accent : brush("Brush.Surface.Raised"), new Pen(border, 0.8), new Rect(segmentLeft + (1.0 * scale), center.Y - (6.0 * scale), segmentWidth - (2.0 * scale), 12.0 * scale), 1, 1);
                    }

                    break;
                case RackControlKind.Step:
                    drawingContext.DrawRectangle(accent, null, new Rect(center.X - (5.0 * scale), center.Y - (5.0 * scale), 10.0 * scale, 10.0 * scale));
                    break;
            }
        }

        foreach (RackPortDescriptor port in descriptor.Inputs.Concat(descriptor.Outputs).Where(port => !port.IsHidden))
        {
            Point center = new(1.0 + (port.X * width), 1.0 + (port.Y * scale));
            double radius = Math.Max(1.2, 7.0 * scale);
            drawingContext.DrawEllipse(JackBrush, null, center, radius, radius);
            drawingContext.DrawEllipse(JackHoleBrush, null, center, radius * 0.45, radius * 0.45);
        }
    }

    // Pinsel aus dem Thema.
    private Brush brush(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

    // Farbe der Displays (wie die LCDs des Racks).
    private static Brush displayBrush(string colorKey, string fallback)
        => new SolidColorBrush(DisplayScope.Palette.Contains(colorKey) && DisplayScope.Palette[colorKey] is Color color ? color : (Color)ColorConverter.ConvertFromString(fallback));

    private static SolidColorBrush frozen(string color)
    {
        SolidColorBrush brush = new((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
