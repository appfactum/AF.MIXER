using AF.Mixer.Dsp;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.Tests.Drums;

/// <summary>Leuchtende Felder im Drum-Editor: Auswahl der Felder, Probe in der Wiedergabe und Übernehmen.</summary>
public sealed class DrumHintTests
{
    private const int Kick = 36;
    private const int Snare = 38;
    private const int ClosedHat = 42;
    private const int OpenHat = 46;

    /// <summary>Ein leerer Clip bekommt zuerst das Gerüst: Bassdrum auf der Eins und der Gegenschlag.</summary>
    [Fact]
    public void EmptyClip_StartsWithTheBackbone()
    {
        IReadOnlyList<DrumHint> hints = find(4, [Kick, Snare, ClosedHat, OpenHat], style("pop"));
        Assert.InRange(hints.Count, 3, DrumHints.MaximumCount);
        Assert.Contains(hints, hint => hint is { NoteNumber: Kick, Step: 0 });
        Assert.Contains(hints, hint => hint.NoteNumber == Snare && hint.Step is 4 or 12);
    }

    /// <summary>In jedem Stil lässt sich ein Beat nur mit den Feldern bauen: nie auf belegte Felder, nie gegeneinander.</summary>
    [Fact]
    public void FollowingTheHints_BuildsACleanBeatInEveryStyle()
    {
        int[] sounds = [Kick, Snare, 39, ClosedHat, OpenHat, 41, 49];
        foreach (DrumGrooveStyle style in DrumGrooves.Styles)
        {
            MidiClipDefinition clip = new() { LengthBeats = 8 };
            for (int round = 0; round < 24; round++)
            {
                IReadOnlyList<DrumHint> hints = DrumHints.Find(clip, [.. sounds.Select(sound => new DrumHintRow(sound, 0.25, null))], style, 4, 0, 8);
                Assert.Equal(hints, DrumHints.Find(clip, [.. sounds.Select(sound => new DrumHintRow(sound, 0.25, null))], style, 4, 0, 8));
                Assert.True(hints.Count is >= 3 and <= DrumHints.MaximumCount, $"{style.Identifier}, Runde {round}: {hints.Count}");
                Assert.All(hints, hint => Assert.DoesNotContain(clip.Notes, note => note.NoteNumber == hint.NoteNumber && Math.Abs(note.StartBeat - hint.StartBeat) < 1e-6));
                Assert.All(hints.GroupBy(hint => hint.NoteNumber), row => Assert.True(row.Count() <= 2));
                clip.Notes.Add(new NoteDefinition { NoteNumber = hints[0].NoteNumber, StartBeat = hints[0].StartBeat, LengthBeats = 0.25, Velocity = hints[0].Velocity });
            }

            Assert.All(clip.Notes.GroupBy(note => note.StartBeat), step => Assert.True(step.Count(note => note.NoteNumber is ClosedHat or OpenHat) <= 1));
            Assert.Contains(clip.Notes, note => note.NoteNumber == Kick && note.StartBeat == 0);
            Assert.True(clip.Notes.Count(note => note.NoteNumber == Snare || note.NoteNumber == 39) >= 2);
        }
    }

    /// <summary>Was in den anderen Takten schon spielt, wird im leeren Takt zuerst angeboten – auch gegen die Vorlagen.</summary>
    [Fact]
    public void OtherBars_LeadTheWay()
    {
        NoteDefinition[] bar = [note(Kick, 0), note(Kick, 5), note(Snare, 4), note(Snare, 12)];
        IReadOnlyList<DrumHint> hints = find(8, [Kick, Snare], style("pop"), bar);
        Assert.Contains(hints, hint => hint is { NoteNumber: Kick, Step: 16 });
        Assert.Contains(hints, hint => hint.NoteNumber == Snare && hint.Step is 20 or 28);

        // Nur der sichtbare Ausschnitt zählt.
        Assert.All(DrumHints.Find(clip(8, bar), [new DrumHintRow(Kick, 0.25, null), new DrumHintRow(Snare, 0.25, null)], style("pop"), 4, 0, 4), hint => Assert.True(hint.StartBeat < 4));
    }

    /// <summary>Triolen, andere Taktarten und sehr kurze Clips: Die Felder liegen im Raster und im Clip.</summary>
    [Fact]
    public void OddGridsAndMeters_StayInsideTheGrid()
    {
        foreach (double stepBeats in new[] { 1.0 / 3.0, 1.0 / 6.0, 0.125, 0.5 })
        {
            foreach (double beatsPerBar in new[] { 3.0, 5.0, 7.0 })
            {
                IReadOnlyList<DrumHint> hints = DrumHints.Find(new MidiClipDefinition { LengthBeats = 7.5 }, [new DrumHintRow(Kick, stepBeats, null), new DrumHintRow(Snare, 0.25, 1.5)], style("funk"), beatsPerBar, 0, 100);
                Assert.NotEmpty(hints);
                Assert.All(hints, hint => Assert.Equal(hint.StartBeat, hint.Step * (hint.NoteNumber == Kick ? stepBeats : 0.25), 6));
                Assert.All(hints, hint => Assert.InRange(hint.StartBeat, 0.0, 7.49));
            }
        }

        Assert.All(find(0.25, [Kick], style("rock")), hint => Assert.Equal(0, hint.Step));
    }

    /// <summary>Probe: Der Schlag klingt in der Wiedergabe mit, ist aber weder im Clip noch im Rückgängig noch gespeichert.</summary>
    [Fact]
    public void Trial_IsHeardButNeverStored()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (Snare, 4));
        editor.ShowsHints = true;
        DrumHint hint = editor.Hints.First();
        string before = json(main);
        int eventsBefore = eventCount(main);
        tryHint(editor, hint);
        Assert.Equal(hint, editor.TrialHint);
        Assert.Equal(eventsBefore + 2, eventCount(main));
        Assert.Equal(before, json(main));
        Assert.Null(clipOf(main).Clone().TrialNotes);
        Assert.Equal(2, clipOf(main).Notes.Count);

        // Nebenan: wieder wie vorher.
        editor.TryHintAt(rowOf(editor, Kick), 0);
        Assert.Null(editor.TrialHint);
        Assert.Null(clipOf(main).TrialNotes);
        Assert.Equal(eventsBefore, eventCount(main));

        // Jede Bearbeitung, Rückgängig und der Wechsel des Clips beenden die Probe.
        tryHint(editor, hint);
        editor.SwingPercent = 60;
        Assert.Null(clipOf(main).TrialNotes);
        main.UndoCommand.Execute(null);
        tryHint(editor, editor.Hints.First());
        main.UndoCommand.Execute(null);
        Assert.Null(editor.TrialHint);
        Assert.Null(clipOf(main).TrialNotes);
        main.RedoCommand.Execute(null);
        tryHint(editor, editor.Hints.First());
        MidiClipDefinition first = clipOf(main);
        main.Arrangement.SelectClip(main.Tracks.First(track => track.IsDrumTrack).CreateClip(240, 4));
        Assert.Null(first.TrialNotes);
        Assert.Null(editor.TrialHint);
    }

    /// <summary>Ein Klick übernimmt den Schlag mit seiner Lautstärke in einem Rückgängig-Schritt; danach leuchten neue Felder.</summary>
    [Fact]
    public void Click_KeepsTheHitAndOffersNewOnes()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (Snare, 4), (Snare, 12));
        editor.ShowsHints = true;
        for (int round = 0; round < 6; round++)
        {
            DrumHint hint = editor.Hints.First();
            tryHint(editor, hint);
            click(editor, hint);
            Assert.Null(editor.TrialHint);
            Assert.Equal(hint.Velocity, editor.HitAt(rowOf(editor, hint.NoteNumber), hint.Step)!.Velocity, 6);
            Assert.Null(editor.HintAt(rowOf(editor, hint.NoteNumber), hint.Step));
            Assert.NotEmpty(editor.Hints);
        }

        Assert.Equal(9, clipOf(main).Notes.Count);
        main.UndoCommand.Execute(null);
        Assert.Equal(8, clipOf(main).Notes.Count);

        editor.ShowsHints = false;
        Assert.Empty(editor.Hints);
    }

    /// <summary>Gesperrte und stumme Zeilen leuchten nicht, ein gelöschter Schlag wird nicht gleich wieder angeboten.</summary>
    [Fact]
    public void LockedMutedAndErased_DoNotGlow()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (Snare, 4), (ClosedHat, 0));
        editor.ShowsHints = true;
        editor.SetRowLocked(editor.Rows[rowOf(editor, Kick)], true);
        Assert.DoesNotContain(editor.Hints, hint => hint.NoteNumber == Kick);
        editor.Rows[rowOf(editor, ClosedHat)].ToggleMuteCommand.Execute(null);
        Assert.DoesNotContain(editor.Hints, hint => hint.NoteNumber is Kick or ClosedHat);

        editor.BeginPaint(rowOf(editor, Snare), 4, erase: true);
        editor.EndPaint();
        Assert.NotEmpty(editor.Hints);
        Assert.Null(editor.HintAt(rowOf(editor, Snare), 4));
    }

    /// <summary>Zeile mit eigener Länge: Die Probe klingt in jedem Durchlauf, der Klick setzt den Schlag ins Muster.</summary>
    [Fact]
    public void OwnLength_TriesEveryPass()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (ClosedHat, 0));
        editor.SetRowLength(editor.Rows[rowOf(editor, ClosedHat)], 2.0);
        editor.ShowsHints = true;
        DrumHint hint = editor.Hints.First(candidate => candidate.NoteNumber == ClosedHat);
        tryHint(editor, hint);
        Assert.Equal(4, clipOf(main).TrialNotes!.Length);
        int notesBefore = clipOf(main).Notes.Count;
        click(editor, hint);
        Assert.Equal(notesBefore + 4, clipOf(main).Notes.Count);
    }

    /// <summary>Spielplatz: Die Schleife des Platzes spielt den Schlag zur Probe mit.</summary>
    [Fact]
    public void PlaygroundPattern_ContainsTheTrial()
    {
        PlaygroundSlotDefinition slot = new() { Notes = [note(Kick, 0)], TrialNotes = [note(Snare, 4)] };
        Assert.Equal([Kick, Snare], new PlaygroundPattern(slot).Notes.Select(patternNote => patternNote.NoteNumber));
        slot.TrialNotes = null;
        Assert.Single(new PlaygroundPattern(slot).Notes);
    }

    private static DrumGrooveStyle style(string identifier) => DrumGrooves.Styles.Single(style => style.Identifier == identifier);

    private static NoteDefinition note(int noteNumber, int step) => new() { StartBeat = step * 0.25, LengthBeats = 0.25, NoteNumber = noteNumber, Velocity = 0.8 };

    private static MidiClipDefinition clip(double lengthBeats, params NoteDefinition[] notes) => new() { LengthBeats = lengthBeats, Notes = [.. notes] };

    private static IReadOnlyList<DrumHint> find(double lengthBeats, int[] sounds, DrumGrooveStyle style, params NoteDefinition[] notes)
        => DrumHints.Find(clip(lengthBeats, notes), [.. sounds.Select(sound => new DrumHintRow(sound, 0.25, null))], style, 4, 0, lengthBeats);

    private static MidiClipDefinition clipOf(MainViewModel main) => main.PianoRoll.Clip!.Definition;

    private static int eventCount(MainViewModel main) => new NoteEventSequence([clipOf(main)]).EventCount;

    private static string json(MainViewModel main) => System.Text.Json.JsonSerializer.Serialize(clipOf(main));

    private static int rowOf(DrumEditorViewModel editor, int noteNumber) => editor.Rows.IndexOf(editor.Rows.Single(row => row.NoteNumber == noteNumber));

    private static void tryHint(DrumEditorViewModel editor, DrumHint hint) => editor.TryHintAt(rowOf(editor, hint.NoteNumber), hint.Step);

    private static void click(DrumEditorViewModel editor, DrumHint hint)
    {
        editor.BeginPaint(rowOf(editor, hint.NoteNumber), hint.Step, erase: false);
        editor.EndPaint();
    }

    private static MainViewModel open(double lengthBeats, out DrumEditorViewModel editor, params (int NoteNumber, int Step)[] hits)
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel drums = main.Tracks.First(track => track.IsDrumTrack);
        ClipViewModel opened = drums.CreateClip(200, lengthBeats);
        main.SelectTrack(drums);
        main.Arrangement.SelectClip(opened);
        main.ActiveView = WorkspaceView.PianoRoll;
        editor = main.DrumEditor;
        main.PianoRoll.ViewportWidthPixels = 2000.0;
        main.PianoRoll.ApplyBulkEdit(definition => definition.Notes.AddRange(hits.Select(entry => note(entry.NoteNumber, entry.Step))), "Edit_DrumSteps");
        return main;
    }
}
