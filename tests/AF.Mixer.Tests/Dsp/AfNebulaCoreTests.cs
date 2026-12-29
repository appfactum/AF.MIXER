using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>
/// AF Nebula, Klangkern: Stabilität, Tonhöhe, gleiche Lautstärke bei jeder Dichte, Formant, Wiederholbarkeit, Live-Eingang,
/// Speicherverbrauch und das Mitspeichern eigener Aufnahmen.
/// </summary>
public sealed class AfNebulaCoreTests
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
            NebulaParameters sound = NebulaPresets.All[random.Next(64)].CreateParameters();
            sound.Order = (NebulaOrder)(round % 2);
            (sound.Unison, sound.Scatter) = (1 + random.Next(4), 1.0);
            foreach (NebulaCloudSettings cloud in sound.Clouds)
            {
                (cloud.IsEnabled, cloud.SizeMilliseconds, cloud.Density) = (true, 5.0 * Math.Pow(200.0, random.NextDouble()), Math.Pow(250.0, random.NextDouble()));
                (cloud.Tuning, cloud.Flow, cloud.Travel) = ((NebulaTuning)random.Next(3), (NebulaFlow)random.Next(3), (NebulaTravel)random.Next(3));
                (cloud.Position, cloud.Spray, cloud.Scan, cloud.Reverse) = (random.NextDouble(), 1.0, (random.NextDouble() * 4.0) - 2.0, 0.5);
                (cloud.Softness, cloud.Tilt, cloud.PitchSemitones) = (random.NextDouble(), (random.NextDouble() * 2.0) - 1.0, random.Next(-36, 37));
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
    [InlineData("voice.choir", NebulaTuning.InPhase, 57)]
    [InlineData("voice.choir", NebulaTuning.Tuned, 64)]
    [InlineData("", NebulaTuning.InPhase, 50)]
    [InlineData("", NebulaTuning.InPhase, 69)]
    [InlineData("", NebulaTuning.Tuned, 60)]
    public void Fundamental_MatchesTheKey(string recording, NebulaTuning tuning, int note)
    {
        // Ohne Werksaufnahme: ein Ton, der um einen halben Halbton schwankt. Gestimmt muss er gerade klingen.
        NebulaParameters sound = steady(recording.Length > 0 ? recording : null, tuning);
        float[] output = render(sound, 1.8, (0.0, note, 0.8f, 1.7)).Left;
        double frequency = 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0);
        (double strongest, double weighted, double sum) = (0.0, 0.0, 0.0);
        for (double cents = -120.0; cents <= 120.0; cents += 3.0)
        {
            // Schwerpunkt statt Spitze: Viele freie Körner löschen sich an einzelnen Stellen zufällig aus.
            double found = magnitude(output, frequency * Math.Pow(2.0, cents / 1_200.0), 0.4, 1.6);
            strongest = Math.Max(strongest, found);
            weighted += found * found * cents;
            sum += found * found;
        }

        Assert.InRange(weighted / sum, -10.0, 10.0);
        Assert.True(strongest > 0.03 * level(output, 0.4, 1.6), "Grundton fehlt");
    }

    [Fact]
    public void Loudness_StaysTheSame_FromThinToDense()
    {
        List<double> levels = [];
        foreach (double density in (double[])[20.0, 40.0, 80.0, 160.0, 250.0])
        {
            NebulaParameters sound = steady("voice.choir", NebulaTuning.Tuned);
            (sound.Clouds[0].Density, sound.Clouds[0].SizeMilliseconds, sound.Clouds[0].Spray) = (density, 180.0, 0.4);
            levels.Add(20.0 * Math.Log10(level(render(sound, 3.0, (0.0, 57, 0.8f, 2.9)).Left, 0.5, 2.8)));
        }

        Assert.True(levels.Max() - levels.Min() < 4.0, string.Join(" ", levels.Select(value => value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void Formant_KeepsTheToneColour_WhenPlayingHigher()
    {
        double ratio(double formant)
        {
            double[] centers = [.. ((int[])[50, 69]).Select(note =>
            {
                NebulaParameters sound = steady("voice.choir", NebulaTuning.InPhase);
                sound.Clouds[0].Formant = formant;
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
        NebulaParameters sound = NebulaPresets.Default.CreateParameters();
        Assert.Equal(renderAt(sound.Clone(), 12.0), renderAt(sound.Clone(), 12.0));
        Assert.NotEqual(renderAt(sound.Clone(), 12.0), renderAt(sound.Clone(), 13.0));
    }

    [Theory]
    [InlineData("strings.cello")]
    [InlineData("strings.violin")]
    [InlineData("winds.clarinet")]
    [InlineData("winds.organ")]
    [InlineData("voice.choir")]
    public void RealInstruments_ComeFromTheSoundBank_InTuneAndWithoutGaps(string identifier)
    {
        NebulaFactoryRecording recipe = NebulaFactoryRecordings.Find(identifier)!;
        (float[] left, float[] right) = recipe.Render();
        NebulaRecording recording = new(identifier, left, right, SampleRate, recipe.RootFrequency);
        double[] cents = [.. Enumerable.Range(1, 40).Select(step => 1_200.0 * Math.Log2(recording.FrequencyAt(step * SampleRate / 5.0) / recipe.RootFrequency))];
        Assert.InRange(cents.Average(), -8.0, 8.0);
        double[] levels = [.. Enumerable.Range(1, 16).Select(step => 20.0 * Math.Log10(level(left, step * 0.5, (step * 0.5) + 0.3)))];
        Assert.True(levels.Max() - levels.Min() < 14.0, string.Join(" ", levels.Select(value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void Rendering_AllocatesNoMemory()
    {
        NebulaSynthesizer synthesizer = new(NebulaPresets.Default.CreateParameters());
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
        NebulaParameters sound = steady("voice.choir", NebulaTuning.Tuned);
        (sound.Clouds[0].Source, sound.Clouds[0].Position, sound.Clouds[0].Spray) = (NebulaSourceKind.Live, 0.02, 0.05);
        LiveTone tone = new();
        NebulaSynthesizer synthesizer = new(sound) { VoiceInput = new VoiceInput { Signal = tone } };
        synthesizer.Prepare(SampleRate, BlockSize);
        Assert.True(synthesizer.UsesVoice);
        play(synthesizer, tone, 1.0);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.8f));
        float[] played = play(synthesizer, tone, 1.5);
        Assert.True(level(played, 0.3, 1.4) > 0.01, "Live-Eingang ist nicht zu hören");

        // Der Eingang singt A3 (220 Hz), gespielt wird E4: Der gestimmte Ton liegt auf der Taste.
        double wanted = magnitude(played, 440.0 * Math.Pow(2.0, -5.0 / 12.0), 0.5, 1.4);
        Assert.True(wanted > 3.0 * magnitude(played, 220.0, 0.5, 1.4), "nicht auf die Taste gestimmt");
        Assert.InRange(synthesizer.LiveNote, 56.7, 57.3);
        float[] peaks = new float[64];
        synthesizer.CopyLiveWaveform(peaks);
        Assert.True(peaks[2] > 0.1f);

        // Eingefroren: Der Eingang verstummt, der Klang spielt weiter.
        NebulaParameters frozen = sound.Clone();
        frozen.IsLiveFrozen = true;
        synthesizer.LoadParameters(NebulaSynthesizer.PrepareForPlaying(frozen));
        tone.IsSilent = true;
        Assert.True(level(play(synthesizer, tone, 1.5), 1.0, 1.4) > 0.01, "eingefroren verstummt");

        (float[] left, _, int rate) = synthesizer.CaptureLive(1.0);
        Assert.InRange(left.Length, rate * 9 / 10, rate * 11 / 10);
        Assert.Equal(57.0, new NebulaRecording("Live", left, null, rate).RootNote, 0.3);
    }

    [Fact]
    public void OwnRecording_TravelsWithTheProject_AndUndoStaysSmall()
    {
        float[] samples = Harmonics(196.0, 3.0);
        string identifier = EmbeddedAudio.Store(samples, null, SampleRate);
        (float[] stored, _, int rate) = EmbeddedAudio.Load(identifier)!.Value;
        Assert.Equal(SampleRate, rate);
        Assert.Equal(samples.Length, stored.Length);
        Assert.True(Enumerable.Range(0, samples.Length).All(index => Math.Abs(samples[index] - stored[index]) < 1.0 / 32_000));

        NebulaParameters sound = steady("voice.choir", NebulaTuning.Tuned);
        (sound.Clouds[0].Source, sound.Clouds[0].AudioIdentifier, sound.Clouds[0].Name) = (NebulaSourceKind.Recording, identifier, "Eigene");
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition { InstrumentKind = InstrumentKind.Nebula, InstrumentData = NebulaSerializer.Encode(sound) });
        _ = InstrumentFactory.CreatePresetParameters(project.Tracks[0]);
        string memoryText = ProjectSerializer.ToJson(project);
        string fileText = ProjectSerializer.ToFileJson(project);
        Assert.True(memoryText.Length < 100_000, "Rückgängig-Schritte dürfen die Aufnahme nicht enthalten");
        Assert.True(fileText.Length > memoryText.Length + 50_000);
        Assert.True(fileText.Length < samples.Length * 2, "verlustfrei gepackt");

        ProjectDocument loaded = ProjectSerializer.FromJson(fileText);
        NebulaParameters again = (NebulaParameters)InstrumentFactory.CreatePresetParameters(loaded.Tracks[^1]);
        Assert.Equal(55.0, NebulaPreview.RecordingOf(again.Clouds[0])!.RootNote, 0.3);
        Assert.True(ProjectSerializer.ToJson(loaded).Length < 100_000);
        Assert.Equal(EmbeddedAudio.MaximumSeconds * 8_000, EmbeddedAudio.Load(EmbeddedAudio.Store(new float[70 * 8_000], null, 8_000))!.Value.Left.Length);
    }

    /// <summary>Schreibt eine einkanalige WAV-Datei mit 16 Bit.</summary>
    internal static void WriteWave(string path, float[] samples)
    {
        using BinaryWriter writer = new(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + (samples.Length * 2));
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples.Length * 2);
        foreach (float sample in samples)
        {
            writer.Write((short)(sample * 32_000f));
        }
    }

    /// <summary>Ton mit acht Obertönen, der um einen Viertelton schwankt.</summary>
    internal static float[] Harmonics(double frequency, double seconds)
    {
        float[] samples = new float[(int)(seconds * SampleRate)];
        double phase = 0.0;
        for (int frame = 0; frame < samples.Length; frame++)
        {
            phase += frequency * Math.Pow(2.0, 0.25 / 12.0 * Math.Sin(frame * Math.Tau * 1.3 / SampleRate)) / SampleRate;
            double sum = 0.0;
            for (int harmonic = 1; harmonic <= 8; harmonic++)
            {
                sum += Math.Sin(Math.Tau * harmonic * phase) / harmonic;
            }

            samples[frame] = (float)(sum * 0.35);
        }

        return samples;
    }

    // Eine Wolke ohne jede Streuung, ohne Filter und Effekte.
    private static NebulaParameters steady(string? factory, NebulaTuning tuning)
    {
        NebulaParameters sound = NebulaPresets.CreateNew();
        sound.Filter.IsEnabled = false;
        (sound.Effects.Reverb.IsEnabled, sound.Effects.Delay.IsEnabled, sound.Effects.Chorus.IsEnabled) = (false, false, false);
        NebulaCloudSettings cloud = sound.Clouds[0];
        (cloud.Tuning, cloud.Tracking, cloud.KeyTracking, cloud.Core, cloud.Formant) = (tuning, 1.0, 1.0, 0.0, 0.0);
        (cloud.IntervalChance, cloud.DetuneCents, cloud.Reverse, cloud.LevelScatter, cloud.FilterScatter) = (0.0, 0.0, 0.0, 0.0, 0.0);
        (cloud.Position, cloud.Spray, cloud.Scan, cloud.NoteOffset) = (0.4, 0.15, 0.0, 0.0);
        if (factory is null)
        {
            (cloud.Source, cloud.AudioIdentifier) = (NebulaSourceKind.Recording, EmbeddedAudio.Store(Harmonics(220.0, 3.0), null, SampleRate));
        }
        else
        {
            cloud.FactoryIdentifier = factory;
        }

        return sound;
    }

    private static float[] play(NebulaSynthesizer synthesizer, LiveTone tone, double seconds)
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

    private static float[] renderAt(NebulaParameters sound, double startBeat)
    {
        NebulaSynthesizer synthesizer = new(sound);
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

    private static void playBlocks(NebulaSynthesizer synthesizer, float[] left, float[] right)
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
    private static (float[] Left, float[] Right) render(NebulaParameters sound, double seconds, params (double Start, int Note, float Velocity, double Length)[] notes)
    {
        NebulaSynthesizer synthesizer = new(sound);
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
