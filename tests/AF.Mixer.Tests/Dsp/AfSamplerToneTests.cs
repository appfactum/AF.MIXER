using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Seite Klang des AF Sampler (Schritt 6, Teil 2): Tonhöhe, Glide, Filter mit Hüllkurve, Drive, Modulation, Effekte, Morph.</summary>
public sealed class AfSamplerToneTests
{
    private const int Rate = 48_000;

    [Fact]
    public void NeutralTone_PlaysLikeBefore_AndTransposeShiftsThePitch()
    {
        using TemporaryFolder folder = new();
        SamplerParameters parameters = SoundWith(folder.Sine("a.wav", 440.0, 2.0), new SamplerToneSettings());
        Assert.True(parameters.Tone.IsNeutral);
        float[] plain = Render(parameters, 69, 0.8f, 1.0, 1.0);
        Assert.InRange(Frequency(plain, 0.2, 0.8), 435.0, 445.0);

        parameters.Tone.TransposeSemitones = 12.0;
        parameters.Tone.FineCents = 0.0;
        float[] octave = Render(parameters, 69, 0.8f, 1.0, 1.0);
        Assert.InRange(Frequency(octave, 0.2, 0.4), 870.0, 890.0);
    }

    [Fact]
    public void PitchBendAndGlide_MoveThePitch()
    {
        using TemporaryFolder folder = new();
        SamplerParameters parameters = SoundWith(folder.Sine("a.wav", 440.0, 8.0), new SamplerToneSettings { PitchBendSemitones = 12.0 });
        parameters.IsMonophonic = true;
        parameters.GlideMilliseconds = 400.0;
        Sampler sampler = Prepared(parameters);

        // Gebunden von A4 nach A5: die Tonhöhe gleitet, dieselbe Zone spielt weiter.
        float[] output = new float[Rate * 2];
        sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 69, 0.8f));
        RenderInto(sampler, output, 0, Rate / 2);
        sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 81, 0.8f));
        RenderInto(sampler, output, Rate / 2, Rate * 2);
        double before = Frequency(output, 0.3, 0.5);
        double during = Frequency(output, 0.62, 0.72);
        double after = Frequency(output, 1.2, 1.5);
        Assert.InRange(before, 435.0, 445.0);
        Assert.InRange(during, 480.0, 840.0);
        Assert.InRange(after, 870.0, 890.0);

        // Tonhöhenrad ganz nach oben: eine Oktave (Bereich 12).
        sampler.HandleEvent(new MidiEvent(0, MidiEventType.PitchBend, 0, 1.0f));
        float[] bent = new float[Rate / 2];
        RenderInto(sampler, bent, 0, bent.Length);
        Assert.InRange(Frequency(bent, 0.1, 0.4), 1_740.0, 1_780.0);
    }

    [Fact]
    public void Filter_TakesAwayHighs_AndItsEnvelopeOpensFirst()
    {
        using TemporaryFolder folder = new();
        string file = folder.Sine("bright.wav", 4_000.0, 2.0);
        double open = Rms(Render(SoundWith(file, new SamplerToneSettings()), 60, 0.8f, 1.5, 1.5), 0.2, 1.0);
        double closed = Rms(Render(SoundWith(file, new SamplerToneSettings { FilterMode = SamplerFilterMode.LowPass, CutoffHz = 400.0 }), 60, 0.8f, 1.5, 1.5), 0.2, 1.0);
        Assert.True(closed < open * 0.05, $"Tiefpass: {closed} gegen {open}");

        SamplerToneSettings envelope = new()
        {
            FilterMode = SamplerFilterMode.LowPass,
            CutoffHz = 400.0,
            FilterEnvelopeOctaves = 5.0,
            FilterAttackMilliseconds = 1.0,
            FilterDecayMilliseconds = 150.0,
            FilterSustain = 0.0,
        };
        float[] swept = Render(SoundWith(file, envelope), 60, 0.8f, 1.5, 1.5);
        Assert.True(Rms(swept, 0.01, 0.05) > Rms(swept, 0.8, 1.2) * 5.0, "Hüllkurve öffnet am Anfang");

        SamplerToneSettings highPass = new() { FilterMode = SamplerFilterMode.HighPass, CutoffHz = 10_000.0 };
        Assert.True(Rms(Render(SoundWith(file, highPass), 60, 0.8f, 1.5, 1.5), 0.2, 1.0) < open * 0.3);
    }

    [Fact]
    public void Modulation_LfoOnLevel_AndVelocityOnCutoff()
    {
        using TemporaryFolder folder = new();
        string file = folder.Sine("a.wav", 440.0, 2.0);
        SamplerToneSettings tremolo = new() { LfoShape = SamplerLfoShape.Square, LfoRateHertz = 4.0 };
        tremolo.Slots.Add(new SamplerModSlot { Source = SamplerModSource.Lfo, Target = SamplerModTarget.Level, Amount = 0.5 });
        Assert.False(tremolo.IsNeutral);
        float[] output = Render(SoundWith(file, tremolo), 69, 0.8f, 1.5, 1.5);
        double up = Rms(output, 0.02, 0.1);
        double down = Rms(output, 0.15, 0.23);
        Assert.True(up > down * 8.0, $"Rechteck-LFO ±12 dB: {up} gegen {down}");

        string bright = folder.Sine("b.wav", 3_000.0, 2.0);
        SamplerToneSettings velocity = new() { FilterMode = SamplerFilterMode.LowPass, CutoffHz = 300.0 };
        velocity.Slots.Add(new SamplerModSlot { Source = SamplerModSource.Velocity, Target = SamplerModTarget.Cutoff, Amount = 0.8 });
        SamplerParameters sound = SoundWith(bright, velocity);
        sound.VelocitySensitivity = 0.0;
        double soft = Rms(Render(sound, 60, 0.1f, 1.0, 1.0), 0.2, 0.8);
        double hard = Rms(Render(sound, 60, 1.0f, 1.0, 1.0), 0.2, 0.8);
        Assert.True(hard > soft * 3.0, $"Anschlag öffnet das Filter: {hard} gegen {soft}");
    }

    [Fact]
    public void Drive_AddsHarmonics_WithoutGettingMuchLouder()
    {
        using TemporaryFolder folder = new();
        string file = folder.Sine("a.wav", 220.0, 2.0, amplitude: 0.5);
        float[] clean = Render(SoundWith(file, new SamplerToneSettings()), 57, 1.0f, 1.0, 1.0);
        float[] driven = Render(SoundWith(file, new SamplerToneSettings { Drive = 1.0 }), 57, 1.0f, 1.0, 1.0);
        double cleanThird = Goertzel(clean, 0.2, 0.8, 660.0) / Goertzel(clean, 0.2, 0.8, 220.0);
        double drivenThird = Goertzel(driven, 0.2, 0.8, 660.0) / Goertzel(driven, 0.2, 0.8, 220.0);
        Assert.True(drivenThird > cleanThird * 5.0 && drivenThird > 0.05, $"dritte Harmonische {drivenThird} gegen {cleanThird}");
        Assert.InRange(Rms(driven, 0.2, 0.8) / Rms(clean, 0.2, 0.8), 0.7, 2.5);
    }

    [Fact]
    public void Effects_RunAfterTheVoices_AndKeepTheirTail()
    {
        using TemporaryFolder folder = new();
        string file = folder.Sine("click.wav", 440.0, 0.1);
        SamplerToneSettings tone = new();
        tone.Effects.Add(new PadEffectSettings { Kind = DelayEffect.Kind });
        SamplerParameters sound = SoundWith(file, tone);
        Assert.Single(sound.Tone.Effects);
        float[] dry = Render(SoundWith(file, new SamplerToneSettings()), 69, 0.8f, 0.1, 1.5);
        float[] wet = Render(sound, 69, 0.8f, 0.1, 1.5);
        Assert.True(Rms(dry, 0.4, 1.5) < 1e-4);
        Assert.True(Rms(wet, 0.2, 1.5) > 1e-3, "Echo nach dem Ende des Samples");

        // Unbekannte Effekte fallen beim Normalisieren weg, höchstens drei bleiben.
        tone.Effects.Add(new PadEffectSettings { Kind = "gibt-es-nicht" });
        tone.Effects.Add(new PadEffectSettings { Kind = ReverbEffect.Kind });
        tone.Effects.Add(new PadEffectSettings { Kind = ChorusEffect.Kind });
        tone.Effects.Add(new PadEffectSettings { Kind = PhaserEffect.Kind });
        tone.Normalize();
        Assert.Equal([DelayEffect.Kind, ReverbEffect.Kind, ChorusEffect.Kind], tone.Effects.Select(effect => effect.Kind));
    }

    [Fact]
    public void Morph_BlendsTheCorners_AndTheToneIsSaved()
    {
        SamplerToneSettings tone = new() { IsMorphing = true, PadX = 1.0, PadY = 0.0 };
        double[] cutoffs = [200.0, 800.0, 3_200.0, 12_800.0];
        for (int corner = 0; corner < 4; corner++)
        {
            tone.MorphCorners[corner] = new SamplerToneSettings { FilterMode = SamplerFilterMode.LowPass, CutoffHz = cutoffs[corner], Drive = corner * 0.25 };
        }

        tone.Normalize();
        Assert.True(tone.IsMorphing);
        Assert.Equal(800.0, SamplerToneMorph.Resolve(tone).CutoffHz, 3);
        tone.PadX = 0.5;
        tone.PadY = 0.5;
        SamplerToneSettings middle = SamplerToneMorph.Resolve(tone);
        Assert.Equal(Math.Pow(200.0 * 800.0 * 3_200.0 * 12_800.0, 0.25), middle.CutoffHz, 0);
        Assert.Equal(0.375, middle.Drive, 3);
        Assert.False(middle.IsMorphing);

        SamplerParameters parameters = new() { Tone = tone };
        SamplerParameters stored = SamplerSerializer.TryDecode(SamplerSerializer.Encode(parameters))!;
        Assert.True(stored.Tone.IsMorphing);
        Assert.Equal(12_800.0, stored.Tone.MorphCorners[3]!.CutoffHz);

        // Eine leere Ecke beendet den Morph.
        tone.MorphCorners[2] = null;
        tone.Normalize();
        Assert.False(tone.IsMorphing);
    }

    private static SamplerParameters SoundWith(string file, SamplerToneSettings tone) => new SamplerParameters
    {
        Zones = [new SamplerZoneSettings { FilePath = file, LowKey = 0, HighKey = 127, RootKey = 69 }],
        Tone = tone,
        VelocitySensitivity = 0.0,
        ReleaseMilliseconds = 5.0,
    }.Normalize();

    private static Sampler Prepared(SamplerParameters parameters)
    {
        Sampler sampler = new(Sampler.PrepareForPlaying(parameters.Clone().Normalize()));
        sampler.Prepare(Rate, 256);
        return sampler;
    }

    private static float[] Render(SamplerParameters parameters, int note, float velocity, double holdSeconds, double totalSeconds)
    {
        Sampler sampler = Prepared(parameters);
        float[] output = new float[(int)(totalSeconds * Rate)];
        sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, velocity));
        int release = (int)(holdSeconds * Rate);
        RenderInto(sampler, output, 0, Math.Min(release, output.Length));
        sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
        RenderInto(sampler, output, Math.Min(release, output.Length), output.Length);
        return output;
    }

    private static void RenderInto(Sampler sampler, float[] output, int from, int to)
    {
        float[] right = new float[256];
        for (int position = from; position < to; position += 256)
        {
            int count = Math.Min(256, to - position);
            sampler.Render(output.AsSpan(position, count), right.AsSpan(0, count));
        }
    }

    private static double Frequency(float[] samples, double fromSeconds, double toSeconds)
    {
        int from = (int)(fromSeconds * Rate), to = Math.Min(samples.Length, (int)(toSeconds * Rate));
        int crossings = 0;
        int first = -1, last = -1;
        for (int index = from + 1; index < to; index++)
        {
            if (samples[index - 1] <= 0f && samples[index] > 0f)
            {
                crossings++;
                first = first < 0 ? index : first;
                last = index;
            }
        }

        return crossings < 2 ? 0.0 : (crossings - 1) * (double)Rate / (last - first);
    }

    private static double Rms(float[] samples, double fromSeconds, double toSeconds)
    {
        int from = (int)(fromSeconds * Rate), to = Math.Min(samples.Length, (int)(toSeconds * Rate));
        double sum = 0.0;
        for (int index = from; index < to; index++)
        {
            sum += samples[index] * samples[index];
        }

        return Math.Sqrt(sum / Math.Max(1, to - from));
    }

    private static double Goertzel(float[] samples, double fromSeconds, double toSeconds, double frequency)
    {
        int from = (int)(fromSeconds * Rate), to = Math.Min(samples.Length, (int)(toSeconds * Rate));
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequency / Rate);
        double previous = 0.0, beforePrevious = 0.0;
        for (int index = from; index < to; index++)
        {
            double current = samples[index] + (coefficient * previous) - beforePrevious;
            beforePrevious = previous;
            previous = current;
        }

        return Math.Sqrt(Math.Max(0.0, (previous * previous) + (beforePrevious * beforePrevious) - (coefficient * previous * beforePrevious))) / Math.Max(1, to - from);
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-tone-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string Sine(string name, double frequency, double seconds, double amplitude = 0.4)
        {
            int length = (int)(seconds * Rate);
            float[] samples = new float[length];
            for (int index = 0; index < length; index++)
            {
                samples[index] = (float)(amplitude * Math.Sin(2.0 * Math.PI * frequency * index / Rate));
            }

            string path = System.IO.Path.Combine(Path, name);
            using (WaveFileWriter writer = new(path, Rate, 1))
            {
                writer.WriteInterleavedSamples(samples);
            }

            return path;
        }

        public void Dispose()
        {
            SamplerZoneBuilder.ClearCache();
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
