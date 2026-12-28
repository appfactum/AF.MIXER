using AF.Mixer.Dsp.Analysis;

namespace AF.Mixer.Visuals;

/// <summary>
/// Misst den Klang für den Visualizer: eine FFT je Bild, 64 Bänder. Die Bänder passen sich an den Song an – leise und
/// laute Stücke schlagen gleich stark aus, und dauernd klingende Bänder stehen nicht dauernd am Anschlag. Schlägt schnell
/// aus und fällt langsam. Nicht für den Audio-Thread.
/// </summary>
public sealed class SoundAnalyzer
{
    /// <summary>So viele Samples (Mono) braucht eine Messung.</summary>
    public const int SampleCount = 4_096;

    private const double LowestFrequency = 35.0;
    private const double HighestFrequency = 15_000.0;
    private const double HighTiltDecibels = 16.0;
    private const float SilenceLevel = 1e-4f;
    private const float QuietestLoudness = 0.02f;
    private const float AdaptPerSecond = 0.05f;

    private readonly SpectrumAnalyzer _spectrum = new(SampleCount);
    private readonly double[] _edges = new double[SoundFrame.BandCount + 1];
    private readonly double[] _decibels = new double[SoundFrame.BandCount];
    private readonly float[] _raw = new float[SoundFrame.BandCount];
    private readonly float[] _loudest = new float[SoundFrame.BandCount];
    private readonly float[] _quietest = new float[SoundFrame.BandCount];
    private float _loudestLevel;
    private float _previousBass;
    private float _previousHigh;

    /// <summary>Erzeugt die Messung.</summary>
    public SoundAnalyzer()
    {
        for (int edge = 0; edge < _edges.Length; edge++)
        {
            _edges[edge] = LowestFrequency * Math.Pow(HighestFrequency / LowestFrequency, edge / (double)SoundFrame.BandCount);
        }

        Reset();
    }

    /// <summary>Letztes Ergebnis.</summary>
    public SoundFrame Frame { get; } = new();

    /// <summary>Vergisst alles Bisherige (anderer Song).</summary>
    public void Reset()
    {
        Array.Clear(_raw);
        Array.Fill(_loudest, 0.5f);
        Array.Fill(_quietest, 0f);
        _loudestLevel = QuietestLoudness;
        _previousBass = 0f;
        _previousHigh = 0f;
        Array.Clear(Frame.Bands);
        Array.Clear(Frame.Wave);
        Frame.Level = 0f;
        Frame.BassOnset = 0f;
        Frame.HighOnset = 0f;
        Frame.IsSilent = true;
        Frame.Summarize();
    }

    /// <summary>Misst einen Ausschnitt.</summary>
    /// <param name="samples">Die jüngsten Samples (Mono), älteste zuerst.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="elapsedSeconds">Zeit seit der vorigen Messung.</param>
    public void Measure(ReadOnlySpan<float> samples, double sampleRate, double elapsedSeconds)
    {
        float elapsed = (float)Math.Clamp(elapsedSeconds, 0.0, 0.25);
        _spectrum.Transform(samples);
        _spectrum.ReadBands(sampleRate, _edges, _decibels);
        float release = MathF.Exp(-elapsed * 4.5f);
        float adapt = AdaptPerSecond * elapsed;
        for (int band = 0; band < SoundFrame.BandCount; band++)
        {
            double tilted = _decibels[band] + (HighTiltDecibels * band / (SoundFrame.BandCount - 1));
            float measured = (float)Math.Clamp((tilted + 58.0) / 50.0, 0.0, 1.0);
            _raw[band] = Math.Max(measured, _raw[band] * release);
            _loudest[band] = Math.Max(_raw[band], Math.Max(0.35f, _loudest[band] - adapt));
            _quietest[band] = Math.Min(_raw[band], _quietest[band] + adapt);
            float floor = _quietest[band] * 0.6f;
            Frame.Bands[band] = Math.Clamp((_raw[band] - floor) / Math.Max(0.1f, _loudest[band] - floor), 0f, 1f);
        }

        measureLevel(samples, elapsed);
        Frame.Summarize();
        float onsetRelease = MathF.Exp(-elapsed / 0.18f);
        Frame.BassOnset = Math.Max(Frame.BassOnset * onsetRelease, onset(Frame.Bass, _previousBass));
        Frame.HighOnset = Math.Max(Frame.HighOnset * onsetRelease, onset(Frame.High, _previousHigh));
        _previousBass = Frame.Bass;
        _previousHigh = Frame.High;
    }

    private void measureLevel(ReadOnlySpan<float> samples, float elapsed)
    {
        const int LevelSamples = 1_600;
        const int WaveSamples = SoundFrame.WaveCount * 12;
        ReadOnlySpan<float> latest = samples[^Math.Min(LevelSamples, samples.Length)..];
        double energy = 0.0;
        foreach (float sample in latest)
        {
            energy += sample * (double)sample;
        }

        float level = latest.Length == 0 ? 0f : (float)Math.Sqrt(energy / latest.Length);
        _loudestLevel = Math.Max(level, Math.Max(QuietestLoudness, _loudestLevel * (1f - (0.03f * elapsed))));
        Frame.Level = Math.Max(level / _loudestLevel, Frame.Level * MathF.Exp(-elapsed * 6f));
        Frame.IsSilent = level < SilenceLevel && Frame.Level < 0.01f;
        if (samples.Length < WaveSamples)
        {
            Array.Clear(Frame.Wave);
            return;
        }

        float gain = 0.42f / _loudestLevel;
        ReadOnlySpan<float> wave = samples[^WaveSamples..];
        for (int point = 0; point < SoundFrame.WaveCount; point++)
        {
            Frame.Wave[point] = Math.Clamp(wave[point * 12] * gain, -1f, 1f);
        }
    }

    // Ein Schlag ist ein deutlicher Sprung nach oben innerhalb eines Bildes.
    private static float onset(float current, float previous) => current - previous > 0.12f ? Math.Clamp((current - previous) * 3f, 0f, 1f) : 0f;
}
