using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Stimmung der AF Keys: Kammerton, historische Temperaturen (Cent-Tabellen ab C, auf den gewählten Grundton
/// verschoben, A bleibt beim Kammerton), Spreizung nach der Railsback-Kurve (Bass tiefer, Diskant höher – so stimmen
/// Klavierstimmer wegen der Inharmonizität) und Korrekturen je Taste.
/// </summary>
public static class KeysTuning
{
    // Lage der zwölf Töne in Cent ab dem Grundton (Grundton = 0).
    private static readonly double[][] TemperamentCents =
    [
        [0, 100, 200, 300, 400, 500, 600, 700, 800, 900, 1000, 1100],
        [0, 90.225, 192.18, 294.135, 390.225, 498.045, 588.27, 696.09, 792.18, 888.27, 996.09, 1092.18],
        [0, 90.225, 193.157, 294.135, 386.314, 498.045, 590.224, 696.578, 792.18, 889.735, 996.09, 1088.269],
        [0, 94.135, 196.09, 298.045, 392.18, 501.955, 592.18, 698.045, 796.09, 894.135, 1000, 1090.225],
        [0, 76.049, 193.157, 310.265, 386.314, 503.422, 579.471, 696.578, 772.627, 889.735, 1006.843, 1082.892],
        [0, 113.685, 203.91, 294.135, 407.82, 498.045, 611.73, 701.955, 815.64, 905.865, 996.09, 1109.775],
        [0, 111.731, 203.91, 315.641, 386.314, 498.045, 590.224, 701.955, 813.686, 884.359, 1017.596, 1088.269],
        [0, 111.731, 203.91, 315.641, 386.314, 498.045, 590.224, 701.955, 813.686, 884.359, 996.09, 1088.269],
    ];

    /// <summary>Abweichung der Temperatur von gleichstufig in Cent für eine Note (A bleibt bei 0).</summary>
    public static double TemperamentOffsetCents(KeysTemperament temperament, int root, int noteNumber)
    {
        double[] table = TemperamentCents[Math.Clamp((int)temperament, 0, TemperamentCents.Length - 1)];
        static double Offset(double[] cents, int root, int pitchClass)
        {
            int degree = ((pitchClass - root) % 12 + 12) % 12;
            return cents[degree] - (degree * 100.0);
        }

        return Offset(table, root, ((noteNumber % 12) + 12) % 12) - Offset(table, root, 9);
    }

    /// <summary>Spreizung in Cent (Railsback-Kurve): A0 rund −30 ct, C8 rund +32 ct, Mitte unverändert.</summary>
    public static double StretchCents(int noteNumber, double amount)
    {
        double cents = noteNumber >= 69
            ? 32.0 * Math.Pow((noteNumber - 69) / 39.0, 2.0)
            : -30.0 * Math.Pow((69 - noteNumber) / 48.0, 2.2);
        return cents * Math.Clamp(amount, 0.0, 1.0);
    }

    /// <summary>
    /// Frequenz und Pegel jeder MIDI-Note (0 … 127) für eine Schicht; die Oktavlage verschiebt die gespielte Note,
    /// Stimmung und Pegel je Taste folgen der klingenden Taste. Läuft ohne Speicheranlage (Audio-Thread).
    /// </summary>
    public static void Compute(KeysParameters parameters, int octave, Span<double> frequenciesHz, Span<double> gains)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        for (int noteNumber = 0; noteNumber < 128; noteNumber++)
        {
            int sounding = Math.Clamp(noteNumber + (octave * 12), 0, 127);
            int keyIndex = Math.Clamp(sounding - KeysParameters.FirstKey, 0, KeysParameters.KeyCount - 1);
            double cents = TemperamentOffsetCents(parameters.Temperament, parameters.TemperamentRoot, sounding)
                + StretchCents(sounding, parameters.StretchTuning)
                + parameters.KeyTuningCents[keyIndex];
            frequenciesHz[noteNumber] = parameters.ConcertPitchHz * Math.Pow(2.0, ((sounding - 69) / 12.0) + (cents / 1_200.0));
            gains[noteNumber] = Math.Pow(10.0, parameters.KeyVolumeDecibels[keyIndex] / 20.0);
        }
    }
}

/// <summary>Speichert Klänge der AF Keys als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class KeysSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afkeys1:{…}“).</summary>
    public const string Prefix = "afkeys1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(KeysParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, KeysJsonContext.Default.KeysParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Keys-Klang.</summary>
    public static KeysParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), KeysJsonContext.Default.KeysParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(KeysParameters))]
internal sealed partial class KeysJsonContext : JsonSerializerContext;
