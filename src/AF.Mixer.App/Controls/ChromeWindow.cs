using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Fenster mit eigenem Rahmen im Stil des Design-Systems statt des Windows-Rahmens. Die Titelzeile nimmt links
/// (<see cref="TitleBarContent"/>, z. B. das Menü) und rechts (<see cref="TitleBarTrailingContent"/>, z. B. Symbole)
/// eigene Inhalte auf. Ziehen, Doppelklick zum Maximieren, Systemmenü (Alt+Leertaste), Andocken mit Win+Pfeil und
/// Größenänderung am Rand bleiben wie gewohnt erhalten. Aussehen: Stil <c>Window.Chrome</c> in Themes/Chrome.xaml.
/// </summary>
public class ChromeWindow : Window
{
    /// <summary>Inhalt links in der Titelzeile (nach dem Logo).</summary>
    public static readonly DependencyProperty TitleBarContentProperty = DependencyProperty.Register(
        nameof(TitleBarContent), typeof(object), typeof(ChromeWindow), new PropertyMetadata(null));

    /// <summary>Inhalt rechts in der Titelzeile (vor den Fensterknöpfen).</summary>
    public static readonly DependencyProperty TitleBarTrailingContentProperty = DependencyProperty.Register(
        nameof(TitleBarTrailingContent), typeof(object), typeof(ChromeWindow), new PropertyMetadata(null));

    /// <summary>True, wenn der Fenstertitel in der Titelzeile angezeigt wird.</summary>
    public static readonly DependencyProperty ShowsTitleProperty = DependencyProperty.Register(
        nameof(ShowsTitle), typeof(bool), typeof(ChromeWindow), new PropertyMetadata(true));

    /// <summary>True, wenn das Logo angezeigt wird.</summary>
    public static readonly DependencyProperty ShowsLogoProperty = DependencyProperty.Register(
        nameof(ShowsLogo), typeof(bool), typeof(ChromeWindow), new PropertyMetadata(true));

    /// <summary>Innenabstand des Rahmens, damit maximierte Fenster nicht über den Bildschirmrand ragen.</summary>
    public static readonly DependencyProperty FramePaddingProperty = DependencyProperty.Register(
        nameof(FramePadding), typeof(Thickness), typeof(ChromeWindow), new PropertyMetadata(default(Thickness)));

    private const int DwmWindowCornerPreferenceAttribute = 33;
    private const int DwmWindowCornerPreferenceRound = 2;

    /// <summary>Erzeugt das Fenster und weist den Stil aus dem Design-System zu.</summary>
    public ChromeWindow()
    {
        SetResourceReference(StyleProperty, "Window.Chrome");
        CommandBindings.Add(new System.Windows.Input.CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new System.Windows.Input.CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new System.Windows.Input.CommandBinding(SystemCommands.RestoreWindowCommand, (_, _) => SystemCommands.RestoreWindow(this)));
        CommandBindings.Add(new System.Windows.Input.CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));
        StateChanged += (_, _) => UpdateFramePadding();
        DpiChanged += (_, _) => UpdateFramePadding();
        SourceInitialized += (_, _) =>
        {
            RequestRoundedCorners();
            UpdateFramePadding();
        };
    }

    /// <summary>
    /// F1 in jedem Fenster: erklärt das Bedienelement unter der Maus (sonst das mit dem Fokus) im Hilfe-Center; ohne
    /// Element öffnet sich dessen Startseite.
    /// </summary>
    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == System.Windows.Input.Key.F1 && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None
            && Application.Current?.MainWindow?.DataContext is ViewModels.MainViewModel mainViewModel)
        {
            (string HelpKey, string Title, string ShortcutText)? help =
                Services.ContextHelp.FindHelpAt(System.Windows.Input.Mouse.DirectlyOver as DependencyObject)
                ?? Services.ContextHelp.FindHelpAt(System.Windows.Input.Keyboard.FocusedElement as DependencyObject);
            mainViewModel.OpenHelpForElement(help?.HelpKey, help?.Title, help?.ShortcutText);
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>Inhalt links in der Titelzeile.</summary>
    public object? TitleBarContent
    {
        get => GetValue(TitleBarContentProperty);
        set => SetValue(TitleBarContentProperty, value);
    }

    /// <summary>Inhalt rechts in der Titelzeile.</summary>
    public object? TitleBarTrailingContent
    {
        get => GetValue(TitleBarTrailingContentProperty);
        set => SetValue(TitleBarTrailingContentProperty, value);
    }

    /// <summary>True, wenn der Titel angezeigt wird.</summary>
    public bool ShowsTitle
    {
        get => (bool)GetValue(ShowsTitleProperty);
        set => SetValue(ShowsTitleProperty, value);
    }

    /// <summary>True, wenn das Logo angezeigt wird.</summary>
    public bool ShowsLogo
    {
        get => (bool)GetValue(ShowsLogoProperty);
        set => SetValue(ShowsLogoProperty, value);
    }

    /// <summary>Innenabstand des Rahmens (wird beim Maximieren gesetzt).</summary>
    public Thickness FramePadding
    {
        get => (Thickness)GetValue(FramePaddingProperty);
        private set => SetValue(FramePaddingProperty, value);
    }

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        // Fensterknöpfe und Titelzeilen-Inhalte müssen Klicks erhalten, obwohl sie im Ziehbereich liegen.
        foreach (string partName in new[] { "PART_TitleBarContent", "PART_TitleBarTrailingContent", "PART_CaptionButtons" })
        {
            if (GetTemplateChild(partName) is IInputElement interactivePart)
            {
                WindowChrome.SetIsHitTestVisibleInChrome(interactivePart, true);
            }
        }
    }

    private void UpdateFramePadding()
    {
        // Ein maximiertes Fenster ohne Windows-Rahmen ragt um den unsichtbaren Größenrand (Rahmen + Polster) über
        // den Bildschirm hinaus. Der Innenabstand gleicht das genau aus – auch bei 125 %, 150 % … und pro Monitor.
        if (WindowState != WindowState.Maximized)
        {
            FramePadding = default;
            return;
        }

        IntPtr windowHandle = new WindowInteropHelper(this).Handle;
        uint windowDpi = windowHandle == IntPtr.Zero ? 96u : DesktopWindowManagerMethods.GetDpiForWindow(windowHandle);
        if (windowDpi == 0)
        {
            windowDpi = 96u;
        }

        int horizontalPixels = DesktopWindowManagerMethods.GetSystemMetricsForDpi(DesktopWindowManagerMethods.SizeFrameWidthMetric, windowDpi)
            + DesktopWindowManagerMethods.GetSystemMetricsForDpi(DesktopWindowManagerMethods.PaddedBorderWidthMetric, windowDpi);
        int verticalPixels = DesktopWindowManagerMethods.GetSystemMetricsForDpi(DesktopWindowManagerMethods.SizeFrameHeightMetric, windowDpi)
            + DesktopWindowManagerMethods.GetSystemMetricsForDpi(DesktopWindowManagerMethods.PaddedBorderWidthMetric, windowDpi);
        double pixelsPerDip = windowDpi / 96.0;
        double horizontalDips = horizontalPixels / pixelsPerDip;
        double verticalDips = verticalPixels / pixelsPerDip;
        FramePadding = new Thickness(horizontalDips, verticalDips, horizontalDips, verticalDips);
    }

    private void RequestRoundedCorners()
    {
        // Windows 11: abgerundete Ecken wie bei Systemfenstern. Auf Windows 10 ohne Wirkung.
        IntPtr windowHandle = new WindowInteropHelper(this).Handle;
        int cornerPreference = DwmWindowCornerPreferenceRound;
        _ = DesktopWindowManagerMethods.DwmSetWindowAttribute(windowHandle, DwmWindowCornerPreferenceAttribute, ref cornerPreference, sizeof(int));
    }
}

/// <summary>Aufrufe des Desktop Window Managers.</summary>
internal static partial class DesktopWindowManagerMethods
{
    /// <summary>Setzt ein Fensterattribut (z. B. abgerundete Ecken).</summary>
    /// <summary>SM_CXSIZEFRAME.</summary>
    internal const int SizeFrameWidthMetric = 32;

    /// <summary>SM_CYSIZEFRAME.</summary>
    internal const int SizeFrameHeightMetric = 33;

    /// <summary>SM_CXPADDEDBORDER.</summary>
    internal const int PaddedBorderWidthMetric = 92;

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmSetWindowAttribute(IntPtr windowHandle, int attribute, ref int attributeValue, int attributeSize);

    /// <summary>DPI des Monitors, auf dem das Fenster liegt.</summary>
    [LibraryImport("user32.dll")]
    internal static partial uint GetDpiForWindow(IntPtr windowHandle);

    /// <summary>Systemmaß für eine bestimmte DPI.</summary>
    [LibraryImport("user32.dll")]
    internal static partial int GetSystemMetricsForDpi(int metricIndex, uint dpi);
}
