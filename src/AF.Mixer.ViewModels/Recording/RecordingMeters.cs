using System.Globalization;
using AF.Mixer.Engine.Audio;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Holt einmal je Anzeige-Takt die Spitzenpegel aller laufenden Eingangspuffer ab (seit dem letzten Abholen, also ohne
/// verpasste Spitzen) und hält sie für alle Aufnahme-Fenster bereit. Nur diese Klasse ruft
/// <see cref="LiveInputBuffer.TakeWritePeak"/> auf, damit sich mehrere Fenster die Werte nicht wegnehmen.
/// </summary>
public sealed class RecordingPeakSampler
{
    private readonly Dictionary<LiveInputBuffer, float[]> _peaks = [];

    /// <summary>Holt die Spitzen der Puffer ab; nicht mehr genannte Puffer fallen heraus.</summary>
    public void Sample(IEnumerable<LiveInputBuffer> buffers)
    {
        ArgumentNullException.ThrowIfNull(buffers);
        HashSet<LiveInputBuffer> seen = [];
        foreach (LiveInputBuffer buffer in buffers)
        {
            if (!seen.Add(buffer))
            {
                continue;
            }

            int channelCount = Math.Clamp(buffer.ChannelCount, 0, LiveInputBuffer.MaximumChannelCount);
            if (!_peaks.TryGetValue(buffer, out float[]? peaks) || peaks.Length != channelCount)
            {
                peaks = new float[channelCount];
                _peaks[buffer] = peaks;
            }

            for (int channel = 0; channel < channelCount; channel++)
            {
                peaks[channel] = buffer.TakeWritePeak(channel);
            }
        }

        foreach (LiveInputBuffer stale in _peaks.Keys.Where(buffer => !seen.Contains(buffer)).ToList())
        {
            _peaks.Remove(stale);
        }
    }

    /// <summary>Spitze eines Kanals (0 … 1) aus dem letzten Abholen; 0, wenn unbekannt.</summary>
    public float PeakOf(LiveInputBuffer? buffer, int channel)
        => buffer is not null && _peaks.TryGetValue(buffer, out float[]? peaks) && (uint)channel < (uint)peaks.Length ? peaks[channel] : 0f;
}

/// <summary>Skala und Texte der Pegel im Aufnahme-Fenster (−60 … 0 dBFS, −12 dBFS bei 80 %, wie im Entwurf).</summary>
public static class RecordingMeterScale
{
    /// <summary>Untere Grenze der Anzeige in dBFS.</summary>
    public const double FloorDecibels = -60.0;

    /// <summary>Unterer Rand des Zielbereichs in dBFS.</summary>
    public const double TargetLowDecibels = -18.0;

    /// <summary>Oberer Rand des Zielbereichs in dBFS.</summary>
    public const double TargetHighDecibels = -6.0;

    /// <summary>Wandelt einen Betrag (0 … 1) in dBFS (mindestens <see cref="FloorDecibels"/> − 1).</summary>
    public static double ToDecibels(double amplitude)
        => amplitude <= 1e-6 ? FloorDecibels - 1 : Math.Max(FloorDecibels - 1, 20.0 * Math.Log10(amplitude));

    /// <summary>Position auf der Anzeige (0 … 1) zu einem Pegel in dBFS.</summary>
    public static double ToPosition(double decibels)
    {
        if (decibels >= 0)
        {
            return 1.0;
        }

        return decibels >= -12 ? 0.8 + ((decibels + 12) / 12 * 0.2) : Math.Max(0.0, (decibels - FloorDecibels) / 48 * 0.8);
    }

    /// <summary>Position zu einem Betrag (0 … 1).</summary>
    public static double AmplitudeToPosition(double amplitude) => ToPosition(ToDecibels(amplitude));

    /// <summary>dB-Text mit echtem Minuszeichen und Vorzeichen („−9,4 dB“, „+6,0 dB“, „−∞ dB“).</summary>
    public static string FormatDecibels(double decibels, CultureInfo culture, string unit = "dB")
    {
        if (decibels <= FloorDecibels - 0.5)
        {
            return "−∞ " + unit;
        }

        string text = Math.Abs(decibels).ToString("0.0", culture);
        string sign = Math.Round(decibels, 1) < 0 ? "−" : "+";
        return sign + text + " " + unit;
    }
}

/// <summary>Ein Pegel mit Abfall und Spitzenhalt für die Anzeige (Aufrufe im Anzeige-Takt).</summary>
public sealed class RecordingMeterBallistics
{
    private const double FallPerSecond = 1.2;
    private const double HoldSeconds = 1.5;
    private double _holdAge;

    /// <summary>Angezeigte Position (0 … 1).</summary>
    public double Position { get; private set; }

    /// <summary>Gehaltene Spitze (0 … 1).</summary>
    public double HoldPosition { get; private set; }

    /// <summary>Übernimmt einen neuen Wert (Position 0 … 1) nach <paramref name="elapsedSeconds"/>.</summary>
    public void Update(double position, double elapsedSeconds)
    {
        double elapsed = Math.Clamp(elapsedSeconds, 0, 1);
        Position = Math.Max(position, Position - (FallPerSecond * elapsed));
        if (position >= HoldPosition)
        {
            HoldPosition = position;
            _holdAge = 0;
        }
        else
        {
            _holdAge += elapsed;
            if (_holdAge > HoldSeconds)
            {
                HoldPosition = Math.Max(Position, HoldPosition - (FallPerSecond * 0.5 * elapsed));
            }
        }
    }

    /// <summary>Setzt alles auf null.</summary>
    public void Reset()
    {
        Position = 0;
        HoldPosition = 0;
        _holdAge = 0;
    }
}
