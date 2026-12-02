using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Tests.Dsp;

public sealed class SynthesizerTests
{
    private const double SampleRate = 48_000.0;

    [Fact]
    public void Envelope_RunsThroughAllStages()
    {
        AnalogEnvelope envelope = new();
        envelope.Prepare(SampleRate);
        envelope.Configure(attackMilliseconds: 10.0, decayMilliseconds: 50.0, sustainLevel: 0.5, releaseMilliseconds: 50.0);
        envelope.Trigger();

        double peakLevel = 0.0;
        int samplesUntilPeak = 0;
        for (int sampleIndex = 0; sampleIndex < 4_800; sampleIndex++)
        {
            double levelValue = envelope.NextSample();
            if (levelValue > peakLevel)
            {
                peakLevel = levelValue;
                samplesUntilPeak = sampleIndex;
            }
        }

        Assert.Equal(1.0, peakLevel, precision: 6);
        Assert.InRange(samplesUntilPeak, 300, 600);
        Assert.Equal(EnvelopeStage.Sustain, envelope.Stage);
        Assert.Equal(0.5, envelope.CurrentLevel, precision: 6);

        envelope.ReleaseNote();
        for (int sampleIndex = 0; sampleIndex < 9_600; sampleIndex++)
        {
            envelope.NextSample();
        }

        Assert.Equal(EnvelopeStage.Idle, envelope.Stage);
    }

    [Fact]
    public void MonoSynth_IsSilentWithoutNotes_AndSoundsWhilePlaying()
    {
        MonoSynthesizer synthesizer = CreatePreparedSynth(MonoSynthPresets.WarmBass);
        float[] leftChannel = new float[480];
        float[] rightChannel = new float[480];

        synthesizer.Render(leftChannel, rightChannel);
        Assert.Equal(0f, leftChannel.Max(MathF.Abs));

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 45, 0.9f));
        for (int blockIndex = 0; blockIndex < 10; blockIndex++)
        {
            synthesizer.Render(leftChannel, rightChannel);
        }

        Assert.True(leftChannel.Max(MathF.Abs) > 0.05f);
        Assert.Equal(leftChannel, rightChannel);
    }

    [Fact]
    public void MonoSynth_LegatoNote_DoesNotRestartEnvelope()
    {
        MonoSynthesizer synthesizer = CreatePreparedSynth(MonoSynthPresets.ClassicLead);
        float[] leftChannel = new float[480];
        float[] rightChannel = new float[480];

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 69, 0.8f));
        RenderBlocks(synthesizer, leftChannel, rightChannel, blockCount: 40);
        double levelBeforeLegato = Rms(leftChannel);

        // Zweite Taste, während die erste noch gehalten wird: kein neuer Anschlag, nur Tonhöhenwechsel.
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 72, 0.8f));
        synthesizer.Render(leftChannel, rightChannel);
        double levelAfterLegato = Rms(leftChannel);

        Assert.InRange(levelAfterLegato / levelBeforeLegato, 0.5, 2.0);
        Assert.True(synthesizer.IsSounding);
    }

    [Fact]
    public void MonoSynth_ReturnsToPreviousNote_WhenTopNoteIsReleased()
    {
        MonoSynthesizer synthesizer = CreatePreparedSynth(MonoSynthPresets.WarmBass);
        float[] leftChannel = new float[480];
        float[] rightChannel = new float[480];

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 40, 0.8f));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 47, 0.8f));
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 47, 0f));
        RenderBlocks(synthesizer, leftChannel, rightChannel, blockCount: 5);
        Assert.True(synthesizer.IsSounding);

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 40, 0f));
        RenderBlocks(synthesizer, leftChannel, rightChannel, blockCount: 200);
        Assert.False(synthesizer.IsSounding);
    }

    [Fact]
    public void HeldNoteList_UsesLastNotePriority()
    {
        HeldNoteList heldNotes = new();
        heldNotes.Push(60);
        heldNotes.Push(64);
        heldNotes.Push(67);
        Assert.Equal(67, heldNotes.TopNoteNumber);

        heldNotes.Remove(67);
        Assert.Equal(64, heldNotes.TopNoteNumber);

        heldNotes.Push(60);
        Assert.Equal(60, heldNotes.TopNoteNumber);
        Assert.Equal(2, heldNotes.Count);
    }

    [Fact]
    public void AllPresets_CreateIndependentParameterObjects()
    {
        foreach (MonoSynthPreset preset in MonoSynthPresets.All)
        {
            MonoSynthParameters firstParameters = preset.CreateParameters();
            MonoSynthParameters secondParameters = preset.CreateParameters();
            firstParameters.FilterCutoffHz = 12_345.0;
            Assert.NotEqual(12_345.0, secondParameters.FilterCutoffHz);
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.German));
            Assert.False(string.IsNullOrWhiteSpace(preset.Name.English));
        }
    }

    private static MonoSynthesizer CreatePreparedSynth(MonoSynthPreset preset)
    {
        MonoSynthesizer synthesizer = new(preset.CreateParameters());
        synthesizer.Prepare(SampleRate, 512);
        return synthesizer;
    }

    private static void RenderBlocks(MonoSynthesizer synthesizer, float[] leftChannel, float[] rightChannel, int blockCount)
    {
        for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            synthesizer.Render(leftChannel, rightChannel);
        }
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(sampleValue => (double)sampleValue * sampleValue));
}
