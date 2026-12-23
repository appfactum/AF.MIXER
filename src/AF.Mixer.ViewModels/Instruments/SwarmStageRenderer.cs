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
    private ulong[] _light = [];
    private uint[] _ground = [];

    /// <summary>Erzeugt die Bühne.</summary>
    public SwarmStageRenderer()
    {
        Array.Fill(_previous, (double.NaN, double.NaN));
    }

    /// <summary>Dauer der Schweife (Zeit, in der sie auf gut ein Drittel verblassen).</summary>
    public double TrailSeconds { get; set; } = 0.16;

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
        _light = new ulong[width * height];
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

        double fadeShare = Math.Exp(-Math.Clamp(elapsedSeconds, 0.001, 0.2) / TrailSeconds);
        fade(fadeShare);
        bool isSounding = false;
        if (swarm is not null)
        {
            swarm.CopyStage(_voices);
            for (int voiceIndex = 0; voiceIndex < _voices.Length; voiceIndex++)
            {
                isSounding |= drawTrail(voiceIndex, fadeShare);
            }
        }

        HasLight = compose() || isSounding;
        if (!isSounding)
        {
            return;
        }

        if (swarm is { IsGateOpen: true })
        {
            drawTargets(Math.Clamp(1.0 - (Math.Abs(swarm.BeatsSinceArrival) * 1.4), 0.0, 1.0));
        }

        foreach (SwarmVoiceState voice in _voices)
        {
            drawVoice(voice);
        }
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

    // Schweif: das Licht des letzten Bilds wird schwächer (je Farbe 16 Bit, damit auch schwache Reste ihre Farbe behalten).
    private void fade(double share)
    {
        uint factor = (uint)Math.Clamp((int)(share * 65_536.0), 0, 65_535);
        Span<ushort> values = MemoryMarshal.Cast<ulong, ushort>(_light.AsSpan());
        Vector<uint> factors = new(factor);
        int index = 0;
        for (; index <= values.Length - Vector<ushort>.Count; index += Vector<ushort>.Count)
        {
            Span<ushort> part = values[index..];
            Vector.Widen(new Vector<ushort>(part), out Vector<uint> lower, out Vector<uint> upper);
            Vector.Narrow((lower * factors) >>> 16, (upper * factors) >>> 16).CopyTo(part);
        }

        for (; index < values.Length; index++)
        {
            values[index] = (ushort)((values[index] * factor) >> 16);
        }
    }

    // Untergrund und Schweife zusammenzählen, an Weiß begrenzt; liefert, ob noch etwas leuchtet.
    private bool compose()
    {
        ReadOnlySpan<ushort> light = MemoryMarshal.Cast<ulong, ushort>(_light.AsSpan());
        ReadOnlySpan<byte> ground = MemoryMarshal.AsBytes(_ground.AsSpan());
        Span<byte> pixels = MemoryMarshal.AsBytes(Pixels.AsSpan());
        Vector<byte> brightest = Vector<byte>.Zero;
        bool hasLight = false;
        int index = 0;
        for (; index <= pixels.Length - Vector<byte>.Count; index += Vector<byte>.Count)
        {
            Vector<ushort> lower = new Vector<ushort>(light[index..]) >>> 8;
            Vector<ushort> upper = new Vector<ushort>(light[(index + Vector<ushort>.Count)..]) >>> 8;
            Vector<byte> bytes = Vector.Narrow(lower, upper);
            brightest |= bytes;
            Vector.AddSaturate(bytes, new Vector<byte>(ground[index..])).CopyTo(pixels[index..]);
        }

        for (; index < pixels.Length; index++)
        {
            hasLight |= light[index] >= 256;
            pixels[index] = (byte)Math.Min(255, (light[index] >> 8) + ground[index]);
        }

        return hasLight || brightest != Vector<byte>.Zero;
    }

    // Schweif einer Stimme: der Weg seit dem letzten Bild. Wie hell er wird, hängt vom Weg ab und nicht von der Bildrate.
    private bool drawTrail(int voiceIndex, double fadeShare)
    {
        SwarmVoiceState voice = _voices[voiceIndex];
        if (voice.Level < 0.004f)
        {
            _previous[voiceIndex] = (double.NaN, double.NaN);
            return false;
        }

        (double horizontal, double vertical, double radius) = placeOf(voice);
        (double fromHorizontal, double fromVertical) = _previous[voiceIndex];
        _previous[voiceIndex] = (horizontal, vertical);
        if (double.IsNaN(fromHorizontal))
        {
            return true;
        }

        double width = radius * 0.7;
        double distance = Math.Sqrt(((horizontal - fromHorizontal) * (horizontal - fromHorizontal)) + ((vertical - fromVertical) * (vertical - fromVertical)));
        int steps = Math.Clamp((int)Math.Ceiling(distance / (width * 0.5)), 1, 96);
        double strength = 0.6 * Math.Max(1.0 - fadeShare, Math.Min(0.4, distance / (width * 2.0)));
        (int red, int green, int blue) = colorOf(voice);
        for (int step = 1; step <= steps; step++)
        {
            double share = (double)step / steps;
            addLight(fromHorizontal + ((horizontal - fromHorizontal) * share), fromVertical + ((vertical - fromVertical) * share), width, red, green, blue, strength);
        }

        return true;
    }

    // Die Stimme selbst: Schein in der Farbe der Schicht und heller Kern, in jedem Bild frisch gezeichnet.
    private void drawVoice(SwarmVoiceState voice)
    {
        if (voice.Level < 0.004f)
        {
            return;
        }

        (double horizontal, double vertical, double radius) = placeOf(voice);
        (int red, int green, int blue) = colorOf(voice);
        addGlow(horizontal, vertical, radius * 3.4, red, green, blue, 0.30);
        addGlow(horizontal, vertical, radius * 1.25, red, green, blue, 0.95);
        addGlow(horizontal, vertical, radius * 0.7, 0xFF, 0xF2, 0xDC, 0.95);
    }

    private (double Horizontal, double Vertical, double Radius) placeOf(SwarmVoiceState voice)
        => (HorizontalShare(voice.Pan) * Width, VerticalShare(voice.Pitch) * Height, Math.Max(Height, Width * 0.32) * (0.005 + (0.014 * Math.Sqrt(voice.Level))));

    private static (int Red, int Green, int Blue) colorOf(SwarmVoiceState voice) => s_layerColors[Math.Clamp(voice.Layer, 0, s_layerColors.Length - 1)];

    // Runder Lichtfleck mit weichem Rand, zum Schweif addiert (16 Bit je Farbe).
    private void addLight(double centerHorizontal, double centerVertical, double radius, int red, int green, int blue, double strength)
    {
        (int firstColumn, int lastColumn, int firstLine, int lastLine) = areaOf(centerHorizontal, centerVertical, radius);
        float inverseSquare = (float)(1.0 / (radius * radius));
        float scale = (float)(strength * 256.0);
        for (int line = firstLine; line <= lastLine; line++)
        {
            float verticalDistance = (float)(line + 0.5 - centerVertical);
            Span<ulong> row = _light.AsSpan(line * Width, Width);
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                float horizontalDistance = (float)(column + 0.5 - centerHorizontal);
                float remaining = 1f - (((horizontalDistance * horizontalDistance) + (verticalDistance * verticalDistance)) * inverseSquare);
                if (remaining <= 0f)
                {
                    continue;
                }

                float weight = remaining * remaining * scale;
                ulong pixel = row[column];
                ulong newBlue = Math.Min(65_535UL, (pixel & 0xFFFF) + (ulong)(blue * weight));
                ulong newGreen = Math.Min(65_535UL, ((pixel >> 16) & 0xFFFF) + (ulong)(green * weight));
                ulong newRed = Math.Min(65_535UL, ((pixel >> 32) & 0xFFFF) + (ulong)(red * weight));
                row[column] = newBlue | (newGreen << 16) | (newRed << 32);
            }
        }
    }

    // Derselbe Fleck, direkt ins fertige Bild addiert.
    private void addGlow(double centerHorizontal, double centerVertical, double radius, int red, int green, int blue, double strength)
    {
        (int firstColumn, int lastColumn, int firstLine, int lastLine) = areaOf(centerHorizontal, centerVertical, radius);
        float inverseSquare = (float)(1.0 / (radius * radius));
        float scale = (float)(strength * 256.0);
        for (int line = firstLine; line <= lastLine; line++)
        {
            float verticalDistance = (float)(line + 0.5 - centerVertical);
            Span<uint> row = Pixels.AsSpan(line * Width, Width);
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                float horizontalDistance = (float)(column + 0.5 - centerHorizontal);
                float remaining = 1f - (((horizontalDistance * horizontalDistance) + (verticalDistance * verticalDistance)) * inverseSquare);
                if (remaining > 0f)
                {
                    row[column] = brighten(row[column], red, green, blue, (int)(remaining * remaining * scale));
                }
            }
        }
    }

    private (int FirstColumn, int LastColumn, int FirstLine, int LastLine) areaOf(double centerHorizontal, double centerVertical, double radius) => (
        Math.Max(0, (int)Math.Floor(centerHorizontal - radius)), Math.Min(Width - 1, (int)Math.Ceiling(centerHorizontal + radius)),
        Math.Max(0, (int)Math.Floor(centerVertical - radius)), Math.Min(Height - 1, (int)Math.Ceiling(centerVertical + radius)));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint brighten(uint pixel, int red, int green, int blue, int weight)
    {
        int newBlue = Math.Min(255, (int)(pixel & 0xFF) + ((blue * weight) >> 8));
        int newGreen = Math.Min(255, (int)((pixel >> 8) & 0xFF) + ((green * weight) >> 8));
        int newRed = Math.Min(255, (int)((pixel >> 16) & 0xFF) + ((red * weight) >> 8));
        return Opaque | (uint)(newBlue | (newGreen << 8) | (newRed << 16));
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
                    row[column] = brighten(row[column], red, green, blue, weight);
                }
            }
        }
    }
}
