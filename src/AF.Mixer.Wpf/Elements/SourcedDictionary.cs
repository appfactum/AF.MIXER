using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace AF.Mixer.Wpf;

/// <summary>Ressourcen aus einer XAML-Datei, die sich (anders als <c>ResourceInclude</c>) im Quelltext überschreiben lassen.</summary>
public sealed class SourcedDictionary : ResourceDictionary
{
    /// <summary>Adresse der Datei („avares://…“); das Setzen lädt sie.</summary>
    public Uri? Source
    {
        get;
        set
        {
            field = value;
            MergedDictionaries.Clear();
            if (value is not null)
            {
                MergedDictionaries.Add((ResourceDictionary)AvaloniaXamlLoader.Load(value));
            }
        }
    }
}
