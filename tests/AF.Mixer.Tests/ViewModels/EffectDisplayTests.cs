using AF.Mixer.Dsp.Effects;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bilder der Effektkarten: jedes eingebaute Effekt hat eins, Griffe rechnen sauber zurück, ein Zug ist ein Schritt.</summary>
public sealed class EffectDisplayTests
{
    [Fact]
    public void Equalizer_IsRecognizedAndKeepsItsOwnCurve()
    {
        using MainViewModel main = CreateMainViewModel();
        EffectViewModel equalizer = AddEffect(main, EqualizerEffect.Kind);

        // Früher verglich das ViewModel mit „equalizer“ – die Kurve war nie zu sehen.
        Assert.True(equalizer.IsEqualizer);
        Assert.NotEmpty(equalizer.ResponseCurve);
        Assert.Equal(5, equalizer.EqBands.Count);
        Assert.False(equalizer.HasDisplay);
    }

    [Fact]
    public void EveryBuiltInEffectExceptEqualizer_HasAnImageWithinItsFrame()
    {
        using MainViewModel main = CreateMainViewModel();
        foreach (EffectKindInfo kindInfo in EffectCatalog.Kinds.Where(kind => kind.Identifier != EqualizerEffect.Kind))
        {
            EffectViewModel effect = AddEffect(main, kindInfo.Identifier);
            Assert.True(effect.HasDisplay, kindInfo.Identifier);
            DisplayScene scene = effect.DisplayScene;
            Assert.NotEmpty(scene.Shapes);
            Assert.False(string.IsNullOrWhiteSpace(scene.Description), kindInfo.Identifier);
            Assert.All(scene.Shapes.SelectMany(shape => shape.Points), point =>
            {
                Assert.True(double.IsFinite(point.X) && double.IsFinite(point.Y), kindInfo.Identifier);
                Assert.InRange(point.X, -0.01, 1.01);
                Assert.InRange(point.Y, -0.01, 1.01);
            });
            Assert.All(scene.Handles, handle =>
            {
                Assert.InRange(handle.X, 0.0, 1.0);
                Assert.InRange(handle.Y, 0.0, 1.0);
            });
            Assert.All(scene.Labels, label => Assert.True(label.Size >= 10.5, kindInfo.Identifier));
        }

        Assert.Equal(EffectCatalog.Kinds.Count - 1, EffectDisplays.Kinds.Count);
    }

    [Fact]
    public void EveryHandle_DraggedOntoItself_KeepsTheValues()
    {
        using MainViewModel main = CreateMainViewModel();
        foreach (EffectKindInfo kindInfo in EffectCatalog.Kinds.Where(kind => kind.Identifier != EqualizerEffect.Kind))
        {
            EffectViewModel effect = AddEffect(main, kindInfo.Identifier);
            Dictionary<string, double> before = effect.Parameters.ToDictionary(parameter => parameter.Info.Identifier, parameter => parameter.Value);
            foreach (DisplayHandle handle in effect.DisplayScene.Handles)
            {
                effect.BeginDisplayDrag();
                effect.DragDisplayHandle(handle.Identifier, handle.X, handle.Y);
                effect.EndDisplayDrag();
                foreach (EffectParameterViewModel parameter in effect.Parameters)
                {
                    double expected = before[parameter.Info.Identifier];
                    double tolerance = Math.Max(1e-3, Math.Abs(expected) * 0.01) + ((parameter.Info.Maximum - parameter.Info.Minimum) * 0.005);
                    Assert.True(Math.Abs(parameter.Value - expected) <= tolerance,
                        $"{kindInfo.Identifier}.{handle.Identifier} moved {parameter.Info.Identifier}: {expected} → {parameter.Value}");
                }
            }
        }
    }

    [Fact]
    public void DraggingTheFilterHandle_ChangesCutoffAndResonance_AsOneUndoStep()
    {
        using MainViewModel main = CreateMainViewModel();
        EffectViewModel filter = AddEffect(main, FilterEffect.Kind);
        double cutoffBefore = Value(filter, "cutoff");
        double resonanceBefore = Value(filter, "resonance");
        DisplayHandle handle = filter.DisplayScene.Handles.Single(candidate => candidate.Identifier == "cutoff");
        Assert.Equal(DisplayDragAxes.Both, handle.Axes);

        filter.BeginDisplayDrag();
        filter.DragDisplayHandle("cutoff", handle.X + 0.1, handle.Y - 0.05);
        filter.DragDisplayHandle("cutoff", handle.X + 0.2, handle.Y - 0.1);
        filter.EndDisplayDrag();
        Assert.True(Value(filter, "cutoff") > cutoffBefore * 2.0);
        Assert.True(Value(filter, "resonance") > resonanceBefore + 10.0);

        main.UndoCommand.Execute(null);
        Assert.InRange(Value(filter, "cutoff"), cutoffBefore * 0.999, cutoffBefore * 1.001);
        Assert.InRange(Value(filter, "resonance"), resonanceBefore - 0.01, resonanceBefore + 0.01);
    }

    [Fact]
    public void CompressorThresholdHandle_FollowsTheDragAndDoubleClickResets()
    {
        using MainViewModel main = CreateMainViewModel();
        EffectViewModel compressor = AddEffect(main, CompressorEffect.Kind);
        DisplayHandle handle = compressor.DisplayScene.Handles.Single(candidate => candidate.Identifier == "threshold");
        Assert.Equal(DisplayDragAxes.Horizontal, handle.Axes);

        // 144 px Kennlinie für 60 dB: 24 px nach links = 10 dB tiefer.
        compressor.BeginDisplayDrag();
        compressor.DragDisplayHandle("threshold", handle.X - (24.0 / DisplaySceneBuilder.Width), handle.Y);
        compressor.EndDisplayDrag();
        Assert.InRange(Value(compressor, "threshold"), -28.1, -27.9);
        DisplayHandle moved = compressor.DisplayScene.Handles.Single(candidate => candidate.Identifier == "threshold");
        Assert.InRange(moved.X, handle.X - (24.5 / DisplaySceneBuilder.Width), handle.X - (23.5 / DisplaySceneBuilder.Width));

        compressor.ResetDisplayHandle("threshold");
        Assert.Equal(-18.0, Value(compressor, "threshold"));
    }

    [Fact]
    public void DelayTimeHandle_SnapsToNoteValuesWhenSynced()
    {
        using MainViewModel main = CreateMainViewModel();
        EffectViewModel delay = AddEffect(main, DelayEffect.Kind);
        DisplayHandle time = delay.DisplayScene.Handles.Single(candidate => candidate.Identifier == "time");
        double beatsPerPixel = 4.0 / (DisplaySceneBuilder.Width - 8.0 - 16.0);

        // Standard 1/8. (0,75 Schläge) → auf 1 Schlag ziehen ergibt 1/4.
        delay.BeginDisplayDrag();
        delay.DragDisplayHandle("time", time.X + (0.25 / beatsPerPixel / DisplaySceneBuilder.Width), time.Y);
        delay.EndDisplayDrag();
        Assert.Equal(8.0, Value(delay, "sync"));
    }

    [Fact]
    public void LiveImages_ShowReductionAndLevelsOnlyAfterMeasuring()
    {
        using MainViewModel main = CreateMainViewModel();
        EffectViewModel compressor = AddEffect(main, CompressorEffect.Kind);
        Assert.DoesNotContain(compressor.DisplayScene.Shapes, shape => shape.Ink == DisplayInk.Reduction);

        for (int frame = 0; frame < 10; frame++)
        {
            compressor.LiveState.Push(-6.0, -10.0, 4.5);
        }

        compressor.InvalidateDisplay();
        DisplayScene scene = compressor.DisplayScene;
        Assert.Contains(scene.Shapes, shape => shape.Ink == DisplayInk.Reduction && shape.Kind == DisplayShapeKind.Area);
        Assert.Contains(scene.Shapes, shape => shape.Kind == DisplayShapeKind.Dot);
        Assert.Contains(scene.Labels, label => label.Ink == DisplayInk.ReductionText && label.Text.Contains('4', StringComparison.Ordinal));
    }

    [Fact]
    public void ReverbAxis_StaysPutWhileDraggingTheDecay()
    {
        using MainViewModel main = CreateMainViewModel();
        EffectViewModel reverb = AddEffect(main, ReverbEffect.Kind);
        DisplayHandle decay = reverb.DisplayScene.Handles.Single(candidate => candidate.Identifier == "decay");

        // Ohne feste Achse würde jeder Schritt die Achse vergrößern und der Wert davonlaufen.
        reverb.BeginDisplayDrag();
        for (int step = 0; step < 20; step++)
        {
            reverb.DragDisplayHandle("decay", Math.Min(0.97, decay.X + 0.1), decay.Y);
        }

        double afterDrag = Value(reverb, "decay");
        reverb.EndDisplayDrag();
        Assert.InRange(afterDrag, 2.4, 3.6);
    }

    [Fact]
    public void Meter_MeasuresOnlyWhileRead()
    {
        CompressorEffect compressor = new();
        compressor.Prepare(48_000.0, 256);
        compressor.SetParameter("threshold", -30.0);
        float[] left = new float[256];
        float[] right = new float[256];
        Array.Fill(left, 0.5f);
        Array.Fill(right, 0.5f);
        EffectTiming timing = new(48_000.0, 24_000.0, 0, true);

        compressor.Process(left, right, timing);
        Assert.False(compressor.Meter.IsActive);
        Assert.Equal(EffectMeter.SilenceDecibels, compressor.Meter.ReadInputPeakDecibels());

        // Der Abruf eben hat die Messung eingeschaltet; nach 50 ms hat der Kompressor eingesetzt.
        for (int block = 0; block < 10; block++)
        {
            Array.Fill(left, 0.5f);
            Array.Fill(right, 0.5f);
            compressor.Process(left, right, timing);
        }

        // Spitzen gelten seit dem letzten Abruf: den Einschwingvorgang verwerfen, dann einen Block messen.
        compressor.Meter.ReadInputPeakDecibels();
        compressor.Meter.ReadOutputPeakDecibels();
        Array.Fill(left, 0.5f);
        Array.Fill(right, 0.5f);
        compressor.Process(left, right, timing);
        double input = compressor.Meter.ReadInputPeakDecibels();
        Assert.InRange(input, -6.1, -5.9);
        double output = compressor.Meter.ReadOutputPeakDecibels();
        double reduction = compressor.Meter.ReadReductionDecibels();
        Assert.True(output < input - 0.01, $"in {input} out {output} gr {reduction}");
        Assert.True(reduction > 0.0, $"gr {reduction}");
        Assert.Equal(EffectMeter.SilenceDecibels, compressor.Meter.ReadInputPeakDecibels());
    }

    [Fact]
    public void Multiband_ReportsLevelAndReductionPerBand()
    {
        MultibandCompressorEffect multiband = new();
        multiband.Prepare(48_000.0, 256);
        multiband.SetParameter("lowThreshold", -40.0);
        float[] left = new float[256];
        float[] right = new float[256];
        long position = 0;
        for (int block = 0; block < 40; block++)
        {
            for (int frame = 0; frame < left.Length; frame++)
            {
                left[frame] = right[frame] = (float)(0.5 * Math.Sin(2.0 * Math.PI * 60.0 * (position + frame) / 48_000.0));
            }

            multiband.Process(left, right, new EffectTiming(48_000.0, 24_000.0, position, true));
            position += left.Length;
        }

        Assert.True(multiband.BandLevelDecibels(0) > multiband.BandLevelDecibels(2) + 20.0);
        Assert.True(multiband.BandGainReductionDecibels(0) > 3.0);
        Assert.InRange(multiband.BandGainReductionDecibels(2), 0.0, 0.5);
    }

    [Fact]
    public void FilterLfo_ReportsWhereItHoldsTheCutoff()
    {
        FilterEffect filter = new();
        filter.Prepare(48_000.0, 256);
        filter.SetParameter("cutoff", 4_000.0);
        filter.SetParameter("lfoDepth", 50.0);
        float[] left = new float[256];
        float[] right = new float[256];
        double lowest = double.MaxValue;
        double highest = 0.0;
        for (long block = 0; block < 200; block++)
        {
            filter.Process(left, right, new EffectTiming(48_000.0, 24_000.0, block * 256, true));
            lowest = Math.Min(lowest, filter.CurrentCutoffHertz);
            highest = Math.Max(highest, filter.CurrentCutoffHertz);
        }

        // 50 % Tiefe = 2 Oktaven unter der eingestellten Frequenz.
        Assert.InRange(highest, 3_800.0, 4_000.1);
        Assert.InRange(lowest, 999.0, 1_150.0);
    }

    private static EffectViewModel AddEffect(MainViewModel main, string kind)
    {
        TrackViewModel track = main.Tracks[0];
        main.Devices!.AddEffect(main.Devices.TargetFor(track)!, kind);
        return main.Devices.TargetFor(track)!.Effects[^1];
    }

    private static double Value(EffectViewModel effect, string identifier) => effect.Parameters.Single(parameter => parameter.Info.Identifier == identifier).Value;

    private static MainViewModel CreateMainViewModel() => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        new InMemorySettingsStore());
}
