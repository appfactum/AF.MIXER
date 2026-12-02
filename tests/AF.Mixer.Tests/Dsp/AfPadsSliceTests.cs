using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Pads;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Zerlegen in AF Pads (Etappe D2): Transienten, Raster, Stücke auf Pads, Muster, Stimmen, Dehnen.</summary>
public sealed class AfPadsSliceTests
{
    private const double SampleRate = 48_000.0;

    /// <summary>Ein Schlag eines Test-Loops: Sechzehntel, Note, Anschlag.</summary>
    internal readonly record struct LoopHit(int Step, int Note, float Velocity);

    /// <summary>Zwei Takte mit Kick, Snare, Geister-Snares, Hi-Hats (auch offen und leise), Rim, Clap und einem Tom-Fill.</summary>
    internal static IReadOnlyList<LoopHit> TwoBarGroove()
    {
        List<LoopHit> hits = [];
        for (int bar = 0; bar < 2; bar++)
        {
            int o = bar * 16;
            hits.AddRange([new(o, 36, 1.0f), new(o + 8, 36, 0.95f), new(o + 10, 36, 0.8f), new(o + 4, 38, 0.95f)]);
            for (int step = 0; step < (bar == 0 ? 16 : 12); step += 2)
            {
                if (!(bar == 0 && step == 14))
                {
                    hits.Add(new(o + step, 42, step % 4 == 0 ? 0.8f : 0.45f));
                }
            }
        }

        // Takt 1: Snare mit Clap, offene Hi-Hat, Geister-Snares, leise Sechzehntel-Hats; Takt 2: Rim und Tom-Fill.
        hits.AddRange([new(12, 38, 1.0f), new(12, 39, 0.9f), new(14, 46, 0.7f), new(7, 38, 0.45f), new(3, 42, 0.4f), new(11, 42, 0.4f)]);
        hits.AddRange([new(23, 38, 0.45f), new(19, 37, 0.6f), new(27, 37, 0.5f)]);
        hits.AddRange([new(28, 48, 0.95f), new(29, 50, 0.9f), new(30, 45, 0.95f), new(31, 41, 1.0f)]);
        return hits;
    }

    /// <summary>Rechnet einen Loop mit einem Werks-Kit; liefert das Signal und die Schlag-Stellen (Samples).</summary>
    internal static (float[] Left, float[] Right, int[] Onsets) RenderLoop(string kitIdentifier, double beatsPerMinute, IReadOnlyList<LoopHit> hits, int steps = 32)
    {
        PadsInstrument pads = new(PadsKits.FindByIdentifier(kitIdentifier)!.CreateParameters());
        pads.Prepare(SampleRate, 256);
        double samplesPerStep = SampleRate * 60.0 / beatsPerMinute / 4.0;
        int length = (int)Math.Round(steps * samplesPerStep);
        float[] left = new float[length];
        float[] right = new float[length];
        int[] onsets = [.. hits.Select(hit => (int)Math.Round(hit.Step * samplesPerStep)).Distinct().Order()];
        int position = 0;
        void RenderUntil(int until)
        {
            while (position < until)
            {
                int block = Math.Min(256, until - position);
                pads.Render(left.AsSpan(position, block), right.AsSpan(position, block));
                position += block;
            }
        }

        foreach (IGrouping<int, LoopHit> group in hits.GroupBy(hit => (int)Math.Round(hit.Step * samplesPerStep)).OrderBy(group => group.Key))
        {
            RenderUntil(group.Key);
            foreach (LoopHit hit in group)
            {
                AfPadsCoreTests.Hit(pads, hit.Note, hit.Velocity);
            }
        }

        RenderUntil(length);
        return (left, right, onsets);
    }

    [Theory]
    [InlineData("pads.analog-classic", 92.0)]
    [InlineData("pads.analog-punch", 124.0)]
    [InlineData("pads.analog-deep", 140.0)]
    [InlineData("pads.analog-classic", 174.0)]
    public void Transients_FindAtLeast95PercentWithin5Milliseconds(string kit, double beatsPerMinute)
    {
        (float[] left, float[] right, int[] truth) = RenderLoop(kit, beatsPerMinute, TwoBarGroove());
        IReadOnlyList<int> found = PadsSlicer.DetectTransients(PadsSlicer.MonoSum(left, right), SampleRate);
        int tolerance = (int)(0.005 * SampleRate);
        int matched = truth.Count(onset => found.Any(position => Math.Abs(position - onset) <= tolerance));
        int falseHits = found.Count(position => !truth.Any(onset => Math.Abs(position - onset) <= tolerance));
        double recall = matched / (double)truth.Length;
        double falseShare = falseHits / (double)Math.Max(1, found.Count);
        Console.WriteLine($"AF Pads transients {kit} @ {beatsPerMinute} BPM: {matched}/{truth.Length} found, {falseHits} false");
        Assert.True(recall >= 0.95, $"recall {recall:P1}");
        Assert.True(falseShare <= 0.05, $"false hits {falseShare:P1}");

        double error = truth.Where(onset => found.Any(position => Math.Abs(position - onset) <= tolerance))
            .Average(onset => found.Min(position => Math.Abs(position - onset))) / SampleRate * 1_000.0;
        Assert.True(error < 2.0, $"mean error {error:F2} ms");
    }

    [Fact]
    public void Sensitivity_ControlsQuietHits()
    {
        (float[] left, float[] right, _) = RenderLoop("pads.analog-classic", 120.0, TwoBarGroove());
        float[] mono = PadsSlicer.MonoSum(left, right);
        Assert.True(PadsSlicer.DetectTransients(mono, SampleRate, 0.0).Count < PadsSlicer.DetectTransients(mono, SampleRate, 1.0).Count);
    }

    [Fact]
    public void GridEqualAndManual_GiveTheExpectedSlices()
    {
        int length = (int)(2.0 * SampleRate);
        float[] mono = AfPadsCoreTests.Sine(110.0, 0.5, length);

        // 120 BPM, 2 Sekunden = 4 Viertel = 8 Achtel.
        Assert.Equal(8, PadsSlicer.Slice(mono, SampleRate, PadsSliceMode.Grid, beatsPerMinute: 120.0, gridDivision: 8).Count);
        Assert.Equal(16, PadsSlicer.Slice(mono, SampleRate, PadsSliceMode.Grid, beatsPerMinute: 120.0, gridDivision: 16).Count);
        IReadOnlyList<int> equal = PadsSlicer.Slice(mono, SampleRate, PadsSliceMode.Equal, equalParts: 5);
        Assert.Equal([0, 19_200, 38_400, 57_600, 76_800], equal);
        Assert.Equal(64, PadsSlicer.Slice(mono, SampleRate, PadsSliceMode.Equal, equalParts: 200).Count);
        Assert.Equal([0, 1_000, 30_000], PadsSlicer.Slice(mono, SampleRate, PadsSliceMode.Manual, manualPositions: [30_000, 1_000, 1_010, -5, 999_999]));
    }

    [Theory]
    [InlineData(2, 92.0)]
    [InlineData(1, 174.0)]
    [InlineData(4, 140.0)]
    [InlineData(1, 85.0)]
    public void Tempo_IsEstimatedFromTheLoopLength(int bars, double beatsPerMinute)
    {
        int length = (int)Math.Round(bars * 4 * 60.0 / beatsPerMinute * SampleRate);
        Assert.Equal(beatsPerMinute, PadsSlicer.EstimateTempo(length, SampleRate), 1);
    }

    [Fact]
    public void SlicesOnPads_AndThePattern_ReplayTheLoop()
    {
        (float[] left, float[] right, _) = RenderLoop("pads.analog-punch", 120.0, TwoBarGroove());
        PadLayerSettings source = AfPadsCoreTests.Virtual("groove-120", left, right);
        PadSample sample = PadSamples.Load(source)!;
        IReadOnlyList<int> starts = PadsSlicer.Slice(PadsSlicer.MonoSum(left, right), SampleRate, PadsSliceMode.Transients);

        PadsParameters kit = new();
        kit.Pads[0].Layers = [PadsKits.Synth(AF.Mixer.Dsp.Instruments.Drums.DrumSoundKind.Kick, AF.Mixer.Dsp.Instruments.Drums.DrumCircuitStyle.Punchy)];
        PadsSliceResult result = PadsSlicing.ToPads(kit, source, sample, starts, 120.0, firstPad: 0, baseName: "Groove");

        // Pad 0 war belegt: die Stücke beginnen bei Pad 1; alle in einer freien Choke-Gruppe.
        Assert.Equal(starts.Count, result.Pads.Count);
        Assert.Equal(1, result.Pads[0]);
        Assert.Equal("Groove 01", kit.Pads[1].Name);
        Assert.Equal(PadsParameters.ChokeGroupCount, result.ChokeGroup);
        Assert.Equal(8.0, result.LengthBeats, 3);
        Assert.Equal(result.Pads.Count, result.Pattern.Count);
        Assert.All(result.Pattern.Zip(result.Pattern.Skip(1)), pair => Assert.Equal(pair.First.StartBeat + pair.First.LengthBeats, pair.Second.StartBeat, 6));

        // Das Muster spielt den Loop nach: gleiche Stellen, gleicher Klang, gleicher Pegel (die Stücke gleichen die
        // Ausgangsreserve aus).
        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        float[] replayLeft = new float[left.Length];
        float[] replayRight = new float[left.Length];
        double samplesPerBeat = SampleRate / 2.0;
        int position = 0;
        foreach (PadsPatternNote note in result.Pattern.Append(new PadsPatternNote(result.LengthBeats, 0, -1, 0)))
        {
            int until = Math.Min(left.Length, (int)Math.Round(note.StartBeat * samplesPerBeat));
            while (position < until)
            {
                int block = Math.Min(256, until - position);
                pads.Render(replayLeft.AsSpan(position, block), replayRight.AsSpan(position, block));
                position += block;
            }

            if (note.NoteNumber >= 0)
            {
                AfPadsCoreTests.Hit(pads, note.NoteNumber, (float)note.Velocity);
            }
        }

        double correlation = Correlation(left, replayLeft);
        double gain = Rms(replayLeft) / Rms(left);
        Console.WriteLine($"AF Pads slice replay: correlation {correlation:F4}, gain {gain:F3}");
        Assert.True(correlation > 0.99, $"correlation {correlation:F4}");
        Assert.Equal(1.0, gain, 2);
    }

    [Fact]
    public void SliceStarts_AreSnappedToZeroCrossings()
    {
        (float[] left, float[] right, _) = RenderLoop("pads.analog-classic", 100.0, TwoBarGroove());
        PadLayerSettings source = AfPadsCoreTests.Virtual("groove-100", left, right);
        PadSample sample = PadSamples.Load(source)!;
        PadsParameters kit = new();
        PadsSliceResult result = PadsSlicing.ToPads(kit, source, sample, PadsSlicer.Slice(PadsSlicer.MonoSum(left, right), SampleRate, PadsSliceMode.Grid, beatsPerMinute: 100.0, gridDivision: 16), 100.0);
        Assert.Equal(32, result.Pads.Count);
        foreach (int padIndex in result.Pads.Skip(1))
        {
            int start = (int)Math.Round(kit.Pads[padIndex].Layers[0].StartFraction * sample.Length);
            bool atCrossing = left[start] == 0f || (left[start - 1] <= 0f) != (left[start] <= 0f);
            Assert.True(atCrossing || PadSamples.NearestZeroCrossing(left, start, PadSamples.SnapWindow(48_000)) < 0, $"pad {padIndex} at {start}");
        }
    }

    [Fact]
    public void SuggestedRegions_PreferLoudCleanHits()
    {
        int length = (int)(6.0 * SampleRate);
        float[] signal = new float[length];
        Random random = new(5);
        void Add(double seconds, double amplitude, double noise)
        {
            int start = (int)(seconds * SampleRate);
            for (int index = 0; index < (int)(0.4 * SampleRate) && start + index < length; index++)
            {
                double envelope = Math.Exp(-index / (0.08 * SampleRate));
                signal[start + index] += (float)(amplitude * envelope * Math.Sin(2.0 * Math.PI * 180.0 * index / SampleRate));
            }

            for (int index = (int)((seconds - 0.3) * SampleRate); index < start + (int)(0.4 * SampleRate) && index < length; index++)
            {
                signal[Math.Max(0, index)] += (float)(noise * ((random.NextDouble() * 2.0) - 1.0));
            }
        }

        Add(0.5, 0.9, 0.0);
        Add(1.5, 0.15, 0.0);
        Add(2.5, 0.8, 0.0);
        Add(3.5, 0.5, 0.25);
        Add(4.5, 0.85, 0.0);
        IReadOnlyList<PadsRegion> regions = PadsSlicer.SuggestRegions(signal, SampleRate, count: 3);
        Assert.Equal(3, regions.Count);
        Assert.Equal((double[])[0.5, 2.5, 4.5], regions.Select(region => Math.Round(region.Start / SampleRate, 2)).Order().ToArray());
        Assert.All(regions, region => Assert.InRange((region.End - region.Start) / SampleRate, 0.15, 0.9));
    }

    /// <summary>808-artiger Ton: Tonhöhe fällt in den ersten 50 ms auf den Grundton, langes Ausklingen, etwas Oberton.</summary>
    internal static float[] EightOhEight(double frequency, double seconds = 1.5)
    {
        float[] samples = new float[(int)(seconds * SampleRate)];
        double phase = 0.0;
        for (int index = 0; index < samples.Length; index++)
        {
            double time = index / SampleRate;
            double current = frequency * (1.0 + (2.0 * Math.Exp(-time / 0.012)));
            phase += 2.0 * Math.PI * current / SampleRate;
            samples[index] = (float)(0.8 * Math.Exp(-time / 0.7) * (Math.Sin(phase) + (0.12 * Math.Sin(2.0 * phase))));
        }

        return samples;
    }

    [Theory]
    [InlineData(28.0)]
    [InlineData(31.17)]
    [InlineData(33.77)]
    [InlineData(36.0)]
    [InlineData(43.4)]
    public void PitchOf808s_IsDetectedWithin10Cents(double note)
    {
        double frequency = 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0);
        PadSample sample = new("808", EightOhEight(frequency), null, (int)SampleRate);
        double detected = PadsSlicing.DetectPitch(sample)!.Value;
        Assert.True(Math.Abs(detected - note) * 100.0 <= 10.0, $"{detected:F3} vs {note:F3}");
    }

    [Fact]
    public void TuneToKey_MovesThePadOntoTheNearestScaleTone()
    {
        // G1 + 17 Cent in c-Moll: G liegt in der Tonart, also −17 Cent.
        double frequency = 440.0 * Math.Pow(2.0, (31.17 - 69.0) / 12.0);
        PadsParameters kit = AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("808-g", EightOhEight(frequency)));
        double? detected = PadsSlicing.TuneToKey(kit, 0, keyRootPitchClass: 0, isMinor: true);
        Assert.True(detected.HasValue);
        Assert.Equal(0.0, kit.Pads[0].TuneSemitones);
        Assert.InRange(kit.Pads[0].FineCents, -27.0, -7.0);

        // F# + 40 Cent in C-Dur: F# fehlt, nächster Ton ist G.
        Assert.Equal(43, PadsSlicing.NearestScaleNote(42.4, 0, isMinor: false));
        Assert.Equal(41, PadsSlicing.NearestScaleNote(41.4, 0, isMinor: false));
        Assert.Equal(39, PadsSlicing.NearestScaleNote(39.2, 0, isMinor: true));

        // Rauschen hat keine Tonhöhe: nichts wird verstellt.
        Random random = new(3);
        float[] noise = [.. Enumerable.Range(0, 48_000).Select(_ => (float)((random.NextDouble() * 2.0) - 1.0) * 0.5f)];
        PadsParameters noisy = AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("noise-tune", noise));
        Assert.Null(PadsSlicing.TuneToKey(noisy, 0, 0, false));
        Assert.Equal(0.0, noisy.Pads[0].FineCents);
    }

    [Fact]
    public void Stretch_ChangesTheLengthButNotThePitch()
    {
        float[] tone = AfPadsCoreTests.Sine(220.0, 0.5, 48_000);
        PadLayerSettings layer = AfPadsCoreTests.Virtual("stretch-tone", tone);
        layer.StretchFactor = 1.5;
        PadSample stretched = PadSamples.Load(layer)!;
        Assert.InRange(stretched.Length, 71_990, 72_010);
        PadSample longer = new("stretched", stretched.Left[4_800..^4_800], null, 48_000);
        double note = PadsSlicing.DetectPitch(longer)!.Value;
        Assert.Equal(57.0, note, 1);

        // Loop ans Projekttempo: 90 BPM → 120 BPM = 0,75 der Länge.
        PadSettings pad = new() { Layers = [AfPadsCoreTests.Virtual("tempo-loop", tone)], PlayMode = PadPlayMode.Loop };
        Assert.Equal(0.75, PadsSlicing.MatchTempo(pad, 120.0, 90.0), 6);
        Assert.Equal(0.75, pad.Layers[0].StretchFactor, 6);

        // Ohne bekanntes Tempo: aus der Länge geschätzt (2 s = 1 Takt bei 120 BPM).
        PadSettings estimated = new() { Layers = [AfPadsCoreTests.Virtual("tempo-loop-2s", AfPadsCoreTests.Sine(220.0, 0.5, 96_000))] };
        Assert.Equal(1.0, PadsSlicing.MatchTempo(estimated, 120.0), 6);
        Assert.Equal(1.2, PadsSlicing.MatchTempo(estimated, 100.0), 6);
    }

    [Fact]
    public void Pattern_BecomesADrumEditorClip()
    {
        PadsSliceResult result = new([0, 1], [new PadsPatternNote(0.0, 0.5, 36, 1.0), new PadsPatternNote(0.5, 3.48, 37, 1.0)], 3.98, 120.0, 8);
        AF.Mixer.Model.MidiClipDefinition clip = AF.Mixer.ViewModels.Instruments.PadsPatternClip.Create(result, "Break", startBeat: 8.0);
        Assert.Equal("Break", clip.Name);
        Assert.Equal(8.0, clip.StartBeat);
        Assert.Equal(4.0, clip.LengthBeats);
        Assert.Equal([36, 37], clip.Notes.Select(note => note.NoteNumber));
        Assert.Equal(0.5, clip.Notes[1].StartBeat);
    }

    private static double Rms(float[] signal) => Math.Sqrt(signal.Average(sample => (double)sample * sample));

    private static double Correlation(float[] first, float[] second)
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
