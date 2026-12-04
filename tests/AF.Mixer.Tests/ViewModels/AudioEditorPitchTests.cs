using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio-Editor, Ebene „Tonhöhe“: Töne finden, korrigieren, auf die Tonart ziehen, Noten aus Audio.</summary>
public sealed class AudioEditorPitchTests
{
    // Zwei Sekunden bei 120 BPM = 4 Schläge. Drei Töne: c′ (60), ein zu tiefes d′ (61,6), e′ (64); je 0,4 s ab 0 s, 0,5 s, 1,0 s.
    private static string WriteMelody()
    {
        const int SampleRate = 48_000;
        float[] samples = new float[2 * SampleRate];
        (double Start, double Pitch)[] notes = [(0.0, 60.0), (0.5, 61.6), (1.0, 64.0)];
        foreach ((double start, double pitch) in notes)
        {
            double frequency = 440.0 * Math.Pow(2.0, (pitch - 69.0) / 12.0);
            int first = (int)(start * SampleRate);
            int count = (int)(0.4 * SampleRate);
            for (int index = 0; index < count; index++)
            {
                double time = index / (double)SampleRate;
                double fade = Math.Min(1.0, Math.Min(index, count - 1 - index) / 480.0);
                samples[first + index] = (float)(fade * 0.4 * (Math.Sin(2.0 * Math.PI * frequency * time) + (0.4 * Math.Sin(4.0 * Math.PI * frequency * time))));
            }
        }

        string path = Path.Combine(Path.GetTempPath(), "afmixer-pitch-" + Guid.NewGuid().ToString("N") + ".wav");
        LoopLibrary.WriteWave(new AudioSource(samples, (float[])samples.Clone(), SampleRate), path);
        return path;
    }

    private static async Task<(MainViewModel Main, AudioEditorViewModel Editor, string Path)> OpenAsync()
    {
        string path = WriteMelody();
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Project.KeyRootPitchClass = 0;
        main.Project.KeyIsMinor = false;
        ClipViewModel clip = main.InsertAudioLoop("Melodie", path, 120.0, 4.0, string.Empty, newTrack: true)!;
        main.Arrangement.SelectClip(clip);
        main.AudioEditor.Layer = AudioEditorLayer.Pitch;
        await main.AudioEditor.PitchTask;
        return (main, main.AudioEditor, path);
    }

    [Fact]
    public void SnapPitchToKey_PicksTheNearestNoteOfTheScale()
    {
        // C-Dur: 61,6 → d (62); 61,4 → c (60)? Nein: 61,4 liegt näher an 62 (0,6) als an 60 (1,4).
        Assert.Equal(62.0, AudioEditorViewModel.SnapPitchToKey(61.6, 0, false));
        Assert.Equal(62.0, AudioEditorViewModel.SnapPitchToKey(61.4, 0, false));
        Assert.Equal(60.0, AudioEditorViewModel.SnapPitchToKey(60.9, 0, false));
        // a-Moll hat dieselben Töne wie C-Dur; c-Moll hat es′ (63) statt e′ (64).
        Assert.Equal(64.0, AudioEditorViewModel.SnapPitchToKey(63.8, 9, true));
        Assert.Equal(63.0, AudioEditorViewModel.SnapPitchToKey(63.6, 0, true));
    }

    [Fact]
    public async Task NotesAreFound_CorrectedByHand_AndUndoable()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            Assert.True(editor.IsPitchLayer);
            Assert.False(editor.IsAnalyzingPitch);
            IReadOnlyList<AudioPitchNote> notes = editor.PitchNotes;
            Assert.Equal(3, notes.Count);
            Assert.InRange(notes[1].OriginalPitch, 61.5, 61.7);
            Assert.True(notes[1].IsOffPitch);
            Assert.False(notes[0].IsOffPitch);
            // 0,5 s bei 120 BPM = Schlag 1.
            Assert.InRange(notes[1].StartBeat, 0.9, 1.1);
            Assert.False(editor.Clip!.HasPitchEdits);

            editor.ShiftNote(1, 0.4);
            Assert.True(main.AudioEditor.Clip!.HasPitchEdits);
            Assert.Equal(0.4, main.AudioEditor.PitchNotes[1].ShiftSemitones, 6);
            Assert.InRange(main.AudioEditor.PitchNotes[1].Pitch, 61.9, 62.1);
            Assert.False(main.AudioEditor.PitchNotes[1].IsOffPitch);
            Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.PitchEdits);

            // Dieselbe Stelle noch einmal: kein zweiter Eintrag; 0 nimmt die Korrektur zurück.
            main.AudioEditor.ShiftNote(1, -1.0);
            Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.PitchEdits);
            main.AudioEditor.ShiftNote(1, 0.0);
            Assert.Empty(main.Arrangement.SelectedClip!.Definition.Audio!.PitchEdits);

            main.UndoCommand.Execute(null);
            Assert.Equal(-1.0, main.AudioEditor.PitchNotes[1].ShiftSemitones, 6);
            main.UndoCommand.Execute(null);
            main.UndoCommand.Execute(null);
            Assert.False(main.AudioEditor.Clip!.HasPitchEdits);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task SnapAllToKey_IsOneUndoStep_AndNotesBecomeAMidiClip()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            Assert.True(editor.SnapAllToKeyCommand.CanExecute(null));
            editor.SnapAllToKeyCommand.Execute(null);
            IReadOnlyList<AudioPitchNote> snapped = main.AudioEditor.PitchNotes;
            Assert.Equal(3, snapped.Count);
            Assert.InRange(snapped[0].Pitch, 59.99, 60.01);
            Assert.InRange(snapped[1].Pitch, 61.99, 62.01);
            Assert.InRange(snapped[2].Pitch, 63.99, 64.01);

            int tracksBefore = main.Tracks.Count;
            main.AudioEditor.NotesToMidiCommand.Execute(null);
            Assert.Equal(tracksBefore + 1, main.Tracks.Count);
            TrackViewModel midiTrack = main.Tracks[^1];
            Assert.False(midiTrack.IsAudioTrack);
            ClipViewModel midiClip = Assert.Single(midiTrack.Clips);
            int[] numbers = [.. midiClip.Definition.Notes.OrderBy(note => note.StartBeat).Select(note => note.NoteNumber)];
            Assert.Equal(3, numbers.Length);
            Assert.Equal(60, numbers[0]);
            Assert.Equal(62, numbers[1]);
            Assert.Equal(64, numbers[2]);
            Assert.InRange(midiClip.Definition.Notes.OrderBy(note => note.StartBeat).ElementAt(1).StartBeat, 0.9, 1.1);
            // Der Audio-Clip bleibt im Editor.
            Assert.True(main.AudioEditor.IsActive);

            // Spur wieder weg, dann das Einrasten: ein einziger Schritt.
            for (int step = 0; step < 3 && main.Tracks.Count > tracksBefore; step++)
            {
                main.UndoCommand.Execute(null);
            }

            Assert.Equal(tracksBefore, main.Tracks.Count);
            Assert.True(main.Tracks.SelectMany(track => track.Clips).Any(clip => clip.Definition.Audio?.PitchEdits.Count > 0));
            main.UndoCommand.Execute(null);
            Assert.False(main.Tracks.SelectMany(track => track.Clips).Any(clip => clip.Definition.Audio?.PitchEdits.Count > 0));
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task CorrectedNote_IsHeardInThePlaybackSource()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            // Wie die Wiedergabe: die Datei mit den verschobenen Abschnitten.
            editor.ShiftNote(1, 0.4);
            AF.Mixer.Model.PitchEdit edit = Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.PitchEdits);
            AudioSource corrected = AudioProcessing.ShiftSegments(AudioSourceCache.Shared.Load(path), [(edit.StartSeconds, edit.EndSeconds, edit.ShiftSemitones)]);
            IReadOnlyList<DetectedNote> heard = PitchDetector.DetectNotes(corrected);
            Assert.Equal(3, heard.Count);
            Assert.InRange(heard[0].Pitch, 59.9, 60.1);
            Assert.InRange(heard[1].Pitch, 61.85, 62.15);
            Assert.InRange(heard[2].Pitch, 63.9, 64.1);
            // Kopie und Teilen behalten die Korrektur.
            Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.Clone().PitchEdits);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }
}
