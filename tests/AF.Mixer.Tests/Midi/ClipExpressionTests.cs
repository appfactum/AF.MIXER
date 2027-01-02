using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Midi;
using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.Tests.Midi;

/// <summary>Ausdruck, Reglerverläufe und SysEx in Clips: Aufnahme, Wiedergabe, Teilen, Speichern und Dateien.</summary>
public sealed class ClipExpressionTests
{
    [Fact]
    public void Recorder_KeepsExpressionControllersAndSystemExclusive()
    {
        NoteRecorder recorder = new();
        recorder.SetController(1, 0.25, 0.0);
        recorder.Begin(4.0);
        recorder.SetNoteExpression(NoteExpressionKind.Pitch, 60, 0.5, 4.9);
        recorder.NoteOn(60, 0.123456, 5.0);
        recorder.SetNoteExpression(NoteExpressionKind.Pitch, 60, 2.0, 5.5);
        recorder.SetNoteExpression(NoteExpressionKind.Pressure, 60, 0.7, 5.75);
        recorder.SetController(ClipControllerPoint.PitchBend, -0.5, 6.0);
        recorder.AddSystemExclusive([0xF0, 0x43, 0xF7], 6.5);
        recorder.NoteOff(60, 7.0, 0.4);
        recorder.NoteOn(64, 0.5, 5.0, channel: 3);
        recorder.SetChannelExpression(NoteExpressionKind.Pitch, 3, 1.0, 5.25);
        recorder.NoteOff(64, 6.0);
        MidiClipDefinition clip = recorder.Finish(8.0, 4, "Aufnahme")!;

        NoteDefinition note = clip.Notes.Single(candidate => candidate.NoteNumber == 60);
        Assert.Equal(0.123456, note.Velocity, 9);
        Assert.Equal(0.4, note.ReleaseVelocity);
        Assert.Equal(
            [new(NoteExpressionKind.Pitch, 0.0, 0.5), new(NoteExpressionKind.Pitch, 0.5, 2.0), new(NoteExpressionKind.Pressure, 0.75, 0.7)],
            note.Expression!);
        Assert.Equal(new NoteExpressionPoint(NoteExpressionKind.Pitch, 0.25, 1.0), Assert.Single(clip.Notes.Single(candidate => candidate.NoteNumber == 64).Expression!));
        Assert.Equal([new(1, 0.0, 0.25), new(ClipControllerPoint.PitchBend, 2.0, -0.5)], clip.Controllers!);
        Assert.Equal(2.5, Assert.Single(clip.SystemExclusives!).Beat);
    }

    [Fact]
    public void Sequence_SendsValuesBeforeTheNote_AndKeepsOtherNotesNeutral()
    {
        MidiClipDefinition clip = new()
        {
            LengthBeats = 4.0,
            Notes =
            [
                new NoteDefinition { NoteNumber = 60, StartBeat = 0.0, LengthBeats = 1.0, Expression = [new(NoteExpressionKind.Pitch, 0.0, 3.0), new(NoteExpressionKind.Pitch, 0.5, 5.0)] },
                new NoteDefinition { NoteNumber = 60, StartBeat = 1.0, LengthBeats = 1.0 },
                new NoteDefinition { NoteNumber = 72, StartBeat = 1.0, LengthBeats = 1.0 },
            ],
            Controllers = [new(ClipControllerPoint.PitchBend, 0.5, 0.5), new(20, 1.5, 1.0)],
        };
        List<MidiEvent> events = Play(clip, fromBeat: 0.0, beats: 5.0);
        int firstOn = events.FindIndex(midiEvent => midiEvent.EventType == MidiEventType.NoteOn);
        Assert.Contains(events[..firstOn], midiEvent => midiEvent.EventType == MidiEventType.NotePitch && midiEvent.Velocity == 3f);
        int secondOn = events.FindIndex(firstOn + 1, midiEvent => midiEvent.EventType == MidiEventType.NoteOn && midiEvent.NoteNumber == 60);
        Assert.Equal(0f, events.Last(midiEvent => midiEvent.EventType == MidiEventType.NotePitch).Velocity);
        Assert.True(events.FindLastIndex(midiEvent => midiEvent.EventType == MidiEventType.NotePitch) < secondOn);
        Assert.DoesNotContain(events, midiEvent => midiEvent.EventType == MidiEventType.NotePitch && midiEvent.NoteNumber == 72);

        // Räder kehren am Clip-Ende zurück, freie Regler bleiben stehen.
        Assert.Equal([0.5f, 0f], events.Where(midiEvent => midiEvent.EventType == MidiEventType.PitchBend).Select(midiEvent => midiEvent.Velocity));
        Assert.Equal((20, 1f), events.Where(midiEvent => midiEvent.EventType == MidiEventType.ControlChange).Select(midiEvent => (midiEvent.NoteNumber, midiEvent.Velocity)).Single());

        // Start mitten im Clip: das Rad steht sofort richtig.
        List<MidiEvent> later = Play(clip, fromBeat: 0.75, beats: 0.1);
        Assert.Equal(0.5f, later.Single(midiEvent => midiEvent.EventType == MidiEventType.PitchBend).Velocity);
    }

    [Fact]
    public void Split_KeepsControllersAtTheCut_AndSerializationKeepsEverything()
    {
        MidiClipDefinition clip = ExpressiveClip();
        ProjectDocument project = new() { Name = "P" };
        project.Tracks.Add(new TrackDefinition { Name = "Spur", MidiOutputDevice = "Synth", MidiOutputChannel = 4 });
        project.Tracks[0].Clips.Add(clip);
        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        MidiClipDefinition copy = loaded.Tracks[0].Clips[0];
        Assert.Equal(("Synth", 4), (loaded.Tracks[0].MidiOutputDevice, loaded.Tracks[0].MidiOutputChannel));
        Assert.Equal(clip.Notes[0].Expression!, copy.Notes[0].Expression!);
        Assert.Equal(clip.Controllers!, copy.Controllers!);
        Assert.Equal(clip.SystemExclusives![0].Data, copy.SystemExclusives![0].Data);

        // Alte Projekte bleiben klein: ohne Ausdruck steht nichts davon in der Datei.
        project.Tracks[0].Clips[0] = new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { LengthBeats = 1 }] };
        string plain = ProjectSerializer.ToJson(project);
        Assert.DoesNotContain("expression", plain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("systemExclusives", plain, StringComparison.OrdinalIgnoreCase);

        MidiClipDefinition back = ClipSplitting.SplitOff(copy, 2.0, 120.0);
        Assert.All(copy.Controllers!, point => Assert.True(point.Beat < 2.0));
        Assert.Equal(new ClipControllerPoint(ClipControllerPoint.PitchBend, 0.0, 0.25), back.Controllers![0]);
        Assert.Equal(1.0, Assert.Single(back.SystemExclusives!).Beat);
    }

    [Fact]
    public void SplittingANote_KeepsTheExpressionWhereItWas()
    {
        MidiClipDefinition clip = new()
        {
            LengthBeats = 4.0,
            Notes = [new NoteDefinition { LengthBeats = 2.0, Expression = [new(NoteExpressionKind.Pitch, 0.0, 1.0), new(NoteExpressionKind.Pitch, 0.5, 2.0), new(NoteExpressionKind.Pitch, 1.5, 3.0)] }],
        };
        NoteDefinition[] parts = [.. NoteEditing.Split(clip, [clip.Notes[0]], 2)];
        Assert.Equal([new(NoteExpressionKind.Pitch, 0.0, 1.0), new(NoteExpressionKind.Pitch, 0.5, 2.0)], parts[0].Expression!);
        Assert.Equal([new(NoteExpressionKind.Pitch, 0.0, 2.0), new(NoteExpressionKind.Pitch, 0.5, 3.0)], parts[1].Expression!);
    }

    [Fact]
    public void ClipFile_KeepsFullResolution()
    {
        ProjectDocument project = new() { Name = "Größe", TempoBeatsPerMinute = 97.5, TimeSignatureNumerator = 6, TimeSignatureDenominator = 8, KeyRootPitchClass = 4, KeyIsMinor = true };
        project.Tracks.Add(new TrackDefinition { Name = "Ausdrucksvoller Klang Ü", InstrumentKind = InstrumentKind.Poly });
        project.Tracks[0].Clips.Add(ExpressiveClip());
        for (int index = 0; index < 20; index++)
        {
            TrackDefinition extra = new() { Name = "T" + index, InstrumentKind = InstrumentKind.Poly };
            extra.Clips.Add(new MidiClipDefinition { LengthBeats = 4.0, Notes = [new NoteDefinition { NoteNumber = 40 + index, LengthBeats = 1.0 }] });
            project.Tracks.Add(extra);
        }

        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".midi2");
        try
        {
            MidiClipInterchange.FromProject(project).Save(path);
            Assert.Equal("SMF2CLIP"u8.ToArray(), File.ReadAllBytes(path)[..8]);
            MidiImportResult result = MidiFileImport.Load(path);
            Assert.Equal(("Größe", 97.5, 6, 8, 4, true), (result.Name, Math.Round(result.StartTempo, 3), result.Numerator, result.Denominator, result.KeyRootPitchClass, result.KeyIsMinor));
            Assert.Equal(21, result.Tracks.Count);
            Assert.Contains(result.Tracks, track => track.Group == 1);
            ImportedMidiTrack track = result.Tracks[0];
            Assert.Equal("Ausdrucksvoller Klang Ü", track.Name);
            NoteDefinition expected = project.Tracks[0].Clips[0].Notes[0];
            ImportedMidiNote note = track.Notes[0];
            Assert.Equal(expected.Velocity, note.Velocity, 4);
            Assert.Equal(0.3, note.ReleaseVelocity!.Value, 4);
            Assert.Equal(expected.Expression!.Count, note.Expression!.Count);
            foreach ((NoteExpressionPoint first, NoteExpressionPoint second) in expected.Expression.Zip(note.Expression))
            {
                Assert.Equal(first.Kind, second.Kind);
                Assert.Equal(first.Beat, second.Beat, 2);
                Assert.Equal(first.Value, second.Value, 6);
            }

            Assert.Equal(0.25, track.Controllers.First(point => point.Controller == ClipControllerPoint.PitchBend).Value, 8);
            Assert.Equal([0xF0, 0x43, 0x10, 0xF7], Assert.Single(track.SystemExclusives).Data);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void StandardMidiFile_CarriesControllersPressureAndSystemExclusive()
    {
        ProjectDocument project = new();
        TrackDefinition track = new() { Name = "A", InstrumentKind = InstrumentKind.Poly };
        track.Clips.Add(ExpressiveClip());
        project.Tracks.Add(track);
        MidiImportResult result = MidiFileImport.Import(StandardMidiFile.Parse(MidiFileExport.FromProject(project).ToBytes()));
        ImportedMidiTrack imported = Assert.Single(result.Tracks);
        Assert.Equal(0.25, imported.Controllers.First(point => point.Controller == ClipControllerPoint.PitchBend).Value, 3);
        Assert.Equal(1.0, imported.Controllers.First(point => point.Controller == 64).Value, 3);
        Assert.Equal([0xF0, 0x43, 0x10, 0xF7], Assert.Single(imported.SystemExclusives).Data);
        Assert.Equal(0.5, Assert.Single(imported.Notes[0].Expression!).Value, 2);
    }

    [Fact]
    public void OutputFeed_DeliversEventsAndSystemExclusiveInOrder_AtTheirTime()
    {
        InstrumentNode node = new("A", new SilentInstrument());
        using AutoResetEvent wake = new(false);
        MidiOutputFeed feed = new(wake) { LatencySeconds = 0.5 };
        long start = 1_000_000_000;
        feed.BeginBlock(480, 48_000, start);
        feed.TryWrite(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.5f));
        feed.TryWrite(new MidiEvent(240, MidiEventType.NoteOff, 60, 0f));
        feed.BeginBlock(480, 48_000, start + 10);
        feed.TryWrite(new MidiEvent(0, MidiEventType.NoteOn, 62, 0.5f));
        Assert.True(feed.TryRead(out MidiOutputItem first));
        Assert.True(feed.TryRead(out MidiOutputItem second));
        Assert.True(feed.TryRead(out MidiOutputItem third));
        double ticks = System.Diagnostics.Stopwatch.Frequency;
        Assert.Equal(start + (0.5 * ticks), first.DueTimestamp, 2.0);
        Assert.Equal(0.005, (second.DueTimestamp - first.DueTimestamp) / ticks, 6);

        // Der zweite Block kam „sofort“, gehört aber zehn Millisekunden später.
        Assert.InRange((third.DueTimestamp - first.DueTimestamp) / ticks, 0.0095, 0.0101);
        Assert.Null(node.OutputFeed);
        Assert.False(node.TryQueueSystemExclusive(0, [0xF0, 0xF7]));
    }

    private static MidiClipDefinition ExpressiveClip() => new()
    {
        Name = "Clip",
        LengthBeats = 4.0,
        Notes =
        [
            new NoteDefinition
            {
                NoteNumber = 60,
                LengthBeats = 2.0,
                Velocity = 0.654321,
                ReleaseVelocity = 0.3,
                Expression = [new(NoteExpressionKind.Pitch, 0.0, -1.25), new(NoteExpressionKind.Pressure, 0.5, 0.5), new(NoteExpressionKind.Timbre, 0.75, 0.9), new(NoteExpressionKind.Pan, 1.0, -0.5), new(NoteExpressionKind.Volume, 1.25, 0.75), new(NoteExpressionKind.Pitch, 1.5, 7.123)],
            },
        ],
        Controllers = [new(ClipControllerPoint.PitchBend, 1.0, 0.25), new(64, 1.5, 1.0), new(64, 3.5, 0.0)],
        SystemExclusives = [new(3.0, [0xF0, 0x43, 0x10, 0xF7])],
    };

    private static List<MidiEvent> Play(MidiClipDefinition clip, double fromBeat, double beats)
    {
        const double Rate = 48_000.0;
        const int Block = 480;
        CollectingInstrument instrument = new();
        InstrumentNode node = new("A", instrument);
        node.Prepare(Rate, Block);
        NoteEventSequence sequence = new([clip]);
        TempoMap tempo = TempoMap.FromProject(new ProjectDocument { TempoBeatsPerMinute = 120.0 });
        sequence.SeekToBeat(fromBeat);
        long position = tempo.BeatToSample(fromBeat, Rate);
        long end = tempo.BeatToSample(fromBeat + beats, Rate);
        for (; position < end; position += Block)
        {
            sequence.QueueEventsForBlock(position, Block, tempo, Rate, node);
            node.Process(new ProcessContext(Rate, Block, position, 120.0, true));
        }

        return instrument.Events;
    }

    private sealed class CollectingInstrument : IInstrument
    {
        public List<MidiEvent> Events { get; } = [];

        public void Prepare(double sampleRate, int maximumBlockSize)
        {
        }

        public void HandleEvent(in MidiEvent midiEvent) => Events.Add(midiEvent);

        public void Render(Span<float> leftChannel, Span<float> rightChannel)
        {
            leftChannel.Clear();
            rightChannel.Clear();
        }

        public void Reset()
        {
        }
    }

    private sealed class SilentInstrument : IInstrument
    {
        public void Prepare(double sampleRate, int maximumBlockSize)
        {
        }

        public void HandleEvent(in MidiEvent midiEvent)
        {
        }

        public void Render(Span<float> leftChannel, Span<float> rightChannel)
        {
        }

        public void Reset()
        {
        }
    }
}
