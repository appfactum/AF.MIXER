using System.Runtime.InteropServices;
using System.Windows;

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
    public static readonly StyledProperty<object?> TitleBarContentProperty = DependencyProperty.Register<ChromeWindow, object?>(
        nameof(TitleBarContent), new PropertyMetadata(null));

    /// <summary>Inhalt rechts in der Titelzeile (vor den Fensterknöpfen).</summary>
    public static readonly StyledProperty<object?> TitleBarTrailingContentProperty = DependencyProperty.Register<ChromeWindow, object?>(
        nameof(TitleBarTrailingContent), new PropertyMetadata(null));

    /// <summary>True, wenn der Fenstertitel in der Titelzeile angezeigt wird.</summary>
    public static readonly StyledProperty<bool> ShowsTitleProperty = DependencyProperty.Register<ChromeWindow, bool>(
        nameof(ShowsTitle), new PropertyMetadata(true));

    /// <summary>True, wenn das Logo angezeigt wird.</summary>
    public static readonly StyledProperty<bool> ShowsLogoProperty = DependencyProperty.Register<ChromeWindow, bool>(
        nameof(ShowsLogo), new PropertyMetadata(true));

    /// <summary>Innenabstand des Rahmens, damit maximierte Fenster nicht über den Bildschirmrand ragen.</summary>
    public static readonly StyledProperty<Thickness> FramePaddingProperty = DependencyProperty.Register<ChromeWindow, Thickness>(
        nameof(FramePadding), new PropertyMetadata(default(Thickness)));

    private static readonly Avalonia.Styling.ControlTheme s_noDecorations = new(typeof(Avalonia.Controls.Chrome.WindowDrawnDecorations))
    {
        Setters = { new Avalonia.Styling.Setter(Avalonia.Controls.Chrome.WindowDrawnDecorations.TemplateProperty, new EmptyDecorations()) },
    };

    private const int DwmWindowCornerPreferenceAttribute = 33;
    private const int DwmWindowCornerPreferenceRound = 2;
    private const double MacButtonsWidth = 72.0;
    private const double MacTrailingMargin = 6.0;

    /// <summary>Erzeugt das Fenster und weist den Stil aus dem Design-System zu.</summary>
    public ChromeWindow()
    {
        this.SetResourceReference(ThemeProperty, "Window.Chrome");
        // Der Inhalt reicht über die ganze Fläche; Windows behält Schatten, Größenrand, Andocken und Fensteranordnung.
        // Die Titelzeile zeichnet die Vorlage selbst, deshalb ist die von Avalonia leer.
        ExtendClientAreaToDecorationsHint = true;
        WindowDecorationsTheme = s_noDecorations;
        StateChanged += (_, _) => UpdateFramePadding();
        DpiChanged += (_, _) => UpdateFramePadding();
        SourceInitialized += (_, _) =>
        {
            RequestRoundedCorners();
            UpdateFramePadding();
        };
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(ChromeWindow);

    /// <summary>
    /// F1 in jedem Fenster: erklärt das Bedienelement unter der Maus (sonst das mit dem Fokus) im Hilfe-Center; ohne
    /// Element öffnet sich dessen Startseite.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None
            && Application.Current?.MainWindow?.DataContext is ViewModels.MainViewModel mainViewModel)
        {
            (string HelpKey, string Title, string ShortcutText)? help =
                Services.ContextHelp.FindHelpAt(Mouse.DirectlyOver as DependencyObject)
                ?? Services.ContextHelp.FindHelpAt(Keyboard.FocusedElement as DependencyObject);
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
    protected override void OnApplyTemplate(Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        // Fensterknöpfe und Titelzeilen-Inhalte müssen Klicks erhalten, obwohl sie im Ziehbereich liegen.
        foreach (string partName in new[] { "PART_TitleBarContent", "PART_TitleBarTrailingContent" })
        {
            setRole(e, partName, Avalonia.Input.WindowDecorationsElementRole.User);
        }

        // Windows kennt die Knöpfe beim Namen: So erscheint über „Maximieren“ die Auswahl der Fensteranordnung.
        if (OperatingSystem.IsWindows())
        {
            setRole(e, "PART_TitleBar", Avalonia.Input.WindowDecorationsElementRole.TitleBar);
        }

        setRole(e, "PART_MinimizeButton", Avalonia.Input.WindowDecorationsElementRole.MinimizeButton);
        setRole(e, "PART_MaximizeButton", Avalonia.Input.WindowDecorationsElementRole.MaximizeButton);
        setRole(e, "PART_RestoreButton", Avalonia.Input.WindowDecorationsElementRole.MaximizeButton);
        setRole(e, "PART_CloseButton", Avalonia.Input.WindowDecorationsElementRole.CloseButton);

        // Die Rolle sagt Windows nur, was ein Knopf ist; was er tut, steht hier.
        onClick(e, "PART_MinimizeButton", () => SystemCommands.MinimizeWindow(this));
        onClick(e, "PART_MaximizeButton", () => SystemCommands.MaximizeWindow(this));
        onClick(e, "PART_RestoreButton", () => SystemCommands.RestoreWindow(this));
        onClick(e, "PART_CloseButton", () => SystemCommands.CloseWindow(this));
        if (!OperatingSystem.IsWindows() && e.NameScope.Find("PART_TitleBar") is Avalonia.Input.InputElement titleBar)
        {
            LinuxWindowFrame.Attach(this, titleBar, hasGrips: OperatingSystem.IsLinux());
        }

        if (OperatingSystem.IsMacOS())
        {
            useSystemButtons(e);
        }
    }

    // macOS zeichnet seine drei Knöpfe selbst, links in die Titelzeile: eigene ausblenden, Platz lassen.
    private void useSystemButtons(Avalonia.Controls.Primitives.TemplateAppliedEventArgs templateArguments)
    {
        Visual? titleBar = templateArguments.NameScope.Find("PART_TitleBar") as Visual;
        double height = (titleBar as Avalonia.Layout.Layoutable)?.Height ?? 0.0;
        if (height > 0.0)
        {
            MacTitleBar.Attach(this, height);
        }

        bool hasCaptionButtons = templateArguments.NameScope.Find("PART_CaptionButtons") is Visual;
        string hiddenPart = hasCaptionButtons ? "PART_CaptionButtons" : "PART_CloseButton";
        if (templateArguments.NameScope.Find(hiddenPart) is Visual buttons)
        {
            buttons.IsVisible = false;
        }

        if (titleBar is Border { Child: Avalonia.Layout.Layoutable content })
        {
            Thickness margin = content.Margin;
            content.Margin = new Thickness(Math.Max(margin.Left, MacButtonsWidth), margin.Top, Math.Max(margin.Right, MacTrailingMargin), margin.Bottom);
        }
    }

    private static void onClick(Avalonia.Controls.Primitives.TemplateAppliedEventArgs templateArguments, string partName, Action action)
    {
        if (templateArguments.NameScope.Find(partName) is ButtonBase button)
        {
            button.Click += (_, _) => action();
        }
    }

    private static void setRole(Avalonia.Controls.Primitives.TemplateAppliedEventArgs templateArguments, string partName, Avalonia.Input.WindowDecorationsElementRole role)
    {
        if (templateArguments.NameScope.Find(partName) is Visual part)
        {
            Avalonia.Controls.Chrome.WindowDecorationProperties.SetElementRole(part, role);
        }
    }

    /// <summary>Leere Titelzeile von Avalonia: gezeichnet wird sie von der Vorlage des Fensters.</summary>
    private sealed class EmptyDecorations : Avalonia.Controls.Chrome.IWindowDrawnDecorationsTemplate
    {
        /// <inheritdoc />
        public Avalonia.Controls.Templates.TemplateResult<Avalonia.Controls.Chrome.WindowDrawnDecorationsContent> Build()
            => new(new Avalonia.Controls.Chrome.WindowDrawnDecorationsContent(), new Avalonia.Controls.NameScope());

        /// <inheritdoc />
        object? Avalonia.Styling.ITemplate.Build() => Build();
    }

    private void UpdateFramePadding()
    {
        // Ein maximiertes Fenster ohne Windows-Rahmen ragt um den unsichtbaren Größenrand über den Bildschirm hinaus;
        // Avalonia kennt das Maß auf jedem Bildschirm.
        FramePadding = WindowState == WindowState.Maximized ? OffScreenMargin : default;
    }

    private void RequestRoundedCorners()
    {
        // Windows 11: abgerundete Ecken wie bei Systemfenstern. Auf Windows 10 ohne Wirkung.
        if (!OperatingSystem.IsWindows() || TryGetPlatformHandle() is not { Handle: not 0 and var windowHandle })
        {
            return;
        }

        int cornerPreference = DwmWindowCornerPreferenceRound;
        _ = DesktopWindowManagerMethods.DwmSetWindowAttribute(windowHandle, DwmWindowCornerPreferenceAttribute, ref cornerPreference, sizeof(int));
    }
}

/// <summary>Aufrufe des Desktop Window Managers.</summary>
internal static partial class DesktopWindowManagerMethods
{
    /// <summary>Setzt ein Fensterattribut (z. B. abgerundete Ecken).</summary>
    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmSetWindowAttribute(IntPtr windowHandle, int attribute, ref int attributeValue, int attributeSize);
}
