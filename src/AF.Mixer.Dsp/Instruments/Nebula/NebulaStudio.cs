using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Eine Resonanz: Frequenz, Breite und Stärke.</summary>
/// <param name="Frequency">Mitte in Hertz.</param>
/// <param name="Bandwidth">Breite in Hertz.</param>
/// <param name="Gain">Stärke.</param>
internal readonly record struct Resonance(double Frequency, double Bandwidth, double Gain);

/// <summary>Ein Teilton eines angeschlagenen Körpers.</summary>
/// <param name="Ratio">Verhältnis zum Grundton.</param>
/// <param name="Level">Stärke.</param>
/// <param name="Seconds">Abklingzeit auf ein Tausendstel.</param>
/// <param name="Beating">Schwebung in Hertz (zwei eng benachbarte Teiltöne).</param>
internal readonly record struct Partial(double Ratio, double Level, double Seconds, double Beating = 0.0);

/// <summary>
/// Tonstudio der Werksaufnahmen: rechnet Klänge aus Obertönen mit festen Resonanzen, angeschlagene Körper, gezupfte Saiten
/// und Geräusche in eine Stereospur mit eigenem Raum. Alles mit festem Startwert, jede Aufnahme entsteht immer gleich.
/// </summary>
internal sealed class NebulaStudio
{
    private const int SampleRate = NebulaFactoryRecordings.SampleRate;
    private const int TableLength = 2_048;
    private const int FrameLength = 480;
    private readonly float[] _left;
    private readonly float[] _right;
    private readonly float[] _roomLeft;
    private readonly float[] _roomRight;
    private uint _random;

    /// <summary>Legt eine leere Aufnahme an.</summary>
    public NebulaStudio(double seconds, uint seed)
    {
        int length = (int)(seconds * SampleRate);
        _left = new float[length];
        _right = new float[length];
        _roomLeft = new float[length];
        _roomRight = new float[length];
        _random = (seed * 2_654_435_761u) | 1u;
    }

    /// <summary>Dauer in Sekunden.</summary>
    public double Seconds => (double)_left.Length / SampleRate;

    /// <summary>Lässt mehrere Mitwirkende gleichzeitig rechnen, jeden mit eigenem Startwert, und mischt sie zusammen.</summary>
    public void Join(int count, Action<int, NebulaStudio> perform)
    {
        uint seed = _random;
        NebulaStudio[] parts = new NebulaStudio[count];
        Parallel.For(0, count, index =>
        {
            NebulaStudio part = new(Seconds, seed + ((uint)index * 977u));
            perform(index, part);
            parts[index] = part;
        });

        foreach (NebulaStudio part in parts)
        {
            add(_left, part._left);
            add(_right, part._right);
            add(_roomLeft, part._roomLeft);
            add(_roomRight, part._roomRight);
        }

        static void add(float[] target, float[] source)
        {
            for (int index = 0; index < target.Length; index++)
            {
                target[index] += source[index];
            }
        }
    }

    /// <summary>Zufall 0 … 1.</summary>
    public double Random()
    {
        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        return _random * (1.0 / 4_294_967_296.0);
    }

    /// <summary>Zufall −1 … +1.</summary>
    public double Around() => (Random() * 2.0) - 1.0;

    /// <summary>Langsam wandernder Zufall −1 … +1 (weich, mit eigener Lage).</summary>
    public static double Drift(double time, double rate, double place)
        => (Math.Sin((time * rate * 6.1) + (place * 17.0)) * 0.5) + (Math.Sin((time * rate * 9.7) + (place * 5.3)) * 0.3) + (Math.Sin((time * rate * 15.1) + (place * 29.0)) * 0.2);

    /// <summary>Stärke eines Körpers mit Resonanzen bei einer Frequenz.</summary>
    public static double Body(ReadOnlySpan<Resonance> resonances, double frequency, double floor)
    {
        double sum = floor;
        foreach (Resonance resonance in resonances)
        {
            double distance = (frequency - resonance.Frequency) / (resonance.Bandwidth * 0.5);
            sum += resonance.Gain / Math.Sqrt(1.0 + (distance * distance));
        }

        return sum;
    }

    /// <summary>
    /// Klang aus Obertönen: Alle 10 ms entsteht aus den Stärken eine neue Welle, dazwischen wird weich übergeblendet. Weil
    /// jede Stärke zur tatsächlichen Frequenz gehört, lebt der Klang schon durch das Vibrato.
    /// </summary>
    /// <param name="frequency">Tonhöhe in Hertz über der Zeit.</param>
    /// <param name="strength">Stärke eines Obertons (Zeit, Nummer, Frequenz).</param>
    /// <param name="level">Lautstärke über der Zeit.</param>
    /// <param name="pan">Lage −1 … +1.</param>
    /// <param name="room">Anteil im Raum.</param>
    public void Tone(Func<double, double> frequency, Func<double, int, double, double> strength, Func<double, double> level, double pan = 0.0, double room = 0.3)
    {
        ComplexFft fft = Wavetable.SharedFft();
        float[] real = new float[TableLength];
        float[] imaginary = new float[TableLength];
        float[] current = new float[TableLength + 4];
        float[] previous = new float[TableLength + 4];
        float[] line = new float[_left.Length];
        double[] turns = [.. Enumerable.Range(0, TableLength / 2).Select(_ => Random() * Math.Tau)];
        double phase = Random();
        for (int start = 0; start < line.Length; start += FrameLength)
        {
            double time = (double)start / SampleRate;
            double pitch = frequency(time);
            int highest = Math.Min(900, (int)(19_500.0 / pitch));
            Array.Clear(real);
            Array.Clear(imaginary);
            for (int harmonic = 1; harmonic <= highest; harmonic++)
            {
                double amount = strength(time, harmonic, harmonic * pitch) * 0.5 * Math.Min(1.0, (highest + 1 - harmonic) * 0.25);

                // Mäßig gestreute Phasen: weder Impulszug noch Rauschen.
                (double sine, double cosine) = Math.SinCos((turns[harmonic] * 0.35) + (Math.PI * harmonic * harmonic / 90.0));
                (real[harmonic], imaginary[harmonic]) = ((float)(amount * cosine), (float)(amount * sine));
                (real[TableLength - harmonic], imaginary[TableLength - harmonic]) = (real[harmonic], -imaginary[harmonic]);
            }

            fft.Transform(real, imaginary, inverse: true);
            (previous, current) = (current, previous);
            real.CopyTo(current, 1);
            (current[0], current[TableLength + 1], current[TableLength + 2]) = (real[TableLength - 1], real[0], real[1]);
            if (start == 0)
            {
                current.CopyTo(previous, 0);
            }

            double nextPitch = frequency(time + ((double)FrameLength / SampleRate));
            double loud = level(time);
            double nextLoud = level(time + ((double)FrameLength / SampleRate));
            int end = Math.Min(line.Length, start + FrameLength);
            for (int index = start; index < end; index++)
            {
                double share = (double)(index - start) / FrameLength;
                double place = phase * TableLength;
                int whole = (int)place;
                float part = (float)(place - whole);
                float before = hermite(previous, whole, part);
                float after = hermite(current, whole, part);
                line[index] = (float)((before + ((after - before) * share)) * (loud + ((nextLoud - loud) * share)));
                phase += (pitch + ((nextPitch - pitch) * share)) / SampleRate;
                phase -= Math.Floor(phase);
            }
        }

        Place(line, 0, pan, room);
    }

    /// <summary>Rauschen durch Resonanzen: Atem, Bogenhaar, Wind.</summary>
    /// <param name="shape">Resonanzen über der Zeit.</param>
    /// <param name="level">Lautstärke über der Zeit.</param>
    /// <param name="pan">Lage −1 … +1.</param>
    /// <param name="room">Anteil im Raum.</param>
    public void Noise(Func<double, Resonance[]> shape, Func<double, double> level, double pan = 0.0, double room = 0.3)
    {
        float[] line = new float[_left.Length];
        double[] low = [];
        double[] band = [];
        Span<double> sum = stackalloc double[64];
        for (int start = 0; start < line.Length; start += 64)
        {
            double time = (double)start / SampleRate;
            Resonance[] resonances = shape(time);
            double loud = level(time);
            if (low.Length != resonances.Length)
            {
                low = new double[resonances.Length];
                band = new double[resonances.Length];
            }

            int end = Math.Min(line.Length, start + 64);
            for (int index = start; index < end; index++)
            {
                line[index] = (float)Around();
            }

            sum.Clear();
            for (int filter = 0; filter < resonances.Length; filter++)
            {
                double gain = Math.Tan(Math.PI * Math.Min(resonances[filter].Frequency, 20_000.0) / SampleRate);
                double damping = Math.Clamp(resonances[filter].Bandwidth / resonances[filter].Frequency, 0.004, 2.0);
                double scale = 1.0 / (1.0 + (gain * (damping + gain)));

                // Gleiche Leistung unabhängig von der Breite.
                double loudness = resonances[filter].Gain * loud * Math.Sqrt(SampleRate / Math.Max(20.0, resonances[filter].Bandwidth)) * 0.35 * damping;
                for (int index = start; index < end; index++)
                {
                    double high = (line[index] - (band[filter] * (damping + gain)) - low[filter]) * scale;
                    double bandPass = (high * gain) + band[filter];
                    band[filter] = (high * gain) + bandPass;
                    double lowPass = (bandPass * gain) + low[filter];
                    low[filter] = (bandPass * gain) + lowPass;
                    sum[index - start] += bandPass * loudness;
                }
            }

            for (int index = start; index < end; index++)
            {
                line[index] = (float)sum[index - start];
            }
        }

        Place(line, 0, pan, room);
    }

    /// <summary>Schlägt einen Körper an.</summary>
    /// <param name="time">Beginn in Sekunden.</param>
    /// <param name="frequency">Grundton in Hertz.</param>
    /// <param name="partials">Teiltöne.</param>
    /// <param name="level">Lautstärke.</param>
    /// <param name="hardness">Härte des Schlägels 0 … 1.</param>
    /// <param name="pan">Lage −1 … +1.</param>
    /// <param name="room">Anteil im Raum.</param>
    /// <param name="attack">Anstieg in Sekunden.</param>
    public void Strike(double time, double frequency, ReadOnlySpan<Partial> partials, double level, double hardness, double pan = 0.0, double room = 0.3, double attack = 0.0008)
    {
        double longest = 0.0;
        foreach (Partial partial in partials)
        {
            longest = Math.Max(longest, partial.Seconds);
        }

        int start = (int)(time * SampleRate);
        float[] line = new float[Math.Clamp((int)(longest * SampleRate), 0, Math.Max(0, _left.Length - start))];
        double brake = 600.0 * Math.Pow(30.0, hardness);
        foreach (Partial partial in partials)
        {
            double tone = frequency * partial.Ratio;
            if (tone > 19_000.0)
            {
                continue;
            }

            double softness = 1.0 / (1.0 + Math.Pow(tone / brake, 2.0));
            for (int twin = 0; twin < (partial.Beating > 0.0 ? 2 : 1); twin++)
            {
                double detuned = tone + (twin == 0 ? 0.0 : partial.Beating);
                double strength = level * partial.Level * softness * (partial.Beating > 0.0 ? (twin == 0 ? 0.62 : 0.38) : 1.0);
                ring(line, detuned, strength, partial.Seconds, Random() * 0.15, attack);
            }
        }

        Place(line, start, pan, room);
    }

    /// <summary>Zupft eine Saite (Verzögerungsschleife mit Dämpfung) in einem Körper mit Resonanzen.</summary>
    public void Pluck(double time, double frequency, double level, double seconds, double brightness, double pickPlace, ReadOnlySpan<Resonance> body, double pan = 0.0, double room = 0.25)
    {
        int start = (int)(time * SampleRate);
        int length = Math.Clamp((int)(seconds * 1.4 * SampleRate), 0, Math.Max(0, _left.Length - start));
        float[] line = new float[length];
        double period = SampleRate / frequency;
        int size = (int)Math.Ceiling(period) + 8;
        double[] loop = new double[size];
        double[] burst = new double[(int)period + 1];
        double smooth = 0.0;
        double share = Math.Clamp(0.12 + (brightness * 0.8), 0.05, 1.0);
        for (int index = 0; index < burst.Length; index++)
        {
            smooth += share * (Around() - smooth);
            burst[index] = smooth;
        }

        double mean = burst.Average();
        int pick = Math.Max(1, (int)(period * pickPlace));
        double feedback = Math.Pow(0.001, period / SampleRate / seconds);
        double damping = 0.5 * (1.0 - brightness) * Math.Min(1.0, 260.0 / frequency);
        double delay = period - damping;
        double state = 0.0;
        int write = 0;
        for (int index = 0; index < length; index++)
        {
            double place = write - delay;
            int whole = (int)Math.Floor(place);
            double part = place - whole;
            double at(int offset) => loop[(((whole + offset) % size) + size) % size];
            double value = at(0) + (0.5 * part * (at(1) - at(-1) + (part * ((2.0 * at(-1)) - (5.0 * at(0)) + (4.0 * at(1)) - at(2) + (part * ((3.0 * (at(0) - at(1))) + at(2) - at(-1)))))));
            double damped = ((1.0 - damping) * value) + (damping * state);
            state = value;
            double excitation = index < burst.Length ? burst[index] - mean : 0.0;
            excitation -= index >= pick && index - pick < burst.Length ? burst[index - pick] - mean : 0.0;
            loop[write] = (damped * feedback) + excitation;
            line[index] = (float)(loop[write] * level);
            write = write + 1 == size ? 0 : write + 1;
        }

        color(line, body);
        for (int index = Math.Max(0, length - 960); index < length; index++)
        {
            line[index] *= (length - index) / 960f;
        }

        Place(line, start, pan, room);
    }

    /// <summary>Mischt eine Monospur an eine Stelle: Lage im Panorama mit kleinem Laufzeitunterschied, dazu ihr Anteil im Raum.</summary>
    public void Place(ReadOnlySpan<float> line, int start, double pan, double room)
    {
        double angle = (Math.Clamp(pan, -1.0, 1.0) + 1.0) * Math.PI / 4.0;
        float left = (float)(Math.Cos(angle) * Math.Sqrt(2.0));
        float right = (float)(Math.Sin(angle) * Math.Sqrt(2.0));
        int leftDelay = pan > 0.0 ? (int)(pan * 22.0) : 0;
        int rightDelay = pan < 0.0 ? (int)(-pan * 22.0) : 0;
        for (int index = 0; index < line.Length; index++)
        {
            int leftIndex = start + index + leftDelay;
            int rightIndex = start + index + rightDelay;
            if (leftIndex < _left.Length)
            {
                _left[leftIndex] += line[index] * left;
                _roomLeft[leftIndex] += line[index] * left * (float)room;
            }

            if (rightIndex < _right.Length)
            {
                _right[rightIndex] += line[index] * right;
                _roomRight[rightIndex] += line[index] * right * (float)room;
            }
        }
    }

    /// <summary>Verändert das trockene Signal beider Kanäle an Ort und Stelle.</summary>
    public void Process(Action<float[], float[]> change)
    {
        change(_left, _right);
        change(_roomLeft, _roomRight);
    }

    /// <summary>Schließt die Aufnahme ab: Raum dazu, tiefes Rumpeln weg, Ränder weich, Spitze auf −1 dB.</summary>
    public (float[] Left, float[] Right) Finish(double roomSeconds = 1.6, double roomSize = 55.0, double fadeOut = 0.25)
    {
        ReverbEffect reverb = new();
        reverb.Prepare(SampleRate, 512);
        reverb.SetParameter("size", roomSize);
        reverb.SetParameter("decay", roomSeconds);
        reverb.SetParameter("damping", 45.0);
        reverb.SetParameter("preDelay", 12.0);
        reverb.SetParameter("lowCut", 160.0);
        reverb.SetParameter("width", 100.0);
        reverb.SetParameter("mix", 100.0);
        for (int start = 0; start < _left.Length; start += 512)
        {
            int count = Math.Min(512, _left.Length - start);
            reverb.Process(_roomLeft.AsSpan(start, count), _roomRight.AsSpan(start, count), new EffectTiming(SampleRate, SampleRate / 2.0, start, true));
        }

        float leftLow = 0f;
        float rightLow = 0f;
        const float Share = 0.0032f;
        float peak = 1e-9f;
        int fade = (int)(fadeOut * SampleRate);
        for (int index = 0; index < _left.Length; index++)
        {
            float left = _left[index] + _roomLeft[index];
            float right = _right[index] + _roomRight[index];
            leftLow += Share * (left - leftLow);
            rightLow += Share * (right - rightLow);
            float edge = Math.Min(1f, Math.Min(index / 240f, (_left.Length - 1 - index) / (float)Math.Max(1, fade)));
            _left[index] = (left - leftLow) * edge;
            _right[index] = (right - rightLow) * edge;
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(_left[index]), MathF.Abs(_right[index])));
        }

        float scale = 0.89f / peak;
        for (int index = 0; index < _left.Length; index++)
        {
            _left[index] *= scale;
            _right[index] *= scale;
        }

        return (_left, _right);
    }

    // Gedämpfte Schwingung als Drehung eines Zeigers.
    private static void ring(float[] line, double frequency, double level, double seconds, double phase, double attack)
    {
        double decay = Math.Pow(0.001, 1.0 / (seconds * SampleRate));
        (double sine, double cosine) = Math.SinCos(Math.Tau * frequency / SampleRate);
        (double imaginary, double real) = Math.SinCos(Math.Tau * phase);
        (real, imaginary) = (real * level, imaginary * level);
        (sine, cosine) = (sine * decay, cosine * decay);
        int length = Math.Min(line.Length, (int)(seconds * SampleRate));
        double rise = Math.Max(1.0, attack * SampleRate);
        double fall = Math.Max(1.0, length * 0.06);
        for (int index = 0; index < length; index++)
        {
            double edge = index < rise ? index / rise : length - index < fall ? (length - index) / fall : 1.0;
            line[index] += (float)(imaginary * edge);
            (real, imaginary) = ((real * cosine) - (imaginary * sine), (real * sine) + (imaginary * cosine));
        }
    }

    // Körperklang: das Original plus Resonanzen.
    private static void color(float[] line, ReadOnlySpan<Resonance> body)
    {
        float[] source = (float[])line.Clone();
        foreach (Resonance resonance in body)
        {
            double gain = Math.Tan(Math.PI * resonance.Frequency / SampleRate);
            double damping = resonance.Bandwidth / resonance.Frequency;
            double scale = 1.0 / (1.0 + (gain * (damping + gain)));
            double low = 0.0;
            double band = 0.0;
            for (int index = 0; index < line.Length; index++)
            {
                double high = (source[index] - (band * (damping + gain)) - low) * scale;
                double bandPass = (high * gain) + band;
                band = (high * gain) + bandPass;
                double lowPass = (bandPass * gain) + low;
                low = (bandPass * gain) + lowPass;
                line[index] += (float)(bandPass * damping * resonance.Gain);
            }
        }
    }

    private static float hermite(float[] table, int whole, float part)
    {
        float before = table[whole];
        float from = table[whole + 1];
        float to = table[whole + 2];
        float after = table[whole + 3 < table.Length ? whole + 3 : 3];
        float slope = 0.5f * (to - before);
        float bend = before - (2.5f * from) + (2f * to) - (0.5f * after);
        float twist = (0.5f * (after - before)) + (1.5f * (from - to));
        return (((((twist * part) + bend) * part) + slope) * part) + from;
    }
}
