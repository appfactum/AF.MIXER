using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using System.ComponentModel;

namespace System.Windows;

/// <summary>Rahmen eines Fensters.</summary>
public enum WindowStyle
{
    /// <summary>Kein Rahmen von Windows.</summary>
    None,

    /// <summary>Normaler Rahmen.</summary>
    SingleBorderWindow,
}

/// <summary>Größenänderung eines Fensters.</summary>
public enum ResizeMode
{
    /// <summary>Feste Größe ohne Knöpfe.</summary>
    NoResize,

    /// <summary>Nur minimieren.</summary>
    CanMinimize,

    /// <summary>Frei.</summary>
    CanResize,

    /// <summary>Frei, mit Griff unten rechts.</summary>
    CanResizeWithGrip,
}

/// <summary>Fenster mit den Eigenschaften und dem Ablauf von WPF.</summary>
public partial class Window : Avalonia.Controls.Window
{
    /// <summary>Rahmen.</summary>
    public static readonly StyledProperty<WindowStyle> WindowStyleProperty = AvaloniaProperty.Register<Window, WindowStyle>(nameof(WindowStyle), WindowStyle.SingleBorderWindow);

    /// <summary>Größenänderung.</summary>
    public static readonly StyledProperty<ResizeMode> ResizeModeProperty = AvaloniaProperty.Register<Window, ResizeMode>(nameof(ResizeMode), ResizeMode.CanResize);

    /// <summary>Durchsichtiges Fenster.</summary>
    public static readonly StyledProperty<bool> AllowsTransparencyProperty = AvaloniaProperty.Register<Window, bool>(nameof(AllowsTransparency));

    private bool? _dialogResult;
    private bool _isShown;
    private bool _wasPrepared;
    private bool _wasContentRendered;
    private Avalonia.Controls.Window? _requestedOwner;
    private PixelPoint _restorePosition;
    private Size _restoreSize;

    /// <summary>Erzeugt das Fenster.</summary>
    public Window()
    {
        PositionChanged += (_, _) =>
        {
            rememberRestoreBounds();
            LocationChanged?.Invoke(this, EventArgs.Empty);
        };
        Resized += (_, _) => rememberRestoreBounds();
        ScalingChanged += (_, _) => DpiChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Das Fenster hat ein Handle, ist aber noch nicht zu sehen.</summary>
    public event EventHandler? SourceInitialized;

    /// <summary>Der Inhalt wurde zum ersten Mal gezeichnet.</summary>
    public event EventHandler? ContentRendered;

    /// <summary>Die Lage hat sich geändert.</summary>
    public event EventHandler? LocationChanged;

    /// <summary>Normal, maximiert oder minimiert hat gewechselt.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Die Auflösung hat sich geändert (anderer Bildschirm).</summary>
    public event EventHandler? DpiChanged;

    /// <summary>Rahmen.</summary>
    public WindowStyle WindowStyle
    {
        get => GetValue(WindowStyleProperty);
        set => SetValue(WindowStyleProperty, value);
    }

    /// <summary>Größenänderung.</summary>
    public ResizeMode ResizeMode
    {
        get => GetValue(ResizeModeProperty);
        set => SetValue(ResizeModeProperty, value);
    }

    /// <summary>Durchsichtiges Fenster.</summary>
    public bool AllowsTransparency
    {
        get => GetValue(AllowsTransparencyProperty);
        set => SetValue(AllowsTransparencyProperty, value);
    }

    /// <summary>Besitzer; das Fenster bleibt über ihm.</summary>
    public new Avalonia.Controls.Window? Owner
    {
        get => base.Owner as Avalonia.Controls.Window ?? _requestedOwner;
        set => _requestedOwner = value;
    }

    /// <summary>Tasten, die im ganzen Fenster Befehle auslösen.</summary>
    public AF.Mixer.Wpf.InputBindingCollection InputBindings
    {
        get
        {
            if (AF.Mixer.Wpf.InputBindings.GetItems(this) is not { } bindings)
            {
                bindings = [];
                AF.Mixer.Wpf.InputBindings.SetItems(this, bindings);
            }

            return bindings;
        }
    }

    /// <summary>Linker Rand in geräteunabhängigen Einheiten.</summary>
    public double Left
    {
        get => _isShown || double.IsNaN(field) ? Position.X / DesktopScaling : field;
        set
        {
            field = value;
            moveTo(value, null);
        }
    } = double.NaN;

    /// <summary>Oberer Rand in geräteunabhängigen Einheiten.</summary>
    public double Top
    {
        get => _isShown || double.IsNaN(field) ? Position.Y / DesktopScaling : field;
        set
        {
            field = value;
            moveTo(null, value);
        }
    } = double.NaN;

    /// <summary>Lage und Größe ohne Maximieren.</summary>
    public Rect RestoreBounds
        => !_isShown || _restoreSize.Width <= 0.0
            ? Rect.Empty
            : new Rect(_restorePosition.X / DesktopScaling, _restorePosition.Y / DesktopScaling, _restoreSize.Width, _restoreSize.Height);

    /// <summary>Ergebnis eines Dialogs; das Setzen schließt ihn.</summary>
    public bool? DialogResult
    {
        get => _dialogResult;
        set
        {
            _dialogResult = value;
            if (value is not null)
            {
                Close();
            }
        }
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Window);

    /// <summary>Fenster, in dem ein Element liegt.</summary>
    public static Window? GetWindow(AvaloniaObject element) => element is Visual visual ? TopLevel.GetTopLevel(visual) as Window ?? ownerWindow(visual) : null;

    /// <summary>Zeigt das Fenster.</summary>
    public override void Show()
    {
        if (_requestedOwner is { IsVisible: true } owner && !_isShown)
        {
            prepare();
            Show(owner);
            return;
        }

        prepare();
        base.Show();
    }

    /// <summary>Zeigt das Fenster als Dialog und kehrt erst nach dem Schließen zurück.</summary>
    public bool? ShowDialog()
    {
        Avalonia.Controls.Window? owner = _requestedOwner is { IsVisible: true } requested ? requested : WindowExtensions.ActiveWindow;
        prepare();
        // Ein Knopf mit IsCancel schließt in WPF jeden Dialog, auch ohne eigenen Befehl (Klick oder Esc).
        AddHandler(Avalonia.Controls.Button.ClickEvent, closeOnCancel, RoutingStrategies.Bubble, handledEventsToo: true);
        if (owner is null)
        {
            TaskCompletionSource closed = new();
            Closed += (_, _) => closed.TrySetResult();
            base.Show();
            ModalLoop.Wait(closed.Task);
        }
        else
        {
            ModalLoop.Wait(ShowDialog(owner));
        }

        return _dialogResult ?? false;
    }

    /// <summary>Wird vor dem Schließen gerufen.</summary>
    protected virtual void OnClosing(CancelEventArgs e) => base.OnClosing((WindowClosingEventArgs)e);

    /// <inheritdoc />
    protected sealed override void OnClosing(WindowClosingEventArgs e) => OnClosing((CancelEventArgs)e);

    /// <summary>Taste gedrückt, bevor das Element mit dem Fokus sie bekommt.</summary>
    protected virtual void OnPreviewKeyDown(KeyEventArgs e)
    {
    }

    /// <summary>Taste losgelassen, bevor das Element mit dem Fokus sie bekommt.</summary>
    protected virtual void OnPreviewKeyUp(KeyEventArgs e)
    {
    }

    /// <inheritdoc />
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _isShown = true;
        rememberRestoreBounds();
        if (OperatingSystem.IsLinux() && ShowActivated)
        {
            // Manche Fensterverwaltungen zeigen neue Fenster ohne Tastaturfokus; Esc und Enter gingen sonst ans Hauptfenster.
            Dispatcher.UIThread.Post(Activate, DispatcherPriority.Background);
        }

        if (!_wasContentRendered)
        {
            _wasContentRendered = true;
            RequestAnimationFrame(_ => Dispatcher.UIThread.Post(() => ContentRendered?.Invoke(this, EventArgs.Empty), DispatcherPriority.Background));
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (change.Property == WindowStyleProperty)
        {
            WindowDecorations = WindowStyle == WindowStyle.None ? WindowDecorations.None : WindowDecorations.Full;
        }
        else if (change.Property == ResizeModeProperty)
        {
            CanResize = ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
            CanMaximize = CanResize;
            CanMinimize = ResizeMode != ResizeMode.NoResize;
        }
        else if (change.Property == AllowsTransparencyProperty)
        {
            TransparencyLevelHint = AllowsTransparency ? [WindowTransparencyLevel.Transparent] : [WindowTransparencyLevel.None];
        }
    }

    private void closeOnCancel(object? sender, RoutedEventArgs click)
    {
        if (click.Source is Avalonia.Controls.Button { IsCancel: true } && IsVisible)
        {
            DialogResult = false;
        }
    }

    private static Window? ownerWindow(Visual visual)
    {
        // Inhalte von Popups liegen in einem eigenen Fenster; gemeint ist das Fenster, das sie geöffnet hat.
        for (StyledElement? element = visual; element is not null; element = element.Parent)
        {
            if (element is Window window)
            {
                return window;
            }
        }

        return null;
    }

    private void prepare()
    {
        if (_isShown || _wasPrepared)
        {
            return;
        }

        _wasPrepared = true;
        AddHandler(KeyDownEvent, (_, key) => OnPreviewKeyDown(key), RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, key) => OnPreviewKeyUp(key), RoutingStrategies.Tunnel);
        SourceInitialized?.Invoke(this, EventArgs.Empty);
    }

    private void rememberRestoreBounds()
    {
        if (WindowState == WindowState.Normal)
        {
            _restorePosition = Position;
            _restoreSize = ClientSize;
        }
    }

    private void moveTo(double? left, double? top)
    {
        double scaling = scalingAt(left ?? 0.0, top ?? 0.0);
        Position = new PixelPoint(
            left is { } newLeft && !double.IsNaN(newLeft) ? (int)Math.Round(newLeft * scaling) : Position.X,
            top is { } newTop && !double.IsNaN(newTop) ? (int)Math.Round(newTop * scaling) : Position.Y);
    }

    private double scalingAt(double left, double top)
        => _isShown ? DesktopScaling : Screens.ScreenFromPoint(new PixelPoint((int)left, (int)top))?.Scaling ?? Screens.Primary?.Scaling ?? 1.0;
}

/// <summary>Zugriff auf die Fenster des Programms.</summary>
public static class WindowExtensions
{
    /// <summary>Alle offenen Fenster.</summary>
    public static IReadOnlyList<Avalonia.Controls.Window> OpenWindows
        => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime ? lifetime.Windows : TestWindows;

    /// <summary>Fenster ohne Programmablauf (Bildprüfung ohne Bildschirm).</summary>
    public static List<Avalonia.Controls.Window> TestWindows { get; } = [];

    /// <summary>Das aktive Fenster.</summary>
    public static Avalonia.Controls.Window? ActiveWindow
    {
        get
        {
            foreach (Avalonia.Controls.Window window in OpenWindows)
            {
                if (window.IsActive)
                {
                    return window;
                }
            }

            return Application.Current?.MainWindow;
        }
    }

    extension(Application application)
    {
        /// <summary>Hauptfenster.</summary>
        public Window? MainWindow
        {
            get => (application.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow as Window;
            set
            {
                if (application.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
                {
                    lifetime.MainWindow = value;
                }
            }
        }

        /// <summary>Alle offenen Fenster.</summary>
        public IReadOnlyList<Avalonia.Controls.Window> Windows => OpenWindows;

        /// <summary>Beendet das Programm.</summary>
        public void Shutdown(int exitCode = 0) => (application.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(exitCode);
    }
}

/// <summary>Befehle der Fensterknöpfe.</summary>
public static class SystemCommands
{
    /// <summary>Minimiert ein Fenster.</summary>
    public static void MinimizeWindow(Avalonia.Controls.Window window) => window.WindowState = WindowState.Minimized;

    /// <summary>Maximiert ein Fenster.</summary>
    public static void MaximizeWindow(Avalonia.Controls.Window window) => window.WindowState = WindowState.Maximized;

    /// <summary>Stellt die normale Größe wieder her.</summary>
    public static void RestoreWindow(Avalonia.Controls.Window window) => window.WindowState = WindowState.Normal;

    /// <summary>Schließt ein Fenster.</summary>
    public static void CloseWindow(Avalonia.Controls.Window window) => window.Close();
}

/// <summary>Maße und Einstellungen von Windows.</summary>
public static partial class SystemParameters
{
    private const int HorizontalDragMetric = 68;
    private const int VerticalDragMetric = 69;
    private const uint GetClientAreaAnimation = 0x1042;
    private const uint GetHighContrast = 0x0042;
    private const int HighContrastOnFlag = 1;

    /// <summary>Mausweg, ab dem ein Ziehen beginnt (waagerecht).</summary>
    public static double MinimumHorizontalDragDistance { get; } = OperatingSystem.IsWindows() ? GetSystemMetrics(HorizontalDragMetric) : 4.0;

    /// <summary>Mausweg, ab dem ein Ziehen beginnt (senkrecht).</summary>
    public static double MinimumVerticalDragDistance { get; } = OperatingSystem.IsWindows() ? GetSystemMetrics(VerticalDragMetric) : 4.0;

    /// <summary>Breite einer senkrechten Bildlaufleiste.</summary>
    public static double VerticalScrollBarWidth => 17.0;

    /// <summary>Höhe einer waagerechten Bildlaufleiste.</summary>
    public static double HorizontalScrollBarHeight => 17.0;

    /// <summary>True, wenn Windows hohen Kontrast zeigt.</summary>
    public static unsafe bool HighContrast
    {
        get
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

            HighContrastInfo info = new() { Size = (uint)sizeof(HighContrastInfo) };
            return SystemParametersInfoW(GetHighContrast, info.Size, &info, 0) && (info.Flags & HighContrastOnFlag) != 0;
        }
    }

    /// <summary>False, wenn in Windows Bewegungen ausgeschaltet sind.</summary>
    public static unsafe bool ClientAreaAnimation
    {
        get
        {
            int isEnabled = 1;
            return !OperatingSystem.IsWindows() || !SystemParametersInfoW(GetClientAreaAnimation, 0, &isEnabled, 0) || isEnabled != 0;
        }
    }

    /// <summary>Alle Bildschirme zusammen, in geräteunabhängigen Einheiten des Hauptbildschirms.</summary>
    public static Rect VirtualScreen
    {
        get
        {
            if (screens() is not { } allScreens)
            {
                return new Rect(0, 0, 1920, 1080);
            }

            double scaling = allScreens.Primary?.Scaling ?? 1.0;
            PixelRect bounds = default;
            foreach (Screen screen in allScreens.All)
            {
                bounds = bounds.Width == 0 ? screen.Bounds : bounds.Union(screen.Bounds);
            }

            return bounds.ToRect(scaling);
        }
    }

    /// <summary>Linker Rand aller Bildschirme.</summary>
    public static double VirtualScreenLeft => VirtualScreen.X;

    /// <summary>Oberer Rand aller Bildschirme.</summary>
    public static double VirtualScreenTop => VirtualScreen.Y;

    /// <summary>Breite aller Bildschirme.</summary>
    public static double VirtualScreenWidth => VirtualScreen.Width;

    /// <summary>Höhe aller Bildschirme.</summary>
    public static double VirtualScreenHeight => VirtualScreen.Height;

    /// <summary>Hauptbildschirm ohne Taskleiste.</summary>
    public static Rect WorkArea => screens()?.Primary is { } primary ? primary.WorkingArea.ToRect(primary.Scaling) : new Rect(0, 0, 1920, 1040);

    private static Screens? screens() => WindowExtensions.OpenWindows is [{ } first, ..] ? first.Screens : null;

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int metricIndex);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SystemParametersInfoW(uint action, uint parameter, void* value, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrastInfo
    {
        internal uint Size;
        internal uint Flags;
        internal nint DefaultScheme;
    }
}
