using System.Buffers.Binary;
using System.Security.Cryptography;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Eigene Wavetable, die im Klang gespeichert wird (damit Projekte ohne die Original-Datei weiterklingen):
/// Wellen als 16-Bit-Werte (Base64).
/// </summary>
public sealed class WaveCustomTable
{
    /// <summary>Name (meist der Dateiname).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Zahl der Wellen.</summary>
    public int FrameCount { get; set; }

    /// <summary>Werte aller Wellen als 16-Bit little endian, Base64.</summary>
    public string Data { get; set; } = string.Empty;

    /// <summary>Kennung aus dem Inhalt („user:…“), gleich für gleiche Wellen.</summary>
    public string Identifier
    {
        get
        {
            byte[] hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Data));
            return "user:" + Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
        }
    }

    /// <summary>Erzeugt aus Wellen (Werte −1 … 1).</summary>
    public static WaveCustomTable FromFrames(string name, IReadOnlyList<float[]> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        int count = Math.Clamp(frames.Count, 1, Wavetable.MaximumFrameCount);
        byte[] bytes = new byte[count * Wavetable.FrameSize * 2];
        double peak = 1e-9;
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            foreach (float value in frames[frameIndex])
            {
                peak = Math.Max(peak, Math.Abs(value));
            }
        }

        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            float[] frame = frames[frameIndex];
            for (int index = 0; index < Wavetable.FrameSize; index++)
            {
                short value = (short)Math.Clamp(Math.Round(frame[index] / peak * 32_767.0), -32_767, 32_767);
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(((frameIndex * Wavetable.FrameSize) + index) * 2), value);
            }
        }

        return new WaveCustomTable { Name = name ?? string.Empty, FrameCount = count, Data = Convert.ToBase64String(bytes) };
    }

    /// <summary>Wellen zurück (Werte −1 … 1); leer bei beschädigten Daten.</summary>
    public IReadOnlyList<float[]> DecodeFrames()
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(Data ?? string.Empty);
        }
        catch (FormatException)
        {
            return [];
        }

        int count = Math.Min(Math.Clamp(FrameCount, 0, Wavetable.MaximumFrameCount), bytes.Length / (Wavetable.FrameSize * 2));
        List<float[]> frames = new(count);
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            float[] frame = new float[Wavetable.FrameSize];
            for (int index = 0; index < Wavetable.FrameSize; index++)
            {
                frame[index] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(((frameIndex * Wavetable.FrameSize) + index) * 2)) / 32_767f;
            }

            frames.Add(frame);
        }

        return frames;
    }

    /// <summary>Kopie.</summary>
    public WaveCustomTable Clone() => (WaveCustomTable)MemberwiseClone();
}

/// <summary>
/// Liefert Wavetables zu einer Kennung: Werkstabellen werden beim ersten Gebrauch berechnet, eigene Tabellen aus
/// den im Klang gespeicherten Daten. Bereits berechnete Tabellen werden geteilt, solange ein Klang sie nutzt.
/// Liest außerdem WAV-Wavetables (Serum, Vital: 2048 Werte je Welle) und erzeugt Tabellen aus Audio.
/// </summary>
public static class WavetableLibrary
{
    private static readonly Lock s_gate = new();
    private static readonly Dictionary<string, WeakReference<Wavetable>> s_cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Tabelle zu einer Kennung, bandbegrenzt (berechnet bei Bedarf; nicht im Echtzeit-Thread aufrufen).
    /// Unbekannte Kennungen liefern die Standardtabelle.
    /// </summary>
    public static Wavetable Get(string? identifier, WaveCustomTable? customTable = null)
    {
        string key = customTable is not null && customTable.FrameCount > 0 ? customTable.Identifier : identifier ?? WavetableFactoryTables.DefaultIdentifier;
        lock (s_gate)
        {
            if (s_cache.TryGetValue(key, out WeakReference<Wavetable>? reference) && reference.TryGetTarget(out Wavetable? cached))
            {
                return cached;
            }
        }

        Wavetable table = Create(key, customTable);
        table.EnsureBandLimited();
        lock (s_gate)
        {
            if (s_cache.TryGetValue(key, out WeakReference<Wavetable>? reference) && reference.TryGetTarget(out Wavetable? raced))
            {
                return raced;
            }

            s_cache[key] = new WeakReference<Wavetable>(table);
            return table;
        }
    }

    /// <summary>
    /// Liest eine WAV-Datei als Wavetable: Wellenlänge aus dem „clm “-Block (Serum), sonst 2048 Werte je Welle.
    /// Andere Wellenlängen werden auf 2048 Werte umgerechnet. Höchstens 256 Wellen.
    /// </summary>
    public static WaveCustomTable ImportWave(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        byte[] bytes = File.ReadAllBytes(filePath);
        int frameLength = ReadSerumFrameLength(bytes) ?? Wavetable.FrameSize;
        using MemoryStream stream = new(bytes);
        SampleData sample = WaveFileReader.Read(stream, Path.GetFileNameWithoutExtension(filePath));
        return FromSamples(sample.Name, sample.Samples, frameLength);
    }

    /// <summary>
    /// Zerlegt Audio in Wellen gleicher Länge (Wellenlänge in Samples) und rechnet jede Welle auf 2048 Werte um.
    /// </summary>
    public static WaveCustomTable FromSamples(string name, ReadOnlySpan<float> samples, int frameLength)
    {
        int length = Math.Max(16, frameLength);
        int count = Math.Clamp(samples.Length / length, 1, Wavetable.MaximumFrameCount);
        List<float[]> frames = new(count);
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            int start = frameIndex * length;
            ReadOnlySpan<float> source = start + length <= samples.Length ? samples.Slice(start, length) : samples[Math.Min(start, samples.Length)..];
            frames.Add(Resample(source, length));
        }

        return WaveCustomTable.FromFrames(name, frames);
    }

    /// <summary>
    /// Erzeugt eine Tabelle aus beliebigem Audio (Gesang, Instrument): erkennt die Periodenlänge am Anfang und schneidet
    /// <paramref name="frameCount"/> Wellen gleichmäßig verteilt über die Aufnahme heraus.
    /// </summary>
    public static WaveCustomTable FromAudio(string name, ReadOnlySpan<float> samples, int sampleRate, int frameCount = 64)
    {
        if (samples.Length < 64)
        {
            return WaveCustomTable.FromFrames(name, [WavetableFactoryTables.Sine()]);
        }

        int period = EstimatePeriod(samples, sampleRate);
        int count = Math.Clamp(frameCount, 1, Wavetable.MaximumFrameCount);
        int lastStart = Math.Max(0, samples.Length - period);
        List<float[]> frames = new(count);
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            int start = count == 1 ? 0 : (int)((long)lastStart * frameIndex / (count - 1));
            start = AlignToRisingZero(samples, start, period);
            frames.Add(Resample(samples.Slice(start, Math.Min(period, samples.Length - start)), period));
        }

        return WaveCustomTable.FromFrames(name, frames);
    }

    private static Wavetable Create(string key, WaveCustomTable? customTable)
    {
        if (customTable is not null && customTable.FrameCount > 0)
        {
            IReadOnlyList<float[]> frames = customTable.DecodeFrames();
            if (frames.Count > 0)
            {
                return new Wavetable(key, frames);
            }
        }

        WavetableInfo info = WavetableFactoryTables.Find(key) ?? WavetableFactoryTables.Find(WavetableFactoryTables.DefaultIdentifier)!;
        return new Wavetable(info.Identifier, info.Generate());
    }

    // Serum schreibt die Wellenlänge als Text „<!>2048 …“ in einen „clm “-Block.
    private static int? ReadSerumFrameLength(byte[] bytes)
    {
        int position = 12;
        while (position + 8 <= bytes.Length)
        {
            string tag = System.Text.Encoding.ASCII.GetString(bytes, position, 4);
            int size = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(position + 4)), (uint)int.MaxValue);
            if (tag == "clm " && position + 8 + size <= bytes.Length)
            {
                string text = System.Text.Encoding.ASCII.GetString(bytes, position + 8, Math.Min(size, 32));
                int marker = text.IndexOf("<!>", StringComparison.Ordinal);
                if (marker >= 0)
                {
                    string digits = new([.. text[(marker + 3)..].TakeWhile(char.IsDigit)]);
                    if (int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out int length) && length >= 16 && length <= 65_536)
                    {
                        return length;
                    }
                }
            }

            position += 8 + size + (size & 1);
        }

        return null;
    }

    private static float[] Resample(ReadOnlySpan<float> source, int sourceLength)
    {
        float[] frame = new float[Wavetable.FrameSize];
        if (source.Length == 0)
        {
            return frame;
        }

        double step = (double)sourceLength / Wavetable.FrameSize;
        for (int index = 0; index < Wavetable.FrameSize; index++)
        {
            double position = index * step;
            int first = (int)position;
            double fraction = position - first;
            float a = source[Math.Min(first, source.Length - 1)];
            float b = source[Math.Min(first + 1, source.Length - 1)];
            frame[index] = (float)(a + ((b - a) * fraction));
        }

        return frame;
    }

    // Periodenlänge per Autokorrelation (50 Hz … 2 kHz) am Anfang der Aufnahme.
    private static int EstimatePeriod(ReadOnlySpan<float> samples, int sampleRate)
    {
        int rate = Math.Max(8_000, sampleRate);
        int minimum = Math.Max(8, rate / 2_000);
        int maximum = Math.Min(samples.Length / 2, rate / 50);
        int window = Math.Min(samples.Length - maximum, rate / 10);
        if (maximum <= minimum || window <= 0)
        {
            return Math.Max(16, Math.Min(samples.Length, Wavetable.FrameSize));
        }

        int bestLag = minimum;
        double bestScore = double.NegativeInfinity;
        for (int lag = minimum; lag <= maximum; lag++)
        {
            double sum = 0.0;
            double energy = 1e-12;
            for (int index = 0; index < window; index++)
            {
                sum += samples[index] * samples[index + lag];
                energy += samples[index + lag] * samples[index + lag];
            }

            // Leichte Bevorzugung kurzer Perioden gegen Oktavfehler.
            double score = (sum / Math.Sqrt(energy)) * (1.0 - (0.1 * lag / maximum));
            if (score > bestScore)
            {
                bestScore = score;
                bestLag = lag;
            }
        }

        return bestLag;
    }

    private static int AlignToRisingZero(ReadOnlySpan<float> samples, int start, int period)
    {
        int limit = Math.Min(samples.Length - period - 1, start + period);
        for (int index = Math.Max(1, start); index < limit; index++)
        {
            if (samples[index - 1] <= 0f && samples[index] > 0f)
            {
                return index;
            }
        }

        return Math.Clamp(start, 0, Math.Max(0, samples.Length - period));
    }
}
