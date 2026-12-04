using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using Xunit;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Humanizer, Groove und Strumming: Töne rücken nach hinten, behalten ihre Länge und gehen nie verloren.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class MidiTimingProcessorTests
{
    private const double SampleRate = 48_000.0;
    private const double SamplesPerBeat = 24_000.0;
    private const int BlockSize = 256;

    private static MidiTimingSettings Settings(
        bool humanize = false, double timing = 0, double velocity = 0, double length = 0, bool groove = false, GrooveTemplate template = GrooveTemplate.Swing8, double amount = 0, double accent = 0, double strum = 0, StrumDirection direction = StrumDirection.Up)
        => new(humanize, timing, velocity, length, groove, template, amount, accent, strum, direction);

    // Spielt Ereignisse (absolute Sample-Zeiten) blockweise durch den Prozessor und gibt die Ausgabe mit absoluten Zeiten zurück.
    private static List<(long Time, MidiEvent Event)> Run(MidiTimingProcessor processor, MidiTimingSettings settings, IReadOnlyList<(long Time, MidiEvent Event)> input, long totalSamples, bool isPlaying = true)
    {
        List<(long, MidiEvent)> result = [];
        MidiEvent[] output = new MidiEvent[256];
        for (long blockStart = 0; blockStart < totalSamples; blockStart += BlockSize)
        {
            MidiEvent[] block = [.. input.Where(item => item.Time >= blockStart && item.Time < blockStart + BlockSize).Select(item => item.Event with { SampleOffset = (int)(item.Time - blockStart) })];
            int count = processor.Process(block, BlockSize, settings, SampleRate, SamplesPerBeat, blockStart / SamplesPerBeat, isPlaying, output);
            int previousOffset = 0;
            for (int index = 0; index < count; index++)
            {
                Assert.InRange(output[index].SampleOffset, previousOffset, BlockSize - 1);
                previousOffset = output[index].SampleOffset;
                result.Add((blockStart + output[index].SampleOffset, output[index]));
            }
        }

        return result;
    }

    private static (long, MidiEvent) On(long time, int note, float velocity = 0.8f) => (time, new MidiEvent(0, MidiEventType.NoteOn, note, velocity));

    private static (long, MidiEvent) Off(long time, int note) => (time, new MidiEvent(0, MidiEventType.NoteOff, note, 0f));

    [Fact]
    public void Neutral_PassesEverythingThroughUnchanged()
    {
        MidiTimingProcessor processor = new();
        List<(long, MidiEvent)> input = [On(10, 60), On(300, 64), Off(1_000, 60), Off(1_200, 64)];
        List<(long Time, MidiEvent Event)> output = Run(processor, MidiTimingSettings.Neutral, input, 4_096);
        Assert.Equal(input.Select(item => item.Item1), output.Select(item => item.Time));
        Assert.Equal(input.Select(item => item.Item2.NoteNumber), output.Select(item => item.Event.NoteNumber));
        Assert.False(processor.HasPending);
    }

    [Fact]
    public void Strum_SpreadsAChordFromLowToHigh_AndKeepsTheLengths()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(strum: 20.0);
        List<(long, MidiEvent)> input = [On(0, 67), On(0, 60), On(0, 64), Off(9_600, 67), Off(9_600, 60), Off(9_600, 64)];
        List<(long Time, MidiEvent Event)> output = Run(processor, settings, input, 24_000);
        long step = (long)(0.020 * SampleRate);
        Dictionary<int, long> starts = output.Where(item => item.Event.EventType == MidiEventType.NoteOn).ToDictionary(item => item.Event.NoteNumber, item => item.Time);
        Dictionary<int, long> ends = output.Where(item => item.Event.EventType == MidiEventType.NoteOff).ToDictionary(item => item.Event.NoteNumber, item => item.Time);
        Assert.Equal(0, starts[60]);
        Assert.Equal(step, starts[64]);
        Assert.Equal(2 * step, starts[67]);
        foreach (int note in new[] { 60, 64, 67 })
        {
            Assert.Equal(9_600, ends[note] - starts[note]);
        }

        Assert.False(processor.HasPending);
    }

    [Fact]
    public void Strum_DownStartsWithTheHighestNote_AndAlternateFlips()
    {
        MidiTimingProcessor down = new();
        List<(long Time, MidiEvent Event)> output = Run(down, Settings(strum: 10.0, direction: StrumDirection.Down), [On(0, 60), On(0, 64), On(0, 67)], 4_096);
        Assert.Equal([67, 64, 60], output.Select(item => item.Event.NoteNumber));

        MidiTimingProcessor alternate = new();
        output = Run(alternate, Settings(strum: 10.0, direction: StrumDirection.Alternate), [On(0, 60), On(0, 64), On(5_120, 60), On(5_120, 64)], 10_240);
        Assert.Equal([60, 64, 64, 60], output.Select(item => item.Event.NoteNumber));
    }

    [Fact]
    public void Groove_SwingDelaysTheOffbeatEighth_ButNotTheBeat()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(groove: true, template: GrooveTemplate.Swing8, amount: 1.0);
        long eighth = (long)(SamplesPerBeat / 2);
        List<(long Time, MidiEvent Event)> output = Run(processor, settings, [On(0, 60), On(eighth, 62), On(2 * eighth, 64)], 48_000);
        Assert.Equal(0, output[0].Time);

        // Voller Swing: die „Und“ rückt um zwei Drittel einer Sechzehntel (Triole).
        Assert.Equal(eighth + (long)Math.Round(0.667 * SamplesPerBeat / 4), output[1].Time);
        Assert.Equal(2 * eighth, output[2].Time);
    }

    [Fact]
    public void Groove_AccentsChangeVelocity_AndNeedsTheRunningGrid()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(groove: true, template: GrooveTemplate.Backbeat, amount: 1.0, accent: 1.0);
        long beat = (long)SamplesPerBeat;
        List<(long Time, MidiEvent Event)> output = Run(processor, settings, [On(0, 60, 0.6f), On(beat, 60, 0.6f)], 60_000);
        Assert.True(output[1].Event.Velocity > output[0].Event.Velocity * 1.2f);

        // Angehalten gibt es kein Raster: nichts wird verschoben oder betont.
        MidiTimingProcessor stopped = new();
        output = Run(stopped, Settings(groove: true, template: GrooveTemplate.Swing8, amount: 1.0, accent: 1.0), [On(12_000, 62, 0.6f)], 24_000, isPlaying: false);
        Assert.Equal(12_000, output[0].Time);
        Assert.Equal(0.6f, output[0].Event.Velocity, 4);
    }

    [Fact]
    public void Humanizer_DelaysWithinTheLimit_VariesVelocity_AndNeverLosesNotes()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(humanize: true, timing: 20.0, velocity: 1.0, length: 0.5);
        List<(long, MidiEvent)> input = [];
        for (int note = 0; note < 40; note++)
        {
            input.Add(On(note * 2_400L, 48 + (note % 24)));
            input.Add(Off((note * 2_400L) + 1_200, 48 + (note % 24)));
        }

        List<(long Time, MidiEvent Event)> output = Run(processor, settings, input, 120_000);
        List<(long Time, MidiEvent Event)> starts = [.. output.Where(item => item.Event.EventType == MidiEventType.NoteOn)];
        List<(long Time, MidiEvent Event)> ends = [.. output.Where(item => item.Event.EventType == MidiEventType.NoteOff)];
        Assert.Equal(40, starts.Count);
        Assert.Equal(40, ends.Count);
        long limit = (long)(0.020 * SampleRate) + 1;
        for (int note = 0; note < 40; note++)
        {
            long delay = starts[note].Time - (note * 2_400L);
            Assert.InRange(delay, 0, limit);

            // Das Ende wandert mit: der Ton ist mindestens so lang wie gespielt.
            Assert.True(ends[note].Time - starts[note].Time >= 1_200);
        }

        Assert.True(starts.Select(item => item.Time % 2_400).Distinct().Count() > 10);
        Assert.True(starts.Select(item => item.Event.Velocity).Distinct().Count() > 10);
        Assert.All(starts, item => Assert.InRange(item.Event.Velocity, 0.5f, 1.0f));
        Assert.False(processor.HasPending);
    }

    [Fact]
    public void RecentNotes_ReportWhatWasDone_NewestFirst()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(groove: true, template: GrooveTemplate.Swing16, amount: 1.0, accent: 1.0);
        long sixteenth = (long)(SamplesPerBeat / 4);
        Run(processor, settings, [On(0, 60), On(sixteenth, 62)], 24_000);
        TimedNote[] recent = new TimedNote[8];
        int count = processor.CopyRecentNotes(recent);
        Assert.Equal(2, count);
        Assert.Equal(2, processor.NoteSerial);
        Assert.Equal(1, recent[0].Step);
        Assert.Equal(0.333f, recent[0].GrooveSteps, 3);
        Assert.Equal(0, recent[1].Step);
        Assert.True(recent[0].VelocityAfter < recent[0].VelocityBefore);
    }

    [Fact]
    public void AllNotesOff_ClearsWaitingNotes()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(strum: 100.0);
        List<(long, MidiEvent)> input = [On(0, 60), On(0, 64), On(0, 67), (100, new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f))];
        List<(long Time, MidiEvent Event)> output = Run(processor, settings, input, 24_000);
        Assert.Equal(MidiEventType.AllNotesOff, output[^1].Event.EventType);
        // Die später fälligen Töne des Akkords erklingen nicht mehr.
        Assert.DoesNotContain(output, item => item.Event.EventType == MidiEventType.NoteOn && item.Event.NoteNumber != 60);
        Assert.False(processor.HasPending);
    }

    [Fact]
    public void Process_DoesNotAllocate()
    {
        MidiTimingProcessor processor = new();
        MidiTimingSettings settings = Settings(humanize: true, timing: 10.0, velocity: 0.5, groove: true, amount: 0.6, accent: 0.6, strum: 12.0);
        MidiEvent[] block = [new(0, MidiEventType.NoteOn, 60, 0.8f), new(0, MidiEventType.NoteOn, 64, 0.8f), new(0, MidiEventType.NoteOn, 67, 0.8f), new(200, MidiEventType.NoteOff, 60, 0f)];
        MidiEvent[] output = new MidiEvent[64];
        processor.Process(block, BlockSize, settings, SampleRate, SamplesPerBeat, 0.0, true, output);
        long allocated = Allocations.FewestBytes(() =>
        {
            for (int pass = 1; pass <= 200; pass++)
            {
                processor.Process(pass % 8 == 0 ? block : [], BlockSize, settings, SampleRate, SamplesPerBeat, pass * BlockSize / SamplesPerBeat, true, output);
            }
        });

        Assert.Equal(0, allocated);
    }
}
