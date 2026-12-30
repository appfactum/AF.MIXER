using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Einstellung von „Verteilen“: so viele Schläge möglichst gleichmäßig auf einen Abschnitt.</summary>
/// <param name="HitCount">Zahl der Schläge (0 = keine).</param>
/// <param name="StepCount">Schritte des Abschnitts.</param>
/// <param name="Offset">Um so viele Schritte beginnt das Muster später.</param>
public readonly record struct DrumDistribution(int HitCount, int StepCount, int Offset)
{
    /// <summary>True, wenn auf diesem Schritt ein Schlag liegt (euklidischer Rhythmus: 3 auf 8 = 1, 4, 7).</summary>
    public bool HasHitAt(int step)
    {
        long patternStep = (((step - Offset) % StepCount) + StepCount) % StepCount;
        return patternStep * HitCount % StepCount < HitCount;
    }

    /// <summary>
    /// Liest die Einstellung aus einem vorhandenen Muster: Ist es schon gleichmäßig verteilt, stimmt auch der Versatz.
    /// </summary>
    /// <param name="hitSteps">Schritte mit Schlag, alle im Abschnitt.</param>
    /// <param name="stepCount">Schritte des Abschnitts.</param>
    public static DrumDistribution Detect(IReadOnlySet<int> hitSteps, int stepCount)
    {
        ArgumentNullException.ThrowIfNull(hitSteps);
        for (int offset = 0; offset < stepCount; offset++)
        {
            DrumDistribution candidate = new(hitSteps.Count, stepCount, offset);
            if (hitSteps.All(candidate.HasHitAt))
            {
                return candidate;
            }
        }

        return new DrumDistribution(hitSteps.Count, stepCount, 0);
    }

    /// <summary>
    /// Schreibt die Verteilung in eine Zeile. Ohne eigene Länge wiederholt sich der Abschnitt bis zum Clip-Ende. Schläge, die
    /// auf ihrem Schritt bleiben, behalten ihre Werte; neue übernehmen die des letzten Schlags davor.
    /// </summary>
    /// <param name="clip">Clip.</param>
    /// <param name="noteNumber">Sound.</param>
    /// <param name="stepBeats">Schrittweite in Schlägen.</param>
    /// <param name="defaultVelocity">Lautstärke, wenn die Zeile noch leer ist.</param>
    public void Apply(MidiClipDefinition clip, int noteNumber, double stepBeats, double defaultVelocity)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (DrumLanes.Find(clip, noteNumber) is not { } lane)
        {
            List<NoteDefinition> previous = [.. clip.Notes.Where(note => note.NoteNumber == noteNumber)];
            clip.Notes.RemoveAll(note => note.NoteNumber == noteNumber);
            clip.Notes.AddRange(createHits(previous, noteNumber, stepBeats, clip.LengthBeats, defaultVelocity));
            return;
        }

        lane.Hits = createHits(lane.Hits, noteNumber, stepBeats, lane.LengthBeats, defaultVelocity);
        // Ausnahmen gelten weiter, solange es ihren Schlag noch gibt.
        lane.Overrides.RemoveAll(laneOverride => laneOverride.ReplacedStartBeat is double replaced && !lane.Hits.Exists(hit => Math.Abs(hit.StartBeat - replaced) < 1e-6));
        DrumLanes.Recompose(clip, noteNumber, stepBeats);
    }

    private List<NoteDefinition> createHits(List<NoteDefinition> previous, int noteNumber, double stepBeats, double lengthBeats, double defaultVelocity)
    {
        Dictionary<int, NoteDefinition> previousByStep = [];
        foreach (NoteDefinition hit in previous.OrderBy(hit => hit.StartBeat))
        {
            previousByStep.TryAdd(DrumPatternEditing.StepOf(hit, stepBeats), hit);
        }

        NoteDefinition? model = previousByStep.Count == 0 ? null : previousByStep.Values.First();
        List<NoteDefinition> hits = [];
        for (int step = 0; step * stepBeats < lengthBeats - 1e-6; step++)
        {
            bool isKept = previousByStep.TryGetValue(step, out NoteDefinition? existing);
            model = existing ?? model;
            if (!HasHitAt(step))
            {
                continue;
            }

            hits.Add(isKept ? existing!.Clone() : new NoteDefinition
            {
                NoteNumber = noteNumber,
                StartBeat = step * stepBeats,
                LengthBeats = Math.Min(stepBeats, lengthBeats - (step * stepBeats)),
                Velocity = model?.Velocity ?? defaultVelocity,
                Pan = model?.Pan ?? 0.0,
                IsMuted = model?.IsMuted ?? false,
            });
        }

        return hits;
    }
}
