using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Playground;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Zweiter Film: Aufnehmen, bearbeiten, als Loop ablegen, im Arrangement und im Spielplatz verwenden.</summary>
public sealed class AudioFilmScenes(MainViewModel main, IFilmAudio audio, IFilmStage stage)
{
    private const string LoopName = "Rock Riff";
    private const double RecordTempo = 100.0;
    private const double WarmupSeconds = 12.0;
    private static readonly int[] s_roots = [57, 53, 48, 55];

    /// <summary>Alle Szenen.</summary>
    public static IReadOnlyList<string> Names { get; } = ["a_intro", "a_record", "a_edit", "a_loop", "a_arr", "a_play", "a_outro"];

    /// <summary>Bereitet eine Szene vor (Aufnahme und Schnitt laufen dafür im Schnelldurchgang wirklich ab).</summary>
    public async Task<FilmScript> CreateAsync(string name)
    {
        main.Complexity.SetAll(ComplexityLevel.Expert);
        main.IsBrowserVisible = false;
        main.BrowserWidth = 360.0;
        main.VirtualKeyboard.IsShown = false;
        main.ActiveView = WorkspaceView.Arrangement;
        return name switch
        {
            "a_record" => record(),
            "a_swarm" => swarm(),
            "a_edit" => await editAsync(),
            "a_loop" => await loopAsync(),
            "a_arr" => await arrangementAsync(),
            "a_play" => await playgroundAsync(),
            "a_intro" => await songAsync(40.0, 44.0),
            _ => await songAsync(72.0, 32.0),
        };
    }

    // Prüfbilder: Fenster von AF Schwarm.
    private FilmScript swarm()
    {
        ProjectDocument project = new() { Name = "Swarm", TempoBeatsPerMinute = 96.0, KeyRootPitchClass = 9, KeyIsMinor = true };
        TrackDefinition track = newTrack("Swarm", InstrumentKind.Swarm, "swarm.sunrise", "track-amber", -6.0);
        MidiClipDefinition clip = new() { Name = "Swarm", StartBeat = 0.0, LengthBeats = 32.0 };
        int[][] chords = [[57, 60, 64], [53, 57, 60], [55, 60, 64], [55, 59, 62]];
        for (int bar = 0; bar < 8; bar++)
        {
            foreach (int note in chords[bar % 4])
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = bar * 4.0, LengthBeats = 4.0, NoteNumber = note, Velocity = 0.9 });
            }
        }

        track.Clips.Add(clip);
        AutomationLaneDefinition lane = new() { TargetKey = RoutingKeys.InstrumentMacro("tension") };
        lane.Points.Add(new AutomationPoint { Beat = 16.0, Value = 0.0 });
        lane.Points.Add(new AutomationPoint { Beat = 23.0, Value = 90.0 });
        lane.Points.Add(new AutomationPoint { Beat = 24.0, Value = 0.0 });
        track.AutomationLanes.Add(lane);
        project.Tracks.Add(track);
        main.LoadProject(project, null);
        FilmScript script = new() { BeatsPerMinute = 96.0, LengthBeats = 32.0, Target = "editor:Swarm" };
        script.At(0, "Fenster", () => main.OpenInstrumentEditor(main.Tracks[0]));
        script.At(8, "Ziehen", () => main.InstrumentEditors[0].SwarmEditor!.GrabStage(80.0, 0.6));
        script.At(11, "Loslassen", () => main.InstrumentEditors[0].SwarmEditor!.ReleaseStage());
        script.At(17, "Drei Stimmen", () => main.InstrumentEditors[0].SwarmEditor!.MainMacros[^1].KnobPosition = (3 - 3) / 61.0);
        script.At(20, "Zwanzig Stimmen", () => main.InstrumentEditors[0].SwarmEditor!.MainMacros[^1].KnobPosition = (20 - 3) / 61.0);
        script.At(23, "Alle Stimmen", () => main.InstrumentEditors[0].SwarmEditor!.MainMacros[^1].KnobPosition = (64 - 3) / 61.0);
        script.At(26, "Klänge", () => main.InstrumentEditors[0].SwarmEditor!.IsPresetsPage = true);
        script.At(29, "Einstieg", () =>
        {
            main.InstrumentEditors[0].SwarmEditor!.IsSwarmPage = true;
            main.Complexity.SetAll(ComplexityLevel.Beginner);
        });
        audio.Engine!.Play();
        return script;
    }

    // ===== Grundlagen =====

    private static TrackDefinition newTrack(string name, InstrumentKind kind, string preset, string color, double volume)
        => new() { Name = name, InstrumentKind = kind, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = volume };

    // Begleitung in a-Moll (Am F C G, je ein Takt): Schlagzeug, Bass, Fläche.
    private static ProjectDocument createBacking(string name, double tempo, string drumLoop, double lengthBeats, double gain, Func<double, bool>? hasDrums = null, Func<double, bool>? hasBass = null, double reversedStart = -1.0)
    {
        ProjectDocument project = new() { Name = name, TempoBeatsPerMinute = tempo, KeyRootPitchClass = 9, KeyIsMinor = true };
        GeneratedLoopDefinition loop = LoopLibrary.Find(drumLoop) ?? throw new InvalidOperationException(drumLoop);
        TrackDefinition drums = newTrack("Drums", InstrumentKind.Pads, loop.PresetIdentifier, "track-red", -8.0);
        TrackDefinition bass = newTrack("Bass", InstrumentKind.MonoSynth, "mono.ladder-bass", "track-violet", -9.0);
        TrackDefinition pad = newTrack("Pad", InstrumentKind.Poly, "poly.pad-warm-strings", "track-blue", -21.0);
        for (double start = 0.0; start < lengthBeats - 1e-6; start += 16.0)
        {
            double length = Math.Min(16.0, lengthBeats - start);
            if (hasDrums?.Invoke(start) ?? true)
            {
                MidiClipDefinition clip = new() { Name = "Drums", StartBeat = start, LengthBeats = length };
                for (double beat = 0.0; beat < length - 1e-6; beat += loop.LengthBeats)
                {
                    foreach (NoteDefinition note in loop.CreateNotes(9, true))
                    {
                        note.StartBeat += beat;
                        if (note.StartBeat < length - 1e-6)
                        {
                            clip.Notes.Add(note);
                        }
                    }
                }

                drums.Clips.Add(clip);
            }

            MidiClipDefinition bassClip = new() { Name = "Bass", StartBeat = start, LengthBeats = length };
            MidiClipDefinition padClip = new() { Name = "Pad", StartBeat = start, LengthBeats = length };
            for (int bar = 0; bar < length / 4.0; bar++)
            {
                // Unter dem rückwärts gespielten Riff laufen auch die Akkorde rückwärts.
                int step = Math.Abs(start - reversedStart) < 1e-6 ? 3 - (bar % 4) : bar % 4;
                int root = s_roots[step];
                foreach ((double beat, double hold, double velocity) in new[] { (0.0, 0.9, 0.95), (1.0, 0.35, 0.75), (1.5, 0.35, 0.7), (2.0, 0.45, 0.8), (2.5, 0.45, 0.7), (3.0, 0.45, 0.8), (3.5, 0.45, 0.7) })
                {
                    bassClip.Notes.Add(new NoteDefinition { StartBeat = (bar * 4.0) + beat, LengthBeats = hold, NoteNumber = (root > 50 ? root - 24 : root - 12), Velocity = velocity });
                }

                bool isMinorChord = step == 0;
                foreach (int interval in new[] { 0, isMinorChord ? 3 : 4, 7 })
                {
                    int note = root + interval;
                    padClip.Notes.Add(new NoteDefinition { StartBeat = bar * 4.0, LengthBeats = 3.95, NoteNumber = note < 55 ? note + 12 : note, Velocity = 0.6 });
                }
            }

            if (hasBass?.Invoke(start) ?? true)
            {
                bass.Clips.Add(bassClip);
            }

            pad.Clips.Add(padClip);
        }

        project.Tracks.Add(drums);
        project.Tracks.Add(bass);
        project.Tracks.Add(pad);
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = gain } });
        return project;
    }

    private TrackViewModel trackNamed(string name) => main.Tracks.First(candidate => candidate.Name == name);

    private TrackViewModel addAudioTrack(string name, double volume)
    {
        main.AddAudioTrack();
        TrackViewModel added = main.Tracks.Last(candidate => candidate.IsAudioTrack);
        added.Runtime.Definition.Name = name;
        added.VolumeDecibels = volume;
        added.IsRecordArmed = false;
        added.IsInputMonitoringEnabled = true;
        added.Sends[0].Level = 0.16;
        return added;
    }

    private void play(double beat)
    {
        audio.Engine!.SeekToBeat(beat);
        audio.Engine!.Play();
    }

    private static double ease(double part) => part * part * (3.0 - (2.0 * part));

    private static double mixOf(double from, double to, double part) => from + ((to - from) * part);

    // Lässt die Engine ohne Kamera laufen.
    private void run(double beats, double tempo)
    {
        float[] block = new float[1600];
        int blocks = (int)Math.Round(beats * 60.0 / tempo * 48_000.0 / 800.0);
        for (int index = 0; index < blocks; index++)
        {
            FilmInput.Feed(audio.Engine!, 800);
            audio.Engine!.RenderInterleaved(block);
        }
    }

    private TrackViewModel loadSession()
    {
        main.LoadProject(createBacking("Rock Session", RecordTempo, "pads.rock-straight", 16.0, 10.0), null);
        TrackViewModel guitar = addAudioTrack("Guitar", -7.5);
        main.SetLoopRange(0.0, 16.0);
        main.IsLoopEnabled = true;
        return guitar;
    }

    private void beginRecording(TrackViewModel guitar)
    {
        main.SelectTrack(guitar);
        guitar.IsRecordArmed = true;
        main.CountInBars = 1;
        audio.Engine!.Stop();
        audio.Engine!.SeekToBeat(0.0);
        main.ToggleRecordCommand.Execute(null);

        // Der Musiker hört den Vorzähler und setzt danach ein; dazu kommt die Laufzeit des Interfaces.
        FilmInput.Start(WarmupSeconds, (long)(4.0 * 60.0 / RecordTempo * 48_000.0) + audio.Engine!.RecordingLatencyFrames);
    }

    private ClipViewModel endRecording(TrackViewModel guitar)
    {
        main.ToggleRecordCommand.Execute(null);
        FilmInput.Stop();
        guitar.IsRecordArmed = false;
        ClipViewModel clip = guitar.Clips[^1];
        return clip;
    }

    // Nimmt die drei Durchgänge wirklich auf, nur ohne Kamera.
    private async Task<ClipViewModel> recordQuicklyAsync(TrackViewModel guitar)
    {
        beginRecording(guitar);
        for (int part = 0; part < 26; part++)
        {
            // In Stücken, damit der Schreiber der Aufnahme mitkommt.
            run(2.0, RecordTempo);
            await Task.Delay(60);
        }

        run(0.2, RecordTempo);
        ClipViewModel clip = endRecording(guitar);
        audio.Engine!.Stop();
        await Task.Delay(600);
        return clip;
    }

    // ===== Bearbeitung in Schritten (im Film einzeln, sonst am Stück) =====

    private void compBar(ClipViewModel clip) => main.AudioEditor.CompToTake(8.0, 12.0, 0);

    private void raiseQuietBar(double decibels)
    {
        main.AudioEditor.SetSelection(4.0, 8.0);
        for (int step = 0; step < decibels; step++)
        {
            main.AudioEditor.RaiseSelectionCommand.Execute(null);
        }
    }

    private void quantize()
    {
        main.AudioEditor.QuantizeGridIndex = 1;
        main.AudioEditor.QuantizeStrength = 1.0;
        main.AudioEditor.QuantizeCommand.Execute(null);
    }

    private void removeBeep()
    {
        main.AudioEditor.SetSelection(4.35, 8.0);
        main.AudioEditor.SetFrequencySelection(5500.0, 7800.0);
        main.AudioEditor.AttenuateDecibels = -48.0;
        main.AudioEditor.AttenuateCommand.Execute(null);
    }

    private void removeClicks()
    {
        main.AudioEditor.SetFrequencySelection(0.0, 0.0);
        main.AudioEditor.ClearSelection();
        main.AudioEditor.RepairStrength = 0.9;
        main.AudioEditor.DeclickCommand.Execute(null);
    }

    /// <summary>Für die Prüfung ohne Film.</summary>
    public Task<ClipViewModel> RecordAndEditForTest() => recordAndEditAsync();

    private async Task<ClipViewModel> recordAndEditAsync()
    {
        TrackViewModel guitar = loadSession();
        ClipViewModel clip = await recordQuicklyAsync(guitar);
        await editQuicklyAsync(clip);
        return clip;
    }

    private async Task editQuicklyAsync(ClipViewModel clip)
    {
        AudioEditorViewModel editor = main.AudioEditor;
        main.OpenClipInEditor(clip);
        editor.Layer = AudioEditorLayer.Takes;
        compBar(clip);
        raiseQuietBar(5.0);
        editor.ClearSelection();
        editor.Clip!.FadeOutBeats = 0.25;
        editor.Layer = AudioEditorLayer.Timing;
        await editor.TransientsTask;
        quantize();
        editor.Layer = AudioEditorLayer.Pitch;
        await editor.PitchTask;
        fixPitch(editor);
        editor.Layer = AudioEditorLayer.Spectrum;
        await editor.SpectrumTask;
        removeBeep();
        removeClicks();
        editor.ClearSelection();
        await editor.SpectrumTask;
        editor.Layer = AudioEditorLayer.Clip;
        await Task.Delay(400);
    }

    private async Task<LoopItemViewModel> saveLoopAsync(ClipViewModel clip)
    {
        foreach (string old in Directory.Exists(main.ClipLoopsFolder) ? Directory.GetFiles(main.ClipLoopsFolder, LoopName + "*") : [])
        {
            File.Delete(old);
        }

        clip.Definition.Name = LoopName;
        string path = await main.SaveClipAsLoopAsync(clip, askForName: false) ?? throw new InvalidOperationException("Loop nicht gespeichert: " + main.StatusText);
        return main.Browser!.Loops.ItemForFile(path) ?? throw new InvalidOperationException("Loop nicht im Browser: " + path);
    }

    private async Task<LoopItemViewModel> makeLoopAsync()
    {
        LoopItemViewModel item = await saveLoopAsync(await recordAndEditAsync());
        main.Browser!.Loops.SetLoopTags(item, LoopCategory.Leads, LoopGenre.Rock);
        return item;
    }

    // ===== 1 Aufnahme =====

    private FilmScript record()
    {
        TrackViewModel guitar = loadSession();
        FilmScript script = new() { BeatsPerMinute = RecordTempo, StartBeat = 0.0, LengthBeats = 98.0 };
        main.ActiveDockTab = DockTab.Mixer;
        main.SelectTrack(guitar);
        script.At(0, "Übersicht", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        RecordingWindowViewModel? window = null;
        script.At(13, "Aufnahmefenster", () =>
        {
            main.OpenRecordingWindow(guitar);
            window = main.RecordingWindows[0];
            window.SelectedPage = RecordingPage.Inputs;
            script.Overlay = "recording";
        });
        script.At(16, "Geräte", () => window!.SelectedPage = window.Pages[1].Page);
        script.At(18.5, "Programme", () => window!.SelectedPage = RecordingPage.Applications);
        script.At(21, "Interface", () =>
        {
            window!.SelectedPage = RecordingPage.Inputs;
            window.Rows.OfType<RecordingSourceItem>().First().ChooseCommand?.Execute(null);
        });
        script.At(22, "Einspielen", () =>
        {
            audio.Engine!.Stop();
            guitar.IsRecordArmed = true;
            FilmInput.Start(0.0, 0);
        });
        script.Ramp(31, 33, part => window!.GainDecibels = -3.0 * part);
        script.At(39, "Fenster zu", () =>
        {
            FilmInput.Stop();
            script.Overlay = string.Empty;
            window!.CloseCommand.Execute(null);
        });
        ClipViewModel? clip = null;
        script.At(41, "Aufnahme", () => beginRecording(guitar));
        script.At(93.2, "Ende", () =>
        {
            clip = endRecording(guitar);
            audio.Engine!.Stop();
        });
        script.At(94, "Takes", () =>
        {
            main.OpenClipInEditor(clip!);
            main.ActiveView = WorkspaceView.PianoRoll;
            main.AudioEditor.ZoomToFitCommand.Execute(null);
            main.AudioEditor.Layer = AudioEditorLayer.Takes;
        });
        play(0.0);
        return script;
    }

    // ===== 2 Bearbeiten =====

    private async Task<FilmScript> editAsync()
    {
        TrackViewModel guitar = loadSession();
        ClipViewModel clip = await recordQuicklyAsync(guitar);
        TrackViewModel drums = trackNamed("Drums");
        TrackViewModel bass = trackNamed("Bass");
        TrackViewModel pad = trackNamed("Pad");
        AudioEditorViewModel editor = main.AudioEditor;

        // Unbearbeitete Fassung für den Vergleich am Ende.
        TrackViewModel raw = addAudioTrack("Before", -7.5);
        guitar = trackNamed("Guitar");
        clip = guitar.Clips[^1];
        MidiClipDefinition rawClip = clip.Definition.Clone();
        rawClip.Name = "Take 3, untouched";
        raw.AddClip(rawClip, "Edit_AddClip");
        raw.IsMuted = true;
        FilmScript script = new() { BeatsPerMinute = RecordTempo, StartBeat = 0.0, LengthBeats = 208.0 };

        script.At(0, "Editor", () =>
        {
            main.OpenClipInEditor(clip);
            main.ActiveView = WorkspaceView.PianoRoll;
            editor.ZoomToFitCommand.Execute(null);
            editor.Layer = AudioEditorLayer.Takes;
        });
        script.At(1, "Einpassen", () => editor.ZoomToFitCommand.Execute(null));
        script.At(1.2, "Spuren", () => (drums, bass, pad) = (trackNamed("Drums"), trackNamed("Bass"), trackNamed("Pad")));

        // Drei Takes nacheinander anhören: Zeile anklicken, dann aus Take 3 und Take 1 zusammensetzen.
        script.At(8, "Take 1", () => editor.UseTakeEverywhere(0));
        script.At(16, "Take 2", () => editor.UseTakeEverywhere(1));
        script.At(24, "Take 3", () => editor.UseTakeEverywhere(2));
        script.At(36, "Zusammensetzen", () => compBar(clip));

        // Pegel: leiser Takt.
        script.At(48, "Pegel", () => editor.Layer = AudioEditorLayer.Level);
        script.At(52, "Auswahl", () => editor.SetSelection(4.0, 8.0));
        for (int step = 0; step < 5; step++)
        {
            script.At(56 + step, "Lauter", () => editor.RaiseSelectionCommand.Execute(null));
        }

        script.At(63, "Auswahl weg", () => editor.ClearSelection());
        script.Ramp(65, 68, part => editor.Clip!.FadeOutBeats = 0.25 + (1.25 * Math.Sin(part * Math.PI)));

        // Timing.
        script.At(72, "Timing", () =>
        {
            editor.Layer = AudioEditorLayer.Timing;
            script.Pending = editor.TransientsTask;
            editor.QuantizeGridIndex = 1;
        });
        script.At(86, "Quantisieren", quantize);

        // Tonhöhe.
        script.At(104, "Tonhöhe", () =>
        {
            editor.Layer = AudioEditorLayer.Pitch;
            script.Pending = editor.PitchTask;
        });
        script.Ramp(114, 117, part => shiftNoteAt(editor, 2.75, ease(part)));
        script.At(122, "Tonart", () => editor.SnapNoteToKey(noteAt(editor, 14.75)));

        // Spektrum: hier hört man nur die Aufnahme.
        script.At(136, "Spektrum", () =>
        {
            editor.Layer = AudioEditorLayer.Spectrum;
            script.Pending = editor.SpectrumTask;
            setBacking(true);
        });
        script.At(144, "Bereich", () =>
        {
            editor.SetSelection(4.35, 8.0);
            editor.SetFrequencySelection(5500.0, 7800.0);
        });
        script.At(150, "Dämpfen", () =>
        {
            removeBeep();
            script.Pending = editor.SpectrumTask;
        });
        script.At(156, "Bereich 2", () =>
        {
            editor.ClearSelection();
            editor.SetFrequencySelection(0.0, 0.0);
        });
        script.At(161, "Knackser", () =>
        {
            removeClicks();
            script.Pending = editor.SpectrumTask;
        });

        // Vorher, nachher.
        script.At(176, "Vorher", () =>
        {
            editor.ClearSelection();
            editor.Layer = AudioEditorLayer.Clip;
            setBacking(false);
            trackNamed("Before").IsMuted = false;
            trackNamed("Guitar").IsMuted = true;
            main.ActiveView = WorkspaceView.Arrangement;
            main.ActiveDockTab = DockTab.Mixer;
            main.Arrangement.SelectClip(null);
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        script.At(192, "Nachher", () =>
        {
            trackNamed("Before").IsMuted = true;
            trackNamed("Guitar").IsMuted = false;
        });
        play(0.0);
        return script;

        void setBacking(bool isMuted)
        {
            foreach (string name in new[] { "Drums", "Bass", "Pad" })
            {
                trackNamed(name).IsMuted = isMuted;
            }
        }
    }

    // Nur zwei Töne sind verstimmt; Akkorde und Bendings bleiben, wie sie gespielt wurden.
    private static void fixPitch(AudioEditorViewModel editor)
    {
        editor.SnapNoteToKey(noteAt(editor, 2.75));
        editor.SnapNoteToKey(noteAt(editor, 14.75));
    }

    private static int noteAt(AudioEditorViewModel editor, double beat)
    {
        IReadOnlyList<AudioPitchNote> notes = editor.PitchNotes;
        int found = Enumerable.Range(0, notes.Count).FirstOrDefault(index => notes[index].StartBeat <= beat && notes[index].EndBeat > beat, -1);
        return found >= 0 ? found : throw new InvalidOperationException($"Kein Ton bei Schlag {beat}");
    }

    // Zieht einen Ton von Hand auf die richtige Höhe.
    private static void shiftNoteAt(AudioEditorViewModel editor, double beat, double part)
    {
        int index = noteAt(editor, beat);
        double original = editor.PitchNotes[index].OriginalPitch;
        editor.ShiftNote(index, (AudioEditorViewModel.SnapPitchToKey(original, 9, true) - original) * part);
    }

    // ===== 3 Als Loop ablegen =====

    private async Task<FilmScript> loopAsync()
    {
        ClipViewModel clip = await recordAndEditAsync();
        foreach (string old in Directory.Exists(main.ClipLoopsFolder) ? Directory.GetFiles(main.ClipLoopsFolder, LoopName + "*") : [])
        {
            File.Delete(old);
        }

        FilmScript script = new() { BeatsPerMinute = RecordTempo, StartBeat = 0.0, LengthBeats = 74.0 };
        script.At(0, "Übersicht", () =>
        {
            main.ActiveView = WorkspaceView.Arrangement;
            main.ActiveDockTab = DockTab.PianoRoll;
            main.OpenClipInEditor(clip);
            main.ActiveView = WorkspaceView.Arrangement;
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        script.At(11, "Dialog", () =>
        {
            stage.ShowPrompt("ClipLoop_DialogTitle", "ClipLoop_DialogLabel", clip.Name, []);
            script.Overlay = "prompt";
        });
        for (int length = 1; length <= LoopName.Length; length++)
        {
            string text = LoopName[..length];
            script.At(13 + (length * 0.35), "Suche Name", () => stage.SetPromptText(text));
        }

        LoopItemViewModel? item = null;
        LoopBrowserViewModel loops = main.Browser!.Loops;
        script.At(19, "Speichern", () =>
        {
            stage.ClosePrompt();
            script.Overlay = string.Empty;
            script.Pending = saveAndFindAsync();
        });
        script.At(21, "Browser", () =>
        {
            main.IsBrowserVisible = true;
            main.Browser!.ActiveTab = BrowserTab.Loops;
            loops.Source = BrowserSource.Own;
            loops.SelectedLoop = item;
            script.Pending = Task.WhenAny(loops.ThumbnailsLoaded, Task.Delay(4000));
        });
        LoopCategory[] arts = [.. Enum.GetValues<LoopCategory>().Where(category => category != LoopCategory.User)];
        LoopGenre[] styles = Enum.GetValues<LoopGenre>();
        script.At(32, "Einordnen", () =>
        {
            stage.ShowPrompt("Loops_RenameTitle", "Browser_RenameLabel", item!.Name,
            [
                new PromptChoice("Browser_FilterArt", ["Loops_TagNone", .. arts.Select(loops.CategoryTitle)], 0),
                new PromptChoice("Browser_FilterStyle", ["Loops_TagNone", .. styles.Select(loops.GenreTitle)], 0),
            ]);
            script.Overlay = "prompt";
        });
        script.At(36, "Art", () => stage.SelectPromptChoice(0, Array.IndexOf(arts, LoopCategory.Leads) + 1));
        script.At(39, "Stil", () => stage.SelectPromptChoice(1, Array.IndexOf(styles, LoopGenre.Rock) + 1));
        script.At(42, "Fertig", () =>
        {
            stage.ClosePrompt();
            script.Overlay = string.Empty;
            loops.SetLoopTags(item!, LoopCategory.Leads, LoopGenre.Rock);
            loops.SelectedLoop = item;
        });
        script.At(44, "Favorit", () => item!.IsFavorite = true);
        script.At(48, "Vorhören", () =>
        {
            audio.Engine!.Stop();
            loops.PreviewCommand.Execute(item);
        });
        script.At(66, "Vorhören aus", () => loops.StopPreviewCommand.Execute(null));
        play(0.0);
        return script;

        async Task saveAndFindAsync() => item = await saveLoopAsync(clip);
    }

    // ===== 4 Arrangement =====

    private const double SongTempo = 108.0;

    private void loadSong()
        => main.LoadProject(createBacking("Rock Song", SongTempo, "pads.rock-straight", 104.0, 10.0,
            start => start is not (48.0 or 0.0), start => start is not 48.0, 48.0), null);

    private async Task<FilmScript> arrangementAsync()
    {
        LoopItemViewModel made = await makeLoopAsync();
        string path = made.FilePath!;
        loadSong();
        TrackViewModel riff = addAudioTrack("Riff", -8.0);
        addAudioTrack("Riff double", -9.0);
        riff = trackNamed("Riff");
        LoopBrowserViewModel loops = main.Browser!.Loops;
        LoopItemViewModel item = loops.ItemForFile(path)!;
        main.IsBrowserVisible = true;
        main.Browser.ActiveTab = BrowserTab.Loops;
        loops.Source = BrowserSource.Own;
        loops.SelectedLoop = item;
        FilmScript script = new() { BeatsPerMinute = SongTempo, StartBeat = 0.0, LengthBeats = 108.0 };
        main.ActiveDockTab = DockTab.Mixer;
        main.SelectTrack(riff);
        ClipViewModel? first = null;
        script.At(0, "Übersicht", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        script.At(9, "Loop ablegen", () => script.Pending = dropAsync());
        script.At(17, "Verdoppeln", () => riff.DuplicateClip(first!));
        script.At(25, "Browser zu", () => main.IsBrowserVisible = false);
        script.At(26, "Einpassen", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        script.At(33, "Rückwärts", () => addVariation(riff, 48.0, reversed: true));
        script.At(36, "Clip zeigen", () => main.OpenClipInEditor(riff.Clips.First(clip => clip.StartBeat is 48.0)));
        script.At(37, "Arrangement", () => main.ActiveView = WorkspaceView.Arrangement);
        script.At(54, "Refrain", () =>
        {
            addVariation(riff, 64.0, reversed: false);
            addVariation(riff, 80.0, reversed: false);
        });
        script.At(57, "Oktave", () =>
        {
            TrackViewModel high = trackNamed("Riff double");
            addVariation(high, 64.0 + DoubleDelayBeats, reversed: false, "double");
            addVariation(high, 80.0 + DoubleDelayBeats, reversed: false, "double");
            spreadGuitars();
            main.Arrangement.SelectClip(high.Clips[0]);
        });
        script.At(76, "Mixer", () =>
        {
            main.Arrangement.SelectClip(null);
            main.ActiveDockTab = DockTab.Mixer;
        });
        script.At(77, "Einpassen", () => main.Arrangement.ZoomToFitCommand.Execute(null));
        play(0.0);
        return script;

        async Task dropAsync()
        {
            first = await loops.DropAsync(item, riff, 16.0);
            s_loopClip = first!.Definition;
            main.Arrangement.SelectClip(first);
        }
    }

    private static void addVariation(TrackViewModel target, double startBeat, bool reversed, string? suffix = null)
    {
        TrackViewModel source = target;
        MidiClipDefinition copy = s_loopClip!.Clone();
        copy.StartBeat = startBeat;
        copy.Audio!.IsReversed = reversed;
        copy.Name = LoopName + (reversed ? " (reversed)" : suffix is null ? string.Empty : " " + suffix);
        source.AddClip(copy, "Edit_AddClip");
    }

    private static MidiClipDefinition? s_loopClip;

    // Doppelung wie im Studio: dieselbe Gitarre rund 20 ms später auf der anderen Seite.
    private const double DoubleDelayBeats = 0.04;

    private void spreadGuitars()
    {
        trackNamed("Riff").Pan = -0.75;
        trackNamed("Riff double").Pan = 0.75;
    }

    private async Task<FilmScript> songAsync(double startBeat, double lengthBeats)
    {
        LoopItemViewModel made = await makeLoopAsync();
        string path = made.FilePath!;
        loadSong();
        addAudioTrack("Riff", -8.0);
        addAudioTrack("Riff double", -9.0);
        TrackViewModel riff = trackNamed("Riff");
        TrackViewModel high = trackNamed("Riff double");
        LoopItemViewModel item = main.Browser!.Loops.ItemForFile(path)!;
        ClipViewModel first = (await main.Browser.Loops.DropAsync(item, riff, 16.0))!;
        s_loopClip = first.Definition;
        riff.DuplicateClip(first);
        addVariation(riff, 48.0, reversed: true);
        foreach (double beat in new[] { 64.0, 80.0 })
        {
            addVariation(riff, beat, reversed: false);
            addVariation(high, beat + DoubleDelayBeats, reversed: false, "double");
        }

        spreadGuitars();

        await Task.Delay(1500);
        FilmScript script = new() { BeatsPerMinute = SongTempo, StartBeat = startBeat, LengthBeats = lengthBeats };
        main.ActiveDockTab = DockTab.Mixer;
        script.At(0, "Übersicht", () =>
        {
            main.Arrangement.SelectClip(null);
            main.Arrangement.ZoomToFitCommand.Execute(null);
        });
        play(startBeat);
        return script;
    }

    // ===== 5 Spielplatz =====

    private async Task<FilmScript> playgroundAsync()
    {
        LoopItemViewModel made = await makeLoopAsync();
        string path = made.FilePath!;

        // Anderes Tempo, andere Tonart: Der Loop muss sich anpassen.
        ProjectDocument project = new() { Name = "Rock Jam", TempoBeatsPerMinute = 114.0, KeyRootPitchClass = 11, KeyIsMinor = true };
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = 13.0 } });
        main.LoadProject(project, null);
        main.ActiveView = WorkspaceView.Playground;
        PlaygroundViewModel jam = main.Playground;
        foreach (PlaygroundBodyViewModel existing in jam.Bodies.ToList())
        {
            jam.RemoveBody(existing);
        }

        main.Project.Playground!.Scenes.Clear();
        main.Project.Playground.CurrentSceneIndex = -1;
        jam.Load();
        jam.IsBrowserVisible = true;
        jam.PanelHeight = 300.0;
        jam.Energy = 0.6;
        LoopBrowserViewModel loops = main.Browser!.Loops;
        loops.Source = BrowserSource.Own;
        LoopItemViewModel item = loops.ItemForFile(path)!;
        FilmScript script = new() { BeatsPerMinute = 114.0, StartBeat = 0.0, LengthBeats = 124.0 };
        PlaygroundBodyViewModel? riff = null;
        script.At(3, "Drums", () => add(InstrumentKind.Pads, "pads.breaks-big-beat", "Drums", "pads.big-beat", -0.45, 0.3));
        script.At(12, "Loop auf die Bühne", () =>
        {
            riff = jam.PlaceAudioLoop(PlaygroundAudioLoop.From(item)!, 0.05, 0.2);
            riff!.Volume = 0.75;
            script.Pending = jam.WhenAudioReady();
        });
        script.At(27, "Bass", () => add(InstrumentKind.MonoSynth, "mono.ladder-bass", "Bass", "mono.bass-rock", 0.75, 0.35));
        script.At(40, "Loop-Editor", () =>
        {
            jam.SelectedBody = riff;
            jam.SelectedTab = PlaygroundTab.Sequence;
            jam.EditSlot(riff!.Slots[0]);
        });
        script.At(34, "Fläche", () => add(InstrumentKind.Wavetable, "wave.glass-pad", "Pad", "wave.pad-shimmer", -0.6, 0.85));
        script.Ramp(66, 76, part =>
        {
            riff!.Pan = mixOf(0.05, 0.3, ease(part));
            riff.Depth = mixOf(0.2, 0.85, ease(part));
        });
        script.Ramp(76, 84, part =>
        {
            riff!.Pan = mixOf(0.3, 0.1, ease(part));
            riff.Depth = mixOf(0.85, 0.15, ease(part));
        });
        script.At(86, "Aufbau", () => jam.SetBuildingUp(true));
        script.Ramp(86, 100, part => jam.Energy = mixOf(0.6, 1.0, part));
        script.At(99.9, "Drop", () => jam.SetBuildingUp(false));
        audio.Engine!.Stop();
        return script;

        void add(InstrumentKind kind, string preset, string name, string loopIdentifier, double pan, double depth)
        {
            PlaygroundBodyViewModel added = jam.AddBody(kind, preset, string.Empty, name)!;
            added.Pan = pan;
            added.Depth = depth;
            jam.ClearAllSlots(added);
            PlaygroundSlotViewModel? slot = jam.DropLoop(added, LoopLibrary.Find(loopIdentifier));
            if (slot is { Definition.IsActive: false })
            {
                jam.ToggleSlot(slot, exclusive: false);
            }

            if (!added.IsPlayingOrStarting)
            {
                jam.ToggleRunning(added);
            }
        }
    }
}
