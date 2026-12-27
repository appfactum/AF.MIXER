using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels;

/// <summary>Bereiche einer Spur: herausnehmen, ersetzen, einfügen und Lücken schließen, je ein Rückgängig-Schritt.</summary>
public sealed partial class TrackViewModel
{
    /// <summary>Kürzere Reste, die beim Schneiden übrig bleiben, fallen weg.</summary>
    private const double ShortestRemainderBeats = 1.0 / 64.0;

    /// <summary>
    /// Nimmt einen Zeitbereich heraus und setzt auf Wunsch einen Clip hinein. Was davor und dahinter liegt, bleibt und
    /// klingt wie vorher.
    /// </summary>
    /// <param name="startBeat">Beginn (absolut in Schlägen).</param>
    /// <param name="endBeat">Ende.</param>
    /// <param name="insertedClip">Neuer Clip für diese Stelle oder null.</param>
    /// <param name="descriptionKey">Name des Rückgängig-Schritts.</param>
    /// <param name="onlyClip">Nur diesen Clip schneiden; null = alle Clips der Spur.</param>
    /// <param name="closesGap">True: Alles dahinter rückt um die Länge des Bereichs nach vorn.</param>
    /// <returns>Der eingefügte Clip und der Rest hinter dem Bereich (je null, wenn es ihn nicht gibt).</returns>
    public (ClipViewModel? Inserted, ClipViewModel? Remainder) ReplaceRange(
        double startBeat,
        double endBeat,
        MidiClipDefinition? insertedClip,
        string descriptionKey,
        ClipViewModel? onlyClip = null,
        bool closesGap = false)
    {
        if (endBeat - startBeat <= 1e-9)
        {
            return (null, null);
        }

        double tempo = _playbackEngine.Project.TempoBeatsPerMinute;
        ClipViewModel? remainder = null;
        BeginClipEdit();
        foreach (ClipViewModel clip in Clips.Where(clip => (onlyClip is null || ReferenceEquals(clip, onlyClip)) && clip.StartBeat < endBeat - 1e-9 && clip.EndBeat > startBeat + 1e-9).ToList())
        {
            MidiClipDefinition definition = clip.Definition;
            if (clip.EndBeat - endBeat >= ShortestRemainderBeats)
            {
                MidiClipDefinition back = ClipSplitting.SplitOff(definition, endBeat - definition.StartBeat, tempo);
                remainder = addClipDefinition(back);
            }

            if (startBeat - definition.StartBeat >= ShortestRemainderBeats)
            {
                _ = ClipSplitting.SplitOff(definition, startBeat - definition.StartBeat, tempo);
                clip.RefreshFromDefinition();
            }
            else
            {
                _trackRuntime.Definition.Clips.Remove(definition);
                Clips.Remove(clip);
            }
        }

        if (closesGap)
        {
            foreach (ClipViewModel laterClip in Clips.Where(clip => clip.StartBeat >= endBeat - 1e-9))
            {
                laterClip.StartBeat -= endBeat - startBeat;
            }
        }

        ClipViewModel? inserted = insertedClip is null ? null : addClipDefinition(insertedClip);
        CommitClipEdit(descriptionKey);
        return (inserted, remainder);
    }

    private ClipViewModel addClipDefinition(MidiClipDefinition definition)
    {
        _trackRuntime.Definition.Clips.Add(definition);
        ClipViewModel clip = new(definition, this);
        Clips.Add(clip);
        return clip;
    }
}
