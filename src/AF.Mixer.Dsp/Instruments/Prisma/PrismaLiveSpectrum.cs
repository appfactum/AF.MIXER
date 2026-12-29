using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Nebula;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>
/// Zerlegt den Live-Eingang alle zehn Millisekunden in Teiltöne und Geräusch. Der Audio-Thread schreibt in einen Ring über
/// zehn Sekunden, die Stimmen lesen daraus wie aus einer Aufnahme. Fordert nach dem Vorbereiten keinen Speicher an.
/// </summary>
internal sealed class PrismaLiveSpectrum
{
    /// <summary>Teiltöne des Live-Eingangs.</summary>
    public const int PartialCount = 128;

    /// <summary>Bilder je Sekunde.</summary>
    public const double FramesPerSecond = 100.0;

    /// <summary>Bilder im Ring.</summary>
    public const int FrameCapacity = 1_000;

    private const float LevelGain = 1.4f;
    private readonly NebulaLiveInput _input = new();
    private readonly float[] _levels = new float[FrameCapacity * PartialCount];
    private readonly float[] _noise = new float[FrameCapacity * PrismaSpectrum.NoiseBandCount];
    private readonly float[] _color = new float[PartialCount];
    private ComplexFft _transform = new(2_048);
    private float[] _window = new float[2_048];
    private float[] _ring = new float[2_048];
    private float[] _real = new float[2_048];
    private float[] _imaginary = new float[2_048];
    private double _sampleRate = 48_000.0;
    private float _frequency = 220f;
    private int _ringPlace;
    private int _hop = 480;
    private int _fill;
    private long _written;

    /// <summary>Audio und Tonhöhe des Eingangs.</summary>
    public NebulaLiveInput Input => _input;

    /// <summary>Geschriebene Bilder.</summary>
    public long Written => Volatile.Read(ref _written);

    /// <summary>Langsam folgende mittlere Stärke je Teilton (Zweierlogarithmus).</summary>
    public ReadOnlySpan<float> Color => _color;

    /// <summary>Legt die Speicher an.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _hop = Math.Max(1, (int)(sampleRate / FramesPerSecond));
        int size = 1_024;
        while (size < sampleRate * 0.04)
        {
            size *= 2;
        }

        _transform = new ComplexFft(size);
        _window = [.. Enumerable.Range(0, size).Select(index => 0.5f - (0.5f * MathF.Cos(MathF.Tau * index / size)))];
        (_ring, _real, _imaginary) = (new float[size], new float[size], new float[size]);
        _input.Prepare(sampleRate);
        Clear();
    }

    /// <summary>Löscht den Inhalt.</summary>
    public void Clear()
    {
        _input.Clear();
        Array.Fill(_levels, PrismaSpectrum.Floor);
        Array.Clear(_noise);
        Array.Fill(_color, PrismaSpectrum.Floor);
        Array.Clear(_ring);
        _written = 0;
        _fill = 0;
        _ringPlace = 0;
    }

    /// <summary>Hängt einen Block an.</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        _input.Write(left, right);
        for (int frame = 0; frame < left.Length; frame++)
        {
            _ring[_ringPlace] = 0.5f * (left[frame] + right[frame]);
            _ringPlace = _ringPlace + 1 == _ring.Length ? 0 : _ringPlace + 1;
            if (++_fill == _hop)
            {
                _fill = 0;
                analyze();
            }
        }
    }

    /// <summary>Stärken eines Bilds (Zweierlogarithmus).</summary>
    public ReadOnlySpan<float> LevelsAt(long frame) => _levels.AsSpan((int)(frame % FrameCapacity) * PartialCount, PartialCount);

    /// <summary>Geräusch eines Bilds.</summary>
    public ReadOnlySpan<float> NoiseAt(long frame) => _noise.AsSpan((int)(frame % FrameCapacity) * PrismaSpectrum.NoiseBandCount, PrismaSpectrum.NoiseBandCount);

    private void analyze()
    {
        int size = _ring.Length;
        for (int index = 0; index < size; index++)
        {
            int place = _ringPlace + index;
            _real[index] = _ring[place >= size ? place - size : place] * _window[index];
            _imaginary[index] = 0f;
        }

        _transform.Transform(_real, _imaginary, inverse: false);
        bool isVoiced = _input.Frequency > 0f;
        _frequency = isVoiced ? _input.Frequency : _frequency;
        float scale = 4f / size;
        double binWidth = _sampleRate / size;
        long written = _written;
        Span<float> levels = _levels.AsSpan((int)(written % FrameCapacity) * PartialCount, PartialCount);
        Span<float> noise = _noise.AsSpan((int)(written % FrameCapacity) * PrismaSpectrum.NoiseBandCount, PrismaSpectrum.NoiseBandCount);
        noise.Clear();

        // Leistung je Band; die Teiltöne werden danach abgezogen.
        int half = size / 2;
        for (int bin = 2; bin < half; bin++)
        {
            float energy = (_real[bin] * _real[bin]) + (_imaginary[bin] * _imaginary[bin]);
            int band = Math.Clamp((int)Math.Round(Math.Log2(bin * binWidth / PrismaSpectrum.NoiseCenters[0])), 0, PrismaSpectrum.NoiseBandCount - 1);
            noise[band] += energy;
        }

        for (int partial = 0; partial < PartialCount; partial++)
        {
            double place = _frequency * (partial + 1) / binWidth;
            int bin = (int)Math.Round(place);
            float level = 0f;
            if (bin > 1 && bin + 2 < half && isVoiced)
            {
                float energy = 0f;
                for (int near = bin - 1; near <= bin + 1; near++)
                {
                    energy += (_real[near] * _real[near]) + (_imaginary[near] * _imaginary[near]);
                }

                // Ein Ton im weichen Fenster verteilt sich auf drei Linien mit zusammen dem 1,5-Fachen der mittleren.
                level = MathF.Sqrt(energy / 1.5f) * scale * LevelGain;
                int band = Math.Clamp((int)Math.Round(Math.Log2(place * binWidth / PrismaSpectrum.NoiseCenters[0])), 0, PrismaSpectrum.NoiseBandCount - 1);
                noise[band] = MathF.Max(0f, noise[band] - energy);
            }

            float height = MathF.Max(PrismaSpectrum.Floor, MathF.Log2(level + 1e-6f));
            levels[partial] = height;
            _color[partial] += (height - _color[partial]) * (height > _color[partial] ? 0.08f : 0.006f);
        }

        for (int band = 0; band < noise.Length; band++)
        {
            noise[band] = MathF.Sqrt(noise[band] / 3f) * scale * LevelGain * 0.7f;
        }

        Volatile.Write(ref _written, written + 1);
    }
}
