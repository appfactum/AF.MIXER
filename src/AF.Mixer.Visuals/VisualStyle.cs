using AF.Mixer.Visuals.Styles;
using AF.Mixer.Visuals.Styles.Graphs;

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
    public static IReadOnlyList<VisualStyle> All { get; } = 
    [
        new NeonKeysStyle(), new NeonCityStyle(), new CassetteStyle(), new CompactDiscStyle(), new StickDancersStyle(), new AndroidStyle(), new NeonBlasterStyle(), new NeonRacerStyle(), new BreakdanceStyle(), new CoasterStyle(), new PinballStyle(), new NightTrainStyle(), new TelevisionWallStyle(), new TechnoStyle(), new RockStyle(), new HardRockStyle(), new IndustrialStyle(),
        new SoundGardenStyle(), new DeepSeaStyle(), new KaleidoscopeStyle(), new InkStyle(), new OrbitsStyle(), new AuroraStyle(),
        new PaperStyle(), new RecordStyle(), new PixelHeroStyle(), new MarblesStyle(), new StainedGlassStyle(), new FireworksStyle(),
        new SoundRidgesStyle(), new TypePosterStyle(),
        new SpectrumStyle(), new WaveBandStyle(), new RingSpectrumStyle(), new ColumnFieldStyle(),
        new SoundCurveStyle(), new ChordCircleStyle(), new SoundSphereStyle(), new VoiceLinesStyle(),
    ];

    /// <summary>Stil zu einer Kennung (unbekannt: der erste).</summary>
    public static VisualStyle Find(string? identifier)
        => All.FirstOrDefault(style => string.Equals(style.Identifier, identifier, StringComparison.Ordinal)) ?? All[0];

    /// <summary>Zeichnet das Bild.</summary>
    public abstract void Draw(VisualPainter painter, VisualScene scene);

    /// <summary>Sinus als kurze Zahl; der Winkel darf mit der Songzeit wachsen.</summary>
    protected static float Sine(double angle) => (float)Math.Sin(angle);

    /// <summary>Wert zwischen zwei Werten (0 = erster, 1 = zweiter).</summary>
    protected static float Between(float first, float second, float share) => first + ((second - first) * share);

    /// <summary>Rest einer Teilung, immer zwischen 0 und <paramref name="length"/> (endlos laufende Hintergründe).</summary>
    protected static float Wrap(double value, double length) => (float)(value - (Math.Floor(value / length) * length));
}
