namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Art des Zerlegens.</summary>
public enum PadsSliceMode
{
    /// <summary>An den Schlägen (Transienten), mit Empfindlichkeit.</summary>
    Transients,

    /// <summary>Im Taktraster (1/4 bis 1/32).</summary>
    Grid,

    /// <summary>In gleich lange Teile (2 bis 64).</summary>
    Equal,

    /// <summary>An selbst gesetzten Stellen.</summary>
    Manual,
}

/// <summary>Ein vorgeschlagener Ausschnitt (Samples).</summary>
/// <param name="Start">Beginn.</param>
/// <param name="End">Ende (exklusiv).</param>
/// <param name="Score">Güte (größer = lauter und klarer).</param>
public readonly record struct PadsRegion(int Start, int End, double Score);

/// <summary>
/// Zerlegt Audio in Stücke: Transienten-Erkennung über den Anstieg der Energie in drei Bändern (Bass, ganzes Signal,
/// Höhen) mit gleitender Median-Schwelle und Spitzensuche, Taktraster, gleiche Teile oder eigene Stellen. Dazu
/// Tempo-Schätzung aus der Loop-Länge und Vorschläge für die lautesten, klarsten Ausschnitte. Außerhalb des
/// Echtzeit-Threads.
/// </summary>
public static class PadsSlicer
{
    /// <summary>Höchste Zahl der Stücke (so viele Pads hat ein Kit).</summary>
    public const int MaximumSlices = PadsParameters.PadCount;

    // Schläge mindestens 35 ms auseinander (die Stöße einer Clap zählen als ein Schlag); Median über 120 ms; Stille unter −45 dB.
    private const double MinimumSpacingSeconds = 0.035;
    private const double MedianSeconds = 0.120;
    private const double FloorDecibels = -45.0;

    /// <summary>Stellen der Stücke (Samples, aufsteigend, das erste bei 0) nach einer Art.</summary>
    /// <param name="mono">Signal (Mono-Summe).</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="mode">Art.</param>
    /// <param name="sensitivity">Empfindlichkeit 0 … 1 (Transienten).</param>
    /// <param name="beatsPerMinute">Tempo des Loops (Raster).</param>
    /// <param name="gridDivision">Raster als Notenwert 4, 8, 16 oder 32 (Raster).</param>
    /// <param name="equalParts">Zahl der Teile 2 … 64 (gleiche Teile).</param>
    /// <param name="manualPositions">Eigene Stellen in Samples (manuell).</param>
    public static IReadOnlyList<int> Slice(float[] mono, double sampleRate, PadsSliceMode mode, double sensitivity = 0.5, double beatsPerMinute = 120.0,
        int gridDivision = 16, int equalParts = 16, IReadOnlyList<int>? manualPositions = null)
    {
        ArgumentNullException.ThrowIfNull(mono);
        int length = mono.Length;
        IEnumerable<int> positions = mode switch
        {
            PadsSliceMode.Transients => DetectTransients(mono, sampleRate, sensitivity),
            PadsSliceMode.Grid => GridPositions(length, sampleRate, beatsPerMinute, gridDivision),
            PadsSliceMode.Equal => Enumerable.Range(0, Math.Clamp(equalParts, 2, MaximumSlices)).Select(part => (int)((long)part * length / Math.Clamp(equalParts, 2, MaximumSlices))),
            _ => manualPositions ?? [],
        };

        // Erstes Stück immer ab dem Anfang (Auftakt vor dem ersten Schlag gehört dazu), keine doppelten Stellen.
        List<int> result = [0];
        int minimumLength = Math.Max(1, (int)(0.005 * sampleRate));
        foreach (int position in positions.Where(position => position > 0 && position < length).Order())
        {
            if (position - result[^1] >= minimumLength && length - position >= minimumLength && result.Count < MaximumSlices)
            {
                result.Add(position);
            }
        }

        if (mode == PadsSliceMode.Transients && result.Count > 1 && result[1] < (int)(MinimumSpacingSeconds * sampleRate) && RmsDecibels(mono, 0, result[1]) < FloorDecibels + 10.0)
        {
            // Nur Stille vor dem ersten Schlag: das erste Stück beginnt beim Schlag.
            result.RemoveAt(0);
            result[0] = 0;
        }

        return result;
    }

    /// <summary>Rasterstellen eines Loops (Samples).</summary>
    public static IEnumerable<int> GridPositions(int length, double sampleRate, double beatsPerMinute, int gridDivision)
    {
        double beats = 4.0 / Math.Clamp(gridDivision, 1, 64);
        double step = sampleRate * 60.0 / Math.Clamp(beatsPerMinute, 20.0, 400.0) * beats;
        for (int index = 0; index * step < length && index < MaximumSlices; index++)
        {
            yield return (int)Math.Round(index * step);
        }
    }

    /// <summary>
    /// Tempo eines Loops aus seiner Länge: ganze Takte (1, 2, 4, 8 oder 16 im 4/4-Takt), so dass das Tempo zwischen 80
    /// und 175 BPM liegt; bei mehreren Möglichkeiten die nächste an 120 BPM.
    /// </summary>
    public static double EstimateTempo(int length, double sampleRate)
    {
        double seconds = length / sampleRate;
        double best = 120.0;
        double bestDistance = double.MaxValue;
        foreach (int bars in (int[])[1, 2, 4, 8, 16])
        {
            double tempo = bars * 4 * 60.0 / seconds;
            double distance = tempo is >= 80.0 and < 175.0 ? Math.Abs(Math.Log2(tempo / 120.0)) : 10.0 + Math.Abs(Math.Log2(tempo / 120.0));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = tempo;
            }
        }

        return best;
    }

    /// <summary>
    /// Findet die Schläge: Spektralfluss (Anstieg der logarithmischen Beträge je Frequenz gegenüber dem vorletzten
    /// Fenster, mit Maximum über Nachbarfrequenzen gegen Schwebungen), Spitzen über dem gleitenden Median plus einer
    /// Schwelle aus der Empfindlichkeit; danach wird jede Stelle im Signal auf den Beginn des Anstiegs gelegt.
    /// </summary>
    public static IReadOnlyList<int> DetectTransients(float[] mono, double sampleRate, double sensitivity = 0.5)
    {
        ArgumentNullException.ThrowIfNull(mono);
        double[] curve = SpectralFlux(mono, sampleRate, out int hop, out int size);
        int frames = curve.Length;
        if (frames < 4)
        {
            return [];
        }

        // Schwelle: Median der Umgebung plus ein Vielfaches des mittleren Flusses (Empfindlichkeit 1 = 0,4, 0 = 2,4).
        double mean = curve.Average();
        double factor = 2.4 - (2.0 * Math.Clamp(sensitivity, 0.0, 1.0));
        int medianHalf = Math.Max(3, (int)(MedianSeconds * sampleRate / hop / 2));
        int spacing = Math.Max(1, (int)(MinimumSpacingSeconds * sampleRate / hop));
        int neighborhood = Math.Max(1, (int)(0.008 * sampleRate / hop));
        double[] window = new double[(2 * medianHalf) + 1];
        List<(int Frame, double Height)> peaks = [];
        for (int frame = 1; frame < frames - 1; frame++)
        {
            double value = curve[frame];
            if (value <= 0.0)
            {
                continue;
            }

            bool isMaximum = true;
            for (int other = Math.Max(0, frame - neighborhood); other <= Math.Min(frames - 1, frame + neighborhood) && isMaximum; other++)
            {
                isMaximum = other == frame || curve[other] < value || (curve[other] == value && other > frame);
            }

            if (!isMaximum)
            {
                continue;
            }

            int count = 0;
            for (int other = Math.Max(0, frame - medianHalf); other <= Math.Min(frames - 1, frame + medianHalf); other++)
            {
                window[count++] = curve[other];
            }

            Array.Sort(window, 0, count);
            if (value < window[count / 2] + (factor * mean))
            {
                continue;
            }

            // Nahe Spitzen (Clap-Stöße, Flams unter 35 ms): die höhere bleibt.
            if (peaks.Count > 0 && frame - peaks[^1].Frame < spacing)
            {
                if (value > peaks[^1].Height)
                {
                    peaks[^1] = (frame, value);
                }

                continue;
            }

            peaks.Add((frame, value));
        }

        // Genaue Stelle: im Bereich des Fensters der Beginn des Anstiegs der Hüllkurve (Höhen betont).
        float[] envelope = TransientEnvelope(mono, sampleRate);
        List<int> onsets = [];
        int previous = -1;
        int minimumSpacing = (int)(MinimumSpacingSeconds * sampleRate);
        foreach ((int frame, _) in peaks)
        {
            int center = (frame * hop) - (size / 2);
            int onset = RefineOnset(envelope, center, sampleRate, Math.Max(0, previous + 1));
            if (previous < 0 || onset - previous >= minimumSpacing)
            {
                onsets.Add(onset);
                previous = onset;
            }
        }

        return onsets;
    }

    // Anstiegskurve (Spektralfluss) im Abstand von 2,7 ms: Anstieg der logarithmischen Beträge je Frequenz gegenüber
    // dem lauteren der beiden vorigen Fenster, mit Maximum über Nachbarfrequenzen gegen Schwebungen. Unter 400 Hz
    // mit langem Fenster (43 ms, feine Frequenzauflösung: ein Tom hebt sich vom Bassdrum-Nachklang ab), darüber mit
    // kurzem (21 ms). Fenster „frame“ endet bei frame · hop.
    internal static double[] SpectralFlux(float[] mono, double sampleRate, out int hop, out int fftSize)
    {
        int shortSize = sampleRate > 64_000 ? 2_048 : 1_024;
        hop = Math.Max(16, (int)Math.Round(0.00267 * sampleRate));
        fftSize = shortSize;
        int frames = mono.Length < hop ? 0 : 1 + (mono.Length / hop);
        if (frames == 0)
        {
            return [];
        }

        double[] curve = new double[frames];
        AddFlux(curve, mono, sampleRate, hop, shortSize * 2, 30.0, 400.0);
        AddFlux(curve, mono, sampleRate, hop, shortSize, 400.0, 20_000.0);
        return curve;
    }

    private static void AddFlux(double[] curve, float[] mono, double sampleRate, int hop, int size, double lowestHz, double highestHz)
    {
        Effects.ComplexFft fft = new(size);
        float[] hann = [.. Enumerable.Range(0, size).Select(index => (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / size))))];
        float[] real = new float[size];
        float[] imaginary = new float[size];
        int bins = size / 2;
        int lowestBin = Math.Max(1, (int)(lowestHz * size / sampleRate));
        int highestBin = Math.Min(bins - 1, (int)(highestHz * size / sampleRate));
        double[][] history = [new double[bins], new double[bins], new double[bins]];
        double scale = 4.0 / size;
        for (int frame = 0; frame < curve.Length; frame++)
        {
            // Das lange Fenster endet an derselben Stelle wie das kurze (gleiche Zeit für neue Klänge).
            int offset = (frame * hop) - size;
            for (int index = 0; index < size; index++)
            {
                int position = offset + index;
                real[index] = (uint)position < (uint)mono.Length ? mono[position] * hann[index] : 0f;
                imaginary[index] = 0f;
            }

            fft.Transform(real, imaginary, inverse: false);
            double[] current = history[frame % 3];
            for (int bin = Math.Max(0, lowestBin - 1); bin <= Math.Min(bins - 1, highestBin + 1); bin++)
            {
                double magnitude = Math.Sqrt((real[bin] * (double)real[bin]) + (imaginary[bin] * (double)imaginary[bin])) * scale;
                current[bin] = Math.Log(1.0 + (1_000.0 * magnitude));
            }

            if (frame < 2)
            {
                continue;
            }

            double[] previous = history[(frame - 1) % 3];
            double[] earlier = history[(frame - 2) % 3];
            double flux = 0.0;
            for (int bin = lowestBin; bin < highestBin; bin++)
            {
                double before = Math.Max(
                    Math.Max(previous[bin], Math.Max(previous[bin - 1], previous[bin + 1])),
                    Math.Max(earlier[bin], Math.Max(earlier[bin - 1], earlier[bin + 1])));
                double rise = current[bin] - before;
                if (rise > 0.0)
                {
                    flux += rise;
                }
            }

            // Je Hertz gleich gewichtet: das lange Fenster hat doppelt so viele Frequenzen.
            curve[frame] += flux * 1_024.0 / size;
        }
    }

    // Hüllkurve für die genaue Stelle: Betrag der ersten Differenz (betont Anschläge, blendet den tiefen Nachklang
    // einer Bassdrum fast aus), als Spitzenwert der letzten 8 ms – ohne die Welligkeit tiefer Töne, steigt aber genau
    // beim Anschlag.
    private static float[] TransientEnvelope(float[] mono, double sampleRate)
    {
        int length = mono.Length;
        float[] difference = new float[length];
        for (int index = 1; index < length; index++)
        {
            difference[index] = Math.Abs(mono[index] - mono[index - 1]);
        }

        // Gleitendes Maximum mit monotoner Warteschlange (linear in der Länge).
        int hold = Math.Max(1, (int)(0.008 * sampleRate));
        float[] envelope = new float[length];
        int[] queue = new int[length];
        int head = 0;
        int tail = 0;
        for (int index = 0; index < length; index++)
        {
            while (tail > head && difference[queue[tail - 1]] <= difference[index])
            {
                tail--;
            }

            queue[tail++] = index;
            if (queue[head] <= index - hold)
            {
                head++;
            }

            envelope[index] = difference[queue[head]];
        }

        return envelope;
    }

    // Sucht im Bereich um die Fenstermitte den Beginn des Anstiegs: die Stelle, an der die Hüllkurve den Pegel davor
    // deutlich verlässt und mindestens ein Viertel des Spitzenwerts erreicht.
    private static int RefineOnset(float[] envelope, int center, double sampleRate, int earliest)
    {
        // Mit logarithmischen Beträgen steigt der Fluss schon, wenn ein Schlag ins Fenster hineinragt: der Schlag liegt
        // meist in der hinteren Hälfte des Fensters.
        int from = Math.Max(earliest, center - (int)(0.008 * sampleRate));
        int to = Math.Min(envelope.Length - 1, center + (int)(0.014 * sampleRate));
        if (to <= from)
        {
            return Math.Clamp(center, 0, envelope.Length - 1);
        }

        // Stärkster Anstieg über 1 ms im Bereich (Verhältnis mit Boden: Schwankungen leiser Stellen zählen nicht).
        int rise = Math.Max(1, (int)(0.001 * sampleRate));
        float peak = 0f;
        for (int index = from; index <= to; index++)
        {
            peak = Math.Max(peak, envelope[index]);
        }

        double floorLevel = (0.1 * peak) + 1e-6;
        int steepest = from;
        double steepestRatio = 0.0;
        for (int index = from + rise; index <= to; index++)
        {
            double ratio = (envelope[index] + floorLevel) / (envelope[index - rise] + floorLevel);
            if (ratio > steepestRatio)
            {
                steepestRatio = ratio;
                steepest = index;
            }
        }

        // Von dort zurück zum Beginn: solange die Hüllkurve weiter fällt und über dem Pegel davor liegt.
        int start = Math.Max(from, steepest - rise);
        double floor = envelope[start] * 1.5;
        while (start > from && envelope[start - 1] < envelope[start] && envelope[start] > floor * 0.5)
        {
            start--;
        }

        return start;
    }

    /// <summary>
    /// Schlägt die lautesten, klarsten Ausschnitte vor (wie „Find Samples“): Stücke zwischen den Schlägen, bewertet
    /// nach Spitzenpegel, Anschlagschärfe und Stille davor; höchstens <paramref name="count"/>, ohne Überlappung.
    /// </summary>
    public static IReadOnlyList<PadsRegion> SuggestRegions(float[] mono, double sampleRate, int count = 8, double maximumSeconds = 2.0)
    {
        ArgumentNullException.ThrowIfNull(mono);
        IReadOnlyList<int> onsets = DetectTransients(mono, sampleRate, 0.4);
        int maximumLength = (int)(maximumSeconds * sampleRate);
        int attack = (int)(0.010 * sampleRate);
        int before = (int)(0.020 * sampleRate);
        List<PadsRegion> regions = [];
        for (int index = 0; index < onsets.Count; index++)
        {
            int start = onsets[index];
            int end = Math.Min(index + 1 < onsets.Count ? onsets[index + 1] : mono.Length, start + maximumLength);

            // Ende: wo der Klang 50 dB unter seine Spitze gefallen ist.
            double peakDb = PeakDecibels(mono, start, Math.Min(end, start + attack * 5));
            int tail = end;
            int step = Math.Max(1, attack / 2);
            for (int position = start + attack; position + step < end; position += step)
            {
                if (PeakDecibels(mono, position, position + step) < peakDb - 50.0)
                {
                    tail = position + step;
                    break;
                }
            }

            if (tail - start < (int)(0.03 * sampleRate))
            {
                continue;
            }

            double attackDb = RmsDecibels(mono, start, Math.Min(tail, start + attack));
            double beforeDb = start >= before ? RmsDecibels(mono, start - before, start) : -120.0;
            double cleanliness = Math.Clamp(attackDb - beforeDb, 0.0, 40.0);
            double score = peakDb + (0.5 * cleanliness) + (tail == end && end < mono.Length ? -10.0 : 0.0);
            regions.Add(new PadsRegion(start, tail, score));
        }

        return [.. regions.OrderByDescending(region => region.Score).Take(Math.Max(0, count))];
    }

    /// <summary>Mono-Summe eines Stereo-Signals (rechts null: links).</summary>
    public static float[] MonoSum(float[] left, float[]? right)
    {
        ArgumentNullException.ThrowIfNull(left);
        if (right is null)
        {
            return left;
        }

        float[] mono = new float[left.Length];
        for (int index = 0; index < mono.Length; index++)
        {
            mono[index] = 0.5f * (left[index] + right[index]);
        }

        return mono;
    }

    private static double PeakDecibels(float[] signal, int start, int end)
    {
        float peak = 0f;
        for (int index = Math.Max(0, start); index < Math.Min(signal.Length, end); index++)
        {
            peak = Math.Max(peak, Math.Abs(signal[index]));
        }

        return 20.0 * Math.Log10(Math.Max(peak, 1e-6f));
    }

    private static double RmsDecibels(float[] signal, int start, int end)
    {
        double sum = 0.0;
        int count = 0;
        for (int index = Math.Max(0, start); index < Math.Min(signal.Length, end); index++)
        {
            sum += signal[index] * signal[index];
            count++;
        }

        return count == 0 ? -120.0 : 10.0 * Math.Log10(Math.Max(sum / count, 1e-12));
    }
}
