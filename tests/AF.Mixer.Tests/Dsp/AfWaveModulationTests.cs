using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Filter und Modulation von AF Wave (Etappe W3).</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfWaveModulationTests
{
    private const double SampleRate = 48_000.0;

    [Fact]
    public void LowPassFilters_DarkenAndHighPassBrightens()
    {
        double open = Centroid(Render(SawSound(), 48, 0.6));
        foreach (WaveFilterType type in (WaveFilterType[])[WaveFilterType.Ladder24, WaveFilterType.Ladder12, WaveFilterType.Ms, WaveFilterType.Curtis])
        {
            WaveParameters sound = SawSound();
            sound.Filters[0].IsEnabled = true;
            sound.Filters[0].Type = type;
            sound.Filters[0].CutoffHz = 500.0;
            double filtered = Centroid(Render(sound, 48, 0.6));
            Assert.True(filtered < open * 0.5, $"{type}: {open:F0} → {filtered:F0} Hz");
        }

        WaveParameters highPass = SawSound();
        highPass.Filters[0].IsEnabled = true;
        highPass.Filters[0].Type = WaveFilterType.Multimode;
        highPass.Filters[0].Morph = 2.0;
        highPass.Filters[0].CutoffHz = 2_000.0;
        Assert.True(Centroid(Render(highPass, 48, 0.6)) > open * 1.3);
    }

    [Fact]
    public void DigitalFilters_ShapeTheSpectrum()
    {
        foreach (WaveFilterType type in (WaveFilterType[])[WaveFilterType.CombPlus, WaveFilterType.CombMinus, WaveFilterType.Formant, WaveFilterType.Disperser, WaveFilterType.Phaser])
        {
            WaveParameters sound = SawSound();
            sound.Filters[0].IsEnabled = true;
            sound.Filters[0].Type = type;
            sound.Filters[0].CutoffHz = 900.0;
            sound.Filters[0].Resonance = 0.6;
            float[] output = Render(sound, 48, 0.5);
            Assert.False(output.Any(float.IsNaN), type.ToString());
            Assert.True(output.Max(Math.Abs) is > 0.005f and < 2f, $"{type}: {output.Max(Math.Abs)}");
        }

        // Disperser: Allpässe ändern die Phase, kaum den Pegel.
        WaveParameters dispersed = SawSound();
        dispersed.Filters[0].IsEnabled = true;
        dispersed.Filters[0].Type = WaveFilterType.Disperser;
        double ratio = Rms(Render(dispersed, 48, 0.5)) / Rms(Render(SawSound(), 48, 0.5));
        Assert.InRange(ratio, 0.6, 1.6);
    }

    [Fact]
    public void FilterEnvelope_SweepsFromBrightToDark()
    {
        WaveParameters sound = SawSound();
        sound.Filters[0].IsEnabled = true;
        sound.Filters[0].CutoffHz = 300.0;
        sound.Filters[0].EnvelopeIndex = 1;
        sound.Filters[0].EnvelopeOctaves = 5.0;
        sound.Envelopes[1].AttackMilliseconds = 1.0;
        sound.Envelopes[1].DecayMilliseconds = 1_500.0;
        sound.Envelopes[1].SustainLevel = 0.0;
        float[] output = Render(sound, 48, 1.5);
        double early = Centroid(output[..4_096]);
        double late = Centroid(output[^8_192..]);
        Assert.True(early > late * 1.8, $"{early:F0} → {late:F0} Hz");
    }

    [Fact]
    public void LfoOnVolume_Tremolos_AndMotionScalesIt()
    {
        WaveParameters sound = SawSound();
        sound.Lfos[0].Shape = WaveLfoShape.Square;
        sound.Lfos[0].RateHz = 4.0;
        sound.Modulate(WaveModSource.Lfo1, WaveModDestination.Volume, -0.9);
        double[] levels = BlockLevels(Render(sound, 60, 1.0), 1_200);
        Assert.True(levels.Max() > levels.Min() * 4.0, $"{levels.Min():F3} … {levels.Max():F3}");

        sound.MotionScale = 0.0;
        double[] still = BlockLevels(Render(sound, 60, 1.0), 1_200);
        Assert.True(still.Skip(5).Max() < still.Skip(5).Min() * 1.3, "motion 0 stops the LFO");
    }

    [Fact]
    public void Matrix_UsesCurvesViaSourcesAndIgnoresDisabledSlots()
    {
        WaveParameters sound = SawSound();
        sound.MacroValues[0] = 0.5;
        sound.MacroValues[1] = 0.5;
        sound.Modulate(WaveModSource.Macro1, WaveModDestination.PositionA, 0.8);
        sound.Modulate(WaveModSource.Macro1, WaveModDestination.PositionA, 0.4, curve: WaveModCurve.Exponential);
        sound.Modulate(WaveModSource.Macro2, WaveModDestination.LevelA, 1.0, via: WaveModSource.Macro1);
        sound.Modulate(WaveModSource.Macro2, WaveModDestination.PanA, 1.0);
        sound.Matrix[3].IsEnabled = false;
        WavetableSynthesizer synthesizer = Start(sound, 60);
        WaveVoice voice = synthesizer.VoiceList.First(candidate => candidate.IsActive);
        Assert.Equal((0.8 * 0.5) + (0.4 * 0.25), voice.ModulationOf(WaveModDestination.PositionA), 9);
        Assert.Equal(0.25, voice.ModulationOf(WaveModDestination.LevelA), 9);
        Assert.Equal(0.0, voice.ModulationOf(WaveModDestination.PanA), 9);
    }

    [Fact]
    public void DrawnLfo_FollowsItsPointsAndCurves()
    {
        WaveLfoPoint[] points =
        [
            new WaveLfoPoint { X = 0.0, Y = 0.0 },
            new WaveLfoPoint { X = 0.5, Y = 1.0, Curve = 0.0 },
            new WaveLfoPoint { X = 1.0, Y = 0.0 },
        ];
        Assert.Equal(0.5, WaveLfoRuntime.Drawn(points, 0.25), 9);
        Assert.Equal(1.0, WaveLfoRuntime.Drawn(points, 0.5), 9);
        Assert.Equal(0.5, WaveLfoRuntime.Drawn(points, 0.75), 9);
        points[0].Curve = 1.0;
        Assert.True(WaveLfoRuntime.Drawn(points, 0.25) < 0.2, "curved segment starts slowly");
    }

    [Fact]
    public void ChaosLfo_StaysBoundedAndRepeatsPerSeed()
    {
        WaveLfoSettings settings = new() { Shape = WaveLfoShape.Chaos, RateHz = 5.0 };
        WaveLfoRuntime first = new(42);
        WaveLfoRuntime second = new(42);
        double[] values = [.. Enumerable.Range(0, 2_000).Select(_ => first.Advance(settings, 5.0, 0.001))];
        double[] again = [.. Enumerable.Range(0, 2_000).Select(_ => second.Advance(settings, 5.0, 0.001))];
        Assert.Equal(values, again);
        Assert.True(values.All(value => value is >= -1.0 and <= 1.0));
        Assert.True(values.Max() - values.Min() > 0.5, "chaos moves");
    }

    [Fact]
    public void StepModulator_StepsAndGlides()
    {
        WaveStepModulatorSettings settings = new() { Length = 4 };
        settings.Values[0] = -1.0;
        settings.Values[1] = 1.0;
        settings.Values[2] = 0.5;
        settings.Glides[1] = 0.5;
        WaveStepRuntime runtime = new();
        Assert.Equal(-1.0, runtime.Advance(settings, 1.0, 0.1), 9);
        Assert.Equal(1.0, runtime.Advance(settings, 1.0, 1.0), 9);
        // Zweiter Schritt, letzte Hälfte: gleitet zu 0,5.
        Assert.Equal(0.75, runtime.Advance(settings, 1.0, 0.65), 6);
        Assert.Equal(0.5, runtime.Advance(settings, 1.0, 0.5), 9);
    }

    [Fact]
    public void Mpe_BendsOnlyItsOwnNote_AndPressureReachesTheVoice()
    {
        WaveParameters sound = SawSound();
        sound.IsMpeEnabled = true;
        sound.Modulate(WaveModSource.Aftertouch, WaveModDestination.PositionA, 1.0);
        WavetableSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f, 1));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.8f, 2));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.PitchBend, 0, 0.5f, 1));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.ChannelPressure, 0, 0.7f, 2));
        RenderBlocks(synthesizer, 4);
        WaveVoice bent = synthesizer.VoiceList.First(voice => voice.IsActive && voice.NoteNumber == 60);
        WaveVoice pressed = synthesizer.VoiceList.First(voice => voice.IsActive && voice.NoteNumber == 64);
        Assert.Equal(24.0, synthesizer.PitchBendSemitones(bent), 6);
        Assert.Equal(0.0, synthesizer.PitchBendSemitones(pressed), 6);
        Assert.Equal(0.7, pressed.ModulationOf(WaveModDestination.PositionA), 6);
        Assert.Equal(0.0, bent.ModulationOf(WaveModDestination.PositionA), 6);
    }

    [Fact]
    public void ReleaseVelocity_AndTempoSyncedEnvelopes_Work()
    {
        WaveParameters sound = SawSound();
        sound.Envelopes[0].AttackMilliseconds = 500.0;
        sound.EnvelopeTempoSync[0] = true;
        WavetableSynthesizer slow = Start(sound, 60, tempo: 60.0, seconds: 0.5);
        WavetableSynthesizer fast = Start(sound, 60, tempo: 120.0, seconds: 0.5);
        double slowLevel = slow.VoiceList.First(voice => voice.IsActive).EnvelopeLevel;
        double fastLevel = fast.VoiceList.First(voice => voice.IsActive).EnvelopeLevel;
        Assert.True(slowLevel < fastLevel * 0.8, $"{slowLevel:F2} vs {fastLevel:F2}");

        WaveParameters released = SawSound();
        released.Modulate(WaveModSource.ReleaseVelocity, WaveModDestination.Filter1Cutoff, 1.0);
        WavetableSynthesizer synthesizer = Start(released, 60);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 60, 0.9f));
        RenderBlocks(synthesizer, 2);
        Assert.Equal(0.9, synthesizer.VoiceList.First(voice => voice.IsActive).SourceValue(WaveModSource.ReleaseVelocity), 5);
    }

    [Fact]
    public void GlobalLfo_IsSharedByAllVoices()
    {
        WaveParameters sound = SawSound();
        sound.Lfos[0].IsPerVoice = false;
        sound.Lfos[0].RateHz = 3.0;
        sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 1.0);
        WavetableSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        RenderBlocks(synthesizer, 37);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 67, 0.8f));
        RenderBlocks(synthesizer, 1);
        WaveVoice[] voices = [.. synthesizer.VoiceList.Where(voice => voice.IsActive)];
        Assert.Equal(2, voices.Length);
        Assert.Equal(voices[0].ModulationOf(WaveModDestination.PositionA), voices[1].ModulationOf(WaveModDestination.PositionA), 9);
        Assert.NotEqual(0.0, voices[0].ModulationOf(WaveModDestination.PositionA));
    }

    [Fact]
    public void EightVoicesWithTwoFilters_StayWithinTheCpuBudget()
    {
        WaveParameters sound = new();
        for (int index = 0; index < 3; index++)
        {
            WavePresets.Osc(sound, index, "analog.basic", 0.3 * index, 0.4);
        }

        sound.Filters[0].IsEnabled = true;
        sound.Filters[0].CutoffHz = 1_500.0;
        sound.Filters[1].IsEnabled = true;
        sound.Filters[1].Type = WaveFilterType.Multimode;
        sound.Modulate(WaveModSource.Envelope2, WaveModDestination.Filter1Cutoff, 0.3);
        sound.Modulate(WaveModSource.Lfo1, WaveModDestination.PositionA, 0.2);
        WavetableSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, 256);
        foreach (int note in (int[])[48, 52, 55, 59, 60, 64, 67, 71])
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        }

        // Aufwärmen: der JIT optimiert erst nach einigen Durchläufen voll (wie im laufenden Programm).
        RenderBlocks(synthesizer, (int)(SampleRate / 256));
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            RenderBlocks(synthesizer, (int)(SampleRate / 256));
            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Console.WriteLine($"AF Wave: 8 voices, 3 oscillators, 2 filters: {best * 100.0:F1} % of a core");
        Assert.True(best < 0.25 * CpuBudgetGroup.Factor, $"{best * 100.0:F1} % of a core");
    }

    internal static WaveParameters SawSound()
    {
        WaveParameters sound = new() { VelocityToAmplitude = 0.0 };
        sound.Envelopes[0].AttackMilliseconds = 1.0;
        sound.Envelopes[0].SustainLevel = 1.0;
        WaveOscillatorSettings oscillator = sound.Oscillators[0];
        oscillator.Table = "analog.basic";
        oscillator.Position = 42.0 / 63.0;
        oscillator.Level = 1.0;
        return sound;
    }

    internal static float[] Render(WaveParameters sound, int note, double seconds)
    {
        WavetableSynthesizer synthesizer = Start(sound, note);
        int total = (int)(seconds * SampleRate);
        float[] output = new float[total];
        float[] left = new float[256];
        float[] right = new float[256];
        for (int start = 0; start < total; start += 256)
        {
            synthesizer.Render(left, right);
            left.AsSpan(0, Math.Min(256, total - start)).CopyTo(output.AsSpan(start));
        }

        return output;
    }

    private static WavetableSynthesizer Start(WaveParameters sound, int note, double tempo = 120.0, double seconds = 0.0)
    {
        WavetableSynthesizer synthesizer = new(sound.Clone());
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.SetTempo(tempo);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        RenderBlocks(synthesizer, Math.Max(1, (int)(seconds * SampleRate / 256)));
        return synthesizer;
    }

    private static void RenderBlocks(WavetableSynthesizer synthesizer, int blocks)
    {
        float[] left = new float[256];
        float[] right = new float[256];
        for (int block = 0; block < blocks; block++)
        {
            synthesizer.Render(left, right);
        }
    }

    private static double[] BlockLevels(float[] samples, int size)
        => [.. Enumerable.Range(0, samples.Length / size).Select(block => Rms(samples.AsSpan(block * size, size).ToArray()))];

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(value => (double)value * value) + 1e-15);

    private static double Centroid(float[] samples)
    {
        int size = 1;
        while (size * 2 <= samples.Length)
        {
            size *= 2;
        }

        float[] windowed = samples[^size..];
        for (int index = 0; index < size; index++)
        {
            windowed[index] *= (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / size)));
        }

        double[] magnitudes = AfWaveCoreTests.Magnitudes(windowed);
        double weighted = 0.0;
        double total = 1e-24;
        for (int bin = 1; bin < magnitudes.Length; bin++)
        {
            double power = magnitudes[bin] * magnitudes[bin];
            weighted += bin * power;
            total += power;
        }

        return weighted / total * SampleRate / size;
    }
}
