using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Neuer FM-Kern (8 Operatoren, Matrix, Wellenformen, Modi): Gleichklang mit dem DX7-Kern und neue Funktionen.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class FmEngineTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    [Fact]
    public void Dx7Presets_SoundExactlyLikeTheOldCore()
    {
        foreach (InstrumentPreset<Dx7VoiceData> preset in FmPresets.All)
        {
            AssertSameAsLegacy(preset.CreateParameters(), preset.Identifier);
        }
    }

    [Fact]
    public void AllDx7Algorithms_WithFeedbackPitchEnvelopeAndLfo_SoundLikeTheOldCore()
    {
        for (int algorithmNumber = 1; algorithmNumber <= 32; algorithmNumber++)
        {
            Dx7VoiceData baseVoice = new Dx7VoiceBuilder("ALG TEST")
                .Algorithm(algorithmNumber, 7)
                .Lfo(60, 20, 30, 40, algorithmNumber % 6, 5)
                .Operator(1, op => op.Ratio(1).Rates(90, 40, 30, 50).Levels(99, 80, 70, 0).OutputLevel(95).VelocitySensitivity(3).AmplitudeModulationSensitivity(2))
                .Operator(2, op => op.Ratio(2).Rates(95, 50, 30, 50).Levels(99, 70, 50, 0).OutputLevel(80).LevelScaling(39, 20, 40, 1, 2))
                .Operator(3, op => op.Ratio(3, 50).Detune(3).Rates(99, 60, 30, 50).Levels(99, 60, 40, 0).OutputLevel(85).RateScaling(5))
                .Operator(4, op => op.Ratio(1).Detune(-5).Rates(80, 40, 30, 50).Levels(99, 90, 80, 0).OutputLevel(78))
                .Operator(5, op => op.Fixed(2, 40).Rates(99, 70, 30, 50).Levels(99, 50, 30, 0).OutputLevel(70))
                .Operator(6, op => op.Ratio(7).Rates(99, 45, 30, 50).Levels(99, 60, 40, 0).OutputLevel(82).VelocitySensitivity(7))
                .Build();
            byte[] parameters = baseVoice.ToParameterBytes();
            int[] pitchRates = [70, 60, 50, 60];
            int[] pitchLevels = [60, 45, 50, 52];
            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                parameters[Dx7Layout.PitchRateIndex + stageIndex] = (byte)pitchRates[stageIndex];
                parameters[Dx7Layout.PitchLevelIndex + stageIndex] = (byte)pitchLevels[stageIndex];
            }

            AssertSameAsLegacy(new Dx7VoiceData(parameters), "algorithm " + algorithmNumber.ToString(CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public void FromDx7_KeepsEveryValueAndRecognizesTheAlgorithm()
    {
        Dx7VoiceData voice = FmPresets.TineElectricPiano.CreateParameters();
        FmPatch patch = FmPatch.FromDx7(voice);

        Assert.Equal("dx7.5", patch.AlgorithmIdentifier);
        Assert.Equal("dx7.5", FmAlgorithms.Matching(patch)?.Identifier);
        Assert.False(patch.Operator(7).IsEnabled);
        Assert.Equal(3, patch.CarrierCount);
        Assert.Equal(1.0, patch.ModulationDepth(2, 1));
        Assert.Equal(0.0, patch.ModulationDepth(1, 2));
        Assert.Equal(14.0, patch.Operator(4).Ratio);
        Assert.False(patch.NeedsOversampling);
    }

    [Fact]
    public void Algorithms_OfferTheDx7SetAndTwelveForEightOperators()
    {
        Assert.Equal(44, FmAlgorithms.All.Count);
        Assert.Equal(12, FmAlgorithms.EightOperator.Count);
        foreach (FmAlgorithm algorithm in FmAlgorithms.EightOperator)
        {
            Assert.NotEmpty(algorithm.Carriers);
            Assert.DoesNotContain(algorithm.Connections, connection => connection.Modulator == connection.Target);
            FmPatch patch = new();
            algorithm.ApplyTo(patch);
            Assert.True(algorithm.Matches(patch));
            Assert.True(patch.Operators.All(op => op.IsEnabled));

            // Jeder Operator wirkt: hörbar oder Modulator eines anderen.
            for (int operatorNumber = 1; operatorNumber <= 8; operatorNumber++)
            {
                bool isUsed = patch.Operator(operatorNumber).IsCarrier || Enumerable.Range(1, 8).Any(target => patch.ModulationDepth(operatorNumber, target) > 0.0);
                Assert.True(isUsed, algorithm.Identifier + " op " + operatorNumber.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    [Fact]
    public void Patch_SurvivesJsonAndCleansInvalidValues()
    {
        FmPatch patch = FmPresets.SpectralPad.CreateParameters();
        patch.SetModulationDepth(3, 7, 0.4);
        string encoded = FmPatchSerializer.Encode(patch);
        Assert.True(encoded.StartsWith(FmPatchSerializer.Prefix, StringComparison.Ordinal));
        Assert.Contains("SpectralResonant", encoded, StringComparison.Ordinal);

        FmPatch decoded = FmPatchSerializer.TryDecode(encoded)!;
        Assert.Equal(patch.Name, decoded.Name);
        Assert.Equal(0.4, decoded.ModulationDepth(3, 7));
        Assert.Equal(FmWaveform.SpectralResonant, decoded.Operator(7).Waveform);
        Assert.Equal(patch.Operator(1).Pan, decoded.Operator(1).Pan);

        string broken = encoded.Replace("\"OutputLevel\":86", "\"OutputLevel\":500", StringComparison.Ordinal);
        Assert.Equal(99, FmPatchSerializer.TryDecode(broken)!.Operator(1).OutputLevel);
        Assert.Null(FmPatchSerializer.TryDecode("fm8:{kaputt"));
        Assert.Null(FmPatchSerializer.TryDecode("AAAA"));
    }

    [Fact]
    public void WaveTables_HaveTheExpectedHarmonics()
    {
        double[] saw = HarmonicMagnitudes(FmWaveTables.GetOrCreate(FmWaveform.SpectralAll, 7, 0)![0], 8);
        Assert.InRange(saw[2] / saw[1], 0.45, 0.55);
        Assert.InRange(saw[3] / saw[1], 0.30, 0.37);

        double[] odd = HarmonicMagnitudes(FmWaveTables.GetOrCreate(FmWaveform.SpectralOdd, 7, 0)![0], 8);
        Assert.True(odd[2] < odd[1] * 0.001);
        Assert.InRange(odd[3] / odd[1], 0.30, 0.37);

        double[] narrow = HarmonicMagnitudes(FmWaveTables.GetOrCreate(FmWaveform.SpectralAll, 0, 0)![0], 8);
        Assert.True(narrow[3] < narrow[1] * 0.05);

        double[] resonant = HarmonicMagnitudes(FmWaveTables.GetOrCreate(FmWaveform.SpectralResonant, 1, 4)![0], 12);
        Assert.Equal(6, Array.IndexOf(resonant, resonant.Max()));

        double[] limited = HarmonicMagnitudes(FmWaveTables.GetOrCreate(FmWaveform.Saw, 0, 0)![2], 10);
        Assert.True(limited[5] < limited[1] * 0.001);

        float[] eightBit = FmWaveTables.GetOrCreate(FmWaveform.Sine8Bit, 0, 0)![0];
        Assert.True(eightBit.Distinct().Count() <= 255);
        Assert.Equal(2, FmWaveTables.BandFor(0.05));
        Assert.Equal(0, FmWaveTables.BandFor(0.001));
    }

    [Fact]
    public void RingModeWithoutInput_SoundsLikePlainFm()
    {
        float[] plain = Render(SingleCarrier(FmOperatorMode.FrequencyModulation, FmWaveform.Sine), 60, 0.2);
        float[] ring = Render(SingleCarrier(FmOperatorMode.RingModulation, FmWaveform.Sine), 60, 0.2);
        Assert.True(Peak(plain) > 0.01);

        // Ring rechnet überabgetastet: gleiche Lautstärke, nur nicht Sample für Sample gleich.
        Assert.InRange(Rms(ring) / Rms(plain), 0.97, 1.03);
    }

    [Fact]
    public void RingMode_MultipliesWithTheModulator()
    {
        FmPatch patch = SingleCarrier(FmOperatorMode.RingModulation, FmWaveform.Sine);
        patch.SetModulationDepth(2, 1, 1.0);
        patch.Operator(2).IsEnabled = true;
        patch.Operator(2).OutputLevel = 0;
        float[] silentModulator = Render(patch, 60, 0.2);
        Assert.True(Peak(silentModulator) < 0.001);

        patch.Operator(2).OutputLevel = 99;
        patch.Operator(2).Coarse = 3;
        float[] ringing = Render(patch, 60, 0.2);
        Assert.True(Peak(ringing) > 0.02);
    }

    [Fact]
    public void WaveFolder_AddsHarmonicsButStaysBounded()
    {
        FmPatch patch = SingleCarrier(FmOperatorMode.WaveFolder, FmWaveform.Sine);
        patch.Operator(1).ModeAmount = 0.0;
        float[] gentle = Render(patch, 48, 0.3);
        patch.Operator(1).ModeAmount = 1.0;
        float[] folded = Render(patch, 48, 0.3);

        Assert.True(Brightness(folded) > Brightness(gentle) * 2.0);
        Assert.True(Peak(folded) <= Peak(gentle) * 1.2);
    }

    [Fact]
    public void FilterMode_SmoothsItsInput()
    {
        FmPatch patch = SingleCarrier(FmOperatorMode.Filter, FmWaveform.Sine);
        patch.Operator(1).Coarse = 2;
        patch.Operator(2).IsEnabled = true;
        patch.Operator(2).Waveform = FmWaveform.Noise;
        patch.Operator(2).OutputLevel = 99;
        patch.SetModulationDepth(2, 1, 1.0);
        float[] filtered = Render(patch, 48, 0.3);

        FmPatch rawNoise = SingleCarrier(FmOperatorMode.FrequencyModulation, FmWaveform.Noise);
        float[] noise = Render(rawNoise, 48, 0.3);

        Assert.True(Peak(filtered) > 0.0001);
        Assert.True(Brightness(filtered) < Brightness(noise) * 0.2);
    }

    [Fact]
    public void UpwardModulation_UsesThePreviousSampleAndStaysStable()
    {
        FmPatch patch = SingleCarrier(FmOperatorMode.FrequencyModulation, FmWaveform.Sine);
        patch.Operator(1).IsCarrier = false;
        patch.Operator(1).OutputLevel = 99;
        patch.Operator(2).IsEnabled = true;
        patch.Operator(2).IsCarrier = true;
        patch.Operator(2).OutputLevel = 99;
        patch.SetModulationDepth(1, 2, 1.5);
        patch.SetModulationDepth(2, 1, 1.5);
        float[] output = Render(patch, 60, 0.5);

        Assert.True(output.All(float.IsFinite));
        Assert.True(Peak(output) > 0.01 && Peak(output) < 1.0);
    }

    [Fact]
    public void SawCarrier_IsBandLimitedAfterOversampling()
    {
        FmPatch patch = SingleCarrier(FmOperatorMode.FrequencyModulation, FmWaveform.Saw);
        patch.Operator(1).IsFixedFrequency = true;
        patch.Operator(1).Coarse = 3;
        patch.Operator(1).Fine = 0;
        patch.Operator(1).Rates = [99, 99, 99, 99];
        patch.Operator(1).Levels = [99, 99, 99, 0];
        Assert.True(patch.NeedsOversampling);
        float[] output = Render(patch, 60, 0.4);

        // 1000 Hz Sägezahn, 4800 Samples = 10-Hz-Raster: Energie fast nur auf Vielfachen von 1000 Hz.
        float[] window = output[6_000..10_800];
        double harmonicEnergy = 0.0;
        double otherEnergy = 0.0;
        for (int bin = 1; bin < 2_400; bin++)
        {
            double magnitude = DftMagnitude(window, bin);
            double energy = magnitude * magnitude;
            if (bin % 100 is <= 2 or >= 98)
            {
                harmonicEnergy += energy;
            }
            else
            {
                otherEnergy += energy;
            }
        }

        Assert.True(otherEnergy < harmonicEnergy * 1e-4, "aliasing " + (otherEnergy / harmonicEnergy).ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void EveryCatalogPreset_PlaysCleanly()
    {
        Assert.True(FmPresets.Catalog.Count >= 12);
        Assert.Equal(FmPresets.Catalog.Count, FmPresets.Catalog.Select(preset => preset.Identifier).Distinct().Count());
        foreach (InstrumentPreset<FmPatch> preset in FmPresets.Catalog)
        {
            float[] output = Render(preset.CreateParameters(), 60, 0.6, holdSeconds: 0.4);
            Assert.True(output.All(float.IsFinite), preset.Identifier);
            // Die DX7-Bänke prüft InstrumentTests über den ganzen Ton (Effekte mit langem Einsatz).
            Assert.True(preset.Identifier.StartsWith("dx7rom.", StringComparison.Ordinal) || Peak(output) > 0.01, preset.Identifier + " silent");
            Assert.True(Peak(output) < 1.5, preset.Identifier + " too loud");
        }
    }

    [Fact]
    public void Tweaks_ChangeModulatorsReleaseAndFeedback()
    {
        FmPatch patch = FmPresets.RingBells.CreateParameters();
        FmPatch brighter = FmPatchTweaks.Apply(patch, 0.5, 6, 1.0);

        Assert.Equal(Math.Min(99, patch.Operator(2).OutputLevel + 10), brighter.Operator(2).OutputLevel);
        Assert.Equal(patch.Operator(1).OutputLevel, brighter.Operator(1).OutputLevel);
        Assert.Equal(Math.Max(0, patch.Operator(1).Rates[3] - 35), brighter.Operator(1).Rates[3]);
        Assert.Equal(6.0, brighter.FeedbackAmount);
        Assert.Equal(0.0, patch.FeedbackAmount);
    }

    [Fact]
    public void TrackData_LoadsOwnPatchesAndDx7Voices()
    {
        FmPatch own = FmPresets.FoldBass.CreateParameters();
        TrackDefinition ownTrack = new() { InstrumentKind = InstrumentKind.FmSynth, InstrumentData = InstrumentCatalog.EncodeFmPatch(own) };
        FmSynthesizer ownSynthesizer = (FmSynthesizer)InstrumentFactory.CreateForTrack(ownTrack);
        Assert.Equal("FOLD BASS", ownSynthesizer.Patch.Name);
        Assert.Equal("FOLD BASS", InstrumentCatalog.DescribeSound(ownTrack, CultureInfo.InvariantCulture));

        TrackDefinition syxTrack = new() { InstrumentKind = InstrumentKind.FmSynth, InstrumentData = InstrumentCatalog.EncodeFmVoice(FmPresets.Marimba.CreateParameters()) };
        FmSynthesizer syxSynthesizer = (FmSynthesizer)InstrumentFactory.CreateForTrack(syxTrack);
        Assert.Equal("dx7.7", syxSynthesizer.Patch.AlgorithmIdentifier);

        TrackDefinition presetTrack = new() { InstrumentKind = InstrumentKind.FmSynth, PresetIdentifier = "fm8.ring-bells" };
        Assert.Equal("RING BELLS", ((FmSynthesizer)InstrumentFactory.CreateForTrack(presetTrack)).Patch.Name);
        Assert.Contains(InstrumentCatalog.PresetsFor(InstrumentKind.FmSynth), preset => preset.Identifier == "fm8.spectral-pad");
    }

    [Fact]
    public void ThirtyTwoVoicesWithEightOperators_RenderFasterThanRealTime()
    {
        FmPatch sinePatch = new() { Name = "CPU SINE" };
        FmAlgorithms.Find("fm8.pairs")!.ApplyTo(sinePatch);
        FmPatch spectralPatch = FmPresets.SpectralPad.CreateParameters();
        foreach (FmPatch patch in new[] { sinePatch, spectralPatch })
        {
            foreach (FmOperatorSettings op in patch.Operators)
            {
                op.OutputLevel = Math.Max(op.OutputLevel, 70);
                op.Rates = [99, 99, 99, 99];
                op.Levels = [99, 99, 99, 0];
            }

            FmSynthesizer synthesizer = new(patch);
            synthesizer.Prepare(SampleRate, BlockSize);
            for (int noteIndex = 0; noteIndex < FmSynthesizer.VoiceCount; noteIndex++)
            {
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 36 + noteIndex, 0.8f));
            }

            float[] left = new float[BlockSize];
            float[] right = new float[BlockSize];
            synthesizer.Render(left, right);
            Assert.Equal(FmSynthesizer.VoiceCount, synthesizer.ActiveVoiceCount);

            Stopwatch stopwatch = Stopwatch.StartNew();
            int blockCount = (int)(SampleRate / BlockSize);
            for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
            {
                synthesizer.Render(left, right);
            }

            stopwatch.Stop();
            Console.WriteLine($"FM CPU {patch.Name}: 1 s audio, 32 voices, oversampling {patch.NeedsOversampling}: {stopwatch.Elapsed.TotalMilliseconds:0} ms");
            Assert.True(stopwatch.Elapsed.TotalSeconds < 1.0 * CpuBudgetGroup.Factor, patch.Name + " " + stopwatch.Elapsed.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
        }
    }

    private static void AssertSameAsLegacy(Dx7VoiceData voice, string label)
    {
        float[] legacy = RenderScenario(new LegacyFmSynthesizer(voice));
        float[] current = RenderScenario(new FmSynthesizer(voice));
        double peak = Peak(legacy);
        Assert.True(peak > 0.001, label + " silent");
        double maximumDifference = 0.0;
        for (int index = 0; index < legacy.Length; index++)
        {
            maximumDifference = Math.Max(maximumDifference, Math.Abs(legacy[index] - current[index]));
        }

        double differenceDecibels = 20.0 * Math.Log10(Math.Max(1e-12, maximumDifference / peak));
        Assert.True(differenceDecibels < -90.0, label + ": " + differenceDecibels.ToString("0.0", CultureInfo.InvariantCulture) + " dB");
    }

    // Akkord mit verschiedenen Anschlägen, Modulationsrad, Haltepedal, Loslassen und erneutem Anschlag.
    private static float[] RenderScenario(IInstrument instrument)
    {
        instrument.Prepare(SampleRate, BlockSize);
        int totalBlocks = (int)(1.6 * SampleRate / BlockSize);
        float[] left = new float[totalBlocks * BlockSize];
        float[] right = new float[totalBlocks * BlockSize];
        for (int blockIndex = 0; blockIndex < totalBlocks; blockIndex++)
        {
            switch (blockIndex)
            {
                case 0:
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.9f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.5f));
                    break;
                case 20:
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 79, 0.3f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.ModulationWheel, 0, 0.7f));
                    break;
                case 60:
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, 1f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 48, 0f));
                    break;
                case 120:
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.SustainPedal, 0, 0f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 64, 0f));
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 79, 0f));
                    break;
                case 200:
                    instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 1.0f));
                    break;
            }

            instrument.Render(left.AsSpan(blockIndex * BlockSize, BlockSize), right.AsSpan(blockIndex * BlockSize, BlockSize));
        }

        return [.. left.Zip(right, (leftValue, rightValue) => leftValue + rightValue)];
    }

    private static FmPatch SingleCarrier(FmOperatorMode mode, FmWaveform waveform)
    {
        FmPatch patch = new() { Name = "TEST" };
        for (int operatorNumber = 2; operatorNumber <= 8; operatorNumber++)
        {
            patch.Operator(operatorNumber).IsEnabled = false;
            patch.Operator(operatorNumber).OutputLevel = 0;
        }

        FmOperatorSettings carrier = patch.Operator(1);
        carrier.IsCarrier = true;
        carrier.OutputLevel = 99;
        carrier.Mode = mode;
        carrier.Waveform = waveform;
        return patch;
    }

    private static float[] Render(FmPatch patch, int noteNumber, double seconds, double holdSeconds = double.MaxValue)
    {
        FmSynthesizer synthesizer = new(patch);
        synthesizer.Prepare(SampleRate, BlockSize);
        int totalBlocks = (int)(seconds * SampleRate / BlockSize);
        float[] left = new float[totalBlocks * BlockSize];
        float[] right = new float[totalBlocks * BlockSize];
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, noteNumber, 0.9f));
        for (int blockIndex = 0; blockIndex < totalBlocks; blockIndex++)
        {
            if (blockIndex * BlockSize >= holdSeconds * SampleRate && (blockIndex - 1) * BlockSize < holdSeconds * SampleRate)
            {
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, noteNumber, 0f));
            }

            synthesizer.Render(left.AsSpan(blockIndex * BlockSize, BlockSize), right.AsSpan(blockIndex * BlockSize, BlockSize));
        }

        return left;
    }

    private static double Peak(float[] samples) => samples.Max(sample => Math.Abs(sample));

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));

    // Anteil der Änderung von Sample zu Sample: grobes Maß für hohe Frequenzen.
    private static double Brightness(float[] samples)
    {
        double differenceEnergy = 0.0;
        for (int index = 1; index < samples.Length; index++)
        {
            double difference = samples[index] - samples[index - 1];
            differenceEnergy += difference * difference;
        }

        return differenceEnergy / Math.Max(1e-12, samples.Sum(sample => (double)sample * sample));
    }

    private static double[] HarmonicMagnitudes(float[] table, int harmonicCount)
    {
        double[] magnitudes = new double[harmonicCount + 1];
        for (int harmonic = 1; harmonic <= harmonicCount; harmonic++)
        {
            magnitudes[harmonic] = DftMagnitude(table[..FmWaveTables.TableSize], harmonic);
        }

        return magnitudes;
    }

    private static double DftMagnitude(float[] samples, int bin)
    {
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = 0; index < samples.Length; index++)
        {
            double angle = 2.0 * Math.PI * bin * index / samples.Length;
            real += samples[index] * Math.Cos(angle);
            imaginary -= samples[index] * Math.Sin(angle);
        }

        return Math.Sqrt((real * real) + (imaginary * imaginary)) / samples.Length;
    }
}
