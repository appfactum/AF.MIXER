namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>
/// Ein Klang als Teiltöne über der Zeit. Jeder Teilton hat eine Tonhöhe, eine mittlere Stärke (Farbe) und eine Abweichung
/// davon in jedem Bild (Bewegung) – so lassen sich beide getrennt verwandeln. Dazu Geräusch in acht Bändern und der
/// Anschlag als kurzes Stück Original. Unveränderlich; die Stimmen lesen direkt daraus.
/// </summary>
public sealed class PrismaSpectrum
{
    /// <summary>Zahl der Geräuschbänder.</summary>
    public const int NoiseBandCount = 8;

    /// <summary>Kleinste gespeicherte Stärke als Zweierlogarithmus (−84 dB).</summary>
    public const float Floor = -14f;

    internal PrismaSpectrum(string name, bool isHarmonic, double rootFrequency, double framesPerSecond, float[] ratios, float[] color, float[] motion, float[] bend, float[] noise, float[] strike, int strikeRate)
    {
        Name = name;
        IsHarmonic = isHarmonic;
        RootFrequency = rootFrequency;
        FramesPerSecond = framesPerSecond;
        Ratios = ratios;
        Color = color;
        Motion = motion;
        Bend = bend;
        Noise = noise;
        Strike = strike;
        StrikeRate = strikeRate;
        FrameCount = bend.Length;
        HasFormants = isHarmonic && !hasGaps(color);
    }

    /// <summary>Mitten der Geräuschbänder in Hertz, je eine Oktave auseinander.</summary>
    public static IReadOnlyList<float> NoiseCenters { get; } = [120f, 240f, 480f, 960f, 1_920f, 3_840f, 7_680f, 15_360f];

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Die Teiltöne liegen auf ganzen Vielfachen des Grundtons.</summary>
    public bool IsHarmonic { get; }

    /// <summary>
    /// Die Klangfarbe lässt sich zwischen den Teiltönen ablesen. Fehlen in der Reihe Teiltöne (nur ungerade, Primzahlen …),
    /// gehört die Stärke zur Nummer und nicht zur Tonhöhe.
    /// </summary>
    public bool HasFormants { get; }

    /// <summary>Grundton in Hertz.</summary>
    public double RootFrequency { get; }

    /// <summary>Grundton als MIDI-Note.</summary>
    public double RootNote => 69.0 + (12.0 * Math.Log2(RootFrequency / 440.0));

    /// <summary>Bilder je Sekunde.</summary>
    public double FramesPerSecond { get; }

    /// <summary>Zahl der Bilder.</summary>
    public int FrameCount { get; }

    /// <summary>Zahl der Teiltöne.</summary>
    public int PartialCount => Ratios.Length;

    /// <summary>Dauer in Sekunden.</summary>
    public double Seconds => FrameCount / FramesPerSecond;

    /// <summary>Tonhöhe je Teilton in Oktaven über dem Grundton, aufsteigend.</summary>
    internal float[] Ratios { get; }

    /// <summary>Mittlere Stärke je Teilton (Zweierlogarithmus der Amplitude).</summary>
    internal float[] Color { get; }

    /// <summary>Abweichung von der mittleren Stärke, Bild für Bild (Bild × Teiltöne).</summary>
    internal float[] Motion { get; }

    /// <summary>Abweichung der Tonhöhe je Bild in Oktaven.</summary>
    internal float[] Bend { get; }

    /// <summary>Stärke des Geräuschs je Bild und Band.</summary>
    internal float[] Noise { get; }

    /// <summary>Anschlag: der nicht tonale Rest der ersten Millisekunden.</summary>
    internal float[] Strike { get; }

    /// <summary>Abtastrate des Anschlags.</summary>
    internal int StrikeRate { get; }

    /// <summary>Stärke eines Teiltons 0 … 1 in einem Bild (für die Anzeige).</summary>
    public double LevelAt(int partial, int frame)
        => partial < 0 || partial >= PartialCount ? 0.0 : Math.Pow(2.0, Color[partial] + Motion[(Math.Clamp(frame, 0, FrameCount - 1) * PartialCount) + partial]);

    /// <summary>Tonhöhe eines Teiltons in Oktaven über dem Grundton (für die Anzeige).</summary>
    public double OctavesOf(int partial) => partial < PartialCount ? Ratios[partial] : Ratios[^1];

    private static bool hasGaps(float[] color)
    {
        int gaps = 0;
        for (int partial = 1; partial + 1 < Math.Min(color.Length, 24); partial++)
        {
            gaps += color[partial] <= Floor + 1f && color[partial + 1] > Floor + 4f ? 1 : 0;
        }

        return gaps >= 2;
    }

    /// <summary>
    /// Baut ein Spektrum aus Stärken je Bild und Teilton. Gleicht den Pegel an, trennt Farbe und Bewegung.
    /// </summary>
    /// <param name="name">Name.</param>
    /// <param name="isHarmonic">Teiltöne auf ganzen Vielfachen.</param>
    /// <param name="rootFrequency">Grundton in Hertz.</param>
    /// <param name="framesPerSecond">Bilder je Sekunde.</param>
    /// <param name="ratios">Oktaven über dem Grundton.</param>
    /// <param name="levels">Amplituden (Bild × Teiltöne).</param>
    /// <param name="bend">Tonhöhe je Bild in Oktaven.</param>
    /// <param name="noise">Geräusch je Bild und Band (Effektivwert).</param>
    /// <param name="strike">Anschlag.</param>
    /// <param name="strikeRate">Abtastrate des Anschlags.</param>
    internal static PrismaSpectrum Build(string name, bool isHarmonic, double rootFrequency, double framesPerSecond, float[] ratios, float[] levels, float[] bend, float[] noise, float[] strike, int strikeRate)
    {
        int frames = bend.Length;
        int partials = ratios.Length;
        float loudest = 1e-9f;
        for (int frame = 0; frame < frames; frame++)
        {
            float power = 0f;
            foreach (float level in levels.AsSpan(frame * partials, partials))
            {
                power += level * level;
            }

            foreach (float level in noise.AsSpan(frame * NoiseBandCount, NoiseBandCount))
            {
                power += 2f * level * level;
            }

            loudest = MathF.Max(loudest, power);
        }

        float gain = 0.5f / MathF.Sqrt(loudest);
        for (int index = 0; index < noise.Length; index++)
        {
            noise[index] *= gain;
        }

        float[] scaledStrike = [.. strike.Select(sample => sample * gain)];
        float[] color = new float[partials];
        float[] motion = new float[levels.Length];
        for (int partial = 0; partial < partials; partial++)
        {
            // Farbe: mittlere Leistung über den hörbaren Teil. Bei Ausklingendem zählt so vor allem der Anfang.
            double sum = 0.0;
            for (int frame = 0; frame < frames; frame++)
            {
                double level = levels[(frame * partials) + partial] * gain;
                sum += level * level;
            }

            color[partial] = MathF.Max(Floor, (float)(0.5 * Math.Log2(Math.Max(1e-12, sum / frames))));
            for (int frame = 0; frame < frames; frame++)
            {
                float level = levels[(frame * partials) + partial] * gain;
                motion[(frame * partials) + partial] = Math.Clamp(MathF.Log2(MathF.Max(1e-6f, level)) - color[partial], -12f, 6f);
            }
        }

        return new PrismaSpectrum(name, isHarmonic, rootFrequency, framesPerSecond, ratios, color, motion, bend, noise, scaledStrike, strikeRate);
    }
}
