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

    private static readonly Uri LightThemeUri = new("pack://application:,,,/AF.Mixer;component/Themes/Colors.Light.xaml", UriKind.Absolute);
    private static readonly Uri DarkThemeUri = new("pack://application:,,,/AF.Mixer;component/Themes/Colors.Dark.xaml", UriKind.Absolute);

    private static readonly Uri NeumorphismLightUri = new("pack://application:,,,/AF.Mixer;component/Themes/Neumorphism.Light.xaml", UriKind.Absolute);
    private static readonly Uri NeumorphismDarkUri = new("pack://application:,,,/AF.Mixer;component/Themes/Neumorphism.Dark.xaml", UriKind.Absolute);
    private static readonly Uri NeumorphismShapeUri = new("pack://application:,,,/AF.Mixer;component/Themes/Shape.Neumorphism.xaml", UriKind.Absolute);

    private bool _isListeningToWindows;
    private UiStyle _uiStyle = UiStyle.Atelier;
    private ResourceDictionary? _shapeDictionary;
    private AccentColor _accent = AccentColor.Amber;
    private bool _isHighContrast;

    /// <inheritdoc />
    public event EventHandler? ThemeChanged;

    /// <inheritdoc />
    public bool IsDarkTheme { get; private set; }

    /// <inheritdoc />
    public ThemePreference Mode { get; private set; } = ThemePreference.System;

    /// <summary>Setzt Stil, Akzentfarbe und hohen Kontrast und wendet sie sofort an.</summary>
    public void ApplyAppearance(UiStyle uiStyle, AccentColor accent, bool isHighContrast)
    {
        _uiStyle = uiStyle;
        applyShape();
        _accent = accent;
        _isHighContrast = isHighContrast;
        ApplyColors(IsDarkTheme);
    }

    /// <summary>Liest, ob Windows für Apps den dunklen Modus eingestellt hat.</summary>
    public static bool IsWindowsAppThemeDark()
    {
        using RegistryKey? personalizeKey = Registry.CurrentUser.OpenSubKey(PersonalizeRegistryPath);
        return personalizeKey?.GetValue(AppsUseLightThemeValueName) is int appsUseLightTheme && appsUseLightTheme == 0;
    }

    /// <inheritdoc />
    public void ApplyThemeMode(ThemePreference mode)
    {
        Mode = mode;
        if (mode == ThemePreference.System && !_isListeningToWindows)
        {
            SystemEvents.UserPreferenceChanged += OnWindowsPreferenceChanged;
            _isListeningToWindows = true;
        }
        else if (mode != ThemePreference.System && _isListeningToWindows)
        {
            SystemEvents.UserPreferenceChanged -= OnWindowsPreferenceChanged;
            _isListeningToWindows = false;
        }

        ApplyColors(mode switch
        {
            ThemePreference.Light => false,
            ThemePreference.Dark => true,
            _ => IsWindowsAppThemeDark(),
        });
    }

    private void OnWindowsPreferenceChanged(object sender, UserPreferenceChangedEventArgs eventArguments)
    {
        // Der Wechsel von „App-Modus“ kommt als Kategorie General; SystemEvents ruft in einem eigenen Thread auf.
        if (eventArguments.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
        {
            return;
        }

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
        Collection<ResourceDictionary> mergedDictionaries = Application.Current.Resources.MergedDictionaries;
        ResourceDictionary newColorDictionary = new() { Source = useDarkTheme ? DarkThemeUri : LightThemeUri };

        int insertionIndex = 0;
        for (int dictionaryIndex = mergedDictionaries.Count - 1; dictionaryIndex >= 0; dictionaryIndex--)
        {
            if (IsColorDictionary(mergedDictionaries[dictionaryIndex]))
            {
                mergedDictionaries.RemoveAt(dictionaryIndex);
                insertionIndex = dictionaryIndex;
            }
        }

        if (_uiStyle == UiStyle.Neumorphism)
        {
            // Die Abweichungen des Stils überschreiben einzelne Werte; es bleibt bei einem Farb-Wörterbuch.
            ResourceDictionary styleColors = new() { Source = useDarkTheme ? NeumorphismDarkUri : NeumorphismLightUri };
            foreach (object key in styleColors.Keys)
            {
                object? value = styleColors[key];
                if (value is Freezable { CanFreeze: true } brush)
                {
                    brush.Freeze();
                }

                newColorDictionary[key] = value;
            }
        }

        ApplyAccentAndContrast(newColorDictionary, useDarkTheme);
        mergedDictionaries.Insert(insertionIndex, newColorDictionary);
        IsDarkTheme = useDarkTheme;
    }

    // Radien und Zeigerform des Stils: hinter allen anderen Wörterbüchern, denn das zuletzt eingebundene gewinnt.
    private void applyShape()
    {
        Collection<ResourceDictionary> mergedDictionaries = Application.Current.Resources.MergedDictionaries;
        if (_uiStyle == UiStyle.Neumorphism && _shapeDictionary is null)
        {
            _shapeDictionary = new ResourceDictionary { Source = NeumorphismShapeUri };
            mergedDictionaries.Add(_shapeDictionary);
        }
        else if (_uiStyle != UiStyle.Neumorphism && _shapeDictionary is not null)
        {
            mergedDictionaries.Remove(_shapeDictionary);
            _shapeDictionary = null;
        }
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
        bool isNeumorphism = _uiStyle == UiStyle.Neumorphism;
        Color selectedSurface = AccentPalette.SelectedSurfaceFor(_accent, useDarkTheme);
        LinearGradientBrush selectedCard = new(
            isNeumorphism ? selectedSurface : AccentPalette.SelectedCardTopFor(_accent, useDarkTheme),
            isNeumorphism ? selectedSurface : AccentPalette.SelectedCardBottomFor(_accent, useDarkTheme), new Point(0.5, 0), new Point(0.5, 1));
        selectedCard.Freeze();
        colorDictionary["Brush.Depth.Card.Selected"] = selectedCard;
        if (!isNeumorphism)
        {
            colorDictionary["Brush.Option.On"] = Frozen(accentSoft);
            colorDictionary["Brush.Option.On.Border"] = Frozen(accentColor);
        }
        else
        {
            // Eingeschaltet heißt hier eingelassen: Mulde statt farbiger Kontur, die Schrift trägt die Akzentfarbe.
            colorDictionary["Brush.Option.On"] = colorDictionary["Brush.Depth.Well"];
            colorDictionary["Brush.Option.On.Border"] = Brushes.Transparent;
        }

        ApplyAccentToDisplays(accentColor, onAccent, useDarkTheme);
        if (_isHighContrast)
        {
            Color strongText = useDarkTheme ? Colors.White : Colors.Black;
            Color strongBorder = useDarkTheme ? Color.FromRgb(0xC8, 0xCD, 0xD6) : Color.FromRgb(0x30, 0x34, 0x3C);
            colorDictionary["Color.Text.Secondary"] = strongText;
            colorDictionary["Brush.Text.Secondary"] = Frozen(strongText);
            colorDictionary["Color.Border"] = strongBorder;
            colorDictionary["Brush.Border"] = Frozen(strongBorder);
            colorDictionary["Brush.Control.Border"] = Frozen(strongBorder);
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
        displayPalette["Brush.Option.On"] = Frozen(accentSoft);
        displayPalette["Brush.Option.On.Border"] = Frozen(accentColor);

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
        displayPalette["Brush.Control.Border"] = Frozen(displayBorder);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    private static bool IsColorDictionary(ResourceDictionary resourceDictionary)
    {
        string? sourceText = resourceDictionary.Source?.OriginalString;
        if (sourceText is null)
        {
            return false;
        }

        string fileName = sourceText[(sourceText.LastIndexOf('/') + 1)..];
        return fileName.StartsWith(ColorDictionaryFileMarker, StringComparison.OrdinalIgnoreCase);
    }
}
