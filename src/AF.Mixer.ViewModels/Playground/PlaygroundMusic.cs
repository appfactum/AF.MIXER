using System.Globalization;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Eine Zeile der Spielfläche oder des Sequenz-Editors: Note, Name, ob sie zum Akkord gehört.</summary>
/// <param name="NoteNumber">MIDI-Note.</param>
/// <param name="Name">Anzeigename (Notenname oder Schlagzeugklang).</param>
/// <param name="IsRoot">Grundton der Tonart.</param>
public sealed record PlaygroundPitch(int NoteNumber, string Name, bool IsRoot);

/// <summary>
/// Musik-Hilfen des Spielplatzes: Tonleiter der Projekt-Tonart, Akkorde der Akkordfolge, Notennamen, Schlagzeugklänge.
/// Alles bleibt in der Tonart – auf dem Spielplatz gibt es keinen falschen Ton.
/// </summary>
public static class PlaygroundMusic
{
    /// <summary>Anzahl der Tasten der Spielfläche (zwei Oktaven und der Grundton darüber).</summary>
    public const int SurfaceKeyCount = 15;

    private static readonly int[] MajorSteps = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorSteps = [0, 2, 3, 5, 7, 8, 10];
    private static readonly string[] GermanNames = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B", "H"];
    private static readonly string[] EnglishNames = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B"];

    /// <summary>Schlagzeugklänge (General-MIDI-Noten, wie in der Loop-Bibliothek) mit deutschem und englischem Namen.</summary>
    public static IReadOnlyList<(int Note, string English, string German)> DrumVoices { get; } =
    [
        (36, "Kick", "Bassdrum"),
        (38, "Snare", "Snare"),
        (39, "Clap", "Clap"),
        (37, "Rim", "Rim"),
        (42, "Hi-hat", "Hi-Hat"),
        (46, "Open hat", "Hi-Hat offen"),
        (44, "Foot hat", "Fuß-Hat"),
        (41, "Low tom", "Tom tief"),
        (45, "Mid tom", "Tom mittel"),
        (48, "High tom", "Tom hoch"),
        (49, "Crash", "Crash"),
        (51, "Ride", "Ride"),
        (54, "Tambourine", "Tamburin"),
        (56, "Cowbell", "Kuhglocke"),
        (52, "China", "China"),
    ];

    /// <summary>Halbtöne der Tonleiter ab Grundton.</summary>
    public static IReadOnlyList<int> ScaleSteps(bool isMinor) => isMinor ? MinorSteps : MajorSteps;

    /// <summary>Notenname ohne Oktave (deutsch mit H und B).</summary>
    public static string NoteName(int noteNumber, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string[] names = culture.TwoLetterISOLanguageName == "de" ? GermanNames : EnglishNames;
        return names[((noteNumber % 12) + 12) % 12];
    }

    /// <summary>Name der Tonart („a-Moll“, „C-Dur“ bzw. „A minor“).</summary>
    public static string KeyName(int rootPitchClass, bool isMinor, CultureInfo culture)
    {
        string root = NoteName(rootPitchClass, culture);
        return culture.TwoLetterISOLanguageName == "de"
            ? (isMinor ? root.ToLowerInvariant() + "-Moll" : root + "-Dur")
            : root + (isMinor ? " minor" : " major");
    }

    /// <summary>Halbtöne des Akkord-Grundtons einer Stufe relativ zum Grundton der Tonart (−5 … +6, kleine Sprünge).</summary>
    public static int ChordOffset(int degree, bool isMinor)
    {
        IReadOnlyList<int> steps = ScaleSteps(isMinor);
        int offset = steps[((degree % 7) + 7) % 7];
        return offset > 6 ? offset - 12 : offset;
    }

    /// <summary>Tonklassen (0–11) des Dreiklangs einer Stufe.</summary>
    public static IReadOnlyList<int> ChordPitchClasses(int rootPitchClass, bool isMinor, int degree)
    {
        IReadOnlyList<int> steps = ScaleSteps(isMinor);
        int first = ((degree % 7) + 7) % 7;
        return [.. new[] { first, first + 2, first + 4 }.Select(step => (rootPitchClass + steps[step % 7]) % 12)];
    }

    /// <summary>Akkordname einer Stufe („Am“, „F“, „G“, „H°“).</summary>
    public static string ChordName(int rootPitchClass, bool isMinor, int degree, CultureInfo culture)
    {
        IReadOnlyList<int> classes = ChordPitchClasses(rootPitchClass, isMinor, degree);
        int third = ((classes[1] - classes[0]) + 12) % 12;
        int fifth = ((classes[2] - classes[0]) + 12) % 12;
        string name = NoteName(classes[0], culture);
        return fifth == 6 ? name + "°" : third == 3 ? name + "m" : name;
    }

    /// <summary>Unterster Ton der Spielfläche für ein Instrument (Bass tiefer, Melodie höher).</summary>
    public static int SurfaceBaseNote(InstrumentKind kind, int rootPitchClass, bool isBass)
    {
        int octaveStart = isBass ? 36 : kind is InstrumentKind.Poly or InstrumentKind.Organ or InstrumentKind.Keys ? 48 : 60;
        return octaveStart + rootPitchClass;
    }

    /// <summary>Die Töne der Spielfläche: zwei Oktaven der Tonleiter ab <paramref name="baseNote"/> und der Grundton darüber.</summary>
    public static IReadOnlyList<PlaygroundPitch> ScalePitches(int baseNote, int rootPitchClass, bool isMinor, CultureInfo culture, int count = SurfaceKeyCount)
    {
        IReadOnlyList<int> steps = ScaleSteps(isMinor);
        List<PlaygroundPitch> pitches = [];
        for (int index = 0; index < count; index++)
        {
            int note = baseNote + ((index / 7) * 12) + steps[index % 7];
            pitches.Add(new PlaygroundPitch(Math.Clamp(note, 0, 127), NoteName(note, culture), ((note % 12) + 12) % 12 == rootPitchClass));
        }

        return pitches;
    }

    /// <summary>Die Schlagzeugklänge als Zeilen.</summary>
    public static IReadOnlyList<PlaygroundPitch> DrumPitches(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        bool isGerman = culture.TwoLetterISOLanguageName == "de";
        return [.. DrumVoices.Select((voice, index) => new PlaygroundPitch(voice.Note, isGerman ? voice.German : voice.English, index == 0))];
    }

    /// <summary>True, wenn die Note zur Tonleiter gehört.</summary>
    public static bool IsInScale(int noteNumber, int rootPitchClass, bool isMinor)
        => ScaleSteps(isMinor).Contains((((noteNumber - rootPitchClass) % 12) + 12) % 12);
}
