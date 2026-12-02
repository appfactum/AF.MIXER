using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zugriegel einer Orgel wie am echten Instrument: Schäfte mit aufgedruckter Skala 1 … 8, die aus dem Gehäuse nach
/// unten gezogen werden, Kappen mit der Fußlage in den Farben der App: Sub-Fußlagen in Akzentfarbe, Oktaven hell,
/// Quinten und Terz dunkel (Vox: Fußlagen hell mit Rand, Klangfarben dunkel).
/// Bedienung: nach unten ziehen = lauter, Klick auf die Skala springt zur Stufe, Mausrad in Stufen, Doppelklick = 0,
/// Ziehen über mehrere Riegel „zeichnet“ eine Registrierung, Pfeiltasten wählen Riegel und Stufe. Bewegt das Pad einen
/// Riegel, zeigt ein Schatten die klingende Stellung. Rechtsklick: Automation und LFO (Riegel der Gerätekarte).
/// </summary>
public sealed class DrawbarPanel : FrameworkElement
{
    /// <summary>Die Zugriegel-Reihe.</summary>
    public static readonly DependencyProperty SetProperty = DependencyProperty.Register(
        nameof(Set), typeof(OrganDrawbarSetViewModel), typeof(DrawbarPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure, OnSetChanged));

    /// <summary>Fläche von Schaft und hellen Kappen.</summary>
    public static readonly DependencyProperty SurfaceBrushProperty = DependencyProperty.Register(
        nameof(SurfaceBrush), typeof(Brush), typeof(DrawbarPanel), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linien und Ränder.</summary>
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(DrawbarPanel), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schrift und dunkle Kappen.</summary>
    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush), typeof(Brush), typeof(DrawbarPanel), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Skala auf dem Schaft.</summary>
    public static readonly DependencyProperty SubtleTextBrushProperty = DependencyProperty.Register(
        nameof(SubtleTextBrush), typeof(Brush), typeof(DrawbarPanel), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe für Fokus und Pad-Schatten.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(DrawbarPanel), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Verlauf über den Kappen (3D-Stil E: Brush.Relief.Sheen.Filled); ohne Pinsel bleiben sie flach.</summary>
    public static readonly DependencyProperty CapReliefBrushProperty = DependencyProperty.Register(
        nameof(CapReliefBrush), typeof(Brush), typeof(DrawbarPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double ColumnWidth = 30.0;
    private const double ColumnGap = 9.0;
    private const double HousingHeight = 14.0;
    private const double CapHeight = 36.0;
    private const double StepHeight = 19.0;


    private OrganDrawbarSetViewModel? _subscribedSet;
    private bool _isDragging;
    private int _focusedColumn;

    static DrawbarPanel()
    {
        FocusableProperty.OverrideMetadata(typeof(DrawbarPanel), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Erzeugt das Element.</summary>
    public DrawbarPanel()
    {
        Cursor = Cursors.SizeNS;
        Unloaded += (_, _) => Subscribe(null);
        Loaded += (_, _) => Subscribe(Set);
    }

    /// <summary>Die Zugriegel-Reihe.</summary>
    public OrganDrawbarSetViewModel? Set
    {
        get => (OrganDrawbarSetViewModel?)GetValue(SetProperty);
        set => SetValue(SetProperty, value);
    }

    /// <summary>Fläche von Schaft und hellen Kappen.</summary>
    public Brush SurfaceBrush
    {
        get => (Brush)GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    /// <summary>Linien und Ränder.</summary>
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <summary>Schrift und dunkle Kappen.</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    /// <summary>Skala auf dem Schaft.</summary>
    public Brush SubtleTextBrush
    {
        get => (Brush)GetValue(SubtleTextBrushProperty);
        set => SetValue(SubtleTextBrushProperty, value);
    }

    /// <summary>Farbe für Fokus und Pad-Schatten.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Verlauf über den Kappen.</summary>
    public Brush? CapReliefBrush
    {
        get => (Brush?)GetValue(CapReliefBrushProperty);
        set => SetValue(CapReliefBrushProperty, value);
    }

    private int Count => Set?.Drawbars.Count ?? 0;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => new((Count * ColumnWidth) + (Math.Max(0, Count - 1) * ColumnGap) + 4.0, HousingHeight + (8 * StepHeight) + CapHeight + 4.0);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Set is not { } set)
        {
            return;
        }

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Pen linePen = new(LineBrush, 1.0);
        for (int column = 0; column < set.Drawbars.Count; column++)
        {
            OrganDrawbarViewModel drawbar = set.Drawbars[column];
            double left = ColumnLeft(column);

            // Schlitz im Gehäuse und Führung.
            drawingContext.DrawRoundedRectangle(LineBrush, null, new Rect(left + 3, 0, ColumnWidth - 6, HousingHeight), 2, 2);
            drawingContext.DrawRectangle(LineBrush, null, new Rect(left + (ColumnWidth / 2) - 1, HousingHeight, 2, 8 * StepHeight));

            // Schaft mit Skala bis zur Kappe.
            double value = Math.Clamp(drawbar.Value, 0.0, 8.0);
            double capTop = HousingHeight + (value * StepHeight);
            if (capTop > HousingHeight + 0.5)
            {
                Rect shaft = new(left + 6, HousingHeight - 2, ColumnWidth - 12, capTop - HousingHeight + 4);
                drawingContext.DrawRoundedRectangle(SurfaceBrush, linePen, shaft, 2, 2);
                for (int step = 1; step <= (int)Math.Round(value); step++)
                {
                    double y = HousingHeight + ((step - 0.5) * StepHeight);
                    FormattedText digit = Text(step.ToString(CultureInfo.InvariantCulture), 10, SubtleTextBrush, pixelsPerDip, FontWeights.Normal);
                    drawingContext.DrawText(digit, new Point(left + ((ColumnWidth - digit.Width) / 2), y - (digit.Height / 2)));
                }
            }

            // Pad-Schatten: wo der Riegel gerade klingt.
            if (drawbar.IsMovedByPad)
            {
                double ghostTop = HousingHeight + (Math.Clamp(drawbar.EffectiveValue, 0.0, 8.0) * StepHeight);
                drawingContext.DrawRoundedRectangle(null, new Pen(Accent, 1.5) { DashStyle = DashStyles.Dash }, new Rect(left + 1, ghostTop, ColumnWidth - 2, CapHeight), 3, 3);
            }

            // Kappe mit Fußlage: Sub-Fußlagen in Akzentfarbe, Oktaven hell, Quinten und Terz dunkel.
            Rect cap = new(left, capTop, ColumnWidth, CapHeight);
            (Brush capBrush, Brush labelBrush, Pen? capPen) = CapBrushes(drawbar.Color, linePen);
            drawingContext.DrawRoundedRectangle(capBrush, capPen, cap, 3, 3);
            if (CapReliefBrush is { } capRelief)
            {
                drawingContext.DrawRoundedRectangle(capRelief, null, new Rect(cap.X + 0.5, cap.Y + 0.5, cap.Width - 1, cap.Height - 1), 3, 3);
            }
            FormattedText footage = Text(drawbar.Footage, drawbar.Footage.Length > 3 ? 9.5 : 11, labelBrush, pixelsPerDip, FontWeights.SemiBold);
            drawingContext.DrawText(footage, new Point(left + ((ColumnWidth - footage.Width) / 2), cap.Y + ((CapHeight - footage.Height) / 2)));

            if (IsKeyboardFocused && column == _focusedColumn)
            {
                drawingContext.DrawRoundedRectangle(null, new Pen(Accent, 2.0), new Rect(cap.X - 2, cap.Y - 2, cap.Width + 4, cap.Height + 4), 4, 4);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Set is null)
        {
            return;
        }

        Focus();
        Point position = e.GetPosition(this);
        int column = ColumnAt(position.X);
        if (e.ClickCount == 2)
        {
            Set.SetDrawbar(column, 0);
            e.Handled = true;
            return;
        }

        _focusedColumn = column;
        _isDragging = true;
        CaptureMouse();
        Set.SetDrawbar(column, ValueAt(position.Y));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_isDragging || Set is null)
        {
            return;
        }

        // Die Kappe folgt der Maus; wandert sie zu einem anderen Riegel, wird dort weitergezeichnet.
        Point position = e.GetPosition(this);
        int column = ColumnAt(position.X);
        _focusedColumn = column;
        Set.SetDrawbar(column, ValueAt(position.Y));
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Set is null || Count == 0)
        {
            return;
        }

        int column = ColumnAt(e.GetPosition(this).X);
        Set.SetDrawbar(column, Math.Round(Set.Drawbars[column].Value) + (e.Delta < 0 ? 1 : -1));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (Set is null || Count == 0)
        {
            return;
        }

        OrganDrawbarViewModel drawbar = Set.Drawbars[ColumnAt(e.GetPosition(this).X)];
        if (drawbar.ContextMenu.Count == 0)
        {
            return;
        }

        ContextMenu menu = new() { ItemsSource = drawbar.ContextMenu, PlacementTarget = this };
        if (TryFindResource("ContextMenu.Bound") is Style style)
        {
            menu.Style = style;
        }

        menu.IsOpen = true;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Set is null || Count == 0)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left:
                _focusedColumn = Math.Max(0, _focusedColumn - 1);
                break;
            case Key.Right:
                _focusedColumn = Math.Min(Count - 1, _focusedColumn + 1);
                break;
            case Key.Down:
                Set.SetDrawbar(_focusedColumn, Math.Round(Set.Drawbars[_focusedColumn].Value) + 1);
                break;
            case Key.Up:
                Set.SetDrawbar(_focusedColumn, Math.Round(Set.Drawbars[_focusedColumn].Value) - 1);
                break;
            case >= Key.D0 and <= Key.D8:
                Set.SetDrawbar(_focusedColumn, e.Key - Key.D0);
                break;
            case >= Key.NumPad0 and <= Key.NumPad8:
                Set.SetDrawbar(_focusedColumn, e.Key - Key.NumPad0);
                break;
            default:
                return;
        }

        InvalidateVisual();
        e.Handled = true;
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

    private static void OnSetChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        DrawbarPanel panel = (DrawbarPanel)owner;
        if (panel.IsLoaded)
        {
            panel.Subscribe(e.NewValue as OrganDrawbarSetViewModel);
        }

        panel.InvalidateVisual();
    }

    private (Brush Cap, Brush Label, Pen? Border) CapBrushes(DrawbarCapColor color, Pen linePen) => color switch
    {
        DrawbarCapColor.Brown => (Accent, Brushes.White, null),
        DrawbarCapColor.White => (SurfaceBrush, TextBrush, linePen),
        DrawbarCapColor.Black or DrawbarCapColor.VoxTone => (TextBrush, SurfaceBrush, null),
        _ => (SurfaceBrush, TextBrush, new Pen(SubtleTextBrush, 1.5)),
    };

    private static double ColumnLeft(int column) => 2.0 + (column * (ColumnWidth + ColumnGap));

    private FormattedText Text(string text, double size, Brush brush, double pixelsPerDip, FontWeight weight)
        => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size, brush, pixelsPerDip);

    private int ColumnAt(double x) => Math.Clamp((int)Math.Floor((x - 2.0 + (ColumnGap / 2)) / (ColumnWidth + ColumnGap)), 0, Math.Max(0, Count - 1));

    // Stufe, bei der die Mitte der Kappe unter der Maus liegt.
    private static double ValueAt(double y) => Math.Clamp(Math.Round((y - HousingHeight - (CapHeight / 2)) / StepHeight), 0.0, 8.0);

    private void Subscribe(OrganDrawbarSetViewModel? set)
    {
        if (_subscribedSet is not null)
        {
            _subscribedSet.PropertyChanged -= OnSetPropertyChanged;
            foreach (OrganDrawbarViewModel drawbar in _subscribedSet.Drawbars)
            {
                drawbar.PropertyChanged -= OnSetPropertyChanged;
            }
        }

        _subscribedSet = set;
        if (set is not null)
        {
            set.PropertyChanged += OnSetPropertyChanged;
            foreach (OrganDrawbarViewModel drawbar in set.Drawbars)
            {
                drawbar.PropertyChanged += OnSetPropertyChanged;
            }
        }
    }

    private void OnSetPropertyChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();
}
