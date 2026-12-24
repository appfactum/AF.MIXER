using AF.Mixer.Engine.Audio
;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Drums;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Playground;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Die Szenen des Vorstellungsfilms.</summary>
public sealed class FilmScenes(MainViewModel main, IFilmAudio audio, Action<MasterAssistantViewModel> showAssistant)
{
    private const double SampleRate = 48_000.0;

    /// <summary>Alle Szenen.</summary>
    public static IReadOnlyList<string> Names { get; } = ["overview", "editors", "instruments", "synths", "rack", "playground", "mix", "outro"];

    /// <summary>Bereitet eine Szene vor.</summary>
    public FilmScript Create(string name)
    {
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        return name switch
        {
            "overview" => overview(),
            "editors" => editors(),
            "instruments" => instruments(),
            "synths" => synths(),
            "rack" => rack(),
            "playground" => playground(),
            "mix" => mix(),
            _ => outro(),
        };
    }

    private TrackViewModel track(int index) => main.Tracks[index];

    private void start(double beat)
    {
        main.Arrangement.SelectClip(null);
        audio.Engine!.SeekToBeat(beat);
        audio.Engine!.Play();
    }

    private static double ease(double part) => part * part * (3.0 - (2.0 * part));

    private static double mixOf(double from, double to, double part) => from + ((to - from) * part);

    // ===== 1 Überblick: Nachtfahrt =====

    private FilmScript overview()
    {
        main.OpenExampleProject(ExampleProjectKind.Electronic);
        FilmScript script = new() { BeatsPerMinute = 124.0, StartBeat = 40.0, LengthBeats = 128.0 };
        main.SelectTrack(track(0));
        main.ActiveDockTab = DockTab.Mixer;
        script.At(0, "Übersicht", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        script.At(20, "Wiedergabe folgt", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        script.At(52, "Hell", () => main.ToggleThemeCommand.Execute(null));
        script.At(64, "Dunkel", () => main.ToggleThemeCommand.Execute(null));
        script.At(72, "Einsteiger", () => main.HeaderLevelIndex = 0);
        script.At(84, "Standard", () => main.HeaderLevelIndex = 1);
        script.At(92, "Experte", () => main.HeaderLevelIndex = 2);
        script.At(100, "Befehle", () => main.CommandPalette.OpenCommand.Execute(null));
        const string Query = "export";
        for (int length = 1; length <= Query.Length; length++)
        {
            string text = Query[..length];
            script.At(101 + (length * 0.5), "Suche " + text, () => main.CommandPalette.QueryText = text);
        }

        script.At(111, "Suche zu", () =>
        {
            main.CommandPalette.QueryText = string.Empty;
            main.CommandPalette.CloseCommand.Execute(null);
        });
        script.At(112, "Routing", () => main.ActiveView = WorkspaceView.Routing);
        start(40.0);
        return script;
    }

    // ===== 2 Arrangement und Editoren: Morgenlicht (ganzes Stück) =====

    private FilmScript editors()
    {
        main.OpenExampleProject(ExampleProjectKind.Pop);

        // Die zweite Strophe wird als Tonaufnahme gezeigt: dafür nur die Oberstimme, damit der Tonhöhen-Editor klare Töne findet.
        ProjectDocument song = main.Project;
        MidiClipDefinition recordedVerse = song.Tracks[4].Clips.First(clip => Math.Abs(clip.StartBeat - 96.0) < 1e-6);
        recordedVerse.Notes = [.. recordedVerse.Notes.GroupBy(note => note.StartBeat).Select(chord => chord.MaxBy(note => note.NoteNumber)!)];
        main.LoadProject(song, null);
        FilmScript script = new() { BeatsPerMinute = 104.0, StartBeat = 0.0, LengthBeats = 240.0 };

        // Leere Spuren für die Loops aus dem Browser (gegen Ende eingefügt).
        main.AddAudioTrack();
        main.AddTrack(InstrumentKind.Pads, "pads.pop-funk", null);
        main.AddTrack(InstrumentKind.Pads, "pads.acoustic-vintage-funk", null);
        TrackViewModel shaker = main.Tracks[^2];
        TrackViewModel tambourine = main.Tracks[^1];
        shaker.Runtime.Definition.Name = "Shaker";
        tambourine.Runtime.Definition.Name = "Tambourine";
        shaker.VolumeDecibels = -9.0;
        tambourine.VolumeDecibels = -9.0;
        TrackViewModel recording = main.Tracks.First(candidate => candidate.IsAudioTrack);

        // Melodie der zweiten Strophe als Tonaufnahme: einzeln rendern, als Audio-Clip auf eine eigene Spur legen.
        TrackViewModel melody = track(4);
        string recordingPath = Path.Combine(Path.GetTempPath(), "Lead Take 1.wav");
        renderSolo(melody, 96.0, 32.0, recordingPath);
        recording.Runtime.Definition.Name = "Lead (recorded)";
        ClipViewModel? recordedClip = main.InsertAudioLoopAt(recording, "Lead Take 1", recordingPath, 104.0, 32.0, string.Empty, 96.0);
        recording.VolumeDecibels = -10.5;
        removeClips(track(4), 96.0, 128.0);

        // Szenen für den Clip-Launcher aus Strophe, Refrain und Bridge.
        captureScene(0, 16.0, 32.0, "Verse");
        captureScene(1, 144.0, 160.0, "Chorus");
        captureScene(2, 176.0, 192.0, "Bridge");
        main.SetLoopRange(0.0, 0.0);
        main.IsLoopEnabled = false;

        // Hi-Hats des Refrains fehlen zuerst; sie werden vor der Kamera gesetzt.
        ClipViewModel chorusDrums = track(0).Clips.First(clip => clip.StartBeat >= 64.0 - 1e-6);
        HashSet<int> hats = [42, 44, 46];
        List<NoteDefinition> hatNotes = [.. chorusDrums.Definition.Notes.Where(note => hats.Contains(note.NoteNumber)).OrderBy(note => note.StartBeat)];
        TrackViewModel piano = track(2);
        ClipViewModel verse = piano.Clips.First(clip => clip.StartBeat >= 16.0 - 1e-6);

        script.At(0, "Übersicht", () =>
        {
            main.ActiveDockTab = DockTab.Mixer;
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        double fitPixels = 0.0;
        script.At(8, "Maß", () => fitPixels = main.Arrangement.PixelsPerBeat);
        script.Ramp(8.5, 14, part => main.Arrangement.PixelsPerBeat = mixOf(fitPixels, fitPixels * 3.2, ease(part)));
        script.At(18, "Clip wählen", () => main.OpenClipInEditor(verse));
        script.At(26, "Piano-Roll groß", () =>
        {
            main.ActiveView = WorkspaceView.PianoRoll;
            main.PianoRoll.IsChordHelperOpen = true;
            main.PianoRoll.ZoomToFitCommand.Execute(null);
        });

        // Arpeggio eine Oktave höher, knapp vor der Abspielposition gezeichnet.
        for (int step = 0; step < 40; step++)
        {
            double clipBeat = 14.0 + (step * 0.5) - ((step / 40) * 32.0);
            int toneIndex = step;
            script.At(28.0 + (step * 0.45), "Note", () => addArpeggioNote(clipBeat, toneIndex));
        }

        script.At(50, "Anschlag", () => main.PianoRoll.ShowGhostNotes = true);

        script.At(60, "Drum-Editor", () =>
        {
            foreach (NoteDefinition note in hatNotes)
            {
                chorusDrums.Definition.Notes.Remove(note);
            }

            main.OpenClipInEditor(chorusDrums);
            main.PianoRoll.BeginGesture();
            main.PianoRoll.CompleteGesture("Edit_AddNote");
        });
        foreach (NoteDefinition hat in hatNotes)
        {
            double at = 64.0 + (hat.StartBeat * 0.62) - 1.0;
            script.At(Math.Max(62.0, at), "Hat", () => addHit(hat));
        }

        script.At(80, "Groove", () => main.DrumEditor.ActiveLane = DrumValueLane.Velocity);
        script.Ramp(86, 92, part => main.DrumEditor.SwingPercent = mixOf(50.0, 58.0, part));

        script.At(94, "Audio-Editor", () => main.OpenClipInEditor(recordedClip!));
        script.At(95, "Einpassen", () => main.AudioEditor.ZoomToFitCommand.Execute(null));
        script.At(102, "Pegel", () => main.AudioEditor.Layer = AudioEditorLayer.Level);
        script.At(107, "Zeit", () => main.AudioEditor.Layer = AudioEditorLayer.Timing);
        script.At(112, "Tonhöhe", () => main.AudioEditor.Layer = AudioEditorLayer.Pitch);
        script.At(120, "Spektrum", () => main.AudioEditor.Layer = AudioEditorLayer.Spectrum);

        AutomationLaneViewModel? lane = null;
        TrackViewModel strings = track(3);
        script.At(128, "Automation", () =>
        {
            main.ActiveView = WorkspaceView.Automation;
            main.SelectTrack(piano);
            main.AutomationView.ShowLane(piano.ChannelKey, RoutingKeys.Volume);
            main.AutomationView.ShowLane(strings.ChannelKey, RoutingKeys.Volume);
            main.AutomationView.SelectChannel(piano.ChannelKey);
            AutomationChannelRowViewModel row = main.AutomationView.Rows.First(candidate => candidate.Channel.Key == piano.ChannelKey);
            lane = row.Lanes.FirstOrDefault(candidate => candidate.Definition.TargetKey == RoutingKeys.Volume);
        });
        double drawn = 0.0;
        script.At(131, "Zeichnen", () =>
        {
            lane?.BeginEdit();
            drawn = 130.0;
        });
        script.Ramp(131, 146, part =>
        {
            double next = 130.0 + (part * 46.0);
            if (lane is not null && next > drawn + 0.24)
            {
                lane.DrawRange(drawn, next, sweep(drawn), sweep(next));
                drawn = next;
            }
        });
        script.At(146.5, "Fertig", () => lane?.EndEdit("Edit_DrawAutomation"));

        script.At(152, "Clip-Launcher", () =>
        {
            main.ActiveView = WorkspaceView.Arrangement;
            main.Arrangement.SelectClip(null);
            main.Arrangement.PixelsPerBeat = fitPixels * 1.4;
            main.ActiveDockTab = DockTab.Mixer;
            main.IsClipLauncherOpen = true;
        });
        script.At(158, "Szene Refrain", () => main.ClipLauncher.LaunchScene(1));
        script.At(174, "Szene Bridge", () => main.ClipLauncher.LaunchScene(2));
        script.At(190, "Szene Refrain 2", () => main.ClipLauncher.LaunchScene(1));
        script.At(206, "Alle anhalten", () => main.ClipLauncher.StopAll());
        script.At(209, "Launcher zu", () => main.IsClipLauncherOpen = false);
        script.At(210, "Browser", () =>
        {
            main.IsBrowserVisible = true;
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        script.At(214, "Loop einfügen", () => insertLoop(shaker, "perc.shaker-16", "Shaker", 216.0));
        script.At(218, "Loop einfügen", () => insertLoop(tambourine, "perc.tambourine", "Tambourine", 220.0));
        start(0.0);
        return script;
    }

    private static double sweep(double beat) => 0.62 + (0.16 * Math.Sin((beat - 130.0) * Math.PI / 12.0));

    private void insertLoop(TrackViewModel owner, string identifier, string name, double startBeat)
    {
        if (LoopLibrary.Find(identifier) is { } loop)
        {
            for (double beat = startBeat; beat < 236.0; beat += loop.LengthBeats)
            {
                main.InsertMidiLoop(owner, loop, name, beat);
            }
        }
    }

    private void addArpeggioNote(double clipBeat, int toneIndex)
    {
        List<int> sounding = [.. main.PianoRoll.Notes.Where(note => note.StartBeat <= clipBeat + 1e-6 && note.EndBeat > clipBeat + 1e-6 && note.NoteNumber is >= 55 and < 76)
            .Select(note => note.NoteNumber).Distinct().Order()];
        if (sounding.Count == 0)
        {
            sounding = [.. main.PianoRoll.Notes.Where(note => Math.Abs(note.StartBeat - clipBeat) < 2.0 && note.NoteNumber is >= 55 and < 76).Select(note => note.NoteNumber).Distinct().Order()];
        }

        if (sounding.Count == 0)
        {
            return;
        }

        int noteNumber = sounding[toneIndex % sounding.Count] + 12;
        main.PianoRoll.BeginGesture();
        main.PianoRoll.AddHitDuringGesture(clipBeat, 0.45, noteNumber, 0.55);
        main.PianoRoll.CompleteGesture("Edit_AddNote");
    }

    private void addHit(NoteDefinition hat)
    {
        main.PianoRoll.BeginGesture();
        main.PianoRoll.AddHitDuringGesture(hat.StartBeat, hat.LengthBeats, hat.NoteNumber, hat.Velocity);
        main.PianoRoll.CompleteGesture("Edit_AddNote");
    }

    private void captureScene(int index, double startBeat, double endBeat, string name)
    {
        main.SetLoopRange(startBeat, endBeat);
        main.ClipLauncher.CaptureSceneFromLoop(index);
        main.ClipLauncher.RenameScene(index, name);
    }

    private static void removeClips(TrackViewModel owner, double from, double to)
    {
        foreach (ClipViewModel clip in owner.Clips.Where(clip => clip.StartBeat < to - 1e-6 && clip.EndBeat > from + 1e-6).ToList())
        {
            owner.DeleteClip(clip);
        }
    }

    private void renderSolo(TrackViewModel owner, double startBeat, double lengthBeats, string path)
    {
        PlaybackEngine engine = audio.Engine!;
        owner.IsSoloed = true;
        engine.SeekToBeat(startBeat);
        engine.Play();
        int frames = (int)(lengthBeats * 60.0 / 104.0 * SampleRate);
        float[] left = new float[frames];
        float[] right = new float[frames];
        float[] block = new float[512];
        for (int position = 0; position < frames; position += 256)
        {
            engine.RenderInterleaved(block);
            for (int frame = 0; frame < 256 && position + frame < frames; frame++)
            {
                left[position + frame] = block[2 * frame];
                right[position + frame] = block[(2 * frame) + 1];
            }
        }

        engine.Stop();
        engine.RenderInterleaved(block);
        owner.IsSoloed = false;
        LoopLibrary.WriteWave(new AudioSource(left, right, SampleRate), path);
    }

    // ===== 3 Instrumente: Groove-Küche =====

    private FilmScript instruments()
    {
        main.OpenExampleProject(ExampleProjectKind.Funk);
        FilmScript script = new() { BeatsPerMinute = 108.0, StartBeat = 40.0, LengthBeats = 96.0 };
        script.Target = "main";
        main.Arrangement.ZoomToFitCommand.Execute(null);

        // Schlagzeug, Bass, Clavinet, Orgel, Bläser; jedes Instrument steht 16 Schläge im Vordergrund.
        spotlight(script, 8, 24, 0);
        spotlight(script, 24, 40, 3);
        spotlight(script, 40, 56, 1);
        spotlight(script, 56, 72, 2);
        spotlight(script, 72, 96, 4);
        moveMacros(script, 8, 24, 0, 2);
        moveMacros(script, 24, 40, 3, 2);
        moveMacros(script, 40, 56, 1, 2);
        moveMacros(script, 56, 72, 2, 1);
        moveMacros(script, 72, 94, 4, 2);
        start(40.0);
        return script;
    }

    // Holt das Instrument-Fenster vor die Kamera und nimmt die übrigen Spuren etwas zurück.
    private void spotlight(FilmScript script, double from, double to, int trackIndex)
    {
        double[] volumes = [.. main.Tracks.Select(candidate => candidate.VolumeDecibels)];
        script.At(from, "Fenster " + trackIndex, () =>
        {
            main.SelectTrack(track(trackIndex));
            main.OpenInstrumentEditor(track(trackIndex));
            script.Target = "editor:" + track(trackIndex).Name;
        });
        script.Ramp(from, from + 1.0, part => setVolumes(1.0));
        script.Ramp(to - 0.5, to - 0.01, part => setVolumes(1.0 - part));

        void setVolumes(double amount)
        {
            for (int index = 0; index < volumes.Length; index++)
            {
                track(index).VolumeDecibels = volumes[index] + (amount * (index == trackIndex ? 2.5 : -5.0));
            }
        }
    }

    // Bewegt die ersten Klangregler sanft, damit das Fenster lebt und der Klang sich hörbar ändert.
    private void moveMacros(FilmScript script, double from, double to, int trackIndex, int count)
    {
        double[] origins = new double[count];
        List<Devices.InstrumentMacroViewModel> knobs = [];
        script.At(from + 1.0, "Regler", () =>
        {
            knobs = [.. main.InstrumentEditors.First(editor => ReferenceEquals(editor.Track, track(trackIndex))).Card.KnobMacros.Take(count)];
            for (int index = 0; index < knobs.Count; index++)
            {
                origins[index] = knobs[index].KnobPosition;
            }
        });
        script.Ramp(from + 4.0, to - 2.0, part =>
        {
            for (int index = 0; index < knobs.Count; index++)
            {
                double swing = Math.Sin(part * Math.PI * (index + 1)) * 0.28;
                double direction = origins[index] > 0.6 ? -1.0 : 1.0;
                knobs[index].KnobPosition = Math.Clamp(origins[index] + (swing * direction), 0.02, 0.98);
            }
        });
    }

    // ===== 4 Weitere Instrumente: Showcase, neu angeordnet =====

    private FilmScript synths()
    {
        ProjectDocument project = DemoProjectFactory.CreateInstrumentShowcase();
        Dictionary<string, TrackDefinition> tracks = project.Tracks.ToDictionary(definition => definition.Name);
        project.Tracks.RemoveAll(definition => definition.Name is "Organ" or "Lead" or "Juno Strings");
        tracks["Piano"].Name = "GM Harp";
        tracks["Piano"].InstrumentKind = InstrumentKind.GmSynth;
        tracks["Piano"].PresetIdentifier = "gm.0.46";
        tracks["Piano"].VolumeDecibels = -4.0;
        tracks["E-Piano"].Name = "Sampled Choir";
        tracks["E-Piano"].InstrumentKind = InstrumentKind.Sampler;
        tracks["E-Piano"].PresetIdentifier = "sampler.choir";
        tracks["E-Piano"].VolumeDecibels = -9.0;
        tracks["Bells"].VolumeDecibels = -5.0;
        tracks["Glass Pad"].VolumeDecibels = -9.0;
        MidiClipDefinition arpeggio = tracks["Bells"].Clips[0];
        MidiClipDefinition pad = tracks["Glass Pad"].Clips[0];
        MidiClipDefinition saw = tracks["Supersaw Arp"].Clips[0];
        repeat(tracks["Drums"], tracks["Drums"].Clips[0], 0.0, 64.0);
        repeat(tracks["Bass"], tracks["Bass"].Clips[0], 0.0, 64.0);
        place(tracks["Bells"], arpeggio, 0.0, 16.0, 80.0);
        place(tracks["Glass Pad"], pad, 16.0, 32.0, 80.0);
        place(tracks["Supersaw Arp"], saw, 32.0, 64.0);
        place(tracks["E-Piano"], pad, 48.0, 64.0, 80.0);
        place(tracks["Piano"], arpeggio, 64.0, 80.0);
        project.Name = "Instrument Showcase";
        main.LoadProject(project, null);
        FilmScript script = new() { BeatsPerMinute = 124.0, StartBeat = 0.0, LengthBeats = 96.0 };
        int bells = indexOf("Bells");
        int glass = indexOf("Glass Pad");
        int arp = indexOf("Supersaw Arp");
        int choir = indexOf("Sampled Choir");
        int harp = indexOf("GM Harp");
        spotlight(script, 0, 16, bells);
        spotlight(script, 16, 32, glass);
        spotlight(script, 32, 48, arp);
        spotlight(script, 48, 64, choir);
        spotlight(script, 64, 96, harp);
        moveMacros(script, 0, 16, bells, 2);
        moveMacros(script, 16, 32, glass, 2);
        moveMacros(script, 32, 48, arp, 2);
        start(0.0);
        return script;

        static void place(TrackDefinition owner, MidiClipDefinition source, params double[] beats)
        {
            List<MidiClipDefinition> clips = [];
            foreach (double beat in beats)
            {
                MidiClipDefinition copy = source.Clone();
                copy.StartBeat = beat;
                clips.Add(copy);
            }

            owner.Clips.Clear();
            owner.Clips.AddRange(clips);
        }

        static void repeat(TrackDefinition owner, MidiClipDefinition source, params double[] beats) => place(owner, source, beats);
    }

    private int indexOf(string trackName) => main.Tracks.IndexOf(main.Tracks.First(candidate => candidate.Name == trackName));

    // ===== 5 AF.Rack =====

    private FilmScript rack()
    {
        const double Length = 208.0;
        ProjectDocument project = new() { Name = "Rack Session", TempoBeatsPerMinute = 128.0, KeyRootPitchClass = 9, KeyIsMinor = true };
        project.Tracks.Add(rackTrack("Drums", InstrumentKind.Pads, "pads.techno-berlin", "track-red", -5.0));
        project.Tracks.Add(rackTrack("Bass Rack", InstrumentKind.Rack, "rack.rolling-bass", "track-green", -5.0));
        project.Tracks.Add(rackTrack("Acid Rack", InstrumentKind.Rack, "rack.acid-matrix", "track-amber", -9.0));
        project.Tracks.Add(rackTrack("Trance Rack", InstrumentKind.Rack, "rack.trance-progression", "track-blue", -10.0));
        project.Tracks.Add(rackTrack("Dub Rack", InstrumentKind.Rack, "rack.dub-chords", "track-violet", -9.0));
        LoopLibrary.Find("pads.techno-berlin");
        GeneratedLoopDefinition beat = LoopLibrary.Find("pads.techno-berlin")!;
        addLoop(project.Tracks[0], beat, 0.0, 96.0);
        addLoop(project.Tracks[0], beat, 112.0, Length - 4.0);
        int[] roots = [57, 53, 48, 55];
        MidiClipDefinition bass = new() { Name = "Rolling Bass", StartBeat = 0.0, LengthBeats = Length - 4.0 };
        for (int bar = 0; bar < 51; bar++)
        {
            bool isBreak = bar is >= 24 and < 28;
            if (!isBreak)
            {
                bass.Notes.Add(new NoteDefinition { StartBeat = bar * 4.0, LengthBeats = 3.98, NoteNumber = bar < 24 ? 57 : roots[bar % 4], Velocity = 0.9 });
            }
        }

        project.Tracks[1].Clips.Add(bass);
        project.Tracks[2].Clips.Add(held("Acid Line", 48.0, 48.0, 57));
        project.Tracks[2].Clips.Add(held("Acid Line", 176.0, 28.0, 57));
        project.Tracks[3].Clips.Add(held("Progression", 96.0, 108.0, 60));
        project.Tracks[4].Clips.Add(held("Dub", 144.0, 60.0, 57));
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = 9.5 } });
        main.LoadProject(project, null);

        FilmScript script = new() { BeatsPerMinute = 128.0, StartBeat = 0.0, LengthBeats = Length };
        RackEditorViewModel bassRack = rackOf(1);
        RackEditorViewModel acidRack = rackOf(2);
        RackEditorViewModel tranceRack = rackOf(3);
        RackEditorViewModel dubRack = rackOf(4);
        int filter = moduleOf(bassRack, "ladder");
        int amplifier = moduleOf(bassRack, "vca");
        int mixer = moduleOf(bassRack, "mixer");
        script.Target = "editor:Bass Rack";

        // Zwei Kabel fehlen: gesteckt wird im Bild, danach ist der Bass zu hören.
        bassRack.Disconnect(amplifier, "audio");
        bassRack.Disconnect(filter, "audio");
        script.At(12, "Kabel 1", () => bassRack.Connect(mixer, "sum", filter, "audio"));
        script.At(16, "Kabel 2", () => bassRack.Connect(filter, "lowpass", amplifier, "audio"));
        script.Ramp(22, 34, part => bassRack.SetParameter(filter, "cutoff", 380.0 * Math.Pow(4.0, Math.Sin(part * Math.PI))));
        script.Ramp(36, 46, part => bassRack.SetParameter(filter, "resonance", 0.35 + (0.4 * Math.Sin(part * Math.PI))));

        int acidFilter = moduleOf(acidRack, "ladder");
        int matrix = moduleOf(acidRack, "matrixSequencer");
        script.At(48, "Acid", () => script.Target = "editor:Acid Rack");
        for (int row = 1; row < 4; row++)
        {
            int shownRow = row;
            script.At(48 + (row * 4.0), "Reihe " + row, () => acidRack.SelectViewRow(matrix, shownRow));
        }

        script.At(64, "Reihe A", () => acidRack.SelectViewRow(matrix, 0));
        script.Ramp(66, 90, part => acidRack.SetParameter(acidFilter, "cutoff", 260.0 * Math.Pow(6.0, Math.Sin(part * Math.PI * 0.5))));
        script.Ramp(72, 90, part => acidRack.SetParameter(acidFilter, "resonance", 0.82 + (0.1 * part)));
        script.At(92, "Filter zurück", () => acidRack.SetParameter(acidFilter, "cutoff", 260.0));

        int tranceFilter = moduleOf(tranceRack, "multimode");
        tranceRack.SetParameter(tranceFilter, "cutoff", 320.0);
        script.At(96, "Trance", () => script.Target = "editor:Trance Rack");
        script.Ramp(96, 112, part => tranceRack.SetParameter(tranceFilter, "cutoff", 320.0 * Math.Pow(9.0, part)));
        script.At(128, "Akkorde", () => script.Target = "editor:Trance Rack");
        script.At(144, "Dub", () => script.Target = "editor:Dub Rack");
        script.At(152, "Modul", () => dubRack.AddModuleAtFreeSpot("scope"));
        script.At(156, "Zufall", () => { });
        script.At(164, "Alle Racks", () =>
        {
            script.Target = "main";
            main.ActiveDockTab = DockTab.Mixer;
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        start(0.0);
        return script;

        RackEditorViewModel rackOf(int index)
        {
            main.OpenInstrumentEditor(track(index));
            RackEditorViewModel opened = main.InstrumentEditors.First(editor => ReferenceEquals(editor.Track, track(index))).RackEditor!;
            opened.Zoom = index == 1 ? 0.85 : 0.75;
            return opened;
        }
    }

    private static int moduleOf(RackEditorViewModel editor, string type) => editor.Patch.Modules.First(module => module.Type == type).Id;

    private static TrackDefinition rackTrack(string name, InstrumentKind kind, string preset, string color, double volume)
        => new() { Name = name, InstrumentKind = kind, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = volume };

    private static MidiClipDefinition held(string name, double startBeat, double lengthBeats, int noteNumber) => new()
    {
        Name = name,
        StartBeat = startBeat,
        LengthBeats = lengthBeats,
        Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = lengthBeats, NoteNumber = noteNumber, Velocity = 0.9 }],
    };

    private static void addLoop(TrackDefinition owner, GeneratedLoopDefinition loop, double from, double to)
    {
        MidiClipDefinition clip = new() { Name = loop.Name.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("en")), StartBeat = from, LengthBeats = to - from };
        for (double beat = 0.0; beat < to - from - 1e-6; beat += loop.LengthBeats)
        {
            foreach (NoteDefinition note in loop.CreateNotes(9, true))
            {
                note.StartBeat += beat;
                clip.Notes.Add(note);
            }
        }

        owner.Clips.Add(clip);
    }

    // ===== 6 Spielplatz =====

    private FilmScript playground()
    {
        ProjectDocument project = new() { Name = "Playground Jam", TempoBeatsPerMinute = 122.0, KeyRootPitchClass = 9, KeyIsMinor = true };
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = 11.0 } });
        main.LoadProject(project, null);
        main.ActiveView = WorkspaceView.Playground;
        PlaygroundViewModel stage = main.Playground;
        foreach (PlaygroundBodyViewModel existing in stage.Bodies.ToList())
        {
            stage.RemoveBody(existing);
        }

        main.Project.Playground!.Scenes.Clear();
        main.Project.Playground.CurrentSceneIndex = -1;
        stage.Load();
        stage.IsBrowserVisible = true;
        stage.PanelHeight = 300.0;
        stage.Energy = 0.3;
        FilmScript script = new() { BeatsPerMinute = 122.0, StartBeat = 0.0, LengthBeats = 200.0 };

        script.At(3, "Drums", () => add(InstrumentKind.Pads, "pads.house-deep", "Drums", "pads.house-deep", 0.0, 0.25));
        script.At(11, "Bass", () => add(InstrumentKind.MonoSynth, "mono.octave-duo-bass", "Bass", "mono.bass-house", -0.35, 0.2));
        script.At(27, "Chords", () => add(InstrumentKind.Poly, "poly.ju60-house-chord", "Chords", "poly.seq-stab", 0.45, 0.4));
        script.At(39, "Pad", () => add(InstrumentKind.Wavetable, "wave.glass-pad", "Pad", "wave.pad-shimmer", 0.0, 0.8));
        script.Ramp(47, 55, part => stage.Energy = mixOf(0.3, 0.7, ease(part)));
        script.At(51, "Hats", () => loopOn("Drums", "perc.shaker-16"));
        script.At(63, "Pluck", () => add(InstrumentKind.Wavetable, "wave.mallet", "Pluck", "wave.seq-mallet", -0.75, 0.55));
        script.Ramp(66, 78, part => place("Pluck", mixOf(-0.75, 0.8, ease(part)), mixOf(0.55, 0.3, ease(part))));
        script.Ramp(72, 82, part => place("Chords", mixOf(0.45, -0.7, ease(part)), 0.4));
        script.At(84, "Szene merken", () => stage.SaveScene());

        // Melodie von Hand auf der Spielfläche: nur Akkordtöne auf den schweren Zeiten.
        script.At(88, "Lead", () =>
        {
            add(InstrumentKind.MonoSynth, "mono.singing-lead", "Lead", null, 0.2, 0.15);
            stage.SelectedTab = PlaygroundTab.Play;
        });
        int[] melody = [7, 9, 8, 7, 5, 7, 4, 5, 7, 8, 9, 11, 9, 8, 7, 5, 4, 5, 7, 9, 8, 7, 5, 4];
        double[] lengths = [1.5, 0.5, 1.0, 1.0, 1.5, 0.5, 2.0, 1.0, 1.0, 1.0, 1.0, 1.5, 0.5, 1.0, 1.0, 2.0, 1.0, 1.0, 1.5, 0.5, 1.0, 1.0, 2.0, 2.0];
        double at = 92.0;
        for (int index = 0; index < melody.Length; index++)
        {
            int keyIndex = melody[index];
            script.At(at, "Taste " + keyIndex, () => stage.PlayKey(keyIndex, true, 0.8));
            script.At(at + (lengths[index] * 0.9), "Taste los", () => stage.PlayKey(keyIndex, false));
            at += lengths[index];
        }

        script.At(122, "Aufbau", () => stage.SetBuildingUp(true));
        script.Ramp(122, 136, part => stage.Energy = mixOf(0.7, 1.0, part));
        script.At(135.9, "Drop", () => stage.SetBuildingUp(false));
        script.At(148, "Sequenz", () =>
        {
            stage.SelectedBody = body("Bass");
            stage.SelectedTab = PlaygroundTab.Sequence;
            stage.EditSlot(body("Bass").Slots[0]);
        });
        script.At(164, "Aufnahme", () => stage.ToggleRecordingCommand.Execute(null));
        script.At(168, "Szene 1", () => stage.StartScene(0));
        script.Ramp(184, 196, part => stage.Energy = mixOf(1.0, 0.25, part));
        script.At(195, "Stopp", () => stage.StopAll());
        audio.Engine!.Stop();
        return script;

        PlaygroundBodyViewModel body(string name) => stage.Bodies.First(candidate => candidate.Name == name);

        void place(string name, double pan, double depth)
        {
            PlaygroundBodyViewModel moved = body(name);
            moved.Pan = pan;
            moved.Depth = depth;
        }

        void loopOn(string name, string loopIdentifier)
        {
            PlaygroundSlotViewModel? slot = stage.DropLoop(body(name), LoopLibrary.Find(loopIdentifier));
            if (slot is { IsActive: false, Definition.IsActive: false })
            {
                stage.ToggleSlot(slot, exclusive: false);
            }
        }

        void add(InstrumentKind kind, string preset, string name, string? loopIdentifier, double pan, double depth)
        {
            PlaygroundBodyViewModel added = stage.AddBody(kind, preset, string.Empty, name)!;
            added.Pan = pan;
            added.Depth = depth;
            stage.ClearAllSlots(added);
            if (loopIdentifier is not null)
            {
                PlaygroundSlotViewModel? slot = stage.DropLoop(added, LoopLibrary.Find(loopIdentifier));
                if (slot is { Definition.IsActive: false })
                {
                    stage.ToggleSlot(slot, exclusive: false);
                }

                if (!added.IsPlayingOrStarting)
                {
                    stage.ToggleRunning(added);
                }
            }
        }
    }

    // ===== 7 Mixer und Mastering: Sperrstunde =====

    private FilmScript mix()
    {
        main.OpenExampleProject(ExampleProjectKind.NightPop);
        FilmScript script = new() { BeatsPerMinute = 106.0, StartBeat = 144.0, LengthBeats = 108.0 };
        main.ActiveView = WorkspaceView.Mixer;
        script.At(0, "Mixer", () => main.SelectTrack(track(2)));
        script.At(16, "Kette", () => main.SelectTrack(track(0)));
        script.At(24, "Summe", () => main.ShowMasterDevicesCommand.Execute(null));
        script.At(36, "Fenster", () =>
        {
            main.DetachMixer();
            script.Target = "mixer";
        });
        script.At(44, "Automation im Fenster", () => main.MixerWindowTab = DockTab.Automation);
        MasterAssistantViewModel? assistant = null;
        script.At(56, "Assistent", () =>
        {
            assistant = main.CreateMasterAssistant();
            showAssistant(assistant);
            script.Target = "assistant";
        });
        script.At(62, "Ziel", () => assistant!.NextCommand.Execute(null));
        script.At(68, "Analyse", () => assistant!.NextCommand.Execute(null));
        script.At(74, "Warten", () => script.Pending = assistant!.WorkTask);
        script.At(94, "Vergleich", () => assistant!.CompareMode = MasterCompareMode.Original);
        script.At(100, "Vorschlag", () => assistant!.CompareMode = MasterCompareMode.Mastered);
        start(144.0);
        return script;
    }

    // ===== 8 Abspann: Neonküste =====

    private FilmScript outro()
    {
        main.OpenExampleProject(ExampleProjectKind.TvTheme);
        FilmScript script = new() { BeatsPerMinute = 122.0, StartBeat = 180.0, LengthBeats = 68.0 };
        main.ActiveDockTab = DockTab.Mixer;
        script.At(0, "Übersicht", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        start(180.0);
        return script;
    }
}
