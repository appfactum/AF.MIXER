using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 13: Punch, Vorlauf, Vorzähler, nachträgliche Aufnahme, Comp und Clip-Werkzeuge im Inspektor.</summary>
public sealed class RecordingToolsTests
{
    [Fact]
    public void NoteRecorder_PunchIgnoresEarlyAndLateNotesAndCutsHeldOnes()
    {
        NoteRecorder recorder = new();
        recorder.Begin(4.0, 8.0, ignoresEarlyNotes: true);

        recorder.NoteOn(60, 0.8, 2.0);
        recorder.NoteOff(60, 3.0);
        recorder.NoteOn(62, 0.8, 3.95);
        recorder.NoteOff(62, 4.5);
        recorder.NoteOn(64, 0.8, 7.0);
        recorder.NoteOff(64, 9.0);
        recorder.NoteOn(65, 0.8, 8.5);
        recorder.NoteOff(65, 9.0);

        MidiClipDefinition clip = recorder.Finish(10.0, MeterMap.Constant(4, 4), "Punch")!;
        Assert.Equal(4.0, clip.StartBeat);
        Assert.Equal(4.0, clip.LengthBeats);
        Assert.Equal([(0.0, 62), (3.0, 64)], clip.Notes.Select(note => (note.StartBeat, note.NoteNumber)));
        Assert.Equal(1.0, clip.Notes[1].LengthBeats, 9);
    }

    [Fact]
    public void NoteRecorder_FinishUsesTheMeterForBarBoundaries()
    {
        NoteRecorder recorder = new();
        recorder.Begin(0.0);
        recorder.NoteOn(60, 0.8, 3.5);
        recorder.NoteOff(60, 4.0);

        ProjectDocument project = new() { TimeSignatureNumerator = 3, TimeSignatureDenominator = 4 };
        MidiClipDefinition clip = recorder.Finish(6.0, MeterMap.FromProject(project), "x")!;

        Assert.Equal((3.0, 3.0), (clip.StartBeat, clip.LengthBeats));
    }

    [Fact]
    public void Retrospective_FreePlayingStartsAtThePlayheadBar()
    {
        double now = 0.0;
        RetrospectiveRecorder recorder = new(() => now);
        recorder.NoteOn(60, 0.8, 0.0, isPlaying: false);
        now = 0.5;
        recorder.NoteOff(60, 0.0);
        recorder.NoteOn(64, 0.6, 0.0, isPlaying: false);
        now = 1.0;
        recorder.NoteOff(64, 0.0);

        MidiClipDefinition clip = recorder.Capture(MeterMap.Constant(4, 4), TempoMap.Constant(120.0), playheadBeat: 9.0, "Übernommen")!;

        // 120 BPM: 0,5 s = 1 Schlag; Clip beginnt am Takt der Abspielposition (Schlag 8).
        Assert.Equal(8.0, clip.StartBeat);
        Assert.Equal(4.0, clip.LengthBeats);
        Assert.Equal([(0.0, 1.0, 60), (1.0, 1.0, 64)], clip.Notes.Select(note => (note.StartBeat, note.LengthBeats, note.NoteNumber)));
        Assert.False(recorder.HasNotes);
        Assert.Null(recorder.Capture(MeterMap.Constant(4, 4), TempoMap.Constant(120.0), 0.0, "x"));
    }

    [Fact]
    public void Retrospective_KeepsExpressionControllersAndPedal()
    {
        double now = 0.0;
        RetrospectiveRecorder recorder = new(() => now);
        recorder.SetController(1, 0.25, 0.0);
        now = 1.0;
        recorder.SetNoteExpression(NoteExpressionKind.Timbre, 60, 0.7, 0.0);
        recorder.NoteOn(60, 0.8, 0.0, isPlaying: false, channel: 3);
        now = 1.5;
        recorder.SetNoteExpression(NoteExpressionKind.Pitch, 60, 2.0, 0.0);
        recorder.SetChannelExpression(NoteExpressionKind.Pressure, 3, 0.5, 0.0);
        recorder.SetChannelExpression(NoteExpressionKind.Pressure, 4, 0.9, 0.0);
        recorder.SetController(ClipControllerPoint.PitchBend, -0.5, 0.0);
        recorder.SetSustainPedal(true, 0.0);
        now = 2.0;
        recorder.NoteOff(60, 0.0, 0.3);
        now = 3.0;
        recorder.SetSustainPedal(false, 0.0);
        now = 3.5;
        recorder.SetController(1, 1.0, 0.0);

        MidiClipDefinition clip = recorder.Capture(MeterMap.Constant(4, 4), TempoMap.Constant(120.0), playheadBeat: 0.0, "x")!;
        NoteDefinition note = Assert.Single(clip.Notes);
        Assert.Equal((0.0, 4.0, 0.3), (note.StartBeat, note.LengthBeats, note.ReleaseVelocity));
        Assert.Equal(
            [(NoteExpressionKind.Timbre, 0.0, 0.7), (NoteExpressionKind.Pitch, 1.0, 2.0), (NoteExpressionKind.Pressure, 1.0, 0.5)],
            note.Expression!.Select(point => (point.Kind, point.Beat, point.Value)));
        Assert.Equal([(1, 0.0, 0.25), (ClipControllerPoint.PitchBend, 1.0, -0.5)], clip.Controllers!.Select(point => (point.Controller, point.Beat, point.Value)));

        // Im laufenden Song zählen die Schläge; das Modulationsrad steht noch oben.
        now = 10.0;
        recorder.NoteOn(62, 0.8, 6.0, isPlaying: true);
        now = 10.5;
        recorder.SetNoteExpression(NoteExpressionKind.Pitch, 62, -1.0, 7.0);
        recorder.SetController(1, 0.0, 7.5);
        now = 11.0;
        recorder.NoteOff(62, 8.0);
        clip = recorder.Capture(MeterMap.Constant(4, 4), TempoMap.Constant(120.0), 0.0, "x")!;
        Assert.Equal(4.0, clip.StartBeat);
        Assert.Equal((1.0, -1.0), (clip.Notes[0].Expression![0].Beat, clip.Notes[0].Expression![0].Value));
        Assert.Equal([(1, 0.0, 1.0), (1, 3.5, 0.0), (ClipControllerPoint.PitchBend, 0.0, -0.5)], clip.Controllers!.OrderBy(point => point.Controller).ThenBy(point => point.Beat).Select(point => (point.Controller, point.Beat, point.Value)));
    }

    [Fact]
    public void Retrospective_PlayingKeepsSongPositionsAndSplitsPhrasesAtPausesAndLoops()
    {
        double now = 0.0;
        RetrospectiveRecorder recorder = new(() => now);

        // Alte Phrase (frei gespielt), dann lange Pause, dann im laufenden Song.
        recorder.NoteOn(48, 0.8, 0.0, isPlaying: false);
        now = 0.2;
        recorder.NoteOff(48, 0.0);
        now = 10.0;
        recorder.NoteOn(60, 0.8, 13.0, isPlaying: true);
        now = 10.5;
        recorder.NoteOff(60, 14.0);

        // Schleife: Rücksprung auf Schlag 12 – nur die Noten danach gehören zur letzten Phrase.
        now = 11.0;
        recorder.NoteOn(62, 0.8, 12.5, isPlaying: true);
        now = 11.25;
        recorder.NoteOff(62, 13.0);

        MidiClipDefinition clip = recorder.Capture(MeterMap.Constant(4, 4), TempoMap.Constant(120.0), 0.0, "x")!;
        Assert.Equal(12.0, clip.StartBeat);
        Assert.Equal((0.5, 62), (Assert.Single(clip.Notes).StartBeat, clip.Notes[0].NoteNumber));

        MidiClipDefinition earlier = recorder.Capture(MeterMap.Constant(4, 4), TempoMap.Constant(120.0), 0.0, "x")!;
        Assert.Equal(60, Assert.Single(earlier.Notes).NoteNumber);
        Assert.Equal(12.0, earlier.StartBeat);
    }

    [Fact]
    public void PlanRecording_CombinesPunchPreRollAndCountIn()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.CountInBars = 1;
        main.PreRollBars = 2;

        (double? start, double? end, double playFrom, int countIn) = main.PlanRecording(12.0, isPlaying: false);
        Assert.Equal((12.0, (double?)null, 4.0, 1), (start!.Value, end, playFrom, countIn));

        main.SetPunchRange(16.0, 24.0);
        main.IsPunchEnabled = true;
        (start, end, playFrom, countIn) = main.PlanRecording(2.0, isPlaying: false);
        Assert.Equal((16.0, 24.0, 8.0, 1), (start!.Value, end!.Value, playFrom, countIn));

        (start, end, playFrom, countIn) = main.PlanRecording(20.0, isPlaying: true);
        Assert.Equal((16.0, 24.0, 20.0, 0), (start!.Value, end!.Value, playFrom, countIn));

        main.PreRollBars = 0;
        main.IsPunchEnabled = false;
        (start, end, playFrom, _) = main.PlanRecording(3.0, isPlaying: false);
        Assert.Equal(((double?)null, (double?)null, 3.0), (start, end, playFrom));
        Assert.Equal(1, main.AppSettings.CountInBars);
    }

    [Fact]
    public void Punch_DefaultsToTheLoopAndIsSetFromTheRuler()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.SetLoopRange(8.0, 12.0);

        main.IsPunchEnabled = true;
        Assert.Equal((8.0, 12.0), (main.PunchStartBeat, main.PunchEndBeat));
        Assert.True(main.Arrangement.IsPunchEnabled);

        main.SetPunchIn(14.0);
        Assert.Equal((14.0, 18.0), (main.PunchStartBeat, main.PunchEndBeat));
        main.SetPunchOut(10.0);
        Assert.Equal((6.0, 10.0), (main.PunchStartBeat, main.PunchEndBeat));
        Assert.Contains(main.BuildSectionMenu(30.0), entry => entry.Title == "Record_PunchInHere");
        Assert.Contains(main.RecordOptionsMenu, entry => entry.Title == "Record_CountIn");
    }

    [Fact]
    public void Capture_AddsTheLastPhraseToTheSelectedTrack()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsInstrumentTrack);
        main.SelectTrack(track);
        int clipsBefore = track.Clips.Count;

        main.HandleLiveNote(true, 60, 0.8);
        main.HandleLiveNote(false, 60, 0.0);
        main.CaptureCommand.Execute(null);

        Assert.Equal(clipsBefore + 1, track.Clips.Count);
        Assert.Equal("Status_Captured", main.StatusText);
        main.UndoCommand.Execute(null);
        Assert.Equal(clipsBefore, track.Clips.Count);

        main.CaptureCommand.Execute(null);
        Assert.Equal("Status_CaptureEmpty", main.StatusText);
    }

    [Fact]
    public void ClipEditor_CompsTakesAndUndoes()
    {
        (MainViewModel main, ClipViewModel clip, double[] playhead) = CreateAudioClip(takes: 3);
        using MainViewModel owner = main;
        AudioClipEditorViewModel editor = new(clip, new AudioRecoveryTests.KeyEchoLocalization(), _ => { }, () => playhead[0], _ => -6.0);
        Assert.False(editor.IsComped);

        playhead[0] = clip.StartBeat + 2.0;
        editor.SplitCompAtPlayheadCommand.Execute(null);
        Assert.True(editor.IsComped);
        Assert.Equal(2, editor.CompSegments.Count);
        Assert.Equal([0.0, 2.0], editor.CompSegments.Select(segment => segment.StartBeat));

        editor.CompSegments[1].TakeIndex = 0;
        AudioClipContent audio = clip.Definition.Audio!;
        Assert.Equal(0, audio.TakeIndexAt(3.0));
        Assert.Equal(2, audio.TakeIndexAt(1.0));

        editor.RemoveSegment(editor.CompSegments[1]);
        Assert.False(clip.Definition.Audio!.IsComped);

        main.UndoCommand.Execute(null);
        Assert.True(main.Tracks[^1].Clips.Single().Definition.Audio!.IsComped);
    }

    [Fact]
    public void ClipEditor_ReverseNormalizeSoftFadesAndWarpMarkers()
    {
        (MainViewModel main, ClipViewModel clip, double[] playhead) = CreateAudioClip(takes: 1);
        using MainViewModel owner = main;
        AudioClipEditorViewModel editor = new(clip, new AudioRecoveryTests.KeyEchoLocalization(), _ => { }, () => playhead[0], _ => -6.0);

        editor.IsReversed = true;
        Assert.True(clip.Definition.Audio!.IsReversed);
        editor.HasSoftFades = true;
        Assert.Equal(FadeCurve.EqualPower, clip.Definition.Audio!.FadeOutCurve);
        editor.NormalizeCommand.Execute(null);
        Assert.Equal(5.0, clip.Definition.Audio!.GainDecibels, 9);

        playhead[0] = clip.StartBeat + 1.1;
        editor.AddWarpMarkerCommand.Execute(null);
        Assert.Empty(clip.Definition.Audio!.WarpMarkers);

        editor.IsWarped = true;
        editor.AddWarpMarkerCommand.Execute(null);
        WarpMarker marker = Assert.Single(clip.Definition.Audio!.WarpMarkers);
        Assert.Equal(1.0, marker.Beat, 9);
        Assert.Equal(1.1 * 0.5, marker.SourceSeconds, 9);
        Assert.Equal("AudioClip_WarpMarkerCount", editor.WarpMarkerText);
        editor.ClearWarpMarkersCommand.Execute(null);
        Assert.Empty(clip.Definition.Audio!.WarpMarkers);
    }

    private static (MainViewModel Main, ClipViewModel Clip, double[] Playhead) CreateAudioClip(int takes)
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel track = main.Tracks[^1];
        MidiClipDefinition definition = new()
        {
            Name = "Gesang",
            StartBeat = 4.0,
            LengthBeats = 8.0,
            Audio = new AudioClipContent
            {
                Takes = [.. Enumerable.Range(1, takes).Select(index => new AudioTakeDefinition { Name = "Take " + index, FilePath = "missing-" + index + ".wav" })],
                ActiveTakeIndex = takes - 1,
                SourceTempoBeatsPerMinute = 120.0,
            },
        };
        ClipViewModel clip = track.AddClip(definition, "Edit_RecordAudio");
        return (main, clip, [0.0]);
    }
}
