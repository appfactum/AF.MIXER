using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schiebeschalter mit drei Stellungen (z. B. Hell · System · Dunkel). Klick auf eine Stellung, Ziehen des Knopfs,
/// Pfeiltasten oder Mausrad wählen. Die Symbole kommen aus <see cref="FirstGlyph"/>, <see cref="SecondGlyph"/>,
/// <see cref="ThirdGlyph"/>; Aussehen und Maße im Stil <c>TriStateSwitch</c> (Themes/Chrome.xaml).
/// Im Template werden <c>PART_Thumb</c> (bewegter Knopf) und <c>PART_Track</c> (Bahn) erwartet.
/// </summary>
[TemplatePart(Name = ThumbPartName, Type = typeof(FrameworkElement))]
[TemplatePart(Name = TrackPartName, Type = typeof(FrameworkElement))]
public class TriStateSwitch : Control
{
    /// <summary>Gewählte Stellung 0, 1 oder 2.</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex),
        typeof(int),
        typeof(TriStateSwitch),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedIndexChanged, CoerceSelectedIndex));

    /// <summary>Symbol der ersten Stellung.</summary>
    public static readonly DependencyProperty FirstGlyphProperty = DependencyProperty.Register(nameof(FirstGlyph), typeof(string), typeof(TriStateSwitch), new PropertyMetadata(string.Empty));

    /// <summary>Symbol der zweiten Stellung.</summary>
    public static readonly DependencyProperty SecondGlyphProperty = DependencyProperty.Register(nameof(SecondGlyph), typeof(string), typeof(TriStateSwitch), new PropertyMetadata(string.Empty));

    /// <summary>Symbol der dritten Stellung.</summary>
    public static readonly DependencyProperty ThirdGlyphProperty = DependencyProperty.Register(nameof(ThirdGlyph), typeof(string), typeof(TriStateSwitch), new PropertyMetadata(string.Empty));

    /// <summary>Dauer der Knopfbewegung.</summary>
    public static readonly DependencyProperty AnimationDurationProperty = DependencyProperty.Register(
        nameof(AnimationDuration), typeof(Duration), typeof(TriStateSwitch), new PropertyMetadata(new Duration(TimeSpan.FromMilliseconds(140))));

    private const string ThumbPartName = "PART_Thumb";
    private const string TrackPartName = "PART_Track";
    private const int PositionCount = 3;

    private readonly TranslateTransform _thumbTranslation = new();
    private FrameworkElement? _thumbElement;
    private FrameworkElement? _trackElement;
    private bool _isDragging;

    static TriStateSwitch()
    {
        FocusableProperty.OverrideMetadata(typeof(TriStateSwitch), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Erzeugt den Schalter und weist den Stil aus dem Design-System zu.</summary>
    public TriStateSwitch()
    {
        SetResourceReference(StyleProperty, "TriStateSwitch");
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
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _thumbElement = GetTemplateChild(ThumbPartName) as FrameworkElement;
        _trackElement = GetTemplateChild(TrackPartName) as FrameworkElement;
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

    private static object CoerceSelectedIndex(DependencyObject owner, object baseValue) => Math.Clamp((int)baseValue, 0, PositionCount - 1);

    private static void OnSelectedIndexChanged(DependencyObject owner, DependencyPropertyChangedEventArgs changeArguments)
    {
        TriStateSwitch triStateSwitch = (TriStateSwitch)owner;
        triStateSwitch.MoveThumb(animate: true);
        if (UIElementAutomationPeer.FromElement(triStateSwitch) is TriStateSwitchAutomationPeer automationPeer)
        {
            automationPeer.RaiseValueChanged((int)changeArguments.OldValue, (int)changeArguments.NewValue);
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
            DoubleAnimation slideAnimation = new(targetOffset, AnimationDuration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            _thumbTranslation.BeginAnimation(TranslateTransform.XProperty, slideAnimation);
        }
        else
        {
            _thumbTranslation.BeginAnimation(TranslateTransform.XProperty, null);
            _thumbTranslation.X = targetOffset;
        }
    }

    // Bildschirmleser: der Schalter wird als Wert 0–2 mit Namen aus AutomationProperties.Name angesagt.
    private sealed class TriStateSwitchAutomationPeer(TriStateSwitch owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider
    {
        public bool IsReadOnly => false;

        public double LargeChange => 1;

        public double Maximum => PositionCount - 1;

        public double Minimum => 0;

        public double SmallChange => 1;

        public double Value => owner.SelectedIndex;

        public void SetValue(double value) => owner.SelectedIndex = (int)Math.Round(value);

        public void RaiseValueChanged(int oldIndex, int newIndex)
            => RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, (double)oldIndex, (double)newIndex);

        public override object GetPattern(PatternInterface patternInterface)
            => patternInterface == PatternInterface.RangeValue ? this : base.GetPattern(patternInterface);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;

        protected override string GetClassNameCore() => nameof(TriStateSwitch);
    }
}
