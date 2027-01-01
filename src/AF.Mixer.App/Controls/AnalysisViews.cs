using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Devices;

namespace AF.Mixer.App.Controls;

/// <summary>Wellenform-Vorschau (Werte −1 … +1) der Instrument-Karte.</summary>
public sealed class WaveformView : WpfElement
{
    /// <summary>Werte.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> SamplesProperty = DependencyProperty.Register<WaveformView, IReadOnlyList<double>?>(
        nameof(Samples), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linienfarbe.</summary>
    public static readonly StyledProperty<Brush> StrokeProperty = DependencyProperty.Register<WaveformView, Brush>(
        nameof(Stroke), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Werte.</summary>
    public IReadOnlyList<double>? Samples
    {
        get => (IReadOnlyList<double>?)GetValue(SamplesProperty);
        set => SetValue(SamplesProperty, value);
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
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        Pen centerPen = new(TryFindResource("Brush.Lane.Line") as Brush ?? Brushes.Gray, 1);
        drawingContext.DrawLine(centerPen, new Point(0, height / 2), new Point(width, height / 2));
        if (Samples is not { Count: > 1 } samples)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            for (int index = 0; index < samples.Count; index++)
            {
                Point point = new(index * width / (samples.Count - 1), (height / 2) - (samples[index] * height * 0.45));
                if (index == 0)
                {
                    context.BeginFigure(point, isFilled: false, isClosed: false);
                }
                else
                {
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        drawingContext.DrawGeometry(null, new Pen(Stroke, 1.5), geometry);
    }
}

/// <summary>Spektrum als Balken (Werte 0 … 1), z. B. im Mix-Check.</summary>
public sealed class SpectrumBarsView : WpfElement
{
    /// <summary>Pegel je Band 0 … 1.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> LevelsProperty = DependencyProperty.Register<SpectrumBarsView, IReadOnlyList<double>?>(
        nameof(Levels), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Balkenfarbe.</summary>
    public static readonly StyledProperty<Brush> FillProperty = DependencyProperty.Register<SpectrumBarsView, Brush>(
        nameof(Fill), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Pegel.</summary>
    public IReadOnlyList<double>? Levels
    {
        get => (IReadOnlyList<double>?)GetValue(LevelsProperty);
        set => SetValue(LevelsProperty, value);
    }

    /// <summary>Balkenfarbe.</summary>
    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Levels is not { Count: > 0 } levels)
        {
            return;
        }

        double barWidth = ActualWidth / levels.Count;
        for (int index = 0; index < levels.Count; index++)
        {
            double barHeight = Math.Clamp(levels[index], 0.0, 1.0) * ActualHeight;
            drawingContext.DrawRoundedRectangle(Fill, null, new Rect((index * barWidth) + 1, ActualHeight - barHeight, Math.Max(1, barWidth - 2), barHeight), 1.5, 1.5);
        }
    }
}

/// <summary>
/// EQ-Kurve mit Spektrum dahinter und ziehbaren Punkten (Tiefensperre, Tiefen, Mitten, Höhen, Höhensperre).
/// Senkrecht ±15 dB, waagerecht 20 Hz … 20 kHz logarithmisch. Ziehen ist ein Rückgängig-Schritt je Punkt.
/// </summary>
public sealed class EqCurveView : WpfElement
{
    /// <summary>Equalizer der Karte.</summary>
    public static readonly StyledProperty<EffectViewModel?> EffectProperty = DependencyProperty.Register<EqCurveView, EffectViewModel?>(
        nameof(Effect), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnEffectChanged));

    /// <summary>Frequenzgang (für die Neuzeichnung gebunden).</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> ResponseProperty = DependencyProperty.Register<EqCurveView, IReadOnlyList<double>?>(
        nameof(Response), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Spektrum (für die Neuzeichnung gebunden).</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> SpectrumProperty = DependencyProperty.Register<EqCurveView, IReadOnlyList<double>?>(
        nameof(Spectrum), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double MinimumFrequency = 20.0;
    private const double MaximumFrequency = 20_000.0;
    private const double GainRange = 15.0;
    private const double HandleRadius = 5.0;

    private EqBandPoint? _draggedBand;

    /// <summary>Equalizer.</summary>
    public EffectViewModel? Effect
    {
        get => (EffectViewModel?)GetValue(EffectProperty);
        set => SetValue(EffectProperty, value);
    }

    /// <summary>Frequenzgang.</summary>
    public IReadOnlyList<double>? Response
    {
        get => (IReadOnlyList<double>?)GetValue(ResponseProperty);
        set => SetValue(ResponseProperty, value);
    }

    /// <summary>Spektrum.</summary>
    public IReadOnlyList<double>? Spectrum
    {
        get => (IReadOnlyList<double>?)GetValue(SpectrumProperty);
        set => SetValue(SpectrumProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        Brush gridBrush = TryFindResource("Brush.Lane.Line") as Brush ?? Brushes.Gray;
        Brush accentBrush = TryFindResource("Brush.Accent") as Brush ?? Brushes.DodgerBlue;
        Brush spectrumBrush = TryFindResource("Brush.Accent.Soft") as Brush ?? Brushes.LightBlue;
        drawingContext.DrawRectangle(TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Transparent, null, new Rect(0, 0, width, height));
        Pen gridPen = new(gridBrush, 1);
        foreach (double frequency in new[] { 100.0, 1_000.0, 10_000.0 })
        {
            double x = FrequencyToX(frequency, width);
            drawingContext.DrawLine(gridPen, new Point(x, 0), new Point(x, height));
        }

        drawingContext.DrawLine(gridPen, new Point(0, height / 2), new Point(width, height / 2));
        IReadOnlyList<double> frequencies = EffectViewModel.CurveFrequencies;

        if (Spectrum is { Count: > 1 } spectrum)
        {
            StreamGeometry spectrumGeometry = new();
            using (StreamGeometryContext context = spectrumGeometry.Open())
            {
                context.BeginFigure(new Point(0, height), isFilled: true, isClosed: true);
                for (int index = 0; index < spectrum.Count && index < frequencies.Count; index++)
                {
                    double level = Math.Clamp((spectrum[index] + 90.0) / 90.0, 0.0, 1.0);
                    context.LineTo(new Point(FrequencyToX(frequencies[index], width), height - (level * height)), isStroked: false, isSmoothJoin: true);
                }

                context.LineTo(new Point(width, height), isStroked: false, isSmoothJoin: false);
            }

            drawingContext.DrawGeometry(spectrumBrush, null, spectrumGeometry);
        }

        if (Response is { Count: > 1 } response)
        {
            StreamGeometry curveGeometry = new();
            using (StreamGeometryContext context = curveGeometry.Open())
            {
                for (int index = 0; index < response.Count && index < frequencies.Count; index++)
                {
                    Point point = new(FrequencyToX(frequencies[index], width), GainToY(response[index], height));
                    if (index == 0)
                    {
                        context.BeginFigure(point, isFilled: false, isClosed: false);
                    }
                    else
                    {
                        context.LineTo(point, isStroked: true, isSmoothJoin: true);
                    }
                }
            }

            drawingContext.DrawGeometry(null, new Pen(accentBrush, 2), curveGeometry);
        }

        if (Effect is EffectViewModel effect)
        {
            Brush handleFill = TryFindResource("Brush.Surface.Raised") as Brush ?? Brushes.White;
            foreach (EqBandPoint band in effect.EqBands)
            {
                Point center = new(FrequencyToX(band.FrequencyHz, width), band.GainIdentifier is null ? height - 10 : GainToY(band.GainDecibels, height));
                drawingContext.DrawEllipse(handleFill, new Pen(accentBrush, 2), center, HandleRadius, HandleRadius);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (Effect is not EffectViewModel effect)
        {
            return;
        }

        Point position = e.GetPosition(this);
        _draggedBand = effect.EqBands
            .Select(band => (Band: band, Distance: (new Point(FrequencyToX(band.FrequencyHz, ActualWidth), band.GainIdentifier is null ? ActualHeight - 10 : GainToY(band.GainDecibels, ActualHeight)) - position).Length))
            .Where(candidate => candidate.Distance <= HandleRadius * 3)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => candidate.Band)
            .FirstOrDefault();
        if (_draggedBand is not null)
        {
            CaptureMouse();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (_draggedBand is null || Effect is not EffectViewModel effect || !IsMouseCaptured)
        {
            return;
        }

        Point position = e.GetPosition(this);
        double frequency = XToFrequency(Math.Clamp(position.X, 0, ActualWidth), ActualWidth);
        double gain = _draggedBand.GainIdentifier is null ? 0.0 : YToGain(Math.Clamp(position.Y, 0, ActualHeight), ActualHeight);
        effect.MoveEqBand(_draggedBand, frequency, gain);
        _draggedBand = effect.EqBands.FirstOrDefault(band => band.FrequencyIdentifier == _draggedBand.FrequencyIdentifier);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        _draggedBand = null;
        ReleaseMouseCapture();
    }

    private static void OnEffectChanged(DependencyObject element, DependencyPropertyChangedEventArgs changeArguments)
        => ((EqCurveView)element).InvalidateVisual();

    private static double FrequencyToX(double frequency, double width)
        => Math.Log(Math.Clamp(frequency, MinimumFrequency, MaximumFrequency) / MinimumFrequency) / Math.Log(MaximumFrequency / MinimumFrequency) * width;

    private static double XToFrequency(double x, double width)
        => MinimumFrequency * Math.Pow(MaximumFrequency / MinimumFrequency, width <= 0 ? 0 : x / width);

    private static double GainToY(double gain, double height) => (height / 2) - (Math.Clamp(gain, -GainRange - 3, GainRange + 3) / GainRange * (height / 2 - 6));

    private static double YToGain(double y, double height) => ((height / 2) - y) / (height / 2 - 6) * GainRange;
}

/// <summary>
/// Zwei Spektren übereinander (Mix-Check „Überlagerung“): je eine Kurve in der Spurfarbe, der betroffene Bereich hinterlegt.
/// </summary>
public sealed class OverlapSpectrumView : WpfElement
{
    /// <summary>Erstes Spektrum (0 … 1 je Band).</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> FirstLevelsProperty = DependencyProperty.Register<OverlapSpectrumView, IReadOnlyList<double>?>(
        nameof(FirstLevels), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zweites Spektrum.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> SecondLevelsProperty = DependencyProperty.Register<OverlapSpectrumView, IReadOnlyList<double>?>(
        nameof(SecondLevels), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der ersten Kurve.</summary>
    public static readonly StyledProperty<Brush> FirstBrushProperty = DependencyProperty.Register<OverlapSpectrumView, Brush>(
        nameof(FirstBrush), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der zweiten Kurve.</summary>
    public static readonly StyledProperty<Brush> SecondBrushProperty = DependencyProperty.Register<OverlapSpectrumView, Brush>(
        nameof(SecondBrush), new FrameworkPropertyMetadata(Brushes.Green, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des hinterlegten Bereichs.</summary>
    public static readonly StyledProperty<Brush> HighlightBrushProperty = DependencyProperty.Register<OverlapSpectrumView, Brush>(
        nameof(HighlightBrush), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Erstes Band des Bereichs.</summary>
    public static readonly StyledProperty<int> HighlightFirstBandProperty = DependencyProperty.Register<OverlapSpectrumView, int>(
        nameof(HighlightFirstBand), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Letztes Band des Bereichs.</summary>
    public static readonly StyledProperty<int> HighlightLastBandProperty = DependencyProperty.Register<OverlapSpectrumView, int>(
        nameof(HighlightLastBand), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Erstes Spektrum.</summary>
    public IReadOnlyList<double>? FirstLevels
    {
        get => (IReadOnlyList<double>?)GetValue(FirstLevelsProperty);
        set => SetValue(FirstLevelsProperty, value);
    }

    /// <summary>Zweites Spektrum.</summary>
    public IReadOnlyList<double>? SecondLevels
    {
        get => (IReadOnlyList<double>?)GetValue(SecondLevelsProperty);
        set => SetValue(SecondLevelsProperty, value);
    }

    /// <summary>Farbe der ersten Kurve.</summary>
    public Brush FirstBrush
    {
        get => (Brush)GetValue(FirstBrushProperty);
        set => SetValue(FirstBrushProperty, value);
    }

    /// <summary>Farbe der zweiten Kurve.</summary>
    public Brush SecondBrush
    {
        get => (Brush)GetValue(SecondBrushProperty);
        set => SetValue(SecondBrushProperty, value);
    }

    /// <summary>Farbe des Bereichs.</summary>
    public Brush HighlightBrush
    {
        get => (Brush)GetValue(HighlightBrushProperty);
        set => SetValue(HighlightBrushProperty, value);
    }

    /// <summary>Erstes Band des Bereichs.</summary>
    public int HighlightFirstBand
    {
        get => (int)GetValue(HighlightFirstBandProperty);
        set => SetValue(HighlightFirstBandProperty, value);
    }

    /// <summary>Letztes Band des Bereichs.</summary>
    public int HighlightLastBand
    {
        get => (int)GetValue(HighlightLastBandProperty);
        set => SetValue(HighlightLastBandProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        int bandCount = Math.Max(FirstLevels?.Count ?? 0, SecondLevels?.Count ?? 0);
        if (bandCount < 2)
        {
            return;
        }

        double width = ActualWidth;
        double height = ActualHeight;
        double step = width / (bandCount - 1);
        Brush highlight = HighlightBrush.WithOpacity(0.15);
        double left = Math.Max(0, (HighlightFirstBand - 0.5) * step);
        double right = Math.Min(width, (HighlightLastBand + 0.5) * step);
        drawingContext.DrawRectangle(highlight, null, new Rect(left, 0, Math.Max(1, right - left), height));
        DrawCurve(drawingContext, FirstLevels, FirstBrush, step, height);
        DrawCurve(drawingContext, SecondLevels, SecondBrush, step, height);
    }

    private static void DrawCurve(DrawingContext drawingContext, IReadOnlyList<double>? levels, Brush brush, double step, double height)
    {
        if (levels is not { Count: > 1 })
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(0, height - (levels[0] * (height - 2))), false, false);
            for (int band = 1; band < levels.Count; band++)
            {
                context.LineTo(new Point(band * step, height - (levels[band] * (height - 2))), true, true);
            }
        }

        Pen pen = new(brush, 2.0);
        drawingContext.DrawGeometry(null, pen, geometry);
    }
}
