using AF.Mixer.Model;
using AF.Mixer.Plugins;
using AF.Mixer.PluginInterop;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Routing;

namespace AF.Mixer.Tests.ViewModels;

public sealed class UiRoundTwoTests
{
    private static readonly int[] AMinorTones = [57, 60, 64];

    [Fact]
    public void Routing_ArrangeSpreadsColumnsOverTheViewportWithoutOverlap()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        RoutingViewModel routing = main.Routing;
        routing.Refresh();
        routing.ViewportWidth = 1600;
        routing.ViewportHeight = 700;
        main.Project.RoutingLayout.Add(new RoutingNodePosition { NodeKey = "master", X = 5, Y = 5 });
        routing.Arrange();
        Assert.Empty(main.Project.RoutingLayout);

        List<RoutingNodeViewModel> nodes = [.. routing.Nodes];
        Assert.All(nodes, node => Assert.InRange(node.X, 0, 1600 - RoutingNodeViewModel.NodeWidth));
        for (int first = 0; first < nodes.Count; first++)
        {
            for (int second = first + 1; second < nodes.Count; second++)
            {
                bool overlapX = Math.Abs(nodes[first].X - nodes[second].X) < RoutingNodeViewModel.NodeWidth;
                bool overlapY = Math.Abs(nodes[first].Y - nodes[second].Y) < RoutingNodeViewModel.NodeHeight;
                Assert.False(overlapX && overlapY, nodes[first].Title + " / " + nodes[second].Title);
            }
        }

        // Spalten von links nach rechts: Spuren vor dem Master, Master vor dem Ausgang; die Fläche wird genutzt.
        double trackX = nodes.Where(node => node.Kind == RoutingNodeKind.Track).Max(node => node.X);
        double masterX = nodes.Single(node => node.Kind == RoutingNodeKind.Master).X;
        double outputX = nodes.Where(node => node.Kind == RoutingNodeKind.Output).Min(node => node.X);
        Assert.True(trackX < masterX && masterX < outputX);
        Assert.True(outputX > 1600 * 0.6);

        // Nach einem Neuaufbau bleibt die Anordnung.
        double before = masterX;
        routing.Refresh();
        Assert.Equal(before, routing.Nodes.Single(node => node.Kind == RoutingNodeKind.Master).X);
    }

    [Fact]
    public void LearningProgress_BelongsToTheProject()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Project.Learning = new LearningState();
        main.Coach.StartPathCommand.Execute(main.Coach.PathChoices.First(choice => choice.Identifier == "loops"));
        Assert.Equal("loops", main.Project.Learning.ActivePath);
        Assert.Equal(string.Empty, main.AppSettings.ActiveLearningPath);

        LearningState loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(main.Project)).Learning;
        Assert.Equal("loops", loaded.ActivePath);
    }

    [Fact]
    public void InstrumentPlugins_AppearInAddTrackAndChangeInstrumentMenus()
    {
        PluginDescription synth = new() { Format = PluginFormat.Vst3, Path = "/x.vst3", ClassId = "SYN", Name = "Test Synth", Vendor = "Maker", Kind = PluginKind.Instrument };
        PluginRuntime.Registry.Replace([new PluginFileRecord { Path = "/x.vst3", Plugins = [synth] }]);
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        static IEnumerable<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> Flatten(IEnumerable<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> entries)
            => entries.SelectMany(entry => new[] { entry }.Concat(Flatten(entry.Children)));
        Assert.Contains(Flatten(main.AddTrackMenu), entry => entry.Title.StartsWith("Test Synth", StringComparison.Ordinal));
        TrackViewModel track = main.Tracks.First(candidate => !candidate.IsAudioTrack);
        Assert.Contains(Flatten(track.SoundMenu), entry => entry.Title.StartsWith("Test Synth", StringComparison.Ordinal));
        PluginRuntime.Registry.Replace([]);
    }

    [Fact]
    public void ChordHelper_ShowsTheCurrentChordWithItsTones()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel keys = main.Tracks.First(track => !track.IsDrumTrack && !track.IsAudioTrack);
        ClipViewModel clip = keys.CreateClip(400, 8);
        clip.Definition.Notes.AddRange(AMinorTones.Select(note => new NoteDefinition { StartBeat = 0, LengthBeats = 4, NoteNumber = note }));
        main.Arrangement.SelectClip(clip);
        main.ActiveView = WorkspaceView.PianoRoll;
        PianoRollViewModel editor = main.PianoRoll;
        editor.RefreshHelpers();
        Assert.True(editor.IsChordHelperOpen);
        Assert.True(editor.HasCurrentChord);
        Assert.True(editor.CurrentChordName.StartsWith('A'), editor.CurrentChordName);
        Assert.Equal(3, editor.CurrentChordKeys.Count(key => key.IsChordTone));
        Assert.Equal(12, editor.CurrentChordKeys.Count);
        Assert.True(editor.IsCurrentChordTone(69));
        Assert.False(editor.IsCurrentChordTone(62));
        Assert.Equal(1, editor.ChordTrack.Count(entry => entry.IsCurrent));
        Assert.All(editor.SuggestedChords, choice => Assert.NotEmpty(choice.Description));
    }
}
