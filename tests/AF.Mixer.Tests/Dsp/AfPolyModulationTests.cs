using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Bewegung von AF Poly (Etappe P4): LFOs mit Verzögerung, Vibrato, Matrix, Makros, MPE, Pad, Effekte.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPolyModulationTests
{
    private const double SampleRate = 48_000.0;

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += (double)sample * sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    private static PolyModulationSlot Slot(PolyParameters parameters, int index, PolyModSource source, PolyModDestination destination, double amount, PolyModSource via = PolyModSource.None)
    {
        PolyModulationSlot slot = parameters.Matrix[index];
        slot.Source = source;
        slot.Destination = destination;
        slot.Amount = amount;
        slot.Via = via;
        return slot;
    }

    private static PolyVoice Playing(PolySynthesizer synthesizer) => synthesizer.VoiceList.First(voice => voice.IsActive);

    [Fact]
    public void Lfo1Delay_HoldsTheModulationBack_ThenFadesItIn()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
        parameters.Lfos[0] = new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 6.0, IsPerVoice = true, IsRetriggered = true, DelayMilliseconds = 300.0, FadeMilliseconds = 200.0 };
        Slot(parameters, 0, PolyModSource.Lfo1, PolyModDestination.Pitch, 0.02);
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, 69);
        double early = 0.0;
        double late = 0.0;
        for (int block = 0; block < 200; block++)
        {
            AfPolyCoreTests.Render(synthesizer, 256);
            double milliseconds = (block + 1) * 256 * 1_000.0 / SampleRate;
            double value = Math.Abs(Playing(synthesizer).LfoValue(0));
            if (milliseconds < 290.0)
            {
                early = Math.Max(early, value);
            }
            else if (milliseconds > 520.0)
            {
                late = Math.Max(late, value);
            }
        }

        Assert.Equal(0.0, early);
        Assert.True(late > 0.9, $"LFO after the fade only {late:F2}");

        // Hörbar: die Tonhöhe schwankt erst nach der Verzögerung.
        synthesizer.Reset();
        AfPolyCoreTests.NoteOn(synthesizer, 69);
        float[] output = AfPolyCoreTests.Render(synthesizer, 48_000).Left;
        (double earlyMin, double earlyMax) = FrequencyRange(output, 1_200, 12_000);
        (double lateMin, double lateMax) = FrequencyRange(output, 28_800, 48_000);
        Assert.True(earlyMax - earlyMin < 0.5, $"vibrato during the delay: {earlyMax - earlyMin:F2} Hz");
        Assert.True(lateMax - lateMin > 15.0, $"vibrato after the fade only {lateMax - lateMin:F2} Hz");
    }

    [Fact]
    public void ModWheel_BringsInTheVibratoOfLfo2()
    {
        (double Min, double Max) Range(float wheel)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
            parameters.ModWheelVibrato = 0.5;
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.ModulationWheel, 0, wheel));
            AfPolyCoreTests.NoteOn(synthesizer, 69);
            float[] output = AfPolyCoreTests.Render(synthesizer, 48_000).Left;
            return FrequencyRange(output, 4_800, 48_000);
        }

        (double still, double stillMax) = Range(0f);
        (double moving, double movingMax) = Range(1f);
        Console.WriteLine($"AF Poly mod-wheel vibrato: {stillMax - still:F2} Hz without, {movingMax - moving:F1} Hz with the wheel");
        Assert.True(stillMax - still < 0.1);
        Assert.True(movingMax - moving > 20.0);
    }

    [Fact]
    public void Matrix_VelocityOpensTheFilter()
    {
        double Brightness(float velocity)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: 400.0);
            Slot(parameters, 3, PolyModSource.Velocity, PolyModDestination.Cutoff, 0.6);
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 48, velocity);
            float[] output = AfPolyCoreTests.Render(synthesizer, 24_000).Left;
            double energy = 0.0;
            double difference = 0.0;
            for (int index = 4_801; index < output.Length; index++)
            {
                energy += (double)output[index] * output[index];
                double delta = output[index] - output[index - 1];
                difference += delta * delta;
            }

            return difference / energy;
        }

        double soft = Brightness(0.2f);
        double hard = Brightness(1.0f);
        Console.WriteLine($"AF Poly velocity → cutoff: brightness {soft:E2} soft, {hard:E2} hard");
        Assert.True(hard > soft * 4.0);
    }

    [Fact]
    public void LiveModulation_ReadsTheNewestVoiceOfALayer_ForTheEditor()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean();
        Slot(parameters, 0, PolyModSource.Velocity, PolyModDestination.Cutoff, 0.5);
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        Assert.True(double.IsNaN(synthesizer.LiveModulation(PolyModDestination.Cutoff, isSecondLayer: false)));

        AfPolyCoreTests.NoteOn(synthesizer, 60, 0.4f);
        AfPolyCoreTests.Render(synthesizer, 512);
        AfPolyCoreTests.NoteOn(synthesizer, 64, 1.0f);
        AfPolyCoreTests.Render(synthesizer, 512);
        Assert.Equal(0.5, synthesizer.LiveModulation(PolyModDestination.Cutoff, isSecondLayer: false), 3);
        Assert.Equal(0.0, synthesizer.LiveModulation(PolyModDestination.Pan, isSecondLayer: false), 6);
        Assert.True(double.IsNaN(synthesizer.LiveModulation(PolyModDestination.Cutoff, isSecondLayer: true)));
    }

    [Fact]
    public void Matrix_MacrosViaAndAllDestinations_Work()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean();
        Slot(parameters, 0, PolyModSource.Macro1, PolyModDestination.Amplitude, -1.0);
        Slot(parameters, 1, PolyModSource.Macro2, PolyModDestination.Cutoff, 0.5, via: PolyModSource.ModWheel);
        Slot(parameters, 2, PolyModSource.KeyTrack, PolyModDestination.Pan, 1.0);
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, 72);
        (float[] open, float[] openRight) = AfPolyCoreTests.Render(synthesizer, 9_600);
        Assert.True(Rms(open.AsSpan(4_800)) > 0.01, "silent before the macro");
        Assert.True(Rms(openRight.AsSpan(4_800)) > Rms(open.AsSpan(4_800)) * 2.0, "key track does not pan to the right");
        Assert.Equal(0.5, Playing(synthesizer).Modulation(PolyModDestination.Pan), 6);
        Assert.Equal(0.0, Playing(synthesizer).Modulation(PolyModDestination.Cutoff), 6);

        // Makro 2 wirkt über das Modulationsrad.
        parameters.MacroValues[1] = 1.0;
        synthesizer.LoadParameters(parameters.Normalize());
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.ModulationWheel, 0, 0.5f));
        AfPolyCoreTests.Render(synthesizer, 512);
        Assert.Equal(0.25, Playing(synthesizer).Modulation(PolyModDestination.Cutoff), 6);

        // Makro 1 auf voll schließt den Verstärker.
        parameters.MacroValues[0] = 1.0;
        synthesizer.LoadParameters(parameters.Normalize());
        float[] closed = AfPolyCoreTests.Render(synthesizer, 9_600).Left;
        Assert.True(Rms(closed.AsSpan(4_800)) < 1e-4, $"macro 1 does not close the amplifier: {Rms(closed.AsSpan(4_800)):E2}");

        // Jedes Ziel ist erreichbar.
        PolyParameters every = AfPolyCoreTests.Clean();
        PolyModDestination[] destinations = [.. Enum.GetValues<PolyModDestination>().Where(destination => destination != PolyModDestination.None)];
        foreach (PolyModDestination[] group in destinations.Chunk(PolyParameters.MatrixSlotCount))
        {
            for (int index = 0; index < PolyParameters.MatrixSlotCount; index++)
            {
                Slot(every, index, index < group.Length ? PolyModSource.RandomPerNote : PolyModSource.None, index < group.Length ? group[index] : PolyModDestination.None, 0.3);
            }

            PolySynthesizer all = AfPolyCoreTests.Create(every.Normalize());
            AfPolyCoreTests.NoteOn(all, 60);
            (float[] left, _) = AfPolyCoreTests.Render(all, 24_000);
            Assert.All(left, value => Assert.True(float.IsFinite(value)));
        }
    }

    [Fact]
    public void Mpe_GivesEachNoteItsOwnBendAndPressure()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
        parameters.IsMpeEnabled = true;
        parameters.MpePitchBendRange = 2.0;
        Slot(parameters, 0, PolyModSource.Aftertouch, PolyModDestination.Amplitude, -0.5);
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 69, 0.8f, Channel: 1));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.PitchBend, 0, 0.5f, Channel: 2));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.ChannelPressure, 0, 1.0f, Channel: 2));
        float[] untouched = AfPolyCoreTests.Render(synthesizer, 24_000).Left;
        Assert.InRange(AfPolyCoreTests.MeasureFrequency(untouched, 4_800, 19_200), 439.9, 440.1);
        Assert.Equal(0.0, Playing(synthesizer).Modulation(PolyModDestination.Amplitude), 6);

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.PitchBend, 0, 0.5f, Channel: 1));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.ChannelPressure, 0, 1.0f, Channel: 1));
        float[] bent = AfPolyCoreTests.Render(synthesizer, 24_000).Left;
        double expected = 440.0 * Math.Pow(2.0, 1.0 / 12.0);
        Assert.InRange(AfPolyCoreTests.MeasureFrequency(bent, 4_800, 19_200), expected - 0.2, expected + 0.2);
        Assert.Equal(-0.5, Playing(synthesizer).Modulation(PolyModDestination.Amplitude), 6);
    }

    [Fact]
    public void GlobalLfo_IsShared_PerVoiceLfoStartsWithEachNote()
    {
        double Difference(bool isPerVoice)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean();
            parameters.Lfos[0] = new WaveLfoSettings { Shape = WaveLfoShape.Triangle, RateHz = 1.3, IsPerVoice = isPerVoice, IsRetriggered = true };
            Slot(parameters, 0, PolyModSource.Lfo1, PolyModDestination.Cutoff, 0.1);
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 48);
            AfPolyCoreTests.Render(synthesizer, 9_984);
            AfPolyCoreTests.NoteOn(synthesizer, 55);
            AfPolyCoreTests.Render(synthesizer, 4_096);
            PolyVoice[] voices = [.. synthesizer.VoiceList.Where(voice => voice.IsActive)];
            return Math.Abs(voices[0].LfoValue(0) - voices[1].LfoValue(0));
        }

        Assert.True(Difference(isPerVoice: false) < 1e-9);
        Assert.True(Difference(isPerVoice: true) > 0.1);
    }

    [Fact]
    public void Chorus_FollowsTheJuno_WideButMonoCompatible()
    {
        Assert.True(PolyChorus.RateHz(PolyChorusMode.One) < 1.0);
        Assert.True(PolyChorus.RateHz(PolyChorusMode.Two) < 1.0);
        Assert.True(PolyChorus.RateHz(PolyChorusMode.Two) > PolyChorus.RateHz(PolyChorusMode.One));
        Assert.True(PolyChorus.RateHz(PolyChorusMode.Both) > 5.0);

        foreach (PolyChorusMode mode in new[] { PolyChorusMode.One, PolyChorusMode.Two, PolyChorusMode.Both, PolyChorusMode.Ensemble })
        {
            PolyChorus chorus = new();
            chorus.Prepare(SampleRate);
            uint state = 0x1234_5678u;
            float[] dry = new float[96_000];
            for (int index = 0; index < dry.Length; index++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                dry[index] = (float)(((state / (double)uint.MaxValue) * 2.0) - 1.0) * 0.3f;
            }

            float[] left = (float[])dry.Clone();
            float[] right = (float[])dry.Clone();
            for (int offset = 0; offset < dry.Length; offset += 256)
            {
                chorus.Process(left.AsSpan(offset, 256), right.AsSpan(offset, 256), mode, 0.5, 1.0);
            }

            double correlation = Correlation(left.AsSpan(9_600), right.AsSpan(9_600));
            float[] sum = [.. left.Zip(right, (first, second) => 0.5f * (first + second))];
            double sumLevel = Rms(sum.AsSpan(9_600)) / Rms(dry.AsSpan(9_600));
            Console.WriteLine($"AF Poly chorus {mode}: L/R correlation {correlation:F2}, mono sum {20 * Math.Log10(sumLevel):F1} dB");
            if (mode == PolyChorusMode.Both)
            {
                // I+II am Juno-60: beide Kanäle gleich, kaum Breite (wie ein schnelles Vibrato).
                Assert.True(correlation > 0.97, $"{mode}: should be nearly mono ({correlation:F2})");
            }
            else
            {
                Assert.True(correlation < 0.97, $"{mode}: not wide ({correlation:F2})");
            }

            Assert.True(sumLevel > 0.85, $"{mode}: mono sum drops to {sumLevel:F2}");
        }
    }

    [Fact]
    public void JunoChorus_FollowsTheMeasuredBucketBrigade()
    {
        // Messwerte Juno-60: I und II 1,66–5,35 ms, I+II 3,3–3,7 ms; 256 Stufen, Verzögerung = Stufen / (2 · Takt).
        Assert.Equal(0.513, PolyChorus.RateHz(PolyChorusMode.One), 6);
        Assert.Equal(0.863, PolyChorus.RateHz(PolyChorusMode.Two), 6);
        Assert.Equal(9.75, PolyChorus.RateHz(PolyChorusMode.Both), 6);
        Assert.Equal(1.66, PolyChorus.DelayAt(PolyChorusMode.One, -1.0), 6);
        Assert.Equal(5.35, PolyChorus.DelayAt(PolyChorusMode.Two, 1.0), 6);
        Assert.Equal(3.3, PolyChorus.DelayAt(PolyChorusMode.Both, -1.0), 6);
        Assert.Equal(3.7, PolyChorus.DelayAt(PolyChorusMode.Both, 1.0), 6);
        Assert.Equal(77_108.4, PolyChorus.ClockHz(1.66), 0);

        // Linearer Takt: In der Mitte des LFO liegt die Verzögerung unter dem arithmetischen Mittel (Kurve gebogen).
        double middle = PolyChorus.DelayAt(PolyChorusMode.One, 0.0);
        Assert.InRange(middle, 2.4, 2.6);
    }

    [Fact]
    public void JunoChorus_IsDarkerOnLongDelays_AndHissesOnlyWithSignal()
    {
        // Stille bleibt Stille: das Rauschen der Kette hängt am Signal.
        PolyChorus chorus = new();
        chorus.Prepare(SampleRate);
        float[] left = new float[48_000];
        float[] right = new float[48_000];
        chorus.Process(left, right, PolyChorusMode.Two, 1.0, 1.0);
        Assert.All(left, sampleValue => Assert.Equal(0.0f, sampleValue));

        // Ein Sinus bei 7 kHz gewinnt durch den Chorus weniger als einer bei 300 Hz: die Kette ist dumpf.
        double Level(PolyChorusMode mode, double frequencyHz)
        {
            PolyChorus probe = new();
            probe.Prepare(SampleRate);
            float[] probeLeft = new float[49_152];
            for (int index = 0; index < probeLeft.Length; index++)
            {
                probeLeft[index] = (float)(0.3 * Math.Sin(2.0 * Math.PI * frequencyHz * index / SampleRate));
            }

            float[] probeRight = (float[])probeLeft.Clone();
            for (int offset = 0; offset < probeLeft.Length; offset += 256)
            {
                probe.Process(probeLeft.AsSpan(offset, 256), probeRight.AsSpan(offset, 256), mode, 1.0, 1.0);
            }

            return Rms(probeLeft.AsSpan(9_600));
        }

        double highGain = Level(PolyChorusMode.One, 7_000.0) / Level(PolyChorusMode.Off, 7_000.0);
        double lowGain = Level(PolyChorusMode.One, 300.0) / Level(PolyChorusMode.Off, 300.0);
        Console.WriteLine($"Juno chorus I gain: {lowGain:F2} at 300 Hz, {highGain:F2} at 7 kHz");
        Assert.True(highGain < lowGain * 0.85, $"wet should be dark at 7 kHz ({highGain:F2} vs {lowGain:F2})");
    }

    [Fact]
    public void Space_AddsReverbAndDelay()
    {
        double Tail(double space)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: 3_000.0);
            parameters.SpaceOffset = space;
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 60);
            AfPolyCoreTests.Render(synthesizer, 12_000);
            AfPolyCoreTests.NoteOff(synthesizer, 60);
            float[] tail = AfPolyCoreTests.Render(synthesizer, 48_000).Left;
            Assert.Equal(space > 0.0 ? 0.35 * space : 0.0, synthesizer.EffectiveReverbMix, 6);
            return Rms(tail.AsSpan(12_000, 24_000));
        }

        double dry = Tail(0.0);
        double wet = Tail(1.0);
        Console.WriteLine($"AF Poly space: tail {dry:E2} dry, {wet:E2} with space");
        Assert.True(wet > dry * 100.0 && wet > 1e-4);
    }

    [Fact]
    public void Chorus_InTheInstrument_WidensAMonoPatch()
    {
        double Width(PolyChorusMode mode)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: 4_000.0);
            parameters.Effects.Chorus.Mode = mode;
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 57);
            (float[] left, float[] right) = AfPolyCoreTests.Render(synthesizer, 48_000);
            return Correlation(left.AsSpan(12_000), right.AsSpan(12_000));
        }

        Assert.True(Width(PolyChorusMode.Off) > 0.999);
        Assert.True(Width(PolyChorusMode.Two) < 0.95);
    }

    [Fact]
    public void PadMorph_BlendsTheCornerSounds()
    {
        PolyParameters main = PolyPresets.Default.CreateParameters();
        main.PadMode = PadMode.Morph;
        for (int corner = 0; corner < 4; corner++)
        {
            PolyParameters sound = main.Clone();
            sound.MorphCorners = new PolyParameters?[4];
            sound.FilterCutoffHz = corner % 2 == 0 ? 200.0 : 3_200.0;
            sound.FilterResonance = corner < 2 ? 0.0 : 0.8;
            sound.Model = corner == 3 ? PolyModel.Obx : PolyModel.P5;
            main.MorphCorners[corner] = sound;
        }

        main.PadX = 0.5;
        main.PadY = 0.25;
        main.BrightnessOffset = 0.3;
        PolyParameters resolved = PolySynthesizer.PrepareForPlaying(main.Clone());
        Assert.Equal(800.0, resolved.FilterCutoffHz, 3);
        Assert.Equal(0.2, resolved.FilterResonance, 6);
        Assert.Equal(PolyModel.P5, resolved.Model);
        Assert.Equal(0.3, resolved.BrightnessOffset, 6);
        Assert.Equal(PadMode.Assign, resolved.PadMode);

        main.PadX = 1.0;
        main.PadY = 1.0;
        Assert.Equal(PolyModel.Obx, PolySynthesizer.PrepareForPlaying(main.Clone()).Model);
    }

    [Fact]
    public void QuickControls_ReachMotionWidthSpaceAndMacros()
    {
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Poly, PresetIdentifier = PolyPresets.DefaultIdentifier };
        track.InstrumentMacros["motion"] = 0.0;
        track.InstrumentMacros["width"] = 150.0;
        track.InstrumentMacros["space"] = 40.0;
        track.InstrumentMacros["macro3"] = 70.0;
        track.InstrumentMacros["padY"] = 25.0;
        PolyParameters parameters = (PolyParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(0.0, parameters.MotionScale, 6);
        Assert.Equal(1.5, parameters.WidthScale, 6);
        Assert.Equal(0.4, parameters.SpaceOffset, 6);
        Assert.Equal(0.7, parameters.MacroValues[2], 6);
        Assert.Equal(0.25, parameters.PadY, 6);
        Assert.Equal(70.0, InstrumentMacros.CurrentValue(track, "macro3"), 6);
        Assert.Contains(InstrumentMacros.For(InstrumentKind.Poly), info => info.Identifier == "macro6");
    }

    [Fact]
    public void Modulation_SurvivesSaving()
    {
        PolyParameters sound = PolyPresets.Default.CreateParameters();
        Slot(sound, 5, PolyModSource.Lfo2, PolyModDestination.Oscillator2PulseWidth, -0.4, PolyModSource.ModWheel);
        sound.Lfos[0].DelayMilliseconds = 450.0;
        sound.MacroValues[4] = 0.6;
        sound.IsMpeEnabled = true;
        sound.Effects.Chorus.Mode = PolyChorusMode.Ensemble;
        sound.Effects.Reverb.IsEnabled = true;
        sound.PadPhysics.IsEnabled = true;
        PolyParameters decoded = PolySerializer.TryDecode(PolySerializer.Encode(sound.Normalize()))!;
        Assert.Equal(PolyModDestination.Oscillator2PulseWidth, decoded.Matrix[5].Destination);
        Assert.Equal(PolyModSource.ModWheel, decoded.Matrix[5].Via);
        Assert.Equal(-0.4, decoded.Matrix[5].Amount);
        Assert.Equal(450.0, decoded.Lfos[0].DelayMilliseconds);
        Assert.Equal(0.6, decoded.MacroValues[4]);
        Assert.True(decoded.IsMpeEnabled);
        Assert.Equal(PolyChorusMode.Ensemble, decoded.Effects.Chorus.Mode);
        Assert.True(decoded.Effects.Reverb.IsEnabled);
        Assert.True(decoded.PadPhysics.IsEnabled);
        Assert.False(PolySerializer.Encode(decoded).Contains("IsActive", StringComparison.Ordinal));
    }

    [Fact]
    public void MatrixLfosAndEffects_SixteenVoices_StayWithinTheCpuBudget()
    {
        PolyParameters parameters = PolyPresets.Default.CreateParameters();
        parameters.Lfos[0].IsPerVoice = true;
        Slot(parameters, 0, PolyModSource.Lfo1, PolyModDestination.Cutoff, 0.2);
        Slot(parameters, 1, PolyModSource.Lfo2, PolyModDestination.Oscillator1PulseWidth, 0.3);
        Slot(parameters, 2, PolyModSource.Velocity, PolyModDestination.Amplitude, 0.2);
        Slot(parameters, 3, PolyModSource.KeyTrack, PolyModDestination.Pan, 0.5);
        Slot(parameters, 4, PolyModSource.Aftertouch, PolyModDestination.Resonance, 0.3);
        Slot(parameters, 5, PolyModSource.Macro1, PolyModDestination.HighPass, 0.2);
        Slot(parameters, 6, PolyModSource.RandomPerNote, PolyModDestination.Oscillator2Pitch, 0.01);
        Slot(parameters, 7, PolyModSource.FilterEnvelope, PolyModDestination.NoiseLevel, 0.2);
        parameters.MacroValues[0] = 0.5;
        parameters.Effects.Chorus.Mode = PolyChorusMode.Ensemble;
        parameters.Effects.Delay.IsEnabled = true;
        parameters.Effects.Reverb.IsEnabled = true;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        float[] left = new float[256];
        float[] right = new float[256];
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            synthesizer.Reset();
            for (int note = 40; note < 88; note += 3)
            {
                AfPolyCoreTests.NoteOn(synthesizer, note);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int offset = 0; offset < 48_000; offset += 256)
            {
                synthesizer.Render(left, right);
            }

            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Console.WriteLine($"AF Poly CPU, 16 voices with 8 matrix slots, ensemble, delay and hall: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.20 * CpuBudgetGroup.Factor, $"load {best * 100.0:F1} %");
    }

    // Kleinste und größte Frequenz über Fenster von 20 ms.
    private static (double Min, double Max) FrequencyRange(float[] samples, int start, int end)
    {
        double minimum = double.MaxValue;
        double maximum = double.MinValue;
        for (int offset = start; offset + 960 <= end; offset += 480)
        {
            double frequency = AfPolyCoreTests.MeasureFrequency(samples, offset, 960);
            minimum = Math.Min(minimum, frequency);
            maximum = Math.Max(maximum, frequency);
        }

        return (minimum, maximum);
    }

    private static double Correlation(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        double product = 0.0;
        double firstPower = 0.0;
        double secondPower = 0.0;
        for (int index = 0; index < first.Length; index++)
        {
            product += (double)first[index] * second[index];
            firstPower += (double)first[index] * first[index];
            secondPower += (double)second[index] * second[index];
        }

        return product / Math.Sqrt(Math.Max(firstPower * secondPower, 1e-30));
    }
}
