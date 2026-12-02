using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Analysis;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichnet die Ausgangs-Analyse des Mixers in der gewählten Ansicht: Spektrum-Kurve, Terzbänder, Spektrogramm,
/// Oszilloskop, Stereobild mit Korrelation oder Lautheit-Verlauf. Die Messwerte kommen aus
/// <see cref="OutputAnalyzerViewModel"/>; jede neue Messung („Frame“) löst ein Neuzeichnen aus. Die Anzeige meldet
/// ihre Sichtbarkeit, damit nur gerechnet wird, wenn sie zu sehen ist.
/// </summary>
public sealed class OutputAnalyzerView : FrameworkElement
{
    /// <summary>Die Analyse.</summary>
    public static readonly DependencyProperty AnalyzerProperty = DependencyProperty.Register(
        nameof(Analyzer), typeof(OutputAnalyzerViewModel), typeof(OutputAnalyzerView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnAnalyzerChanged));

    private const double AxisHeight = 14.0;
    private const int PaletteSteps = 24;
    private static readonly double[] GridFrequencies = [50, 100, 200, 500, 1_000, 2_000, 5_000, 10_000];
    private static readonly double[] LabelFrequencies = [100, 1_000, 10_000];
    private Brush[]? _palette;
    private Color _paletteAccent;

    /// <summary>Erstellt die Anzeige.</summary>
    public OutputAnalyzerView()
    {
        ClipToBounds = true;
        IsVisibleChanged += (_, _) => ReportVisibility();
        Loaded += (_, _) => ReportVisibility();
        Unloaded += (_, _) => Analyzer?.SetViewVisible(this, false);
    }

    /// <summary>Die Analyse.</summary>
    public OutputAnalyzerViewModel? Analyzer
    {
        get => (OutputAnalyzerViewModel?)GetValue(AnalyzerProperty);
        set => SetValue(AnalyzerProperty, value);
    }

    private static void OnAnalyzerChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs arguments)
    {
        OutputAnalyzerView view = (OutputAnalyzerView)dependencyObject;
        if (arguments.OldValue is OutputAnalyzerViewModel previous)
        {
            previous.PropertyChanged -= view.OnAnalyzerPropertyChanged;
            previous.SetViewVisible(view, false);
        }

        if (arguments.NewValue is OutputAnalyzerViewModel current)
        {
            current.PropertyChanged += view.OnAnalyzerPropertyChanged;
            view.ReportVisibility();
        }
    }

    private void OnAnalyzerPropertyChanged(object? sender, PropertyChangedEventArgs arguments)
    {
        if (arguments.PropertyName is nameof(OutputAnalyzerViewModel.Frame) or nameof(OutputAnalyzerViewModel.Mode))
        {
            InvalidateVisual();
        }
    }

    private void ReportVisibility() => Analyzer?.SetViewVisible(this, IsLoaded && IsVisible);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        Brush background = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Black;
        drawingContext.DrawRectangle(background, null, new Rect(0, 0, width, height));
        if (Analyzer is not { } analyzer || width < 40 || height < 40)
        {
            return;
        }

        Brush accent = TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue;
        Brush text = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Brush grid = TryFindResource("Brush.Border") as Brush ?? Brushes.DimGray;
        Brush warn = TryFindResource("Brush.Status.Warn.Text") as Brush ?? Brushes.Orange;
        Pen gridPen = FrozenPen(grid, 0.5);
        switch (analyzer.Mode)
        {
            case OutputAnalyzerMode.Spectrum:
                DrawFrequencyGrid(drawingContext, width, height, gridPen, text, withLevels: true);
                DrawCurve(drawingContext, analyzer.Spectrum, width, height - AxisHeight, accent, fill: true);
                DrawCurve(drawingContext, analyzer.SpectrumPeaks, width, height - AxisHeight, text, fill: false);
                break;
            case OutputAnalyzerMode.Bands:
                DrawLevelGrid(drawingContext, width, height - AxisHeight, gridPen, text);
                DrawBands(drawingContext, analyzer, width, height - AxisHeight, accent, text);
                break;
            case OutputAnalyzerMode.Spectrogram:
                DrawSpectrogram(drawingContext, analyzer, width, height, background, accent);
                break;
            case OutputAnalyzerMode.Scope:
                DrawScope(drawingContext, analyzer, width, height, gridPen, accent, text);
                break;
            case OutputAnalyzerMode.Stereo:
                DrawStereo(drawingContext, analyzer, width, height, gridPen, accent, text, warn);
                break;
            default:
                DrawLoudness(drawingContext, analyzer, width, height, gridPen, accent, text, warn);
                break;
        }
    }

    // ---- Spektrum ----

    private void DrawFrequencyGrid(DrawingContext drawingContext, double width, double height, Pen gridPen, Brush text, bool withLevels)
    {
        double plotHeight = height - AxisHeight;
        foreach (double frequency in GridFrequencies)
        {
            double x = Math.Round(OutputAnalyzerViewModel.FrequencyPosition(frequency) * width) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(x, 0), new Point(x, plotHeight));
        }

        foreach (double frequency in LabelFrequencies)
        {
            FormattedText label = Label(frequency >= 1_000 ? (frequency / 1_000).ToString("0", CultureInfo.CurrentUICulture) + "k" : frequency.ToString("0", CultureInfo.CurrentUICulture), text);
            drawingContext.DrawText(label, new Point((OutputAnalyzerViewModel.FrequencyPosition(frequency) * width) - (label.Width / 2), plotHeight + 1));
        }

        if (withLevels)
        {
            DrawLevelGrid(drawingContext, width, plotHeight, gridPen, text);
        }
    }

    // Waagerechte Linien bei −20, −40 und −60 dB (die Anzeigen reichen von −90 bis 0 dB).
    private void DrawLevelGrid(DrawingContext drawingContext, double width, double plotHeight, Pen gridPen, Brush text)
    {
        foreach (int decibels in (int[])[-20, -40, -60])
        {
            double y = Math.Round((1.0 - ((decibels + 90.0) / 90.0)) * plotHeight) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(0, y), new Point(width, y));
            drawingContext.DrawText(Label(decibels.ToString(CultureInfo.InvariantCulture).Replace('-', '−'), text), new Point(2, y + 1));
        }
    }

    private static void DrawCurve(DrawingContext drawingContext, IReadOnlyList<double> levels, double width, double plotHeight, Brush brush, bool fill)
    {
        if (levels.Count < 2)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(0, fill ? plotHeight : (1.0 - levels[0]) * plotHeight), fill, fill);
            for (int index = 0; index < levels.Count; index++)
            {
                context.LineTo(new Point((index + 0.5) * width / levels.Count, (1.0 - levels[index]) * plotHeight), true, true);
            }

            if (fill)
            {
                context.LineTo(new Point(width, plotHeight), false, false);
            }
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(fill ? WithOpacity(brush, 0.3) : null, FrozenPen(brush, fill ? 1.5 : 0.8), geometry);
    }

    private void DrawBands(DrawingContext drawingContext, OutputAnalyzerViewModel analyzer, double width, double plotHeight, Brush accent, Brush text)
    {
        int count = OutputAnalyzerViewModel.BandCount;
        double slot = width / count;
        double barWidth = Math.Max(1.0, slot - 2.0);
        for (int band = 0; band < count; band++)
        {
            double x = (band * slot) + ((slot - barWidth) / 2);
            double barHeight = analyzer.Bands[band] * plotHeight;
            drawingContext.DrawRectangle(accent, null, new Rect(x, plotHeight - barHeight, barWidth, barHeight));
            double peakY = (1.0 - analyzer.BandPeaks[band]) * plotHeight;
            drawingContext.DrawRectangle(text, null, new Rect(x, Math.Max(0, peakY - 1), barWidth, 1.5));
        }

        // Beschriftung unter den Bändern 100 Hz, 1 kHz und 10 kHz.
        foreach ((int band, string name) in ((int, string)[])[(6, "100"), (16, "1k"), (26, "10k")])
        {
            FormattedText label = Label(name, text);
            drawingContext.DrawText(label, new Point(((band + 0.5) * slot) - (label.Width / 2), plotHeight + 1));
        }
    }

    // ---- Spektrogramm ----

    private void DrawSpectrogram(DrawingContext drawingContext, OutputAnalyzerViewModel analyzer, double width, double height, Brush background, Brush accent)
    {
        Brush[] palette = Palette(background, accent);
        int columns = OutputAnalyzerViewModel.SpectrogramColumnCount;
        int bands = OutputAnalyzerViewModel.SpectrogramBandCount;
        double cellWidth = width / columns;
        double cellHeight = height / bands;
        for (int column = 0; column < columns; column++)
        {
            IReadOnlyList<double> levels = analyzer.SpectrogramColumn(column);
            for (int band = 0; band < bands; band++)
            {
                // Erst ab etwa −70 dB zeichnen: leise Zellen bleiben Hintergrund.
                double level = (levels[band] - 0.22) / 0.78;
                if (level <= 0.0)
                {
                    continue;
                }

                int step = Math.Min(PaletteSteps - 1, (int)(level * PaletteSteps));
                drawingContext.DrawRectangle(palette[step], null, new Rect(column * cellWidth, height - ((band + 1) * cellHeight), cellWidth + 0.5, cellHeight + 0.5));
            }
        }
    }

    // Farbverlauf leise → laut: Hintergrund → Akzentfarbe → Weiß.
    private Brush[] Palette(Brush background, Brush accent)
    {
        Color accentColor = accent is SolidColorBrush accentBrush ? accentBrush.Color : Colors.SteelBlue;
        if (_palette is not null && _paletteAccent == accentColor)
        {
            return _palette;
        }

        Color backgroundColor = background is SolidColorBrush backgroundBrush ? backgroundBrush.Color : Colors.Black;
        Brush[] palette = new Brush[PaletteSteps];
        for (int step = 0; step < PaletteSteps; step++)
        {
            double position = (step + 1) / (double)PaletteSteps;
            Color color = position < 0.7 ? Mix(backgroundColor, accentColor, position / 0.7) : Mix(accentColor, Colors.White, (position - 0.7) / 0.3);
            SolidColorBrush brush = new(color);
            brush.Freeze();
            palette[step] = brush;
        }

        _palette = palette;
        _paletteAccent = accentColor;
        return palette;
    }

    private static Color Mix(Color from, Color to, double amount)
        => Color.FromRgb((byte)(from.R + ((to.R - from.R) * amount)), (byte)(from.G + ((to.G - from.G) * amount)), (byte)(from.B + ((to.B - from.B) * amount)));

    // ---- Oszilloskop ----

    private void DrawScope(DrawingContext drawingContext, OutputAnalyzerViewModel analyzer, double width, double height, Pen gridPen, Brush accent, Brush text)
    {
        double half = height / 2;
        drawingContext.DrawLine(gridPen, new Point(0, half), new Point(width, half));
        DrawTrace(drawingContext, analyzer.ScopeLeft, width, 0, half, gridPen, accent);
        DrawTrace(drawingContext, analyzer.ScopeRight, width, half, half, gridPen, accent);
        drawingContext.DrawText(Label("L", text), new Point(3, 1));
        drawingContext.DrawText(Label("R", text), new Point(3, half + 1));
    }

    private static void DrawTrace(DrawingContext drawingContext, IReadOnlyList<double> samples, double width, double top, double height, Pen gridPen, Brush brush)
    {
        double center = top + (height / 2);
        drawingContext.DrawLine(gridPen, new Point(0, center), new Point(width, center));
        if (samples.Count < 2)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(0, center - (Math.Clamp(samples[0], -1.0, 1.0) * height * 0.46)), false, false);
            for (int index = 1; index < samples.Count; index++)
            {
                context.LineTo(new Point(index * width / (samples.Count - 1), center - (Math.Clamp(samples[index], -1.0, 1.0) * height * 0.46)), true, true);
            }
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, FrozenPen(brush, 1.2), geometry);
    }

    // ---- Stereobild ----

    private void DrawStereo(DrawingContext drawingContext, OutputAnalyzerViewModel analyzer, double width, double height, Pen gridPen, Brush accent, Brush text, Brush warn)
    {
        const double MeterHeight = 22.0;
        double size = Math.Max(20.0, Math.Min(width, height - MeterHeight) - 4.0);
        Point center = new(width / 2, (height - MeterHeight) / 2);
        double radius = size / 2;

        // Achsen: Mitte senkrecht, Seite waagerecht, links und rechts als Diagonalen.
        drawingContext.DrawLine(gridPen, new Point(center.X, center.Y - radius), new Point(center.X, center.Y + radius));
        drawingContext.DrawLine(gridPen, new Point(center.X - radius, center.Y), new Point(center.X + radius, center.Y));
        drawingContext.DrawLine(gridPen, new Point(center.X - (radius * 0.7), center.Y - (radius * 0.7)), new Point(center.X + (radius * 0.7), center.Y + (radius * 0.7)));
        drawingContext.DrawLine(gridPen, new Point(center.X + (radius * 0.7), center.Y - (radius * 0.7)), new Point(center.X - (radius * 0.7), center.Y + (radius * 0.7)));
        drawingContext.DrawText(Label("L", text), new Point(center.X - (radius * 0.7) - 9, center.Y - (radius * 0.7) - 4));
        drawingContext.DrawText(Label("R", text), new Point(center.X + (radius * 0.7) + 3, center.Y - (radius * 0.7) - 4));
        Brush dots = WithOpacity(accent, 0.75);
        for (int index = 0; index < analyzer.StereoSide.Count; index++)
        {
            double x = center.X + (Math.Clamp(analyzer.StereoSide[index], -1.0, 1.0) * radius);
            double y = center.Y - (Math.Clamp(analyzer.StereoMid[index], -1.0, 1.0) * radius);
            drawingContext.DrawRectangle(dots, null, new Rect(x - 0.9, y - 0.9, 1.8, 1.8));
        }

        // Korrelation: Skala −1 … +1, Zeiger; unter 0 in Warnfarbe (Phasenprobleme in Mono).
        double meterTop = height - MeterHeight + 4;
        double meterLeft = 16;
        double meterWidth = Math.Max(10.0, width - 32);
        drawingContext.DrawRectangle(null, gridPen, new Rect(meterLeft, meterTop, meterWidth, 6));
        double zero = meterLeft + (meterWidth / 2);
        double marker = meterLeft + (((analyzer.Correlation + 1.0) / 2.0) * meterWidth);
        drawingContext.DrawRectangle(analyzer.Correlation < 0 ? warn : accent, null, new Rect(Math.Min(zero, marker), meterTop, Math.Abs(marker - zero) + 1, 6));
        drawingContext.DrawText(Label("−1", text), new Point(1, meterTop - 3));
        drawingContext.DrawText(Label("+1", text), new Point(width - 14, meterTop - 3));
    }

    // ---- Lautheit ----

    private void DrawLoudness(DrawingContext drawingContext, OutputAnalyzerViewModel analyzer, double width, double height, Pen gridPen, Brush accent, Brush text, Brush warn)
    {
        foreach (int lufs in (int[])[-10, -20, -30, -40])
        {
            double y = Math.Round((1.0 - OutputAnalyzerViewModel.LoudnessPosition(lufs)) * height) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(0, y), new Point(width, y));
            drawingContext.DrawText(Label(lufs.ToString(CultureInfo.InvariantCulture).Replace('-', '−'), text), new Point(2, y + 1));
        }

        // Ziel-Lautheit gestrichelt.
        Pen targetPen = new(warn, 1.0) { DashStyle = DashStyles.Dash };
        targetPen.Freeze();
        double targetY = (1.0 - analyzer.LoudnessTargetPosition) * height;
        drawingContext.DrawLine(targetPen, new Point(0, targetY), new Point(width, targetY));

        int count = OutputAnalyzerViewModel.LoudnessHistoryCount;
        StreamGeometry geometry = new();
        bool hasFigure = false;
        using (StreamGeometryContext context = geometry.Open())
        {
            bool isOpen = false;
            for (int index = 0; index < count; index++)
            {
                double value = analyzer.LoudnessAt(index);
                if (double.IsNaN(value))
                {
                    isOpen = false;
                    continue;
                }

                Point point = new(index * width / (count - 1), (1.0 - value) * height);
                if (isOpen)
                {
                    context.LineTo(point, true, true);
                }
                else
                {
                    context.BeginFigure(point, false, false);
                    isOpen = true;
                    hasFigure = true;
                }
            }
        }

        if (hasFigure)
        {
            geometry.Freeze();
            drawingContext.DrawGeometry(null, FrozenPen(accent, 1.6), geometry);
        }
    }

    // ---- Hilfen ----

    private FormattedText Label(string labelText, Brush brush)
        => new(labelText, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        Pen pen = new(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private static Brush WithOpacity(Brush brush, double opacity)
    {
        if (brush is not SolidColorBrush solid)
        {
            return brush;
        }

        SolidColorBrush translucent = new(solid.Color) { Opacity = opacity };
        translucent.Freeze();
        return translucent;
    }
}
