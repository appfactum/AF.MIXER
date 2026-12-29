using System.Collections.Concurrent;
using System.Runtime.Intrinsics;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>
/// Geräusch aus acht Bändern im Abstand einer Oktave. Acht Zufallsfolgen laufen durch acht Bandfilter, alle in einem
/// Vektor. Dieselben Filter messen beim Zerlegen, wie stark jedes Band ist.
/// </summary>
internal sealed class PrismaNoise
{
    private const float Damping = 0.9f;
    private static readonly ConcurrentDictionary<double, Vector256<float>> s_scales = new();
    private static readonly Vector256<float> s_left = Vector256.Create(1f, 0.55f, 1f, 0.55f, 1f, 0.45f, 1f, 0.4f);
    private static readonly Vector256<float> s_right = Vector256.Create(0.55f, 1f, 0.55f, 1f, 0.45f, 1f, 0.4f, 1f);
    private Bank _bank;
    private Vector256<uint> _random = createSeeds(1u);
    private Vector256<float> _gain;
    private Vector256<float> _scale = Vector256<float>.One;
    private bool _isSilent = true;

    /// <summary>Legt die Filter an.</summary>
    public void Prepare(double sampleRate)
    {
        _bank = new Bank(sampleRate);
        _scale = scaleFor(sampleRate);
        Reset(1u);
    }

    /// <summary>Beginnt von vorn; gleicher Startwert, gleiches Geräusch.</summary>
    public void Reset(uint seed)
    {
        _random = createSeeds(seed);
        _gain = Vector256<float>.Zero;
        _bank.Clear();
        _isSilent = true;
    }

    /// <summary>Addiert einen Abschnitt; der Pegel gleitet zum Ziel.</summary>
    public void Render(Vector256<float> target, Span<float> left, Span<float> right)
    {
        target *= _scale;
        if (_isSilent && Vector256.LessThanAll(target, Vector256.Create(1e-6f)))
        {
            return;
        }

        _isSilent = Vector256.LessThanAll(Vector256.Max(target, _gain), Vector256.Create(1e-6f));
        Vector256<float> step = (target - _gain) * (1f / left.Length);
        Vector256<uint> random = _random;
        Bank bank = _bank;
        Vector256<float> gain = _gain;
        for (int frame = 0; frame < left.Length; frame++)
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            gain += step;
            Vector256<float> value = bank.Next(Vector256.ConvertToSingle(random.AsInt32()) * (1f / int.MaxValue)) * gain;
            left[frame] += Vector256.Dot(value, s_left);
            right[frame] += Vector256.Dot(value, s_right);
        }

        _random = random;
        _bank = bank;
        _gain = target;
    }

    /// <summary>Effektivwert je Bild und Band.</summary>
    public static float[] Measure(float[] samples, double sampleRate, int hop, int frames)
    {
        float[] result = new float[frames * PrismaSpectrum.NoiseBandCount];
        Bank bank = new(sampleRate);
        Vector256<float> smoothed = Vector256<float>.Zero;
        float follow = 1f - MathF.Exp(-1f / (float)(sampleRate * 0.008));
        for (int frame = 0; frame < samples.Length; frame++)
        {
            Vector256<float> value = bank.Next(Vector256.Create(samples[frame]));
            smoothed += ((value * value) - smoothed) * follow;
            if (frame % hop == hop - 1 && frame / hop < frames)
            {
                Vector256.Sqrt(smoothed).CopyTo(result, frame / hop * PrismaSpectrum.NoiseBandCount);
            }
        }

        // Benachbarte Bänder hören einander: Ein Teil der Leistung wird sonst doppelt gezählt.
        for (int index = 0; index < result.Length; index++)
        {
            result[index] *= 0.72f;
        }

        return result;
    }

    // Wie stark gleichmäßiges Rauschen aus jedem Band kommt: der Kehrwert macht aus der Vorgabe den Effektivwert.
    private static Vector256<float> scaleFor(double sampleRate) => s_scales.GetOrAdd(sampleRate, static rate =>
    {
        const int Frames = 32_768;
        Bank bank = new(rate);
        Vector256<uint> random = createSeeds(77u);
        Vector256<float> sum = Vector256<float>.Zero;
        for (int frame = 0; frame < Frames; frame++)
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            Vector256<float> value = bank.Next(Vector256.ConvertToSingle(random.AsInt32()) * (1f / int.MaxValue));
            sum += value * value;
        }

        return Vector256<float>.One / Vector256.Sqrt(sum * (1f / Frames));
    });

    private static Vector256<uint> createSeeds(uint seed)
    {
        Span<uint> seeds = stackalloc uint[PrismaSpectrum.NoiseBandCount];
        for (int index = 0; index < seeds.Length; index++)
        {
            seeds[index] = ((seed + (uint)index + 1u) * 0x9E37_79B9u) | 1u;
        }

        return Vector256.Create<uint>(seeds);
    }

    /// <summary>Acht Bandfilter (Zustandsvariablen, stabil bei jeder Frequenz).</summary>
    private struct Bank
    {
        private readonly Vector256<float> _first;
        private readonly Vector256<float> _second;
        private readonly Vector256<float> _third;
        private Vector256<float> _stateOne;
        private Vector256<float> _stateTwo;

        public Bank(double sampleRate)
        {
            Span<float> tangents = stackalloc float[PrismaSpectrum.NoiseBandCount];
            for (int band = 0; band < tangents.Length; band++)
            {
                tangents[band] = (float)Math.Tan(Math.PI * Math.Min(PrismaSpectrum.NoiseCenters[band], sampleRate * 0.42) / sampleRate);
            }

            Vector256<float> tangent = Vector256.Create<float>(tangents);
            _first = Vector256<float>.One / (Vector256<float>.One + (tangent * (tangent + Vector256.Create(Damping))));
            _second = tangent * _first;
            _third = tangent * _second;
        }

        public void Clear() => (_stateOne, _stateTwo) = (Vector256<float>.Zero, Vector256<float>.Zero);

        public Vector256<float> Next(Vector256<float> input)
        {
            Vector256<float> difference = input - _stateTwo;
            Vector256<float> band = (_first * _stateOne) + (_second * difference);
            Vector256<float> low = _stateTwo + (_second * _stateOne) + (_third * difference);
            _stateOne = (band + band) - _stateOne;
            _stateTwo = (low + low) - _stateTwo;
            return band * Damping;
        }
    }
}
