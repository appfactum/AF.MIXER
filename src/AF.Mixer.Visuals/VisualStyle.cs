using AF.Mixer.Visuals.Styles;

namespace AF.Mixer.Visuals;

/// <summary>Ein Stil: zeichnet aus einer <see cref="VisualScene"/> ein Bild in 1920 × 1080 gedachten Punkten.</summary>
public abstract class VisualStyle
{
    /// <summary>Breite des gedachten Bildes; der Aufrufer skaliert.</summary>
    public const float Width = 1_920f;

    /// <summary>Höhe des gedachten Bildes.</summary>
    public const float Height = 1_080f;

    /// <summary>Kennung für Projektdatei und Übersetzung.</summary>
    public abstract string Identifier { get; }

    /// <summary>Farben des Stils.</summary>
    public abstract VisualColors OwnColors { get; }

    /// <summary>True für Stile auf hellem Grund (Farbwelten geben ihnen einen hellen Grundton).</summary>
    public virtual bool IsLight => false;

    /// <summary>Alle Stile in der Reihenfolge der Auswahl.</summary>
    public static IReadOnlyList<VisualStyle> All { get; } = [new NeonKeysStyle(), new NeonCityStyle(), new TypePosterStyle()];

    /// <summary>Stil zu einer Kennung (unbekannt: der erste).</summary>
    public static VisualStyle Find(string? identifier)
        => All.FirstOrDefault(style => string.Equals(style.Identifier, identifier, StringComparison.Ordinal)) ?? All[0];

    /// <summary>Zeichnet das Bild.</summary>
    public abstract void Draw(VisualPainter painter, VisualScene scene);
}
