using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Controls;

/// <summary>Markiert Kästen, die sich in einem Instrument-Fenster frei anordnen lassen.</summary>
public static class FreeLayout
{
    /// <summary>Das Element ist ein frei anordenbarer Kasten (in den Stilen Border.FmSection und Border.EditorSection gesetzt).</summary>
    public static readonly DependencyProperty IsItemProperty = DependencyProperty.RegisterAttached(
        "IsItem", typeof(bool), typeof(FreeLayout), new FrameworkPropertyMetadata(false));

    /// <summary>Feste Kennung des Kastens (sonst ergibt sie sich aus seiner Lage im Fenster).</summary>
    public static readonly DependencyProperty IdProperty = DependencyProperty.RegisterAttached(
        "Id", typeof(string), typeof(FreeLayout), new FrameworkPropertyMetadata(null));

    /// <summary>Kästen darunter runden ihre Größe auf das Raster (setzt der <see cref="FreeLayoutHost"/>, vererbt sich).</summary>
    public static readonly DependencyProperty SnapsSizesProperty = DependencyProperty.RegisterAttached(
        "SnapsSizes", typeof(bool), typeof(FreeLayout),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Liest <see cref="IsItemProperty"/>.</summary>
    public static bool GetIsItem(DependencyObject element) => (bool)element.GetValue(IsItemProperty);

    /// <summary>Setzt <see cref="IsItemProperty"/>.</summary>
    public static void SetIsItem(DependencyObject element, bool value) => element.SetValue(IsItemProperty, value);

    /// <summary>Liest <see cref="SnapsSizesProperty"/>.</summary>
    public static bool GetSnapsSizes(DependencyObject element) => (bool)element.GetValue(SnapsSizesProperty);

    /// <summary>Setzt <see cref="SnapsSizesProperty"/>.</summary>
    public static void SetSnapsSizes(DependencyObject element, bool value) => element.SetValue(SnapsSizesProperty, value);

    /// <summary>Liest <see cref="IdProperty"/>.</summary>
    public static string? GetId(DependencyObject element) => (string?)element.GetValue(IdProperty);

    /// <summary>Setzt <see cref="IdProperty"/>.</summary>
    public static void SetId(DependencyObject element, string? value) => element.SetValue(IdProperty, value);
}

/// <summary>
/// Frei anordenbarer Reiter eines Instrument-Fensters. Ohne gespeicherte Anordnung bleibt alles, wie die Ansicht es
/// selbst anordnet – schon dort liegen die Kästen auf dem Raster, damit beim Wechsel in den Layout-Modus nichts springt.
/// Wer im Modus nichts ändert, behält die selbsttätige Anordnung. Gibt es eine gespeicherte, stehen die Kästen genau an ihren gespeicherten Stellen und in ihren Größen: Jeder
/// Kasten nimmt dann im normalen Fluss keinen Platz mehr ein und wird an seinen Platz verschoben – so funktioniert
/// das mit jeder Ansicht, ohne sie umzubauen. Im Layout-Modus zeigt ein Raster von 10 px den Hintergrund, die Kästen
/// bekommen einen gestrichelten Rand in Akzentfarbe und lassen sich verschieben und an Ecken und Seiten in der Größe
/// ändern; alles rastet am Raster ein. Beim Verlassen des Modus wird die Anordnung gespeichert.
/// </summary>
public sealed class FreeLayoutHost : AdornerDecorator
{
    /// <summary>Layout-Modus und Speicher.</summary>
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout), typeof(EditorLayoutViewModel), typeof(FreeLayoutHost), new FrameworkPropertyMetadata(null, OnLayoutChanged));

    /// <summary>Bereich der Anordnung (Instrument, Reiter, Stufe).</summary>
    public static readonly DependencyProperty ScopeProperty = DependencyProperty.Register(
        nameof(Scope), typeof(string), typeof(FreeLayoutHost), new FrameworkPropertyMetadata(string.Empty, OnScopeChanged));

    /// <summary>Akzentfarbe für Rahmen und Raster.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(FreeLayoutHost), new FrameworkPropertyMetadata(Brushes.Orange));

    private const double Grid = EditorLayoutViewModel.GridSize;
    private const double MinimumItemSize = 40.0;

    private static readonly DependencyProperty SavedStateProperty = DependencyProperty.RegisterAttached(
        "SavedState", typeof(ItemState), typeof(FreeLayoutHost), new FrameworkPropertyMetadata(null));

    private readonly List<(FrameworkElement Element, string Id)> _items = [];
    private readonly Dictionary<FrameworkElement, FreeLayoutItemAdorner> _adorners = [];
    private Dictionary<string, Rect>? _working;
    private EditorLayoutViewModel? _subscribed;
    private FreeLayoutGridAdorner? _gridAdorner;
    private bool _areItemsDirty = true;
    private bool _isApplying;
    private bool _needsCapture;
    private bool _isUnchangedCapture;
    private bool _mustCheckStoredIds;
    private string _activeScope = string.Empty;

    /// <summary>Erzeugt den Bereich.</summary>
    public FreeLayoutHost()
    {
        FreeLayout.SetSnapsSizes(this, true);
        Loaded += (_, _) =>
        {
            Subscribe(Layout);
            _areItemsDirty = true;
            InvalidateArrange();
        };
        Unloaded += (_, _) => Subscribe(null);
        IsVisibleChanged += (_, _) =>
        {
            _areItemsDirty = true;
            UpdateEditing();
            InvalidateArrange();
        };
    }

    /// <summary>Layout-Modus und Speicher.</summary>
    public EditorLayoutViewModel? Layout
    {
        get => (EditorLayoutViewModel?)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    /// <summary>Bereich der Anordnung.</summary>
    public string Scope
    {
        get => (string)GetValue(ScopeProperty);
        set => SetValue(ScopeProperty, value);
    }

    /// <summary>Akzentfarbe.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    private bool IsEditing => IsVisible && Layout?.IsLayoutMode == true;

    /// <summary>Aktuelles Rechteck eines Kastens (für das Ziehen).</summary>
    internal Rect RectOf(FrameworkElement element)
    {
        string? id = IdOf(element);
        return id is not null && _working is not null && _working.TryGetValue(id, out Rect rect) ? rect : Rect.Empty;
    }

    /// <summary>Neues Rechteck eines Kastens setzen (am Raster eingerastet).</summary>
    internal void MoveItem(FrameworkElement element, Rect rect)
    {
        if (IdOf(element) is not { } id || _working is null)
        {
            return;
        }

        double width = Math.Max(MinimumItemSize, Snap(rect.Width));
        double height = Math.Max(MinimumItemSize, Snap(rect.Height));
        Rect snapped = new(Math.Max(0, Snap(rect.X)), Math.Max(0, Snap(rect.Y)), width, height);
        if (_working.TryGetValue(id, out Rect previous) && previous == snapped)
        {
            return;
        }

        _working[id] = snapped;
        _isUnchangedCapture = false;
        InvalidateArrange();
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint) => base.MeasureOverride(new Size(snapDown(constraint.Width), snapDown(constraint.Height)));

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        // Die Ansicht bekommt eine Fläche in ganzen Rasterschritten: Auch Kästen, die den Rest füllen, enden auf einer Linie.
        Size childSize = Child?.DesiredSize ?? default;
        base.ArrangeOverride(new Size(Math.Max(snapDown(finalSize.Width), childSize.Width), Math.Max(snapDown(finalSize.Height), childSize.Height)));
        if (!_isApplying)
        {
            _isApplying = true;
            try
            {
                ApplyLayout();
            }
            finally
            {
                _isApplying = false;
            }
        }

        return finalSize;
    }

    private static double snapDown(double length) => double.IsFinite(length) ? EditorLayoutViewModel.SnapDown(length) : length;

    private static double Snap(double value) => EditorLayoutViewModel.Snap(value);

    private static Dictionary<string, Rect>? ToDictionary(IReadOnlyList<EditorLayoutItem>? items)
        => items?.ToDictionary(item => item.Id, item => new Rect(item.X, item.Y, item.Width, item.Height), StringComparer.Ordinal);

    private static double SnapUp(double value) => EditorLayoutViewModel.SnapUp(value);

    private static void OnLayoutChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        FreeLayoutHost host = (FreeLayoutHost)owner;
        if (host.IsLoaded)
        {
            host.Subscribe(e.NewValue as EditorLayoutViewModel);
        }
    }

    private static void OnScopeChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) => ((FreeLayoutHost)owner).SwitchScope();

    private string? IdOf(FrameworkElement element)
    {
        foreach ((FrameworkElement item, string id) in _items)
        {
            if (ReferenceEquals(item, element))
            {
                return id;
            }
        }

        return null;
    }

    private void Subscribe(EditorLayoutViewModel? layout)
    {
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged -= OnLayoutPropertyChanged;
            _subscribed.LayoutModeEnding -= OnLayoutModeEnding;
            _subscribed.ResetRequested -= OnResetRequested;
        }

        _subscribed = layout;
        if (layout is not null)
        {
            layout.PropertyChanged += OnLayoutPropertyChanged;
            layout.LayoutModeEnding += OnLayoutModeEnding;
            layout.ResetRequested += OnResetRequested;
            SwitchScope();
        }
    }

    private void OnLayoutPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorLayoutViewModel.IsLayoutMode))
        {
            UpdateEditing();
        }
    }

    // Modus wird verlassen: Anordnung des sichtbaren Reiters speichern.
    private void OnLayoutModeEnding(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            return;
        }

        if (_isUnchangedCapture)
        {
            // Nichts verschoben: Die Ansicht ordnet sich weiter selbst an und folgt der Fenstergröße.
            _working = null;
            _isUnchangedCapture = false;
            RestoreAll();
            return;
        }

        SaveWorking();
    }

    private void OnResetRequested(object? sender, EventArgs e)
    {
        if (!IsVisible || Layout is not { } layout)
        {
            return;
        }

        layout.Clear(_activeScope);
        _isUnchangedCapture = false;
        _working = ToDictionary(layout.DefaultFor(_activeScope));
        RestoreAll();
        _needsCapture = IsEditing && _working is null;
        InvalidateArrange();
    }

    private void SaveWorking()
    {
        if (Layout is { } layout && _working is not null && !_isUnchangedCapture && _activeScope.Length > 0)
        {
            layout.Save(_activeScope, [.. _working.Select(pair => new EditorLayoutItem
            {
                Id = pair.Key,
                X = pair.Value.X,
                Y = pair.Value.Y,
                Width = pair.Value.Width,
                Height = pair.Value.Height,
            })]);
        }
    }

    // Anderer Reiter, andere Stufe oder anderes Modell: bisherige Anordnung sichern (im Modus), neue laden.
    private void SwitchScope()
    {
        if (Layout is not { } layout)
        {
            return;
        }

        string scope = Scope ?? string.Empty;
        if (scope == _activeScope && _working is not null)
        {
            return;
        }

        if (IsEditing && _activeScope.Length > 0 && scope != _activeScope)
        {
            SaveWorking();
        }

        _activeScope = scope;
        _isUnchangedCapture = false;
        // Eigene Anordnung, sonst die eingebaute Standardanordnung, sonst die automatische.
        IReadOnlyList<EditorLayoutItem>? stored = scope.Length > 0 ? layout.Load(scope) : null;
        _mustCheckStoredIds = stored is not null;
        _working = ToDictionary(stored ?? (scope.Length > 0 ? layout.DefaultFor(scope) : null));
        RestoreAll();
        _areItemsDirty = true;
        _needsCapture = IsEditing && _working is null;
        UpdateEditing();
        InvalidateArrange();
    }

    private void UpdateEditing()
    {
        if (IsEditing && _working is null)
        {
            _needsCapture = true;
        }

        RefreshAdorners();
        InvalidateArrange();
    }

    private void RefreshAdorners()
    {
        AdornerLayer? layer = AdornerLayer;
        if (layer is null)
        {
            return;
        }

        foreach (FreeLayoutItemAdorner adorner in _adorners.Values)
        {
            layer.Remove(adorner);
        }

        _adorners.Clear();
        if (_gridAdorner is not null)
        {
            layer.Remove(_gridAdorner);
            _gridAdorner = null;
        }

        if (!IsEditing || Child is not UIElement child)
        {
            return;
        }

        _gridAdorner = new FreeLayoutGridAdorner(child, Accent);
        layer.Add(_gridAdorner);
        foreach ((FrameworkElement element, string _) in _items)
        {
            if (element.IsVisible)
            {
                FreeLayoutItemAdorner adorner = new(element, this, Accent);
                _adorners[element] = adorner;
                layer.Add(adorner);
            }
        }
    }

    private void ApplyLayout()
    {
        if (Layout is null || !IsVisible || Child is null)
        {
            return;
        }

        if (_areItemsDirty || _items.Any(item => !IsAncestorOf(item.Element)))
        {
            RebuildItems();
        }

        // Eine gespeicherte Anordnung, deren Kästen es nicht mehr gibt (ältere Kennungen), gilt nicht mehr.
        if (_mustCheckStoredIds && _items.Count > 0)
        {
            _mustCheckStoredIds = false;
            // Ebenso eine Anordnung, die Kästen noch über ihre Lage im Fenster kennt („0/1/2“), die es so nicht mehr gibt –
            // etwa nachdem eine Seite umgebaut wurde: Sonst lägen alte und neue Kästen durcheinander.
            if (_working is not null && (!_items.Any(item => item.Element.IsVisible && _working.ContainsKey(item.Id)) || HasOrphanedPathIds(_working)))
            {
                _working = ToDictionary(Layout.DefaultFor(_activeScope));
                _needsCapture = IsEditing && _working is null;
            }
        }

        if (_needsCapture)
        {
            // Erster Layout-Modus in diesem Reiter: die heutige Anordnung als Ausgangspunkt übernehmen.
            _needsCapture = false;
            _working = CaptureNatural();
            _isUnchangedCapture = true;
            RefreshAdorners();
        }

        if (_working is null)
        {
            return;
        }

        double maxBottom = 0;
        double maxRight = 0;
        foreach ((FrameworkElement element, string id) in _items)
        {
            if (element.IsVisible && _working.TryGetValue(id, out Rect stored))
            {
                maxBottom = Math.Max(maxBottom, stored.Bottom);
                maxRight = Math.Max(maxRight, stored.Right);
            }
        }

        // Kästen ohne gespeicherten Platz (z. B. neu auf dieser Stufe) kommen in Reihen darunter.
        double spillX = 0;
        double spillY = maxBottom > 0 ? SnapUp(maxBottom) + Grid : 0;
        double rowHeight = 0;
        double availableWidth = Math.Max(ActualWidth, 400);
        foreach ((FrameworkElement element, string id) in _items)
        {
            if (!element.IsVisible)
            {
                continue;
            }

            if (!_working.TryGetValue(id, out Rect rect))
            {
                double width = SnapUp(Math.Max(MinimumItemSize, element.ActualWidth));
                double height = SnapUp(Math.Max(MinimumItemSize, element.ActualHeight));
                if (spillX > 0 && spillX + width > availableWidth)
                {
                    spillX = 0;
                    spillY += rowHeight + Grid;
                    rowHeight = 0;
                }

                rect = new Rect(spillX, spillY, width, height);
                spillX += width + Grid;
                rowHeight = Math.Max(rowHeight, height);
                if (IsEditing)
                {
                    _working[id] = rect;
                }
            }

            Place(element, rect);
            maxBottom = Math.Max(maxBottom, rect.Bottom);
            maxRight = Math.Max(maxRight, rect.Right);
        }

        // Der Bereich wächst mit, damit sich alles erreichen (und scrollen) lässt.
        double minimumHeight = maxBottom;
        if (Math.Abs(MinHeight - minimumHeight) > 0.5)
        {
            MinHeight = minimumHeight;
        }

        double minimumWidth = maxRight;
        if (Math.Abs(MinWidth - minimumWidth) > 0.5)
        {
            MinWidth = minimumWidth;
        }

        AdornerLayer?.Update();
    }

    // Kasten an seinen Platz: feste Größe, im Fluss ohne Platzbedarf (negative Ränder), verschoben an die Stelle.
    private void Place(FrameworkElement element, Rect rect)
    {
        if (element.GetValue(SavedStateProperty) is not ItemState)
        {
            element.SetValue(SavedStateProperty, new ItemState(
                element.ReadLocalValue(WidthProperty), element.ReadLocalValue(HeightProperty), element.ReadLocalValue(MarginProperty),
                element.ReadLocalValue(RenderTransformProperty), element.ReadLocalValue(HorizontalAlignmentProperty),
                element.ReadLocalValue(VerticalAlignmentProperty), element.ReadLocalValue(ClipToBoundsProperty), new TranslateTransform(),
                element.ReadLocalValue(MinWidthProperty), element.ReadLocalValue(MaxWidthProperty),
                element.ReadLocalValue(MinHeightProperty), element.ReadLocalValue(MaxHeightProperty)));
        }

        ItemState state = (ItemState)element.GetValue(SavedStateProperty);

        // Frei einstellbar: Grenzen der Ansicht (MinWidth/MaxWidth …) gelten in der eigenen Anordnung nicht.
        SetIfDifferent(element, MinWidthProperty, 0.0);
        SetIfDifferent(element, MinHeightProperty, 0.0);
        SetIfDifferent(element, MaxWidthProperty, double.PositiveInfinity);
        SetIfDifferent(element, MaxHeightProperty, double.PositiveInfinity);
        SetIfDifferent(element, WidthProperty, rect.Width);
        SetIfDifferent(element, HeightProperty, rect.Height);
        Thickness collapsed = new(0, 0, -rect.Width, -rect.Height);
        if (element.Margin != collapsed)
        {
            element.Margin = collapsed;
        }

        if (element.HorizontalAlignment != HorizontalAlignment.Left)
        {
            element.HorizontalAlignment = HorizontalAlignment.Left;
        }

        if (element.VerticalAlignment != VerticalAlignment.Top)
        {
            element.VerticalAlignment = VerticalAlignment.Top;
        }

        if (!element.ClipToBounds)
        {
            element.ClipToBounds = true;
        }

        if (!ReferenceEquals(element.RenderTransform, state.Translate))
        {
            element.RenderTransform = state.Translate;
        }

        // Natürliche Lage = heutige Lage ohne die eigene Verschiebung.
        Point current = element.TransformToAncestor(this).Transform(new Point(0, 0));
        double naturalX = current.X - state.Translate.X;
        double naturalY = current.Y - state.Translate.Y;
        double offsetX = rect.X - naturalX;
        double offsetY = rect.Y - naturalY;
        if (Math.Abs(state.Translate.X - offsetX) > 0.01)
        {
            state.Translate.X = offsetX;
        }

        if (Math.Abs(state.Translate.Y - offsetY) > 0.01)
        {
            state.Translate.Y = offsetY;
        }
    }

    private bool HasOrphanedPathIds(Dictionary<string, Rect> stored)
        => stored.Keys.Any(id => IsPathId(id) && !_items.Any(item => string.Equals(item.Id, id, StringComparison.Ordinal)));

    /// <summary>True für eine Kennung, die aus der Lage im Fenster entstand („0“, „0/1/2“) statt fest vergeben zu sein.</summary>
    internal static bool IsPathId(string id)
        => id.Length > 0 && id[0] == '0' && id.All(character => character == '/' || char.IsAsciiDigit(character));

    private static void SetIfDifferent(FrameworkElement element, DependencyProperty property, double value)
    {
        if (element.GetValue(property) is not double current || double.IsNaN(current) || (double.IsInfinity(value) ? !double.IsInfinity(current) : Math.Abs(current - value) > 0.01))
        {
            element.SetValue(property, value);
        }
    }

    private static void Restore(FrameworkElement element)
    {
        if (element.GetValue(SavedStateProperty) is not ItemState state)
        {
            return;
        }

        RestoreValue(element, WidthProperty, state.Width);
        RestoreValue(element, HeightProperty, state.Height);
        RestoreValue(element, MarginProperty, state.Margin);
        RestoreValue(element, RenderTransformProperty, state.RenderTransform);
        RestoreValue(element, HorizontalAlignmentProperty, state.HorizontalAlignment);
        RestoreValue(element, VerticalAlignmentProperty, state.VerticalAlignment);
        RestoreValue(element, ClipToBoundsProperty, state.ClipToBounds);
        RestoreValue(element, MinWidthProperty, state.MinWidth);
        RestoreValue(element, MaxWidthProperty, state.MaxWidth);
        RestoreValue(element, MinHeightProperty, state.MinHeight);
        RestoreValue(element, MaxHeightProperty, state.MaxHeight);
        element.ClearValue(SavedStateProperty);
    }

    private static void RestoreValue(FrameworkElement element, DependencyProperty property, object localValue)
    {
        if (localValue == DependencyProperty.UnsetValue)
        {
            element.ClearValue(property);
        }
        else
        {
            element.SetValue(property, localValue);
        }
    }

    private void RestoreAll()
    {
        foreach ((FrameworkElement element, string _) in _items)
        {
            Restore(element);
        }

        ClearValue(MinHeightProperty);
        ClearValue(MinWidthProperty);
    }

    // Heutige Anordnung der sichtbaren Kästen, auf das Raster gelegt.
    private Dictionary<string, Rect> CaptureNatural()
    {
        Dictionary<string, Rect> captured = new(StringComparer.Ordinal);
        foreach ((FrameworkElement element, string id) in _items)
        {
            if (!element.IsVisible)
            {
                continue;
            }

            Point position = element.TransformToAncestor(this).Transform(new Point(0, 0));
            double left = Math.Max(0, Snap(position.X));
            double top = Math.Max(0, Snap(position.Y));
            // Jede Kante für sich gerundet: Kästen, die auf dem Raster liegen, bleiben auf den Punkt, wo und wie groß sie sind.
            captured[id] = new Rect(left, top, Math.Max(MinimumItemSize, Snap(position.X + element.ActualWidth) - left), Math.Max(MinimumItemSize, Snap(position.Y + element.ActualHeight) - top));
        }

        return captured;
    }

    // Alle Kästen unter diesem Bereich (äußerste; verschachtelte zählen zu ihrem Kasten), Kennung = Lage im Baum.
    private void RebuildItems()
    {
        _areItemsDirty = false;
        List<(FrameworkElement, string)> previous = [.. _items];
        _items.Clear();
        if (Child is DependencyObject child)
        {
            Collect(child, "0");
        }

        foreach ((FrameworkElement element, string _) in previous)
        {
            if (!_items.Any(item => ReferenceEquals(item.Element, element)))
            {
                Restore(element);
            }
        }

        if (IsEditing)
        {
            RefreshAdorners();
        }
    }

    private void Collect(DependencyObject parent, string path)
    {
        if (parent is FrameworkElement element && FreeLayout.GetIsItem(element))
        {
            _items.Add((element, FreeLayout.GetId(element) ?? path));
            return;
        }

        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int index = 0; index < count; index++)
        {
            Collect(VisualTreeHelper.GetChild(parent, index), path + "/" + index.ToString(CultureInfo.InvariantCulture));
        }
    }

    private sealed record ItemState(object Width, object Height, object Margin, object RenderTransform, object HorizontalAlignment,
        object VerticalAlignment, object ClipToBounds, TranslateTransform Translate, object MinWidth, object MaxWidth, object MinHeight,
        object MaxHeight);
}

/// <summary>Raster 10 × 10 px über dem Reiter im Layout-Modus; jede fünfte Linie ist kräftiger.</summary>
internal sealed class FreeLayoutGridAdorner : Adorner
{
    private const int StrongLineInterval = 5;

    private readonly Pen _line;
    private readonly Pen _strongLine;

    public FreeLayoutGridAdorner(UIElement adornedElement, Brush accent)
        : base(adornedElement)
    {
        IsHitTestVisible = false;
        _line = createPen(accent, 0.08);
        _strongLine = createPen(accent, 0.2);
    }

    private static Pen createPen(Brush accent, double opacity)
    {
        Brush brush = accent.CloneCurrentValue();
        brush.Opacity = opacity;
        brush.Freeze();
        Pen pen = new(brush, 1.0);
        pen.Freeze();
        return pen;
    }

    private Pen penFor(int lineIndex) => lineIndex % StrongLineInterval == 0 ? _strongLine : _line;

    protected override void OnRender(DrawingContext drawingContext)
    {
        Size size = AdornedElement.RenderSize;
        double width = Math.Max(size.Width, ((FrameworkElement)AdornedElement).ActualWidth);
        double height = Math.Max(size.Height, ((FrameworkElement)AdornedElement).ActualHeight);
        if (VisualTreeHelper.GetParent(AdornedElement) is FreeLayoutHost host)
        {
            width = Math.Max(width, host.ActualWidth);
            height = Math.Max(height, host.ActualHeight);
        }

        for (int column = 0; column * EditorLayoutViewModel.GridSize <= width; column++)
        {
            double lineX = (column * EditorLayoutViewModel.GridSize) + 0.5;
            drawingContext.DrawLine(penFor(column), new Point(lineX, 0), new Point(lineX, height));
        }

        for (int row = 0; row * EditorLayoutViewModel.GridSize <= height; row++)
        {
            double lineY = (row * EditorLayoutViewModel.GridSize) + 0.5;
            drawingContext.DrawLine(penFor(row), new Point(0, lineY), new Point(width, lineY));
        }
    }
}

/// <summary>Gestrichelter Rand mit Griffen: Ziehen innen verschiebt, an Ecken und Seiten ändert die Größe.</summary>
internal sealed class FreeLayoutItemAdorner : Adorner
{
    private const double EdgeWidth = 8.0;
    private const double HandleSize = 7.0;

    private readonly FreeLayoutHost _host;
    private readonly Pen _dashed;
    private readonly Brush _accent;
    private readonly Brush _fill;
    private Edges _dragEdges;
    private Point _dragStart;
    private Rect _startRect;
    private bool _isDragging;

    public FreeLayoutItemAdorner(FrameworkElement adornedElement, FreeLayoutHost host, Brush accent)
        : base(adornedElement)
    {
        _host = host;
        _accent = accent;
        _dashed = new Pen(accent, 1.5) { DashStyle = new DashStyle([4.0, 3.0], 0) };
        _dashed.Freeze();
        Brush fill = accent.CloneCurrentValue();
        fill.Opacity = 0.06;
        fill.Freeze();
        _fill = fill;
        Cursor = Cursors.SizeAll;
    }

    [Flags]
    private enum Edges
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8,
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        Rect bounds = new(AdornedElement.RenderSize);

        // Fläche (fängt die Maus, Bedienelemente des Kastens ruhen im Layout-Modus), Rand und Griffe.
        drawingContext.DrawRectangle(_fill, null, bounds);
        drawingContext.DrawRectangle(null, _dashed, new Rect(bounds.X + 0.75, bounds.Y + 0.75, Math.Max(0, bounds.Width - 1.5), Math.Max(0, bounds.Height - 1.5)));
        foreach (Point point in (Point[])[bounds.TopLeft, bounds.TopRight, bounds.BottomLeft, bounds.BottomRight,
            new(bounds.Left + (bounds.Width / 2), bounds.Top), new(bounds.Left + (bounds.Width / 2), bounds.Bottom),
            new(bounds.Left, bounds.Top + (bounds.Height / 2)), new(bounds.Right, bounds.Top + (bounds.Height / 2))])
        {
            drawingContext.DrawRectangle(_accent, null, new Rect(point.X - (HandleSize / 2), point.Y - (HandleSize / 2), HandleSize, HandleSize));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_isDragging)
        {
            Cursor = CursorFor(EdgesAt(e.GetPosition(this)));
            return;
        }

        Vector delta = e.GetPosition(_host) - _dragStart;
        Rect rect = _startRect;
        if (_dragEdges == Edges.None)
        {
            rect.Offset(delta);
        }
        else
        {
            double left = rect.Left;
            double top = rect.Top;
            double right = rect.Right;
            double bottom = rect.Bottom;
            if (_dragEdges.HasFlag(Edges.Left))
            {
                left = Math.Min(right - 40, left + delta.X);
            }

            if (_dragEdges.HasFlag(Edges.Right))
            {
                right = Math.Max(left + 40, right + delta.X);
            }

            if (_dragEdges.HasFlag(Edges.Top))
            {
                top = Math.Min(bottom - 40, top + delta.Y);
            }

            if (_dragEdges.HasFlag(Edges.Bottom))
            {
                bottom = Math.Max(top + 40, bottom + delta.Y);
            }

            // Am Raster einrasten: die gezogenen Kanten, die festen bleiben stehen.
            left = EditorLayoutViewModel.Snap(left);
            top = EditorLayoutViewModel.Snap(top);
            right = EditorLayoutViewModel.Snap(right);
            bottom = EditorLayoutViewModel.Snap(bottom);
            rect = new Rect(new Point(left, top), new Point(right, bottom));
        }

        _host.MoveItem((FrameworkElement)AdornedElement, rect);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _startRect = _host.RectOf((FrameworkElement)AdornedElement);
        if (_startRect.IsEmpty)
        {
            return;
        }

        _dragEdges = EdgesAt(e.GetPosition(this));
        _dragStart = e.GetPosition(_host);
        _isDragging = true;
        CaptureMouse();
        e.Handled = true;
    }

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

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _isDragging = false;
    }

    private static Cursor CursorFor(Edges edges) => edges switch
    {
        Edges.Left or Edges.Right => Cursors.SizeWE,
        Edges.Top or Edges.Bottom => Cursors.SizeNS,
        Edges.Left | Edges.Top or Edges.Right | Edges.Bottom => Cursors.SizeNWSE,
        Edges.Right | Edges.Top or Edges.Left | Edges.Bottom => Cursors.SizeNESW,
        _ => Cursors.SizeAll,
    };

    private Edges EdgesAt(Point position)
    {
        Size size = AdornedElement.RenderSize;
        Edges edges = Edges.None;
        if (position.X <= EdgeWidth)
        {
            edges |= Edges.Left;
        }
        else if (position.X >= size.Width - EdgeWidth)
        {
            edges |= Edges.Right;
        }

        if (position.Y <= EdgeWidth)
        {
            edges |= Edges.Top;
        }
        else if (position.Y >= size.Height - EdgeWidth)
        {
            edges |= Edges.Bottom;
        }

        return edges;
    }
}
