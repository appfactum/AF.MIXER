using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Gemessenes Klangbild einer Spur über die bisherige Wiedergabe.</summary>
public sealed class TrackSoundProfile
{
    internal TrackSoundProfile(int bandCount) => BandPower = new double[bandCount];

    /// <summary>Mittlere Leistung je Band (linear).</summary>
    public double[] BandPower { get; }

    /// <summary>Anzahl der Messungen mit Signal.</summary>
    public int MeasurementCount { get; internal set; }

    /// <summary>Summe der RMS-Leistung (linear).</summary>
    internal double PowerSum { get; set; }

    /// <summary>Mittlerer Pegel (RMS) in dBFS; −120 ohne Signal.</summary>
    public double AverageDecibels => MeasurementCount == 0 ? -120 : 10 * Math.Log10(Math.Max(1e-12, PowerSum / MeasurementCount));

    /// <summary>Mittleres Spektrum je Band in dB.</summary>
    public double BandDecibels(int band) => MeasurementCount == 0 ? -120 : 10 * Math.Log10(Math.Max(1e-12, BandPower[band] / MeasurementCount));

    /// <summary>Anteil der Leistung zwischen zwei Frequenzen (0 … 1).</summary>
    public double ShareBetween(IReadOnlyList<double> bandFrequencies, double lowHertz, double highHertz)
    {
        double total = BandPower.Sum();
        if (total <= 0)
        {
            return 0;
        }

        double inside = 0;
        for (int band = 0; band < BandPower.Length; band++)
        {
            if (bandFrequencies[band] >= lowHertz && bandFrequencies[band] <= highHertz)
            {
                inside += BandPower[band];
            }
        }

        return inside / total;
    }
}

/// <summary>
/// Hört beim Abspielen mit: misst je Spur das mittlere Spektrum und den Pegel (nach dem Fader). Daraus entstehen die
/// Vorschläge des Mix-Checks (Überlagerung im Bass, Mulm, Balance) und die Bewertung in Worten im einfachen Mix.
/// </summary>
public sealed class MixAnalyzer
{
    /// <summary>Anzahl der Bänder.</summary>
    public const int BandCount = 32;

    private readonly SpectrumAnalyzer _spectrumAnalyzer = new(4_096);
    private readonly Dictionary<Guid, TrackSoundProfile> _profiles = [];
    private readonly double[] _levels = new double[BandCount];
    private readonly float[] _samples = new float[4_096];

    /// <summary>Mittenfrequenzen der Bänder (30 Hz … 16 kHz, logarithmisch).</summary>
    public static IReadOnlyList<double> BandFrequencies { get; } = [.. Enumerable.Range(0, BandCount).Select(band => 30.0 * Math.Pow(16_000.0 / 30.0, band / (double)(BandCount - 1)))];

    /// <summary>Gemessene Wiedergabezeit in Sekunden.</summary>
    public double AnalyzedSeconds { get; private set; }

    /// <summary>Zeitpunkt der letzten Messung.</summary>
    public DateTime LastAnalysis { get; private set; } = DateTime.MinValue;

    /// <summary>Profil einer Spur (oder null ohne Messung).</summary>
    public TrackSoundProfile? ProfileOf(Guid trackIdentifier) => _profiles.TryGetValue(trackIdentifier, out TrackSoundProfile? profile) && profile.MeasurementCount > 0 ? profile : null;

    /// <summary>Verwirft alle Messungen (neues Projekt, „Neu analysieren“).</summary>
    public void Reset()
    {
        _profiles.Clear();
        AnalyzedSeconds = 0;
        LastAnalysis = DateTime.MinValue;
    }

    /// <summary>Eine Messung aller Spuren; <paramref name="intervalSeconds"/> = Zeit seit der letzten.</summary>
    public void Measure(PlaybackEngine engine, double intervalSeconds)
    {
        ArgumentNullException.ThrowIfNull(engine);
        foreach (TrackRuntime track in engine.Tracks)
        {
            if (track.Definition.IsMuted)
            {
                continue;
            }

            MeasureTap(track.Definition.Identifier, track.ChannelStrip.OutputTap, engine.SampleRate);
        }

        AnalyzedSeconds += intervalSeconds;
        LastAnalysis = DateTime.UtcNow;
    }

    /// <summary>Misst einen Abgriff (auch für Tests).</summary>
    public void MeasureTap(Guid identifier, SampleTap tap, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(tap);
        tap.CopyLatest(_samples);
        double power = 0;
        foreach (float sample in _samples)
        {
            power += sample * sample;
        }

        power /= _samples.Length;
        if (power < 1e-7)
        {
            return;
        }

        if (!_profiles.TryGetValue(identifier, out TrackSoundProfile? profile))
        {
            profile = new TrackSoundProfile(BandCount);
            _profiles[identifier] = profile;
        }

        _spectrumAnalyzer.Analyze(_samples, sampleRate, [.. BandFrequencies], _levels);
        for (int band = 0; band < BandCount; band++)
        {
            profile.BandPower[band] += Math.Pow(10, _levels[band] / 10.0);
        }

        profile.PowerSum += power;
        profile.MeasurementCount++;
    }
}
