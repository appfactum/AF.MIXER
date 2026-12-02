using AF.Mixer.Dsp.Instruments.Pads;
using static AF.Mixer.Tests.Dsp.AfPadsCoreTests;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Modulation je Pad (kompakte Oberfläche von AF Pads): Anschlag, Zufall, Mod-Hüllkurve, LFO.</summary>
public sealed class AfPadsModulationTests
{
    private const double SampleRate = 48_000.0;

    private static PadsParameters SineKit(double frequency = 220.0, int length = 48_000)
        => SinglePad(Virtual("mod-sine-" + frequency.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + length.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Sine(frequency, 0.5, length)));

    private static PadModulationSettings Modulate(PadSettings pad, PadModulationSource source, PadModulationTarget target, double amount)
    {
        PadModulationSettings modulation = pad.EnsureModulation();
        PadModulationSlot slot = modulation.EnsureSlot(modulation.FirstFreeSlot());
        slot.Source = source;
        slot.Target = target;
        slot.Amount = amount;
        return modulation;
    }

    // Nulldurchgänge (steigend) in einem Fenster → Frequenz in Hz.
    private static double Frequency(float[] samples, int start, int length)
    {
        int crossings = 0;
        for (int index = start + 1; index < start + length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                crossings++;
            }
        }

        return crossings * SampleRate / length;
    }

    private static double Energy(float[] samples, int start, int length)
        => samples.Skip(start).Take(length).Sum(sample => (double)sample * sample);

    [Fact]
    public void Model_NormalizesClonesAndStaysOutOfTheJsonWhenUnused()
    {
        PadsParameters kit = new();
        Assert.False(PadsSerializer.Encode(kit).Contains("Modulation\"", StringComparison.Ordinal));

        PadModulationSettings modulation = kit.Pads[3].EnsureModulation();
        modulation.EnsureSlot(5).Source = PadModulationSource.Lfo;
        modulation.Slots[5].Amount = 4.0;
        modulation.EnvelopeDecayMilliseconds = 0.0;
        modulation.LfoDivisionBeats = 0.3;
        kit.Normalize();
        Assert.Equal(6, modulation.Slots.Count);
        Assert.Equal(1.0, modulation.Slots[5].Amount);
        Assert.Equal(5.0, modulation.EnvelopeDecayMilliseconds);
        Assert.Equal(0.5, modulation.LfoDivisionBeats);

        // Ein vorbereiteter Platz (Stärke ohne Quelle) bleibt, wirkt aber nicht; unbelegte Plätze am Ende fallen weg.
        modulation.Slots[5].Source = PadModulationSource.None;
        kit.Normalize();
        Assert.Equal(6, modulation.Slots.Count);
        Assert.False(modulation.HasActiveSlots);
        modulation.Slots[5].Amount = 0.0;
        kit.Normalize();
        Assert.Empty(modulation.Slots);

        // Kopien sind unabhängig; JSON ohne berechnete Eigenschaften.
        PadsParameters copy = kit.Clone();
        Modulate(copy.Pads[3], PadModulationSource.Random, PadModulationTarget.Pan, 0.4);
        Assert.Empty(kit.Pads[3].Modulation!.Slots);
        string text = PadsSerializer.Encode(copy);
        Assert.False(text.Contains("HasActiveSlots", StringComparison.Ordinal));
        Assert.False(text.Contains("IsActive", StringComparison.Ordinal));
        Assert.False(text.Contains("IsUsed", StringComparison.Ordinal));
        PadsParameters decoded = PadsSerializer.TryDecode(text)!;
        Assert.Equal(PadModulationSource.Random, decoded.Pads[3].Modulation!.Slots[0].Source);
        Assert.Equal(0.4, decoded.Pads[3].Modulation!.Slots[0].Amount, 6);
    }

    [Fact]
    public void WithoutActiveSlots_OutputIsBitIdentical()
    {
        float[] Play(bool withModulation)
        {
            PadsParameters kit = PadsKits.Default.CreateParameters();
            if (withModulation)
            {
                PadModulationSettings modulation = kit.Pads[0].EnsureModulation();
                modulation.EnsureSlot(1).Source = PadModulationSource.Lfo; // Stärke 0: wirkt nicht
            }

            PadsInstrument pads = Create(kit);
            Hit(pads, 36, 0.8f);
            Hit(pads, 42, 0.6f);
            return Render(pads, 12_000).Left;
        }

        Assert.Equal(Play(false), Play(true));
    }

    [Fact]
    public void Velocity_OnPitch_MatchesTheSameTuning()
    {
        PadsParameters modulated = SineKit();
        Modulate(modulated.Pads[0], PadModulationSource.Velocity, PadModulationTarget.Pitch, 0.5);
        PadsParameters tuned = SineKit();
        tuned.Pads[0].TuneSemitones = 12.0;

        PadsInstrument first = Create(modulated);
        Hit(first, 36, 1.0f);
        PadsInstrument second = Create(tuned);
        Hit(second, 36, 1.0f);
        Assert.Equal(Render(second, 4_800).Left, Render(first, 4_800).Left);

        // Halber Anschlag: halbe Stärke, also 6 Halbtöne höher.
        PadsInstrument soft = Create(modulated);
        Hit(soft, 36, 0.5f);
        Assert.InRange(Frequency(Render(soft, 24_000).Left, 0, 24_000), (220.0 * Math.Pow(2.0, 0.5)) - 2.0, (220.0 * Math.Pow(2.0, 0.5)) + 2.0);
    }

    [Fact]
    public void Random_IsReproducibleAndChangesWithEveryHit()
    {
        double[] Levels()
        {
            PadsParameters kit = SineKit();
            Modulate(kit.Pads[0], PadModulationSource.Random, PadModulationTarget.Level, 0.25);
            kit.Pads[0].ChokeGroup = 1;
            PadsInstrument pads = Create(kit);
            List<double> levels = [];
            for (int hit = 0; hit < 6; hit++)
            {
                Hit(pads, 36);
                levels.Add(Energy(Render(pads, 2_400).Left, 0, 2_400));
            }

            return [.. levels];
        }

        double[] first = Levels();
        Assert.Equal(first, Levels());
        Assert.True(first.Distinct().Count() >= 5, "jeder Schlag hat einen eigenen Pegel");
        Assert.True(first.Max() / first.Min() > 2.0, "±6 dB Zufall ist hörbar");
    }

    [Fact]
    public void Envelope_OnPitch_GivesTheDropAndSettles()
    {
        PadsParameters kit = SineKit(110.0);
        PadModulationSettings modulation = Modulate(kit.Pads[0], PadModulationSource.Envelope, PadModulationTarget.Pitch, 0.5);
        modulation.EnvelopeDecayMilliseconds = 100.0;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        float[] output = Render(pads, 48_000).Left;

        // Erste volle Schwingung (zwischen den ersten beiden steigenden Nulldurchgängen).
        int[] rising = [.. Enumerable.Range(1, 4_800).Where(index => output[index - 1] < 0f && output[index] >= 0f).Take(2)];
        double early = SampleRate / (rising[1] - rising[0]);
        double late = Frequency(output, 12_000, 24_000);
        Assert.True(early > 180.0, $"Anfang ist höher (12 HT Abfall): {early:0} Hz");
        Assert.InRange(late, 107.0, 113.0);
    }

    [Fact]
    public void Lfo_OnPan_MovesBetweenTheChannels_WithTempoSync()
    {
        PadsParameters kit = SineKit(440.0, 96_000);
        PadModulationSettings modulation = Modulate(kit.Pads[0], PadModulationSource.Lfo, PadModulationTarget.Pan, 1.0);
        modulation.LfoShape = PadLfoShape.Square;
        modulation.LfoIsSynced = true;
        modulation.LfoDivisionBeats = 1.0; // 120 BPM: ein Durchlauf je 0,5 s
        PadsInstrument pads = Create(kit);
        pads.SetTempo(120.0);
        Hit(pads, 36);
        (float[] left, float[] right) = Render(pads, 48_000);

        // Erste Hälfte des Durchlaufs rechts, zweite links (mit Rampe an den Kanten).
        Assert.True(Energy(right, 2_400, 9_600) > 50.0 * Energy(left, 2_400, 9_600));
        Assert.True(Energy(left, 14_400, 9_600) > 50.0 * Energy(right, 14_400, 9_600));
        Assert.True(Energy(right, 26_400, 9_600) > 50.0 * Energy(left, 26_400, 9_600), "nach 0,5 s wieder rechts");
    }

    [Fact]
    public void Lfo_OnLevel_RampsWithoutClicks()
    {
        PadsParameters kit = SinglePad(Virtual("mod-dc", Constant(0.5f, 48_000)));
        PadModulationSettings modulation = Modulate(kit.Pads[0], PadModulationSource.Lfo, PadModulationTarget.Level, 0.5);
        modulation.LfoShape = PadLfoShape.Square;
        modulation.LfoIsSynced = false;
        modulation.LfoRateHertz = 20.0;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        float[] output = Render(pads, 24_000).Left;

        double step = output.Skip(200).Zip(output.Skip(201)).Max(pair => Math.Abs((double)pair.Second - pair.First));
        Assert.True(step < 0.05, $"Sprung je Sample {step:0.000}");
        Assert.True(output.Skip(200).Max() / output.Skip(200).Where(sample => sample > 0f).Min() > 10.0, "±12 dB Rechteck");
    }

    [Fact]
    public void Lfo_Retrigger_RestartsEveryHit_FreeRunningDoesNot()
    {
        float[] FirstSamples(bool retrigger, int gap)
        {
            PadsParameters kit = SinglePad(Virtual("mod-dc-2", Constant(0.5f, 24_000)));
            PadModulationSettings modulation = Modulate(kit.Pads[0], PadModulationSource.Lfo, PadModulationTarget.Level, 0.5);
            modulation.LfoShape = PadLfoShape.Sine;
            modulation.LfoIsSynced = false;
            modulation.LfoRateHertz = 3.0;
            modulation.LfoRetrigger = retrigger;
            PadsInstrument pads = Create(kit);
            Render(pads, gap);
            Hit(pads, 36);
            return [.. Render(pads, 256).Left.Take(64)];
        }

        Assert.Equal(FirstSamples(retrigger: true, 1_024), FirstSamples(retrigger: true, 5_120));
        Assert.NotEqual(FirstSamples(retrigger: false, 1_024), FirstSamples(retrigger: false, 5_120));
    }

    [Fact]
    public void Velocity_OnStart_AndLength_ShapeThePlayedPart()
    {
        float[] ramp = [.. Enumerable.Range(0, 48_000).Select(index => index / 48_000f)];
        PadsParameters kit = SinglePad(Virtual("mod-ramp", ramp));
        Modulate(kit.Pads[0], PadModulationSource.Velocity, PadModulationTarget.Start, 0.5);
        PadsInstrument pads = Create(kit);
        Hit(pads, 36, 1.0f);
        float[] output = Render(pads, 2_000).Left;

        // Halber Ausschnitt übersprungen: der Klang beginnt bei 0,5 (nach der kurzen Blende).
        Assert.Equal(0.5 * PadsInstrument.OutputHeadroom, output[600], 2);

        PadsParameters shortened = SineKit(220.0, 48_000);
        shortened.Pads[0].EnvelopeMode = PadEnvelopeMode.Ahd;
        shortened.Pads[0].HoldMilliseconds = 0.0;
        shortened.Pads[0].DecayMilliseconds = 400.0;
        Modulate(shortened.Pads[0], PadModulationSource.Velocity, PadModulationTarget.Length, -0.75);
        PadsInstrument soft = Create(shortened);
        Hit(soft, 36, 0.0001f);
        PadsInstrument hard = Create(shortened);
        Hit(hard, 36, 1.0f);
        double longTail = Energy(Render(soft, 24_000).Left, 4_800, 9_600);
        double shortTail = Energy(Render(hard, 24_000).Left, 4_800, 9_600);
        Assert.True(longTail > 20.0 * shortTail, "fester Anschlag kürzt die Hüllkurve auf ein Viertel");
    }

    [Fact]
    public void LiveModulation_ReportsTheNewestVoice()
    {
        PadsParameters kit = SineKit();
        Modulate(kit.Pads[0], PadModulationSource.Velocity, PadModulationTarget.Cutoff, 0.5);
        PadsInstrument pads = Create(kit);
        Assert.True(double.IsNaN(pads.LiveModulation(0, PadModulationTarget.Cutoff)));
        Hit(pads, 36, 0.5f);
        Render(pads, 256);
        Assert.Equal(1.5, pads.LiveModulation(0, PadModulationTarget.Cutoff), 6);
        Assert.Equal(0.0, pads.LiveModulation(0, PadModulationTarget.Pitch));
        Assert.True(double.IsNaN(pads.LiveModulation(1, PadModulationTarget.Cutoff)));
    }
}
