using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Stimme von AF Poly (Etappe P1): Klangkern, Modelle P-5 und JU-60, 16 Stimmen, Vintage, Stimmenklau.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPolyCoreTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;
    private const int AnalysisSize = 16_384;

    /// <summary>Ein Oszillator mit offenem Filter, ohne Hüllkurven-, Anschlags- und Vintage-Einfluss.</summary>
    internal static PolyParameters Clean(double saw = 1.0, double triangle = 0.0, double cutoffHz = 20_000.0, double resonance = 0.0)
    {
        PolyParameters parameters = new()
        {
            FilterCutoffHz = cutoffHz,
            FilterResonance = resonance,
            FilterEnvelopeOctaves = 0.0,
            FilterKeyTracking = 0.0,
            FilterVelocityOctaves = 0.0,
            VelocityToAmplitude = 0.0,
            Vintage = 0.0,
        };
        parameters.Oscillators[0].Saw = saw;
        parameters.Oscillators[0].Triangle = triangle;
        parameters.Oscillators[1].Level = 0.0;
        parameters.AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 10.0, SustainLevel = 1.0, ReleaseMilliseconds = 20.0 };
        return parameters.Normalize();
    }

    internal static PolySynthesizer Create(PolyParameters parameters, bool isHighQuality = false)
    {
        PolySynthesizer synthesizer = new(parameters, isHighQuality);
        synthesizer.Prepare(SampleRate, BlockSize);
        return synthesizer;
    }

    internal static (float[] Left, float[] Right) Render(PolySynthesizer synthesizer, int frames)
    {
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int offset = 0; offset < frames; offset += BlockSize)
        {
            int length = Math.Min(BlockSize, frames - offset);
            synthesizer.Render(left.AsSpan(offset, length), right.AsSpan(offset, length));
        }

        return (left, right);
    }

    internal static void NoteOn(IInstrument instrument, int note, float velocity = 0.8f)
        => instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, velocity));

    internal static void NoteOff(IInstrument instrument, int note)
        => instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));

    [Theory]
    [InlineData(false, -70.0)]
    [InlineData(true, -90.0)]
    public void SawOnC7_KeepsAliasingBelowTheTarget(bool isExport, double limitDb)
    {
        // Grundton genau auf einem Analyse-Bin (≈ C7): Obertöne und Spiegelfrequenzen liegen auf ganzen Bins.
        const int fundamentalBin = 714;
        double frequency = fundamentalBin * SampleRate / AnalysisSize;
        double note = 69.0 + (12.0 * Math.Log2(frequency / 440.0));
        PolyParameters parameters = Clean();
        parameters.Oscillators[0].FineCents = (note - 96.0) * 100.0;
        PolySynthesizer synthesizer = Create(parameters, isExport);
        Assert.Equal(isExport ? 4 : 2, synthesizer.OversamplingFactor);
        NoteOn(synthesizer, 96);
        (float[] left, _) = Render(synthesizer, 24_000 + AnalysisSize);

        double[] magnitudes = Magnitudes(left.AsSpan(24_000, AnalysisSize));
        double fundamental = magnitudes[fundamentalBin];
        double worst = 0.0;
        int worstBin = 0;
        int upperBin = (int)(20_000.0 * AnalysisSize / SampleRate);
        for (int bin = 2; bin < upperBin; bin++)
        {
            if (bin % fundamentalBin != 0 && magnitudes[bin] > worst)
            {
                worst = magnitudes[bin];
                worstBin = bin;
            }
        }

        double worstDb = 20.0 * Math.Log10(Math.Max(worst, 1e-15) / fundamental);
        Console.WriteLine($"AF Poly aliasing ({(isExport ? "export 4x" : "live 2x")}): worst {worstDb:F1} dB at {worstBin * SampleRate / AnalysisSize:F0} Hz");
        Assert.True(worstDb < limitDb, $"aliasing {worstDb:F1} dB at {worstBin * SampleRate / AnalysisSize:F0} Hz");
    }

    [Fact]
    public void VintageZero_KeepsAllSixteenVoicesWithinATenthOfACent()
    {
        PolyParameters parameters = Clean(saw: 0.0, triangle: 1.0);
        double[] cents = MeasureVoices(parameters, 16);
        Console.WriteLine("AF Poly vintage 0: " + string.Join(" ", cents.Select(value => value.ToString("F3", CultureInfo.InvariantCulture))));
        Assert.All(cents, value => Assert.InRange(value, -0.1, 0.1));
    }

    [Fact]
    public void VintageFull_SpreadsEachVoiceUpToEightCents_TheSameEveryTime()
    {
        PolyParameters parameters = Clean(saw: 0.0, triangle: 1.0);
        parameters.Vintage = 1.0;
        PolySynthesizer synthesizer = Create(parameters);
        double[] cents = MeasureVoices(synthesizer, 32);
        double[] first = cents[..16];
        double[] second = cents[16..];
        Console.WriteLine("AF Poly vintage 100: " + string.Join(" ", first.Select(value => value.ToString("F1", CultureInfo.InvariantCulture))));
        for (int voice = 0; voice < 16; voice++)
        {
            double expected = synthesizer.VoiceList[voice].FirstSpread * PolyVoice.MaximumSpreadCents;
            Assert.InRange(first[voice] - expected, -1.6, 1.6);
            Assert.InRange(second[voice] - first[voice], -1.5, 1.5);
            Assert.InRange(first[voice], -9.6, 9.6);
        }

        Assert.True(first.Max() - first.Min() > 6.0, $"spread only {first.Max() - first.Min():F1} cent");

        // JU-60 (DCO): dieselbe Vintage-Stellung lässt die Stimmung fast unverändert.
        parameters.OscillatorModel = PolyOscillatorModel.Dco;
        double[] dco = MeasureVoices(parameters, 16);
        Assert.All(dco, value => Assert.InRange(value, -1.0, 1.0));
    }

    [Fact]
    public void VintageFull_SpreadsCutoffAndEnvelopeTimesPerVoice()
    {
        PolyParameters parameters = Clean();
        PolySynthesizer synthesizer = Create(parameters);
        double[] cutoffs = [.. synthesizer.VoiceList.Take(16).Select(voice => voice.CutoffSpread)];
        double[] times = [.. synthesizer.VoiceList.Take(16).Select(voice => voice.TimeSpread)];
        Assert.All(cutoffs, value => Assert.InRange(value, -1.0, 1.0));
        Assert.All(times, value => Assert.InRange(value, -1.0, 1.0));
        Assert.True(cutoffs.Max() - cutoffs.Min() > 1.0);
        Assert.True(times.Max() - times.Min() > 1.0);

        // Hörbar: dieselbe Note auf zwei Stimmen klingt bei Vintage 100 % verschieden hell, bei 0 % gleich.
        double Difference(double vintage)
        {
            PolyParameters sound = Clean(cutoffHz: 900.0);
            sound.Vintage = vintage;
            sound.FilterEnvelopeOctaves = 2.0;
            sound.FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 300.0, SustainLevel = 0.2, ReleaseMilliseconds = 20.0 };
            PolySynthesizer poly = Create(sound);
            NoteOn(poly, 57);
            float[] firstNote = Render(poly, 12_000).Left;
            NoteOff(poly, 57);
            Render(poly, 4_800);
            NoteOn(poly, 57);
            float[] secondNote = Render(poly, 12_000).Left;
            double first = Brightness(firstNote);
            double second = Brightness(secondNote);
            return Math.Abs(first - second) / (0.5 * (first + second));
        }

        // Stimme 0 und 1 haben verschiedene feste Abweichungen.
        Console.WriteLine($"AF Poly vintage brightness: cutoff spread {cutoffs[0]:F2} / {cutoffs[1]:F2}, difference {Difference(0.0):P2} at 0 %, {Difference(1.0):P2} at 100 %");
        double atZero = Difference(0.0);
        double atFull = Difference(1.0);
        Assert.True(atZero < 0.01, $"vintage 0 differs by {atZero:P2}");
        Assert.True(atFull > 5.0 * atZero && atFull > 0.03, $"vintage 100 differs only by {atFull:P2}");
    }

    [Fact]
    public void SameSoundAndNotes_GiveBitIdenticalOutput()
    {
        float[] RenderOnce()
        {
            PolyParameters parameters = PolyPresets.FindByIdentifier("poly.p5-soft-pad")!.CreateParameters();
            parameters.Vintage = 1.0;
            parameters.NoiseLevel = 0.2;
            PolySynthesizer synthesizer = Create(parameters);
            foreach (int note in new[] { 48, 55, 60, 64, 67 })
            {
                NoteOn(synthesizer, note);
            }

            float[] output = Render(synthesizer, 48_000).Left;
            NoteOff(synthesizer, 60);
            return [.. output, .. Render(synthesizer, 24_000).Left];
        }

        float[] first = RenderOnce();
        float[] second = RenderOnce();
        Assert.True(first.Max(MathF.Abs) > 0.01f);
        Assert.True(first.AsSpan().SequenceEqual(second), "output differs between two renders");
    }

    [Fact]
    public void Voices_RotateAndRespectTheVoiceCount()
    {
        PolyParameters parameters = Clean();
        parameters.VoiceCount = 8;
        PolySynthesizer synthesizer = Create(parameters);
        int[] indices = new int[4];
        for (int step = 0; step < indices.Length; step++)
        {
            NoteOn(synthesizer, 60);
            Render(synthesizer, 512);
            indices[step] = synthesizer.VoiceList.First(voice => voice.IsActive && voice.IsKeyHeld).Index;
            NoteOff(synthesizer, 60);
            Render(synthesizer, 512);
        }

        // Reihum: dieselbe Taste geht jedes Mal an die nächste Stimme (die vorige klingt aus).
        Assert.Equal([0, 1, 2, 3], indices);

        synthesizer.Reset();
        for (int note = 48; note < 60; note++)
        {
            NoteOn(synthesizer, note);
        }

        Render(synthesizer, 2_048);
        Assert.Equal(8, synthesizer.ActiveVoiceCount);

        parameters.VoiceCount = 32;
        synthesizer.LoadParameters(parameters.Normalize());
        for (int note = 60; note < 84; note++)
        {
            NoteOn(synthesizer, note);
        }

        Render(synthesizer, 2_048);
        Assert.Equal(32, synthesizer.ActiveVoiceCount);
    }

    [Fact]
    public void StolenVoice_FadesOutWithoutAClick()
    {
        PolyParameters parameters = Clean(cutoffHz: 700.0);
        parameters.VoiceCount = 8;
        PolySynthesizer synthesizer = Create(parameters);
        foreach (int note in new[] { 36, 40, 43, 47, 50, 53, 57, 60 })
        {
            NoteOn(synthesizer, note);
        }

        float[] before = Render(synthesizer, 24_000).Left;
        NoteOn(synthesizer, 72);
        float[] after = Render(synthesizer, 2_400).Left;

        double steady = MaximumSecondDifference(before.AsSpan(12_000));
        double atSteal = MaximumSecondDifference(after);
        Console.WriteLine($"AF Poly voice steal: steady {steady:E2}, at steal {atSteal:E2}");
        Assert.True(atSteal < steady * 1.5, $"click at steal: {atSteal:E2} vs {steady:E2}");

        // Die neue Note klingt nach gut 3 ms; die älteste (C2) ist verschwunden.
        Assert.Contains(synthesizer.VoiceList, voice => voice.IsActive && voice.NoteNumber == 72 && voice.EnvelopeLevel > 0.5);
        Assert.DoesNotContain(synthesizer.VoiceList, voice => voice.IsActive && voice.NoteNumber == 36);
        Assert.Equal(8, synthesizer.ActiveVoiceCount);
    }

    [Theory]
    [InlineData(PolyFilterType.Curtis, false)]
    [InlineData(PolyFilterType.Ssm, false)]
    [InlineData(PolyFilterType.Ota24, false)]
    [InlineData(PolyFilterType.Curtis, true)]
    [InlineData(PolyFilterType.Ota24, true)]
    public void SelfOscillation_IsInTuneOverFourOctaves(PolyFilterType type, bool isExport)
    {
        double worst = 0.0;
        foreach (double cutoff in new[] { 160.0, 320.0, 640.0, 1_280.0, 2_560.0 })
        {
            PolyParameters parameters = Clean(cutoffHz: cutoff, resonance: 1.0);
            parameters.FilterType = type;
            parameters.Oscillators[0].Level = 0.0;
            parameters.NoiseLevel = 0.02;
            PolySynthesizer synthesizer = Create(parameters, isExport);
            NoteOn(synthesizer, 60);
            float[] output = Render(synthesizer, 72_000).Left;
            double measured = MeasureFrequency(output, 24_000, 48_000);
            double cents = 1_200.0 * Math.Log2(measured / cutoff);
            Console.WriteLine($"AF Poly {type} self-oscillation ({(isExport ? "4x" : "2x")}): {cutoff:F0} Hz -> {measured:F1} Hz ({cents:+0.0;-0.0} cent), peak {output.Skip(24_000).Max(MathF.Abs):F2}");
            worst = Math.Max(worst, Math.Abs(cents));
        }

        Assert.True(worst <= 5.0, $"worst deviation {worst:F1} cent");
    }

    [Theory]
    [InlineData(PolyFilterType.Curtis)]
    [InlineData(PolyFilterType.Ssm)]
    [InlineData(PolyFilterType.Ota24)]
    [InlineData(PolyFilterType.Ota12)]
    [InlineData(PolyFilterType.Sem)]
    public void FullResonanceAndDrive_StayBounded(PolyFilterType type)
    {
        PolyParameters parameters = Clean(cutoffHz: 3_000.0, resonance: 1.0);
        parameters.FilterType = type;
        parameters.FilterDrive = 1.0;
        parameters.MixerDrive = 1.0;
        parameters.WarmthOffset = 1.0;
        parameters.Oscillators[0].Pulse = 1.0;
        parameters.Oscillators[1].Level = 1.0;
        parameters.SubLevel = 1.0;
        parameters.NoiseLevel = 1.0;
        parameters.FilterEnvelopeOctaves = 8.0;
        PolySynthesizer synthesizer = Create(parameters.Normalize());
        for (int note = 24; note < 104; note += 5)
        {
            NoteOn(synthesizer, note, 1.0f);
        }

        (float[] left, float[] right) = Render(synthesizer, 48_000);
        Assert.All(left, value => Assert.True(float.IsFinite(value)));
        double peak = Math.Max(left.Max(MathF.Abs), right.Max(MathF.Abs));
        Console.WriteLine($"AF Poly {type} full resonance and drive, 16 voices: peak {peak:F2}");
        Assert.InRange(peak, 0.05, 4.0);
    }

    [Fact]
    public void SixteenVoices_StayWithinTheCpuBudget()
    {
        PolyParameters parameters = PolyPresets.FindByIdentifier("poly.p5-brass")!.CreateParameters();
        parameters.SubLevel = 0.5;
        PolySynthesizer synthesizer = Create(parameters);
        int[] notes = [.. Enumerable.Range(0, 16).Select(index => 40 + (index * 3))];
        const int frames = 48_000;
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];

        double best = double.MaxValue;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            synthesizer.Reset();
            foreach (int note in notes)
            {
                NoteOn(synthesizer, note);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int offset = 0; offset < frames; offset += BlockSize)
            {
                synthesizer.Render(left, right);
            }

            stopwatch.Stop();
            Assert.Equal(16, synthesizer.ActiveVoiceCount);
            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds / (frames / SampleRate));
        }

        Console.WriteLine($"AF Poly CPU: 16 voices, 2 oscillators + sub, 2x oversampling: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.20 * CpuBudgetGroup.Factor, $"load {best * 100.0:F1} %");
    }

    [Fact]
    public void NoteOnset_IsNotLaterThanAfMono()
    {
        PolySynthesizer poly = Create(Clean());
        NoteOn(poly, 60);
        int polyOnset = FirstAbove(Render(poly, 2_048).Left, 1e-3f);

        MonoSynthesizer mono = new(new MonoSynthParameters
        {
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 10.0, SustainLevel = 1.0, ReleaseMilliseconds = 20.0 },
            FilterCutoffHz = 20_000.0,
            FilterEnvelopeAmountOctaves = 0.0,
            VelocityToAmplitude = 0.0,
        });
        mono.Prepare(SampleRate, BlockSize);
        mono.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        float[] monoOutput = new float[2_048];
        float[] scratch = new float[BlockSize];
        for (int offset = 0; offset < monoOutput.Length; offset += BlockSize)
        {
            mono.Render(monoOutput.AsSpan(offset, BlockSize), scratch);
        }

        int monoOnset = FirstAbove(monoOutput, 1e-3f);
        Console.WriteLine($"AF Poly onset {polyOnset} samples, AF Mono {monoOnset} samples");
        Assert.True(polyOnset <= monoOnset + 2, $"AF Poly {polyOnset} vs AF Mono {monoOnset}");
    }

    [Fact]
    public void Models_SetTheirSchool()
    {
        PolyParameters juno = PolyModels.Apply(new PolyParameters(), PolyModel.Ju60);
        Assert.Equal(PolyOscillatorModel.Dco, juno.OscillatorModel);
        Assert.Equal(PolyFilterType.Ota24, juno.FilterType);
        Assert.Equal(0.0, juno.Oscillators[1].Level);
        Assert.False(juno.IsSynced);

        PolyParameters prophet = PolyModels.Apply(juno, PolyModel.P5);
        Assert.Equal(PolyOscillatorModel.Vco, prophet.OscillatorModel);
        Assert.Equal(PolyFilterType.Curtis, prophet.FilterType);
        Assert.True(prophet.Oscillators[1].Level > 0.0);
        Assert.Equal(0.0, prophet.SubLevel);

        // Die Schnellregler bleiben beim Modellwechsel.
        prophet.BrightnessOffset = 0.4;
        Assert.Equal(0.4, PolyModels.Apply(prophet, PolyModel.Ju60).BrightnessOffset);
    }

    /// <summary>Mit Sync gibt Oszillator 2 die Tonhöhe vor: Kein Werksklang darf dort verstimmt sein.</summary>
    [Fact]
    public void SyncedPresets_AreInTune()
    {
        PolyParameters[] synced = [.. PolyPresets.All.Select(preset => preset.CreateParameters()).Where(sound => sound.IsSynced)];
        Assert.True(synced.Length >= 5);
        Assert.All(synced, sound => Assert.Equal(0.0, sound.Oscillators[1].FineCents));
    }

    [Fact]
    public void Sync_AddsHarmonicsOfTheSlaveAboveTheMaster()
    {
        PolyParameters plain = Clean();
        plain.Oscillators[0].Semitones = 7;
        plain.Oscillators[1].Level = 0.0;
        PolyParameters synced = plain.Clone();
        synced.IsSynced = true;
        synced.Oscillators[0].Semitones = 7;
        synced.Oscillators[0].FineCents = 0.0;

        double Fundamental(PolyParameters parameters)
        {
            PolySynthesizer synthesizer = Create(parameters.Normalize());
            NoteOn(synthesizer, 48);
            float[] output = Render(synthesizer, 24_000 + AnalysisSize).Left;
            double[] magnitudes = Magnitudes(output.AsSpan(24_000, AnalysisSize));
            int peak = 1 + Array.IndexOf(magnitudes[1..2_000], magnitudes[1..2_000].Max());
            return peak * SampleRate / AnalysisSize;
        }

        double master = AudioMath.NoteNumberToFrequency(48);
        Assert.InRange(Fundamental(plain), master * 1.45, master * 1.55);

        // Mit Sync wiederholt sich die Welle im Takt von Oszillator 2: der Grundton des Masters erscheint.
        double MasterEnergy(PolyParameters parameters)
        {
            float[] output = Render(Prepared(parameters, 48), 24_000 + AnalysisSize).Left;
            double[] magnitudes = Magnitudes(output.AsSpan(24_000, AnalysisSize));
            int bin = (int)Math.Round(master * AnalysisSize / SampleRate);
            return magnitudes[(bin - 2)..(bin + 3)].Sum();
        }

        double withoutSync = MasterEnergy(plain);
        double withSync = MasterEnergy(synced);
        Console.WriteLine($"AF Poly sync: energy at the master frequency {withoutSync:F1} without, {withSync:F1} with sync");
        Assert.True(withSync > withoutSync * 20.0, $"{withSync:F1} vs {withoutSync:F1}");
    }

    [Fact]
    public void Serializer_RoundTripsAndRejectsOtherText()
    {
        PolyParameters sound = PolyPresets.FindByIdentifier("poly.ju60-bass")!.CreateParameters();
        sound.Name = "Mein Bass";
        sound.Vintage = 0.7;
        string text = PolySerializer.Encode(sound);
        Assert.True(text.StartsWith(PolySerializer.Prefix, StringComparison.Ordinal));
        PolyParameters decoded = PolySerializer.TryDecode(text)!;
        Assert.Equal("Mein Bass", decoded.Name);
        Assert.Equal(PolyModel.Ju60, decoded.Model);
        Assert.Equal(0.7, decoded.Vintage);
        Assert.Equal(sound.SubLevel, decoded.SubLevel);
        Assert.Equal(PolySerializer.Encode(sound), PolySerializer.Encode(decoded));
        Assert.Null(PolySerializer.TryDecode("afwave1:{}"));
        Assert.Null(PolySerializer.TryDecode(PolySerializer.Prefix + "{kaputt"));

        // Unbekannte Werte werden begrenzt.
        PolyParameters odd = PolySerializer.TryDecode(PolySerializer.Prefix + "{\"VoiceCount\":11,\"Vintage\":4,\"FilterCutoffHz\":1e9}")!;
        Assert.Equal(8, odd.VoiceCount);
        Assert.Equal(1.0, odd.Vintage);
        Assert.Equal(PolyParameters.MaximumCutoffHz, odd.FilterCutoffHz);
    }

    [Fact]
    public void Engine_KnowsAfPoly_AndRendersTheExportWithFourfoldOversampling()
    {
        Assert.Contains(InstrumentCatalog.Kinds, entry => entry.Kind == InstrumentKind.Poly);
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(InstrumentKind.Poly);
        Assert.True(presets.Count >= 4);
        Assert.All(presets, preset => Assert.True(preset.Category?.StartsWith("AF Poly", StringComparison.Ordinal) == true));

        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Poly, PresetIdentifier = PolyPresets.DefaultIdentifier };
        InstrumentCreationResult live = InstrumentFactory.Create(track);
        Assert.Equal(2, Prepare((PolySynthesizer)live.Instrument).OversamplingFactor);
        using (RenderScope.BeginOffline())
        {
            InstrumentCreationResult export = InstrumentFactory.Create(track);
            Assert.Equal(4, Prepare((PolySynthesizer)export.Instrument).OversamplingFactor);
        }

        // Eigener Klang in der Spur, Schnellregler wirken.
        PolyParameters own = PolyPresets.Default.CreateParameters();
        own.Name = "Eigenes Brass";
        track.InstrumentData = PolySerializer.Encode(own);
        Assert.Equal("Eigenes Brass", InstrumentCatalog.DescribeSound(track, CultureInfo.InvariantCulture));
        track.InstrumentMacros["brightness"] = 50.0;
        PolyParameters withMacros = (PolyParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(0.5, withMacros.BrightnessOffset, 6);
        Assert.Equal(50.0, InstrumentMacros.CurrentValue(track, "brightness"), 6);
    }

    [Fact]
    public void FactorySounds_AllPlay()
    {
        foreach (InstrumentPreset<PolyParameters> preset in PolyPresets.All)
        {
            PolySynthesizer synthesizer = Create(preset.CreateParameters());
            foreach (int note in new[] { 48, 52, 55 })
            {
                NoteOn(synthesizer, note, 1.0f);
            }

            float[] output = Render(synthesizer, 48_000).Left;
            float peak = output.Max(MathF.Abs);
            Assert.True(peak > 0.02f && peak < 1.0f, $"{preset.Identifier}: peak {peak:F3}");
        }
    }

    private static PolySynthesizer Prepare(PolySynthesizer synthesizer)
    {
        synthesizer.Prepare(SampleRate, BlockSize);
        return synthesizer;
    }

    private static PolySynthesizer Prepared(PolyParameters parameters, int note)
    {
        PolySynthesizer synthesizer = Create(parameters.Normalize());
        NoteOn(synthesizer, note);
        return synthesizer;
    }

    // Spielt nacheinander je eine Note A4 (reihum auf die nächste Stimme) und misst die Abweichung in Cent.
    private static double[] MeasureVoices(PolyParameters parameters, int count) => MeasureVoices(Create(parameters), count);

    private static double[] MeasureVoices(PolySynthesizer synthesizer, int count)
    {
        double[] cents = new double[count];
        for (int step = 0; step < count; step++)
        {
            NoteOn(synthesizer, 69);
            float[] output = Render(synthesizer, 19_200).Left;
            NoteOff(synthesizer, 69);
            Render(synthesizer, 4_800);
            cents[step] = 1_200.0 * Math.Log2(MeasureFrequency(output, 4_800, 14_400) / 440.0);
        }

        return cents;
    }

    internal static double MeasureFrequency(float[] samples, int start, int length)
    {
        double firstCrossing = -1.0;
        double lastCrossing = -1.0;
        int crossings = 0;
        for (int index = start + 1; index < start + length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                double position = index - 1 + (samples[index - 1] / (samples[index - 1] - samples[index]));
                if (firstCrossing < 0.0)
                {
                    firstCrossing = position;
                }
                else
                {
                    crossings++;
                }

                lastCrossing = position;
            }
        }

        return crossings == 0 ? 0.0 : crossings * SampleRate / (lastCrossing - firstCrossing);
    }

    internal static double[] Magnitudes(ReadOnlySpan<float> samples)
    {
        double[] real = new double[samples.Length];
        double[] imaginary = new double[samples.Length];
        for (int index = 0; index < samples.Length; index++)
        {
            real[index] = samples[index];
        }

        SpectrumAnalyzer.TransformInPlace(real, imaginary);
        double[] magnitudes = new double[samples.Length / 2];
        for (int bin = 0; bin < magnitudes.Length; bin++)
        {
            magnitudes[bin] = Math.Sqrt((real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
        }

        return magnitudes;
    }

    // Anteil der Energie der ersten Differenz an der Gesamtenergie (grobes Maß für Helligkeit).
    private static double Brightness(float[] samples)
    {
        double energy = 0.0;
        double difference = 0.0;
        for (int index = 1; index < samples.Length; index++)
        {
            energy += (double)samples[index] * samples[index];
            double delta = samples[index] - samples[index - 1];
            difference += delta * delta;
        }

        return difference / Math.Max(energy, 1e-12);
    }

    private static double MaximumSecondDifference(ReadOnlySpan<float> samples)
    {
        double maximum = 0.0;
        for (int index = 2; index < samples.Length; index++)
        {
            maximum = Math.Max(maximum, Math.Abs(samples[index] - (2.0 * samples[index - 1]) + samples[index - 2]));
        }

        return maximum;
    }

    private static int FirstAbove(float[] samples, float threshold)
    {
        for (int index = 0; index < samples.Length; index++)
        {
            if (MathF.Abs(samples[index]) > threshold)
            {
                return index;
            }
        }

        return samples.Length;
    }
}
