using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Rondo;

namespace AF.Mixer.Tests.Rondo;

/// <summary>AF Rondo im Programm: Clips, Akkorde, Regeln, Rückgängig, Launcher, Fenster und Texte.</summary>
public sealed class RondoWindowTests
{
    private static MainViewModel createMain(out AudioRecoveryTests.FakeAudioOutputService audio)
    {
        audio = new AudioRecoveryTests.FakeAudioOutputService();
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(audio);
        ProjectDocument project = new() { TempoBeatsPerMinute = 120, KeyRootPitchClass = 9, KeyIsMinor = true };
        TrackDefinition drums = new() { Name = "Drums", InstrumentKind = InstrumentKind.DrumMachine, PresetIdentifier = "drums.909" };
        drums.Clips.Add(new MidiClipDefinition { LengthBeats = 32, Notes = [.. Enumerable.Range(0, 16).Select(hit => new NoteDefinition { StartBeat = hit * 2, LengthBeats = 0.25, NoteNumber = 36 })] });
        TrackDefinition pad = new() { Name = "Pad", InstrumentKind = InstrumentKind.Poly, PresetIdentifier = "poly.obx-pwm-pad" };
        MidiClipDefinition chords = new() { LengthBeats = 16 };
        (int Root, int[] Notes)[] progression = [(0, [57, 60, 64]), (4, [53, 57, 60]), (8, [48, 52, 55]), (12, [55, 59, 62])];
        foreach ((int beat, int[] notes) in progression)
        {
            chords.Notes.AddRange(notes.Select(note => new NoteDefinition { StartBeat = beat, LengthBeats = 4, NoteNumber = note }));
        }

        pad.Clips.Add(chords);
        TrackDefinition lead = new() { Name = "Lead", InstrumentKind = InstrumentKind.MonoSynth };
        project.Tracks.AddRange([drums, pad, lead]);
        project.EnsureDefaultMixerSetup();
        main.LoadProject(project, null);
        return main;
    }

    private static ClipViewModel createRondo(MainViewModel main, string trackName = "Lead")
        => main.CreateRondoClip(main.Tracks.First(track => track.Name == trackName), 0.0)!;

    private static List<(double, int)> notesOf(MidiClipDefinition clip) => [.. clip.Notes.Select(note => (note.StartBeat, note.NoteNumber))];

    [Fact]
    public void NewClip_PlaysAtOnce_FollowsTheSong_AndIsOneUndoStep()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        Assert.True(clip.IsRondo);
        Assert.Equal(32.0, clip.LengthBeats);
        Assert.NotEmpty(clip.Notes);
        Assert.True(main.IsRondoWindowOpen);
        Assert.True(main.Rondo.HasClip);
        Assert.Equal(RondoHarmonySource.Song, main.Rondo.Pattern.HarmonySource);

        // Im zweiten Takt steht F-Dur: nur F, A und C.
        Assert.All(clip.Definition.Notes.Where(note => note.StartBeat is >= 4 and < 8), note => Assert.Contains(note.NoteNumber % 12, (int[])[5, 9, 0]));
        Assert.Equal(["Am", "F", "C", "G"], main.Rondo.Chords.Select(chord => chord.Name).Take(4));

        main.UndoCommand.Execute(null);
        Assert.Empty(clip.Track.Clips);
        Assert.False(main.Rondo.HasClip);
    }

    [Fact]
    public void EmptySong_StartsWithItsOwnProgression_AndDrumTracksGetADrumPattern()
    {
        using MainViewModel main = createMain(out _);
        main.LoadProject(new ProjectDocument { Tracks = [new TrackDefinition { Name = "Lead" }, new TrackDefinition { Name = "Drums", InstrumentKind = InstrumentKind.DrumMachine, PresetIdentifier = "drums.909" }] }, null);
        createRondo(main);
        Assert.True(main.Rondo.UsesOwnChords);
        Assert.Equal(4, main.Rondo.Chords.Count);
        createRondo(main, "Drums");
        Assert.True(main.Rondo.IsDrums);
        Assert.Contains(main.Rondo.Clip!.Notes, note => note.NoteNumber == 36);
        Assert.Empty(main.Rondo.Chords);
    }

    [Fact]
    public void ChangingChordsOrKey_RecomposesTheClip()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        List<(double, int)> before = notesOf(clip.Definition);
        TrackViewModel pad = main.Tracks.First(track => track.Name == "Pad");
        pad.EditClip(pad.Clips[0], definition => definition.Notes.ForEach(note => note.NoteNumber += 2), "Edit_AddNote");
        List<(double, int)> transposed = notesOf(clip.Definition);
        Assert.NotEqual(before, transposed);
        Assert.Equal(before.Count, transposed.Count);
        main.UndoCommand.Execute(null);
        main.RondoConductor.UpdateIfNeeded();
        Assert.Equal(before, notesOf(clip.Definition));
    }

    [Fact]
    public void KickRule_MakesRoom_AndCyclesAreRefused()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        RondoRuleViewModel kickRule = main.Rondo.Rules[0];
        Assert.Contains(clip.Definition.Notes, note => Math.Abs(note.StartBeat % 2.0) < 1e-9);
        kickRule.IsEnabled = true;
        Assert.DoesNotContain(clip.Definition.Notes, note => Math.Abs(note.StartBeat % 2.0) < 1e-9);

        // Die Pad-Spur bekommt einen Rondo-Clip; sie darf nicht zurück auf eine Spur hören, die schon auf sie hört.
        Guid lead = clip.Track.Runtime.Definition.Identifier;
        TrackDefinition pad = main.Tracks.First(track => track.Name == "Pad").Runtime.Definition;
        main.Rondo.edit(pattern => pattern.Rules[0].SourceTrackIdentifier = pad.Identifier, "Edit_RondoRule");
        Assert.True(main.RondoConductor.WouldCreateCycle(pad.Identifier, lead));
        Assert.False(main.RondoConductor.WouldCreateCycle(lead, main.Tracks[0].Runtime.Definition.Identifier));
        Assert.True(main.RondoConductor.WouldCreateCycle(lead, lead));
    }

    [Fact]
    public void EditingNotesByHand_TurnsTheClipIntoNotes_AndUndoBringsThePatternBack()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        main.OpenClipInEditor(clip);
        main.PianoRoll.AddNoteAt(1.0, 64);
        main.PianoRoll.CompleteGesture("Edit_AddNote");
        Assert.False(clip.IsRondo);
        Assert.False(main.Rondo.HasClip);
        main.UndoCommand.Execute(null);
        Assert.True(main.Tracks.First(track => track.Name == "Lead").Clips[0].IsRondo);
    }

    [Fact]
    public void ResizeSplitAndTrim_KeepThePatternRunning()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        List<(double Beat, int Note)> whole = notesOf(clip.Definition);
        TrackViewModel track = clip.Track;
        ClipViewModel back = track.SplitClip(clip, 6.0)!;
        Assert.True(clip.IsRondo && back.IsRondo);
        Assert.Equal(whole.Where(note => note.Beat < 6), notesOf(clip.Definition));
        Assert.Equal(whole.Where(note => note.Beat >= 6).Select(note => (note.Beat - 6, note.Note)), notesOf(back.Definition));

        // Hinten länger ziehen: Das Muster läuft weiter.
        track.BeginClipEdit();
        track.ResizeClip(back, 40);
        track.CommitClipEdit("Edit_ResizeClip");
        Assert.Contains(back.Definition.Notes, note => note.StartBeat > 30);
        Assert.True(back.IsRondo);
    }

    [Fact]
    public void Knob_MovesTogetherBecomeOneUndoStep()
    {
        using MainViewModel main = createMain(out _);
        createRondo(main);
        int steps = main.UndoHistory.UndoCount;
        RondoMacroViewModel density = main.Rondo.Macros[0];
        int notesBefore = main.Rondo.Clip!.Notes.Count;
        for (int move = 1; move <= 20; move++)
        {
            density.Value = 0.5 - (move * 0.02);
        }

        Assert.True(main.Rondo.Clip.Notes.Count < notesBefore);
        Assert.Equal(steps, main.UndoHistory.UndoCount);
        main.Rondo.CommitPendingEdit();
        Assert.Equal(steps + 1, main.UndoHistory.UndoCount);
        main.UndoCommand.Execute(null);
        Assert.Equal(0.5, density.Value);
        Assert.Equal(notesBefore, main.Rondo.Clip!.Notes.Count);
    }

    [Fact]
    public void Variation_TakesOver_AndTheTreeLeadsBack()
    {
        using MainViewModel main = createMain(out _);
        createRondo(main);
        List<(double, int)> original = notesOf(main.Rondo.Clip!);
        RondoVariationViewModel choice = main.Rondo.Variations[3];
        main.Rondo.VariationDistance = 0.8;
        choice.ChooseCommand.Execute(null);
        Assert.NotEqual(original, notesOf(main.Rondo.Clip!));
        Assert.Equal(2, main.Rondo.TreeNodes.Count);
        Assert.True(main.Rondo.TreeNodes[1].IsCurrent);
        main.Rondo.TreeNodes[0].ReturnCommand.Execute(null);
        Assert.Equal(original, notesOf(main.Rondo.Clip!));

        // Von dort eine zweite Linie: eigene Zeile im Stammbaum.
        main.Rondo.Variations[0].ChooseCommand.Execute(null);
        Assert.Equal(3, main.Rondo.TreeNodes.Count);
        Assert.True(main.Rondo.TreeNodes[2].Top > main.Rondo.TreeNodes[1].Top);
        Assert.True(main.Rondo.TreeNodes[2].HasParent);
    }

    [Fact]
    public void WhilePlaying_AVariationWaitsForTheBar()
    {
        using MainViewModel main = createMain(out AudioRecoveryTests.FakeAudioOutputService audio);
        createRondo(main);
        PlaybackEngine engine = audio.Engine!;
        engine.Play();
        float[] block = new float[512 * 2];
        engine.RenderInterleaved(block);
        List<(double, int)> original = notesOf(main.Rondo.Clip!);
        main.Rondo.Tick(0.016, reducesMotion: false);
        main.Rondo.VariationDistance = 0.9;
        main.Rondo.Variations[0].ChooseCommand.Execute(null);
        Assert.True(main.Rondo.Variations[0].IsPending);
        main.Rondo.Tick(0.016, reducesMotion: false);
        Assert.Equal(original, notesOf(main.Rondo.Clip!));
        while (engine.PositionBeats < 4.2)
        {
            engine.RenderInterleaved(block);
        }

        main.Rondo.Tick(0.016, reducesMotion: false);
        Assert.NotEqual(original, notesOf(main.Rondo.Clip!));
        Assert.DoesNotContain(main.Rondo.Variations, variation => variation.IsPending);
    }

    [Fact]
    public void Catch_PutsTheHeardBarsBehindTheClip()
    {
        using MainViewModel main = createMain(out AudioRecoveryTests.FakeAudioOutputService audio);
        ClipViewModel clip = createRondo(main);
        PlaybackEngine engine = audio.Engine!;
        engine.Play();
        float[] block = new float[512 * 2];
        int blockNumber = 0;
        while (engine.PositionBeats < 24.5)
        {
            engine.RenderInterleaved(block);
            if (++blockNumber % 40 == 0)
            {
                // Stockt der Ton, läuft die geschätzte Hörposition kurz voraus und springt danach zurück.
                Thread.Sleep(25);
            }

            main.Rondo.Tick(512.0 / 48_000.0, reducesMotion: false);
        }

        engine.Stop();
        engine.RenderInterleaved(block);
        List<(double Beat, int Note)> expected = [.. notesOf(clip.Definition).Where(note => note.Item1 is >= 8 and < 24).Select(note => (Math.Round(note.Item1 - 8, 6), note.Item2))];
        main.Rondo.CatchCommand.Execute(null);
        ClipViewModel caught = clip.Track.Clips[1];
        Assert.False(caught.IsRondo);
        Assert.Equal(32.0, caught.StartBeat);
        Assert.Equal(16.0, caught.LengthBeats);

        // Die Uhr des Tests ruht zwischen den Bildern: Die Lage darf um einen Block abweichen, Zahl und Folge nicht.
        Assert.Equal(expected.Select(note => note.Note), notesOf(caught.Definition).Select(note => note.Item2));
        Assert.All(expected.Zip(notesOf(caught.Definition)), pair => Assert.Equal(pair.First.Beat, pair.Second.Item1, 0.05));
    }

    [Fact]
    public void Launcher_EditsUndoAndLoopLength()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        LauncherSlotViewModel slot = main.ClipLauncher.Columns.First(column => ReferenceEquals(column.Track, clip.Track)).Slots[0];
        main.Rondo.edit(pattern => pattern.Rings[0].StepCount = 11, "Edit_RondoSteps");
        main.ClipLauncher.SetSlot(slot, clip.Definition, "Edit_LauncherSetClip");
        main.RondoConductor.UpdateIfNeeded();
        MidiClipDefinition slotClip = slot.Definition!.Clip;
        Assert.True(slotClip.IsRondo);
        Assert.Equal([1, 6, 3, 7, 7, 7, 7, 7], slotClip.Rondo!.Pattern.Progression);
        Assert.NotEmpty(slotClip.Notes);

        main.OpenLauncherRondo(clip.Track, 0);
        Assert.True(main.Rondo.IsLauncherClip);
        List<(double, int)> before = notesOf(main.Rondo.Clip!);
        main.Rondo.Macros[1].Value = 0.0;
        main.Rondo.CommitPendingEdit();
        Assert.NotEqual(before, notesOf(slot.Definition!.Clip));
        Assert.True(main.Rondo.HasClip);
        main.UndoCommand.Execute(null);
        main.RondoConductor.UpdateIfNeeded();
        Assert.Equal(before, notesOf(slot.Definition!.Clip));
        Assert.True(main.Rondo.HasClip);

        // Ein kurzer Clip wächst auf vier Durchläufe.
        MidiClipDefinition shortClip = RondoFactory.CreateClip(main.Project, clip.Track.Runtime.Definition, "x", 0, 4);
        main.ClipLauncher.SetSlot(slot, shortClip, "Edit_LauncherSetClip");
        Assert.Equal(16.0, slot.Definition!.Clip.LengthBeats);
    }

    [Fact]
    public void MotionRing_MovesAKnobWhilePlaying()
    {
        using MainViewModel main = createMain(out AudioRecoveryTests.FakeAudioOutputService audio);
        ClipViewModel clip = createRondo(main);
        Assert.NotEmpty(main.Rondo.MotionTargets);
        RondoMotionTargetViewModel target = main.Rondo.MotionTargets.First(candidate => candidate.Identifier == "cutoff");
        target.Drop();
        Assert.True(main.Rondo.MotionTargets.First(candidate => candidate.Identifier == "cutoff").IsSelected);
        PlaybackEngine engine = audio.Engine!;
        engine.AppliesMacrosSynchronously = true;
        engine.Play();
        float[] block = new float[256 * 2];
        HashSet<double> values = [];
        while (engine.PositionBeats < 3)
        {
            engine.RenderInterleaved(block);
            if (clip.Track.Runtime.TryGetAppliedMacro("cutoff", out double value))
            {
                values.Add(Math.Round(value, 2));
            }
        }

        Assert.True(values.Count > 6, values.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        target = main.Rondo.MotionTargets.First(candidate => candidate.Identifier == "cutoff");
        target.ToggleCommand.Execute(null);
        Assert.DoesNotContain(clip.Track.Runtime.MacroAutomations, automation => automation.MacroIdentifier == "cutoff");
    }

    [Fact]
    public void Automation_OfTheBigKnobs_ShapesTheClip()
    {
        using MainViewModel main = createMain(out _);
        ClipViewModel clip = createRondo(main);
        TrackDefinition track = clip.Track.Runtime.Definition;
        track.AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.RondoMacro(RondoMacro.Density),
            Points = [new AutomationPoint { Beat = 0, Value = 0 }, new AutomationPoint { Beat = 32, Value = 1 }],
        });
        main.RondoConductor.Update();
        int early = clip.Definition.Notes.Count(note => note.StartBeat < 8);
        int late = clip.Definition.Notes.Count(note => note.StartBeat >= 24);
        Assert.True(early * 2 < late, $"{early} {late}");
        Assert.True(main.Rondo.Macros[0].IsAutomated);
    }

    [Fact]
    public void TurningAKnobWhilePlaying_LetsNotesRing()
    {
        using MainViewModel main = createMain(out AudioRecoveryTests.FakeAudioOutputService audio);
        createRondo(main);
        PlaybackEngine engine = audio.Engine!;
        engine.Play();
        float[] block = new float[256 * 2];
        for (int blockIndex = 0; blockIndex < 1_500; blockIndex++)
        {
            engine.RenderInterleaved(block);
            if (blockIndex % 3 == 0)
            {
                main.Rondo.Macros[blockIndex % 2].Value = 0.2 + (blockIndex % 60 / 100.0);
            }
        }

        // Nach dem Anhalten klingt nichts nach (keine hängenden Töne).
        engine.Stop();
        for (int blockIndex = 0; blockIndex < 1_500; blockIndex++)
        {
            engine.RenderInterleaved(block);
        }

        Assert.True(block.Max(Math.Abs) < 1e-3f);
    }

    [Fact]
    public void StageDrag_DrawsStepsAndTogglesHits()
    {
        using MainViewModel main = createMain(out _);
        createRondo(main);
        RondoViewModel rondo = main.Rondo;
        rondo.ResizeStage(600, 500);
        double outer = 500 * 0.48 * 0.92;
        bool wasOn = rondo.Pattern.Rings[0].StepAt(0).IsOn;
        Assert.True(rondo.BeginStageDrag(300, 250 - outer));
        rondo.EndStageDrag();
        Assert.NotEqual(wasOn, rondo.Pattern.Rings[0].StepAt(0).IsOn);
        Assert.False(rondo.BeginStageDrag(5, 5));
        Assert.NotEmpty(rondo.BuildStepMenu(300, 250 - outer));

        // Abgewickelt trifft dieselbe Methode die Zeilen.
        rondo.IsUnrolled = true;
        rondo.Tick(0.1, reducesMotion: true);
        Assert.Equal(1.0, rondo.Stage.Morph);
        RondoStageHit? hit = rondo.Stage.HitTest(300, 160);
        Assert.Equal(1, hit?.RingIndex);
    }

    [Fact]
    public void ProjectRebuild_KeepsTheWindowOnItsClip_AndLivePlayIsStored()
    {
        using MainViewModel main = createMain(out _);
        createRondo(main);
        main.Rondo.IsPlayedLive = true;
        Assert.NotNull(main.Rondo.Track!.Runtime.InstrumentNode.LiveSequence);
        main.AddTrack(InstrumentKind.Organ);
        Assert.True(main.Rondo.HasClip);
        Assert.Equal("Lead", main.Rondo.TrackName);
        Assert.True(main.Rondo.IsPlayedLive);
        Assert.NotNull(main.Rondo.Track!.Runtime.InstrumentNode.LiveSequence);
        main.Rondo.IsPlayedLive = false;
        Assert.Null(main.Rondo.Track!.Runtime.InstrumentNode.LiveSequence);
    }

    [Fact]
    public void Texts_ExistInBothLanguages()
    {
        List<string> keys =
        [
            .. RondoPresets.All.Select(preset => "Rondo_Preset_" + preset.Identifier),
            .. Enum.GetNames<RondoPresetKind>().Select(name => "Rondo_PresetKind_" + name),
            .. Enum.GetNames<RondoRingKind>().Where(name => name != "Drum").Select(name => "Rondo_Ring_" + name),
            .. Enum.GetNames<RondoMacro>().SelectMany(name => (string[])["Rondo_Macro_" + name, "Help_Rondo_Macro_" + name, "Edit_RondoMacro_" + name]),
            .. Enum.GetNames<RondoCondition>().Select(name => "Rondo_When_" + name),
            .. Enum.GetNames<RondoAction>().Select(name => "Rondo_Then_" + name),
            .. Enum.GetNames<RondoToneSource>().Select(name => "Rondo_Tones_" + name),
            .. Enum.GetNames<RondoDirection>().Select(name => "Rondo_Direction_" + name),
        ];
        string root = repositoryRoot();
        foreach (string sourceFile in Directory.EnumerateFiles(Path.Combine(root, "src", "AF.Mixer.ViewModels", "Rondo"), "*.cs"))
        {
            keys.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(sourceFile), "\"((?:Rondo|Edit_Rondo|Status_Rondo|Help_Rondo)[A-Za-z_]*[A-Za-z])\"").Select(match => match.Groups[1].Value));
        }

        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            string text = File.ReadAllText(Path.Combine(root, "src", "AF.Mixer.App", "Resources", file));
            Assert.Empty(keys.Distinct().Where(key => !text.Contains("name=\"" + key + "\"", StringComparison.Ordinal)));
        }
    }

    private static string repositoryRoot()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
        {
            string sibling = Path.Combine(folder, "af.mixer");
            folder = File.Exists(Path.Combine(sibling, "src", "AF.Mixer.App", "Resources", "Strings.resx")) ? sibling : Path.GetDirectoryName(folder);
        }

        return folder ?? throw new InvalidOperationException("Repository not found.");
    }
}
