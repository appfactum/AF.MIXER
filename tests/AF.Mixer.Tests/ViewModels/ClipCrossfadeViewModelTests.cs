using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Überblendung zweier überlappender Audio-Clips einstellen: Fenster ziehen, Verlauf wählen, zurückstellen, Menü.</summary>
public sealed class ClipCrossfadeViewModelTests
{
    private static (MainViewModel Main, TrackViewModel Track, ClipViewModel First, ClipViewModel Second) Create()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        ClipViewModel first = track.AddClip(Audio(100.0, 4.0), "Edit_CreateClip");
        ClipViewModel second = track.AddClip(Audio(102.0, 4.0), "Edit_CreateClip");
        return (main, track, first, second);
    }

    private static MidiClipDefinition Audio(double start, double length) => new()
    {
        StartBeat = start,
        LengthBeats = length,
        Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "Take 1", FilePath = "x.wav" }] },
    };

    private static ClipCrossfade Crossfade(TrackViewModel track, ClipViewModel later)
        => track.FindCrossfades().Single(crossfade => ReferenceEquals(crossfade.Later, later.Definition));

    [Fact]
    public void DraggingTheHandles_SetsTheWindow_AsOneUndoStep()
    {
        (MainViewModel main, TrackViewModel track, ClipViewModel first, ClipViewModel second) = Create();
        using MainViewModel disposable = main;
        ClipCrossfade crossfade = Crossfade(track, second);
        Assert.Same(first.Definition, crossfade.Earlier);
        Assert.Equal((102.0, 104.0), (crossfade.FadeStartBeat, crossfade.FadeEndBeat));

        track.BeginClipEdit();
        track.SetCrossfadeWindow(crossfade, 102.5, crossfade.FadeEndBeat);
        track.SetCrossfadeWindow(Crossfade(track, second), 102.75, 103.5);
        track.CommitClipEdit("Edit_Crossfade");

        ClipCrossfade changed = Crossfade(track, second);
        Assert.Equal((102.75, 103.5), (changed.FadeStartBeat, changed.FadeEndBeat));
        Assert.False(changed.UsesWholeOverlap);

        main.UndoCommand.Execute(null);
        Assert.True(track.FindCrossfades().Single(item => item.OverlapStartBeat == 102.0).UsesWholeOverlap);
    }

    [Fact]
    public void Window_IsLimitedToTheOverlap()
    {
        (MainViewModel main, TrackViewModel track, _, ClipViewModel second) = Create();
        using MainViewModel disposable = main;

        track.SetCrossfadeWindow(Crossfade(track, second), 90.0, 200.0);
        Assert.True(Crossfade(track, second).UsesWholeOverlap);

        // Anfang hinter das Ende gezogen: die Blende behält ihre kürzeste Länge.
        track.SetCrossfadeWindow(Crossfade(track, second), 500.0, 103.0);
        ClipCrossfade squeezed = Crossfade(track, second);
        Assert.Equal(ClipCrossfades.MinimumFadeBeats, squeezed.FadeBeats, 9);
        Assert.InRange(squeezed.FadeStartBeat, 102.0, 104.0);
        Assert.InRange(squeezed.FadeEndBeat, 102.0, 104.0);
    }

    [Fact]
    public void CurveAndReset_AreUndoable()
    {
        (MainViewModel main, TrackViewModel track, _, ClipViewModel second) = Create();
        using MainViewModel disposable = main;

        track.SetCrossfadeCurve(Crossfade(track, second), FadeCurve.SCurve);
        Assert.Equal(FadeCurve.SCurve, Crossfade(track, second).Curve);
        main.UndoCommand.Execute(null);
        Assert.Equal(FadeCurve.EqualPower, track.FindCrossfades().Single(item => item.OverlapStartBeat == 102.0).Curve);
        main.RedoCommand.Execute(null);
        ClipCrossfade redone = track.FindCrossfades().Single(item => item.OverlapStartBeat == 102.0);
        Assert.Equal(FadeCurve.SCurve, redone.Curve);

        track.ResetCrossfade(redone);
        ClipCrossfade reset = track.FindCrossfades().Single(item => item.OverlapStartBeat == 102.0);
        Assert.Equal((FadeCurve.EqualPower, true), (reset.Curve, reset.UsesWholeOverlap));
    }

    [Fact]
    public void MovingTheClipApart_RemovesTheCrossfade_AndTheClipMenuOffersIt()
    {
        (MainViewModel main, TrackViewModel track, ClipViewModel first, ClipViewModel second) = Create();
        using MainViewModel disposable = main;
        int Submenus(ClipViewModel clip) => main.BuildClipMenu(clip).Count(entry => entry.HasChildren);
        int secondWith = Submenus(second);
        int firstWith = Submenus(first);
        Assert.Equal(5, main.BuildCrossfadeMenu(track, Crossfade(track, second)).Count);

        track.BeginClipEdit();
        track.MoveClip(second, 110.0);
        track.CommitClipEdit("Edit_MoveClip");

        Assert.DoesNotContain(track.FindCrossfades(), crossfade => ReferenceEquals(crossfade.Later, second.Definition));
        Assert.Equal(secondWith - 1, Submenus(second));
        Assert.Equal(firstWith - 1, Submenus(first));
    }
}
