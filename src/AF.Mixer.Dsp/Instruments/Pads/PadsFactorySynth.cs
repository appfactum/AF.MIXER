namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Bausteine der Werks-One-Shots von AF Pads: Sinus mit Tonhöhen-Hüllkurve, Rauschen, Filter (Zustandsvariablen-Filter
/// mit Frequenzfahrt), Metall (sechs Rechtecke wie bei Analog-Hi-Hats), Moden (gedämpfte Teiltöne wie bei Fellen,
/// Holz und Glocken), Klatschen, Sättigung, Bitreduktion, ein kleiner Raum und das Fertigmachen (Gleichanteil weg,
/// Stille am Ende weg, kurzes Ausblenden, Spitze auf 0,8). Alles in Mono bei 48 kHz; gleiche Eingaben ergeben gleiche Klänge.
/// </summary>
internal static class PadsFactorySynth
{
    /// <summary>Abtastrate der Werks-Klänge.</summary>
    public const int SampleRate = 48_000;

    /// <summary>Spitze nach dem Fertigmachen (wie die Synth-Klänge der Drum-Maschine).</summary>
    public const float Peak = 0.8f;

    // Frequenzen der sechs Rechtecke analoger Hi-Hats (bezogen auf 1).
    private static readonly double[] s_metalRatios = [1.0, 1.4826, 1.8004, 2.5459, 2.6303, 3.8968];

    /// <summary>Filterart.</summary>
    public enum Filter
    {
        /// <summary>Tiefpass.</summary>
        LowPass,

        /// <summary>Bandpass.</summary>
        BandPass,

        /// <summary>Hochpass.</summary>
        HighPass,
    }

    /// <summary>Leerer Puffer der angegebenen Länge.</summary>
    public static float[] Buffer(double seconds) => new float[Math.Max(64, (int)(seconds * SampleRate))];

    /// <summary>
    /// Sinus, dessen Frequenz von <paramref name="startHz"/> exponentiell auf <paramref name="endHz"/> fällt (Zeitkonstante
    /// <paramref name="sweepSeconds"/>); Pegel fällt mit der Zeitkonstante <paramref name="decaySeconds"/>.
    /// </summary>
    public static void Sine(float[] buffer, double startHz, double endHz, double sweepSeconds, double decaySeconds, double level,
        double attackSeconds = 0.0005, double delaySeconds = 0.0, double shape = 0.0)
    {
        double phase = 0.0;
        int first = (int)(delaySeconds * SampleRate);
        double sweep = Math.Max(1e-4, sweepSeconds);
        for (int index = first; index < buffer.Length; index++)
        {
            double time = (index - first) / (double)SampleRate;
            double frequency = endHz + ((startHz - endHz) * Math.Exp(-time / sweep));
            phase += frequency / SampleRate;
            phase -= Math.Floor(phase);
            double value = Math.Sin(2.0 * Math.PI * phase);
            if (shape > 0.0)
            {
                // Hin zum Dreieck/Rechteck: mehr Obertöne.
                value = Math.Tanh(value * (1.0 + (shape * 6.0))) / Math.Tanh(1.0 + (shape * 6.0));
            }

            double envelope = Envelope(time, attackSeconds, decaySeconds);
            if (envelope < 1e-6 && time > attackSeconds)
            {
                break;
            }

            buffer[index] += (float)(value * level * envelope);
        }
    }

    /// <summary>Weißes Rauschen mit Hüllkurve (Anstieg, Halten, Abfall), danach optional gefiltert.</summary>
    public static void Noise(float[] buffer, Random random, double decaySeconds, double level, double attackSeconds = 0.0005,
        double holdSeconds = 0.0, Filter? filter = null, double cutoffHz = 1_000.0, double resonance = 0.7, double cutoffEndHz = -1.0,
        double sweepSeconds = 0.1, double delaySeconds = 0.0)
    {
        float[] noise = new float[buffer.Length];
        int first = (int)(delaySeconds * SampleRate);
        for (int index = first; index < noise.Length; index++)
        {
            double time = (index - first) / (double)SampleRate;
            double envelope = Envelope(time, attackSeconds, decaySeconds, holdSeconds);
            noise[index] = (float)(((random.NextDouble() * 2.0) - 1.0) * envelope);
        }

        if (filter is { } mode)
        {
            Svf(noise, mode, cutoffHz, resonance, cutoffEndHz, sweepSeconds);
        }

        Mix(buffer, noise, level);
    }

    /// <summary>
    /// Sechs Rechtecke in unharmonischen Abständen (wie bei Analog-Hi-Hats und -Becken), danach Hochpass und Bandpass;
    /// <paramref name="baseHz"/> um 300 … 600 Hz.
    /// </summary>
    public static void Metal(float[] buffer, double baseHz, double decaySeconds, double level, double highPassHz = 6_000.0,
        double attackSeconds = 0.0005, double holdSeconds = 0.0, double bandHz = 10_000.0)
    {
        float[] metal = new float[buffer.Length];
        double[] phases = new double[s_metalRatios.Length];
        for (int index = 0; index < metal.Length; index++)
        {
            double sum = 0.0;
            for (int partial = 0; partial < phases.Length; partial++)
            {
                phases[partial] += baseHz * s_metalRatios[partial] / SampleRate;
                phases[partial] -= Math.Floor(phases[partial]);
                sum += phases[partial] < 0.5 ? 1.0 : -1.0;
            }

            double time = index / (double)SampleRate;
            double envelope = Envelope(time, attackSeconds, decaySeconds, holdSeconds);
            metal[index] = (float)(sum / phases.Length * envelope);
        }

        Svf(metal, Filter.HighPass, highPassHz, 0.8);
        Svf(metal, Filter.BandPass, bandHz, 0.5);
        Mix(buffer, metal, level * 2.0);
    }

    /// <summary>Gedämpfte Teiltöne (Fell, Holz, Glocke): je Teilton Frequenzverhältnis, Pegel und Abklingzeit.</summary>
    public static void Modes(float[] buffer, double baseHz, IReadOnlyList<(double Ratio, double Level, double Decay)> modes, double level,
        double pitchDrop = 0.0, double dropSeconds = 0.03)
    {
        foreach ((double ratio, double modeLevel, double decay) in modes)
        {
            double frequency = baseHz * ratio;
            if (frequency >= SampleRate * 0.45)
            {
                continue;
            }

            Sine(buffer, frequency * (1.0 + pitchDrop), frequency, dropSeconds, decay, level * modeLevel, 0.0003);
        }
    }

    /// <summary>Klatschen: mehrere kurze Rauschstöße im Abstand von einigen Millisekunden, dann eine Fahne.</summary>
    public static void Clap(float[] buffer, Random random, int bursts, double spacingSeconds, double tailSeconds, double centerHz, double level)
    {
        float[] clap = new float[buffer.Length];
        double position = 0.0;
        for (int burst = 0; burst < bursts; burst++)
        {
            int start = (int)(position * SampleRate);
            double burstLevel = burst == bursts - 1 ? 1.0 : 0.75 + (0.2 * random.NextDouble());
            double decay = burst == bursts - 1 ? tailSeconds : 0.004 + (0.002 * random.NextDouble());
            for (int index = start; index < clap.Length; index++)
            {
                double time = (index - start) / (double)SampleRate;
                double envelope = Envelope(time, 0.0003, decay);
                if (envelope < 1e-4 && time > 0.001)
                {
                    break;
                }

                clap[index] += (float)(((random.NextDouble() * 2.0) - 1.0) * envelope * burstLevel);
            }

            position += spacingSeconds * (0.8 + (0.4 * random.NextDouble()));
        }

        Svf(clap, Filter.BandPass, centerHz, 1.2);
        Svf(clap, Filter.HighPass, centerHz * 0.45, 0.7);
        Mix(buffer, clap, level * 2.0);
    }

    /// <summary>Zustandsvariablen-Filter (stabil), Grenzfrequenz optional exponentiell auf <paramref name="cutoffEndHz"/> fahrend.</summary>
    public static void Svf(float[] buffer, Filter mode, double cutoffHz, double resonance = 0.7, double cutoffEndHz = -1.0, double sweepSeconds = 0.1)
    {
        double low = 0.0;
        double band = 0.0;
        double damping = 1.0 / Math.Clamp(resonance, 0.3, 12.0);
        bool sweeps = cutoffEndHz > 0.0;
        double g = Math.Tan(Math.PI * Math.Clamp(cutoffHz, 10.0, SampleRate * 0.45) / SampleRate);
        for (int index = 0; index < buffer.Length; index++)
        {
            if (sweeps && (index & 15) == 0)
            {
                double time = index / (double)SampleRate;
                double cutoff = cutoffEndHz + ((cutoffHz - cutoffEndHz) * Math.Exp(-time / Math.Max(1e-4, sweepSeconds)));
                g = Math.Tan(Math.PI * Math.Clamp(cutoff, 10.0, SampleRate * 0.45) / SampleRate);
            }

            double high = (buffer[index] - ((damping + g) * band) - low) / (1.0 + (g * (damping + g)));
            double bandNext = band + (g * high);
            double lowNext = low + (g * bandNext);
            band = bandNext + (g * high);
            low = lowNext + (g * bandNext);
            buffer[index] = (float)(mode switch
            {
                Filter.LowPass => lowNext,
                Filter.BandPass => bandNext * damping,
                _ => high,
            });
        }
    }

    /// <summary>Weiche Sättigung (Pegel bleibt ungefähr gleich).</summary>
    public static void Saturate(float[] buffer, double drive)
    {
        if (drive <= 1.0)
        {
            return;
        }

        float peak = PeakOf(buffer);
        if (peak <= 0f)
        {
            return;
        }

        double gain = drive / peak;
        double normalize = peak / Math.Tanh(drive);
        for (int index = 0; index < buffer.Length; index++)
        {
            buffer[index] = (float)(Math.Tanh(buffer[index] * gain) * normalize);
        }
    }

    /// <summary>Bitreduktion und Abtastraten-Reduktion (Lo-Fi).</summary>
    public static void Crush(float[] buffer, int bits, int hold)
    {
        float peak = Math.Max(1e-6f, PeakOf(buffer));
        double steps = Math.Pow(2.0, Math.Clamp(bits, 2, 16) - 1);
        float held = 0f;
        for (int index = 0; index < buffer.Length; index++)
        {
            if (index % Math.Max(1, hold) == 0)
            {
                held = (float)(Math.Round(buffer[index] / peak * steps) / steps * peak);
            }

            buffer[index] = held;
        }
    }

    /// <summary>Kleiner Raum (vier Kammfilter, zwei Allpässe) als Anteil <paramref name="mix"/> dazu.</summary>
    public static float[] Room(float[] buffer, double size, double mix, double tailSeconds = 0.6)
    {
        float[] output = new float[buffer.Length + (int)(tailSeconds * SampleRate)];
        Array.Copy(buffer, output, buffer.Length);
        float[] wet = new float[output.Length];
        int[] combs = [.. ((int[])[1_557, 1_617, 1_491, 1_422]).Select(length => (int)(length * size * SampleRate / 44_100.0))];
        double feedback = 0.72 + (0.12 * Math.Clamp(size, 0.0, 1.5) / 1.5);
        foreach (int length in combs)
        {
            float[] line = new float[Math.Max(1, length)];
            int position = 0;
            double damp = 0.0;
            for (int index = 0; index < output.Length; index++)
            {
                float delayed = line[position];
                damp = (delayed * 0.7) + (damp * 0.3);
                line[position] = (float)((index < buffer.Length ? buffer[index] : 0f) + (damp * feedback));
                wet[index] += delayed * 0.25f;
                position = (position + 1) % line.Length;
            }
        }

        foreach (int length in (int[])[225, 556])
        {
            float[] line = new float[(int)(length * SampleRate / 44_100.0)];
            int position = 0;
            for (int index = 0; index < wet.Length; index++)
            {
                float delayed = line[position];
                float input = wet[index];
                line[position] = input + (delayed * 0.5f);
                wet[index] = delayed - (input * 0.5f);
                position = (position + 1) % line.Length;
            }
        }

        Mix(output, wet, mix);
        return output;
    }

    /// <summary>Kehrt einen Klang um.</summary>
    public static void Reverse(float[] buffer) => Array.Reverse(buffer);

    /// <summary>Addiert eine Quelle mit Pegel.</summary>
    public static void Mix(float[] target, float[] source, double level)
    {
        int length = Math.Min(target.Length, source.Length);
        for (int index = 0; index < length; index++)
        {
            target[index] += (float)(source[index] * level);
        }
    }

    /// <summary>
    /// Fertigmachen: Gleichanteil entfernen, Stille am Ende abschneiden (−66 dB), 3 ms ausblenden, Spitze auf
    /// <see cref="Peak"/>. Ein stummer Klang bleibt stumm.
    /// </summary>
    public static float[] Finish(float[] buffer)
    {
        // Gleichanteil weg (Hochpass 1. Ordnung bei etwa 12 Hz).
        double previousInput = 0.0;
        double previousOutput = 0.0;
        const double coefficient = 0.9984;
        for (int index = 0; index < buffer.Length; index++)
        {
            double output = buffer[index] - previousInput + (coefficient * previousOutput);
            previousInput = buffer[index];
            previousOutput = output;
            buffer[index] = (float)output;
        }

        float peak = PeakOf(buffer);
        if (peak <= 1e-9f)
        {
            return buffer;
        }

        float threshold = peak * 0.0005f;
        int end = buffer.Length;
        while (end > 64 && Math.Abs(buffer[end - 1]) < threshold)
        {
            end--;
        }

        float[] result = buffer.Length == end ? buffer : buffer[..end];
        int fade = Math.Min(result.Length / 4, SampleRate * 3 / 1_000);
        for (int index = 0; index < fade; index++)
        {
            result[result.Length - 1 - index] *= index / (float)fade;
        }

        float scale = Peak / PeakOf(result);
        for (int index = 0; index < result.Length; index++)
        {
            result[index] *= scale;
        }

        return result;
    }

    /// <summary>Höchster Betrag.</summary>
    public static float PeakOf(float[] buffer)
    {
        float peak = 0f;
        foreach (float value in buffer)
        {
            peak = Math.Max(peak, Math.Abs(value));
        }

        return peak;
    }

    /// <summary>Stabiler Startwert für den Zufall aus einem Text (FNV-1a; unabhängig vom Prozess).</summary>
    public static int Seed(string text)
    {
        uint hash = 2_166_136_261;
        foreach (char character in text)
        {
            hash = (hash ^ character) * 16_777_619;
        }

        return (int)(hash & 0x7FFF_FFFF);
    }

    // Lineare Anstiegszeit, Halten, dann exponentieller Abfall mit Zeitkonstante „decay“.
    private static double Envelope(double time, double attack, double decay, double hold = 0.0)
    {
        if (time < 0.0)
        {
            return 0.0;
        }

        if (attack > 0.0 && time < attack)
        {
            return time / attack;
        }

        double after = time - Math.Max(0.0, attack) - Math.Max(0.0, hold);
        return after <= 0.0 ? 1.0 : Math.Exp(-after / Math.Max(1e-4, decay));
    }
}
