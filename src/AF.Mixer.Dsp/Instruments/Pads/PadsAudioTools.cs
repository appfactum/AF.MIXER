namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Aufräumen von Aufnahmen und Samples (Stille abschneiden, Normalisieren, Ein- und Ausblenden) und Resampling:
/// Pads des Kits werden gemeinsam angeschlagen und als neuer Klang gerechnet. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PadsAudioTools
{
    /// <summary>
    /// Schneidet Stille am Anfang und Ende ab (unter <paramref name="thresholdDecibels"/> dBFS): vorn bis 2 ms vor dem
    /// ersten lauten Sample (im Nulldurchgang), hinten bis zum Ausklingen unter die Schwelle.
    /// </summary>
    public static PadSample TrimSilence(PadSample sample, double thresholdDecibels = -60.0)
    {
        ArgumentNullException.ThrowIfNull(sample);
        float threshold = (float)Math.Pow(10.0, thresholdDecibels / 20.0);
        int length = sample.Length;
        int first = 0;
        while (first < length && Level(sample, first) < threshold)
        {
            first++;
        }

        if (first >= length)
        {
            return sample with { Left = [0f], Right = sample.IsStereo ? [0f] : null };
        }

        int last = length - 1;
        while (last > first && Level(sample, last) < threshold)
        {
            last--;
        }

        int start = Math.Max(0, first - (int)(0.002 * sample.SampleRate));
        if (start > 0 && PadSamples.NearestZeroCrossing(sample.Left, start, PadSamples.SnapWindow(sample.SampleRate)) is >= 0 and var crossing && crossing <= first)
        {
            start = crossing;
        }

        int end = Math.Min(length, last + 1 + (int)(0.005 * sample.SampleRate));
        return Fade(Slice(sample, start, end), 0.0, end < length ? 3.0 : 0.0);
    }

    /// <summary>Bringt die Spitze auf <paramref name="peakDecibels"/> dBFS.</summary>
    public static PadSample Normalize(PadSample sample, double peakDecibels = -1.0)
    {
        ArgumentNullException.ThrowIfNull(sample);
        float peak = 0f;
        for (int index = 0; index < sample.Length; index++)
        {
            peak = Math.Max(peak, Level(sample, index));
        }

        if (peak <= 0f)
        {
            return sample;
        }

        float gain = (float)(Math.Pow(10.0, peakDecibels / 20.0) / peak);
        return sample with
        {
            Left = [.. sample.Left.Select(value => value * gain)],
            Right = sample.Right is null ? null : [.. sample.Right.Select(value => value * gain)],
        };
    }

    /// <summary>Blendet ein und aus (Längen in ms, linear mit gleichmäßigem Verlauf).</summary>
    public static PadSample Fade(PadSample sample, double fadeInMilliseconds, double fadeOutMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(sample);
        float[] left = (float[])sample.Left.Clone();
        float[]? right = (float[]?)sample.Right?.Clone();
        int length = left.Length;
        int fadeIn = Math.Min(length, (int)(Math.Max(0.0, fadeInMilliseconds) * 0.001 * sample.SampleRate));
        int fadeOut = Math.Min(length, (int)(Math.Max(0.0, fadeOutMilliseconds) * 0.001 * sample.SampleRate));
        for (int index = 0; index < fadeIn; index++)
        {
            float gain = index / (float)fadeIn;
            left[index] *= gain;
            if (right is not null)
            {
                right[index] *= gain;
            }
        }

        for (int index = 0; index < fadeOut; index++)
        {
            float gain = index / (float)fadeOut;
            left[length - 1 - index] *= gain;
            if (right is not null)
            {
                right[length - 1 - index] *= gain;
            }
        }

        return sample with { Left = left, Right = right };
    }

    /// <summary>Ausschnitt eines Klangs (Samples, Ende exklusiv).</summary>
    public static PadSample Slice(PadSample sample, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(sample);
        start = Math.Clamp(start, 0, Math.Max(0, sample.Length - 1));
        end = Math.Clamp(end, start + 1, sample.Length);
        return sample with { Left = sample.Left[start..end], Right = sample.Right?[start..end] };
    }

    /// <summary>
    /// Resampling: schlägt die Pads (Nummern 0 … 63) mit dem Anschlag gemeinsam an und rechnet das Kit samt seiner
    /// Bearbeitung, bis alles verklungen ist (höchstens <paramref name="maximumSeconds"/>). Das Ergebnis ist ein neuer
    /// Klang mit Spitze −1 dBFS.
    /// </summary>
    public static PadSample Resample(PadsParameters kit, IEnumerable<int> pads, float velocity = 1.0f, int sampleRate = 48_000, double maximumSeconds = 10.0, string name = "Resample")
    {
        ArgumentNullException.ThrowIfNull(kit);
        ArgumentNullException.ThrowIfNull(pads);
        PadsInstrument instrument = new(kit.Clone());
        instrument.Prepare(sampleRate, 512);
        foreach (int pad in pads.Where(pad => (uint)pad < PadsParameters.PadCount).Distinct())
        {
            instrument.TriggerPad(pad, velocity);
        }

        int maximum = (int)(maximumSeconds * sampleRate);
        List<float> left = new(sampleRate);
        List<float> right = new(sampleRate);
        float[] blockLeft = new float[512];
        float[] blockRight = new float[512];
        int quietBlocks = 0;
        while (left.Count < maximum && quietBlocks < 4)
        {
            instrument.Render(blockLeft, blockRight);
            left.AddRange(blockLeft);
            right.AddRange(blockRight);
            float blockPeak = 0f;
            for (int index = 0; index < blockLeft.Length; index++)
            {
                blockPeak = Math.Max(blockPeak, Math.Max(Math.Abs(blockLeft[index]), Math.Abs(blockRight[index])));
            }

            quietBlocks = blockPeak < 1e-5f && instrument.ActiveVoiceCount == 0 ? quietBlocks + 1 : 0;
        }

        PadSample rendered = new(name, [.. left], [.. right], sampleRate);
        return Normalize(TrimSilence(rendered, -80.0), -1.0);
    }

    private static float Level(PadSample sample, int index)
        => sample.Right is null ? Math.Abs(sample.Left[index]) : Math.Max(Math.Abs(sample.Left[index]), Math.Abs(sample.Right[index]));
}
