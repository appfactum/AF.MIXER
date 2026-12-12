using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;

namespace AF.Mixer.Tests.Dsp;

/// <summary>
/// Juno-60 in AF Poly: Klangtabelle (<see cref="Juno60Patch"/>), Abgleich und die Eigenheiten des Geräts, die das
/// Modell JU-60 dafür gelernt hat (umgekehrter Puls, addierender Mixer, gefärbtes Rauschen, sofort schwingendes
/// Filter, gemeinsame LFO-Verzögerung, endender Ausklang).
/// </summary>
public sealed class AfPolyJuno60Tests
{
    private const double SampleRate = 48_000.0;
    private const int AnalysisSize = 16_384;

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += (double)sample * sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    // Pegel eines Teiltons in dB (Hann-Fenster, größter Wert um die Sollfrequenz).
    private static double Level(float[] samples, int start, double frequencyHz)
    {
        float[] windowed = new float[AnalysisSize];
        for (int index = 0; index < AnalysisSize; index++)
        {
            windowed[index] = (float)(samples[start + index] * (0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / AnalysisSize))));
        }

        double[] magnitudes = AfPolyCoreTests.Magnitudes(windowed);
        int center = (int)Math.Round(frequencyHz * AnalysisSize / SampleRate);
        double peak = 0.0;
        for (int bin = Math.Max(1, center - 3); bin <= Math.Min(magnitudes.Length - 1, center + 3); bin++)
        {
            peak = Math.Max(peak, magnitudes[bin]);
        }

        return 20.0 * Math.Log10(peak + 1e-12);
    }

    private static float[] Play(PolyParameters sound, int note, double seconds)
    {
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(sound.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, note);
        return AfPolyCoreTests.Render(synthesizer, (int)(seconds * SampleRate)).Left;
    }

    private static Juno60Patch Base() => new() { HasPulse = true, Cutoff = 10, IsGated = true, Attack = 5, Decay = 5, Sustain = 5, Release = 5 };

    [Fact]
    public void Library_HasTheFactoryBankAndTenMore_AndEverySoundPlays()
    {
        InstrumentPreset<PolyParameters>[] sounds = [.. PolyPresets.All.Where(preset => PolyPresets.CategoryOf(preset.Identifier) == PolyPresetCategories.Juno60)];
        Assert.Equal(66, sounds.Length);
        Assert.NotNull(PolyPresets.FindByIdentifier("poly.juno60-strings-1"));
        Assert.NotNull(PolyPresets.FindByIdentifier("poly.juno60-synthesizer-drum"));
        Assert.NotNull(PolyPresets.FindByIdentifier("poly.juno60-the-surge"));
        foreach (InstrumentPreset<PolyParameters> preset in sounds)
        {
            PolyParameters sound = preset.CreateParameters();
            Assert.Equal(PolyModel.Ju60, sound.Model);
            Assert.Equal(PolyOscillatorModel.Dco, sound.OscillatorModel);
            Assert.Equal(0.0, sound.Oscillators[1].Level);
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(PolySynthesizer.PrepareForPlaying(sound));
            foreach (int note in new[] { 48, 60, 67 })
            {
                AfPolyCoreTests.NoteOn(synthesizer, note);
            }

            (float[] left, float[] right) = AfPolyCoreTests.Render(synthesizer, 48_000 * 4);
            Assert.All(left, sample => Assert.True(float.IsFinite(sample), preset.Identifier));
            Assert.All(right, sample => Assert.True(float.IsFinite(sample), preset.Identifier));
            Assert.True(Rms(left) > 1e-4, $"{preset.Identifier}: silent ({Rms(left):E2})");
            Assert.True(left.Max(Math.Abs) < 4.0f, $"{preset.Identifier}: far too loud ({left.Max(Math.Abs):F2})");
        }
    }

    [Fact]
    public void Patch_MapsTheSlidersToTheMeasuredValues()
    {
        Juno60Patch patch = Base();
        patch.Cutoff = 5;
        patch.HighPass = 2;
        patch.Chorus = 2;
        patch.KeyFollow = 10;
        patch.Range = -1;
        patch.Sub = 10;
        PolyParameters sound = patch.ToParameters();
        Assert.InRange(sound.AmplitudeEnvelope.AttackMilliseconds, 239.0, 241.0);
        Assert.InRange(sound.AmplitudeEnvelope.DecayMilliseconds, 1_179.0, 1_181.0);
        Assert.InRange(sound.FilterEnvelope.ReleaseMilliseconds, 1_179.0, 1_181.0);
        Assert.InRange(sound.FilterEnvelope.SustainLevel, 0.499, 0.501);
        Assert.True(sound.AmplitudeEnvelope.DecayCurve.HasValue);
        Assert.InRange(sound.FilterCutoffHz, Math.Pow(2.0, 9.62) - 1.0, Math.Pow(2.0, 9.62) + 1.0);
        Assert.Equal(555.0, sound.HighPassHz);
        Assert.Equal(1.0, sound.FilterKeyTracking);
        Assert.Equal(-1, sound.Oscillators[0].Octave);
        Assert.Equal(PolyChorusMode.Two, sound.Effects.Chorus.Mode);
        Assert.True(sound.IsAmplitudeGated);
        Assert.True(sound.IsMixerSumming);
        Assert.True(sound.Oscillators[0].IsPulseInverted);
        Assert.InRange(sound.SubLevel, 0.85, 0.95);
        Assert.Equal(0.0, sound.FilterVelocityOctaves);
        Assert.Equal(0.0, sound.VelocityToAmplitude);

        // Ganz offen (VCF FREQ 10) liegt über dem Hörbereich, VCF FREQ 0 mit Hüllkurve darunter.
        patch.Cutoff = 10;
        Assert.Equal(PolyParameters.MaximumCutoffHz, patch.ToParameters().FilterCutoffHz);
        patch.Cutoff = 0;
        patch.FilterEnvelope = 8.5;
        PolyParameters brass = patch.ToParameters();
        Assert.True(brass.FilterCutoffHz < 20.0, $"{brass.FilterCutoffHz:F1} Hz");
        Assert.InRange(brass.FilterEnvelopeOctaves, 10.0, 12.0);

        // PWM: von Hand feste Breite (umgekehrter Puls: unter 50 %), LFO und ENV über die Matrix.
        patch = Base();
        patch.Pwm = 10;
        Assert.InRange(patch.ToParameters().Oscillators[0].PulseWidth, 0.05, 0.06);
        patch.PwmSource = Juno60PulseWidthSource.Lfo;
        PolyParameters pulseLfo = patch.ToParameters();
        Assert.Contains(pulseLfo.Matrix, slot => slot.Source == PolyModSource.Lfo2 && slot.Destination == PolyModDestination.Oscillator1PulseWidth && slot.Via == PolyModSource.None);
        patch.PwmSource = Juno60PulseWidthSource.Envelope;
        Assert.Contains(patch.ToParameters().Matrix, slot => slot.Source == PolyModSource.FilterEnvelope && slot.Destination == PolyModDestination.Oscillator1PulseWidth);

        // LFO TRIG auf MAN: Vibrato und Filter-LFO nur über das Modulationsrad.
        patch = Base();
        patch.DcoLfo = 5;
        patch.FilterLfo = 5;
        patch.IsLfoManual = true;
        PolyParameters manual = patch.ToParameters();
        Assert.All(manual.Matrix.Where(slot => slot.Source == PolyModSource.Lfo1), slot => Assert.Equal(PolyModSource.ModWheel, slot.Via));
        Assert.Equal(2, manual.Matrix.Count(slot => slot.Source == PolyModSource.Lfo1));
        Assert.True(manual.IsLfoDelayShared);
        Assert.False(manual.Lfos[0].IsPerVoice);
    }

    [Fact]
    public void InvertedPulse_WithTheSaw_StrengthensTheOddHarmonics()
    {
        double OddOverEven(bool isInverted)
        {
            PolyParameters sound = AfPolyCoreTests.Clean(saw: 1.0);
            sound.Oscillators[0].Pulse = 1.0;
            sound.Oscillators[0].PulseWidth = 0.5;
            sound.Oscillators[0].IsPulseInverted = isInverted;
            sound.Model = PolyModel.Ju60;
            float[] output = Play(sound, 57, 1.0);
            return Level(output, 12_000, 220.0) - Level(output, 12_000, 440.0);
        }

        double normal = OddOverEven(false);
        double inverted = OddOverEven(true);
        Console.WriteLine($"AF Poly saw + square, 1st minus 2nd harmonic: normal {normal:F1} dB, inverted {inverted:F1} dB (Juno-60: 15.8 dB)");

        // Gewöhnlich ergibt Sägezahn plus Rechteck wieder einen Sägezahn (6 dB), am Juno stehen die ungeraden Teiltöne 16 dB darüber.
        Assert.InRange(normal, 5.0, 7.5);
        Assert.InRange(inverted, 14.5, 17.0);
    }

    [Theory]
    [InlineData(PolyModel.P5)]
    [InlineData(PolyModel.Jp8)]
    [InlineData(PolyModel.Obx)]
    public void AnalogModels_SawAndPulse_ReinforceTheFundamental(PolyModel model)
    {
        // P-5, JP-8, OB-X: Säge plus Puls ist kein gespiegelter Sägezahn mehr, sondern trägt einen kräftigeren Grundton.
        double Fundamental(double pulse)
        {
            PolyParameters sound = AfPolyCoreTests.Clean(saw: 1.0);
            sound.Model = model;
            sound.Oscillators[0].Pulse = pulse;
            sound.Oscillators[0].PulseWidth = 0.5;
            return Level(Play(sound, 57, 1.0), 12_000, 220.0);
        }

        double sawOnly = Fundamental(0.0);
        double sawAndPulse = Fundamental(1.0);
        Console.WriteLine($"AF Poly {model} fundamental: saw {sawOnly:F1} dB, saw + pulse {sawAndPulse:F1} dB");
        Assert.True(sawAndPulse > sawOnly + 4.0, $"saw {sawOnly:F1} dB, saw + pulse {sawAndPulse:F1} dB");
    }

    [Fact]
    public void AnalogModels_SecondOscillator_MakesTheMixLouder()
    {
        double Loudness(double secondLevel)
        {
            PolyParameters sound = AfPolyCoreTests.Clean(saw: 1.0);
            sound.Model = PolyModel.P5;
            sound.Oscillators[1].Level = secondLevel;
            sound.Oscillators[1].Saw = 1.0;

            // Leicht verstimmt wie zwei echte VCOs: über die Messdauer schweben sie durch alle Phasenlagen.
            sound.Oscillators[1].FineCents = 30.0;
            return Rms(Play(sound, 57, 1.0).AsSpan(12_000));
        }

        double gain = 20.0 * Math.Log10(Loudness(1.0) / Loudness(0.0));
        Assert.True(gain > 2.0, $"second oscillator: {gain:F1} dB");
    }

    [Fact]
    public void SummingMixer_MakesThreeSourcesLouderThanOne()
    {
        double Loudness(bool isSumming, bool isFull)
        {
            PolyParameters sound = AfPolyCoreTests.Clean(saw: 1.0);
            sound.IsMixerSumming = isSumming;
            sound.Model = PolyModel.Ju60;
            if (isFull)
            {
                sound.SubLevel = 1.0;
                sound.NoiseLevel = 1.0;
            }

            return Rms(Play(sound, 57, 1.0).AsSpan(12_000));
        }

        double normalized = 20.0 * Math.Log10(Loudness(false, true) / Loudness(false, false));
        double summing = 20.0 * Math.Log10(Loudness(true, true) / Loudness(true, false));
        Console.WriteLine($"AF Poly saw + sub + noise against saw alone: normalized {normalized:F1} dB, summing {summing:F1} dB");
        Assert.True(normalized < 0.5, $"normalized mixer got louder: {normalized:F1} dB");
        Assert.InRange(summing, 4.0, 7.0);
    }

    [Fact]
    public void NoiseFilter_TakesTheTopOffTheNoise()
    {
        (double Low, double High) Bands(double cutoffHz)
        {
            PolyParameters sound = AfPolyCoreTests.Clean(saw: 0.0);
            sound.Oscillators[0].Level = 0.0;
            sound.NoiseLevel = 1.0;
            sound.NoiseCutoffHz = cutoffHz;
            sound.FilterCutoffHz = PolyParameters.MaximumCutoffHz;
            float[] output = Play(sound, 60, 2.0);
            float[] windowed = output.AsSpan(12_000, 65_536).ToArray();
            double[] magnitudes = AfPolyCoreTests.Magnitudes(windowed);
            double Band(double from, double to)
            {
                double sum = 0.0;
                for (int bin = (int)(from * 65_536 / SampleRate); bin < (int)(to * 65_536 / SampleRate); bin++)
                {
                    sum += magnitudes[bin] * magnitudes[bin];
                }

                return 10.0 * Math.Log10(sum + 1e-12);
            }

            return (Band(500.0, 1_000.0), Band(10_000.0, 14_000.0));
        }

        (double whiteLow, double whiteHigh) = Bands(20_000.0);
        (double junoLow, double junoHigh) = Bands(6_000.0);
        Console.WriteLine($"AF Poly noise 10–14 kHz against 0.5–1 kHz: white {whiteHigh - whiteLow:F1} dB, 6 kHz filter {junoHigh - junoLow:F1} dB");
        Assert.InRange(junoLow - whiteLow, -1.0, 1.0);
        Assert.InRange((junoHigh - junoLow) - (whiteHigh - whiteLow), -9.5, -5.0);

        // Der Pegel reicht für die Klangtabelle über den Regler hinaus.
        PolyParameters loud = new() { NoiseLevel = 5.0 };
        Assert.Equal(PolyParameters.MaximumNoiseLevel, loud.Normalize().NoiseLevel);
    }

    [Fact]
    public void FullResonance_SingsFromTheFirstMoment_WithoutAnOscillator()
    {
        PolyParameters sound = AfPolyCoreTests.Clean(saw: 0.0, cutoffHz: 880.0, resonance: 1.0);
        sound.Oscillators[0].Level = 0.0;
        sound.FilterType = PolyFilterType.Ota24;
        float[] output = Play(sound, 60, 1.0);
        double early = Rms(output.AsSpan(480, 2_400));
        double late = Rms(output.AsSpan(36_000, 2_400));
        Console.WriteLine($"AF Poly self-oscillation: {20 * Math.Log10(early + 1e-12):F1} dB after 10 ms, {20 * Math.Log10(late + 1e-12):F1} dB after 750 ms");
        Assert.True(late > 0.003, $"the filter does not sing: {late:E2}");
        Assert.True(early > late * 0.25, $"the tone has to build up first: {early:E2} against {late:E2}");
        Assert.True(Level(output, 24_000, 880.0) > Level(output, 24_000, 440.0) + 30.0, "the filter does not sing on its cutoff");

        // Mit Reserve steht die Schwingung deutlich höher über dem Pegel der Oszillatoren.
        sound.FilterHeadroomDecibels = 12.0;
        double withHeadroom = Rms(Play(sound, 60, 1.0).AsSpan(36_000, 2_400));
        Assert.InRange(20.0 * Math.Log10(withHeadroom / late), 9.0, 15.0);

        // Unterhalb der Selbstschwingung bleibt ein Klang ohne Quelle still.
        sound.FilterHeadroomDecibels = 0.0;
        sound.FilterResonance = 0.8;
        Assert.True(Rms(Play(sound, 60, 0.5)) < 1e-5);
    }

    [Fact]
    public void SharedLfoDelay_CountsFromTheFirstKey_NotFromEveryNote()
    {
        double SecondVoiceLfo(bool isShared)
        {
            PolyParameters sound = AfPolyCoreTests.Clean();
            sound.Lfos[0].IsPerVoice = false;
            sound.Lfos[0].RateHz = 6.0;
            sound.Lfos[0].DelayMilliseconds = 400.0;
            sound.Lfos[0].FadeMilliseconds = 100.0;
            sound.IsLfoDelayShared = isShared;
            sound.Matrix[0] = new PolyModulationSlot { Source = PolyModSource.Lfo1, Destination = PolyModDestination.Pitch, Amount = 0.05 };
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(sound.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 60);
            AfPolyCoreTests.Render(synthesizer, 48_000);
            AfPolyCoreTests.NoteOn(synthesizer, 64);
            double largest = 0.0;
            for (int block = 0; block < 20; block++)
            {
                AfPolyCoreTests.Render(synthesizer, 256);
                PolyVoice second = synthesizer.VoiceList.Where(voice => voice.IsActive).OrderByDescending(voice => voice.StartOrder).First();
                largest = Math.Max(largest, Math.Abs(second.LfoValue(0)));
            }

            return largest;
        }

        // Gebunden gespielt: am Juno schwingt der LFO weiter, je Note beginnt die Verzögerung neu.
        Assert.True(SecondVoiceLfo(true) > 0.5, "the shared delay starts again with a legato note");
        Assert.Equal(0.0, SecondVoiceLfo(false));
    }

    [Fact]
    public void DecayCurve_LetsTheReleaseReallyEnd()
    {
        double LevelAfterTheReleaseTime(double? decayCurve)
        {
            MonoEnvelope envelope = new();
            envelope.Prepare(SampleRate);
            envelope.Configure(new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 10.0, SustainLevel = 1.0, ReleaseMilliseconds = 1_000.0, Curve = 0.929, DecayCurve = decayCurve }, 1.0, releaseFollowsDecay: false);
            envelope.Trigger();
            for (int index = 0; index < 4_800; index++)
            {
                envelope.NextSample();
            }

            envelope.ReleaseNote();
            double level = 1.0;
            for (int index = 0; index < 48_000 / 2; index++)
            {
                level = envelope.NextSample();
            }

            double half = level;
            for (int index = 0; index < 48_000 / 2; index++)
            {
                level = envelope.NextSample();
            }

            Console.WriteLine($"Envelope release 1 s, decay curve {decayCurve?.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) ?? "none"}: {20 * Math.Log10(half + 1e-9):F1} dB at half time, {20 * Math.Log10(level + 1e-9):F1} dB at the end");
            return level;
        }

        double juno = MonoEnvelope.DecayCurveFor(0.02);
        Assert.Equal(0.02, MonoEnvelope.DecayRatio(juno), 4);
        Assert.True(LevelAfterTheReleaseTime(juno) < 0.002, "the Juno release has not ended after its time");
    }

    [Fact]
    public void OtherModels_DropTheJunoTraits()
    {
        PolyParameters sound = PolyPresets.FindByIdentifier("poly.juno60-funk")!.CreateParameters();
        Assert.True(sound.IsMixerSumming);
        Assert.True(sound.FilterHeadroomDecibels > 0.0);
        PolyModels.Apply(sound, PolyModel.P5);
        Assert.False(sound.IsMixerSumming);
        Assert.False(sound.Oscillators[0].IsPulseInverted);
        Assert.Equal(0.0, sound.FilterHeadroomDecibels);
        Assert.Equal(20_000.0, sound.NoiseCutoffHz);
        Assert.False(sound.IsLfoDelayShared);
        Assert.Null(sound.AmplitudeEnvelope.DecayCurve);

        // Ein Klang überlebt Speichern und Laden mit allen neuen Größen.
        PolyParameters original = PolyPresets.FindByIdentifier("poly.juno60-whistle")!.CreateParameters();
        PolyParameters decoded = PolySerializer.TryDecode(PolySerializer.Encode(original))!;
        Assert.Equal(PolySerializer.Encode(original), PolySerializer.Encode(decoded));
        Assert.Equal(original.NoiseCutoffHz, decoded.NoiseCutoffHz);
        Assert.Equal(original.AmplitudeEnvelope.DecayCurve, decoded.AmplitudeEnvelope.DecayCurve);
    }
}
