using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Organ;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Messbare Ziele des Leslie-Kabinetts von AF Organ (Etappe O2).</summary>
public sealed class AfLeslieTests
{
    private const double SampleRate = 48_000.0;
    private const int Block = 256;

    private static TonewheelOrganParameters Organ(RotarySpeed speed, params double[] drawbars) => new TonewheelOrganParameters
    {
        Drawbars = drawbars.Length > 0 ? drawbars : [0, 0, 8, 0, 0, 0, 0, 0, 0],
        VibratoMode = OrganVibratoMode.Off,
        IsRotarySpeakerEnabled = true,
        RotarySpeed = speed,
        KeyClick = 0.0,
        Leakage = 0.0,
        Crosstalk = 0.0,
        Age = 0.0,
        Drive = 0.0,
        LeslieDrive = 0.0,
    }.Normalize();

    private static TonewheelOrgan Start(TonewheelOrganParameters parameters)
    {
        TonewheelOrgan organ = new(parameters);
        organ.Prepare(SampleRate, Block);
        return organ;
    }

    private static (float[] Left, float[] Right) Render(TonewheelOrgan organ, double seconds, Action<TonewheelOrgan>? afterBlock = null)
    {
        int frames = (int)(seconds * SampleRate);
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int done = 0; done < frames; done += Block)
        {
            int length = Math.Min(Block, frames - done);
            organ.Render(left.AsSpan(done, length), right.AsSpan(done, length));
            afterBlock?.Invoke(organ);
        }

        return (left, right);
    }

    private static void Play(TonewheelOrgan organ, int note, int channel = 0)
        => organ.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f, channel));

    // Hüllkurve in 5-ms-Schritten (200 Hz), dann die stärkste Modulationsfrequenz im Bereich suchen.
    private static double ModulationFrequency(float[] samples, int start, double fromHz, double toHz)
    {
        const int step = 240;
        List<double> envelope = [];
        for (int index = start; index + step <= samples.Length; index += step)
        {
            double sum = 0.0;
            for (int offset = 0; offset < step; offset++)
            {
                sum += samples[index + offset] * (double)samples[index + offset];
            }

            envelope.Add(Math.Sqrt(sum / step));
        }

        double mean = envelope.Average();
        double rate = SampleRate / step;
        double bestHz = fromHz;
        double bestPower = 0.0;
        for (double frequency = fromHz; frequency <= toHz; frequency += 0.002)
        {
            double real = 0.0;
            double imaginary = 0.0;
            for (int index = 0; index < envelope.Count; index++)
            {
                double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / (envelope.Count - 1)));
                double angle = 2.0 * Math.PI * frequency * index / rate;
                real += (envelope[index] - mean) * window * Math.Cos(angle);
                imaginary += (envelope[index] - mean) * window * Math.Sin(angle);
            }

            double power = (real * real) + (imaginary * imaginary);
            if (power > bestPower)
            {
                bestPower = power;
                bestHz = frequency;
            }
        }

        return bestHz;
    }

    private static double Rms(float[] samples, int start, int length)
    {
        double sum = 0.0;
        for (int index = start; index < start + length; index++)
        {
            sum += samples[index] * (double)samples[index];
        }

        return Math.Sqrt(sum / length);
    }

    // Pegelschwankung in dB über Fenster von <paramref name="step"/> Samples (lang genug für viele Perioden des Tons).
    private static double EnvelopeSwing(float[] samples, int start, int length, int step)
    {
        double minimum = double.MaxValue;
        double maximum = 0.0;
        for (int index = start; index + step <= start + length; index += step)
        {
            double level = Rms(samples, index, step);
            minimum = Math.Min(minimum, level);
            maximum = Math.Max(maximum, level);
        }

        return 20.0 * Math.Log10(maximum / minimum);
    }

    [Theory]
    [InlineData(84, 400.0)] // nur Horn (über der Weiche)
    [InlineData(43, 340.0)] // nur Trommel
    public void FastSpeed_IsHeardAtTheTargetRpm(int note, double rpm)
    {
        TonewheelOrgan organ = Start(Organ(RotarySpeed.Fast));
        Play(organ, note);
        float[] left = Render(organ, 9.0).Left;
        double measured = ModulationFrequency(left, (int)SampleRate, 4.0, 9.0);
        double expected = rpm / 60.0;
        Assert.InRange(measured, expected * 0.98, expected * 1.02);
    }

    [Fact]
    public void SlowSpeeds_MatchTheTargetRpm()
    {
        TonewheelOrgan organ = Start(Organ(RotarySpeed.Slow));
        Play(organ, 84);
        float[] left = Render(organ, 16.0).Left;
        double measured = ModulationFrequency(left, (int)SampleRate, 0.4, 1.4);
        Assert.InRange(measured, 0.8 * 0.98, 0.8 * 1.02);
        Assert.InRange(organ.Leslie.DrumSpeedHz, (40.0 / 60.0) * 0.98, (40.0 / 60.0) * 1.02);
    }

    [Theory]
    [InlineData(true, 1.5, 5.0)]
    [InlineData(false, 2.5, 7.5)]
    public void Ramps_TakeTheTargetTime(bool isSpeedingUp, double hornSeconds, double drumSeconds)
    {
        TonewheelOrgan organ = Start(Organ(isSpeedingUp ? RotarySpeed.Slow : RotarySpeed.Fast));
        Play(organ, 60);
        Render(organ, 0.1);
        organ.HandleEvent(new MidiEvent(0, MidiEventType.ModulationWheel, 0, isSpeedingUp ? 1f : 0f, 0));
        double hornStart = organ.Leslie.HornSpeedHz;
        double drumStart = organ.Leslie.DrumSpeedHz;
        double hornEnd = isSpeedingUp ? 400.0 / 60.0 : 0.8;
        double drumEnd = isSpeedingUp ? 340.0 / 60.0 : 40.0 / 60.0;
        double hornTime = double.NaN;
        double drumTime = double.NaN;
        double elapsed = 0.0;
        Render(organ, 12.0, current =>
        {
            elapsed += Block / SampleRate;
            if (double.IsNaN(hornTime) && Math.Abs(current.Leslie.HornSpeedHz - hornStart) >= 0.95 * Math.Abs(hornEnd - hornStart))
            {
                hornTime = elapsed;
            }

            if (double.IsNaN(drumTime) && Math.Abs(current.Leslie.DrumSpeedHz - drumStart) >= 0.95 * Math.Abs(drumEnd - drumStart))
            {
                drumTime = elapsed;
            }
        });

        Assert.InRange(hornTime, hornSeconds * 0.9, hornSeconds * 1.1);
        Assert.InRange(drumTime, drumSeconds * 0.9, drumSeconds * 1.1);
    }

    [Fact]
    public void Brake_StopsBothRotors()
    {
        TonewheelOrganParameters parameters = Organ(RotarySpeed.Fast);
        TonewheelOrgan organ = Start(parameters);
        Play(organ, 60);
        Render(organ, 0.5);
        TonewheelOrganParameters braked = parameters.Clone();
        braked.RotarySpeed = RotarySpeed.Stopped;
        organ.LoadParameters(braked);
        float[] left = Render(organ, 14.0).Left;
        Assert.True(organ.Leslie.HornSpeedHz < 0.02 && organ.Leslie.DrumSpeedHz < 0.05, $"{organ.Leslie.HornSpeedHz} / {organ.Leslie.DrumSpeedHz}");
        Assert.True(EnvelopeSwing(left, left.Length - (int)SampleRate, (int)SampleRate, 4_800) < 0.3, "steht still: kein Pumpen mehr");
    }

    [Fact]
    public void MicrophoneWidthZero_IsMono_AndWideIsStereo()
    {
        TonewheelOrganParameters mono = Organ(RotarySpeed.Fast);
        mono.MicrophoneWidth = 0.0;
        mono.MicrophoneDistance = 0.0;
        TonewheelOrgan monoOrgan = Start(mono);
        Play(monoOrgan, 72);
        (float[] left, float[] right) = Render(monoOrgan, 1.0);
        for (int index = 0; index < left.Length; index++)
        {
            Assert.Equal(left[index], right[index], 6);
        }

        TonewheelOrgan wideOrgan = Start(Organ(RotarySpeed.Fast));
        Play(wideOrgan, 72);
        (float[] wideLeft, float[] wideRight) = Render(wideOrgan, 1.0);
        double difference = 0.0;
        for (int index = 24_000; index < wideLeft.Length; index++)
        {
            difference += Math.Abs(wideLeft[index] - wideRight[index]);
        }

        Assert.True(difference / 24_000 > 0.2 * Rms(wideLeft, 24_000, 24_000), "Stereo");
    }

    [Fact]
    public void Balance_FavoursHornOrDrum()
    {
        TonewheelOrganParameters drumOnly = Organ(RotarySpeed.Slow);
        drumOnly.LeslieBalance = -1.0;
        TonewheelOrgan organ = Start(drumOnly);
        Play(organ, 96);
        float[] high = Render(organ, 0.6).Left;
        TonewheelOrgan reference = Start(Organ(RotarySpeed.Slow));
        Play(reference, 96);
        float[] normal = Render(reference, 0.6).Left;
        Assert.True(Rms(high, 14_400, 9_600) < Rms(normal, 14_400, 9_600) * 0.1, "ohne Horn kaum Höhen");
    }

    [Fact]
    public void PedalBypass_KeepsThePedalSteady()
    {
        TonewheelOrganParameters parameters = Organ(RotarySpeed.Slow);
        parameters.KeyboardMode = OrganKeyboardMode.SplitWithPedal;
        parameters.PedalDrawbars = [0, 8];
        parameters.MicrophoneDistance = 0.0;
        TonewheelOrganParameters bypassed = parameters.Clone();
        bypassed.IsPedalBypassingLeslie = true;

        TonewheelOrgan through = Start(parameters);
        Play(through, 36);
        float[] throughLeft = Render(through, 3.0).Left;
        TonewheelOrgan around = Start(bypassed);
        Play(around, 36);
        float[] aroundLeft = Render(around, 3.0).Left;

        Assert.True(EnvelopeSwing(throughLeft, 24_000, 96_000, 12_000) > 1.0, "über das Leslie: pumpt");
        Assert.True(EnvelopeSwing(aroundLeft, 24_000, 96_000, 12_000) < 0.2, "am Leslie vorbei: ruhig");
        Assert.True(Rms(aroundLeft, 24_000, 96_000) > 0.3 * Rms(throughLeft, 24_000, 96_000), "hörbar");
    }

    [Fact]
    public void SpringReverb_LeavesATailAfterTheNote()
    {
        TonewheelOrganParameters dry = Organ(RotarySpeed.Slow);
        dry.IsRotarySpeakerEnabled = false;
        TonewheelOrganParameters wet = dry.Clone();
        wet.SpringReverb = 0.6;

        double Tail(TonewheelOrganParameters parameters)
        {
            TonewheelOrgan organ = Start(parameters);
            Play(organ, 72);
            Render(organ, 0.3);
            organ.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 72, 0f, 0));
            float[] left = Render(organ, 0.6).Left;
            return Rms(left, (int)(0.1 * SampleRate), (int)(0.3 * SampleRate));
        }

        Assert.True(Tail(wet) > 20.0 * Math.Max(1e-9, Tail(dry)), "Nachhall");
    }

    [Fact]
    public void Leslie_IsDeterministic()
    {
        TonewheelOrganParameters parameters = Organ(RotarySpeed.Fast, 8, 8, 8, 4, 0, 0, 0, 2, 4);
        parameters.SpringReverb = 0.3;
        parameters.LeslieDrive = 0.6;
        float[] first = Run(parameters);
        float[] second = Run(parameters);
        Assert.Equal(first, second);

        static float[] Run(TonewheelOrganParameters parameters)
        {
            TonewheelOrgan organ = Start(parameters);
            Play(organ, 60);
            Play(organ, 67);
            return Render(organ, 1.0).Left;
        }
    }
}
