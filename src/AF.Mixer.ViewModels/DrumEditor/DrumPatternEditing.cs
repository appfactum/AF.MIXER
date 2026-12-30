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
    // Größte feine Verschiebung in Schritten; mehr würde den Schlag dem Nachbarschritt zuordnen.
    private const double MaximumOffset = 0.45;

    /// <summary>Schritt, zu dem ein Schlag gehört.</summary>
    public static int StepOf(NoteDefinition note, double stepBeats)
    {
        ArgumentNullException.ThrowIfNull(note);
        return (int)Math.Round(note.StartBeat / stepBeats);
    }

    /// <summary>Schritt eines Schlags im Raster seiner Zeile.</summary>
    /// <param name="clip">Clip.</param>
    /// <param name="note">Schlag.</param>
    /// <param name="editorStepBeats">Schrittweite des Editors für Zeilen ohne eigenes Raster.</param>
    public static int StepOf(MidiClipDefinition clip, NoteDefinition note, double editorStepBeats)
    {
        ArgumentNullException.ThrowIfNull(note);
        return StepOf(note, DrumRows.StepBeats(clip, note.NoteNumber, editorStepBeats));
    }

    /// <summary>Beginn des Schritts, zu dem ein Schlag gehört (ohne seine feine Verschiebung).</summary>
    public static double SlotBeatOf(MidiClipDefinition clip, NoteDefinition note, double editorStepBeats)
    {
        ArgumentNullException.ThrowIfNull(note);
        double stepBeats = DrumRows.StepBeats(clip, note.NoteNumber, editorStepBeats);
        return StepOf(note, stepBeats) * stepBeats;
    }

    /// <summary>
    /// Verschiebt (oder kopiert) Schläge an neue Plätze (Sound, Schritt). Gibt die verschobenen bzw. neuen Schläge zurück.
    /// </summary>
    /// <param name="clip">Der Clip.</param>
    /// <param name="sources">Die Schläge, die wandern.</param>
    /// <param name="targetOf">Zielplatz je Schlag (Schritt im Raster der Zielzeile).</param>
    /// <param name="stepBeats">Länge eines Schritts in Zeilen ohne eigenes Raster.</param>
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

            double targetStepBeats = DrumRows.StepBeats(clip, noteNumber, stepBeats);
            double offset = Math.Clamp(source.StartBeat - SlotBeatOf(clip, source, stepBeats), -MaximumOffset * targetStepBeats, MaximumOffset * targetStepBeats);
            moves.Add((source, noteNumber, step, offset));
        }

        // Erst kopieren (die Quelle könnte gleich ersetzt werden), dann Zielplätze räumen, dann setzen. Wandernde Schläge
        // selbst bleiben beim Räumen verschont, alles andere auf einem Zielplatz wird ersetzt.
        HashSet<NoteDefinition> movingNotes = copy ? [] : [.. moves.Select(move => move.Source)];
        List<NoteDefinition> placed = new(moves.Count);
        List<NoteDefinition> movedNotes = [.. moves.Select(move => copy ? move.Source.Clone() : move.Source)];
        clip.Notes.RemoveAll(note => !movingNotes.Contains(note) && targetKeys.Contains((note.NoteNumber, StepOf(clip, note, stepBeats))));
        for (int moveIndex = 0; moveIndex < moves.Count; moveIndex++)
        {
            NoteDefinition note = movedNotes[moveIndex];
            note.NoteNumber = moves[moveIndex].NoteNumber;
            note.StartBeat = Math.Max(0.0, (moves[moveIndex].Step * DrumRows.StepBeats(clip, note.NoteNumber, stepBeats)) + moves[moveIndex].Offset);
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
        bool isTargetEmpty = !clip.Notes.Exists(note => note.NoteNumber == targetNoteNumber);
        if (isTargetEmpty && DrumRows.Find(clip.DrumRows, sourceNoteNumber) is { } sourceSettings)
        {
            // Raster und Swing gehören zum Muster, die Sperre zur Zeile.
            DrumRows.Update(clip, targetNoteNumber, target => target with { StepBeats = sourceSettings.StepBeats, SwingPercent = sourceSettings.SwingPercent });
        }

        if (DrumLanes.Find(clip, sourceNoteNumber) is { } sourceLane)
        {
            // In eine leere Zeile zieht das Muster mit seiner Länge um, sonst nur seine Schläge.
            if (DrumLanes.Find(clip, targetNoteNumber) is null && isTargetEmpty)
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

        double targetStepBeats = DrumRows.StepBeats(clip, targetNoteNumber, stepBeats);
        return Relocate(clip, sources, note => (targetNoteNumber, (int)Math.Round(SlotBeatOf(clip, note, stepBeats) / targetStepBeats)), stepBeats, copy);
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
        DrumRows.Swap(clip, firstNoteNumber, secondNoteNumber);
    }

    /// <summary>
    /// Gibt einem Sound ein eigenes Raster (null = wie der Editor). Beim Wechsel zwischen geraden Schritten und Triolen
    /// rückt jeder Schlag auf den nächsten Schritt; zwischen geraden Rastern bleibt alles liegen.
    /// </summary>
    /// <param name="clip">Clip.</param>
    /// <param name="noteNumber">Sound.</param>
    /// <param name="stepBeats">Neue Schrittweite oder null.</param>
    /// <param name="editorStepBeats">Schrittweite des Editors.</param>
    public static void SetRowStep(MidiClipDefinition clip, int noteNumber, double? stepBeats, double editorStepBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        double oldStep = DrumRows.StepBeats(clip, noteNumber, editorStepBeats);
        double newStep = stepBeats ?? editorStepBeats;
        DrumRows.Update(clip, noteNumber, row => row with { StepBeats = stepBeats });
        double ratio = Math.Max(oldStep, newStep) / Math.Min(oldStep, newStep);
        if (Math.Abs(ratio - Math.Round(ratio)) < 1e-6)
        {
            return;
        }

        DrumLanePattern? lane = DrumLanes.Find(clip, noteNumber);
        List<NoteDefinition> hits = lane?.Hits ?? [.. clip.Notes.Where(note => note.NoteNumber == noteNumber)];
        double lengthBeats = lane?.LengthBeats ?? clip.LengthBeats;
        HashSet<int> usedSteps = [];
        List<NoteDefinition> kept = [];
        foreach (NoteDefinition hit in hits.OrderBy(hit => hit.StartBeat))
        {
            int step = (int)Math.Round(StepOf(hit, oldStep) * oldStep / newStep);
            // Hinter dem letzten Schritt: zurück auf den letzten, der noch hineinpasst.
            step = Math.Min(step, (int)Math.Ceiling((lengthBeats / newStep) - 1e-6) - 1);
            if (usedSteps.Add(step))
            {
                hit.StartBeat = step * newStep;
                hit.LengthBeats = Math.Min(newStep, lengthBeats - hit.StartBeat);
                kept.Add(hit);
            }
        }

        if (lane is not null)
        {
            // Ausnahmen hängen an Schritten des alten Rasters und passen nicht mehr.
            lane.Hits = kept;
            lane.Overrides.Clear();
            DrumLanes.Recompose(clip, noteNumber, editorStepBeats);
            return;
        }

        clip.Notes.RemoveAll(note => note.NoteNumber == noteNumber);
        clip.Notes.AddRange(kept);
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
        // Zeilen mit eigener Länge wiederholen sich schon von selbst.
        bool matches(NoteDefinition note) => noteNumber is int wanted ? note.NoteNumber == wanted : DrumLanes.Find(clip, note.NoteNumber) is null;
        double slotBeatOf(NoteDefinition note) => SlotBeatOf(clip, note, stepBeats);
        List<NoteDefinition> barNotes = [.. clip.Notes.Where(note => matches(note) && slotBeatOf(note) >= barStartBeat - 1e-6 && slotBeatOf(note) < barEndBeat - 1e-6)];
        clip.Notes.RemoveAll(note => matches(note) && slotBeatOf(note) >= barEndBeat - 1e-6);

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
