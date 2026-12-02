using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Hüllkurven, LFOs, Modulation, Spielweise, Stereo, Speicherformat und Pad von AF Mono (Etappen A3/A4).</summary>
public sealed class AfMonoModulationTests
{
    private const double SampleRate = 48_000.0;
    private const int Block = 256;

    private static MonoSynthParameters Triangle(double level2 = 0.0)
        => new()
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 0.0, Level = 1.0 },
                new OscillatorSettings { Shape = 0.0, Level = level2 },
                new OscillatorSettings { Shape = 0.0, Level = 0.0 },
            ],
            FilterCutoffHz = 18_000.0,
            FilterResonance = 0.0,
            FilterDrive = 1.0,
            FilterEnvelopeAmountOctaves = 0.0,
            FilterKeyTracking = 0.0,
            VelocityToFilterOctaves = 0.0,
            VelocityToAmplitude = 0.0,
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 10.0, SustainLevel = 1.0, ReleaseMilliseconds = 30.0 },
            AnalogDriftAmount = 0.0,
            OutputGainDecibels = 0.0,
        };

    private sealed class Player
    {
        private readonly MonoSynthesizer _synthesizer;
        private readonly List<float> _left = [];
        private readonly List<float> _right = [];

        public Player(MonoSynthParameters parameters)
        {
            _synthesizer = new MonoSynthesizer(parameters);
            _synthesizer.Prepare(SampleRate, Block);
        }

        public float[] Left => [.. _left];

        public float[] Right => [.. _right];

        public MonoSynthesizer Synthesizer => _synthesizer;

        public Player Send(MidiEventType type, int note = 60, float value = 0.8f)
        {
            _synthesizer.HandleEvent(new MidiEvent(0, type, note, value));
            return this;
        }

        public Player Run(double seconds)
        {
            int frames = (int)(seconds * SampleRate);
            float[] left = new float[Block];
            float[] right = new float[Block];
            for (int done = 0; done < frames; done += Block)
            {
                int length = Math.Min(Block, frames - done);
                _synthesizer.Render(left.AsSpan(0, length), right.AsSpan(0, length));
                _left.AddRange(left.Take(length));
                _right.AddRange(right.Take(length));
            }

            return this;
        }
    }

    private static int At(double seconds) => (int)(seconds * SampleRate);

    private static double Rms(float[] samples, int start, int length)
    {
        double sum = 0.0;
        for (int index = start; index < start + length; index++)
        {
            sum += samples[index] * (double)samples[index];
        }

        return Math.Sqrt(sum / length);
    }

    private static double Frequency(float[] samples, int start, int length)
    {
        double first = -1.0;
        double last = -1.0;
        int crossings = 0;
        for (int index = start + 1; index < start + length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                double position = index - 1 + (samples[index - 1] / (samples[index - 1] - samples[index]));
                if (first < 0.0)
                {
                    first = position;
                }
                else
                {
                    crossings++;
                }

                last = position;
            }
        }

        return crossings == 0 ? 0.0 : crossings * SampleRate / (last - first);
    }

    private static double Goertzel(float[] samples, int start, int length, double frequencyHz)
    {
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequencyHz / SampleRate);
        double previous = 0.0;
        double older = 0.0;
        for (int index = 0; index < length; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / length));
            double current = (samples[start + index] * window) + (coefficient * previous) - older;
            older = previous;
            previous = current;
        }

        return Math.Sqrt((previous * previous) + (older * older) - (coefficient * previous * older)) / length;
    }

    private static double Semitones(double frequency, double reference) => 12.0 * Math.Log2(frequency / reference);

    [Fact]
    public void Envelope_DelayAndHold_ShapeTheStart()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.AmplitudeEnvelope = new EnvelopeSettings
        {
            DelayMilliseconds = 100.0,
            AttackMilliseconds = 1.0,
            HoldMilliseconds = 100.0,
            DecayMilliseconds = 20.0,
            SustainLevel = 0.1,
            ReleaseMilliseconds = 30.0,
        };
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn).Run(0.5).Left;

        Assert.True(Rms(output, 0, At(0.09)) < 1e-4, "Während der Verzögerung still");
        double hold = Rms(output, At(0.12), At(0.07));
        double sustain = Rms(output, At(0.35), At(0.1));
        Assert.True(hold > 0.1, $"Halten auf vollem Pegel ({hold:F3})");
        Assert.InRange(sustain / hold, 0.05, 0.2);
    }

    [Fact]
    public void Envelope_Loop_RepeatsWhileHeld()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.AmplitudeEnvelope = new EnvelopeSettings
        {
            AttackMilliseconds = 30.0,
            DecayMilliseconds = 60.0,
            SustainLevel = 0.0,
            ReleaseMilliseconds = 30.0,
            IsLooping = true,
        };
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn).Run(1.2).Left;

        Assert.True(Rms(output, At(1.0), At(0.2)) > 0.05, "Bei gehaltener Taste klingt der Loop weiter");
        double[] windows = [.. Enumerable.Range(0, 40).Select(index => Rms(output, At(0.2) + (index * 480), 480))];
        Assert.True(windows.Max() > 4.0 * windows.Min(), "Pegel pulsiert im Loop");
    }

    [Fact]
    public void ReleaseFollowsDecay_EndsWithTheDecayTime()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 30.0, SustainLevel = 1.0, ReleaseMilliseconds = 3_000.0 };
        parameters.ReleaseFollowsDecay = true;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn).Run(0.2).Send(MidiEventType.NoteOff).Run(0.6).Left;

        Assert.True(Rms(output, At(0.6), At(0.1)) < 1e-3, "Nach der kurzen Abfallzeit verklungen");
    }

    [Fact]
    public void PitchBend_UsesTheConfiguredRange()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.PitchBendRangeSemitones = 12;
        float[] output = new Player(parameters).Send(MidiEventType.PitchBend, 0, 1f).Send(MidiEventType.NoteOn, 57).Run(0.5).Left;

        Assert.InRange(Semitones(Frequency(output, At(0.1), At(0.35)), 220.0), 11.9, 12.1);
    }

    [Fact]
    public void ModulationSlot_ScalesWithSourceAndVia()
    {
        MonoSynthParameters parameters = Triangle().WithModulation(2, MonoModulationSource.ModWheel, MonoModulationDestination.Pitch, 0.5, MonoModulationSource.Aftertouch);

        float[] without = new Player(parameters.Clone()).Send(MidiEventType.ModulationWheel, 0, 1f).Send(MidiEventType.NoteOn, 57).Run(0.4).Left;
        float[] with = new Player(parameters.Clone())
            .Send(MidiEventType.ModulationWheel, 0, 1f)
            .Send(MidiEventType.ChannelPressure, 0, 1f)
            .Send(MidiEventType.NoteOn, 57)
            .Run(0.4).Left;

        Assert.InRange(Semitones(Frequency(without, At(0.1), At(0.25)), 220.0), -0.1, 0.1);
        Assert.InRange(Semitones(Frequency(with, At(0.1), At(0.25)), 220.0), 11.9, 12.1);
    }

    [Fact]
    public void Lfo_SquareToPitch_AlternatesTheFrequency()
    {
        MonoSynthParameters parameters = Triangle().WithModulation(2, MonoModulationSource.Lfo1, MonoModulationDestination.Pitch, 0.5 / 24.0 * 12.0);
        parameters.Lfo1.Waveform = MonoLfoWaveform.Square;
        parameters.Lfo1.RateHz = 2.0;
        parameters.Lfo1.IsKeyReset = true;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 57).Run(1.0).Left;

        // Rechteck ±0,25 → ±6 Halbtöne: erste Hälfte oben, zweite unten.
        Assert.InRange(Semitones(Frequency(output, At(0.03), At(0.18)), 220.0), 5.9, 6.1);
        Assert.InRange(Semitones(Frequency(output, At(0.28), At(0.18)), 220.0), -6.1, -5.9);
    }

    [Fact]
    public void Lfo_TempoSync_FollowsTheSongTempo()
    {
        MonoLfoSettings settings = new() { IsTempoSynced = true, SyncDivision = 7 };
        Assert.Equal(2.0, settings.EffectiveRateHz(120.0), 6);
        Assert.Equal(3.0, settings.EffectiveRateHz(180.0), 6);
    }

    [Fact]
    public void ModWheel_ModMixNoise_MovesTheFilter()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.FilterCutoffHz = 400.0;
        parameters.ModMixNoise = 1.0;
        parameters.ModWheelFilterOctaves = 4.0;
        float[] still = new Player(parameters.Clone()).Send(MidiEventType.NoteOn, 45).Run(1.0).Left;
        float[] moving = new Player(parameters.Clone()).Send(MidiEventType.ModulationWheel, 0, 1f).Send(MidiEventType.NoteOn, 45).Run(1.0).Left;

        double[] Windows(float[] samples) => [.. Enumerable.Range(0, 20).Select(index => Rms(samples, At(0.1) + (index * 2_000), 2_000))];
        double spreadStill = Windows(still).Max() / Windows(still).Min();
        double spreadMoving = Windows(moving).Max() / Windows(moving).Min();
        Assert.True(spreadMoving > spreadStill * 1.2, $"Mod-Rad bewegt den Filter ({spreadStill:F2} → {spreadMoving:F2})");
    }

    [Theory]
    [InlineData(NotePriority.Last, 72)]
    [InlineData(NotePriority.Lowest, 60)]
    [InlineData(NotePriority.Highest, 72)]
    public void NotePriority_PicksTheSoundingKey(NotePriority priority, int expectedNote)
    {
        MonoSynthParameters parameters = Triangle();
        parameters.NotePriority = priority;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 60).Run(0.1).Send(MidiEventType.NoteOn, 72).Run(0.4).Left;

        double expected = AudioMath.NoteNumberToFrequency(expectedNote);
        Assert.InRange(Semitones(Frequency(output, At(0.2), At(0.25)), expected), -0.1, 0.1);
    }

    [Fact]
    public void NotePriority_Lowest_ReturnsToLowerKeyOnly()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.NotePriority = NotePriority.Highest;
        float[] output = new Player(parameters)
            .Send(MidiEventType.NoteOn, 72).Run(0.1)
            .Send(MidiEventType.NoteOn, 60).Run(0.3)
            .Send(MidiEventType.NoteOff, 72).Run(0.3).Left;

        Assert.InRange(Semitones(Frequency(output, At(0.15), At(0.2)), AudioMath.NoteNumberToFrequency(72)), -0.1, 0.1);
        Assert.InRange(Semitones(Frequency(output, At(0.5), At(0.15)), AudioMath.NoteNumberToFrequency(60)), -0.1, 0.1);
    }

    [Fact]
    public void DuoMode_PlaysLowestAndHighestKey()
    {
        MonoSynthParameters parameters = Triangle(level2: 1.0);
        parameters.IsDuoMode = true;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 48).Send(MidiEventType.NoteOn, 64).Run(0.5).Left;

        double low = Goertzel(output, At(0.2), 8_192, AudioMath.NoteNumberToFrequency(48));
        double high = Goertzel(output, At(0.2), 8_192, AudioMath.NoteNumberToFrequency(64));
        double between = Goertzel(output, At(0.2), 8_192, AudioMath.NoteNumberToFrequency(56));
        Assert.True(low > 20.0 * between && high > 20.0 * between, $"Beide Tasten klingen ({low:E2}, {high:E2}, {between:E2})");
        Assert.InRange(high / low, 0.5, 2.0);
    }

    [Fact]
    public void Glide_LinearTime_ReachesHalfwayAtHalfTime()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.GlideMilliseconds = 400.0;
        parameters.GlideMode = GlideMode.Always;
        parameters.GlideCurve = GlideCurve.LinearTime;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 48).Run(0.2).Send(MidiEventType.NoteOn, 60).Run(0.6).Left;

        double middle = Semitones(Frequency(output, At(0.38), At(0.04)), AudioMath.NoteNumberToFrequency(48));
        double end = Semitones(Frequency(output, At(0.65), At(0.1)), AudioMath.NoteNumberToFrequency(48));
        Assert.InRange(middle, 5.0, 7.0);
        Assert.InRange(end, 11.9, 12.1);
    }

    [Fact]
    public void Glide_OnlyOnOscillatorsThatGlide()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.GlideMilliseconds = 2_000.0;
        parameters.GlideMode = GlideMode.Always;
        parameters.Oscillators[0].Glides = false;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 48).Run(0.2).Send(MidiEventType.NoteOn, 60).Run(0.3).Left;

        Assert.InRange(Semitones(Frequency(output, At(0.25), At(0.2)), AudioMath.NoteNumberToFrequency(60)), -0.1, 0.1);
    }

    [Fact]
    public void LowRange_DropsSevenOctaves()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.Oscillators[0].IsLowRange = true;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 108).Run(1.0).Left;

        Assert.InRange(Semitones(Frequency(output, At(0.1), At(0.85)), AudioMath.NoteNumberToFrequency(24)), -0.15, 0.15);
    }

    [Fact]
    public void StereoWidth_SpreadsHighsAndKeepsBassCentred()
    {
        MonoSynthParameters parameters = Triangle(level2: 1.0);
        parameters.Oscillators[2].Level = 1.0;
        parameters.Oscillators[1].FineTuneCents = 9.0;
        parameters.Oscillators[2].FineTuneCents = -9.0;
        parameters.Oscillators[0].Shape = 2.0;
        parameters.Oscillators[1].Shape = 2.0;
        parameters.Oscillators[2].Shape = 2.0;
        parameters.StereoWidth = 1.0;
        Player player = new Player(parameters).Send(MidiEventType.NoteOn, 33).Run(1.0);
        float[] left = player.Left;
        float[] right = player.Right;
        float[] side = [.. left.Zip(right, (l, r) => 0.5f * (l - r))];
        float[] middle = [.. left.Zip(right, (l, r) => 0.5f * (l + r))];

        double fundamentalHz = AudioMath.NoteNumberToFrequency(33);
        double sideLow = Goertzel(side, At(0.2), 32_768, fundamentalHz);
        double middleLow = Goertzel(middle, At(0.2), 32_768, fundamentalHz);
        double secondHarmonicHz = fundamentalHz * Math.Pow(2.0, 9.0 / 1_200.0) * 16.0;
        double sideHigh = Goertzel(side, At(0.2), 32_768, secondHarmonicHz);
        double middleHigh = Goertzel(middle, At(0.2), 32_768, secondHarmonicHz);
        Assert.True(Rms(side, At(0.2), At(0.5)) > 0.01, "Stereo");
        Assert.True(20.0 * Math.Log10(sideLow / middleLow) < -20.0, $"Grundton mittig ({20.0 * Math.Log10(sideLow / middleLow):F1} dB)");
        Assert.True(sideHigh / middleHigh > sideLow / middleLow * 3.0, "Höhen breiter als der Bass");
    }

    [Theory]
    [InlineData(OutputColor.Warm)]
    [InlineData(OutputColor.Tape)]
    public void OutputColor_ChangesTheSoundButKeepsTheLevel(OutputColor color)
    {
        MonoSynthParameters clean = Triangle();
        clean.Oscillators[0].Shape = 2.0;
        MonoSynthParameters colored = clean.Clone();
        colored.OutputColor = color;
        float[] a = new Player(clean).Send(MidiEventType.NoteOn, 45).Run(0.5).Left;
        float[] b = new Player(colored).Send(MidiEventType.NoteOn, 45).Run(0.5).Left;

        double difference = Rms([.. a.Zip(b, (x, y) => x - y)], At(0.1), At(0.3));
        Assert.True(difference > 1e-3, "Färbung hörbar");
        Assert.InRange(20.0 * Math.Log10(Rms(b, At(0.1), At(0.3)) / Rms(a, At(0.1), At(0.3))), -3.0, 1.0);
        Assert.All(b, sample => Assert.True(float.IsFinite(sample)));
    }

    [Fact]
    public void AnalogNoiseFloor_IsQuietButPresent()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.Oscillators[0].Level = 0.0;
        parameters.AnalogNoiseFloor = 1.0;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn).Run(0.5).Left;

        double level = 20.0 * Math.Log10(Rms(output, At(0.1), At(0.3)));
        Assert.InRange(level, -90.0, -60.0);
    }

    [Fact]
    public void Serializer_RoundTripsEverything()
    {
        MonoSynthParameters original = MonoSynthPresets.WarmBass.CreateParameters()
            .WithModulation(3, MonoModulationSource.Lfo2, MonoModulationDestination.Cutoff, -0.4, MonoModulationSource.ModWheel)
            .WithPad(PadAxis.Y, 1, MonoModulationDestination.Resonance, 0.7);
        original.FilterCharacter = FilterCharacter.Curtis;
        original.IsDuoMode = true;
        original.Lfo1.Waveform = MonoLfoWaveform.SmoothRandom;
        original.AmplitudeEnvelope.IsLooping = true;

        string text = MonoSynthSerializer.Encode(original);
        MonoSynthParameters? decoded = MonoSynthSerializer.TryDecode(text);

        Assert.True(text.StartsWith(MonoSynthSerializer.Prefix, StringComparison.Ordinal));
        Assert.True(decoded is not null);
        Assert.Equal(text, MonoSynthSerializer.Encode(decoded!));
        Assert.Equal(FilterCharacter.Curtis, decoded!.FilterCharacter);
        Assert.Equal(MonoModulationSource.ModWheel, decoded.ModulationSlots[3].Via);
        Assert.Equal(0.7, decoded.PadAssignments[4].Amount, 6);
        Assert.Null(MonoSynthSerializer.TryDecode("afmono1:{kaputt"));
        Assert.Null(MonoSynthSerializer.TryDecode("fm8:{}"));
    }

    [Fact]
    public void Serializer_ClampsOutOfRangeValues()
    {
        MonoSynthParameters? decoded = MonoSynthSerializer.TryDecode("afmono1:{\"FilterCutoffHz\":1e9,\"FilterResonance\":-4,\"StereoWidth\":7}");
        Assert.True(decoded is not null);
        Assert.InRange(decoded!.FilterCutoffHz, 10.0, 22_000.0);
        Assert.InRange(decoded.FilterResonance, 0.0, 1.05);
        Assert.Equal(1.0, decoded.StereoWidth);
        Assert.Equal(MonoSynthParameters.ModulationSlotCount, decoded.ModulationSlots.Length);
    }

    [Fact]
    public void PadAssignment_OpensTheFilterWithX()
    {
        MonoSynthParameters parameters = Triangle();
        parameters.Oscillators[0].Shape = 2.0;
        parameters.FilterCutoffHz = 200.0;
        parameters.WithPad(PadAxis.X, 0, MonoModulationDestination.Cutoff, 1.0);

        MonoSynthParameters closed = parameters.Clone();
        closed.PadX = 0.0;
        MonoSynthParameters open = parameters.Clone();
        open.PadX = 1.0;
        float[] dark = new Player(closed).Send(MidiEventType.NoteOn, 45).Run(0.4).Left;
        float[] bright = new Player(open).Send(MidiEventType.NoteOn, 45).Run(0.4).Left;

        double darkHigh = Goertzel(dark, At(0.1), 8_192, 110.0 * 20.0);
        double brightHigh = Goertzel(bright, At(0.1), 8_192, 110.0 * 20.0);
        Assert.True(brightHigh > 30.0 * darkHigh, $"X öffnet das Filter ({darkHigh:E2} → {brightHigh:E2})");
    }

    [Fact]
    public void PadZ_IsAvailableAsModulationSource()
    {
        MonoSynthParameters parameters = Triangle().WithModulation(2, MonoModulationSource.PadZ, MonoModulationDestination.Pitch, 0.5);
        parameters.PadZ = 1.0;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 57).Run(0.3).Left;

        Assert.InRange(Semitones(Frequency(output, At(0.1), At(0.15)), 220.0), 11.9, 12.1);
    }

    [Fact]
    public void Morph_BlendsTheCornersByPadPosition()
    {
        MonoSynthParameters MakeCorner(double cutoffHz, double resonance, FilterCharacter character)
        {
            MonoSynthParameters corner = Triangle();
            corner.FilterCutoffHz = cutoffHz;
            corner.FilterResonance = resonance;
            corner.FilterCharacter = character;
            return corner;
        }

        MonoSynthParameters parameters = Triangle();
        parameters.PadMode = PadMode.Morph;
        parameters.MorphCorners =
        [
            MakeCorner(100.0, 0.0, FilterCharacter.Ladder),
            MakeCorner(10_000.0, 0.0, FilterCharacter.Ms),
            MakeCorner(100.0, 1.0, FilterCharacter.Curtis),
            MakeCorner(10_000.0, 1.0, FilterCharacter.Multimode),
        ];
        parameters.WithPad(PadAxis.Z, 0, MonoModulationDestination.Cutoff, 0.2);

        parameters.PadX = 0.0;
        parameters.PadY = 0.0;
        MonoSynthParameters corner = MonoSynthMorph.Resolve(parameters);
        Assert.Equal(100.0, corner.FilterCutoffHz, 3);
        Assert.Equal(FilterCharacter.Ladder, corner.FilterCharacter);

        parameters.PadX = 0.5;
        parameters.PadY = 0.5;
        MonoSynthParameters centre = MonoSynthMorph.Resolve(parameters);
        Assert.Equal(1_000.0, centre.FilterCutoffHz, 1);
        Assert.Equal(0.5, centre.FilterResonance, 6);
        Assert.Equal(PadMode.Assign, centre.PadMode);
        Assert.True(centre.PadAssignments.Any(assignment => assignment.Axis == PadAxis.Z && assignment.Destination == MonoModulationDestination.Cutoff));

        parameters.PadX = 0.9;
        parameters.PadY = 0.8;
        Assert.Equal(FilterCharacter.Multimode, MonoSynthMorph.Resolve(parameters).FilterCharacter);
    }

    [Fact]
    public void Morph_PlaysThroughTheSynthesizer()
    {
        MonoSynthParameters dark = Triangle();
        dark.Oscillators[0].Shape = 2.0;
        dark.FilterCutoffHz = 150.0;
        MonoSynthParameters bright = dark.Clone();
        bright.FilterCutoffHz = 12_000.0;
        MonoSynthParameters parameters = dark.Clone();
        parameters.PadMode = PadMode.Morph;
        parameters.MorphCorners = [dark, bright, dark.Clone(), bright.Clone()];

        parameters.PadX = 0.0;
        float[] left = new Player(parameters.Clone()).Send(MidiEventType.NoteOn, 45).Run(0.3).Left;
        parameters.PadX = 1.0;
        float[] rightSide = new Player(parameters.Clone()).Send(MidiEventType.NoteOn, 45).Run(0.3).Left;

        Assert.True(Goertzel(rightSide, At(0.1), 8_192, 2_200.0) > 30.0 * Goertzel(left, At(0.1), 8_192, 2_200.0));
    }

    [Fact]
    public void FullModulation_IsDeterministicAndFinite()
    {
        MonoSynthParameters parameters = MonoSynthPresets.WarmBass.CreateParameters()
            .WithModulation(2, MonoModulationSource.Lfo1, MonoModulationDestination.Cutoff, 0.3)
            .WithModulation(3, MonoModulationSource.Lfo2, MonoModulationDestination.Shape, 0.5)
            .WithModulation(4, MonoModulationSource.RandomPerNote, MonoModulationDestination.Resonance, 0.2)
            .WithModulation(5, MonoModulationSource.Oscillator3, MonoModulationDestination.Oscillator2Fm, 1.0)
            .WithModulation(6, MonoModulationSource.FilterEnvelope, MonoModulationDestination.Lfo1Rate, 1.0)
            .WithPad(PadAxis.Y, 0, MonoModulationDestination.Feedback, 1.0);
        parameters.Lfo1.Waveform = MonoLfoWaveform.SampleAndHold;
        parameters.Lfo1.RateHz = 400.0;
        parameters.StereoWidth = 0.7;
        parameters.OutputColor = OutputColor.Tape;
        parameters.IsDuoMode = true;
        parameters.AnalogBleed = 1.0;
        parameters.PadY = 1.0;

        Player Play() => new Player(parameters.Clone())
            .Send(MidiEventType.NoteOn, 36).Send(MidiEventType.NoteOn, 55).Run(0.3)
            .Send(MidiEventType.NoteOff, 36).Run(0.2).Send(MidiEventType.NoteOff, 55).Run(0.5);

        float[] first = Play().Left;
        float[] second = Play().Left;
        Assert.Equal(first, second);
        Assert.All(first, sample => Assert.True(float.IsFinite(sample) && Math.Abs(sample) < 4f));
    }

    [Fact]
    public void OwnSound_IsStoredInTheTrackAndNotTrimmed()
    {
        MonoSynthParameters sound = Triangle();
        sound.Name = "Mein Bass";
        sound.FilterCutoffHz = 777.0;
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "user:x", InstrumentData = MonoSynthSerializer.Encode(sound) };

        MonoSynthParameters created = (MonoSynthParameters)InstrumentFactory.CreatePresetParameters(track);
        Assert.Equal(777.0, created.FilterCutoffHz, 6);
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(track));
        Assert.Equal("Mein Bass", InstrumentCatalog.DescribeSound(track, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void CardMacros_PadAxesAndRelativeMacrosChangeTheSound()
    {
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = MonoSynthPresets.WarmBass.Identifier };
        MonoSynthParameters preset = (MonoSynthParameters)InstrumentFactory.CreatePresetParameters(track);
        Assert.Equal(0.0, InstrumentMacros.CurrentValue(track, "length"));
        Assert.Equal(0.0, InstrumentMacros.CurrentValue(track, "padX")); // Werks-Klänge starten links unten

        track.InstrumentMacros["padX"] = 80.0;
        track.InstrumentMacros["length"] = 100.0;
        track.InstrumentMacros["bite"] = -100.0;
        track.InstrumentMacros["character"] = 100.0;
        MonoSynthParameters changed = (MonoSynthParameters)InstrumentFactory.CreateParameters(track);

        Assert.Equal(0.8, changed.PadX, 6);
        Assert.Equal(preset.AmplitudeEnvelope.ReleaseMilliseconds * 4.0, changed.AmplitudeEnvelope.ReleaseMilliseconds, 3);
        Assert.Equal(preset.FilterEnvelopeAmountOctaves / 2.0, changed.FilterEnvelopeAmountOctaves, 6);
        Assert.True(changed.MixerDrive > preset.MixerDrive && changed.AnalogDriftAmount > preset.AnalogDriftAmount);
    }

    [Fact]
    public void CardMacros_ResolveMorphOutsideTheAudioThread()
    {
        MonoSynthParameters dark = Triangle();
        dark.FilterCutoffHz = 100.0;
        MonoSynthParameters bright = Triangle();
        bright.FilterCutoffHz = 10_000.0;
        MonoSynthParameters sound = Triangle();
        sound.PadMode = PadMode.Morph;
        sound.MorphCorners = [dark, bright, dark.Clone(), bright.Clone()];
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.MonoSynth, InstrumentData = MonoSynthSerializer.Encode(sound) };
        track.InstrumentMacros["padX"] = 50.0;
        track.InstrumentMacros["padY"] = 0.0;

        MonoSynthParameters resolved = (MonoSynthParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(PadMode.Assign, resolved.PadMode);
        Assert.Equal(1_000.0, resolved.FilterCutoffHz, 1);
    }

    [Fact]
    public void ImplementsTempoAwareness()
    {
        Assert.True(new MonoSynthesizer() is ITempoAwareInstrument);
    }
}
