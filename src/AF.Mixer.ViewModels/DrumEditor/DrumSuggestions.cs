using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Wie viele Schläge ein Vorschlag setzt.</summary>
public enum DrumDensity
{
    /// <summary>Wenige Schläge.</summary>
    Sparse,

    /// <summary>Wie die Vorlagen.</summary>
    Normal,

    /// <summary>Viele Schläge, leise Zwischenschläge und Wirbel.</summary>
    Dense,
}

/// <summary>
/// Neue Drum-Vorschläge in einem Stil. Grundlage sind die eigenen Vorlagen: Was alle Vorlagen des Stils gemeinsam haben, ist
/// sein Gerüst und bleibt immer; der Rest wird aus ihnen gemischt und abgewandelt. Gewürfelt wird fest aus einer Startzahl.
/// Gesperrte Zeilen bleiben unverändert, und zu ihnen kommt nichts Doppeltes hinzu.
/// </summary>
public static class DrumSuggestions
{
    private const int PhraseBars = 2;
    private const int TemplateSteps = 16;
    private const double SoftVelocity = 0.58;
    private const double GhostVelocity = 0.32;
    private const double KickVelocity = 0.86;

    private static readonly int[] KickNotes = [DrumGrooves.Kick];
    private static readonly int[] BackbeatNotes = [DrumGrooves.Snare, DrumGrooves.Clap];
    private static readonly int[] HiHatNotes = [DrumGrooves.ClosedHiHat, DrumGrooves.OpenHiHat];
    private static readonly int[] GhostSteps = [7, 9, 15];

    /// <summary>Schreibt einen Vorschlag über den ganzen Clip in alle nicht gesperrten Zeilen.</summary>
    /// <param name="clip">Clip.</param>
    /// <param name="style">Stil.</param>
    /// <param name="density">Dichte.</param>
    /// <param name="beatsPerBar">Schläge je Takt.</param>
    /// <param name="editorStepBeats">Schrittweite des Editors.</param>
    /// <param name="seed">Startzahl; dieselbe Zahl ergibt denselben Vorschlag.</param>
    public static void WriteInto(MidiClipDefinition clip, DrumGrooveStyle style, DrumDensity density, double beatsPerBar, double editorStepBeats, int seed)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(style);
        int stepsPerBar = Math.Max(1, (int)Math.Round(beatsPerBar / DrumGrooveTemplate.StepBeats));
        HashSet<int> lockedNotes = [.. (clip.DrumRows ?? []).Where(row => row.IsLocked).Select(row => row.NoteNumber)];
        HashSet<int> soundingLockedNotes = [.. clip.Notes.Where(note => lockedNotes.Contains(note.NoteNumber)).Select(note => note.NoteNumber)];
        SortedDictionary<(int NoteNumber, int Step), DrumGrooveHit> phrase = createPhrase(style, density, stepsPerBar, new Random(seed), soundingLockedNotes);

        // Länge der Zeilen bleibt, ihr Inhalt ist neu. Das Raster richtet sich nach den Sechzehnteln des Vorschlags.
        Dictionary<int, double> laneLengths = (clip.DrumLanes ?? []).Where(lane => !lockedNotes.Contains(lane.NoteNumber)).ToDictionary(lane => lane.NoteNumber, lane => lane.LengthBeats);
        clip.DrumLanes?.RemoveAll(lane => !lockedNotes.Contains(lane.NoteNumber));
        if (clip.DrumLanes is { Count: 0 })
        {
            clip.DrumLanes = null;
        }

        clip.Notes.RemoveAll(note => !lockedNotes.Contains(note.NoteNumber));
        double phraseBeats = PhraseBars * stepsPerBar * DrumGrooveTemplate.StepBeats;
        foreach (((int noteNumber, int step), DrumGrooveHit hit) in phrase)
        {
            if (lockedNotes.Contains(noteNumber))
            {
                continue;
            }

            DrumRows.Update(clip, noteNumber, row => row with { StepBeats = null });
            for (double startBeat = step * DrumGrooveTemplate.StepBeats; startBeat < clip.LengthBeats - 1e-9; startBeat += phraseBeats)
            {
                clip.Notes.Add(new NoteDefinition
                {
                    NoteNumber = noteNumber,
                    StartBeat = startBeat,
                    LengthBeats = Math.Min(DrumGrooveTemplate.StepBeats, clip.LengthBeats - startBeat),
                    Velocity = hit.Velocity,
                    Repeats = hit.Repeats,
                });
            }
        }

        removeClashingHiHats(clip, lockedNotes);
        foreach ((int noteNumber, double lengthBeats) in laneLengths)
        {
            if (clip.Notes.Exists(note => note.NoteNumber == noteNumber))
            {
                DrumLanes.SetLength(clip, noteNumber, lengthBeats, editorStepBeats);
            }
        }
    }

    // Zwei Takte: Der zweite greift den ersten auf und weicht an wenigen Stellen ab.
    private static SortedDictionary<(int NoteNumber, int Step), DrumGrooveHit> createPhrase(DrumGrooveStyle style, DrumDensity density, int stepsPerBar, Random random, HashSet<int> soundingLockedNotes)
    {
        SortedDictionary<(int NoteNumber, int Step), DrumGrooveHit> phrase = [];
        DrumGrooveTemplate pick() => style.Templates[random.Next(style.Templates.Count)];
        Dictionary<(int NoteNumber, int Step), DrumGrooveHit> bar = [];

        void take(DrumGrooveTemplate template, Func<int, bool> accepts)
        {
            foreach (DrumGroovePart part in template.Parts)
            {
                foreach (DrumGrooveHit hit in part.Hits)
                {
                    if (accepts(part.NoteNumber))
                    {
                        bar[(part.NoteNumber, hit.Step)] = hit;
                    }
                }
            }
        }

        // Liegt die Snare oder der Clap fest, kommt kein zweiter Gegenschlag dazu; ebenso bei der Hi-Hat.
        bool isBackbeatLocked = BackbeatNotes.Any(soundingLockedNotes.Contains);
        take(pick(), KickNotes.Contains);
        take(pick(), noteNumber => !isBackbeatLocked && BackbeatNotes.Contains(noteNumber));
        take(pick(), noteNumber => HiHatNotes.Contains(noteNumber) && !(noteNumber == DrumGrooves.ClosedHiHat && soundingLockedNotes.Contains(DrumGrooves.OpenHiHat)));
        if (density != DrumDensity.Sparse)
        {
            take(pick(), noteNumber => !KickNotes.Contains(noteNumber) && !BackbeatNotes.Contains(noteNumber) && !HiHatNotes.Contains(noteNumber));
        }

        foreach (((int noteNumber, int step), DrumGrooveHit hit) in core(style))
        {
            if (!isBackbeatLocked || !BackbeatNotes.Contains(noteNumber))
            {
                bar[(noteNumber, step)] = hit;
            }
        }

        varyKicks(bar, style, density, random);
        shapeHiHats(bar, density, random);
        for (int barIndex = 0; barIndex < PhraseBars; barIndex++)
        {
            Dictionary<(int NoteNumber, int Step), DrumGrooveHit> current = new(bar);
            if (barIndex > 0)
            {
                varyKicks(current, style, density, random);
                if (current.Keys.Any(key => key.NoteNumber == DrumGrooves.ClosedHiHat) && !current.Keys.Any(key => key.NoteNumber == DrumGrooves.OpenHiHat) && random.Next(2) == 0)
                {
                    current.Remove((DrumGrooves.ClosedHiHat, 14));
                    current[(DrumGrooves.OpenHiHat, 14)] = new DrumGrooveHit(14, SoftVelocity);
                }
            }

            addGhosts(current, density, random);
            foreach (((int noteNumber, int step), DrumGrooveHit hit) in current.OrderBy(entry => entry.Key.NoteNumber).ThenBy(entry => entry.Key.Step))
            {
                // Andere Taktarten: kürzer = abgeschnitten, länger = von vorn weiter.
                for (int barStep = step; barStep < stepsPerBar; barStep += TemplateSteps)
                {
                    double velocity = Math.Clamp(hit.Velocity + ((random.NextDouble() - 0.5) * 0.1), 0.15, 1.0);
                    phrase[(noteNumber, (barIndex * stepsPerBar) + barStep)] = hit with { Step = barStep, Velocity = Math.Round(velocity, 2) };
                }
            }
        }

        return phrase;
    }

    // Das Gerüst des Stils: Schläge, die in jeder seiner Vorlagen vorkommen.
    private static Dictionary<(int NoteNumber, int Step), DrumGrooveHit> core(DrumGrooveStyle style)
    {
        Dictionary<(int NoteNumber, int Step), DrumGrooveHit> common = [];
        foreach (DrumGroovePart part in style.Templates[0].Parts)
        {
            foreach (DrumGrooveHit hit in part.Hits)
            {
                if (style.Templates.All(template => template.Parts.Any(other => other.NoteNumber == part.NoteNumber && other.Hits.Any(otherHit => otherHit.Step == hit.Step))))
                {
                    common[(part.NoteNumber, hit.Step)] = hit;
                }
            }
        }

        return common;
    }

    // Bassdrum: Zusätzliche Schläge nur dort, wo eine Vorlage des Stils welche hat, nie auf den Gegenschlag.
    private static void varyKicks(Dictionary<(int NoteNumber, int Step), DrumGrooveHit> bar, DrumGrooveStyle style, DrumDensity density, Random random)
    {
        (double removeChance, double addChance) = density switch
        {
            DrumDensity.Sparse => (0.45, 0.0),
            DrumDensity.Dense => (0.0, 0.45),
            _ => (0.12, 0.2),
        };
        Dictionary<(int NoteNumber, int Step), DrumGrooveHit> fixedHits = core(style);
        HashSet<int> backbeatSteps = [.. bar.Keys.Where(key => BackbeatNotes.Contains(key.NoteNumber)).Select(key => key.Step)];
        IEnumerable<int> candidates = style.Templates.SelectMany(template => template.Parts).Where(part => part.NoteNumber == DrumGrooves.Kick)
            .SelectMany(part => part.Hits).Select(hit => hit.Step).Distinct().Order();
        foreach (int step in candidates.ToList())
        {
            (int, int) key = (DrumGrooves.Kick, step);
            double roll = random.NextDouble();
            if (bar.ContainsKey(key))
            {
                if (!fixedHits.ContainsKey(key) && roll < removeChance)
                {
                    bar.Remove(key);
                }
            }
            else if (roll < addChance && !backbeatSteps.Contains(step))
            {
                bar[key] = new DrumGrooveHit(step, KickVelocity);
            }
        }
    }

    private static void shapeHiHats(Dictionary<(int NoteNumber, int Step), DrumGrooveHit> bar, DrumDensity density, Random random)
    {
        List<(int NoteNumber, int Step)> hats = [.. bar.Keys.Where(key => key.NoteNumber == DrumGrooves.ClosedHiHat)];
        if (hats.Count == 0)
        {
            return;
        }

        if (density == DrumDensity.Sparse)
        {
            // Achtel oder nur Viertel.
            int spacing = random.Next(3) == 0 ? 4 : 2;
            foreach ((int NoteNumber, int Step) key in hats.Where(key => key.Step % spacing != 0))
            {
                bar.Remove(key);
            }
        }
        else if (density == DrumDensity.Dense)
        {
            for (int step = 0; step < TemplateSteps; step++)
            {
                if (random.NextDouble() < 0.75)
                {
                    bar.TryAdd((DrumGrooves.ClosedHiHat, step), new DrumGrooveHit(step, step % 2 == 0 ? SoftVelocity : GhostVelocity + 0.1));
                }
            }

            int rollStep = random.Next(4) * 4 + 2 + random.Next(2);
            if (bar.TryGetValue((DrumGrooves.ClosedHiHat, rollStep), out DrumGrooveHit rollHit))
            {
                bar[(DrumGrooves.ClosedHiHat, rollStep)] = rollHit with { Repeats = 2 };
            }
        }

        // Offen und geschlossen zugleich klingt nicht: Die offene geht vor.
        foreach ((int NoteNumber, int Step) key in bar.Keys.Where(key => key.NoteNumber == DrumGrooves.OpenHiHat).ToList())
        {
            bar.Remove((DrumGrooves.ClosedHiHat, key.Step));
        }
    }

    private static void addGhosts(Dictionary<(int NoteNumber, int Step), DrumGrooveHit> bar, DrumDensity density, Random random)
    {
        double chance = density switch { DrumDensity.Sparse => 0.0, DrumDensity.Dense => 0.45, _ => 0.12 };
        bool hasSnare = bar.Keys.Any(key => key.NoteNumber == DrumGrooves.Snare);
        foreach (int step in GhostSteps)
        {
            double roll = random.NextDouble();
            if (hasSnare && roll < chance)
            {
                bar.TryAdd((DrumGrooves.Snare, step), new DrumGrooveHit(step, GhostVelocity));
            }
        }
    }

    // Neue Hi-Hat-Schläge weichen gesperrten aus.
    private static void removeClashingHiHats(MidiClipDefinition clip, HashSet<int> lockedNotes)
    {
        HashSet<long> lockedTimes = [.. clip.Notes.Where(note => HiHatNotes.Contains(note.NoteNumber) && lockedNotes.Contains(note.NoteNumber)).Select(timeKey)];
        if (lockedTimes.Count > 0)
        {
            clip.Notes.RemoveAll(note => HiHatNotes.Contains(note.NoteNumber) && !lockedNotes.Contains(note.NoteNumber) && lockedTimes.Contains(timeKey(note)));
        }
    }

    private static long timeKey(NoteDefinition note) => (long)Math.Round(note.StartBeat / DrumGrooveTemplate.StepBeats);
}
