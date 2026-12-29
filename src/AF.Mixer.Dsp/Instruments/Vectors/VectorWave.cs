using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>
/// Eine Wavetable als Obertonreihen: je Welle bis zu 512 Obertöne, alle Wellen gleich laut. AF Vector rechnet nur mit
/// Spektren; das braucht je Tabelle rund ein Viertel Megabyte statt der bandbegrenzten Stufen von AF Wave.
/// </summary>
internal sealed class VectorWave
{
    /// <summary>Höchster Oberton.</summary>
    public const int Harmonics = 512;

    /// <summary>Länge einer Reihe (Oberton 0 bleibt leer).</summary>
    public const int Stride = Harmonics;

    private static readonly ConcurrentDictionary<string, WeakReference<VectorWave>> s_cache = new(StringComparer.Ordinal);
    private readonly float[] _real;
    private readonly float[] _imaginary;

    private VectorWave(string identifier, IReadOnlyList<float[]> frames)
    {
        Identifier = identifier;
        FrameCount = Math.Max(1, Math.Min(frames.Count, 64));
        _real = new float[FrameCount * Stride];
        _imaginary = new float[FrameCount * Stride];
        float[] real = new float[Wavetable.FrameSize];
        float[] imaginary = new float[Wavetable.FrameSize];
        ComplexFft fft = Wavetable.SharedFft();
        for (int frame = 0; frame < FrameCount; frame++)
        {
            float[] source = frames[FrameCount == 1 ? 0 : (int)((long)frame * (frames.Count - 1) / (FrameCount - 1))];
            source.AsSpan(0, Math.Min(source.Length, real.Length)).CopyTo(real);
            Array.Clear(imaginary);
            fft.Transform(real, imaginary, inverse: false);
            double energy = 0.0;
            for (int harmonic = 1; harmonic < Harmonics; harmonic++)
            {
                energy += (real[harmonic] * (double)real[harmonic]) + (imaginary[harmonic] * (double)imaginary[harmonic]);
            }

            float scale = energy < 1e-12 ? 0f : (float)(1.0 / Math.Sqrt(energy));
            int offset = frame * Stride;
            for (int harmonic = 1; harmonic < Harmonics; harmonic++)
            {
                _real[offset + harmonic] = real[harmonic] * scale;
                _imaginary[offset + harmonic] = imaginary[harmonic] * scale;
            }
        }
    }

    /// <summary>Kennung.</summary>
    public string Identifier { get; }

    /// <summary>Zahl der Wellen.</summary>
    public int FrameCount { get; }

    /// <summary>Tabelle zu einer Kennung (berechnet bei Bedarf und geteilt; nicht im Echtzeit-Thread).</summary>
    public static VectorWave Get(string identifier, WaveCustomTable? customTable = null)
    {
        bool isCustom = customTable is { FrameCount: > 0 };
        string key = isCustom ? customTable!.Identifier : identifier;
        if (s_cache.TryGetValue(key, out WeakReference<VectorWave>? reference) && reference.TryGetTarget(out VectorWave? cached))
        {
            return cached;
        }

        IReadOnlyList<float[]> frames = isCustom ? customTable!.DecodeFrames() : [];
        if (frames.Count == 0)
        {
            frames = (WavetableFactoryTables.Find(key) ?? WavetableFactoryTables.Find(WavetableFactoryTables.DefaultIdentifier)!).Generate();
        }

        VectorWave wave = new(key, frames);
        s_cache[key] = new WeakReference<VectorWave>(wave);
        return wave;
    }

    /// <summary>Mischt die Welle an einer Position in ein Spektrum; <paramref name="phase"/> in Umdrehungen.</summary>
    public void AddTo(Span<float> real, Span<float> imaginary, int limit, double position, float weight, double phase)
    {
        (int first, int second, float blend) = locate(position);
        ReadOnlySpan<float> firstReal = _real.AsSpan(first, limit + 1);
        ReadOnlySpan<float> firstImaginary = _imaginary.AsSpan(first, limit + 1);
        ReadOnlySpan<float> secondReal = _real.AsSpan(second, limit + 1);
        ReadOnlySpan<float> secondImaginary = _imaginary.AsSpan(second, limit + 1);
        float low = weight * (1f - blend);
        float high = weight * blend;
        if (phase != 0.0)
        {
            (double stepSine, double stepCosine) = Math.SinCos(Math.Tau * phase);
            (double cosine, double sine) = (stepCosine, stepSine);
            for (int harmonic = 1; harmonic <= limit; harmonic++)
            {
                float mixedReal = (firstReal[harmonic] * low) + (secondReal[harmonic] * high);
                float mixedImaginary = (firstImaginary[harmonic] * low) + (secondImaginary[harmonic] * high);
                real[harmonic] += (float)((mixedReal * cosine) - (mixedImaginary * sine));
                imaginary[harmonic] += (float)((mixedReal * sine) + (mixedImaginary * cosine));
                (cosine, sine) = ((cosine * stepCosine) - (sine * stepSine), (cosine * stepSine) + (sine * stepCosine));
            }

            return;
        }

        addScaled(real, firstReal, secondReal, low, high);
        addScaled(imaginary, firstImaginary, secondImaginary, low, high);
    }

    /// <summary>Leistung je Oberton (Summe 1) an einer Position; liefert die Summe bis <paramref name="limit"/>.</summary>
    public float CopyPower(Span<float> power, int limit, double position)
    {
        (int first, int second, float blend) = locate(position);
        ReadOnlySpan<float> firstReal = _real.AsSpan(first, limit + 1);
        ReadOnlySpan<float> firstImaginary = _imaginary.AsSpan(first, limit + 1);
        ReadOnlySpan<float> secondReal = _real.AsSpan(second, limit + 1);
        ReadOnlySpan<float> secondImaginary = _imaginary.AsSpan(second, limit + 1);
        float sum = 0f;
        power[0] = 0f;
        for (int harmonic = 1; harmonic <= limit; harmonic++)
        {
            // Beträge statt komplexer Werte mischen: Benachbarte Wellen löschen sich so nicht aus.
            float low = (firstReal[harmonic] * firstReal[harmonic]) + (firstImaginary[harmonic] * firstImaginary[harmonic]);
            float high = (secondReal[harmonic] * secondReal[harmonic]) + (secondImaginary[harmonic] * secondImaginary[harmonic]);
            float value = low + ((high - low) * blend);
            power[harmonic] = value;
            sum += value;
        }

        return sum;
    }

    private (int First, int Second, float Blend) locate(double position)
    {
        double place = Math.Clamp(position, 0.0, 1.0) * (FrameCount - 1);
        int first = Math.Min((int)place, FrameCount - 1);
        return (first * Stride, Math.Min(first + 1, FrameCount - 1) * Stride, (float)(place - first));
    }

    private static void addScaled(Span<float> target, ReadOnlySpan<float> first, ReadOnlySpan<float> second, float low, float high)
    {
        int length = first.Length;
        Span<Vector<float>> targets = MemoryMarshal.Cast<float, Vector<float>>(target[..length]);
        ReadOnlySpan<Vector<float>> firsts = MemoryMarshal.Cast<float, Vector<float>>(first);
        ReadOnlySpan<Vector<float>> seconds = MemoryMarshal.Cast<float, Vector<float>>(second);
        for (int block = 0; block < targets.Length; block++)
        {
            targets[block] += (firsts[block] * low) + (seconds[block] * high);
        }

        for (int index = targets.Length * Vector<float>.Count; index < length; index++)
        {
            target[index] += (first[index] * low) + (second[index] * high);
        }
    }
}

/// <summary>Eine geladene Aufnahme, auf gleiche Lautheit wie die Wellen gebracht.</summary>
internal sealed class VectorRecording
{
    /// <summary>Effektivwert, auf den Aufnahmen gebracht werden.</summary>
    public const double TargetLevel = 0.7;

    private static readonly ConcurrentDictionary<string, (DateTime Written, VectorRecording Recording)> s_cache = new(StringComparer.OrdinalIgnoreCase);

    private VectorRecording(PadSample sample)
    {
        Left = sample.Left;
        Right = sample.Right ?? sample.Left;
        SampleRate = sample.SampleRate;

        // Lautester Abschnitt von 100 ms: Stille am Anfang oder Ende macht eine Aufnahme nicht lauter.
        int window = Math.Max(1, sample.SampleRate / 10);
        double loudest = 0.0;
        for (int start = 0; start < Left.Length; start += window)
        {
            double sum = 0.0;
            int end = Math.Min(Left.Length, start + window);
            for (int index = start; index < end; index++)
            {
                sum += (Left[index] * (double)Left[index]) + (Right[index] * (double)Right[index]);
            }

            loudest = Math.Max(loudest, sum / (2.0 * window));
        }

        Gain = loudest < 1e-9 ? 0f : (float)Math.Min(20.0, TargetLevel / Math.Sqrt(loudest));
    }

    /// <summary>Linker Kanal.</summary>
    public float[] Left { get; }

    /// <summary>Rechter Kanal (bei Mono derselbe wie links).</summary>
    public float[] Right { get; }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Pegelausgleich.</summary>
    public float Gain { get; }

    /// <summary>Lädt eine Datei (geteilt; nicht im Echtzeit-Thread); null, wenn sie fehlt, leer oder unlesbar ist.</summary>
    public static VectorRecording? Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        DateTime written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
        if (s_cache.TryGetValue(path, out (DateTime Written, VectorRecording Recording) cached) && cached.Written == written)
        {
            return cached.Recording;
        }

        if (PadSamples.LoadFile(path) is not { Length: > 64 } sample)
        {
            return null;
        }

        VectorRecording recording = new(sample);
        s_cache[path] = (written, recording);
        return recording;
    }
}
