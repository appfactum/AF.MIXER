using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>
/// Bearbeitung von Drum-Mustern direkt am Clip: Schläge verschieben und kopieren, Sounds tauschen, leeren, drehen und
/// Takte wiederholen. Ein Schlag gehört zu dem Schritt, dem sein Beginn am nächsten liegt; seine feine Verschiebung
/// gegenüber dem Raster (Nudge) und alle Werte (Anschlag, Wahrscheinlichkeit, Wirbel, Panorama) bleiben erhalten.
/// Was an einem Zielplatz schon liegt, wird ersetzt – so gibt es je Sound und Schritt nie zwei Schläge.
/// </summary>
public static class DrumPatternEditing
{
    /// <summary>Schritt, zu dem ein Schlag gehört.</summary>
    public static int StepOf(NoteDefinition note, double stepBeats)
    {
        ArgumentNullException.ThrowIfNull(note);
        return (int)Math.Round(note.StartBeat / stepBeats);
    }

    /// <summary>
    /// Verschiebt (oder kopiert) Schläge an neue Plätze (Sound, Schritt). Gibt die verschobenen bzw. neuen Schläge zurück.
    /// </summary>
    /// <param name="clip">Der Clip.</param>
    /// <param name="sources">Die Schläge, die wandern.</param>
    /// <param name="targetOf">Zielplatz je Schlag.</param>
    /// <param name="stepBeats">Länge eines Schritts.</param>
    /// <param name="copy">True = Kopien anlegen, die Quellen bleiben liegen.</param>
    public static List<NoteDefinition> Relocate(
        MidiClipDefinition clip, IReadOnlyCollection<NoteDefinition> sources, Func<NoteDefinition, (int NoteNumber, int Step)> targetOf, double stepBeats, bool copy)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(targetOf);
        List<(NoteDefinition Source, int NoteNumber, int Step, double Offset)> moves = new(sources.Count);
        HashSet<(int NoteNumber, int Step)> targetKeys = [];
        foreach (NoteDefinition source in sources)
        {
            (int noteNumber, int step) = targetOf(source);
            if (step < 0 || !targetKeys.Add((noteNumber, step)))
            {
                continue;
            }

            moves.Add((source, noteNumber, step, source.StartBeat - (StepOf(source, stepBeats) * stepBeats)));
        }

        // Erst kopieren (die Quelle könnte gleich ersetzt werden), dann Zielplätze räumen, dann setzen. Wandernde Schläge
        // selbst bleiben beim Räumen verschont, alles andere auf einem Zielplatz wird ersetzt.
        HashSet<NoteDefinition> movingNotes = copy ? [] : [.. moves.Select(move => move.Source)];
        List<NoteDefinition> placed = new(moves.Count);
        List<NoteDefinition> movedNotes = [.. moves.Select(move => copy ? move.Source.Clone() : move.Source)];
        clip.Notes.RemoveAll(note => !movingNotes.Contains(note) && targetKeys.Contains((note.NoteNumber, StepOf(note, stepBeats))));
        for (int moveIndex = 0; moveIndex < moves.Count; moveIndex++)
        {
            NoteDefinition note = movedNotes[moveIndex];
            note.NoteNumber = moves[moveIndex].NoteNumber;
            note.StartBeat = Math.Max(0.0, (moves[moveIndex].Step * stepBeats) + moves[moveIndex].Offset);
            if (copy)
            {
                clip.Notes.Add(note);
            }

            placed.Add(note);
        }

        DropUnusedConditions(clip, placed);
        return placed;
    }

    /// <summary>Alle Schläge eines Sounds verschieben oder kopieren (vorhandene Schläge im Ziel bleiben, gleiche Schritte werden ersetzt).</summary>
    public static List<NoteDefinition> MoveSound(MidiClipDefinition clip, int sourceNoteNumber, int targetNoteNumber, double stepBeats, bool copy)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (sourceNoteNumber == targetNoteNumber)
        {
            return [];
        }

        List<NoteDefinition> sources = [.. clip.Notes.Where(note => note.NoteNumber == sourceNoteNumber)];
        if (DrumLanes.Find(clip, sourceNoteNumber) is { } sourceLane)
        {
            // In eine leere Zeile zieht das Muster mit seiner Länge um, sonst nur seine Schläge.
            if (DrumLanes.Find(clip, targetNoteNumber) is null && !clip.Notes.Exists(note => note.NoteNumber == targetNoteNumber))
            {
                DrumLanePattern movedLane = sourceLane.Clone();
                renameLane(movedLane, targetNoteNumber);
                clip.DrumLanes!.Add(movedLane);
            }

            if (!copy)
            {
                sourceLane.Hits.Clear();
                sourceLane.Overrides.Clear();
            }
        }

        return Relocate(clip, sources, note => (targetNoteNumber, StepOf(note, stepBeats)), stepBeats, copy);
    }

    /// <summary>Tauscht die Schläge zweier Sounds vollständig.</summary>
    public static void SwapSounds(MidiClipDefinition clip, int firstNoteNumber, int secondNoteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        foreach (NoteDefinition note in clip.Notes)
        {
            if (note.NoteNumber == firstNoteNumber)
            {
                note.NoteNumber = secondNoteNumber;
            }
            else if (note.NoteNumber == secondNoteNumber)
            {
                note.NoteNumber = firstNoteNumber;
            }
        }

        DrumLanePattern? firstLane = DrumLanes.Find(clip, firstNoteNumber);
        DrumLanePattern? secondLane = DrumLanes.Find(clip, secondNoteNumber);
        renameLane(firstLane, secondNoteNumber);
        renameLane(secondLane, firstNoteNumber);
    }

    /// <summary>Entfernt alle Schläge eines Sounds; gibt ihre Zahl zurück.</summary>
    public static int ClearSound(MidiClipDefinition clip, int noteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (DrumLanes.Find(clip, noteNumber) is { } lane)
        {
            lane.Hits.Clear();
            lane.Overrides.Clear();
        }

        return clip.Notes.RemoveAll(note => note.NoteNumber == noteNumber);
    }

    /// <summary>Bedingungen wie „jedes 2. Mal“ gelten nur in Zeilen mit eigener Länge; anderswo fallen sie weg.</summary>
    public static void DropUnusedConditions(MidiClipDefinition clip, IEnumerable<NoteDefinition> notes)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(notes);
        foreach (NoteDefinition note in notes)
        {
            if (note.PassCondition is not null && DrumLanes.Find(clip, note.NoteNumber) is null)
            {
                note.PassCondition = null;
            }
        }
    }

    private static void renameLane(DrumLanePattern? lane, int noteNumber)
    {
        if (lane is null)
        {
            return;
        }

        lane.NoteNumber = noteNumber;
        foreach (NoteDefinition hit in lane.Hits.Concat(lane.Overrides.Select(laneOverride => laneOverride.Hit).OfType<NoteDefinition>()))
        {
            hit.NoteNumber = noteNumber;
        }
    }

    /// <summary>
    /// Dreht das Muster eines Sounds um <paramref name="stepDelta"/> Schritte: Was hinten herausfällt, kommt vorne wieder
    /// hinein (und umgekehrt).
    /// </summary>
    public static void RotateSound(MidiClipDefinition clip, int noteNumber, int stepDelta, int stepCount, double stepBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (stepCount <= 0)
        {
            return;
        }

        foreach (NoteDefinition note in clip.Notes.Where(note => note.NoteNumber == noteNumber))
        {
            int step = StepOf(note, stepBeats);
            double offset = note.StartBeat - (step * stepBeats);
            int rotatedStep = (((step + stepDelta) % stepCount) + stepCount) % stepCount;
            note.StartBeat = Math.Max(0.0, (rotatedStep * stepBeats) + offset);
        }
    }

    /// <summary>
    /// Wiederholt einen Takt bis zum Clip-Ende: Alles hinter dem Takt wird durch Kopien des Takts ersetzt. Mit
    /// <paramref name="noteNumber"/> nur für diesen Sound, sonst für alle.
    /// </summary>
    /// <returns>Die neuen Schläge.</returns>
    public static List<NoteDefinition> RepeatBar(MidiClipDefinition clip, int barIndex, double beatsPerBar, double stepBeats, int? noteNumber = null)
    {
        ArgumentNullException.ThrowIfNull(clip);
        double barStartBeat = barIndex * beatsPerBar;
        double barEndBeat = barStartBeat + beatsPerBar;
        int firstStep = (int)Math.Round(barStartBeat / stepBeats);
        int endStep = (int)Math.Round(barEndBeat / stepBeats);
        // Zeilen mit eigener Länge wiederholen sich schon von selbst.
        bool matches(NoteDefinition note) => noteNumber is int wanted ? note.NoteNumber == wanted : DrumLanes.Find(clip, note.NoteNumber) is null;
        List<NoteDefinition> barNotes = [.. clip.Notes.Where(note => matches(note) && StepOf(note, stepBeats) >= firstStep && StepOf(note, stepBeats) < endStep)];
        clip.Notes.RemoveAll(note => matches(note) && StepOf(note, stepBeats) >= endStep);

        List<NoteDefinition> added = [];
        for (double copyStartBeat = barEndBeat; copyStartBeat < clip.LengthBeats - 1e-9; copyStartBeat += beatsPerBar)
        {
            double shiftBeats = copyStartBeat - barStartBeat;
            foreach (NoteDefinition note in barNotes)
            {
                NoteDefinition copy = note.Clone();
                copy.StartBeat = note.StartBeat + shiftBeats;
                if (copy.StartBeat < clip.LengthBeats - 1e-9)
                {
                    clip.Notes.Add(copy);
                    added.Add(copy);
                }
            }
        }

        return added;
    }
}
