using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Services;
using Microsoft.Win32;

namespace AF.Mixer.App.Services;

/// <summary>
/// Tauscht zur Laufzeit das Farb-Wörterbuch (Colors.Light.xaml / Colors.Dark.xaml) aus. Im Modus „System“
/// folgt die Anwendung der Windows-Einstellung, auch wenn sie während der Laufzeit umgestellt wird.
/// Alle Controls verwenden DynamicResource und färben sich sofort um.
/// </summary>
/// <remarks>
/// Bei gleichen Schlüsseln gewinnt in WPF das zuletzt eingebundene Wörterbuch. Deshalb werden alle
/// vorhandenen Farb-Wörterbücher entfernt und das neue an derselben Stelle eingesetzt – nie nur ergänzt.
/// </remarks>
public sealed class ThemeService : IThemeService
{
    private const string ColorDictionaryFileMarker = "Colors.";
    private const string PersonalizeRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValueName = "AppsUseLightTheme";

    private static readonly Uri LightThemeUri = new("avares://AF.Mixer/Themes/Colors.Light.axaml", UriKind.Absolute);
    private static readonly Uri DarkThemeUri = new("avares://AF.Mixer/Themes/Colors.Dark.axaml", UriKind.Absolute);

    private static bool s_hasDesktopPreference;
    private bool _isListeningToWindows;
    private AccentColor _accent = AccentColor.Amber;
    private bool _isHighContrast;

    /// <inheritdoc />
    public event EventHandler? ThemeChanged;

    /// <inheritdoc />
    public bool IsDarkTheme { get; private set; }

    /// <inheritdoc />
    public ThemePreference Mode { get; private set; } = ThemePreference.System;

    /// <summary>Setzt Akzentfarbe und hohen Kontrast und wendet sie sofort an.</summary>
    public void ApplyAppearance(AccentColor accent, bool isHighContrast)
    {
        _accent = accent;
        _isHighContrast = isHighContrast;
        AcrylicMenu.IsSuppressed = isHighContrast;
        ApplyColors(IsDarkTheme);
    }

    /// <summary>Liest, ob das System für Programme den dunklen Modus eingestellt hat.</summary>
    public static bool IsWindowsAppThemeDark()
    {
        if (!OperatingSystem.IsWindows())
        {
            // Linux: Der Desktop meldet sein Farbschema erst nach dem Start; bis dahin (oder ohne Meldung) dunkel. macOS kennt es sofort.
            return (!s_hasDesktopPreference && !OperatingSystem.IsMacOS()) || Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Dark;
        }

        using RegistryKey? personalizeKey = Registry.CurrentUser.OpenSubKey(PersonalizeRegistryPath);
        return personalizeKey?.GetValue(AppsUseLightThemeValueName) is int appsUseLightTheme && appsUseLightTheme == 0;
    }

    /// <inheritdoc />
    public void ApplyThemeMode(ThemePreference mode)
    {
        Mode = mode;
        if (mode == ThemePreference.System && !_isListeningToWindows)
        {
            Application.Current!.PlatformSettings!.ColorValuesChanged += OnWindowsPreferenceChanged;
            _isListeningToWindows = true;
        }
        else if (mode != ThemePreference.System && _isListeningToWindows)
        {
            Application.Current!.PlatformSettings!.ColorValuesChanged -= OnWindowsPreferenceChanged;
            _isListeningToWindows = false;
        }

        ApplyColors(mode switch
        {
            ThemePreference.Light => false,
            ThemePreference.Dark => true,
            _ => IsWindowsAppThemeDark(),
        });
    }

    private void OnWindowsPreferenceChanged(object? sender, Avalonia.Platform.PlatformColorValues colorValues)
    {
        s_hasDesktopPreference = true;
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            bool isWindowsDark = IsWindowsAppThemeDark();
            if (Mode == ThemePreference.System && isWindowsDark != IsDarkTheme)
            {
                ApplyColors(isWindowsDark);
                ThemeChanged?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    private void ApplyColors(bool useDarkTheme)
    {
        IList<Avalonia.Controls.IResourceProvider> mergedDictionaries = Application.Current!.Resources.MergedDictionaries;
        Application.Current.RequestedThemeVariant = useDarkTheme ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
        SourcedDictionary newColorDictionary = new() { Source = useDarkTheme ? DarkThemeUri : LightThemeUri };

        int insertionIndex = 0;
        for (int dictionaryIndex = mergedDictionaries.Count - 1; dictionaryIndex >= 0; dictionaryIndex--)
        {
            if (IsColorDictionary(mergedDictionaries[dictionaryIndex]))
            {
                mergedDictionaries.RemoveAt(dictionaryIndex);
                insertionIndex = dictionaryIndex;
            }
        }

        ApplyAccentAndContrast(newColorDictionary, useDarkTheme);
        mergedDictionaries.Insert(insertionIndex, newColorDictionary);
        IsDarkTheme = useDarkTheme;
    }

    // Akzent und Kontrast überschreiben die Farben der geladenen Hell/Dunkel-Datei.
    private void ApplyAccentAndContrast(ResourceDictionary colorDictionary, bool useDarkTheme)
    {
        Color accentColor = AccentPalette.ColorFor(_accent);
        Color accentText = AccentPalette.TextColorFor(_accent, useDarkTheme);
        Color accentSoft = AccentPalette.SoftColorFor(_accent, useDarkTheme);
        colorDictionary["Color.Accent"] = accentColor;
        colorDictionary["Color.Accent.Text"] = accentText;
        colorDictionary["Color.Accent.Soft"] = accentSoft;
        colorDictionary["Brush.Accent"] = Frozen(accentColor);
        colorDictionary["Brush.Accent.Text"] = Frozen(accentText);
        colorDictionary["Brush.Accent.Soft"] = Frozen(accentSoft);
        Color onAccent = AccentPalette.OnColorFor(_accent);
        colorDictionary["Color.On.Accent"] = onAccent;
        colorDictionary["Brush.On.Accent"] = Frozen(onAccent);

        // Alles, was im Entwurf aus der Akzentfarbe abgeleitet ist, folgt ihr: die Schrift der Displays (Laufzeit,
        // Anzeigefelder) und die Fläche des gewählten Kanalzugs. In den Farbdateien stehen dafür die Bernstein-Werte.
        Color displayText = AccentPalette.DisplayTextFor(_accent, useDarkTheme);
        Color displayLabel = AccentPalette.DisplayLabelFor(_accent, useDarkTheme);
        colorDictionary["Color.Display.Text"] = displayText;
        colorDictionary["Brush.Display.Text"] = Frozen(displayText);
        colorDictionary["Color.Display.Label"] = displayLabel;
        colorDictionary["Brush.Display.Label"] = Frozen(displayLabel);
        LinearGradientBrush selectedCard = new()
        {
            StartPoint = new RelativePoint(0.5, 0.0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5, 1.0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(AccentPalette.SelectedCardTopFor(_accent, useDarkTheme), 0.0), new GradientStop(AccentPalette.SelectedCardBottomFor(_accent, useDarkTheme), 1.0) },
        };
        colorDictionary["Brush.Depth.Card.Selected"] = selectedCard;
        ApplyAccentToDisplays(accentColor, onAccent, useDarkTheme);
        if (_isHighContrast)
        {
            Color strongText = useDarkTheme ? Colors.White : Colors.Black;
            Color strongBorder = useDarkTheme ? Color.FromRgb(0xC8, 0xCD, 0xD6) : Color.FromRgb(0x30, 0x34, 0x3C);
            colorDictionary["Color.Text.Secondary"] = strongText;
            colorDictionary["Brush.Text.Secondary"] = Frozen(strongText);
            colorDictionary["Color.Border"] = strongBorder;
            colorDictionary["Brush.Border"] = Frozen(strongBorder);
        }
    }

    // Displays folgen dem Farbschema: dunkel mit Schrift in der Akzentfarbe, hell als „Papier“ mit dunkler Schrift.
    // Die Akzentfarbe bekommen sie jeweils mit den Tönen ihres Farbschemas.
    private void ApplyAccentToDisplays(Color accentColor, Color onAccent, bool useDarkTheme)
    {
        Controls.DisplayScope.UseLightColors(!useDarkTheme);
        ResourceDictionary displayPalette = Controls.DisplayScope.Palette;
        Color accentText = AccentPalette.TextColorFor(_accent, useDarkTheme);
        Color accentSoft = AccentPalette.SoftColorFor(_accent, useDarkTheme);
        if (!useDarkTheme)
        {
            // Auf dem hellen Papier wäre die leuchtende Akzentfarbe zu blass für Kurven und Markierungen: dort gilt ihr
            // dunkler Ton (derselbe wie für akzentfarbene Schrift), mit weißer Schrift darauf.
            accentColor = accentText;
            onAccent = Colors.White;
        }

        displayPalette["Color.Accent"] = accentColor;
        displayPalette["Color.Accent.Text"] = accentText;
        displayPalette["Color.Accent.Soft"] = accentSoft;
        displayPalette["Color.On.Accent"] = onAccent;
        displayPalette["Brush.Accent"] = Frozen(accentColor);
        displayPalette["Brush.Accent.Text"] = Frozen(accentText);
        displayPalette["Brush.Accent.Soft"] = Frozen(accentSoft);
        displayPalette["Brush.On.Accent"] = Frozen(onAccent);

        // In den dunklen Displays ist die Schrift selbst akzentfarben getönt – auch sie folgt der Einstellung.
        // In den hellen steht dunkle Tinte; die Akzentfarbe bleibt in Kurven und Markierungen.
        Color displayText = AccentPalette.DisplayTextFor(_accent, useDarkTheme);
        Color displayLabel = AccentPalette.DisplayLabelFor(_accent, useDarkTheme);
        Color displayBorder = AccentPalette.DisplayBorderFor(_accent, useDarkTheme);
        foreach (string key in new[] { "Display.Text", "Text.Primary" })
        {
            displayPalette["Color." + key] = displayText;
            displayPalette["Brush." + key] = Frozen(displayText);
        }

        foreach (string key in new[] { "Display.Label", "Text.Secondary" })
        {
            displayPalette["Color." + key] = displayLabel;
            displayPalette["Brush." + key] = Frozen(displayLabel);
        }

        displayPalette["Color.Border"] = displayBorder;
        displayPalette["Brush.Border"] = Frozen(displayBorder);
        SharedResources.NotifyChanged(displayPalette);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        return brush;
    }

    private static bool IsColorDictionary(Avalonia.Controls.IResourceProvider resourceDictionary)
    {
        string? sourceText = (resourceDictionary as SourcedDictionary)?.Source?.OriginalString;
        if (sourceText is null)
        {
            return false;
        }

        string fileName = sourceText[(sourceText.LastIndexOf('/') + 1)..];
        return fileName.StartsWith(ColorDictionaryFileMarker, StringComparison.OrdinalIgnoreCase);
    }
}
