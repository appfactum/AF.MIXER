using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schiebeschalter mit drei Stellungen (z. B. Hell · System · Dunkel). Klick auf eine Stellung, Ziehen des Knopfs,
/// Pfeiltasten oder Mausrad wählen. Die Symbole kommen aus <see cref="FirstGlyph"/>, <see cref="SecondGlyph"/>,
/// <see cref="ThirdGlyph"/>; Aussehen und Maße im Stil <c>TriStateSwitch</c> (Themes/Chrome.xaml).
/// Im Template werden <c>PART_Thumb</c> (bewegter Knopf) und <c>PART_Track</c> (Bahn) erwartet.
/// </summary>
public class TriStateSwitch : WpfControl
{
    /// <summary>Gewählte Stellung 0, 1 oder 2.</summary>
    public static readonly StyledProperty<int> SelectedIndexProperty = DependencyProperty.Register<TriStateSwitch, int>(
        nameof(SelectedIndex), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedIndexChanged, CoerceSelectedIndex));

    /// <summary>Symbol der ersten Stellung.</summary>
    public static readonly StyledProperty<string> FirstGlyphProperty = DependencyProperty.Register<TriStateSwitch, string>(nameof(FirstGlyph), new PropertyMetadata(string.Empty));

    /// <summary>Symbol der zweiten Stellung.</summary>
    public static readonly StyledProperty<string> SecondGlyphProperty = DependencyProperty.Register<TriStateSwitch, string>(nameof(SecondGlyph), new PropertyMetadata(string.Empty));

    /// <summary>Symbol der dritten Stellung.</summary>
    public static readonly StyledProperty<string> ThirdGlyphProperty = DependencyProperty.Register<TriStateSwitch, string>(nameof(ThirdGlyph), new PropertyMetadata(string.Empty));

    /// <summary>Dauer der Knopfbewegung.</summary>
    public static readonly StyledProperty<Duration> AnimationDurationProperty = DependencyProperty.Register<TriStateSwitch, Duration>(
        nameof(AnimationDuration), new PropertyMetadata(new Duration(TimeSpan.FromMilliseconds(140))));

    private const string ThumbPartName = "PART_Thumb";
    private const string TrackPartName = "PART_Track";
    private const int PositionCount = 3;

    private readonly TranslateTransform _thumbTranslation = new();
    private FrameworkElement? _thumbElement;
    private FrameworkElement? _trackElement;
    private bool _isDragging;

    static TriStateSwitch()
    {
        FocusableProperty.OverrideDefaultValue<TriStateSwitch>(true);
    }

    /// <summary>Erzeugt den Schalter und weist den Stil aus dem Design-System zu.</summary>
    public TriStateSwitch()
    {
        SetResourceReference(ThemeProperty, "TriStateSwitch");
        SizeChanged += (_, _) => MoveThumb(animate: false);
    }

    /// <summary>Gewählte Stellung 0, 1 oder 2.</summary>
    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Symbol der ersten Stellung.</summary>
    public string FirstGlyph
    {
        get => (string)GetValue(FirstGlyphProperty);
        set => SetValue(FirstGlyphProperty, value);
    }

    /// <summary>Symbol der zweiten Stellung.</summary>
    public string SecondGlyph
    {
        get => (string)GetValue(SecondGlyphProperty);
        set => SetValue(SecondGlyphProperty, value);
    }

    /// <summary>Symbol der dritten Stellung.</summary>
    public string ThirdGlyph
    {
        get => (string)GetValue(ThirdGlyphProperty);
        set => SetValue(ThirdGlyphProperty, value);
    }

    /// <summary>Dauer der Knopfbewegung.</summary>
    public Duration AnimationDuration
    {
        get => (Duration)GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _thumbElement = e.NameScope.Find(ThumbPartName) as FrameworkElement;
        _trackElement = e.NameScope.Find(TrackPartName) as FrameworkElement;
        if (_thumbElement is not null)
        {
            _thumbElement.RenderTransform = _thumbTranslation;
        }

        MoveThumb(animate: false);
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new TriStateSwitchAutomationPeer(this);

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs eventArguments)
    {
        base.OnMouseLeftButtonDown(eventArguments);
        Focus();
        _isDragging = CaptureMouse();
        SelectedIndex = PositionAt(eventArguments.GetPosition(TrackOrSelf).X);
        eventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs eventArguments)
    {
        base.OnMouseMove(eventArguments);
        if (_isDragging)
        {
            SelectedIndex = PositionAt(eventArguments.GetPosition(TrackOrSelf).X);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs eventArguments)
    {
        base.OnMouseLeftButtonUp(eventArguments);
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            eventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs eventArguments)
    {
        base.OnMouseWheel(eventArguments);
        SelectedIndex += eventArguments.Delta > 0 ? -1 : 1;
        eventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs eventArguments)
    {
        base.OnKeyDown(eventArguments);
        switch (eventArguments.Key)
        {
            case Key.Left:
                SelectedIndex--;
                eventArguments.Handled = true;
                break;
            case Key.Right:
                SelectedIndex++;
                eventArguments.Handled = true;
                break;
            case Key.Space or Key.Enter:
                SelectedIndex = (SelectedIndex + 1) % PositionCount;
                eventArguments.Handled = true;
                break;
        }
    }

    private FrameworkElement TrackOrSelf => _trackElement ?? this;

    private static object CoerceSelectedIndex(DependencyObject owner, object? baseValue) => Math.Clamp((int)baseValue!, 0, PositionCount - 1);

    private static void OnSelectedIndexChanged(DependencyObject owner, DependencyPropertyChangedEventArgs changeArguments)
    {
        TriStateSwitch triStateSwitch = (TriStateSwitch)owner;
        triStateSwitch.MoveThumb(animate: true);
        if (Avalonia.Automation.Peers.ControlAutomationPeer.FromElement(triStateSwitch) is TriStateSwitchAutomationPeer automationPeer)
        {
            automationPeer.RaiseValueChanged((int)changeArguments.OldValue!, (int)changeArguments.NewValue!);
        }
    }

    private int PositionAt(double horizontalPosition)
    {
        double positionWidth = Math.Max(1.0, TrackOrSelf.ActualWidth / PositionCount);
        return Math.Clamp((int)(horizontalPosition / positionWidth), 0, PositionCount - 1);
    }

    private void MoveThumb(bool animate)
    {
        if (_thumbElement is null)
        {
            return;
        }

        double positionWidth = TrackOrSelf.ActualWidth / PositionCount;
        double targetOffset = (positionWidth * SelectedIndex) + ((positionWidth - _thumbElement.ActualWidth) / 2.0);
        if (animate && AnimationDuration.HasTimeSpan && AnimationDuration.TimeSpan > TimeSpan.Zero && IsLoaded)
        {
            DoubleAnimation slideAnimation = new(targetOffset, AnimationDuration) { EasesOut = true };
            _thumbTranslation.BeginAnimation(TranslateTransform.XProperty, slideAnimation);
        }
        else
        {
            _thumbTranslation.BeginAnimation(TranslateTransform.XProperty, null);
            _thumbTranslation.X = targetOffset;
        }
    }

    // Bildschirmleser: der Schalter wird als Wert 0–2 mit Namen aus AutomationProperties.Name angesagt.
    private sealed class TriStateSwitchAutomationPeer(TriStateSwitch owner) : FrameworkElementAutomationPeer(owner), Avalonia.Automation.Provider.IRangeValueProvider
    {
        public bool IsReadOnly => false;

        public double LargeChange => 1;

        public double Maximum => PositionCount - 1;

        public double Minimum => 0;

        public double SmallChange => 1;

        public double Value => owner.SelectedIndex;

        public void SetValue(double value) => owner.SelectedIndex = (int)Math.Round(value);

        public void RaiseValueChanged(int oldIndex, int newIndex)
            => RaisePropertyChangedEvent(Avalonia.Automation.RangeValuePatternIdentifiers.ValueProperty, (double)oldIndex, (double)newIndex);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;

        protected override string GetClassNameCore() => nameof(TriStateSwitch);
    }
}
