using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF Vector, Klangkern: Stabilität, Tonhöhe, gleiche Lautstärke, Verschmelzen, Weg, Aufnahmen, Wiederholbarkeit und Speicherverbrauch.</summary>
public sealed class AfVectorCoreTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void ExtremeSettings_StayFinite_AndAudible()
    {
        List<string> failures = [];
        Random random = new(7);
        foreach (VectorBlend blend in Enum.GetValues<VectorBlend>())
        {
            for (int round = 0; round < 24; round++)
            {
                VectorParameters sound = VectorPresets.All[random.Next(64)].CreateParameters();
                (sound.Blend, sound.Sharpness, sound.Depth, sound.Unison, sound.Scatter) = (blend, random.NextDouble(), 1.0, 1 + random.Next(4), 1.0);
                (sound.Orbit.Size, sound.Orbit.RateHz) = (1.0, 20.0);
                foreach (VectorSourceSettings source in sound.Sources)
                {
                    (source.PitchSemitones, source.Phase, source.Space, source.FilterOffset) = (random.Next(-24, 25), random.NextDouble(), 1.0, (random.NextDouble() * 2.0) - 1.0);
                }

                int note = random.Next(12, 121);
                float peak = peakOf(render(sound, 1.0, (0.0, note, 1f, 0.9), (0.1, note + 7, 1f, 0.5)).Left);
                if (!float.IsFinite(peak) || peak is > 4f or < 1e-4f)
                {
                    failures.Add($"{blend}/{note}: {peak}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Theory]
    [InlineData("vector.compass-bass", 36)]
    [InlineData("vector.wanderer", 64)]
    [InlineData("vector.caravan", 57)]
    [InlineData("vector.frost-bell", 69)]
    [InlineData("vector.throat-song", 60)]
    public void Fundamental_MatchesTheKey(string presetIdentifier, int note)
    {
        VectorParameters sound = VectorPresets.FindByIdentifier(presetIdentifier)!.CreateParameters();
        (sound.Drift, sound.Unison, sound.ModWheelVibrato) = (0.0, 1, 0.0);
        float[] output = render(sound, 1.6, (0.0, note, 0.8f, 1.5)).Left;
        double frequency = 440.0 * Math.Pow(2.0, (note + sound.Sources[0].PitchSemitones - 69.0) / 12.0);
        (double strongest, double strongestCents) = (0.0, 0.0);
        for (double cents = -150.0; cents <= 150.0; cents += 5.0)
        {
            double found = magnitude(output, frequency * Math.Pow(2.0, cents / 1_200.0), 0.1, 1.4);
            (strongest, strongestCents) = found > strongest ? (found, cents) : (strongest, strongestCents);
        }

        Assert.InRange(strongestCents, -10.0, 10.0);
        Assert.True(strongest > 0.02 * level(output, 0.1, 1.4), "Grundton fehlt");
    }

    [Theory]
    [InlineData(VectorBlend.Mix)]
    [InlineData(VectorBlend.Merge)]
    [InlineData(VectorBlend.Modulate)]
    public void Loudness_StaysTheSame_EverywhereOnTheMap(VectorBlend blend)
    {
        // Das ist das Versprechen der Karte: Zwischen den Orten gibt es kein Loch.
        List<double> levels = [];
        for (int place = 0; place <= 8; place++)
        {
            VectorParameters sound = still(blend, place / 8.0);
            levels.Add(20.0 * Math.Log10(level(render(sound, 0.8, (0.0, 57, 0.8f, 0.75)).Left, 0.2, 0.7)));
        }

        Assert.True(levels.Max() - levels.Min() < 1.5, string.Join(" ", levels.Select(value => value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void Merging_MovesTheHarmonics_InsteadOfFadingThem()
    {
        // Zwei Quellen mit je einem starken Oberton: Beim Verschmelzen liegt der Klang in der Mitte dazwischen.
        VectorSpectrumEngine engine = new();
        VectorWave low = VectorWave.Get("test.low", WaveCustomTable.FromFrames("low", [harmonicWave(4)]));
        VectorWave high = VectorWave.Get("test.high", WaveCustomTable.FromFrames("high", [harmonicWave(20)]));
        VectorShare[] shares = [new() { Wave = low, Weight = 0.5f }, new() { Wave = high, Weight = 0.5f }];
        float[] table = new float[VectorSpectrumEngine.MaximumTable + VectorSpectrumEngine.GuardSamples];
        engine.Build(shares, 0, VectorBlend.Merge, 60, 1f, table);
        Assert.True(engine.Strengths[12] > 0.95f, engine.Strengths[12].ToString(System.Globalization.CultureInfo.InvariantCulture));
        engine.Build(shares, 0, VectorBlend.Mix, 60, 1f, table);
        Assert.True(engine.Strengths[12] < 0.01f);
        Assert.InRange(engine.Strengths[4], 0.65f, 0.75f);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(100)]
    [InlineData(511)]
    public void FastSynthesis_MatchesTheSumOfHarmonics(int harmonic)
    {
        VectorSpectrumEngine engine = new();
        VectorWave wave = VectorWave.Get("test.single" + harmonic, WaveCustomTable.FromFrames("single" + harmonic, [harmonicWave(harmonic)]));
        float[] table = new float[VectorSpectrumEngine.MaximumTable + VectorSpectrumEngine.GuardSamples];
        int length = engine.Build([new VectorShare { Wave = wave, Weight = 1f }], 0, VectorBlend.Mix, 511, 1f, table);
        for (int index = 0; index < length; index += 37)
        {
            Assert.Equal(Math.Sin(Math.Tau * harmonic * index / length), table[index + 1], 2);
        }
    }

    [Fact]
    public void Path_LeadsTheVoiceAcrossTheMap()
    {
        VectorParameters sound = new() { Drift = 0.0 };
        (sound.Path.Shape, sound.Path.DurationSeconds) = (VectorPathShape.Circle, 1.0);
        List<double> across = placesOf(sound, 1.0);
        Assert.True(across.Max() - across.Min() > 0.4);
        sound.Depth = 0.0;
        across = placesOf(sound, 1.0);
        Assert.True(across.Max() - across.Min() < 1e-6);
    }

    [Fact]
    public void Audition_HoldsTheNoteAtTheClickedPlace()
    {
        VectorSynthesizer synthesizer = new(new VectorParameters());
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.AuditionAt(0.9, 0.2);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        VectorTraveller[] travellers = new VectorTraveller[VectorSynthesizer.MaximumVoices];
        for (int block = 0; block < 40; block++)
        {
            synthesizer.Render(new float[BlockSize], new float[BlockSize]);
        }

        Assert.Equal(1, synthesizer.CopyStage(travellers, [], []));
        Assert.Equal(0.9f, travellers[0].X, 3);
        Assert.Equal(0.2f, travellers[0].Y, 3);
    }

    [Fact]
    public void Recording_PlaysAtTheKey_AndMissingFilesAreReported()
    {
        string path = Path.Combine(Path.GetTempPath(), $"afvector-{Guid.NewGuid():N}.wav");
        try
        {
            float[] tone = new float[SampleRate];
            for (int index = 0; index < tone.Length; index++)
            {
                tone[index] = (float)(0.3 * Math.Sin(Math.Tau * 440.0 * index / SampleRate));
            }

            writeWave(path, tone);
            VectorParameters sound = still(VectorBlend.Merge, 0.0);
            sound.Sources[1].IsEnabled = false;
            (sound.Sources[0].Kind, sound.Sources[0].FilePath, sound.Sources[0].RootNote) = (VectorSourceKind.Recording, path, 69);
            sound.Width = 0.0;

            // Zwei Sekunden aus einer Sekunde Aufnahme: Die Schleife trägt, und die Tonhöhe folgt der Taste.
            float[] output = render(sound, 2.0, (0.0, 81, 0.8f, 1.95)).Left;
            Assert.True(magnitude(output, 880.0, 1.0, 1.8) > 10.0 * magnitude(output, 440.0, 1.0, 1.8));
            Assert.InRange(level(output, 1.4, 1.8) / level(output, 0.1, 0.3), 0.8, 1.25);
            Assert.Equal(0, new VectorSynthesizer(sound).MissingFileCount);
            sound.Sources[0].FilePath = path + ".fehlt";
            Assert.Equal(1, new VectorSynthesizer(sound).MissingFileCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SameSongPosition_SoundsTheSame_AndOtherPositionsVary()
    {
        VectorParameters sound = new() { Drift = 1.0 };
        float[] first = renderAt(sound, 4.0);
        Assert.Equal(first, renderAt(sound, 4.0));
        Assert.NotEqual(first, renderAt(sound, 5.0));
    }

    [Fact]
    public void Playing_AllocatesNothing()
    {
        VectorParameters sound = VectorPresets.Default.CreateParameters();
        sound.Unison = 2;
        sound.Blend = VectorBlend.Modulate;
        VectorSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        playBlocks(synthesizer, left, right);
        long before = GC.GetAllocatedBytesForCurrentThread();
        playBlocks(synthesizer, left, right);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void AllNotesReleased_BecomeSilent_AndFreeTheirVoices()
    {
        VectorSynthesizer synthesizer = new(new VectorParameters());
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        playBlocks(synthesizer, left, right);
        for (int block = 0; block < SampleRate * 8 / BlockSize; block++)
        {
            Array.Clear(left);
            Array.Clear(right);
            synthesizer.Render(left, right);
        }

        Assert.Equal(0, synthesizer.ActiveVoiceCount);
        Assert.True(peakOf(left) < 1e-4f);
    }

    [Fact]
    public void Stage_ShowsNotesSharesAndHarmonics()
    {
        VectorSynthesizer synthesizer = new(VectorPresets.Default.CreateParameters());
        synthesizer.Prepare(SampleRate, BlockSize);
        foreach (int note in (int[])[48, 60, 67])
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        }

        for (int block = 0; block < 60; block++)
        {
            synthesizer.Render(new float[BlockSize], new float[BlockSize]);
        }

        VectorTraveller[] travellers = new VectorTraveller[VectorSynthesizer.MaximumVoices];
        float[] weights = new float[VectorParameters.SourceCount];
        float[] harmonics = new float[VectorSynthesizer.StageHarmonics];
        Assert.Equal(3, synthesizer.CopyStage(travellers, weights, harmonics));
        Assert.Equal(3, travellers.Take(3).Select(traveller => traveller.Identity).Distinct().Count());
        Assert.Equal(1f, weights.Sum(), 3);
        Assert.Contains(harmonics, strength => strength > 0.05f);
    }

    [Fact]
    public void Serializer_KeepsEverySetting_AndRejectsForeignText()
    {
        VectorParameters sound = VectorPresets.Default.CreateParameters();
        sound.Name = "Eigen";
        sound.Sources[2].X = 0.123;
        sound.Path.Points = [new VectorPoint(0.1, 0.2), new VectorPoint(0.8, 0.9)];
        sound.MorphCorners[2] = VectorPresets.All[5].CreateParameters();
        string text = VectorSerializer.Encode(sound);
        VectorParameters loaded = VectorSerializer.TryDecode(text)!;
        Assert.Equal(text, VectorSerializer.Encode(loaded));
        Assert.Equal(0.123, loaded.Sources[2].X);
        Assert.Equal(new VectorPoint(0.8, 0.9), loaded.Path.Points[1]);
        Assert.NotNull(loaded.MorphCorners[2]);
        Assert.Null(VectorSerializer.TryDecode("afsaw1:abc"));
        Assert.Null(VectorSerializer.TryDecode(VectorSerializer.Prefix + "kein gültiger Inhalt"));
        Assert.Null(VectorSerializer.TryDecode(null));
    }

    // Zwei Quellen links und rechts, die Note steht still dazwischen.
    private static VectorParameters still(VectorBlend blend, double place)
    {
        VectorParameters sound = new() { Blend = blend, Drift = 0.0, Depth = 0.0, CenterX = place };
        foreach (VectorSourceSettings source in sound.Sources)
        {
            source.IsEnabled = false;
        }

        (sound.Sources[0].IsEnabled, sound.Sources[0].X, sound.Sources[0].Y, sound.Sources[0].TableIdentifier, sound.Sources[0].Position) = (true, 0.0, 0.5, "analog.basic", 0.66);
        (sound.Sources[1].IsEnabled, sound.Sources[1].X, sound.Sources[1].Y, sound.Sources[1].TableIdentifier, sound.Sources[1].Position) = (true, 1.0, 0.5, "vocal.choir", 0.2);
        sound.Filter.IsEnabled = false;
        sound.Effects.Reverb.IsEnabled = false;
        return sound;
    }

    private static float[] harmonicWave(int harmonic)
        => [.. Enumerable.Range(0, Wavetable.FrameSize).Select(index => (float)Math.Sin(Math.Tau * harmonic * index / Wavetable.FrameSize))];

    private static List<double> placesOf(VectorParameters sound, double seconds)
    {
        VectorSynthesizer synthesizer = new(sound.Clone());
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        List<double> places = [];
        VectorTraveller[] travellers = new VectorTraveller[VectorSynthesizer.MaximumVoices];
        for (int block = 0; block < seconds * SampleRate / BlockSize; block++)
        {
            synthesizer.Render(new float[BlockSize], new float[BlockSize]);
            synthesizer.CopyStage(travellers, [], []);
            places.Add(travellers[0].X);
        }

        return places;
    }

    // 16 Bit, mono.
    private static void writeWave(string path, float[] samples)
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
            writer.Write((short)(sample * 32_767f));
        }
    }

    private static float[] renderAt(VectorParameters sound, double startBeat)
    {
        VectorSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.SetTransport(startBeat, true);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        float[] left = new float[SampleRate / 4 / BlockSize * BlockSize];
        float[] right = new float[left.Length];
        for (int start = 0; start < left.Length; start += BlockSize)
        {
            synthesizer.Render(left.AsSpan(start, BlockSize), right.AsSpan(start, BlockSize));
        }

        return left;
    }

    private static void playBlocks(VectorSynthesizer synthesizer, float[] left, float[] right)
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
    private static (float[] Left, float[] Right) render(VectorParameters sound, double seconds, params (double Start, int Note, float Velocity, double Length)[] notes)
    {
        VectorSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, BlockSize);
        float[] left = new float[(int)(seconds * SampleRate)];
        float[] right = new float[left.Length];
        for (int start = 0; start < left.Length; start += BlockSize)
        {
            int count = Math.Min(BlockSize, left.Length - start);
            foreach ((double noteStart, int note, float velocity, double length) in notes)
            {
                int onset = (int)(noteStart * SampleRate);
                int release = (int)((noteStart + length) * SampleRate);
                if (onset >= start && onset < start + count)
                {
                    synthesizer.HandleEvent(new MidiEvent(onset - start, MidiEventType.NoteOn, note, velocity));
                }

                if (release >= start && release < start + count)
                {
                    synthesizer.HandleEvent(new MidiEvent(release - start, MidiEventType.NoteOff, note, 0f));
                }
            }

            synthesizer.Render(left.AsSpan(start, count), right.AsSpan(start, count));
        }

        return (left, right);
    }

    private static float peakOf(float[] samples)
    {
        float peak = 0f;
        foreach (float sample in samples)
        {
            if (!float.IsFinite(sample))
            {
                return float.NaN;
            }

            peak = Math.Max(peak, Math.Abs(sample));
        }

        return peak;
    }

    private static double level(float[] samples, double fromSeconds, double toSeconds)
    {
        ReadOnlySpan<float> window = samples.AsSpan((int)(fromSeconds * SampleRate), (int)((toSeconds - fromSeconds) * SampleRate));
        double sum = 0.0;
        foreach (float sample in window)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / window.Length);
    }

    // Stärke einer Frequenz im Ausschnitt (Hann-Fenster).
    private static double magnitude(float[] samples, double frequency, double fromSeconds, double toSeconds)
    {
        int first = (int)(fromSeconds * SampleRate);
        int count = (int)((toSeconds - fromSeconds) * SampleRate);
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = 0; index < count; index++)
        {
            double weighted = samples[first + index] * (0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / count)));
            (double sine, double cosine) = Math.SinCos(2.0 * Math.PI * frequency * index / SampleRate);
            real += weighted * cosine;
            imaginary += weighted * sine;
        }

        return Math.Sqrt((real * real) + (imaginary * imaginary)) * 4.0 / count;
    }
}
