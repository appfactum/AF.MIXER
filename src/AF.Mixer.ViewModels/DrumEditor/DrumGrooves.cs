using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Ein Schlag einer Vorlage: Sechzehntel im Takt (0 … 15), Lautstärke und Wirbel.</summary>
/// <param name="Step">Sechzehntel im Takt.</param>
/// <param name="Velocity">Anschlagstärke 0 … 1.</param>
/// <param name="Repeats">Wirbel (1 = einfacher Schlag).</param>
public readonly record struct DrumGrooveHit(int Step, double Velocity, int Repeats = 1);

/// <summary>Eine Spur einer Vorlage: Notennummer und ihre Schläge in einem 4/4-Takt.</summary>
/// <param name="NoteNumber">Notennummer (GM-Belegung).</param>
/// <param name="Hits">Schläge.</param>
public sealed record DrumGroovePart(int NoteNumber, IReadOnlyList<DrumGrooveHit> Hits);

/// <summary>Eine Groove-Vorlage für einen Takt; beim Einsetzen über den ganzen Clip wiederholt.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="NameKey">Textschlüssel des Namens.</param>
/// <param name="DescriptionKey">Textschlüssel der Beschreibung.</param>
/// <param name="SwingPercent">Empfohlener Swing des Clips.</param>
/// <param name="Parts">Spuren der Vorlage.</param>
public sealed record DrumGrooveTemplate(string Identifier, string NameKey, string DescriptionKey, double SwingPercent, IReadOnlyList<DrumGroovePart> Parts)
{
    /// <summary>Länge der Vorlage in Schlägen (ein 4/4-Takt).</summary>
    public const double LengthBeats = 4.0;

    /// <summary>Ein Sechzehntel in Schlägen.</summary>
    public const double StepBeats = 0.25;

    /// <summary>Schreibt die Vorlage über die ganze Länge des Clips; ersetzt wird alles außer gesperrten Zeilen.</summary>
    public void WriteInto(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        clip.Notes.RemoveAll(note => !DrumRows.IsLocked(clip, note.NoteNumber));
        clip.DrumLanes?.RemoveAll(lane => !DrumRows.IsLocked(clip, lane.NoteNumber));
        if (clip.DrumLanes is { Count: 0 })
        {
            clip.DrumLanes = null;
        }

        // Raster und Swing kommen mit der Vorlage; nur gesperrte Zeilen behalten ihre eigenen.
        DrumRowSettings[] lockedRows = [.. (clip.DrumRows ?? []).Where(row => row.IsLocked)];
        clip.DrumRows = lockedRows.Length == 0 ? null : lockedRows;
        double clipLength = Math.Max(LengthBeats, clip.LengthBeats);
        for (double barStart = 0.0; barStart < clipLength - 1e-9; barStart += LengthBeats)
        {
            foreach (DrumGroovePart part in Parts.Where(part => !DrumRows.IsLocked(clip, part.NoteNumber)))
            {
                foreach (DrumGrooveHit hit in part.Hits)
                {
                    double startBeat = barStart + (hit.Step * StepBeats);
                    if (startBeat < clipLength - 1e-9)
                    {
                        clip.Notes.Add(new NoteDefinition { StartBeat = startBeat, LengthBeats = StepBeats, NoteNumber = part.NoteNumber, Velocity = hit.Velocity, Repeats = hit.Repeats });
                    }
                }
            }
        }

        clip.LengthBeats = clipLength;
        clip.SwingPercent = SwingPercent;
    }
}

/// <summary>Ein Musikstil mit seinen Vorlagen.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="NameKey">Textschlüssel.</param>
/// <param name="TipKey">Textschlüssel des Groove-Tipps.</param>
/// <param name="Templates">Vorlagen.</param>
public sealed record DrumGrooveStyle(string Identifier, string NameKey, string TipKey, IReadOnlyList<DrumGrooveTemplate> Templates);

/// <summary>Alle Groove-Vorlagen (eigene Muster, frei verwendbar) und die Bearbeitungen Variation und Fill.</summary>
public static class DrumGrooves
{
    /// <summary>Bassdrum.</summary>
    public const int Kick = 36;

    /// <summary>Rimshot.</summary>
    public const int Rimshot = 37;

    /// <summary>Snare.</summary>
    public const int Snare = 38;

    /// <summary>Clap.</summary>
    public const int Clap = 39;

    /// <summary>Hi-Hat geschlossen.</summary>
    public const int ClosedHiHat = 42;

    /// <summary>Hi-Hat offen.</summary>
    public const int OpenHiHat = 46;

    /// <summary>Tom tief.</summary>
    public const int LowTom = 41;

    /// <summary>Tom mittel.</summary>
    public const int MidTom = 45;

    /// <summary>Tom hoch.</summary>
    public const int HighTom = 48;

    /// <summary>Crash-Becken.</summary>
    public const int Crash = 49;

    /// <summary>Ride-Becken.</summary>
    public const int Ride = 51;

    /// <summary>Kuhglocke.</summary>
    public const int Cowbell = 56;

    private const double Strong = 0.9;
    private const double Normal = 0.78;
    private const double Soft = 0.58;
    private const double Ghost = 0.32;

    /// <summary>Alle Stile mit je drei Vorlagen.</summary>
    public static IReadOnlyList<DrumGrooveStyle> Styles { get; } =
    [
        new("pop", "Groove_StylePop", "Groove_TipPop",
        [
            Template("pop.straight", "Groove_PopStraight", "Groove_PopStraightText", 50,
                Part(Kick, Strong, 0, 8), Part(Snare, Normal, 4, 12), Eighths(ClosedHiHat)),
            Template("pop.driving", "Groove_PopDriving", "Groove_PopDrivingText", 50,
                Part(Kick, Strong, 0, 6, 8, 10), Part(Snare, Normal, 4, 12), Sixteenths(ClosedHiHat)),
            Template("pop.halftime", "Groove_PopHalftime", "Groove_PopHalftimeText", 50,
                Part(Kick, Strong, 0, 10), Part(Snare, Normal, 8), Part(ClosedHiHat, Soft, 0, 4, 8, 12), Part(OpenHiHat, Soft, 14)),
        ]),
        new("rock", "Groove_StyleRock", "Groove_TipRock",
        [
            Template("rock.basic", "Groove_RockBasic", "Groove_RockBasicText", 50,
                Part(Kick, Strong, 0, 8, 10), Part(Snare, Strong, 4, 12), Eighths(ClosedHiHat)),
            Template("rock.crash", "Groove_RockCrash", "Groove_RockCrashText", 50,
                Part(Kick, Strong, 0, 6, 8), Part(Snare, Strong, 4, 12), Part(Crash, Normal, 0), Part(ClosedHiHat, Soft, 2, 4, 6, 8, 10, 12, 14)),
            Template("rock.toms", "Groove_RockToms", "Groove_RockTomsText", 50,
                Part(Kick, Strong, 0, 8), Part(Snare, Strong, 4, 12), Part(LowTom, Normal, 2, 10), Eighths(ClosedHiHat)),
        ]),
        new("house", "Groove_StyleHouse", "Groove_TipHouse",
        [
            Template("house.four", "Groove_HouseFour", "Groove_HouseFourText", 50,
                Part(Kick, Strong, 0, 4, 8, 12), Part(Clap, Normal, 4, 12), Part(OpenHiHat, Soft, 2, 6, 10, 14)),
            Template("house.deep", "Groove_HouseDeep", "Groove_HouseDeepText", 56,
                Part(Kick, Strong, 0, 4, 8, 12), Part(Clap, Normal, 4, 12), Part(ClosedHiHat, Soft, 2, 6, 10, 14), Part(ClosedHiHat, Ghost, 3, 11), Part(Rimshot, Soft, 7, 15)),
            Template("house.tech", "Groove_HouseTech", "Groove_HouseTechText", 50,
                Part(Kick, Strong, 0, 4, 8, 12), Part(Clap, Normal, 4, 12), Sixteenths(ClosedHiHat), Part(OpenHiHat, Soft, 2, 10)),
        ]),
        new("hiphop", "Groove_StyleHipHop", "Groove_TipHipHop",
        [
            Template("hiphop.boombap", "Groove_HipHopBoomBap", "Groove_HipHopBoomBapText", 56,
                Part(Kick, Strong, 0, 7, 10), Part(Snare, Strong, 4, 12), Eighths(ClosedHiHat)),
            Template("hiphop.laidback", "Groove_HipHopLaidBack", "Groove_HipHopLaidBackText", 62,
                Part(Kick, Strong, 0, 3, 10), Part(Snare, Normal, 4, 12), Part(Snare, Ghost, 15), Sixteenths(ClosedHiHat)),
            Template("hiphop.lofi", "Groove_HipHopLoFi", "Groove_HipHopLoFiText", 60,
                Part(Kick, Normal, 0, 9), Part(Snare, Normal, 4, 12), Part(Rimshot, Soft, 14), Eighths(ClosedHiHat)),
        ]),
        new("trap", "Groove_StyleTrap", "Groove_TipTrap",
        [
            Template("trap.basic", "Groove_TrapBasic", "Groove_TrapBasicText", 50,
                Part(Kick, Strong, 0, 10), Part(Snare, Strong, 8), Sixteenths(ClosedHiHat)),
            Template("trap.rolls", "Groove_TrapRolls", "Groove_TrapRollsText", 50,
                Part(Kick, Strong, 0, 7, 10), Part(Snare, Strong, 8),
                new DrumGroovePart(ClosedHiHat, [.. Enumerable.Range(0, 16).Select(step => new DrumGrooveHit(step, step % 4 == 0 ? Normal : Soft, step is 6 or 14 or 15 ? (step == 15 ? 4 : 2) : 1))])),
            Template("trap.bounce", "Groove_TrapBounce", "Groove_TrapBounceText", 50,
                Part(Kick, Strong, 0, 3, 10, 13), Part(Snare, Strong, 8), Part(ClosedHiHat, Soft, 0, 2, 4, 6, 8, 10, 11, 12, 14)),
        ]),
        new("funk", "Groove_StyleFunk", "Groove_TipFunk",
        [
            Template("funk.basic", "Groove_FunkBasic", "Groove_FunkBasicText", 54,
                Part(Kick, Strong, 0, 3, 10), Part(Snare, Strong, 4, 12), Part(Snare, Ghost, 7, 9, 15), Sixteenths(ClosedHiHat)),
            Template("funk.linear", "Groove_FunkLinear", "Groove_FunkLinearText", 50,
                Part(Kick, Strong, 0, 6, 11), Part(Snare, Strong, 4, 12), Part(Snare, Ghost, 9), Part(ClosedHiHat, Normal, 2, 8, 14)),
            Template("funk.disco", "Groove_FunkDisco", "Groove_FunkDiscoText", 50,
                Part(Kick, Strong, 0, 4, 8, 12), Part(Snare, Normal, 4, 12), Part(OpenHiHat, Soft, 2, 6, 10, 14), Part(ClosedHiHat, Soft, 0, 4, 8, 12)),
        ]),
    ];

    /// <summary>
    /// Variation: Jeder zweite Takt wird aus dem Takt davor kopiert und leicht abgewandelt (eine zusätzliche Bassdrum,
    /// eine leise Snare, eine offene Hi-Hat am Ende). Fest gewürfelt aus der Taktnummer, also wiederholbar.
    /// </summary>
    public static void AddVariation(MidiClipDefinition clip, int beatsPerBar)
    {
        double barBeats = Math.Max(1, beatsPerBar);
        int barCount = (int)Math.Ceiling((clip.LengthBeats / barBeats) - 1e-9);
        for (int barIndex = 1; barIndex < barCount; barIndex += 2)
        {
            double barStart = barIndex * barBeats;
            double previousStart = barStart - barBeats;
            clip.Notes.RemoveAll(note => !DrumRows.IsLocked(clip, note.NoteNumber) && note.StartBeat >= barStart - 1e-9 && note.StartBeat < barStart + barBeats - 1e-9);
            List<NoteDefinition> copies = [.. clip.Notes
                .Where(note => !DrumRows.IsLocked(clip, note.NoteNumber) && note.StartBeat >= previousStart - 1e-9 && note.StartBeat < barStart - 1e-9)
                .Select(note => { NoteDefinition copy = note.Clone(); copy.StartBeat += barBeats; return copy; })];
            clip.Notes.AddRange(copies);

            Random random = new(barIndex * 7919);
            int stepsPerBar = (int)Math.Round(barBeats / DrumGrooveTemplate.StepBeats);
            AddIfFree(clip, Kick, barStart + (DrumGrooveTemplate.StepBeats * (stepsPerBar - 3 + (random.Next(2) * 2))), Normal);
            AddIfFree(clip, Snare, barStart + (DrumGrooveTemplate.StepBeats * (random.Next(2) == 0 ? 7 : stepsPerBar - 1)), Ghost);
            if (!DrumRows.IsLocked(clip, ClosedHiHat) && !DrumRows.IsLocked(clip, OpenHiHat) && clip.Notes.Any(note => note.NoteNumber == ClosedHiHat))
            {
                double openBeat = barStart + (DrumGrooveTemplate.StepBeats * (stepsPerBar - 2));
                clip.Notes.RemoveAll(note => note.NoteNumber == ClosedHiHat && Math.Abs(note.StartBeat - openBeat) < 1e-6);
                AddIfFree(clip, OpenHiHat, openBeat, Soft);
            }
        }
    }

    /// <summary>Fill im letzten Schlag des Clips: Snare, Snare, Tom hoch, Tom tief – lauter werdend. Bassdrum und Becken bleiben.</summary>
    public static void AddFill(MidiClipDefinition clip)
    {
        double fillStart = Math.Max(0.0, clip.LengthBeats - 1.0);
        clip.Notes.RemoveAll(note => note.StartBeat >= fillStart - 1e-9 && note.NoteNumber is not (Kick or Crash or Ride) && !DrumRows.IsLocked(clip, note.NoteNumber));
        (int NoteNumber, double Velocity)[] fill = [(Snare, 0.6), (Snare, 0.7), (HighTom, 0.82), (LowTom, 0.95)];
        for (int step = 0; step < fill.Length; step++)
        {
            if (DrumRows.IsLocked(clip, fill[step].NoteNumber))
            {
                continue;
            }

            clip.Notes.Add(new NoteDefinition { StartBeat = fillStart + (step * DrumGrooveTemplate.StepBeats), LengthBeats = DrumGrooveTemplate.StepBeats, NoteNumber = fill[step].NoteNumber, Velocity = fill[step].Velocity });
        }
    }

    private static void AddIfFree(MidiClipDefinition clip, int noteNumber, double startBeat, double velocity)
    {
        if (!DrumRows.IsLocked(clip, noteNumber) && startBeat < clip.LengthBeats - 1e-9 && !clip.Notes.Any(note => note.NoteNumber == noteNumber && Math.Abs(note.StartBeat - startBeat) < 1e-6))
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = startBeat, LengthBeats = DrumGrooveTemplate.StepBeats, NoteNumber = noteNumber, Velocity = velocity });
        }
    }

    private static DrumGrooveTemplate Template(string identifier, string nameKey, string descriptionKey, double swingPercent, params DrumGroovePart[] parts)
        => new(identifier, nameKey, descriptionKey, swingPercent, parts);

    private static DrumGroovePart Part(int noteNumber, double velocity, params int[] steps)
        => new(noteNumber, [.. steps.Select(step => new DrumGrooveHit(step, velocity))]);

    private static DrumGroovePart Eighths(int noteNumber)
        => new(noteNumber, [.. Enumerable.Range(0, 8).Select(index => new DrumGrooveHit(index * 2, index % 2 == 0 ? Normal : Soft))]);

    private static DrumGroovePart Sixteenths(int noteNumber)
        => new(noteNumber, [.. Enumerable.Range(0, 16).Select(step => new DrumGrooveHit(step, step % 4 == 0 ? Normal : step % 2 == 0 ? Soft : Ghost + 0.1))]);
}
