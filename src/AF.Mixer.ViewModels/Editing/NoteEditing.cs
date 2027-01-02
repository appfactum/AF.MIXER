using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>Ein Ton in der Zwischenablage der Piano-Roll.</summary>
/// <param name="OffsetBeats">Abstand vom Anfang des kopierten Bereichs.</param>
/// <param name="Note">Kopie mit allen Werten.</param>
public sealed record NoteClipboardEntry(double OffsetBeats, NoteDefinition Note);

/// <summary>Programmweite Zwischenablage für Noten: Einfügen geht auch in einen anderen Clip oder eine andere Spur.</summary>
public static class NoteClipboard
{
    /// <summary>Kopierte Noten (leer = nichts kopiert).</summary>
    public static IReadOnlyList<NoteClipboardEntry> Notes { get; private set; } = [];

    /// <summary>Länge des kopierten Bereichs in Schlägen (mehrmals einfügen reiht so weit auseinander).</summary>
    public static double SpanBeats { get; private set; }

    /// <summary>Wo der kopierte Bereich in seinem Clip begann.</summary>
    public static double OriginBeat { get; private set; }

    /// <summary>Legt Noten in die Zwischenablage.</summary>
    /// <param name="notes">Noten.</param>
    /// <param name="spanBeats">Länge des Bereichs.</param>
    /// <param name="originBeat">Beginn des Bereichs im Clip.</param>
    public static void Set(IReadOnlyList<NoteClipboardEntry> notes, double spanBeats, double originBeat)
    {
        Notes = notes;
        SpanBeats = spanBeats;
        OriginBeat = originBeat;
    }
}

/// <summary>
/// Befehle für ausgewählte Noten (Legato, Teilen, Zusammenfügen, Strumming …), ohne Oberfläche. Jeder Befehl ändert die
/// übergebenen Noten des Clips und gibt zurück, welche danach ausgewählt sind.
/// </summary>
public static class NoteEditing
{
    /// <summary>Kürzeste Note, die ein Befehl übrig lässt.</summary>
    public const double MinimumLengthBeats = 1.0 / 32.0;

    /// <summary>Noten, die so nah beieinander beginnen, gelten als Akkord.</summary>
    private const double ChordToleranceBeats = 0.03;

    /// <summary>Verlängert oder kürzt jede Note bis zum Beginn der nächsten; Akkorde bleiben zusammen, der letzte bleibt gleich.</summary>
    public static IReadOnlyList<NoteDefinition> Legato(IReadOnlyList<NoteDefinition> notes)
    {
        List<List<NoteDefinition>> chords = groupChords(notes);
        for (int chordIndex = 0; chordIndex < chords.Count - 1; chordIndex++)
        {
            double nextStartBeat = chords[chordIndex + 1][0].StartBeat;
            foreach (NoteDefinition note in chords[chordIndex])
            {
                note.LengthBeats = Math.Max(MinimumLengthBeats, nextStartBeat - note.StartBeat);
            }
        }

        return notes;
    }

    /// <summary>Rundet die Längen auf das Raster (mindestens eine Rasterlänge).</summary>
    public static IReadOnlyList<NoteDefinition> SnapLengths(IReadOnlyList<NoteDefinition> notes, double gridBeats)
    {
        ArgumentNullException.ThrowIfNull(notes);
        foreach (NoteDefinition note in notes)
        {
            note.LengthBeats = Math.Max(gridBeats, EditGrid.SnapToNearest(note.LengthBeats, gridBeats));
        }

        return notes;
    }

    /// <summary>Kürzt Noten, die in die nächste gleicher Tonhöhe hineinragen; doppelt liegende fallen weg.</summary>
    public static IReadOnlyList<NoteDefinition> RemoveOverlaps(MidiClipDefinition clip, IReadOnlyList<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(clip);
        HashSet<NoteDefinition> removedNotes = [];
        foreach (IGrouping<int, NoteDefinition> pitchGroup in notes.GroupBy(note => note.NoteNumber))
        {
            NoteDefinition? previousNote = null;
            foreach (NoteDefinition note in pitchGroup.OrderBy(note => note.StartBeat))
            {
                if (previousNote is not null && note.StartBeat - previousNote.StartBeat < MinimumLengthBeats)
                {
                    previousNote.LengthBeats = Math.Max(previousNote.LengthBeats, note.LengthBeats);
                    removedNotes.Add(note);
                    continue;
                }

                if (previousNote is not null)
                {
                    previousNote.LengthBeats = Math.Min(previousNote.LengthBeats, note.StartBeat - previousNote.StartBeat);
                }

                previousNote = note;
            }
        }

        clip.Notes.RemoveAll(removedNotes.Contains);
        return [.. notes.Where(note => !removedNotes.Contains(note))];
    }

    /// <summary>Teilt jede Note in gleich lange Stücke; zu kurze Noten bleiben ganz.</summary>
    public static IReadOnlyList<NoteDefinition> Split(MidiClipDefinition clip, IReadOnlyList<NoteDefinition> notes, int partCount)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(notes);
        List<NoteDefinition> selection = [];
        foreach (NoteDefinition note in notes)
        {
            selection.Add(note);
            double partLength = note.LengthBeats / partCount;
            if (partLength < MinimumLengthBeats)
            {
                continue;
            }

            note.LengthBeats = partLength;
            List<NoteExpressionPoint>? expression = note.Expression;
            note.Expression = ClipExpression.Part(expression, 0.0, partLength);
            for (int partIndex = 1; partIndex < partCount; partIndex++)
            {
                NoteDefinition part = note.Clone();
                part.StartBeat = note.StartBeat + (partIndex * partLength);
                part.Expression = ClipExpression.Part(expression, partIndex * partLength, partLength);
                clip.Notes.Add(part);
                selection.Add(part);
            }
        }

        return selection;
    }

    /// <summary>Fügt die Noten jeder Tonhöhe zu einer zusammen (vom ersten Beginn bis zum letzten Ende).</summary>
    public static IReadOnlyList<NoteDefinition> Join(MidiClipDefinition clip, IReadOnlyList<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(clip);
        List<NoteDefinition> selection = [];
        HashSet<NoteDefinition> removedNotes = [];
        foreach (IGrouping<int, NoteDefinition> pitchGroup in notes.GroupBy(note => note.NoteNumber))
        {
            NoteDefinition firstNote = pitchGroup.MinBy(note => note.StartBeat)!;
            firstNote.LengthBeats = pitchGroup.Max(note => note.StartBeat + note.LengthBeats) - firstNote.StartBeat;
            selection.Add(firstNote);
            removedNotes.UnionWith(pitchGroup.Where(note => !ReferenceEquals(note, firstNote)));
        }

        clip.Notes.RemoveAll(removedNotes.Contains);
        return selection;
    }

    /// <summary>True, wenn sich etwas zusammenfügen lässt (zwei Noten gleicher Tonhöhe).</summary>
    public static bool CanJoin(IEnumerable<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        HashSet<int> seenPitches = [];
        return notes.Any(note => !seenPitches.Add(note.NoteNumber));
    }

    /// <summary>Schlägt Akkorde wie auf der Gitarre an: Die Töne setzen kurz nacheinander ein, ihr Ende bleibt.</summary>
    /// <param name="notes">Noten.</param>
    /// <param name="stepBeats">Abstand zwischen zwei Tönen.</param>
    /// <param name="isUpward">True: vom tiefsten zum höchsten Ton.</param>
    public static IReadOnlyList<NoteDefinition> Strum(IReadOnlyList<NoteDefinition> notes, double stepBeats, bool isUpward)
    {
        foreach (List<NoteDefinition> chord in groupChords(notes))
        {
            double chordStartBeat = chord[0].StartBeat;
            int toneIndex = 0;
            foreach (NoteDefinition note in isUpward ? chord.OrderBy(note => note.NoteNumber) : chord.OrderByDescending(note => note.NoteNumber))
            {
                double endBeat = note.StartBeat + note.LengthBeats;
                note.StartBeat = Math.Min(chordStartBeat + (toneIndex * stepBeats), endBeat - MinimumLengthBeats);
                note.LengthBeats = endBeat - note.StartBeat;
                toneIndex++;
            }
        }

        return notes;
    }

    /// <summary>Zieht jede Note auf den nächsten Ton der Tonart.</summary>
    public static IReadOnlyList<NoteDefinition> SnapToScale(IReadOnlyList<NoteDefinition> notes, int keyRootPitchClass, bool isMinor)
    {
        ArgumentNullException.ThrowIfNull(notes);
        foreach (NoteDefinition note in notes)
        {
            note.NoteNumber = EditGrid.NearestScaleNote(note.NoteNumber, keyRootPitchClass, isMinor);
        }

        return notes;
    }

    /// <summary>Spiegelt die Noten in der Zeit: Die letzte kommt zuerst, der Bereich bleibt gleich.</summary>
    public static IReadOnlyList<NoteDefinition> Reverse(IReadOnlyList<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        if (notes.Count > 0)
        {
            double mirrorSum = notes.Min(note => note.StartBeat) + notes.Max(note => note.StartBeat + note.LengthBeats);
            foreach (NoteDefinition note in notes)
            {
                note.StartBeat = Math.Max(0.0, mirrorSum - note.StartBeat - note.LengthBeats);
            }
        }

        return notes;
    }

    // Noten nach Einsatz gruppiert: was (fast) gleichzeitig beginnt, ist ein Akkord.
    private static List<List<NoteDefinition>> groupChords(IReadOnlyList<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        List<List<NoteDefinition>> chords = [];
        foreach (NoteDefinition note in notes.OrderBy(note => note.StartBeat))
        {
            if (chords.Count > 0 && note.StartBeat - chords[^1][0].StartBeat <= ChordToleranceBeats)
            {
                chords[^1].Add(note);
            }
            else
            {
                chords.Add([note]);
            }
        }

        return chords;
    }
}
