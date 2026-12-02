using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Pegelkurve eines Audio-Clips (Audio-Editor, Ebene „Pegel“).</summary>
public sealed class GainEnvelopeTests
{
    private static List<GainPoint> Points(params (double Beat, double Decibels)[] values)
        => [.. values.Select(value => new GainPoint { Beat = value.Beat, Decibels = value.Decibels })];

    [Fact]
    public void TheCurveIsFlatOutside_AndStraightBetweenPoints()
    {
        Assert.Equal(0.0, GainEnvelope.DecibelsAt([], 3.0));
        List<GainPoint> points = Points((1.0, -6.0), (3.0, 6.0));
        Assert.Equal(-6.0, GainEnvelope.DecibelsAt(points, 0.0), 9);
        Assert.Equal(-6.0, GainEnvelope.DecibelsAt(points, 1.0), 9);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(points, 2.0), 9);
        Assert.Equal(6.0, GainEnvelope.DecibelsAt(points, 3.0), 9);
        Assert.Equal(6.0, GainEnvelope.DecibelsAt(points, 99.0), 9);

        // Die Wiedergabe rechnet dieselbe Kurve (hier ab Schlag 1 des Clips).
        GainEnvelopePlayback playback = new(points, 1.0);
        Assert.Equal(Math.Pow(10.0, -6.0 / 20.0), playback.GainAt(0.0), 5);
        Assert.Equal(1.0, playback.GainAt(1.0), 5);
        Assert.Equal(Math.Pow(10.0, 6.0 / 20.0), playback.GainAt(50.0), 5);
        Assert.Equal(1f, new GainEnvelopePlayback([], 0.0).GainAt(2.0));
    }

    [Fact]
    public void Splitting_KeepsTheSoundOfBothParts()
    {
        List<GainPoint> points = Points((0.0, 0.0), (4.0, 8.0), (6.0, -4.0));
        (List<GainPoint> front, List<GainPoint> back) = GainEnvelope.Split(points, 2.0);
        Assert.Equal(4.0, GainEnvelope.DecibelsAt(front, 2.0), 9);
        Assert.Equal(2.0, GainEnvelope.DecibelsAt(front, 1.0), 9);
        Assert.Equal(4.0, GainEnvelope.DecibelsAt(back, 0.0), 9);
        Assert.Equal(8.0, GainEnvelope.DecibelsAt(back, 2.0), 9);
        Assert.Equal(-4.0, GainEnvelope.DecibelsAt(back, 4.0), 9);
        Assert.Empty(GainEnvelope.Split([], 2.0).Front);
        Assert.Empty(GainEnvelope.Split([], 2.0).Back);
    }

    [Fact]
    public void RaisingARange_LeavesTheRestAlone()
    {
        List<GainPoint> points = [];
        GainEnvelope.OffsetRange(points, 2.0, 4.0, 3.0, 8.0);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(points, 1.0), 9);
        Assert.Equal(3.0, GainEnvelope.DecibelsAt(points, 2.0), 9);
        Assert.Equal(3.0, GainEnvelope.DecibelsAt(points, 3.0), 9);
        Assert.Equal(3.0, GainEnvelope.DecibelsAt(points, 4.0), 9);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(points, 5.0), 9);

        // Noch einmal anheben: innen +6, außen weiter 0; die Punkte bleiben sortiert.
        GainEnvelope.OffsetRange(points, 2.0, 4.0, 3.0, 8.0);
        Assert.Equal(6.0, GainEnvelope.DecibelsAt(points, 3.0), 9);
        Assert.Equal(0.0, GainEnvelope.DecibelsAt(points, 1.0), 9);
        Assert.Equal(points.Select(point => point.Beat).Order(), points.Select(point => point.Beat));

        // Bereich bis ans Ende, Werte bleiben in ihren Grenzen.
        GainEnvelope.OffsetRange(points, 6.0, 8.0, 100.0, 8.0);
        Assert.Equal(GainEnvelope.MaximumDecibels, GainEnvelope.DecibelsAt(points, 8.0), 9);
    }

    [Fact]
    public void TheEditorSetsMovesAndRemovesPoints_WithUndo()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        string path = Path.Combine(Path.GetTempPath(), "afmixer-envelope-" + Guid.NewGuid().ToString("N") + ".wav");
        ClipViewModel clip = main.InsertAudioLoop("Probe", path, 120.0, 8.0, string.Empty, newTrack: true)!;
        main.Arrangement.SelectClip(clip);
        AudioClipEditorViewModel editor = main.AudioEditor.Clip!;
        Assert.False(editor.HasGainEnvelope);
        Assert.False(editor.ClearGainEnvelopeCommand.CanExecute(null));

        int first = editor.AddGainPoint(4.0, 6.0);
        int second = editor.AddGainPoint(2.0, -3.0);
        Assert.Equal(0, second);
        Assert.Equal(2, editor.GainPoints.Count);
        Assert.Equal(1.5, editor.EnvelopeDecibelsAt(3.0), 9);
        Assert.True(first >= 0);

        // Ziehen: ein Punkt bleibt zwischen seinen Nachbarn; die ganze Bewegung ist ein Rückgängig-Schritt.
        editor.BeginChangeCommand.Execute(null);
        editor.MoveGainPoint(0, 3.0, -6.0);
        editor.MoveGainPoint(0, 99.0, -6.0);
        editor.EndChangeCommand.Execute(null);
        Assert.Equal(4.0, editor.GainPoints[0].Beat, 9);
        Assert.Equal(-6.0, editor.GainPoints[0].Decibels, 9);
        main.UndoCommand.Execute(null);
        AudioClipEditorViewModel afterUndo = main.AudioEditor.Clip!;
        Assert.Equal(2.0, afterUndo.GainPoints[0].Beat, 9);
        Assert.Equal(-3.0, afterUndo.GainPoints[0].Decibels, 9);

        // Bereich anheben über den Editor: die Ebene „Pegel“ wird gezeigt.
        main.AudioEditor.SetSelection(5.0, 6.0);
        main.AudioEditor.RaiseSelectionCommand.Execute(null);
        Assert.Equal(AudioEditorLayer.Level, main.AudioEditor.Layer);
        AudioClipEditorViewModel raised = main.AudioEditor.Clip!;
        Assert.Equal(raised.EnvelopeDecibelsAt(4.5) + AudioEditorViewModel.RangeStepDecibels, raised.EnvelopeDecibelsAt(5.5), 6);

        // Das Bild zeigt, was man hört: Teilen erhält die Kurve in beiden Teilen.
        double before = raised.EnvelopeDecibelsAt(5.5);
        Assert.True(main.AudioEditor.SplitAt(5.25));
        // (Nach „Rückgängig“ sind die Clips der Spur neu aufgebaut: den hinteren über seine Stelle finden.)
        ClipViewModel back = main.AudioEditor.Clip!.Clip.Track.Clips.OrderBy(candidate => candidate.StartBeat).Last();
        Assert.Equal(before, GainEnvelope.DecibelsAt(back.Definition.Audio!.GainPoints, 0.25), 6);

        main.AudioEditor.Clip!.ClearGainEnvelopeCommand.Execute(null);
        Assert.False(main.AudioEditor.Clip!.HasGainEnvelope);
        main.AudioEditor.Clip!.RemoveGainPoint(5);
    }
}
