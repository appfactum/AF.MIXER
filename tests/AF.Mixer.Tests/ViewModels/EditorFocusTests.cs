using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bearbeiten-Befehle treffen immer den Editor, den man sieht; die Schere behält alle Eigenschaften einer Note.</summary>
public sealed class EditorFocusTests
{
    private static (MainViewModel Main, ClipViewModel Audio, ClipViewModel Notes) create()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        string path = Path.Combine(Path.GetTempPath(), "afmixer-focus-" + Guid.NewGuid().ToString("N") + ".wav");
        ClipViewModel audio = main.InsertAudioLoop("Probe", path, 120.0, 8.0, string.Empty, newTrack: true)!;
        ClipViewModel notes = main.Tracks.SelectMany(track => track.Clips).First(clip => !clip.IsAudio && clip.Definition.Notes.Count > 0);
        return (main, audio, notes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delete_InTheAudioEditor_NeverTouchesTheNotesOfAnEarlierClip(bool isFullView)
    {
        (MainViewModel main, ClipViewModel audio, ClipViewModel notes) = create();
        using MainViewModel disposable = main;
        main.OpenClipInEditor(notes);
        main.PianoRoll.SelectAllCommand.Execute(null);
        int noteCount = notes.Definition.Notes.Count;
        if (isFullView)
        {
            main.ActiveView = WorkspaceView.PianoRoll;
        }

        main.OpenClipInEditor(audio);
        main.NotifyEditFocus(EditFocus.PianoRoll); // Klick in den Editor
        main.AudioEditor.SetSelection(2.0, 4.0);
        TrackViewModel track = audio.Track;
        main.DeleteSelectionCommand.Execute(null);

        Assert.Equal(noteCount, notes.Definition.Notes.Count);
        // Der markierte Bereich ist weg, der Rest der Aufnahme bleibt.
        Assert.Equal(2, track.Clips.Count);
        Assert.Equal(6.0, track.Clips.Sum(clip => clip.LengthBeats), 6);
    }

    [Fact]
    public void Scissors_KeepProbabilityPanAndMute()
    {
        (MainViewModel main, _, ClipViewModel notes) = create();
        using MainViewModel disposable = main;
        main.OpenClipInEditor(notes);
        PianoNoteViewModel note = main.PianoRoll.Notes[0];
        note.LengthBeats = 2.0;
        note.Probability = 0.4;
        note.Pan = -0.5;
        note.IsMuted = true;
        HashSet<NoteDefinition> before = [.. notes.Definition.Notes];
        main.PianoRoll.SplitNoteAt(note, note.StartBeat + 1.0, snapToGrid: false);
        NoteDefinition second = notes.Definition.Notes.Single(candidate => !before.Contains(candidate) && Math.Abs(candidate.LengthBeats - 1.0) < 1e-6);
        Assert.Equal(0.4, second.Probability, 6);
        Assert.Equal(-0.5, second.Pan, 6);
        Assert.True(second.IsMuted);
    }
}
