using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Loops aus dem Browser auf eine Audiospur ziehen: Phantom-Clip beim Ziehen, Ablegen an der gezeigten Stelle.</summary>
public sealed class LoopDragDropTests
{
    private static (MainViewModel Main, TrackViewModel Audio, TrackViewModel Instrument, LoopItemViewModel Loop) Create()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel audio = main.Tracks.First(track => track.IsAudioTrack);
        TrackViewModel instrument = main.Tracks.First(track => !track.IsAudioTrack);
        LoopItemViewModel loop = main.Browser.Loops.AllLoops.First(item => item.Generated is not null);
        return (main, audio, instrument, loop);
    }

    [Fact]
    public void Dragging_ShowsThePhantomOnTheAudioTrackUnderTheMouse_SnappedToTheGrid()
    {
        (MainViewModel main, TrackViewModel audio, TrackViewModel instrument, LoopItemViewModel loop) = Create();
        using MainViewModel owner = main;
        ArrangementViewModel arrangement = main.Arrangement;
        int changes = 0;
        arrangement.ClipDragChanged += (_, _) => changes++;

        Assert.Null(arrangement.LoopDrag);
        Assert.Equal(ClipDropKind.None, arrangement.LoopDropKindFor(audio));

        main.Browser.Loops.BeginDrag(loop);
        Assert.NotNull(arrangement.LoopDrag);
        Assert.Equal(loop.Name, arrangement.LoopDrag!.Name);
        Assert.Equal(loop.Generated!.LengthBeats, arrangement.LoopDrag.LengthBeats);
        Assert.Null(arrangement.LoopDrag.Target);

        // Noch über keiner Spur: Ein mitgelieferter Loop hat Noten – Audio- und Instrument-Spuren laden ein.
        Assert.Equal(ClipDropKind.Possible, arrangement.LoopDropKindFor(audio));
        Assert.Equal(ClipDropKind.Possible, arrangement.LoopDropKindFor(instrument));
        Assert.True(arrangement.LoopDrag.HasMidi);

        // Über der Audiospur: Phantom am Raster.
        double snap = arrangement.ClipSnapBeats;
        Assert.True(snap > 0.0);
        Assert.True(arrangement.UpdateLoopDrag(audio, (snap * 3.0) + (snap * 0.2)));
        Assert.Equal(ClipDropKind.Target, arrangement.LoopDropKindFor(audio));
        Assert.Equal(snap * 3.0, arrangement.LoopDrag!.StartBeat, 6);

        // Mit Alt frei.
        Assert.True(arrangement.UpdateLoopDrag(audio, (snap * 3.0) + (snap * 0.2), isSnapEnabled: false));
        Assert.Equal(snap * 3.2, arrangement.LoopDrag!.StartBeat, 6);

        // Über einer Instrument-Spur: dort landet er als MIDI.
        Assert.True(arrangement.UpdateLoopDrag(instrument, 4.0));
        Assert.Equal(ClipDropKind.Target, arrangement.LoopDropKindFor(instrument));
        Assert.Equal(ClipDropKind.Possible, arrangement.LoopDropKindFor(audio));

        // Links vom Anfang: nie vor Schlag 0.
        arrangement.UpdateLoopDrag(audio, -3.0);
        Assert.Equal(0.0, arrangement.LoopDrag!.StartBeat);

        int before = changes;
        arrangement.UpdateLoopDrag(audio, -3.0);
        Assert.Equal(before, changes); // nichts geändert: kein Neuzeichnen

        main.Browser.Loops.EndDrag();
        Assert.Null(arrangement.LoopDrag);
        Assert.Equal(ClipDropKind.None, arrangement.LoopDropKindFor(audio));
        Assert.False(arrangement.UpdateLoopDrag(audio, 4.0));
        Assert.Empty(audio.Clips);
    }

    [Fact]
    public async Task Dropping_PutsTheLoopExactlyWhereThePhantomWas_AndCanBeUndone()
    {
        (MainViewModel main, TrackViewModel audio, TrackViewModel instrument, LoopItemViewModel loop) = Create();
        using MainViewModel owner = main;
        main.SelectTrack(instrument);

        ClipViewModel? clip = await main.Browser.Loops.DropAsync(loop, audio, 8.0);
        Assert.NotNull(clip);
        Assert.Same(clip, Assert.Single(audio.Clips));
        Assert.Equal(8.0, clip!.StartBeat);
        Assert.Equal(loop.Generated!.LengthBeats, clip.LengthBeats);
        Assert.True(clip.IsAudio);
        Assert.Equal(loop.Name, clip.Name);
        Assert.Same(audio, main.SelectedTrack);
        Assert.Same(clip, main.Arrangement.SelectedClip);

        // Ein zweiter Loop darf überlappen (die Clips werden überblendet) – er landet trotzdem dort, wo er abgelegt wurde.
        ClipViewModel? second = await main.Browser.Loops.DropAsync(loop, audio, 10.0);
        Assert.NotNull(second);
        Assert.Equal(10.0, second!.StartBeat);
        Assert.Equal(2, audio.Clips.Count);

        main.UndoCommand.Execute(null);
        Assert.Single(main.Tracks.First(track => track.IsAudioTrack).Clips);
    }

    [Fact]
    public async Task Dropping_OnAnInstrumentTrack_InsertsTheNotesAsAMidiClip_InTheKeyOfTheProject()
    {
        (MainViewModel main, _, TrackViewModel instrument, _) = Create();
        using MainViewModel owner = main;
        LoopItemViewModel loop = main.Browser.Loops.AllLoops.First(item => item.Generated is { IsKeyless: false });
        int clips = instrument.Clips.Count;

        ClipViewModel? clip = await main.Browser.Loops.DropAsync(loop, instrument, 12.0);
        Assert.NotNull(clip);
        Assert.Equal(clips + 1, instrument.Clips.Count);
        Assert.False(clip!.IsAudio);
        Assert.Equal(12.0, clip.StartBeat);
        Assert.Equal(loop.Generated!.LengthBeats, clip.LengthBeats);
        Assert.Equal(loop.Name, clip.Name);
        Assert.Same(instrument, main.SelectedTrack);

        // Dieselben Noten wie das Muster in der Tonart des Projekts.
        List<AF.Mixer.Model.NoteDefinition> expected = loop.Generated.CreateNotes(main.Project.KeyRootPitchClass, main.Project.KeyIsMinor);
        Assert.Equal(expected.Select(note => (note.StartBeat, note.NoteNumber)).ToArray(), clip.Definition.Notes.Select(note => (note.StartBeat, note.NoteNumber)).ToArray());
        Assert.NotEmpty(clip.Definition.Notes);
    }

    [Fact]
    public async Task AnAudioFileLoop_HasNoNotes_AndIsRefusedOnInstrumentTracks()
    {
        (MainViewModel main, TrackViewModel audio, TrackViewModel instrument, _) = Create();
        using MainViewModel owner = main;
        LoopItemViewModel file = main.Browser.Loops.CreateFileItem(Path.Combine(Path.GetTempPath(), "afmixer-missing-loop_120bpm.wav"));
        Assert.False(file.HasMidi);
        int clips = instrument.Clips.Count;

        main.Arrangement.BeginLoopDrag(file.Name, 4.0);
        Assert.Equal(ClipDropKind.Forbidden, main.Arrangement.LoopDropKindFor(instrument));
        Assert.Equal(ClipDropKind.Possible, main.Arrangement.LoopDropKindFor(audio));
        Assert.False(main.Arrangement.UpdateLoopDrag(instrument, 4.0));
        main.Arrangement.EndLoopDrag();

        Assert.Null(await main.Browser.Loops.DropAsync(file, instrument, 4.0));
        Assert.Equal(clips, instrument.Clips.Count);
        Assert.False(string.IsNullOrWhiteSpace(main.StatusText));
    }

    [Fact]
    public void InsertForm_DecidesWhatDoubleClickInserts_AndMidiListsOnlyLoopsWithNotes()
    {
        (MainViewModel main, TrackViewModel audio, TrackViewModel instrument, LoopItemViewModel loop) = Create();
        using MainViewModel owner = main;
        LoopBrowserViewModel loops = main.Browser.Loops;
        Assert.Equal(LoopInsertForm.Auto, loops.InsertForm);

        // Spur entscheidet: Instrument-Spur gewählt → MIDI-Clip dort.
        main.SelectTrack(instrument);
        int before = instrument.Clips.Count;
        loops.AddToSelectedTrackCommand.Execute(loop);
        Assert.Equal(before + 1, instrument.Clips.Count);
        Assert.False(instrument.Clips[^1].IsAudio);

        // MIDI + „Neue Spur“: eine neue Instrument-Spur mit dem Instrument des Loops.
        loops.InsertForm = LoopInsertForm.Midi;
        Assert.All(loops.FilteredLoops, item => Assert.True(item.HasMidi));
        int tracks = main.Tracks.Count;
        loops.AddAsNewTrackCommand.Execute(loop);
        Assert.Equal(tracks + 1, main.Tracks.Count);
        TrackViewModel created = main.Tracks[^1];
        Assert.False(created.IsAudioTrack);
        Assert.Equal(loop.Generated!.InstrumentKind, created.InstrumentKind);
        Assert.False(Assert.Single(created.Clips).IsAudio);

        // MIDI, Audiospur gewählt: nicht auf die Audiospur, sondern wieder eine neue Instrument-Spur.
        main.SelectTrack(audio);
        loops.AddToSelectedTrackCommand.Execute(loop);
        Assert.Empty(audio.Clips);
        Assert.Equal(tracks + 2, main.Tracks.Count);
    }

    [Fact]
    public void AMidiFileInALoopFolder_BecomesAMidiLoop()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-midiloops-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            (MainViewModel main, _, TrackViewModel instrument, _) = Create();
            using MainViewModel owner = main;
            AF.Mixer.Model.MidiClipDefinition source = new() { Name = "Riff", LengthBeats = 8.0 };
            source.Notes.Add(new AF.Mixer.Model.NoteDefinition { StartBeat = 0.0, LengthBeats = 1.0, NoteNumber = 60, Velocity = 0.8 });
            source.Notes.Add(new AF.Mixer.Model.NoteDefinition { StartBeat = 5.0, LengthBeats = 1.0, NoteNumber = 67, Velocity = 0.7 });
            string path = Path.Combine(folder, "Riff.mid");
            AF.Mixer.Model.Interchange.MidiFileExport.FromClip(main.Project, instrument.Runtime.Definition, source).Save(path);

            GeneratedLoopDefinition loop = Assert.Single(LoopLibrary.ScanMidiFolder(folder));
            Assert.Equal(path, loop.SourceFilePath);
            Assert.Equal(LoopCategory.User, loop.Category);
            Assert.Equal(2, loop.Bars);
            Assert.True(loop.IsKeyless);
            Assert.Equal([60, 67], loop.CreateNotes(5, true).Select(note => note.NoteNumber).ToArray());

            // Unlesbares wird übersprungen.
            File.WriteAllText(Path.Combine(folder, "kaputt.mid"), "kein MIDI");
            Assert.Single(LoopLibrary.ScanMidiFolder(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void KnownLength_IsThereForBuiltInLoops()
    {
        (MainViewModel main, _, _, LoopItemViewModel loop) = Create();
        using MainViewModel owner = main;
        Assert.Equal(loop.Generated!.LengthBeats, main.Browser.Loops.KnownLengthBeats(loop));
    }
}
