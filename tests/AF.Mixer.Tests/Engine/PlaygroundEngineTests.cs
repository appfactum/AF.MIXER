using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Tests der Klangerzeugung des Spielplatzes: Einsatz am Takt, Akkorde, Wahrscheinlichkeit, Aufnahmequelle.</summary>
public sealed class PlaygroundEngineTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    /// <summary>Instrument, das Ereignisse mit ihrer Stelle im Gesamtlauf mitschreibt und einen Gleichpegel ausgibt.</summary>
    private sealed class RecordingInstrument : IInstrument
    {
        private int _heldCount;

        public List<(long Frame, MidiEvent Event)> Events { get; } = [];

        public long RenderedFrames { get; private set; }

        public void Prepare(double sampleRate, int maximumBlockSize)
        {
        }

        public void HandleEvent(in MidiEvent midiEvent)
        {
            Events.Add((RenderedFrames, midiEvent));
            _heldCount += midiEvent.EventType == MidiEventType.NoteOn ? 1 : midiEvent.EventType == MidiEventType.NoteOff ? -1 : 0;
        }

        public void Render(Span<float> leftChannel, Span<float> rightChannel)
        {
            float level = _heldCount > 0 ? 0.5f : 0f;
            leftChannel.Fill(level);
            rightChannel.Fill(level);
            RenderedFrames += leftChannel.Length;
        }

        public void Reset() => _heldCount = 0;
    }

    private static PlaygroundSlotDefinition slot(int bars, params (double Start, int Note)[] notes) => new()
    {
        Bars = bars,
        Notes = [.. notes.Select(note => new NoteDefinition { StartBeat = note.Start, LengthBeats = 0.5, NoteNumber = note.Note, Velocity = 0.8 })],
    };

    private static (PlaygroundEngine Engine, PlaygroundBodyRuntime Body, RecordingInstrument Instrument) create(PlaygroundSlotDefinition slotDefinition, bool isDrumKit = false)
    {
        PlaygroundEngine engine = new();
        engine.Prepare(SampleRate, BlockSize);
        RecordingInstrument instrument = new();
        PlaygroundBodyRuntime body = new(Guid.NewGuid(), instrument, isDrumKit, 1f);
        body.SetPatterns([new PlaygroundPattern(slotDefinition)]);
        body.SetTargetGains(1f, 1f);
        engine.SetBodies([body]);
        return (engine, body, instrument);
    }

    private static void run(PlaygroundEngine engine, double seconds, TempoMap tempo)
    {
        int blocks = (int)Math.Ceiling(seconds * SampleRate / BlockSize);
        for (int blockIndex = 0; blockIndex < blocks; blockIndex++)
        {
            engine.Process(0, BlockSize, isTransportPlaying: false, tempo);
        }
    }

    [Fact]
    public void SwitchedOnSlot_StartsOnTheNextBar()
    {
        // 120 BPM: ein Takt = 2 s = 96 000 Frames. Eingeschaltet nach 0,3 s → erste Note am Anfang von Takt 2.
        (PlaygroundEngine engine, PlaygroundBodyRuntime body, RecordingInstrument instrument) = create(slot(1, (0.0, 60), (2.0, 64)));
        TempoMap tempo = TempoMap.Constant(120.0);
        run(engine, 0.3, tempo);
        body.SetDesiredMask(1);
        Assert.NotEqual(body.ActiveMask, body.DesiredMask);
        run(engine, 3.5, tempo);
        List<(long Frame, MidiEvent Event)> noteOns = [.. instrument.Events.Where(entry => entry.Event.EventType == MidiEventType.NoteOn)];
        Assert.Equal(60, noteOns[0].Event.NoteNumber);
        Assert.InRange(noteOns[0].Frame, 96_000 - 2, 96_000 + 2);
        Assert.Equal(64, noteOns[1].Event.NoteNumber);
        Assert.InRange(noteOns[1].Frame, 144_000 - 2, 144_000 + 2);
        Assert.Equal(1, body.ActiveMask);
        Assert.True(double.IsNaN(body.PendingSwitchBeat));
    }

    [Fact]
    public void SwitchedOffSlot_StopsOnTheNextBar_AndReleasesItsNotes()
    {
        (PlaygroundEngine engine, PlaygroundBodyRuntime body, RecordingInstrument instrument) = create(slot(1, (0.0, 60)));
        TempoMap tempo = TempoMap.Constant(120.0);
        body.SetDesiredMask(1);
        run(engine, 2.2, tempo);
        body.SetDesiredMask(0);
        run(engine, 6.0, tempo);
        int noteOns = instrument.Events.Count(entry => entry.Event.EventType == MidiEventType.NoteOn);
        int noteOffs = instrument.Events.Count(entry => entry.Event.EventType == MidiEventType.NoteOff);
        Assert.Equal(2, noteOns);
        Assert.Equal(noteOns, noteOffs);
        Assert.Equal(0, body.ActiveMask);
    }

    [Fact]
    public void FollowingSlot_IsTransposedByTheChordOfEachBar_DrumsAreNot()
    {
        PlaygroundSlotDefinition following = slot(1, (0.0, 57));
        following.FollowsChords = true;
        (PlaygroundEngine engine, PlaygroundBodyRuntime body, RecordingInstrument instrument) = create(following);
        engine.SetChordOffsets([0, 8, 3, 10]);
        body.SetDesiredMask(1);
        run(engine, 8.5, TempoMap.Constant(120.0));
        int[] notes = [.. instrument.Events.Where(entry => entry.Event.EventType == MidiEventType.NoteOn).Select(entry => entry.Event.NoteNumber)];
        Assert.Equal([57, 65, 60, 67], notes[..4]);

        (PlaygroundEngine drumEngine, PlaygroundBodyRuntime drums, RecordingInstrument drumInstrument) = create(following, isDrumKit: true);
        drumEngine.SetChordOffsets([0, 8, 3, 10]);
        drums.SetDesiredMask(1);
        run(drumEngine, 8.5, TempoMap.Constant(120.0));
        Assert.All(drumInstrument.Events.Where(entry => entry.Event.EventType == MidiEventType.NoteOn), entry => Assert.Equal(57, entry.Event.NoteNumber));
    }

    [Fact]
    public void Probability_PlaysAboutHalf_AndRepeatsTheSameWay()
    {
        PlaygroundSlotDefinition chancy = new() { Bars = 1 };
        for (int step = 0; step < 16; step++)
        {
            chancy.Notes.Add(new NoteDefinition { StartBeat = step * 0.25, LengthBeats = 0.1, NoteNumber = 60, Velocity = 0.8, Probability = 0.5 });
        }

        int count()
        {
            (PlaygroundEngine engine, PlaygroundBodyRuntime body, RecordingInstrument instrument) = create(chancy);
            body.SetDesiredMask(1);
            run(engine, 20.5, TempoMap.Constant(120.0));
            return instrument.Events.Count(entry => entry.Event.EventType == MidiEventType.NoteOn);
        }

        int first = count();
        Assert.InRange(first, 50, 110);
        Assert.Equal(first, count());
    }

    [Fact]
    public void Pattern_AppliesSwingAndGlide()
    {
        PlaygroundSlotDefinition definition = slot(1, (0.0, 40), (0.25, 43), (0.5, 45));
        definition.Swing = 0.4;
        definition.Notes[0].Glides = true;
        PlaygroundPattern pattern = new(definition);
        Assert.Equal(0.0, pattern.Notes[0].StartBeat, 6);
        Assert.Equal(0.35, pattern.Notes[1].StartBeat, 6);
        Assert.Equal(0.5, pattern.Notes[2].StartBeat, 6);
        Assert.True(pattern.Notes[0].LengthBeats > 0.25);
        Assert.Equal(0.5, pattern.Notes[2].LengthBeats, 6);
    }

    [Fact]
    public void Pattern_PlaysRollsAsRepeats_AndHonorsSolo()
    {
        PlaygroundSlotDefinition definition = slot(1, (0.0, 36), (1.0, 38));
        definition.Notes[0].LengthBeats = 0.5;
        definition.Notes[0].Repeats = 4;
        PlaygroundPattern pattern = new(definition);
        Assert.Equal(5, pattern.Notes.Length);
        Assert.Equal(0.375, pattern.Notes[3].StartBeat, 6);

        definition.SoloNoteNumbers = [38];
        pattern = new PlaygroundPattern(definition);
        Assert.Single(pattern.Notes);
        Assert.Equal(38, pattern.Notes[0].NoteNumber);
    }

    [Fact]
    public void Output_IsARecordingSource_WithoutLatency()
    {
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition { InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0, IsAudioInputStereo = true, RecordingSource = new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground } });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        engine.RefreshPlaygroundSources();
        Assert.Same(engine.Playground.Output, engine.FindInputSource(new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground }.SourceKey()));
        Assert.Same(engine.Playground.Output, engine.ResolveInputSource(project.Tracks[0]));
        Assert.Equal(0, engine.RecordingLatencyFramesFor(engine.Tracks[0]));

        RecordingInstrument instrument = new();
        PlaygroundBodyRuntime body = new(Guid.NewGuid(), instrument, false, 1f);
        engine.Playground.SetBodies([body]);
        engine.RefreshPlaygroundSources();
        string bodyKey = new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground, Identifier = body.Identifier.ToString("D") }.SourceKey();
        Assert.Same(body.Output, engine.FindInputSource(bodyKey));
        engine.Playground.SetBodies([]);
        engine.RefreshPlaygroundSources();
        Assert.Null(engine.FindInputSource(bodyKey));
    }

    [Fact]
    public void Engine_MixesThePlaygroundIntoTheOutput_AndKeepsARetrospective()
    {
        using PlaybackEngine engine = new(new ProjectDocument(), workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        RecordingInstrument instrument = new();
        PlaygroundBodyRuntime body = new(Guid.NewGuid(), instrument, false, 1f);
        body.SetTargetGains(1f, 1f);
        engine.Playground.SetBodies([body]);
        engine.Playground.EnableRetro();
        body.SendLiveNote(true, 60, 1f);
        float[] output = new float[BlockSize * 2 * 40];
        engine.RenderInterleaved(output);
        Assert.True(output.Max() > 0.4f);
        (float[] left, float[] right) = engine.Playground.CopyRetro(0.1);
        Assert.Equal((int)(0.1 * SampleRate), left.Length);
        Assert.True(left[^1] > 0.4f && right[^1] > 0.4f);
    }
}
