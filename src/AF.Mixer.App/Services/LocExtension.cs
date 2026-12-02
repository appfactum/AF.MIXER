using System.Windows.Data;
using System.Windows.Markup;

namespace AF.Mixer.App.Services;

/// <summary>
/// Markup-Erweiterung für übersetzte Texte: <c>Text="{loc:Loc Transport_Play}"</c>.
/// Die Bindung aktualisiert sich automatisch beim Sprachwechsel.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class LocExtension : MarkupExtension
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
    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        Binding localizedBinding = new($"[{Key}]")
        {
            Source = LocalizationService.Instance,
            Mode = BindingMode.OneWay,
        };
        return localizedBinding.ProvideValue(serviceProvider);
    }
}
