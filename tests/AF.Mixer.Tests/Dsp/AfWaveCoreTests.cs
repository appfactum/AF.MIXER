using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Wavetable-Kern von AF Wave (Etappe W1): Tabellen, bandbegrenzte Stufen, Oszillatoren, Unison, Import.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfWaveCoreTests
{
    private const double SampleRate = 48_000.0;
    private const int AnalysisSize = 16_384;

    [Fact]
    public void BandLimitedLevels_KeepOnlyTheAllowedHarmonics()
    {
        Wavetable table = WavetableLibrary.Get("analog.basic");
        Assert.True(table.IsBandLimited);
        Assert.Equal(64, table.FrameCount);
        Assert.Equal(1023, Wavetable.HarmonicLimit(0));
        Assert.Equal(512, Wavetable.HarmonicLimit(2));
        Assert.Equal(1, Wavetable.HarmonicLimit(Wavetable.LevelCount - 1));

        // Säge (Welle 42): Stufe 10 enthält genau die Obertöne bis zur Grenze.
        float[] levels = table.LevelsOf(42)!;
        int limit = Wavetable.HarmonicLimit(10);
        double[] spectrum = HarmonicSpectrum(levels.AsSpan(10 * Wavetable.LevelStride, Wavetable.FrameSize));
        Assert.True(spectrum[limit] > 1e-3, "highest allowed harmonic present");
        for (int harmonic = limit + 1; harmonic < spectrum.Length; harmonic++)
        {
            Assert.True(spectrum[harmonic] < 1e-6, $"harmonic {harmonic} above the limit");
        }
    }

    [Fact]
    public void SawAt4Kilohertz_HasNoAudibleAliasing()
    {
        // Frequenz genau auf einem Analyse-Bin: alle Anteile liegen auf ganzen Bins (Rechteckfenster genügt).
        double frequency = 1_365.0 * SampleRate / AnalysisSize;
        float[] left = RenderOscillator("analog.basic", 42.0 / 63.0, frequency, AnalysisSize);
        double[] magnitudes = Magnitudes(left);
        double fullScale = magnitudes.Max();
        double worst = 0.0;
        for (int bin = 1; bin < magnitudes.Length; bin++)
        {
            bool isHarmonic = bin % 1_365 == 0;
            if (!isHarmonic)
            {
                worst = Math.Max(worst, magnitudes[bin]);
            }
        }

        double worstDb = 20.0 * Math.Log10(Math.Max(worst, 1e-15) / Math.Max(fullScale, 1e-15));
        Assert.True(worstDb < -90.0, $"aliasing {worstDb:F1} dB");
    }

    [Fact]
    public void FactoryTables_ArePeriodicAtThePlayedPitch()
    {
        double frequency = 150.0 * SampleRate / AnalysisSize;
        foreach (WavetableInfo info in WavetableFactoryTables.All)
        {
            float[] left = RenderOscillator(info.Identifier, 0.5, frequency, AnalysisSize);
            double[] magnitudes = Magnitudes(left);
            double total = 0.0;
            double onHarmonics = 0.0;
            for (int bin = 1; bin < magnitudes.Length; bin++)
            {
                double energy = magnitudes[bin] * magnitudes[bin];
                total += energy;
                if (bin % 150 == 0)
                {
                    onHarmonics += energy;
                }
            }

            // Alle Energie auf Vielfachen des Grundtons: Tonhöhe exakt (weit besser als ±1 Cent).
            Assert.True(onHarmonics / total > 0.999_999, $"{info.Identifier}: {onHarmonics / total}");
        }
    }

    [Fact]
    public void LevelBoundary_IsContinuous()
    {
        // Knapp unter und knapp über einer Stufengrenze klingt der Oszillator gleich (keine hörbare Stufe beim Gleiten).
        foreach (double boundary in (double[])[8.0, 11.0, 14.0])
        {
            double below = Math.Pow(2.0, (boundary - 0.00001) / 2.0) * SampleRate / Wavetable.FrameSize;
            double above = Math.Pow(2.0, (boundary + 0.00001) / 2.0) * SampleRate / Wavetable.FrameSize;
            float[] first = RenderOscillator("analog.basic", 42.0 / 63.0, below, 64, randomPhase: false);
            float[] second = RenderOscillator("analog.basic", 42.0 / 63.0, above, 64, randomPhase: false);
            double difference = Math.Sqrt(first.Zip(second, (a, b) => (double)(a - b) * (a - b)).Average());
            double level = Math.Sqrt(first.Average(value => (double)value * value));
            Assert.True(20.0 * Math.Log10(difference / level) < -60.0, $"boundary {boundary}: {20.0 * Math.Log10(difference / level):F1} dB");
        }
    }

    [Fact]
    public void PositionSweepThrough64Waves_DoesNotOvershoot()
    {
        Wavetable table = WavetableLibrary.Get("analog.basic");
        WaveOscillator oscillator = new();
        WaveOscillatorSettings settings = new() { PhaseMode = WavePhaseMode.Fixed };
        oscillator.Configure(settings, 1.0);
        uint seed = 1;
        oscillator.Start(settings, ref seed);
        int total = (int)(0.1 * SampleRate);
        float[] left = new float[total];
        float[] right = new float[total];
        for (int start = 0; start < total; start += 32)
        {
            int count = Math.Min(32, total - start);
            oscillator.Render(table, left.AsSpan(start, count), right.AsSpan(start, count), 220.0, SampleRate,
                (double)start / total, (double)(start + count) / total, 0.0, isStepped: false, 1f);
        }

        double staticPeak = 0.0;
        for (int frame = 0; frame < table.FrameCount; frame++)
        {
            float[] frameRender = RenderOscillator("analog.basic", frame / 63.0, 220.0, 512, randomPhase: false);
            staticPeak = Math.Max(staticPeak, frameRender.Max(Math.Abs));
        }

        Assert.True(left.Max(Math.Abs) <= staticPeak * 1.02, $"{left.Max(Math.Abs)} vs {staticPeak}");
        // Kein Knacken: größter Sprung zwischen zwei Samples wie bei einer ruhigen Säge dieser Tonhöhe.
        double largestStep = Enumerable.Range(1, total - 1).Max(index => Math.Abs(left[index] - left[index - 1]));
        Assert.True(largestStep < staticPeak * 2.2, largestStep.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Unison_IsWideAndKeepsItsLevel()
    {
        float[] single = RenderWithUnison(1, out float[] singleRight);
        float[] seven = RenderWithUnison(7, out float[] sevenRight);
        double singleLevel = Rms(single) + Rms(singleRight);
        double sevenLevel = Rms(seven) + Rms(sevenRight);
        Assert.InRange(20.0 * Math.Log10(sevenLevel / singleLevel), -3.0, 3.0);
        Assert.True(Correlation(single, singleRight) > 0.999, "single voice is centered");
        Assert.True(Correlation(seven, sevenRight) < 0.9, "unison is wide");
    }

    [Fact]
    public void Synthesizer_RendersDeterministically_AndRespectsTheVoiceLimit()
    {
        WaveParameters parameters = WavePresets.FindByIdentifier("wave.wide-saw")!.CreateParameters();
        parameters.VoiceCount = 8;
        float[] first = RenderNotes(parameters, [48, 52, 55, 59, 60, 62, 64, 67, 69, 71], out int activeVoices);
        float[] second = RenderNotes(parameters, [48, 52, 55, 59, 60, 62, 64, 67, 69, 71], out _);
        Assert.Equal(first, second);
        Assert.Equal(8, activeVoices);
        Assert.True(first.Max(Math.Abs) is > 0.01f and < 1f);
    }

    [Fact]
    public void Serializer_RoundTripsIncludingCustomTables()
    {
        WaveParameters parameters = WavePresets.FindByIdentifier("wave.pwm-strings")!.CreateParameters();
        parameters.Oscillators[2].CustomTable = WaveCustomTable.FromFrames("Test", [WavetableFactoryTables.Saw(), WavetableFactoryTables.Square()]);
        parameters.Name = "Mine";
        WaveParameters decoded = WaveSerializer.TryDecode(WaveSerializer.Encode(parameters))!;
        Assert.Equal("Mine", decoded.Name);
        Assert.Equal(parameters.Oscillators[0].UnisonVoices, decoded.Oscillators[0].UnisonVoices);
        Assert.Equal(2, decoded.Oscillators[2].CustomTable!.FrameCount);
        Assert.True(decoded.Oscillators[2].Table.StartsWith("user:", StringComparison.Ordinal));
        Wavetable table = WavetableLibrary.Get(decoded.Oscillators[2].Table, decoded.Oscillators[2].CustomTable);
        Assert.Equal(2, table.FrameCount);
        Assert.Null(WaveSerializer.TryDecode("afwave1:{broken"));
    }

    [Fact]
    public void WaveImport_ReadsSerumFrameLengthAndDefaultsTo2048()
    {
        string directory = Path.Combine(Path.GetTempPath(), "afmixer-wave-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string serum = Path.Combine(directory, "serum.wav");
            File.WriteAllBytes(serum, WaveBytes(8 * 1_024, "<!>1024 01000000 wavetable (www.xferrecords.com)"));
            WaveCustomTable serumTable = WavetableLibrary.ImportWave(serum);
            Assert.Equal(8, serumTable.FrameCount);

            string plain = Path.Combine(directory, "plain.wav");
            File.WriteAllBytes(plain, WaveBytes(5 * 2_048, null));
            Assert.Equal(5, WavetableLibrary.ImportWave(plain).FrameCount);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FromAudio_FindsThePeriodOfAVoice()
    {
        float[] samples = new float[48_000];
        for (int index = 0; index < samples.Length; index++)
        {
            double phase = index * 220.0 / SampleRate;
            samples[index] = (float)(Math.Sin(2.0 * Math.PI * phase) + (0.3 * Math.Sin(4.0 * Math.PI * phase)));
        }

        WaveCustomTable table = WavetableLibrary.FromAudio("Voice", samples, 48_000, 16);
        Assert.Equal(16, table.FrameCount);
        Wavetable built = new("test", table.DecodeFrames());
        double[] harmonics = built.HarmonicMagnitudes(0, 4);
        Assert.True(harmonics[0] > harmonics[2] * 20.0, "fundamental dominates");
        Assert.True(harmonics[1] > harmonics[2] * 5.0, "second harmonic present");
    }

    [Fact]
    public void Engine_CreatesAfWave_AndAppliesMacros()
    {
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Wavetable, PresetIdentifier = WavePresets.DefaultIdentifier };
        Assert.True(InstrumentFactory.CreateForTrack(track) is WavetableSynthesizer);
        track.InstrumentMacros["width"] = 150.0;
        track.InstrumentMacros["wave"] = 20.0;
        WaveParameters parameters = (WaveParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(1.5, parameters.WidthScale, 6);
        Assert.Equal(0.2, parameters.PositionOffset, 6);
        Assert.Equal(150.0, InstrumentMacros.CurrentValue(track, "width"), 6);
        Assert.Contains(InstrumentCatalog.Kinds, info => info.Kind == InstrumentKind.Wavetable);
        Assert.Equal("AF Wave", InstrumentCatalog.Info(InstrumentKind.Wavetable).Name.German);
    }

    [Fact]
    public void EightVoicesThreeOscillators_StayWithinTheCpuBudget()
    {
        WaveParameters parameters = new();
        for (int index = 0; index < 3; index++)
        {
            WavePresets.Osc(parameters, index, "analog.basic", 0.3 * index, 0.5);
        }

        WavetableSynthesizer synthesizer = new(parameters);
        synthesizer.Prepare(SampleRate, 256);
        foreach (int note in (int[])[48, 52, 55, 59, 60, 64, 67, 71])
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        }

        float[] left = new float[256];
        float[] right = new float[256];
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int block = 0; block < SampleRate / 256; block++)
            {
                synthesizer.Render(left, right);
            }

            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        // Ziel ohne Filter: deutlich unter 6 % eines Kerns (hier mit Spielraum für ausgelastete Testrechner).
        Assert.True(best < 0.10 * CpuBudgetGroup.Factor, $"{best * 100.0:F1} % of a core");
    }

    internal static float[] RenderOscillator(string tableIdentifier, double position, double frequency, int length, bool randomPhase = true)
    {
        Wavetable table = WavetableLibrary.Get(tableIdentifier);
        WaveOscillator oscillator = new();
        WaveOscillatorSettings settings = new() { PhaseMode = randomPhase ? WavePhaseMode.Random : WavePhaseMode.Fixed };
        oscillator.Configure(settings, 1.0);
        uint seed = 7;
        oscillator.Start(settings, ref seed);
        float[] left = new float[length];
        float[] right = new float[length];
        for (int start = 0; start < length; start += 32)
        {
            int count = Math.Min(32, length - start);
            oscillator.Render(table, left.AsSpan(start, count), right.AsSpan(start, count), frequency, SampleRate, position, position, 0.0, false, 1f);
        }

        return left;
    }

    internal static double[] Magnitudes(float[] samples)
    {
        ComplexFft fft = new(samples.Length);
        float[] real = (float[])samples.Clone();
        float[] imaginary = new float[samples.Length];
        fft.Transform(real, imaginary, inverse: false);
        double[] magnitudes = new double[samples.Length / 2];
        for (int bin = 0; bin < magnitudes.Length; bin++)
        {
            magnitudes[bin] = Math.Sqrt((real[bin] * (double)real[bin]) + (imaginary[bin] * (double)imaginary[bin])) * 2.0 / samples.Length;
        }

        return magnitudes;
    }

    private static double[] HarmonicSpectrum(ReadOnlySpan<float> frame)
    {
        float[] samples = frame.ToArray();
        return Magnitudes(samples);
    }

    private static float[] RenderWithUnison(int voices, out float[] right)
    {
        Wavetable table = WavetableLibrary.Get("analog.basic");
        WaveOscillator oscillator = new();
        WaveOscillatorSettings settings = new() { UnisonVoices = voices, UnisonDetuneCents = 25.0, UnisonWidth = 1.0 };
        oscillator.Configure(settings, 1.0);
        uint seed = 3;
        oscillator.Start(settings, ref seed);
        int length = (int)SampleRate;
        float[] left = new float[length];
        right = new float[length];
        for (int start = 0; start < length; start += 32)
        {
            oscillator.Render(table, left.AsSpan(start, 32), right.AsSpan(start, 32), 220.0, SampleRate, 0.667, 0.667, 0.0, false, 1f);
        }

        return left;
    }

    private static float[] RenderNotes(WaveParameters parameters, int[] notes, out int activeVoices)
    {
        WavetableSynthesizer synthesizer = new(parameters.Clone());
        synthesizer.Prepare(SampleRate, 256);
        foreach (int note in notes)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        }

        float[] output = new float[(int)(SampleRate * 0.5)];
        float[] left = new float[256];
        float[] right = new float[256];
        for (int start = 0; start + 256 <= output.Length; start += 256)
        {
            synthesizer.Render(left, right);
            left.CopyTo(output, start);
        }

        activeVoices = synthesizer.ActiveVoiceCount;
        return output;
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(value => (double)value * value));

    private static double Correlation(float[] first, float[] second)
    {
        double product = 0.0;
        double firstEnergy = 1e-12;
        double secondEnergy = 1e-12;
        for (int index = 0; index < first.Length; index++)
        {
            product += first[index] * (double)second[index];
            firstEnergy += first[index] * (double)first[index];
            secondEnergy += second[index] * (double)second[index];
        }

        return product / Math.Sqrt(firstEnergy * secondEnergy);
    }

    // Minimale WAV-Datei (16 Bit mono, Sägezahn je Welle) mit optionalem „clm “-Block von Serum.
    private static byte[] WaveBytes(int sampleCount, string? clmText)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        byte[] clm = clmText is null ? [] : System.Text.Encoding.ASCII.GetBytes(clmText);
        int clmChunk = clm.Length == 0 ? 0 : 8 + clm.Length + (clm.Length & 1);
        writer.Write("RIFF"u8);
        writer.Write(4 + (8 + 16) + clmChunk + (8 + (sampleCount * 2)));
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(48_000);
        writer.Write(96_000);
        writer.Write((short)2);
        writer.Write((short)16);
        if (clm.Length > 0)
        {
            writer.Write("clm "u8);
            writer.Write(clm.Length);
            writer.Write(clm);
            if ((clm.Length & 1) == 1)
            {
                writer.Write((byte)0);
            }
        }

        writer.Write("data"u8);
        writer.Write(sampleCount * 2);
        for (int index = 0; index < sampleCount; index++)
        {
            writer.Write((short)(((index % 256) - 128) * 200));
        }

        writer.Flush();
        return stream.ToArray();
    }
}
