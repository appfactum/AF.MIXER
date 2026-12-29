using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Playground;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Deutscher Vorstellungsfilm: je 30 Sekunden ein Demo-Song, dazu die Programmszenen.</summary>
public sealed class PresentationFilmScenes(MainViewModel main, IFilmAudio audio, Action<MasterAssistantViewModel> showAssistant)
{
    private readonly PresentationTour _tour = new(main, audio);

    /// <summary>Bereitet eine Szene vor („p_02“ …).</summary>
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
        FilmPointer.Card = null;
        FilmPointer.IsPressed = false;
        FilmPointer.Zoom = 1.0;
        switch (name)
        {
            case "p_01": _tour.Open(ExampleProjectKind.TvTheme, 64.0); break;
            case "p_02": studio(); break;
            case "p_03": looks(); break;
            case "p_04": notes(); break;
            case "p_05": recordings(); break;
            case "p_06": automation(); break;
            case "p_07": keysAndOrgan(); break;
            case "p_08": generalMidiAndSampler(); break;
            case "p_09": padsAndDrumMachine(); break;
            case "p_10": monoAndFm(); break;
            case "p_11": polyAndWave(); break;
            case "p_12": saw(); break;
            case "p_13": swarm(); break;
            case "p_14": materia(); break;
            case "p_15": vector(); break;
            case "p_16": nebula(); break;
            case "p_17": prisma(); break;
            case "p_18": rack(); break;
            case "p_19": rondo(); break;
            case "p_20": return playground();
            case "p_21": toneAndMotion(); break;
            case "p_22": dynamicsAndDrive(); break;
            case "p_23": spaceAndDance(); break;
            case "p_24": vocoderAndMidi(); break;
            case "p_25": mixing(); break;
            case "p_30": video(); break;
            case "p_31": visualizerStyles(); break;
            default: throw new InvalidOperationException(name);
        }

        return _tour.Play();
    }

    // ===== Das Studio auf einen Blick =====

    private void studio()
    {
        _tour.Open(ExampleProjectKind.Electronic, 160.0);
        double fit = 0.0;
        _tour.Do(4.0, "Maß", () => fit = main.Arrangement.PixelsPerBeat);
        _tour.Glide(4.1, 7.0, part => main.Arrangement.PixelsPerBeat = InstrumentTour.Mix(fit, fit * 2.6, InstrumentTour.Ease(part)));
        _tour.Do(15.0, "Startseite", () => main.StartPage.Open());
        _tour.Do(23.0, "Startseite zu", () =>
        {
            main.StartPage.Close();
            main.ActiveView = WorkspaceView.Mixer;
        });
    }

    private void looks()
    {
        _tour.Open(ExampleProjectKind.Pop, 144.0);
        _tour.Do(1.6, "Hell", () => main.ToggleThemeCommand.Execute(null));
        _tour.Do(6.4, "Dunkel", () => main.ToggleThemeCommand.Execute(null));
        _tour.Do(8.0, "Einsteiger", () => main.HeaderLevelIndex = 0);
        _tour.Do(12.5, "Standard", () => main.HeaderLevelIndex = 1);
        _tour.Do(16.8, "Profi", () => main.HeaderLevelIndex = 2);
        _tour.Do(21.2, "Befehle", () => main.CommandPalette.OpenCommand.Execute(null));
        const string Query = "export";
        for (int length = 1; length <= Query.Length; length++)
        {
            string text = Query[..length];
            _tour.Do(21.8 + (length * 0.25), "Suche " + text, () => main.CommandPalette.QueryText = text);
        }

        _tour.Do(25.6, "Hilfe", () =>
        {
            main.CommandPalette.QueryText = string.Empty;
            main.CommandPalette.CloseCommand.Execute(null);
            main.OpenHelpCommand.Execute(null);
            _tour.Script.Overlay = "help";
        });
    }

    // ===== Vom Einfall zum Song =====

    private void notes()
    {
        _tour.Open(ExampleProjectKind.NewWave, 164.0);
        ClipViewModel strings = clipAt(3, 164.0);
        ClipViewModel drums = clipAt(0, 212.0);
        HashSet<int> hats = [42, 44, 46, 51];
        List<NoteDefinition> hatNotes = [.. drums.Definition.Notes.Where(note => hats.Contains(note.NoteNumber)).OrderBy(note => note.StartBeat)];
        _tour.Do(0.0, "Piano-Roll", () =>
        {
            main.OpenClipInEditor(strings);
            main.ActiveView = WorkspaceView.PianoRoll;
            main.PianoRoll.IsChordHelperOpen = true;
            main.PianoRoll.ShowGhostNotes = true;
            main.PianoRoll.ZoomToFitCommand.Execute(null);
        });
        for (int step = 0; step < 44; step++)
        {
            double clipBeat = 9.0 + (step * 0.5);
            int toneIndex = step;
            _tour.Do(4.4 + (step * 0.22), "Note", () => addArpeggioNote(clipBeat, toneIndex));
        }

        _tour.Feature(0.0, 14.0, 3.0, -2.5, _tour.Track(3));
        _tour.Do(16.0, "Drum-Editor", () =>
        {
            foreach (NoteDefinition note in hatNotes)
            {
                drums.Definition.Notes.Remove(note);
            }

            main.OpenClipInEditor(drums);
            main.PianoRoll.BeginGesture();
            main.PianoRoll.CompleteGesture("Edit_AddNote");
        });
        for (int index = 0; index < hatNotes.Count; index++)
        {
            NoteDefinition hat = hatNotes[index];
            double heard = _tour.SecondsAt(212.0 + hat.StartBeat);
            _tour.Do(Math.Max(17.2 + (index * 0.1), heard - 1.6), "Hat", () =>
            {
                main.PianoRoll.BeginGesture();
                main.PianoRoll.AddHitDuringGesture(hat.StartBeat, hat.LengthBeats, hat.NoteNumber, hat.Velocity);
                main.PianoRoll.CompleteGesture("Edit_AddNote");
            });
        }
    }

    private void addArpeggioNote(double clipBeat, int toneIndex)
    {
        List<int> sounding = [.. main.PianoRoll.Notes.Where(note => note.StartBeat <= clipBeat + 1e-6 && note.EndBeat > clipBeat + 1e-6 && note.LengthBeats > 0.9)
            .Select(note => note.NoteNumber).Distinct().Order()];
        if (sounding.Count == 0)
        {
            return;
        }

        main.PianoRoll.BeginGesture();
        main.PianoRoll.AddHitDuringGesture(clipBeat, 0.45, sounding[toneIndex % sounding.Count] + 12, 0.8);
        main.PianoRoll.CompleteGesture("Edit_AddNote");
    }

    private void recordings()
    {
        PresentationTour.Trace("öffnen");
        _tour.Open(ExampleProjectKind.NightPop, 160.0, project => project.Tracks.Add(new TrackDefinition { Name = "Song zerlegen", InstrumentKind = InstrumentKind.Sampler, PresetIdentifier = "sampler.soul-chops", ColorToken = "track-violet" }));
        PresentationTour.Trace("offen");
        TrackViewModel lead = _tour.Track(6);
        string takePath = Path.Combine(Path.GetTempPath(), "Gesangsmelodie.wav");
        string songPath = Path.Combine(Path.GetTempPath(), "Sperrstunde.wav");
        _tour.Render(160.0, 192.0, takePath, lead);
        _tour.Render(160.0, 208.0, songPath, null);
        PresentationTour.Trace("gerendert");
        main.AddAudioTrack();
        lead = _tour.Track(6);
        PresentationTour.Trace("Audiospur");
        TrackViewModel recording = main.Tracks[^1];
        recording.Runtime.Definition.Name = "Aufnahme";
        ClipViewModel take = main.InsertAudioLoopAt(recording, "Aufnahme", takePath, 106.0, 32.0, string.Empty, 160.0)!;
        recording.VolumeDecibels = lead.VolumeDecibels + 9.0;
        foreach (ClipViewModel clip in lead.Clips.Where(clip => clip.StartBeat < 192.0 - 1e-6 && clip.EndBeat > 160.0 + 1e-6).ToList())
        {
            lead.DeleteClip(clip);
        }

        PresentationTour.Trace("Clip");
        TrackViewModel sampler = main.Tracks.First(track => track.Name == "Song zerlegen");
        main.OpenInstrumentEditor(sampler);
        PresentationTour.Trace("Sampler");
        _tour.Do(0.0, "Song laden", () =>
        {
            _tour.Script.Pending = _tour.Editor(sampler).SamplerEditor!.LoadSongAsync(songPath);
            main.OpenClipInEditor(take);
            main.ActiveView = WorkspaceView.PianoRoll;
        });
        _tour.Do(0.3, "Einpassen", () => main.AudioEditor.ZoomToFitCommand.Execute(null));
        _tour.Do(3.0, "Tonhöhe", () => main.AudioEditor.Layer = AudioEditorLayer.Pitch);
        _tour.Do(8.0, "Zeit", () => main.AudioEditor.Layer = AudioEditorLayer.Timing);
        _tour.Do(12.0, "Spektrum", () => main.AudioEditor.Layer = AudioEditorLayer.Spectrum);
        _tour.Do(16.0, "Sampler", () =>
        {
            main.SelectTrack(sampler);
            main.OpenInstrumentEditor(sampler);
            _tour.Script.Target = "editor:" + sampler.Name;
        });
        _tour.Point(19.0, () => new FilmFocus(null, "Named", RackName: _tour.Text("Sampler_SeparateStems")), 1.0);
        for (int index = 0; index < 8; index++)
        {
            int pad = index;
            _tour.Do(23.0 + (index * 0.8), "Chop", () =>
            {
                FilmPointer.Focus = null;
                IReadOnlyList<SamplerChopPadViewModel> pads = _tour.Editor(sampler).SamplerEditor!.ChopPads;
                pads[Math.Min(pad, pads.Count - 1)].SelectCommand.Execute(null);
            });
        }
    }

    private void automation()
    {
        _tour.Open(ExampleProjectKind.Clockwork, 112.0);
        captureScene(0, 192.0, 208.0, "Thema");
        captureScene(1, 144.0, 160.0, "Drop");
        captureScene(2, 96.0, 112.0, "Pause");
        main.SetLoopRange(0.0, 0.0);
        main.IsLoopEnabled = false;
        TrackViewModel arpeggio = _tour.Track(7);
        TrackViewModel bass = _tour.Track(6);
        AutomationLaneViewModel? lane = null;
        double drawn = 0.0;
        _tour.Do(0.0, "Automation", () =>
        {
            main.ActiveView = WorkspaceView.Automation;
            main.SelectTrack(arpeggio);
            main.AutomationView.ShowLane(bass.ChannelKey, RoutingKeys.Volume);
            main.AutomationView.ShowLane(arpeggio.ChannelKey, RoutingKeys.Volume);
            main.AutomationView.SelectChannel(arpeggio.ChannelKey);
            AutomationChannelRowViewModel row = main.AutomationView.Rows.First(candidate => candidate.Channel.Key == arpeggio.ChannelKey);
            lane = row.Lanes.FirstOrDefault(candidate => candidate.Definition.TargetKey == RoutingKeys.Volume);
        });
        _tour.Do(3.9, "Zeichnen", () =>
        {
            lane?.BeginEdit();
            drawn = 122.0;
        });
        _tour.Glide(4.0, 11.0, part =>
        {
            double next = 122.0 + (part * 38.0);
            if (lane is not null && next > drawn + 0.24)
            {
                lane.DrawRange(drawn, next, sweep(drawn), sweep(next));
                drawn = next;
            }
        });
        _tour.Do(11.2, "Fertig", () => lane?.EndEdit("Edit_DrawAutomation"));
        _tour.Do(14.0, "Clip-Launcher", () =>
        {
            main.ActiveView = WorkspaceView.Arrangement;
            main.Arrangement.SelectClip(null);
            main.ActiveDockTab = DockTab.Mixer;
            main.Arrangement.ZoomToFitCommand.Execute(null);
            main.IsClipLauncherOpen = true;
        });
        _tour.Do(15.4, "Szene Thema", () => main.ClipLauncher.LaunchScene(0));
        _tour.Do(23.4, "Szene Drop", () => main.ClipLauncher.LaunchScene(1));

        static double sweep(double beat) => 0.55 + (0.24 * Math.Sin((beat - 122.0) * Math.PI / 8.0));
    }

    private void captureScene(int index, double startBeat, double endBeat, string name)
    {
        main.SetLoopRange(startBeat, endBeat);
        main.ClipLauncher.CaptureSceneFromLoop(index);
        main.ClipLauncher.RenameScene(index, name);
    }

    // ===== Tasten, Samples und Drums =====

    private void keysAndOrgan()
    {
        _tour.Open(ExampleProjectKind.Waltz, 84.0);
        TrackViewModel keys = _tour.Track(0);
        TrackViewModel organ = _tour.Track(3);
        _tour.Instrument(0.0, 17.0, keys);
        _tour.Module(4.6, keys, "mechanics");
        _tour.Turn(6.4, 10.4, keys, "mechanics", "Keys_Bell", 0.95, -1.0);
        _tour.Turn(11.6, 16.0, keys, "preamp", "Keys_Bark", 0.95, -1.0);
        _tour.Instrument(17.0, 31.0, organ, 7.0, -5.0);
        for (int index = 0; index < 5; index++)
        {
            int bar = 2 + index;
            double target = new[] { 8.0, 6.0, 4.0, 5.0, 6.0 }[index];
            _tour.Point(18.0 + (index * 1.7), () => new FilmFocus(null, "DrawbarPanel", (bar + 0.5) / 9.0, 0.5), 1.4);
            _tour.Glide(18.6 + (index * 1.7), 19.6 + (index * 1.7), part => _tour.Editor(organ).OrganEditor!.UpperManual.SetDrawbar(bar, Math.Round(target * part)));
        }

        _tour.Module(28.0, organ, "leslie");
        _tour.Wide(28.6);
    }

    private void generalMidiAndSampler()
    {
        _tour.Open(ExampleProjectKind.NightTrain, 272.0, project =>
        {
            project.Tracks[0].InstrumentKind = InstrumentKind.Sampler;
            project.Tracks[0].PresetIdentifier = "sampler.grand";
            project.Tracks[0].InstrumentData = string.Empty;
            project.Tracks[0].VolumeDecibels += 3.0;
        });
        TrackViewModel fiddle = _tour.Track(3);
        TrackViewModel piano = _tour.Track(0);
        _tour.Instrument(0.0, 14.6, fiddle, 4.0, -3.0);
        _tour.Point(3.2, () => synth().Sounds.FirstOrDefault(sound => sound.IsSelected) is { } selected ? new FilmFocus(selected) : null, 1.0);
        _tour.TurnMacro(6.6, 9.6, () => synth().Reverb!, 1.4, 0.9);
        _tour.TurnMacro(10.8, 14.0, () => synth().Brightness!, 1.4, 0.85, -1.0);
        _tour.Instrument(14.6, 31.0, piano, 4.0, -4.0);
        for (int index = 0; index < 5; index++)
        {
            double part = 0.15 + (index * 0.17);
            _tour.Do(17.0 + (index * 2.4), "Zone", () =>
            {
                IReadOnlyList<SamplerZoneCellViewModel> zones = _tour.Editor(piano).SamplerEditor!.Zones;
                SamplerZoneCellViewModel zone = zones[(int)(part * zones.Count)];
                FilmPointer.Focus = new FilmFocus(zone, "SamplerZoneMapView", (Math.Max(12, zone.LowKey) + Math.Min(110, zone.HighKey)) / 254.0, 0.75);
                zone.SelectCommand.Execute(null);
            });
        }

        GmEditorViewModel synth() => _tour.Editor(fiddle).GmEditor!;
    }

    private void padsAndDrumMachine()
    {
        const double SwitchBeat = 148.0;
        _tour.Open(ExampleProjectKind.LoFi, 128.0, project =>
        {
            TrackDefinition pads = project.Tracks[0];
            TrackDefinition machine = new()
            {
                Name = "Drum-Machine",
                InstrumentKind = InstrumentKind.DrumMachine,
                PresetIdentifier = InstrumentCatalog.PresetsFor(InstrumentKind.DrumMachine)[0].Identifier,
                ColorToken = "track-red",
                VolumeDecibels = pads.VolumeDecibels + 2.0,
                SendLevels = [.. pads.SendLevels],
            };
            foreach (MidiClipDefinition clip in pads.Clips.OfType<MidiClipDefinition>().Where(clip => clip.StartBeat + clip.LengthBeats > SwitchBeat).ToList())
            {
                MidiClipDefinition copy = clip.Clone();
                copy.Notes.RemoveAll(note => clip.StartBeat + note.StartBeat < SwitchBeat - 0.05);
                clip.Notes.RemoveAll(note => clip.StartBeat + note.StartBeat >= SwitchBeat - 0.05);
                machine.Clips.Add(copy);
            }

            project.Tracks.Add(machine);
        });
        TrackViewModel pads = _tour.Track(0);
        TrackViewModel machine = main.Tracks[^1];
        double change = _tour.SecondsAt(SwitchBeat);
        _tour.Instrument(0.0, change, pads, 3.0, -4.0);
        pad(3.4, 38);
        pad(5.0, 42);
        pad(6.6, 36);
        _tour.Turn(8.6, 13.4, pads, "pitch", "Pads_Pitch", 0.62, 0.36, -1.0);
        _tour.Instrument(change, 22.0, machine, 3.0, -4.0);
        _tour.TurnMacro(change + 2.2, 21.6, () => _tour.Editor(machine).Card.KnobMacros.First(), 1.9, 0.85, 0.2, -1.0);
        _tour.Main(22.0, () => main.OpenClipInEditor(machine.Clips.First(clip => clip.EndBeat > _tour.BeatAt(23.0))));
        _tour.Do(22.05, "Drum-Editor", () => main.ActiveView = WorkspaceView.PianoRoll);

        void pad(double seconds, int note) => _tour.Press(seconds, () => new FilmFocus(cell(note)), () => _tour.Editor(pads).PadsEditor!.SelectedPadIndex = cell(note).PadIndex);

        PadCellViewModel cell(int note) => _tour.Editor(pads).PadsEditor!.Pads.First(candidate => _tour.Editor(pads).PadsEditor!.Kit.Pads[candidate.PadIndex].NoteNumber == note);
    }

    // ===== Synthesizer =====

    private void monoAndFm()
    {
        _tour.Open(ExampleProjectKind.Industrial, 80.0);
        TrackViewModel bass = _tour.Track(1);
        TrackViewModel stabs = _tour.Track(5);
        _tour.Instrument(0.0, 15.0, bass, 4.0, -4.0);
        _tour.Module(4.4, bass, "filter");
        _tour.Turn(6.0, 14.2, bass, "filter", "Mono_Cutoff", 0.72, 0.36, 0.66, -1.0);
        _tour.Instrument(15.0, 31.0, stabs, 5.0, -4.0);
        _tour.Module(17.4, stabs, "op2");
        _tour.Turn(19.2, 24.0, stabs, "op2", "Fm_OpLevel", 0.5, -1.0);
        _tour.Module(25.4, stabs, "algorithm");
        _tour.Turn(27.0, 30.0, stabs, "algorithm", "Fm_FeedbackAmount", 0.9);
    }

    private void polyAndWave()
    {
        _tour.Open(ExampleProjectKind.SynthPop, 176.0);
        TrackViewModel stabs = _tour.Track(5);
        TrackViewModel melody = _tour.Track(6);
        _tour.Instrument(0.0, 15.0, stabs, 4.0, -4.0);
        _tour.Module(2.6, stabs, "filter");
        _tour.Turn(4.4, 14.0, stabs, "filter", "Mono_Cutoff", 0.72, 0.4, 0.66, -1.0);
        _tour.Instrument(15.0, 31.0, melody, 4.0, -4.0);
        _tour.Module(17.2, melody, "oscA");
        _tour.Turn(19.0, 29.6, melody, "oscA", "Wave_Position", 0.05, 1.0, 0.3, -1.0);
    }

    private void saw()
    {
        _tour.Open(ExampleProjectKind.Undertow, 176.0);
        TrackViewModel strings = _tour.Track(5);
        TrackViewModel lead = _tour.Track(6);
        double drop = _tour.SecondsAt(192.0);
        _tour.Instrument(0.0, drop, strings, 3.0, -2.0);
        _tour.Module(1.4, strings, "filter");
        _tour.Turn(2.6, drop - 0.4, strings, "filter", "Mono_Cutoff", 0.95);
        _tour.Instrument(drop, 20.0, lead, 3.0, -2.5);
        _tour.Turn(drop + 2.6, 19.4, lead, "stackA", "Saw_Detune", 0.05, 0.85, -1.0);
        _tour.Main(20.0, () =>
        {
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
    }

    // ===== Neue Klangwelten =====

    private void swarm()
    {
        _tour.Open(ExampleProjectKind.Migration, 48.0);
        TrackViewModel golden = _tour.Track(1);
        _tour.Script.StageTrack = golden.Name;
        _tour.Instrument(0.0, 31.0, golden, 4.0, -3.0);
        SwarmEditorViewModel editor() => _tour.Editor(golden).SwarmEditor!;
        _tour.TurnMacro(17.0, 22.6, () => editor().MainMacros[0], 1.0, 0.85, 0.0);
        _tour.TurnMacro(24.0, 29.4, () => editor().MainMacros[1], 1.0, 0.15, 1.0);
    }

    private void materia()
    {
        _tour.Open(ExampleProjectKind.Matter, 128.0);
        TrackViewModel pluck = _tour.Track(0);
        _tour.Instrument(0.0, 31.0, pluck, 4.5, -3.5);
        MateriaMaterialViewModel material() => _tour.Editor(pluck).MateriaEditor!.MaterialA;
        _tour.Drag(9.0, 19.0, () => new FilmFocus(material(), "MateriaMaterialTrack", material().Material), () => material().Material, value =>
        {
            material().Material = value;
            FilmPointer.Focus = new FilmFocus(material(), "MateriaMaterialTrack", value);
        }, 1.0, 1.0, 0.25, 0.75);
        _tour.Module(21.6, pluck, "link");
        _tour.Turn(23.4, 29.4, pluck, "link", "Materia_Amount", 1.0, 0.1, -1.0);
    }

    private void vector()
    {
        _tour.Open(ExampleProjectKind.Atlas, 124.0);
        TrackViewModel lead = _tour.Track(7);
        _tour.Instrument(0.0, 31.0, lead, 4.0, -3.0);
        _tour.Module(9.0, lead, "orbit");
        _tour.Turn(10.8, 18.6, lead, "orbit", "Vector_OrbitSize", 0.65, 0.3, 0.6);
        _tour.Module(20.4, lead, "map");
        _tour.Turn(22.2, 29.4, lead, "map", "Vector_CenterX", 0.95, 0.1, -1.0);
    }

    private void nebula()
    {
        _tour.Open(ExampleProjectKind.Observatory, 136.0);
        TrackViewModel violin = _tour.Track(7);
        TrackViewModel pad = _tour.Track(0);
        _tour.Instrument(0.0, 14.6, pad, 4.0, -3.0);
        _tour.Module(5.4, pad, "grains");
        _tour.Turn(7.2, 14.0, pad, "grains", "Nebula_Size", 0.3, 0.95, -1.0);
        _tour.Instrument(14.6, 31.0, violin, 3.0, -3.5);
        _tour.Module(17.6, violin, "place");
        _tour.Turn(19.4, 28.6, violin, "place", "Nebula_Spray", 0.6, -1.0);
    }

    private void prisma()
    {
        _tour.Open(ExampleProjectKind.SpectralColours, 96.0);
        TrackViewModel cello = _tour.Track(8);
        TrackViewModel lead = _tour.Track(6);
        double chorus = _tour.SecondsAt(128.0);
        _tour.Instrument(0.0, chorus, cello, 4.0, -4.0);
        _tour.Module(3.8, cello, "morph");
        _tour.Turn(5.6, chorus - 0.8, cello, "morph", "Prisma_Morph", 0.0, 1.0, 0.0, 1.0);
        _tour.Instrument(chorus, 31.0, lead, 3.0, -3.0);
        _tour.Turn(chorus + 2.4, 30.0, lead, "morph", "Prisma_Morph", 0.05, 0.95, -1.0);
    }

    // ===== AF.Rack =====

    private void rack()
    {
        _tour.Open(ExampleProjectKind.RedAlert, 176.0);
        TrackViewModel siren = _tour.Track(3);
        double drop = _tour.SecondsAt(192.0);
        _tour.Instrument(0.0, 31.0, siren, 5.0, -3.0);
        RackEditorViewModel editor() => _tour.Editor(siren).RackEditor!;
        main.OpenInstrumentEditor(siren);
        int mixer = moduleOf("mixer");
        int filter = moduleOf("ladder");
        int matrix = moduleOf("matrixSequencer");
        editor().Zoom = 0.8;
        editor().Disconnect(filter, "audio");
        _tour.Point(drop - 3.4, () => jack(mixer, "sum"), 1.6);
        _tour.Do(drop - 2.0, "Greifen", () => FilmPointer.IsPressed = true);
        _tour.Do(drop - 1.8, "Ziehen", () => FilmPointer.Focus = jack(filter, "audio"));
        _tour.Do(drop - 0.03, "Stecken", () =>
        {
            editor().Connect(mixer, "sum", filter, "audio");
            FilmPointer.IsPressed = false;
        });
        knob(drop + 3.0, drop + 10.0, "cutoff", part => 2_400.0 * Math.Pow(0.12, Math.Sin(part * Math.PI)));
        knob(drop + 11.4, drop + 16.6, "resonance", part => 0.1 + (0.75 * Math.Sin(part * Math.PI)));
        _tour.Wide(drop + 17.2);
        for (int row = 1; row < 4; row++)
        {
            int shownRow = row;
            _tour.Do(drop + 17.4 + (row * 1.6), "Reihe", () => editor().SelectViewRow(matrix, shownRow));
        }

        int moduleOf(string type) => editor().Patch.Modules.First(module => module.Type == type).Id;

        FilmFocus jack(int module, string name) => new(editor(), "RackCanvas", RackModule: module, RackName: name);

        void knob(double from, double to, string name, Func<double, double> course)
        {
            _tour.Point(from - 1.0, () => jack(filter, name), 1.6);
            _tour.Do(from, "Greifen", () => FilmPointer.IsPressed = true);
            _tour.Glide(from + 0.02, to, part => editor().SetParameter(filter, name, course(part)));
            _tour.Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);
        }
    }

    // ===== AF Rondo und Playground =====

    private void rondo()
    {
        _tour.Open(ExampleProjectKind.Orbit, 132.0);
        TrackViewModel pluck = _tour.Track(3);
        _tour.Feature(0.0, 31.0, 4.0, -3.0, pluck);
        _tour.Do(0.0, "Rondo", () =>
        {
            ClipViewModel clip = pluck.Clips.FirstOrDefault(candidate => candidate.IsRondo && candidate.StartBeat <= 132.05 && candidate.EndBeat > 132.05) ?? pluck.Clips.First(candidate => candidate.IsRondo);
            main.OpenRondo(clip);
            _tour.Script.Target = "rondo";
        });
        for (int press = 0; press < 3; press++)
        {
            _tour.Press(7.6 + (press * 1.1), () => new FilmFocus(main.Rondo.Rings[1], "Named", RackName: _tour.Text("Rondo_FewerSteps")), () => main.Rondo.Rings[1].FewerStepsCommand.Execute(null));
        }

        _tour.Press(17.0, () => new FilmFocus(null, "Named", RackName: _tour.Text("Rondo_AddRule")), () => main.Rondo.AddRuleCommand.Execute(null));
        _tour.Do(18.6, "Menü", () => FilmPointer.Focus = new FilmFocus(main.Rondo.Rules[^1], "Named", RackName: main.Rondo.Rules[^1].ActionText));
        _tour.Do(19.6, "Menü auf", () => FilmPointer.Menu = new FilmFocus(main.Rondo.Rules[^1], RackName: main.Rondo.Rules[^1].ActionText));
        _tour.Do(20.6, "Eintrag", () => FilmPointer.Focus = new FilmFocus(null, "MenuItem", RackName: main.Rondo.Rules[^1].ActionMenu[2].Title));
        _tour.Do(22.0, "Wahl", () =>
        {
            main.Rondo.Rules[^1].ActionMenu[2].Command?.Execute(null);
            FilmPointer.Menu = null;
            FilmPointer.Focus = null;
        });
        _tour.Do(24.0, "Abrollen", () => main.Rondo.IsUnrolled = true);
    }

    private FilmScript playground()
    {
        ProjectDocument song = ExampleProjects.Create(ExampleProjectKind.Gravity, key => key);
        ProjectDocument project = new() { Name = "Schwerkraft", TempoBeatsPerMinute = 134.0, KeyRootPitchClass = song.KeyRootPitchClass, KeyIsMinor = song.KeyIsMinor };
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Clear();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = 16.0 } });
        _tour.Open(project);
        main.ActiveView = WorkspaceView.Playground;
        PlaygroundViewModel stage = main.Playground;
        foreach (PlaygroundBodyViewModel existing in stage.Bodies.ToList())
        {
            stage.RemoveBodyCommand.Execute(existing);
        }

        main.Project.Playground!.Scenes.Clear();
        main.Project.Playground.CurrentSceneIndex = -1;
        (int Track, string Name, double Beat, double Pan, double Depth, double Volume, bool IsRunning)[] plan =
        [
            (4, "Pad", 160.0, -0.55, 0.5, 1.0, true),
            (3, "Motiv", 160.0, 0.5, 0.25, 1.0, true),
            (5, "Puls", 160.0, 0.82, 0.5, 0.8, true),
            (1, "Drums", 224.0, 0.12, 0.5, 0.7, false),
            (0, "Kick", 224.0, -0.06, 0.05, 0.86, false),
            (2, "Bass", 224.0, -0.35, 0.2, 0.82, false),
            (6, "Riff", 224.0, 0.42, 0.16, 0.76, false),
        ];
        foreach ((int trackIndex, string name, double beat, double pan, double depth, double volume, bool isRunning) in plan)
        {
            TrackDefinition source = song.Tracks[trackIndex];
            PlaygroundBodyDefinition sounding = new()
            {
                Name = name, InstrumentKind = source.InstrumentKind, PresetIdentifier = source.PresetIdentifier, InstrumentData = source.InstrumentData,
                ColorToken = source.ColorToken, Pan = pan, Depth = depth, Volume = volume, IsRunning = isRunning,
            };
            sounding.EnsureSlots();
            PlaygroundSlotDefinition slot = sounding.Slots[0];
            slot.Name = name;
            slot.Bars = 8;
            slot.IsActive = true;
            foreach (MidiClipDefinition clip in source.Clips.OfType<MidiClipDefinition>())
            {
                foreach (NoteDefinition note in clip.Notes.Where(note => clip.StartBeat + note.StartBeat >= beat - 1e-6 && clip.StartBeat + note.StartBeat < beat + 32.0 - 1e-6))
                {
                    double start = clip.StartBeat + note.StartBeat - beat;
                    slot.Notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = Math.Min(note.LengthBeats, 32.0 - start), NoteNumber = note.NoteNumber, Velocity = note.Velocity });
                }
            }

            main.Project.Playground.Bodies.Add(sounding);
        }

        main.Project.Playground.LaunchMode = PlaygroundLaunchMode.NextBar;
        main.Project.Playground.Energy = 0.4;
        main.Project.Playground.PanelHeight = 260.0;
        stage.Load();
        stage.IsBrowserVisible = true;
        double bar = 4.0 * 60.0 / 134.0;
        _tour.Glide(4.0, 8.4, part => place("Motiv", InstrumentTour.Mix(0.5, -0.8, InstrumentTour.Ease(part)), 0.2));
        _tour.Glide(4.6, 9.0, part => place("Pad", InstrumentTour.Mix(-0.55, 0.6, InstrumentTour.Ease(part)), 0.45));
        _tour.Do((4 * bar) - 0.6, "Drums", () => stage.ToggleRunning(body("Drums")));
        _tour.Do((6.9 * bar) - 0.6, "Aufbau", () => stage.SetBuildingUp(true));
        _tour.Glide(6 * bar, 8 * bar, part => stage.Energy = InstrumentTour.Mix(0.4, 1.0, part));
        _tour.Do((8 * bar) - 0.6, "Drop vorbereiten", () =>
        {
            stage.ToggleRunning(body("Kick"));
            stage.ToggleRunning(body("Bass"));
            stage.ToggleRunning(body("Riff"));
        });
        _tour.Do((8 * bar) - 0.05, "Drop", () => stage.SetBuildingUp(false));
        _tour.Do(8 * bar, "Pad aus", () => stage.ToggleRunning(body("Pad")));
        _tour.Do(22.0, "Aufnahme", () => stage.ToggleRecordingCommand.Execute(null));
        _tour.Do(24.5, "Szene", () => stage.SaveScene());
        audio.Engine!.Stop();
        return _tour.Script;

        PlaygroundBodyViewModel body(string name) => stage.Bodies.First(candidate => candidate.Name == name);

        void place(string name, double pan, double depth)
        {
            body(name).Pan = pan;
            body(name).Depth = depth;
        }
    }

    // ===== Effekte =====

    private void toneAndMotion()
    {
        _tour.Open(ExampleProjectKind.Ballad, 96.0, project =>
        {
            List<EffectDefinition> keys = project.Tracks[0].Effects;
            keys.RemoveAll(effect => effect.Kind is "chorus" or "tremolo");
            PresentationTour.Add(keys, "filter", ("type", 0), ("cutoff", 420), ("resonance", 45), ("lfoRate", 5), ("lfoDepth", 45));
            PresentationTour.Add(keys, "wah", ("mode", 1), ("movement", 100), ("resonance", 75), ("mix", 100));
            PresentationTour.Add(keys, "chorus", ("rate", 0.6), ("depth", 6), ("delay", 16), ("mix", 60));
            PresentationTour.Add(keys, "tremolo", ("sync", 5), ("depth", 90), ("shape", 0), ("smooth", 20));
            List<EffectDefinition> strings = project.Tracks[2].Effects;
            strings.RemoveAll(effect => effect.Kind == "chorus");
            PresentationTour.Add(strings, "eq", ("lowCut", 450), ("highCut", 2_600), ("midFrequency", 1_200), ("midGain", 6), ("midQuality", 1.2));
            PresentationTour.Add(strings, "phaser", ("rate", 0.3), ("depth", 100), ("center", 1_300), ("feedback", 75), ("mix", 50));
        });
        TrackViewModel keys = _tour.Track(0);
        TrackViewModel strings = _tour.Track(2);
        _tour.Do(0.0, "Kette", () =>
        {
            main.SelectTrack(keys);
            main.ActiveView = WorkspaceView.Mixer;
        });
        _tour.Effect(6.0, 10.0, 7.4, strings, "eq");
        _tour.Effect(10.0, 14.0, 11.3, keys, "filter");
        _tour.Effect(14.0, 18.0, 15.3, keys, "wah");
        _tour.Effect(18.0, 22.0, 19.3, keys, "chorus");
        _tour.Effect(22.0, 26.0, 23.3, strings, "phaser");
        _tour.Effect(26.0, 31.0, 27.3, keys, "tremolo");
    }

    private void dynamicsAndDrive()
    {
        _tour.Open(ExampleProjectKind.LastRound, 80.0, project =>
        {
            List<EffectDefinition> drums = project.Tracks[5].Effects;
            drums.RemoveAll(effect => effect.Kind == "compressor");
            PresentationTour.Add(drums, "gate", ("threshold", -22), ("range", -80), ("attack", 0.1), ("hold", 40), ("release", 40));
            PresentationTour.Add(drums, "compressor", ("threshold", -26), ("ratio", 6), ("attack", 1), ("release", 90), ("makeup", 7));
            List<EffectDefinition> fiddle = project.Tracks[3].Effects;
            fiddle.RemoveAll(effect => effect.Kind == "deesser");
            PresentationTour.Add(fiddle, "deesser", ("frequency", 4_000), ("threshold", -45), ("range", 14));
            PresentationTour.Add(fiddle, "distortion", ("gain", 34), ("level", -14), ("lows", 50));
            List<EffectDefinition> bass = project.Tracks[4].Effects;
            bass.RemoveAll(effect => effect.Kind == "saturation");
            bass.Insert(0, new EffectDefinition { Kind = "tuner", IsBypassed = true, Parameters = new() { ["reference"] = 440 } });
            PresentationTour.Add(bass, "saturation", ("drive", 20), ("character", 1), ("output", -5));
            List<EffectDefinition> piano = project.Tracks[0].Effects;
            PresentationTour.Add(piano, "overdrive", ("drive", 30), ("character", 1), ("level", -9));
        });
        _tour.Effect(0.0, 3.2, 1.4, _tour.Track(5), "compressor");
        _tour.Effect(3.2, 6.0, 4.3, null, "multiband");
        _tour.Effect(6.0, 8.8, 7.1, null, "limiter");
        _tour.Effect(8.8, 11.6, 9.9, _tour.Track(5), "gate");
        _tour.Effect(11.6, 14.6, 12.8, _tour.Track(3), "deesser");
        _tour.Effect(14.6, 18.2, 15.9, _tour.Track(4), "saturation");
        _tour.Effect(18.2, 21.8, 19.4, _tour.Track(0), "overdrive");
        _tour.Effect(21.8, 25.4, 23.0, _tour.Track(3), "distortion");
        _tour.Effect(25.4, 31.0, 26.6, _tour.Track(4), "tuner");
    }

    private void spaceAndDance()
    {
        _tour.Open(ExampleProjectKind.SynthInstrumental, 112.0, project =>
        {
            List<EffectDefinition> marimba = project.Tracks[4].Effects;
            PresentationTour.Add(marimba, "reverb", ("size", 85), ("decay", 4.5), ("damping", 30), ("preDelay", 20), ("mix", 45));
            PresentationTour.Add(marimba, "convolution", ("type", 1), ("decay", 3.0), ("mix", 45));
            List<EffectDefinition> lead = project.Tracks[3].Effects;
            lead.RemoveAll(effect => effect.Kind == "delay");
            PresentationTour.Add(lead, "delay", ("sync", 6), ("feedback", 55), ("pingPong", 1), ("mix", 45));
            PresentationTour.Add(lead, "pump", ("rate", 8), ("depth", 95), ("release", 80));
            PresentationTour.Add(lead, "amp", ("model", 1), ("gain", 70), ("cabinet", 2), ("master", -5), ("room", 15));
            project.MasterEffects.Insert(0, new EffectDefinition { Kind = "buildup", IsBypassed = false, Parameters = new() { ["filter"] = 3_000, ["resonance"] = 60, ["noise"] = 45, ["wash"] = 45 } });
        });
        double lead = _tour.SecondsAt(128.0);
        TrackViewModel marimba = _tour.Track(4);
        TrackViewModel melody = _tour.Track(3);
        _tour.Effect(0.0, 4.4, 1.6, marimba, "reverb");
        _tour.Effect(4.4, lead, 5.6, marimba, "convolution");
        _tour.Effect(lead, 15.0, lead + 2.2, melody, "delay");
        _tour.Effect(15.0, 19.6, 16.4, melody, "pump");
        _tour.Chain(19.6, null, "buildup", () => _tour.Card("buildup"));
        EffectParameterViewModel amount() => _tour.Card("buildup").Parameters.First(parameter => parameter.Info.Identifier == "amount");
        double drop = _tour.SecondsAt(160.0);
        _tour.Drag(20.8, drop - 0.1, () => new FilmFocus(amount(), "Knob"), () => amount().KnobPosition, place => amount().KnobPosition = place, 0.0, 1.0);
        _tour.Do(drop, "Drop", () => amount().KnobPosition = 0.0);
        _tour.Effect(drop + 1.0, 31.0, drop + 2.1, melody, "amp");
    }

    private void vocoderAndMidi()
    {
        _tour.Open(ExampleProjectKind.Circuit, 192.0, project =>
        {
            TrackDefinition pad = project.Tracks[10];
            pad.MidiEffects = new MidiEffectsDefinition { ChordMode = 6, IsScaleLocked = true };
            pad.Arpeggiator = new ArpeggiatorDefinition { RateIndex = 2, Octaves = 2, Gate = 0.7 };
            project.Tracks[1].Humanizer = new HumanizerDefinition { TimingMilliseconds = 24.0, Velocity = 0.7, Length = 0.3 };
            project.Tracks[0].Groove = new GrooveDefinition { Template = 1, Amount = 0.9, Accent = 0.4 };
        });
        TrackViewModel pad = _tour.Track(10);
        TrackViewModel choir = _tour.Track(5);
        _tour.Effect(0.0, 6.4, 2.6, pad, "vocoder");
        _tour.Do(6.4, "Karte zu", () => FilmPointer.Card = null);
        _tour.Instrument(6.4, 16.0, choir, 4.0, -4.0);
        _tour.Module(8.4, choir, "vocoder");
        _tour.Turn(10.2, 15.4, choir, "vocoder", "Vocoder_Formant", 0.85, 0.2, -1.0);
        _tour.Chain(16.0, pad, "midifx", () => shown().MidiEffects!);
        device(18.0, () => shown().MidiEffects!, "MidiFx_Title", () => shown().MidiEffects!.IsEnabled = true);
        _tour.Drag(19.4, 20.8, () => new FilmFocus(shown().MidiEffects!, "Named", RackName: _tour.Text("MidiFx_Strum")), () => 0.0, value => shown().MidiEffects!.StrumMilliseconds = value * 120.0, 0.0, 0.8);
        _tour.Feature(16.0, 24.6, 4.0, -7.0, pad);
        _tour.Chain(21.0, pad, "arp", () => shown().Arpeggiator!, () => shown().MidiEffects!.IsEnabled = false);
        device(22.0, () => shown().Arpeggiator!, "Arp_Title", () => shown().Arpeggiator!.IsEnabled = true);
        _tour.Chain(24.6, _tour.Track(1), "humanizer", () => shown().Humanizer!);
        device(25.6, () => shown().Humanizer!, "Humanizer_Title", () => shown().Humanizer!.IsEnabled = true);
        _tour.Feature(24.7, 27.4, 4.0, -7.0, _tour.Track(1));
        _tour.Chain(27.4, _tour.Track(0), "groove", () => shown().Groove!);
        device(28.4, () => shown().Groove!, "Groove_Title", () => shown().Groove!.IsEnabled = true);
        _tour.Feature(27.5, 31.0, 4.0, -7.0, _tour.Track(0));

        DeviceTargetViewModel shown() => main.Devices!.SelectedTarget!;

        void device(double seconds, Func<object> card, string title, Action act) => _tour.Press(seconds, () => new FilmFocus(card(), "Named", RackName: _tour.Text(title)), act);
    }

    // ===== Mischen und Mastern =====

    private void mixing()
    {
        _tour.Open(ExampleProjectKind.SundayPorch, 224.0);
        _tour.Do(0.0, "Mixer", () => main.ActiveView = WorkspaceView.Mixer);
        _tour.Do(4.0, "Orgel", () => main.SelectTrack(_tour.Track(2)));
        _tour.Do(7.0, "Fiddle", () => main.SelectTrack(_tour.Track(3)));
        _tour.Do(10.0, "Summe", () => main.ShowMasterDevicesCommand.Execute(null));
        MasterAssistantViewModel? assistant = null;
        _tour.Do(14.0, "Assistent", () =>
        {
            assistant = main.CreateMasterAssistant();
            showAssistant(assistant);
            _tour.Script.Target = "assistant";
        });
        _tour.Do(16.4, "Ziel", () => assistant!.NextCommand.Execute(null));
        _tour.Do(18.8, "Analyse", () => assistant!.NextCommand.Execute(null));
        _tour.Do(20.6, "Warten", () => _tour.Script.Pending = assistant!.WorkTask);
        _tour.Do(25.0, "Vergleich", () => assistant!.CompareMode = MasterCompareMode.Original);
        _tour.Do(27.6, "Vorschlag", () => assistant!.CompareMode = MasterCompareMode.Mastered);
    }

    // ===== Dein Song als Video =====

    private void video()
    {
        _tour.Open(ExampleProjectKind.PianoBallad, 108.0);
        _tour.Do(0.0, "Visualizer", () =>
        {
            main.ActiveView = WorkspaceView.Visualizer;
            main.Visualizer.PanelTab = Visualizer.VisualizerPanelTab.Video;
        });
        _tour.Point(4.0, () => new FilmFocus(null, "Named", RackName: _tour.Text("Visualizer_ExportVideo")));
        _tour.Do(6.4, "Drücken", () => FilmPointer.IsPressed = true);
        _tour.Do(6.7, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    private void visualizerStyles()
    {
        _tour.Open(ExampleProjectKind.PianoBallad, 108.0);
        string[] styles = ["racer", "android", "blaster", "city", "spectrum"];
        _tour.Do(0.0, "Visualizer", () =>
        {
            main.ActiveView = WorkspaceView.Visualizer;
            main.Visualizer.PanelTab = Visualizer.VisualizerPanelTab.Style;
        });
        for (int index = 0; index < styles.Length; index++)
        {
            string style = styles[index];
            _tour.Do(index * 6.0, style, () => main.Visualizer.Style = main.Visualizer.Styles.First(item => item.Style.Identifier == style).Style);
        }
    }

    private ClipViewModel clipAt(int trackIndex, double beat) => main.Tracks[trackIndex].Clips.First(clip => clip.StartBeat <= beat + 1e-6 && clip.EndBeat > beat + 0.01);
}
