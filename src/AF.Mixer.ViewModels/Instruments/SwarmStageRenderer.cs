using System.Numerics;
using AF.Mixer.Dsp.Instruments.Swarm;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Zeichnet die Bühne von AF Schwarm in ein Pixelbild (BGRA, 32 Bit): jeder Lichtpunkt ist eine klingende Stimme – Höhe =
/// Tonhöhe, waagerecht = Stereoposition, Größe = Pegel – und zieht einen Schweif. Linien zeigen die Zieltöne; sie
/// leuchten bei der Ankunft auf. Rechnet ohne WPF und ohne Speicher je Bild, damit 60 Bilder pro Sekunde wenig kosten.
/// </summary>
public sealed class SwarmStageRenderer
{
    /// <summary>Tiefste gezeigte Tonhöhe (MIDI-Note).</summary>
    public const double LowestPitch = 22.0;

    /// <summary>Höchste gezeigte Tonhöhe.</summary>
    public const double HighestPitch = 105.0;

    private const double PanShare = 0.94;
    private const uint Opaque = 0xFF00_0000;

    // Farben der Schichten (Rot, Grün, Blau): Tief rot, Mitte orange, Hoch blau.
    private static readonly (int Red, int Green, int Blue)[] s_layerColors = [(0xF0, 0x70, 0x7E), (0xF0, 0xA5, 0x3A), (0x5F, 0xD0, 0xE6)];

    private readonly SwarmVoiceState[] _voices = new SwarmVoiceState[SwarmSynthesizer.VoiceCount];
    private readonly (double Horizontal, double Vertical)[] _previous = new (double, double)[SwarmSynthesizer.VoiceCount];
    private uint[] _light = [];
    private uint[] _ground = [];

    /// <summary>Erzeugt die Bühne.</summary>
    public SwarmStageRenderer()
    {
        Array.Fill(_previous, (double.NaN, double.NaN));
    }

    /// <summary>Dauer des Schweifs (Film: bildfüllend länger).</summary>
    public double TrailSeconds { get; set; } = 0.13;

    /// <summary>Breite in Pixeln.</summary>
    public int Width { get; private set; }

    /// <summary>Höhe in Pixeln.</summary>
    public int Height { get; private set; }

    /// <summary>Fertiges Bild, Zeile für Zeile (BGRA).</summary>
    public uint[] Pixels { get; private set; } = [];

    /// <summary>Es leuchtet noch etwas (sonst muss nicht neu gezeichnet werden).</summary>
    public bool HasLight { get; private set; }

    /// <summary>Senkrechte Lage einer Tonhöhe (0 = oben, 1 = unten).</summary>
    public static double VerticalShare(double pitch) => 1.0 - ((pitch - LowestPitch) / (HighestPitch - LowestPitch));

    /// <summary>Tonhöhe zu einer senkrechten Lage.</summary>
    public static double PitchAt(double verticalShare) => LowestPitch + ((1.0 - verticalShare) * (HighestPitch - LowestPitch));

    /// <summary>Waagerechte Lage einer Stereoposition (0 = links, 1 = rechts).</summary>
    public static double HorizontalShare(double pan) => 0.5 + (0.5 * PanShare * pan);

    /// <summary>Stereoposition zu einer waagerechten Lage.</summary>
    public static double PanAt(double horizontalShare) => Math.Clamp((horizontalShare - 0.5) / (0.5 * PanShare), -1.0, 1.0);

    /// <summary>Setzt die Bildgröße; bei einer Änderung beginnt das Bild leer.</summary>
    public void Resize(int width, int height)
    {
        width = Math.Clamp(width, 1, 8_192);
        height = Math.Clamp(height, 1, 8_192);
        if (width == Width && height == Height)
        {
            return;
        }

        Width = width;
        Height = height;
        _light = new uint[width * height];
        _ground = new uint[width * height];
        Pixels = new uint[width * height];
        Array.Fill(_previous, (double.NaN, double.NaN));
        drawGround();
        _ground.CopyTo(Pixels, 0);
        HasLight = false;
    }

    /// <summary>Zeichnet das nächste Bild.</summary>
    /// <param name="swarm">Instrument (null = nur ausklingen lassen).</param>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    public void Draw(SwarmSynthesizer? swarm, double elapsedSeconds)
    {
        if (_light.Length == 0)
        {
            return;
        }

        fade(Math.Exp(-Math.Clamp(elapsedSeconds, 0.001, 0.2) / TrailSeconds));
        bool isSounding = false;
        if (swarm is not null)
        {
            swarm.CopyStage(_voices);
            for (int voiceIndex = 0; voiceIndex < _voices.Length; voiceIndex++)
            {
                isSounding |= drawVoice(voiceIndex);
            }
        }

        compose();
        if (isSounding && swarm is { IsGateOpen: true })
        {
            drawTargets(Math.Clamp(1.0 - (Math.Abs(swarm.BeatsSinceArrival) * 1.4), 0.0, 1.0));
        }

        HasLight = isSounding || _light.AsSpan().IndexOfAnyExcept(0u) >= 0;
    }

    private void drawGround()
    {
        Array.Fill(_ground, Opaque | 0x0007_080C);
        for (int pitch = 24; pitch < HighestPitch; pitch += 12)
        {
            int line = (int)(VerticalShare(pitch) * Height);
            if (line >= 0 && line < Height)
            {
                _ground.AsSpan(line * Width, Width).Fill(Opaque | 0x0016_181F);
            }
        }

        // Mitte des Stereobilds.
        for (int line = 0; line < Height; line++)
        {
            _ground[(line * Width) + (Width / 2)] = Opaque | 0x0012_141A;
        }
    }

    // Schweif: das Licht des letzten Bilds wird schwächer (16 bzw. 32 Farbwerte auf einmal).
    private void fade(double share)
    {
        ushort factor = (ushort)Math.Clamp((int)(share * 256.0), 0, 255);
        Span<byte> bytes = MemoryMarshal.AsBytes(_light.AsSpan());
        int index = 0;
        Vector<ushort> factors = new(factor);
        for (; index <= bytes.Length - Vector<byte>.Count; index += Vector<byte>.Count)
        {
            Span<byte> part = bytes[index..];
            Vector.Widen(new Vector<byte>(part), out Vector<ushort> lower, out Vector<ushort> upper);
            Vector.Narrow((lower * factors) >>> 8, (upper * factors) >>> 8).CopyTo(part);
        }

        for (; index < bytes.Length; index++)
        {
            bytes[index] = (byte)((bytes[index] * factor) >> 8);
        }
    }

    // Untergrund und Licht zusammenzählen, an Weiß begrenzt.
    private void compose()
    {
        ReadOnlySpan<byte> light = MemoryMarshal.AsBytes(_light.AsSpan());
        ReadOnlySpan<byte> ground = MemoryMarshal.AsBytes(_ground.AsSpan());
        Span<byte> pixels = MemoryMarshal.AsBytes(Pixels.AsSpan());
        int index = 0;
        for (; index <= pixels.Length - Vector<byte>.Count; index += Vector<byte>.Count)
        {
            Vector.AddSaturate(new Vector<byte>(light[index..]), new Vector<byte>(ground[index..])).CopyTo(pixels[index..]);
        }

        for (; index < pixels.Length; index++)
        {
            pixels[index] = (byte)Math.Min(255, light[index] + ground[index]);
        }
    }

    // Eine Stimme: weicher Schein in der Farbe der Schicht, heller Kern, dazwischen der Weg seit dem letzten Bild.
    private bool drawVoice(int voiceIndex)
    {
        SwarmVoiceState voice = _voices[voiceIndex];
        if (voice.Level < 0.004f)
        {
            _previous[voiceIndex] = (double.NaN, double.NaN);
            return false;
        }

        double horizontal = HorizontalShare(voice.Pan) * Width;
        double vertical = VerticalShare(voice.Pitch) * Height;
        double radius = Math.Max(Height, Width * 0.32) * (0.007 + (0.019 * Math.Sqrt(voice.Level)));
        (double fromHorizontal, double fromVertical) = _previous[voiceIndex];
        _previous[voiceIndex] = (horizontal, vertical);
        (int red, int green, int blue) = s_layerColors[Math.Clamp(voice.Layer, 0, s_layerColors.Length - 1)];
        if (!double.IsNaN(fromHorizontal))
        {
            double distance = Math.Sqrt(((horizontal - fromHorizontal) * (horizontal - fromHorizontal)) + ((vertical - fromVertical) * (vertical - fromVertical)));
            int steps = (int)Math.Min(64.0, distance / Math.Max(1.0, radius * 0.4));
            for (int step = 1; step < steps; step++)
            {
                double share = (double)step / steps;
                splat(fromHorizontal + ((horizontal - fromHorizontal) * share), fromVertical + ((vertical - fromVertical) * share), radius * 0.6, red, green, blue, 0.5);
            }
        }

        splat(horizontal, vertical, radius * 2.6, red, green, blue, 0.16);
        splat(horizontal, vertical, radius, red, green, blue, 0.5);
        splat(horizontal, vertical, radius * 0.6, 0xFF, 0xF2, 0xDC, 0.75);
        return true;
    }

    // Runder Lichtfleck mit weichem Rand, zum vorhandenen Licht addiert.
    private void splat(double centerHorizontal, double centerVertical, double radius, int red, int green, int blue, double strength)
    {
        int firstColumn = Math.Max(0, (int)Math.Floor(centerHorizontal - radius));
        int lastColumn = Math.Min(Width - 1, (int)Math.Ceiling(centerHorizontal + radius));
        int firstLine = Math.Max(0, (int)Math.Floor(centerVertical - radius));
        int lastLine = Math.Min(Height - 1, (int)Math.Ceiling(centerVertical + radius));
        float inverseSquare = (float)(1.0 / (radius * radius));
        float scale = (float)(strength * 256.0);
        for (int line = firstLine; line <= lastLine; line++)
        {
            float verticalDistance = (float)(line + 0.5 - centerVertical);
            Span<uint> row = _light.AsSpan(line * Width, Width);
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                float horizontalDistance = (float)(column + 0.5 - centerHorizontal);
                float remaining = 1f - (((horizontalDistance * horizontalDistance) + (verticalDistance * verticalDistance)) * inverseSquare);
                if (remaining <= 0f)
                {
                    continue;
                }

                int weight = (int)(remaining * remaining * scale);
                uint pixel = row[column];
                int newBlue = Math.Min(255, (int)(pixel & 0xFF) + ((blue * weight) >> 8));
                int newGreen = Math.Min(255, (int)((pixel >> 8) & 0xFF) + ((green * weight) >> 8));
                int newRed = Math.Min(255, (int)((pixel >> 16) & 0xFF) + ((red * weight) >> 8));
                row[column] = (uint)(newBlue | (newGreen << 8) | (newRed << 16));
            }
        }
    }

    // Zieltöne als Linien; „nearness“ 1 = gerade angekommen.
    private void drawTargets(double nearness)
    {
        Span<int> drawn = stackalloc int[SwarmSynthesizer.VoiceCount];
        int count = 0;
        int weight = (int)(256.0 * (0.10 + (0.45 * nearness)));
        int thickness = Math.Max(1, Height / 400);
        foreach (SwarmVoiceState voice in _voices)
        {
            int key = ((int)Math.Round(voice.TargetPitch) * 4) + voice.Layer;
            if (drawn[..count].Contains(key))
            {
                continue;
            }

            drawn[count++] = key;
            (int red, int green, int blue) = s_layerColors[Math.Clamp(voice.Layer, 0, s_layerColors.Length - 1)];
            int firstLine = (int)(VerticalShare(voice.TargetPitch) * Height);
            for (int line = Math.Max(0, firstLine); line < Math.Min(Height, firstLine + thickness); line++)
            {
                Span<uint> row = Pixels.AsSpan(line * Width, Width);
                for (int column = 0; column < row.Length; column++)
                {
                    uint pixel = row[column];
                    int newBlue = Math.Min(255, (int)(pixel & 0xFF) + ((blue * weight) >> 8));
                    int newGreen = Math.Min(255, (int)((pixel >> 8) & 0xFF) + ((green * weight) >> 8));
                    int newRed = Math.Min(255, (int)((pixel >> 16) & 0xFF) + ((red * weight) >> 8));
                    row[column] = Opaque | (uint)(newBlue | (newGreen << 8) | (newRed << 16));
                }
            }
        }
    }
}
