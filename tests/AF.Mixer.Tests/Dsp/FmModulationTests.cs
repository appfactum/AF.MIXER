using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Fm;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Etappe 4: Stimmenfilter, LFO 2/3, Modulations-Hüllkurven, Modulationsmatrix, Tonhöhenrad, Aftertouch und MPE.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class FmModulationTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    [Fact]
    public void PitchBend_ShiftsByTheConfiguredRange()
    {
        FmPatch patch = SineCarrier();
        patch.PitchBendRange = 12;

        double unbent = Frequency(Render(patch, [Note(0, 69)], 0.5), 0.1);
        double bent = Frequency(Render(patch, [Note(0, 69), new TimedEvent(0.0, new MidiEvent(0, MidiEventType.PitchBend, 0, 1f))], 0.5), 0.1);
        double halfDown = Frequency(Render(patch, [Note(0, 69), new TimedEvent(0.0, new MidiEvent(0, MidiEventType.PitchBend, 0, -0.5f))], 0.5), 0.1);

        Assert.InRange(unbent, 436.0, 444.0);
        Assert.InRange(bent, 872.0, 888.0);
        Assert.InRange(halfDown, 308.0, 315.0);
    }

    [Fact]
    public void Mpe_BendsOnlyTheNoteOnItsOwnChannel()
    {
        FmPatch patch = SineCarrier();
        patch.PitchBendRange = 12;
        patch.MpePitchBendRange = 12;
        TimedEvent[] events =
        [
            new(0.0, new MidiEvent(0, MidiEventType.NoteOn, 57, 0.9f, 1)),
            new(0.0, new MidiEvent(0, MidiEventType.NoteOn, 69, 0.9f, 2)),
            new(0.0, new MidiEvent(0, MidiEventType.PitchBend, 0, 1f, 2)),
        ];

        patch.IsMpeEnabled = true;
        float[] mpe = Render(patch, events, 0.5);
        patch.IsMpeEnabled = false;
        float[] global = Render(patch, events, 0.5);

        // MPE: 220 Hz bleibt, 440 Hz wird 880 Hz. Ohne MPE wirkt das Rad auf beide: 440 Hz und 880 Hz.
        Assert.True(Magnitude(mpe, 220.0) > 10.0 * Magnitude(mpe, 440.0));
        Assert.True(Magnitude(mpe, 880.0) > 10.0 * Magnitude(mpe, 440.0) * 0.1);
        Assert.True(Magnitude(global, 440.0) > 10.0 * Magnitude(global, 220.0));
        Assert.True(Magnitude(global, 880.0) > 10.0 * Magnitude(global, 220.0));
    }

    [Fact]
    public void Mpe_KeepsTwoFingersOnTheSameKeyApart()
    {
        FmPatch patch = SineCarrier();
        patch.IsMpeEnabled = true;
        FmSynthesizer synthesizer = Prepared(patch);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.9f, 1));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.9f, 2));
        Assert.Equal(2, synthesizer.ActiveVoiceCount);

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 60, 0f, 2));
        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        for (int block = 0; block < 100; block++)
        {
            synthesizer.Render(left, right);
        }

        Assert.Equal(1, synthesizer.ActiveVoiceCount);
    }

    [Fact]
    public void LowPassFilter_DarkensASaw()
    {
        FmPatch patch = SineCarrier();
        patch.Operator(1).Waveform = FmWaveform.Saw;
        float[] open = Render(patch, [Note(0, 48)], 0.4);
        patch.Filter.Type = FmFilterType.LowPass24;
        patch.Filter.CutoffHz = 400.0;
        patch.Filter.KeyTracking = 0.0;
        float[] filtered = Render(patch, [Note(0, 48)], 0.4);

        Assert.True(Brightness(filtered) < Brightness(open) * 0.25, $"{Brightness(filtered)} vs {Brightness(open)}");
        Assert.True(Rms(filtered) > Rms(open) * 0.3);
    }

    [Fact]
    public void FilterTypes_AllStayBoundedWithFullResonanceAndDrive()
    {
        FmPatch patch = SineCarrier();
        patch.Operator(1).Waveform = FmWaveform.Square;
        patch.Filter.Resonance = 1.0;
        patch.Filter.Drive = 1.0;
        foreach (FmFilterType type in Enum.GetValues<FmFilterType>().Where(type => type != FmFilterType.Off))
        {
            patch.Filter.Type = type;
            patch.Filter.CutoffHz = 1_000.0;
            float[] output = Render(patch, [Note(0, 36), Note(0, 60), Note(0, 84)], 0.4);
            Assert.All(output, sample => Assert.True(float.IsFinite(sample)));
            Assert.InRange(Peak(output), 0.005, 2.0);
        }
    }

    [Fact]
    public void FilterEnvelope_OpensAndClosesTheFilter()
    {
        FmPatch patch = SineCarrier();
        patch.Operator(1).Waveform = FmWaveform.Saw;
        patch.Filter.Type = FmFilterType.LowPass12;
        patch.Filter.CutoffHz = 150.0;
        patch.Filter.KeyTracking = 0.0;
        patch.Filter.EnvelopeAmount = 1.0;
        patch.ModEnvelope1.AttackSeconds = 0.0;
        patch.ModEnvelope1.DecaySeconds = 0.3;
        patch.ModEnvelope1.Sustain = 0.0;
        float[] output = Render(patch, [Note(0, 48)], 1.0);

        double early = Brightness(output[(int)(0.01 * SampleRate)..(int)(0.06 * SampleRate)]);
        double late = Brightness(output[(int)(0.8 * SampleRate)..(int)(0.95 * SampleRate)]);
        Assert.True(early > late * 4.0, $"{early} vs {late}");
    }

    [Fact]
    public void Lfo2ToVolume_GivesTremolo()
    {
        FmPatch patch = SineCarrier();
        patch.Lfo2.RateHz = 5.0;
        patch.Lfo2.Waveform = FmLfoWaveform.Square;
        Slot(patch, 0, FmModulationSource.Lfo2, FmModulationDestination.Volume, -0.5);
        float[] output = Render(patch, [Note(0, 69)], 1.0);

        double[] blockLevels = [.. Enumerable.Range(0, 39).Select(block => Rms(output[(block * 1_200)..((block + 1) * 1_200)]))];
        Assert.True(blockLevels.Max() > blockLevels.Min() * 8.0, $"{blockLevels.Max()} / {blockLevels.Min()}");
    }

    [Fact]
    public void Via_ScalesTheAmount_AndAZeroViaChangesNothing()
    {
        FmPatch plain = SineCarrier();
        FmPatch withSlot = plain.Clone();
        withSlot.Lfo2.RateHz = 6.0;
        FmModulationSlot slot = Slot(withSlot, 0, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.1);
        slot.Via = FmModulationSource.ModWheel;

        float[] reference = Render(plain, [Note(0, 69)], 0.5);
        float[] wheelDown = Render(withSlot, [Note(0, 69)], 0.5);
        float[] wheelUp = Render(withSlot, [new TimedEvent(0.0, new MidiEvent(0, MidiEventType.ModulationWheel, 0, 1f)), Note(0, 69)], 0.5);

        Assert.Equal(reference, wheelDown);
        Assert.NotEqual(reference, wheelUp);
    }

    [Fact]
    public void Aftertouch_OnModulatorLevels_Brightens()
    {
        FmPatch patch = TwoOperatorFm(modulatorLevel: 60);
        Slot(patch, 0, FmModulationSource.Aftertouch, FmModulationDestination.ModulatorLevels, 0.5);
        float[] untouched = Render(patch, [Note(0, 57)], 0.4);
        float[] pressed = Render(patch, [Note(0, 57), new TimedEvent(0.0, new MidiEvent(0, MidiEventType.ChannelPressure, 0, 1f))], 0.4);
        float[] polyOtherKey = Render(patch, [Note(0, 57), new TimedEvent(0.0, new MidiEvent(0, MidiEventType.PolyPressure, 64, 1f))], 0.4);
        float[] polySameKey = Render(patch, [Note(0, 57), new TimedEvent(0.01, new MidiEvent(0, MidiEventType.PolyPressure, 57, 1f))], 0.4);

        Assert.True(Brightness(pressed) > Brightness(untouched) * 2.0);
        Assert.Equal(untouched, polyOtherKey);
        Assert.True(Brightness(polySameKey) > Brightness(untouched) * 2.0);
    }

    [Fact]
    public void OperatorPitchAndLevelDestinations_ChangeOnlyTheirOperator()
    {
        FmPatch patch = SineCarrier();
        Slot(patch, 0, FmModulationSource.Macro1, FmModulationDestination.Operator1Pitch, 1.0);
        patch.MacroValues[0] = 1.0;
        Assert.InRange(Frequency(Render(patch, [Note(0, 57)], 0.5), 0.1), 435.0, 445.0);

        patch.ModulationSlots[0].Destination = FmModulationDestination.Operator1Level;
        patch.ModulationSlots[0].Amount = -0.25;
        double quieter = Rms(Render(patch, [Note(0, 57)], 0.5)[4_800..]);
        double normal = Rms(Render(SineCarrier(), [Note(0, 57)], 0.5)[4_800..]);
        Assert.InRange(20.0 * Math.Log10(quieter / normal), -13.0, -11.0);
    }

    [Fact]
    public void ModEnvelope_FollowsItsStages()
    {
        FmPatch patch = SineCarrier();
        patch.ModEnvelope2.DelaySeconds = 0.1;
        patch.ModEnvelope2.AttackSeconds = 0.1;
        patch.ModEnvelope2.DecaySeconds = 0.0;
        patch.ModEnvelope2.Sustain = 1.0;
        patch.ModEnvelope2.ReleaseSeconds = 0.0;
        Slot(patch, 0, FmModulationSource.ModEnvelope2, FmModulationDestination.Volume, -1.0);
        float[] output = Render(patch, [Note(0, 69), new TimedEvent(0.5, new MidiEvent(0, MidiEventType.NoteOff, 69, 0f))], 0.8);

        double beforeDelay = Rms(output[(int)(0.02 * SampleRate)..(int)(0.08 * SampleRate)]);
        double sustained = Rms(output[(int)(0.3 * SampleRate)..(int)(0.45 * SampleRate)]);
        Assert.True(beforeDelay > sustained * 30.0, $"{beforeDelay} vs {sustained}");
    }

    [Fact]
    public void TempoSyncedLfo_FollowsTheSongTempo()
    {
        FmLfoSettings lfo = new() { IsTempoSynced = true, SyncDivision = 7 };
        Assert.Equal("1/4", FmLfoSettings.SyncDivisionNames[7]);
        Assert.Equal(2.0, lfo.EffectiveRateHz(120.0), 9);
        Assert.Equal(1.5, lfo.EffectiveRateHz(90.0), 9);
        Assert.Equal(FmLfoSettings.SyncDivisionBeats.Length, FmLfoSettings.SyncDivisionNames.Length);

        FmPatch patch = SineCarrier();
        patch.Lfo2.IsTempoSynced = true;
        patch.Lfo2.SyncDivision = 7;
        patch.Lfo2.Waveform = FmLfoWaveform.Square;
        Slot(patch, 0, FmModulationSource.Lfo2, FmModulationDestination.Volume, -0.5);
        FmSynthesizer synthesizer = Prepared(patch);
        synthesizer.SetTempo(60.0);
        float[] output = RenderWith(synthesizer, [Note(0, 69)], 2.0);

        // Viertel bei 60 BPM = 1 Hz: das Rechteck beginnt oben (leiser), nach einer halben Sekunde wird es laut.
        double quietHalf = Rms(output[(int)(0.05 * SampleRate)..(int)(0.45 * SampleRate)]);
        double loudHalf = Rms(output[(int)(0.55 * SampleRate)..(int)(0.95 * SampleRate)]);
        double nextQuietHalf = Rms(output[(int)(1.05 * SampleRate)..(int)(1.45 * SampleRate)]);
        Assert.True(loudHalf > 6.0 * quietHalf, $"{loudHalf} vs {quietHalf}");
        Assert.True(loudHalf > 6.0 * nextQuietHalf, $"{loudHalf} vs {nextQuietHalf}");
    }

    [Fact]
    public void NewSettings_SurviveJsonAndAreCleaned()
    {
        FmPatch patch = SineCarrier();
        patch.Filter.Type = FmFilterType.BandPass;
        patch.Filter.CutoffHz = 1_234.0;
        patch.Lfo3.IsTempoSynced = true;
        patch.Lfo3.SyncDivision = 10;
        patch.ModEnvelope2.ReleaseSeconds = 2.5;
        Slot(patch, 3, FmModulationSource.Slide, FmModulationDestination.FilterCutoff, 0.4).Via = FmModulationSource.Macro2;
        patch.MacroValues[2] = 0.75;
        patch.IsMpeEnabled = true;
        patch.PitchBendRange = 7;

        FmPatch copy = FmPatchSerializer.TryDecode(FmPatchSerializer.Encode(patch))!;
        Assert.Equal(FmFilterType.BandPass, copy.Filter.Type);
        Assert.Equal(1_234.0, copy.Filter.CutoffHz);
        Assert.True(copy.Lfo3.IsTempoSynced);
        Assert.Equal(10, copy.Lfo3.SyncDivision);
        Assert.Equal(2.5, copy.ModEnvelope2.ReleaseSeconds);
        Assert.Equal(FmModulationSource.Slide, copy.ModulationSlots[3].Source);
        Assert.Equal(FmModulationSource.Macro2, copy.ModulationSlots[3].Via);
        Assert.Equal(0.4, copy.ModulationSlots[3].Amount);
        Assert.Equal(0.75, copy.MacroValues[2]);
        Assert.True(copy.IsMpeEnabled);
        Assert.Equal(7, copy.PitchBendRange);

        string broken = FmPatchSerializer.Encode(patch).Replace("\"CutoffHz\":1234", "\"CutoffHz\":-5", StringComparison.Ordinal);
        Assert.Equal(FmFilterSettings.MinimumCutoffHz, FmPatchSerializer.TryDecode(broken)!.Filter.CutoffHz);

        // Ältere Klänge ohne die neuen Felder laden mit Standardwerten.
        FmPatch old = FmPatchSerializer.TryDecode("fm8:{\"Name\":\"OLD\"}")!;
        Assert.Equal(FmFilterType.Off, old.Filter.Type);
        Assert.Equal(FmPatch.ModulationSlotCount, old.ModulationSlots.Length);
        Assert.Equal(2, old.PitchBendRange);
    }

    [Fact]
    public void FullModulation_With32Voices_RendersFasterThanRealTime()
    {
        FmPatch patch = TwoOperatorFm(modulatorLevel: 80);
        patch.Filter.Type = FmFilterType.LowPass24;
        patch.Filter.EnvelopeAmount = 0.5;
        Slot(patch, 0, FmModulationSource.Lfo2, FmModulationDestination.Pitch, 0.01);
        Slot(patch, 1, FmModulationSource.Lfo3, FmModulationDestination.Pan, 0.5);
        Slot(patch, 2, FmModulationSource.ModEnvelope2, FmModulationDestination.ModulatorLevels, 0.2);
        Slot(patch, 3, FmModulationSource.Velocity, FmModulationDestination.FilterCutoff, 0.3);
        FmSynthesizer synthesizer = Prepared(patch);
        for (int note = 0; note < FmSynthesizer.VoiceCount; note++)
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 36 + note, 0.8f));
        }

        float[] left = new float[BlockSize];
        float[] right = new float[BlockSize];
        int blocks = (int)(2.0 * SampleRate / BlockSize);
        Stopwatch stopwatch = Stopwatch.StartNew();
        for (int block = 0; block < blocks; block++)
        {
            synthesizer.Render(left, right);
        }

        stopwatch.Stop();
        Assert.True(stopwatch.Elapsed.TotalSeconds < 2.0 * CpuBudgetGroup.Factor, stopwatch.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
    }

    internal static FmModulationSlot Slot(FmPatch patch, int index, FmModulationSource source, FmModulationDestination destination, double amount)
    {
        FmModulationSlot slot = patch.ModulationSlots[index];
        slot.Source = source;
        slot.Destination = destination;
        slot.Amount = amount;
        return slot;
    }

    private static TimedEvent Note(double seconds, int noteNumber) => new(seconds, new MidiEvent(0, MidiEventType.NoteOn, noteNumber, 0.9f));

    private static FmPatch SineCarrier()
    {
        FmPatch patch = new() { Name = "TEST" };
        for (int operatorNumber = 2; operatorNumber <= 8; operatorNumber++)
        {
            patch.Operator(operatorNumber).IsEnabled = false;
        }

        patch.Operator(1).IsCarrier = true;
        patch.Operator(1).OutputLevel = 99;
        return patch;
    }

    private static FmPatch TwoOperatorFm(int modulatorLevel)
    {
        FmPatch patch = SineCarrier();
        patch.Operator(2).IsEnabled = true;
        patch.Operator(2).OutputLevel = modulatorLevel;
        patch.SetModulationDepth(2, 1, 1.0);
        return patch;
    }

    private static FmSynthesizer Prepared(FmPatch patch)
    {
        FmSynthesizer synthesizer = new(patch);
        synthesizer.Prepare(SampleRate, BlockSize);
        return synthesizer;
    }

    private static float[] Render(FmPatch patch, TimedEvent[] events, double seconds) => RenderWith(Prepared(patch), events, seconds);

    private static float[] RenderWith(FmSynthesizer synthesizer, TimedEvent[] events, double seconds)
    {
        int totalBlocks = (int)(seconds * SampleRate / BlockSize);
        float[] left = new float[totalBlocks * BlockSize];
        float[] right = new float[totalBlocks * BlockSize];
        for (int blockIndex = 0; blockIndex < totalBlocks; blockIndex++)
        {
            foreach (TimedEvent timed in events.Where(timed => (int)(timed.Seconds * SampleRate / BlockSize) == blockIndex))
            {
                synthesizer.HandleEvent(timed.Event);
            }

            synthesizer.Render(left.AsSpan(blockIndex * BlockSize, BlockSize), right.AsSpan(blockIndex * BlockSize, BlockSize));
        }

        return left;
    }

    // Frequenz aus den steigenden Nulldurchgängen ab einer Startzeit.
    private static double Frequency(float[] samples, double fromSeconds)
    {
        int start = (int)(fromSeconds * SampleRate);
        int first = -1;
        int last = -1;
        int crossings = 0;
        for (int index = start + 1; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                first = first < 0 ? index : first;
                last = index;
                crossings++;
            }
        }

        return crossings < 2 ? 0.0 : (crossings - 1) * SampleRate / (last - first);
    }

    private static double Magnitude(float[] samples, double frequencyHz)
    {
        int start = (int)(0.1 * SampleRate);
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = start; index < samples.Length; index++)
        {
            double angle = 2.0 * Math.PI * frequencyHz * index / SampleRate;
            real += samples[index] * Math.Cos(angle);
            imaginary -= samples[index] * Math.Sin(angle);
        }

        return Math.Sqrt((real * real) + (imaginary * imaginary)) / (samples.Length - start);
    }

    private static double Peak(float[] samples) => samples.Max(sample => Math.Abs(sample));

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));

    private static double Brightness(float[] samples)
    {
        double differenceEnergy = 0.0;
        for (int index = 1; index < samples.Length; index++)
        {
            double difference = samples[index] - samples[index - 1];
            differenceEnergy += difference * difference;
        }

        return differenceEnergy / Math.Max(1e-12, samples.Sum(sample => (double)sample * sample));
    }

    private readonly record struct TimedEvent(double Seconds, MidiEvent Event);
}
