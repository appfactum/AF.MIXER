namespace AF.Mixer.Model;

/// <summary>Ein Schlag, den eine Drum-Spur mit eigener Länge im Clip ergibt.</summary>
/// <param name="Source">Schlag im Muster oder in der Ausnahme.</param>
/// <param name="PassIndex">Durchlauf ab 0.</param>
/// <param name="StartBeat">Beginn ab Clip-Anfang.</param>
/// <param name="Override">Ausnahme, aus der er stammt; null = aus dem Muster.</param>
/// <param name="IsSilent">Seine Bedingung lässt ihn in diesem Durchlauf aus.</param>
public readonly record struct DrumLaneHit(NoteDefinition Source, int PassIndex, double StartBeat, DrumLaneOverride? Override, bool IsSilent);

/// <summary>
/// Drum-Spuren mit eigener Länge: rechnet aus den Mustern die Noten des Clips und übernimmt umgekehrt jede Änderung an den
/// Noten ins Muster. Dadurch arbeiten alle Werkzeuge des Editors wie gewohnt mit gewöhnlichen Noten.
/// </summary>
public static class DrumLanes
{
    private const double Tolerance = 1e-6;
    private const long TicksPerBeat = 960;

    // So viel eines Schritts darf ein Schlag vor dem Durchlauf liegen, zu dem er gehört.
    private const double EarlyShare = 0.46;

    /// <summary>Spur eines Sounds mit eigener Länge oder null.</summary>
    public static DrumLanePattern? Find(MidiClipDefinition clip, int noteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.DrumLanes?.Find(lane => lane.NoteNumber == noteNumber);
    }

    /// <summary>Alle Schläge einer Spur bis zum Clip-Ende, nach Beginn sortiert, samt ausgelassener.</summary>
    public static List<DrumLaneHit> Compose(DrumLanePattern lane, double clipLengthBeats)
    {
        ArgumentNullException.ThrowIfNull(lane);
        List<DrumLaneHit> composed = [];
        foreach (NoteDefinition hit in lane.Hits)
        {
            int passCount = passCountOf(lane.LengthBeats, Math.Max(0.0, hit.StartBeat), clipLengthBeats);
            for (int passIndex = 0; passIndex < passCount; passIndex++)
            {
                if (!isReplaced(lane, passIndex, hit.StartBeat))
                {
                    composed.Add(new DrumLaneHit(hit, passIndex, startIn(lane, passIndex, hit), null, hit.PassCondition?.Plays(passIndex, passCount) == false));
                }
            }
        }

        foreach (DrumLaneOverride laneOverride in lane.Overrides)
        {
            if (laneOverride.Hit is { } hit && laneOverride.PassIndex >= 0 && startIn(lane, laneOverride.PassIndex, hit) < clipLengthBeats - Tolerance
                && laneOverride.PassIndex * lane.LengthBeats < clipLengthBeats - Tolerance)
            {
                composed.Add(new DrumLaneHit(hit, laneOverride.PassIndex, startIn(lane, laneOverride.PassIndex, hit), laneOverride, false));
            }
        }

        composed.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
        return composed;
    }

    /// <summary>
    /// Gibt einem Sound eine eigene Länge. Verlängern ändert nichts am Klang (die bisherigen Wiederholungen werden Teil des
    /// Musters), Kürzen lässt den Rest weg. Ab Clip-Länge wird die Spur wieder gewöhnlich, ihre Wiederholungen bleiben als Schläge.
    /// </summary>
    /// <param name="clip">Clip.</param>
    /// <param name="noteNumber">Sound.</param>
    /// <param name="lengthBeats">Neue Länge.</param>
    /// <param name="stepBeats">Schrittweite des Rasters (ordnet leicht verschobene Schläge ihrem Schritt zu).</param>
    public static void SetLength(MidiClipDefinition clip, int noteNumber, double lengthBeats, double stepBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        stepBeats = DrumRows.StepBeats(clip, noteNumber, stepBeats);
        // Ein Muster von AF Rondo würde die Noten sonst wieder überschreiben.
        clip.Rondo = null;
        DrumLanePattern? lane = Find(clip, noteNumber);
        if (lengthBeats >= clip.LengthBeats - Tolerance)
        {
            WriteOut(clip, noteNumber);
            return;
        }

        double newLength = Math.Max(DrumLanePattern.MinimumLengthBeats, lengthBeats);
        List<NoteDefinition> hits;
        if (lane is not null && newLength <= lane.LengthBeats)
        {
            hits = [.. lane.Hits.Where(hit => slotBeat(hit.StartBeat, stepBeats) < newLength - Tolerance)];
        }
        else
        {
            hits = [];
            HashSet<long> usedStarts = [];
            foreach (NoteDefinition note in clip.Notes.Where(note => note.NoteNumber == noteNumber).OrderBy(note => note.StartBeat))
            {
                if (slotBeat(note.StartBeat, stepBeats) < newLength - Tolerance && usedStarts.Add(startKey(note.StartBeat)))
                {
                    NoteDefinition hit = note.Clone();
                    hit.PassCondition = null;
                    hits.Add(hit);
                }
            }
        }

        if (lane is null)
        {
            lane = new DrumLanePattern { NoteNumber = noteNumber };
            (clip.DrumLanes ??= []).Add(lane);
        }

        lane.LengthBeats = newLength;
        lane.Hits = hits;
        lane.Overrides = [];
        applyToNotes(clip, lane, stepBeats);
    }

    /// <summary>Macht aus einer Spur mit eigener Länge wieder eine gewöhnliche; alle Schläge bleiben stehen.</summary>
    public static void WriteOut(MidiClipDefinition clip, int noteNumber)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (Find(clip, noteNumber) is not { } lane)
        {
            return;
        }

        clip.DrumLanes!.Remove(lane);
        if (clip.DrumLanes.Count == 0)
        {
            clip.DrumLanes = null;
        }

        foreach (NoteDefinition note in clip.Notes)
        {
            if (note.NoteNumber == noteNumber)
            {
                note.PassCondition = null;
            }
        }
    }

    /// <summary>
    /// Verlängert den Clip; alles, was darin spielt, wiederholt sich im neuen Teil (gewöhnliche Spuren bekommen dafür die
    /// alte Clip-Länge als eigene Länge).
    /// </summary>
    public static void ExtendClip(MidiClipDefinition clip, double lengthBeats, double stepBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        double oldLength = clip.LengthBeats;
        if (lengthBeats <= oldLength + Tolerance)
        {
            return;
        }

        clip.Rondo = null;
        clip.LengthBeats = lengthBeats;
        foreach (int noteNumber in clip.Notes.Select(note => note.NoteNumber).Distinct().ToList())
        {
            if (Find(clip, noteNumber) is null)
            {
                SetLength(clip, noteNumber, oldLength, stepBeats);
            }
        }

        foreach (DrumLanePattern lane in clip.DrumLanes ?? [])
        {
            applyToNotes(clip, lane, DrumRows.StepBeats(clip, lane.NoteNumber, stepBeats));
        }
    }

    /// <summary>
    /// Länge, nach der alle Spuren wieder gemeinsam von vorn beginnen (kleinstes gemeinsames Vielfaches, auf ganze Takte);
    /// null ohne eigene Längen oder wenn sie über <paramref name="maximumBeats"/> liegt.
    /// </summary>
    public static double? CommonCycleBeats(MidiClipDefinition clip, double beatsPerBar, double maximumBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.DrumLanes is not { Count: > 0 } lanes)
        {
            return null;
        }

        long cycleTicks = toTicks(Math.Max(1.0, beatsPerBar));
        long maximumTicks = toTicks(maximumBeats);
        IEnumerable<double> lengths = lanes.Select(lane => lane.LengthBeats);
        if (clip.Notes.Exists(note => !lanes.Exists(lane => lane.NoteNumber == note.NoteNumber)))
        {
            lengths = lengths.Append(clip.LengthBeats);
        }

        foreach (double length in lengths)
        {
            long lengthTicks = toTicks(length);
            cycleTicks = cycleTicks / greatestCommonDivisor(cycleTicks, lengthTicks) * lengthTicks;
            if (cycleTicks > maximumTicks)
            {
                return null;
            }
        }

        return cycleTicks / (double)TicksPerBeat;
    }

    /// <summary>
    /// Übernimmt von Hand geänderte Noten in die Muster und rechnet die Wiederholungen neu. Schläge, die bleiben, behalten ihr
    /// Objekt (die Auswahl im Editor geht nicht verloren).
    /// </summary>
    /// <param name="clip">Clip.</param>
    /// <param name="stepBeats">Schrittweite des Rasters.</param>
    /// <param name="onlyThisPass">True = die Änderung gilt nur im bearbeiteten Durchlauf.</param>
    /// <returns>True, wenn sich Noten oder Muster geändert haben.</returns>
    public static bool Absorb(MidiClipDefinition clip, double stepBeats, bool onlyThisPass = false)
    {
        ArgumentNullException.ThrowIfNull(clip);
        bool hasChanges = false;
        foreach (DrumLanePattern lane in clip.DrumLanes ?? [])
        {
            (List<DrumLaneHit> removed, List<NoteDefinition> added) = difference(clip, lane, clip.LengthBeats);
            if (removed.Count == 0 && added.Count == 0)
            {
                continue;
            }

            hasChanges = true;
            double distinctStepBeats = distinctStep(clip, lane.NoteNumber, DrumRows.StepBeats(clip, lane.NoteNumber, stepBeats));
            new Absorption(lane, distinctStepBeats).Apply(removed, added, onlyThisPass);
            applyToNotes(clip, lane, distinctStepBeats);
        }

        return hasChanges;
    }

    /// <summary>
    /// Bringt die Spuren nach einer Änderung außerhalb des Drum-Editors in Ordnung: Neue Clip-Länge = Wiederholungen neu
    /// rechnen, sonst geänderte Noten = gewöhnliche Spur.
    /// </summary>
    /// <returns>True, wenn mindestens eine Spur ihr Muster verloren hat.</returns>
    public static bool Settle(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.DrumLanes is null)
        {
            return false;
        }

        bool hasLostLane = false;
        foreach (DrumLanePattern lane in clip.DrumLanes.ToList())
        {
            (List<DrumLaneHit> removed, List<NoteDefinition> added) = difference(clip, lane, Math.Min(lane.ComposedClipLengthBeats, clip.LengthBeats), lane.ComposedClipLengthBeats);
            if (removed.Count > 0 || added.Count > 0)
            {
                WriteOut(clip, lane.NoteNumber);
                hasLostLane = true;
            }
            else if (!AreClose(lane.ComposedClipLengthBeats, clip.LengthBeats))
            {
                applyToNotes(clip, lane, DrumLanePattern.MinimumLengthBeats);
            }
        }

        if (clip.DrumLanes is { Count: 0 })
        {
            clip.DrumLanes = null;
        }

        return hasLostLane;
    }

    /// <summary>
    /// Passt die Spuren an, nachdem der Clip vorne um <paramref name="removedBeats"/> gekürzt oder hinten abgeschnitten wurde
    /// (Noten sind schon verschoben). Geht die Wiederholung nicht genau auf, wird die Spur gewöhnlich – der Klang bleibt.
    /// </summary>
    public static void AdjustAfterCut(MidiClipDefinition clip, double removedBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        foreach (DrumLanePattern lane in clip.DrumLanes?.ToList() ?? [])
        {
            double passes = removedBeats / lane.LengthBeats;
            int removedPassCount = (int)Math.Round(passes);
            if (removedPassCount < 0 || Math.Abs(passes - removedPassCount) > Tolerance)
            {
                WriteOut(clip, lane.NoteNumber);
                continue;
            }

            foreach (NoteDefinition hit in lane.Hits)
            {
                hit.PassCondition = hit.PassCondition?.Shift(removedPassCount);
            }

            foreach (DrumLaneOverride laneOverride in lane.Overrides)
            {
                laneOverride.PassIndex -= removedPassCount;
            }

            lane.Overrides.RemoveAll(laneOverride => laneOverride.PassIndex < 0);
            lane.ComposedClipLengthBeats = clip.LengthBeats;
            foreach (NoteDefinition note in clip.Notes)
            {
                if (note.NoteNumber == lane.NoteNumber)
                {
                    note.PassCondition = note.PassCondition?.Shift(removedPassCount);
                }
            }
        }

        Settle(clip);
    }

    /// <summary>
    /// Macht einen Schlag zur Ausnahme in seinem Durchlauf („Nur hier“) oder hebt die Ausnahme wieder auf. Danach
    /// die Noten mit <see cref="Recompose"/> neu rechnen.
    /// </summary>
    public static void SetOnlyHere(MidiClipDefinition clip, NoteDefinition note, bool isOnlyHere, double stepBeats)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(note);
        if (Find(clip, note.NoteNumber) is not { } lane || hitOf(lane, clip.LengthBeats, note) is not { IsSilent: false } composed || composed.Override is not null == isOnlyHere)
        {
            return;
        }

        if (composed.Override is not { } laneOverride)
        {
            NoteDefinition special = composed.Source.Clone();
            special.PassCondition = null;
            note.PassCondition = null;
            lane.Overrides.Add(new DrumLaneOverride { PassIndex = composed.PassIndex, ReplacedStartBeat = composed.Source.StartBeat, Hit = special });
            return;
        }

        lane.Overrides.Remove(laneOverride);
        if (laneOverride.ReplacedStartBeat is null && laneOverride.Hit is { } hit)
        {
            stepBeats = DrumRows.StepBeats(clip, note.NoteNumber, stepBeats);
            int slot = slotIndex(hit.StartBeat, stepBeats);
            lane.Hits.RemoveAll(candidate => slotIndex(candidate.StartBeat, stepBeats) == slot);
            lane.Hits.Add(hit);
        }
    }

    /// <summary>True, wenn der Schlag eine Ausnahme in seinem Durchlauf ist.</summary>
    public static bool IsOnlyHere(MidiClipDefinition clip, NoteDefinition note)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(note);
        return Find(clip, note.NoteNumber) is { } lane && hitOf(lane, clip.LengthBeats, note) is { Override: not null };
    }

    /// <summary>Rechnet die Noten eines Sounds neu, nachdem sein Muster geändert wurde.</summary>
    public static void Recompose(MidiClipDefinition clip, int noteNumber, double stepBeats)
    {
        if (Find(clip, noteNumber) is { } lane)
        {
            applyToNotes(clip, lane, DrumRows.StepBeats(clip, noteNumber, stepBeats));
        }
    }

    /// <summary>Dreht das Muster einer Spur um Schritte; was hinten herausfällt, kommt vorne wieder hinein.</summary>
    public static void Rotate(MidiClipDefinition clip, int noteNumber, int stepDelta, double stepBeats)
    {
        if (Find(clip, noteNumber) is not { } lane)
        {
            return;
        }

        stepBeats = DrumRows.StepBeats(clip, noteNumber, stepBeats);
        double rotate(double startBeat)
        {
            double slot = slotBeat(startBeat, stepBeats);
            double rotated = (slot + (stepDelta * stepBeats)) % lane.LengthBeats;
            rotated = rotated < -Tolerance ? rotated + lane.LengthBeats : Math.Max(0.0, rotated);
            return rotated + (startBeat - slot);
        }

        foreach (NoteDefinition hit in lane.Hits)
        {
            hit.StartBeat = rotate(hit.StartBeat);
        }

        foreach (DrumLaneOverride laneOverride in lane.Overrides)
        {
            laneOverride.ReplacedStartBeat = laneOverride.ReplacedStartBeat is double replaced ? rotate(replaced) : null;
            if (laneOverride.Hit is { } hit)
            {
                hit.StartBeat = rotate(hit.StartBeat);
            }
        }

        applyToNotes(clip, lane, stepBeats);
    }

    /// <summary>True, wenn zwei Werte praktisch gleich sind.</summary>
    internal static bool AreClose(double first, double second) => Math.Abs(first - second) < Tolerance;

    /// <summary>True, wenn zwei Schläge gleich klingen und gleich liegen.</summary>
    internal static bool AreSameHit(NoteDefinition first, NoteDefinition second)
        => AreClose(first.StartBeat, second.StartBeat) && AreClose(first.LengthBeats, second.LengthBeats) && areSameValues(first, second);

    private static bool areSameValues(NoteDefinition first, NoteDefinition second)
        => first.NoteNumber == second.NoteNumber && AreClose(first.Velocity, second.Velocity) && AreClose(first.Probability, second.Probability)
            && first.Repeats == second.Repeats && AreClose(first.Pan, second.Pan) && first.IsMuted == second.IsMuted && first.Glides == second.Glides
            && first.PassCondition == second.PassCondition && areSameLocks(first.Locks, second.Locks);

    private static bool areSameLocks(NoteParameterLocks? first, NoteParameterLocks? second)
        => ReferenceEquals(first, second)
            || (first is null || second is null
                ? (first ?? second)!.IsEmpty
                : first.Pitch == second.Pitch && first.Filter == second.Filter && first.Start == second.Start && first.Length == second.Length && first.Articulation == second.Articulation);

    // Was zwischen den gerechneten und den vorhandenen Noten einer Spur abweicht. Beides ist nach Beginn sortiert; ein
    // gemeinsamer Durchlauf genügt. Verglichen wird nur, was vor der Grenze beginnt.
    private static (List<DrumLaneHit> Removed, List<NoteDefinition> Added) difference(MidiClipDefinition clip, DrumLanePattern lane, double limitBeats, double? composedLengthBeats = null)
    {
        double clipLength = composedLengthBeats ?? limitBeats;
        bool isLimited = composedLengthBeats is double composedLength && limitBeats < composedLength - Tolerance;
        List<DrumLaneHit> expected = [.. Compose(lane, clipLength).Where(hit => !hit.IsSilent && (!isLimited || hit.StartBeat < limitBeats - Tolerance))];
        List<NoteDefinition> actual = [.. clip.Notes.Where(note => note.NoteNumber == lane.NoteNumber && (!isLimited || note.StartBeat < limitBeats - Tolerance)).OrderBy(note => note.StartBeat)];
        List<DrumLaneHit> removed = [];
        List<NoteDefinition> added = [];
        int expectedIndex = 0;
        int actualIndex = 0;
        while (expectedIndex < expected.Count && actualIndex < actual.Count)
        {
            DrumLaneHit hit = expected[expectedIndex];
            NoteDefinition note = actual[actualIndex];
            if (AreClose(hit.StartBeat, note.StartBeat))
            {
                if (!areSameValues(hit.Source, note) || !AreClose(Math.Min(hit.Source.LengthBeats, limitBeats - hit.StartBeat), Math.Min(note.LengthBeats, limitBeats - note.StartBeat)))
                {
                    removed.Add(hit);
                    added.Add(note);
                }

                expectedIndex++;
                actualIndex++;
            }
            else if (hit.StartBeat < note.StartBeat)
            {
                removed.Add(hit);
                expectedIndex++;
            }
            else
            {
                added.Add(note);
                actualIndex++;
            }
        }

        removed.AddRange(expected.Skip(expectedIndex));
        added.AddRange(actual.Skip(actualIndex));
        return (removed, added);
    }

    // Schreibt die gerechneten Schläge in den Clip. Vorhandene Notenobjekte werden weiterverwendet: zuerst bei gleichem
    // Beginn, sonst im selben Schritt.
    private static void applyToNotes(MidiClipDefinition clip, DrumLanePattern lane, double stepBeats)
    {
        List<DrumLaneHit> composed = [.. Compose(lane, clip.LengthBeats).Where(hit => !hit.IsSilent)];
        Dictionary<long, NoteDefinition> byStart = [];
        foreach (NoteDefinition note in clip.Notes)
        {
            if (note.NoteNumber == lane.NoteNumber)
            {
                byStart.TryAdd(startKey(note.StartBeat), note);
            }
        }

        NoteDefinition?[] reused = new NoteDefinition?[composed.Count];
        for (int hitIndex = 0; hitIndex < composed.Count; hitIndex++)
        {
            byStart.Remove(startKey(composed[hitIndex].StartBeat), out reused[hitIndex]);
        }

        Dictionary<int, NoteDefinition> bySlot = [];
        foreach (NoteDefinition note in byStart.Values)
        {
            bySlot.TryAdd(slotIndex(note.StartBeat, stepBeats), note);
        }

        HashSet<NoteDefinition> kept = [];
        List<NoteDefinition> created = [];
        for (int hitIndex = 0; hitIndex < composed.Count; hitIndex++)
        {
            DrumLaneHit hit = composed[hitIndex];
            NoteDefinition? note = reused[hitIndex];
            if (note is null)
            {
                bySlot.Remove(slotIndex(hit.StartBeat, stepBeats), out note);
            }

            if (note is null)
            {
                note = new NoteDefinition();
                created.Add(note);
            }
            else
            {
                kept.Add(note);
            }

            note.CopyValuesFrom(hit.Source);
            note.StartBeat = hit.StartBeat;
            note.LengthBeats = Math.Min(hit.Source.LengthBeats, clip.LengthBeats - hit.StartBeat);
        }

        clip.Notes.RemoveAll(note => note.NoteNumber == lane.NoteNumber && !kept.Contains(note));
        clip.Notes.AddRange(created);
        lane.ComposedClipLengthBeats = clip.LengthBeats;
    }

    private static DrumLaneHit? hitOf(DrumLanePattern lane, double clipLengthBeats, NoteDefinition note)
    {
        foreach (DrumLaneHit hit in Compose(lane, clipLengthBeats))
        {
            if (!hit.IsSilent && AreClose(hit.StartBeat, note.StartBeat))
            {
                return hit;
            }
        }

        return null;
    }

    // Raster, in dem jeder Schlag der Spur seinen eigenen Schritt hat (feiner, wenn das gewählte Raster zu grob ist).
    private static double distinctStep(MidiClipDefinition clip, int noteNumber, double stepBeats)
    {
        List<double> startBeats = [.. clip.Notes.Where(note => note.NoteNumber == noteNumber).Select(note => note.StartBeat)];
        HashSet<int> usedSlots = [];
        while (stepBeats > 1.0 / 32.0)
        {
            usedSlots.Clear();
            if (startBeats.TrueForAll(startBeat => usedSlots.Add(slotIndex(startBeat, stepBeats))))
            {
                break;
            }

            stepBeats /= 2.0;
        }

        return stepBeats;
    }

    private static int passCountOf(double lengthBeats, double hitStartBeat, double clipLengthBeats)
        => Math.Max(0, (int)Math.Ceiling(((clipLengthBeats - hitStartBeat) / lengthBeats) - Tolerance));

    private static double startIn(DrumLanePattern lane, int passIndex, NoteDefinition hit) => Math.Max(0.0, (passIndex * lane.LengthBeats) + hit.StartBeat);

    private static bool isReplaced(DrumLanePattern lane, int passIndex, double hitStartBeat)
    {
        foreach (DrumLaneOverride laneOverride in lane.Overrides)
        {
            if (laneOverride.PassIndex == passIndex && laneOverride.ReplacedStartBeat is double replaced && AreClose(replaced, hitStartBeat))
            {
                return true;
            }
        }

        return false;
    }

    private static int slotIndex(double startBeat, double stepBeats) => (int)Math.Round(startBeat / stepBeats);

    private static double slotBeat(double startBeat, double stepBeats) => slotIndex(startBeat, stepBeats) * stepBeats;

    private static long startKey(double startBeat) => (long)Math.Round(startBeat * 100_000.0);

    private static long toTicks(double beats) => Math.Max(1, (long)Math.Round(beats * TicksPerBeat));

    private static long greatestCommonDivisor(long first, long second)
    {
        while (second != 0)
        {
            (first, second) = (second, first % second);
        }

        return first;
    }

    /// <summary>Überträgt die Abweichungen einer Bearbeitung in das Muster einer Spur.</summary>
    /// <param name="lane">Spur.</param>
    /// <param name="stepBeats">Schrittweite des Rasters.</param>
    private sealed class Absorption(DrumLanePattern lane, double stepBeats)
    {
        /// <summary>Wendet entfernte und neue Schläge auf das Muster an.</summary>
        internal void Apply(List<DrumLaneHit> removed, List<NoteDefinition> added, bool onlyThisPass)
        {
            List<(NoteDefinition Hit, int PassIndex, int Slot)> remaining = [.. added.Select(place)];

            // Ausnahmen bleiben Ausnahmen, auch wenn man sie verschiebt.
            HashSet<int> passesWithMovedOverrides = [];
            foreach (DrumLaneHit removedHit in removed)
            {
                if (removedHit.Override is not { } laneOverride)
                {
                    continue;
                }

                int index = remaining.FindIndex(candidate => candidate.PassIndex == removedHit.PassIndex && candidate.Slot == slotOf(removedHit.Source));
                if (index >= 0)
                {
                    setOverrideHit(laneOverride, remaining[index].Hit);
                    remaining.RemoveAt(index);
                    continue;
                }

                passesWithMovedOverrides.Add(removedHit.PassIndex);
                laneOverride.Hit = null;
            }

            lane.Overrides.RemoveAll(laneOverride => laneOverride.Hit is null && laneOverride.ReplacedStartBeat is null);
            if (onlyThisPass)
            {
                foreach (DrumLaneHit removedHit in removed)
                {
                    if (removedHit.Override is null)
                    {
                        lane.Overrides.Add(new DrumLaneOverride { PassIndex = removedHit.PassIndex, ReplacedStartBeat = removedHit.Source.StartBeat });
                    }
                }

                remaining.ForEach(addOnlyHere);
            }
            else
            {
                applyToPattern(removed, remaining, passesWithMovedOverrides);
            }

            lane.Hits.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
        }

        private void applyToPattern(List<DrumLaneHit> removed, List<(NoteDefinition Hit, int PassIndex, int Slot)> added, HashSet<int> passesWithMovedOverrides)
        {
            HashSet<NoteDefinition> removedHits = [.. removed.Where(hit => hit.Override is null).Select(hit => hit.Source)];
            Dictionary<int, NoteDefinition> removedBySlot = [];
            foreach (NoteDefinition removedHit in removedHits)
            {
                removedBySlot.TryAdd(slotOf(removedHit), removedHit);
            }

            lane.Hits.RemoveAll(removedHits.Contains);
            HashSet<int> changedSlots = [];
            foreach ((NoteDefinition hit, int passIndex, int slot) candidate in added)
            {
                (NoteDefinition hit, int passIndex, int slot) = candidate;
                if (!removedBySlot.ContainsKey(slot) && passesWithMovedOverrides.Contains(passIndex))
                {
                    addOnlyHere(candidate);
                    continue;
                }

                // Mehrere Durchläufe zugleich geändert: Der erste gilt, die anderen folgen ihm.
                if (!changedSlots.Add(slot))
                {
                    continue;
                }

                NoteDefinition? existing = removedBySlot.ContainsKey(slot) ? null : lane.Hits.Find(patternHit => slotOf(patternHit) == slot);
                if (existing is not null)
                {
                    int suppressedCount = lane.Overrides.RemoveAll(laneOverride => laneOverride.PassIndex == passIndex && laneOverride.Hit is null
                        && laneOverride.ReplacedStartBeat is double replaced && AreClose(replaced, existing.StartBeat));
                    if (suppressedCount == 0)
                    {
                        // Auf einen gerade ausgelassenen Schlag gemalt: Er erklingt wieder jedes Mal.
                        existing.PassCondition = null;
                    }

                    continue;
                }

                lane.Hits.Add(hit);
                relinkOverrides(slot, hit.StartBeat);
            }

            foreach ((int slot, _) in removedBySlot)
            {
                if (!changedSlots.Contains(slot))
                {
                    relinkOverrides(slot, null);
                }
            }

            lane.Overrides.RemoveAll(laneOverride => laneOverride.Hit is null && laneOverride.ReplacedStartBeat is null);
        }

        private void addOnlyHere((NoteDefinition Hit, int PassIndex, int Slot) added)
        {
            DrumLaneOverride? laneOverride = lane.Overrides.Find(candidate => candidate.PassIndex == added.PassIndex
                && ((candidate.ReplacedStartBeat is double replaced && slotIndex(replaced, stepBeats) == added.Slot) || (candidate.Hit is { } other && slotOf(other) == added.Slot)));
            if (laneOverride is null)
            {
                laneOverride = new DrumLaneOverride
                {
                    PassIndex = added.PassIndex,
                    ReplacedStartBeat = lane.Hits.Find(patternHit => slotOf(patternHit) == added.Slot)?.StartBeat,
                };
                lane.Overrides.Add(laneOverride);
            }

            setOverrideHit(laneOverride, added.Hit);
        }

        // Ausnahmen folgen dem Schlag, den sie ersetzen; fällt er weg, stehen sie für sich.
        private void relinkOverrides(int slot, double? newStartBeat)
        {
            foreach (DrumLaneOverride laneOverride in lane.Overrides)
            {
                if ((laneOverride.ReplacedStartBeat is double replaced && slotIndex(replaced, stepBeats) == slot)
                    || (newStartBeat is not null && laneOverride.ReplacedStartBeat is null && laneOverride.Hit is { } hit && slotOf(hit) == slot))
                {
                    laneOverride.ReplacedStartBeat = newStartBeat;
                }
            }
        }

        private static void setOverrideHit(DrumLaneOverride laneOverride, NoteDefinition hit)
        {
            hit.PassCondition = null;
            laneOverride.Hit = hit;
        }

        private int slotOf(NoteDefinition hit) => slotIndex(hit.StartBeat, stepBeats);

        // Durchlauf und Schritt einer Note; ein leicht zu früher Schlag gehört noch zum folgenden Durchlauf.
        private (NoteDefinition Hit, int PassIndex, int Slot) place(NoteDefinition note)
        {
            int passIndex = (int)Math.Floor((note.StartBeat + (EarlyShare * stepBeats)) / lane.LengthBeats);
            NoteDefinition hit = note.Clone();
            hit.StartBeat = note.StartBeat - (passIndex * lane.LengthBeats);
            return (hit, passIndex, slotOf(hit));
        }
    }
}
