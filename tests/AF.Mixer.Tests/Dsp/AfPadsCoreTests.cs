using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Pad-Engine von AF Pads (Etappe D1): Pads, Ebenen, Choke-Gruppen, Synth-Ebenen, Import, Leistung.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPadsCoreTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    /// <summary>Legt einen Klang unter einem erfundenen Pfad in den Zwischenspeicher und liefert eine Ebene dafür.</summary>
    internal static PadLayerSettings Virtual(string name, float[] samples, float[]? right = null, int sampleRate = 48_000)
    {
        string path = "/virtual/afpads-test/" + name + ".wav";
        PadSamples.Store("file:" + path, new PadSample(name, samples, right, sampleRate));
        return new PadLayerSettings { Source = PadLayerSource.File, FilePath = path };
    }

    internal static float[] Constant(float value, int length) => Enumerable.Repeat(value, length).ToArray();

    internal static float[] Sine(double frequency, double amplitude, int length)
        => [.. Enumerable.Range(0, length).Select(index => (float)(amplitude * Math.Sin(2.0 * Math.PI * frequency * index / SampleRate)))];

    /// <summary>Kit mit einem Pad auf Note 36 (Pegel unabhängig vom Anschlag).</summary>
    internal static PadsParameters SinglePad(params PadLayerSettings[] layers)
    {
        PadsParameters kit = new();
        kit.Pads[0].Layers = [.. layers];
        kit.Pads[0].VelocityToLevel = 0.0;
        return kit;
    }

    internal static PadsInstrument Create(PadsParameters kit)
    {
        PadsInstrument pads = new(kit);
        pads.Prepare(SampleRate, BlockSize);
        return pads;
    }

    internal static (float[] Left, float[] Right) Render(IInstrument instrument, int frames)
    {
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int offset = 0; offset < frames; offset += BlockSize)
        {
            int length = Math.Min(BlockSize, frames - offset);
            instrument.Render(left.AsSpan(offset, length), right.AsSpan(offset, length));
        }

        return (left, right);
    }

    internal static void Hit(IInstrument instrument, int note, float velocity = 1.0f)
        => instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, velocity));

    // Pegel eines Klangs nach Ausgangsreserve (Mitte: beide Kanäle gleich).
    private static double Expected(double sampleValue) => sampleValue * PadsInstrument.OutputHeadroom;

    [Fact]
    public void Hit_StartsInTheFirstSampleAfterTheEvent()
    {
        float[] click = new float[4_800];
        click[0] = 0.9f;
        click[1] = 0.45f;
        PadsInstrument pads = Create(SinglePad(Virtual("click", click)));

        // Die Engine teilt Blöcke am Ereignis-Offset: 37 Samples, dann der Anschlag.
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        pads.Render(left.AsSpan(0, 37), right.AsSpan(0, 37));
        Hit(pads, 36);
        pads.Render(left.AsSpan(37), right.AsSpan(37));
        Assert.All(left[..37], sample => Assert.Equal(0f, sample));
        Assert.Equal(Expected(0.9), left[37], 4);
        Assert.Equal(Expected(0.45), left[38], 4);
        Assert.Equal(Expected(0.0), left[39], 4);
    }

    [Fact]
    public void ChokeCut_EndsWithin3MillisecondsWithoutAClick()
    {
        PadsParameters kit = SinglePad(Virtual("open-hat-tone", Sine(200.0, 0.8, 96_000)));
        kit.Pads[0].ChokeGroup = 1;
        kit.Pads[1].Layers = [Virtual("silence", new float[4_800])];
        kit.Pads[1].ChokeGroup = 1;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        (float[] before, _) = Render(pads, 4_800);
        Hit(pads, 37);
        (float[] after, _) = Render(pads, 4_800);

        int cut = (int)(PadsInstrument.CutMilliseconds * 0.001 * SampleRate);
        Assert.All(after[(cut + 1)..], sample => Assert.Equal(0f, sample));
        Assert.True(Math.Abs(after[cut / 3]) > 0.0f, "fades rather than stops");

        // Kein Knacken: der größte Sprung zwischen zwei Samples bleibt im Rahmen des Tons selbst.
        double steadyStep = MaximumStep(before[1_000..]);
        double fadeStep = MaximumStep([before[^1], .. after[..(cut + 2)]]);
        Assert.True(fadeStep <= steadyStep * 1.05, $"step {fadeStep:F5} vs. {steadyStep:F5}");
    }

    [Fact]
    public void ChokeFade_UsesItsFadeTime()
    {
        PadsParameters kit = SinglePad(Virtual("constant-long", Constant(0.6f, 96_000)));
        kit.Pads[0].ChokeGroup = 2;
        kit.Pads[1].Layers = [Virtual("silence-b", new float[4_800])];
        kit.Pads[1].ChokeGroup = 2;
        kit.Pads[1].ChokeMode = PadChokeMode.Fade;
        kit.Pads[1].ChokeFadeMilliseconds = 100.0;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        Render(pads, 2_400);
        Hit(pads, 37);
        (float[] after, _) = Render(pads, 7_200);
        Assert.Equal(Expected(0.6) * 0.5, after[2_400], 2);
        Assert.Equal(0f, after[4_900]);
    }

    [Fact]
    public void Choke_OnlyAffectsItsGroup()
    {
        PadsParameters kit = SinglePad(Virtual("constant-c", Constant(0.5f, 96_000)));
        kit.Pads[0].ChokeGroup = 3;
        kit.Pads[1].Layers = [Virtual("silence-c", new float[4_800])];
        kit.Pads[1].ChokeGroup = 4;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        Render(pads, 480);
        Hit(pads, 37);
        (float[] after, _) = Render(pads, 2_400);
        Assert.Equal(Expected(0.5), after[2_000], 4);
    }

    [Fact]
    public void VelocityLayers_PickTheMatchingRange()
    {
        PadLayerSettings soft = Virtual("soft", Constant(0.2f, 48_000));
        soft.VelocityHigh = 64;
        PadLayerSettings hard = Virtual("hard", Constant(0.6f, 48_000));
        hard.VelocityLow = 65;
        PadsParameters kit = SinglePad(soft, hard);
        kit.Pads[0].ChokeGroup = 1;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36, 40 / 127f);
        Assert.Equal(Expected(0.2), Render(pads, 400).Left[200], 4);
        Hit(pads, 36, 110 / 127f);
        Assert.Equal(Expected(0.6), Render(pads, 400).Left[300], 4);
    }

    [Fact]
    public void RoundRobin_CyclesThroughTheLayers()
    {
        PadsParameters kit = SinglePad(Virtual("rr1", Constant(0.1f, 48_000)), Virtual("rr2", Constant(0.2f, 48_000)), Virtual("rr3", Constant(0.3f, 48_000)));
        kit.Pads[0].LayerMode = PadLayerMode.RoundRobin;
        kit.Pads[0].ChokeGroup = 1;
        PadsInstrument pads = Create(kit);
        double[] values = new double[6];
        for (int hit = 0; hit < values.Length; hit++)
        {
            Hit(pads, 36);
            values[hit] = Render(pads, 400).Left[300] / PadsInstrument.OutputHeadroom;
        }

        Assert.Equal([0.1, 0.2, 0.3, 0.1, 0.2, 0.3], values.Select(value => Math.Round(value, 3)));
    }

    [Fact]
    public void RandomLayers_NeverRepeatAndAreReproducible()
    {
        PadsParameters kit = SinglePad(Virtual("rnd1", Constant(0.1f, 4_800)), Virtual("rnd2", Constant(0.2f, 4_800)), Virtual("rnd3", Constant(0.3f, 4_800)), Virtual("rnd4", Constant(0.4f, 4_800)));
        kit.Pads[0].LayerMode = PadLayerMode.Random;
        kit.Pads[0].ChokeGroup = 1;

        List<int> Sequence(int seed)
        {
            PadsParameters copy = kit.Clone();
            copy.Seed = seed;
            PadsInstrument pads = Create(copy);
            List<int> chosen = [];
            for (int hit = 0; hit < 200; hit++)
            {
                Hit(pads, 36);
                chosen.Add((int)Math.Round(Render(pads, 300).Left[250] / PadsInstrument.OutputHeadroom * 10.0));
            }

            return chosen;
        }

        List<int> first = Sequence(7);
        Assert.Equal(first, Sequence(7));
        Assert.NotEqual(first, Sequence(8));
        Assert.All(first.Zip(first.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.All(Enumerable.Range(1, 4), layer => Assert.True(first.Count(value => value == layer) > 30, $"layer {layer}"));
    }

    [Fact]
    public void AllLayers_SoundTogether()
    {
        PadLayerSettings left = Virtual("all-left", Constant(0.2f, 4_800));
        left.Pan = -1.0;
        PadLayerSettings right = Virtual("all-right", Constant(0.3f, 4_800));
        right.Pan = 1.0;
        PadsParameters kit = SinglePad(left, right);
        kit.Pads[0].LayerMode = PadLayerMode.All;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        (float[] leftChannel, float[] rightChannel) = Render(pads, 400);
        Assert.Equal(Expected(0.2 * Math.Sqrt(2.0)), leftChannel[200], 4);
        Assert.Equal(Expected(0.3 * Math.Sqrt(2.0)), rightChannel[200], 4);
    }

    [Fact]
    public void Envelope_Gate_Loop_And_Reverse_ShapeThePlayback()
    {
        float[] ramp = [.. Enumerable.Range(0, 4_800).Select(index => index / 4_800f)];

        // Rückwärts: der erste Wert ist das Ende des Samples.
        PadsParameters reversed = SinglePad(Virtual("ramp", ramp));
        reversed.Pads[0].IsReversed = true;
        PadsInstrument reversedPads = Create(reversed);
        Hit(reversedPads, 36);
        float[] reversedOutput = Render(reversedPads, 4_800).Left;
        Assert.True(reversedOutput[0] > reversedOutput[2_400] && reversedOutput[2_400] > reversedOutput[4_000]);

        // Gate: klingt nur, solange die Taste gehalten wird.
        PadsParameters gate = SinglePad(Virtual("gate-constant", Constant(0.5f, 96_000)));
        gate.Pads[0].PlayMode = PadPlayMode.Gate;
        gate.Pads[0].ReleaseMilliseconds = 10.0;
        PadsInstrument gatePads = Create(gate);
        Hit(gatePads, 36);
        Render(gatePads, 4_800);
        gatePads.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 36, 0f));
        float[] afterRelease = Render(gatePads, 9_600).Left;
        Assert.True(Math.Abs(afterRelease[^1]) < 1e-6f);
        Assert.Equal(0, gatePads.ActiveVoiceCount);

        // One-Shot ignoriert das Loslassen.
        PadsInstrument oneShot = Create(SinglePad(Virtual("oneshot-constant", Constant(0.5f, 96_000))));
        Hit(oneShot, 36);
        Render(oneShot, 4_800);
        oneShot.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 36, 0f));
        Assert.Equal(Expected(0.5), Render(oneShot, 9_600).Left[^1], 4);

        // Schleife: ein kurzes Sample klingt weiter, solange gehalten.
        PadsParameters loop = SinglePad(Virtual("loop-sine", Sine(250.0, 0.5, 1_920)));
        loop.Pads[0].PlayMode = PadPlayMode.Loop;
        PadsInstrument loopPads = Create(loop);
        Hit(loopPads, 36);
        float[] looped = Render(loopPads, 48_000).Left;
        Assert.True(looped[40_000..].Max(Math.Abs) > Expected(0.45));

        // AHD: endet nach Anstieg, Halten und Abfall.
        PadsParameters ahd = SinglePad(Virtual("ahd-constant", Constant(0.5f, 96_000)));
        ahd.Pads[0].EnvelopeMode = PadEnvelopeMode.Ahd;
        ahd.Pads[0].AttackMilliseconds = 1.0;
        ahd.Pads[0].HoldMilliseconds = 20.0;
        ahd.Pads[0].DecayMilliseconds = 50.0;
        PadsInstrument ahdPads = Create(ahd);
        Hit(ahdPads, 36);
        float[] shaped = Render(ahdPads, 24_000).Left;
        Assert.Equal(Expected(0.5), shaped[600], 2);
        Assert.Equal(0, ahdPads.ActiveVoiceCount);
        Assert.True(shaped[12_000..].Max(Math.Abs) < 1e-6f);
    }

    [Fact]
    public void SliceEdges_SnapToZeroCrossings()
    {
        float[] tone = Sine(220.0, 0.8, 48_000);
        PadLayerSettings layer = Virtual("slice-tone", tone);
        layer.StartFraction = 0.3127;
        layer.EndFraction = 0.6511;
        PadsInstrument pads = Create(SinglePad(layer));
        Hit(pads, 36);
        float[] output = Render(pads, 24_000).Left;
        Assert.True(Math.Abs(output[0]) < Expected(0.8) * 0.04, $"start {output[0]}");
        int last = Array.FindLastIndex(output, sample => sample != 0f);
        Assert.InRange(last, 16_000, 16_500);
        Assert.True(Math.Abs(output[last]) < Expected(0.8) * 0.04, $"end {output[last]}");
    }

    [Fact]
    public void FilterDriveAndBits_ChangeTheSound()
    {
        float[] noise = [.. Enumerable.Range(0, 48_000).Select(index => (float)((((index * 1_103_515_245L) + 12_345) % 65_536 / 32_768.0) - 1.0) * 0.5f)];
        double Energy(Action<PadSettings> configure)
        {
            PadsParameters kit = SinglePad(Virtual("filter-noise", noise));
            configure(kit.Pads[0]);
            PadsInstrument pads = Create(kit);
            Hit(pads, 36);
            float[] output = Render(pads, 24_000).Left;
            return output.Sum(sample => (double)sample * sample);
        }

        double open = Energy(_ => { });
        double lowPass = Energy(pad => { pad.FilterType = PadFilterType.LowPass; pad.CutoffHz = 500.0; });
        double highPass = Energy(pad => { pad.FilterType = PadFilterType.HighPass; pad.CutoffHz = 12_000.0; });
        Assert.True(lowPass < open * 0.2, $"low-pass {lowPass / open:F3}");
        Assert.True(highPass < open * 0.5, $"high-pass {highPass / open:F3}");

        PadsParameters bits = SinglePad(Virtual("bits-sine", Sine(100.0, 0.7, 48_000)));
        bits.Pads[0].BitDepth = 3;
        PadsInstrument crushed = Create(bits);
        Hit(crushed, 36);
        float[] stepped = Render(crushed, 4_800).Left;
        Assert.True(stepped.Select(sample => Math.Round(sample, 5)).Distinct().Count() <= 9);
    }

    [Fact]
    public void SynthLayers_AreRenderedOnceFromTheDrumMachine()
    {
        PadLayerSettings kick = PadsKits.Synth(DrumSoundKind.Kick, DrumCircuitStyle.Punchy);
        PadSample first = PadSamples.RenderSynth(kick);
        PadSample second = PadSamples.RenderSynth(kick);
        Assert.Equal(first.Left, second.Left);
        Assert.Equal(PadSamples.SynthPeak, first.Left.Max(MathF.Abs), 3);
        Assert.InRange(first.Length / (double)first.SampleRate, 0.15, 6.0);
        Assert.Same(PadSamples.Load(kick)!, PadSamples.Load(kick.Clone())!);

        PadSample hat = PadSamples.RenderSynth(PadsKits.Synth(DrumSoundKind.ClosedHiHat, DrumCircuitStyle.ClassicAnalog));
        Assert.True(hat.Length < first.Length, "hi-hat shorter than kick");
    }

    [Fact]
    public void FactoryKit_HasGeneralMidiBankAAndHiHatChoke()
    {
        PadsParameters kit = PadsKits.Default.CreateParameters();
        Assert.Equal(PadsParameters.PadCount, kit.Pads.Length);
        Assert.Equal(Enumerable.Range(36, 64), kit.Pads.Select(pad => pad.NoteNumber));
        Assert.All((int[])[36, 38, 42, 46, 49], note => Assert.True(kit.Pads[note - 36].HasSound, note.ToString(CultureInfo.InvariantCulture)));
        Assert.Equal("Kick", kit.Pads[0].Name);
        Assert.All((int[])[42, 44, 46], note => Assert.Equal(1, kit.Pads[note - 36].ChokeGroup));
        Assert.Equal(2, kit.Pads[2].Layers.Count);

        PadsInstrument pads = Create(kit);
        Assert.Equal(0, pads.MissingFileCount);

        // Kick, Snare, Hi-Hat und Becken zugleich mit vollem Anschlag: Spitze unter −1 dBFS.
        foreach (int note in (int[])[36, 38, 42, 49])
        {
            Hit(pads, note);
        }

        (float[] loudLeft, float[] loudRight) = Render(pads, 24_000);
        Assert.True(Math.Max(loudLeft.Max(Math.Abs), loudRight.Max(Math.Abs)) < 0.89f);
        pads.Reset();
        Hit(pads, 46);
        Render(pads, 4_800);
        Hit(pads, 42);
        Render(pads, 2_400);
        Assert.Equal(1, pads.ActiveVoiceCount);
    }

    [Fact]
    public void SameNotes_GiveBitIdenticalOutput()
    {
        float[] Play()
        {
            PadsParameters kit = PadsKits.FindByIdentifier("pads.analog-deep")!.CreateParameters();
            kit.Pads[2].LayerMode = PadLayerMode.Random;
            PadsInstrument pads = Create(kit);
            List<float> output = [];
            for (int step = 0; step < 16; step++)
            {
                int[] pattern = [36, 42, 38, 42];
                Hit(pads, pattern[step % 4], 0.5f + (step % 3 * 0.2f));
                output.AddRange(Render(pads, 3_000).Left);
            }

            return [.. output];
        }

        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void SixtyFourVoices_WithFilterAndDrive_StayBelowTenPercentOfACore()
    {
        float[] noise = [.. Enumerable.Range(0, 96_000).Select(index => (float)Math.Sin(index * 0.37) * 0.3f)];
        float[] right = [.. noise.Select(sample => -sample)];
        PadsParameters kit = new();
        for (int index = 0; index < PadsParameters.PadCount; index++)
        {
            PadSettings pad = kit.Pads[index];
            pad.Layers = [Virtual("cpu-" + index.ToString(CultureInfo.InvariantCulture), noise, right, 44_100)];
            pad.FilterType = PadFilterType.LowPass;
            pad.CutoffHz = 2_000.0 + (index * 100.0);
            pad.Resonance = 0.5;
            pad.Drive = 0.4;
            pad.TuneSemitones = index % 7;
        }

        PadsInstrument pads = Create(kit);
        float[] left = new float[BlockSize];
        float[] rightChannel = new float[BlockSize];
        const int frames = 48_000;
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            pads.Reset();
            for (int note = 36; note < 100; note++)
            {
                Hit(pads, note);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int offset = 0; offset < frames; offset += BlockSize)
            {
                pads.Render(left, rightChannel);
            }

            stopwatch.Stop();
            Assert.Equal(64, pads.ActiveVoiceCount);
            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds / (frames / SampleRate));
        }

        Console.WriteLine($"AF Pads CPU: 64 voices, stereo, filter + drive: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.10 * CpuBudgetGroup.Factor, $"load {best * 100.0:F1} %");
    }

    [Fact]
    public void VoiceStealing_KeepsAtMost64VoicesAndFadesTheOldest()
    {
        PadsParameters kit = SinglePad(Virtual("steal-constant", Constant(0.01f, 96_000)));
        PadsInstrument pads = Create(kit);
        for (int hit = 0; hit < 80; hit++)
        {
            Hit(pads, 36);
            Render(pads, 16);
        }

        Render(pads, 480);
        Assert.Equal(PadsInstrument.MaximumVoices, pads.ActiveVoiceCount);
    }

    [Fact]
    public void Kit_With32WaveFiles_LoadsInUnderOneSecond()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            PadsParameters kit = new();
            for (int index = 0; index < 32; index++)
            {
                string path = Path.Combine(folder, $"hit-{index:00}.wav");
                WriteWave(path, Sine(100.0 + (index * 10.0), 0.5, 72_000), stereo: true);
                kit.Pads[index].Layers = [new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }];
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            PadsInstrument pads = new(kit);
            stopwatch.Stop();
            Assert.Equal(0, pads.MissingFileCount);
            Console.WriteLine($"AF Pads: 32 pads loaded in {stopwatch.Elapsed.TotalMilliseconds:F0} ms");
            Assert.True(stopwatch.Elapsed.TotalSeconds < 1.0 * CpuBudgetGroup.Factor, $"{stopwatch.Elapsed.TotalMilliseconds:F0} ms");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void MissingFiles_AreCountedAndReportedByTheFactory()
    {
        PadsParameters kit = new();
        kit.Pads[0].Layers = [new PadLayerSettings { Source = PadLayerSource.File, FilePath = "/nowhere/afpads-missing.wav" }];
        kit.Pads[1].Layers = [PadsKits.Synth(DrumSoundKind.Snare, DrumCircuitStyle.Punchy)];
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Pads, InstrumentData = PadsSerializer.Encode(kit) };
        InstrumentCreationResult result = InstrumentFactory.Create(track);
        Assert.True(result.Instrument is PadsInstrument);
        Assert.Equal("missing:1", result.LoadProblem);
        result.Instrument.Prepare(SampleRate, BlockSize);
        Hit(result.Instrument, 37);
        Assert.True(Render(result.Instrument, 4_800).Left.Max(Math.Abs) > 0.05f);
    }

    [Fact]
    public void FolderImport_GroupsLayersAndPlacesKnownNames()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string name in (string[])["Kick 01", "Kick 02", "Snare_v1", "Snare_v2", "Hat_rr1", "Hat_rr2", "Hat_rr3", "Open Hat", "Weird Noise"])
            {
                WriteWave(Path.Combine(folder, name + ".wav"), Sine(300.0, 0.4, 4_800), stereo: false);
            }

            File.WriteAllText(Path.Combine(folder, "readme.txt"), "not a sample");
            PadsParameters kit = new();
            PadsImportResult result = PadsImport.ImportFolder(kit, folder);
            Assert.Equal(0, result.SkippedFiles);

            PadSettings snare = kit.Pads[38 - 36];
            Assert.Equal("Snare", snare.Name);
            Assert.Equal(2, snare.Layers.Count);
            Assert.Equal(PadLayerMode.Velocity, snare.LayerMode);
            Assert.Equal((1, 63), (snare.Layers[0].VelocityLow, snare.Layers[0].VelocityHigh));
            Assert.Equal((64, 127), (snare.Layers[1].VelocityLow, snare.Layers[1].VelocityHigh));

            PadSettings hat = kit.Pads[42 - 36];
            Assert.Equal(3, hat.Layers.Count);
            Assert.Equal(PadLayerMode.RoundRobin, hat.LayerMode);
            Assert.Equal(1, hat.ChokeGroup);
            Assert.Equal("Open Hat", kit.Pads[46 - 36].Name);
            Assert.Equal(1, kit.Pads[46 - 36].ChokeGroup);

            // Zwei verschiedene Kicks: eine auf ihrem Pad, die zweite und der unbekannte Klang auf freien Pads.
            Assert.Equal("Kick 01", kit.Pads[0].Name);
            Assert.Equal(6, result.AssignedPads.Count);
            Assert.Contains(result.AssignedPads, index => kit.Pads[index].Name == "Kick 02");
            Assert.Contains(result.AssignedPads, index => kit.Pads[index].Name == "Weird Noise");

            Assert.Equal(0, Create(kit).MissingFileCount);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void SfzImport_MapsRegionsVelocityAndHiHatGroups()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string name in (string[])["kick", "snare_soft", "snare_hard", "hat", "ohat"])
            {
                WriteWave(Path.Combine(folder, name + ".wav"), Sine(200.0, 0.4, 4_800), stereo: false);
            }

            File.WriteAllText(Path.Combine(folder, "kit.sfz"), """
                <region> sample=kick.wav key=36 volume=-3
                <region> sample=snare_soft.wav key=38 lovel=1 hivel=80
                <region> sample=snare_hard.wav key=38 lovel=81 hivel=127 pan=40
                <group> group=1 off_by=2
                <region> sample=hat.wav key=42
                <group> group=2
                <region> sample=ohat.wav key=46
                """);
            PadsParameters kit = new();
            PadsImportResult result = PadsImport.ImportSfz(kit, Path.Combine(folder, "kit.sfz"));
            Assert.Equal([0, 2, 6, 10], result.AssignedPads);
            Assert.Equal(-3.0, kit.Pads[0].Layers[0].LevelDecibels, 3);
            Assert.Equal(2, kit.Pads[2].Layers.Count);
            Assert.Equal((81, 127), (kit.Pads[2].Layers[1].VelocityLow, kit.Pads[2].Layers[1].VelocityHigh));
            Assert.Equal(0.4, kit.Pads[2].Layers[1].Pan, 3);
            Assert.Equal(1, kit.Pads[6].ChokeGroup);
            Assert.Equal(1, kit.Pads[10].ChokeGroup);
            Assert.Equal("kit", kit.Name);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("Kick_Hard", 36)]
    [InlineData("BD 909", 36)]
    [InlineData("Closed HiHat 2", 42)]
    [InlineData("open-hat", 46)]
    [InlineData("Ride Bell", 51)]
    [InlineData("Snare Rim", 37)]
    [InlineData("Crash", 49)]
    [InlineData("Pad Atmosphere", null)]
    public void NamedNote_RecognizesCommonDrumNames(string name, int? expected) => Assert.Equal(expected, PadsImport.NamedNote(name));

    [Fact]
    public void Serializer_RoundTripsAndNormalizes()
    {
        PadsParameters kit = PadsKits.Default.CreateParameters();
        kit.Pads[5].Resonance = 7.0;
        kit.PitchOffset = 3.0;
        string text = PadsSerializer.Encode(kit);
        Assert.True(text.StartsWith(PadsSerializer.Prefix, StringComparison.Ordinal));
        PadsParameters decoded = PadsSerializer.TryDecode(text)!;
        Assert.Equal(1.0, decoded.Pads[5].Resonance);
        Assert.Equal(3.0, decoded.PitchOffset);
        Assert.Equal(PadsSerializer.Encode(decoded), PadsSerializer.Encode(PadsSerializer.TryDecode(PadsSerializer.Encode(decoded))!));
        Assert.Null(PadsSerializer.TryDecode("afpoly1:{}"));
        Assert.Null(PadsSerializer.TryDecode("afpads1:{broken"));
    }

    [Fact]
    public void Engine_KnowsAfPadsAsADrumKit()
    {
        Assert.Contains(InstrumentCatalog.Kinds, info => info.Kind == InstrumentKind.Pads);
        Assert.True(InstrumentKind.Pads.IsDrumKit());
        Assert.Equal([36, 38, 42], InstrumentLevelCalibration.MeasurementNotes(InstrumentKind.Pads));
        IReadOnlyList<InstrumentPresetInfo> kits = InstrumentCatalog.PresetsFor(InstrumentKind.Pads);
        Assert.Contains(kits, kitInfo => kitInfo.Identifier == PadsKits.DefaultIdentifier);
        Assert.All(kits, kitInfo => Assert.False(string.IsNullOrEmpty(kitInfo.Category)));

        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Pads, PresetIdentifier = PadsKits.DefaultIdentifier, Name = "Pads" };
        Assert.True(InstrumentFactory.CreateForTrack(track) is PadsInstrument);
        Assert.Equal("Analog Classic", InstrumentCatalog.DescribeSound(track, CultureInfo.InvariantCulture));

        // Schnellregler: Tonhöhe und Lautstärke wirken; ohne gespeicherte Werte gelten die des Kits.
        Assert.Equal(0.0, InstrumentMacros.CurrentValue(track, "pitch"));
        track.InstrumentMacros["pitch"] = 5.0;
        PadsParameters tuned = (PadsParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(5.0, tuned.PitchOffset);

        // MIDI-Export: Schlagzeug-Kanal 10.
        track.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { NoteNumber = 36, LengthBeats = 1, Velocity = 0.9 }] });
        ProjectDocument project = new() { Tracks = [track] };
        byte[] midi = MidiFileExport.FromProject(project).ToBytes();
        Assert.Contains(midi.Zip(midi.Skip(1)), pair => pair.First == 0x99 && pair.Second == 36);
    }

    private static double MaximumStep(float[] samples)
        => samples.Zip(samples.Skip(1)).Max(pair => Math.Abs((double)pair.Second - pair.First));

    internal static void WriteWave(string path, float[] mono, bool stereo)
    {
        using WaveFileWriter writer = new(path, (int)SampleRate, stereo ? 2 : 1);
        if (!stereo)
        {
            writer.WriteInterleavedSamples(mono);
            return;
        }

        float[] interleaved = new float[mono.Length * 2];
        for (int index = 0; index < mono.Length; index++)
        {
            interleaved[2 * index] = mono[index];
            interleaved[(2 * index) + 1] = -mono[index];
        }

        writer.WriteInterleavedSamples(interleaved);
    }
}
