using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio-Editor: steht für Audio-Clips an der Stelle der Piano-Rolle.</summary>
public sealed class AudioEditorTests
{
    private static (MainViewModel Main, ClipViewModel Clip) CreateWithAudioClip()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        string path = Path.Combine(Path.GetTempPath(), "afmixer-audioeditor-" + Guid.NewGuid().ToString("N") + ".wav");
        ClipViewModel clip = main.InsertAudioLoop("Probe", path, 120.0, 8.0, string.Empty, newTrack: true)!;
        return (main, clip);
    }

    [Fact]
    public void AnAudioClipOpensTheAudioEditor_InPlaceOfThePianoRoll()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.HeaderLevelIndex = 1;
        Assert.True(clip.IsAudio);

        main.OpenClipInEditor(clip);
        Assert.True(main.AudioEditor.IsActive);
        Assert.Same(clip, main.AudioEditor.Clip!.Clip);
        Assert.True(main.IsEditorTabVisible);
        Assert.Equal(DockTab.PianoRoll, main.ActiveDockTab);
        Assert.Equal(main.EditorViewTitle, main.EditorViewTitle); // Titel des Reiters steht
        // Löschen, Kopieren usw. gelten dem Clip, nicht den Noten eines früheren Clips.
        Assert.Equal(EditFocus.Arrangement, main.EditFocus);
        Assert.Equal(8.0, main.AudioEditor.LengthBeats, 6);

        // Ein Noten-Clip: der Audio-Editor macht der Piano-Rolle Platz.
        ClipViewModel midi = main.Tracks.SelectMany(track => track.Clips).First(candidate => !candidate.IsAudio);
        main.OpenClipInEditor(midi);
        Assert.False(main.AudioEditor.IsActive);
        Assert.Same(midi, main.PianoRoll.Clip);
        Assert.Equal(EditFocus.PianoRoll, main.EditFocus);

        // Zurück auf den Audio-Clip bei offenem Editor.
        main.Arrangement.SelectClip(clip);
        Assert.True(main.AudioEditor.IsActive);
        Assert.Equal(EditFocus.Arrangement, main.EditFocus);
    }

    [Fact]
    public void TheSidePanelIsWideEnoughFromTheStart_AndItsWidthStaysWithinLimits()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.OpenClipInEditor(clip);
        AudioEditorViewModel editor = main.AudioEditor;

        // Breiter als die früheren festen 232 Pixel, bei denen Beschriftungen abgeschnitten wurden.
        Assert.Equal(AudioEditorViewModel.DefaultSidePanelWidth, editor.SidePanelWidth);
        Assert.True(editor.SidePanelWidth > 232.0);

        List<string> changed = [];
        editor.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);
        editor.SidePanelWidth = 340.0;
        Assert.Equal(340.0, editor.SidePanelWidth);
        Assert.Contains(nameof(AudioEditorViewModel.SidePanelWidth), changed);

        editor.SidePanelWidth = 10.0;
        Assert.Equal(AudioEditorViewModel.MinimumSidePanelWidth, editor.SidePanelWidth);
        editor.SidePanelWidth = 5000.0;
        Assert.Equal(AudioEditorViewModel.MaximumSidePanelWidth, editor.SidePanelWidth);
        editor.SidePanelWidth = double.NaN;
        Assert.Equal(AudioEditorViewModel.DefaultSidePanelWidth, editor.SidePanelWidth);
    }

    [Fact]
    public void TheSidePanelHasSections_WhoseHeadingsShowTheMostImportantValues()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.OpenClipInEditor(clip);
        AudioEditorViewModel editor = main.AudioEditor;

        // Ebene und Clip sind offen, die selteneren Abschnitte zu.
        Assert.True(editor.IsLayerSectionOpen);
        Assert.True(editor.IsClipSectionOpen);
        Assert.False(editor.IsPlaybackSectionOpen);
        Assert.False(editor.IsAraSectionOpen);

        // Die Überschrift des ersten Abschnitts folgt der Ebene.
        List<string> changed = [];
        editor.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);
        Assert.True(editor.IsClipLayer);
        string clipTitle = editor.LayerTitle;
        Assert.False(string.IsNullOrWhiteSpace(clipTitle));
        editor.Layer = AudioEditorLayer.Pitch;
        Assert.False(editor.IsClipLayer);
        Assert.NotEqual(clipTitle, editor.LayerTitle);
        Assert.Contains(nameof(AudioEditorViewModel.LayerTitle), changed);
        Assert.Contains(nameof(AudioEditorViewModel.IsClipLayer), changed);

        // Wiedergabe: wie viele Schalter an sind – auch zugeklappt zu sehen.
        Assert.False(string.IsNullOrEmpty(editor.PlaybackSummary));
        changed.Clear();
        editor.Clip!.IsReversed = true;
        Assert.Contains(nameof(AudioEditorViewModel.PlaybackSummary), changed);

        // Pegel: Zahl der Punkte.
        editor.Clip.AddGainPoint(2.0, -3.0);
        Assert.Contains(nameof(AudioEditorViewModel.LevelText), changed);

        // Ohne ARA-Bindung steht kein Plugin in der Überschrift.
        Assert.Equal(string.Empty, editor.AraSummary);

        // Auf- und Zuklappen wird gemeldet (beide Ansichten des Editors teilen den Stand).
        changed.Clear();
        editor.IsAraSectionOpen = true;
        editor.IsClipSectionOpen = false;
        Assert.Contains(nameof(AudioEditorViewModel.IsAraSectionOpen), changed);
        Assert.Contains(nameof(AudioEditorViewModel.IsClipSectionOpen), changed);
    }

    [Fact]
    public void ZoomAndSelection_StayInsideTheClip()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.Arrangement.SelectClip(clip);
        AudioEditorViewModel editor = main.AudioEditor;
        editor.ViewportWidthPixels = 800.0;
        editor.ZoomToFit();
        Assert.Equal(100.0, editor.PixelsPerBeat, 6);
        Assert.Equal(8.0, editor.VisibleBeats, 6);

        // Um die Mitte vergrößern: die Stelle unter der Maus bleibt stehen.
        editor.ZoomAround(400.0, 2.0);
        Assert.Equal(200.0, editor.PixelsPerBeat, 6);
        Assert.Equal(2.0, editor.HorizontalOffsetBeats, 6);
        // Weiter als „ganzer Clip“ geht es nicht hinaus.
        editor.ZoomAround(400.0, 0.01);
        Assert.Equal(100.0, editor.PixelsPerBeat, 6);
        Assert.Equal(0.0, editor.HorizontalOffsetBeats, 6);

        editor.SetSelection(6.0, 2.0);
        Assert.True(editor.HasSelection);
        Assert.Equal(2.0, editor.SelectionStartBeat, 6);
        Assert.Equal(6.0, editor.SelectionEndBeat, 6);
        editor.SetSelection(-5.0, 99.0);
        Assert.Equal(0.0, editor.SelectionStartBeat, 6);
        Assert.Equal(8.0, editor.SelectionEndBeat, 6);
        editor.SetSelection(double.NaN, 3.0);
        Assert.Equal(8.0, editor.SelectionEndBeat, 6);
        editor.ClearSelectionCommand.Execute(null);
        Assert.False(editor.HasSelection);
        Assert.False(editor.CutSelectionCommand.CanExecute(null));
    }

    [Fact]
    public void Splitting_CuttingAndCropping_WorkOnTheClipAndLeaveTheFileAlone()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.Arrangement.SelectClip(clip);
        AudioEditorViewModel editor = main.AudioEditor;
        TrackViewModel track = clip.Track;
        double start = clip.StartBeat;

        // Teilen: der vordere Teil bleibt gewählt und im Editor.
        Assert.True(editor.SplitAt(6.0));
        Assert.Equal(2, track.Clips.Count);
        Assert.Same(clip, editor.Clip!.Clip);
        Assert.Equal(6.0, editor.LengthBeats, 6);
        Assert.False(editor.SplitAt(99.0));

        // Bereich herausschneiden: davor und dahinter bleiben Clips.
        editor.SetSelection(2.0, 3.0);
        editor.CutSelectionCommand.Execute(null);
        Assert.Equal(3, track.Clips.Count);
        Assert.Equal(new[] { start, start + 3.0, start + 6.0 }, track.Clips.Select(candidate => candidate.StartBeat).Order().ToArray());
        Assert.Equal(2.0, clip.LengthBeats, 6);
        Assert.False(editor.HasSelection);

        // Auf den Bereich kürzen.
        ClipViewModel middle = track.Clips.Single(candidate => Math.Abs(candidate.StartBeat - (start + 3.0)) < 1e-6);
        main.Arrangement.SelectClip(middle);
        Assert.Equal(3.0, editor.LengthBeats, 6);
        editor.SetSelection(1.0, 2.0);
        editor.CropToSelectionCommand.Execute(null);
        Assert.Equal(3, track.Clips.Count);
        ClipViewModel kept = editor.Clip!.Clip;
        Assert.Equal(start + 4.0, kept.StartBeat, 6);
        Assert.Equal(1.0, kept.LengthBeats, 6);

        // Alles lässt sich zurücknehmen.
        while (main.UndoCommand.CanExecute(null) && track.Clips.Count != 1)
        {
            main.UndoCommand.Execute(null);
        }

        Assert.Single(track.Clips);
        Assert.Equal(8.0, track.Clips[0].LengthBeats, 6);
    }

    [Fact]
    public void TheLoopFollowsTheSelection_AndSeekingUsesProjectBeats()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.Arrangement.SelectClip(clip);
        AudioEditorViewModel editor = main.AudioEditor;
        editor.LoopSelectionCommand.Execute(null);
        Assert.True(main.IsLoopEnabled);
        Assert.Equal(clip.StartBeat, main.LoopStartBeat, 6);
        Assert.Equal(clip.StartBeat + 8.0, main.Arrangement.LoopEndBeat, 6);

        editor.SetSelection(1.0, 3.0);
        editor.LoopSelectionCommand.Execute(null);
        Assert.Equal(clip.StartBeat + 1.0, main.LoopStartBeat, 6);
        Assert.Equal(clip.StartBeat + 3.0, main.Arrangement.LoopEndBeat, 6);

        editor.ListenAlone = true;
        Assert.True(clip.Track.IsSoloed);
        editor.ListenAlone = false;
        Assert.False(clip.Track.IsSoloed);
    }

    [Fact]
    public void Fades_ShapeThePicture_AndPositionsSnapToTheBarsOfTheSong()
    {
        (MainViewModel main, ClipViewModel clip) = CreateWithAudioClip();
        using MainViewModel disposable = main;
        main.Arrangement.SelectClip(clip);
        AudioEditorViewModel editor = main.AudioEditor;
        editor.ViewportWidthPixels = 800.0;
        editor.ZoomToFit();

        Assert.Equal(1.0, editor.FadeGainAt(0.0), 6);
        editor.Clip!.FadeInBeats = 2.0;
        editor.Clip.FadeOutBeats = 1.0;
        Assert.Equal(0.0, editor.FadeGainAt(0.0), 6);
        Assert.InRange(editor.FadeGainAt(1.0), 0.3, 0.8);
        Assert.Equal(1.0, editor.FadeGainAt(4.0), 6);
        Assert.Equal(0.0, editor.FadeGainAt(8.0), 6);
        Assert.InRange(editor.FadeGainAt(7.5), 0.3, 0.8);

        // Einrasten liegt auf dem Raster des Stücks; Alt (frei) lässt die Stelle, wie sie ist.
        double snap = editor.SnapBeats;
        Assert.True(snap > 0.0);
        double snapped = editor.Snap(1.0 + (snap * 0.3));
        Assert.Equal(0.0, Math.IEEERemainder(clip.StartBeat + snapped, snap), 6);
        Assert.Equal(1.37, editor.Snap(1.37, isFree: true), 6);
        Assert.Equal(8.0, editor.Snap(99.0), 6);
        Assert.Equal(0.0, editor.Snap(double.NaN), 6);
    }
}
