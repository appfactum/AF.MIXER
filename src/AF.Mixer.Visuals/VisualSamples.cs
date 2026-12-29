using AF.Mixer.Model;

namespace AF.Mixer.Visuals;

/// <summary>Kleine Vorschaubilder der Stile aus einem eingebauten Beispiel – unabhängig vom geöffneten Song.</summary>
public static class VisualSamples
{
    private const double ExampleTime = 9.3;
    private const int HistorySteps = 135;

    private static readonly Lazy<VisualSong> ExampleSong = new(createSong);

    /// <summary>Das Beispiel: Bass, Akkorde, Melodie und Schlagzeug über acht Takte.</summary>
    public static VisualSong Song => ExampleSong.Value;

    /// <summary>Szene mitten im Beispiel.</summary>
    public static VisualScene CreateScene(VisualStyle style, VisualPalette palette, double time = ExampleTime)
    {
        ArgumentNullException.ThrowIfNull(palette);
        VisualScene scene = new() { Song = Song, Time = time, Title = "AF.MIXER", Colors = palette.ColorsFor(style) };

        // Ein erfundener Verlauf, der bis zum Bild selbst wandert (für die Stile mit Blick zurück).
        for (int step = HistorySteps; step >= 0; step--)
        {
            for (int band = 0; band < SoundFrame.BandCount; band++)
            {
                float slope = 1f - (0.5f * band / SoundFrame.BandCount);
                float swing = 0.75f + (0.25f * MathF.Sin((step * 0.21f) + (band * 0.5f)));
                scene.Sound.Bands[band] = Math.Clamp(slope * swing * (0.3f + (0.7f * VisualPainter.Noise(band, 11))), 0f, 1f);
            }

            scene.History.Add(scene.Sound, time - (step * SoundHistory.StepSeconds));
        }

        for (int point = 0; point < SoundFrame.WaveCount; point++)
        {
            scene.Sound.Wave[point] = 0.5f * MathF.Sin(point * 0.35f) * MathF.Sin(point * 0.041f);
        }

        scene.Sound.Level = 0.8f;
        scene.Sound.IsSilent = false;
        scene.Sound.Summarize();
        scene.Prepare(1f);
        return scene;
    }

    /// <summary>Zeichnet ein Vorschaubild (BGRA, Zeile an Zeile). Für einen Hintergrund-Thread.</summary>
    public static byte[] CreateThumbnail(VisualStyle style, VisualPalette palette, int pixelWidth, int pixelHeight)
    {
        byte[] pixels = new byte[pixelWidth * pixelHeight * 4];
        using VisualSurface surface = new(usesGraphicsCard: false);
        surface.Render(style, CreateScene(style, palette), pixelWidth, pixelHeight, pixels);
        return pixels;
    }

    private static VisualSong createSong()
    {
        const int BarCount = 8;
        TempoMap tempoMap = TempoMap.Constant(120.0);
        ReadOnlySpan<int> roots = [45, 41, 48, 43];
        ReadOnlySpan<int> melody = [0, 3, 7, 10, 12, 10, 7, 3];
        List<VisualNote> notes = [];
        List<VisualHit> kicks = [];
        List<VisualHit> snares = [];
        List<VisualHit> hats = [];
        for (int bar = 0; bar < BarCount; bar++)
        {
            int root = roots[bar % roots.Length];
            for (int chordNote = 0; chordNote < 3; chordNote++)
            {
                addNote(bar * 4.0, 3.8, root + 12 + (chordNote switch { 0 => 0, 1 => 4, _ => 7 }), 1);
            }

            for (int eighth = 0; eighth < 8; eighth++)
            {
                double beat = (bar * 4.0) + (eighth * 0.5);
                addNote(beat, 0.4, root - 12 + (eighth % 4 == 3 ? 12 : 0), 0);
                addNote(beat, eighth % 3 == 0 ? 0.9 : 0.4, root + 24 + melody[eighth], 2 + (eighth % 2));
                hats.Add(new VisualHit(tempoMap.BeatToSeconds(beat), 0.6f));
            }

            for (int beat = 0; beat < 4; beat++)
            {
                (beat % 2 == 0 ? kicks : snares).Add(new VisualHit(tempoMap.BeatToSeconds((bar * 4.0) + beat), 0.9f));
            }
        }

        return new VisualSong(tempoMap, notes, kicks, snares, hats);

        void addNote(double beat, double lengthBeats, int pitch, int part)
            => notes.Add(new VisualNote(tempoMap.BeatToSeconds(beat), tempoMap.BeatToSeconds(lengthBeats), pitch, 0.8f, part));
    }
}
