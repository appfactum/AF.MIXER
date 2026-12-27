using System.Collections.Concurrent;
using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Vocoder;

/// <summary>Ein mitgelieferter Satz.</summary>
/// <param name="Identifier">Stabile Kennung.</param>
/// <param name="Name">Der gesprochene Text, zum Anzeigen.</param>
public sealed record BuiltInVoiceInfo(string Identifier, LocalizedName Name);

/// <summary>
/// Mitgelieferte Sätze für den Vocoder. Sie sprechen, solange keine eigene Stimme gewählt ist: Jeder Vocoder-Klang ist
/// damit sofort zu hören. Erzeugt mit <c>tools/voices/erzeuge-stimmen.py</c> (µ-Law, 22 050 Hz, mono).
/// </summary>
public static class BuiltInVoices
{
    /// <summary>Satz, der ohne eigene Stimme spricht.</summary>
    public const string DefaultIdentifier = "machine";

    private const double SampleRate = 22_050.0;
    private static readonly ConcurrentDictionary<string, VoiceSample> s_samples = new(StringComparer.Ordinal);

    /// <summary>Alle Sätze, in jeder Sprache der Oberfläche englisch.</summary>
    public static IReadOnlyList<BuiltInVoiceInfo> All { get; } =
    [
        new("machine", new("Welcome to the machine", "Welcome to the machine")),
        new("signal", new("Follow the signal", "Follow the signal")),
        new("electric", new("We are electric", "We are electric")),
        new("count", new("One, two, three, four", "One, two, three, four")),
        new("dance", new("Dance with the machines", "Dance with the machines")),
        new("synthesizer", new("Synthesizer", "Synthesizer")),
        new("stars", new("Silver stars above the city", "Silver stars above the city")),
        new("engine-room", new("Down in the engine room", "Down in the engine room")),
        new("music", new("Music for machines", "Music for machines")),
        new("vowels", new("Vowels A – O – I – U", "Vowels A – O – I – U")),
    ];

    /// <summary>Eingang mit dem Standardsatz.</summary>
    public static VoiceInput DefaultInput { get; } = new() { Sample = Load(DefaultIdentifier) };

    /// <summary>Lädt einen Satz (nicht im Audio-Thread); unbekannte Kennung = Standardsatz.</summary>
    public static VoiceSample Load(string identifier)
        => s_samples.GetOrAdd(All.Any(voice => voice.Identifier == identifier) ? identifier : DefaultIdentifier, decode);

    private static VoiceSample decode(string identifier)
    {
        using Stream stream = typeof(BuiltInVoices).Assembly.GetManifestResourceStream("AF.Mixer.Dsp.Voices." + identifier + ".voice")
            ?? throw new InvalidOperationException($"Voice '{identifier}' is missing.");
        byte[] encoded = new byte[stream.Length];
        stream.ReadExactly(encoded);
        float[] samples = new float[encoded.Length];
        for (int index = 0; index < encoded.Length; index++)
        {
            float value = (sbyte)encoded[index] / 127f;
            samples[index] = MathF.CopySign((MathF.Pow(256f, MathF.Abs(value)) - 1f) / 255f, value);
        }

        return new VoiceSample(samples, SampleRate);
    }
}
