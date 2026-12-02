using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Übersicht über das ganze Stück über dem Taktlineal.</summary>
public sealed class ArrangementOverviewTests
{
    [Fact]
    public void TheOverviewListsAllClips_AndItsSignatureFollowsChanges()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        ArrangementViewModel arrangement = main.Arrangement;
        ArrangementOverview before = arrangement.CreateOverview();
        Assert.Equal(arrangement.Tracks.Count, before.RowCount);
        Assert.Equal(arrangement.Tracks.Sum(track => track.Clips.Count), before.Clips.Count);
        Assert.Equal(arrangement.TimelineLengthBeats, before.LengthBeats);
        Assert.Equal(arrangement.Sections.Count, before.Sections.Count);
        Assert.All(before.Clips, clip => Assert.InRange(clip.Row, 0, before.RowCount - 1));
        // Ohne Änderung derselbe Prüfwert: die Ansicht zeichnet nicht neu.
        Assert.Equal(before.Signature, arrangement.CreateOverview().Signature);

        ClipViewModel moved = arrangement.Tracks.SelectMany(track => track.Clips).First();
        moved.StartBeat += 4.0;
        ArrangementOverview after = arrangement.CreateOverview();
        Assert.NotEqual(before.Signature, after.Signature);
        Assert.Contains(after.Clips, clip => clip.StartBeat == moved.StartBeat && clip.ColorResourceKey == moved.Track.ColorResourceKey);
    }

    [Fact]
    public void DraggingTheFrameScrolls_AndDraggingAnEdgeZooms()
    {
        ArrangementViewModel arrangement = new(_ => { }, _ => { }, _ => { }) { ViewportWidthPixels = 1_000.0, PixelsPerBeat = 20.0 };
        Assert.Equal(50.0, arrangement.VisibleBeats, 6);

        arrangement.ScrollOverviewTo(12.0);
        Assert.Equal(12.0, arrangement.HorizontalOffsetBeats, 6);
        arrangement.ScrollOverviewTo(-30.0);
        Assert.Equal(0.0, arrangement.HorizontalOffsetBeats, 6);
        arrangement.ScrollOverviewTo(1e9);
        Assert.Equal(arrangement.ScrollMaximumBeats, arrangement.HorizontalOffsetBeats, 6);
        arrangement.ScrollOverviewTo(double.NaN);
        Assert.Equal(0.0, arrangement.HorizontalOffsetBeats, 6);

        // Rechten Rand ziehen: Ausschnitt 8 … 28 → 20 Schläge auf 1000 px.
        arrangement.SetOverviewRange(8.0, 28.0);
        Assert.Equal(50.0, arrangement.PixelsPerBeat, 6);
        Assert.Equal(8.0, arrangement.HorizontalOffsetBeats, 6);
        Assert.Equal(20.0, arrangement.VisibleBeats, 6);

        // Linken Rand ziehen: der rechte Rand (28) bleibt stehen.
        arrangement.SetOverviewRange(18.0, 28.0, keepEnd: true);
        Assert.Equal(100.0, arrangement.PixelsPerBeat, 6);
        Assert.Equal(28.0, arrangement.HorizontalOffsetBeats + arrangement.VisibleBeats, 6);

        // Zu eng gezogen: der Maßstab bleibt an seiner Grenze, der rechte Rand bleibt trotzdem stehen.
        arrangement.SetOverviewRange(27.9, 28.0, keepEnd: true);
        Assert.Equal(240.0, arrangement.PixelsPerBeat, 6);
        Assert.Equal(28.0, arrangement.HorizontalOffsetBeats + arrangement.VisibleBeats, 6);

        // Unsinnige Werte ändern nichts.
        double scale = arrangement.PixelsPerBeat;
        arrangement.SetOverviewRange(double.NaN, 5.0);
        Assert.Equal(scale, arrangement.PixelsPerBeat);
    }

    [Fact]
    public void TheOverviewIsOnByDefault_AndCanBeSwitchedOffInTheViewMenu()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.True(main.IsArrangementOverviewVisible);
        List<string> changed = [];
        main.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);

        main.ToggleArrangementOverviewCommand.Execute(null);
        Assert.False(main.IsArrangementOverviewVisible);
        Assert.False(main.AppSettings.ShowArrangementOverview);
        Assert.Contains(nameof(MainViewModel.IsArrangementOverviewVisible), changed);
        Assert.Equal(string.Empty, main.ShortcutTextForIdentifier("view.arrangementOverview"));

        main.ToggleArrangementOverviewCommand.Execute(null);
        Assert.True(main.IsArrangementOverviewVisible);
    }
}
