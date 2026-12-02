using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Die Farben des Design-Systems für Spuren, Szenen und Song-Abschnitte – und das Menü zur Auswahl.</summary>
public static class TrackColorPalette
{
    /// <summary>Token-Namen in Menü-Reihenfolge.</summary>
    public static IReadOnlyList<string> Tokens { get; } =
        ["track-red", "track-orange", "track-amber", "track-green", "track-teal", "track-blue", "track-violet", "track-grey"];

    /// <summary>Menüeinträge: eine Farbe je Eintrag, die aktuelle ist abgehakt.</summary>
    public static IReadOnlyList<MenuEntryViewModel> Menu(ILocalizationService localizationService, string currentToken, Action<string> choose)
    {
        ArgumentNullException.ThrowIfNull(localizationService);
        ArgumentNullException.ThrowIfNull(choose);
        return [.. Tokens.Select(token => MenuEntryViewModel.Item(
            localizationService["Color_" + token],
            new RelayCommand(() => choose(token)),
            string.Equals(token, currentToken, StringComparison.Ordinal)))];
    }
}
