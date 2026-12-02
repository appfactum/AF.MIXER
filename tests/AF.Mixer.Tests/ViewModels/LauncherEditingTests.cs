using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Launcher;

namespace AF.Mixer.Tests.ViewModels;

public sealed class LauncherEditingTests
{
    [Fact]
    public void EmptySlot_DoubleClickCreatesAClipAndOpensItInTheEditor()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 1);

        slot.EditCommand.Execute(null);

        Assert.True(slot.HasClip);
        Assert.Equal(main.Project.TimeSignatureNumerator, slot.Definition!.Clip.LengthBeats);
        Assert.True(main.PianoRoll.IsLauncherClip);
        Assert.Equal(1, main.PianoRoll.LauncherSceneIndex);
        Assert.Same(track, main.PianoRoll.Track!);
        Assert.Null(main.Arrangement.SelectedClip);
        Assert.True(main.IsEditorTabVisible);
        Assert.Contains(main.ClipLauncher.SceneName(1), main.PianoRoll.Title, StringComparison.Ordinal);

        // Der Editor arbeitet auf einer Kopie: der Slot ändert sich erst mit dem Abschluss.
        Assert.False(ReferenceEquals(slot.Definition.Clip, main.PianoRoll.Clip!.Definition));
    }

    [Fact]
    public void EditedNotes_GoIntoTheSlotAsOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 0);
        main.ClipLauncher.SetSlot(slot, new MidiClipDefinition { Name = "Riff", LengthBeats = 4 }, "Edit_LauncherSetClip");
        main.OpenLauncherClipInEditor(track, 0);
        int arrangementClips = track.Runtime.Definition.Clips.Count;

        main.PianoRoll.AddNoteAt(1.0, 64);
        main.PianoRoll.CompleteGesture("Edit_AddNote");

        LauncherSlotDefinition definition = track.Runtime.Definition.LauncherSlots.Single(item => item.SceneIndex == 0);
        Assert.Single(definition.Clip.Notes);
        Assert.Equal(64, definition.Clip.Notes[0].NoteNumber);
        Assert.Equal(arrangementClips, track.Runtime.Definition.Clips.Count); // Arrangement bleibt unberührt

        main.UndoCommand.Execute(null);
        Assert.Empty(track.Runtime.Definition.LauncherSlots.Single(item => item.SceneIndex == 0).Clip.Notes);
        Assert.True(main.PianoRoll.IsLauncherClip);
        Assert.Empty(main.PianoRoll.Notes); // der Editor hat die alte Fassung nachgeladen

        main.RedoCommand.Execute(null);
        Assert.Single(main.PianoRoll.Notes);
    }

    [Fact]
    public void CancelledGesture_RestoresTheCopy()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 0);
        main.ClipLauncher.SetSlot(slot, new MidiClipDefinition { Name = "Riff", LengthBeats = 4 }, "Edit_LauncherSetClip");
        main.OpenLauncherClipInEditor(track, 0);
        main.PianoRoll.AddNoteAt(1.0, 64);
        main.PianoRoll.CancelGesture();
        Assert.Empty(main.PianoRoll.Notes);
        Assert.Empty(track.Runtime.Definition.LauncherSlots.Single(item => item.SceneIndex == 0).Clip.Notes);
    }

    [Fact]
    public void PlayingClip_PlaysTheEditedVersionInTheSamePhase()
    {
        AudioRecoveryTests.FakeAudioOutputService audio = new();
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(audio);
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 0);
        main.ClipLauncher.SetSlot(slot, new MidiClipDefinition { Name = "Riff", LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 60 }] }, "Edit_LauncherSetClip");
        PlaybackEngine engine = audio.Engine!;
        slot.LaunchCommand.Execute(null);
        float[] block = new float[256 * 2];
        for (int index = 0; index < 20; index++)
        {
            engine.RenderInterleaved(block);
        }

        MidiClipDefinition playing = track.Runtime.Launcher.ActiveClip!;
        long startSample = track.Runtime.Launcher.ActiveStartSample;
        main.OpenLauncherClipInEditor(track, 0);
        main.PianoRoll.AddNoteAt(2.0, 67);
        main.PianoRoll.CompleteGesture("Edit_AddNote");
        engine.RenderInterleaved(block);

        MidiClipDefinition replaced = track.Runtime.Launcher.ActiveClip!;
        Assert.False(ReferenceEquals(playing, replaced));
        Assert.Equal(2, replaced.Notes.Count);
        Assert.Equal(startSample, track.Runtime.Launcher.ActiveStartSample);
        main.ClipLauncher.Tick();
        Assert.Equal(LauncherSlotState.Playing, slot.State);

        // Rückgängig: der Clip spielt in der alten Fassung weiter (statt zu stoppen).
        main.UndoCommand.Execute(null);
        engine.RenderInterleaved(block);
        Assert.Single(track.Runtime.Launcher.ActiveClip!.Notes);
        main.PianoRoll.UpdatePlayhead(0, isPlaying: true);
    }

    [Fact]
    public void DeletingAScene_ClosesTheLauncherEditor()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 2);
        main.ClipLauncher.CreateEmptyClip(slot, bars: 2);
        Assert.True(main.PianoRoll.IsLauncherClip);
        main.ClipLauncher.DeleteScene(0);
        Assert.False(main.PianoRoll.IsLauncherClip);
        Assert.False(main.PianoRoll.HasClip);
        Assert.False(main.IsEditorTabVisible);
    }

    [Fact]
    public void SelectingAnArrangementClip_LeavesTheLauncherClip()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 0);
        main.ClipLauncher.CreateEmptyClip(slot, bars: 1);
        Assert.True(main.PianoRoll.IsLauncherClip);
        if (track.Clips.FirstOrDefault(clip => !clip.IsAudio) is ClipViewModel arrangementClip)
        {
            main.OpenClipInEditor(arrangementClip);
            Assert.False(main.PianoRoll.IsLauncherClip);
            Assert.Same(arrangementClip, main.PianoRoll.Clip!);
        }
    }

    private static (TrackViewModel Track, LauncherSlotViewModel Slot) FirstMidiSlot(MainViewModel main, int sceneIndex)
    {
        TrackViewModel track = main.Tracks.First(item => !item.IsAudioTrack);
        LauncherSlotViewModel slot = main.ClipLauncher.Columns[main.Tracks.IndexOf(track)].Slots[sceneIndex];
        return (track, slot);
    }
}
