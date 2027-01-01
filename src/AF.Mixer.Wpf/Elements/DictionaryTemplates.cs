using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Markup.Xaml.Templates;

namespace AF.Mixer.Wpf;

/// <summary>
/// Datenvorlagen aus einem Ressourcen-Wörterbuch, die über den Typ ihrer Daten gelten. In WPF findet ein Inhalt sie dort
/// von selbst; Avalonia sucht nur in den <c>DataTemplates</c> der Elemente, und dort hinein kommt diese Brücke.
/// </summary>
public sealed class DictionaryTemplates : IDataTemplate
{
    private static readonly Dictionary<Uri, Dictionary<Type, DataTemplate>> s_loaded = [];
    private Dictionary<Type, DataTemplate> _templates = [];

    /// <summary>Adresse des Wörterbuchs.</summary>
    public Uri? Source
    {
        get;
        set
        {
            field = value;
            _templates = value is null ? [] : load(value);
        }
    }

    /// <inheritdoc />
    public bool Match(object? data) => data is not null && find(data.GetType()) is not null;

    /// <inheritdoc />
    public Control? Build(object? data) => data is null ? null : find(data.GetType())?.Build(data);

    private static Dictionary<Type, DataTemplate> load(Uri source)
    {
        if (!s_loaded.TryGetValue(source, out Dictionary<Type, DataTemplate>? templates))
        {
            templates = [];
            collect((IResourceDictionary)AvaloniaXamlLoader.Load(source), templates);
            s_loaded[source] = templates;
        }

        return templates;
    }

    private static void collect(IResourceDictionary dictionary, Dictionary<Type, DataTemplate> templates)
    {
        foreach (IResourceProvider merged in dictionary.MergedDictionaries)
        {
            if (merged is ResourceInclude { Loaded: { } loaded })
            {
                collect(loaded, templates);
            }
            else if (merged is IResourceDictionary inner)
            {
                collect(inner, templates);
            }
        }

        foreach (object key in dictionary.Keys)
        {
            if (key is Type type && dictionary.TryGetResource(key, null, out object? value) && value is DataTemplate template)
            {
                templates[type] = template;
            }
        }
    }

    private DataTemplate? find(Type type)
    {
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            if (_templates.TryGetValue(current, out DataTemplate? template))
            {
                return template;
            }
        }

        return null;
    }
}
