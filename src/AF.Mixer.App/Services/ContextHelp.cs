using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Services;

/// <summary>Inhalt eines Super-Tooltips: Titel, Tastenkürzel und Beschreibung.</summary>
/// <param name="Title">Titel (fett); leer, wenn keiner bekannt ist.</param>
/// <param name="ShortcutText">Tastenkürzel („Strg+S“); leer ohne Kürzel.</param>
/// <param name="Description">Beschreibung; leer ohne Hilfetext.</param>
/// <param name="Note">Hinweis zum Zustand, etwa warum ein Regler gerade gesperrt ist; leer ohne.</param>
public sealed record SuperToolTipContent(string Title, string ShortcutText, string Description, string Note = "")
{
    /// <summary>True, wenn ein Titel vorhanden ist.</summary>
    public bool HasTitle => Title.Length > 0;

    /// <summary>True, wenn ein Kürzel vorhanden ist.</summary>
    public bool HasShortcut => ShortcutText.Length > 0;

    /// <summary>True, wenn eine Beschreibung vorhanden ist.</summary>
    public bool HasDescription => Description.Length > 0;

    /// <summary>True, wenn ein Hinweis zum Zustand vorhanden ist.</summary>
    public bool HasNote => Note.Length > 0;
}

/// <summary>
/// Super-Tooltips im Stil des Design-Systems: <c>loc:ContextHelp.Key="Help_Play"</c>. Ein Tooltip zeigt Titel,
/// Tastenkürzel, Beschreibung und – wenn nötig – einen Hinweis zum Zustand.
/// </summary>
/// <remarks>
/// <para><b>Ein eigener Tooltip für jedes Bedienelement.</b> Jedes Bedienelement (Knopf, Schalter, Regler, Eingabefeld,
/// Auswahl, Listen- und Menüeintrag, eigene Steuerelemente) und jedes Element mit Hilfeschlüssel ist ein eigenes Ziel: Bei
/// jeder Mausbewegung wird das innerste Ziel unter der Maus bestimmt (auch gesperrte Elemente); Teile einer Vorlage (Griff eines Reglers, Pfeil einer
/// Auswahl) gehören zu ihrem Steuerelement. So fällt kein Element auf den Tooltip seines übergeordneten Elements zurück,
/// und jedes Element einer Gruppe zeigt seinen eigenen Titel. Angezeigt wird er in einem eigenen Popup, das die Maus durchlässt:
/// Der ToolTipService von WPF ist abgeschaltet, seine „sichere Fläche“ und sein eigenes Schließen kommen nicht dazwischen.</para>
/// <para><b>Inhalt beim Öffnen frisch ermittelt</b> (Sprache, Zustand, Kürzel passen immer):
/// Titel aus <see cref="TitleProperty"/>, <c>AutomationProperties.Name</c>, Text-Tooltip, Beschriftung oder Kopf;
/// Beschreibung aus <see cref="DescriptionProperty"/>, dem eigenen Hilfeschlüssel, dem Hilfetext des gebundenen Befehls
/// (Befehlstabelle) oder dem Hilfetext der Gruppe (nächstes übergeordnetes Element mit Schlüssel, mit deren Titel);
/// erst wenn es nichts davon gibt, eine Erklärung nach Art des Elements. Gesperrte Elemente sagen, dass sie gerade nicht
/// verfügbar sind.</para>
/// <para>Erster Tipp nach 0,55 s; erreicht die Maus ein anderes Ziel, schließt der Tipp sofort und der neue folgt nach
/// 0,09 s. Klick, Taste und Mausrad schließen ihn, bis ein anderes Ziel erreicht ist; beim Ziehen erscheint keiner.</para>
/// </remarks>
public static class ContextHelp
{
    /// <summary>Ressourcenschlüssel des Hilfetexts.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
        "Key", typeof(string), typeof(ContextHelp), new PropertyMetadata(string.Empty));

    /// <summary>Titel des Tooltips (übersetzt, z. B. <c>{loc:Loc Transport_Play}</c>).</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.RegisterAttached(
        "Title", typeof(string), typeof(ContextHelp), new PropertyMetadata(string.Empty));

    /// <summary>Eigene Beschreibung (z. B. die Erklärung eines Eintrags aus dem ViewModel); hat Vorrang vor dem Hilfeschlüssel.</summary>
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.RegisterAttached(
        "Description", typeof(string), typeof(ContextHelp), new PropertyMetadata(string.Empty));

    /// <summary>Kennung eines Befehls, dessen Tastenkürzel angezeigt wird („transport.metronome“).</summary>
    public static readonly DependencyProperty CommandIdProperty = DependencyProperty.RegisterAttached(
        "CommandId", typeof(string), typeof(ContextHelp), new PropertyMetadata(string.Empty));

    /// <summary>Hinweis zum Zustand unter der Beschreibung (z. B. „Gerade ohne Wirkung: …“ bei gesperrten Reglern).</summary>
    public static readonly DependencyProperty NoteProperty = DependencyProperty.RegisterAttached(
        "Note", typeof(string), typeof(ContextHelp), new PropertyMetadata(string.Empty));

    /// <summary>Kein Tooltip für dieses Element und seinen Inhalt (z. B. große Zeichenflächen mit eigener Anzeige).</summary>
    public static readonly DependencyProperty IsSuppressedProperty = DependencyProperty.RegisterAttached(
        "IsSuppressed", typeof(bool), typeof(ContextHelp), new PropertyMetadata(false));

    // Höhe, ab der ein Element als „groß“ gilt und der Tooltip an der Maus statt darunter erscheint.
    private const double LargeElementHeight = 72.0;
    private const int InitialShowDelayMilliseconds = 550;
    private const int BetweenShowDelayMilliseconds = 90;
    private const int ShowDurationMilliseconds = 30_000;
    private const int MaximumTitleLength = 48;

    private const int BetweenWindowMilliseconds = 700;
    private const int MaximumLogLines = 60;
    private static readonly DispatcherTimer s_showTimer = new(DispatcherPriority.Normal);
    // Niedrige Priorität: Die Abfrage wartet, bis Eingaben und Zeichnen erledigt sind, und hält nie etwas auf.
    private static readonly DispatcherTimer s_pollTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
    private static DependencyObject? s_lastOver;
    private static Point s_lastMousePosition;
    private static bool s_lastFoundNoTarget;
    private static Popup? s_popup;
    private static ContentControl? s_popupContent;
    private static FrameworkElement? s_current;
    private static FrameworkElement? s_pending;
    private static FrameworkElement? s_suppressed;
    private static long s_lastClosedTimestamp;
    private static long s_shownAt;
    private static bool s_wasPressed;
    private static int s_logCount;
    private static bool s_isInitialized;

    /// <summary>Text eines Text-Tooltips aus XAML (Titel, wenn es keinen gibt; sonst Hinweis).</summary>
    private static readonly DependencyProperty NativeTextProperty = DependencyProperty.RegisterAttached(
        "NativeText", typeof(string), typeof(ContextHelp), new PropertyMetadata(string.Empty));

    /// <summary>Tooltips anzeigen (Einstellungen → Hinweise).</summary>
    public static bool IsEnabled { get; set; } = true;

    /// <summary>Erklärung unter dem Titel anzeigen (sonst nur Titel und Kürzel).</summary>
    public static bool IsExtended { get; set; } = true;

    /// <summary>Liest den Hilfeschlüssel.</summary>
    public static string GetKey(DependencyObject element) => element.GetValue(KeyProperty) as string ?? string.Empty;

    /// <summary>Setzt den Hilfeschlüssel.</summary>
    public static void SetKey(DependencyObject element, string value) => element.SetValue(KeyProperty, value);

    /// <summary>Liest den Titel.</summary>
    public static string GetTitle(DependencyObject element) => element.GetValue(TitleProperty) as string ?? string.Empty;

    /// <summary>Setzt den Titel.</summary>
    public static void SetTitle(DependencyObject element, string value) => element.SetValue(TitleProperty, value);

    /// <summary>Liest die eigene Beschreibung.</summary>
    public static string GetDescription(DependencyObject element) => element.GetValue(DescriptionProperty) as string ?? string.Empty;

    /// <summary>Setzt die eigene Beschreibung.</summary>
    public static void SetDescription(DependencyObject element, string value) => element.SetValue(DescriptionProperty, value);

    /// <summary>Liest die Befehlskennung.</summary>
    public static string GetCommandId(DependencyObject element) => element.GetValue(CommandIdProperty) as string ?? string.Empty;

    /// <summary>Setzt die Befehlskennung.</summary>
    public static void SetCommandId(DependencyObject element, string value) => element.SetValue(CommandIdProperty, value);

    /// <summary>Liest den Hinweis zum Zustand.</summary>
    public static string GetNote(DependencyObject element) => element.GetValue(NoteProperty) as string ?? string.Empty;

    /// <summary>Setzt den Hinweis zum Zustand.</summary>
    public static void SetNote(DependencyObject element, string value) => element.SetValue(NoteProperty, value);

    /// <summary>Liest, ob Tooltips unterdrückt sind.</summary>
    public static bool GetIsSuppressed(DependencyObject element) => (bool)element.GetValue(IsSuppressedProperty);

    /// <summary>Unterdrückt Tooltips für ein Element und seinen Inhalt.</summary>
    public static void SetIsSuppressed(DependencyObject element, bool value) => element.SetValue(IsSuppressedProperty, value);

    /// <summary>Startet die Steuerung (einmal beim Programmstart).</summary>
    public static void Initialize()
    {
        if (s_isInitialized)
        {
            return;
        }

        s_isInitialized = true;
        s_showTimer.Tick += (_, _) => Guarded(OnShowTimerTick);
        // Die Maus wird abgefragt (alle 40 ms), nicht über Eingabe-Ereignisse verfolgt: so hängt nichts davon ab, welche
        // Ereignisse ein Steuerelement abfängt oder in welcher Reihenfolge WPF sie verarbeitet.
        s_pollTimer.Tick += (_, _) => Guarded(Poll);
        s_pollTimer.Start();
        // Klick und Taste schließen den Tipp sofort (vor dem Klick-Befehl): öffnet der Befehl einen Dialog oder baut er das
        // Fenster um, steht kein Tipp mehr an einem Element, das es danach nicht mehr gibt.
        EventManager.RegisterClassHandler(typeof(UIElement), UIElement.PreviewMouseDownEvent,
            new MouseButtonEventHandler((_, _) => Guarded(() => Hide(suppressCurrent: true))), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(UIElement), UIElement.PreviewKeyDownEvent,
            new KeyEventHandler((_, _) => Guarded(() => Hide(suppressCurrent: true))), handledEventsToo: true);
        // Die Tooltips von WPF zeigt diese Steuerung selbst (Text-Tooltips aus XAML werden Titel oder Hinweis).
        EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.ToolTipOpeningEvent,
            new ToolTipEventHandler((_, toolTipArguments) => toolTipArguments.Handled = true), handledEventsToo: true);
        DiagnosticsLog("tooltips: controller started");
    }

    /// <summary>
    /// Ermittelt Titel und Beschreibung aus den verfügbaren Texten (öffentlich für Tests und eigene Controls).
    /// Doppelte Angaben („Fader“ als Titel und „Fader: Lautstärke …“ als Hilfe) werden zusammengeführt.
    /// </summary>
    public static (string Title, string Description) ResolveTitleAndDescription(string explicitTitle, string helpText)
    {
        string title = explicitTitle.Trim();
        string description = helpText.Trim();
        int colonIndex = description.IndexOf(':', StringComparison.Ordinal);
        bool hasShortPrefix = colonIndex > 0 && colonIndex <= MaximumTitleLength && colonIndex < description.Length - 1;
        if (hasShortPrefix)
        {
            string prefix = description[..colonIndex].Trim();
            string remainder = description[(colonIndex + 1)..].Trim();
            if (title.Length == 0)
            {
                title = prefix;
                description = remainder;
            }
            else if (string.Equals(prefix, title, StringComparison.CurrentCultureIgnoreCase)
                     || title.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
            {
                description = remainder;
            }
        }

        if (string.Equals(title, description, StringComparison.CurrentCultureIgnoreCase))
        {
            description = string.Empty;
        }

        return (title, description);
    }

    /// <summary>
    /// F1: bestimmt vom Element unter der Maus (bzw. mit dem Fokus) aus das Ziel wie beim Tooltip und liefert dessen
    /// Hilfeschlüssel (eigener, des Befehls oder der Gruppe), Titel und Kürzel; null ohne Hilfeschlüssel.
    /// </summary>
    public static (string HelpKey, string Title, string ShortcutText)? FindHelpAt(DependencyObject? start)
    {
        if (TargetFrom(start) is not FrameworkElement target)
        {
            return null;
        }

        HelpParts parts = Resolve(target);
        return parts.HelpKey.Length > 0 ? (parts.HelpKey, parts.Content.Title, parts.Content.ShortcutText) : null;
    }

    /// <summary>Inhalt des Super-Tooltips eines Elements (für eigene Anzeigen und Prüfungen).</summary>
    public static SuperToolTipContent ContentFor(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return Resolve(element).Content;
    }

    // ===== Steuerung =====
    // Eigenes Popup statt ToolTip: Der ToolTipService von WPF (sichere Fläche, eigenes Schließen) kommt so nicht dazwischen.
    // Das Popup lässt die Maus durch (WS_EX_TRANSPARENT), es verdeckt also kein Bedienelement.

    // Jede Abfrage: Ziel unter der Maus bestimmen; gedrückte Taste schließt (und sperrt das Ziel bis zum Wechsel).
    private static void Poll()
    {
        bool isPressed = IsMouseButtonPressed;
        if (isPressed && !s_wasPressed)
        {
            Hide(suppressCurrent: true);
        }

        bool hasPressChanged = isPressed != s_wasPressed;
        s_wasPressed = isPressed;
        if (s_current is { } shown && (!shown.IsVisible || PresentationSource.FromVisual(shown) is null))
        {
            Hide(suppressCurrent: false);
        }

        // Maus steht still über demselben Element: nichts zu tun – die Trefferprüfung im Fenster spart sich die Abfrage.
        DependencyObject? over = Mouse.DirectlyOver as DependencyObject;
        Point mousePosition = over is IInputElement overElement ? Mouse.GetPosition(overElement) : default;
        bool isUnchanged = !hasPressChanged && ReferenceEquals(over, s_lastOver) && mousePosition == s_lastMousePosition;
        s_lastOver = over;
        s_lastMousePosition = mousePosition;
        if (isUnchanged && (s_current is not null || s_pending is not null || s_suppressed is not null || s_lastFoundNoTarget || over is null))
        {
            return;
        }

        FrameworkElement? target = IsEnabled && !isPressed ? TargetUnderMouse() : null;
        s_lastFoundNoTarget = target is null && !isPressed;
        if (target is null)
        {
            if (!isPressed)
            {
                s_suppressed = null;
            }

            Hide(suppressCurrent: false);
            return;
        }

        if (ReferenceEquals(target, s_current) || ReferenceEquals(target, s_pending) || ReferenceEquals(target, s_suppressed))
        {
            return;
        }

        s_suppressed = null;
        bool wasOpen = s_current is not null;
        Hide(suppressCurrent: false);
        s_pending = target;
        bool isQuickFollowUp = wasOpen || Stopwatch.GetElapsedTime(s_lastClosedTimestamp).TotalMilliseconds < BetweenWindowMilliseconds;
        s_showTimer.Interval = TimeSpan.FromMilliseconds(isQuickFollowUp ? BetweenShowDelayMilliseconds : InitialShowDelayMilliseconds);
        s_showTimer.Start();
    }

    private static void OnShowTimerTick()
    {
        s_showTimer.Stop();
        FrameworkElement? target = s_pending;
        s_pending = null;
        if (target is null || !IsEnabled || !target.IsVisible || IsMouseButtonPressed)
        {
            return;
        }

        FrameworkElement? now = TargetUnderMouse();
        if (!ReferenceEquals(now, target))
        {
            Log("moved away before show: " + Describe(target) + " -> " + Describe(now));
            return;
        }

        SuperToolTipContent content = Resolve(target).Content;
        if (!IsExtended && content.HasTitle)
        {
            content = content with { Description = string.Empty };
        }

        if (!content.HasTitle && !content.HasDescription && !content.HasNote)
        {
            Log("no content: " + Describe(target));
            return;
        }

        Popup popup = s_popup ??= CreatePopup();
        popup.IsOpen = false;
        s_popupContent!.Content = content;
        popup.PlacementTarget = target;
        if (target is MenuItem)
        {
            popup.Placement = PlacementMode.Right;
            popup.HorizontalOffset = 8;
            popup.VerticalOffset = 0;
        }
        else if (target.ActualHeight > LargeElementHeight || target.ActualWidth > 600)
        {
            popup.Placement = PlacementMode.Mouse;
            popup.HorizontalOffset = 0;
            popup.VerticalOffset = 4;
        }
        else
        {
            popup.Placement = PlacementMode.Bottom;
            popup.HorizontalOffset = 0;
            popup.VerticalOffset = 6;
        }

        s_current = target;
        s_shownAt = Stopwatch.GetTimestamp();
        popup.IsOpen = true;
        Log("show: " + Describe(target) + " · " + content.Title + " · open=" + popup.IsOpen.ToString(CultureInfo.InvariantCulture));
    }

    // Während gezogen wird (Regler, Clips) kein Tooltip.
    private static bool IsMouseButtonPressed => Mouse.LeftButton == MouseButtonState.Pressed || Mouse.RightButton == MouseButtonState.Pressed
                                                || Mouse.MiddleButton == MouseButtonState.Pressed;

    private static void Hide(bool suppressCurrent)
    {
        s_showTimer.Stop();
        s_pending = null;
        if (suppressCurrent)
        {
            s_suppressed = s_current ?? TargetUnderMouse();
        }

        if (s_popup is { } popup)
        {
            if (popup.IsOpen)
            {
                popup.IsOpen = false;
                s_lastClosedTimestamp = Stopwatch.GetTimestamp();
            }

            // Kein Verweis auf ein Element, dessen Fenster gleich geschlossen oder umgebaut wird.
            popup.PlacementTarget = null;
        }

        s_current = null;
    }

    // Wird ein Tipp länger gezeigt als die Anzeigedauer, schließt er (bis die Maus ein anderes Ziel erreicht).
    private static void CheckShowDuration()
    {
        if (s_current is not null && Stopwatch.GetElapsedTime(s_shownAt).TotalMilliseconds > ShowDurationMilliseconds)
        {
            Hide(suppressCurrent: true);
        }
    }

    // Fehler in der Tooltip-Steuerung dürfen das Programm nie stören: protokollieren und weiter.
    private static void Guarded(Action action)
    {
        try
        {
            action();
            CheckShowDuration();
        }
#pragma warning disable CA1031 // Tooltips sind Komfort: kein Fehler darin darf das Programm beenden.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Log("error: " + exception);
            s_current = null;
            s_pending = null;
            s_showTimer.Stop();
            if (s_popup is { } popup)
            {
                popup.IsOpen = false;
            }
        }
    }

    // Die ersten Entscheidungen jeder Sitzung landen im Diagnoseprotokoll (%LOCALAPPDATA%\AF.MIXER\diagnose.txt).
    private static void Log(string text)
    {
        if (s_logCount < MaximumLogLines)
        {
            s_logCount++;
            DiagnosticsLog("tooltips: " + text);
        }
    }

    private static void DiagnosticsLog(string text) => AF.Mixer.Model.DiagnosticsLog.Write(text);

    private static string Describe(FrameworkElement? element)
        => element is null ? "-" : element.GetType().Name + (element.Name.Length > 0 ? "#" + element.Name : string.Empty)
                                   + (GetKey(element).Length > 0 ? "[" + GetKey(element) + "]" : string.Empty);

    private static Popup CreatePopup()
    {
        s_popupContent = new ContentControl { Focusable = false, IsHitTestVisible = false };
        s_popupContent.SetResourceReference(FrameworkElement.StyleProperty, "ContentControl.SuperToolTip");
        Popup popup = new()
        {
            AllowsTransparency = true,
            StaysOpen = true,
            Focusable = false,
            IsHitTestVisible = false,
            PopupAnimation = PopupAnimation.None,
            Child = s_popupContent,
        };
        popup.Opened += (_, _) => MakeClickThrough(popup);
        return popup;
    }

    // Das Fenster des Popups lässt Maus-Eingaben zum Fenster darunter durch.
    private static void MakeClickThrough(Popup popup)
    {
        if (popup.Child is not Visual child || PresentationSource.FromVisual(child) is not System.Windows.Interop.HwndSource source)
        {
            return;
        }

        const int ExtendedStyleIndex = -20;
        const long Transparent = 0x20;
        const long NoActivate = 0x08000000;
        long style = NativeMethods.GetWindowLongPtr(source.Handle, ExtendedStyleIndex).ToInt64();
        if ((style & Transparent) == 0)
        {
            NativeMethods.SetWindowLongPtr(source.Handle, ExtendedStyleIndex, new IntPtr(style | Transparent | NoActivate));
        }
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        internal static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        internal static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
    }

    // Das Ziel unter der Maus: zuerst über das Element, das WPF für die Maus ermittelt (wie bei einem Klick); über gesperrten
    // Elementen (die WPF für die Maus überspringt) über den sichtbaren Baum des Fensters bzw. Menüs.
    private static FrameworkElement? TargetUnderMouse()
    {
        if (Mouse.DirectlyOver is not DependencyObject over)
        {
            return null;
        }

        FrameworkElement? fromInput = TargetFrom(over);
        if (PresentationSource.FromDependencyObject(over)?.RootVisual is UIElement root)
        {
            HitTestResult? hit = VisualTreeHelper.HitTest(root, Mouse.GetPosition(root));
            if (hit?.VisualHit is DependencyObject visualHit && TargetFrom(visualHit) is FrameworkElement fromVisual
                && !fromVisual.IsEnabled && (fromInput is null || fromVisual.IsDescendantOf(fromInput)))
            {
                return fromVisual;
            }
        }

        return fromInput;
    }

    private static FrameworkElement? TargetFrom(DependencyObject? start)
    {
        for (DependencyObject? current = start; current is not null; current = ParentOf(current))
        {
            if (current is not FrameworkElement element)
            {
                continue;
            }

            if (GetIsSuppressed(element) || element is ScrollBar or ToolTip)
            {
                return null;
            }

            if (IsTarget(element))
            {
                return OwnerOf(element);
            }
        }

        return null;
    }

    private static bool IsTarget(FrameworkElement element)
        => GetKey(element).Length > 0 || GetDescription(element).Length > 0 || IsInteractive(element) || element.ToolTip is string { Length: > 0 }
           || BindingOperations.IsDataBound(element, FrameworkElement.ToolTipProperty);

    // Bedienelemente: Knöpfe, Schalter, Regler (nicht Bildlaufleisten), Eingabefelder, Auswahlen, Einträge und die
    // eigenen Steuerelemente, die Eingaben annehmen.
    private static bool IsInteractive(FrameworkElement element) => element switch
    {
        ScrollBar or ProgressBar => false,
        // Trennlinien in Menüs sind Menüeinträge ohne Fokus.
        MenuItem { Focusable: false } => false,
        ButtonBase or RangeBase or TextBoxBase or PasswordBox or ComboBox or ListBoxItem or MenuItem or TabItem or TreeViewItem or Thumb => true,
        _ => element.Focusable && element.GetType().Namespace == "AF.Mixer.App.Controls",
    };

    // Teile einer Vorlage (Griff, Pfeil, Textfeld einer Auswahl) gehören zum Steuerelement, das die Vorlage trägt.
    private static FrameworkElement OwnerOf(FrameworkElement element)
    {
        FrameworkElement owner = element;
        while (owner.TemplatedParent is FrameworkElement templatedParent && !GetIsSuppressed(templatedParent)
               && templatedParent is not ScrollBar && (IsTarget(templatedParent) || templatedParent is Control))
        {
            owner = templatedParent;
        }

        return owner;
    }

    private static DependencyObject? ParentOf(DependencyObject element)
        => (element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) : null)
           ?? LogicalTreeHelper.GetParent(element)
           ?? (element as FrameworkElement)?.TemplatedParent;

    // ===== Inhalt =====

    private readonly record struct HelpParts(SuperToolTipContent Content, string HelpKey);

    private static HelpParts Resolve(FrameworkElement target)
    {
        LocalizationService localization = LocalizationService.Instance;
        MainViewModel? mainViewModel = Application.Current?.MainWindow?.DataContext as MainViewModel;
        string title = TitleOf(target);
        string ownDescription = GetDescription(target);
        string helpKey = GetKey(target);
        string commandIdentifier = GetCommandId(target);
        if (helpKey.Length == 0 && mainViewModel is not null)
        {
            helpKey = commandIdentifier.Length > 0 ? mainViewModel.HelpKeyForIdentifier(commandIdentifier)
                : target is ICommandSource { Command: { } command } ? mainViewModel.HelpKeyFor(command) : string.Empty;
        }

        string description = ownDescription;
        string helpText = Text(localization, helpKey);
        if (description.Length == 0 && helpText.Length > 0)
        {
            (string resolvedTitle, description) = ResolveTitleAndDescription(title, helpText);
            title = resolvedTitle;
        }

        if (description.Length == 0)
        {
            description = AutomationProperties.GetHelpText(target);
        }

        // Ohne eigenen Text: der Hilfetext der Gruppe (nächstes übergeordnetes Element mit Schlüssel), mit ihrem Titel.
        if (description.Length == 0 && FindGroup(target) is FrameworkElement group)
        {
            string groupKey = GetKey(group);
            (string groupTitle, string groupDescription) = ResolveTitleAndDescription(TitleOf(group), Text(localization, groupKey));
            if (title.Length == 0)
            {
                title = groupTitle;
                description = groupDescription;
            }
            else
            {
                description = groupTitle.Length > 0 && !string.Equals(groupTitle, title, StringComparison.CurrentCultureIgnoreCase)
                    ? groupTitle + " – " + groupDescription
                    : groupDescription;
            }

            if (helpKey.Length == 0)
            {
                helpKey = groupKey;
            }
        }

        // Zuletzt: eine Erklärung nach Art des Elements – so bleibt kein Bedienelement ohne Beschreibung.
        if (description.Length == 0 && IsInteractive(target))
        {
            description = string.Format(localization.CurrentCulture, Text(localization, GenericKeyOf(target)), title.Length > 0 ? title : Text(localization, "Tip_ThisElement"));
        }

        if (title.Length == 0 && IsInteractive(target))
        {
            title = Text(localization, GenericNameKeyOf(target));
        }

        string note = GetNote(target);
        string toolTipNote = NativeTextOf(target);
        if (note.Length == 0 && toolTipNote.Length > 0 && !string.Equals(toolTipNote.Trim(), title, StringComparison.CurrentCultureIgnoreCase))
        {
            note = toolTipNote;
        }

        if (note.Length == 0 && !target.IsEnabled && IsInteractive(target))
        {
            note = Text(localization, "Tip_Disabled");
        }

        return new HelpParts(new SuperToolTipContent(title.Replace("_", string.Empty, StringComparison.Ordinal), ShortcutOf(target, mainViewModel), description, note), helpKey);
    }

    private static string NativeTextOf(FrameworkElement element)
        => element.ToolTip as string ?? (string)element.GetValue(NativeTextProperty);

    private static FrameworkElement? FindGroup(FrameworkElement target)
    {
        for (DependencyObject? current = ParentOf(target); current is not null; current = ParentOf(current))
        {
            if (current is FrameworkElement element && GetKey(element).Length > 0)
            {
                return element;
            }
        }

        return null;
    }

    private static string Text(LocalizationService localization, string key)
    {
        if (key.Length == 0)
        {
            return string.Empty;
        }

        string text = localization[key];
        // Fehlender Schlüssel: lieber keinen Text als „[Help_…]“ zeigen.
        return text.StartsWith('[') && text.EndsWith(']') ? string.Empty : text;
    }

    private static string TitleOf(FrameworkElement element)
    {
        string title = GetTitle(element);
        if (title.Length == 0)
        {
            title = AutomationProperties.GetName(element);
        }

        if (title.Length == 0 && element is ContentControl { Content: string contentText } && contentText.Length is > 1 and < MaximumTitleLength)
        {
            title = contentText;
        }

        if (title.Length == 0 && element is HeaderedItemsControl { Header: string itemsHeader } && itemsHeader.Length < MaximumTitleLength * 2)
        {
            title = itemsHeader;
        }

        if (title.Length == 0 && element is HeaderedContentControl { Header: string contentHeader } && contentHeader.Length < MaximumTitleLength * 2)
        {
            title = contentHeader;
        }

        if (title.Length == 0 && element is ButtonBase or ListBoxItem or TabItem or MenuItem)
        {
            title = FirstText(element);
        }

        // Ein Text-Tooltip aus XAML ist Titel, wenn es keinen gibt (Symbolknöpfe); sonst steht er als Hinweis darunter.
        string nativeText = NativeTextOf(element);
        if (title.Length == 0 && nativeText.Length > 0)
        {
            title = nativeText;
        }

        return title.Trim();
    }

    // Erste Beschriftung im Inhalt eines Knopfs (keine Symbolschrift).
    private static string FirstText(DependencyObject element)
    {
        int count = VisualTreeHelper.GetChildrenCount(element);
        for (int index = 0; index < count; index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(element, index);
            if (child is TextBlock textBlock && textBlock.Text is { Length: > 1 } text && text.Length < MaximumTitleLength && !IsIconFont(textBlock))
            {
                return text.Trim(' ', '▾', '↗');
            }

            string nested = FirstText(child);
            if (nested.Length > 0)
            {
                return nested;
            }
        }

        return string.Empty;
    }

    private static bool IsIconFont(TextBlock textBlock)
    {
        string family = textBlock.FontFamily?.Source ?? string.Empty;
        return family.Contains("MDL2", StringComparison.OrdinalIgnoreCase) || family.Contains("Fluent", StringComparison.OrdinalIgnoreCase)
               || family.Contains("Icons", StringComparison.OrdinalIgnoreCase);
    }

    private static string GenericKeyOf(FrameworkElement element) => element switch
    {
        RadioButton => "Tip_Generic_Choice",
        ToggleButton => "Tip_Generic_Toggle",
        ButtonBase => "Tip_Generic_Button",
        RangeBase => "Tip_Generic_Range",
        TextBoxBase or PasswordBox => "Tip_Generic_Text",
        ComboBox => "Tip_Generic_ComboBox",
        ListBoxItem or TreeViewItem => "Tip_Generic_Item",
        MenuItem => "Tip_Generic_MenuItem",
        TabItem => "Tip_Generic_Tab",
        Thumb => "Tip_Generic_Drag",
        _ => "Tip_Generic_Control",
    };

    private static string GenericNameKeyOf(FrameworkElement element) => element switch
    {
        RadioButton => "Tip_Name_Choice",
        ToggleButton => "Tip_Name_Toggle",
        ButtonBase => "Tip_Name_Button",
        RangeBase => "Tip_Name_Range",
        TextBoxBase or PasswordBox => "Tip_Name_Text",
        ComboBox => "Tip_Name_ComboBox",
        _ => "Tip_Name_Control",
    };

    private static string ShortcutOf(FrameworkElement element, MainViewModel? mainViewModel)
    {
        if (mainViewModel is null)
        {
            return string.Empty;
        }

        // Menüpunkte zeigen das Kürzel schon in der Zeile; im Tooltip trotzdem – es hilft beim Merken.
        if (element is MenuItem { InputGestureText: { Length: > 0 } menuGestureText })
        {
            return menuGestureText;
        }

        string commandIdentifier = GetCommandId(element);
        if (commandIdentifier.Length > 0)
        {
            return mainViewModel.ShortcutTextForIdentifier(commandIdentifier);
        }

        return element is ICommandSource commandSource ? mainViewModel.ShortcutTextFor(commandSource.Command) : string.Empty;
    }
}
