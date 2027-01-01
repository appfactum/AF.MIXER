using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Ein leeres Feld, auf dem ein Schlag gut passen würde.</summary>
/// <param name="NoteNumber">Sound der Zeile.</param>
/// <param name="Step">Schritt im Raster der Zeile.</param>
/// <param name="StartBeat">Beginn relativ zum Clip in Schlägen.</param>
/// <param name="Velocity">Lautstärke, mit der der Schlag gesetzt wird.</param>
public readonly record struct DrumHint(int NoteNumber, int Step, double StartBeat, double Velocity);

/// <summary>Eine Zeile, in der Felder leuchten dürfen.</summary>
/// <param name="NoteNumber">Sound.</param>
/// <param name="StepBeats">Länge eines Schritts.</param>
/// <param name="LengthBeats">Eigene Länge des Musters; null = so lang wie der Clip.</param>
public readonly record struct DrumHintRow(int NoteNumber, double StepBeats, double? LengthBeats);

/// <summary>
/// Findet die leeren Felder, die den vorhandenen Beat am sinnvollsten weiterführen. Gezählt wird, was die Vorlagen des Stils
/// an dieser Stelle spielen, was der Beat in seinen anderen Takten dort schon spielt und was ihm noch fehlt. Derselbe Beat
/// ergibt immer dieselben Felder.
/// </summary>
public static class DrumHints
{
    /// <summary>Höchstens so viele Felder leuchten zugleich.</summary>
    public const int MaximumCount = 5;

    private const int WantedCount = 3;
    private const int MaximumPerRow = 2;
    private const int TemplateSteps = 16;
    private const double MinimumScore = 0.08;
    private const double ExtraHintScore = 0.3;
    private const double SameRowPenalty = 0.25;
    private const double SameStepPenalty = 0.35;
    private const double GhostVelocity = 0.32;
    private const double SoftVelocity = 0.58;
    private const double NormalVelocity = 0.78;
    private const double AccentVelocity = 0.9;

    private static readonly int[] GhostSteps = [7, 9, 15];
    private static readonly int[] SyncopatedKickSteps = [3, 6, 7, 10, 11, 14];

    /// <summary>Gruppe eines Sounds; Sounds einer Gruppe übernehmen im Beat dieselbe Aufgabe.</summary>
    private enum Role
    {
        /// <summary>Bassdrum.</summary>
        Kick,

        /// <summary>Snare oder Clap.</summary>
        Backbeat,

        /// <summary>Hi-Hat, offen oder geschlossen.</summary>
        HiHat,

        /// <summary>Tom.</summary>
        Tom,

        /// <summary>Crash-Becken.</summary>
        Crash,

        /// <summary>Alles andere.</summary>
        Other,
    }

    /// <summary>Sucht die Felder in einem Ausschnitt des Clips.</summary>
    /// <param name="clip">Clip.</param>
    /// <param name="rows">Zeilen, in denen Felder leuchten dürfen.</param>
    /// <param name="style">Stil, an dem sich die Felder orientieren.</param>
    /// <param name="beatsPerBar">Schläge je Takt.</param>
    /// <param name="firstBeat">Beginn des Ausschnitts.</param>
    /// <param name="lastBeat">Ende des Ausschnitts.</param>
    /// <param name="isExcluded">Felder (Sound, Schritt), die nie leuchten; null = keine.</param>
    /// <returns>Die besten Felder, bestes zuerst; leer, wenn nichts mehr passt.</returns>
    public static IReadOnlyList<DrumHint> Find(MidiClipDefinition clip, IReadOnlyList<DrumHintRow> rows, DrumGrooveStyle style, double beatsPerBar, double firstBeat, double lastBeat, Func<int, int, bool>? isExcluded = null)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(style);
        int stepsPerBar = Math.Max(1, (int)Math.Round(beatsPerBar / DrumGrooveTemplate.StepBeats));
        int stepCount = (int)Math.Ceiling((clip.LengthBeats / DrumGrooveTemplate.StepBeats) - 1e-6);
        int firstStep = Math.Max(0, (int)Math.Ceiling((firstBeat / DrumGrooveTemplate.StepBeats) - 1e-6));
        int endStep = Math.Min(stepCount, (int)Math.Floor((lastBeat / DrumGrooveTemplate.StepBeats) + 1e-6));
        Beat beat = new(clip, stepsPerBar, stepCount);
        List<(DrumHint Hint, int Sixteenth, double Score)> candidates = [];
        foreach (DrumHintRow row in rows)
        {
            HashSet<int> occupiedSteps = [.. clip.Notes.Where(note => note.NoteNumber == row.NoteNumber).Select(note => (int)Math.Round(note.StartBeat / row.StepBeats))];
            for (int sixteenth = firstStep; sixteenth < endStep; sixteenth++)
            {
                double startBeat = sixteenth * DrumGrooveTemplate.StepBeats;
                int step = (int)Math.Round(startBeat / row.StepBeats);
                if (Math.Abs((step * row.StepBeats) - startBeat) > 1e-6 || occupiedSteps.Contains(step) || isExcluded?.Invoke(row.NoteNumber, step) == true)
                {
                    continue;
                }

                (double score, double velocity) = rate(beat, style, row.NoteNumber, sixteenth);
                if (score >= MinimumScore)
                {
                    candidates.Add((new DrumHint(row.NoteNumber, step, startBeat, Math.Round(velocity, 2)), sixteenth, score));
                }
            }
        }

        return pick(candidates, rows, stepsPerBar);
    }

    // Immer das beste Feld; gleiche Zeile und gleiche Stelle im Takt zählen danach weniger, damit sich die Felder verteilen.
    private static List<DrumHint> pick(List<(DrumHint Hint, int Sixteenth, double Score)> candidates, IReadOnlyList<DrumHintRow> rows, int stepsPerBar)
    {
        List<DrumHint> chosen = [];
        HashSet<(int NoteNumber, long Position)> usedPatternSteps = [];
        Dictionary<int, double?> laneLengths = rows.ToDictionary(row => row.NoteNumber, row => row.LengthBeats);
        Dictionary<int, int> countPerRow = [];
        HashSet<int> usedBarSteps = [];
        int maximumPerRow = rows.Count <= 2 ? WantedCount : MaximumPerRow;
        while (chosen.Count < MaximumCount)
        {
            int bestIndex = -1;
            double bestScore = chosen.Count < WantedCount ? double.NegativeInfinity : ExtraHintScore;
            for (int candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
            {
                (DrumHint hint, int sixteenth, double baseScore) = candidates[candidateIndex];
                int rowCount = countPerRow.GetValueOrDefault(hint.NoteNumber);
                if (rowCount >= maximumPerRow || usedPatternSteps.Contains(patternKey(hint)))
                {
                    continue;
                }

                // Frühere Stellen gehen bei Gleichstand vor.
                double score = baseScore - (rowCount * SameRowPenalty) - (usedBarSteps.Contains(sixteenth % stepsPerBar) ? SameStepPenalty : 0.0) - (sixteenth * 1e-5);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = candidateIndex;
                }
            }

            if (bestIndex < 0)
            {
                break;
            }

            (DrumHint bestHint, int bestSixteenth, _) = candidates[bestIndex];
            chosen.Add(bestHint);
            countPerRow[bestHint.NoteNumber] = countPerRow.GetValueOrDefault(bestHint.NoteNumber) + 1;
            usedBarSteps.Add(bestSixteenth % stepsPerBar);
            usedPatternSteps.Add(patternKey(bestHint));
        }

        return chosen;

        // Zeilen mit eigener Länge: Alle Wiederholungen eines Felds sind dasselbe Feld.
        (int NoteNumber, long Position) patternKey(DrumHint hint)
        {
            double position = laneLengths[hint.NoteNumber] is double lengthBeats and > 0.0 ? hint.StartBeat % lengthBeats : hint.StartBeat;
            return (hint.NoteNumber, (long)Math.Round(position * 960.0));
        }
    }

    // Wie gut ein Schlag hier passt (0 = gar nicht) und wie laut er wäre.
    private static (double Score, double Velocity) rate(Beat beat, DrumGrooveStyle style, int noteNumber, int sixteenth)
    {
        int barIndex = sixteenth / beat.StepsPerBar;
        int barStep = sixteenth % beat.StepsPerBar;
        int templateStep = barStep % TemplateSteps;
        Role role = roleOf(noteNumber);
        if (clashes(beat, style, role, sixteenth, templateStep))
        {
            return (0.0, 0.0);
        }

        (double templateShare, double templateVelocity) = templateHits(style, noteNumber, templateStep);
        (double repeatShare, double repeatVelocity) = beat.OtherBars(noteNumber, barIndex, barStep);
        double score = templateShare + (0.9 * repeatShare);
        double velocity = repeatShare > 0.0 ? repeatVelocity : templateVelocity;

        // Was dem Takt noch fehlt, kommt zuerst: die Eins, der Gegenschlag, der Puls.
        if (templateShare > 0.0 && !beat.HasRole(role, barIndex))
        {
            score += role switch { Role.Kick when templateStep == 0 => 0.5, Role.Backbeat => 0.45, Role.HiHat => 0.2, _ => 0.0 };
        }

        // Snare und Clap zusammen doppeln nur; der Gegenschlag gehört einem von beiden.
        if (role == Role.Backbeat && beat.HasOtherBackbeat(noteNumber))
        {
            score -= 0.55;
        }

        (double Score, double Velocity) extra = role switch
        {
            Role.Backbeat when noteNumber == DrumGrooves.Snare && GhostSteps.Contains(templateStep) && beat.HasRole(Role.Backbeat, barIndex) => (0.3, GhostVelocity),
            Role.Kick when SyncopatedKickSteps.Contains(templateStep) && beat.HasRole(Role.Kick, barIndex) => (0.12, NormalVelocity),
            Role.HiHat when noteNumber == DrumGrooves.ClosedHiHat && beat.HasRole(Role.HiHat, barIndex) => (0.1, templateStep % 2 == 0 ? SoftVelocity : GhostVelocity + 0.1),
            Role.HiHat when noteNumber == DrumGrooves.OpenHiHat && templateStep == TemplateSteps - 2 => (0.25, SoftVelocity),
            Role.Crash when sixteenth == 0 => (0.28, NormalVelocity),
            Role.Tom when barIndex == beat.BarCount - 1 && barStep >= beat.StepsPerBar - 3 => (0.15 + (0.05 * (barStep - beat.StepsPerBar + 3)), NormalVelocity),
            Role.Other when beat.HasRole(Role.Backbeat, barIndex) && templateStep is 3 or 7 or 10 or 15 => (0.14, SoftVelocity),
            _ => (0.0, 0.0),
        };
        return extra.Score > score ? extra : (score, Math.Clamp(velocity, 0.1, AccentVelocity));
    }

    // Was sich im Weg steht: offene und geschlossene Hi-Hat zugleich, Bassdrum auf dem Gegenschlag (außer der Stil macht das so).
    private static bool clashes(Beat beat, DrumGrooveStyle style, Role role, int sixteenth, int templateStep) => role switch
    {
        Role.HiHat => beat.HasHit(Role.HiHat, sixteenth),
        Role.Kick => beat.HasHit(Role.Backbeat, sixteenth) && !playsTogether(style, templateStep),
        Role.Backbeat => beat.HasHit(Role.Backbeat, sixteenth) || (beat.HasHit(Role.Kick, sixteenth) && !playsTogether(style, templateStep)),
        _ => false,
    };

    private static bool playsTogether(DrumGrooveStyle style, int templateStep)
        => style.Templates.Any(template => hasRoleAt(template, Role.Kick, templateStep) && hasRoleAt(template, Role.Backbeat, templateStep));

    private static bool hasRoleAt(DrumGrooveTemplate template, Role role, int templateStep)
        => template.Parts.Any(part => roleOf(part.NoteNumber) == role && part.Hits.Any(hit => hit.Step == templateStep));

    // Anteil der Vorlagen, die den Sound an dieser Stelle spielen, und ihre mittlere Lautstärke.
    private static (double Share, double Velocity) templateHits(DrumGrooveStyle style, int noteNumber, int templateStep)
    {
        // Die tiefe Bassdrum (35) spielt, was die Vorlagen der anderen geben.
        int templateNoteNumber = roleOf(noteNumber) == Role.Kick ? DrumGrooves.Kick : noteNumber;
        int count = 0;
        double velocitySum = 0.0;
        foreach (DrumGrooveTemplate template in style.Templates)
        {
            foreach (DrumGrooveHit hit in template.Parts.Where(part => part.NoteNumber == templateNoteNumber).SelectMany(part => part.Hits).Where(hit => hit.Step == templateStep).Take(1))
            {
                count++;
                velocitySum += hit.Velocity;
            }
        }

        return count == 0 ? (0.0, 0.0) : ((double)count / style.Templates.Count, velocitySum / count);
    }

    private static Role roleOf(int noteNumber) => noteNumber switch
    {
        DrumGrooves.Kick or DrumGrooves.Kick - 1 => Role.Kick,
        DrumGrooves.Snare or DrumGrooves.Snare + 2 or DrumGrooves.Clap => Role.Backbeat,
        DrumGrooves.ClosedHiHat or DrumGrooves.ClosedHiHat + 2 or DrumGrooves.OpenHiHat => Role.HiHat,
        41 or 43 or 45 or 47 or 48 or 50 => Role.Tom,
        DrumGrooves.Crash or 57 => Role.Crash,
        _ => Role.Other,
    };

    /// <summary>Der vorhandene Beat, nach Sechzehnteln nachgeschlagen.</summary>
    private sealed class Beat
    {
        private readonly Dictionary<(int NoteNumber, int Sixteenth), double> _velocities = [];
        private readonly HashSet<(Role Role, int Sixteenth)> _roleHits = [];
        private readonly HashSet<(Role Role, int BarIndex)> _rolesPerBar = [];
        private readonly HashSet<int> _backbeatSounds = [];
        private readonly HashSet<int> _filledBars = [];

        /// <summary>Liest den Clip ein.</summary>
        /// <param name="clip">Clip.</param>
        /// <param name="stepsPerBar">Sechzehntel je Takt.</param>
        /// <param name="stepCount">Sechzehntel im Clip.</param>
        public Beat(MidiClipDefinition clip, int stepsPerBar, int stepCount)
        {
            StepsPerBar = stepsPerBar;
            BarCount = Math.Max(1, (stepCount + stepsPerBar - 1) / stepsPerBar);
            foreach (NoteDefinition note in clip.Notes)
            {
                if (note.IsMuted)
                {
                    continue;
                }

                int sixteenth = (int)Math.Round(note.StartBeat / DrumGrooveTemplate.StepBeats);
                Role role = roleOf(note.NoteNumber);
                _velocities[(note.NoteNumber, sixteenth)] = note.Velocity;
                _roleHits.Add((role, sixteenth));
                _rolesPerBar.Add((role, sixteenth / stepsPerBar));
                _filledBars.Add(sixteenth / stepsPerBar);
                if (role == Role.Backbeat)
                {
                    _backbeatSounds.Add(note.NoteNumber);
                }
            }
        }

        /// <summary>Sechzehntel je Takt.</summary>
        public int StepsPerBar { get; }

        /// <summary>Takte im Clip.</summary>
        public int BarCount { get; }

        /// <summary>Spielt hier schon ein Sound dieser Gruppe?</summary>
        public bool HasHit(Role role, int sixteenth) => _roleHits.Contains((role, sixteenth));

        /// <summary>Spielt diese Gruppe in diesem Takt überhaupt?</summary>
        public bool HasRole(Role role, int barIndex) => _rolesPerBar.Contains((role, barIndex));

        /// <summary>Spielt schon ein anderer Sound den Gegenschlag?</summary>
        public bool HasOtherBackbeat(int noteNumber) => _backbeatSounds.Count > (_backbeatSounds.Contains(noteNumber) ? 1 : 0);

        /// <summary>Anteil der anderen gefüllten Takte mit einem Schlag an derselben Stelle und ihre mittlere Lautstärke.</summary>
        public (double Share, double Velocity) OtherBars(int noteNumber, int barIndex, int barStep)
        {
            int filledCount = 0;
            int hitCount = 0;
            double velocitySum = 0.0;
            foreach (int filledBar in _filledBars)
            {
                if (filledBar == barIndex)
                {
                    continue;
                }

                filledCount++;
                if (_velocities.TryGetValue((noteNumber, (filledBar * StepsPerBar) + barStep), out double velocity))
                {
                    hitCount++;
                    velocitySum += velocity;
                }
            }

            return hitCount == 0 ? (0.0, 0.0) : ((double)hitCount / filledCount, velocitySum / hitCount);
        }
    }
}
