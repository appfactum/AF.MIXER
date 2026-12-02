using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Aufnahme im Einstieg: immer die gewählte Spur, höchstens eine Spur aufnahmebereit.</summary>
public sealed class BeginnerRecordingTests
{
    [Fact]
    public void Beginner_ArmIsExclusive_SelectsTrack_AndFollowsSelection()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        main.AddAudioTrack();
        main.AddAudioTrack();
        TrackViewModel first = main.Tracks[^2];
        TrackViewModel second = main.Tracks[^1];

        first.IsRecordArmed = true;
        Assert.Same(first, main.SelectedTrack);
        second.IsRecordArmed = true;
        Assert.False(first.IsRecordArmed);
        Assert.Same(second, main.SelectedTrack);
        Assert.Same(second, main.RecordTargetTrack);

        main.SelectTrack(first);
        Assert.False(second.IsRecordArmed);
        Assert.Same(first, main.RecordTargetTrack);
    }

    [Fact]
    public void Beginner_RecordGoesToSelectedTrack_EvenIfAnotherWasArmedBefore()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel main = CreateMainViewModel(audioOutputService);
        main.AddAudioTrack();
        main.AddAudioTrack();
        TrackViewModel armed = main.Tracks[^2];
        TrackViewModel selected = main.Tracks[^1];
        armed.IsRecordArmed = true;
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        main.SelectTrack(selected);
        audioOutputService.Engine!.LiveInput.Configure(2);

        main.ToggleRecordCommand.Execute(null);
        Assert.True(main.IsRecording);
        Assert.True(selected.IsRecordArmed);
        Assert.False(armed.IsRecordArmed);
        main.ToggleRecordCommand.Execute(null);
        Assert.False(main.IsRecording);
    }

    [Fact]
    public void Standard_KeepsSeveralArmedTracks()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        main.AddAudioTrack();
        main.AddAudioTrack();
        TrackViewModel first = main.Tracks[^2];
        TrackViewModel second = main.Tracks[^1];
        first.IsRecordArmed = true;
        second.IsRecordArmed = true;
        main.SelectTrack(first);
        Assert.True(first.IsRecordArmed && second.IsRecordArmed);
    }

    [Fact]
    public void SimpleMixHeight_IsStoredSeparately_AndClamped()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        double dock = main.DockHeight;
        main.SimpleMixHeight = 320.0;
        Assert.Equal(320.0, main.SimpleMixHeight);
        Assert.Equal(dock, main.DockHeight);
        main.SimpleMixHeight = 20.0;
        Assert.Equal(170.0, main.SimpleMixHeight);
    }
}

/// <summary>Solo im Spurkopf schaltet die anderen Solos aus.</summary>
public sealed class SoloOnlyTests
{
    [Fact]
    public void SoloOnly_ClearsOtherSolos()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AddAudioTrack();
        main.AddAudioTrack();
        TrackViewModel first = main.Tracks[^2];
        TrackViewModel second = main.Tracks[^1];
        first.IsSoloed = true;
        main.SoloOnly(second);
        Assert.False(first.IsSoloed);
        Assert.True(second.IsSoloed);
    }
}
