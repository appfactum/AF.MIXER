using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Dsp.Instruments.Wave;
using Xunit;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Saw, Klangkern: Stapel, Filter, Gate und Pumpen im Takt, Güte, Speichern, Schnellregler, Rechenlast.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfSawCoreTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    private static (float[] Left, float[] Right) Render(SawSynthesizer synthesizer, int frames, Action<int>? beforeBlock = null)
    {
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int start = 0; start < frames; start += BlockSize)
        {
            int count = Math.Min(BlockSize, frames - start);
            beforeBlock?.Invoke(start);
            synthesizer.Render(left.AsSpan(start, count), right.AsSpan(start, count));
        }

        return (left, right);
    }

    private static SawSynthesizer Create(SawParameters parameters)
    {
        SawSynthesizer synthesizer = new(SawSynthesizer.PrepareForPlaying(parameters));
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.SetTempo(120.0);
        return synthesizer;
    }

    private static void Chord(SawSynthesizer synthesizer, params int[] notes)
    {
        foreach (int note in notes)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        }
    }

    private static double Rms(float[] samples, int start, int count)
    {
        double sum = 0.0;
        for (int index = start; index < start + count; index++)
        {
            sum += samples[index] * samples[index];
        }

        return Math.Sqrt(sum / count);
    }

    // Ein heller, gehaltener Klang ohne Hüllkurven-Bewegung – daran sieht man Gate und Pumpen direkt.
    private static SawParameters Sustained() => new()
    {
        FilterCutoffHz = 12_000.0,
        FilterEnvelopeOctaves = 0.0,
        AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 100.0, SustainLevel = 1.0, ReleaseMilliseconds = 20.0 },
        Drift = 0.0,
    };

    [Fact]
    public void AllPresets_Sound_AreStereo_AndRenderTheSameTwice()
    {
        Assert.True(SawPresets.All.Count >= 4);
        Assert.Equal(SawPresets.All.Count, SawPresets.All.Select(preset => preset.Identifier).Distinct().Count());
        foreach (InstrumentPreset<SawParameters> preset in SawPresets.All)
        {
            (float[] left, float[] right) = RenderPreset(preset);
            (float[] again, _) = RenderPreset(preset);
            Assert.All(left, sample => Assert.True(float.IsFinite(sample)));
            double level = Rms(left, 0, left.Length);
            Assert.True(level > 0.005, $"{preset.Identifier} too quiet ({level:F4})");
            Assert.True(left.Max(Math.Abs) < 1.5f, $"{preset.Identifier} too loud");
            Assert.True(left.Zip(right, (a, b) => Math.Abs(a - b)).Max() > 0.01f, $"{preset.Identifier} is mono");
            Assert.Equal(left, again);
            Assert.False(string.IsNullOrEmpty(SawPresets.CategoryOf(preset.Identifier)));
        }

        static (float[], float[]) RenderPreset(InstrumentPreset<SawParameters> preset)
        {
            SawSynthesizer synthesizer = Create(preset.CreateParameters());
            Chord(synthesizer, 57, 64, 69);
            return Render(synthesizer, 24_000);
        }
    }

    [Fact]
    public void TheFourSupersawSounds_KeepTheirIdentifiersAndSettings()
    {
        string[] expected = [SawPresets.TranceLeadIdentifier, SawPresets.HugePadIdentifier, SawPresets.PluckIdentifier, SawPresets.BigRoomStabIdentifier];
        Assert.Equal(["supersaw.trance-lead", "supersaw.huge-pad", "supersaw.pluck", "supersaw.big-room-stab"], expected);
        Assert.All(expected, identifier => Assert.NotNull(SawPresets.FindByIdentifier(identifier)));

        SawParameters lead = SawPresets.Default.CreateParameters();
        SawStackSettings stack = lead.Stacks[0];
        Assert.Equal((7, 0.4, 0.8, 0.8, SawDetuneCurve.Classic, SawWaveform.Saw), (stack.Voices, stack.Detune, stack.Blend, stack.Width, stack.Curve, stack.Waveform));
        Assert.Equal(0.0, lead.Stacks[1].Level);
        Assert.Equal((7_000.0, SawFilterType.LowPass24, 0.7), (lead.FilterCutoffHz, lead.FilterType, lead.Volume));
        Assert.False(lead.Gate.IsEnabled);
        Assert.False(lead.Pump.IsEnabled);
    }

    [Fact]
    public void Stack_UsesTheClassicSpacing_AndABalancedStereoImage()
    {
        Assert.Equal(-0.11002313, SawVoice.ClassicOffset(0, 7), 9);
        Assert.Equal(0.0, SawVoice.ClassicOffset(3, 7), 9);
        Assert.Equal(0.10745242, SawVoice.ClassicOffset(6, 7), 9);
        Assert.Equal(0.0, SawVoice.DetuneCurve(0.0), 2);
        Assert.True(SawVoice.DetuneCurve(0.5) < SawVoice.DetuneCurve(1.0));

        for (int count = 1; count <= SawStackSettings.MaximumVoices; count++)
        {
            double[] pans = [.. Enumerable.Range(0, count).Select(index => SawVoice.StackPan(index, count))];
            double[] offsets = [.. Enumerable.Range(0, count).Select(index => SawVoice.ClassicOffset(index, count))];
            Assert.Equal(0.0, pans.Sum(), 9);
            Assert.All(pans, pan => Assert.InRange(pan, -1.0, 1.0));
            Assert.Equal(offsets.OrderBy(offset => offset).ToArray(), offsets);
            if (count % 2 == 1)
            {
                Assert.Equal(0.0, pans[count / 2]);
                Assert.Equal(0.0, offsets[count / 2]);
            }
        }
    }

    [Fact]
    public void Detune_WidensTheSound_AndASingleWaveIsMono()
    {
        static double SideEnergy(double detune, int voices)
        {
            SawParameters parameters = Sustained();
            parameters.Stacks[0].Voices = voices;
            parameters.Stacks[0].Detune = detune;
            SawSynthesizer synthesizer = Create(parameters);
            Chord(synthesizer, 57);
            (float[] left, float[] right) = Render(synthesizer, 24_000);
            return left.Zip(right, (a, b) => (double)(a - b) * (a - b)).Sum();
        }

        Assert.Equal(0.0, SideEnergy(0.5, 1), 9);
        Assert.True(SideEnergy(0.5, 7) > 1.0);
    }

    [Fact]
    public void FilterTypes_ShapeTheSpectrum()
    {
        static double Level(SawFilterType type, double cutoff)
        {
            SawParameters parameters = Sustained();
            parameters.FilterType = type;
            parameters.FilterCutoffHz = cutoff;
            SawSynthesizer synthesizer = Create(parameters);
            Chord(synthesizer, 45);
            (float[] left, _) = Render(synthesizer, 24_000);
            return Rms(left, 12_000, 12_000);
        }

        // Tiefpass: zu = leiser. Hochpass: hoch gestellt = leiser. Bandpass liegt dazwischen.
        Assert.True(Level(SawFilterType.LowPass24, 200.0) < Level(SawFilterType.LowPass24, 12_000.0) * 0.85);
        Assert.True(Level(SawFilterType.LowPass24, 400.0) < Level(SawFilterType.LowPass12, 400.0));
        Assert.True(Level(SawFilterType.HighPass, 6_000.0) < Level(SawFilterType.HighPass, 60.0) * 0.5);
        Assert.True(Level(SawFilterType.BandPass, 1_000.0) > 0.005);
    }

    [Fact]
    public void GateAndPump_FollowTheBeat()
    {
        SawGateSettings gate = new() { Steps = [1, 0, 0.5, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], StepCount = 4, Division = WaveSyncDivision.Sixteenth, Length = 0.5 };
        Assert.Equal((0, 1.0), SawSynthesizer.GateAt(gate, 0.0));
        Assert.Equal((0, 0.0), SawSynthesizer.GateAt(gate, 0.2));       // zweite Hälfte des Schritts: zu
        Assert.Equal((1, 0.0), SawSynthesizer.GateAt(gate, 0.26));
        Assert.Equal((2, 0.5), SawSynthesizer.GateAt(gate, 0.51));
        Assert.Equal((0, 1.0), SawSynthesizer.GateAt(gate, 1.01));      // nach vier Schritten von vorn

        // Swing: der zweite Schritt beginnt später.
        gate.Swing = 1.0;
        Assert.Equal(0, SawSynthesizer.GateAt(gate, 0.30).Step);
        Assert.Equal(1, SawSynthesizer.GateAt(gate, 0.40).Step);

        SawPumpSettings pump = new() { Division = WaveSyncDivision.Quarter, Shape = 0.5 };
        Assert.Equal(0.0, SawSynthesizer.PumpAt(pump, 0.0), 9);
        Assert.Equal(0.0, SawSynthesizer.PumpAt(pump, 3.0), 9);
        Assert.True(SawSynthesizer.PumpAt(pump, 0.5) > 0.8);
        Assert.True(SawSynthesizer.PumpAt(new SawPumpSettings { Shape = 0.0 }, 0.2) > SawSynthesizer.PumpAt(new SawPumpSettings { Shape = 1.0 }, 0.2));
    }

    [Fact]
    public void Gate_ChopsAHeldChord_AndDepthAndRhythmScaleIt()
    {
        // 120 BPM, Sechzehntel = 6000 Samples. Muster: offen, Pause, offen, Pause …
        static (double Open, double Closed) Levels(Action<SawParameters> configure)
        {
            SawParameters parameters = Sustained();
            parameters.Gate = new SawGateSettings { IsEnabled = true, Steps = [1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0], Length = 1.0, Smoothing = 0.0, Start = SawRhythmStart.WithNote };
            configure(parameters);
            SawSynthesizer synthesizer = Create(parameters);
            Chord(synthesizer, 57, 64);
            (float[] left, _) = Render(synthesizer, 24_000);
            return (Rms(left, 12_000 + 1_000, 4_000), Rms(left, 18_000 + 1_000, 4_000));
        }

        (double open, double closed) = Levels(_ => { });
        Assert.True(open > 0.02);
        Assert.True(closed < open * 0.02, $"closed {closed:F5} open {open:F5}");

        (double halfOpen, double halfClosed) = Levels(parameters => parameters.Gate.Depth = 0.5);
        Assert.InRange(halfClosed / halfOpen, 0.4, 0.6);

        (double offOpen, double offClosed) = Levels(parameters => parameters.RhythmAmount = 0.0);
        Assert.InRange(offClosed / offOpen, 0.8, 1.25);

        (double filterOpen, double filterClosed) = Levels(parameters =>
        {
            parameters.Gate.Target = SawGateTarget.Filter;
            parameters.FilterCutoffHz = 2_000.0;
        });
        Assert.True(filterClosed < filterOpen * 0.8 && filterClosed > filterOpen * 0.02);
    }

    [Fact]
    public void Gate_FollowsTheSongPosition_WhenThePlaybackRuns()
    {
        SawParameters parameters = Sustained();
        parameters.Gate = new SawGateSettings { IsEnabled = true, Steps = [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], Length = 1.0, Smoothing = 0.0, Start = SawRhythmStart.WithBar };
        SawSynthesizer synthesizer = Create(parameters);
        Chord(synthesizer, 57);

        // Wiedergabe steht mitten im Takt bei Schlag 2,5 (Schritt 10): Pause. Bei Schlag 4,0 beginnt das Muster neu.
        double beatsPerSample = 120.0 / 60.0 / SampleRate;
        (float[] left, _) = Render(synthesizer, 48_000, start => synthesizer.SetTransport(2.5 + (start * beatsPerSample), isPlaying: true));
        Assert.Equal(10, 2.5 / 0.25);
        Assert.True(Rms(left, 6_000, 6_000) < 0.002);
        int restart = (int)((4.0 - 2.5) / beatsPerSample);
        Assert.True(Rms(left, restart + 500, 4_000) > 0.02);
        Assert.InRange(synthesizer.CurrentGateStep, 0, 15);
    }

    [Fact]
    public void Pump_DucksOnEveryBeat()
    {
        SawParameters parameters = Sustained();
        parameters.Pump = new SawPumpSettings { IsEnabled = true, Depth = 1.0, Shape = 0.5, Division = WaveSyncDivision.Quarter };
        SawSynthesizer synthesizer = Create(parameters);
        Chord(synthesizer, 57, 64);
        (float[] left, _) = Render(synthesizer, 48_000);

        // Viertel bei 120 BPM = 24 000 Samples: direkt nach dem Schlag leise, am Ende des Schlags laut.
        double ducked = Rms(left, 24_000 + 300, 1_200);
        double recovered = Rms(left, 24_000 + 18_000, 4_000);
        Assert.True(recovered > 0.02);
        Assert.True(ducked < recovered * 0.45, $"ducked {ducked:F4} recovered {recovered:F4}");
        Assert.InRange(synthesizer.CurrentPumpLevel, 0.0, 1.0);
    }

    [Fact]
    public void Quality_SwitchesTheOversampling_AtAboutTheSameLevel()
    {
        static (double Level, int Factor) Measure(SawQuality quality)
        {
            SawParameters parameters = Sustained();
            parameters.Quality = quality;
            SawSynthesizer synthesizer = Create(parameters);
            Chord(synthesizer, 57, 64, 69);
            (float[] left, _) = Render(synthesizer, 24_000);
            return (Rms(left, 12_000, 12_000), synthesizer.OversamplingFactor);
        }

        (double eco, int ecoFactor) = Measure(SawQuality.Eco);
        (double high, int highFactor) = Measure(SawQuality.High);
        Assert.Equal((1, 2), (ecoFactor, highFactor));
        Assert.InRange(high / eco, 0.8, 1.25);
    }

    [Fact]
    public void Matrix_Macros_AndPad_MoveTheSound()
    {
        static double Level(Action<SawParameters> configure)
        {
            SawParameters parameters = Sustained();
            parameters.FilterCutoffHz = 300.0;
            configure(parameters);
            SawSynthesizer synthesizer = Create(parameters);
            Chord(synthesizer, 57);
            (float[] left, _) = Render(synthesizer, 24_000);
            return Rms(left, 12_000, 12_000);
        }

        double closed = Level(_ => { });
        double opened = Level(parameters =>
        {
            parameters.Matrix[0] = new SawModulationSlot { Source = SawModSource.Macro1, Destination = SawModDestination.Cutoff, Amount = 1.0 };
            parameters.MacroValues[0] = 1.0;
        });
        double byPad = Level(parameters =>
        {
            parameters.Matrix[0] = new SawModulationSlot { Source = SawModSource.PadY, Destination = SawModDestination.Cutoff, Amount = 1.0 };
            parameters.PadY = 1.0;
        });
        double bright = Level(parameters => parameters.BrightnessOffset = 1.0);
        Assert.True(opened > closed * 1.5);
        Assert.True(byPad > closed * 1.5);
        Assert.True(bright > closed * 1.5);
    }

    [Fact]
    public void Sounds_SurviveSaving_MacrosReadWhatTheyApply_AndMorphBlendsTheCorners()
    {
        SawParameters sound = SawPresets.FindByIdentifier(SawPresets.BigRoomStabIdentifier)!.CreateParameters();
        sound.Name = "Mein Klang";
        sound.Gate.IsEnabled = true;
        sound.Gate.Steps[3] = 0.25;
        sound.Stacks[1].Level = 0.5;
        sound.Stacks[1].Waveform = SawWaveform.Pulse;
        SawParameters loaded = SawSerializer.TryDecode(SawSerializer.Encode(sound))!;
        Assert.Equal(("Mein Klang", true, 0.25, 0.5, SawWaveform.Pulse, 0.3), (loaded.Name, loaded.Gate.IsEnabled, loaded.Gate.Steps[3], loaded.Stacks[1].Level, loaded.Stacks[1].Waveform, loaded.SubLevel));
        Assert.Null(SawSerializer.TryDecode("afpoly1:{}"));
        Assert.Null(SawSerializer.TryDecode(SawSerializer.Prefix + "{kaputt"));

        Dictionary<string, double> values = new() { ["detune"] = 60.0, ["width"] = 50.0, ["brightness"] = -40.0, ["attack"] = 25.0, ["rhythm"] = 30.0, ["space"] = 20.0, ["cutoff"] = 1_234.0, ["volume"] = 55.0, ["macro3"] = 80.0, ["padX"] = 10.0 };
        SawMacros.Apply(loaded, (identifier, fallback) => values.TryGetValue(identifier, out double value) ? value : fallback);
        Assert.All(values, pair => Assert.Equal(pair.Value, SawMacros.Read(loaded, pair.Key)!.Value, 6));
        Assert.Equal(0.3 * 100.0, SawMacros.Read(loaded, "sub")!.Value, 6);
        Assert.Null(SawMacros.Read(loaded, "gibtsnicht"));
        Assert.Equal(SawMacros.Definitions.Count, SawMacros.Definitions.Select(definition => definition.Identifier).Distinct().Count());

        SawParameters morph = new() { PadMode = PadMode.Morph, PadX = 0.5, PadY = 0.0 };
        morph.MorphCorners = [.. Enumerable.Range(0, 4).Select(index => new SawParameters { FilterCutoffHz = index is 0 or 2 ? 500.0 : 8_000.0 })];
        SawParameters resolved = SawSynthesizer.PrepareForPlaying(morph);
        Assert.InRange(resolved.FilterCutoffHz, 1_000.0, 6_000.0);
        Assert.Equal(PadMode.Assign, resolved.PadMode);
    }

    [Fact]
    public void Voices_EndAfterTheRelease_AndStolenVoicesDoNotClick()
    {
        SawParameters parameters = Sustained();
        parameters.VoiceCount = 8;
        SawSynthesizer synthesizer = Create(parameters);
        for (int note = 48; note < 48 + 12; note++)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
            (float[] left, _) = Render(synthesizer, 1_024);
            Assert.All(left, sample => Assert.InRange(sample, -2f, 2f));
        }

        Assert.Equal(8, synthesizer.ActiveVoiceCount);
        for (int note = 48; note < 48 + 12; note++)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
        }

        Render(synthesizer, 12_000);
        Assert.Equal(0, synthesizer.ActiveVoiceCount);
        Assert.True(double.IsNaN(synthesizer.LiveModulation(SawModDestination.Cutoff)));
    }

    [Fact]
    public void FullLoad_StaysWellBelowOneCore()
    {
        // 16 Stimmen, zwei Stapel mit je neun Wellen, Güte hoch, Gate, Pumpen und alle Effekte.
        SawParameters parameters = Sustained();
        parameters.Stacks[0].Voices = 9;
        parameters.Stacks[1].Voices = 9;
        parameters.Stacks[1].Level = 0.8;
        parameters.Gate.IsEnabled = true;
        parameters.Pump.IsEnabled = true;
        parameters.Effects.Delay.IsEnabled = true;
        parameters.Effects.Reverb.IsEnabled = true;
        SawSynthesizer synthesizer = Create(parameters);
        for (int note = 40; note < 56; note++)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        }

        Render(synthesizer, SampleRate / 4);
        Assert.Equal(16, synthesizer.ActiveVoiceCount);
        double best = double.MaxValue;
        for (int run = 0; run < 3; run++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            Render(synthesizer, SampleRate);
            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Console.WriteLine($"AF Saw CPU: 16 voices, two stacks of nine waves, high quality, gate, pump, delay and reverb: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.9 * CpuBudgetGroup.Factor, $"{best * 100.0:F1} %");
    }
}
