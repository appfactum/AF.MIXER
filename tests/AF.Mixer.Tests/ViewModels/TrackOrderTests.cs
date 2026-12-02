using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Spuren per Ziehen umordnen – mit Routing im Arrangement, ohne im Mixer.</summary>
public sealed class TrackOrderTests
{
    private static MainViewModel Create() => AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());

    private static string[] Names(MainViewModel main) => [.. main.Tracks.Select(track => track.Name)];

    [Fact]
    public void Move_ReordersTracks_AndIsOneUndoStep()
    {
        using MainViewModel main = Create();
        string[] before = Names(main);
        Assert.True(before.Length >= 3);

        Assert.True(main.MoveTrack(main.Tracks[0], main.Tracks[2], TrackDropPlacement.After, adoptRouting: true));
        Assert.Equal([before[1], before[2], before[0], .. before[3..]], Names(main));
        Assert.Equal(before[0], main.SelectedTrack!.Name);

        main.UndoCommand.Execute(null);
        Assert.Equal(before, Names(main));
        main.RedoCommand.Execute(null);
        Assert.Equal(before[0], main.Tracks[2].Name);
    }

    [Fact]
    public void Move_ToTheSamePlace_ChangesNothing()
    {
        using MainViewModel main = Create();
        string[] before = Names(main);
        Assert.Null(main.ResolveTrackMove(main.Tracks[1], main.Tracks[0], TrackDropPlacement.After, adoptRouting: true));
        Assert.Null(main.ResolveTrackMove(main.Tracks[1], main.Tracks[2], TrackDropPlacement.Before, adoptRouting: true));
        Assert.Null(main.ResolveTrackMove(main.Tracks[1], main.Tracks[1], TrackDropPlacement.After, adoptRouting: true));
        Assert.Null(main.ResolveTrackMove(main.Tracks[1], main.Tracks[0], TrackDropPlacement.None, adoptRouting: true));
        Assert.False(main.MoveTrack(main.Tracks[^1], null, TrackDropPlacement.After, adoptRouting: true));
        Assert.Equal(before, Names(main));
    }

    [Fact]
    public void DropIntoABus_RoutesTheTrackThere_AndDroppingOutsideRoutesItBack()
    {
        using MainViewModel main = Create();
        string first = main.Tracks[0].Name;
        string outsider = main.Tracks[^1].Name;
        GroupBusDefinition bus = main.CreateGroupBus([main.Tracks[0], main.Tracks[1]]);
        ArrangementBusRowViewModel busRow = main.Arrangement.Rows.OfType<ArrangementBusRowViewModel>().Single();

        // Auf den Bus: die Spur läuft hinein und steht als erste darin.
        TrackViewModel moving = main.Tracks.First(track => track.Name == outsider);
        Assert.True(main.MoveTrack(moving, busRow, TrackDropPlacement.Into, adoptRouting: true));
        moving = main.Tracks.First(track => track.Name == outsider);
        Assert.Equal(bus.Identifier, moving.Runtime.Definition.OutputBusIdentifier);
        Assert.Equal(0, main.Tracks.IndexOf(moving));
        busRow = main.Arrangement.Rows.OfType<ArrangementBusRowViewModel>().Single();
        Assert.Equal(3, busRow.MemberTracks.Count);
        Assert.True(moving.IsInBus);

        // Hinter eine Spur außerhalb des Busses: sie läuft wieder dorthin, wohin diese läuft (Summe).
        TrackViewModel outside = main.Tracks.First(track => track.Runtime.Definition.OutputBusIdentifier == Guid.Empty);
        Assert.True(main.MoveTrack(moving, outside, TrackDropPlacement.After, adoptRouting: true));
        moving = main.Tracks.First(track => track.Name == outsider);
        Assert.Equal(Guid.Empty, moving.Runtime.Definition.OutputBusIdentifier);
        Assert.False(moving.IsInBus);

        // Zwischen zwei Spuren des Busses: sie übernimmt deren Bus.
        TrackViewModel member = main.Tracks.First(track => track.Name == first);
        Assert.True(main.MoveTrack(moving, member, TrackDropPlacement.After, adoptRouting: true));
        moving = main.Tracks.First(track => track.Name == outsider);
        Assert.Equal(bus.Identifier, moving.Runtime.Definition.OutputBusIdentifier);
        Assert.Equal(1, main.Tracks.IndexOf(moving));
    }

    [Fact]
    public void DropBeforeOrAfterABus_PlacesTheTrackAroundAllItsMembers()
    {
        using MainViewModel main = Create();
        Assert.True(main.Tracks.Count >= 4);
        string outsider = main.Tracks[^1].Name;
        main.CreateGroupBus([main.Tracks[1], main.Tracks[2]]);
        ArrangementBusRowViewModel busRow = main.Arrangement.Rows.OfType<ArrangementBusRowViewModel>().Single();
        int firstMember = busRow.MemberTracks.Min(member => main.Tracks.IndexOf(member));

        TrackViewModel moving = main.Tracks.First(track => track.Name == outsider);
        Assert.True(main.MoveTrack(moving, busRow, TrackDropPlacement.Before, adoptRouting: true));
        moving = main.Tracks.First(track => track.Name == outsider);
        Assert.Equal(firstMember, main.Tracks.IndexOf(moving));
        Assert.Equal(Guid.Empty, moving.Runtime.Definition.OutputBusIdentifier);

        // In der Anzeige steht die Spur direkt vor der Bus-Zeile.
        List<object> rows = [.. main.Arrangement.Rows];
        busRow = rows.OfType<ArrangementBusRowViewModel>().Single();
        Assert.Equal(rows.IndexOf(busRow) - 1, rows.IndexOf(moving));

        Assert.True(main.MoveTrack(moving, busRow, TrackDropPlacement.After, adoptRouting: true));
        moving = main.Tracks.First(track => track.Name == outsider);
        busRow = main.Arrangement.Rows.OfType<ArrangementBusRowViewModel>().Single();
        Assert.True(main.Tracks.IndexOf(moving) > busRow.MemberTracks.Max(member => main.Tracks.IndexOf(member)));
    }

    [Fact]
    public void MixerMove_KeepsTheRouting()
    {
        using MainViewModel main = Create();
        string outsider = main.Tracks[^1].Name;
        GroupBusDefinition bus = main.CreateGroupBus([main.Tracks[0], main.Tracks[1]]);
        TrackViewModel moving = main.Tracks.First(track => track.Name == outsider);
        Assert.True(main.MoveTrack(moving, main.Tracks[0], TrackDropPlacement.After, adoptRouting: false));
        moving = main.Tracks.First(track => track.Name == outsider);
        Assert.Equal(1, main.Tracks.IndexOf(moving));
        Assert.Equal(Guid.Empty, moving.Runtime.Definition.OutputBusIdentifier);
        Assert.Equal(bus.Identifier, main.Tracks[0].Runtime.Definition.OutputBusIdentifier);
    }

    [Fact]
    public void Drag_MarksTheTarget_AndCancelLeavesEverythingAsItWas()
    {
        using MainViewModel main = Create();
        string[] before = Names(main);
        TrackViewModel moving = main.Tracks[0];
        main.BeginTrackMove(moving);
        Assert.True(main.IsTrackMoveActive);
        Assert.True(moving.IsBeingMoved);

        Assert.True(main.UpdateTrackMove(main.Tracks[2], TrackDropPlacement.Before, adoptRouting: true));
        Assert.Equal(TrackDropPlacement.Before, main.Tracks[2].MoveDrop);

        // Weiter zur nächsten Zeile: nur dort steht die Marke.
        Assert.True(main.UpdateTrackMove(null, TrackDropPlacement.After, adoptRouting: true));
        Assert.True(main.IsTrackDropAtEnd);
        Assert.All(main.Tracks, track => Assert.Equal(TrackDropPlacement.None, track.MoveDrop));

        // Eine Stelle, an der sich nichts ändert, bekommt keine Marke.
        Assert.False(main.UpdateTrackMove(main.Tracks[1], TrackDropPlacement.Before, adoptRouting: true));
        Assert.False(main.IsTrackDropAtEnd);

        Assert.False(main.EndTrackMove(commit: false));
        Assert.False(moving.IsBeingMoved);
        Assert.False(main.IsTrackMoveActive);
        Assert.Equal(before, Names(main));
    }

    [Fact]
    public void Drag_CommitMovesToTheMarkedPlace()
    {
        using MainViewModel main = Create();
        string[] before = Names(main);
        main.BeginTrackMove(main.Tracks[0]);
        main.UpdateTrackMove(null, TrackDropPlacement.After, adoptRouting: true);
        Assert.True(main.EndTrackMove(commit: true));
        Assert.Equal([.. before[1..], before[0]], Names(main));
        Assert.False(main.IsTrackMoveActive);
        Assert.All(main.Tracks, track => Assert.False(track.IsBeingMoved));
    }

    [Fact]
    public void HeaderMenu_MovesUpAndDown_KeepingTheRouting()
    {
        using MainViewModel main = Create();
        string[] before = Names(main);
        Assert.False(main.MoveTrackBy(main.Tracks[0], -1));
        Assert.True(main.MoveTrackBy(main.Tracks[0], 1));
        Assert.Equal(before[0], main.Tracks[1].Name);
        // Dasselbe über das Menü des Spurkopfs; am Rand der Liste ist der Eintrag ausgegraut.
        AF.Mixer.ViewModels.Menus.MenuEntryViewModel up = main.Tracks[1].HeaderMenu.Single(entry => entry.Title == "Track_MoveUp");
        Assert.True(up.Command!.CanExecute(null));
        Assert.False(main.Tracks[0].HeaderMenu.Single(entry => entry.Title == "Track_MoveUp").Command!.CanExecute(null));
        Assert.False(main.Tracks[^1].HeaderMenu.Single(entry => entry.Title == "Track_MoveDown").Command!.CanExecute(null));
        up.Command.Execute(null);
        Assert.Equal(before, Names(main));
    }

    [Fact]
    public void Move_KeepsClipsAndSettingsOfEveryTrack()
    {
        using MainViewModel main = Create();
        Dictionary<string, (int Clips, double Volume)> before = main.Tracks.ToDictionary(track => track.Name, track => (track.Runtime.Definition.Clips.Count, track.Runtime.Definition.VolumeDecibels));
        main.MoveTrack(main.Tracks[0], null, TrackDropPlacement.After, adoptRouting: true);
        main.MoveTrack(main.Tracks[1], main.Tracks[0], TrackDropPlacement.Before, adoptRouting: true);
        Assert.Equal(before.Count, main.Tracks.Count);
        Assert.All(main.Tracks, track => Assert.Equal(before[track.Name], (track.Runtime.Definition.Clips.Count, track.Runtime.Definition.VolumeDecibels)));
    }
}
