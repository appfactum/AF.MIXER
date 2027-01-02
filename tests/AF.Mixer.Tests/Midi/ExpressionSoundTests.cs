using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Midi;

/// <summary>Ausdruck einzelner Noten ist in den Instrumenten zu hören: gemessen am gerechneten Ton.</summary>
public sealed class ExpressionSoundTests
{
    private const int SampleRate = 48_000;

    [Theory]
    [InlineData(InstrumentKind.FmSynth)]
    [InlineData(InstrumentKind.MonoSynth)]
    [InlineData(InstrumentKind.Wavetable)]
    [InlineData(InstrumentKind.Supersaw)]
    [InlineData(InstrumentKind.Poly)]
    [InlineData(InstrumentKind.Rack)]
    [InlineData(InstrumentKind.GmSynth)]
    [InlineData(InstrumentKind.Vector)]
    [InlineData(InstrumentKind.Materia)]
    [InlineData(InstrumentKind.Nebula)]
    [InlineData(InstrumentKind.Prisma)]
    [InlineData(InstrumentKind.Swarm)]
    public void NotePitch_ChangesTheSoundLikeAnotherKey(InstrumentKind kind)
    {
        // Eine um zwölf Halbtöne verstimmte Note muss ihre Energie um eine Oktave nach oben verschieben.
        double plain = Centroid(Render(kind, 0f));
        double shifted = Centroid(Render(kind, 12f));
        Assert.True(plain > 0.0, "ohne Ton");
        Assert.True(shifted > plain * 1.25, $"{kind}: {plain:0} Hz → {shifted:0} Hz");
    }

    [Theory]
    [InlineData(InstrumentKind.FmSynth)]
    [InlineData(InstrumentKind.Wavetable)]
    [InlineData(InstrumentKind.Supersaw)]
    [InlineData(InstrumentKind.Poly)]
    [InlineData(InstrumentKind.GmSynth)]
    [InlineData(InstrumentKind.Vector)]
    [InlineData(InstrumentKind.Materia)]
    [InlineData(InstrumentKind.Nebula)]
    [InlineData(InstrumentKind.Prisma)]
    public void NoteVolumeAndPan_ActOnOneKeyOnly(InstrumentKind kind)
    {
        IInstrument instrument = Create(kind);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NotePan, 60, 1f));
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.9f));
        (float[] left, float[] right) = RenderFrames(instrument, SampleRate / 2);
        Assert.True(Rms(right) > Rms(left) * 1.5, $"{Rms(left)} {Rms(right)}");

        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteVolume, 60, 0f));
        RenderFrames(instrument, SampleRate * 5);
        (left, right) = RenderFrames(instrument, SampleRate / 4);
        double silenced = Rms(right);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 67, 0.9f));
        (left, right) = RenderFrames(instrument, SampleRate / 2);
        Assert.True(Rms(right) > silenced * 2.0 + 1e-3);

        // „Alle Töne aus“ räumt den Ausdruck weg.
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
        instrument.Reset();
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.9f));
        (left, right) = RenderFrames(instrument, SampleRate / 2);
        Assert.InRange(Rms(right) / Rms(left), 0.5, 2.0);
    }

    [Fact]
    public void NeutralExpression_ChangesNotASingleSample()
    {
        IInstrument plain = Create(InstrumentKind.FmSynth);
        IInstrument neutral = Create(InstrumentKind.FmSynth);
        neutral.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, 60, 0f));
        neutral.HandleEvent(new MidiEvent(0, MidiEventType.NoteVolume, 60, 1f));
        neutral.HandleEvent(new MidiEvent(0, MidiEventType.NoteTimbre, 60, -1f));
        plain.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        neutral.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        Assert.Equal(RenderFrames(plain, 20_000).Left, RenderFrames(neutral, 20_000).Left);
    }

    private static IInstrument Create(InstrumentKind kind)
    {
        IInstrument instrument = InstrumentFactory.Create(new TrackDefinition { InstrumentKind = kind, PresetIdentifier = InstrumentCatalog.Info(kind).DefaultPresetIdentifier }).Instrument;
        instrument.Prepare(SampleRate, 512);
        return instrument;
    }

    private static float[] Render(InstrumentKind kind, float semitones)
    {
        IInstrument instrument = Create(kind);
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NotePitch, 57, semitones));
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        RenderFrames(instrument, SampleRate / 2);
        return RenderFrames(instrument, 32_768).Left;
    }

    private static (float[] Left, float[] Right) RenderFrames(IInstrument instrument, int frames)
    {
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int offset = 0; offset < frames; offset += 512)
        {
            int length = Math.Min(512, frames - offset);
            instrument.Render(left.AsSpan(offset, length), right.AsSpan(offset, length));
        }

        return (left, right);
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));

    // Mittlere Frequenz über Goertzel-Bänder in Vierteltönen (logarithmisch gemittelt).
    private static double Centroid(float[] samples)
    {
        double weight = 0.0;
        double sum = 0.0;
        for (double note = 33.0; note < 110.0; note += 0.5)
        {
            double frequency = 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0);
            double step = 2.0 * Math.PI * frequency / SampleRate;
            double real = 0.0;
            double imaginary = 0.0;
            for (int index = 0; index < samples.Length; index += 1)
            {
                double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / samples.Length));
                real += samples[index] * window * Math.Cos(step * index);
                imaginary += samples[index] * window * Math.Sin(step * index);
            }

            double energy = (real * real) + (imaginary * imaginary);
            weight += energy;
            sum += energy * note;
        }

        return weight <= 0.0 ? 0.0 : 440.0 * Math.Pow(2.0, ((sum / weight) - 69.0) / 12.0);
    }
}
