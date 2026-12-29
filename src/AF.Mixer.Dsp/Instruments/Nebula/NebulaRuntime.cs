using System.Runtime.CompilerServices;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Eine Stelle auf der Klangkarte.</summary>
/// <param name="Cloud">Wolke, zu deren Aufnahme die Stelle gehört.</param>
/// <param name="X">Dunkel … hell 0 … 1.</param>
/// <param name="Y">Glatt … rau 0 … 1.</param>
/// <param name="Place">Ort in der Aufnahme 0 … 1.</param>
/// <param name="Loudness">Lautheit 0 … 1.</param>
public readonly record struct NebulaStar(int Cloud, float X, float Y, float Place, float Loudness);

/// <summary>
/// Klangkarte aller Aufnahmen eines Klangs: Jede Stelle liegt nach ihrer Helligkeit und Rauheit. Die Achsen folgen der
/// Rangfolge, damit die Karte immer gefüllt ist.
/// </summary>
public sealed class NebulaStarMap
{
    private static readonly ConditionalWeakTable<object, NebulaStarMap> s_byFirst = [];
    private readonly NebulaRecording?[] _recordings;
    private readonly NebulaStar[][] _byCloud;

    private NebulaStarMap(NebulaRecording?[] recordings)
    {
        _recordings = recordings;
        List<(int Cloud, NebulaMoment Moment)> all = [];
        for (int cloud = 0; cloud < recordings.Length; cloud++)
        {
            foreach (NebulaMoment moment in recordings[cloud]?.Moments ?? [])
            {
                all.Add((cloud, moment));
            }
        }

        float[] horizontal = ranks([.. all.Select(entry => entry.Moment.Brightness)]);
        float[] vertical = ranks([.. all.Select(entry => entry.Moment.Roughness)]);
        Stars = [.. all.Select((entry, index) => new NebulaStar(entry.Cloud, 0.04f + (0.92f * horizontal[index]), 0.1f + (0.8f * vertical[index]), entry.Moment.Place, entry.Moment.Loudness))];
        _byCloud = [.. Enumerable.Range(0, recordings.Length).Select(cloud => Stars.Where(star => star.Cloud == cloud).OrderBy(star => star.X).ToArray())];
    }

    /// <summary>Alle Stellen.</summary>
    public IReadOnlyList<NebulaStar> Stars { get; }

    /// <summary>Karte zu den Aufnahmen eines Klangs (geteilt, solange sich die Aufnahmen nicht ändern).</summary>
    internal static NebulaStarMap Create(NebulaRecording?[] recordings)
    {
        if (Array.Find(recordings, recording => recording is not null) is not { } first)
        {
            return new NebulaStarMap(recordings);
        }

        lock (s_byFirst)
        {
            if (s_byFirst.TryGetValue(first, out NebulaStarMap? known) && known._recordings.AsSpan().SequenceEqual(recordings))
            {
                return known;
            }

            NebulaStarMap map = new(recordings);
            s_byFirst.AddOrUpdate(first, map);
            return map;
        }
    }

    /// <summary>Nächste Stelle einer Wolke zu einem Punkt der Karte.</summary>
    internal bool TryFind(int cloud, float x, float y, out NebulaStar found)
    {
        NebulaStar[] stars = _byCloud[cloud];
        found = default;
        if (stars.Length == 0)
        {
            return false;
        }

        // Nach X sortiert: von der passenden Stelle aus nach beiden Seiten, bis der Abstand in X allein schon größer ist.
        int low = 0;
        int high = stars.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            (low, high) = stars[middle].X < x ? (middle + 1, high) : (low, middle);
        }

        float best = float.MaxValue;
        for (int index = low; index < stars.Length && square(stars[index].X - x) * 4f < best; index++)
        {
            consider(stars[index], x, y, ref best, ref found);
        }

        for (int index = low - 1; index >= 0 && square(stars[index].X - x) * 4f < best; index--)
        {
            consider(stars[index], x, y, ref best, ref found);
        }

        return true;
    }

    private static void consider(in NebulaStar star, float x, float y, ref float best, ref NebulaStar found)
    {
        float distance = (square(star.X - x) * 4f) + square(star.Y - y);
        if (distance < best)
        {
            (best, found) = (distance, star);
        }
    }

    private static float square(float value) => value * value;

    private static float[] ranks(float[] values)
    {
        int[] order = [.. Enumerable.Range(0, values.Length)];
        Array.Sort((float[])values.Clone(), order);
        float[] result = new float[values.Length];
        for (int rank = 0; rank < order.Length; rank++)
        {
            result[order[rank]] = order.Length < 2 ? 0.5f : (float)rank / (order.Length - 1);
        }

        return result;
    }
}

/// <summary>Spielfertige Daten eines Klangs: geladene Aufnahmen, Klangkarte, aktive Plätze der Matrix.</summary>
internal sealed class NebulaRuntime
{
    private NebulaRuntime(NebulaParameters parameters)
    {
        int[] needed = [.. Enumerable.Range(0, parameters.Clouds.Length).Where(index => parameters.Clouds[index] is { IsEnabled: true, Source: not NebulaSourceKind.Live })];
        foreach (int index in needed)
        {
            Recordings[index] = Load(parameters.Clouds[index]);
            MissingFileCount += Recordings[index] is null ? 1 : 0;
        }

        Map = NebulaStarMap.Create(Recordings);
        ActiveSlots = [.. Enumerable.Range(0, parameters.Matrix.Length).Where(index => parameters.Matrix[index].IsActive)];
        HasFilterMotion = parameters.BrightnessOffset != 0.0 || parameters.Matrix.Any(slot => slot.IsActive && slot.Destination == NebulaModDestination.Cutoff);
    }

    /// <summary>Aufnahme je Wolke (null = aus, live oder nicht gefunden).</summary>
    public NebulaRecording?[] Recordings { get; } = new NebulaRecording?[NebulaParameters.CloudCount];

    /// <summary>Klangkarte.</summary>
    public NebulaStarMap Map { get; }

    /// <summary>Aktive Plätze der Matrix.</summary>
    public int[] ActiveSlots { get; }

    /// <summary>Etwas bewegt die Grenzfrequenz, auch wenn das Filter aus ist.</summary>
    public bool HasFilterMotion { get; }

    /// <summary>Zahl der Aufnahmen, die sich nicht laden ließen.</summary>
    public int MissingFileCount { get; }

    /// <summary>Lädt und rechnet alles, was der Klang zum Spielen braucht (nicht im Echtzeit-Thread).</summary>
    public static NebulaRuntime Create(NebulaParameters parameters) => new(parameters);

    /// <summary>Aufnahme einer Wolke: Werk, im Klang gespeichert oder Datei.</summary>
    public static NebulaRecording? Load(NebulaCloudSettings cloud) => cloud.Source switch
    {
        NebulaSourceKind.Factory => NebulaRecording.LoadFactory(cloud.FactoryIdentifier),
        NebulaSourceKind.Recording => (cloud.AudioIdentifier.Length > 0 ? NebulaRecording.LoadEmbedded(cloud.AudioIdentifier, cloud.Name) : null) ?? NebulaRecording.LoadFile(cloud.FilePath),
        _ => null,
    };
}

/// <summary>Ein begonnenes Korn für die Anzeige.</summary>
/// <param name="Time">Beginn in Samples seit dem Start des Instruments.</param>
/// <param name="Cloud">Wolke.</param>
/// <param name="Place">Ort in der Aufnahme 0 … 1.</param>
/// <param name="X">Lage auf der Klangkarte dunkel … hell (nur bei Ordnung nach Klang).</param>
/// <param name="Y">Lage auf der Klangkarte glatt … rau.</param>
/// <param name="Seconds">Dauer.</param>
/// <param name="Travel">Strecke in der Aufnahme 0 … 1, die das Korn liest (negativ = rückwärts).</param>
/// <param name="Note">Tonhöhe als MIDI-Note.</param>
/// <param name="Level">Pegel 0 … 1.</param>
public readonly record struct NebulaGrainEvent(long Time, int Cloud, float Place, float X, float Y, float Seconds, float Travel, float Note, float Level);

/// <summary>
/// Die letzten Sekunden des Live-Eingangs, verschränkt wie eine Aufnahme, mit laufend gemessener Tonhöhe. Der Audio-Thread
/// schreibt; eingefroren bleibt der Inhalt stehen.
/// </summary>
internal sealed class NebulaLiveInput
{
    /// <summary>Länge des Speichers in Sekunden.</summary>
    public const double Seconds = 10.0;

    /// <summary>Gespiegelte Samples hinter dem Ende: So viel darf ein Abschnitt über die Naht lesen.</summary>
    private const int Mirror = 1_024;

    private const double HopSeconds = 0.01;
    private readonly NebulaLivePitch _pitch = new();
    private float[] _frequencies = [];
    private int _hop = 480;
    private int _hopFill;
    private float _lastFrequency;
    private long _written;

    /// <summary>Verschränkte Samples; vorn und hinten gespiegelt.</summary>
    public float[] Data { get; private set; } = [];

    /// <summary>Länge des Rings in Samples.</summary>
    public int Capacity { get; private set; }

    /// <summary>Samples, die bisher geschrieben wurden.</summary>
    public long Written => Volatile.Read(ref _written);

    /// <summary>Pegel des letzten Blocks 0 … 1.</summary>
    public float Level { get; private set; }

    /// <summary>Zuletzt gemessene Tonhöhe in Hertz; 0 = kein Ton.</summary>
    public float Frequency { get; private set; }

    /// <summary>Legt den Speicher an.</summary>
    public void Prepare(double sampleRate)
    {
        _hop = Math.Max(1, (int)(sampleRate * HopSeconds));
        Capacity = (int)(sampleRate * Seconds) / _hop * _hop;
        Data = new float[(Capacity + NebulaRecording.GuardFrames + Mirror) * 2];
        _frequencies = new float[Capacity / _hop];
        _pitch.Prepare(sampleRate);
        Clear();
    }

    /// <summary>Löscht den Inhalt.</summary>
    public void Clear()
    {
        Array.Clear(Data);
        Array.Clear(_frequencies);
        _written = 0;
        _hopFill = 0;
        _lastFrequency = 0f;
        Level = 0f;
        Frequency = 0f;
    }

    /// <summary>Hängt einen Block an.</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        long written = _written;
        float peak = 0f;
        for (int frame = 0; frame < left.Length; frame++)
        {
            int index = (int)(written % Capacity);
            put(index + NebulaRecording.GuardFrames, left[frame], right[frame]);
            if (index < Mirror)
            {
                put(index + NebulaRecording.GuardFrames + Capacity, left[frame], right[frame]);
            }

            if (index >= Capacity - NebulaRecording.GuardFrames)
            {
                put(index - Capacity + NebulaRecording.GuardFrames, left[frame], right[frame]);
            }

            float mono = 0.5f * (left[frame] + right[frame]);
            peak = MathF.Max(peak, MathF.Abs(mono));
            _pitch.Add(mono);
            written++;
            if (++_hopFill == _hop)
            {
                _hopFill = 0;
                Frequency = _pitch.Detect();
                _lastFrequency = Frequency > 0f ? Frequency : _lastFrequency;

                // Das Messfenster liegt gut 30 ms zurück: Der Wert gilt für die Stelle davor.
                int slot = (int)(((written / _hop) - 3 + _frequencies.Length) % _frequencies.Length);
                _frequencies[slot] = _lastFrequency;
                _frequencies[(slot + 1) % _frequencies.Length] = _lastFrequency;
                _frequencies[(slot + 2) % _frequencies.Length] = _lastFrequency;
            }
        }

        Level = Math.Max(peak, Level * 0.9f);
        Volatile.Write(ref _written, written);
    }

    /// <summary>Tonhöhe an einer Stelle des Rings in Hertz; 0 = noch kein Ton gemessen.</summary>
    public double FrequencyAt(double frame) => _frequencies[(int)(((long)frame % Capacity) + Capacity) % Capacity / _hop];

    /// <summary>Die letzten Sekunden als eigene Aufnahme (aus dem UI-Thread; der Klang läuft weiter).</summary>
    public (float[] Left, float[] Right) Copy(double seconds)
    {
        long written = Written;
        int length = (int)Math.Min(Math.Min(written, Capacity - (Capacity / 50)), seconds * _hop / HopSeconds);
        float[] left = new float[Math.Max(0, length)];
        float[] right = new float[left.Length];
        for (int frame = 0; frame < left.Length; frame++)
        {
            int index = ((int)((written - length + frame) % Capacity) + NebulaRecording.GuardFrames) * 2;
            (left[frame], right[frame]) = (Data[index], Data[index + 1]);
        }

        return (left, right);
    }

    /// <summary>Spitzen des Speichers für die Anzeige, links das Neueste.</summary>
    public void CopyPeaks(Span<float> peaks)
    {
        peaks.Clear();
        if (Capacity == 0)
        {
            return;
        }

        const int Looks = 24;
        long written = Written;
        for (int point = 0; point < peaks.Length; point++)
        {
            double begin = (double)point / peaks.Length * Capacity * 0.96;
            double step = Capacity * 0.96 / peaks.Length / Looks;
            for (int look = 0; look < Looks; look++)
            {
                long frame = written - 1 - (long)(begin + (look * step));
                if (frame < 0)
                {
                    break;
                }

                peaks[point] = MathF.Max(peaks[point], MathF.Abs(Data[((int)(frame % Capacity) + NebulaRecording.GuardFrames) * 2]));
            }
        }
    }

    private void put(int frame, float left, float right)
    {
        Data[frame * 2] = left;
        Data[(frame * 2) + 1] = right;
    }
}
