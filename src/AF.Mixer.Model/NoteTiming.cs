namespace AF.Mixer.Model;

/// <summary>
/// Wann und wie eine Note tatsächlich erklingt: Swing des Clips, Wirbel, Wahrscheinlichkeit, Stumm und Solo.
/// Gemeinsam für Wiedergabe, Launcher und Export, damit alles gleich klingt. Ohne Speicheranforderung (Echtzeit-tauglich).
/// </summary>
public static class NoteTiming
{
    /// <summary>Swing ohne Verschiebung.</summary>
    public const double StraightSwingPercent = 50.0;

    /// <summary>Größter Swing.</summary>
    public const double MaximumSwingPercent = 75.0;

    /// <summary>Größte Zahl an Schlägen eines Wirbels.</summary>
    public const int MaximumRepeats = 4;

    private const double SixteenthBeats = 0.25;
    private const double SwingTolerance = 1.0 / 48.0;

    /// <summary>Beginn der Note relativ zum Clip nach Swing der Zeile oder des Clips (gerade Sechzehntel dazwischen rücken nach hinten).</summary>
    public static double PlayedStartBeat(MidiClipDefinition clip, NoteDefinition note)
    {
        double swingPercent = Math.Clamp(DrumRows.SwingPercent(clip, note.NoteNumber), StraightSwingPercent, MaximumSwingPercent);
        if (swingPercent <= StraightSwingPercent + 1e-9)
        {
            return note.StartBeat;
        }

        double sixteenthIndex = Math.Round(note.StartBeat / SixteenthBeats);
        bool isOffSixteenth = ((long)sixteenthIndex & 1L) == 1L;
        if (!isOffSixteenth || Math.Abs(note.StartBeat - (sixteenthIndex * SixteenthBeats)) > SwingTolerance)
        {
            return note.StartBeat;
        }

        // 50 % = gerade (0,25), 66,7 % = Triole (1/3), 75 % = punktiert (0,375) innerhalb einer Achtel.
        double swingOffsetBeats = ((swingPercent - StraightSwingPercent) / 100.0) * 2.0 * 0.25;
        return note.StartBeat + swingOffsetBeats;
    }

    /// <summary>Anzahl der Schläge (Wirbel, mindestens 1).</summary>
    public static int RepeatCount(NoteDefinition note) => Math.Clamp(note.Repeats, 1, MaximumRepeats);

    /// <summary>
    /// True, wenn die Note an dieser Stelle erklingt: nicht stumm, im Solo (falls eines aktiv ist) und – bei
    /// Wahrscheinlichkeit unter 1 – nach einem festen Würfelwurf aus Position, Notennummer und Durchlauf.
    /// </summary>
    public static bool Sounds(MidiClipDefinition clip, NoteDefinition note, double absoluteStartBeat, long passIndex = 0)
    {
        if (note.IsMuted || (clip.SoloNoteNumbers.Count > 0 && !clip.SoloNoteNumbers.Contains(note.NoteNumber)))
        {
            return false;
        }

        if (note.Probability >= 1.0 - 1e-9)
        {
            return true;
        }

        if (note.Probability <= 0.0)
        {
            return false;
        }

        return DiceRoll(absoluteStartBeat, note.NoteNumber, passIndex) < note.Probability;
    }

    // Fester Wurf 0 … 1: dieselbe Note an derselben Stelle klingt bei jeder Wiedergabe und beim Export gleich.
    private static double DiceRoll(double absoluteStartBeat, int noteNumber, long passIndex)
    {
        ulong hash = (ulong)(long)Math.Round(absoluteStartBeat * 960.0);
        hash ^= (ulong)noteNumber * 0x9E3779B97F4A7C15UL;
        hash ^= (ulong)passIndex * 0xC2B2AE3D27D4EB4FUL;
        hash ^= hash >> 33;
        hash *= 0xFF51AFD7ED558CCDUL;
        hash ^= hash >> 33;
        hash *= 0xC4CEB9FE1A85EC53UL;
        hash ^= hash >> 33;
        return (hash >> 11) * (1.0 / (1UL << 53));
    }
}
