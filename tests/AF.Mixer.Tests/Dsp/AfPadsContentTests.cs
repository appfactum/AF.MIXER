using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Werks-Inhalt von AF Pads (Etappe D6): 400 One-Shots, 48 Kits, 24 Loops, Pegel.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPadsContentTests
{
    private const int SampleRate = 48_000;

    [Fact]
    public void OneShots_AreFourHundredDistinctCleanSounds()
    {
        IReadOnlyList<PadsOneShot> shots = PadsContent.OneShots;
        Assert.Equal(400, shots.Count);
        Assert.Equal(400, shots.Select(shot => shot.Layer.FactoryKey).Distinct().Count());
        Assert.Equal(400, shots.Select(shot => shot.Name).Distinct().Count());
        Dictionary<PadsSoundCategory, int> counts = shots.GroupBy(shot => shot.Category).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(84, counts[PadsSoundCategory.Kick]);
        Assert.Equal(56, counts[PadsSoundCategory.Snare]);
        Assert.Equal(32, counts[PadsSoundCategory.Clap]);
        Assert.Equal(64, counts[PadsSoundCategory.HiHat]);
        Assert.Equal(28, counts[PadsSoundCategory.Cymbal]);
        Assert.Equal(32, counts[PadsSoundCategory.Tom]);
        Assert.Equal(64, counts[PadsSoundCategory.Percussion]);
        Assert.Equal(40, counts[PadsSoundCategory.Effect]);

        Stopwatch watch = Stopwatch.StartNew();
        List<string> problems = [];
        double totalSeconds = 0.0;
        foreach (PadsOneShot shot in shots)
        {
            PadSample? sample = PadsContent.Render(shot.Layer.FactoryKey);
            if (sample is null)
            {
                problems.Add(shot.Name + ": missing");
                continue;
            }

            totalSeconds += sample.Length / (double)sample.SampleRate;
            float peak = sample.Left.Max(Math.Abs);
            double seconds = sample.Length / (double)sample.SampleRate;
            double mean = sample.Left.Average(value => (double)value);
            if (sample.Left.Any(value => !float.IsFinite(value)) || Math.Abs(peak - 0.8f) > 0.01f || seconds is < 0.01 or > 3.6 || Math.Abs(mean) > 0.02)
            {
                problems.Add($"{shot.Name}: peak {peak:0.000}, {seconds:0.00} s, mean {mean:0.000}");
            }

            // Endet leise (kein Knacken).
            if (Math.Abs(sample.Left[^1]) > 0.01f)
            {
                problems.Add($"{shot.Name}: ends at {sample.Left[^1]:0.000}");
            }
        }

        Console.WriteLine($"AF Pads one-shots: {shots.Count} rendered in {watch.Elapsed.TotalSeconds:0.0} s, {totalSeconds:0} s audio");
        Assert.True(problems.Count == 0, string.Join("; ", problems.Take(20)));

        // Gleiche Eingabe, gleicher Klang; der Schlüssel wird im Zwischenspeicher geteilt.
        Assert.Equal(PadsContent.Render("snare-acoustic-04")!.Left, PadsContent.Render("snare-acoustic-04")!.Left);
        Assert.Null(PadsContent.Render("kick-sub-99"));
        Assert.Null(PadsContent.Render("unknown"));
        Assert.Equal("808 Dirty F#", PadsContent.NameOf("808-19"));
    }

    [Fact]
    public void OneShots_SoundLikeTheirCategory()
    {
        // Mittelwerte der Merkmale je Art: Kicks tief, Hi-Hats hell und rauschig, Becken lang.
        Dictionary<PadsSoundCategory, PadsSoundFeatures[]> features = PadsContent.OneShots
            .GroupBy(shot => shot.Category)
            .ToDictionary(group => group.Key, group => group.Select(shot => PadsSoundMap.Analyze(PadSamples.Load(shot.Layer)!)).ToArray());
        double Mean(PadsSoundCategory category, Func<PadsSoundFeatures, double> value) => features[category].Average(value);

        Assert.True(Mean(PadsSoundCategory.Kick, feature => feature.LowEnergy) > 0.6);
        Assert.True(Mean(PadsSoundCategory.HiHat, feature => feature.Brightness) > Mean(PadsSoundCategory.Snare, feature => feature.Brightness));
        Assert.True(Mean(PadsSoundCategory.Snare, feature => feature.Brightness) > Mean(PadsSoundCategory.Kick, feature => feature.Brightness) + 2.0);
        Assert.True(Mean(PadsSoundCategory.HiHat, feature => feature.Noisiness) > Mean(PadsSoundCategory.Tom, feature => feature.Noisiness));
        Assert.True(Mean(PadsSoundCategory.Cymbal, feature => feature.Length) > Mean(PadsSoundCategory.HiHat, feature => feature.Length) + 1.0);

        // 808: zwölf Töne im Halbtonabstand.
        double previous = 0.0;
        for (int number = 1; number <= 12; number++)
        {
            PadSample bass = PadsContent.Render(PadsContent.Key("808", number))!;
            double? note = PadsSlicing.DetectPitch(bass);
            Assert.True(note.HasValue, $"808 {number}: no pitch");
            Assert.InRange(note!.Value, 23 + number - 0.3, 23 + number + 0.3);
            Assert.True(note > previous);
            previous = note.Value;
        }
    }

    [Fact]
    public void Kits_FortyEightInEightCategories_AllPadsLoad()
    {
        IReadOnlyList<InstrumentPreset<PadsParameters>> kits = PadsKits.All;
        Assert.Equal(48, kits.Count);
        Assert.Equal(48, kits.Select(kit => kit.Identifier).Distinct().Count());
        Dictionary<string, int> categories = kits.GroupBy(kit => PadsKits.CategoryOf(kit.Identifier)!).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(PadsKits.Categories.Order(), categories.Keys.Order());
        Assert.Equal(8, categories["Hip-Hop"]);
        Assert.Equal(6, categories["Trap"]);
        Assert.Equal(6, categories["House"]);
        Assert.Equal(6, categories["Techno"]);
        Assert.Equal(6, categories["Electro & Breaks"]);
        Assert.Equal(6, categories["Pop"]);
        Assert.Equal(6, categories["Acoustic"]);
        Assert.Equal(4, categories["FX"]);

        foreach (InstrumentPreset<PadsParameters> preset in kits)
        {
            PadsParameters kit = preset.CreateParameters();
            Assert.Equal(PadsKits.CategoryOf(preset.Identifier), kit.Category);
            PadsParameters decoded = PadsSerializer.TryDecode(PadsSerializer.Encode(kit))!;
            Assert.Equal(PadsSerializer.Encode(kit), PadsSerializer.Encode(decoded));

            PadsPrepared prepared = PadSamples.Prepare(kit);
            Assert.Equal(0, prepared.MissingFileCount);
            int filled = kit.Pads.Count(pad => pad.HasSound);
            Assert.True(filled >= (preset.Identifier.StartsWith("pads.analog", StringComparison.Ordinal) ? 20 : 64), $"{preset.Identifier}: {filled} pads");
            for (int pad = 0; pad < PadsParameters.PadCount; pad++)
            {
                Assert.True(kit.Pads[pad].Layers.Count == 0 || prepared.Layers[pad].Length == kit.Pads[pad].Layers.Count, $"{preset.Identifier} pad {pad}");
            }

            if (PadsKits.CategoryOf(preset.Identifier) != "FX" && !preset.Identifier.StartsWith("pads.analog", StringComparison.Ordinal))
            {
                // Bank A nach General MIDI: Kick, Snare, Hi-Hats in einer Choke-Gruppe.
                Assert.Equal(PadsSoundCategory.Kick, CategoryOf(kit.Pads[0]));
                Assert.Equal(PadsSoundCategory.Snare, CategoryOf(kit.Pads[2]));
                Assert.Equal(PadsSoundCategory.HiHat, CategoryOf(kit.Pads[6]));
                Assert.Equal(PadsSoundCategory.Cymbal, CategoryOf(kit.Pads[13]));
                Assert.Equal(1, kit.Pads[6].ChokeGroup);
                Assert.Equal(1, kit.Pads[10].ChokeGroup);
                Assert.Equal(3, kit.Pads[6].Layers.Count);
            }
        }

        // Trap: 808 auf allen zwölf Tönen, eigener Bus.
        PadsParameters trap = PadsKits.FindByIdentifier("pads.trap-atlanta")!.CreateParameters();
        for (int note = 84; note < 96; note++)
        {
            PadSettings bass = trap.Pads[note - PadsParameters.FirstNote];
            Assert.True(bass.Name.StartsWith("808", StringComparison.Ordinal), bass.Name);
            Assert.Equal(2, bass.ChokeGroup);
            Assert.Equal(1, bass.OutputBus);
        }
    }

    [Fact]
    public void Loops_TwentyFourFrom80To174Bpm_WithFindableHits()
    {
        IReadOnlyList<PadsLoop> loops = PadsContent.Loops;
        Assert.Equal(24, loops.Count);
        Assert.Equal(80.0, loops.Min(loop => loop.BeatsPerMinute));
        Assert.Equal(174.0, loops.Max(loop => loop.BeatsPerMinute));
        Assert.Equal(24, loops.Select(loop => loop.Name).Distinct().Count());
        Assert.All(loops, loop => Assert.NotNull(PadsKits.FindByIdentifier(loop.KitIdentifier)));

        int tolerance = (int)(0.005 * SampleRate);
        int totalTruth = 0;
        int totalMatched = 0;
        int totalFalse = 0;
        int totalFound = 0;
        List<string> weak = [];
        foreach (PadsLoop loop in loops)
        {
            PadSample sample = PadSamples.Load(PadsContent.Layer(loop.Key))!;
            Assert.True(sample.IsStereo);
            Assert.Equal(loop.LengthSamples(SampleRate), sample.Length);
            Assert.InRange(Math.Max(sample.Left.Max(Math.Abs), sample.Right!.Max(Math.Abs)), 0.79f, 0.81f);

            IReadOnlyList<int> truth = loop.Onsets(SampleRate);
            IReadOnlyList<int> found = PadsSlicer.DetectTransients(PadsSlicer.MonoSum(sample.Left, sample.Right), SampleRate);
            int matched = truth.Count(onset => found.Any(position => Math.Abs(position - onset) <= tolerance));
            int falseHits = found.Count(position => !truth.Any(onset => Math.Abs(position - onset) <= tolerance));
            totalTruth += truth.Count;
            totalMatched += matched;
            totalFalse += falseHits;
            totalFound += found.Count;
            Console.WriteLine($"AF Pads loop {loop.Name}: {matched}/{truth.Count} found, {falseHits} false");
            if (matched < truth.Count * 0.85)
            {
                weak.Add($"{loop.Name} {matched}/{truth.Count}");
            }
        }

        double recall = totalMatched / (double)totalTruth;
        double falseShare = totalFalse / (double)Math.Max(1, totalFound);
        Console.WriteLine($"AF Pads loops: recall {recall:P1}, false {falseShare:P1}");
        Assert.True(recall >= 0.95, $"recall {recall:P1}");
        Assert.True(falseShare <= 0.05, $"false {falseShare:P1}");
        Assert.True(weak.Count == 0, string.Join(", ", weak));
    }

    [Fact]
    public void DemoPatterns_FitEveryKit_AndStayBelowMinusOneDbfs()
    {
        List<string> problems = [];
        double worstLoad = 0.0;
        string worstKit = string.Empty;
        foreach (InstrumentPreset<PadsParameters> preset in PadsKits.All)
        {
            PadsLoop demo = PadsContent.DemoPatternFor(preset.Identifier);
            PadsParameters kit = preset.CreateParameters();
            Assert.All(demo.Hits, hit => Assert.True(kit.Pads[hit.NoteNumber - PadsParameters.FirstNote].HasSound || preset.Identifier.StartsWith("pads.analog", StringComparison.Ordinal),
                $"{preset.Identifier}: note {hit.NoteNumber} empty"));

            // Wie im Programm: mit Abgleich auf die Ziel-Lautheit.
            float trim = InstrumentLevelCalibration.LinearTrim(new TrackDefinition { InstrumentKind = InstrumentKind.Pads, PresetIdentifier = preset.Identifier });
            Render(kit, demo); // Klänge laden und Effekte einschwingen
            Stopwatch watch = Stopwatch.StartNew();
            (float[] left, float[] right) = Render(kit, demo);
            double load = watch.Elapsed.TotalSeconds / (left.Length / (double)SampleRate);
            if (load > worstLoad)
            {
                worstLoad = load;
                worstKit = preset.Identifier;
            }

            float peak = Math.Max(left.Max(Math.Abs), right.Max(Math.Abs)) * trim;
            if (peak >= 0.891f)
            {
                problems.Add($"{preset.Identifier}: {20.0 * Math.Log10(peak):0.0} dBFS");
            }
        }

        Console.WriteLine($"AF Pads demo patterns: highest load {worstLoad:P1} of a core ({worstKit})");
        Assert.True(problems.Count == 0, string.Join(", ", problems));
        Assert.True(worstLoad < 0.10 * CpuBudgetGroup.Factor, $"{worstKit}: {worstLoad:P1}");
    }

    private static PadsSoundCategory? CategoryOf(PadSettings pad)
        => PadsContent.OneShots.FirstOrDefault(shot => shot.Layer.FactoryKey == pad.Layers[0].FactoryKey)?.Category;

    private static (float[] Left, float[] Right) Render(PadsParameters kit, PadsLoop loop)
    {
        PadsInstrument pads = new(kit);
        pads.Prepare(SampleRate, 256);
        pads.SetTempo(loop.BeatsPerMinute);
        int length = loop.LengthSamples(SampleRate) + SampleRate;
        float[] left = new float[length];
        float[] right = new float[length];
        double samplesPerStep = loop.SamplesPerStep(SampleRate);
        int position = 0;
        foreach (IGrouping<int, PadsLoopHit> group in loop.Hits.GroupBy(hit => (int)Math.Round(hit.Step * samplesPerStep)).OrderBy(group => group.Key))
        {
            while (position < group.Key)
            {
                int count = Math.Min(256, group.Key - position);
                pads.Render(left.AsSpan(position, count), right.AsSpan(position, count));
                position += count;
            }

            foreach (PadsLoopHit hit in group)
            {
                pads.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, hit.NoteNumber, (float)hit.Velocity));
            }
        }

        while (position < length)
        {
            int count = Math.Min(256, length - position);
            pads.Render(left.AsSpan(position, count), right.AsSpan(position, count));
            position += count;
        }

        return (left, right);
    }
}
