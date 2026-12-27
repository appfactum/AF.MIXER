using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Vocoder: Rechenkern, Stimme aus Aufnahmen, Tonhöhe, AF Mono, AF Poly, AF Rack und der Effekt.</summary>
public sealed class VocoderTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void Core_IsIndependentOfBlockSize()
    {
        float[] voice = Phrase("machine");
        (float[] left, float[] right) = Saw(voice.Length, 110.0);
        float[] first = RunCore(new VocoderSettings(), voice, left, right, 256);
        float[] second = RunCore(new VocoderSettings(), voice, left, right, 37);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Core_SilentVoiceOrCarrierGivesSilence()
    {
        float[] voice = Phrase("machine");
        (float[] left, float[] right) = Saw(voice.Length, 110.0);
        Assert.True(RunCore(new VocoderSettings(), new float[voice.Length], left, right, BlockSize).Max(MathF.Abs) < 1e-4f);
        Assert.True(RunCore(new VocoderSettings(), voice, new float[voice.Length], new float[voice.Length], BlockSize).Max(MathF.Abs) < 1e-4f);
    }

    [Fact]
    public void Core_OutputFollowsTheVoiceNotTheCarrier()
    {
        // Eine Stimme nur aus 500 Hz öffnet nur die Bänder um 500 Hz.
        float[] voice = [.. Enumerable.Range(0, SampleRate).Select(index => 0.3f * MathF.Sin(2f * MathF.PI * 500f * index / SampleRate))];
        (float[] left, float[] right) = Saw(voice.Length, 100.0);
        float[] output = RunCore(new VocoderSettings { Unvoiced = 0.0, Width = 0.0 }, voice, left, right, BlockSize);
        double near = Energy(output, 500.0);
        double far = Energy(output, 3_000.0);
        Assert.True(near > far * 300.0, $"near {near}, far {far}");
    }

    [Fact]
    public void Core_FormantMovesTheVoiceUp()
    {
        float[] voice = [.. Enumerable.Range(0, SampleRate).Select(index => 0.3f * MathF.Sin(2f * MathF.PI * 500f * index / SampleRate))];
        (float[] left, float[] right) = Saw(voice.Length, 100.0);
        float[] output = RunCore(new VocoderSettings { Unvoiced = 0.0, Width = 0.0, FormantSemitones = 12.0 }, voice, left, right, BlockSize);
        Assert.True(Energy(output, 1_000.0) > Energy(output, 500.0) * 10.0);
    }

    [Fact]
    public void Core_SibilantsAppearInADarkCarrier()
    {
        // Ein „S“ ist Rauschen oberhalb von 5 kHz; ein Sinus als Träger enthält dort nichts.
        Random random = new(4);
        double previous = 0.0;
        float[] voice = new float[SampleRate];
        for (int index = 0; index < voice.Length; index++)
        {
            double white = random.NextDouble() - 0.5;
            voice[index] = (float)((white - previous) * 0.4);
            previous = white;
        }

        float[] left = [.. Enumerable.Range(0, SampleRate).Select(index => 0.3f * MathF.Sin(2f * MathF.PI * 110f * index / SampleRate))];
        double without = HighEnergy(RunCore(new VocoderSettings { Unvoiced = 0.0 }, voice, [.. left], [.. left], BlockSize));
        double with = HighEnergy(RunCore(new VocoderSettings { Unvoiced = 1.0 }, voice, [.. left], [.. left], BlockSize));
        Assert.True(with > without * 100.0, $"with {with}, without {without}");
    }

    [Theory]
    [InlineData(VocoderCharacter.Clear)]
    [InlineData(VocoderCharacter.Classic)]
    [InlineData(VocoderCharacter.Soft)]
    public void Core_IsAboutAsLoudAsTheCarrier(VocoderCharacter character)
    {
        float[] voice = Phrase("stars");
        (float[] left, float[] right) = Saw(voice.Length, 110.0);
        double carrier = Rms(left);
        foreach (int bands in VocoderSettings.BandCounts)
        {
            float[] output = RunCore(new VocoderSettings { BandCount = bands, Character = character }, voice, [.. left], [.. right], BlockSize);
            double decibels = 20.0 * Math.Log10(Rms(output) / carrier);
            Assert.InRange(decibels, -14.0, 3.0);
            Assert.True(output.Max(MathF.Abs) <= 1.4f);
        }
    }

    [Fact]
    public void Core_DoesNotAllocate()
    {
        VocoderCore core = new();
        core.Prepare(SampleRate);
        float[] voice = Phrase("machine")[..BlockSize];
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        VocoderSettings[] settings = [new(), new() { BandCount = 40, Character = VocoderCharacter.Soft }];
        core.Process(voice, left, right);
        core.Configure(settings[1]);
        core.Configure(settings[0]);
        Assert.Equal(0, Allocations.FewestBytes(() =>
        {
            for (int block = 0; block < 50; block++)
            {
                core.Configure(settings[block % 2]);
                core.Process(voice, left, right);
            }
        }));
    }

    [Theory]
    [InlineData(82.4)]
    [InlineData(196.0)]
    [InlineData(440.0)]
    [InlineData(700.0)]
    public void PitchTracker_FindsTheNote(double frequency)
    {
        VoicePitchTracker tracker = new();
        tracker.Prepare(SampleRate);
        float[] voice = new float[SampleRate / 2];
        for (int index = 0; index < voice.Length; index++)
        {
            double phase = 2.0 * Math.PI * frequency * index / SampleRate;
            voice[index] = (float)(0.2 * (Math.Sin(phase) + (0.7 * Math.Sin(2.0 * phase)) + (0.5 * Math.Sin(3.0 * phase))));
        }

        tracker.Process(voice);
        Assert.True(tracker.IsVoiced);
        Assert.Equal(69.0 + (12.0 * Math.Log2(frequency / 440.0)), tracker.Note, 1);
    }

    [Fact]
    public void SamplePlayer_IsTransparentAtOriginalSpeed()
    {
        float[] samples = [.. Enumerable.Range(0, SampleRate).Select(index => 0.5f * MathF.Sin(2f * MathF.PI * 220f * index / SampleRate))];
        VoiceSamplePlayer player = new();
        player.Prepare(SampleRate);
        player.Start();
        float[] output = new float[SampleRate - 4_000];
        player.Render(new VoiceSample(samples, SampleRate), 1.0, 0, output);
        for (int index = 0; index < output.Length; index++)
        {
            Assert.Equal(samples[index], output[index], 2);
        }
    }

    [Theory]
    [InlineData(1.35, 120.0, 4.0)]
    [InlineData(1.0, 120.0, 2.0)]
    [InlineData(3.79, 120.0, 8.0)]
    public void SamplePlayer_FitsWholeBeats(double seconds, double tempo, double expectedBeats)
    {
        (double speed, double beats) = VoiceSamplePlayer.Fit(new VoiceSample(new float[(int)(seconds * SampleRate)], SampleRate), tempo);
        Assert.Equal(expectedBeats, beats);
        Assert.InRange(speed, 0.87, 1.15);
        Assert.True(seconds * tempo / 60.0 / speed <= beats + 0.01);
    }

    [Fact]
    public void BuiltInVoices_AllDecode()
    {
        foreach (BuiltInVoiceInfo voice in BuiltInVoices.All)
        {
            VoiceSample sample = BuiltInVoices.Load(voice.Identifier);
            Assert.InRange(sample.DurationSeconds, 0.8, 5.0);
            Assert.InRange(sample.Samples.Max(MathF.Abs), 0.8f, 1.0f);
        }
    }

    [Fact]
    public void Mono_WithoutVocoderSoundsExactlyAsBefore()
    {
        // Alte Projekte kennen den Vocoder nicht: ausgeschaltet darf er nichts ändern, auch nicht mit einer Stimme.
        MonoSynthesizer plain = new(new MonoSynthParameters());
        MonoSynthesizer withVoice = new(new MonoSynthParameters()) { VoiceInput = new VoiceInput { Sample = BuiltInVoices.Load("count") } };
        Assert.Equal(Play(plain, [45], 0.5), Play(withVoice, [45], 0.5));
    }

    [Fact]
    public void Poly_WithoutVocoderSoundsExactlyAsBefore()
    {
        PolySynthesizer plain = new(new PolyParameters());
        PolySynthesizer withVoice = new(new PolyParameters()) { VoiceInput = new VoiceInput { Sample = BuiltInVoices.Load("count") } };
        Assert.Equal(Play(plain, [45, 52, 57], 0.5), Play(withVoice, [45, 52, 57], 0.5));
    }

    [Fact]
    public void Poly_SpeaksTheBuiltInSentence()
    {
        PolyParameters sound = new() { Vocoder = new VocoderSettings { IsEnabled = true } };
        sound.AmplitudeEnvelope.SustainLevel = 1.0;
        float[] output = Play(new PolySynthesizer(sound) { VoiceInput = Unfitted() }, [45, 52, 57, 64], 1.3);
        float[] dry = Play(new PolySynthesizer(new PolyParameters()), [45, 52, 57, 64], 1.3);
        Assert.True(Correlation(Envelope(output), Envelope(Phrase("machine"))) > 0.5);
        Assert.NotEqual(dry, output);
    }

    [Fact]
    public void Poly_RendersWithoutAllocations()
    {
        PolyParameters sound = new() { Vocoder = new VocoderSettings { IsEnabled = true } };
        sound.Matrix[0] = new PolyModulationSlot { Source = PolyModSource.VoicePitch, Destination = PolyModDestination.VocoderFormant, Amount = 0.5 };
        sound.Matrix[1] = new PolyModulationSlot { Source = PolyModSource.VoiceLevel, Destination = PolyModDestination.Cutoff, Amount = 0.5 };
        PolySynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        synthesizer.Render(left, right);
        Assert.Equal(0, Allocations.FewestBytes(() =>
        {
            for (int block = 0; block < 100; block++)
            {
                synthesizer.Render(left, right);
            }
        }));
    }

    [Fact]
    public void Mono_SingsAlongWithALiveVoiceWithoutKeys()
    {
        MonoSynthParameters sound = new() { Vocoder = new VocoderSettings { IsEnabled = true, PitchMode = VocoderPitchMode.Voice, PitchSnap = 1.0, PitchOctave = 0, Original = 1.0 } };
        sound.Oscillators[1].Level = 0.0;
        sound.Oscillators[2].Level = 0.0;
        sound.AnalogDriftAmount = 0.0;
        float[] voice = Tone(220.0 * Math.Pow(2.0, 0.3 / 12.0), 1.5);
        MonoSynthesizer synthesizer = new(sound) { VoiceInput = new VoiceInput { Signal = new ArraySignal(voice), KeyRoot = 9, IsMinorKey = true } };
        float[] output = Play(synthesizer, [], 1.5);
        VoicePitchTracker tracker = new();
        tracker.Prepare(SampleRate);
        tracker.Process(output.AsSpan(SampleRate));
        Assert.Equal(57.0, tracker.Note, 0);
        Assert.InRange(Math.Abs(tracker.Note - 57.0), 0.0, 0.12);
    }

    [Fact]
    public void Mono_StopsWhenTheVoiceStops()
    {
        MonoSynthParameters sound = new() { Vocoder = new VocoderSettings { IsEnabled = true, PitchMode = VocoderPitchMode.Voice } };
        float[] voice = [.. Tone(220.0, 0.5), .. new float[SampleRate * 2]];
        float[] output = Play(new MonoSynthesizer(sound) { VoiceInput = new VoiceInput { Signal = new ArraySignal(voice) } }, [], 2.5);
        Assert.True(Rms(output.AsSpan(SampleRate / 5, SampleRate / 5)) > 0.005);
        Assert.True(Rms(output.AsSpan(SampleRate * 2)) < 1e-4);
    }

    [Fact]
    public void ScaleMask_HoldsTheNotesOfTheKey()
    {
        Assert.Equal(0b1010_1011_0101, new VoiceInput { KeyRoot = 0 }.ScaleMask);
        Assert.Equal(0b1010_1011_0101, new VoiceInput { KeyRoot = 9, IsMinorKey = true }.ScaleMask);
        Assert.Equal(0xFFF, new VoiceInput().ScaleMask);
    }

    [Fact]
    public void Latency_DelaysTheCarrier()
    {
        VocoderUnit unit = new() { Input = new VoiceInput { Signal = new ArraySignal(new float[4_096]), LatencySamples = 100 } };
        unit.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        left[0] = 1f;
        unit.BeginBlock(0);
        unit.AnalyzeVoice(BlockSize);
        unit.Process(left, right);
        Assert.Equal(100, Array.IndexOf(left, 1f));
        Assert.Equal(100, unit.LatencySamples);
    }

    [Fact]
    public void Effect_SpeaksInTimeWithTheSong()
    {
        VocoderEffect effect = new();
        effect.Prepare(SampleRate, BlockSize);
        float[] whole = RunEffect(effect, 0, 4);
        VocoderEffect jumped = new();
        jumped.Prepare(SampleRate, BlockSize);

        // Einstieg mitten im Song: dieselbe Stelle des Satzes.
        float[] second = RunEffect(jumped, SampleRate * 2, 2);
        Assert.True(Correlation(Envelope(whole.AsSpan(SampleRate * 2, SampleRate * 2).ToArray())[20..], Envelope(second)[20..]) > 0.95);
    }

    [Fact]
    public void Meter_ShowsTheBandsWithoutACarrier_WhileSomeoneWatches()
    {
        VocoderEffect effect = new();
        effect.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        float highest = 0f;
        for (int block = 0; block < SampleRate * 2 / BlockSize; block++)
        {
            effect.VoiceMeter.Watch();
            effect.Process(left, right, new EffectTiming(SampleRate, SampleRate / 2.0, block * BlockSize, true));
            Assert.All(left, sample => Assert.Equal(0f, sample));
            highest = Math.Max(highest, effect.VoiceMeter.Band(3));
        }

        Assert.Equal(VocoderSettings.BandCounts[3], effect.VoiceMeter.BandCount);
        Assert.True(highest > 0.3f, $"{highest}");
    }

    [Fact]
    public void Rack_VoiceAndVocoderSpeak()
    {
        RackPatch patch = RackFactoryPatches.CreateBasicPatch();
        int next = patch.Modules.Max(module => module.Id) + 1;
        RackModuleState voice = RackModuleCatalog.Find("voice")!.CreateState(next, 1, 0);
        RackModuleState vocoder = RackModuleCatalog.Find("vocoder")!.CreateState(next + 1, 1, 13);
        patch.Modules.Add(voice);
        patch.Modules.Add(vocoder);
        RackModuleState vco = patch.Modules.First(module => module.Type == "vco");
        RackModuleState output = patch.Modules.First(module => module.Type == RackModuleCatalog.OutputType);
        patch.Cables.Clear();
        patch.Cables.Add(new RackCable(vco.Id, "saw", vocoder.Id, "left", 0));
        patch.Cables.Add(new RackCable(voice.Id, "audio", vocoder.Id, "voice", 0));
        patch.Cables.Add(new RackCable(vocoder.Id, "left", output.Id, "left", 0));
        RackInstrument rack = new(patch) { VoiceInput = Unfitted() };
        Assert.True(rack.UsesVoice);
        float[] result = Play(rack, [45], 1.3);
        Assert.InRange(Rms(result), 0.01, 0.6);
        Assert.True(Correlation(Envelope(result), Envelope(Phrase("machine"))) > 0.5);
    }

    private static VoiceInput Unfitted() => new() { Sample = BuiltInVoices.Load("machine"), IsTempoFitted = false };

    private static float[] RunEffect(VocoderEffect effect, long startSample, int seconds)
    {
        (float[] left, float[] right) = Saw(SampleRate * seconds, 110.0);
        for (int position = 0; position + BlockSize <= left.Length; position += BlockSize)
        {
            effect.Process(left.AsSpan(position, BlockSize), right.AsSpan(position, BlockSize), new EffectTiming(SampleRate, SampleRate / 2.0, startSample + position, true));
        }

        return left;
    }

    private static float[] Play(IInstrument instrument, int[] notes, double seconds)
    {
        instrument.Prepare(SampleRate, BlockSize);
        foreach (int note in notes)
        {
            instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        }

        float[] left = new float[(int)(seconds * SampleRate) / BlockSize * BlockSize];
        float[] right = new float[BlockSize];
        for (int position = 0; position < left.Length; position += BlockSize)
        {
            (instrument as IVoiceInputInstrument)?.BeginVoiceBlock(position);
            instrument.Render(left.AsSpan(position, BlockSize), right);
        }

        return left;
    }

    private static float[] RunCore(VocoderSettings settings, float[] voice, float[] left, float[] right, int blockSize)
    {
        VocoderCore core = new();
        core.Prepare(SampleRate);
        core.Configure(settings);
        float[] output = [.. left];
        float[] second = [.. right];
        for (int position = 0; position < voice.Length; position += blockSize)
        {
            int count = Math.Min(blockSize, voice.Length - position);
            core.Process(voice.AsSpan(position, count), output.AsSpan(position, count), second.AsSpan(position, count));
        }

        return output;
    }

    // Mitgelieferter Satz mit 48 kHz.
    private static float[] Phrase(string identifier)
    {
        VoiceSample sample = BuiltInVoices.Load(identifier);
        VoiceSamplePlayer player = new();
        player.Prepare(SampleRate);
        player.Start();
        float[] output = new float[(int)(sample.DurationSeconds * SampleRate)];
        player.Render(sample, 1.0, 0, output);
        return output;
    }

    private static (float[] Left, float[] Right) Saw(int length, double frequency)
    {
        float[] left = [.. Enumerable.Range(0, length).Select(index => (float)(0.3 * SawAt(index * frequency / SampleRate)))];
        return (left, [.. left]);
    }

    private static double SawAt(double phase) => (2.0 * (phase - Math.Floor(phase))) - 1.0;

    private static float[] Tone(double frequency, double seconds) => [.. Enumerable.Range(0, (int)(seconds * SampleRate)).Select(index =>
    {
        double phase = 2.0 * Math.PI * frequency * index / SampleRate;
        return (float)(0.2 * (Math.Sin(phase) + (0.5 * Math.Sin(2.0 * phase)) + (0.3 * Math.Sin(3.0 * phase))));
    })];

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * (double)sample;
        }

        return Math.Sqrt(sum / samples.Length);
    }

    private static double Energy(float[] samples, double frequency)
    {
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = samples.Length / 2; index < samples.Length; index++)
        {
            double phase = 2.0 * Math.PI * frequency * index / SampleRate;
            real += samples[index] * Math.Cos(phase);
            imaginary += samples[index] * Math.Sin(phase);
        }

        return (real * real) + (imaginary * imaginary);
    }

    private static double HighEnergy(float[] samples)
    {
        double state = 0.0;
        double sum = 0.0;
        foreach (float sample in samples)
        {
            state += 0.4 * (sample - state);
            double high = sample - state;
            sum += high * high;
        }

        return sum;
    }

    private static double[] Envelope(float[] samples) => [.. samples.Chunk(960).Select(chunk => Rms(chunk))];

    private static double Correlation(double[] first, double[] second)
    {
        int count = Math.Min(first.Length, second.Length);
        double firstMean = first.Take(count).Average();
        double secondMean = second.Take(count).Average();
        double product = 0.0;
        double firstSquare = 0.0;
        double secondSquare = 0.0;
        for (int index = 0; index < count; index++)
        {
            double a = first[index] - firstMean;
            double b = second[index] - secondMean;
            product += a * b;
            firstSquare += a * a;
            secondSquare += b * b;
        }

        return product / Math.Sqrt((firstSquare * secondSquare) + 1e-30);
    }

    /// <summary>Stimme aus einem Feld, wie von einer Spur geliefert.</summary>
    private sealed class ArraySignal(float[] samples) : ISidechainSignal
    {
        /// <inheritdoc />
        public bool TryGetBlock(long timelineSample, int frameCount, out ReadOnlySpan<float> leftChannel, out ReadOnlySpan<float> rightChannel)
        {
            if (timelineSample + frameCount > samples.Length)
            {
                leftChannel = default;
                rightChannel = default;
                return false;
            }

            leftChannel = samples.AsSpan((int)timelineSample, frameCount);
            rightChannel = leftChannel;
            return true;
        }
    }
}
