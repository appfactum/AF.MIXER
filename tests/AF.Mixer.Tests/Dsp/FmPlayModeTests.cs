using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Fm;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Etappe 5: Unisono, Mono und Legato, Portamento, Anschlagkurve, Vintage.</summary>
public sealed class FmPlayModeTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    [Fact]
    public void Unison_StartsSeveralDetunedVoicesSpreadInStereo_AtSimilarLevel()
    {
        FmPatch single = SineCarrier();
        FmPatch unison = SineCarrier();
        unison.UnisonVoices = 4;
        unison.UnisonDetuneCents = 20.0;
        unison.UnisonSpread = 1.0;

        FmSynthesizer synthesizer = Prepared(unison);
        synthesizer.HandleEvent(NoteOn(60));
        Assert.Equal(4, synthesizer.ActiveVoiceCount);

        (float[] singleLeft, _) = Render(single, [(0.0, NoteOn(60))], 1.0);
        (float[] left, float[] right) = Render(unison, [(0.0, NoteOn(60))], 1.0);
        double levelDifference = 20.0 * Math.Log10(Rms(left) / Rms(singleLeft));
        Assert.InRange(levelDifference, -6.0, 3.0);
        Assert.NotEqual(left, right);
    }

    [Fact]
    public void Unison_UsesAllVoicesForFewerNotes()
    {
        FmPatch patch = SineCarrier();
        patch.UnisonVoices = 8;
        FmSynthesizer synthesizer = Prepared(patch);
        for (int note = 60; note < 64; note++)
        {
            synthesizer.HandleEvent(NoteOn(note));
        }

        Assert.Equal(FmSynthesizer.VoiceCount, synthesizer.ActiveVoiceCount);
        synthesizer.HandleEvent(NoteOn(70));
        Assert.Equal(FmSynthesizer.VoiceCount, synthesizer.ActiveVoiceCount);
    }

    [Fact]
    public void Mono_PlaysOneNote_AndReturnsToTheHeldOneOnRelease()
    {
        FmPatch patch = SineCarrier();
        patch.PlayMode = PolyphonicPlayMode.Mono;
        (float[] output, _) = Render(patch, [(0.0, NoteOn(57)), (0.3, NoteOn(69)), (0.6, NoteOff(69))], 0.9);

        Assert.InRange(Frequency(output, 0.05, 0.28), 218.0, 222.0);
        Assert.InRange(Frequency(output, 0.35, 0.58), 436.0, 444.0);
        Assert.InRange(Frequency(output, 0.65, 0.88), 218.0, 222.0);

        FmSynthesizer synthesizer = Prepared(patch);
        synthesizer.HandleEvent(NoteOn(57));
        synthesizer.HandleEvent(NoteOn(69));
        synthesizer.HandleEvent(NoteOn(72));
        Assert.Equal(1, synthesizer.ActiveVoiceCount);
    }

    [Fact]
    public void Legato_GlidesWithoutRestartingTheEnvelope()
    {
        FmPatch patch = SineCarrier();
        patch.PlayMode = PolyphonicPlayMode.Legato;
        patch.PortamentoSeconds = 0.2;

        // Langsamer Anstieg: Bei Legato läuft er weiter, bei Mono beginnt er neu.
        patch.Operator(1).Rates = [40, 99, 99, 99];
        (float[] legato, _) = Render(patch, [(0.0, NoteOn(57)), (0.5, NoteOn(69))], 1.0);
        patch.PlayMode = PolyphonicPlayMode.Mono;
        patch.PortamentoSeconds = 0.0;
        (float[] mono, _) = Render(patch, [(0.0, NoteOn(57)), (0.5, NoteOn(69))], 1.0);

        double legatoAfterChange = Rms(legato[(int)(0.51 * SampleRate)..(int)(0.53 * SampleRate)]);
        double monoAfterChange = Rms(mono[(int)(0.51 * SampleRate)..(int)(0.53 * SampleRate)]);
        Assert.True(legatoAfterChange > monoAfterChange * 1.5, $"{legatoAfterChange} vs {monoAfterChange}");

        double midGlide = Frequency(legato, 0.57, 0.63);
        Assert.InRange(midGlide, 260.0, 400.0);
        Assert.InRange(Frequency(legato, 0.8, 0.98), 436.0, 444.0);
    }

    [Fact]
    public void PolyPortamento_GlidesFromTheLastNote_LegatoOnlyNeedsAHeldKey()
    {
        FmPatch patch = SineCarrier();
        patch.PortamentoSeconds = 0.3;
        (float[] output, _) = Render(patch, [(0.0, NoteOn(57)), (0.2, NoteOff(57)), (0.4, NoteOn(69))], 1.0);
        Assert.InRange(Frequency(output, 0.5, 0.56), 260.0, 400.0);
        Assert.InRange(Frequency(output, 0.8, 0.98), 436.0, 444.0);

        patch.IsPortamentoLegatoOnly = true;
        (float[] detached, _) = Render(patch, [(0.0, NoteOn(57)), (0.2, NoteOff(57)), (0.4, NoteOn(69))], 1.0);
        Assert.InRange(Frequency(detached, 0.45, 0.6), 436.0, 444.0);
    }

    [Fact]
    public void FixedVelocityCurve_IgnoresHowHardYouPlay()
    {
        FmPatch patch = SineCarrier();
        patch.Operator(1).VelocitySensitivity = 7;
        (float[] soft, _) = Render(patch, [(0.0, new MidiEvent(0, MidiEventType.NoteOn, 60, 0.2f))], 0.3);
        (float[] hard, _) = Render(patch, [(0.0, new MidiEvent(0, MidiEventType.NoteOn, 60, 1.0f))], 0.3);
        Assert.True(Rms(hard) > Rms(soft) * 2.0);

        patch.VelocityCurve = FmVelocityCurve.Fixed;
        (float[] fixedSoft, _) = Render(patch, [(0.0, new MidiEvent(0, MidiEventType.NoteOn, 60, 0.2f))], 0.3);
        (float[] fixedHard, _) = Render(patch, [(0.0, new MidiEvent(0, MidiEventType.NoteOn, 60, 1.0f))], 0.3);
        Assert.Equal(fixedSoft, fixedHard);

        patch.VelocityCurve = FmVelocityCurve.Soft;
        (float[] curvedSoft, _) = Render(patch, [(0.0, new MidiEvent(0, MidiEventType.NoteOn, 60, 0.2f))], 0.3);
        Assert.True(Rms(curvedSoft) > Rms(soft) * 1.3);
    }

    [Fact]
    public void Vintage_ChangesTheSoundButStaysClean()
    {
        FmPatch patch = SineCarrier();
        patch.Operator(1).Waveform = FmWaveform.Saw;
        (float[] plain, _) = Render(patch, [(0.0, NoteOn(60))], 0.5);
        patch.VintageAmount = 1.0;
        (float[] vintage, _) = Render(patch, [(0.0, NoteOn(60))], 0.5);

        Assert.NotEqual(plain, vintage);
        Assert.All(vintage, sample => Assert.True(float.IsFinite(sample)));
        Assert.True(Brightness(vintage) < Brightness(plain));
        double step = Math.Pow(2.0, -10.0);
        Assert.All(vintage.Take(4_000), sample => Assert.True(Math.Abs((sample / step) - Math.Round(sample / step)) < 1e-3));
    }

    [Fact]
    public void PlaySettings_SurviveJson()
    {
        FmPatch patch = SineCarrier();
        patch.PlayMode = PolyphonicPlayMode.Legato;
        patch.UnisonVoices = 5;
        patch.PortamentoSeconds = 0.25;
        patch.IsPortamentoLegatoOnly = true;
        patch.VelocityCurve = FmVelocityCurve.Hard;
        patch.VintageAmount = 0.4;
        FmPatch copy = FmPatchSerializer.TryDecode(FmPatchSerializer.Encode(patch))!;

        Assert.Equal(PolyphonicPlayMode.Legato, copy.PlayMode);
        Assert.Equal(5, copy.UnisonVoices);
        Assert.Equal(0.25, copy.PortamentoSeconds);
        Assert.True(copy.IsPortamentoLegatoOnly);
        Assert.Equal(FmVelocityCurve.Hard, copy.VelocityCurve);
        Assert.Equal(0.4, copy.VintageAmount);
        Assert.Equal(8, FmPatchSerializer.TryDecode("fm8:{\"UnisonVoices\":99}")!.UnisonVoices);
    }

    private static MidiEvent NoteOn(int note) => new(0, MidiEventType.NoteOn, note, 0.9f);

    private static MidiEvent NoteOff(int note) => new(0, MidiEventType.NoteOff, note, 0f);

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

    private static FmSynthesizer Prepared(FmPatch patch)
    {
        FmSynthesizer synthesizer = new(patch);
        synthesizer.Prepare(SampleRate, BlockSize);
        return synthesizer;
    }

    private static (float[] Left, float[] Right) Render(FmPatch patch, (double Seconds, MidiEvent Event)[] events, double seconds)
    {
        FmSynthesizer synthesizer = Prepared(patch);
        int totalBlocks = (int)(seconds * SampleRate / BlockSize);
        float[] left = new float[totalBlocks * BlockSize];
        float[] right = new float[totalBlocks * BlockSize];
        for (int blockIndex = 0; blockIndex < totalBlocks; blockIndex++)
        {
            foreach ((double eventSeconds, MidiEvent midiEvent) in events.Where(timed => (int)(timed.Seconds * SampleRate / BlockSize) == blockIndex))
            {
                synthesizer.HandleEvent(midiEvent);
            }

            synthesizer.Render(left.AsSpan(blockIndex * BlockSize, BlockSize), right.AsSpan(blockIndex * BlockSize, BlockSize));
        }

        return (left, right);
    }

    private static double Frequency(float[] samples, double fromSeconds, double toSeconds)
    {
        int start = (int)(fromSeconds * SampleRate);
        int end = Math.Min(samples.Length, (int)(toSeconds * SampleRate));
        int first = -1;
        int last = -1;
        int crossings = 0;
        for (int index = start + 1; index < end; index++)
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
}
