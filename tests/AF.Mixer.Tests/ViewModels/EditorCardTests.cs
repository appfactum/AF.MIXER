using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Die Bedienkarte in Piano-Roll, Drum-Editor und Audio-Editor sowie Kopieren und Einfügen von Noten und Bereichen.</summary>
public sealed class EditorCardTests
{
    private static MainViewModel createMain() => AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());

    // Piano-Roll mit einem eigenen Clip: drei Töne nacheinander (C, E, G) mit verschiedenem Anschlag.
    private static (MainViewModel Main, ClipViewModel Clip) openNotes()
    {
        MainViewModel main = createMain();
        TrackViewModel track = main.Tracks.First(candidate => !candidate.IsAudioTrack && !candidate.IsDrumTrack);
        ClipViewModel clip = track.AddClip(new MidiClipDefinition
        {
            StartBeat = 400.0,
            LengthBeats = 8.0,
            Notes =
            [
                new NoteDefinition { StartBeat = 0.0, LengthBeats = 0.5, NoteNumber = 60, Velocity = 0.5 },
                new NoteDefinition { StartBeat = 1.0, LengthBeats = 0.5, NoteNumber = 64, Velocity = 0.7 },
                new NoteDefinition { StartBeat = 2.0, LengthBeats = 0.5, NoteNumber = 67, Velocity = 0.9 },
            ],
        }, "Edit_CreateClip");
        main.OpenClipInEditor(clip);
        return (main, clip);
    }

    private static CardSliderViewModel slider(EditorCardViewModel card, int index) => card.Sliders[index];

    private static MenuEntryViewModel findEntry(IEnumerable<MenuEntryViewModel> entries, string titleKey, MainViewModel main)
        => flatten(entries).First(entry => entry.Title == main.PianoRoll.TextProvider(titleKey));

    private static IEnumerable<MenuEntryViewModel> flatten(IEnumerable<MenuEntryViewModel> entries)
        => entries.SelectMany(entry => flatten(entry.Children).Prepend(entry));

    [Fact]
    public void VelocitySlider_MovesAllSelectedNotesTogether_InOneUndoStep()
    {
        (MainViewModel main, ClipViewModel clip) = openNotes();
        using MainViewModel disposable = main;
        main.PianoRoll.SelectAllCommand.Execute(null);
        EditorCardViewModel card = main.PianoRoll.CreateNoteCard(main.PianoRoll.Notes[0])!;
        CardSliderViewModel velocity = slider(card, 0);
        Assert.Equal(0.5, velocity.Value, 6);

        velocity.BeginCommand.Execute(null);
        velocity.Value = 0.6;
        velocity.Value = 0.3;
        velocity.EndCommand.Execute(null);

        double[] velocities = [.. clip.Definition.Notes.Select(note => note.Velocity)];
        Assert.Equal([0.3, 0.5, 0.7], velocities.Select(value => Math.Round(value, 6)));
        Assert.Equal(3, main.PianoRoll.Notes.Count(note => note.IsSelected));

        main.UndoCommand.Execute(null);
        Assert.Equal([0.5, 0.7, 0.9], main.PianoRoll.Notes.Select(note => Math.Round(note.Velocity, 6)));
    }

    [Fact]
    public void Undo_ClosesTheCard()
    {
        (MainViewModel main, _) = openNotes();
        using MainViewModel disposable = main;
        EditorCardViewModel card = main.PianoRoll.CreateNoteCard(main.PianoRoll.Notes[0])!;
        bool isClosed = false;
        card.CloseRequested += (_, _) => isClosed = true;
        slider(card, 0).Value = 0.8;
        Assert.False(isClosed);
        main.UndoCommand.Execute(null);
        Assert.True(isClosed);
    }

    [Fact]
    public void ClosingTheCard_WhileDragging_CompletesTheStep()
    {
        (MainViewModel main, _) = openNotes();
        using MainViewModel disposable = main;
        EditorCardViewModel card = main.PianoRoll.CreateNoteCard(main.PianoRoll.Notes[0])!;
        slider(card, 0).BeginCommand.Execute(null);
        slider(card, 0).Value = 0.8;
        card.Close();
        main.UndoCommand.Execute(null);
        Assert.Equal(0.5, main.PianoRoll.Notes[0].Velocity, 6);
    }

    [Fact]
    public void Steppers_Mute_AndRepeats_ActOnTheSelection()
    {
        (MainViewModel main, _) = openNotes();
        using MainViewModel disposable = main;
        PianoRollViewModel editor = main.PianoRoll;
        editor.SelectAllCommand.Execute(null);
        EditorCardViewModel card = editor.CreateNoteCard(editor.Notes[1])!;
        card.Steppers[0].IncreaseCommand.Execute(null);
        card.Steppers[1].IncreaseCommand.Execute(null);
        card.Choices[0].Options[2].SelectCommand.Execute(null);
        card.Buttons[4].Command.Execute(null);
        Assert.Equal([61, 65, 68], editor.Notes.Select(note => note.NoteNumber));
        Assert.All(editor.Notes, note => Assert.Equal(0.5 + editor.GridBeats, note.LengthBeats, 6));
        Assert.All(editor.Notes, note => Assert.Equal(3, note.Repeats));
        Assert.All(editor.Notes, note => Assert.True(note.IsMuted));
        Assert.True(card.Buttons[4].IsActive);
        card.Buttons[4].Command.Execute(null);
        Assert.All(editor.Notes, note => Assert.False(note.IsMuted));
    }

    [Fact]
    public void Notes_CopyToAnotherClip_KeepTheirValues_AndRepeatedPasteQueuesUp()
    {
        (MainViewModel main, ClipViewModel clip) = openNotes();
        using MainViewModel disposable = main;
        PianoRollViewModel editor = main.PianoRoll;
        editor.Notes[0].Probability = 0.4;
        editor.SelectAllCommand.Execute(null);
        main.NotifyEditFocus(EditFocus.PianoRoll);
        main.CopySelectionCommand.Execute(null);

        ClipViewModel target = clip.Track.AddClip(new MidiClipDefinition { StartBeat = 420.0, LengthBeats = 4.0 }, "Edit_CreateClip");
        main.OpenClipInEditor(target);
        main.PasteCommand.Execute(null);
        main.PasteCommand.Execute(null);

        Assert.Equal([0.0, 1.0, 2.0, 2.5, 3.5, 4.5], target.Definition.Notes.Select(note => Math.Round(note.StartBeat, 6)));
        Assert.Equal(0.4, target.Definition.Notes[0].Probability, 6);
        Assert.Equal(8.0, target.LengthBeats, 6); // wächst mit
        Assert.Equal(3, editor.Notes.Count(note => note.IsSelected));
        Assert.Equal(3, clip.Definition.Notes.Count);
    }

    [Fact]
    public void Cut_RemovesTheNotes_AndPasteAtTheMouseBringsThemBack()
    {
        (MainViewModel main, ClipViewModel clip) = openNotes();
        using MainViewModel disposable = main;
        PianoRollViewModel editor = main.PianoRoll;
        editor.SelectOnly(editor.Notes[2]);
        editor.CutSelectedCommand.Execute(null);
        Assert.Equal(2, clip.Definition.Notes.Count);
        editor.PasteNotes(5.1);
        Assert.Equal(5.0, clip.Definition.Notes[^1].StartBeat, 6);
        Assert.Equal(67, clip.Definition.Notes[^1].NoteNumber);
    }

    [Fact]
    public void Paste_StaysAliveInLauncherClips()
    {
        (MainViewModel main, ClipViewModel clip) = openNotes();
        using MainViewModel disposable = main;
        PianoRollViewModel editor = main.PianoRoll;
        int commitCount = 0;
        editor.LauncherClipCommitted = (_, _, _, _) => commitCount++;
        editor.OpenLauncherClip(clip.Track, 0, "Szene", clip.Definition.Clone(), main.Project);
        EditorCardViewModel card = editor.CreateNoteCard(editor.Notes[0])!;
        bool isClosed = false;
        card.CloseRequested += (_, _) => isClosed = true;
        slider(card, 0).Value = 0.8;
        slider(card, 0).Value = 0.6;
        Assert.Equal(2, commitCount);
        Assert.False(isClosed);
        Assert.DoesNotContain(flatten(card.Entries), entry => entry.Title == editor.TextProvider("Card_LoopSelection"));
    }

    [Fact]
    public void NoteCommands_ChangeTheSelection_AndKeepItSelected()
    {
        (MainViewModel main, ClipViewModel clip) = openNotes();
        using MainViewModel disposable = main;
        PianoRollViewModel editor = main.PianoRoll;
        editor.SelectAllCommand.Execute(null);
        EditorCardViewModel card = editor.CreateNoteCard(editor.Notes[0])!;
        findEntry(card.Entries, "Card_Legato", main).Command!.Execute(null);
        Assert.Equal([1.0, 1.0, 0.5], clip.Definition.Notes.Select(note => note.LengthBeats));
        Assert.Equal(3, editor.Notes.Count(note => note.IsSelected));

        card = editor.CreateNoteCard(editor.Notes[0])!;
        findEntry(card.Entries, "Card_SplitInTwo", main).Command!.Execute(null);
        Assert.Equal(6, clip.Definition.Notes.Count);
        Assert.Equal(6, editor.Notes.Count(note => note.IsSelected));
        editor.JoinSelectedCommand.Execute(null);
        Assert.Equal(3, clip.Definition.Notes.Count);
        Assert.Equal([1.0, 1.0, 0.5], clip.Definition.Notes.Select(note => Math.Round(note.LengthBeats, 6)));
    }

    [Fact]
    public void NoteEditing_StrumOverlapsReverse()
    {
        List<NoteDefinition> chord = [.. new[] { 67, 60, 64 }.Select(noteNumber => new NoteDefinition { StartBeat = 1.0, LengthBeats = 1.0, NoteNumber = noteNumber })];
        NoteEditing.Strum(chord, 0.04, isUpward: true);
        Assert.Equal([1.08, 1.0, 1.04], chord.Select(note => Math.Round(note.StartBeat, 6)));
        Assert.All(chord, note => Assert.Equal(2.0, note.StartBeat + note.LengthBeats, 6));

        MidiClipDefinition clip = new()
        {
            LengthBeats = 4.0,
            Notes =
            [
                new NoteDefinition { StartBeat = 0.0, LengthBeats = 2.0, NoteNumber = 60 },
                new NoteDefinition { StartBeat = 1.0, LengthBeats = 1.0, NoteNumber = 60 },
                new NoteDefinition { StartBeat = 1.0, LengthBeats = 1.5, NoteNumber = 60 },
            ],
        };
        IReadOnlyList<NoteDefinition> kept = NoteEditing.RemoveOverlaps(clip, [.. clip.Notes]);
        Assert.Equal(2, clip.Notes.Count);
        Assert.Equal(1.0, kept[0].LengthBeats, 6);
        Assert.Equal(1.5, kept[1].LengthBeats, 6);

        NoteEditing.Reverse(kept);
        Assert.Equal(1.5, kept[0].StartBeat, 6);
        Assert.Equal(0.0, kept[1].StartBeat, 6);
    }

    [Fact]
    public void DrumCard_MovesValuesOfAllSelectedHits()
    {
        using MainViewModel main = createMain();
        ClipViewModel clip = main.Tracks.First(track => track.IsDrumTrack).Clips.First(candidate => candidate.Definition.Notes.Count > 4);
        main.OpenClipInEditor(clip);
        var drums = main.DrumEditor;
        drums.SelectAllHits();
        (int rowIndex, int step) = Enumerable.Range(0, drums.Rows.Count).SelectMany(row => Enumerable.Range(0, drums.StepCount).Select(column => (row, column))).First(cell => drums.HitAt(cell.row, cell.column) is not null);
        EditorCardViewModel card = drums.CreateHitCard(rowIndex, step)!;
        int[] stepsBefore = [.. drums.Editor.Notes.Select(note => (int)Math.Round(note.StartBeat / drums.StepBeats))];
        slider(card, 2).Value = 0.2;
        slider(card, 3).Value = -0.5;
        Assert.Equal(-0.5, drums.HitAt(rowIndex, step)!.Pan, 6);
        Assert.Equal(stepsBefore, drums.Editor.Notes.Select(note => (int)Math.Round(note.StartBeat / drums.StepBeats)));
        Assert.Equal(0.2, slider(card, 2).Value, 6);
        Assert.Null(drums.CreateHitCard(rowIndex, drums.StepCount + 5));
        card.Close();
        main.NotifyEditFocus(EditFocus.PianoRoll);
        main.CopySelectionCommand.Execute(null);
        Assert.Equal(clip.Definition.Notes.Count, AF.Mixer.ViewModels.Drums.DrumClipboard.Hits.Count);
    }

    // ===== Audio =====

    private static (MainViewModel Main, ClipViewModel Clip, AudioClipContent Audio) openAudio()
    {
        MainViewModel main = createMain();
        string path = Path.Combine(Path.GetTempPath(), "afmixer-card-" + Guid.NewGuid().ToString("N") + ".wav");
        ClipViewModel clip = main.InsertAudioLoop("Probe", path, 120.0, 8.0, string.Empty, newTrack: true)!;
        main.OpenClipInEditor(clip);
        return (main, clip, clip.Definition.Audio!);
    }

    [Fact]
    public void RangeCard_LevelAndFades_ComeFromTheOriginalCurve_InOneUndoStep()
    {
        (MainViewModel main, ClipViewModel clip, AudioClipContent audio) = openAudio();
        using MainViewModel disposable = main;
        main.AudioEditor.SetSelection(2.0, 6.0);
        EditorCardViewModel card = main.AudioEditor.CreateRangeCard()!;
        CardSliderViewModel level = slider(card, 0);
        level.BeginCommand.Execute(null);
        level.Value = 6.0;
        level.Value = -6.0;
        level.Value = 3.0;
        level.EndCommand.Execute(null);
        Assert.Equal(3.0, GainEnvelope.DecibelsAt(audio.GainPoints, 4.0), 6);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(audio.GainPoints, 1.0), 6);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(audio.GainPoints, 7.0), 6);

        CardSliderViewModel fadeIn = slider(card, 2);
        fadeIn.Value = 1.0;
        Assert.Equal(GainEnvelope.MinimumDecibels, GainEnvelope.DecibelsAt(audio.GainPoints, 2.0), 1);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(audio.GainPoints, 2.5), 1); // +3 dB Pegel, −3 dB in der Mitte der Blende
        Assert.Equal(3.0, GainEnvelope.DecibelsAt(audio.GainPoints, 4.0), 6);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(audio.GainPoints, 1.0), 6);
        fadeIn.Value = 0.0;
        level.Value = 0.0;
        Assert.Empty(audio.GainPoints);
        Assert.True(clip.Track.Clips.Contains(clip));
    }

    [Fact]
    public void RangeCard_Pitch_KeepsExistingCorrections()
    {
        (MainViewModel main, _, AudioClipContent audio) = openAudio();
        using MainViewModel disposable = main;
        double start = main.AudioEditor.FileSecondsAt(2.0);
        double end = main.AudioEditor.FileSecondsAt(6.0);
        double middle = (start + end) / 2.0;
        audio.PitchEdits.Add(new PitchEdit { StartSeconds = middle, EndSeconds = middle + 0.2, ShiftSemitones = 1.0 });
        main.AudioEditor.SetSelection(2.0, 6.0);
        EditorCardViewModel card = main.AudioEditor.CreateRangeCard()!;
        slider(card, 1).Value = 5.0;
        slider(card, 1).Value = 2.0;
        PitchEdit[] edits = [.. audio.PitchEdits.OrderBy(edit => edit.StartSeconds)];
        Assert.Equal([2.0, 3.0, 2.0], edits.Select(edit => edit.ShiftSemitones));
        Assert.Equal(start, edits[0].StartSeconds, 6);
        Assert.Equal(end, edits[2].EndSeconds, 6);
        slider(card, 1).Value = 0.0;
        Assert.Equal(1.0, Assert.Single(audio.PitchEdits).ShiftSemitones, 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CutRange_IsOneUndoStep_AndPasteReplacesWhatIsThere(bool isReversed)
    {
        (MainViewModel main, ClipViewModel clip, AudioClipContent audio) = openAudio();
        using MainViewModel disposable = main;
        audio.IsReversed = isReversed;
        TrackViewModel track = clip.Track;
        double secondsPerBeat = 60.0 / main.Project.TempoBeatsPerMinute;
        double clipStart = clip.StartBeat;
        main.AudioEditor.SetSelection(2.0, 4.0);
        main.AudioEditor.CutRangeCommand.Execute(null);
        ClipViewModel[] clips = [.. track.Clips.OrderBy(candidate => candidate.StartBeat)];
        Assert.Equal([2.0, 4.0], clips.Select(candidate => candidate.LengthBeats));
        // Vorwärts beginnt der hintere Teil später in der Datei, rückwärts der vordere.
        double sourceSeconds(double beats) => audio.IsWarped ? ClipAudioRenderer.SourceSecondsPerBeat(audio) * beats : secondsPerBeat * beats;
        Assert.Equal(isReversed ? sourceSeconds(6.0) : 0.0, clips[0].Definition.Audio!.SourceOffsetSeconds, 6);
        Assert.Equal(isReversed ? 0.0 : sourceSeconds(4.0), clips[1].Definition.Audio!.SourceOffsetSeconds, 6);

        main.UndoCommand.Execute(null);
        ClipViewModel whole = Assert.Single(track.Clips);
        Assert.Equal(8.0, whole.LengthBeats, 6);

        // An der Abspielposition (Anfang des Clips) einfügen: ersetzt die ersten zwei Schläge.
        main.OpenClipInEditor(whole);
        Assert.Equal(clipStart, main.Arrangement.PlayheadBeat, 6);
        main.AudioEditor.PasteRangeCommand.Execute(null);
        clips = [.. track.Clips.OrderBy(candidate => candidate.StartBeat)];
        Assert.Equal([2.0, 6.0], clips.Select(candidate => candidate.LengthBeats));
        Assert.Equal(sourceSeconds(isReversed ? 4.0 : 2.0), clips[0].Definition.Audio!.SourceOffsetSeconds, 6);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void CutShortcut_InTheDock_TakesTheRange_OrWithoutOneTheClip(bool hasSelection, int remainingClips)
    {
        (MainViewModel main, ClipViewModel clip, _) = openAudio();
        using MainViewModel disposable = main;
        if (hasSelection)
        {
            main.AudioEditor.SetSelection(2.0, 4.0);
        }

        main.CutSelectionCommand.Execute(null);
        Assert.Equal(remainingClips, clip.Track.Clips.Count);
    }

    [Fact]
    public void RangeCommands_Reverse_CloseGap_AndNewTrack()
    {
        (MainViewModel main, ClipViewModel clip, _) = openAudio();
        using MainViewModel disposable = main;
        TrackViewModel track = clip.Track;
        main.AudioEditor.SetSelection(2.0, 4.0);
        findEntry(main.AudioEditor.CreateRangeCard()!.Entries, "Card_Reverse", main).Command!.Execute(null);
        Assert.Equal([false, true, false], track.Clips.OrderBy(candidate => candidate.StartBeat).Select(candidate => candidate.Definition.Audio!.IsReversed));
        main.UndoCommand.Execute(null);

        ClipViewModel whole = Assert.Single(track.Clips);
        main.OpenClipInEditor(whole);
        main.AudioEditor.SetSelection(2.0, 4.0);
        findEntry(main.AudioEditor.CreateRangeCard()!.Entries, "Card_RemoveAndClose", main).Command!.Execute(null);
        ClipViewModel[] clips = [.. track.Clips.OrderBy(candidate => candidate.StartBeat)];
        Assert.Equal(clips[0].EndBeat, clips[1].StartBeat, 6);
        Assert.Equal(6.0, clips.Sum(candidate => candidate.LengthBeats), 6);

        main.OpenClipInEditor(clips[1]);
        main.AudioEditor.SetSelection(1.0, 3.0);
        int trackCount = main.Tracks.Count;
        findEntry(main.AudioEditor.CreateRangeCard()!.Entries, "Card_CopyToNewTrack", main).Command!.Execute(null);
        Assert.Equal(trackCount + 1, main.Tracks.Count);
        Assert.Contains(main.Tracks, candidate => candidate.IsAudioTrack && candidate.Clips.Count == 1 && Math.Abs(candidate.Clips[0].LengthBeats - 2.0) < 1e-6 && Math.Abs(candidate.Clips[0].StartBeat - clips[1].StartBeat - 1.0) < 1e-6);
    }

    [Fact]
    public void WholeClipCard_WithoutSelection_ChangesTheClip_AndOffersNoDeadSliders()
    {
        (MainViewModel main, _, AudioClipContent audio) = openAudio();
        using MainViewModel disposable = main;
        EditorCardViewModel card = main.AudioEditor.CreateRangeCard()!;
        slider(card, 0).Value = -6.0;
        slider(card, 1).Value = 3.0;
        slider(card, 2).Value = 1.0;
        slider(card, 3).Value = 2.0;
        Assert.Equal((-6.0, 3, 1.0, 2.0), (audio.GainDecibels, audio.TransposeSemitones, audio.FadeInBeats, audio.FadeOutBeats));
    }

    [Fact]
    public void Split_KeepsWarpMarkersAndTakesInBothParts()
    {
        MidiClipDefinition front = new()
        {
            LengthBeats = 8.0,
            Audio = new AudioClipContent
            {
                IsWarped = true,
                SourceTempoBeatsPerMinute = 120.0,
                Takes = [new AudioTakeDefinition { Name = "A" }, new AudioTakeDefinition { Name = "B" }],
                WarpMarkers = [new WarpMarker { Beat = 2.0, SourceSeconds = 1.3 }, new WarpMarker { Beat = 6.0, SourceSeconds = 2.9 }],
                CompSegments = [new AudioCompSegment { StartBeat = 0.0, TakeIndex = 0 }, new AudioCompSegment { StartBeat = 3.0, TakeIndex = 1 }, new AudioCompSegment { StartBeat = 7.0, TakeIndex = 0 }],
            },
        };
        MidiClipDefinition original = front.Clone();
        MidiClipDefinition back = ClipSplitting.SplitOff(front, 4.0, 120.0);
        foreach (double beat in new[] { 4.0, 5.0, 6.0, 7.5 })
        {
            Assert.Equal(
                ClipAudioRenderer.BeatToSourceSeconds(original.Audio!, beat),
                back.Audio!.SourceOffsetSeconds + ClipAudioRenderer.BeatToSourceSeconds(back.Audio, beat - 4.0),
                6);
        }

        Assert.Equal([(0.0, 1), (3.0, 0)], back.Audio!.CompSegments.Select(segment => (segment.StartBeat, segment.TakeIndex)));
        Assert.Equal(2, front.Audio!.CompSegments.Count);
    }
}
