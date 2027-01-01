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
    public void Sequence_EditsTheSlotInThePianoRoll_AndUndoes()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.MonoSynth)!;
        stage.Playground.SelectedBody = body;
        PlaygroundSlotViewModel slot = body.Slots[7];
        stage.Playground.EditSlot(slot);
        PlaygroundSequenceViewModel sequence = stage.Playground.Sequence;
        PianoRollViewModel pianoRoll = sequence.PianoRoll;
        Assert.Same(slot, sequence.Slot);
        Assert.True(slot.IsEditing);
        Assert.True(pianoRoll.HasClip);
        Assert.True(pianoRoll.IsExternalClip);
        Assert.False(pianoRoll.IsDrumTrack);
        Assert.Equal(body.ColorResourceKey, pianoRoll.ColorResourceKey);
        Assert.Equal(sequence.Title, pianoRoll.Title);
        Assert.Equal(4.0, pianoRoll.ClipLengthBeats, 6);

        // Note in der Piano-Roll setzen: nach dem Abschluss liegt sie im Platz, der Platz heißt „gezeichnet“.
        pianoRoll.AddNoteAt(1.0, 60);
        Assert.Empty(slot.Definition.Notes);
        pianoRoll.CompleteGesture("Edit_AddNote");
        Assert.Single(slot.Definition.Notes);
        Assert.Equal(1.0, slot.Definition.Notes[0].StartBeat, 6);
        Assert.Equal(60, slot.Definition.Notes[0].NoteNumber);
        Assert.Equal(PlaygroundSlotSource.Drawn, slot.Definition.Source);

        // Note hinter dem Ende: fällt weg – der Loop wird nie von allein länger.
        pianoRoll.AddNoteAt(5.0, 62);
        pianoRoll.CompleteGesture("Edit_AddNote");
        Assert.Equal(1, slot.Definition.Bars);
        Assert.Single(slot.Definition.Notes);
        Assert.Equal(4.0, pianoRoll.ClipLengthBeats, 6);

        // Länge im Kopf ändern lädt die Piano-Roll neu; dann passt die Note in den zweiten Takt.
        sequence.Bars = 2;
        Assert.Equal(8.0, pianoRoll.ClipLengthBeats, 6);
        pianoRoll.AddNoteAt(5.0, 62);
        pianoRoll.CompleteGesture("Edit_AddNote");
        Assert.Equal(2, slot.Definition.Notes.Count);
        sequence.Bars = 4;
        Assert.Equal(16.0, pianoRoll.ClipLengthBeats, 6);

        // Rückgängig stellt die Zustände davor her.
        sequence.Undo();
        Assert.Equal(2, slot.Definition.Bars);
        Assert.Equal(8.0, pianoRoll.ClipLengthBeats, 6);
        sequence.Undo();
        Assert.Single(slot.Definition.Notes);
        Assert.Single(pianoRoll.Notes);
        sequence.Undo();
        Assert.Equal(1, slot.Definition.Bars);

        // Werkzeuge der Sequenz wirken auf Platz und Piano-Roll.
        sequence.Stretch(2.0);
        Assert.Equal(2, slot.Definition.Bars);
        Assert.Equal(2.0, slot.Definition.Notes[0].StartBeat, 6);
        Assert.Equal(2.0, pianoRoll.Notes[0].StartBeat, 6);

        // Anderer Platz: der vorige ist nicht mehr in Bearbeitung.
        stage.Playground.EditSlot(body.Slots[6]);
        Assert.Same(body.Slots[6], sequence.Slot);
        Assert.False(body.Slots[7].IsEditing);
    }

    [Fact]
    public void Sequence_ForDrums_ShowsDrumNames()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Pads)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.EditSlot(body.Slots[6]);
        PianoRollViewModel pianoRoll = stage.Playground.Sequence.PianoRoll;
        Assert.True(pianoRoll.IsDrumTrack);
        Assert.False(string.IsNullOrEmpty(pianoRoll.NoteLabel(36)));
        Assert.True(pianoRoll.IsInScale(38));
    }

    [Fact]
    public void Sequence_ShowsTheDrumEditorOnlyForDrums_WithSwingAndSolo()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel keys = stage.Playground.AddBody(InstrumentKind.Keys)!;
        stage.Playground.SelectedBody = keys;
        stage.Playground.EditSlot(keys.Slots[0]);
        Assert.False(stage.Playground.Sequence.IsDrumBody);
        Assert.False(stage.Playground.Sequence.DrumEditor.IsActive);

        // Melodie: die Klaviatur der Piano-Roll zeigt Noten, keine Drum-Namen.
        Assert.False(stage.Playground.Sequence.PianoRoll.IsDrumTrack);
        Assert.All(Enumerable.Range(35, 47), note => Assert.Null(stage.Playground.Sequence.PianoRoll.NoteLabel(note)));

        PlaygroundBodyViewModel drums = stage.Playground.AddBody(InstrumentKind.Pads)!;
        stage.Playground.SelectedBody = drums;
        stage.Playground.EditSlot(drums.Slots[0]);
        AF.Mixer.ViewModels.Drums.DrumEditorViewModel drumEditor = stage.Playground.Sequence.DrumEditor;
        Assert.True(stage.Playground.Sequence.IsDrumBody);
        Assert.True(drumEditor.IsActive);
        Assert.NotEmpty(drumEditor.Rows);

        // Swing des Drum-Editors landet als Anteil einer Sechzehntel im Platz.
        drumEditor.SwingPercent = 62;
        Assert.Equal(0.24, drums.Slots[0].Definition.Swing, 6);
        Assert.Equal(62, drumEditor.SwingPercent, 6);

        // Solo einer Zeile wirkt auf das Pattern des Platzes.
        AF.Mixer.ViewModels.Drums.DrumRowViewModel row = drumEditor.Rows[0];
        row.ToggleSoloCommand.Execute(null);
        Assert.Contains(row.NoteNumber, drums.Slots[0].Definition.SoloNoteNumbers);
        AF.Mixer.Engine.Playground.PlaygroundPattern pattern = new(drums.Slots[0].Definition);
        Assert.All(pattern.Notes, note => Assert.Equal(row.NoteNumber, note.NoteNumber));
        row.ToggleSoloCommand.Execute(null);

        // Leuchtendes Feld unter der Maus: Der Platz spielt den Schlag mit, seine Noten bleiben.
        drumEditor.ShowsHints = true;
        AF.Mixer.ViewModels.Drums.DrumHint hint = drumEditor.Hints.First();
        int noteCount = drums.Slots[0].Definition.Notes.Count;
        drumEditor.TryHintAt(drumEditor.Rows.IndexOf(drumEditor.Rows.Single(candidate => candidate.NoteNumber == hint.NoteNumber)), hint.Step);
        Assert.Equal(hint.NoteNumber, Assert.Single(drums.Slots[0].Definition.TrialNotes!).NoteNumber);
        Assert.Equal(noteCount, drums.Slots[0].Definition.Notes.Count);
        drumEditor.EndHintTrial();
        Assert.Null(drums.Slots[0].Definition.TrialNotes);
    }

    /// <summary>Eigene Spurlängen aus dem Drum-Editor bleiben im Platz, füllen eine neue Länge und lassen sich rückgängig machen.</summary>
    [Fact]
    public void Sequence_KeepsDrumRowsWithTheirOwnLength()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel drums = stage.Playground.AddBody(InstrumentKind.Pads)!;
        stage.Playground.SelectedBody = drums;
        stage.Playground.EditSlot(drums.Slots[4]);
        PlaygroundSequenceViewModel sequence = stage.Playground.Sequence;
        sequence.Clear();
        sequence.Bars = 2;
        PlaygroundSlotDefinition definition = drums.Slots[4].Definition;
        int kickRow = sequence.DrumEditor.Rows.IndexOf(sequence.DrumEditor.Rows.First(row => row.NoteNumber == 36));
        sequence.DrumEditor.BeginPaint(kickRow, 2, erase: false);
        sequence.DrumEditor.EndPaint();
        int[] hits() => [.. definition.Notes.Where(note => note.NoteNumber == 36).Select(note => (int)Math.Round(note.StartBeat * 4)).Order()];

        sequence.DrumEditor.SetRowLength(sequence.DrumEditor.Rows[kickRow], 4);
        Assert.Equal([2, 18], hits());
        Assert.NotNull(definition.DrumLanes);
        sequence.Bars = 4;
        Assert.Equal([2, 18, 34, 50], hits());
        Assert.NotNull(sequence.PianoRoll.Clip!.Definition.DrumLanes);
        sequence.Undo();
        Assert.Equal([2, 18], hits());
        Assert.NotNull(definition.DrumLanes);
        sequence.Undo();
        Assert.Equal([2], hits());
        Assert.Null(definition.DrumLanes);
    }

    [Fact]
    public void Sequence_NeverGrowsTheLoop_WhenANoteReachesTheEnd()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Keys)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.EditSlot(body.Slots[4]);
        stage.Playground.Sequence.Bars = 2;
        PianoRollViewModel pianoRoll = stage.Playground.Sequence.PianoRoll;

        // Die letzte Sechzehntel mit einer halben Schlag langen Note: ragt über das Ende hinaus.
        pianoRoll.AddNoteAt(7.75, 60);
        pianoRoll.CompleteGesture("Edit_AddNote");
        PlaygroundSlotDefinition definition = body.Slots[4].Definition;
        Assert.Equal(2, definition.Bars);
        Assert.Equal(8.0, pianoRoll.ClipLengthBeats, 6);
        Assert.All(definition.Notes, note => Assert.True(note.StartBeat + note.LengthBeats <= 8.0 + 1e-9));
        Assert.Contains(definition.Notes, note => note.NoteNumber == 60 && Math.Abs(note.StartBeat - 7.75) < 1e-9);
    }

    [Fact]
    public void BrowserWidth_IsClamped_Stored_AndZeroWhenHidden()
    {
        using Stage stage = new();
        PlaygroundViewModel playground = stage.Playground;
        Assert.Equal(300.0, playground.BrowserColumnWidth);
        playground.BrowserColumnWidth = 420.0;
        Assert.Equal(420.0, playground.BrowserWidth);
        playground.BrowserColumnWidth = 5_000.0;
        Assert.Equal(640.0, playground.BrowserWidth);
        playground.BrowserWidth = 10.0;
        Assert.Equal(220.0, playground.BrowserWidth);

        // Ausgeblendet: Spalte 0, die gemerkte Breite bleibt und kommt beim Einblenden zurück.
        playground.IsBrowserVisible = false;
        Assert.Equal(0.0, playground.BrowserColumnWidth);
        playground.BrowserColumnWidth = 0.0;
        Assert.Equal(220.0, playground.BrowserWidth);
        playground.IsBrowserVisible = true;
        Assert.Equal(220.0, playground.BrowserColumnWidth);
        Assert.Equal(220.0, playground.Definition.Clone().BrowserWidth);
    }

    [Fact]
    public void Keyboard_EditsThePianoRollSelection()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Keys)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.EditSlot(body.Slots[5]);
        PianoRollViewModel pianoRoll = stage.Playground.Sequence.PianoRoll;
        pianoRoll.AddNoteAt(0.0, 60);
        pianoRoll.CompleteGesture("Edit_AddNote");
        Assert.True(stage.Playground.HandleKeyDown("A", false, true, false));
        Assert.True(stage.Playground.HandleKeyDown("Up", false, false, false));
        Assert.Equal(61, body.Slots[5].Definition.Notes[0].NoteNumber);
        Assert.True(stage.Playground.HandleKeyDown("Up", true, false, false));
        Assert.Equal(73, body.Slots[5].Definition.Notes[0].NoteNumber);
        Assert.True(stage.Playground.HandleKeyDown("Delete", false, false, false));
        Assert.Empty(body.Slots[5].Definition.Notes);
        Assert.True(stage.Playground.HandleKeyDown("Z", false, true, false));
        Assert.Single(body.Slots[5].Definition.Notes);
    }

    // Spielt eine Note für eine Weile (Sekunden bei 120 BPM: 0,5 s = 1 Schlag) und liefert ihre Lage im Loop.
    private static double playNote(Stage stage, int noteNumber, double seconds)
    {
        double position = stage.Engine.Playground.CurrentBeat % stage.Playground.Looper.LengthBeats;
        stage.Playground.HandleExternalNote(true, noteNumber, 0.8);
        stage.Run(seconds);
        stage.Playground.HandleExternalNote(false, noteNumber, 0);
        stage.Run(0.02);
        return position;
    }

    // Startet einen Spielplatz mit gewähltem Keys-Körper im Play-Bereich und einem 1-Takt-Loop.
    private static (Stage Stage, PlaygroundBodyViewModel Body) looperStage(InstrumentKind kind = InstrumentKind.Keys)
    {
        Stage stage = new();
        stage.Playground.IsActive = true;
        PlaygroundBodyViewModel body = stage.Playground.AddBody(kind)!;
        stage.Playground.SelectedBody = body;
        stage.Playground.SelectedTab = PlaygroundTab.Play;
        stage.Playground.Looper.BarCount = 1;
        stage.Run(0.5);
        return (stage, body);
    }

    [Fact]
    public void Looper_RecordsWhatIsPlayed_IntoAnEndlessLoop_AndSavesItIntoTheTargetSlot()
    {
        (Stage stage, PlaygroundBodyViewModel body) = looperStage();
        using (stage)
        {
            PlaygroundLooperViewModel looper = stage.Playground.Looper;
            Assert.True(looper.IsRecording);
            Assert.Single(looper.Bars);
            int firstFree = body.Slots.First(slot => !slot.HasLoop).Index;
            Assert.Equal(firstFree, looper.TargetIndex);
            Assert.True(looper.Targets[firstFree].IsTarget);
            Assert.False(looper.CanSave);

            double first = playNote(stage, 60, 0.25);
            stage.Run(0.3);
            double second = playNote(stage, 64, 0.25);
            Assert.True(looper.HasNotes);
            Assert.True(looper.CanSave);
            Assert.Equal(2, looper.Bars[0].Notes.Count);
            Assert.All(looper.Bars[0].Notes, mark => Assert.True(mark.IsFresh));

            // Die Engine spielt den Loop als eigene Schleife des Körpers.
            Assert.NotNull(body.Runtime!.TakePattern);
            Assert.Equal(4.0, body.Runtime.TakePattern!.LengthBeats);

            // Eine Runde ohne Spielen: nichts geht verloren, die Noten werden gedeckt.
            stage.Run(2.2);
            Assert.Equal(2, looper.Bars[0].Notes.Count);
            Assert.All(looper.Bars[0].Notes, mark => Assert.False(mark.IsFresh));

            // Andere freie Plätze lassen sich als Ziel wählen, belegte nicht.
            int filled = body.Slots.First(slot => slot.HasLoop).Index;
            looper.SelectTarget(filled);
            Assert.Equal(firstFree, looper.TargetIndex);
            int otherFree = body.Slots.Last(slot => !slot.HasLoop).Index;
            looper.SelectTarget(otherFree);
            Assert.Equal(otherFree, looper.TargetIndex);

            looper.SaveCommand.Execute(null);
            PlaygroundSlotDefinition saved = body.Definition.Slots[otherFree];
            Assert.Equal(PlaygroundSlotSource.Captured, saved.Source);
            Assert.Equal(1, saved.Bars);
            Assert.Equal<int[]>([.. new[] { (first, 60), (second, 64) }.OrderBy(pair => pair.Item1).Select(pair => pair.Item2)], [.. saved.Notes.Select(note => note.NoteNumber)]);
            Assert.InRange(saved.Notes.First(note => note.NoteNumber == 60).StartBeat, first - 0.15, first + 0.15);
            Assert.InRange(saved.Notes.First(note => note.NoteNumber == 60).LengthBeats, 0.4, 0.7);
            Assert.True(saved.IsActive);

            // Danach: leerer Loop, Ziel wieder der erste freie Platz.
            Assert.False(looper.HasNotes);
            Assert.Equal(body.Slots.First(slot => !slot.HasLoop).Index, looper.TargetIndex);
            Assert.True(looper.Targets[otherFree].IsFilled);
        }
    }

    [Fact]
    public void Looper_PlayingInABarPass_ReplacesTheWholeBar_SilentPassesKeepIt()
    {
        (Stage stage, PlaygroundBodyViewModel _) = looperStage();
        using (stage)
        {
            PlaygroundLooperViewModel looper = stage.Playground.Looper;
            stage.Playground.Looper.BarCount = 2;
            List<int> NotesNow() => [.. looper.TakeNotes().Select(note => note.NoteNumber).Order()];

            // An den Anfang eines Takts 1 laufen.
            while (stage.Engine.Playground.CurrentBeat % 8.0 > 0.2)
            {
                stage.Run(0.02);
            }

            // Durchlauf 1 von Takt 1: Akkord und eine Melodienote – alles bleibt zusammen.
            stage.Playground.HandleExternalNote(true, 64, 0.8);
            stage.Playground.HandleExternalNote(true, 67, 0.8);
            stage.Run(0.2);
            stage.Playground.HandleExternalNote(false, 64, 0);
            stage.Playground.HandleExternalNote(false, 67, 0);
            playNote(stage, 60, 0.2);
            Assert.Equal<int[]>([60, 64, 67], [.. NotesNow()]);

            // Takt 2 und der nächste Durchlauf von Takt 1 ohne Spielen: nichts geht verloren.
            stage.Run(4.0);
            Assert.Equal<int[]>([60, 64, 67], [.. NotesNow()]);

            // Nächster Durchlauf von Takt 1 mit einer Note: alles andere aus Takt 1 fliegt raus.
            while (stage.Engine.Playground.CurrentBeat % 8.0 > 0.2)
            {
                stage.Run(0.02);
            }

            playNote(stage, 62, 0.1);
            stage.Run(0.3);
            playNote(stage, 65, 0.1);
            Assert.Equal<int[]>([62, 65], [.. NotesNow()]);
            Assert.Equal(2, looper.Bars[0].Notes.Count);
        }
    }

    [Fact]
    public void Looper_ANoteStartedJustBeforeTheLoopEnd_DoesNotCrash_AndEndsThere()
    {
        (Stage stage, PlaygroundBodyViewModel _) = looperStage();
        using (stage)
        {
            // Bis kurz vor das Loop-Ende laufen (weniger als ein 64stel Rest).
            for (int attempt = 0; attempt < 2_000 && !(stage.Engine.Playground.CurrentBeat % 4.0 is > 3.95 and < 4.0); attempt++)
            {
                stage.Run(0.001);
            }

            Assert.InRange(stage.Engine.Playground.CurrentBeat % 4.0, 3.95, 4.0);
            stage.Playground.HandleExternalNote(true, 60, 0.8);
            stage.Run(0.3);
            stage.Playground.HandleExternalNote(false, 60, 0);
            stage.Run(0.02);
            NoteDefinition note = Assert.Single(stage.Playground.Looper.TakeNotes());
            Assert.True(note.StartBeat + note.LengthBeats <= 4.0 + 1e-9);
        }
    }

    [Fact]
    public void Looper_LockedBarsStay_ClearingWorksPerBar_AndOnlyInThePlayArea()
    {
        (Stage stage, PlaygroundBodyViewModel body) = looperStage();
        using (stage)
        {
            PlaygroundLooperViewModel looper = stage.Playground.Looper;
            playNote(stage, 60, 1.6);
            Assert.Single(looper.TakeNotes());

            // Geschützter Takt: weder überschreiben noch neu aufnehmen.
            looper.ToggleBarLock(looper.Bars[0]);
            Assert.True(looper.Bars[0].IsLocked);
            playNote(stage, 62, 0.2);
            Assert.Equal<int[]>([60], [.. looper.TakeNotes().Select(note => note.NoteNumber)]);

            // Takt leeren wirkt auch auf geschützte Takte.
            looper.ClearBar(looper.Bars[0]);
            Assert.False(looper.HasNotes);
            looper.ToggleBarLock(looper.Bars[0]);

            // Im Reiter Sequenz wird nicht aufgenommen und die Engine spielt keinen Loop.
            stage.Playground.SelectedTab = PlaygroundTab.Sequence;
            Assert.False(looper.IsRecording);
            playNote(stage, 62, 0.2);
            Assert.False(looper.HasNotes);
            Assert.Null(body.Runtime!.TakePattern);

            // Längere Loops: mehr Kacheln; kürzere schneiden ab, was dahinter liegt.
            stage.Playground.SelectedTab = PlaygroundTab.Play;
            looper.BarCount = 4;
            Assert.Equal(4, looper.Bars.Count);
            looper.BarCount = 3;
            Assert.Equal(4, looper.BarCount);
            looper.BarCount = 8;
            Assert.Equal(8, looper.Bars.Count);
        }
    }

    [Fact]
    public void Looper_KeepsATakePerBody_AndStartAllStartsEveryBodyWithALoop()
    {
        (Stage stage, PlaygroundBodyViewModel drums) = looperStage(InstrumentKind.DrumMachine);
        using (stage)
        {
            PlaygroundLooperViewModel looper = stage.Playground.Looper;
            playNote(stage, 36, 0.1);
            Assert.True(looper.HasNotes);

            // Anderer Körper: eigene (leere) Aufnahme; zurück: die Schlagzeug-Aufnahme ist wieder da.
            PlaygroundBodyViewModel keys = stage.Playground.Bodies.First(body => body.Kind == InstrumentKind.Keys);
            stage.Playground.SelectedBody = keys;
            Assert.False(looper.HasNotes);
            Assert.Null(drums.Runtime!.TakePattern);
            stage.Playground.SelectedBody = drums;
            stage.Run(0.05);
            Assert.True(looper.HasNotes);
            Assert.NotNull(drums.Runtime!.TakePattern);

            // „Alle starten“: auch Körper, deren Plätze noch nie gewählt waren, starten (erster Platz mit Loop).
            stage.Playground.StopAll();
            foreach (PlaygroundSlotDefinition slot in stage.Playground.Bodies.SelectMany(body => body.Definition.Slots))
            {
                slot.IsActive = false;
            }

            stage.Playground.StartAll();
            Assert.All(stage.Playground.Bodies.Where(body => body.Definition.Slots.Any(slot => slot.HasLoop)), body =>
            {
                Assert.True(body.IsPlayingOrStarting);
                Assert.Contains(body.Definition.Slots, slot => slot.IsActive && slot.HasLoop);
            });
        }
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
    public void SceneCards_ShowTheLineUp_AndTheProgressOfTheRunningScene()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        PlaygroundSceneViewModel intro = stage.Playground.Scenes[0];
        PlaygroundSceneViewModel groove = stage.Playground.Scenes[1];

        // Besetzung: je Körper ein Balken in seiner Farbe; im Intro spielen nur Akkorde und Fläche.
        Assert.Equal(stage.Playground.Bodies.Count, intro.Members.Count);
        for (int index = 0; index < stage.Playground.Bodies.Count; index++)
        {
            PlaygroundBodyViewModel body = stage.Playground.Bodies[index];
            Assert.Equal(body.ColorResourceKey, intro.Members[index].ColorResourceKey);
            Assert.Equal(body.Kind is InstrumentKind.Keys or InstrumentKind.Poly, intro.Members[index].IsPlaying);
        }

        Assert.All(groove.Members, member => Assert.True(member.IsPlaying));

        // Ein neuer Körper erscheint in allen Szenen (still), ein entfernter verschwindet wieder.
        PlaygroundBodyViewModel added = stage.Playground.AddBody(InstrumentKind.Organ)!;
        Assert.Equal(stage.Playground.Bodies.Count, groove.Members.Count);
        Assert.False(groove.Members[^1].IsPlaying);
        stage.Playground.RemoveBody(added);
        Assert.Equal(stage.Playground.Bodies.Count, groove.Members.Count);

        // Fortschritt nur bei der laufenden Szene, sobald sie begonnen hat.
        stage.Playground.StartScene(1);
        Assert.True(groove.IsNext);
        Assert.Equal(0.0, groove.Progress);
        stage.Run(3.0);
        Assert.True(groove.IsCurrent);
        Assert.InRange(groove.Progress, 0.01, 1.0);
        Assert.Equal(0.0, intro.Progress);
    }

    [Fact]
    public void SoundFromTheBrowser_PlacesTheMatchingInstrumentWithThatSound()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        int before = stage.Playground.Bodies.Count;

        // Werksklang: Instrument, Preset und Name des Klangs; ein passender erster Loop liegt im ersten Platz.
        InstrumentPresetInfo preset = InstrumentCatalog.PresetsFor(InstrumentKind.FmSynth)[1];
        PlaygroundBodyViewModel body = stage.Playground.AddBodyFromSound(InstrumentKind.FmSynth, preset.Identifier, string.Empty, "FM Glocken")!;
        Assert.NotNull(body);
        Assert.Equal(before + 1, stage.Playground.Bodies.Count);
        Assert.Equal(InstrumentKind.FmSynth, body.Kind);
        Assert.Equal(preset.Identifier, body.Definition.PresetIdentifier);
        Assert.Equal("FM Glocken", body.Name);
        Assert.Same(body, stage.Playground.SelectedBody);
        Assert.NotNull(body.Runtime);
        Assert.True(body.Definition.Slots[0].HasLoop);

        // Eigener Klang: die Klangdaten werden übernommen.
        PlaygroundBodyViewModel own = stage.Playground.AddBodyFromSound(InstrumentKind.Keys, "user-1", "{\"x\":1}", "Mein Piano")!;
        Assert.Equal("{\"x\":1}", own.Definition.InstrumentData);
        Assert.Equal("{\"x\":1}", own.Definition.ToSoundDefinition().InstrumentData);

        // Sampler, Audio und Plugins dürfen nicht auf die Bühne.
        Assert.False(PlaygroundViewModel.CanPlaceSound(InstrumentKind.Sampler));
        Assert.False(PlaygroundViewModel.CanPlaceSound(InstrumentKind.Plugin));
        Assert.True(PlaygroundViewModel.CanPlaceSound(InstrumentKind.Poly));
        Assert.Null(stage.Playground.AddBodyFromSound(InstrumentKind.Sampler, "any", string.Empty, "Sampler"));
        Assert.Equal("Play_SoundNotPlaceable", stage.Status);
        Assert.Equal(before + 2, stage.Playground.Bodies.Count);
    }

    [Fact]
    public void LoopDoubleClickedInTheBrowser_GoesOntoTheSelectedBody_IfItFits()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        GeneratedLoopDefinition drums = LoopLibrary.All.First(loop => loop.SourceFilePath is null && loop.InstrumentKind.IsDrumKit());
        GeneratedLoopDefinition melodic = LoopLibrary.All.First(loop => loop.SourceFilePath is null && loop.InstrumentKind == InstrumentKind.Keys);

        stage.Playground.SelectedBody = null;
        Assert.Null(stage.Playground.DropLoopOnSelectedBody(melodic));
        Assert.Equal("Play_LoopNeedsBody", stage.Status);

        PlaygroundBodyViewModel keys = stage.Playground.Bodies.First(body => body.Kind == InstrumentKind.Keys);
        stage.Playground.SelectedBody = keys;
        Assert.Null(stage.Playground.DropLoopOnSelectedBody(drums));
        Assert.Equal("Play_LoopDoesNotFit", stage.Status);

        PlaygroundSlotViewModel slot = stage.Playground.DropLoopOnSelectedBody(melodic)!;
        Assert.NotNull(slot);
        Assert.Same(keys, slot.Body);
        Assert.True(slot.HasLoop);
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
    public void Core_StartsAndStopsTheInstrument_KeepingTheSelection()
    {
        using Stage stage = new();
        PlaygroundBodyViewModel body = stage.Playground.AddBody(InstrumentKind.Keys)!;
        PlaygroundSlotViewModel first = body.Slots.First(slot => slot.HasLoop);

        // Neuer Körper: läuft, aber noch kein Platz gewählt → Kern startet mit dem ersten belegten Platz.
        Assert.True(body.IsRunning);
        Assert.False(body.IsPlayingOrStarting);
        stage.Playground.ToggleRunning(body);
        Assert.True(first.Definition.IsActive);
        Assert.True(body.IsPlayingOrStarting);
        Assert.Equal(1 << first.Index, body.Runtime!.DesiredMask);

        // Stoppen: nichts mehr gewünscht, die Auswahl bleibt.
        stage.Playground.ToggleRunning(body);
        Assert.False(body.IsRunning);
        Assert.True(first.Definition.IsActive);
        Assert.Equal(0, body.Runtime!.DesiredMask);
        stage.Playground.IsActive = true;
        stage.Playground.RefreshLive();
        Assert.Equal("Play_BodyStoppedOne", body.StatusText);

        // Gestoppt Plätze wählen: still; Start spielt die Auswahl.
        PlaygroundSlotViewModel second = body.Slots.First(slot => !slot.HasLoop);
        second.Definition.Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 60, Velocity = 0.8 }];
        second.Definition.Source = PlaygroundSlotSource.Drawn;
        stage.Playground.ToggleSlot(second, exclusive: false);
        Assert.Equal(0, body.Runtime!.DesiredMask);
        stage.Playground.ToggleRunning(body);
        Assert.Equal((1 << first.Index) | (1 << second.Index), body.Runtime!.DesiredMask);
        Assert.True(stage.Project.Playground.Bodies.Single(candidate => candidate.Identifier == body.Identifier).IsRunning);
    }

    [Fact]
    public void StopAll_AndScenes_RespectTheRunningState()
    {
        using Stage stage = new();
        stage.Playground.IsActive = true;
        stage.Playground.StartScene(1);
        Assert.Contains(stage.Playground.Bodies, body => body.IsPlayingOrStarting);

        // F9 stoppt den gewählten Körper, Umschalt+F9 alle.
        stage.Playground.SelectedBody = stage.Playground.Bodies.First(body => body.IsPlayingOrStarting);
        PlaygroundBodyViewModel selected = stage.Playground.SelectedBody!;
        Assert.True(stage.Playground.HandleKeyDown("F9", false, false, false));
        Assert.False(selected.IsRunning);
        Assert.True(stage.Playground.HandleKeyDown("F9", true, false, false));
        Assert.DoesNotContain(stage.Playground.Bodies, body => body.IsPlayingOrStarting);
        Assert.All(stage.Playground.Bodies, body => Assert.Equal(0, body.Runtime!.DesiredMask));

        // Eine gemerkte Szene enthält gestoppte Instrumente nicht; Starten der Szene startet ihre Instrumente.
        stage.Playground.SaveScene();
        Assert.Empty(stage.Project.Playground.Scenes[^1].ActiveSlots);
        stage.Playground.StartScene(1);
        Assert.Contains(stage.Playground.Bodies, body => body.IsPlayingOrStarting);

        stage.Playground.StopAll();
        stage.Playground.StartAll();
        Assert.Contains(stage.Playground.Bodies, body => body.IsPlayingOrStarting);
        Assert.True(stage.Project.Playground.Clone().Bodies[0].IsRunning);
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
