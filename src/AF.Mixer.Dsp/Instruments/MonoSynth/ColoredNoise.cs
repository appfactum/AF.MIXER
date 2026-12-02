namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Farbe des Rauschgenerators.</summary>
public enum NoiseColor
{
    /// <summary>Weißes Rauschen: gleiche Energie je Hertz, hell.</summary>
    White,

    /// <summary>Rosa Rauschen: gleiche Energie je Oktave, ausgewogen.</summary>
    Pink,

    /// <summary>Rotes (braunes) Rauschen: stark zu den Tiefen geneigt, dunkel und rumpelnd.</summary>
    Red,
}

/// <summary>
/// Allokationsfreier Rauschgenerator in drei Farben. Rosa nach Paul Kellet (Summe gefilterter Anteile), Rot als
/// leckender Integrator. Alle Farben haben etwa denselben Effektivwert.
/// </summary>
public sealed class ColoredNoise
{
    private uint _randomState;
    private double _pink0;
    private double _pink1;
    private double _pink2;
    private double _pink3;
    private double _pink4;
    private double _pink5;
    private double _pink6;
    private double _red;

    /// <summary>Erzeugt den Generator mit festem Startwert (gleiches Ergebnis bei jedem Rendern).</summary>
    public ColoredNoise(uint seed)
    {
        _randomState = seed == 0 ? 0x2545F491u : seed;
    }

    /// <summary>Gewählte Farbe.</summary>
    public NoiseColor Color { get; set; } = NoiseColor.White;

    /// <summary>Nächster Wert, etwa ±1.</summary>
    public double Next()
    {
        double white = NextWhite();
        switch (Color)
        {
            case NoiseColor.Pink:
                _pink0 = (0.99886 * _pink0) + (white * 0.0555179);
                _pink1 = (0.99332 * _pink1) + (white * 0.0750759);
                _pink2 = (0.96900 * _pink2) + (white * 0.1538520);
                _pink3 = (0.86650 * _pink3) + (white * 0.3104856);
                _pink4 = (0.55000 * _pink4) + (white * 0.5329522);
                _pink5 = (-0.7616 * _pink5) - (white * 0.0168980);
                double pink = _pink0 + _pink1 + _pink2 + _pink3 + _pink4 + _pink5 + _pink6 + (white * 0.5362);
                _pink6 = white * 0.115926;
                return pink * 0.2;
            case NoiseColor.Red:
                _red = AudioMath.FlushTiny((0.997 * _red) + (white * 0.06));
                return _red * 1.6;
            default:
                return white;
        }
    }

    private double NextWhite()
    {
        uint state = _randomState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _randomState = state;
        return (((state / (double)uint.MaxValue) * 2.0) - 1.0) * 0.8;
    }
}
