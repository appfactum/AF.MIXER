using System.ComponentModel;
using System.Resources;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.App.Services;

/// <summary>
/// Liefert Texte aus den .resx-Ressourcen (Englisch neutral, Deutsch als Satellit) und
/// benachrichtigt alle Bindungen beim Sprachwechsel – ohne Neustart.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private const string IndexerPropertyName = "Item[]";

    private readonly ResourceManager _resourceManager = new("AF.Mixer.App.Resources.Strings", typeof(LocalizationService).Assembly);

    // Texte, die unter Linux oder macOS anders lauten (Tonserver, JACK, Finder …); der Rest gilt überall.
    private readonly ResourceManager? _systemTexts = OperatingSystem.IsLinux() ? new("AF.Mixer.App.Resources.StringsLinux", typeof(LocalizationService).Assembly)
        : OperatingSystem.IsMacOS() ? new("AF.Mixer.App.Resources.StringsMac", typeof(LocalizationService).Assembly)
        : null;
    private CultureInfo _currentCulture;
    private IReadOnlyList<string>? _resourceKeys;

    private LocalizationService()
    {
        _currentCulture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de"
            ? CultureInfo.GetCultureInfo("de")
            : CultureInfo.GetCultureInfo("en");
    }

    /// <summary>Gemeinsame Instanz, auch für XAML-Bindungen über <see cref="LocExtension"/>.</summary>
    public static LocalizationService Instance { get; } = new();

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <inheritdoc />
    public event EventHandler? CultureChanged;

    /// <inheritdoc />
    public CultureInfo CurrentCulture => _currentCulture;

    /// <inheritdoc />
    public string this[string resourceKey]
        => OperatingSystem.IsMacOS() ? MacKeyNames.Adapt(textOf(resourceKey)) : textOf(resourceKey);

    /// <inheritdoc />
    public IReadOnlyList<string> ResourceKeys => _resourceKeys ??= ReadResourceKeys();

    /// <inheritdoc />
    public void SetCulture(CultureInfo culture)
    {
        if (Equals(culture, _currentCulture))
        {
            return;
        }

        _currentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(IndexerPropertyName));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentCulture)));
        CultureChanged?.Invoke(this, EventArgs.Empty);
    }

    private string textOf(string resourceKey)
        => _systemTexts?.GetString(resourceKey, _currentCulture) ?? _resourceManager.GetString(resourceKey, _currentCulture) ?? $"[{resourceKey}]";

    // Die Schlüssel stehen in der neutralen (englischen) Ressource; jede Sprache hat dieselben.
    private IReadOnlyList<string> ReadResourceKeys()
    {
        ResourceSet? resourceSet = _resourceManager.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true);
        if (resourceSet is null)
        {
            return [];
        }

        List<string> keys = [];
        foreach (System.Collections.DictionaryEntry entry in resourceSet)
        {
            if (entry.Key is string key)
            {
                keys.Add(key);
            }
        }

        keys.Sort(StringComparer.Ordinal);
        return keys;
    }
}
