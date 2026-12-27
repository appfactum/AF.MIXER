using AF.Mixer.Model;
using AF.Mixer.ViewModels.Examples;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Film der Demo-Songs: Jeder Song läuft ganz, die Ansicht wechselt an den Abschnittsgrenzen.</summary>
public sealed class SongFilmScenes(MainViewModel main, IFilmAudio audio)
{
    private const double MinimumShotSeconds = 9.0;
    private const double MaximumShotSeconds = 19.0;
    private const double TailSeconds = 3.0;

    /// <summary>Szene „d_Kennung“.</summary>
    public FilmScript Create(string name)
    {
        ExampleProjectKind kind = Enum.Parse<ExampleProjectKind>(name[2..]);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        main.OpenExampleProject(kind);
        ProjectDocument project = main.Project;
        double tempo = project.TempoBeatsPerMinute;
        double beatsPerSecond = tempo / 60.0;
        double songBeats = project.CalculateLengthInBeats();
        FilmScript script = new() { BeatsPerMinute = tempo, LengthBeats = songBeats + (TailSeconds * beatsPerSecond) };

        // Schnitte: Abschnittsgrenzen; lange Abschnitte werden auf einer Taktgrenze geteilt.
        List<double> cuts = [0.0];
        double[] borders = [.. project.Sections.Select(section => section.StartBeat).Where(beat => beat > 0.0), songBeats];
        foreach (double border in borders)
        {
            double length = border - cuts[^1];
            int parts = (int)Math.Ceiling(length / (MaximumShotSeconds * beatsPerSecond) - 0.15);
            double from = cuts[^1];
            for (int part = 1; part < parts; part++)
            {
                cuts.Add(from + (Math.Round(length * part / parts / 8.0) * 8.0));
            }

            if (border < songBeats - (MinimumShotSeconds * beatsPerSecond) && border - cuts[^1] >= MinimumShotSeconds * beatsPerSecond)
            {
                cuts.Add(border);
            }
        }

        string[] cycle = ["editor", "mixer", "editor", "devices", "notes", "editor", "arrange"];
        Dictionary<string, int> shown = [];
        for (int index = 0; index < cuts.Count; index++)
        {
            double beat = cuts[index];
            double end = index + 1 < cuts.Count ? cuts[index + 1] : songBeats;
            string shot = index == 0 || index == cuts.Count - 1 ? "arrange" : cycle[(index - 1) % cycle.Length];
            TrackViewModel featured = feature(beat, end, shown, shot);
            bool isLast = index == cuts.Count - 1;
            string label = shot switch { "arrange" => "Arrangement", "mixer" => "Mixer", "devices" => "Devices|" + featured.Name, "notes" => "Piano roll|" + featured.Name, _ => "Instrument|" + featured.Name };
            script.At(beat, "SHOT|" + label, () => show(script, shot, featured, beat, isLast));
        }

        script.At(songBeats, "Ende", () => { });
        main.Arrangement.ZoomToFitCommand.Execute(null);
        main.ActiveDockTab = DockTab.Mixer;
        main.IsLoopEnabled = false;
        audio.Engine!.SeekToBeat(0.0);
        audio.Engine!.Play();
        return script;
    }

    // Die Spur, die in dieser Einstellung am meisten spielt und noch am seltensten zu sehen war.
    private TrackViewModel feature(double from, double to, Dictionary<string, int> shown, string shot)
    {
        TrackViewModel best = main.Tracks[0];
        double bestScore = double.MinValue;
        foreach (TrackViewModel track in main.Tracks.Where(track => !track.IsAudioTrack && track.Runtime.Definition.InstrumentKind != InstrumentKind.Audio && track.Runtime.Definition.InstrumentBusSource.Length == 0))
        {
            int notes = track.Runtime.Definition.Clips.Sum(clip => clip.Notes.Count(note => clip.StartBeat + note.StartBeat >= from && clip.StartBeat + note.StartBeat < to));
            if (notes < 4 && !(notes > 0 && to - from < 24.0))
            {
                continue;
            }

            bool isDrums = track.Runtime.Definition.InstrumentKind == InstrumentKind.Pads;
            double score = (Math.Min(notes, 60) / 60.0) - (3.0 * shown.GetValueOrDefault(track.Name)) - (shot == "notes" && isDrums ? 2.0 : 0.0) - (isDrums ? 0.4 : 0.0);
            if (score > bestScore)
            {
                (best, bestScore) = (track, score);
            }
        }

        if (shot is "editor" or "notes" or "devices")
        {
            shown[best.Name] = shown.GetValueOrDefault(best.Name) + 1;
        }

        return best;
    }

    private void show(FilmScript script, string shot, TrackViewModel featured, double beat, bool isLast)
    {
        script.Target = "main";
        main.IsDockHidden = shot == "arrange" && !isLast;
        main.ActiveView = WorkspaceView.Arrangement;
        main.Arrangement.SelectClip(null);
        switch (shot)
        {
            case "editor":
                main.SelectTrack(featured);
                main.OpenInstrumentEditor(featured);
                script.Target = "editor:" + featured.Name;
                break;
            case "mixer":
                main.ActiveView = WorkspaceView.Mixer;
                break;
            case "devices":
                main.SelectTrack(featured);
                main.ActiveDockTab = DockTab.DeviceChain;
                main.Arrangement.ZoomToFitCommand.Execute(null);
                break;
            case "notes":
                main.SelectTrack(featured);
                if (featured.Clips.LastOrDefault(clip => clip.StartBeat <= beat + 1e-6 && clip.StartBeat + clip.LengthBeats > beat) is { } clip)
                {
                    main.OpenClipInEditor(clip);
                    main.ActiveView = WorkspaceView.PianoRoll;
                    main.PianoRoll.ZoomToFitCommand.Execute(null);
                }

                break;
            default:
                main.ActiveDockTab = DockTab.Mixer;
                main.Arrangement.ZoomToFitCommand.Execute(null);
                break;
        }
    }
}
