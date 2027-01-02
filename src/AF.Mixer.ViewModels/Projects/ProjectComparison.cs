using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Projects;

/// <summary>Kennzahlen eines Projektstands für die Vorschau der Zeitreise.</summary>
/// <param name="TrackCount">Spuren.</param>
/// <param name="ClipCount">Clips.</param>
/// <param name="NoteCount">Noten.</param>
/// <param name="Tempo">Tempo in BPM.</param>
/// <param name="LengthBeats">Ende des letzten Clips in Schlägen.</param>
public sealed record ProjectSummary(int TrackCount, int ClipCount, int NoteCount, double Tempo, double LengthBeats);

/// <summary>Unterschied eines früheren Stands zum aktuellen Projekt (aus Sicht des früheren Stands).</summary>
/// <param name="TrackDelta">Spuren im früheren Stand minus jetzt.</param>
/// <param name="RenamedTracks">Spuren mit anderem Namen.</param>
/// <param name="ChangedClips">Clips, die es so nur in einem der beiden Stände gibt (verschoben, gekürzt, andere Noten …).</param>
/// <param name="MixChanges">Spuren mit anderer Lautstärke, anderem Panorama oder Stummschalten.</param>
/// <param name="EffectChanges">Spuren und Summe mit anderer Effektkette.</param>
/// <param name="TempoBefore">Tempo im früheren Stand.</param>
/// <param name="TempoNow">Tempo jetzt.</param>
public sealed record ProjectDifference(int TrackDelta, int RenamedTracks, int ChangedClips, int MixChanges, int EffectChanges, double TempoBefore, double TempoNow)
{
    /// <summary>True, wenn sich das Tempo unterscheidet.</summary>
    public bool IsTempoChanged => Math.Abs(TempoBefore - TempoNow) > 0.005;

    /// <summary>True, wenn nichts Sichtbares anders ist.</summary>
    public bool IsIdentical => TrackDelta == 0 && RenamedTracks == 0 && ChangedClips == 0 && MixChanges == 0 && EffectChanges == 0 && !IsTempoChanged;
}

/// <summary>Eine Spur in der Mini-Übersicht der Vorschau.</summary>
/// <param name="Name">Spurname.</param>
/// <param name="ColorToken">Farbe (Design-Token).</param>
/// <param name="Clips">Clips als Anteil der Songlänge (Anfang, Länge; 0 … 1).</param>
public sealed record PreviewLane(string Name, string ColorToken, IReadOnlyList<(double Start, double Length)> Clips);

/// <summary>Vergleicht Projektstände (Vorschau der Zeitreise, ohne das Projekt zu laden).</summary>
public static class ProjectComparison
{
    /// <summary>Kennzahlen eines Stands.</summary>
    public static ProjectSummary Summarize(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        int clipCount = project.Tracks.Sum(track => track.Clips.Count);
        int noteCount = project.Tracks.Sum(track => track.Clips.Sum(clip => clip.Notes.Count));
        return new ProjectSummary(project.Tracks.Count, clipCount, noteCount, project.TempoBeatsPerMinute, LengthBeats(project));
    }

    /// <summary>Unterschied von <paramref name="earlier"/> zu <paramref name="current"/>.</summary>
    public static ProjectDifference Compare(ProjectDocument earlier, ProjectDocument current)
    {
        ArgumentNullException.ThrowIfNull(earlier);
        ArgumentNullException.ThrowIfNull(current);
        Dictionary<Guid, TrackDefinition> currentTracks = current.Tracks.ToDictionary(track => track.Identifier);
        int renamed = 0;
        int changedClips = 0;
        int mixChanges = 0;
        int effectChanges = EffectSignature(earlier.MasterEffects) == EffectSignature(current.MasterEffects) ? 0 : 1;
        HashSet<Guid> matched = [];
        foreach (TrackDefinition earlierTrack in earlier.Tracks)
        {
            if (!currentTracks.TryGetValue(earlierTrack.Identifier, out TrackDefinition? currentTrack))
            {
                changedClips += earlierTrack.Clips.Count;
                continue;
            }

            matched.Add(earlierTrack.Identifier);
            if (!string.Equals(earlierTrack.Name, currentTrack.Name, StringComparison.Ordinal))
            {
                renamed++;
            }

            changedClips += ClipDifferences(earlierTrack.Clips, currentTrack.Clips);
            if (Math.Abs(earlierTrack.VolumeDecibels - currentTrack.VolumeDecibels) > 0.05 || Math.Abs(earlierTrack.Pan - currentTrack.Pan) > 0.005
                || earlierTrack.IsMuted != currentTrack.IsMuted)
            {
                mixChanges++;
            }

            if (EffectSignature(earlierTrack.Effects) != EffectSignature(currentTrack.Effects))
            {
                effectChanges++;
            }
        }

        changedClips += current.Tracks.Where(track => !matched.Contains(track.Identifier)).Sum(track => track.Clips.Count);
        return new ProjectDifference(earlier.Tracks.Count - current.Tracks.Count, renamed, changedClips, mixChanges, effectChanges, earlier.TempoBeatsPerMinute, current.TempoBeatsPerMinute);
    }

    /// <summary>Mini-Übersicht: je Spur die Clips als Anteil der Songlänge.</summary>
    public static IReadOnlyList<PreviewLane> Lanes(ProjectDocument project, int maximumLanes)
    {
        ArgumentNullException.ThrowIfNull(project);
        double length = Math.Max(4.0, LengthBeats(project));
        return [.. project.Tracks.Take(Math.Max(0, maximumLanes)).Select(track => new PreviewLane(
            track.Name,
            track.ColorToken,
            [.. track.Clips.Select(clip => (Math.Clamp(clip.StartBeat / length, 0.0, 1.0), Math.Clamp(clip.LengthBeats / length, 0.0, 1.0)))]))];
    }

    private static double LengthBeats(ProjectDocument project)
        => project.Tracks.SelectMany(track => track.Clips).Select(clip => clip.StartBeat + clip.LengthBeats).DefaultIfEmpty(0.0).Max();

    // Clips gelten als gleich, wenn Lage, Länge, Name und Inhalt übereinstimmen; gezählt wird, was nur einer hat.
    private static int ClipDifferences(IReadOnlyList<MidiClipDefinition> earlierClips, IReadOnlyList<MidiClipDefinition> currentClips)
    {
        Dictionary<string, int> remaining = [];
        foreach (MidiClipDefinition clip in currentClips)
        {
            string signature = ClipSignature(clip);
            remaining[signature] = remaining.GetValueOrDefault(signature) + 1;
        }

        int onlyEarlier = 0;
        foreach (MidiClipDefinition clip in earlierClips)
        {
            string signature = ClipSignature(clip);
            if (remaining.GetValueOrDefault(signature) > 0)
            {
                remaining[signature]--;
            }
            else
            {
                onlyEarlier++;
            }
        }

        int onlyCurrent = remaining.Values.Sum();
        return Math.Max(onlyEarlier, onlyCurrent);
    }

    private static string ClipSignature(MidiClipDefinition clip)
    {
        long noteHash = 17;
        foreach (NoteDefinition note in clip.Notes)
        {
            noteHash = unchecked((noteHash * 31) + HashCode.Combine(Math.Round(note.StartBeat, 4), Math.Round(note.LengthBeats, 4), note.NoteNumber, Math.Round(note.Velocity, 3), note.Expression?.Count ?? 0));
        }

        return string.Create(CultureInfo.InvariantCulture, $"{clip.StartBeat:0.####}|{clip.LengthBeats:0.####}|{clip.Name}|{clip.Notes.Count}|{noteHash}|{AudioSignature(clip.Audio)}");
    }

    private static string AudioSignature(AudioClipContent? audio) => audio is null
        ? string.Empty
        : string.Create(CultureInfo.InvariantCulture, $"{audio.Takes.Count}|{audio.ActiveTakeIndex}|{audio.SourceOffsetSeconds:0.####}|{audio.GainDecibels:0.##}|{audio.FadeInBeats:0.###}|{audio.FadeOutBeats:0.###}|{(int)audio.CrossfadeCurve}|{audio.CrossfadeInsetStartBeats:0.###}|{audio.CrossfadeInsetEndBeats:0.###}");

    private static string EffectSignature(IEnumerable<EffectDefinition> effects)
        => string.Join(";", effects.Select(effect => effect.Kind + (effect.IsBypassed ? "-" : "+")
            + string.Join(",", effect.Parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value.ToString("0.###", CultureInfo.InvariantCulture)))));
}
