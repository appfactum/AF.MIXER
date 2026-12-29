using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Nebula;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>
/// Zerlegt eine Aufnahme in Teiltöne, Geräusch und Anschlag. Bei einem Ton mit Grundton folgt die Messung seinen
/// Vielfachen, sonst den stärksten Linien. Was danach übrig bleibt, wird Geräusch; der Rest der ersten Millisekunden
/// bleibt als Anschlag erhalten. Nicht im Echtzeit-Thread aufrufen.
/// </summary>
internal static class PrismaAnalyzer
{
    private const int MaximumHarmonics = 256;
    private const int MaximumLines = 96;
    private const double HighestFrequency = 19_000.0;
    private const double StrikeSeconds = 0.07;
    private const int LineTransform = 8_192;
    private static readonly int s_lanes = Vector256<float>.Count;

    /// <summary>Zerlegt eine Aufnahme.</summary>
    /// <param name="recording">Aufnahme mit gemessener Tonhöhe.</param>
    /// <param name="begin">Beginn des benutzten Teils in Sekunden.</param>
    /// <param name="seconds">Länge des benutzten Teils in Sekunden (0 = alles).</param>
    public static PrismaSpectrum Analyze(NebulaRecording recording, double begin = 0.0, double seconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(recording);
        int rate = recording.SampleRate;
        int first = (int)(begin * rate);
        int length = seconds > 0.0 ? Math.Min(recording.Length - first, (int)(seconds * rate)) : recording.Length - first;
        float[] samples = new float[length];
        float[] interleaved = recording.Levels[0];
        for (int frame = 0; frame < length; frame++)
        {
            int place = (frame + first + NebulaRecording.GuardFrames) * 2;
            samples[frame] = 0.5f * (interleaved[place] + interleaved[place + 1]);
        }

        int onset = findOnset(samples);
        samples = samples[onset..];
        first += onset;
        int hop = (int)(rate * (samples.Length > 20 * rate ? 0.01 : 0.005));
        int frames = Math.Max(2, (samples.Length / hop) + 1);
        Measurement? harmonic = null;
        if (recording.IsPitched)
        {
            double[] pitch = [.. Enumerable.Range(0, frames).Select(frame => recording.FrequencyAt(first + (frame * hop)))];
            harmonic = measureHarmonics(samples, rate, hop, pitch, recording.RootFrequency);
        }

        // Schräge Klänge wie Glocken haben einen Grundton, aber keine ganzen Vielfachen: Dann zählt, was weniger übrig lässt.
        Measurement? lines = harmonic is { RestShare: < 0.12 } ? null : measureLines(samples, rate, hop, frames, recording.IsPitched ? recording.RootFrequency : 0.0);
        Measurement best = lines is null || (harmonic is not null && harmonic.RestShare <= lines.RestShare * 1.3) ? harmonic! : lines;
        float[] strike = cutStrike(best.Rest, rate);
        float[] noise = PrismaNoise.Measure(best.Rest, rate, hop, frames);

        // Der Anschlag klingt schon als Original: Das Geräusch setzt erst danach voll ein.
        int strikeFrames = Math.Min(frames, (int)(StrikeSeconds * rate / hop));
        for (int frame = 0; frame < strikeFrames; frame++)
        {
            float share = (float)frame / strikeFrames;
            for (int band = 0; band < PrismaSpectrum.NoiseBandCount; band++)
            {
                noise[(frame * PrismaSpectrum.NoiseBandCount) + band] *= share;
            }
        }

        return PrismaSpectrum.Build(recording.Name, best.IsHarmonic, best.Root, (double)rate / hop, best.Ratios, best.Levels, best.Bend, noise, strike, rate);
    }

    /// <summary>
    /// Amplitude und Phase vieler Frequenzen um eine Stelle, mit weichem Fenster. Die Länge aller Felder ist ein Vielfaches
    /// der Vektorbreite.
    /// </summary>
    internal static void Project(ReadOnlySpan<float> samples, int center, int reach, ReadOnlySpan<float> frequencies, double sampleRate, Span<float> real, Span<float> imaginary)
    {
        int count = frequencies.Length;
        Span<Vector256<float>> cosines = stackalloc Vector256<float>[count / s_lanes];
        Span<Vector256<float>> sines = stackalloc Vector256<float>[cosines.Length];
        Span<Vector256<float>> stepCosines = stackalloc Vector256<float>[cosines.Length];
        Span<Vector256<float>> stepSines = stackalloc Vector256<float>[cosines.Length];
        Span<Vector256<float>> reals = stackalloc Vector256<float>[cosines.Length];
        Span<Vector256<float>> imaginaries = stackalloc Vector256<float>[cosines.Length];
        reals.Clear();
        imaginaries.Clear();
        Span<float> start = MemoryMarshal.Cast<Vector256<float>, float>(cosines);
        Span<float> startSine = MemoryMarshal.Cast<Vector256<float>, float>(sines);
        Span<float> step = MemoryMarshal.Cast<Vector256<float>, float>(stepCosines);
        Span<float> stepSine = MemoryMarshal.Cast<Vector256<float>, float>(stepSines);
        for (int index = 0; index < count; index++)
        {
            double omega = -Math.Tau * frequencies[index] / sampleRate;
            (double sine, double cosine) = Math.SinCos(omega * -reach);
            (start[index], startSine[index]) = ((float)cosine, (float)sine);
            (sine, cosine) = Math.SinCos(omega);
            (step[index], stepSine[index]) = ((float)cosine, (float)sine);
        }

        double windowSum = 0.0;
        for (int offset = -reach; offset <= reach; offset++)
        {
            float window = 0.5f + (0.5f * MathF.Cos(MathF.PI * offset / (reach + 1)));
            windowSum += window;
            int place = center + offset;
            Vector256<float> value = Vector256.Create(place >= 0 && place < samples.Length ? samples[place] * window : 0f);
            for (int lane = 0; lane < cosines.Length; lane++)
            {
                Vector256<float> cosine = cosines[lane];
                Vector256<float> sine = sines[lane];
                reals[lane] += value * cosine;
                imaginaries[lane] += value * sine;
                cosines[lane] = (cosine * stepCosines[lane]) - (sine * stepSines[lane]);
                sines[lane] = (cosine * stepSines[lane]) + (sine * stepCosines[lane]);
            }
        }

        Vector256<float> scale = Vector256.Create((float)(2.0 / windowSum));
        for (int lane = 0; lane < cosines.Length; lane++)
        {
            (reals[lane] * scale).CopyTo(real[(lane * s_lanes)..]);
            (imaginaries[lane] * scale).CopyTo(imaginary[(lane * s_lanes)..]);
        }
    }

    private static int findOnset(float[] samples)
    {
        float peak = samples.Length == 0 ? 0f : samples.Max(MathF.Abs);
        int onset = Array.FindIndex(samples, sample => MathF.Abs(sample) > peak * 0.02f);
        return Math.Clamp(onset - 64, 0, Math.Max(0, samples.Length - 1_000));
    }

    private static Measurement measureHarmonics(float[] samples, int rate, int hop, double[] pitch, double root)
    {
        double lowest = pitch.Min();
        int count = roundUp((int)Math.Clamp(HighestFrequency / lowest, 8, MaximumHarmonics));
        float[][] frequencies = [.. pitch.Select(frequency => Enumerable.Range(1, count).Select(harmonic => (float)(harmonic * frequency)).ToArray())];
        (float[] levels, float[] phases) = projectAll(samples, rate, hop, frequencies, frame => (int)(rate / pitch[frame] * 2.0));
        float[] rest = subtract(samples, rate, hop, frequencies, levels, phases, count);

        // Steife Saiten klingen leicht gestreckt: die mittlere Abweichung jedes Teiltons aus dem Lauf seiner Phase.
        float[] ratios = new float[count];
        for (int partial = 0; partial < count; partial++)
        {
            double weighted = 0.0;
            double weight = 1e-12;
            for (int frame = 0; frame + 1 < pitch.Length; frame++)
            {
                double expected = Math.Tau * hop / rate * 0.5 * (frequencies[frame][partial] + frequencies[frame + 1][partial]);
                double turn = phases[((frame + 1) * count) + partial] - phases[(frame * count) + partial] - expected;
                turn -= Math.Tau * Math.Round(turn / Math.Tau);
                double level = levels[(frame * count) + partial] * (double)levels[((frame + 1) * count) + partial];
                weighted += level * turn / expected;
                weight += level;
            }

            ratios[partial] = (float)(Math.Log2(partial + 1) + Math.Clamp(weighted / weight * Math.Log2(Math.E), -0.03, 0.03));
        }

        float[] bend = [.. pitch.Select(frequency => (float)Math.Clamp(Math.Log2(frequency / root), -1.0, 1.0))];
        return new Measurement(true, root, ratios, levels, bend, rest, power(rest) / Math.Max(1e-12, power(samples)));
    }

    private static Measurement measureLines(float[] samples, int rate, int hop, int frames, double root)
    {
        double[] found = findLines(samples, rate);
        int count = roundUp(found.Length);
        float[] frequencies = [.. Enumerable.Range(0, count).Select(index => index < found.Length ? (float)found[index] : (float)Math.Min(HighestFrequency, found[^1] * (1.0 + (0.01 * (index - found.Length + 1)))))];
        float[][] perFrame = [.. Enumerable.Repeat(frequencies, frames)];
        (float[] levels, float[] phases) = projectAll(samples, rate, hop, perFrame, _ => (int)(rate * 0.028));
        for (int frame = 0; frame < frames; frame++)
        {
            levels.AsSpan((frame * count) + found.Length, count - found.Length).Clear();
        }

        float[] rest = subtract(samples, rate, hop, perFrame, levels, phases, count);
        root = root > 0.0 ? root : strongestLow(found, levels, count, frames);
        float[] ratios = [.. frequencies.Select(frequency => (float)Math.Log2(frequency / root))];
        return new Measurement(false, root, ratios, levels, new float[frames], rest, power(rest) / Math.Max(1e-12, power(samples)));
    }

    // Tiefste Linie, die wenigstens ein Viertel so stark ist wie die stärkste: Sie gilt als Grundton.
    private static double strongestLow(double[] found, float[] levels, int count, int frames)
    {
        double[] strengths = [.. Enumerable.Range(0, found.Length).Select(partial => Enumerable.Range(0, frames).Sum(frame => (double)levels[(frame * count) + partial]))];
        double highest = strengths.Max();
        return found[Array.FindIndex(strengths, strength => strength >= highest * 0.25)];
    }

    private static double[] findLines(float[] samples, int rate)
    {
        ComplexFft transform = new(LineTransform);
        float[] strongest = new float[LineTransform / 2];
        float[] real = new float[LineTransform];
        float[] imaginary = new float[LineTransform];
        for (int start = 0; start < Math.Max(1, samples.Length - (LineTransform / 2)); start += LineTransform / 2)
        {
            for (int index = 0; index < LineTransform; index++)
            {
                float window = 0.5f - (0.5f * MathF.Cos(MathF.Tau * index / LineTransform));
                real[index] = start + index < samples.Length ? samples[start + index] * window : 0f;
                imaginary[index] = 0f;
            }

            transform.Transform(real, imaginary, inverse: false);
            for (int bin = 0; bin < strongest.Length; bin++)
            {
                strongest[bin] = MathF.Max(strongest[bin], (real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
            }
        }

        double binWidth = (double)rate / LineTransform;
        float limit = strongest.Max() * 1e-6f;
        List<(double Frequency, float Power)> peaks = [];
        for (int bin = 4; bin < Math.Min(strongest.Length - 3, (int)(HighestFrequency / binWidth)); bin++)
        {
            float height = strongest[bin];
            if (height <= limit || height < strongest[bin - 1] || height <= strongest[bin + 1] || height < strongest[bin - 2] || height < strongest[bin + 2])
            {
                continue;
            }

            double before = Math.Log(strongest[bin - 1] + 1e-20);
            double middle = Math.Log(height + 1e-20);
            double after = Math.Log(strongest[bin + 1] + 1e-20);
            double curve = before - (2.0 * middle) + after;
            double shift = curve < -1e-9 ? 0.5 * (before - after) / curve : 0.0;
            peaks.Add(((bin + Math.Clamp(shift, -0.5, 0.5)) * binWidth, height));
        }

        if (peaks.Count == 0)
        {
            peaks.Add((220.0, 1f));
        }

        return [.. peaks.OrderByDescending(peak => peak.Power).Take(MaximumLines).Select(peak => peak.Frequency).Order()];
    }

    private static (float[] Levels, float[] Phases) projectAll(float[] samples, int rate, int hop, float[][] frequencies, Func<int, int> reach)
    {
        int count = frequencies[0].Length;
        float[] levels = new float[frequencies.Length * count];
        float[] phases = new float[levels.Length];
        Parallel.For(0, frequencies.Length, frame =>
        {
            Span<float> real = levels.AsSpan(frame * count, count);
            Span<float> imaginary = phases.AsSpan(frame * count, count);
            Project(samples, frame * hop, reach(frame), frequencies[frame], rate, real, imaginary);
            for (int partial = 0; partial < count; partial++)
            {
                bool isHigh = frequencies[frame][partial] > Math.Min(HighestFrequency, rate * 0.46);
                (real[partial], imaginary[partial]) = isHigh ? (0f, 0f) : (MathF.Sqrt((real[partial] * real[partial]) + (imaginary[partial] * imaginary[partial])), MathF.Atan2(imaginary[partial], real[partial]));
            }
        });
        return (levels, phases);
    }

    // Baut die gemessenen Teiltöne samt Phase nach und zieht sie ab.
    private static float[] subtract(float[] samples, int rate, int hop, float[][] frequencies, float[] levels, float[] phases, int count)
    {
        float[] rest = new float[samples.Length];
        Parallel.For(0, frequencies.Length - 1, frame =>
        {
            int start = frame * hop;
            int length = Math.Min(hop, samples.Length - start);
            if (length <= 0)
            {
                return;
            }

            Span<float> sum = stackalloc float[length];
            sum.Clear();
            for (int partial = 0; partial < count; partial++)
            {
                float from = levels[(frame * count) + partial];
                float to = levels[((frame + 1) * count) + partial];
                if (from + to < 1e-6f)
                {
                    continue;
                }

                float phase = phases[(frame * count) + partial];
                double expected = Math.Tau * hop / rate * 0.5 * (frequencies[frame][partial] + frequencies[frame + 1][partial]);
                double turn = phases[((frame + 1) * count) + partial] - phase - expected;
                turn -= Math.Tau * Math.Round(turn / Math.Tau);
                (double sine, double cosine) = Math.SinCos((expected + turn) / hop);
                Complex step = new(cosine, sine);
                Complex pointer = Complex.FromPolarCoordinates(1.0, phase);
                float rise = (to - from) / hop;
                for (int index = 0; index < length; index++)
                {
                    sum[index] += (from + (rise * index)) * (float)pointer.Real;
                    pointer *= step;
                }
            }

            for (int index = 0; index < length; index++)
            {
                rest[start + index] = samples[start + index] - sum[index];
            }
        });
        return rest;
    }

    private static float[] cutStrike(float[] rest, int rate)
    {
        int length = Math.Min(rest.Length, (int)(StrikeSeconds * rate));
        float[] strike = rest[..length];
        int hold = length / 5;
        for (int index = hold; index < length; index++)
        {
            strike[index] *= 0.5f + (0.5f * MathF.Cos(MathF.PI * (index - hold) / (length - hold)));
        }

        return strike;
    }

    private static double power(float[] samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * (double)sample;
        }

        return sum;
    }

    private static int roundUp(int count) => (count + s_lanes - 1) / s_lanes * s_lanes;

    private sealed record Measurement(bool IsHarmonic, double Root, float[] Ratios, float[] Levels, float[] Bend, float[] Rest, double RestShare);
}
