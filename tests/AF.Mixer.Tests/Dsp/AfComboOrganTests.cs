using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Organ;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Vox Continental und Farfisa Compact in AF Organ (Etappe O3) sowie live wirkende Zugriegel.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfComboOrganTests
{
    private const double SampleRate = 48_000.0;
    private const int Block = 256;

    private static TonewheelOrganParameters Combo(OrganModel model) => new TonewheelOrganParameters
    {
        Model = model,
        IsRotarySpeakerEnabled = false,
        Drive = 0.0,
        VibratoMode = OrganVibratoMode.Off,
    }.Normalize();

    private static float[] Play(TonewheelOrganParameters parameters, double seconds, params int[] notes)
    {
        TonewheelOrgan organ = new(parameters);
        organ.Prepare(SampleRate, Block);
        foreach (int note in notes)
        {
            organ.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f, 0));
        }

        return Render(organ, seconds);
    }

    private static float[] Render(TonewheelOrgan organ, double seconds)
    {
        int frames = (int)(seconds * SampleRate);
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int done = 0; done < frames; done += Block)
        {
            int length = Math.Min(Block, frames - done);
            organ.Render(left.AsSpan(done, length), right.AsSpan(done, length));
        }

        return left;
    }

    private static double Goertzel(float[] samples, int start, int length, double frequencyHz)
    {
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequencyHz / SampleRate);
        double previous = 0.0;
        double beforePrevious = 0.0;
        for (int index = start; index < start + length; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * (index - start) / (length - 1)));
            double current = (samples[index] * window) + (coefficient * previous) - beforePrevious;
            beforePrevious = previous;
            previous = current;
        }

        return Math.Sqrt((previous * previous) + (beforePrevious * beforePrevious) - (coefficient * previous * beforePrevious)) / length;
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

    private static double Note(int note) => AudioMath.NoteNumberToFrequency(note);

    [Fact]
    public void Vox_FootagesSoundAtTheirPitch()
    {
        TonewheelOrganParameters eight = Combo(OrganModel.Vox);
        eight.VoxDrawbars = [0, 8, 0, 0, 8, 0];
        float[] eightFoot = Play(eight, 0.5, 57);
        Assert.True(Goertzel(eightFoot, 9_600, 8_192, Note(57)) > 10.0 * Goertzel(eightFoot, 9_600, 8_192, Note(45)));

        TonewheelOrganParameters sixteen = Combo(OrganModel.Vox);
        sixteen.VoxDrawbars = [8, 0, 0, 0, 8, 0];
        float[] sixteenFoot = Play(sixteen, 0.5, 57);
        Assert.True(Goertzel(sixteenFoot, 9_600, 8_192, Note(45)) > 10.0 * Goertzel(sixteenFoot, 9_600, 8_192, Note(57)) * 0.1);
        Assert.True(Goertzel(sixteenFoot, 9_600, 8_192, Note(45)) > Goertzel(sixteenFoot, 9_600, 8_192, Note(57)));
    }

    [Fact]
    public void Vox_TriangleDrawbarIsBrighterThanSine()
    {
        TonewheelOrganParameters sine = Combo(OrganModel.Vox);
        sine.VoxDrawbars = [0, 8, 0, 0, 8, 0];
        TonewheelOrganParameters bright = Combo(OrganModel.Vox);
        bright.VoxDrawbars = [0, 8, 0, 0, 0, 8];
        static double Brightness(float[] samples) => Goertzel(samples, 9_600, 8_192, 5.0 * Note(57)) / Goertzel(samples, 9_600, 8_192, Note(57));
        Assert.True(Brightness(Play(bright, 0.5, 57)) > 4.0 * Brightness(Play(sine, 0.5, 57)));
    }

    [Fact]
    public void Farfisa_StringsAreBrighterThanFlute_AndVoicesAdd()
    {
        TonewheelOrganParameters flute = Combo(OrganModel.Farfisa);
        flute.FarfisaVoices = [false, false, true, false, false, false, false, false];
        TonewheelOrganParameters strings = Combo(OrganModel.Farfisa);
        strings.FarfisaVoices = [false, false, false, false, false, true, false, false];
        static double Brightness(float[] samples) => Goertzel(samples, 9_600, 8_192, 5.0 * Note(69)) / Goertzel(samples, 9_600, 8_192, Note(69));
        float[] fluteSound = Play(flute, 0.5, 69);
        float[] stringSound = Play(strings, 0.5, 69);
        Assert.True(Brightness(stringSound) > 5.0 * Brightness(fluteSound));

        TonewheelOrganParameters silent = Combo(OrganModel.Farfisa);
        silent.FarfisaVoices = new bool[TonewheelOrganParameters.FarfisaVoiceCount];
        Assert.True(Rms(Play(silent, 0.3, 69), 4_800, 4_800) < 1e-6, "ohne Register still");
    }

    [Fact]
    public void Farfisa_BoosterIsLouderAndBrighter_BrillianceBrighter()
    {
        TonewheelOrganParameters normal = Combo(OrganModel.Farfisa);
        TonewheelOrganParameters boosted = Combo(OrganModel.Farfisa);
        boosted.FarfisaBooster = 1.0;
        TonewheelOrganParameters dull = Combo(OrganModel.Farfisa);
        dull.FarfisaBrilliance = 0.0;
        float[] normalSound = Play(normal, 0.5, 64);
        float[] boostedSound = Play(boosted, 0.5, 64);
        float[] dullSound = Play(dull, 0.5, 64);
        Assert.True(20.0 * Math.Log10(Rms(boostedSound, 9_600, 9_600) / Rms(normalSound, 9_600, 9_600)) > 4.0, "Booster lauter");
        static double Brightness(float[] samples) => Goertzel(samples, 9_600, 8_192, 9.0 * Note(64)) / Goertzel(samples, 9_600, 8_192, Note(64));
        Assert.True(Brightness(boostedSound) > Brightness(normalSound), "Booster heller");
        Assert.True(Brightness(normalSound) > 1.5 * Brightness(dullSound), "Brilliance");
    }

    [Fact]
    public void ComboVibrato_ModulatesThePitch()
    {
        TonewheelOrganParameters steady = Combo(OrganModel.Farfisa);
        TonewheelOrganParameters vibrato = Combo(OrganModel.Farfisa);
        vibrato.ComboVibrato = ComboVibrato.Heavy;
        float[] steadySound = Play(steady, 1.2, 81);
        float[] vibratoSound = Play(vibrato, 1.2, 81);

        // Mit Vibrato verteilt sich die Energie des Grundtons auf Nachbarfrequenzen.
        double steadyPeak = Goertzel(steadySound, 9_600, 32_768, Note(81)) / Rms(steadySound, 9_600, 32_768);
        double vibratoPeak = Goertzel(vibratoSound, 9_600, 32_768, Note(81)) / Rms(vibratoSound, 9_600, 32_768);
        Assert.True(vibratoPeak < 0.7 * steadyPeak, $"{vibratoPeak:F4} vs {steadyPeak:F4}");
    }

    [Fact]
    public void ModelSwitch_EndsHeldNotes_AndCombosSitNearTheTonewheelLevel()
    {
        TonewheelOrganParameters tonewheel = Combo(OrganModel.Tonewheel);
        TonewheelOrgan organ = new(tonewheel);
        organ.Prepare(SampleRate, Block);
        organ.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f, 0));
        Render(organ, 0.2);
        organ.LoadParameters(Combo(OrganModel.Vox));
        float[] after = Render(organ, 0.5);
        Assert.True(Rms(after, 12_000, 12_000) < 1e-5, "keine hängenden Töne");

        double reference = Rms(Play(tonewheel, 0.6, 48, 55, 60, 64, 67), 9_600, 14_400);
        foreach (OrganModel model in (OrganModel[])[OrganModel.Vox, OrganModel.Farfisa])
        {
            double level = Rms(Play(Combo(model), 0.6, 48, 55, 60, 64, 67), 9_600, 14_400);
            Assert.InRange(20.0 * Math.Log10(level / reference), -4.0, 4.0);
        }
    }

    [Fact]
    public void Drawbars_ActOnHeldNotes()
    {
        TonewheelOrganParameters parameters = Combo(OrganModel.Tonewheel);
        parameters.Drawbars = [0, 0, 8, 0, 0, 0, 0, 0, 0];
        parameters.KeyClick = 0.0;
        TonewheelOrgan organ = new(parameters);
        organ.Prepare(SampleRate, Block);
        organ.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f, 0));
        float[] before = Render(organ, 0.3);
        TonewheelOrganParameters pulled = parameters.Clone();
        pulled.Drawbars = [0, 0, 8, 0, 0, 8, 0, 0, 0];
        organ.LoadParameters(pulled);
        float[] after = Render(organ, 0.3);
        Assert.True(Goertzel(after, 4_800, 8_192, Note(84)) > 20.0 * Goertzel(before, 4_800, 8_192, Note(84)), "2′ kommt hinzu");
    }

    [Fact]
    public void Cpu_FarfisaAllVoicesTenKeysWithLeslie_StaysBelowFourPercent()
    {
        TonewheelOrganParameters parameters = Combo(OrganModel.Farfisa);
        parameters.FarfisaVoices = [true, true, true, true, true, true, true, true];
        parameters.IsRotarySpeakerEnabled = true;
        parameters.ComboVibrato = ComboVibrato.Light;
        TonewheelOrgan organ = new(parameters);
        organ.Prepare(SampleRate, Block);
        foreach (int note in (int[])[48, 52, 55, 60, 64, 67, 72, 76, 79, 84])
        {
            organ.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f, 0));
        }

        Render(organ, 0.5);
        Stopwatch stopwatch = Stopwatch.StartNew();
        Render(organ, 10.0);
        stopwatch.Stop();
        double percent = stopwatch.Elapsed.TotalSeconds / 10.0 * 100.0;
        Console.WriteLine($"AF Organ Farfisa CPU: {percent:F2} % of one core");
        Assert.True(percent < 4.0 * CpuBudgetGroup.Factor, $"{percent:F2} %");
    }
}
