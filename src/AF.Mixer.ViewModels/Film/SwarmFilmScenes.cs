using AF.Mixer.Dsp.Instruments.Swarm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Wo der Schwarm im Film gerade gegriffen wird (für den Ring auf der Bühne).</summary>
public static class FilmPointer
{
    /// <summary>Tonhöhe und Panorama des Griffs; null = losgelassen.</summary>
    public static (double Pitch, double Pan)? Grab { get; set; }

    /// <summary>Was der Mauszeiger im Film berührt; null = kein Zeiger im Bild.</summary>
    public static FilmFocus? Focus { get; set; }

    /// <summary>Die Maustaste ist gedrückt (der Zeiger wird kleiner und bekommt einen Ring).</summary>
    public static bool IsPressed { get; set; }

    /// <summary>Knopf, dessen Menü offen ist; null = kein Menü.</summary>
    public static FilmFocus? Menu { get; set; }

    /// <summary>Laufendes Ziehen einer Modulationsquelle; null = keins.</summary>
    public static FilmDrag? Drag { get; set; }

    /// <summary>Bedienkarte, die am Mauszeiger offen ist; null = keine.</summary>
    public static Cards.EditorCardViewModel? EditorCard { get; set; }

    /// <summary>Kontextmenü, das am Mauszeiger offen ist; null = keins.</summary>
    public static IReadOnlyList<Menus.MenuEntryViewModel>? PointerMenu { get; set; }

    /// <summary>Gerätekarte, die allein und vergrößert gefilmt wird; null = ganzes Fenster.</summary>
    public static object? Card { get; set; }

    /// <summary>Höhe des unteren Bereichs für die Geräte-Kette.</summary>
    public static double DockHeight { get; set; } = 330.0;

    /// <summary>Vergrößerung für den Schnitt: 1 = ganzes Fenster.</summary>
    public static double Zoom { get; set; } = 1.0;
}

/// <summary>
/// Ziel des Mauszeigers: das Element mit diesem DataContext (oder das erste Steuerelement mit diesem Klassennamen) und die
/// Stelle darin als Anteil. Im AF.Rack stehen Modul und Name des Reglers oder der Buchse.
/// </summary>
public sealed record FilmFocus(object? Context, string Control = "", double Horizontal = 0.5, double Vertical = 0.5, int RackModule = 0, string RackName = "");

/// <summary>Ziehen einer Quelle auf ein Ziel mit dem Anteil des Wegs (0 … 1).</summary>
public sealed record FilmDrag(IModulationDragSource Source, IModulationDropTarget Target, double Share);

/// <summary>Dritter Film: AF Schwarm.</summary>
public sealed class SwarmFilmScenes(MainViewModel main, IFilmAudio audio)
{
    private static readonly int[] s_dMinor = [57, 62, 65];
    private static readonly int[] s_bFlat = [58, 62, 65];
    private static readonly int[] s_f = [57, 60, 65];
    private static readonly int[] s_c = [55, 60, 64];
    private static readonly int[] s_gMinor = [55, 58, 62];
    private static readonly int[] s_a = [57, 61, 64];
    private static readonly int[] s_d = [57, 62, 66];

    /// <summary>Die Werksklänge der Galerie, je acht Schläge.</summary>
    public static IReadOnlyList<string> Gallery { get; } =
        ["swarm.triumph", "swarm.cathedral", "swarm.engine-room", "swarm.northern-lights", "swarm.colossus", "swarm.crystal-arp", "swarm.angels", "swarm.trance-gate"];

    /// <summary>Bereitet eine Szene vor.</summary>
    public FilmScript Create(string name)
    {
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        FilmPointer.Grab = null;
        return name switch
        {
            "s_open" => open(),
            "s_idea" => idea(),
            "s_controls" => controls(),
            "s_grab" => grab(),
            "s_worlds" => worlds(),
            "s_song" => song(),
            "s_intro" => presentation(),
            _ => outro(),
        };
    }

    // ===== 1 Aus einem Ton ins Chaos und auf den Akkord =====

    private FilmScript open()
    {
        TrackDefinition swarm = track("Swarm", "swarm.sunrise", "track-amber", -4.0);
        swarm.InstrumentMacros["size"] = 40;
        swarm.InstrumentMacros["light"] = 14;
        swarm.InstrumentMacros["impact"] = 100;
        swarm.InstrumentMacros["attack"] = 1_500;
        swarm.InstrumentMacros["release"] = 5_000;
        swarm.InstrumentMacros["air"] = 70;
        MidiClipDefinition clip = clipOf("Swarm", 0, 48);
        chord(clip, 0, 14, [62], 0.8);
        chord(clip, 14, 10, [57, 62, 65, 69], 1.0);
        chord(clip, 24, 6, [58, 62, 65, 70], 0.95);
        chord(clip, 30, 6, [57, 60, 65, 69], 0.95);
        chord(clip, 36, 8, [55, 60, 64, 67], 1.0);
        swarm.Clips.Add(clip);
        TrackDefinition hits = drums("Hits", -7.0);
        MidiClipDefinition hitClip = clipOf("Hits", 0, 48);
        hit(hitClip, 12, 37, 0.8);
        foreach (double beat in new[] { 16.0, 26.0, 32.0, 38.0 })
        {
            hit(hitClip, beat, 36, beat == 16.0 ? 1.0 : 0.75);
            hit(hitClip, beat, 84, 1.0);
        }

        hits.Clips.Add(hitClip);
        FilmScript script = start("Arrival", 90.0, 48.0, 10.0, [swarm, hits]);
        openEditor(script, 0.0, "Swarm");
        script.Ramp(3.0, 12.5, part => set("Swarm", "tension", Math.Pow(part, 0.8)));
        script.Ramp(12.8, 15.6, part => set("Swarm", "tension", 1.0 - ease(part)));
        script.Ramp(2.0, 13.5, part => set("Swarm", "light", mixOf(0.14, 0.72, part * part)));
        script.Ramp(0.0, 13.0, part => set("Swarm", "volume", mixOf(0.45, 0.7, part)));
        script.Ramp(14.0, 15.5, part => set("Swarm", "volume", mixOf(0.7, 1.0, part)));
        script.Ramp(4.0, 13.0, part => set("Swarm", "size", mixOf(0.4, 1.0, part)));
        return script;
    }

    // ===== 2 Der Akkord ist ein Ziel; eine Taste bündelt alles =====

    private FilmScript idea()
    {
        TrackDefinition swarm = track("Swarm", "swarm.sunrise", "track-amber", -4.0);
        swarm.InstrumentMacros["impact"] = 60;
        MidiClipDefinition clip = clipOf("Chords", 0, 36);
        int[][] chords = [s_dMinor, s_bFlat, s_f, s_c, s_dMinor, s_bFlat, s_gMinor, s_a, s_dMinor];
        for (int bar = 0; bar < chords.Length; bar++)
        {
            chord(clip, bar * 4.0, 4.0, chords[bar], 0.85);
        }

        MidiClipDefinition melody = clipOf("Melody", 36, 36);
        play(melody, 0, [(0, 1, 69), (1, 1, 74), (2, 1.5, 77), (3.5, 0.5, 76), (4, 1, 74), (5, 1, 70), (8, 1, 72), (9, 1, 77), (10, 1.5, 81), (11.5, 0.5, 79), (12, 1, 79), (13, 1, 76),
            (16, 1, 69), (17, 1, 74), (18, 1.5, 77), (19.5, 0.5, 79), (20, 1, 81), (21, 1, 77), (24, 1, 79), (25, 1, 77), (26, 1, 76), (27, 1, 73)], 0.9);
        chord(melody, 6, 2, s_bFlat, 0.85);
        chord(melody, 14, 2, s_c, 0.85);
        chord(melody, 22, 2, s_bFlat, 0.85);
        chord(melody, 28, 8, [57, 62, 65, 74], 0.95);
        swarm.Clips.Add(clip);
        swarm.Clips.Add(melody);
        FilmScript script = start("First Flight", 96.0, 72.0, 10.0, [swarm]);
        openEditor(script, 0.0, "Swarm");
        script.At(35.5, "Flugzeit kurz", () => editor("Swarm").FlightOptions[1].SelectCommand.Execute(null));
        return script;
    }

    // ===== 3 Die sechs Hauptregler, einer nach dem anderen =====

    private FilmScript controls()
    {
        TrackDefinition swarm = track("Swarm", "swarm.colossus", "track-amber", -4.0);
        foreach ((string identifier, double value) in new[] { ("tension", 0.0), ("size", 5.0), ("light", 18.0), ("pulse", 0.0), ("drive", 0.0), ("flight", 0.5), ("reverb", 45.0), ("volume", 64.0) })
        {
            swarm.InstrumentMacros[identifier] = value;
        }

        MidiClipDefinition clip = clipOf("Swarm", 0, 128);
        int[][] chords = [s_dMinor, s_bFlat, s_f, s_c];
        for (int bar = 0; bar < 30; bar++)
        {
            chord(clip, bar * 4.0, 4.0, bar is >= 27 and < 29 ? s_a : bar == 29 ? s_d : chords[bar % 4], 0.9);
        }

        clip.Notes.RemoveAll(note => note.StartBeat >= 116.0);
        chord(clip, 116, 9, [57, 62, 66, 69], 1.0);
        swarm.Clips.Add(clip);
        TrackDefinition percussion = drums("Drums", -11.0);
        MidiClipDefinition beat = clipOf("Drums", 0, 128);
        toms(beat, 56, 72, false);
        toms(beat, 72, 104, true);
        hit(beat, 56, 74, 0.7);
        hit(beat, 72, 74, 0.9);
        hit(beat, 88, 74, 0.9);
        for (int step = 0; step < 32; step++)
        {
            hit(beat, 108 + (step * 0.25), step % 2 == 0 ? 85 : 77, 0.3 + (step * 0.02));
        }

        hit(beat, 112, 37, 0.9);
        hit(beat, 116, 36, 1.0);
        hit(beat, 116, 84, 1.0);
        hit(beat, 116, 74, 1.0);
        percussion.Clips.Add(beat);
        FilmScript script = start("Six Controls", 100.0, 126.0, 13.0, [swarm, percussion]);
        openEditor(script, 0.0, "Swarm");
        script.Ramp(10, 21, part => set("Swarm", "size", mixOf(0.05, 1.0, ease(part))));
        script.Ramp(26, 37, part => set("Swarm", "light", mixOf(0.18, 0.92, ease(part))));
        script.Ramp(38, 40, part => set("Swarm", "light", mixOf(0.92, 0.62, ease(part))));
        script.Ramp(42, 49, part => set("Swarm", "voices", voicePosition(64.0 * Math.Pow(3.0 / 64.0, ease(part)))));
        script.Ramp(50.5, 55.5, part => set("Swarm", "voices", voicePosition(3.0 * Math.Pow(64.0 / 3.0, ease(part)))));
        script.Ramp(57, 66, part => set("Swarm", "pulse", ease(part)));
        script.Ramp(73, 84, part => set("Swarm", "drive", ease(part)));
        script.Ramp(88, 91, part => { set("Swarm", "drive", mixOf(1.0, 0.45, part)); set("Swarm", "pulse", mixOf(1.0, 0.35, part)); });
        script.Ramp(92, 113, part => set("Swarm", "tension", part));
        script.Ramp(104, 113, part => set("Swarm", "pulse", 0.35 * (1.0 - part)));
        script.Ramp(114, 115.9, part => set("Swarm", "tension", 1.0 - ease(part)));
        script.Ramp(115, 116, part => set("Swarm", "volume", mixOf(0.64, 0.95, part)));
        return script;
    }

    // ===== 4 Hineingreifen =====

    private FilmScript grab()
    {
        TrackDefinition swarm = track("Swarm", "swarm.great-strings", "track-amber", -3.0);
        swarm.InstrumentMacros["impact"] = 0;
        swarm.InstrumentMacros["light"] = 72;
        MidiClipDefinition clip = clipOf("Swarm", 0, 60);
        int[][] chords = [s_dMinor, s_bFlat, s_gMinor, s_a, s_dMinor, s_bFlat, s_c, s_d];
        for (int index = 0; index < chords.Length; index++)
        {
            chord(clip, index < 7 ? index * 7.0 : 49.0, index < 7 ? 7.0 : 10.0, chords[index], 0.9);
        }

        swarm.Clips.Add(clip);
        FilmScript script = start("Reach In", 90.0, 60.0, 10.0, [swarm]);
        openEditor(script, 0.0, "Swarm");

        // Griffe: hinauf, quer hinüber, in die Tiefe, ein großer Kreis.
        pull(script, 8.0, 13.0, part => (mixOf(64, 88, ease(part)), mixOf(0.0, -0.7, ease(part))));
        pull(script, 15.5, 21.0, part => (74 + (6 * Math.Sin(part * Math.PI)), mixOf(-0.85, 0.85, ease(part))));
        pull(script, 23.5, 29.0, part => (mixOf(80, 34, ease(part)), mixOf(0.5, 0.0, part)));
        pull(script, 32.0, 46.5, part => (64 + (22 * Math.Sin(part * 4 * Math.PI)), 0.8 * Math.Cos(part * 4 * Math.PI)));
        return script;
    }

    // ===== 5 Galerie der Klänge =====

    private FilmScript worlds()
    {
        List<TrackDefinition> tracks = [];
        (int[] First, int[] Second)[] pairs = [(s_dMinor, s_bFlat), (s_f, s_c), (s_dMinor, s_dMinor), (s_bFlat, s_f), (s_gMinor, s_a), (s_dMinor, s_c), (s_bFlat, s_c), (s_dMinor, [57, 62, 65, 69])];
        FilmScript? script = null;
        for (int index = 0; index < Gallery.Count; index++)
        {
            double begin = 8.0 + (index * 12.0);
            TrackDefinition entry = track("World " + (index + 1), Gallery[index], index % 2 == 0 ? "track-amber" : "track-blue", -4.0);
            entry.InstrumentMacros["release"] = 900;
            MidiClipDefinition clip = clipOf(entry.Name, begin, 12);
            chord(clip, 0, 4, pairs[index].First, 0.9);
            chord(clip, 4, 4, pairs[index].Second, 0.9);
            chord(clip, 8, 4, index % 2 == 0 ? s_c : s_dMinor, 0.95);
            if (index == 0)
            {
                // Unter der Titelkarte beginnt der erste Klang schon.
                clip = clipOf(entry.Name, 0, 20);
                chord(clip, 0, 4, s_dMinor, 0.7);
                chord(clip, 4, 4, s_gMinor, 0.75);
                chord(clip, 8, 4, s_dMinor, 0.95);
                chord(clip, 12, 4, s_bFlat, 0.95);
                chord(clip, 16, 4, s_c, 0.95);
            }

            entry.Clips.Add(clip);
            tracks.Add(entry);
        }

        script = start("Eight Skies", 108.0, 106.0, 10.0, tracks);
        for (int index = 0; index < Gallery.Count; index++)
        {
            int current = index;
            string name = "World " + (index + 1);
            script.At(index == 0 ? 0.0 : 8.0 + (index * 12.0), name, () =>
            {
                main.SelectTrack(main.Tracks[current]);
                main.OpenInstrumentEditor(main.Tracks[current]);
                script.Target = "editor:" + name;
                script.StageTrack = name;
            });
        }

        return script;
    }

    // ===== 6 Ein ganzes Stück =====

    private FilmScript song()
    {
        const double Tempo = 100.0;
        TrackDefinition aurora = track("Aurora", "swarm.northern-lights", "track-blue", -8.0);
        TrackDefinition brass = track("Titans", "swarm.triumph", "track-amber", -2.0);
        TrackDefinition strings = track("Engine", "swarm.spiccato", "track-red", -7.0);
        TrackDefinition choir = track("Choir", "swarm.angels", "track-violet", -6.0);
        TrackDefinition lead = track("Anthem", "swarm.anthem-lead", "track-orange", -4.5);
        brass.InstrumentMacros["flight"] = 0.25;
        brass.InstrumentMacros["drive"] = 45;
        choir.InstrumentMacros["flight"] = 0.5;
        lead.InstrumentMacros["low"] = 25;
        int[][] progression =
        [
            s_dMinor, s_bFlat, s_f, s_c, s_dMinor, s_bFlat, s_gMinor, s_a, s_dMinor, s_f, s_gMinor, s_a,
            s_dMinor, s_bFlat, s_f, s_c, s_dMinor, s_bFlat, s_gMinor, s_a,
        ];
        chords(aurora, 0, 12);
        chords(strings, 4, 20);
        chords(choir, 8, 20);
        chords(brass, 12, 20);
        foreach (TrackDefinition voice in new[] { choir, brass })
        {
            MidiClipDefinition last = clipOf(voice.Name, 80, 20);
            chord(last, 0, 13, [57, 62, 66, 69], 1.0);
            voice.Clips.Add(last);
        }

        MidiClipDefinition quiet = clipOf("Anthem", 0, 48);
        play(quiet, 0, [(0, 2, 69), (2, 2, 74), (4, 3, 77), (7, 1, 76), (8, 2, 72), (10, 2, 69), (12, 3, 67), (15, 1, 72), (16, 2, 69), (18, 2, 74), (20, 3, 77), (23, 1, 81), (24, 2, 82), (26, 2, 79), (28, 4, 76)], 0.6);
        lead.Clips.Add(quiet);
        MidiClipDefinition anthem = clipOf("Anthem", 48, 48);
        play(anthem, 0, [(0, 1.5, 74), (1.5, 0.5, 76), (2, 2, 77), (4, 1.5, 77), (5.5, 0.5, 76), (6, 2, 74), (8, 1.5, 77), (9.5, 0.5, 79), (10, 2, 81), (12, 2, 79), (14, 2, 76),
            (16, 1.5, 77), (17.5, 0.5, 79), (18, 2, 81), (20, 1.5, 82), (21.5, 0.5, 81), (22, 2, 77), (24, 1, 79), (25, 1, 82), (26, 2, 86), (28, 2, 85), (30, 1, 81), (31, 1, 76), (32, 13, 74)], 0.95);
        lead.Clips.Add(anthem);
        TrackDefinition bass = new() { Name = "Sub", InstrumentKind = InstrumentKind.Wavetable, PresetIdentifier = "wave.sub-foundation", ColorToken = "track-green", VolumeDecibels = -21.0 };
        MidiClipDefinition low = clipOf("Sub", 16, 80);
        for (int bar = 4; bar < 20; bar++)
        {
            int root = progression[bar] == s_dMinor ? 38 : progression[bar] == s_bFlat ? 34 : progression[bar] == s_f ? 41 : progression[bar] == s_c ? 36 : progression[bar] == s_gMinor ? 31 : 33;
            low.Notes.Add(new NoteDefinition { StartBeat = (bar - 4) * 4.0, LengthBeats = 3.9, NoteNumber = root, Velocity = 0.9 });
        }

        low.Notes.Add(new NoteDefinition { StartBeat = 64, LengthBeats = 12, NoteNumber = 38, Velocity = 1.0 });
        bass.Clips.Add(low);
        TrackDefinition percussion = drums("Drums", -8.5);
        MidiClipDefinition quietDrums = clipOf("Drums", 16, 32);
        toms(quietDrums, 0, 16, false);
        toms(quietDrums, 16, 28, true);
        for (int step = 0; step < 16; step++)
        {
            hit(quietDrums, 28 + (step * 0.25), step % 2 == 0 ? 85 : 93, 0.45 + (step * 0.035));
        }

        hit(quietDrums, 0, 74, 0.7);
        hit(quietDrums, 28, 37, 0.9);
        MidiClipDefinition fullDrums = clipOf("Drums", 48, 48);
        toms(fullDrums, 0, 32, true);
        for (int beat = 0; beat < 32; beat++)
        {
            if (beat % 4 == 2)
            {
                hit(fullDrums, beat, 72, 1.0);
            }

            if (beat % 8 == 0)
            {
                hit(fullDrums, beat, 74, 0.95);
                hit(fullDrums, beat, 36, 0.7);
            }
        }

        hit(fullDrums, 32, 36, 1.0);
        hit(fullDrums, 32, 84, 1.0);
        hit(fullDrums, 32, 74, 1.0);
        percussion.Clips.Add(quietDrums);
        percussion.Clips.Add(fullDrums);
        automate(choir, "tension", (32, 0), (40, 0), (47, 85), (47.9, 0));
        automate(strings, "light", (16, 35), (46, 90), (48, 70));
        automate(aurora, "size", (0, 60), (16, 100));
        FilmScript script = start("Arrival", Tempo, 96.0, 9.0, [brass, choir, strings, aurora, lead, bass, percussion]);
        script.At(0.0, "Übersicht", () =>
        {
            main.Arrangement.SelectClip(null);
            main.Arrangement.ZoomToFitCommand.Execute(null);
            main.DetachMixer();
        });
        openEditorHidden(script, 0.0);
        script.At(0.4, "Einpassen", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        script.At(0.1, "Bühne Aurora", () => script.StageTrack = "Aurora");
        script.At(24.0, "Bühne Engine", () => script.StageTrack = "Engine");
        script.At(36.0, "Bühne Choir", () => script.StageTrack = "Choir");
        script.At(48.0, "Bühne Titans", () => script.StageTrack = "Titans");
        script.At(64.0, "Bühne Anthem", () => script.StageTrack = "Anthem");
        script.At(80.0, "Bühne Titans", () => script.StageTrack = "Titans");
        return script;

        void chords(TrackDefinition owner, int fromBar, int toBar)
        {
            MidiClipDefinition clip = clipOf(owner.Name, fromBar * 4.0, (toBar - fromBar) * 4.0);
            for (int bar = fromBar; bar < toBar; bar++)
            {
                chord(clip, (bar - fromBar) * 4.0, 4.0, progression[bar], bar >= 12 ? 1.0 : 0.8);
            }

            owner.Clips.Add(clip);
        }
    }

    // ===== Kapitel im Vorstellungsfilm: der Beispielsong „Zugvögel“ von Anfang bis Ende =====

    private FilmScript presentation()
    {
        // Der Regler „Stimmen“ dreht sich im Film selbst, statt nur am Ring die Automation zu zeigen (gleicher Verlauf).
        ProjectDocument project = Examples.ExampleProjects.Create(Examples.ExampleProjectKind.Migration, key => key.StartsWith("Example_Track_", StringComparison.Ordinal) ? key["Example_Track_".Length..] : "Birds of Passage – film score");
        AutomationLaneDefinition voices = project.Tracks[1].AutomationLanes.First(lane => lane.TargetKey == RoutingKeys.InstrumentMacro("voices"));
        project.Tracks[1].AutomationLanes.Remove(voices);
        project.Tracks[1].InstrumentMacros["voices"] = 3.0;
        main.LoadProject(project, null);
        string flock = main.Tracks[1].Name;
        string choir = main.Tracks[3].Name;
        string brass = main.Tracks[4].Name;
        string lead = main.Tracks[5].Name;
        FilmScript script = new() { BeatsPerMinute = 104.0, LengthBeats = 184.0 };
        script.At(0.0, "Start", () => { });
        audio.Engine!.SeekToBeat(0.0);
        audio.Engine!.Play();
        openEditor(script, 0.0, flock);
        openEditor(script, 47.9, choir);
        foreach ((AutomationPoint first, AutomationPoint second) in voices.Points.Zip(voices.Points.Skip(1)))
        {
            if (first.Value != second.Value)
            {
                script.Ramp(first.Beat, second.Beat, part => set(flock, "voices", voicePosition(mixOf(first.Value, second.Value, part))));
            }
        }

        script.At(64.0, "Bühne Blech", () => script.StageTrack = brass);
        script.At(79.0, "Hauptfenster", () =>
        {
            script.Target = "main";
            main.Arrangement.SelectClip(null);
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        script.At(79.5, "Einpassen", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        openEditor(script, 95.9, flock);
        script.Ramp(113.0, 126.0, part =>
        {
            if (part >= 1.0)
            {
                return;
            }

            double pitch = 66 + (12 * Math.Sin(part * 4 * Math.PI));
            double pan = 0.75 * Math.Sin(part * 2 * Math.PI);
            FilmPointer.Grab = (pitch, pan);
            editor(flock).GrabStage(pitch, pan);
        });
        script.At(126.0, "Loslassen", () =>
        {
            FilmPointer.Grab = null;
            editor(flock).ReleaseStage();
        });
        script.At(128.0, "Bühne Melodie", () => script.StageTrack = lead);
        openEditor(script, 143.5, brass);
        openEditor(script, 159.9, flock);
        return script;
    }

    // ===== 7 Schluss =====

    private FilmScript outro()
    {
        TrackDefinition swarm = track("Swarm", "swarm.golden-hour", "track-amber", -4.0);
        swarm.InstrumentMacros["attack"] = 200;
        MidiClipDefinition clip = clipOf("Swarm", 0, 44);
        int[][] chords = [s_dMinor, s_bFlat, s_f, s_c, s_dMinor, s_bFlat, s_gMinor, s_a];
        for (int bar = 0; bar < chords.Length; bar++)
        {
            chord(clip, bar * 4.0, 4.0, chords[bar], 0.85);
        }

        chord(clip, 32, 10, [57, 62, 66, 69], 0.95);
        swarm.Clips.Add(clip);
        TrackDefinition lead = track("Lead", "swarm.glass-piano", "track-blue", -9.0);
        MidiClipDefinition line = clipOf("Lead", 0, 44);
        play(line, 0, [(2, 1, 69), (3, 1, 74), (4, 3, 77), (7, 1, 76), (8, 2, 72), (10, 2, 77), (12, 4, 76), (16, 2, 74), (18, 2, 77), (20, 3, 82), (23, 1, 81), (24, 2, 79), (26, 2, 74), (28, 3, 73), (32, 8, 74)], 0.7);
        lead.Clips.Add(line);
        FilmScript script = start("Afterglow", 96.0, 44.0, 10.0, [swarm, lead]);
        openEditor(script, 0.0, "Swarm");
        return script;
    }

    // ===== Bausteine =====

    private FilmScript start(string title, double tempo, double lengthBeats, double gain, IEnumerable<TrackDefinition> tracks)
    {
        ProjectDocument project = new() { Name = title, TempoBeatsPerMinute = tempo, KeyRootPitchClass = 2, KeyIsMinor = true };
        project.Tracks.AddRange(tracks);
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Clear();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = gain } });
        if (project.Tracks.Count < 7 || title == "Eight Skies")
        {
            project.Tracks[0].Clips.Add(clipOf(string.Empty, lengthBeats + 8.0, 1.0));
        }

        main.LoadProject(project, null);
        FilmScript script = new() { BeatsPerMinute = tempo, LengthBeats = lengthBeats };
        script.At(0.0, "Start", () => { });
        audio.Engine!.SeekToBeat(0.0);
        audio.Engine!.Play();
        return script;
    }

    private void openEditor(FilmScript script, double beat, string trackName) => script.At(beat, "Fenster " + trackName, () =>
    {
        TrackViewModel owner = trackNamed(trackName);
        main.SelectTrack(owner);
        main.OpenInstrumentEditor(owner);
        script.Target = "editor:" + trackName;
        script.StageTrack = trackName;
    });

    // Editor offen, gefilmt wird das Hauptfenster.
    private void openEditorHidden(FilmScript script, double beat) => script.At(beat, "Spur wählen", () => main.SelectTrack(main.Tracks[0]));

    private void pull(FilmScript script, double from, double to, Func<double, (double Pitch, double Pan)> path)
    {
        script.Ramp(from, to, part =>
        {
            if (part >= 1.0)
            {
                return;
            }

            (double pitch, double pan) = path(part);
            FilmPointer.Grab = (pitch, pan);
            editor("Swarm").GrabStage(pitch, pan);
        });
        script.At(to, "Loslassen", () =>
        {
            FilmPointer.Grab = null;
            editor("Swarm").ReleaseStage();
        });
    }

    private static double voicePosition(double voices) => (Math.Round(voices) - 3.0) / 61.0;

    private void set(string trackName, string identifier, double position)
    {
        InstrumentMacroViewModel knob = main.InstrumentEditors.First(window => window.Track.Name == trackName).Card.Macros.First(macro => macro.Identifier == identifier);
        knob.KnobPosition = Math.Clamp(position, 0.0, 1.0);
    }

    private SwarmEditorViewModel editor(string trackName) => main.InstrumentEditors.First(window => window.Track.Name == trackName).SwarmEditor!;

    private TrackViewModel trackNamed(string name) => main.Tracks.First(candidate => candidate.Name == name);

    private static TrackDefinition track(string name, string preset, string color, double volume)
        => new() { Name = name, InstrumentKind = InstrumentKind.Swarm, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = volume };

    private static TrackDefinition drums(string name, double volume)
        => new() { Name = name, InstrumentKind = InstrumentKind.Pads, PresetIdentifier = "pads.fx-cinematic", ColorToken = "track-red", VolumeDecibels = volume, SendLevels = [0.22, 0.0] };

    private static MidiClipDefinition clipOf(string name, double start, double length) => new() { Name = name, StartBeat = start, LengthBeats = length };

    private static void chord(MidiClipDefinition clip, double start, double length, int[] notes, double velocity)
    {
        foreach (int note in notes)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = length, NoteNumber = note, Velocity = velocity });
        }
    }

    private static void play(MidiClipDefinition clip, double offset, (double Start, double Length, int Note)[] notes, double velocity)
    {
        foreach ((double start, double length, int note) in notes)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = offset + start, LengthBeats = length, NoteNumber = note, Velocity = velocity });
        }
    }

    private static void hit(MidiClipDefinition clip, double beat, int note, double velocity)
        => clip.Notes.Add(new NoteDefinition { StartBeat = beat, LengthBeats = 0.25, NoteNumber = note, Velocity = Math.Min(1.0, velocity) });

    // Große Trommeln: tiefe Toms und Bassdrum, voll mit Sechzehnteln dazwischen.
    private static void toms(MidiClipDefinition clip, double from, double to, bool isFull)
    {
        const string Deep = "X.....x.X.......X.....x.X...x.x.";
        const string Mid = "....x.....x.x.......x.....x.x.xx";
        const string Fast = "o.oxo.oxo.oxo.oxo.oxo.oxo.oxo.ox";
        for (double beat = from; beat < to - 1e-6; beat += 0.25)
        {
            int step = (int)Math.Round((beat - from) * 4.0) % 32;
            if (Deep[step] != '.')
            {
                if (Deep[step] == 'X' && step % 16 == 0)
                {
                    hit(clip, beat, 84, isFull ? 0.8 : 0.5);
                }

                hit(clip, beat, 85, (Deep[step] == 'X' ? 1.0 : 0.7) * (isFull ? 1.0 : 0.65));
            }

            if (Mid[step] != '.')
            {
                hit(clip, beat, 77, isFull ? 0.95 : 0.5);
            }

            if (isFull && Fast[step] != '.')
            {
                hit(clip, beat, 69, Fast[step] == 'x' ? 0.7 : 0.45);
            }
        }
    }

    private static void automate(TrackDefinition owner, string macro, params (double Beat, double Value)[] points)
    {
        AutomationLaneDefinition lane = new() { TargetKey = RoutingKeys.InstrumentMacro(macro) };
        foreach ((double beat, double value) in points)
        {
            lane.Points.Add(new AutomationPoint { Beat = beat, Value = value });
        }

        owner.AutomationLanes.Add(lane);
    }

    private static double ease(double part) => part * part * (3.0 - (2.0 * part));

    private static double mixOf(double from, double to, double part) => from + ((to - from) * part);
}
