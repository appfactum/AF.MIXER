using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Eine kurze Stelle einer Aufnahme mit ihrem Klang: wie hell und wie rau sie ist.</summary>
/// <param name="Place">Mitte der Stelle 0 … 1.</param>
/// <param name="Brightness">Helligkeit (Schwerpunkt der Energie, logarithmisch).</param>
/// <param name="Roughness">Rauheit: Geräuschanteil und Unruhe.</param>
/// <param name="Loudness">Lautheit 0 … 1.</param>
public readonly record struct NebulaMoment(float Place, float Brightness, float Roughness, float Loudness);

/// <summary>
/// Eine Aufnahme, bereit zum Zerlegen: verschränkte Samples in fünf Auflösungen (hohe Töne lesen eine gröbere, damit nichts
/// spiegelt), dazu Tonhöhe und Schwingungsphase über der Zeit und eine Liste ihrer Klangstellen. Entsteht außerhalb des
/// Echtzeit-Threads und ändert sich danach nicht mehr.
/// </summary>
public sealed class NebulaRecording
{
    /// <summary>Zahl der Auflösungen.</summary>
    internal const int LevelCount = 5;

    /// <summary>Schutzwerte vor und hinter den Samples.</summary>
    internal const int GuardFrames = 8;

    /// <summary>Lautheit des lautesten Abschnitts nach dem Pegelausgleich.</summary>
    private const double TargetLevel = 0.35;

    private const double HopSeconds = 0.01;
    private const double MomentSeconds = 0.05;
    private const int WaveformPoints = 2_048;
    private static readonly ConcurrentDictionary<string, (DateTime Written, WeakReference<NebulaRecording> Recording)> s_cache = new(StringComparer.Ordinal);
    private readonly float[] _frequencies;
    private readonly double[] _phases;
    private readonly double _hop;

    /// <summary>Bereitet Samples vor.</summary>
    /// <param name="name">Name.</param>
    /// <param name="left">Linker Kanal.</param>
    /// <param name="right">Rechter Kanal oder null bei Mono.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="knownFrequency">Bekannter Grundton in Hertz; 0 = Geräusch; NaN = selbst messen.</param>
    /// <param name="isSteady">Der bekannte Grundton schwankt nicht.</param>
    public NebulaRecording(string name, float[] left, float[]? right, int sampleRate, double knownFrequency = double.NaN, bool isSteady = false)
    {
        ArgumentNullException.ThrowIfNull(left);
        Name = name;
        SampleRate = sampleRate;
        Length = left.Length;
        float[] mono = left;
        if (right is not null)
        {
            mono = new float[left.Length];
            for (int index = 0; index < mono.Length; index++)
            {
                mono[index] = 0.5f * (left[index] + right[index]);
            }
        }

        Gain = gainOf(left, right ?? left, sampleRate);
        Levels = new float[LevelCount][];
        float[] base0 = new float[(Length + (2 * GuardFrames)) * 2];
        for (int index = 0; index < Length; index++)
        {
            base0[(index + GuardFrames) * 2] = left[index] * Gain;
            base0[((index + GuardFrames) * 2) + 1] = (right ?? left)[index] * Gain;
        }

        Levels[0] = base0;
        for (int level = 1; level < LevelCount; level++)
        {
            Levels[level] = halve(Levels[level - 1]);
        }

        _hop = sampleRate * HopSeconds;
        (_frequencies, float[] clarities, IsPitched) = NebulaPitchTracker.Track(mono, sampleRate, _hop, knownFrequency);
        if (isSteady && knownFrequency > 0.0)
        {
            Array.Fill(_frequencies, (float)knownFrequency);
            IsPitched = true;
        }

        IsPitched &= knownFrequency != 0.0;
        RootFrequency = IsPitched ? medianOf(_frequencies) : 0.0;
        _phases = IsPitched ? NebulaPitchTracker.TracePhase(mono, sampleRate, _hop, _frequencies) : [];
        Coherence = IsPitched ? measureCoherence(mono) : 0f;
        Moments = findMoments(mono, sampleRate, clarities, (float)_hop);
        Waveform = drawWaveform(mono);
    }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; }

    /// <summary>Länge in Samples.</summary>
    public int Length { get; }

    /// <summary>Dauer in Sekunden.</summary>
    public double Seconds => (double)Length / SampleRate;

    /// <summary>Pegelausgleich, der schon eingerechnet ist.</summary>
    public float Gain { get; }

    /// <summary>Die Aufnahme hat einen erkennbaren Grundton.</summary>
    public bool IsPitched { get; }

    /// <summary>Mittlere Tonhöhe in Hertz (0 bei Geräuschen).</summary>
    public double RootFrequency { get; }

    /// <summary>Mittlere Tonhöhe als MIDI-Note; NaN bei Geräuschen.</summary>
    public double RootNote => IsPitched ? 69.0 + (12.0 * Math.Log2(RootFrequency / 440.0)) : double.NaN;

    /// <summary>
    /// Wie gut die Wellen verschiedener Stellen gleichphasig ineinandergreifen: 1 bei einer einzelnen Stimme oder Flöte,
    /// nahe 0 bei Chor und Orchester. Danach richtet sich, wie laut überlappende Körner zusammen sind.
    /// </summary>
    internal float Coherence { get; }

    /// <summary>Klangstellen der Aufnahme in zeitlicher Reihenfolge.</summary>
    public IReadOnlyList<NebulaMoment> Moments { get; }

    /// <summary>Spitzen für die Anzeige (2048 Werte 0 … 1, die lauteste Stelle ist 1).</summary>
    public IReadOnlyList<float> Waveform { get; }

    /// <summary>Verschränkte Samples je Auflösung, mit Schutzwerten.</summary>
    internal float[][] Levels { get; }

    /// <summary>Tonhöhe in Hertz an einer Stelle (Samples); bei Geräuschen 0.</summary>
    public double FrequencyAt(double frame)
    {
        if (!IsPitched)
        {
            return 0.0;
        }

        double place = Math.Clamp(frame / _hop, 0.0, _frequencies.Length - 1.001);
        int index = (int)place;
        return _frequencies[index] + ((_frequencies[index + 1] - _frequencies[index]) * (place - index));
    }

    /// <summary>Schwingungsphase des Grundtons in Perioden seit dem Anfang.</summary>
    internal double PhaseAt(double frame)
    {
        double place = Math.Clamp(frame / _hop, 0.0, _phases.Length - 1.001);
        int index = (int)place;
        return _phases[index] + ((_phases[index + 1] - _phases[index]) * (place - index));
    }

    /// <summary>Lädt eine Datei (geteilt; nicht im Echtzeit-Thread); null, wenn sie fehlt, leer oder unlesbar ist.</summary>
    public static NebulaRecording? LoadFile(string path)
    {
        string resolved = LibrarySamplePaths.Resolve(path);
        if (string.IsNullOrWhiteSpace(resolved) || !File.Exists(resolved))
        {
            return null;
        }

        return cached(path, File.GetLastWriteTimeUtc(resolved), () =>
        {
            if (PadSamples.LoadFile(path) is not { Length: > 1_000 } sample)
            {
                return null;
            }

            int length = Math.Min(sample.Length, (int)(EmbeddedAudio.MaximumSeconds * sample.SampleRate));
            return new NebulaRecording(sample.Name, sample.Left[..length], sample.Right?[..length], sample.SampleRate);
        });
    }

    /// <summary>Lädt eine im Klang gespeicherte Aufnahme (geteilt; nicht im Echtzeit-Thread); null, wenn sie fehlt.</summary>
    public static NebulaRecording? LoadEmbedded(string identifier, string name)
        => cached(identifier, default, () => EmbeddedAudio.Load(identifier) is { Left.Length: > 1_000 } audio ? new NebulaRecording(name, audio.Left, audio.Right, audio.SampleRate) : null);

    /// <summary>Werksaufnahme (einmal gerechnet und geteilt; nicht im Echtzeit-Thread).</summary>
    public static NebulaRecording LoadFactory(string identifier)
        => cached("factory:" + identifier, default, () =>
        {
            NebulaFactoryRecording recipe = NebulaFactoryRecordings.Find(identifier) ?? NebulaFactoryRecordings.All[0];
            (float[] left, float[] right) = recipe.Render();
            return new NebulaRecording(recipe.Identifier, left, right, NebulaFactoryRecordings.SampleRate, recipe.RootFrequency, recipe.IsSteady);
        })!;

    private static NebulaRecording? cached(string key, DateTime written, Func<NebulaRecording?> create)
    {
        if (s_cache.TryGetValue(key, out (DateTime Written, WeakReference<NebulaRecording> Recording) entry) && entry.Written == written && entry.Recording.TryGetTarget(out NebulaRecording? known))
        {
            return known;
        }

        lock (s_cache)
        {
            if (s_cache.TryGetValue(key, out entry) && entry.Written == written && entry.Recording.TryGetTarget(out known))
            {
                return known;
            }

            NebulaRecording? created = create();
            if (created is not null)
            {
                s_cache[key] = (written, new WeakReference<NebulaRecording>(created));
            }

            return created;
        }
    }

    // Vergleicht drei Perioden an vielen Stellen, jeweils auf dieselbe Phase gelegt.
    private float measureCoherence(float[] mono)
    {
        const int Points = 160;
        const int Pairs = 48;
        float[] first = new float[Points];
        float[] second = new float[Points];
        double together = 0.0;
        double apart = 1e-12;
        for (int pair = 0; pair < Pairs; pair++)
        {
            double place = 0.06 + (0.8 * ((pair * 0.618_034) % 1.0));
            double distance = pair % 2 == 0 ? 0.015 : 0.09;
            readPeriods(mono, place * Length, first);
            readPeriods(mono, (place + distance) * Length, second);
            double sum = 0.0;
            double firstPower = 0.0;
            double secondPower = 0.0;
            for (int point = 0; point < Points; point++)
            {
                sum += first[point] * (double)second[point];
                firstPower += first[point] * (double)first[point];
                secondPower += second[point] * (double)second[point];
            }

            together += sum;
            apart += Math.Sqrt(firstPower * secondPower);
        }

        return (float)Math.Clamp(together / apart, 0.0, 1.0);
    }

    private void readPeriods(float[] mono, double frame, float[] target)
    {
        double period = SampleRate / FrequencyAt(frame);
        double phase = PhaseAt(frame);
        frame += (Math.Ceiling(phase) - phase) * period;
        for (int point = 0; point < target.Length; point++)
        {
            int index = Math.Clamp((int)(frame + (point * 3.0 * period / target.Length)), 0, mono.Length - 1);
            target[point] = mono[index];
        }
    }

    // Lautester Abschnitt von 100 ms: Stille am Anfang oder Ende macht eine Aufnahme nicht lauter.
    private static float gainOf(float[] left, float[] right, int sampleRate)
    {
        int window = Math.Max(1, sampleRate / 10);
        double loudest = 0.0;
        for (int start = 0; start < left.Length; start += window)
        {
            double sum = 0.0;
            int end = Math.Min(left.Length, start + window);
            for (int index = start; index < end; index++)
            {
                sum += (left[index] * (double)left[index]) + (right[index] * (double)right[index]);
            }

            loudest = Math.Max(loudest, sum / (2.0 * window));
        }

        return loudest < 1e-9 ? 0f : (float)Math.Min(40.0, TargetLevel / Math.Sqrt(loudest));
    }

    // Halbe Abtastrate mit steilem Halbbandfilter (47 Koeffizienten).
    private static float[] halve(float[] source)
    {
        int frames = ((source.Length / 2) - (2 * GuardFrames) + 1) / 2;
        float[] result = new float[(frames + (2 * GuardFrames)) * 2];
        ReadOnlySpan<float> taps = s_halfBand;
        int sourceFrames = source.Length / 2;
        for (int frame = 0; frame < frames; frame++)
        {
            int center = (frame * 2) + GuardFrames;
            float left = source[center * 2] * 0.5f;
            float right = source[(center * 2) + 1] * 0.5f;
            for (int tap = 0; tap < taps.Length; tap++)
            {
                int offset = (2 * tap) + 1;
                int before = center - offset;
                int after = center + offset;
                if (before >= 0)
                {
                    left += source[before * 2] * taps[tap];
                    right += source[(before * 2) + 1] * taps[tap];
                }

                if (after < sourceFrames)
                {
                    left += source[after * 2] * taps[tap];
                    right += source[(after * 2) + 1] * taps[tap];
                }
            }

            result[(frame + GuardFrames) * 2] = left;
            result[((frame + GuardFrames) * 2) + 1] = right;
        }

        return result;
    }

    private static readonly float[] s_halfBand = createHalfBand();

    private static float[] createHalfBand()
    {
        float[] taps = new float[12];
        double sum = 0.0;
        for (int tap = 0; tap < taps.Length; tap++)
        {
            int offset = (2 * tap) + 1;
            double window = 0.42 + (0.5 * Math.Cos(Math.PI * offset / 24.0)) + (0.08 * Math.Cos(Math.Tau * offset / 24.0));
            double value = Math.Sin(Math.PI * offset / 2.0) / (Math.PI * offset) * window;
            taps[tap] = (float)value;
            sum += 2.0 * value;
        }

        for (int tap = 0; tap < taps.Length; tap++)
        {
            taps[tap] *= (float)(0.5 / sum);
        }

        return taps;
    }

    private static double medianOf(float[] values)
    {
        float[] sorted = (float[])values.Clone();
        Array.Sort(sorted);
        return sorted[sorted.Length / 2];
    }

    private List<NebulaMoment> findMoments(float[] mono, int sampleRate, float[] clarities, float hop)
    {
        int size = Math.Max(64, (int)(MomentSeconds * sampleRate));
        int count = Length / size;
        List<NebulaMoment> moments = new(count);
        float previousLevel = 0f;
        for (int cell = 0; cell < count; cell++)
        {
            ReadOnlySpan<float> part = mono.AsSpan(cell * size, size);
            float energy = 1e-12f;
            float change = 1e-12f;
            float first = 1e-12f;
            float second = 1e-12f;
            for (int index = 1; index < part.Length; index++)
            {
                float square = part[index] * part[index];
                float step = part[index] - part[index - 1];
                energy += square;
                change += step * step;
                (first, second) = index < part.Length / 2 ? (first + square, second) : (first, second + square);
            }

            float level = MathF.Sqrt(energy / size) * Gain;
            if (level < 0.012f)
            {
                previousLevel = level;
                continue;
            }

            float clarity = clarities[Math.Clamp((int)((cell + 0.5f) * size / hop), 0, clarities.Length - 1)];
            float unrest = MathF.Abs(MathF.Log2(first / second)) + MathF.Abs(MathF.Log2((level + 0.01f) / (previousLevel + 0.01f)));
            moments.Add(new NebulaMoment((cell + 0.5f) * size / Length, MathF.Log2(change / energy), (1f - clarity) + (0.12f * MathF.Min(4f, unrest)), Math.Min(1f, level)));
            previousLevel = level;
        }

        return moments;
    }

    private static float[] drawWaveform(float[] mono)
    {
        float[] peaks = new float[WaveformPoints];
        float highest = 1e-6f;
        for (int point = 0; point < peaks.Length; point++)
        {
            int start = (int)((long)point * mono.Length / peaks.Length);
            int end = Math.Max(start + 1, (int)((long)(point + 1) * mono.Length / peaks.Length));
            foreach (float value in mono.AsSpan(start, Math.Min(end, mono.Length) - start))
            {
                peaks[point] = MathF.Max(peaks[point], MathF.Abs(value));
            }

            highest = MathF.Max(highest, peaks[point]);
        }

        for (int point = 0; point < peaks.Length; point++)
        {
            peaks[point] /= highest;
        }

        return peaks;
    }
}

/// <summary>
/// Verfolgt Tonhöhe und Schwingungsphase einer Aufnahme: grobe Suche auf einem Viertel der Abtastrate, Feinmessung auf der
/// vollen. Sprünge um eine Oktave werden ausgebügelt, Lücken überbrückt.
/// </summary>
internal static class NebulaPitchTracker
{
    private const double MinimumFrequency = 45.0;
    private const double MaximumFrequency = 1_800.0;
    private const int Reduction = 4;
    private const float Threshold = 0.16f;

    /// <summary>Tonhöhe und Klarheit je Schritt; <c>IsPitched</c>, wenn genug Schritte einen Ton haben.</summary>
    public static (float[] Frequencies, float[] Clarities, bool IsPitched) Track(float[] samples, int sampleRate, double hop, double knownFrequency = double.NaN)
    {
        int count = Math.Max(2, (int)(samples.Length / hop) + 2);
        float[] frequencies = new float[count];
        float[] clarities = new float[count];
        float[] levels = new float[count];
        float[] reduced = new float[ReducedLength(samples.Length)];
        reduce(samples, reduced);
        double reducedRate = (double)sampleRate / Reduction;
        int maximumLag = MaximumLag(sampleRate);
        int window = windowOf(reducedRate);
        Parallel.For(0, count, () => new float[maximumLag + 1], (step, _, difference) =>
        {
            int start = (int)((step * hop / Reduction) - ((window + maximumLag) / 2));
            (frequencies[step], clarities[step], levels[step]) = detect(samples, reduced, start, window, maximumLag, reducedRate, difference);
            return difference;
        }, _ => { });

        float loudest = levels.Max();
        int audible = 0;
        int clear = 0;
        for (int step = 0; step < count; step++)
        {
            if (levels[step] < loudest * 0.02f)
            {
                frequencies[step] = 0f;
                clarities[step] = 0f;
                continue;
            }

            if (knownFrequency > 0.0 && frequencies[step] > 0f && Math.Abs(Math.Log2(frequencies[step] / knownFrequency)) > 0.35)
            {
                frequencies[step] *= MathF.Pow(2f, (float)-Math.Round(Math.Log2(frequencies[step] / knownFrequency)));
                frequencies[step] = Math.Abs(Math.Log2(frequencies[step] / knownFrequency)) > 0.35 ? 0f : frequencies[step];
            }

            audible++;
            clear += frequencies[step] > 0f ? 1 : 0;
        }

        bool isPitched = audible > 0 && clear >= Math.Max(3, audible * 0.45);
        if (isPitched)
        {
            repair(frequencies);
        }

        return (frequencies, clarities, isPitched);
    }

    /// <summary>
    /// Phase des Grundtons in Perioden je Schritt: Die Aufnahme wird mit ihrer eigenen Tonhöhenkurve auf Gleichstrom
    /// gemischt und geglättet; der übrige Winkel berichtigt die aufsummierte Kurve.
    /// </summary>
    public static double[] TracePhase(float[] samples, int sampleRate, double hop, float[] frequencies)
    {
        float[] real = new float[samples.Length];
        float[] imaginary = new float[samples.Length];
        double phase = 0.0;
        double[] phases = new double[frequencies.Length];
        int nextStep = 0;
        for (int index = 0; index < samples.Length; index++)
        {
            while (nextStep < phases.Length && nextStep * hop <= index)
            {
                phases[nextStep++] = phase;
            }

            double place = index / hop;
            int step = Math.Min((int)place, frequencies.Length - 2);
            double frequency = frequencies[step] + ((frequencies[step + 1] - frequencies[step]) * (place - step));
            (double sine, double cosine) = Math.SinCos(Math.Tau * (phase - Math.Floor(phase)));
            real[index] = (float)(samples[index] * cosine);
            imaginary[index] = (float)(-samples[index] * sine);
            phase += frequency / sampleRate;
        }

        while (nextStep < phases.Length)
        {
            phases[nextStep] = nextStep == 0 ? 0.0 : phases[nextStep - 1] + (frequencies[nextStep - 1] * hop / sampleRate);
            nextStep++;
        }

        smooth(real, sampleRate);
        smooth(imaginary, sampleRate);
        double turns = 0.0;
        double previous = 0.0;
        for (int step = 0; step < phases.Length; step++)
        {
            int index = Math.Clamp((int)(step * hop), 0, samples.Length - 1);
            double angle = Math.Atan2(imaginary[index], real[index]) / Math.Tau;
            double jump = angle - previous;
            turns -= Math.Round(jump);
            previous = angle;
            phases[step] += angle + turns;
        }

        return phases;
    }

    // Tiefpass vor und zurück: ohne Verzögerung.
    private static void smooth(float[] values, int sampleRate)
    {
        float share = 1f - MathF.Exp(-MathF.Tau * 24f / sampleRate);
        for (int pass = 0; pass < 2; pass++)
        {
            float state = values[0];
            for (int index = 0; index < values.Length; index++)
            {
                state += share * (values[index] - state);
                values[index] = state;
            }

            for (int index = values.Length - 1; index >= 0; index--)
            {
                state += share * (values[index] - state);
                values[index] = state;
            }
        }
    }

    /// <summary>Samples, die eine Messung des Live-Eingangs braucht.</summary>
    public static int LiveFrames(double sampleRate) => ((windowOf(sampleRate / Reduction) + MaximumLag(sampleRate) + 4) * Reduction) + 64;

    /// <summary>Länge des Speichers mit einem Viertel der Abtastrate.</summary>
    public static int ReducedLength(int length) => (length / Reduction) + 1;

    /// <summary>Längste gesuchte Periode auf einem Viertel der Abtastrate.</summary>
    public static int MaximumLag(double sampleRate) => (int)(sampleRate / Reduction / MinimumFrequency);

    /// <summary>Misst einen Block mit vorhandenen Speichern (Audio-Thread); 0 = kein Ton.</summary>
    public static float DetectBlock(float[] samples, float[] reduced, float[] difference, double sampleRate)
    {
        reduce(samples, reduced);
        return detect(samples, reduced, 4, windowOf(sampleRate / Reduction), MaximumLag(sampleRate), sampleRate / Reduction, difference).Frequency;
    }

    private static int windowOf(double reducedRate) => Math.Max((int)(reducedRate / MinimumFrequency), (int)(reducedRate * 0.028));

    private static void reduce(float[] samples, float[] reduced)
    {
        float first = 0f;
        float second = 0f;
        float third = 0f;
        const float Share = 0.42f;
        for (int index = 0; index < samples.Length; index++)
        {
            first += Share * (samples[index] - first);
            second += Share * (first - second);
            third += Share * (second - third);
            if (index % Reduction == 0)
            {
                reduced[index / Reduction] = third;
            }
        }
    }

    private static (float Frequency, float Clarity, float Level) detect(float[] samples, float[] reduced, int start, int window, int maximumLag, double reducedRate, float[] difference)
    {
        start = Math.Clamp(start, 0, Math.Max(0, reduced.Length - window - maximumLag));
        if (start + window + maximumLag > reduced.Length)
        {
            return (0f, 0f, 0f);
        }

        ReadOnlySpan<float> body = reduced.AsSpan(start, window + maximumLag);
        ReadOnlySpan<float> head = body[..window];
        float level = MathF.Sqrt(sumOfSquares(head) / window);
        if (level < 1e-5f)
        {
            return (0f, 0f, level);
        }

        float running = 0f;
        difference[0] = 1f;
        int minimumLag = Math.Max(2, (int)(reducedRate / MaximumFrequency));
        int found = -1;
        for (int lag = 1; lag <= maximumLag; lag++)
        {
            float distance = squaredDistance(head, body.Slice(lag, window));
            running += distance;
            difference[lag] = running > 0f ? distance * lag / running : 1f;
            if (found < 0 && lag > minimumLag && difference[lag - 1] < Threshold && difference[lag] >= difference[lag - 1])
            {
                found = lag - 1;
                break;
            }
        }

        if (found < 0)
        {
            return (0f, 0f, level);
        }

        float clarity = Math.Clamp(1f - difference[found], 0f, 1f);

        // Feinmessung auf der vollen Abtastrate um die gefundene Periode.
        int fullStart = start * Reduction;
        int fullWindow = Math.Min(window * Reduction, 2_048);
        int center = found * Reduction;
        int lowest = Math.Max(2, center - Reduction - 2);
        int highest = center + Reduction + 2;
        if (fullStart + fullWindow + highest + 1 > samples.Length)
        {
            return ((float)(reducedRate / found), clarity, level);
        }

        ReadOnlySpan<float> fullHead = samples.AsSpan(fullStart, fullWindow);
        Span<float> distances = stackalloc float[(2 * Reduction) + 7];
        int best = lowest;
        for (int lag = lowest; lag <= highest; lag++)
        {
            distances[lag - lowest] = squaredDistance(fullHead, samples.AsSpan(fullStart + lag, fullWindow));
            best = distances[lag - lowest] < distances[best - lowest] ? lag : best;
        }

        double refined = best;
        if (best > lowest && best < highest)
        {
            double before = distances[best - 1 - lowest];
            double middle = distances[best - lowest];
            double after = distances[best + 1 - lowest];
            double curve = before - (2.0 * middle) + after;
            refined += curve > 1e-12 ? 0.5 * (before - after) / curve : 0.0;
        }

        return ((float)(reducedRate * Reduction / refined), clarity, level);
    }

    private static float sumOfSquares(ReadOnlySpan<float> values)
    {
        ReadOnlySpan<Vector<float>> blocks = MemoryMarshal.Cast<float, Vector<float>>(values);
        Vector<float> sum = Vector<float>.Zero;
        foreach (Vector<float> block in blocks)
        {
            sum += block * block;
        }

        float total = Vector.Sum(sum);
        for (int index = blocks.Length * Vector<float>.Count; index < values.Length; index++)
        {
            total += values[index] * values[index];
        }

        return total;
    }

    private static float squaredDistance(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        ReadOnlySpan<Vector<float>> firsts = MemoryMarshal.Cast<float, Vector<float>>(first);
        ReadOnlySpan<Vector<float>> seconds = MemoryMarshal.Cast<float, Vector<float>>(second);
        Vector<float> sum = Vector<float>.Zero;
        for (int block = 0; block < firsts.Length; block++)
        {
            Vector<float> delta = firsts[block] - seconds[block];
            sum += delta * delta;
        }

        float total = Vector.Sum(sum);
        for (int index = firsts.Length * Vector<float>.Count; index < first.Length; index++)
        {
            float delta = first[index] - second[index];
            total += delta * delta;
        }

        return total;
    }

    // Einzelne Ausreißer und Oktavsprünge an die Umgebung angleichen, Lücken gerade überbrücken.
    private static void repair(float[] frequencies)
    {
        const int Reach = 12;
        float[] original = (float[])frequencies.Clone();
        float[] around = new float[(2 * Reach) + 1];
        for (int step = 0; step < frequencies.Length; step++)
        {
            int count = 0;
            for (int neighbor = Math.Max(0, step - Reach); neighbor <= Math.Min(frequencies.Length - 1, step + Reach); neighbor++)
            {
                if (original[neighbor] > 0f)
                {
                    around[count++] = original[neighbor];
                }
            }

            if (count < 3 || original[step] <= 0f)
            {
                frequencies[step] = 0f;
                continue;
            }

            Array.Sort(around, 0, count);
            float middle = around[count / 2];
            float ratio = original[step] / middle;
            frequencies[step] = ratio is > 1.9f and < 2.1f ? original[step] * 0.5f : ratio is > 0.48f and < 0.52f ? original[step] * 2f : ratio is > 1.5f or < 0.67f && count > Reach ? middle : original[step];
        }

        int last = Array.FindIndex(frequencies, value => value > 0f);
        if (last < 0)
        {
            Array.Fill(frequencies, 220f);
            return;
        }

        Array.Fill(frequencies, frequencies[last], 0, last);
        for (int step = last + 1; step < frequencies.Length; step++)
        {
            if (frequencies[step] <= 0f)
            {
                continue;
            }

            for (int gap = last + 1; gap < step; gap++)
            {
                frequencies[gap] = frequencies[last] + ((frequencies[step] - frequencies[last]) * (gap - last) / (step - last));
            }

            last = step;
        }

        Array.Fill(frequencies, frequencies[last], last, frequencies.Length - last);
    }
}

/// <summary>Misst die Tonhöhe des Live-Eingangs im Audio-Thread, ohne Speicher anzufordern.</summary>
internal sealed class NebulaLivePitch
{
    private float[] _ring = new float[4_096];
    private float[] _samples = new float[4_096];
    private float[] _reduced = new float[1_024];
    private float[] _difference = new float[512];
    private double _sampleRate = 48_000.0;
    private int _position;

    /// <summary>Legt die Speicher an.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _ring = new float[NebulaPitchTracker.LiveFrames(sampleRate)];
        _samples = new float[_ring.Length];
        _reduced = new float[NebulaPitchTracker.ReducedLength(_ring.Length)];
        _difference = new float[NebulaPitchTracker.MaximumLag(sampleRate) + 1];
        _position = 0;
    }

    /// <summary>Hängt ein Sample an.</summary>
    public void Add(float sample)
    {
        _ring[_position] = sample;
        _position = _position + 1 == _ring.Length ? 0 : _position + 1;
    }

    /// <summary>Tonhöhe der letzten rund 60 ms in Hertz; 0 = kein Ton.</summary>
    public float Detect()
    {
        _ring.AsSpan(_position).CopyTo(_samples);
        _ring.AsSpan(0, _position).CopyTo(_samples.AsSpan(_ring.Length - _position));
        return NebulaPitchTracker.DetectBlock(_samples, _reduced, _difference, _sampleRate);
    }
}
