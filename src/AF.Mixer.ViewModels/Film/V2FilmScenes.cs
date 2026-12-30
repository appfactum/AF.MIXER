using System.Net.Http;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Drums;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Voices;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Englischer Film zu Version 2.0: alles, was seit dem ersten Vorstellungsfilm neu ist.</summary>
public sealed class V2FilmScenes(MainViewModel main, IFilmAudio audio, Action<MasterAssistantViewModel> showAssistant)
{
    private readonly PresentationTour _tour = new(main, audio);

    /// <summary>Bereitet eine Szene vor („n_materia“ …).</summary>
    public FilmScript Create(string name)
    {
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        FilmPointer.Grab = null;
        FilmPointer.Focus = null;
        FilmPointer.Drag = null;
        FilmPointer.Menu = null;
        FilmPointer.EditorCard = null;
        FilmPointer.PointerMenu = null;
        FilmPointer.Card = null;
        FilmPointer.IsPressed = false;
        FilmPointer.Zoom = 1.0;
        _tour.LengthSeconds = 61.0;
        switch (name)
        {
            case "n_materia": materia(); break;
            case "n_vector": vector(); break;
            case "n_nebula": nebula(); break;
            case "n_prisma": prisma(); break;
            case "n_rondo": rondo(); break;
            case "n_vocoder": vocoder(); break;
            case "n_piano": noteCard(); break;
            case "n_drum": hitCard(); break;
            case "n_lanes": lanes(); break;
            case "n_audio": audioCard(); break;
            case "n_arr": arrangement(); break;
            case "n_riffs": riffs(); break;
            case "n_bank": soundBank(); break;
            case "n_master": master(); break;
            case "n_viz": visualizer(); break;
            case "n_video": video(); break;
            case "n_update": update(); break;
            default: throw new InvalidOperationException(name);
        }

        return _tour.Play();
    }

    // ===== Neue Synthesizer =====

    private void materia()
    {
        _tour.Open(ExampleProjectKind.Matter, 80.0);
        TrackViewModel pluck = _tour.Track(0);
        TrackViewModel cello = _tour.Track(1);
        TrackViewModel alien = _tour.Track(8);
        TrackViewModel bells = _tour.Track(9);
        _tour.Instrument(0.0, 20.0, pluck, 4.5, -3.5);
        _tour.Drag(8.6, 18.2, () => material(), () => _tour.Editor(pluck).MateriaEditor!.MaterialA.Material, value =>
        {
            _tour.Editor(pluck).MateriaEditor!.MaterialA.Material = value;
            FilmPointer.Focus = material();
        }, 1.0, 1.0, 0.1, 0.75);
        _tour.Instrument(20.0, 31.0, cello, 5.0, -4.0);
        _tour.Module(22.4, cello, "friction");
        _tour.Turn(24.2, 29.8, cello, "friction", "Materia_Pressure", 0.95, 0.15, -1.0);
        _tour.Instrument(31.0, 42.0, alien, 5.0, -4.0);
        _tour.Module(33.0, alien, "link");
        _tour.Turn(34.8, 41.0, alien, "link", "Materia_Amount", 1.0, 0.05, -1.0);
        _tour.Instrument(42.0, 51.0, bells, 4.0, -3.0);
        _tour.Instrument(51.0, 61.0, pluck, 3.0, -3.0);
        _tour.Do(51.05, "Klänge", () => _tour.Editor(pluck).MateriaEditor!.IsPresetsPage = true);

        FilmFocus material() => new(_tour.Editor(pluck).MateriaEditor!.MaterialA, "MateriaMaterialTrack", _tour.Editor(pluck).MateriaEditor!.MaterialA.Material);
    }

    private void vector()
    {
        _tour.Open(ExampleProjectKind.Atlas, 80.0);
        TrackViewModel pad = _tour.Track(0);
        TrackViewModel vowels = _tour.Track(6);
        TrackViewModel lead = _tour.Track(7);
        _tour.Instrument(0.0, 19.6, lead, 4.0, -3.0);
        _tour.Module(8.4, lead, "orbit");
        _tour.Turn(10.2, 18.4, lead, "orbit", "Vector_OrbitSize", 0.65, 0.3, 0.6);
        _tour.Instrument(19.6, 35.0, vowels, 5.0, -4.0);
        segment(23.4, () => _tour.Text("Vector_VectorBlend_Mix"), () => _tour.Editor(vowels).VectorEditor!.IsMix = true);
        segment(27.4, () => _tour.Text("Vector_VectorBlend_Merge"), () => _tour.Editor(vowels).VectorEditor!.IsMerge = true);
        segment(31.4, () => _tour.Text("Vector_VectorBlend_Modulate"), () => _tour.Editor(vowels).VectorEditor!.IsModulate = true);
        _tour.Instrument(35.0, 51.0, pad, 5.0, -4.0);
        _tour.Module(37.0, pad, "map");
        _tour.Turn(38.8, 49.6, pad, "map", "Vector_CenterX", 0.95, 0.05, 0.7, -1.0);
        _tour.Instrument(51.0, 61.0, lead, 3.0, -3.0);
        _tour.Do(51.05, "Klänge", () => _tour.Editor(lead).VectorEditor!.IsPresetsPage = true);
    }

    private void nebula()
    {
        _tour.Open(ExampleProjectKind.Observatory, 80.0);
        TrackViewModel pad = _tour.Track(0);
        TrackViewModel violin = _tour.Track(7);
        TrackViewModel flute = _tour.Track(8);
        TrackViewModel choir = _tour.Track(9);
        _tour.Instrument(0.0, 13.0, violin, 4.0, -3.5);
        _tour.Module(5.2, violin, "place");
        _tour.Turn(7.0, 12.2, violin, "place", "Nebula_Spray", 0.6, -1.0);
        _tour.Instrument(13.0, 23.4, pad, 5.0, -4.0);
        _tour.Module(14.4, pad, "grains");
        _tour.Turn(16.2, 22.6, pad, "grains", "Nebula_Size", 0.25, 0.95, -1.0);
        _tour.Instrument(23.4, 46.8, flute, 5.0, -4.0);
        segment(27.4, () => _tour.Text("Nebula_NebulaOrder_Timbre"), () => _tour.Editor(flute).NebulaEditor!.IsTimbreOrder = true);
        _tour.Turn(33.4, 44.6, flute, "place", "Nebula_Position", 0.95, 0.1, 0.6, -1.0);
        _tour.Instrument(46.8, 53.0, choir, 4.0, -3.0);
        _tour.Instrument(53.0, 61.0, pad, 3.0, -3.0);
        _tour.Do(53.05, "Klänge", () => _tour.Editor(pad).NebulaEditor!.IsPresetsPage = true);
    }

    private void prisma()
    {
        _tour.Open(ExampleProjectKind.SpectralColours, 64.0);
        TrackViewModel lead = _tour.Track(6);
        TrackViewModel cello = _tour.Track(8);
        TrackViewModel bells = _tour.Track(10);
        TrackViewModel pad = _tour.Track(0);
        double breakdown = _tour.SecondsAt(96.0);
        double chorus = _tour.SecondsAt(128.0);
        _tour.Instrument(0.0, breakdown, lead, 3.0, -3.0);
        _tour.Turn(9.0, breakdown - 1.2, lead, "morph", "Prisma_Morph", 0.05, 0.95, -1.0);
        _tour.Instrument(breakdown, chorus, cello, 4.0, -4.0);
        _tour.Module(breakdown + 2.6, cello, "morph");
        _tour.Turn(breakdown + 4.4, chorus - 1.0, cello, "morph", "Prisma_Morph", 0.0, 1.0, 0.0, 1.0);
        _tour.Instrument(chorus, 51.0, bells, 6.0, -5.0);
        _tour.Module(chorus + 1.8, bells, "refraction");
        _tour.Turn(chorus + 3.6, 49.8, bells, "refraction", "Prisma_Magnet", 0.0, 0.0, 1.0);
        _tour.Instrument(51.0, 61.0, pad, 3.0, -3.0);
        _tour.Do(51.05, "Klänge", () => _tour.Editor(pad).PrismaEditor!.IsPresetsPage = true);
    }

    private void segment(double seconds, Func<string> text, Action act) => _tour.Press(seconds, () => new FilmFocus(null, "Named", RackName: text()), act);

    // ===== AF Rondo =====

    private void rondo()
    {
        _tour.Open(ExampleProjectKind.Orbit, 64.0);
        TrackViewModel pluck = _tour.Track(3);
        _tour.Feature(0.0, 52.0, 4.0, -3.0, pluck);
        _tour.Do(0.0, "Rondo", () =>
        {
            main.OpenRondo(pluck.Clips.First(candidate => candidate.IsRondo));
            _tour.Script.Target = "rondo";
        });
        for (int press = 0; press < 3; press++)
        {
            segmentRing(9.0 + (press * 1.1));
        }

        _tour.Press(17.4, () => new FilmFocus(null, "Named", RackName: _tour.Text("Rondo_AddRule")), () => main.Rondo.AddRuleCommand.Execute(null));
        _tour.Do(18.8, "Menü", () => FilmPointer.Focus = new FilmFocus(main.Rondo.Rules[^1], "Named", RackName: main.Rondo.Rules[^1].ActionText));
        _tour.Do(19.8, "Menü auf", () => FilmPointer.Menu = new FilmFocus(main.Rondo.Rules[^1], RackName: main.Rondo.Rules[^1].ActionText));
        _tour.Do(20.8, "Eintrag", () => FilmPointer.Focus = new FilmFocus(null, "MenuItem", RackName: main.Rondo.Rules[^1].ActionMenu[2].Title));
        _tour.Do(22.4, "Wahl", () =>
        {
            main.Rondo.Rules[^1].ActionMenu[2].Command?.Execute(null);
            FilmPointer.Menu = null;
            FilmPointer.Focus = null;
        });
        _tour.Press(26.6, () => new FilmFocus(null, "Named", RackName: _tour.Text("Rondo_NewVariations")), () => main.Rondo.NewVariationsCommand.Execute(null));
        _tour.Press(29.6, () => new FilmFocus(main.Rondo.Variations[1]), () => main.Rondo.Variations[1].ChooseCommand.Execute(null));
        _tour.Press(33.2, () => new FilmFocus(main.Rondo.Variations[4]), () => main.Rondo.Variations[4].ChooseCommand.Execute(null));
        _tour.Drag(37.6, 43.0, () => new FilmFocus(main.Rondo.Macros[0]), () => main.Rondo.Macros[0].Value, value => main.Rondo.Macros[0].Value = value, 0.0, 1.0, 0.35, 0.8);
        _tour.Do(44.6, "Abrollen", () =>
        {
            FilmPointer.Focus = null;
            main.Rondo.IsUnrolled = true;
        });
        _tour.Main(53.0, () => main.Arrangement.ZoomToFitCommand.Execute(null));

        void segmentRing(double seconds) => _tour.Press(seconds, () => new FilmFocus(main.Rondo.Rings[1], "Named", RackName: _tour.Text("Rondo_FewerSteps")), () => main.Rondo.Rings[1].FewerStepsCommand.Execute(null));
    }

    // ===== Vocoder =====

    private void vocoder()
    {
        _tour.Open(ExampleProjectKind.Circuit, 32.0);
        TrackViewModel robot = _tour.Track(3);
        TrackViewModel choir = _tour.Track(5);
        TrackViewModel pad = _tour.Track(10);
        TrackViewModel vowels = _tour.Track(7);
        double chorus = _tour.SecondsAt(64.0);
        double bridge = _tour.SecondsAt(96.0);
        double breakdown = _tour.SecondsAt(128.0);
        _tour.Instrument(0.0, chorus, robot, 3.0, -3.5);
        _tour.Do(0.05, "Vocoder", () => _tour.Editor(robot).SelectedModuleId = "vocoder");
        _tour.Turn(7.2, 9.6, robot, "vocoder", "Vocoder_Formant", 0.15, -1.0);
        _tour.Turn(11.6, 14.4, robot, "vocoder", "Vocoder_Formant", 0.9, -1.0);
        _tour.Instrument(chorus, bridge, choir, 3.0, -3.0);
        _tour.Do(chorus + 0.05, "Vocoder", () => _tour.Editor(choir).SelectedModuleId = "vocoder");
        _tour.Do(chorus + 5.4, "Zeiger", () => FilmPointer.Focus = new FilmFocus(voice(choir), "Named", RackName: "Voice"));
        _tour.Do(chorus + 6.6, "Stimmen", () => FilmPointer.Menu = new FilmFocus(voice(choir)));
        for (int index = 1; index < 6; index++)
        {
            int entry = index;
            _tour.Do(chorus + 7.0 + (index * 0.9), "Eintrag", () => FilmPointer.Focus = new FilmFocus(null, "MenuItem", RackName: voice(choir).SourceMenu.Where(item => item.Title.Length > 0).ElementAt(entry).Title));
        }

        _tour.Do(chorus + 13.4, "Menü zu", () =>
        {
            FilmPointer.Menu = null;
            FilmPointer.Focus = null;
        });
        _tour.Do(bridge, "Effekt", () =>
        {
            FilmPointer.Focus = null;
            main.ShowTrackDevicesCommand.Execute(pad);
            main.Arrangement.ZoomToFitCommand.Execute(null);
            main.DockHeight = 600.0;
            _tour.Script.Target = "main";
        });
        _tour.Feature(bridge, breakdown, 5.0, -3.0, pad, _tour.Track(0));
        _tour.Instrument(breakdown, 61.0, vowels, 3.0, -3.0);
        _tour.Do(breakdown + 0.05, "Vocoder", () => _tour.Editor(vowels).SelectedModuleId = "vocoder");

        VoiceSourceViewModel voice(TrackViewModel track) => _tour.Editor(track).VoiceSource!;
    }

    // ===== Bedienkarten =====

    private EditorCardViewModel? _card;

    private void noteCard()
    {
        _tour.LengthSeconds = 44.0;
        _tour.Open(ExampleProjectKind.NewWave, 82.0);
        ClipViewModel strings = clipAt(3, 82.0);
        PianoRollViewModel roll = main.PianoRoll;
        PianoNoteViewModel chosen = null!;
        _tour.Feature(0.0, 43.0, 3.0, -2.5, _tour.Track(3));
        _tour.Do(0.0, "Piano-Roll", () =>
        {
            main.OpenClipInEditor(strings);
            main.ActiveView = WorkspaceView.PianoRoll;
            roll.IsChordHelperOpen = false;
            roll.ShowGhostNotes = false;
            roll.ZoomToFitCommand.Execute(null);
        });
        _tour.Do(2.6, "Zeiger", () =>
        {
            double middle = strings.LengthBeats * 0.3;
            chosen = roll.Notes.OrderBy(note => Math.Abs(note.StartBeat - middle)).ThenByDescending(note => note.NoteNumber).First();
            FilmPointer.Focus = new FilmFocus(chosen, "Note");
        });
        click(4.0, () => roll.SelectOnly(chosen));
        click(5.4, () => open(roll.CreateNoteCard(chosen)));
        slide(7.4, 10.4, 0, 0.15, 1.0, 0.85);
        slide(11.6, 14.0, 1, 0.4, 1.0);
        press(15.6, () => _card!.Steppers[0], () => _card!.Steppers[0].IncreaseCommand.Execute(null));
        press(16.6, () => _card!.Steppers[0], () => _card!.Steppers[0].IncreaseCommand.Execute(null));
        press(18.2, () => _card!.Steppers[1], () => _card!.Steppers[1].IncreaseCommand.Execute(null));
        press(19.9, () => _card!.Choices[0].Options[3], () => _card!.Choices[0].Options[3].SelectCommand.Execute(null));
        press(22.6, () => _card!.Entries[0], () => FilmPointer.PointerMenu = _card!.Entries[0].Children);
        _tour.Do(23.6, "Eintrag", () => FilmPointer.Focus = new FilmFocus(null, "MenuItem", RackName: _tour.Text("Card_SplitInThree")));
        click(25.4, () =>
        {
            MenuEntryViewModel split = _card!.Entries[0].Children.First(entry => entry.Title == _tour.Text("Card_SplitInThree"));
            close();
            split.Command!.Execute(null);
        });
        double from = 0.0;
        _tour.Do(27.4, "Gruppe", () =>
        {
            from = strings.LengthBeats * 0.5;
            foreach (PianoNoteViewModel note in roll.Notes)
            {
                note.IsSelected = note.StartBeat >= from - 0.01 && note.StartBeat < from + 8.0;
            }

            chosen = roll.Notes.Where(note => note.IsSelected).OrderBy(note => note.StartBeat).ThenByDescending(note => note.NoteNumber).First();
            FilmPointer.Focus = new FilmFocus(chosen, "Note");
        });
        click(29.0, () => open(roll.CreateNoteCard(chosen)));
        slide(31.0, 34.0, 0, 0.2, 1.0, 0.8);
        press(36.0, () => _card!.Buttons[1], () =>
        {
            CardButtonViewModel copy = _card!.Buttons[1];
            close();
            copy.Command.Execute(null);
        });
        _tour.Do(38.0, "Einfügen", () => roll.PasteNotes(Math.Min(strings.LengthBeats - 8.0, from + 8.0)));
    }

    private void hitCard()
    {
        _tour.LengthSeconds = 38.0;
        _tour.Open(ExampleProjectKind.LoFi, 128.0);
        ClipViewModel drums = clipAt(0, 128.0);
        DrumEditorViewModel editor = main.DrumEditor;
        int row = 0;
        int step = 0;
        _tour.Feature(0.0, 26.0, 4.0, -3.0, _tour.Track(0));
        _tour.Do(0.0, "Drum-Editor", () =>
        {
            main.OpenClipInEditor(drums);
            main.ActiveView = WorkspaceView.PianoRoll;
        });
        _tour.Do(2.6, "Zeiger", () =>
        {
            row = Enumerable.Range(0, editor.Rows.Count).OrderByDescending(index => editor.Rows[index].HitCount).First();
            step = Enumerable.Range(3, 13).First(index => editor.HitAt(row, index) is not null);
            FilmPointer.Focus = hit();
        });
        click(4.0, () => editor.SelectOnly(row, step));
        click(5.2, () => open(editor.CreateHitCard(row, step)));
        slide(7.0, 9.6, 0, 0.2, 1.0);
        slide(10.8, 13.2, 1, 0.5, 1.0);
        slide(14.4, 17.0, 2, 0.95, 0.5);
        press(18.8, () => _card!.Choices[0].Options[3], () => _card!.Choices[0].Options[3].SelectCommand.Execute(null));
        press(21.8, () => _card!.Entries[1], () =>
        {
            MenuEntryViewModel ghost = _card!.Entries[1];
            close();
            ghost.Command!.Execute(null);
        });
        _tour.Point(24.6, () => new FilmFocus(main.PianoRoll.Audition, "Named", RackName: _tour.Text("Editor_PlayClip")));
        click(26.0, () =>
        {
            main.PianoRoll.Audition!.IsLooping = true;
            _tour.Script.Pending = main.PianoRoll.Audition!.ToggleCommand.ExecuteAsync(null);
        });
        _tour.Wide(28.0);

        FilmFocus hit() => new(null, "Hit", RackName: $"{row},{step}");
    }

    // Prüfbilder: Drum-Editor mit eigener Länge je Zeile.
    private void lanes()
    {
        _tour.LengthSeconds = 13.0;
        _tour.Open(ExampleProjectKind.LoFi, 128.0);
        TrackViewModel track = _tour.Track(0);
        DrumEditorViewModel editor = main.DrumEditor;
        _tour.Do(0.0, "Drum-Editor", () =>
        {
            MidiClipDefinition beat = new() { Name = "Beat", LengthBeats = 16.0 };
            foreach ((int note, int[] steps) in ((int, int[])[])[(36, [0, 7, 10, 16, 22, 26]), (38, [4, 12]), (42, [.. Enumerable.Range(0, 32).Select(index => index * 2)]), (37, [3, 10])])
            {
                beat.Notes.AddRange(steps.Select(step => new NoteDefinition { NoteNumber = note, StartBeat = step * 0.25, LengthBeats = 0.25, Velocity = step % 4 == 0 ? 0.9 : 0.65 }));
            }

            beat.StartBeat = 300.0;
            main.OpenClipInEditor(track.AddClip(beat, "Edit_CreateClip"));
            main.ActiveView = WorkspaceView.PianoRoll;
        });
        _tour.Do(1.2, "Längen", () =>
        {
            editor.SetRowLength(rowFor(36), 8.0);
            editor.SetRowLength(rowFor(38), 4.0);
            editor.SetRowLength(rowFor(37), 3.0);
        });
        _tour.Do(3.2, "Nur hier", () =>
        {
            int kick = editor.Rows.IndexOf(rowFor(36));
            editor.ToggleOnlyHere(kick, 58);
            editor.ToggleOnlyHere(kick, 60);
            int snare = editor.Rows.IndexOf(rowFor(38));
            editor.SelectOnly(snare, 12);
            editor.SetSelectionPasses(new DrumPassCondition(DrumPassRule.EveryNth, 2, 1));
            editor.Editor.ZoomToFitCommand.Execute(null);
        });
        _tour.Do(5.2, "Karte", () =>
        {
            editor.Editor.ZoomToFitCommand.Execute(null);
            editor.SetRowStep(rowFor(42), 1.0 / 3.0);
            editor.CreateDistributeCard(rowFor(42))!.Sliders[0].Value = 12;
            editor.SetRowLocked(rowFor(38), true);
            open(editor.CreateRowSwingCard(rowFor(36)));
            _card!.Sliders[0].Value = 60;
        });
        _tour.Do(8.0, "Griff", () =>
        {
            close();
            editor.SetRowLocked(rowFor(36), true);
            editor.Styles[5].SelectCommand.Execute(null);
            editor.SuggestionDensity = DrumDensity.Dense;
            editor.SuggestCommand.Execute(null);
        });

        DrumRowViewModel rowFor(int noteNumber) => editor.Rows.First(row => row.NoteNumber == noteNumber);
    }

    private void audioCard()
    {
        _tour.LengthSeconds = 44.0;
        _tour.Open(ExampleProjectKind.Ballad, 112.0);
        int leadIndex = main.Tracks.ToList().FindLastIndex(track => track.Runtime.Definition.PresetIdentifier == "dx7rom.e-piano-1");

        string takePath = Path.Combine(Path.GetTempPath(), "Lead take.wav");
        _tour.Render(112.0, 144.0, takePath, _tour.Track(leadIndex));
        main.AddAudioTrack();
        TrackViewModel lead = _tour.Track(leadIndex);
        TrackViewModel recording = main.Tracks[^1];
        recording.Runtime.Definition.Name = "Recording";
        ClipViewModel take = main.InsertAudioLoopAt(recording, "Lead take", takePath, 92.0, 32.0, string.Empty, 112.0)!;
        recording.VolumeDecibels = lead.VolumeDecibels + 9.0;
        foreach (ClipViewModel clip in lead.Clips.Where(clip => clip.StartBeat < 144.0 - 1e-6 && clip.EndBeat > 112.0 + 1e-6).ToList())
        {
            lead.DeleteClip(clip);
        }

        Recording.AudioEditorViewModel editor = main.AudioEditor;
        _tour.Do(0.0, "Audio-Editor", () =>
        {
            main.OpenClipInEditor(take);
            main.ActiveView = WorkspaceView.PianoRoll;
        });
        _tour.Do(0.3, "Einpassen", () => editor.ZoomToFitCommand.Execute(null));
        _tour.Point(2.4, () => new FilmFocus(null, "Audio", 8.0, 0.45));
        _tour.Do(3.6, "Greifen", () => FilmPointer.IsPressed = true);
        _tour.Glide(3.7, 6.0, part =>
        {
            double end = InstrumentTour.Mix(8.0, 14.0, InstrumentTour.Ease(part));
            FilmPointer.Focus = new FilmFocus(null, "Audio", end, 0.45);
            editor.SetSelection(8.0, Math.Max(8.1, end));
        });
        _tour.Do(6.1, "Loslassen", () => FilmPointer.IsPressed = false);
        _tour.Point(6.4, () => new FilmFocus(null, "Audio", 11.0, 0.45));
        click(7.6, () => open(editor.CreateRangeCard()));
        slide(9.6, 12.8, 0, 0.1, 0.9, 0.72);
        slide(14.2, 17.4, 1, 0.79, 0.79);
        slide(18.8, 21.4, 2, 0.8);
        slide(22.8, 25.4, 3, 0.8);
        press(28.2, () => _card!.Entries[0], () =>
        {
            MenuEntryViewModel reverse = _card!.Entries[0];
            close();
            reverse.Command!.Execute(null);
        });
        _tour.Wide(30.0);
        _tour.Do(33.0, "Wieder ganz", () => main.OpenClipInEditor(recording.Clips.OrderBy(clip => clip.StartBeat).First()));
        _tour.Do(33.3, "Einpassen", () => editor.ZoomToFitCommand.Execute(null));
        _tour.Point(33.8, () => new FilmFocus(null, "Audio", 4.0, 0.45));
        click(35.4, () => open(editor.CreateRangeCard()));
        _tour.Do(42.0, "Karte zu", close);
    }

    private void open(EditorCardViewModel? card)
    {
        _card = card;
        FilmPointer.EditorCard = card;
    }

    private void close()
    {
        FilmPointer.PointerMenu = null;
        FilmPointer.EditorCard = null;
        _card = null;
        FilmPointer.Focus = null;
    }

    private void click(double seconds, Action act)
    {
        _tour.Do(seconds - 0.12, "Drücken", () => FilmPointer.IsPressed = true);
        _tour.Do(seconds, "Klick", act);
        _tour.Do(seconds + 0.15, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    private void press(double seconds, Func<object> item, Action act) => _tour.Press(seconds, () => new FilmFocus(item(), "CardItem"), act);

    // Zieht einen Schieberegler der Bedienkarte über mehrere Stellungen.
    private void slide(double from, double to, int index, params double[] places)
    {
        double origin = 0.0;
        CardSliderViewModel slider() => _card!.Sliders[index];
        _tour.Point(from - 1.0, () => new FilmFocus(slider(), "CardItem"));
        _tour.Do(from, "Greifen", () =>
        {
            origin = (slider().Value - slider().Minimum) / (slider().Maximum - slider().Minimum);
            slider().BeginCommand.Execute(null);
            FilmPointer.IsPressed = true;
        });
        _tour.Glide(from + 0.02, to, part =>
        {
            double place = part * places.Length;
            int stage = Math.Min((int)place, places.Length - 1);
            double share = InstrumentTour.Mix(stage == 0 ? origin : places[stage - 1], places[stage], InstrumentTour.Ease(place - stage));
            slider().Value = slider().Minimum + ((slider().Maximum - slider().Minimum) * share);
        });
        _tour.Do(to + 0.05, "Loslassen", () =>
        {
            slider().EndCommand.Execute(null);
            FilmPointer.IsPressed = false;
        });
    }

    // ===== Arrangement, Riffs, Klangbank =====

    private void arrangement()
    {
        _tour.LengthSeconds = 24.0;
        _tour.Open(ExampleProjectKind.SynthPop, 80.0);
        ClipViewModel clip = null!;
        TrackViewModel track = null!;
        _tour.Do(0.0, "Ohne Dock", () => main.IsDockHidden = true);
        _tour.Do(1.8, "Zeiger", () =>
        {
            track = main.Tracks.First(candidate => candidate.Clips.Any(part => part.StartBeat is >= 111.9 and < 114.0) && !candidate.Clips.Any(part => part.StartBeat < 176.0 && part.EndBeat > 144.0));
            clip = track.Clips.First(part => part.StartBeat >= 111.9);
            FilmPointer.Focus = new FilmFocus(clip, "LaneClip");
        });
        click(3.0, () =>
        {
            main.Arrangement.SelectClip(clip);
            FilmPointer.PointerMenu = main.BuildClipMenu(clip);
        });
        _tour.Do(3.8, "Eintrag", () => FilmPointer.Focus = new FilmFocus(null, "MenuItem", RackName: _tour.Text("ClipMenu_Copy")));
        click(5.8, () =>
        {
            main.Arrangement.CopyClip(clip);
            FilmPointer.PointerMenu = null;
            FilmPointer.Focus = new FilmFocus(clip, "LaneClip", (152.0 - clip.StartBeat) / clip.LengthBeats);
        });
        click(7.8, () => FilmPointer.PointerMenu = main.BuildLaneMenu(track, 144.0));
        _tour.Do(8.6, "Eintrag", () => FilmPointer.Focus = new FilmFocus(null, "MenuItem", RackName: _tour.Text("LaneMenu_Paste")));
        click(10.2, () =>
        {
            FilmPointer.PointerMenu = null;
            FilmPointer.Focus = null;
            main.Arrangement.PasteClip(track, 144.0);
        });
        _tour.Do(12.4, "Geräte", () =>
        {
            main.IsDockHidden = false;
            main.DockHeight = 420.0;
            main.ShowTrackDevicesCommand.Execute(main.Tracks[1]);
        });
        _tour.Point(13.2, () => new FilmFocus(null, "Named", RackName: _tour.Text("Effect_Add")));
        click(14.6, () => FilmPointer.Menu = new FilmFocus(null, RackName: _tour.Text("Effect_Add")));
        _tour.Do(22.0, "Menü zu", () =>
        {
            FilmPointer.Menu = null;
            FilmPointer.Focus = null;
        });
    }

    private void riffs()
    {
        _tour.LengthSeconds = 21.0;
        _tour.Open(ExampleProjectKind.SynthPop, 0.0);
        List<LoopItemViewModel> items = [];
        _tour.Do(0.0, "Browser", () =>
        {
            audio.Engine!.Stop();
            main.IsBrowserVisible = true;
            main.Browser.ActiveTab = BrowserTab.Loops;
            LoopBrowserViewModel loops = main.Browser.Loops;
            loops.SelectedArtOption = loops.ArtOptions.First(option => Equals(option.Key, LoopCategory.Riffs));
        });
        string[] wanted = ["riff.neon-fanfare", "riff.chrome-skyline", "riff.plastic-hearts"];
        for (int index = 0; index < wanted.Length; index++)
        {
            string identifier = wanted[index];
            LoopItemViewModel item() => main.Browser.Loops.FilteredLoops.First(loop => loop.Generated?.Identifier == identifier);
            _tour.Press(0.9 + (index * 6.6), () => new FilmFocus(item(), "Reveal"), () =>
            {
                main.Browser.Loops.PreviewCommand.Execute(item());
                _tour.Script.Pending = rendered(item());
            });
        }

        static async Task rendered(LoopItemViewModel item)
        {
            await Task.Delay(300);
            while (item.IsRendering)
            {
                await Task.Delay(50);
            }

            await Task.Delay(200);
        }
    }

    private void soundBank()
    {
        _tour.LengthSeconds = 42.0;
        _tour.Open(ExampleProjectKind.NightTrain, 220.0);
        TrackViewModel fiddle = _tour.Track(3);
        double chorus = _tour.SecondsAt(288.0);
        _tour.Do(0.0, "Startseite", () => main.StartPage.Open());
        for (int index = 0; index < 15; index++)
        {
            int example = 15 + index;
            _tour.Do(3.4 + (index * 1.0), "Beispiel", () => FilmPointer.Focus = new FilmFocus(main.StartPage.Examples[Math.Min(example, main.StartPage.Examples.Count - 1)], "Reveal", 0.3));
        }

        _tour.Do(chorus - 0.1, "Startseite zu", () => main.StartPage.Close());
        _tour.Instrument(chorus, 42.0, fiddle, 4.0, -3.0);
        _tour.Point(chorus + 3.0, () => synth().Sounds.FirstOrDefault(sound => sound.IsSelected) is { } selected ? new FilmFocus(selected) : null, 1.0);
        _tour.TurnMacro(chorus + 8.0, chorus + 11.6, () => synth().Reverb!, 1.0, 0.9);
        _tour.TurnMacro(chorus + 13.4, chorus + 18.0, () => synth().Brightness!, 1.0, 0.85, -1.0);

        GmEditorViewModel synth() => _tour.Editor(fiddle).GmEditor!;
    }

    private void master()
    {
        _tour.LengthSeconds = 21.0;
        _tour.Open(ExampleProjectKind.SundayPorch, 224.0);
        MasterAssistantViewModel assistant = null!;
        _tour.Do(0.0, "Assistent", () =>
        {
            assistant = main.CreateMasterAssistant();
            showAssistant(assistant);
            _tour.Script.Target = "assistant";
        });
        _tour.Do(2.0, "Ziel", () => assistant.NextCommand.Execute(null));
        _tour.Do(3.4, "Analyse", () => assistant.NextCommand.Execute(null));
        _tour.Do(4.6, "Warten", () => _tour.Script.Pending = assistant.WorkTask);
        double at = 9.0;
        foreach (MasterCompareMode mode in new[] { MasterCompareMode.Original, MasterCompareMode.Mastered, MasterCompareMode.Original, MasterCompareMode.Mastered })
        {
            _tour.Press(at, () => new FilmFocus(null, "Named", RackName: _tour.Text("Master_Compare_" + mode)), () => assistant.CompareMode = mode);
            at += 3.0;
        }
    }

    // ===== Visualizer =====

    private void visualizer()
    {
        _tour.LengthSeconds = 42.0;
        _tour.Open(ExampleProjectKind.SynthInstrumental, 48.0);
        Visualizer.VisualizerViewModel stage = main.Visualizer;
        _tour.Do(0.0, "Visualizer", () =>
        {
            main.ActiveView = WorkspaceView.Visualizer;
            stage.PanelTab = Visualizer.VisualizerPanelTab.Style;
        });
        string[] styles = ["keys", "city", "sphere", "aurora", "spectrum", "orbits", "kaleidoscope"];
        for (int index = 0; index < styles.Length; index++)
        {
            string style = styles[index];
            Visualizer.VisualizerStyleItem item() => stage.Styles.First(candidate => candidate.Style.Identifier == style);
            _tour.Do(index * 2.2, style, () => stage.Style = item().Style);
        }

        for (int index = 0; index < 6; index++)
        {
            int palette = 1 + (index * 2);
            Visualizer.VisualizerPaletteItem item() => stage.Palettes[Math.Min(palette, stage.Palettes.Count - 1)];
            _tour.Press(17.0 + (index * 1.9), () => new FilmFocus(item()), () => stage.Palette = item().Palette);
        }

        _tour.Do(28.6, "Text", () =>
        {
            FilmPointer.Focus = null;
            stage.Style = stage.Styles.First(candidate => candidate.Style.Identifier == "city").Style;
            stage.Palette = stage.Palettes[0].Palette;
            stage.PanelTab = Visualizer.VisualizerPanelTab.Text;
            stage.TextOptions.IsEnabled = true;
            stage.TextOptions.Title = "Glass Facade";
            stage.TextOptions.Artist = "Made with AF.MIXER";
        });
        for (int index = 1; index < 4; index++)
        {
            int animation = index;
            _tour.Do(28.6 + (index * 3.4), "Animation", () =>
            {
                stage.TextOptions.Animation = stage.TextOptions.Animations[Math.Min(animation, stage.TextOptions.Animations.Count - 1)];
                stage.TextOptions.Font = stage.TextOptions.Fonts[Math.Min(animation, stage.TextOptions.Fonts.Count - 1)];
            });
        }
    }

    private void video()
    {
        _tour.LengthSeconds = 21.0;
        _tour.Open(ExampleProjectKind.PianoBallad, 100.0);
        _tour.Do(0.0, "Visualizer", () =>
        {
            main.ActiveView = WorkspaceView.Visualizer;
            main.Visualizer.Style = main.Visualizer.Styles.First(item => item.Style.Identifier == "keys").Style;
            main.Visualizer.PanelTab = Visualizer.VisualizerPanelTab.Video;
        });
        _tour.Point(8.0, () => new FilmFocus(null, "Named", RackName: _tour.Text("Visualizer_ExportVideo")));
        _tour.Do(11.0, "Drücken", () => FilmPointer.IsPressed = true);
        _tour.Do(11.3, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    // ===== Update-Hinweis =====

    private void update()
    {
        _tour.LengthSeconds = 15.0;
        _tour.Open(ExampleProjectKind.LastRound, 208.0);
        main.Updates.CurrentVersion = "1.8.0";
        main.Updates.HttpClientFactory = () => new HttpClient(new ReleaseAnswer());
        _tour.Do(1.6, "Update", () => _tour.Script.Pending = main.Updates.CheckNowCommand.ExecuteAsync(null));
    }

    /// <summary>Antwort wie vom Projekt auf GitHub, damit die Karte ohne Netz erscheint.</summary>
    private sealed class ReleaseAnswer : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage
        {
            Content = new StringContent("""
                {"tag_name":"2.0.0","html_url":"https://github.com/appfactum/AF.MIXER/releases/tag/2.0.0","published_at":"2026-12-29T20:00:00Z",
                 "body":"New: AF Materia, AF Vector, AF Nebula and AF Prisma, AF Rondo, the vocoder, the visualizer with video export and action cards in all editors.",
                 "assets":[{"browser_download_url":"https://github.com/appfactum/AF.MIXER/releases/download/2.0.0/AF.MIXER-2.0.0-setup-x64.exe","size":189956970}]}
                """),
        });
    }

    private ClipViewModel clipAt(int trackIndex, double beat) => main.Tracks[trackIndex].Clips.First(clip => clip.StartBeat <= beat + 1e-6 && clip.EndBeat > beat + 0.01);
}
