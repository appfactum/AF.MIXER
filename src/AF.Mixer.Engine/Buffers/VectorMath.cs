using System.Numerics;

namespace AF.Mixer.Engine.Buffers;

/// <summary>SIMD-beschleunigte Grundoperationen auf Sample-Puffern (nutzt AVX2/AVX-512, wo vorhanden).</summary>
public static class VectorMath
{
    /// <summary>Addiert <paramref name="sourceSamples"/> elementweise auf <paramref name="destinationSamples"/>.</summary>
    public static void AddInPlace(Span<float> destinationSamples, ReadOnlySpan<float> sourceSamples)
    {
        int sampleCount = Math.Min(destinationSamples.Length, sourceSamples.Length);
        int vectorWidth = Vector<float>.Count;
        int sampleIndex = 0;
        for (; sampleIndex <= sampleCount - vectorWidth; sampleIndex += vectorWidth)
        {
            Vector<float> sum = new Vector<float>(destinationSamples[sampleIndex..]) + new Vector<float>(sourceSamples[sampleIndex..]);
            sum.CopyTo(destinationSamples[sampleIndex..]);
        }

        for (; sampleIndex < sampleCount; sampleIndex++)
        {
            destinationSamples[sampleIndex] += sourceSamples[sampleIndex];
        }
    }

    /// <summary>Multipliziert alle Samples mit einem festen Faktor.</summary>
    public static void MultiplyInPlace(Span<float> samples, float factor)
    {
        int vectorWidth = Vector<float>.Count;
        Vector<float> factorVector = new(factor);
        int sampleIndex = 0;
        for (; sampleIndex <= samples.Length - vectorWidth; sampleIndex += vectorWidth)
        {
            (new Vector<float>(samples[sampleIndex..]) * factorVector).CopyTo(samples[sampleIndex..]);
        }

        for (; sampleIndex < samples.Length; sampleIndex++)
        {
            samples[sampleIndex] *= factor;
        }
    }

    /// <summary>Größter Betrag im Puffer (für Pegelanzeigen).</summary>
    public static float PeakAbsolute(ReadOnlySpan<float> samples)
    {
        float peakValue = 0f;
        foreach (float sampleValue in samples)
        {
            float absoluteValue = MathF.Abs(sampleValue);
            if (absoluteValue > peakValue)
            {
                peakValue = absoluteValue;
            }
        }

        return peakValue;
    }
}
