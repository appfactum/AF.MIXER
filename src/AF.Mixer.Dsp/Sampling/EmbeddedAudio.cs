using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace AF.Mixer.Dsp.Sampling;

/// <summary>
/// Aufnahmen, die in einem Klang stecken. Der Klang selbst nennt nur eine kurze Kennung (Prüfsumme des Inhalts); die Töne
/// liegen hier im Speicher, verlustfrei verkleinert, und werden erst beim Schreiben einer Datei beigelegt. So bleibt jeder
/// Rückgängig-Schritt klein, und dieselbe Aufnahme gibt es nur einmal.
/// </summary>
public static partial class EmbeddedAudio
{
    /// <summary>Vorsilbe der Kennungen.</summary>
    public const string Scheme = "embedded-audio:";

    /// <summary>Längste Aufnahme in Sekunden.</summary>
    public const double MaximumSeconds = 60.0;

    private static readonly ConcurrentDictionary<string, Func<byte[]?>> s_entries = new(StringComparer.Ordinal);

    /// <summary>Legt eine Aufnahme ab (höchstens 60 Sekunden ab <paramref name="startFrame"/>) und liefert ihre Kennung.</summary>
    public static string Store(ReadOnlySpan<float> left, ReadOnlySpan<float> right, int sampleRate, int startFrame = 0)
    {
        startFrame = Math.Clamp(startFrame, 0, left.Length);
        int length = Math.Min(left.Length - startFrame, (int)(MaximumSeconds * sampleRate));
        byte[] bytes = AudioPacker.Pack(left.Slice(startFrame, length), right.IsEmpty ? right : right.Slice(startFrame, length), sampleRate);
        string identifier = Scheme + Convert.ToHexStringLower(SHA256.HashData(bytes).AsSpan(0, 16));
        s_entries.TryAdd(identifier, () => bytes);
        return identifier;
    }

    /// <summary>Macht eine Aufnahme aus einer Datei bekannt; gelesen wird sie erst, wenn sie gebraucht wird.</summary>
    public static void Register(string identifier, Func<string?> readText)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(readText);
        if (IsIdentifier(identifier))
        {
            s_entries.TryAdd(identifier, () => decodeText(readText()));
        }
    }

    /// <summary>Übernimmt eine beigelegte Aufnahme (Base64).</summary>
    public static void Register(string identifier, string text)
    {
        if (IsIdentifier(identifier) && !s_entries.ContainsKey(identifier) && decodeText(text) is { } bytes)
        {
            s_entries.TryAdd(identifier, () => bytes);
        }
    }

    /// <summary>True für Kennungen eingebetteter Aufnahmen.</summary>
    public static bool IsIdentifier(string? identifier) => identifier is not null && identifier.Length == Scheme.Length + 32 && identifier.StartsWith(Scheme, StringComparison.Ordinal);

    /// <summary>Alle Kennungen, die in einem Text vorkommen (Projekt, Klang), jede einmal.</summary>
    public static IReadOnlyList<string> FindIdentifiers(string text)
        => text.Contains(Scheme, StringComparison.Ordinal) ? [.. identifierPattern().Matches(text).Select(match => match.Value).Distinct(StringComparer.Ordinal)] : [];

    /// <summary>Aufnahme als Base64 zum Beilegen; null, wenn sie unbekannt ist.</summary>
    public static string? ToText(string identifier) => bytesOf(identifier) is { } bytes ? Convert.ToBase64String(bytes) : null;

    /// <summary>Samples einer Aufnahme; null, wenn sie unbekannt oder beschädigt ist.</summary>
    public static (float[] Left, float[]? Right, int SampleRate)? Load(string identifier) => bytesOf(identifier) is { } bytes ? AudioPacker.Unpack(bytes) : null;

    private static byte[]? bytesOf(string identifier) => s_entries.TryGetValue(identifier, out Func<byte[]?>? read) ? read() : null;

    private static byte[]? decodeText(string? text)
    {
        try
        {
            return string.IsNullOrEmpty(text) ? null : Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    [GeneratedRegex("embedded-audio:[0-9a-f]{32}")]
    private static partial Regex identifierPattern();
}

/// <summary>
/// Kleine verlustfreie Verpackung für 16-Bit-Audio: Vorhersage aus den letzten Werten, der Rest als Rice-Zahlen mit je Block
/// passender Länge, Stereo als Mitte und Seite. Braucht etwa halb so viel Platz wie WAV.
/// </summary>
public static class AudioPacker
{
    private const uint Signature = 0x3141_4641; // „AFA1“
    private const int BlockSize = 1_024;
    private const int EscapeQuotient = 24;

    /// <summary>Verpackt Samples; leerer rechter Kanal = Mono.</summary>
    public static byte[] Pack(ReadOnlySpan<float> left, ReadOnlySpan<float> right, int sampleRate)
    {
        bool isStereo = !right.IsEmpty && !left.SequenceEqual(right);
        BitWriter writer = new((left.Length * (isStereo ? 3 : 2)) + 64);
        writer.Write(Signature, 32);
        writer.Write((uint)sampleRate, 32);
        writer.Write((uint)left.Length, 32);
        writer.Write(isStereo ? 1u : 0u, 1);
        int[] first = new int[left.Length];
        int[] second = isStereo ? new int[left.Length] : [];
        for (int index = 0; index < left.Length; index++)
        {
            first[index] = quantize(left[index]);
            if (isStereo)
            {
                int other = quantize(right[index]);
                second[index] = first[index] - other;
                first[index] = other + (second[index] >> 1);
            }
        }

        packChannel(writer, first);
        packChannel(writer, second);
        return writer.ToArray();
    }

    /// <summary>Entpackt Samples; null, wenn die Daten beschädigt sind.</summary>
    public static (float[] Left, float[]? Right, int SampleRate)? Unpack(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        BitReader reader = new(data);
        if (reader.Read(32) != Signature)
        {
            return null;
        }

        int sampleRate = (int)reader.Read(32);
        uint length = reader.Read(32);
        bool isStereo = reader.Read(1) == 1;
        if (sampleRate is < 1_000 or > 400_000 || length > sampleRate * (EmbeddedAudio.MaximumSeconds + 1.0) || length > data.Length * 1_100L)
        {
            return null;
        }

        int[] first = new int[length];
        int[] second = isStereo ? new int[length] : [];
        if (!unpackChannel(ref reader, first) || !unpackChannel(ref reader, second))
        {
            return null;
        }

        float[] left = new float[length];
        float[]? right = isStereo ? new float[length] : null;
        for (int index = 0; index < left.Length; index++)
        {
            int value = first[index];
            if (right is not null)
            {
                int other = value - (second[index] >> 1);
                right[index] = other / 32_767f;
                value = other + second[index];
            }

            left[index] = value / 32_767f;
        }

        return (left, right, sampleRate);
    }

    private static int quantize(float value) => float.IsFinite(value) ? (int)MathF.Round(Math.Clamp(value, -1f, 1f) * 32_767f) : 0;

    private static int predict(ReadOnlySpan<int> samples, int index, int order) => order switch
    {
        1 when index > 0 => samples[index - 1],
        2 when index > 1 => (2 * samples[index - 1]) - samples[index - 2],
        3 when index > 2 => (3 * (samples[index - 1] - samples[index - 2])) + samples[index - 3],
        _ => 0,
    };

    private static void packChannel(BitWriter writer, int[] samples)
    {
        for (int start = 0; start < samples.Length; start += BlockSize)
        {
            int end = Math.Min(samples.Length, start + BlockSize);
            int bestOrder = 0;
            long bestSum = long.MaxValue;
            for (int order = 0; order <= 3; order++)
            {
                long sum = 0;
                for (int index = start; index < end; index++)
                {
                    sum += Math.Abs((long)samples[index] - predict(samples, index, order));
                }

                (bestSum, bestOrder) = sum < bestSum ? (sum, order) : (bestSum, bestOrder);
            }

            double mean = 2.0 * bestSum / (end - start);
            int shift = mean <= 1.0 ? 0 : Math.Clamp((int)Math.Log2(mean), 0, 20);
            writer.Write((uint)bestOrder, 2);
            writer.Write((uint)shift, 5);
            for (int index = start; index < end; index++)
            {
                int rest = samples[index] - predict(samples, index, bestOrder);
                uint value = (uint)((rest << 1) ^ (rest >> 31));
                uint quotient = value >> shift;
                if (quotient >= EscapeQuotient)
                {
                    writer.Write((1u << EscapeQuotient) - 1u, EscapeQuotient);
                    writer.Write(value, 32);
                    continue;
                }

                writer.Write(((1u << (int)quotient) - 1u) << 1, (int)quotient + 1);
                writer.Write(value & ((1u << shift) - 1u), shift);
            }
        }
    }

    private static bool unpackChannel(ref BitReader reader, int[] samples)
    {
        for (int start = 0; start < samples.Length; start += BlockSize)
        {
            int end = Math.Min(samples.Length, start + BlockSize);
            int order = (int)reader.Read(2);
            int shift = (int)reader.Read(5);
            for (int index = start; index < end; index++)
            {
                uint quotient = 0;
                while (quotient < EscapeQuotient && reader.Read(1) == 1)
                {
                    quotient++;
                }

                uint value = quotient == EscapeQuotient ? reader.Read(32) : (quotient << shift) | reader.Read(shift);
                samples[index] = (int)(value >> 1) ^ -(int)(value & 1);
                samples[index] += predict(samples, index, order);
            }

            if (reader.IsExhausted)
            {
                return false;
            }
        }

        return true;
    }

    private sealed class BitWriter(int capacity)
    {
        private byte[] _data = new byte[Math.Max(64, capacity)];
        private ulong _pending;
        private int _pendingBits;
        private int _length;

        public void Write(uint value, int bitCount)
        {
            if (bitCount == 0)
            {
                return;
            }

            _pending = (_pending << bitCount) | value;
            _pendingBits += bitCount;
            while (_pendingBits >= 8)
            {
                if (_length == _data.Length)
                {
                    Array.Resize(ref _data, _data.Length * 2);
                }

                _pendingBits -= 8;
                _data[_length++] = (byte)(_pending >> _pendingBits);
            }
        }

        public byte[] ToArray()
        {
            Write(0u, 7);
            return _data[.._length];
        }
    }

    private ref struct BitReader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> _data = data;
        private ulong _pending;
        private int _pendingBits;
        private int _position;

        public bool IsExhausted { get; private set; }

        public uint Read(int bitCount)
        {
            while (_pendingBits < bitCount)
            {
                if (_position >= _data.Length)
                {
                    IsExhausted = true;
                    return 0u;
                }

                _pending = (_pending << 8) | _data[_position++];
                _pendingBits += 8;
            }

            _pendingBits -= bitCount;
            return (uint)((_pending >> _pendingBits) & ((1ul << bitCount) - 1ul));
        }
    }
}
