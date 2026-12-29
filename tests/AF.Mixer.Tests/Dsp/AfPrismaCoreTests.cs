using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Prisma;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>
/// AF Prisma, Klangkern: Stabilität, Tonhöhe, gleiche Lautstärke auf dem Weg von A nach B, Magnet, Relief, Formant, einzelne
/// Teiltöne, Wiederholbarkeit, Live-Eingang, Speicherverbrauch und das Mitspeichern eigener Aufnahmen.
/// </summary>
public sealed class AfPrismaCoreTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void ExtremeSettings_StayFinite()
    {
        List<string> failures = [];
        Random random = new(7);
        for (int round = 0; round < 14; round++)
        {
            PrismaParameters sound = PrismaPresets.All[random.Next(64)].CreateParameters();
            double next(double lowest, double highest) => lowest + ((highest - lowest) * random.NextDouble());
            (sound.Unison, sound.Scatter, sound.PartialCount) = (1 + random.Next(4), 1.0, 512);
            (sound.IsMorphSplit, sound.MorphPitch, sound.MorphColor, sound.MorphMotion, sound.MorphNoise) = (true, next(0, 1), next(0, 1), next(0, 1), next(0, 1));
            (sound.Stretch, sound.Shift, sound.OddEven, sound.Jitter, sound.MagnetTarget) = (next(-1, 1), next(-1, 1), next(-1, 1), next(0, 1), (PrismaMagnetTarget)random.Next(4));
            (sound.Relief, sound.CutoffHz, sound.SlopeDecibels, sound.Resonance) = ((PrismaReliefType)(round % 5), 20.0 * Math.Pow(1_000.0, next(0, 1)), next(3, 192), next(0, 1));
            (sound.Rise, sound.Damping, sound.BlurMilliseconds, sound.Tilt, sound.Beating) = (next(0, 1), next(0, 1), next(0, 4_000), next(-1, 1), next(0, 1));
            foreach (PrismaSourceSettings source in sound.Sources)
            {
                source.Kind = (PrismaSourceKind)(new[] { 0, 2, 3 }[random.Next(3)]);
                source.FactoryIdentifier = PrismaFactorySpectra.All[random.Next(PrismaFactorySpectra.All.Count)].Identifier;
                (source.Scan, source.Travel, source.Formant, source.PitchSemitones) = (next(-2, 2), (PrismaTravel)random.Next(3), next(0, 1), random.Next(-36, 37));
            }

            int note = random.Next(12, 121);
            float peak = peakOf(render(sound, 0.6, (0.0, note, 1f, 0.5), (0.1, note + 7, 1f, 0.3)).Left);
            if (!float.IsFinite(peak) || peak > 4f)
            {
                failures.Add($"{round}/{note}: {peak}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Theory]
    [InlineData("voice.woman", 57)]
    [InlineData("winds.flute", 64)]
    [InlineData("strings.piano", 50)]
    [InlineData("struck.marimba", 69)]
    [InlineData("shape.saw", 36)]
    [InlineData("", 60)]
    public void Fundamental_MatchesTheKey(string spectrum, int note)
    {
        // Ohne Werksspektrum: eine eigene Aufnahme, deren Ton um einen halben Halbton schwankt.
        float[] output = render(plain(spectrum.Length > 0 ? spectrum : null), 1.8, (0.0, note, 0.8f, 1.7)).Left;
        double frequency = 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0);
        (double strongest, double weighted, double sum) = (0.0, 0.0, 0.0);
        for (double cents = -120.0; cents <= 120.0; cents += 3.0)
        {
            double found = magnitude(output, frequency * Math.Pow(2.0, cents / 1_200.0), 0.2, 1.6);
            strongest = Math.Max(strongest, found);
            weighted += found * found * cents;
            sum += found * found;
        }

        Assert.InRange(weighted / sum, -10.0, 10.0);
        Assert.True(strongest > 0.03 * level(output, 0.2, 1.6), "Grundton fehlt");
    }

    [Theory]
    [InlineData("strings.cello", "winds.clarinet")]
    [InlineData("voice.choir", "struck.plate")]
    public void Loudness_StaysEven_OnTheWayFromAToB(string first, string second)
    {
        List<double> levels = [];
        foreach (double morph in (double[])[0.0, 0.25, 0.5, 0.75, 1.0])
        {
            PrismaParameters sound = plain(first);
            (sound.Sources[1].FactoryIdentifier, sound.Sources[1].Scan, sound.Sources[1].Position) = (second, 0.0, 0.02);
            sound.Morph = morph;
            levels.Add(20.0 * Math.Log10(level(render(sound, 1.6, (0.0, 57, 0.8f, 1.5)).Left, 0.4, 1.4)));
        }

        // Dazwischen nie lauter als beide Enden und kein Loch auf halbem Weg.
        string all = string.Join(" ", levels.Select(value => value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(levels.Max() < Math.Max(levels[0], levels[^1]) + 1.5, all);
        Assert.True(levels.Min() > Math.Min(levels[0], levels[^1]) - 1.5, all);
    }

    [Theory]
    [InlineData(PrismaMagnetTarget.Semitones)]
    [InlineData(PrismaMagnetTarget.Scale)]
    [InlineData(PrismaMagnetTarget.Chord)]
    public void Magnet_PullsEveryPartialOntoAnAllowedNote(PrismaMagnetTarget target)
    {
        PrismaParameters sound = plain("struck.plate");
        sound.MagnetTarget = target;
        PrismaSynthesizer synthesizer = new(sound) { SongScaleMask = 0b1010_1011_0101 };
        synthesizer.Prepare(SampleRate, BlockSize);
        foreach (int note in (int[])[57, 60, 64])
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        }

        for (int block = 0; block < 100; block++)
        {
            synthesizer.Render(new float[BlockSize], new float[BlockSize]);
        }

        int[] allowed = target switch { PrismaMagnetTarget.Chord => [9, 0, 4], PrismaMagnetTarget.Scale => [0, 2, 4, 5, 7, 9, 11], _ => [.. Enumerable.Range(0, 12)] };
        PrismaVoiceView[] voices = new PrismaVoiceView[8];
        float[] pitches = new float[8 * 64];
        float[] levels = new float[8 * 64];
        int count = synthesizer.CopyPartials(voices, pitches, levels, 64);
        Assert.Equal(3, count);
        for (int partial = 0; partial < 32; partial++)
        {
            double note = 69.0 + (12.0 * (pitches[partial] - Math.Log2(440.0)));
            double nearest = Math.Round(note);
            Assert.InRange(note - nearest, -0.03, 0.03);
            Assert.Contains((((int)nearest % 12) + 12) % 12, allowed);
        }
    }

    [Fact]
    public void Relief_CanBeVertical_AndDrawn()
    {
        PrismaParameters sound = plain("shape.saw");
        (sound.CutoffHz, sound.SlopeDecibels) = (1_000.0, 192.0);
        float[] steep = render(sound, 1.2, (0.0, 45, 0.8f, 1.1)).Left;
        Assert.True(magnitude(steep, 880.0, 0.3, 1.0) > 0.002);
        Assert.True(magnitude(steep, 1_760.0, 0.3, 1.0) < 1e-5);

        // Gezeichnet: nur unter 400 Hz etwas übrig lassen.
        sound = plain("shape.saw");
        sound.Relief = PrismaReliefType.Drawn;
        sound.DrawnRelief = [.. Enumerable.Range(0, PrismaParameters.ReliefPoints).Select(point => point < 12 ? 1.0 : 0.0)];
        float[] drawn = render(sound, 1.2, (0.0, 45, 0.8f, 1.1)).Left;
        Assert.True(magnitude(drawn, 220.0, 0.3, 1.0) > 0.005);
        Assert.True(magnitude(drawn, 880.0, 0.3, 1.0) < 1e-4);
        Assert.Equal(0.0, PrismaPreview.ReliefDecibels(sound, 100.0), 1.0);
    }

    [Fact]
    public void SoloPartial_PlaysOneToneOnly()
    {
        PrismaSynthesizer synthesizer = new(plain("shape.saw")) { SoloPartial = 2 };
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        float[] output = new float[SampleRate / BlockSize * BlockSize];
        for (int start = 0; start < output.Length; start += BlockSize)
        {
            synthesizer.Render(output.AsSpan(start, BlockSize), new float[BlockSize]);
        }

        double wanted = magnitude(output, 660.0, 0.3, 0.9);
        Assert.True(wanted > 0.005);
        Assert.True(magnitude(output, 220.0, 0.3, 0.9) < wanted * 0.001);
        Assert.True(magnitude(output, 440.0, 0.3, 0.9) < wanted * 0.001);
    }

    [Fact]
    public void Formant_KeepsTheToneColour_WhenPlayingHigher()
    {
        double ratio(double formant)
        {
            double[] centers = [.. ((int[])[45, 69]).Select(note =>
            {
                PrismaParameters sound = plain("voice.man");
                sound.Sources[0].Formant = formant;
                return centerOf(render(sound, 1.4, (0.0, note, 0.8f, 1.3)).Left, 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0));
            })];
            return centers[1] / centers[0];
        }

        double following = ratio(0.0);
        double kept = ratio(1.0);
        Assert.True(kept < following * 0.7, $"ohne {following:0.00}, mit {kept:0.00}");

        // Ein höherer Ton trifft die Vokalbänder an weniger Stellen: Ganz gleich kann der Schwerpunkt nicht bleiben.
        Assert.True(kept is > 0.6 and < 2.0, $"ohne {following:0.00}, mit {kept:0.00}");
    }

    [Fact]
    public void SameNoteInTheSong_SoundsTheSame_OnEveryPlayback()
    {
        PrismaParameters sound = PrismaPresets.Default.CreateParameters();
        Assert.Equal(renderAt(sound.Clone(), 12.0), renderAt(sound.Clone(), 12.0));
    }

    [Fact]
    public void Rendering_AllocatesNoMemory()
    {
        PrismaSynthesizer synthesizer = new(PrismaPresets.Default.CreateParameters());
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        playBlocks(synthesizer, left, right);
        long before = GC.GetAllocatedBytesForCurrentThread();
        playBlocks(synthesizer, left, right);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void LiveInput_IsHeard_CanBeFrozenAndCaptured()
    {
        PrismaParameters sound = plain("voice.choir");
        (sound.Sources[0].Kind, sound.Sources[0].Scan) = (PrismaSourceKind.Live, 0.0);
        LiveTone tone = new();
        PrismaSynthesizer synthesizer = new(sound) { VoiceInput = new VoiceInput { Signal = tone } };
        synthesizer.Prepare(SampleRate, BlockSize);
        Assert.True(synthesizer.UsesVoice);
        play(synthesizer, tone, 1.0);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.8f));
        float[] played = play(synthesizer, tone, 1.5);
        Assert.True(level(played, 0.3, 1.4) > 0.01, "Live-Eingang ist nicht zu hören");

        // Der Eingang singt A3 (220 Hz), gespielt wird E4: Die Teiltöne liegen auf der Taste.
        double wanted = magnitude(played, 440.0 * Math.Pow(2.0, -5.0 / 12.0), 0.5, 1.4);
        Assert.True(wanted > 3.0 * magnitude(played, 220.0, 0.5, 1.4), "nicht auf die Taste gestimmt");
        Assert.InRange(synthesizer.LiveNote, 56.7, 57.3);

        // Eingefroren: Der Eingang verstummt, der Klang spielt weiter.
        PrismaParameters frozen = sound.Clone();
        frozen.IsLiveFrozen = true;
        synthesizer.LoadParameters(PrismaSynthesizer.PrepareForPlaying(frozen));
        tone.IsSilent = true;
        Assert.True(level(play(synthesizer, tone, 1.5), 1.0, 1.4) > 0.01, "eingefroren verstummt");

        (float[] left, _, int rate) = synthesizer.CaptureLive(1.0);
        Assert.InRange(left.Length, rate * 9 / 10, rate * 11 / 10);
        Assert.Equal(57.0, new NebulaRecording("Live", left, null, rate).RootNote, 0.3);
    }

    [Fact]
    public void OwnRecording_TravelsWithTheProject_AndUndoStaysSmall()
    {
        float[] samples = AfNebulaCoreTests.Harmonics(196.0, 3.0);
        string identifier = EmbeddedAudio.Store(samples, null, SampleRate);
        (float[] stored, _, int rate) = EmbeddedAudio.Load(identifier)!.Value;
        Assert.Equal(SampleRate, rate);
        Assert.Equal(samples.Length, stored.Length);
        Assert.True(Enumerable.Range(0, samples.Length).All(index => Math.Abs(samples[index] - stored[index]) < 1.0 / 32_000));

        PrismaParameters sound = plain("voice.choir");
        (sound.Sources[0].Kind, sound.Sources[0].AudioIdentifier, sound.Sources[0].Name) = (PrismaSourceKind.Recording, identifier, "Eigene");
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition { InstrumentKind = InstrumentKind.Prisma, InstrumentData = PrismaSerializer.Encode(sound) });
        _ = InstrumentFactory.CreatePresetParameters(project.Tracks[0]);
        string memoryText = ProjectSerializer.ToJson(project);
        string fileText = ProjectSerializer.ToFileJson(project);
        Assert.True(memoryText.Length < 100_000, "Rückgängig-Schritte dürfen die Aufnahme nicht enthalten");
        Assert.True(fileText.Length > memoryText.Length + 50_000);
        Assert.True(fileText.Length < samples.Length * 2, "verlustfrei gepackt");

        ProjectDocument loaded = ProjectSerializer.FromJson(fileText);
        PrismaParameters again = (PrismaParameters)InstrumentFactory.CreatePresetParameters(loaded.Tracks[^1]);
        Assert.Equal(55.0, PrismaPreview.SpectrumOf(again.Sources[0])!.RootNote, 0.3);
        Assert.True(ProjectSerializer.ToJson(loaded).Length < 100_000);
        Assert.Equal(EmbeddedAudio.MaximumSeconds * 8_000, EmbeddedAudio.Load(EmbeddedAudio.Store(new float[70 * 8_000], null, 8_000))!.Value.Left.Length);
    }

    // Quelle A allein: ohne Relief, Fächer, Schwebung, Anstieg und Effekte.
    private static PrismaParameters plain(string? factory)
    {
        PrismaParameters sound = PrismaPresets.CreateNew();
        (sound.Morph, sound.CutoffHz, sound.Resonance, sound.KeyTracking, sound.Rise) = (0.0, 20_000.0, 0.0, 0.0, 0.0);
        (sound.Spread, sound.Wander, sound.Beating) = (0.0, 0.0, 0.0);
        (sound.Effects.Reverb.IsEnabled, sound.Effects.Delay.IsEnabled, sound.Effects.Chorus.IsEnabled) = (false, false, false);
        PrismaSourceSettings source = sound.Sources[0];
        (source.Noise, source.Strike) = (0.0, 0.0);
        if (factory is null)
        {
            (source.Kind, source.AudioIdentifier) = (PrismaSourceKind.Recording, EmbeddedAudio.Store(AfNebulaCoreTests.Harmonics(220.0, 3.0), null, SampleRate));
        }
        else
        {
            source.FactoryIdentifier = factory;
            source.Travel = PrismaFactorySpectra.Find(factory)!.IsDecaying ? PrismaTravel.Once : PrismaTravel.PingPong;
        }

        return sound;
    }

    private static float[] play(PrismaSynthesizer synthesizer, LiveTone tone, double seconds)
    {
        float[] output = new float[(int)(seconds * SampleRate) / BlockSize * BlockSize];
        for (int start = 0; start < output.Length; start += BlockSize)
        {
            synthesizer.BeginVoiceBlock(tone.Position);
            synthesizer.Render(output.AsSpan(start, BlockSize), new float[BlockSize]);
            tone.Position += BlockSize;
        }

        return output;
    }

    private static float[] renderAt(PrismaParameters sound, double startBeat)
    {
        PrismaSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.SetTransport(startBeat, true);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        float[] left = new float[SampleRate / 2 / BlockSize * BlockSize];
        for (int start = 0; start < left.Length; start += BlockSize)
        {
            synthesizer.Render(left.AsSpan(start, BlockSize), new float[BlockSize]);
        }

        return left;
    }

    private static void playBlocks(PrismaSynthesizer synthesizer, float[] left, float[] right)
    {
        for (int note = 48; note < 72; note += 3)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
            for (int block = 0; block < 8; block++)
            {
                synthesizer.Render(left, right);
            }

            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
        }
    }

    // Spielt Noten (Beginn, Taste, Anschlag, Länge in Sekunden) blockweise.
    private static (float[] Left, float[] Right) render(PrismaParameters sound, double seconds, params (double Start, int Note, float Velocity, double Length)[] notes)
    {
        PrismaSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[(int)(seconds * SampleRate)];
        float[] right = new float[left.Length];
        for (int start = 0; start < left.Length; start += BlockSize)
        {
            int count = Math.Min(BlockSize, left.Length - start);
            foreach ((double begin, int note, float velocity, double length) in notes)
            {
                int on = (int)(begin * SampleRate);
                int off = (int)((begin + length) * SampleRate);
                if (on >= start && on < start + count)
                {
                    synthesizer.HandleEvent(new MidiEvent(on - start, MidiEventType.NoteOn, note, velocity));
                }

                if (off >= start && off < start + count)
                {
                    synthesizer.HandleEvent(new MidiEvent(off - start, MidiEventType.NoteOff, note, 0f));
                }
            }

            synthesizer.Render(left.AsSpan(start, count), right.AsSpan(start, count));
        }

        return (left, right);
    }

    private static float peakOf(float[] samples) => samples.Max(MathF.Abs);

    private static double level(float[] samples, double from, double until)
    {
        ReadOnlySpan<float> part = samples.AsSpan((int)(from * SampleRate), (int)((until - from) * SampleRate));
        double sum = 0.0;
        foreach (float sample in part)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / part.Length);
    }

    private static double magnitude(float[] samples, double frequency, double from, double until)
    {
        int begin = (int)(from * SampleRate);
        int count = (int)((until - from) * SampleRate);
        (double real, double imaginary) = (0.0, 0.0);
        for (int frame = 0; frame < count; frame++)
        {
            double window = 0.5 - (0.5 * Math.Cos(Math.Tau * frame / count));
            (double sine, double cosine) = Math.SinCos(Math.Tau * frequency * frame / SampleRate);
            real += samples[begin + frame] * window * cosine;
            imaginary += samples[begin + frame] * window * sine;
        }

        return Math.Sqrt((real * real) + (imaginary * imaginary)) * 4.0 / count;
    }

    // Schwerpunkt der Obertöne eines Tons.
    private static double centerOf(float[] samples, double frequency)
    {
        (double weighted, double sum) = (0.0, 0.0);
        for (double harmonic = frequency; harmonic < 6_000.0; harmonic += frequency)
        {
            double power = Math.Pow(magnitude(samples, harmonic, 0.4, 1.2), 2.0);
            weighted += power * harmonic;
            sum += power;
        }

        return weighted / sum;
    }

    /// <summary>Ein gesungenes A3 als Live-Eingang.</summary>
    private sealed class LiveTone : ISidechainSignal
    {
        private readonly float[] _block = new float[BlockSize];

        /// <summary>Beginn des nächsten Blocks.</summary>
        public long Position { get; set; }

        /// <summary>Der Eingang schweigt.</summary>
        public bool IsSilent { get; set; }

        /// <inheritdoc />
        public bool TryGetBlock(long timelineSample, int frameCount, out ReadOnlySpan<float> leftChannel, out ReadOnlySpan<float> rightChannel)
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                double phase = (timelineSample + frame) * 220.0 / SampleRate;
                _block[frame] = IsSilent ? 0f : (float)((0.3 * Math.Sin(Math.Tau * phase)) + (0.15 * Math.Sin(Math.Tau * 2.0 * phase)) + (0.1 * Math.Sin(Math.Tau * 3.0 * phase)));
            }

            leftChannel = _block.AsSpan(0, frameCount);
            rightChannel = leftChannel;
            return true;
        }
    }
}
