namespace AF.Mixer.ViewModels.Editing;

/// <summary>Akkord mit Grundton, Art und Stufe in der Tonart.</summary>
/// <param name="RootPitchClass">Grundton 0 (C) … 11.</param>
/// <param name="Quality">Art.</param>
/// <param name="Degree">Stufe 1 … 7 in der Tonart, 0 wenn leiterfremd.</param>
public sealed record Chord(int RootPitchClass, ChordQuality Quality, int Degree)
{
    /// <summary>Intervalle über dem Grundton.</summary>
    public IReadOnlyList<int> Intervals => ChordTheory.IntervalsOf(Quality);

    /// <summary>Name („Am“, „G7“, „F“) in der Notation der Sprache (deutsch: H statt B).</summary>
    public string Name(CultureInfo culture) => ChordTheory.PitchClassName(RootPitchClass, culture) + ChordTheory.QualitySuffix(Quality);

    /// <summary>Stufe als römische Ziffer („vi“, „V7“); leer ohne Stufe.</summary>
    public string RomanNumeral => Degree == 0 ? string.Empty : ChordTheory.Roman(Degree, Quality);

    /// <summary>MIDI-Noten in enger Lage um <paramref name="centerNote"/>.</summary>
    public IReadOnlyList<int> Voicing(int centerNote = 54)
    {
        int rootNote = centerNote - (((centerNote - RootPitchClass) % 12) + 12) % 12;
        if (centerNote - rootNote > 6)
        {
            rootNote += 12;
        }

        return [.. Intervals.Select(interval => Math.Clamp(rootNote + interval, 0, 127))];
    }
}

/// <summary>Akkordarten.</summary>
public enum ChordQuality
{
    /// <summary>Dur.</summary>
    Major,

    /// <summary>Moll.</summary>
    Minor,

    /// <summary>Vermindert.</summary>
    Diminished,

    /// <summary>Übermäßig.</summary>
    Augmented,

    /// <summary>Sus2.</summary>
    Suspended2,

    /// <summary>Sus4.</summary>
    Suspended4,

    /// <summary>Dominantseptakkord.</summary>
    Dominant7,

    /// <summary>Großer Septakkord.</summary>
    Major7,

    /// <summary>Moll-Septakkord.</summary>
    Minor7,

    /// <summary>Halbvermindert.</summary>
    HalfDiminished7,

    /// <summary>Powerchord (Grundton, Quinte, Oktave).</summary>
    Power,
}

/// <summary>Akkord-Erkennung, leitereigene Akkorde und Vorschläge für die nächste Harmonie.</summary>
public static class ChordTheory
{
    private static readonly int[] MajorScale = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorScale = [0, 2, 3, 5, 7, 8, 10];
    private static readonly string[] FlatNamesGerman = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B", "H"];
    private static readonly string[] FlatNamesEnglish = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B"];

    // Häufige Fortschreitungen nach Stufe (Dur und Moll), stärkste zuerst.
    private static readonly Dictionary<int, int[]> MajorFollowers = new()
    {
        [1] = [4, 5, 6, 2],
        [2] = [5, 4, 7],
        [3] = [6, 4],
        [4] = [5, 1, 2],
        [5] = [1, 6, 4],
        [6] = [4, 2, 5],
        [7] = [1, 3],
    };

    private static readonly Dictionary<int, int[]> MinorFollowers = new()
    {
        [1] = [6, 4, 7, 3],
        [2] = [5, 7],
        [3] = [6, 7, 4],
        [4] = [5, 1, 7],
        [5] = [1, 6],
        [6] = [3, 7, 4],
        [7] = [3, 1],
    };

    /// <summary>Intervalle einer Akkordart.</summary>
    public static IReadOnlyList<int> IntervalsOf(ChordQuality quality) => quality switch
    {
        ChordQuality.Major => [0, 4, 7],
        ChordQuality.Minor => [0, 3, 7],
        ChordQuality.Diminished => [0, 3, 6],
        ChordQuality.Augmented => [0, 4, 8],
        ChordQuality.Suspended2 => [0, 2, 7],
        ChordQuality.Suspended4 => [0, 5, 7],
        ChordQuality.Dominant7 => [0, 4, 7, 10],
        ChordQuality.Major7 => [0, 4, 7, 11],
        ChordQuality.Minor7 => [0, 3, 7, 10],
        ChordQuality.HalfDiminished7 => [0, 3, 6, 10],
        _ => [0, 7, 12],
    };

    /// <summary>Zusatz zum Grundton („m“, „7“, „maj7“).</summary>
    public static string QualitySuffix(ChordQuality quality) => quality switch
    {
        ChordQuality.Major => string.Empty,
        ChordQuality.Minor => "m",
        ChordQuality.Diminished => "°",
        ChordQuality.Augmented => "+",
        ChordQuality.Suspended2 => "sus2",
        ChordQuality.Suspended4 => "sus4",
        ChordQuality.Dominant7 => "7",
        ChordQuality.Major7 => "maj7",
        ChordQuality.Minor7 => "m7",
        ChordQuality.HalfDiminished7 => "ø7",
        _ => "5",
    };

    /// <summary>Name einer Tonhöhenklasse (deutsch: H und B).</summary>
    public static string PitchClassName(int pitchClass, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        int normalized = ((pitchClass % 12) + 12) % 12;
        return culture.TwoLetterISOLanguageName == "de" ? FlatNamesGerman[normalized] : FlatNamesEnglish[normalized];
    }

    /// <summary>Römische Stufe (groß für Dur, klein für Moll und vermindert).</summary>
    public static string Roman(int degree, ChordQuality quality)
    {
        string[] numerals = ["I", "II", "III", "IV", "V", "VI", "VII"];
        string numeral = numerals[Math.Clamp(degree, 1, 7) - 1];
        bool isMinorLike = quality is ChordQuality.Minor or ChordQuality.Minor7 or ChordQuality.Diminished or ChordQuality.HalfDiminished7;
        string text = isMinorLike ? numeral.ToLowerInvariant() : numeral;
        return text + quality switch
        {
            ChordQuality.Diminished => "°",
            ChordQuality.HalfDiminished7 => "ø7",
            ChordQuality.Dominant7 or ChordQuality.Minor7 => "7",
            ChordQuality.Major7 => "maj7",
            _ => string.Empty,
        };
    }

    /// <summary>Leitertöne der Tonart (Tonhöhenklassen).</summary>
    public static IReadOnlyList<int> ScalePitchClasses(int keyRootPitchClass, bool isMinor)
        => [.. (isMinor ? MinorScale : MajorScale).Select(step => (keyRootPitchClass + step) % 12)];

    /// <summary>Die sieben leitereigenen Dreiklänge (oder Vierklänge).</summary>
    public static IReadOnlyList<Chord> DiatonicChords(int keyRootPitchClass, bool isMinor, bool withSevenths = false)
    {
        int[] scale = isMinor ? MinorScale : MajorScale;
        List<Chord> chords = [];
        for (int degreeIndex = 0; degreeIndex < 7; degreeIndex++)
        {
            int root = scale[degreeIndex];
            int third = (scale[(degreeIndex + 2) % 7] - root + 12) % 12;
            int fifth = (scale[(degreeIndex + 4) % 7] - root + 12) % 12;
            int seventh = (scale[(degreeIndex + 6) % 7] - root + 12) % 12;
            ChordQuality quality = (third, fifth, withSevenths ? seventh : -1) switch
            {
                (4, 7, -1) => ChordQuality.Major,
                (3, 7, -1) => ChordQuality.Minor,
                (3, 6, -1) => ChordQuality.Diminished,
                (4, 8, -1) => ChordQuality.Augmented,
                (4, 7, 11) => ChordQuality.Major7,
                (4, 7, 10) => ChordQuality.Dominant7,
                (3, 7, 10) => ChordQuality.Minor7,
                (3, 6, 10) => ChordQuality.HalfDiminished7,
                (3, 7, _) => ChordQuality.Minor7,
                (4, 7, _) => ChordQuality.Major7,
                _ => ChordQuality.Major,
            };
            chords.Add(new Chord((keyRootPitchClass + root) % 12, quality, degreeIndex + 1));
        }

        return chords;
    }

    /// <summary>Vorschläge für den nächsten Akkord nach <paramref name="previous"/> (ohne: Tonika, IV, V, vi).</summary>
    public static IReadOnlyList<Chord> SuggestNext(Chord? previous, int keyRootPitchClass, bool isMinor)
    {
        IReadOnlyList<Chord> diatonic = DiatonicChords(keyRootPitchClass, isMinor);
        int[] followerDegrees = previous is { Degree: > 0 } known
            ? (isMinor ? MinorFollowers : MajorFollowers)[known.Degree]
            : isMinor ? [1, 6, 3, 7] : [1, 4, 5, 6];
        return [.. followerDegrees.Select(degree => diatonic[degree - 1])];
    }

    /// <summary>Bekannte Akkordfolge zum Einsetzen (Dur: I–V–vi–IV, Moll: i–VI–III–VII).</summary>
    public static IReadOnlyList<Chord> SuggestProgression(int keyRootPitchClass, bool isMinor)
    {
        IReadOnlyList<Chord> diatonic = DiatonicChords(keyRootPitchClass, isMinor);
        int[] degrees = isMinor ? [1, 6, 3, 7] : [1, 5, 6, 4];
        return [.. degrees.Select(degree => diatonic[degree - 1])];
    }

    /// <summary>
    /// Erkennt einen Akkord aus klingenden Noten. Gewichtet den tiefsten Ton als wahrscheinlichen Grundton.
    /// null, wenn weniger als zwei verschiedene Töne klingen oder nichts passt.
    /// </summary>
    public static Chord? Detect(IEnumerable<int> noteNumbers, int keyRootPitchClass, bool isMinor)
    {
        ArgumentNullException.ThrowIfNull(noteNumbers);
        int[] notes = [.. noteNumbers];
        HashSet<int> pitchClasses = [.. notes.Select(note => note % 12)];
        if (pitchClasses.Count < 2)
        {
            return null;
        }

        int bassPitchClass = notes.Min() % 12;
        Chord? bestChord = null;
        double bestScore = 0.0;
        foreach (ChordQuality quality in Enum.GetValues<ChordQuality>().Where(quality => quality != ChordQuality.Power))
        {
            IReadOnlyList<int> intervals = IntervalsOf(quality);
            for (int root = 0; root < 12; root++)
            {
                HashSet<int> chordTones = [.. intervals.Select(interval => (root + interval) % 12)];
                int matched = pitchClasses.Count(pitchClass => chordTones.Contains(pitchClass));
                int missing = chordTones.Count - chordTones.Count(pitchClasses.Contains);
                int extra = pitchClasses.Count - matched;
                if (matched < 2 || !pitchClasses.Contains(root))
                {
                    continue;
                }

                double score = (matched * 2.0) - (missing * 1.5) - (extra * 1.2) + (root == bassPitchClass ? 1.0 : 0.0) - (intervals.Count > 3 ? 0.3 : 0.0);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestChord = new Chord(root, quality, DegreeOf(root, keyRootPitchClass, isMinor));
                }
            }
        }

        return bestChord;
    }

    /// <summary>Stufe eines Grundtons in der Tonart (0 = leiterfremd).</summary>
    public static int DegreeOf(int rootPitchClass, int keyRootPitchClass, bool isMinor)
    {
        int[] scale = isMinor ? MinorScale : MajorScale;
        int offset = ((rootPitchClass - keyRootPitchClass) % 12 + 12) % 12;
        int index = Array.IndexOf(scale, offset);
        return index < 0 ? 0 : index + 1;
    }

    /// <summary>Leitereigener Akkord auf einem Ton (für den Akkord-Stempel).</summary>
    public static Chord DiatonicChordOn(int noteNumber, int keyRootPitchClass, bool isMinor, bool withSeventh)
    {
        int degree = DegreeOf(noteNumber % 12, keyRootPitchClass, isMinor);
        return degree == 0
            ? new Chord(noteNumber % 12, withSeventh ? ChordQuality.Dominant7 : ChordQuality.Major, 0)
            : DiatonicChords(keyRootPitchClass, isMinor, withSeventh)[degree - 1];
    }

    /// <summary>Name der Tonart („C-Dur“, „A minor“).</summary>
    public static string KeyName(int keyRootPitchClass, bool isMinor, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string root = PitchClassName(keyRootPitchClass, culture);
        return culture.TwoLetterISOLanguageName == "de"
            ? (isMinor ? root.ToLowerInvariant() + "-Moll" : root + "-Dur")
            : root + (isMinor ? " minor" : " major");
    }
}
