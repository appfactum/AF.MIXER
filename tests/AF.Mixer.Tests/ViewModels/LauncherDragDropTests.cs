using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Launcher;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Ziehen zwischen Arrangement und Clip-Launcher: Clip in Slot, Slot in Spur, Slot zu Slot.</summary>
public sealed class LauncherDragDropTests
{
    [Fact]
    public void ArrangementClip_DroppedOnASlot_IsCopiedAndStaysInTheArrangement()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 2);
        ClipViewModel clip = track.AddClip(NoteClip("Riff", startBeat: 8.0), "Edit_AddClip");
        int arrangementClips = track.Clips.Count;

        Assert.True(main.ClipLauncher.DropClip(slot, clip));

        Assert.True(slot.HasClip);
        Assert.Equal("Riff", slot.Definition!.Clip.Name);
        Assert.Equal(0.0, slot.Definition.Clip.StartBeat);
        Assert.Single(slot.Definition.Clip.Notes);
        Assert.False(ReferenceEquals(slot.Definition.Clip, clip.Definition));
        Assert.Equal(arrangementClips, track.Clips.Count);
        Assert.Equal(8.0, clip.Definition.StartBeat);

        main.UndoCommand.Execute(null);
        Assert.False(slot.HasClip);
        Assert.Equal(arrangementClips, track.Clips.Count);
    }

    [Fact]
    public void SlotClip_DroppedOnATrack_LandsAtTheBeatAndTheSlotStaysFilled()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel track, LauncherSlotViewModel slot) = FirstMidiSlot(main, sceneIndex: 0);
        main.ClipLauncher.SetSlot(slot, NoteClip("Bass", startBeat: 0.0), "Edit_LauncherSetClip");
        int before = track.Clips.Count;

        ClipViewModel? dropped = ClipLauncherViewModel.DropSlotOnTrack(slot, track, 12.0);

        Assert.NotNull(dropped);
        Assert.Equal(before + 1, track.Clips.Count);
        Assert.Equal(12.0, dropped!.Definition.StartBeat);
        Assert.Equal("Bass", dropped.Definition.Name);
        Assert.Single(dropped.Definition.Notes);
        Assert.True(slot.HasClip);
        Assert.False(ReferenceEquals(slot.Definition!.Clip, dropped.Definition));

        main.UndoCommand.Execute(null);
        Assert.Equal(before, track.Clips.Count);
        Assert.True(slot.HasClip);
    }

    [Fact]
    public void ClipsOnlyFitTracksOfTheirKind()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        (TrackViewModel midiTrack, LauncherSlotViewModel midiSlot) = FirstMidiSlot(main, sceneIndex: 0);
        TrackViewModel audioTrack = main.Tracks.First(item => item.IsAudioTrack);
        LauncherSlotViewModel audioSlot = main.ClipLauncher.Columns[main.Tracks.IndexOf(audioTrack)].Slots[0];
        ClipViewModel clip = midiTrack.AddClip(NoteClip("Riff", startBeat: 0.0), "Edit_AddClip");
        main.ClipLauncher.SetSlot(midiSlot, NoteClip("Bass", startBeat: 0.0), "Edit_LauncherSetClip");
        int audioClips = audioTrack.Clips.Count;

        Assert.False(main.ClipLauncher.DropClip(audioSlot, clip));
        Assert.False(audioSlot.HasClip);
        Assert.Null(ClipLauncherViewModel.DropSlotOnTrack(midiSlot, audioTrack, 4.0));
        Assert.Equal(audioClips, audioTrack.Clips.Count);
        Assert.False(main.ClipLauncher.CopySlot(midiSlot, audioSlot));
    }

    [Fact]
    public void SlotToSlot_CopiesTheClip()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (_, LauncherSlotViewModel source) = FirstMidiSlot(main, sceneIndex: 0);
        (_, LauncherSlotViewModel target) = FirstMidiSlot(main, sceneIndex: 3);
        main.ClipLauncher.SetSlot(source, NoteClip("Bass", startBeat: 0.0), "Edit_LauncherSetClip");

        Assert.False(main.ClipLauncher.CopySlot(source, source));
        Assert.False(main.ClipLauncher.CopySlot(target, source)); // leere Quelle
        Assert.True(main.ClipLauncher.CopySlot(source, target));

        Assert.True(source.HasClip);
        Assert.Equal("Bass", target.Definition!.Clip.Name);
        Assert.False(ReferenceEquals(source.Definition!.Clip, target.Definition.Clip));
    }

    [Fact]
    public void DraggedSlotClip_ShowsAPhantomOnlyOnTracksOfItsKind()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel midiTrack = main.Tracks.First(item => !item.IsAudioTrack);
        TrackViewModel audioTrack = main.Tracks.First(item => item.IsAudioTrack);

        main.Arrangement.BeginLauncherClipDrag(NoteClip("Bass", startBeat: 0.0));

        Assert.NotNull(main.Arrangement.LoopDrag);
        Assert.Null(main.Arrangement.LoopDrag!.Target);
        Assert.False(main.Arrangement.UpdateLoopDrag(audioTrack, 4.0));
        Assert.True(main.Arrangement.UpdateLoopDrag(midiTrack, 4.0));
        Assert.Same(midiTrack, main.Arrangement.LoopDrag!.Target);
        Assert.Equal(4.0, main.Arrangement.LoopDrag.StartBeat);

        main.Arrangement.EndLoopDrag();
        Assert.Null(main.Arrangement.LoopDrag);
    }

    private static MidiClipDefinition NoteClip(string name, double startBeat)
    {
        MidiClipDefinition clip = new() { Name = name, StartBeat = startBeat, LengthBeats = 4 };
        clip.Notes.Add(new NoteDefinition { StartBeat = 1.0, LengthBeats = 1.0, NoteNumber = 60 });
        return clip;
    }

    private static (TrackViewModel Track, LauncherSlotViewModel Slot) FirstMidiSlot(MainViewModel main, int sceneIndex)
    {
        TrackViewModel track = main.Tracks.First(item => !item.IsAudioTrack);
        LauncherSlotViewModel slot = main.ClipLauncher.Columns[main.Tracks.IndexOf(track)].Slots[sceneIndex];
        return (track, slot);
    }
}
