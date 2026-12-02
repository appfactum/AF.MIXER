using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Drehschalter mit Rastpositionen und Beschriftung rundherum – wie der Vibrato/Chorus-Schalter V1 … C3 einer
/// Tonrad-Orgel. Klick auf eine Beschriftung (oder in ihre Richtung) wählt sie, Mausrad und Pfeiltasten schalten weiter.
/// </summary>
public sealed class RotarySwitch : FrameworkElement
{
    /// <summary>Die Auswahl.</summary>
    public static readonly DependencyProperty ChoiceProperty = DependencyProperty.Register(
        nameof(Choice), typeof(MonoChoiceViewModel), typeof(RotarySwitch), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnChoiceChanged));

    /// <summary>Kurzbeschriftungen der Positionen (sonst die Namen der Auswahl).</summary>
    public static readonly DependencyProperty ShortLabelsProperty = DependencyProperty.Register(
        nameof(ShortLabels), typeof(string), typeof(RotarySwitch), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Knopf.</summary>
    public static readonly DependencyProperty KnobBrushProperty = DependencyProperty.Register(
        nameof(KnobBrush), typeof(Brush), typeof(RotarySwitch), new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schrift und Skala.</summary>
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(RotarySwitch), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zeiger und gewählte Beschriftung.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(RotarySwitch), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Verlauf über dem Knopf (3D-Stil E: Brush.Relief.Knob); ohne Pinsel bleibt der Knopf flach.</summary>
    public static readonly DependencyProperty KnobReliefBrushProperty = DependencyProperty.Register(
        nameof(KnobReliefBrush), typeof(Brush), typeof(RotarySwitch), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Heller Innenring der Fase (Brush.Relief.Knob.Bevel); ohne Pinsel kein Ring.</summary>
    public static readonly DependencyProperty KnobBevelBrushProperty = DependencyProperty.Register(
        nameof(KnobBevelBrush), typeof(Brush), typeof(RotarySwitch), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double KnobRadius = 22.0;
    private const double LabelRadius = 40.0;
    private const double SweepDegrees = 270.0;
    private MonoChoiceViewModel? _subscribed;

    static RotarySwitch()
    {
        FocusableProperty.OverrideMetadata(typeof(RotarySwitch), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Erzeugt das Element.</summary>
    public RotarySwitch()
    {
        Cursor = Cursors.Hand;
        Loaded += (_, _) => Subscribe(Choice);
        Unloaded += (_, _) => Subscribe(null);
    }

    /// <summary>Die Auswahl.</summary>
    public MonoChoiceViewModel? Choice
    {
        get => (MonoChoiceViewModel?)GetValue(ChoiceProperty);
        set => SetValue(ChoiceProperty, value);
    }

    /// <summary>Kurzbeschriftungen, durch „|“ getrennt („0|V1|V2|V3|C1|C2|C3|C+“).</summary>
    public string ShortLabels
    {
        get => (string)GetValue(ShortLabelsProperty);
        set => SetValue(ShortLabelsProperty, value);
    }

    /// <summary>Knopf.</summary>
    public Brush KnobBrush
    {
        get => (Brush)GetValue(KnobBrushProperty);
        set => SetValue(KnobBrushProperty, value);
    }

    /// <summary>Schrift und Skala.</summary>
    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Zeiger und gewählte Beschriftung.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Verlauf über dem Knopf.</summary>
    public Brush? KnobReliefBrush
    {
        get => (Brush?)GetValue(KnobReliefBrushProperty);
        set => SetValue(KnobReliefBrushProperty, value);
    }

    /// <summary>Heller Innenring der Fase.</summary>
    public Brush? KnobBevelBrush
    {
        get => (Brush?)GetValue(KnobBevelBrushProperty);
        set => SetValue(KnobBevelBrushProperty, value);
    }

    private IReadOnlyList<string> Labels
    {
        get
        {
            string[] shortLabels = ShortLabels.Split('|', StringSplitOptions.RemoveEmptyEntries);
            IReadOnlyList<string> names = Choice?.OptionNames ?? [];
            return shortLabels.Length == names.Count && names.Count > 0 ? shortLabels : names;
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(2 * (LabelRadius + 16), 2 * (LabelRadius + 10));

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Choice is not { } choice)
        {
            return;
        }

        IReadOnlyList<string> labels = Labels;
        Point center = new(ActualWidth / 2, ActualHeight / 2 + 4);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (int index = 0; index < labels.Count; index++)
        {
            double angle = AngleOf(index, labels.Count);
            bool isSelected = index == choice.Index;
            Brush brush = isSelected ? Accent : Foreground;
            drawingContext.DrawLine(new Pen(brush, isSelected ? 2.0 : 1.0), Around(center, KnobRadius + 3, angle), Around(center, KnobRadius + 7, angle));
            FormattedText text = new(labels[index], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, isSelected ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), 10.5, brush, pixelsPerDip);
            Point at = Around(center, LabelRadius, angle);
            drawingContext.DrawText(text, new Point(at.X - (text.Width / 2), at.Y - (text.Height / 2)));
        }

        // Knopf mit Griffleiste und Zeiger; darüber Verlauf und Fase (3D-Stil E), innerhalb des Knopfs.
        drawingContext.DrawEllipse(KnobBrush, new Pen(Foreground, 1.0), center, KnobRadius, KnobRadius);
        if (KnobReliefBrush is { } relief)
        {
            drawingContext.DrawEllipse(relief, null, center, KnobRadius - 0.5, KnobRadius - 0.5);
        }

        if (KnobBevelBrush is { } bevel)
        {
            drawingContext.DrawEllipse(null, new Pen(bevel, 1.0), center, KnobRadius - 2.0, KnobRadius - 2.0);
        }
        double pointer = AngleOf(choice.Index, labels.Count);
        Pen bar = new(Foreground, 7.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        drawingContext.PushOpacity(0.35);
        drawingContext.DrawLine(bar, Around(center, KnobRadius - 5, pointer), Around(center, KnobRadius - 5, pointer + 180.0));
        drawingContext.Pop();
        drawingContext.DrawLine(new Pen(Accent, 3.0) { EndLineCap = PenLineCap.Round }, center, Around(center, KnobRadius - 4, pointer));
        if (IsKeyboardFocused)
        {
            drawingContext.DrawEllipse(null, new Pen(Accent, 1.5), center, KnobRadius + 2, KnobRadius + 2);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (Choice is not { } choice)
        {
            return;
        }

        // Nächste Raste in Richtung der Maus.
        Point center = new(ActualWidth / 2, ActualHeight / 2 + 4);
        Vector direction = e.GetPosition(this) - center;
        double angle = Math.Atan2(direction.Y, direction.X) * 180.0 / Math.PI;
        int count = Labels.Count;
        int best = 0;
        double bestDistance = double.MaxValue;
        for (int index = 0; index < count; index++)
        {
            double distance = Math.Abs(((AngleOf(index, count) - angle + 540.0) % 360.0) - 180.0);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = index;
            }
        }

        choice.Select(best);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Step(e.Delta > 0 ? 1 : -1);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Right or Key.Up:
                Step(1);
                e.Handled = true;
                break;
            case Key.Left or Key.Down:
                Step(-1);
                e.Handled = true;
                break;
        }
    }

    /// <inheritdoc />
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    private static void OnChoiceChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        RotarySwitch rotarySwitch = (RotarySwitch)owner;
        if (rotarySwitch.IsLoaded)
        {
            rotarySwitch.Subscribe(e.NewValue as MonoChoiceViewModel);
        }
    }

    // Rasten von links unten (−225°) im Uhrzeigersinn bis rechts unten (+45°); 0° = rechts.
    private static double AngleOf(int index, int count) => 135.0 + (count <= 1 ? 0.0 : SweepDegrees * index / (count - 1));

    private static Point Around(Point center, double radius, double degrees)
        => new(center.X + (radius * Math.Cos(degrees * Math.PI / 180.0)), center.Y + (radius * Math.Sin(degrees * Math.PI / 180.0)));

    private void Step(int direction)
    {
        if (Choice is { } choice)
        {
            choice.Select(Math.Clamp(choice.Index + direction, 0, Labels.Count - 1));
        }
    }

    private void Subscribe(MonoChoiceViewModel? choice)
    {
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged -= OnChoicePropertyChanged;
        }

        _subscribed = choice;
        if (choice is not null)
        {
            choice.PropertyChanged += OnChoicePropertyChanged;
        }
    }

    private void OnChoicePropertyChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();
}
