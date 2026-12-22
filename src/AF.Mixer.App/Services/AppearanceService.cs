using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Services;

/// <summary>
/// Wendet die Darstellungs-Einstellungen an: Stil, Akzent und Kontrast (über den <see cref="ThemeService"/>),
/// Oberflächengröße (Skalierung des Fensterinhalts), Schriftgröße (alle FontSize-Tokens), Tooltips und Bewegung.
/// </summary>
public static class AppearanceService
{
    private static readonly string[] FontSizeKeys =
    [
        "FontSize.Dialog.Title", "FontSize.Title", "FontSize.Heading", "FontSize.Body", "FontSize.Body.Strong",
        "FontSize.Small", "FontSize.Caption", "FontSize.Overline", "FontSize.Time.Display", "FontSize.Value",
    ];

    private static readonly Dictionary<string, double> BaseFontSizes = [];

    /// <summary>True, wenn Bewegungen (Animationen) reduziert werden sollen.</summary>
    public static bool IsMotionReduced { get; private set; }

    /// <summary>Wendet alle Werte an.</summary>
    public static void Apply(AppSettings settings, ThemeService themeService, FrameworkElement? scaledRoot)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(themeService);
        themeService.ApplyAppearance(settings.UiStyle, settings.Accent, settings.IsHighContrast);
        ApplyFontScale(settings.FontScalePercent / 100.0);
        if (scaledRoot is not null)
        {
            double scale = settings.UiScalePercent / 100.0;
            scaledRoot.LayoutTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
        }

        ContextHelp.IsEnabled = settings.ShowToolTips;
        ContextHelp.IsExtended = settings.ShowExtendedToolTips;
        IsMotionReduced = settings.ReduceMotion;
        SystemParametersReduceMotion(settings.ReduceMotion);
    }

    private static void ApplyFontScale(double factor)
    {
        ResourceDictionary resources = Application.Current.Resources;
        foreach (string key in FontSizeKeys)
        {
            if (!BaseFontSizes.ContainsKey(key) && resources[key] is double baseSize)
            {
                BaseFontSizes[key] = baseSize;
            }

            if (BaseFontSizes.TryGetValue(key, out double size))
            {
                resources[key] = Math.Round(size * factor, 1);
            }
        }
    }

    // Animationen der Oberfläche richten sich nach dieser Ressource (0 = aus).
    private static void SystemParametersReduceMotion(bool isReduced)
        => Application.Current.Resources["Duration.Motion"] = isReduced ? new Duration(TimeSpan.Zero) : new Duration(TimeSpan.FromMilliseconds(120));
}
