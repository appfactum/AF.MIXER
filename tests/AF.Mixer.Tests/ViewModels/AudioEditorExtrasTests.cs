using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio-Editor: „Im Takt“, Dehn-Art, Tonhöhenkurve im Ton.</summary>
public sealed class AudioEditorExtrasTests
{
    private const int SampleRate = 48_000;

    private static string Write(float[] samples)
    {
        string path = Path.Combine(Path.GetTempPath(), "afmixer-extras-" + Guid.NewGuid().ToString("N") + ".wav");
        LoopLibrary.WriteWave(new AudioSource(samples, (float[])samples.Clone(), SampleRate), path);
        return path;
    }

    // Zwei Sekunden bei 120 BPM = 4 Schläge; Schläge bei 0,53 s, 1,03 s, 1,53 s (je 30 ms zu spät).
    private static float[] LateHits()
    {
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

        return samples;
    }

    private static (MainViewModel Main, string Path) Open(float[] samples)
    {
        string path = Write(samples);
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Project.TempoBeatsPerMinute = 120.0;
        ClipViewModel clip = main.InsertAudioLoop("Clip", path, 120.0, 4.0, string.Empty, newTrack: true)!;
        main.Arrangement.SelectClip(clip);
        return (main, path);
    }

    [Fact]
    public async Task InTime_FindsTheHits_AndPutsThemOnTheGrid_InOneStep()
    {
        (MainViewModel main, string path) = Open(LateHits());
        using MainViewModel disposable = main;
        try
        {
            AudioEditorViewModel editor = main.AudioEditor;
            Assert.Equal(AudioEditorLayer.Clip, editor.Layer);
            Assert.True(editor.InTimeCommand.CanExecute(null));
            editor.InTimeCommand.Execute(null);
            await editor.InTimeTask;

            // Die Anschläge (0,53 s = Schlag 1,06 …) liegen jetzt auf den Schlägen 1, 2, 3.
            List<WarpMarker> markers = main.Arrangement.SelectedClip!.Definition.Audio!.WarpMarkers;
            Assert.Equal(3, markers.Count);
            for (int index = 0; index < 3; index++)
            {
                Assert.InRange(markers[index].Beat, index + 1 - 0.01, index + 1 + 0.01);
                Assert.InRange(markers[index].SourceSeconds, (0.5 * (index + 1)) + 0.02, (0.5 * (index + 1)) + 0.04);
            }

            Assert.Equal(AudioEditorLayer.Timing, main.AudioEditor.Layer);
            // Ein Schritt zurück: wieder wie gespielt.
            main.UndoCommand.Execute(null);
            Assert.Empty(main.Arrangement.SelectedClip!.Definition.Audio!.WarpMarkers);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void StretchMode_IsStoredUndoably_AndChangesHowTheClipIsStretched()
    {
        (MainViewModel main, string path) = Open(LateHits());
        using MainViewModel disposable = main;
        try
        {
            AudioClipEditorViewModel clip = main.AudioEditor.Clip!;
            Assert.Equal(0, clip.StretchModeIndex);
            Assert.Equal(4, clip.StretchModeNames.Count);
            clip.StretchModeIndex = 3;
            Assert.Equal(AudioStretchMode.Repitch, main.Arrangement.SelectedClip!.Definition.Audio!.StretchMode);
            Assert.Equal(AudioStretchMode.Repitch, main.Arrangement.SelectedClip!.Definition.Audio!.Clone().StretchMode);
            main.UndoCommand.Execute(null);
            Assert.Equal(AudioStretchMode.Automatic, main.Arrangement.SelectedClip!.Definition.Audio!.StretchMode);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }

        // Ein Ton von 440 Hz, auf 80 % der Länge gebracht: gedehnt bleibt die Tonhöhe, „wie Tonband“ steigt sie auf 550 Hz.
        float[] tone = [.. Enumerable.Range(0, SampleRate).Select(index => (float)(0.4 * Math.Sin(2.0 * Math.PI * 440.0 * index / SampleRate)))];
        AudioSource source = new(tone, (float[])tone.Clone(), SampleRate);
        foreach (AudioStretchMode mode in new[] { AudioStretchMode.Automatic, AudioStretchMode.Rhythmic, AudioStretchMode.Tonal, AudioStretchMode.Repitch })
        {
            AudioSource result = AudioProcessing.StretchAndTranspose(source, 0.8, 0, mode);
            Assert.InRange(result.FrameCount, (int)(0.8 * SampleRate) - 64, (int)(0.8 * SampleRate) + 64);
            double expected = mode == AudioStretchMode.Repitch ? 550.0 : 440.0;
            double pitch = PitchDetector.DetectNotes(result).Single().Pitch;
            double hertz = 440.0 * Math.Pow(2.0, (pitch - 69.0) / 12.0);
            Assert.InRange(hertz, expected * 0.99, expected * 1.01);
        }

        // Die Marker-Fassung kennt die Art ebenfalls: gleiche Länge, „wie Tonband“ mit veränderter Tonhöhe.
        AudioSource mapped = AudioProcessing.StretchToMap(source, frame => frame * 1.25, (int)(0.8 * SampleRate), AudioStretchMode.Repitch);
        Assert.Equal((int)(0.8 * SampleRate), mapped.FrameCount);
        double mappedHertz = 440.0 * Math.Pow(2.0, (PitchDetector.DetectNotes(mapped).Single().Pitch - 69.0) / 12.0);
        Assert.InRange(mappedHertz, 544.0, 556.0);
    }

    [Fact]
    public async Task PitchCurve_FollowsTheVibratoInsideANote_AndMovesWithTheCorrection()
    {
        // Ein Ton um a′ (69) mit Vibrato ±0,3 Halbtöne, 5-mal je Sekunde, 1,2 s lang.
        float[] samples = new float[2 * SampleRate];
        double phase = 0.0;
        for (int index = 0; index < (int)(1.2 * SampleRate); index++)
        {
            double time = index / (double)SampleRate;
            double pitch = 69.0 + (0.3 * Math.Sin(2.0 * Math.PI * 5.0 * time));
            phase += 2.0 * Math.PI * 440.0 * Math.Pow(2.0, (pitch - 69.0) / 12.0) / SampleRate;
            double fade = Math.Min(1.0, Math.Min(index, (1.2 * SampleRate) - index) / 480.0);
            samples[index] = (float)(fade * 0.4 * (Math.Sin(phase) + (0.4 * Math.Sin(2.0 * phase))));
        }

        (MainViewModel main, string path) = Open(samples);
        using MainViewModel disposable = main;
        try
        {
            AudioEditorViewModel editor = main.AudioEditor;
            editor.Layer = AudioEditorLayer.Pitch;
            await editor.PitchTask;
            AudioPitchNote note = Assert.Single(editor.PitchNotes);
            IReadOnlyList<(double Beat, double Pitch)> curve = editor.PitchCurveOf(note);
            Assert.InRange(curve.Count, 20, 70);
            Assert.True(curve.All(point => point.Beat >= note.StartBeat - 1e-6 && point.Beat <= note.EndBeat + 1e-6));
            // Das Vibrato ist zu sehen: der Verlauf reicht deutlich über und unter die Mitte.
            Assert.InRange(curve.Max(point => point.Pitch), 69.2, 69.4);
            Assert.InRange(curve.Min(point => point.Pitch), 68.6, 68.8);
            Assert.True(curve.Zip(curve.Skip(1), (first, second) => second.Beat > first.Beat).All(isRising => isRising));

            // Korrektur um einen Halbton: der Verlauf wandert mit.
            editor.ShiftNote(0, 1.0);
            IReadOnlyList<(double Beat, double Pitch)> shifted = main.AudioEditor.PitchCurveOf(main.AudioEditor.PitchNotes[0]);
            Assert.InRange(shifted.Max(point => point.Pitch), 70.2, 70.4);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task Brush_AttenuatesAlongThePaintedTrail_Undoably()
    {
        // 300 Hz und 3 kHz zusammen, 2 s = 4 Schläge.
        float[] samples = [.. Enumerable.Range(0, 2 * SampleRate).Select(index =>
            (float)((0.3 * Math.Sin(2.0 * Math.PI * 300.0 * index / SampleRate)) + (0.3 * Math.Sin(2.0 * Math.PI * 3000.0 * index / SampleRate))))];
        (MainViewModel main, string path) = Open(samples);
        using MainViewModel disposable = main;
        try
        {
            AudioEditorViewModel editor = main.AudioEditor;
            // Den Pinsel gibt es nur im Spektrum.
            editor.Tool = AudioEditorTool.Brush;
            Assert.Equal(AudioEditorTool.Arrow, editor.Tool);
            editor.Layer = AudioEditorLayer.Spectrum;
            await editor.SpectrumTask;
            editor.Tool = AudioEditorTool.Brush;
            Assert.Equal(AudioEditorTool.Brush, editor.Tool);
            editor.BrushSize = 0.5;
            Assert.InRange(editor.BrushOctaves, 0.15, 0.2);
            editor.AttenuateDecibels = -30.0;

            // Ein Strich bei 3 kHz von Schlag 1 bis 3 (0,5 s bis 1,5 s), nur zwei Punkte – die Lücke wird gefüllt.
            editor.AddBrushStroke([(1.0, 3000.0), (3.0, 3000.0)]);
            await main.AudioEditor.SpectrumTask;
            AudioRepair repair = Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
            Assert.Equal(AudioRepairKind.Attenuate, repair.Kind);
            Assert.Equal(2, repair.Stroke.Count);
            Assert.Equal(0.5, repair.Stroke[0].Seconds, 3);
            Assert.Equal(1.5, repair.Stroke[1].Seconds, 3);
            Assert.Equal(-30.0, repair.Amount);
            Assert.Equal(2, repair.Clone().Stroke.Count);

            AudioSource repaired = AudioRepairProcessor.Apply(AudioSourceCache.Decode(path), [repair]);
            Assert.InRange(Level(repaired.Left, 3000.0, 0.8, 1.2), 0.3 * 0.02, 0.3 * 0.06);
            Assert.InRange(Level(repaired.Left, 300.0, 0.8, 1.2), 0.29, 0.31);
            Assert.InRange(Level(repaired.Left, 3000.0, 0.0, 0.3), 0.29, 0.31);
            Assert.InRange(Level(repaired.Left, 3000.0, 1.7, 2.0), 0.29, 0.31);

            // Das Bild zeigt den Strich; Rückgängig nimmt ihn zurück; in einer anderen Ebene ist der Pinsel weg.
            Spectrogram picture = main.AudioEditor.Spectrum!;
            Assert.True(picture.ValueAt((int)(1.0 / picture.SecondsPerColumn), (int)picture.RowOfHertz(3000.0)) < 180);
            main.UndoCommand.Execute(null);
            Assert.Empty(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
            main.AudioEditor.Layer = AudioEditorLayer.Clip;
            Assert.Equal(AudioEditorTool.Arrow, main.AudioEditor.Tool);

            // Ein schräger Strich (Glissando von 2 auf 4 kHz) trifft 3 kHz nur in der Mitte.
            AudioRepair slanted = new()
            {
                Kind = AudioRepairKind.Attenuate, Amount = -30.0, BrushSeconds = 0.04, BrushOctaves = 0.1,
                Stroke = [new AudioBrushPoint { Seconds = 0.5, Hertz = 2000.0 }, new AudioBrushPoint { Seconds = 1.5, Hertz = 4500.0 }],
            };
            AudioSource glide = AudioRepairProcessor.Apply(AudioSourceCache.Decode(path), [slanted]);
            Assert.True(Level(glide.Left, 3000.0, 0.95, 1.05) < 0.3 * 0.2);
            Assert.InRange(Level(glide.Left, 3000.0, 0.55, 0.7), 0.27, 0.31);
            Assert.InRange(Level(glide.Left, 3000.0, 1.3, 1.45), 0.27, 0.31);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task Takes_AreShownInRows_AndPutTogetherByDragging()
    {
        float[] Tone(double amplitude) => [.. Enumerable.Range(0, 2 * SampleRate).Select(index => (float)(amplitude * Math.Sin(2.0 * Math.PI * 220.0 * index / SampleRate)))];
        (MainViewModel main, string path) = Open(Tone(0.2));
        string second = Write(Tone(0.5));
        string third = Write(Tone(0.8));
        using MainViewModel disposable = main;
        try
        {
            // Ein Take: keine Ebene „Takes“.
            Assert.False(main.AudioEditor.ShowTakesLayer);
            main.AudioEditor.Layer = AudioEditorLayer.Takes;
            Assert.Equal(AudioEditorLayer.Clip, main.AudioEditor.Layer);

            ClipViewModel clip = main.Arrangement.SelectedClip!;
            clip.Track.EditClip(clip, definition =>
            {
                definition.Audio!.Takes.Add(new AudioTakeDefinition { Name = "Take 2", FilePath = second });
                definition.Audio!.Takes.Add(new AudioTakeDefinition { Name = "Take 3", FilePath = third });
            }, "Edit_Comp");
            main.Arrangement.SelectClip(null);
            main.Arrangement.SelectClip(clip);
            AudioEditorViewModel editor = main.AudioEditor;
            Assert.True(editor.ShowTakesLayer);
            Assert.Equal(3, editor.TakeNames.Count);
            editor.Layer = AudioEditorLayer.Takes;
            Assert.True(editor.IsTakesLayer);
            await editor.TakePeaksTask;

            // Jede Zeile zeigt ihre eigene Aufnahme.
            Assert.InRange(editor.TakeLevel(0, 0.0, 4.0), 0.19f, 0.21f);
            Assert.InRange(editor.TakeLevel(1, 1.0, 2.0), 0.49f, 0.51f);
            Assert.InRange(editor.TakeLevel(2, 3.0, 3.1), 0.7f, 0.81f);
            Assert.Equal(0f, editor.TakeLevel(7, 0.0, 1.0));
            Assert.Empty(editor.CompBoundaries);
            string single = editor.TakesText;

            // Ziehen in Zeile 2 von Schlag 1 bis 2: dort spielt Take 2, davor und danach Take 1.
            editor.CompToTake(2.0, 1.0, 1);
            AudioClipContent audio = main.Arrangement.SelectedClip!.Definition.Audio!;
            Assert.True(audio.IsComped);
            Assert.Equal(2, main.AudioEditor.CompBoundaries.Count);
            Assert.Equal(0, main.AudioEditor.PlayingTakeAt(0.5));
            Assert.Equal(1, main.AudioEditor.PlayingTakeAt(1.5));
            Assert.Equal(0, main.AudioEditor.PlayingTakeAt(2.5));
            Assert.NotEqual(single, main.AudioEditor.TakesText);
            Assert.False(main.AudioEditor.WriteCommand.CanExecute(null));

            // Anschließend weiterziehen: gleiche Nachbarn verschmelzen.
            main.AudioEditor.CompToTake(2.0, 3.0, 1);
            Assert.Equal(2, main.AudioEditor.CompBoundaries.Count);
            Assert.Equal(1.0, main.AudioEditor.CompBoundaries[0], 9);
            Assert.Equal(3.0, main.AudioEditor.CompBoundaries[1], 9);

            // Klick in Zeile 3 auf den Abschnitt 1…3: der ganze Abschnitt spielt Take 3.
            main.AudioEditor.CompSectionToTake(1.7, 2);
            Assert.Equal(2, main.AudioEditor.PlayingTakeAt(1.1));
            Assert.Equal(2, main.AudioEditor.PlayingTakeAt(2.9));
            Assert.Equal(0, main.AudioEditor.PlayingTakeAt(3.5));

            // Rückgängig: wieder Take 2 im Abschnitt.
            main.UndoCommand.Execute(null);
            Assert.Equal(1, main.AudioEditor.PlayingTakeAt(1.5));

            // Über den ganzen Clip ziehen: ein Take durchgehend, kein Comp mehr.
            main.AudioEditor.CompToTake(0.0, 4.0, 2);
            audio = main.Arrangement.SelectedClip!.Definition.Audio!;
            Assert.False(audio.IsComped);
            Assert.Equal(2, audio.ActiveTakeIndex);
            Assert.Empty(main.AudioEditor.CompBoundaries);

            // Doppelklick in Zeile 1: der ganze Clip spielt Take 1.
            main.AudioEditor.CompToTake(1.0, 2.0, 1);
            main.AudioEditor.UseTakeEverywhere(0);
            audio = main.Arrangement.SelectedClip!.Definition.Audio!;
            Assert.False(audio.IsComped);
            Assert.Equal(0, audio.ActiveTakeIndex);
        }
        finally
        {
            TestFiles.DeleteFile(path);
            TestFiles.DeleteFile(second);
            TestFiles.DeleteFile(third);
        }
    }

    /// <summary>Nach dem Zusammensetzen untersuchen Timing, Tonhöhe und Spektrum das, was erklingt – und ändern den richtigen Take.</summary>
    [Fact]
    public async Task Comp_IsAnalyzedAsItSounds_AndEditsReachThePlayingTake()
    {
        // Gezupfte Töne an den Schlägen first, first + 1, … (120 BPM: ein Schlag = 0,5 s), davor lead Sekunden Vorlauf in der Datei.
        float[] Plucks(double hertz, double first, double lead) => [.. Enumerable.Range(0, (int)((2.0 + lead) * SampleRate)).Select(index =>
        {
            double beat = ((index / (double)SampleRate) - lead) / 0.5;
            double sinceHit = (beat - first) - Math.Floor(beat - first);
            return beat < first || sinceHit > 0.7 ? 0f : (float)(0.5 * Math.Exp(-2.0 * sinceHit) * Math.Sin(2.0 * Math.PI * hertz * index / SampleRate));
        })];
        (MainViewModel main, string path) = Open(Plucks(220.0, 0.5, 0.0));
        const double Lead = 0.1;
        double secondHertz = 330.0 * Math.Pow(2.0, 0.4 / 12.0);
        string second = Write(Plucks(secondHertz, 0.6, Lead));
        using MainViewModel disposable = main;
        try
        {
            ClipViewModel clip = main.Arrangement.SelectedClip!;
            clip.Track.EditClip(clip, definition => definition.Audio!.Takes.Add(new AudioTakeDefinition { Name = "Take 2", FilePath = second, FileOffsetSeconds = Lead }), "Edit_Comp");
            main.Arrangement.SelectClip(null);
            main.Arrangement.SelectClip(clip);
            main.AudioEditor.CompToTake(1.0, 3.0, 1);
            AudioEditorViewModel editor = main.AudioEditor;

            editor.Layer = AudioEditorLayer.Timing;
            await editor.TransientsTask;
            double[] expected = [0.5, 1.6, 2.6, 3.5];
            foreach (double beat in expected)
            {
                Assert.Contains(editor.TransientBeats, found => Math.Abs(found - beat) < 0.04);
            }

            Assert.DoesNotContain(editor.TransientBeats, found => Math.Abs(found - 1.5) < 0.04 || Math.Abs(found - 2.5) < 0.04);

            editor.Layer = AudioEditorLayer.Pitch;
            await editor.PitchTask;
            AudioPitchNote sharp = editor.PitchNotes.First(note => note.StartBeat is > 1.5 and < 1.8);
            Assert.InRange(sharp.OriginalPitch, 64.2, 64.6);
            Assert.InRange(editor.PitchNotes[0].OriginalPitch, 56.9, 57.1);
            editor.ShiftNote(sharp.Index, -0.4);
            PitchEdit edit = Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.PitchEdits);
            Assert.Equal(1, edit.TakeIndex);
            Assert.InRange(edit.StartSeconds, 0.85, 0.95);
            Assert.Equal(-0.4, editor.PitchNotes[sharp.Index].ShiftSemitones, 6);

            // Eine Reparatur über die Naht hinweg trifft beide Takes an der richtigen Stelle, in einem Rückgängig-Schritt.
            editor.Layer = AudioEditorLayer.Spectrum;
            await editor.SpectrumTask;
            Spectrogram picture = editor.Spectrum!;
            int column = (int)(0.85 / picture.SecondsPerColumn);
            Assert.True(picture.ValueAt(column, (int)picture.RowOfHertz(secondHertz)) > picture.ValueAt(column, (int)picture.RowOfHertz(220.0)));
            editor.SetSelection(0.5, 2.0);
            editor.DeclickCommand.Execute(null);
            List<AudioRepair> repairs = main.Arrangement.SelectedClip!.Definition.Audio!.Repairs;
            Assert.Equal(2, repairs.Count);
            Assert.Equal((0, 0.25, 0.5), (repairs[0].TakeIndex, Math.Round(repairs[0].StartSeconds, 6), Math.Round(repairs[0].EndSeconds, 6)));
            Assert.Equal((1, 0.6, 1.1), (repairs[1].TakeIndex, Math.Round(repairs[1].StartSeconds, 6), Math.Round(repairs[1].EndSeconds, 6)));
            main.UndoCommand.Execute(null);
            Assert.Empty(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
        }
        finally
        {
            TestFiles.DeleteFile(path);
            TestFiles.DeleteFile(second);
        }
    }

    private static double Level(float[] data, double hertz, double fromSeconds, double toSeconds)
    {
        int from = (int)(fromSeconds * SampleRate);
        int to = Math.Min(data.Length, (int)(toSeconds * SampleRate));
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = from; index < to; index++)
        {
            real += data[index] * Math.Cos(2.0 * Math.PI * hertz * index / SampleRate);
            imaginary += data[index] * Math.Sin(2.0 * Math.PI * hertz * index / SampleRate);
        }

        return 2.0 * Math.Sqrt((real * real) + (imaginary * imaginary)) / (to - from);
    }
}
