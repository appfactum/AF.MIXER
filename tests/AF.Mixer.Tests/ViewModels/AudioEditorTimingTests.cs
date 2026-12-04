using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio-Editor, Ebene „Timing“: Anschläge, Warp-Marker, Quantisieren, Teilen.</summary>
public sealed class AudioEditorTimingTests
{
    // Zwei Sekunden bei 120 BPM = 4 Schläge; Schläge bei 0,53 s, 1,03 s, 1,53 s (je 30 ms zu spät).
    private static string WriteLateHits()
    {
        const int SampleRate = 48_000;
        float[] samples = new float[2 * SampleRate];
        foreach (double time in new[] { 0.53, 1.03, 1.53 })
        {
            int start = (int)(time * SampleRate);
            for (int index = start; index < start + 4_800; index++)
            {
                double age = (index - start) / (double)SampleRate;
                samples[index] += (float)(0.8 * Math.Exp(-age * 30.0) * Math.Sin(2.0 * Math.PI * 300.0 * age));
            }
        }

        string path = Path.Combine(Path.GetTempPath(), "afmixer-timing-" + Guid.NewGuid().ToString("N") + ".wav");
        LoopLibrary.WriteWave(new AudioSource(samples, (float[])samples.Clone(), SampleRate), path);
        return path;
    }

    private static async Task<(MainViewModel Main, AudioEditorViewModel Editor, string Path)> OpenAsync()
    {
        string path = WriteLateHits();
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        ClipViewModel clip = main.InsertAudioLoop("Schläge", path, 120.0, 4.0, string.Empty, newTrack: true)!;
        main.Arrangement.SelectClip(clip);
        main.AudioEditor.Layer = AudioEditorLayer.Timing;
        await main.AudioEditor.TransientsTask;
        return (main, main.AudioEditor, path);
    }

    [Fact]
    public async Task OnsetsAreFound_AndQuantizingPutsThemOnTheGrid()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            Assert.False(editor.IsAnalyzing);
            IReadOnlyList<double> before = editor.TransientBeats;
            Assert.Equal(3, before.Count);
            Assert.InRange(before[0], 1.03, 1.09);
            Assert.True(editor.QuantizeCommand.CanExecute(null));
            Assert.Equal(1.0, editor.Clip!.StretchAt(1.0), 6);

            // Halbe Stärke: die Anschläge wandern den halben Weg zum Raster.
            editor.QuantizeGridIndex = 0;
            editor.QuantizeStrength = 0.5;
            editor.QuantizeCommand.Execute(null);
            Assert.Equal(3, main.AudioEditor.Clip!.WarpMarkers.Count);
            Assert.InRange(main.AudioEditor.TransientBeats[0], 1.01, 1.05);

            // Volle Stärke: genau auf den Schlägen.
            editor.QuantizeStrength = 1.0;
            editor.QuantizeCommand.Execute(null);
            IReadOnlyList<double> after = main.AudioEditor.TransientBeats;
            Assert.Equal(3, after.Count);
            Assert.Equal(1.0, after[0], 3);
            Assert.Equal(2.0, after[1], 3);
            Assert.Equal(3.0, after[2], 3);
            // Vor dem ersten Marker wurde gestaucht (mehr Audio je Schlag), also Wert unter 1.
            Assert.True(main.AudioEditor.Clip!.StretchAt(0.5) < 1.0);

            main.UndoCommand.Execute(null);
            main.UndoCommand.Execute(null);
            Assert.Empty(main.AudioEditor.Clip!.WarpMarkers);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task Markers_PinTheAudio_AndDraggingStretchesIt()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            AudioClipEditorViewModel clip = editor.Clip!;
            double? nearest = editor.NearestTransient(1.0, 0.2);
            Assert.True(nearest.HasValue);
            Assert.False(editor.NearestTransient(0.3, 0.05).HasValue);

            // Marker auf dem ersten Anschlag: der Clip klingt unverändert.
            int index = clip.AddWarpMarker(nearest!.Value);
            Assert.Equal(0, index);
            Assert.Equal(nearest.Value, editor.TransientBeats[0], 6);
            Assert.Equal(-1, clip.AddWarpMarker(0.0));
            Assert.Equal(-1, clip.AddWarpMarker(99.0));

            // Ziehen auf Schlag 1: der Anschlag wandert mit; davor gestaucht, dahinter gedehnt.
            clip.BeginChangeCommand.Execute(null);
            clip.MoveWarpMarker(0, 1.0);
            clip.EndChangeCommand.Execute(null);
            Assert.Equal(1.0, editor.TransientBeats[0], 6);
            Assert.True(clip.StretchAt(0.5) < 1.0);

            // Ein zweiter Marker begrenzt das Ziehen des ersten.
            int second = clip.AddWarpMarker(2.5);
            Assert.Equal(1, second);
            clip.MoveWarpMarker(0, 99.0);
            Assert.True(clip.WarpMarkers[0].Beat < 2.5);
            clip.RemoveWarpMarker(1);
            clip.RemoveWarpMarker(0);
            Assert.Empty(clip.WarpMarkers);
            clip.RemoveWarpMarker(5);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task SplittingAtOnsets_MakesOneClipPerHit()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            TrackViewModel track = editor.Clip!.Clip.Track;
            editor.SplitAtTransientsCommand.Execute(null);
            Assert.Equal(4, track.Clips.Count);
            Assert.Equal(4.0, track.Clips.Sum(clip => clip.LengthBeats), 6);

            // Empfindlichkeit ändern sucht neu; ohne Timing-Ebene wird nicht gesucht.
            editor.Sensitivity = 0.9;
            await editor.TransientsTask;
            Assert.False(editor.IsAnalyzing);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }
}
