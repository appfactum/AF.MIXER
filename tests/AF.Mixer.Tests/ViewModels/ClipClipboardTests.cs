using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Clips im Arrangement über die Zwischenablage: Ausschneiden, Kopieren und Einfügen in den Kontextmenüs.</summary>
public class ClipClipboardTests
{
    /// <summary>Kopieren lässt den Song unverändert; eingefügt wird am Raster, beliebig oft und unabhängig vom Original.</summary>
    [Fact]
    public void CopyAndPaste_PlacesIndependentCopiesOnTheGrid()
    {
        using MainViewModel main = createMain(out TrackViewModel source, out _);
        ClipViewModel original = addClip(source, 0.0, 4.0);
        int undoBefore = main.UndoHistory.UndoCount;

        execute(main.BuildClipMenu(original), "ClipMenu_Copy");
        Assert.Equal(undoBefore, main.UndoHistory.UndoCount);

        // Spätere Änderungen am Original dürfen den Inhalt der Zwischenablage nicht verändern.
        original.Definition.Notes.Clear();
        execute(main.BuildLaneMenu(source, 9.7), "LaneMenu_Paste");
        execute(main.BuildLaneMenu(source, 17.2), "LaneMenu_Paste");

        double grid = main.Arrangement.ClipSnapBeats;
        Assert.Equal([0.0, Math.Floor(9.7 / grid) * grid, Math.Floor(17.2 / grid) * grid], source.Clips.Select(clip => clip.StartBeat));
        Assert.All(source.Clips.Skip(1), clip => Assert.Single(clip.Definition.Notes));
        Assert.NotSame(source.Clips[1].Definition.Notes[0], source.Clips[2].Definition.Notes[0]);
        Assert.Same(source.Clips[2], main.Arrangement.SelectedClip);
        Assert.Equal(undoBefore + 2, main.UndoHistory.UndoCount);
    }

    /// <summary>Ausschneiden und Einfügen verschiebt den Clip auf eine andere Spur; beides lässt sich zurücknehmen.</summary>
    [Fact]
    public void CutAndPaste_MovesTheClipToAnotherTrack()
    {
        using MainViewModel main = createMain(out TrackViewModel source, out TrackViewModel target);
        ClipViewModel clip = addClip(source, 4.0, 4.0);
        main.Arrangement.SelectClip(clip);

        execute(main.BuildClipMenu(clip), "ClipMenu_Cut");
        Assert.Empty(source.Clips);
        Assert.Null(main.Arrangement.SelectedClip);

        execute(main.BuildLaneMenu(target, 8.0), "LaneMenu_Paste");
        Assert.Equal(8.0, Assert.Single(target.Clips).StartBeat);
        Assert.Equal("Loop", target.Clips[0].Name);

        main.UndoCommand.Execute(null);
        Assert.Empty(target.Clips);
        main.UndoCommand.Execute(null);
        Assert.Equal(4.0, Assert.Single(source.Clips).StartBeat);
    }

    /// <summary>Endet ein Clip zwischen Rasterlinie und Klick, schließt der eingefügte Clip bündig an.</summary>
    [Fact]
    public void Paste_StartsAfterAClipThatEndsInsideTheGridCell()
    {
        using MainViewModel main = createMain(out TrackViewModel source, out _);
        double grid = main.Arrangement.ClipSnapBeats;
        ClipViewModel clip = addClip(source, 0.0, grid * 1.5);
        main.Arrangement.CopyClip(clip);

        ClipViewModel? pasted = main.Arrangement.PasteClip(source, grid * 1.75);

        Assert.Equal(grid * 1.5, pasted!.StartBeat);
    }

    /// <summary>„Einfügen“ ist grau ohne Inhalt und auf Spuren der falschen Art.</summary>
    [Fact]
    public void Paste_IsDisabledWithoutAMatchingClip()
    {
        using MainViewModel main = createMain(out TrackViewModel source, out _);
        main.AddAudioTrack();
        TrackViewModel audioTrack = main.Tracks.Last(track => track.IsAudioTrack);
        Assert.False(canExecute(main.BuildLaneMenu(source, 8.0), "LaneMenu_Paste"));

        main.Arrangement.CopyClip(addClip(source, 0.0, 4.0));
        Assert.True(canExecute(main.BuildLaneMenu(source, 8.0), "LaneMenu_Paste"));
        Assert.False(canExecute(main.BuildLaneMenu(audioTrack, 8.0), "LaneMenu_Paste"));
        Assert.Null(main.Arrangement.PasteClip(audioTrack, 8.0));

        ClipViewModel audioClip = audioTrack.AddClip(new MidiClipDefinition { Name = "Audio", LengthBeats = 4.0, Audio = new AudioClipContent { SourceOffsetSeconds = 0.5 } }, "Edit_CreateClip");
        main.Arrangement.CopyClip(audioClip);
        Assert.False(canExecute(main.BuildLaneMenu(source, 8.0), "LaneMenu_Paste"));
        Assert.Equal(0.5, main.Arrangement.PasteClip(audioTrack, 8.0)!.Definition.Audio!.SourceOffsetSeconds);
    }

    // Anwendung mit zwei leeren Instrumentenspuren.
    private static MainViewModel createMain(out TrackViewModel source, out TrackViewModel target)
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddTrack(InstrumentKind.MonoSynth);
        source = main.Tracks[^1];
        main.AddTrack(InstrumentKind.MonoSynth);
        target = main.Tracks[^1];
        return main;
    }

    // Clip mit einer Note.
    private static ClipViewModel addClip(TrackViewModel track, double startBeat, double lengthBeats)
        => track.AddClip(new MidiClipDefinition { Name = "Loop", StartBeat = startBeat, LengthBeats = lengthBeats, Notes = [new NoteDefinition { NoteNumber = 60, LengthBeats = 1.0 }] }, "Edit_CreateClip");

    private static MenuEntryViewModel find(IReadOnlyList<MenuEntryViewModel> entries, string title) => entries.Single(entry => entry.Title == title);

    private static bool canExecute(IReadOnlyList<MenuEntryViewModel> entries, string title) => find(entries, title).Command!.CanExecute(null);

    private static void execute(IReadOnlyList<MenuEntryViewModel> entries, string title)
    {
        Assert.True(canExecute(entries, title));
        find(entries, title).Command!.Execute(null);
    }
}
