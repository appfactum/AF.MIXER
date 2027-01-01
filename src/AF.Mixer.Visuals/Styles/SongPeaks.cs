using System.Runtime.CompilerServices;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Höhepunkte eines Songs: Takte, ab denen die nächsten vier deutlich voller klingen als die vier davor. Ohne deutliche
/// Stellen etwa alle 16 Takte. Wird einmal je Song bestimmt.
/// </summary>
internal static class SongPeaks
{
    private const int BeatsPerBar = 4;

    private static readonly ConditionalWeakTable<VisualSong, double[]> s_peaks = new();

    /// <summary>Zeitpunkte der Höhepunkte in Sekunden, aufsteigend.</summary>
    public static double[] For(VisualSong song) => s_peaks.GetValue(song, static key => find(key));

    private static double[] find(VisualSong song)
    {
        const double LongestSeconds = 4.0 * 3_600.0;
        const int Window = 4;
        const int Spacing = 8;
        const int LongestGap = 24;
        double duration = Math.Clamp(song.Duration, 60.0, LongestSeconds);
        int barCount = (int)Math.Ceiling(song.BeatAt(duration) / BeatsPerBar) + 1;
        float[] fullness = new float[barCount];
        foreach (VisualNote note in song.Notes)
        {
            add(note.Time, 0.5f * note.Velocity);
        }

        foreach (VisualHit kick in song.Kicks)
        {
            add(kick.Time, 1.5f * kick.Velocity);
        }

        foreach (VisualHit snare in song.Snares)
        {
            add(snare.Time, 1.5f * snare.Velocity);
        }

        foreach (VisualHit hat in song.Hats)
        {
            add(hat.Time, 0.5f * hat.Velocity);
        }

        float usual = Math.Max(1f, fullness.Average());
        float[] rises = new float[barCount];
        for (int bar = Window; bar < barCount - 2; bar++)
        {
            float before = fullness.AsSpan(bar - Window, Window).ToArray().Average();
            float after = fullness.AsSpan(bar, Math.Min(Window, barCount - bar)).ToArray().Average();
            rises[bar] = (after - before) / usual;
        }

        List<int> bars = [];
        foreach (int bar in Enumerable.Range(0, barCount).Where(bar => rises[bar] > 0.28f).OrderByDescending(bar => rises[bar]))
        {
            if (bars.TrueForAll(chosen => Math.Abs(chosen - bar) >= Spacing))
            {
                bars.Add(bar);
            }
        }

        bars.Sort();
        for (int bar = 16; bar < barCount - 4; bar += 8)
        {
            int previous = bars.LastOrDefault(chosen => chosen <= bar);
            int next = bars.Find(chosen => chosen > bar);
            if (bar - previous >= LongestGap - Spacing && (next == 0 || next - bar >= Spacing))
            {
                bars.Add(bar);
                bars.Sort();
            }
        }

        return [.. bars.Select(bar => song.TimeAt(bar * BeatsPerBar)).Where(time => time < duration - 3.0)];

        void add(double time, float weight)
        {
            int bar = (int)((song.BeatAt(time) + 0.05) / BeatsPerBar);
            if (bar >= 0 && bar < fullness.Length)
            {
                fullness[bar] += weight;
            }
        }
    }
}
