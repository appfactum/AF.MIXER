using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>
/// Änderung an den Clips einer Spur, gespeichert als Zustand vorher/nachher.
/// Einfach und robust: Jede Bearbeitung (Verschieben, Noten zeichnen, Aufnahme …) lässt sich so rückgängig machen.
/// </summary>
public sealed class TrackClipsEdit : IUndoableEdit
{
    private readonly TrackViewModel _track;
    private readonly IReadOnlyList<MidiClipDefinition> _clipsBefore;
    private readonly IReadOnlyList<MidiClipDefinition> _clipsAfter;

    /// <summary>Erzeugt den Schritt.</summary>
    public TrackClipsEdit(TrackViewModel track, IReadOnlyList<MidiClipDefinition> clipsBefore, IReadOnlyList<MidiClipDefinition> clipsAfter, string descriptionKey)
    {
        _track = track;
        _clipsBefore = clipsBefore;
        _clipsAfter = clipsAfter;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo() => _track.RestoreClips(ClipSnapshots.CloneAll(_clipsBefore));

    /// <inheritdoc />
    public void Redo() => _track.RestoreClips(ClipSnapshots.CloneAll(_clipsAfter));
}

/// <summary>Kopieren und Vergleichen von Clip-Listen.</summary>
public static class ClipSnapshots
{
    private const double PositionTolerance = 1e-9;

    /// <summary>Tiefe Kopie aller Clips.</summary>
    public static List<MidiClipDefinition> CloneAll(IEnumerable<MidiClipDefinition> clips) => [.. clips.Select(clip => clip.Clone())];

    /// <summary>True, wenn beide Listen inhaltlich gleich sind (dann wird kein Rückgängig-Schritt angelegt).</summary>
    public static bool AreEquivalent(IReadOnlyList<MidiClipDefinition> firstClips, IReadOnlyList<MidiClipDefinition> secondClips)
    {
        if (firstClips.Count != secondClips.Count)
        {
            return false;
        }

        for (int clipIndex = 0; clipIndex < firstClips.Count; clipIndex++)
        {
            if (!AreEquivalent(firstClips[clipIndex], secondClips[clipIndex]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreSameAudio(AudioClipContent? firstAudio, AudioClipContent? secondAudio)
        => firstAudio is null || secondAudio is null
            ? firstAudio is null && secondAudio is null
            : System.Text.Json.JsonSerializer.Serialize(firstAudio) == System.Text.Json.JsonSerializer.Serialize(secondAudio);

    private static bool AreSameRondo(RondoContent? firstRondo, RondoContent? secondRondo)
        => firstRondo is null || secondRondo is null ? firstRondo is null && secondRondo is null : firstRondo.IsSameAs(secondRondo);

    private static bool AreSameDrumLanes(List<DrumLanePattern>? firstLanes, List<DrumLanePattern>? secondLanes)
        => firstLanes is null || secondLanes is null
            ? firstLanes is null && secondLanes is null
            : firstLanes.Count == secondLanes.Count && firstLanes.Zip(secondLanes).All(pair => pair.First.IsSameAs(pair.Second));

    private static bool AreEquivalent(MidiClipDefinition firstClip, MidiClipDefinition secondClip)
    {
        if (firstClip.Name != secondClip.Name
            || !AreClose(firstClip.StartBeat, secondClip.StartBeat)
            || !AreClose(firstClip.LengthBeats, secondClip.LengthBeats)
            || firstClip.Notes.Count != secondClip.Notes.Count
            || !AreClose(firstClip.SwingPercent, secondClip.SwingPercent)
            || !AreSameAudio(firstClip.Audio, secondClip.Audio)
            || !AreSameRondo(firstClip.Rondo, secondClip.Rondo)
            || !DrumRows.AreSame(firstClip.DrumRows, secondClip.DrumRows)
            || !AreSameDrumLanes(firstClip.DrumLanes, secondClip.DrumLanes))
        {
            return false;
        }

        for (int noteIndex = 0; noteIndex < firstClip.Notes.Count; noteIndex++)
        {
            NoteDefinition firstNote = firstClip.Notes[noteIndex];
            NoteDefinition secondNote = secondClip.Notes[noteIndex];
            bool isSameNote = firstNote.NoteNumber == secondNote.NoteNumber
                && AreClose(firstNote.StartBeat, secondNote.StartBeat)
                && AreClose(firstNote.LengthBeats, secondNote.LengthBeats)
                && AreClose(firstNote.Velocity, secondNote.Velocity)
                && AreClose(firstNote.Probability, secondNote.Probability)
                && firstNote.Repeats == secondNote.Repeats
                && AreClose(firstNote.Pan, secondNote.Pan)
                && firstNote.IsMuted == secondNote.IsMuted;
            if (!isSameNote)
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreClose(double firstValue, double secondValue) => Math.Abs(firstValue - secondValue) < PositionTolerance;
}
