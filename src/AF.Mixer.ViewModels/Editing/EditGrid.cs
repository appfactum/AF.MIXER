namespace AF.Mixer.ViewModels.Editing;

/// <summary>Eine Rasterauflösung für das Einrasten von Noten und Clips.</summary>
/// <param name="Label">Anzeige („1/16“, „1/8T“).</param>
/// <param name="LengthBeats">Länge einer Rastereinheit in Schlägen (Viertelnoten).</param>
public sealed record GridDivision(string Label, double LengthBeats)
{
    /// <inheritdoc />
    public override string ToString() => Label;
}

/// <summary>Raster, Einrasten und Tonleitern – reine Rechenfunktionen, ohne Oberfläche.</summary>
public static class EditGrid
{
    private const double SnapTolerance = 1e-9;

    private static readonly int[] MajorScaleSteps = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] NaturalMinorScaleSteps = [0, 2, 3, 5, 7, 8, 10];

    /// <summary>Auswählbare Rasterauflösungen, von grob nach fein, Triolen am Ende.</summary>
    public static IReadOnlyList<GridDivision> Divisions { get; } =
    [
        new("1/1", 4.0),
        new("1/2", 2.0),
        new("1/4", 1.0),
        new("1/8", 0.5),
        new("1/16", 0.25),
        new("1/32", 0.125),
        new("1/8T", 1.0 / 3.0),
        new("1/16T", 1.0 / 6.0),
    ];

    /// <summary>Standardraster für den Piano-Roll-Editor (1/16).</summary>
    public static GridDivision DefaultDivision => Divisions[4];

    /// <summary>Rundet auf die nächste Rasterlinie.</summary>
    public static double SnapToNearest(double beatPosition, double gridBeats)
        => gridBeats <= 0 ? beatPosition : Math.Round(beatPosition / gridBeats) * gridBeats;

    /// <summary>Rundet auf die Rasterlinie links davon (zum Setzen von Noten unter dem Mauszeiger).</summary>
    public static double SnapDown(double beatPosition, double gridBeats)
        => gridBeats <= 0 ? beatPosition : Math.Floor((beatPosition / gridBeats) + SnapTolerance) * gridBeats;

    /// <summary>Rundet auf die Rasterlinie rechts davon.</summary>
    public static double SnapUp(double beatPosition, double gridBeats)
        => gridBeats <= 0 ? beatPosition : Math.Ceiling((beatPosition / gridBeats) - SnapTolerance) * gridBeats;

    /// <summary>
    /// Sinnvolles Raster für Clips im Arrangement, abhängig vom Zoom: weit herausgezoomt ganze Takte,
    /// nah herangezoomt Schläge oder Sechzehntel.
    /// </summary>
    public static double ArrangementSnapBeats(double pixelsPerBeat, int beatsPerBar)
    {
        if (pixelsPerBeat >= 96.0)
        {
            return 0.25;
        }

        return pixelsPerBeat >= 24.0 ? 1.0 : Math.Max(1, beatsPerBar);
    }

    /// <summary>True, wenn die Note zur Tonart gehört (Dur oder natürliches Moll).</summary>
    public static bool IsInScale(int noteNumber, int keyRootPitchClass, bool isMinor)
    {
        int stepAboveRoot = ((noteNumber - keyRootPitchClass) % 12 + 12) % 12;
        return Array.IndexOf(isMinor ? NaturalMinorScaleSteps : MajorScaleSteps, stepAboveRoot) >= 0;
    }

    /// <summary>Nächster Ton der Tonart; bei gleichem Abstand der tiefere.</summary>
    public static int NearestScaleNote(int noteNumber, int keyRootPitchClass, bool isMinor)
    {
        for (int distance = 0; distance < 12; distance++)
        {
            if (noteNumber - distance >= 0 && IsInScale(noteNumber - distance, keyRootPitchClass, isMinor))
            {
                return noteNumber - distance;
            }

            if (noteNumber + distance <= 127 && IsInScale(noteNumber + distance, keyRootPitchClass, isMinor))
            {
                return noteNumber + distance;
            }
        }

        return noteNumber;
    }

    /// <summary>
    /// Verschiebt eine Note um <paramref name="scaleSteps"/> Tonleiterstufen (bei Tonart-Sperre) –
    /// so bleibt eine Melodie beim Verschieben in der Tonart.
    /// </summary>
    public static int MoveByScaleSteps(int noteNumber, int scaleSteps, int keyRootPitchClass, bool isMinor)
    {
        int currentNote = NearestScaleNote(noteNumber, keyRootPitchClass, isMinor);
        int direction = Math.Sign(scaleSteps);
        for (int stepCount = 0; stepCount < Math.Abs(scaleSteps); stepCount++)
        {
            int candidateNote = currentNote + direction;
            while (candidateNote is >= 0 and <= 127 && !IsInScale(candidateNote, keyRootPitchClass, isMinor))
            {
                candidateNote += direction;
            }

            if (candidateNote is < 0 or > 127)
            {
                break;
            }

            currentNote = candidateNote;
        }

        return currentNote;
    }

    /// <summary>Name einer Note in wissenschaftlicher Schreibweise (60 = C4); deutsch mit H statt B.</summary>
    public static string NoteName(int noteNumber, CultureInfo culture)
    {
        bool isGerman = culture.TwoLetterISOLanguageName == "de";
        string[] pitchNames = isGerman
            ? ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "B", "H"]
            : ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
        int octaveNumber = (noteNumber / 12) - 1;
        return pitchNames[noteNumber % 12] + octaveNumber.ToString(CultureInfo.InvariantCulture);
    }
}
