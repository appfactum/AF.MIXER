using AF.Mixer.Model;
using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Clips mit der Maus von Spur zu Spur ziehen: verschieben, mit Strg kopieren, nur auf Spuren derselben Art.</summary>
public class ClipTransferTests
{
    [Fact]
    public void MovingAClipToAnotherTrack_IsOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel source, TrackViewModel target) = TwoInstrumentTracks(main);
        ClipViewModel clip = source.Clips[0];
        int sourceCount = source.Clips.Count;
        int targetCount = target.Clips.Count;
        string name = clip.Name;
        int notes = clip.Definition.Notes.Count;
        int undoBefore = main.UndoHistory.UndoCount;

        main.Arrangement.UpdateClipDrag(clip, target, 8.0, isCopy: false);
        Assert.Equal(ClipDropKind.Target, main.Arrangement.DropKindFor(target));
        Assert.Equal(ClipDropKind.Possible, main.Arrangement.DropKindFor(source));
        ClipViewModel? moved = main.Arrangement.DropClip();

        Assert.NotNull(moved);
        Assert.Same(target, moved!.Track);
        Assert.Equal(8.0, moved.StartBeat);
        Assert.Equal(name, moved.Name);
        Assert.Equal(notes, moved.Definition.Notes.Count);
        Assert.Equal(sourceCount - 1, source.Clips.Count);
        Assert.Equal(targetCount + 1, target.Clips.Count);
        Assert.Equal(sourceCount - 1, source.Runtime.Definition.Clips.Count);
        Assert.Same(moved, main.Arrangement.SelectedClip);
        Assert.Null(main.Arrangement.ClipDrag);
        Assert.Equal(undoBefore + 1, main.UndoHistory.UndoCount);

        // Ein Rückgängig stellt beide Spuren wieder her, ein Wiederholen verschiebt erneut.
        main.UndoCommand.Execute(null);
        Assert.Equal(sourceCount, source.Clips.Count);
        Assert.Equal(targetCount, target.Clips.Count);
        main.RedoCommand.Execute(null);
        Assert.Equal(sourceCount - 1, source.Clips.Count);
        Assert.Equal(targetCount + 1, target.Clips.Count);
    }

    [Fact]
    public void WithControl_TheClipIsCopied_AlsoWithinItsOwnTrack()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel source, TrackViewModel target) = TwoInstrumentTracks(main);
        ClipViewModel clip = source.Clips[0];
        int sourceCount = source.Clips.Count;
        int targetCount = target.Clips.Count;

        main.Arrangement.UpdateClipDrag(clip, target, 12.0, isCopy: true);
        ClipViewModel? copy = main.Arrangement.DropClip();
        Assert.NotNull(copy);
        Assert.Same(target, copy!.Track);
        Assert.Equal(sourceCount, source.Clips.Count);
        Assert.Equal(targetCount + 1, target.Clips.Count);
        Assert.NotSame(clip.Definition, copy.Definition);
        Assert.Equal(clip.Definition.Notes.Count, copy.Definition.Notes.Count);

        // Kopie in derselben Spur an neuer Stelle; das Original bleibt, wo es war.
        double originalStart = clip.StartBeat;
        main.Arrangement.UpdateClipDrag(clip, source, 40.0, isCopy: true);
        ClipViewModel? second = main.Arrangement.DropClip();
        Assert.NotNull(second);
        Assert.Equal(sourceCount + 1, source.Clips.Count);
        Assert.Equal(40.0, second!.StartBeat);
        Assert.Equal(originalStart, source.Clips[0].StartBeat);
    }

    [Fact]
    public void TracksOfTheOtherKind_RefuseTheClip_AndDroppingNowhereDoesNothing()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        (TrackViewModel source, _) = TwoInstrumentTracks(main);
        main.AddAudioTrackCommand.Execute(null);
        TrackViewModel audioTrack = main.Tracks.Last(track => track.IsAudioTrack);
        source = main.Tracks.First(track => !track.IsAudioTrack && track.Clips.Count > 0);
        ClipViewModel clip = source.Clips[0];
        int sourceCount = source.Clips.Count;
        int undoBefore = main.UndoHistory.UndoCount;

        Assert.False(audioTrack.CanReceiveClip(clip));
        main.Arrangement.UpdateClipDrag(clip, audioTrack, 4.0, isCopy: false);
        Assert.Equal(ClipDropKind.Forbidden, main.Arrangement.DropKindFor(audioTrack));
        Assert.Null(main.Arrangement.DropClip());
        Assert.Equal(sourceCount, source.Clips.Count);
        Assert.Empty(audioTrack.Clips);

        // Über keiner Spur losgelassen: nichts geschieht.
        main.Arrangement.UpdateClipDrag(clip, null, 4.0, isCopy: true);
        Assert.Equal(ClipDropKind.Possible, main.Arrangement.DropKindFor(source));
        Assert.Null(main.Arrangement.DropClip());
        Assert.Equal(sourceCount, source.Clips.Count);
        Assert.Equal(undoBefore, main.UndoHistory.UndoCount);
        Assert.Equal(ClipDropKind.None, main.Arrangement.DropKindFor(source));
    }

    private static (TrackViewModel Source, TrackViewModel Target) TwoInstrumentTracks(MainViewModel main)
    {
        TrackViewModel source = main.Tracks.First(track => !track.IsAudioTrack && track.Clips.Count > 0);
        TrackViewModel target = main.Tracks.First(track => !track.IsAudioTrack && !ReferenceEquals(track, source));
        return (source, target);
    }
}
