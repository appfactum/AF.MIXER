using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

[Collection(CpuBudgetGroup.Name)]
public sealed class AfSamplerStretchTests
{
    private const int Rate = 48_000;

    [Fact]
    public void KeepTempo_ShiftsThePitch_ButKeepsTheLength()
    {
        Sampler sampler = SamplerWith(Zone(Tone(440.0, 1.0), SamplerPitchMode.KeepTempo));

        float[] rendered = Render(sampler, 69 + 7, 1.5);

        double fifth = 440.0 * Math.Pow(2.0, 7.0 / 12.0);
        Assert.True(Goertzel(rendered, 0.1, 0.8, fifth) > Goertzel(rendered, 0.1, 0.8, 440.0) * 10.0);
        Assert.True(Rms(rendered, 0.85, 0.95) > 0.05, "klingt bis fast zum Ende der Sekunde");
        Assert.True(Rms(rendered, 1.1, 1.4) < 0.002, "danach still");
    }

    [Fact]
    public void Repitch_StillPlaysLikeATapeMachine()
    {
        Sampler sampler = SamplerWith(Zone(Tone(440.0, 1.0), SamplerPitchMode.Repitch));

        float[] rendered = Render(sampler, 69 + 12, 1.0);

        Assert.True(Goertzel(rendered, 0.05, 0.4, 880.0) > Goertzel(rendered, 0.05, 0.4, 440.0) * 10.0);
        Assert.True(Rms(rendered, 0.55, 0.9) < 0.002, "eine Oktave höher dauert nur halb so lang");
    }

    [Fact]
    public void ProjectTempo_FollowsTheSong_AndKeepsThePitch()
    {
        SampleZone zone = Zone(Tone(440.0, 1.2), SamplerPitchMode.ProjectTempo);
        zone.OriginalTempoBeatsPerMinute = 100.0;
        Sampler sampler = SamplerWith(zone);
        sampler.SetTempo(150.0);

        float[] rendered = Render(sampler, 69, 1.5);

        Assert.True(Goertzel(rendered, 0.1, 0.6, 440.0) > 0.1);
        Assert.True(Rms(rendered, 0.65, 0.75) > 0.05, "1,2 s bei 150 statt 100 BPM dauern 0,8 s");
        Assert.True(Rms(rendered, 0.95, 1.4) < 0.002);
    }

    [Fact]
    public void StretchedVoice_StartsWithoutDelay_AndKeepsBeatsInPlace()
    {
        // Klicks alle 250 ms ab 100 ms: bei +5 Halbtönen und gleicher Länge müssen sie an derselben Stelle bleiben.
        float[] clicks = new float[Rate];
        for (double time = 0.1; time < 0.95; time += 0.25)
        {
            for (int index = 0; index < 240; index++)
            {
                clicks[(int)(time * Rate) + index] = (float)(0.8 * Math.Sin(2.0 * Math.PI * 2_000.0 * index / Rate) * Math.Exp(-index / 40.0));
            }
        }

        Sampler sampler = SamplerWith(Zone(clicks, SamplerPitchMode.KeepTempo));
        float[] rendered = Render(sampler, 69 + 5, 1.2);

        for (double time = 0.1; time < 0.95; time += 0.25)
        {
            int peak = PeakIndex(rendered, (int)((time - 0.06) * Rate), (int)((time + 0.06) * Rate));
            Assert.True(Math.Abs(peak - (time * Rate)) < 0.010 * Rate, $"Klick bei {time:0.00} s kam bei {(double)peak / Rate:0.000} s");
        }
    }

    [Fact]
    public void SustainLoop_KeepsSoundingWhileHeld_WithKeepTempo()
    {
        SampleZone zone = Zone(Tone(330.0, 0.6), SamplerPitchMode.KeepTempo);
        zone.LoopMode = SampleLoopMode.Sustain;
        zone.LoopStartIndex = (int)(0.2 * Rate);
        zone.LoopEndIndex = (int)(0.5 * Rate);
        zone.LoopCrossfadeLength = 960;
        zone.ClampPositions();
        Sampler sampler = SamplerWith(zone);

        float[] rendered = Render(sampler, 69 - 3, 2.5, holdSeconds: 2.0);

        Assert.True(Rms(rendered, 1.6, 1.9) > 0.05, "hält über das Sample hinaus");
        Assert.True(Rms(rendered, 2.35, 2.5) < 0.01, "verklingt nach dem Loslassen");
    }

    [Fact]
    public void Chops_TransposedOrTempoSynced_KeepTheirLength()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-stretch-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string song = Path.Combine(folder, "Song.wav");
            using (WaveFileWriter writer = new(song, Rate, 1))
            {
                writer.WriteInterleavedSamples(Tone(220.0, 2.0));
            }

            SamplerParameters parameters = new()
            {
                Mode = SamplerMode.Chops,
                Song = new SamplerSongSettings { FilePath = song, TempoBeatsPerMinute = 120.0, FollowsProjectTempo = false, FollowsProjectKey = true, ProjectKeyShiftSemitones = 3 },
                Chops = [new SamplerChopSettings { Start = 0, End = Rate, IsOneShot = true, TransposeSemitones = 4 }],
            };
            TrackDefinition track = new() { InstrumentKind = InstrumentKind.Sampler, InstrumentData = SamplerSerializer.Encode(parameters) };

            float[] rendered = Render(InstrumentFactory.Create(track).Instrument, SamplerParameters.DefaultChopBaseNote, 1.4, holdSeconds: 0.01);

            double shifted = 220.0 * Math.Pow(2.0, 7.0 / 12.0);
            Assert.True(Goertzel(rendered, 0.1, 0.8, shifted) > Goertzel(rendered, 0.1, 0.8, 220.0) * 10.0, "Versatz + Projekttonart = 7 Halbtöne");
            Assert.True(Rms(rendered, 0.85, 0.95) > 0.03, "Länge bleibt eine Sekunde");
            Assert.True(Rms(rendered, 1.15, 1.35) < 0.002);
        }
        finally
        {
            SamplerZoneBuilder.ClearCache();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Cpu_SixteenStretchedVoices_StayWithinBudget()
    {
        SampleZone zone = Zone(Tone(220.0, 4.0, stereo: true), SamplerPitchMode.KeepTempo);
        Sampler sampler = SamplerWith(zone);
        sampler.Prepare(Rate, 256);
        for (int note = 0; note < 16; note++)
        {
            sampler.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60 + note, 0.8f));
        }

        float[] left = new float[256], right = new float[256];
        for (int warm = 0; warm < 20; warm++)
        {
            sampler.Render(left, right);
        }

        const double seconds = 2.0;
        Stopwatch watch = Stopwatch.StartNew();
        for (int block = 0; block < seconds * Rate / 256; block++)
        {
            sampler.Render(left, right);
        }

        watch.Stop();
        double share = watch.Elapsed.TotalSeconds / seconds;
        Console.WriteLine($"AF Sampler: 16 Stimmen mit gleicher Länge: {share * 100.0:0.0} % eines Kerns");
        Assert.Equal(16, sampler.ActiveVoiceCount);
        Assert.True(share < 0.3 * CpuBudgetGroup.Factor, $"{share * 100.0:0.0} % eines Kerns");
    }

    private static SampleZone Zone(float[] samples, SamplerPitchMode mode)
    {
        SampleZone zone = new() { Sample = new SampleData("Test", samples, Rate), RootKey = 69, PitchMode = mode, ReleaseSeconds = 0.05 };
        zone.ClampPositions();
        return zone;
    }

    private static Sampler SamplerWith(SampleZone zone)
    {
        Sampler sampler = new(new SamplerParameters { Volume = 1.0 });
        sampler.LoadZones([zone]);
        SamplerParameters prepared = new() { Volume = 1.0 };
        prepared.Zones.Clear();
        typeof(Sampler).GetProperty("Stretchers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(sampler, new SamplerStretcherPool(SamplerStretcherPool.DefaultSize));
        return sampler;
    }

    private static float[] Tone(double frequency, double seconds, bool stereo = false)
    {
        float[] samples = new float[(int)(seconds * Rate)];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (float)(0.25 * (Math.Sin(2.0 * Math.PI * frequency * index / Rate) + (0.5 * Math.Sin(4.0 * Math.PI * frequency * index / Rate))));
        }

        return samples;
    }

    private static float[] Render(IInstrument instrument, int note, double totalSeconds, double holdSeconds = 10.0)
    {
        instrument.Prepare(Rate, 256);
        int total = (int)(totalSeconds * Rate);
        float[] left = new float[total];
        float[] right = new float[total];
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 1.0f));
        bool isReleased = false;
        for (int position = 0; position < total; position += 256)
        {
            if (!isReleased && position >= holdSeconds * Rate)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, note, 0f));
                isReleased = true;
            }

            int count = Math.Min(256, total - position);
            instrument.Render(left.AsSpan(position, count), right.AsSpan(position, count));
        }

        return left;
    }

    private static int PeakIndex(float[] samples, int from, int to)
    {
        int best = from;
        for (int index = Math.Max(0, from); index < Math.Min(samples.Length, to); index++)
        {
            if (Math.Abs(samples[index]) > Math.Abs(samples[best]))
            {
                best = index;
            }
        }

        return best;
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

        double power = (previous * previous) + (beforePrevious * beforePrevious) - (coefficient * previous * beforePrevious);
        return Math.Sqrt(Math.Max(0.0, power)) / Math.Max(1, to - from) * 2.0;
    }
}
