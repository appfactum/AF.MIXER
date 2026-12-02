using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Spurkopf: die Schaltfläche mit der Klaviatur öffnet das Instrument genau dieser Spur.</summary>
public sealed class TrackHeaderInstrumentButtonTests
{
    [Fact]
    public void Button_OpensTheInstrumentOfItsTrack_SelectsIt_AndBringsAnOpenWindowToFront()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.True(main.Tracks.Count >= 2);
        TrackViewModel other = main.Tracks.First(track => !track.IsAudioTrack && !ReferenceEquals(track, main.SelectedTrack));
        int activations = 0;
        main.InstrumentEditorActivationRequested += (_, _) => activations++;

        Assert.True(main.OpenTrackInstrumentCommand.CanExecute(other));
        main.OpenTrackInstrumentCommand.Execute(other);
        Assert.Same(other, main.SelectedTrack);
        Assert.Single(main.InstrumentEditors, editor => ReferenceEquals(editor.Track, other));

        // Zweiter Klick: kein zweites Fenster, das offene kommt nach vorn.
        main.OpenTrackInstrumentCommand.Execute(other);
        Assert.Single(main.InstrumentEditors, editor => ReferenceEquals(editor.Track, other));
        Assert.Equal(1, activations);
    }

    [Fact]
    public void Button_IsNotAvailableOnAudioTracks()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel audio = main.Tracks.First(track => track.IsAudioTrack);
        int before = main.InstrumentEditors.Count;

        Assert.False(audio.IsInstrumentTrack);
        Assert.False(main.OpenTrackInstrumentCommand.CanExecute(audio));
        Assert.False(main.OpenTrackInstrumentCommand.CanExecute(null));
        main.OpenTrackInstrumentCommand.Execute(audio);
        Assert.Equal(before, main.InstrumentEditors.Count);
    }
}
