using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>Mixer-Ansicht mit Kanalzügen und Master.</summary>
public partial class MixerView : UserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    /// <summary>Kompakte Darstellung im Dock (ohne Eingang, Inserts und Ausgang).</summary>
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(MixerView), new PropertyMetadata(false));

    /// <summary>Länge der Fader und Meter in Pixeln.</summary>
    public static readonly DependencyProperty FaderLengthProperty = DependencyProperty.Register(
        nameof(FaderLength), typeof(double), typeof(MixerView), new PropertyMetadata(220.0));

    /// <summary>Erzeugt die Ansicht.</summary>
    public MixerView()
    {
        InitializeComponent();
        SizeChanged += OnSizeChanged;
    }

    /// <summary>Kompakte Darstellung im Dock.</summary>
    /// <summary>Der Abschnitt „Eingang“ hat Platz (von der Höhe abhängig).</summary>
    public static readonly DependencyProperty ShowsInputProperty = DependencyProperty.Register(
        nameof(ShowsInput), typeof(bool), typeof(MixerView), new PropertyMetadata(false));

    /// <summary>Die Send-Regler haben Platz.</summary>
    public static readonly DependencyProperty ShowsSendsProperty = DependencyProperty.Register(
        nameof(ShowsSends), typeof(bool), typeof(MixerView), new PropertyMetadata(true));

    /// <summary>Die Effekt-Steckplätze haben Platz.</summary>
    public static readonly DependencyProperty ShowsEffectsProperty = DependencyProperty.Register(
        nameof(ShowsEffects), typeof(bool), typeof(MixerView), new PropertyMetadata(true));

    /// <summary>Der Abschnitt „Eingang“ hat Platz.</summary>
    public bool ShowsInput
    {
        get => (bool)GetValue(ShowsInputProperty);
        set => SetValue(ShowsInputProperty, value);
    }

    /// <summary>Die Send-Regler haben Platz.</summary>
    public bool ShowsSends
    {
        get => (bool)GetValue(ShowsSendsProperty);
        set => SetValue(ShowsSendsProperty, value);
    }

    /// <summary>Die Effekt-Steckplätze haben Platz.</summary>
    public bool ShowsEffects
    {
        get => (bool)GetValue(ShowsEffectsProperty);
        set => SetValue(ShowsEffectsProperty, value);
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    /// <summary>Länge der Fader und Meter.</summary>
    public double FaderLength
    {
        get => (double)GetValue(FaderLengthProperty);
        set => SetValue(FaderLengthProperty, value);
    }

    // Verteilt die Höhe eines Kanalzugs: Stumm/Solo, Pan, Anzeigen und Namensschild stehen immer; der Fader bekommt
    // mindestens seine Grundlänge, dann kommen – je nach Platz – Sends, Effekt-Steckplätze und der Eingang dazu, und
    // was übrig ist, verlängert den Fader (wie im Entwurf bis 320 px). So ist nie etwas abgeschnitten.
    private void OnSizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        // 24 px Rand um die Kanalzüge, 2 px Kontur.
        double available = sizeChangedEventArguments.NewSize.Height - 26.0;
        bool showsInput = false;
        bool showsSends = true;
        double effects;
        double length;
        if (IsCompact)
        {
            // Farbleiste, Pan, Stumm/Solo, Anzeige, Namensschild.
            double free = available - 145.0;
            showsSends = free >= 120.0 + 56.0;
            free -= showsSends ? 56.0 : 0.0;
            effects = free >= 180.0 + 59.0 ? 59.0 : free >= 150.0 + 37.0 ? 37.0 : 0.0;
            length = Math.Clamp(free - effects, 60.0, 220.0);
        }
        else
        {
            // Kopf, Sends, Pan, Ausgang, Stumm/Solo, Anzeigen, Namensschild.
            double free = available - 341.0;
            showsInput = free >= 48.0 + 116.0 + 200.0;
            free -= showsInput ? 48.0 : 0.0;
            effects = free >= 116.0 + 200.0 ? 116.0 : free >= 94.0 + 170.0 ? 94.0 : free >= 72.0 + 150.0 ? 72.0 : free >= 50.0 + 125.0 ? 50.0 : 0.0;
            length = Math.Clamp(free - effects, 125.0, 320.0);
        }

        SetCurrentValue(ShowsInputProperty, showsInput);
        SetCurrentValue(ShowsSendsProperty, showsSends);
        SetCurrentValue(ShowsEffectsProperty, effects > 0.0);
        SetCurrentValue(FaderLengthProperty, Math.Round(length));
    }

    // Klick irgendwo auf den Kanalzug wählt die Spur (Regler bleiben bedienbar, das Ereignis wird nicht verbraucht).
    private void TrackStrip_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (sender is FrameworkElement { DataContext: TrackViewModel track } && DataContext is MainViewModel mainViewModel)
        {
            mainViewModel.SelectTrack(track);
        }

        TrackMove.Press(sender, mouseButtonEventArguments);
    }

    // Kanalzüge per Ziehen umordnen (gemeinsame Geste mit dem Arrangement); im Mixer bleibt der Ausgang, wie er ist.
    private Controls.TrackMoveGesture TrackMove => _trackMove ??= new Controls.TrackMoveGesture(
        this, () => DataContext as MainViewModel, () => TrackStripsList, () => TrackStripsScroller, isVertical: false, adoptRouting: false);

    private Controls.TrackMoveGesture? _trackMove;

    private void TrackStrip_MouseMove(object sender, MouseEventArgs mouseEventArguments) => TrackMove.Move(sender, mouseEventArguments);

    private void TrackStrip_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs mouseButtonEventArguments) => TrackMove.Release(sender, mouseButtonEventArguments);

    private void TrackStrip_LostMouseCapture(object sender, MouseEventArgs mouseEventArguments) => TrackMove.LostCapture();

    // Master und Hall/Echo: Klick zeigt deren Geräte-Kette (unter dem Mixer bzw. im Dock-Reiter Geräte).
    private void MasterStrip_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (DataContext is MainViewModel { Devices: { } devices } mainViewModel)
        {
            mainViewModel.SelectMixerChannel(devices.MasterTarget);
        }
    }

    private void ReturnBusStrip_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (sender is FrameworkElement { DataContext: ReturnBusChannelViewModel { DeviceTarget: { } target } } && DataContext is MainViewModel mainViewModel)
        {
            mainViewModel.SelectMixerChannel(target);
        }
    }

    // Gruppenbus: Klick irgendwo auf den Kanalzug zeigt seine Effekte in der Geräte-Kette (Regler bleiben bedienbar).
    private void GroupBusStrip_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (sender is FrameworkElement { DataContext: GroupBusChannelViewModel { DeviceTarget: { } target } } && DataContext is MainViewModel mainViewModel)
        {
            mainViewModel.SelectMixerChannel(target);
        }
    }

    // Platz für Effekt-Steckplätze: je Zeile 22 px, 2 px Kanten der Mulde; die letzte Zeile gehört „+ Effekte“.
    private void EffectsArea_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArguments)
    {
        if (sender is FrameworkElement { DataContext: TrackViewModel track })
        {
            track.MixerEffectCapacity = Math.Max(0, (int)Math.Floor((sizeChangedEventArguments.NewSize.Height - 2.0) / 22.0) - 1);
        }
    }
}
