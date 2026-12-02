using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

public sealed class EditorFollowsSelectionTests
{
    [Fact]
    public void PianoRoll_OffersTheSelectedClipWhenShown()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = main.Tracks.First(candidate => candidate.Runtime.Definition.InstrumentKind != AF.Mixer.Model.InstrumentKind.Audio);
        ClipViewModel first = track.CreateClip(40, 4);
        ClipViewModel second = track.CreateClip(48, 4);

        main.Arrangement.SelectClip(first);
        main.ActiveView = WorkspaceView.PianoRoll;
        Assert.Same(first, main.PianoRoll.Clip!);

        // Auch wenn schon ein anderer Clip offen war: der gewählte wird angeboten.
        main.ActiveView = WorkspaceView.Arrangement;
        main.Arrangement.SelectClip(second);
        Assert.Same(first, main.PianoRoll.Clip!); // Piano-Roll nicht sichtbar: nichts ändern
        main.ActiveDockTab = DockTab.PianoRoll;
        Assert.Same(second, main.PianoRoll.Clip!);

        // Solange sie sichtbar ist, folgt sie der Auswahl.
        main.Arrangement.SelectClip(first);
        Assert.Same(first, main.PianoRoll.Clip!);
    }

    [Fact]
    public void MixerFullView_ShowsDeviceChainOfSelectedTrack()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        main.ActiveView = WorkspaceView.Mixer;
        Assert.True(main.IsMixerDeviceChainVisible);

        TrackViewModel track = main.Tracks[^1];
        main.SelectTrack(track);
        Assert.Same(main.Devices!.TargetFor(track)!, main.Devices.SelectedTarget!);

        main.Devices.SelectedTarget = main.Devices.MasterTarget;
        main.SelectTrack(track); // erneuter Klick auf dieselbe Spur
        Assert.Same(main.Devices.TargetFor(track)!, main.Devices.SelectedTarget!);

        // „Effekte“ im Kanalzug bleibt im Mixer, die Kette steht darunter.
        main.ShowTrackDevicesCommand.Execute(main.Tracks[0]);
        Assert.Equal(WorkspaceView.Mixer, main.ActiveView);
        Assert.Same(main.Devices.TargetFor(main.Tracks[0])!, main.Devices.SelectedTarget!);

        main.MixerDeviceChainHeight = 5000;
        Assert.Equal(5000, main.MixerDeviceChainHeight); // keine feste Obergrenze mehr (begrenzt nur der Platz)

        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.False(main.IsMixerDeviceChainVisible);
    }
}
