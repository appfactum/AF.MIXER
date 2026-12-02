using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Aus dem Browser zwischen zwei Spuren ablegen: Die neue Spur entsteht an der Einfügemarke.</summary>
public sealed class NewTrackBetweenTests
{
    [Fact]
    public void Mark_ShowsBeforeOrAfterOneTrackOnly_AndCanBeCleared()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.True(main.Tracks.Count >= 3);

        main.ShowNewTrackMark(main.Tracks[1], TrackDropPlacement.Before);
        Assert.Equal(TrackDropPlacement.Before, main.Tracks[1].MoveDrop);
        main.ShowNewTrackMark(main.Tracks[2], TrackDropPlacement.After);
        Assert.Equal(TrackDropPlacement.None, main.Tracks[1].MoveDrop);
        Assert.Equal(TrackDropPlacement.After, main.Tracks[2].MoveDrop);

        main.ClearNewTrackMark();
        Assert.All(main.Tracks, track => Assert.Equal(TrackDropPlacement.None, track.MoveDrop));
    }

    [Fact]
    public void ANewTrack_LandsAtThePlacement_Once_AndUndoRemovesItInOneStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        string[] names = [.. main.Tracks.Select(track => track.Name)];
        int count = names.Length;

        main.SetNewTrackPlacement(main.Tracks[1], TrackDropPlacement.Before);
        main.AddTrack(AF.Mixer.Model.InstrumentKind.Organ);
        Assert.Equal(count + 1, main.Tracks.Count);
        Assert.Equal(AF.Mixer.Model.InstrumentKind.Organ, main.Tracks[1].InstrumentKind);
        Assert.Equal(names[0], main.Tracks[0].Name);
        Assert.Equal(names[1], main.Tracks[2].Name);
        Assert.Same(main.Tracks[1], main.SelectedTrack);

        // Die Vormerkung galt nur einmal: die nächste Spur kommt wieder ans Ende.
        main.AddTrack(AF.Mixer.Model.InstrumentKind.Keys);
        Assert.Equal(AF.Mixer.Model.InstrumentKind.Keys, main.Tracks[^1].InstrumentKind);

        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.Equal(names, main.Tracks.Select(track => track.Name).ToArray());
    }

    [Fact]
    public void After_PutsItBehindTheTrack_AndALoopGetsItsNewTrackThereToo()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel anchor = main.Tracks[0];
        string second = main.Tracks[1].Name;
        LoopItemViewModel loop = main.Browser.Loops.AllLoops.First(item => item.Generated is not null);

        main.Browser.Loops.InsertForm = LoopInsertForm.Midi;
        main.SetNewTrackPlacement(anchor, TrackDropPlacement.After);
        main.Browser.Loops.AddAsNewTrackCommand.Execute(loop);

        Assert.Equal(loop.Name, main.Tracks[1].Name);
        Assert.Single(main.Tracks[1].Clips);
        Assert.Equal(second, main.Tracks[2].Name);
    }

    [Fact]
    public void WithoutPlacement_OrWithATrackThatIsGone_TheNewTrackGoesToTheEnd()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.SetNewTrackPlacement(main.Tracks[0], TrackDropPlacement.Before);
        main.SetNewTrackPlacement(null, TrackDropPlacement.None);
        main.AddTrack(AF.Mixer.Model.InstrumentKind.Organ);
        Assert.Equal(AF.Mixer.Model.InstrumentKind.Organ, main.Tracks[^1].InstrumentKind);
    }
}
