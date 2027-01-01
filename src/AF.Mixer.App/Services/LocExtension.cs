
namespace AF.Mixer.App.Services;

/// <summary>
/// Markup-Erweiterung für übersetzte Texte: <c>Text="{loc:Loc Transport_Play}"</c>.
/// Die Bindung aktualisiert sich automatisch beim Sprachwechsel.
/// </summary>
public sealed class LocExtension
{
    /// <summary>Erzeugt die Erweiterung ohne Schlüssel (für XAML-Eigenschaftssyntax).</summary>
    public LocExtension()
    {
    }

    /// <summary>Erzeugt die Erweiterung mit Ressourcenschlüssel.</summary>
    public LocExtension(string key)
    {
        Key = key;
    }

    /// <summary>Ressourcenschlüssel in Strings.resx.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Liefert die Bindung auf den übersetzten Text.</summary>
    public object ProvideValue(IServiceProvider serviceProvider)
    {
        return new Avalonia.Data.ReflectionBinding(nameof(LocalizedText.Value))
        {
            Source = LocalizedText.For(Key),
            Mode = BindingMode.OneWay,
        };
    }
}

/// <summary>
/// Ein übersetzter Text. Je Schlüssel gibt es einen, den sich alle Bindungen teilen: Beim Sprachwechsel meldet er sich
/// einmal, statt dass jede Bindung den ganzen Übersetzungsdienst beobachtet.
/// </summary>
public sealed class LocalizedText : System.ComponentModel.INotifyPropertyChanged
{
    private static readonly Dictionary<string, LocalizedText> s_texts = [];
    private readonly string _key;

    private LocalizedText(string key)
    {
        _key = key;
        LocalizationService.Instance.CultureChanged += (_, _) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Value)));
    }

    /// <inheritdoc />
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Text in der eingestellten Sprache.</summary>
    public string Value => LocalizationService.Instance[_key];

    /// <summary>Gemeinsamer Text zu einem Schlüssel.</summary>
    public static LocalizedText For(string key)
    {
        if (!s_texts.TryGetValue(key, out LocalizedText? text))
        {
            text = new LocalizedText(key);
            s_texts[key] = text;
        }

        return text;
    }
}
