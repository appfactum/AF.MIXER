using AF.Mixer.Model;
using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

public sealed class ArrangementBusRowTests
{
    [Fact]
    public void GroupBuses_AppearAsFoldersWithTheirTracksIndented()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.LoadProject(WithTracks(main.Project, 3), projectFilePath: null);

        TrackViewModel first = main.Tracks[0];
        TrackViewModel third = main.Tracks[2];
        GroupBusDefinition bus = main.CreateGroupBus([first, third]);

        List<object> rows = [.. main.Arrangement.Rows];
        ArrangementBusRowViewModel busRow = Assert.Single(rows.OfType<ArrangementBusRowViewModel>());
        Assert.Equal(bus.Identifier, busRow.Definition.Identifier);
        Assert.Equal(2, busRow.MemberTracks.Count);
        Assert.True(busRow.HasChannel);
        Assert.Equal(0, rows.IndexOf(busRow)); // an der Stelle der ersten enthaltenen Spur

        TrackViewModel firstInRows = (TrackViewModel)rows[1];
        TrackViewModel secondInRows = (TrackViewModel)rows[2];
        Assert.Equal(1, firstInRows.ArrangementIndentLevel);
        Assert.Equal(1, secondInRows.ArrangementIndentLevel);
        Assert.Equal(0, main.Tracks[1].ArrangementIndentLevel);

        // Zuklappen verbirgt die Spuren (und wird im Projekt gemerkt), Aufklappen zeigt sie wieder.
        busRow.ToggleExpandedCommand.Execute(null);
        Assert.True(main.Project.GroupBuses.Single().IsCollapsedInArrangement);
        Assert.Equal(main.Tracks.Count - 1, main.Arrangement.Rows.Count);
        Assert.Equal(first.Runtime.Definition.Clips.Count + third.Runtime.Definition.Clips.Count, ((ArrangementBusRowViewModel)main.Arrangement.Rows[0]).SummaryClips.Count);
        ((ArrangementBusRowViewModel)main.Arrangement.Rows[0]).ToggleExpandedCommand.Execute(null);
        Assert.Equal(main.Tracks.Count + 1, main.Arrangement.Rows.Count);

        // Return-Busse (Hall, Echo) erscheinen nicht als Zeilen.
        Assert.DoesNotContain(main.Arrangement.Rows, row => row is ReturnBusChannelViewModel);
    }

    [Fact]
    public void NestedBuses_AreIndentedTwice()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.LoadProject(WithTracks(main.Project, 2), projectFilePath: null);
        GroupBusDefinition inner = main.CreateGroupBus([main.Tracks[0]]);
        GroupBusDefinition outer = main.CreateGroupBus([]);
        main.SetGroupBusOutput(main.Project.GroupBuses.Single(bus => bus.Identifier == inner.Identifier), outer.Identifier);

        List<ArrangementBusRowViewModel> busRows = [.. main.Arrangement.Rows.OfType<ArrangementBusRowViewModel>()];
        Assert.Equal(2, busRows.Count);
        Assert.Equal(outer.Identifier, busRows[0].Definition.Identifier);
        Assert.Equal(0, busRows[0].IndentLevel);
        Assert.Equal(1, busRows[1].IndentLevel);
        Assert.Equal(2, main.Tracks[0].ArrangementIndentLevel);
        Assert.Single(busRows[0].MemberTracks);
    }

    [Fact]
    public void ClipMenu_OffersOpenSplitAndDelete()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        ClipViewModel clip = main.Tracks.SelectMany(track => track.Clips).First(candidate => !candidate.IsAudio);
        IReadOnlyList<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> menu = main.BuildClipMenu(clip);
        Assert.Contains(menu, entry => entry.Title == "Menu_Delete");
        Assert.Contains(menu, entry => entry.Title is "ClipMenu_OpenPianoRoll" or "ClipMenu_OpenDrumEditor");
        int before = clip.Track.Clips.Count;
        menu[^1].Command!.Execute(null);
        Assert.Equal(before - 1, clip.Track.Clips.Count);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, main.Tracks.First(track => track.Clips.Count == before || track.Runtime.Definition.Clips.Count == before).Clips.Count);
    }

    [Fact]
    public void DockHeight_HasNoFixedUpperLimit()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.DockHeight = 900;
        Assert.Equal(900, main.DockHeight);
    }

    private static ProjectDocument WithTracks(ProjectDocument project, int count)
    {
        ProjectDocument copy = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        while (copy.Tracks.Count < count)
        {
            ProjectDocument single = new() { Tracks = [copy.Tracks[0]] };
            TrackDefinition track = ProjectSerializer.FromJson(ProjectSerializer.ToJson(single)).Tracks[0];
            track.Identifier = Guid.NewGuid();
            track.Name += " " + copy.Tracks.Count;
            copy.Tracks.Add(track);
        }

        return copy;
    }
}
