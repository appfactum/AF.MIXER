using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>
/// Teilt Clips, ohne dass sich etwas anders anhört: Noten, Dateistelle, Pegelkurve, Warp-Marker, Take-Wechsel und
/// rückwärts gespieltes Audio passen in beiden Teilen. Ohne Oberfläche und ohne Rückgängig.
/// </summary>
public static class ClipSplitting
{
    /// <summary>Kürzt einen Clip auf seinen vorderen Teil und liefert den hinteren als neuen Clip.</summary>
    /// <param name="front">Clip; ist danach der vordere Teil.</param>
    /// <param name="offsetBeats">Schnittstelle in Schlägen ab Clip-Anfang.</param>
    /// <param name="tempoBeatsPerMinute">Tempo des Projekts.</param>
    public static MidiClipDefinition SplitOff(MidiClipDefinition front, double offsetBeats, double tempoBeatsPerMinute)
    {
        ArgumentNullException.ThrowIfNull(front);
        double originalLength = front.LengthBeats;
        MidiClipDefinition back = front.Clone();
        back.StartBeat = front.StartBeat + offsetBeats;
        back.LengthBeats = originalLength - offsetBeats;
        front.LengthBeats = offsetBeats;
        back.Notes = [.. front.Notes.Where(note => note.StartBeat + 1e-9 >= offsetBeats).Select(note =>
        {
            NoteDefinition moved = note.Clone();
            moved.StartBeat -= offsetBeats;
            return moved;
        })];
        front.Notes.RemoveAll(note => note.StartBeat + 1e-9 >= offsetBeats);
        foreach (NoteDefinition note in front.Notes)
        {
            note.LengthBeats = Math.Min(note.LengthBeats, offsetBeats - note.StartBeat);
        }

        ClipExpression.Split(front, back, offsetBeats);

        if (front.Audio is AudioClipContent frontAudio && back.Audio is AudioClipContent backAudio)
        {
            // Rückwärts klingt das Ende der Aufnahme zuerst: Dort rückt die Dateistelle des vorderen Teils weiter.
            if (frontAudio.IsReversed)
            {
                advanceSource(frontAudio, originalLength - offsetBeats, tempoBeatsPerMinute);
            }
            else
            {
                advanceSource(backAudio, offsetBeats, tempoBeatsPerMinute);
            }

            backAudio.FadeInBeats = 0;
            // Die Einstellungen der Überblendung gehören zum Anfang des Clips – der hintere Teil beginnt neu.
            backAudio.CrossfadeCurve = FadeCurve.EqualPower;
            backAudio.CrossfadeInsetStartBeats = 0;
            backAudio.CrossfadeInsetEndBeats = 0;
            // Pegelkurve: beide Teile klingen wie vorher; die Stellen des hinteren zählen ab seinem Anfang.
            (frontAudio.GainPoints, backAudio.GainPoints) = GainEnvelope.Split(frontAudio.GainPoints, offsetBeats);
            frontAudio.FadeOutBeats = 0;
            frontAudio.FadeInBeats = Math.Min(frontAudio.FadeInBeats, offsetBeats);
            backAudio.FadeOutBeats = Math.Min(backAudio.FadeOutBeats, back.LengthBeats);
            splitComp(frontAudio, backAudio, offsetBeats);
        }

        if (front.Rondo is RondoContent frontRondo && back.Rondo is RondoContent backRondo)
        {
            backRondo.Pattern.PhaseBeats += offsetBeats;
            frontRondo.ComposedFingerprint = 0;
            backRondo.ComposedFingerprint = 0;
        }

        DrumLanes.AdjustAfterCut(front, 0.0);
        DrumLanes.AdjustAfterCut(back, offsetBeats);

        return back;
    }

    /// <summary>Ein Ausschnitt eines Clips als eigener Clip an derselben Stelle im Stück; das Original bleibt unverändert.</summary>
    /// <param name="clip">Clip.</param>
    /// <param name="fromBeat">Beginn in Schlägen ab Clip-Anfang.</param>
    /// <param name="toBeat">Ende.</param>
    /// <param name="tempoBeatsPerMinute">Tempo des Projekts.</param>
    public static MidiClipDefinition Extract(MidiClipDefinition clip, double fromBeat, double toBeat, double tempoBeatsPerMinute)
    {
        ArgumentNullException.ThrowIfNull(clip);
        MidiClipDefinition extract = clip.Clone();
        if (toBeat < extract.LengthBeats - 1e-9)
        {
            _ = SplitOff(extract, toBeat, tempoBeatsPerMinute);
        }

        return fromBeat > 1e-9 ? SplitOff(extract, fromBeat, tempoBeatsPerMinute) : extract;
    }

    // Lässt den Clip um so viele Schläge später in der Aufnahme beginnen; Warp-Marker zählen ab dem neuen Anfang.
    private static void advanceSource(AudioClipContent audio, double beats, double tempoBeatsPerMinute)
    {
        double sourceSeconds = audio.IsWarped
            ? ClipAudioRenderer.BeatToSourceSeconds(audio, beats)
            : beats * 60.0 / Math.Max(1.0, tempoBeatsPerMinute);
        audio.SourceOffsetSeconds += sourceSeconds;
        audio.WarpMarkers = [.. audio.WarpMarkers.Where(marker => marker.Beat > beats + 1e-9)
            .Select(marker => new WarpMarker { Beat = marker.Beat - beats, SourceSeconds = marker.SourceSeconds - sourceSeconds })];
    }

    // Take-Wechsel: Der hintere Teil beginnt mit dem Take, der an der Schnittstelle spielt.
    private static void splitComp(AudioClipContent front, AudioClipContent back, double offsetBeats)
    {
        if (front.CompSegments.Count == 0)
        {
            return;
        }

        int takeAtSplit = front.ActiveTakeIndex;
        List<AudioCompSegment> laterSegments = [];
        foreach (AudioCompSegment segment in front.CompSegments.OrderBy(segment => segment.StartBeat))
        {
            if (segment.StartBeat <= offsetBeats + 1e-9)
            {
                takeAtSplit = segment.TakeIndex;
            }
            else
            {
                laterSegments.Add(new AudioCompSegment { StartBeat = segment.StartBeat - offsetBeats, TakeIndex = segment.TakeIndex });
            }
        }

        back.CompSegments = [new AudioCompSegment { StartBeat = 0.0, TakeIndex = takeAtSplit }, .. laterSegments];
        front.CompSegments = [.. front.CompSegments.Where(segment => segment.StartBeat < offsetBeats - 1e-9)];
    }
}
