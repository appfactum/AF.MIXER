using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Playground;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Spielplatz: Startaufstellung, Plätze, Sequenz-Editor, Fangen, Szenen, Neuaufbau und Mitschnitt-Spur.</summary>
public sealed class PlaygroundViewModelTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 512;

    /// <summary>Spielplatz mit eigener Engine (ohne Hauptfenster).</summary>
    private sealed class Stage : IDisposable
    {
        public Stage()
        {
            Project = new ProjectDocument { TempoBeatsPerMinute = 120.0 };
            Engine = new PlaybackEngine(Project);
            Engine.Prepare(SampleRate, BlockSize);
            Playground = new PlaygroundViewModel(new PlaygroundContext
            {
                Localization = new AudioRecoveryTests.KeyEchoLocalization(),
                Engine = () => Engine,
                Project = () => Project,
                MarkChanged = () => ChangeCount++,
                ShowStatus = text => Status = text,
                ToggleRecording = () => RecordingToggles++,
                IsRecording = () => false,
                SaveRetroClip = (left, _, _) => RetroFrames = left.Length,
                SaveLoop = (_, clip) => SavedLoops.Add(clip),
            });
            Playground.Load();
        }

        public ProjectDocument Project { get; }

        public PlaybackEngine Engine { get; set; }

        public PlaygroundViewModel Playground { get; }

        public int ChangeCount { get; private set; }

        public string Status { get; private set; } = string.Empty;

        public int RecordingToggles { get; private set; }

        public int RetroFrames { get; private set; }

        public List<MidiClipDefinition> SavedLoops { get; } = [];

        /// <summary>Lässt die Engine (Transport steht, freie Uhr) eine Zeit lang laufen.</summary>
        public void Run(double seconds)
        {
            float[] buffer = new float[BlockSize * 2];
            int blocks = (int)Math.Ceiling(seconds * SampleRate / BlockSize);
            for (int blockIndex = 0; blockIndex < blocks; blockIndex++)
            {
                Engine.RenderInterleaved(buffer);
            }

            Playground.RefreshLive();
        }

        public void Dispose() => Engine.Dispose();
    }

    [Fact]
    public void OpeningThePlayground_PlacesAStarterBand_WithScenes_AndAttachesItToTheEngine()
    {
        using Stage stage = new();
        Assert.Empty(stage.Playground.Bodies);
        stage.Playground.IsActive = true;
        Assert.True(stage.Playground.Bodies.Count >= 4);
        Assert.Equal(2, stage.Playground.Scenes.Count);
        Assert.Equal(stage.Playground.Bodies.Count, stage.Engine.Playground.Bodies.Count);
        Assert.Equal(stage.Playground.Bodies.Count, stage.Project.Playground.Bodies.Count);
        Assert.All(stage.Project.Playground.Bodies, body => Assert.Equal(PlaygroundDefinition.SlotCount, body.Slots.Count));
        Assert.NotNull(stage.Playground.SelectedBody);
        Assert.Equal(15, stage.Playground.Keys.Count);

        // Zweites Öffnen legt nichts nach.
        stage.Playground.IsActive = false;
        stage.Playground.IsActive = true;
        Assert.Equal(stage.Project.Playground.Bodies.Count, stage.Playground.Bodies.Count);
    }

    [Fact]
    public void OpeningIsSilent_AStartedSceneSoundsAfterTheNextBar()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        Assert.DoesNotContain(stage.Playground.Bodies, body => body.Definition.Slots.Any(slot => slot.IsActive));
        stage.Playground.StartScene(1);
        Assert.Contains(stage.Playground.Bodies, body => body.Definition.Slots.Any(slot => slot.IsActive));
        stage.Run(4.5);
        // Pegel der Klangkörper (aus dem letzten Bild) und der Spielplatz-Ausgang.
        double level = stage.Playground.Bodies.Max(body => body.Level);
        Assert.True(level > 0.001, $"level {level}");
        Assert.Contains(stage.Playground.Bodies, body => body.IsSounding);
    }

    [Fact]
    public void Slots_AtMostThreePlayPerBody()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Pads)!;
        for (int slotIndex = 0; slotIndex < 5; slotIndex++)
        {
            body.Slots[slotIndex].Definition.Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 36, Velocity = 0.8 }];
            body.Slots[slotIndex].Definition.Source = PlaygroundSlotSource.Drawn;
            body.Slots[slotIndex].Definition.IsActive = false;
        }

        for (int slotIndex = 0; slotIndex < 5; slotIndex++)
        {
            stage.Playground.ToggleSlot(body.Slots[slotIndex], exclusive: false);
        }

        Assert.Equal(PlaygroundDefinition.MaximumActiveSlots, body.Definition.Slots.Count(slot => slot.IsActive));
        Assert.Equal("Play_TooManySlots", stage.Status);

        // Umschalt+Klick: nur dieser Platz.
        stage.Playground.ToggleSlot(body.Slots[4], exclusive: true);
        Assert.Equal<int[]>([4], [.. body.Definition.Slots.Select((slot, index) => (slot, index)).Where(pair => pair.slot.IsActive).Select(pair => pair.index)]);
    }

    [Fact]
    public void Sequence_TogglesNotes_ChangesLength_AndUndoes()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.MonoSynth)!;
        stage.Playground.SelectedBody = body;
        PlaygroundSlotViewModel slot = body.Slots[7];
        stage.Playground.EditSlot(slot);
        PlaygroundSequenceViewModel sequence = stage.Playground.Sequence;
        Assert.Same(slot, sequence.Slot);
        Assert.True(slot.IsEditing);
        Assert.NotEmpty(sequence.Rows);
        Assert.All(sequence.Rows, row => Assert.True(row.IsInScale));

        sequence.Toggle(2, 4);
        sequence.Toggle(3, 8);
        Assert.Equal(2, slot.Definition.Notes.Count);
        Assert.Equal(PlaygroundSlotSource.Drawn, slot.Definition.Source);
        Assert.Equal(1.0, slot.Definition.Notes.Min(note => note.StartBeat), 6);
        Assert.Equal(sequence.Rows[2].NoteNumber, slot.Definition.Notes.OrderBy(note => note.StartBeat).First().NoteNumber);
        Assert.Equal(2, sequence.Notes.Count);

        // Erneut auf dieselbe Zelle: die Note geht wieder weg.
        sequence.Toggle(3, 8);
        Assert.Single(slot.Definition.Notes);

        sequence.Bars = 2;
        Assert.Equal(2, slot.Definition.Bars);
        Assert.Equal(32, sequence.StepCount);
        sequence.Stretch(2.0);
        Assert.Equal(4, slot.Definition.Bars);
        Assert.Equal(2.0, slot.Definition.Notes[0].StartBeat, 6);

        sequence.Undo();
        Assert.Equal(2, slot.Definition.Bars);
        sequence.Undo();
        sequence.Undo();
        Assert.Equal(2, slot.Definition.Notes.Count);

        // Wahrscheinlichkeit und Gleiten.
        PlaygroundSequenceNoteViewModel first = sequence.Notes[0];
        sequence.CycleProbability(first);
        Assert.Equal(0.75, slot.Definition.Notes.OrderBy(note => note.StartBeat).First().Probability, 6);
        sequence.ToggleGlide(sequence.Notes[0]);
        Assert.True(slot.Definition.Notes.OrderBy(note => note.StartBeat).First().Glides);
    }

    [Fact]
    public void Sequence_ForDrums_ShowsDrumRows()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Pads)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.EditSlot(body.Slots[6]);
        Assert.Equal(PlaygroundMusic.DrumVoices.Count, stage.Playground.Sequence.Rows.Count);
        Assert.Equal(36, stage.Playground.Sequence.Rows[0].NoteNumber);
    }

    [Fact]
    public void Capture_TurnsTheLastPlayedBarsIntoALoop()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Keys)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.CaptureBars = 1;
        stage.Run(2.0);

        // Takt 2 (ab 2 s bei 120 BPM): zwei Noten auf Schlag 1 und 3.
        stage.Playground.HandleExternalNote(true, 60, 0.8);
        stage.Run(0.25);
        stage.Playground.HandleExternalNote(false, 60, 0);
        stage.Run(0.75);
        stage.Playground.HandleExternalNote(true, 64, 0.8);
        stage.Run(0.25);
        stage.Playground.HandleExternalNote(false, 64, 0);
        stage.Run(0.8);

        int filledBefore = body.Definition.Slots.Count(slot => slot.HasLoop);
        stage.Playground.Capture();
        PlaygroundSlotDefinition captured = body.Definition.Slots.First(slot => slot.Source == PlaygroundSlotSource.Captured);
        Assert.Equal(filledBefore + 1, body.Definition.Slots.Count(slot => slot.HasLoop));
        Assert.Equal(1, captured.Bars);
        Assert.Equal<int[]>([60, 64], [.. captured.Notes.Select(note => note.NoteNumber)]);
        Assert.InRange(captured.Notes[0].StartBeat, 0.0, 0.1);
        Assert.InRange(captured.Notes[1].StartBeat, 1.8, 2.2);
        Assert.True(captured.IsActive);
    }

    [Fact]
    public void Scenes_RememberActiveSlots_AndRestoreThem()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        stage.Playground.StartScene(1);
        PlaygroundBodyViewModel body = stage.Playground.Bodies[0];
        int[] before = [.. body.Definition.Slots.Select((slot, index) => (slot, index)).Where(pair => pair.slot.IsActive).Select(pair => pair.index)];
        stage.Playground.SaveScene();
        Assert.Equal(3, stage.Playground.Scenes.Count);

        foreach (PlaygroundSlotViewModel slot in body.Slots.Where(slot => slot.Definition.IsActive).ToList())
        {
            stage.Playground.ToggleSlot(slot, exclusive: false);
        }

        Assert.DoesNotContain(body.Definition.Slots, slot => slot.IsActive);
        stage.Playground.StartScene(2);
        Assert.Equal<int[]>(before, [.. body.Definition.Slots.Select((slot, index) => (slot, index)).Where(pair => pair.slot.IsActive).Select(pair => pair.index)]);
        Assert.Equal(2, stage.Project.Playground.CurrentSceneIndex);
    }

    [Fact]
    public void Energy_SwitchesSlotsWithAThreshold()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Pads)!;
        PlaygroundSlotDefinition definition = body.Slots[0].Definition;
        definition.Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 42, Velocity = 0.8 }];
        definition.Source = PlaygroundSlotSource.Drawn;
        definition.EnergyThreshold = 0.7;
        definition.IsActive = false;
        stage.Playground.ToggleSlot(body.Slots[0], exclusive: false);
        stage.Playground.Energy = 0.5;
        Assert.Equal(0, body.Runtime!.DesiredMask & 1);
        stage.Playground.Energy = 0.8;
        Assert.Equal(1, body.Runtime!.DesiredMask & 1);
    }

    [Fact]
    public void EngineRebuild_KeepsBodiesAndRunningSlots()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        stage.Playground.StartScene(1);
        stage.Run(2.5);
        PlaygroundBodyViewModel body = stage.Playground.Bodies.First(candidate => candidate.Runtime!.ActiveMask != 0);
        int mask = body.Runtime!.ActiveMask;
        double beat = stage.Engine.Playground.CurrentBeat;

        // Neue Engine wie nach einer Strukturänderung.
        using PlaybackEngine rebuilt = new(stage.Project);
        rebuilt.Prepare(SampleRate, BlockSize);
        PlaybackEngine previous = stage.Engine;
        PlaygroundViewModel playground = stage.Playground;
        stage.Engine = rebuilt;
        playground.Load();
        PlaygroundBodyViewModel again = playground.Bodies.First(candidate => candidate.Identifier == body.Identifier);
        Assert.NotSame(body, again);
        Assert.Equal(mask, again.Runtime!.ActiveMask);
        Assert.Equal(playground.Bodies.Count, rebuilt.Playground.Bodies.Count);
        float[] buffer = new float[BlockSize * 2];
        rebuilt.RenderInterleaved(buffer);
        Assert.InRange(rebuilt.Playground.CurrentBeat, beat, beat + 0.1);
        Assert.NotNull(rebuilt.FindInputSource(new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground }.SourceKey()));
        previous.Dispose();
    }

    [Fact]
    public void Definition_SurvivesSaveAndLoad()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        string json = ProjectSerializer.ToJson(stage.Project);
        ProjectDocument loaded = ProjectSerializer.FromJson(json);
        Assert.Equal(stage.Project.Playground.Bodies.Count, loaded.Playground.Bodies.Count);
        Assert.Equal(stage.Project.Playground.Scenes.Count, loaded.Playground.Scenes.Count);
        PlaygroundBodyDefinition first = stage.Project.Playground.Bodies[0];
        PlaygroundBodyDefinition loadedFirst = loaded.Playground.Bodies[0];
        Assert.Equal(first.Identifier, loadedFirst.Identifier);
        Assert.Equal(first.Slots.Count(slot => slot.HasLoop), loadedFirst.Slots.Count(slot => slot.HasLoop));
        Assert.Equal(first.Slots[0].Notes.Count, loadedFirst.Slots[0].Notes.Count);
    }

    [Fact]
    public void LoopFromTheBrowser_FillsTheNextFreeSlot_OnlyOnAMatchingBodyWithRoom()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel drums = stage.Playground.AddBody(InstrumentKind.Pads)!;
        PlaygroundBodyViewModel keys = stage.Playground.AddBody(InstrumentKind.Keys)!;
        GeneratedLoopDefinition drumLoop = LoopLibrary.All.First(loop => loop.InstrumentKind.IsDrumKit() && loop.SourceFilePath is null);
        GeneratedLoopDefinition keysLoop = LoopLibrary.All.First(loop => !loop.InstrumentKind.IsDrumKit() && loop.SourceFilePath is null);

        Assert.True(PlaygroundViewModel.CanAcceptLoop(drums, drumLoop));
        Assert.False(PlaygroundViewModel.CanAcceptLoop(keys, drumLoop));
        Assert.False(PlaygroundViewModel.CanAcceptLoop(drums, keysLoop));
        Assert.Null(stage.Playground.DropLoop(keys, drumLoop));

        // Ein neuer Körper bringt schon einen Loop mit; der gezogene kommt in den nächsten freien Platz.
        PlaygroundSlotViewModel expected = keys.Slots.First(slot => slot.IsEmpty);
        PlaygroundSlotViewModel? first = stage.Playground.DropLoop(keys, keysLoop);
        Assert.Same(expected, first);
        Assert.True(expected.HasLoop);
        Assert.True(expected.Definition.IsActive);
        Assert.Equal(PlaygroundSlotSource.Library, expected.Definition.Source);
        Assert.Same(keys, stage.Playground.SelectedBody);

        // Alle Plätze voll: kein Ablageziel mehr.
        while (keys.Slots.Any(slot => slot.IsEmpty))
        {
            Assert.NotNull(stage.Playground.DropLoop(keys, keysLoop));
        }

        Assert.Equal(PlaygroundDefinition.MaximumActiveSlots, keys.Definition.Slots.Count(slot => slot.IsActive));
        Assert.False(PlaygroundViewModel.CanAcceptLoop(keys, keysLoop));
        Assert.Null(stage.Playground.DropLoop(keys, keysLoop));

        // Auf eine Karte gezogen: genau dieser Platz (ersetzt den Inhalt).
        Assert.Same(keys.Slots[5], stage.Playground.DropLoop(keys, keysLoop, keys.Slots[5]));

        // Alle Loops leeren.
        stage.Playground.ClearAllSlots(keys);
        Assert.DoesNotContain(keys.Definition.Slots, slot => slot.HasLoop);
        Assert.True(PlaygroundViewModel.CanAcceptLoop(keys, keysLoop));
    }

    [Fact]
    public void SlotCards_MoveAndCopy()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Pads)!;
        body.Slots[0].Definition.Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 36, Velocity = 0.8 }];
        body.Slots[0].Definition.Name = "A";
        body.Slots[0].Definition.Source = PlaygroundSlotSource.Drawn;

        stage.Playground.MoveSlot(body.Slots[0], body.Slots[3], isCopy: false);
        Assert.False(body.Slots[0].HasLoop);
        Assert.Equal("A", body.Definition.Slots[3].Name);

        stage.Playground.MoveSlot(body.Slots[3], body.Slots[4], isCopy: true);
        Assert.Equal("A", body.Definition.Slots[3].Name);
        Assert.Equal("A", body.Definition.Slots[4].Name);
        Assert.Equal(PlaygroundSlotSource.Copied, body.Definition.Slots[4].Source);
        Assert.NotSame(body.Definition.Slots[3].Notes, body.Definition.Slots[4].Notes);
    }

    [Fact]
    public void SaveToMyLoops_HandsTheLoopToTheBrowser_AndPanelHeightIsKept()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        PlaygroundSlotViewModel slot = stage.Playground.Bodies[0].Slots[0];
        stage.Playground.SaveToMyLoops(slot);
        MidiClipDefinition saved = Assert.Single(stage.SavedLoops);
        Assert.Equal(slot.Definition.Notes.Count, saved.Notes.Count);
        Assert.Equal(slot.Definition.LengthBeats, saved.LengthBeats, 6);

        stage.Playground.PanelHeight = 420;
        Assert.Equal(420, stage.Project.Playground.PanelHeight, 6);
        stage.Playground.PanelHeight = 20;
        Assert.Equal(160, stage.Playground.PanelHeight, 6);
        Assert.Equal(160, stage.Project.Playground.Clone().PanelHeight, 6);
    }

    [Fact]
    public void Sequence_ShowsOneOctaveOfTheKey_WithTheRootNamed()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Keys)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.EditSlot(body.Slots[7]);
        PlaygroundSequenceViewModel sequence = stage.Playground.Sequence;
        Assert.Equal(8, sequence.Rows.Count);
        Assert.True(sequence.Rows[^1].Name.EndsWith("Play_SeqRoot", StringComparison.Ordinal));
        Assert.True(sequence.Rows[^1].IsRoot);
        Assert.True(sequence.Rows[0].IsRoot);
        Assert.False(sequence.Rows[0].Name.Contains("Play_SeqRoot", StringComparison.Ordinal));
    }

    [Fact]
    public void InstrumentPanel_SelectsTheBody()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        PlaygroundBodyViewModel body = stage.Playground.Bodies[2];
        stage.Playground.ShowInstrumentCommand.Execute(body);
        Assert.True(stage.Playground.IsInstrumentPanelOpen);
        Assert.Same(body, stage.Playground.SelectedBody);
        stage.Playground.CloseInstrumentPanelCommand.Execute(null);
        Assert.False(stage.Playground.IsInstrumentPanelOpen);
    }

    [Fact]
    public void Keyboard_PlaysTheStage()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        PlaygroundViewModel playground = stage.Playground;
        PlaygroundBodyViewModel first = playground.SelectedBody!;

        // Y … K spielen die Spielfläche, Wiederholungen schlagen nicht neu an.
        Assert.True(playground.HandleKeyDown("Y", false, false, false));
        Assert.True(playground.Keys[0].IsPressed);
        Assert.True(playground.HandleKeyDown("Y", false, false, true));
        Assert.True(playground.HandleKeyUp("Y"));
        Assert.False(playground.Keys[0].IsPressed);

        // Tab wechselt den Körper, Umschalt+Tab zurück.
        Assert.True(playground.HandleKeyDown("Tab", false, false, false));
        Assert.NotSame(first, playground.SelectedBody);
        playground.HandleKeyDown("Tab", true, false, false);
        Assert.Same(first, playground.SelectedBody);

        // F1 schaltet Platz 1 (belegt in der Startaufstellung).
        Assert.True(first.Slots[0].HasLoop);
        playground.HandleKeyDown("F1", false, false, false);
        Assert.True(first.Definition.Slots[0].IsActive);
        playground.HandleKeyDown("F1", false, false, false);
        Assert.False(first.Definition.Slots[0].IsActive);

        // 2 startet Szene 2, Bild auf hebt die Energie, Halten baut auf, Loslassen ist der Drop.
        // Die Szene beginnt am nächsten Takt.
        playground.HandleKeyDown("D2", false, false, false);
        stage.Run(2.2);
        Assert.Equal(1, stage.Project.Playground.CurrentSceneIndex);
        double energy = playground.Energy;
        playground.HandleKeyDown("PageUp", false, false, false);
        Assert.Equal(energy + 0.1, playground.Energy, 6);
        playground.HandleKeyDown("PageUp", false, false, true);
        Assert.True(playground.IsBuildingUp);
        playground.HandleKeyUp("PageUp");
        Assert.False(playground.IsBuildingUp);

        // Strg+R: Mitschnitt; andere Strg-Kürzel bleiben dem Hauptfenster.
        Assert.True(playground.HandleKeyDown("R", false, true, false));
        Assert.Equal(1, stage.RecordingToggles);
        Assert.False(playground.HandleKeyDown("S", false, true, false));
        Assert.False(playground.HandleKeyDown("Q", false, false, false));
    }

    [Fact]
    public void Keyboard_EditsTheSequenceWithArrowsAndEnter()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Pads)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.EditSlot(body.Slots[5]);
        Assert.Equal(PlaygroundTab.Sequence, stage.Playground.SelectedTab);
        PlaygroundSequenceViewModel sequence = stage.Playground.Sequence;
        stage.Playground.HandleKeyDown("Down", false, false, false);
        stage.Playground.HandleKeyDown("Right", false, false, false);
        stage.Playground.HandleKeyDown("Right", false, false, false);
        Assert.Equal((1, 2), (sequence.CursorRow, sequence.CursorStep));
        stage.Playground.HandleKeyDown("Enter", false, false, false);
        Assert.Single(body.Slots[5].Definition.Notes);
        Assert.Equal(0.5, body.Slots[5].Definition.Notes[0].StartBeat, 6);
        stage.Playground.HandleKeyDown("Right", true, false, false);
        Assert.Equal(0.5, body.Slots[5].Definition.Notes[0].LengthBeats, 6);
        stage.Playground.HandleKeyDown("Delete", false, false, false);
        Assert.Empty(body.Slots[5].Definition.Notes);
        stage.Playground.HandleKeyDown("Z", false, true, false);
        Assert.Single(body.Slots[5].Definition.Notes);
    }

    [Fact]
    public void MainWindow_ShowsThePlayground_AndRoutesMidiThere()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.False(main.IsPlaygroundActive);
        main.ShowPlaygroundCommand.Execute(null);
        Assert.True(main.IsPlaygroundActive);
        Assert.True(main.Playground.IsActive);
        Assert.NotEmpty(main.Playground.Bodies);

        // Eine Spur dazu baut die Engine neu – der Spielplatz hängt danach wieder dran.
        int bodies = main.Playground.Bodies.Count;
        main.AddAudioTrack();
        Assert.Equal(bodies, main.Playground.Bodies.Count);
        Assert.All(main.Playground.Bodies, body => Assert.NotNull(body.Runtime));

        main.ShowArrangementCommand.Execute(null);
        Assert.False(main.Playground.IsActive);
    }

    [Fact]
    public void Recording_CreatesThePlaygroundTrack_WithThePlaygroundAsSource()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.ShowPlaygroundCommand.Execute(null);
        int before = main.Tracks.Count;
        main.Playground.ToggleRecordingCommand.Execute(null);
        Assert.Equal(before + 1, main.Tracks.Count);
        TrackViewModel track = main.Tracks.Single(candidate => candidate.RecordingSource.Kind == RecordingSourceKind.Playground);
        Assert.True(track.IsAudioTrack);
        Assert.True(track.IsRecordArmed);
        Assert.True(track.Runtime.Definition.IsAudioInputStereo);
        Assert.Equal("Play_TrackName", track.Name);
        Assert.DoesNotContain(main.Tracks, other => other.IsRecordArmed && !ReferenceEquals(other, track));
    }
}
