using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AF.Mixer.App.Controls;
using Microsoft.Win32;

namespace AF.Mixer.App.Services;

/// <summary>
/// Angehängte Eigenschaft für die Fläche eines Menüs: Unter Windows 11 scheint der Hintergrund weichgezeichnet durch (Acryl),
/// Ecken und Rand zeichnet Windows. Sonst bleibt das Menü deckend – unter Windows 10, bei hohem Kontrast und wenn die
/// Transparenzeffekte in den Windows-Einstellungen ausgeschaltet sind.
/// </summary>
/// <remarks>
/// Das dokumentierte Hintergrundmaterial (DWMWA_SYSTEMBACKDROP_TYPE) zeichnet Windows nur hinter Fenstern mit Rahmen; Menüs
/// von WPF haben keinen und blieben einfarbig. SetWindowCompositionAttribute wirkt auch dort. Schlägt der Aufruf fehl,
/// bleibt das Menü deckend.
/// </remarks>
internal static partial class AcrylicMenu
{
    /// <summary>Schaltet Acryl für die Menüfläche ein, sofern Windows es anbietet.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(AcrylicMenu), new PropertyMetadata(false, onIsEnabledChanged));

    /// <summary>True, solange das Menü mit Acryl gezeigt wird (steuert Füllung, Rand und Schatten im Stil).</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.RegisterAttached(
        "IsActive", typeof(bool), typeof(AcrylicMenu), new PropertyMetadata(false));

    private const string PersonalizeRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const int FirstWindows11Build = 22000;
    private const int WindowCornerPreferenceAttribute = 33;
    private const int WindowCornerPreferenceRound = 2;
    private const int CloakAttribute = 13;
    private const int AccentPolicyAttribute = 19;
    private const int AccentEnableAcrylicBlurBehind = 4;
    private const uint TintOpacity = 0x40;

    private static readonly Type? s_mediaContextType = typeof(Visual).Assembly.GetType("System.Windows.Media.MediaContext");
    private static readonly MethodInfo? s_mediaContextFrom = s_mediaContextType?.GetMethod("From", BindingFlags.Static | BindingFlags.NonPublic, [typeof(Dispatcher)]);
    private static readonly MethodInfo? s_completeRender = s_mediaContextType?.GetMethod("CompleteRender", BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes);

    /// <summary>True, wenn in AF.MIXER hoher Kontrast eingestellt ist: Menüs bleiben dann deckend.</summary>
    internal static bool IsSuppressed { get; set; }

    /// <summary>Liest, ob Acryl gewünscht ist.</summary>
    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    /// <summary>Setzt, ob Acryl gewünscht ist.</summary>
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Liest, ob Acryl gezeigt wird.</summary>
    public static bool GetIsActive(DependencyObject element) => (bool)element.GetValue(IsActiveProperty);

    /// <summary>Setzt, ob Acryl gezeigt wird.</summary>
    public static void SetIsActive(DependencyObject element, bool value) => element.SetValue(IsActiveProperty, value);

    private static void onIsEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs changeArguments)
    {
        if (dependencyObject is not Border surface)
        {
            return;
        }

        PresentationSource.RemoveSourceChangedHandler(surface, onSourceChanged);
        if (changeArguments.NewValue is true)
        {
            // Das Fenster eines Menüs entsteht bei jedem Öffnen neu; hier gibt es sein Handle schon, sichtbar ist es noch nicht.
            PresentationSource.AddSourceChangedHandler(surface, onSourceChanged);

            // Beim ersten Öffnen entsteht der Inhalt erst, wenn das Fenster schon da ist – dann kommt keine Meldung mehr.
            if (PresentationSource.FromVisual(surface) is { } currentSource)
            {
                update(surface, currentSource);
            }
        }
    }

    private static void onSourceChanged(object sender, SourceChangedEventArgs sourceArguments)
    {
        if (sender is Border surface)
        {
            update(surface, sourceArguments.NewSource);
        }
    }

    private static void update(Border surface, PresentationSource? source)
    {
        if (source is HwndSource { Handle: var windowHandle } && windowHandle != IntPtr.Zero)
        {
            bool isApplied = isAvailable() && surface.TryFindResource("Color.Surface.Panel") is Color tint && tryApply(windowHandle, tint);
            SetIsActive(surface, isApplied);
            if (isApplied)
            {
                hideUntilDrawn(surface, windowHandle);
            }
        }
    }

    // Windows zeichnet das Acryl sofort, WPF den Inhalt erst mit dem nächsten Bild: Bis dahin bleibt das Fenster verborgen,
    // sonst wäre kurz nur leeres Glas zu sehen. „Loaded“ kommt nach dem Zeichnen durch die Oberfläche an die Reihe.
    private static void hideUntilDrawn(Border surface, IntPtr windowHandle)
    {
        setWindowAttribute(windowHandle, CloakAttribute, 1);
        _ = surface.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            try
            {
                waitForRenderThread(surface.Dispatcher);
            }
            finally
            {
                setWindowAttribute(windowHandle, CloakAttribute, 0);
            }
        });
    }

    // Wartet, bis der Zeichen-Thread von WPF alles Übergebene ausgegeben hat. Dafür gibt es keinen öffentlichen Aufruf;
    // fehlt der interne in einer späteren Version, erscheint das Menü einfach sofort.
    private static void waitForRenderThread(Dispatcher dispatcher)
    {
        if (s_mediaContextFrom?.Invoke(null, [dispatcher]) is { } mediaContext)
        {
            s_completeRender?.Invoke(mediaContext, null);
        }
    }

    private static void setWindowAttribute(IntPtr windowHandle, int attribute, int value)
        => _ = DesktopWindowManagerMethods.DwmSetWindowAttribute(windowHandle, attribute, ref value, sizeof(int));

    private static bool isAvailable()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, FirstWindows11Build) || SystemParameters.HighContrast || IsSuppressed)
        {
            return false;
        }

        using RegistryKey? personalizeKey = Registry.CurrentUser.OpenSubKey(PersonalizeRegistryPath);
        return personalizeKey?.GetValue("EnableTransparency") is not 0;
    }

    private static unsafe bool tryApply(IntPtr windowHandle, Color tint)
    {
        // Farbe als AABBGGRR.
        AccentPolicy policy = new()
        {
            State = AccentEnableAcrylicBlurBehind,
            GradientColor = (TintOpacity << 24) | ((uint)tint.B << 16) | ((uint)tint.G << 8) | tint.R,
        };
        CompositionAttributeData attributeData = new() { Attribute = AccentPolicyAttribute, Data = &policy, DataSize = sizeof(AccentPolicy) };
        try
        {
            if (!SetWindowCompositionAttribute(windowHandle, ref attributeData))
            {
                return false;
            }
        }
        catch (EntryPointNotFoundException)
        {
            // Nicht dokumentierter Aufruf: Fehlt er in einer späteren Windows-Version, bleibt das Menü deckend.
            return false;
        }

        setWindowAttribute(windowHandle, WindowCornerPreferenceAttribute, WindowCornerPreferenceRound);
        return true;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowCompositionAttribute(IntPtr windowHandle, ref CompositionAttributeData attributeData);

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        internal int State;
        internal int Flags;
        internal uint GradientColor;
        internal int AnimationIdentifier;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct CompositionAttributeData
    {
        internal int Attribute;
        internal AccentPolicy* Data;
        internal int DataSize;
    }
}
