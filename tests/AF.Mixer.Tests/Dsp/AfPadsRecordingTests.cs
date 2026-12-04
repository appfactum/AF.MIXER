using System.Diagnostics;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Aufnahme in AF Pads (Etappe D3): Rückblick 60 s, Aufnahme mit Schwelle, Aufräumen, Resampling, Engine.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPadsRecordingTests
{
    private const int SampleRate = 48_000;

    // Fortlaufender Zähler als Signal: jede Lücke oder Verdopplung ist in der Kopie zu sehen.
    private static float Code(long frame) => (frame % 10_000) / 10_000f;

    [Fact]
    public void Retro_Holds60SecondsStereoWithoutGaps_WhileWritingUnderLoad()
    {
        RetroBuffer buffer = new(SampleRate, 60.0);
        long written = 0;
        bool isWriting = true;
        Exception? writerError = null;
        // Der Schreiber wartet alle 15 Sekunden Audio auf eine weitere Kopie des Lesers. Sonst kann er auf einem
        // schnellen Rechner fertig sein, bevor der Leser überhaupt einmal kopiert hat (unter Windows beobachtet).
        int snapshots = 0;
        long framesPerCheckpoint = 15L * SampleRate;
        Thread writer = new(() =>
        {
            try
            {
                long nextCheckpoint = framesPerCheckpoint;
                int checkpoint = 0;
                float[] left = new float[480];
                float[] right = new float[480];
                Random random = new(1);
                long totalFrames = 75L * SampleRate;
                while (written < totalFrames)
                {
                    int block = random.Next(32, 480);
                    for (int index = 0; index < block; index++)
                    {
                        left[index] = Code(written + index);
                        right[index] = -Code(written + index);
                    }

                    buffer.Write(left.AsSpan(0, block), right.AsSpan(0, block));
                    written += block;
                    if (written >= nextCheckpoint)
                    {
                        checkpoint++;
                        nextCheckpoint += framesPerCheckpoint;
                        SpinWait.SpinUntil(() => Volatile.Read(ref snapshots) >= checkpoint, TimeSpan.FromSeconds(10));
                    }
                }
            }
            catch (Exception exception)
            {
                writerError = exception;
            }
            finally
            {
                Volatile.Write(ref isWriting, false);
            }
        });
        writer.Start();

        // Während geschrieben wird, immer wieder kopieren: jede Kopie muss lückenlos sein.
        while (Volatile.Read(ref isWriting))
        {
            (float[] left, float[] right, long first) = buffer.Snapshot(60.0);
            for (int index = 0; index < left.Length; index += 97)
            {
                Assert.Equal(Code(first + index), left[index]);
                Assert.Equal(-Code(first + index), right[index]);
            }

            Interlocked.Increment(ref snapshots);
        }

        writer.Join();
        Assert.Null(writerError);
        Assert.True(snapshots > 3, $"{snapshots} snapshots");

        (float[] full, _, long start) = buffer.Snapshot(60.0);
        Assert.Equal(60 * SampleRate, full.Length);
        Assert.Equal(buffer.WrittenFrames - (60L * SampleRate), start);
        Assert.All(Enumerable.Range(0, full.Length / 1_000), index => Assert.Equal(Code(start + (index * 1_000)), full[index * 1_000]));
    }

    [Fact]
    public void Retro_WritingIsCheapEnoughForTheAudioThread()
    {
        RetroBuffer buffer = new(SampleRate, 60.0);
        float[] left = new float[256];
        float[] right = new float[256];
        Stopwatch stopwatch = Stopwatch.StartNew();
        for (int block = 0; block < 60 * SampleRate / 256; block++)
        {
            buffer.Write(left, right);
        }

        stopwatch.Stop();

        // 60 Sekunden Stereo in einem Bruchteil der Zeit: kein Aussetzer, auch bei voller Last.
        Console.WriteLine($"AF Pads retro: 60 s stereo written in {stopwatch.Elapsed.TotalMilliseconds:F1} ms");
        Assert.True(stopwatch.Elapsed.TotalSeconds < 0.6 * CpuBudgetGroup.Factor, $"{stopwatch.Elapsed.TotalMilliseconds:F0} ms");
    }

    [Fact]
    public void Recorder_StartsAtTheThresholdWithPreRoll_AndStopsAfterSilence()
    {
        PadsRecorder recorder = new(SampleRate);
        recorder.Arm(thresholdDecibels: -30.0, maximumSeconds: 5.0, stopAfterSilenceSeconds: 0.5);
        Assert.Equal(PadsRecorderState.Armed, recorder.State);

        // 0,3 s leises Rauschen (unter der Schwelle), dann ein Schlag, dann Stille.
        float[] signal = new float[2 * SampleRate];
        Random random = new(2);
        for (int index = 0; index < signal.Length; index++)
        {
            signal[index] = (float)((random.NextDouble() - 0.5) * 0.004);
        }

        int hit = (int)(0.3 * SampleRate);
        for (int index = 0; index < SampleRate / 5; index++)
        {
            signal[hit + index] += (float)(0.6 * Math.Exp(-index / 2_400.0) * Math.Sin(2.0 * Math.PI * 200.0 * index / SampleRate));
        }

        for (int offset = 0; offset < signal.Length; offset += 256)
        {
            int block = Math.Min(256, signal.Length - offset);
            recorder.Write(signal.AsSpan(offset, block), signal.AsSpan(offset, block));
        }

        Assert.Equal(PadsRecorderState.Finished, recorder.State);
        PadSample take = recorder.TakeRecording("Take")!;
        Assert.False(take.IsStereo);

        // 10 ms Vorlauf vor dem Anschlag; Ende 50 ms nach dem Abklingen unter die Schwelle.
        int firstLoud = Array.FindIndex(take.Left, value => Math.Abs(value) > 0.0316f);
        Assert.InRange(firstLoud, 470, 490);
        Assert.InRange(take.Length / (double)SampleRate, 0.15, 0.45);

        // Abbrechen, solange nur gewartet wird: nichts aufgenommen.
        recorder.Arm(-20.0);
        recorder.Write(new float[256], new float[256]);
        recorder.Stop();
        Assert.Equal(PadsRecorderState.Idle, recorder.State);
        Assert.Null(recorder.TakeRecording("None"));

        // Ohne Stille-Ende: bis der Speicher voll ist.
        recorder.Arm(-120.0, maximumSeconds: 0.2);
        float[] tone = AfPadsCoreTests.Sine(300.0, 0.5, SampleRate);
        recorder.Write(tone, tone);
        Assert.Equal(PadsRecorderState.Finished, recorder.State);
        Assert.Equal((int)(0.2 * SampleRate), recorder.TakeRecording("Full")!.Length);
    }

    [Fact]
    public void Cleanup_TrimsNormalizesAndFades()
    {
        float[] samples = new float[SampleRate];
        for (int index = 12_000; index < 24_000; index++)
        {
            samples[index] = (float)(0.25 * Math.Sin(2.0 * Math.PI * 100.0 * index / SampleRate));
        }

        PadSample raw = new("raw", samples, null, SampleRate);
        PadSample trimmed = PadsAudioTools.TrimSilence(raw);
        Assert.InRange(trimmed.Length, 12_000, 12_400);
        Assert.True(Math.Abs(trimmed.Left[0]) < 0.01f);

        PadSample normalized = PadsAudioTools.Normalize(trimmed, -1.0);
        Assert.Equal(Math.Pow(10.0, -1.0 / 20.0), normalized.Left.Max(MathF.Abs), 3);

        PadSample faded = PadsAudioTools.Fade(normalized, 10.0, 20.0);
        Assert.Equal(0f, faded.Left[0]);
        Assert.True(Math.Abs(faded.Left[^1]) < 0.01f);
        Assert.Equal(normalized.Left[6_000], faded.Left[6_000]);

        PadSample silent = PadsAudioTools.TrimSilence(new PadSample("silent", new float[4_800], null, SampleRate));
        Assert.Equal(1, silent.Length);
    }

    [Fact]
    public void Resample_LayersPadsIntoANewSound()
    {
        PadsParameters kit = PadsKits.Default.CreateParameters();
        PadSample layered = PadsAudioTools.Resample(kit, [0, 2], velocity: 1.0f, name: "Kick+Snare");
        Assert.Equal("Kick+Snare", layered.Name);
        Assert.True(layered.IsStereo);
        Assert.Equal(Math.Pow(10.0, -1.0 / 20.0), Math.Max(layered.Left.Max(MathF.Abs), layered.Right!.Max(MathF.Abs)), 3);
        Assert.InRange(layered.Length / (double)SampleRate, 0.2, 10.0);

        // Auf ein Pad gelegt, klingt es wie beide Pads zusammen (bis auf den Pegel).
        PadsParameters target = new();
        target.Pads[0].Layers = [AfPadsCoreTests.Virtual("resampled", layered.Left, layered.Right)];
        PadsInstrument pads = AfPadsCoreTests.Create(target);
        AfPadsCoreTests.Hit(pads, 36);
        float[] replay = AfPadsCoreTests.Render(pads, 9_600).Left;
        PadsInstrument original = AfPadsCoreTests.Create(kit);
        AfPadsCoreTests.Hit(original, 36);
        AfPadsCoreTests.Hit(original, 38);
        float[] both = AfPadsCoreTests.Render(original, 9_600).Left;
        int lead = Array.FindIndex(both, value => Math.Abs(value) > 1e-4f);
        Assert.True(Correlation(both.AsSpan(lead, 4_800), replay.AsSpan(0, 4_800)) > 0.98);
    }

    [Fact]
    public void SampleStore_WritesWaveFilesAndAssignsThePad()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-" + Guid.NewGuid().ToString("N"));
        try
        {
            PadsParameters kit = new();
            PadSample sample = new("Take/1", AfPadsCoreTests.Sine(220.0, 0.5, 4_800), null, SampleRate);
            string first = PadsSampleStore.SaveToPad(kit, 5, sample, folder);
            string second = PadsSampleStore.Save(sample, folder, "Take_1");
            Assert.Equal("Take_1.wav", Path.GetFileName(first));
            Assert.Equal("Take_1 2.wav", Path.GetFileName(second));
            Assert.Equal(first, kit.Pads[5].Layers[0].FilePath);
            PadSample? loaded = PadSamples.LoadFile(first);
            Assert.Equal(4_800, loaded!.Length);
            Assert.Equal(0, AfPadsCoreTests.Create(kit).MissingFileCount);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Engine_KeepsInputAndMasterInTheRetroBuffer_AndRecordsATrack()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition padsTrack = new() { Name = "Pads", InstrumentKind = InstrumentKind.Pads, PresetIdentifier = PadsKits.DefaultIdentifier };
        padsTrack.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 1, LengthBeats = 0.5, NoteNumber = 36, Velocity = 1.0 }] });
        project.Tracks.Add(padsTrack);
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, 256);
        Assert.Null(engine.PadsCapture);
        PadsCapture capture = engine.EnablePadsCapture();
        Assert.Same(capture, engine.EnablePadsCapture());

        capture.Source = PadsRecordingSource.Track;
        capture.TrackIdentifier = padsTrack.Identifier;
        capture.Recorder.Arm(-50.0, maximumSeconds: 4.0);
        engine.LiveInput.Configure(2);
        float[] input = new float[512];
        float[] output = new float[512];
        engine.Play();
        for (int block = 0; block < 2 * SampleRate / 256; block++)
        {
            for (int frame = 0; frame < 256; frame++)
            {
                float value = (float)(0.3 * Math.Sin(2.0 * Math.PI * 440.0 * ((block * 256) + frame) / SampleRate));
                input[2 * frame] = value;
                input[(2 * frame) + 1] = value;
            }

            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        // Eingang: der Sinus; Summe: die Bassdrum nach einem Schlag (0,5 s).
        PadSample inputTake = capture.TakeRetro(PadsRecordingSource.Input, 1.0, "Input")!;
        Assert.InRange(inputTake.Left.Max(MathF.Abs), 0.25f, 0.31f);
        PadSample masterTake = capture.TakeRetro(PadsRecordingSource.Master, 2.0, "Master")!;
        Assert.InRange(masterTake.Length / (double)SampleRate, 0.3, 1.6);
        Assert.InRange(capture.Master.AvailableFrames, (2 * SampleRate) - 256, 2 * SampleRate);

        // Aufnahme der Spur: beginnt mit dem Schlag.
        Assert.Equal(PadsRecorderState.Recording, capture.Recorder.State);
        capture.Recorder.Stop();
        PadSample trackTake = capture.Recorder.TakeRecording("Track")!;
        Assert.InRange(trackTake.Length / (double)SampleRate, 1.3, 1.6);
        Assert.True(trackTake.Left.Max(MathF.Abs) > 0.01f);
    }

    private static double Correlation(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        double product = 0.0;
        double firstEnergy = 0.0;
        double secondEnergy = 0.0;
        for (int index = 0; index < first.Length; index++)
        {
            product += first[index] * (double)second[index];
            firstEnergy += first[index] * (double)first[index];
            secondEnergy += second[index] * (double)second[index];
        }

        return product / Math.Sqrt(firstEnergy * secondEnergy);
    }
}
