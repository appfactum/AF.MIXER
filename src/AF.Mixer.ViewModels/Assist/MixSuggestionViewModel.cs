using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Art eines Mix-Vorschlags (auch Schlüssel zum Abschalten).</summary>
public enum MixSuggestionKind
{
    /// <summary>Kick und Bass überlagern sich in den Tiefen.</summary>
    LowEndOverlap,

    /// <summary>Spur mit zu viel Tiefen-Mulm (nicht Kick oder Bass).</summary>
    Muddy,

    /// <summary>Spur deutlich lauter als der Rest.</summary>
    TooLoud,

    /// <summary>Spur kaum hörbar.</summary>
    TooQuiet,
}

/// <summary>
/// Ein Vorschlag des Mix-Checks mit Erklärung und bis zu zwei Lösungen, die als normale, rückgängig machbare Änderungen
/// ausgeführt werden. Bei Überlagerungen zeigt er die Spektren beider Spuren mit dem betroffenen Bereich.
/// </summary>
public sealed class MixSuggestionViewModel : ObservableObject
{
    internal MixSuggestionViewModel(MixSuggestionKind kind, string key, string title, string detail, MixCheckState severity)
    {
        Kind = kind;
        Key = key;
        Title = title;
        Detail = detail;
        Severity = severity;
    }

    /// <summary>Art.</summary>
    public MixSuggestionKind Kind { get; }

    /// <summary>Eindeutiger Schlüssel (Art und Spuren) – zum Ignorieren.</summary>
    public string Key { get; }

    /// <summary>Titel („Kick und Bass überlagern sich“).</summary>
    public string Title { get; }

    /// <summary>Erklärung.</summary>
    public string Detail { get; }

    /// <summary>Schwere.</summary>
    public MixCheckState Severity { get; }

    /// <summary>True bei Problem (sonst Hinweis).</summary>
    public bool IsProblem => Severity == MixCheckState.Problem;

    /// <summary>Text der Hauptlösung.</summary>
    public string PrimaryActionText { get; init; } = string.Empty;

    /// <summary>Hauptlösung.</summary>
    public IRelayCommand? PrimaryCommand { get; init; }

    /// <summary>Text der zweiten Lösung (leer = keine).</summary>
    public string SecondaryActionText { get; init; } = string.Empty;

    /// <summary>Zweite Lösung.</summary>
    public IRelayCommand? SecondaryCommand { get; init; }

    /// <summary>True mit zweiter Lösung.</summary>
    public bool HasSecondaryAction => SecondaryCommand is not null;

    /// <summary>Spektrum der ersten Spur (0 … 1 je Band); leer = keine Grafik.</summary>
    public IReadOnlyList<double> FirstSpectrum { get; init; } = [];

    /// <summary>Spektrum der zweiten Spur.</summary>
    public IReadOnlyList<double> SecondSpectrum { get; init; } = [];

    /// <summary>Hervorgehobener Bereich (erstes Band).</summary>
    public int HighlightFirstBand { get; init; }

    /// <summary>Hervorgehobener Bereich (letztes Band).</summary>
    public int HighlightLastBand { get; init; }

    /// <summary>Beschriftung des Bereichs („60–100 Hz“).</summary>
    public string HighlightText { get; init; } = string.Empty;

    /// <summary>Name der ersten Spur (Legende).</summary>
    public string FirstName { get; init; } = string.Empty;

    /// <summary>Name der zweiten Spur (Legende).</summary>
    public string SecondName { get; init; } = string.Empty;

    /// <summary>Farbe der ersten Spur (Ressourcenschlüssel).</summary>
    public string FirstColorKey { get; init; } = string.Empty;

    /// <summary>Farbe der zweiten Spur.</summary>
    public string SecondColorKey { get; init; } = string.Empty;

    /// <summary>True mit Spektren-Grafik.</summary>
    public bool HasSpectra => FirstSpectrum.Count > 0;
}
