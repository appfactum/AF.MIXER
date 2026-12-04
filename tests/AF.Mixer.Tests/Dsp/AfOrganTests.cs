using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Organ;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Messbare Ziele des Tonrad-Kerns von AF Organ (Etappe O1).</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfOrganTests
{
    private const double SampleRate = 48_000.0;
    private const int Block = 256;

    private static TonewheelOrganParameters Dry(params double[] upper) => new TonewheelOrganParameters
    {
        Drawbars = upper.Length > 0 ? upper : [0, 0, 8, 0, 0, 0, 0, 0, 0],
        VibratoMode = OrganVibratoMode.Off,
        IsRotarySpeakerEnabled = false,
        KeyClick = 0.0,
        Leakage = 0.0,
        Crosstalk = 0.0,
        Age = 0.0,
        Drive = 0.0,
        Volume = 0.8,
    }.Normalize();

    private sealed class Player
    {
        private readonly TonewheelOrgan _organ;
        private readonly List<float> _left = [];
        private readonly List<float> _right = [];

        public Player(TonewheelOrganParameters parameters)
        {
            _organ = new TonewheelOrgan(parameters);
            _organ.Prepare(SampleRate, Block);
        }

        public TonewheelOrgan Organ => _organ;

        public float[] Left => [.. _left];

        public float[] Right => [.. _right];

        public Player Send(MidiEventType type, int note = 60, float value = 0.8f, int channel = 0)
        {
            _organ.HandleEvent(new MidiEvent(0, type, note, value, channel));
            return this;
        }

        public Player Run(double seconds)
        {
            int frames = (int)(seconds * SampleRate);
            float[] left = new float[Block];
            float[] right = new float[Block];
            for (int done = 0; done < frames; done += Block)
            {
                int length = Math.Min(Block, frames - done);
                _organ.Render(left.AsSpan(0, length), right.AsSpan(0, length));
                _left.AddRange(left.Take(length));
                _right.AddRange(right.Take(length));
            }

            return this;
        }
    }

    private static int At(double seconds) => (int)(seconds * SampleRate);

    private static double Rms(float[] samples, int start, int length)
    {
        double sum = 0.0;
        for (int index = start; index < start + length; index++)
        {
            sum += samples[index] * (double)samples[index];
        }

        return Math.Sqrt(sum / length);
    }

    private static double Goertzel(float[] samples, int start, int length, double frequencyHz)
    {
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequencyHz / SampleRate);
        double previous = 0.0;
        double older = 0.0;
        for (int index = 0; index < length; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / length));
            double current = (samples[start + index] * window) + (coefficient * previous) - older;
            older = previous;
            previous = current;
        }

        return Math.Sqrt((previous * previous) + (older * older) - (coefficient * previous * older)) / length;
    }

    private static double Note(int noteNumber) => AudioMath.NoteNumberToFrequency(noteNumber);

    [Theory]
    [InlineData(true, 0.2)]
    [InlineData(false, 1.0)]
    public void Percussion_ReachesMinus20DbInTheConfiguredTime(bool isFast, double expectedSeconds)
    {
        TonewheelOrganParameters parameters = Dry(0, 0, 0, 0, 0, 0, 0, 0, 0);
        parameters.IsPercussionEnabled = true;
        parameters.IsPercussionFast = isFast;
        parameters.IsGearTuningOn = false;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 60).Run(expectedSeconds * 2.0).Left;

        const int window = 480;
        double peak = Rms(output, At(0.005), window);
        int crossing = Enumerable.Range(1, (output.Length / window) - 2).First(index => Rms(output, index * window, window) < peak * 0.1) * window;
        double seconds = (crossing + (window / 2.0)) / SampleRate;
        Assert.InRange(seconds, expectedSeconds * 0.88, expectedSeconds * 1.12);
    }

    [Fact]
    public void Percussion_IsSingleTrigger()
    {
        TonewheelOrganParameters parameters = Dry(0, 0, 0, 0, 0, 0, 0, 0, 0);
        parameters.IsPercussionEnabled = true;
        parameters.IsPercussionFast = false;
        parameters.IsGearTuningOn = false;
        float[] legato = new Player(parameters).Send(MidiEventType.NoteOn, 48).Run(2.5).Send(MidiEventType.NoteOn, 64).Run(0.2).Left;
        float[] detached = new Player(parameters).Send(MidiEventType.NoteOn, 48).Run(2.5).Send(MidiEventType.NoteOff, 48).Run(0.05)
            .Send(MidiEventType.NoteOn, 64).Run(0.15).Left;

        // Die Perkussion von 64 (3. Teilton = Note 83) klingt nur, wenn vorher alle Tasten losgelassen waren.
        double legatoLevel = Goertzel(legato, At(2.52), 4_096, Note(83));
        double detachedLevel = Goertzel(detached, At(2.57), 4_096, Note(83));
        Assert.True(detachedLevel > 10.0 * legatoLevel, $"{detachedLevel:E2} vs {legatoLevel:E2}");
    }

    [Fact]
    public void Split_AndMidiChannels_ChooseTheManual()
    {
        TonewheelOrganParameters parameters = Dry(0, 0, 0, 0, 0, 0, 0, 0, 0);
        parameters.LowerDrawbars = [0, 0, 8, 0, 0, 0, 0, 0, 0];
        parameters.KeyboardMode = OrganKeyboardMode.Split;
        double lowerKey = Rms(new Player(parameters).Send(MidiEventType.NoteOn, 48).Run(0.3).Left, At(0.1), At(0.2));
        double upperKey = Rms(new Player(parameters).Send(MidiEventType.NoteOn, 72).Run(0.3).Left, At(0.1), At(0.2));
        double upperKeyOnChannel2 = Rms(new Player(parameters).Send(MidiEventType.NoteOn, 72, channel: 1).Run(0.3).Left, At(0.1), At(0.2));

        Assert.True(lowerKey > 0.01, "Unteres Manual klingt");
        Assert.True(upperKey < 1e-4, "Oberes Manual ohne Zugriegel ist still");
        Assert.True(upperKeyOnChannel2 > 0.01, "MIDI-Kanal 2 spielt das untere Manual");
    }

    [Fact]
    public void Pedal_SixteenFootSoundsAnOctaveDown()
    {
        TonewheelOrganParameters parameters = Dry(0, 0, 0, 0, 0, 0, 0, 0, 0);
        parameters.KeyboardMode = OrganKeyboardMode.SplitWithPedal;
        parameters.PedalDrawbars = [8, 0];
        parameters.IsGearTuningOn = false;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 40).Run(1.2).Left;

        double sub = Goertzel(output, At(0.2), 32_768, Note(28));
        double eightFoot = Goertzel(output, At(0.2), 32_768, Note(40));
        Assert.True(sub > 2.0 * eightFoot, $"16′ dominiert ({sub:E2} vs {eightFoot:E2})");
        Assert.True(eightFoot > sub * 0.1, "Pedal 16′ enthält etwas 8′");
    }

    [Fact]
    public void Leakage_IsSilentWithoutKeys_AndAudibleWithKeys()
    {
        TonewheelOrganParameters leaky = Dry();
        leaky.Leakage = 1.0;
        Assert.True(new Player(leaky).Run(0.3).Left.All(sample => sample == 0f), "Ohne Taste still");

        TonewheelOrganParameters clean = Dry();
        clean.IsGearTuningOn = false;
        leaky.IsGearTuningOn = false;
        float[] withLeak = new Player(leaky).Send(MidiEventType.NoteOn, 60).Run(0.6).Left;
        float[] without = new Player(clean).Send(MidiEventType.NoteOn, 60).Run(0.6).Left;

        // Ein nicht gespieltes Rad (Note 66) wird hörbar, bleibt aber leise gegen den Grundton.
        double stray = Goertzel(withLeak, At(0.1), 16_384, Note(66));
        double strayClean = Goertzel(without, At(0.1), 16_384, Note(66));
        double fundamental = Goertzel(withLeak, At(0.1), 16_384, Note(60));
        Assert.True(stray > 10.0 * strayClean, $"Leakage hörbar ({stray:E2} vs {strayClean:E2})");
        Assert.InRange(20.0 * Math.Log10(stray / fundamental), -75.0, -35.0);
    }

    [Fact]
    public void KeyClick_AddsAShortHighBurst_AndZeroClickIsSmooth()
    {
        TonewheelOrganParameters smooth = Dry(8, 8, 8, 0, 0, 0, 0, 0, 0);
        TonewheelOrganParameters clicky = Dry(8, 8, 8, 0, 0, 0, 0, 0, 0);
        clicky.KeyClick = 1.0;
        float[] a = new Player(smooth).Send(MidiEventType.NoteOn, 60).Run(0.1).Left;
        float[] b = new Player(clicky).Send(MidiEventType.NoteOn, 60).Run(0.1).Left;

        static double HighEnergy(float[] samples, int start, int length)
        {
            // Zweite Differenz = steiler Hochpass: misst den Anteil oberhalb der Orgeltöne.
            double sum = 0.0;
            for (int index = Math.Max(2, start); index < start + length; index++)
            {
                double difference = samples[index] - (2.0 * samples[index - 1]) + samples[index - 2];
                sum += difference * difference;
            }

            return sum;
        }

        double smoothOnset = HighEnergy(a, 0, At(0.008));
        double clickOnset = HighEnergy(b, 0, At(0.008));
        double clickLater = HighEnergy(b, At(0.05), At(0.008));
        Assert.True(clickOnset > 4.0 * smoothOnset, $"Klick hörbar ({clickOnset:E2} vs {smoothOnset:E2})");
        Assert.True(clickOnset > 4.0 * clickLater, "Klick nur am Anfang");
    }

    [Fact]
    public void Expression_MakesQuieterAndDarker()
    {
        TonewheelOrganParameters full = Dry(8, 8, 8, 8, 8, 8, 8, 8, 8);
        TonewheelOrganParameters soft = Dry(8, 8, 8, 8, 8, 8, 8, 8, 8);
        soft.Expression = 0.3;
        float[] loud = new Player(full).Send(MidiEventType.NoteOn, 60).Run(0.5).Left;
        float[] quiet = new Player(soft).Send(MidiEventType.NoteOn, 60).Run(0.6).Left;

        double loudnessDrop = 20.0 * Math.Log10(Rms(loud, At(0.2), At(0.25)) / Rms(quiet, At(0.2), At(0.25)));
        double brightLoud = Goertzel(loud, At(0.2), 8_192, Note(96)) / Goertzel(loud, At(0.2), 8_192, Note(60));
        double brightQuiet = Goertzel(quiet, At(0.2), 8_192, Note(96)) / Goertzel(quiet, At(0.2), 8_192, Note(60));
        Assert.True(loudnessDrop > 10.0, $"leiser ({loudnessDrop:F1} dB)");
        Assert.True(brightQuiet < brightLoud * 0.5, "dunkler");

        // CC 11 wirkt live.
        float[] pedal = new Player(full).Send(MidiEventType.NoteOn, 60).Run(0.2).Send(MidiEventType.Expression, 0, 0.3f).Run(0.4).Left;
        Assert.InRange(20.0 * Math.Log10(Rms(pedal, At(0.4), At(0.15)) / Rms(quiet, At(0.4), At(0.15))), -1.0, 1.0);
    }

    [Fact]
    public void Preamp_AliasingStaysBelowMinus80Dbfs()
    {
        TonewheelOrganParameters parameters = Dry(0, 0, 8, 0, 0, 0, 0, 0, 0);
        parameters.Drive = 1.0;
        parameters.IsGearTuningOn = false;
        float[] output = new Player(parameters).Send(MidiEventType.NoteOn, 91).Run(1.0).Left;

        // Note 91 ≈ 3136 Hz: Obertöne liegen bei Vielfachen; alles andere unter 20 kHz ist Spiegelfrequenz.
        const int size = 32_768;
        double fundamental = Note(91);
        double worst = double.MinValue;
        for (double frequency = 200.0; frequency < 20_000.0; frequency += 37.0)
        {
            double harmonic = frequency / fundamental;
            if (Math.Abs(harmonic - Math.Round(harmonic)) * fundamental < 120.0)
            {
                continue;
            }

            double level = 20.0 * Math.Log10(Math.Max(1e-12, 2.0 * Goertzel(output, At(0.1), size, frequency)));
            worst = Math.Max(worst, level);
        }

        Console.WriteLine($"AF Organ preamp worst alias {worst:F1} dBFS");
        Assert.True(worst < -80.0, $"{worst:F1} dBFS");
    }

    [Fact]
    public void Rendering_IsDeterministic()
    {
        TonewheelOrganParameters parameters = new() { KeyboardMode = OrganKeyboardMode.Split, Leakage = 0.6, Age = 0.8, KeyClick = 0.8, IsPercussionEnabled = true };
        float[] Play() => new Player(parameters.Clone()).Send(MidiEventType.NoteOn, 48).Send(MidiEventType.NoteOn, 67).Send(MidiEventType.NoteOn, 72, 0.3f)
            .Run(0.3).Send(MidiEventType.NoteOff, 67).Run(0.3).Left;
        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void Cpu_TwoManualsPedalLeslieAndReverb_StayBelowFourPercent()
    {
        TonewheelOrganParameters parameters = new()
        {
            IsRotarySpeakerEnabled = true,
            RotarySpeed = AF.Mixer.Dsp.Effects.RotarySpeed.Fast,
            SpringReverb = 0.4,
            LeslieDrive = 0.5,
            KeyboardMode = OrganKeyboardMode.SplitWithPedal,
            Drawbars = [8, 8, 8, 8, 8, 8, 8, 8, 8],
            LowerDrawbars = [8, 8, 8, 8, 8, 8, 8, 8, 8],
            Leakage = 0.5,
            IsPercussionEnabled = true,
            Drive = 0.6,
        };
        Player player = new Player(parameters).Send(MidiEventType.NoteOn, 40);
        foreach (int note in (int[])[50, 53, 57, 62, 65, 69, 72, 76, 79])
        {
            player.Send(MidiEventType.NoteOn, note);
        }

        player.Run(0.5);
        Stopwatch stopwatch = Stopwatch.StartNew();
        player.Run(10.0);
        stopwatch.Stop();
        double percent = stopwatch.Elapsed.TotalSeconds / 10.0 * 100.0;
        Console.WriteLine($"AF Organ CPU: {percent:F2} % of one core");
        Assert.True(percent < 4.0 * CpuBudgetGroup.Factor, $"{percent:F2} %");
    }

    [Fact]
    public void OldProjects_KeepTheirSound_WholeKeyboardPlaysUpper()
    {
        TonewheelOrganParameters parameters = new();
        Assert.Equal(OrganKeyboardMode.Whole, parameters.KeyboardMode);
        Assert.True(parameters.IsUpperVibratoOn);
    }

    // Rückmeldung aus der Praxis: Knistern an Anfang und Ende jeder Note. Das Loslassen darf gar nicht knistern,
    // der Anschlag mit mittlerem Klick nur dezent.
    [Theory]
    [InlineData(0.5, 4.0)]
    [InlineData(0.8, 6.0)]
    public void ChordChanges_DoNotCrackle(double keyClick, double maximumOnsetRatio)
    {
        TonewheelOrganParameters parameters = new()
        {
            Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0],
            KeyClick = keyClick,
            IsRotarySpeakerEnabled = false,
            VibratoMode = OrganVibratoMode.Off,
        };
        Player player = new(parameters);
        player.Send(MidiEventType.NoteOn, 60).Send(MidiEventType.NoteOn, 64).Send(MidiEventType.NoteOn, 67).Run(0.5);
        player.Send(MidiEventType.NoteOff, 64).Run(0.3);
        player.Send(MidiEventType.NoteOn, 65).Run(0.3);
        float[] left = player.Left;
        double steady = SecondDifferencePower(left, At(0.3), At(0.1));
        double release = SecondDifferencePower(left, At(0.5), At(0.012));
        double onset = SecondDifferencePower(left, At(0.8), At(0.012));
        Console.WriteLine($"CRACKLE click {keyClick}: release {release / steady:F2}, onset {onset / steady:F2}");
        Assert.True(release < 1.6 * steady, $"Loslassen {release / steady:F2}");
        Assert.True(onset < maximumOnsetRatio * steady, $"Anschlag {onset / steady:F2}");
    }

    // Mittlere Leistung der zweiten Differenz (steiler Hochpass): Knacken und Knistern heben sie an.
    private static double SecondDifferencePower(float[] samples, int start, int length)
    {
        double sum = 0.0;
        for (int index = Math.Max(2, start); index < start + length; index++)
        {
            double difference = samples[index] - (2.0 * samples[index - 1]) + samples[index - 2];
            sum += difference * difference;
        }

        return sum / length;
    }
}
