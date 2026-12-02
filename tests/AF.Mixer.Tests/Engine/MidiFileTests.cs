using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Standard-MIDI-Dateien: lesen, schreiben, Projekt-Export und -Import.</summary>
public sealed class MidiFileTests
{
    [Fact]
    public void Parse_ReadsRunningStatusNoteOnZeroAndMeta()
    {
        byte[] data =
        [
            .. "MThd"u8, 0, 0, 0, 6, 0, 0, 0, 1, 0x01, 0xE0,
            .. "MTrk"u8, 0, 0, 0, 0x23,
            0x00, 0xFF, 0x03, 0x04, (byte)'T', (byte)'e', (byte)'s', (byte)'t',
            0x00, 0xFF, 0x51, 0x03, 0x07, 0xA1, 0x20,
            0x00, 0x90, 0x3C, 0x64,
            0x83, 0x60, 0x3C, 0x00,
            0x00, 0x40, 0x50,
            0x81, 0x70, 0x80, 0x40, 0x00,
            0x00, 0xFF, 0x2F, 0x00,
        ];

        StandardMidiFile file = StandardMidiFile.Parse(data);

        Assert.Equal(0, file.Format);
        Assert.Equal(480, file.TicksPerQuarter);
        MidiFileTrack track = Assert.Single(file.Tracks);
        Assert.Equal("Test", track.Name);
        Assert.Contains(track.Events, midiEvent => midiEvent is { Kind: MidiFileEventKind.Tempo, Data1: 500_000 });
        Assert.Equal(
            [(0L, MidiFileEventKind.NoteOn, 60), (480L, MidiFileEventKind.NoteOff, 60), (480L, MidiFileEventKind.NoteOn, 64), (720L, MidiFileEventKind.NoteOff, 64)],
            track.Events.Where(midiEvent => midiEvent.Kind is MidiFileEventKind.NoteOn or MidiFileEventKind.NoteOff).Select(midiEvent => (midiEvent.Tick, midiEvent.Kind, midiEvent.Data1)));
    }

    [Fact]
    public void Parse_RejectsGarbageAndSmpteButToleratesTruncatedTracks()
    {
        Assert.Throws<InvalidDataException>(() => StandardMidiFile.Parse("RIFF1234WAVEfmt "u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => StandardMidiFile.Parse([.. "MThd"u8, 0, 0, 0, 6, 0, 1, 0, 1, 0xE7, 0x28]));

        byte[] truncated = [.. "MThd"u8, 0, 0, 0, 6, 0, 0, 0, 1, 0, 96, .. "MTrk"u8, 0, 0, 0, 0x20, 0x00, 0x90, 0x3C, 0x64, 0x60, 0x80];
        MidiImportResult result = MidiFileImport.Import(StandardMidiFile.Parse(truncated));
        ImportedMidiNote note = Assert.Single(Assert.Single(result.Tracks).Notes);
        Assert.Equal(60, note.NoteNumber);
    }

    [Fact]
    public void WriteAndParse_RoundTripsEvents()
    {
        StandardMidiFile file = new(1, 960);
        MidiFileTrack track = new();
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: "Klavier ä"));
        track.Events.Add(new MidiFileEvent(960, MidiFileEventKind.NoteOn, 3, 61, 99));
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ProgramChange, 3, 5));
        track.Events.Add(new MidiFileEvent(1920, MidiFileEventKind.NoteOff, 3, 61, 0));
        track.Events.Add(new MidiFileEvent(1920, MidiFileEventKind.PitchBend, 3, 12_000));
        track.Events.Add(new MidiFileEvent(100_000, MidiFileEventKind.TimeSignature, Data1: 7, Data2: 8));
        track.Events.Add(new MidiFileEvent(100_000, MidiFileEventKind.KeySignature, Data1: -3, Data2: 1));
        file.Tracks.Add(track);

        StandardMidiFile parsed = StandardMidiFile.Parse(file.ToBytes());

        Assert.Equal(1, parsed.Format);
        Assert.Equal(960, parsed.TicksPerQuarter);
        List<MidiFileEvent> events = parsed.Tracks[0].Events;
        Assert.Equal("Klavier ä", parsed.Tracks[0].Name);
        Assert.Contains(events, midiEvent => midiEvent is { Kind: MidiFileEventKind.ProgramChange, Channel: 3, Data1: 5, Tick: 0 });
        Assert.Contains(events, midiEvent => midiEvent is { Kind: MidiFileEventKind.NoteOn, Channel: 3, Data1: 61, Data2: 99, Tick: 960 });
        Assert.Contains(events, midiEvent => midiEvent is { Kind: MidiFileEventKind.NoteOff, Data1: 61, Tick: 1920 });
        Assert.Contains(events, midiEvent => midiEvent is { Kind: MidiFileEventKind.PitchBend, Data1: 12_000 });
        Assert.Contains(events, midiEvent => midiEvent is { Kind: MidiFileEventKind.TimeSignature, Data1: 7, Data2: 8, Tick: 100_000 });
        Assert.Contains(events, midiEvent => midiEvent is { Kind: MidiFileEventKind.KeySignature, Data1: -3, Data2: 1 });
    }

    [Fact]
    public void ProjectExport_ThenImport_KeepsNotesTempoMeterAndKey()
    {
        ProjectDocument project = new() { Name = "Song", TempoBeatsPerMinute = 100.0, KeyRootPitchClass = 9, KeyIsMinor = true };
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 16.0, BeatsPerMinute = 130.0 });
        project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = 4, Numerator = 3, Denominator = 4 });
        TrackDefinition piano = new() { Name = "Piano", InstrumentKind = InstrumentKind.Keys, VolumeDecibels = -6.0, Pan = -0.5 };
        piano.Clips.Add(new MidiClipDefinition
        {
            StartBeat = 4.0,
            LengthBeats = 4.0,
            Notes =
            [
                new NoteDefinition { StartBeat = 0.0, LengthBeats = 1.0, NoteNumber = 60, Velocity = 1.0 },
                new NoteDefinition { StartBeat = 1.5, LengthBeats = 4.0, NoteNumber = 64, Velocity = 0.5 },
                new NoteDefinition { StartBeat = 2.0, LengthBeats = 1.0, NoteNumber = 67, IsMuted = true },
            ],
        });
        TrackDefinition drums = new() { Name = "Drums", InstrumentKind = InstrumentKind.DrumMachine };
        drums.Clips.Add(new MidiClipDefinition { StartBeat = 0.0, LengthBeats = 4.0, Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = 0.25, NoteNumber = 36, Velocity = 0.8, Repeats = 2 }] });
        project.Tracks.Add(piano);
        project.Tracks.Add(drums);
        project.Tracks.Add(new TrackDefinition { Name = "Muted", IsMuted = true, Clips = [new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { LengthBeats = 1, NoteNumber = 50 }] }] });

        MidiImportResult result = MidiFileImport.Import(StandardMidiFile.Parse(MidiFileExport.FromProject(project).ToBytes()));

        Assert.Equal("Song", result.Name);
        Assert.Equal(100.0, result.StartTempo, 2);
        Assert.Equal(16.0, Assert.Single(result.TempoChanges).Beat, 6);
        Assert.Equal(130.0, result.TempoChanges[0].BeatsPerMinute, 2);
        Assert.Equal((4, 4), (result.Numerator, result.Denominator));
        TimeSignatureChangeDefinition signature = Assert.Single(result.TimeSignatureChanges);
        Assert.Equal((4, 3, 4), (signature.Bar, signature.Numerator, signature.Denominator));
        Assert.Equal(9, result.KeyRootPitchClass);
        Assert.True(result.KeyIsMinor);

        Assert.Equal(["Piano", "Drums"], result.Tracks.Select(track => track.Name));
        ImportedMidiTrack importedPiano = result.Tracks[0];
        Assert.False(importedPiano.IsDrums);
        Assert.Equal(0, importedPiano.Program);
        Assert.Equal(
            [(4.0, 1.0, 60, 127), (5.5, 2.5, 64, 64)],
            importedPiano.Notes.Select(note => (note.StartBeat, note.LengthBeats, note.NoteNumber, (int)Math.Round(note.Velocity * 127))));
        ImportedMidiTrack importedDrums = result.Tracks[1];
        Assert.True(importedDrums.IsDrums);
        Assert.Equal(MidiFileExport.DrumChannel, importedDrums.Channel);
        Assert.Equal(2, importedDrums.Notes.Count);
        Assert.Equal(0.125, importedDrums.Notes[1].StartBeat, 6);
    }

    [Fact]
    public void ProjectExport_WritesRampsAsSteppedTemposWithTheRightDuration()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 60.0 };
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 120.0, IsRamp = true });

        StandardMidiFile file = MidiFileExport.FromProject(project);
        List<MidiFileEvent> tempos = [.. file.Tracks[0].Events.Where(midiEvent => midiEvent.Kind == MidiFileEventKind.Tempo).OrderBy(midiEvent => midiEvent.Tick)];

        // Dauer der Stufen bis Schlag 4 = Dauer der Rampe (4 · ln 2 s).
        double seconds = 0.0;
        for (int index = 0; index < tempos.Count; index++)
        {
            long endTick = index + 1 < tempos.Count ? tempos[index + 1].Tick : 4 * 960;
            if (tempos[index].Tick >= 4 * 960)
            {
                break;
            }

            seconds += (endTick - tempos[index].Tick) / 960.0 * tempos[index].Data1 / 1_000_000.0;
        }

        Assert.Equal(4.0 * Math.Log(2.0), seconds, 3);
        Assert.Equal(500_000, tempos[^1].Data1);
    }

    [Fact]
    public void ClipExport_StartsAtZeroWithTheTempoAtTheClip()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 90.0 };
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 8.0, BeatsPerMinute = 140.0 });
        TrackDefinition track = new() { Name = "Bass", InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "mono.warm-bass" };
        MidiClipDefinition clip = new() { Name = "Riff", StartBeat = 12.0, LengthBeats = 4.0, Notes = [new NoteDefinition { StartBeat = 0.5, LengthBeats = 0.5, NoteNumber = 36 }] };

        MidiImportResult result = MidiFileImport.Import(StandardMidiFile.Parse(MidiFileExport.FromClip(project, track, clip).ToBytes()));

        Assert.Equal("Riff", result.Name);
        Assert.Equal(140.0, result.StartTempo, 2);
        Assert.Empty(result.TempoChanges);
        ImportedMidiTrack imported = Assert.Single(result.Tracks);
        Assert.Equal(38, imported.Program);
        Assert.Equal(0.5, Assert.Single(imported.Notes).StartBeat, 6);
    }

    [Fact]
    public void FormatZero_IsSplitByChannel()
    {
        StandardMidiFile file = new(0, 96);
        MidiFileTrack track = new();
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: "Songtitel"));
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ProgramChange, 0, 33));
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.NoteOn, 0, 40, 100));
        track.Events.Add(new MidiFileEvent(96, MidiFileEventKind.NoteOff, 0, 40));
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.NoteOn, 9, 36, 100));
        track.Events.Add(new MidiFileEvent(0, MidiFileEventKind.NoteOn, 9, 42, 80));
        track.Events.Add(new MidiFileEvent(48, MidiFileEventKind.NoteOff, 9, 36));
        file.Tracks.Add(track);

        MidiImportResult result = MidiFileImport.Import(StandardMidiFile.Parse(file.ToBytes()));

        Assert.Equal(2, result.Tracks.Count);
        Assert.Equal((0, 33, false, ""), (result.Tracks[0].Channel, result.Tracks[0].Program, result.Tracks[0].IsDrums, result.Tracks[0].Name));
        Assert.True(result.Tracks[1].IsDrums);

        // Nie losgelassene Note endet mit dem letzten Ereignis der Spur.
        Assert.Equal(1.0, result.Tracks[1].Notes.Single(note => note.NoteNumber == 42).LengthBeats, 6);
        Assert.Equal(3, result.NoteCount);
    }

    [Fact]
    public void ImportResult_AppliesTempoMeterAndCreatesBarAlignedClips()
    {
        ProjectDocument source = new() { TempoBeatsPerMinute = 87.0, TimeSignatureNumerator = 6, TimeSignatureDenominator = 8 };
        TrackDefinition track = new() { Name = "Lead", Clips = [new MidiClipDefinition { LengthBeats = 6, Notes = [new NoteDefinition { StartBeat = 4.0, LengthBeats = 0.5, NoteNumber = 72 }] }] };
        source.Tracks.Add(track);
        MidiImportResult result = MidiFileImport.Import(StandardMidiFile.Parse(MidiFileExport.FromProject(source).ToBytes()));

        ProjectDocument target = new();
        result.ApplyTempoAndMeter(target);
        MidiClipDefinition clip = MidiImportResult.CreateClip(result.Tracks[0], 0.0, MeterMap.FromProject(target), "Lead");

        Assert.Equal(87.0, target.TempoBeatsPerMinute, 2);
        Assert.Equal((6, 8), (target.TimeSignatureNumerator, target.TimeSignatureDenominator));
        Assert.Equal(6.0, clip.LengthBeats, 6);
        Assert.Equal(4.0, Assert.Single(clip.Notes).StartBeat, 6);
        Assert.Equal(0, target.KeyRootPitchClass);
    }

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(7, false, 1)]
    [InlineData(5, false, -1)]
    [InlineData(9, true, 0)]
    [InlineData(4, true, 1)]
    [InlineData(2, true, -1)]
    [InlineData(6, false, 6)]
    public void KeySignature_MapsRootAndMode(int root, bool isMinor, int sharps)
        => Assert.Equal(sharps, MidiFileExport.KeySignatureSharps(root, isMinor));
}
