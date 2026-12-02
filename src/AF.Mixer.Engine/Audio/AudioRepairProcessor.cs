using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Reparaturen an einer Aufnahme für den Audio-Editor: einen Bereich im Spektrum abschwächen, Knackser entfernen,
/// Übersteuerung (abgeschnittene Spitzen) wiederherstellen, Rauschen mindern. Jede Reparatur gilt für einen Abschnitt
/// der Datei; die Quelle bleibt unverändert, das Ergebnis ist eine neue Fassung gleicher Länge.
/// </summary>
public static class AudioRepairProcessor
{
    private const int FrameSize = 2048;
    private const int HopSize = FrameSize / 4;

    /// <summary>Wendet die Reparaturen der Reihe nach an.</summary>
    /// <param name="source">Quelle.</param>
    /// <param name="repairs">Reparaturen (Zeiten in Sekunden ab Anfang der Quelle).</param>
    public static AudioSource Apply(AudioSource source, IReadOnlyList<AudioRepair> repairs)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(repairs);
        if (repairs.Count == 0 || source.FrameCount < 16)
        {
            return source;
        }

        float[] left = (float[])source.Left.Clone();
        float[] right = (float[])source.Right.Clone();
        double rate = source.SampleRate;
        foreach (AudioRepair repair in repairs)
        {
            int from = Math.Clamp((int)Math.Round(repair.StartSeconds * rate), 0, left.Length);
            int to = Math.Clamp((int)Math.Round(repair.EndSeconds * rate), 0, left.Length);
            if (to - from < 8 && repair.Stroke.Count == 0)
            {
                continue;
            }

            switch (repair.Kind)
            {
                case AudioRepairKind.Attenuate when repair.Stroke.Count > 0:
                    AttenuateStroke(left, rate, repair);
                    AttenuateStroke(right, rate, repair);
                    break;
                case AudioRepairKind.Attenuate:
                    Attenuate(left, from, to, rate, repair.LowHertz, repair.HighHertz, repair.Amount);
                    Attenuate(right, from, to, rate, repair.LowHertz, repair.HighHertz, repair.Amount);
                    break;
                case AudioRepairKind.Declick:
                    Declick(left, from, to, rate, repair.Amount);
                    Declick(right, from, to, rate, repair.Amount);
                    break;
                case AudioRepairKind.Declip:
                    Declip(left, from, to);
                    Declip(right, from, to);
                    break;
                case AudioRepairKind.Denoise:
                    float[] profile = NoiseProfile(left, right);
                    Denoise(left, from, to, profile, repair.Amount);
                    Denoise(right, from, to, profile, repair.Amount);
                    break;
            }
        }

        return new AudioSource(left, right, source.SampleRate);
    }

    // Zerlegt den Bereich in überlappende Fenster, lässt jedes Spektrum bearbeiten und setzt wieder zusammen.
    // modify(real, imaginary, frameCenter): frameCenter = Probe in der Mitte des Fensters.
    private static void ProcessSpectral(float[] data, int from, int to, Action<float[], float[], int> modify)
    {
        int first = Math.Max(0, from - FrameSize);
        int last = Math.Min(data.Length, to + FrameSize);
        int length = last - first;
        if (length < FrameSize)
        {
            return;
        }

        float[] window = new float[FrameSize];
        for (int index = 0; index < FrameSize; index++)
        {
            window[index] = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / FrameSize)));
        }

        ComplexFft fft = new(FrameSize);
        float[] real = new float[FrameSize];
        float[] imaginary = new float[FrameSize];
        float[] output = new float[length];
        float[] weight = new float[length];
        for (int start = 0; start + FrameSize <= length; start += HopSize)
        {
            for (int index = 0; index < FrameSize; index++)
            {
                real[index] = data[first + start + index] * window[index];
                imaginary[index] = 0f;
            }

            fft.Transform(real, imaginary, inverse: false);
            modify(real, imaginary, first + start + (FrameSize / 2));
            fft.Transform(real, imaginary, inverse: true);
            for (int index = 0; index < FrameSize; index++)
            {
                output[start + index] += real[index] / FrameSize * window[index];
                weight[start + index] += window[index] * window[index];
            }
        }

        // Nur dort übernehmen, wo die Fenster vollständig überlappen (am Rand des Ausschnitts bleibt das Original).
        for (int index = FrameSize / 2; index < length - (FrameSize / 2); index++)
        {
            if (weight[index] > 0.5f)
            {
                data[first + index] = output[index] / weight[index];
            }
        }
    }

    private static void Attenuate(float[] data, int from, int to, double rate, double lowHertz, double highHertz, double decibels)
    {
        double binHertz = rate / FrameSize;
        double high = highHertz <= 0.0 ? rate / 2.0 : highHertz;
        int lowBin = Math.Max(0, (int)Math.Floor(Math.Max(0.0, lowHertz) / binHertz));
        int highBin = Math.Min(FrameSize / 2, (int)Math.Ceiling(high / binHertz));
        float gain = (float)Math.Pow(10.0, Math.Min(0.0, decibels) / 20.0);
        ProcessSpectral(data, from, to, (real, imaginary, center) =>
        {
            if (center < from || center > to)
            {
                return;
            }

            for (int bin = lowBin; bin <= highBin; bin++)
            {
                // Zwei Bänder weiche Kante nach oben und unten.
                int distance = Math.Min(bin - lowBin, highBin - bin);
                float edge = lowBin == 0 && bin - lowBin < 2 ? 1f : highBin == FrameSize / 2 && highBin - bin < 2 ? 1f : Math.Min(1f, (distance + 1) / 3f);
                float factor = 1f + ((gain - 1f) * edge);
                real[bin] *= factor;
                imaginary[bin] *= factor;
                if (bin > 0 && bin < FrameSize / 2)
                {
                    real[FrameSize - bin] *= factor;
                    imaginary[FrameSize - bin] *= factor;
                }
            }
        });
    }

    // Pinsel: schwächt entlang einer gemalten Spur ab. Jeder Punkt der Spur wirkt in einem kleinen Feld aus Zeit
    // (± BrushSeconds) und Tonhöhe (± BrushOctaves) mit weichem Rand; die Felder benachbarter Punkte überlappen.
    private static void AttenuateStroke(float[] data, double rate, AudioRepair repair)
    {
        double timeRadius = Math.Clamp(repair.BrushSeconds, 0.005, 2.0);
        double octaves = Math.Clamp(repair.BrushOctaves, 0.02, 4.0);
        // Die Spur verdichten, damit zwischen zwei Punkten keine Lücke bleibt.
        List<(double Seconds, double Hertz)> points = [];
        for (int index = 0; index < repair.Stroke.Count; index++)
        {
            AudioBrushPoint point = repair.Stroke[index];
            if (index > 0)
            {
                AudioBrushPoint previous = repair.Stroke[index - 1];
                double logStep = Math.Abs(Math.Log2(Math.Max(1.0, point.Hertz) / Math.Max(1.0, previous.Hertz)));
                int steps = (int)Math.Min(200, Math.Ceiling(Math.Max(Math.Abs(point.Seconds - previous.Seconds) / (timeRadius * 0.5), logStep / (octaves * 0.5))));
                for (int step = 1; step < steps; step++)
                {
                    double fraction = step / (double)steps;
                    points.Add((previous.Seconds + ((point.Seconds - previous.Seconds) * fraction), previous.Hertz * Math.Pow(point.Hertz / Math.Max(1.0, previous.Hertz), fraction)));
                }
            }

            points.Add((point.Seconds, point.Hertz));
        }

        if (points.Count == 0)
        {
            return;
        }

        int from = Math.Clamp((int)((points.Min(point => point.Seconds) - timeRadius) * rate), 0, data.Length);
        int to = Math.Clamp((int)((points.Max(point => point.Seconds) + timeRadius) * rate), 0, data.Length);
        if (to - from < 8)
        {
            return;
        }

        double binHertz = rate / FrameSize;
        float gain = (float)Math.Pow(10.0, Math.Min(0.0, repair.Amount) / 20.0);
        double bandFactor = Math.Pow(2.0, octaves);
        float[] mask = new float[(FrameSize / 2) + 1];
        ProcessSpectral(data, from, to, (real, imaginary, center) =>
        {
            double time = center / rate;
            bool isTouched = false;
            foreach ((double seconds, double hertz) in points)
            {
                double distance = Math.Abs(seconds - time) / timeRadius;
                if (distance >= 1.0 || hertz <= 0.0)
                {
                    continue;
                }

                // In der Zeit: innen voll, im äußeren Drittel weich auslaufend.
                float timeWeight = distance <= 0.66 ? 1f : (float)((1.0 - distance) / 0.34);
                int lowBin = Math.Clamp((int)Math.Floor(hertz / bandFactor / binHertz), 0, mask.Length - 1);
                int highBin = Math.Clamp((int)Math.Ceiling(hertz * bandFactor / binHertz), 0, mask.Length - 1);
                int edge = Math.Max(1, (highBin - lowBin) / 5);
                for (int bin = lowBin; bin <= highBin; bin++)
                {
                    float weight = timeWeight * Math.Min(1f, (Math.Min(bin - lowBin, highBin - bin) + 1) / (float)edge);
                    if (weight > mask[bin])
                    {
                        mask[bin] = weight;
                    }
                }

                isTouched = true;
            }

            if (!isTouched)
            {
                return;
            }

            for (int bin = 0; bin < mask.Length; bin++)
            {
                if (mask[bin] <= 0f)
                {
                    continue;
                }

                float factor = 1f + ((gain - 1f) * mask[bin]);
                mask[bin] = 0f;
                real[bin] *= factor;
                imaginary[bin] *= factor;
                if (bin > 0 && bin < FrameSize / 2)
                {
                    real[FrameSize - bin] *= factor;
                    imaginary[FrameSize - bin] *= factor;
                }
            }
        });
    }

    // Rauschprofil: je Frequenzband der Pegel der leisesten Stellen der ganzen Aufnahme (10. Perzentil).
    private static float[] NoiseProfile(float[] left, float[] right)
    {
        int bins = (FrameSize / 2) + 1;
        int frames = Math.Max(1, (left.Length - FrameSize) / FrameSize);
        int step = Math.Max(1, frames / 600);
        ComplexFft fft = new(FrameSize);
        float[] real = new float[FrameSize];
        float[] imaginary = new float[FrameSize];
        List<float[]> magnitudes = [];
        for (int frame = 0; frame < frames; frame += step)
        {
            int start = frame * FrameSize;
            if (start + FrameSize > left.Length)
            {
                break;
            }

            for (int index = 0; index < FrameSize; index++)
            {
                float window = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / FrameSize)));
                real[index] = (left[start + index] + right[start + index]) * 0.5f * window;
                imaginary[index] = 0f;
            }

            fft.Transform(real, imaginary, inverse: false);
            float[] row = new float[bins];
            for (int bin = 0; bin < bins; bin++)
            {
                row[bin] = MathF.Sqrt((real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
            }

            magnitudes.Add(row);
        }

        float[] profile = new float[bins];
        if (magnitudes.Count == 0)
        {
            return profile;
        }

        float[] column = new float[magnitudes.Count];
        for (int bin = 0; bin < bins; bin++)
        {
            for (int frame = 0; frame < column.Length; frame++)
            {
                column[frame] = magnitudes[frame][bin];
            }

            Array.Sort(column);
            profile[bin] = column[column.Length / 10];
        }

        // Über benachbarte Bänder glätten, damit einzelne Ausreißer das Profil nicht zerklüften.
        float[] smooth = new float[bins];
        for (int bin = 0; bin < bins; bin++)
        {
            float sum = 0f;
            int count = 0;
            for (int near = Math.Max(0, bin - 2); near <= Math.Min(bins - 1, bin + 2); near++)
            {
                sum += profile[near];
                count++;
            }

            smooth[bin] = sum / count;
        }

        return smooth;
    }

    private static void Denoise(float[] data, int from, int to, float[] profile, double strength)
    {
        float amount = (float)Math.Clamp(strength, 0.0, 1.0);
        float over = 1.5f + (2.5f * amount);
        float floor = (float)Math.Pow(10.0, -(6.0 + (18.0 * amount)) / 20.0);
        float[] previous = new float[profile.Length];
        Array.Fill(previous, 1f);
        ProcessSpectral(data, from, to, (real, imaginary, center) =>
        {
            if (center < from || center > to)
            {
                Array.Fill(previous, 1f);
                return;
            }

            for (int bin = 0; bin < profile.Length; bin++)
            {
                float magnitude = MathF.Sqrt((real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
                float gain = magnitude <= 1e-12f ? floor : Math.Max(floor, 1f - (over * profile[bin] / magnitude));
                // Nicht schlagartig schließen: höchstens auf 60 % des vorigen Fensters fallen (weniger „Zwitschern“).
                gain = Math.Max(gain, previous[bin] * 0.6f);
                previous[bin] = gain;
                real[bin] *= gain;
                imaginary[bin] *= gain;
                if (bin > 0 && bin < FrameSize / 2)
                {
                    real[FrameSize - bin] *= gain;
                    imaginary[FrameSize - bin] *= gain;
                }
            }
        });
    }

    // Knackser: einzelne Proben, die weit aus dem Verlauf springen. Gemessen an der zweiten Differenz im Vergleich
    // zu ihrer Umgebung; kurze Stellen (bis 2 ms) werden aus den Nachbarn weich überbrückt.
    private static void Declick(float[] data, int from, int to, double rate, double strength)
    {
        double threshold = 14.0 - (9.0 * Math.Clamp(strength, 0.0, 1.0));
        int maximumLength = Math.Max(4, (int)(0.002 * rate));
        const int Block = 1024;
        int start = Math.Max(2, from);
        int end = Math.Min(data.Length - 2, to);
        bool[] flagged = new bool[Math.Max(0, end - start)];
        for (int blockStart = start; blockStart < end; blockStart += Block)
        {
            int blockEnd = Math.Min(end, blockStart + Block);
            double sum = 0.0;
            for (int index = blockStart; index < blockEnd; index++)
            {
                sum += Math.Abs(data[index] - (2f * data[index - 1]) + data[index - 2]);
            }

            double average = sum / Math.Max(1, blockEnd - blockStart);
            if (average < 1e-7)
            {
                continue;
            }

            for (int index = blockStart; index < blockEnd; index++)
            {
                if (Math.Abs(data[index] - (2f * data[index - 1]) + data[index - 2]) > threshold * average)
                {
                    flagged[index - start] = true;
                }
            }
        }

        int position = 0;
        while (position < flagged.Length)
        {
            if (!flagged[position])
            {
                position++;
                continue;
            }

            // Zusammenhängende Stelle (Lücken bis 6 Proben gehören dazu), mit zwei Proben Rand.
            int last = position;
            for (int probe = position + 1; probe < flagged.Length && probe - last <= 6; probe++)
            {
                if (flagged[probe])
                {
                    last = probe;
                }
            }

            int firstSample = Math.Max(2, start + position - 3);
            int lastSample = Math.Min(data.Length - 3, start + last + 2);
            if (lastSample - firstSample + 1 <= maximumLength)
            {
                Bridge(data, firstSample, lastSample);
            }

            position = last + 1;
        }
    }

    // Übersteuerung: Folgen von Proben am Anschlag (flache Kuppen). Die Kuppe wird aus der Steigung davor und danach
    // als Bogen wiederhergestellt – das Ergebnis kann über den alten Höchstwert hinausgehen.
    private static void Declip(float[] data, int from, int to)
    {
        float peak = 0f;
        for (int index = from; index < to; index++)
        {
            peak = Math.Max(peak, Math.Abs(data[index]));
        }

        if (peak < 0.05f)
        {
            return;
        }

        float limit = peak * 0.995f;
        int position = Math.Max(2, from);
        int end = Math.Min(data.Length - 3, to);
        while (position < end)
        {
            if (Math.Abs(data[position]) < limit)
            {
                position++;
                continue;
            }

            int last = position;
            while (last + 1 < end && Math.Abs(data[last + 1]) >= limit && Math.Sign(data[last + 1]) == Math.Sign(data[position]))
            {
                last++;
            }

            // Abgeschnitten ist die Kuppe nur, wenn das Signal mit Schwung in sie hineinläuft oder aus ihr herauskommt –
            // eine natürliche Kuppe ist an ihren Rändern genauso flach wie in der Mitte.
            float edgeStep = Math.Max(Math.Abs(data[position] - data[position - 1]), Math.Abs(data[last + 1] - data[last]));
            if (last - position + 1 >= 3 && edgeStep > peak * 0.008f)
            {
                Bridge(data, position, last);
            }

            position = last + 1;
        }
    }

    // Ersetzt data[first..last] durch einen Bogen (kubisch), der an beiden Seiten in Höhe und Steigung anschließt.
    private static void Bridge(float[] data, int first, int last)
    {
        int before = first - 1;
        int after = last + 1;
        if (before < 1 || after > data.Length - 2)
        {
            return;
        }

        double span = after - before;
        double startValue = data[before];
        double endValue = data[after];
        double startSlope = (data[before] - data[before - 1]) * span;
        double endSlope = (data[after + 1] - data[after]) * span;
        for (int index = first; index <= last; index++)
        {
            double t = (index - before) / span;
            double t2 = t * t;
            double t3 = t2 * t;
            data[index] = (float)((((2.0 * t3) - (3.0 * t2) + 1.0) * startValue)
                                  + ((t3 - (2.0 * t2) + t) * startSlope)
                                  + (((-2.0 * t3) + (3.0 * t2)) * endValue)
                                  + ((t3 - t2) * endSlope));
        }
    }
}
