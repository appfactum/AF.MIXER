using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using AF.Mixer.Model;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Gemeinsame Basis der gezeichneten Zeitleisten-Elemente (Lineal, Spur-Lanes).
/// Maßstab, Ausschnitt und alle Farben sind Abhängigkeitseigenschaften – das Aussehen wird im Stil festgelegt,
/// nicht im Code. Gezeichnet wird direkt (OnRender), weil Hunderte Clips sonst den visuellen Baum überladen.
/// </summary>
public abstract class TimelineElementBase : WpfElement
{
    /// <summary>Horizontaler Maßstab.</summary>
    public static readonly StyledProperty<double> PixelsPerBeatProperty = DependencyProperty.Register<TimelineElementBase, double>(
        nameof(PixelsPerBeat), new FrameworkPropertyMetadata(28.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linker Rand des sichtbaren Ausschnitts in Schlägen.</summary>
    public static readonly StyledProperty<double> HorizontalOffsetBeatsProperty = DependencyProperty.Register<TimelineElementBase, double>(
        nameof(HorizontalOffsetBeats), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schläge pro Takt.</summary>
    public static readonly StyledProperty<int> BeatsPerBarProperty = DependencyProperty.Register<TimelineElementBase, int>(
        nameof(BeatsPerBar), new FrameworkPropertyMetadata(4, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Taktartkarte (Taktartwechsel); ohne Karte gilt <see cref="BeatsPerBar"/> durchgehend.</summary>
    public static readonly StyledProperty<MeterMap?> MeterProperty = DependencyProperty.Register<TimelineElementBase, MeterMap?>(
        nameof(Meter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund.</summary>
    public static readonly StyledProperty<Brush> BackgroundProperty = DependencyProperty.Register<TimelineElementBase, Brush>(
        nameof(Background), new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Taktlinien.</summary>
    public static readonly StyledProperty<Brush> BarLineBrushProperty = DependencyProperty.Register<TimelineElementBase, Brush>(
        nameof(BarLineBrush), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Schlaglinien.</summary>
    public static readonly StyledProperty<Brush> BeatLineBrushProperty = DependencyProperty.Register<TimelineElementBase, Brush>(
        nameof(BeatLineBrush), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Textfarbe.</summary>
    public static readonly StyledProperty<Brush> TextBrushProperty = DependencyProperty.Register<TimelineElementBase, Brush>(
        nameof(TextBrush), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schriftgröße der Beschriftungen.</summary>
    public static readonly StyledProperty<double> LabelFontSizeProperty = DependencyProperty.Register<TimelineElementBase, double>(
        nameof(LabelFontSize), new FrameworkPropertyMetadata(11.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Eckenradius von Blöcken (Clips, Abschnitte).</summary>
    public static readonly StyledProperty<double> BlockCornerRadiusProperty = DependencyProperty.Register<TimelineElementBase, double>(
        nameof(BlockCornerRadius), new FrameworkPropertyMetadata(3.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Deckkraft der Blockflächen (Spurfarbe als Fläche).</summary>
    public static readonly StyledProperty<double> BlockFillOpacityProperty = DependencyProperty.Register<TimelineElementBase, double>(
        nameof(BlockFillOpacity), new FrameworkPropertyMetadata(0.18, FrameworkPropertyMetadataOptions.AffectsRender));

    private INotifyCollectionChanged? _observedCollection;
    private readonly List<INotifyPropertyChanged> _observedItems = [];

    /// <summary>Horizontaler Maßstab.</summary>
    public double PixelsPerBeat
    {
        get => (double)GetValue(PixelsPerBeatProperty);
        set => SetValue(PixelsPerBeatProperty, value);
    }

    /// <summary>Linker Rand in Schlägen.</summary>
    public double HorizontalOffsetBeats
    {
        get => (double)GetValue(HorizontalOffsetBeatsProperty);
        set => SetValue(HorizontalOffsetBeatsProperty, value);
    }

    /// <summary>Schläge pro Takt.</summary>
    public int BeatsPerBar
    {
        get => (int)GetValue(BeatsPerBarProperty);
        set => SetValue(BeatsPerBarProperty, value);
    }

    /// <summary>Taktartkarte (Taktartwechsel).</summary>
    public MeterMap? Meter
    {
        get => (MeterMap?)GetValue(MeterProperty);
        set => SetValue(MeterProperty, value);
    }

    /// <summary>Gültige Taktartkarte: die gebundene oder eine gleichmäßige aus <see cref="BeatsPerBar"/>.</summary>
    protected MeterMap EffectiveMeter => Meter ?? MeterMap.Constant(Math.Max(1, BeatsPerBar), 4);

    /// <summary>Hintergrund.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Farbe der Taktlinien.</summary>
    public Brush BarLineBrush
    {
        get => (Brush)GetValue(BarLineBrushProperty);
        set => SetValue(BarLineBrushProperty, value);
    }

    /// <summary>Farbe der Schlaglinien.</summary>
    public Brush BeatLineBrush
    {
        get => (Brush)GetValue(BeatLineBrushProperty);
        set => SetValue(BeatLineBrushProperty, value);
    }

    /// <summary>Textfarbe.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Schriftgröße der Beschriftungen.</summary>
    public double LabelFontSize
    {
        get => (double)GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>Eckenradius von Blöcken.</summary>
    public double BlockCornerRadius
    {
        get => (double)GetValue(BlockCornerRadiusProperty);
        set => SetValue(BlockCornerRadiusProperty, value);
    }

    /// <summary>Deckkraft der Blockflächen.</summary>
    public double BlockFillOpacity
    {
        get => (double)GetValue(BlockFillOpacityProperty);
        set => SetValue(BlockFillOpacityProperty, value);
    }

    /// <summary>Schlag → x-Position.</summary>
    protected double BeatToPixel(double beatPosition) => (beatPosition - HorizontalOffsetBeats) * PixelsPerBeat;

    /// <summary>x-Position → Schlag.</summary>
    protected double PixelToBeat(double pixelPosition) => HorizontalOffsetBeats + (pixelPosition / Math.Max(0.0001, PixelsPerBeat));

    /// <summary>Erster und letzter sichtbarer Schlag.</summary>
    protected (double FirstVisibleBeat, double LastVisibleBeat) VisibleBeatRange()
        => (HorizontalOffsetBeats, PixelToBeat(ActualWidth));

    /// <summary>Erzeugt einen Text in der geerbten Schriftart.</summary>
    protected FormattedText CreateLabel(string labelText, Brush labelBrush, double fontSize, FontWeight fontWeight)
    {
        Typeface labelTypeface = new(TextElement.GetFontFamily(this), FontStyles.Normal, fontWeight, FontStretches.Normal);
        return new FormattedText(
            labelText,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            labelTypeface,
            fontSize,
            labelBrush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    /// <summary>Spurfarbe mit Deckkraft als neue, eingefrorene Fläche.</summary>
    protected static Brush WithOpacity(Brush sourceBrush, double opacity)
    {
        if (sourceBrush is not SolidColorBrush solidBrush)
        {
            return sourceBrush;
        }

        SolidColorBrush translucentBrush = new(solidBrush.Color) { Opacity = opacity };
        return translucentBrush;
    }

    /// <summary>Zeichnet Schlag- und Taktlinien über die ganze Höhe.</summary>
    protected void DrawBeatGrid(DrawingContext drawingContext, double lineTop, double lineBottom)
    {
        (double firstVisibleBeat, double lastVisibleBeat) = VisibleBeatRange();
        bool drawBeatLines = PixelsPerBeat >= 8.0;
        Pen barLinePen = CreateFrozenPen(BarLineBrush, 1.0);
        Pen beatLinePen = CreateFrozenPen(BeatLineBrush, 1.0);
        MeterMap meter = EffectiveMeter;
        if (meter.IsConstant && meter.Segments[0].Denominator == 4)
        {
            // Durchgehend x/4: schneller Weg ohne Karte.
            int beatsPerBar = meter.Segments[0].Numerator;
            for (int beatNumber = (int)Math.Floor(firstVisibleBeat); beatNumber <= (int)Math.Ceiling(lastVisibleBeat); beatNumber++)
            {
                bool isBarStart = beatNumber % beatsPerBar == 0;
                if (!isBarStart && !drawBeatLines)
                {
                    continue;
                }

                double lineX = Math.Round(BeatToPixel(beatNumber)) + 0.5;
                drawingContext.DrawLine(isBarStart ? barLinePen : beatLinePen, new Point(lineX, lineTop), new Point(lineX, lineBottom));
            }

            return;
        }

        foreach (MeterGridLine gridLine in meter.GridLines(Math.Max(0.0, firstVisibleBeat), lastVisibleBeat, drawBeatLines))
        {
            if (!gridLine.IsBarStart && PixelsPerBeat * meter.SegmentAtBeat(gridLine.Beat).BeatUnitBeats < 6.0)
            {
                continue;
            }

            double lineX = Math.Round(BeatToPixel(gridLine.Beat)) + 0.5;
            drawingContext.DrawLine(gridLine.IsBarStart ? barLinePen : beatLinePen, new Point(lineX, lineTop), new Point(lineX, lineBottom));
        }
    }

    /// <summary>Taktlänge in Schlägen an einer Position (für Einrasten und neue Clips).</summary>
    protected double BarLengthAt(double beat) => EffectiveMeter.BarLengthAt(Math.Max(0.0, beat));

    /// <summary>Erzeugt einen eingefrorenen Stift.</summary>
    protected static Pen CreateFrozenPen(Brush strokeBrush, double thickness)
    {
        Pen strokePen = new(strokeBrush, thickness);
        return strokePen;
    }

    /// <summary>
    /// Beobachtet eine Sammlung und deren Elemente, damit Änderungen (z. B. Sprachwechsel bei Abschnittsnamen)
    /// sofort neu gezeichnet werden.
    /// </summary>
    protected void ObserveItems(IEnumerable? items)
    {
        if (_observedCollection is not null)
        {
            _observedCollection.CollectionChanged -= OnObservedCollectionChanged;
        }

        foreach (INotifyPropertyChanged observedItem in _observedItems)
        {
            observedItem.PropertyChanged -= OnObservedItemChanged;
        }

        _observedItems.Clear();
        _observedCollection = items as INotifyCollectionChanged;
        if (_observedCollection is not null)
        {
            _observedCollection.CollectionChanged += OnObservedCollectionChanged;
        }

        if (items is not null)
        {
            foreach (INotifyPropertyChanged notifyingItem in items.OfType<INotifyPropertyChanged>())
            {
                notifyingItem.PropertyChanged += OnObservedItemChanged;
                _observedItems.Add(notifyingItem);
            }
        }

        InvalidateVisual();
    }

    private void OnObservedCollectionChanged(object? sender, NotifyCollectionChangedEventArgs changeArguments)
        => ObserveItems(sender as IEnumerable);

    private void OnObservedItemChanged(object? sender, PropertyChangedEventArgs changeArguments) => InvalidateVisual();
}
