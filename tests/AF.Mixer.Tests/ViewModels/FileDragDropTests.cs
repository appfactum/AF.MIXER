using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio- und MIDI-Dateien (Datei-Reiter, Explorer) als Clip auf eine Spur ziehen.</summary>
public sealed class FileDragDropTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-filedrop-" + Guid.NewGuid().ToString("N"));

    public FileDragDropTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static (MainViewModel Main, TrackViewModel Audio, TrackViewModel Instrument) Create()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        return (main, main.Tracks.First(track => track.IsAudioTrack), main.Tracks.First(track => !track.IsAudioTrack));
    }

    private string WriteMidi(MainViewModel main, string name, int trackCount)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        for (int index = 0; index < trackCount; index++)
        {
            MidiClipDefinition clip = new() { LengthBeats = 4.0 };
            clip.Notes.Add(new NoteDefinition { StartBeat = 1.0, LengthBeats = 1.0, NoteNumber = 60 + index, Velocity = 0.8 });
            clip.Notes.Add(new NoteDefinition { StartBeat = 2.5, LengthBeats = 0.5, NoteNumber = 64 + index, Velocity = 0.6 });
            project.Tracks.Add(new TrackDefinition { Name = "T" + index, InstrumentKind = InstrumentKind.Piano, Clips = [clip] });
        }

        string path = Path.Combine(_folder, name);
        MidiFileExport.FromProject(project).Save(path);
        Assert.NotNull(main);
        return path;
    }

    [Fact]
    public void FileKinds_AreRecognised_AndTheFileTabListsThem()
    {
        Assert.True(LoopLibrary.IsAudioFile("a.MP3"));
        Assert.True(LoopLibrary.IsAudioFile("a.wav"));
        Assert.False(LoopLibrary.IsAudioFile("a.mid"));
        Assert.True(LoopLibrary.IsMidiLoopFile("a.MID"));
        Assert.True(BrowserViewModel.IsListedFile("x.flac"));
        Assert.True(BrowserViewModel.IsListedFile("x.mid"));
        Assert.True(BrowserViewModel.IsListedFile("x.sf2"));
        Assert.False(BrowserViewModel.IsListedFile("x.txt"));

        (MainViewModel main, _, _) = Create();
        using MainViewModel owner = main;
        File.WriteAllBytes(Path.Combine(_folder, "take.mp3"), [1, 2, 3]);
        WriteMidi(main, "riff.mid", 1);
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "x");
        string[] listed = [.. main.Browser.ReadFolder(_folder).Select(entry => Path.GetFileName(entry.FullPath))];
        Assert.Equal(["riff.mid", "take.mp3"], listed);
    }

    [Fact]
    public void ItemForFile_GivesAudioAndSingleTrackMidi_ButNotWholeSongs()
    {
        (MainViewModel main, _, _) = Create();
        using MainViewModel owner = main;
        LoopBrowserViewModel loops = main.Browser.Loops;

        LoopItemViewModel? audio = loops.ItemForFile(Path.Combine(_folder, "beat_100bpm.wav"));
        Assert.NotNull(audio);
        Assert.False(audio!.HasMidi);
        Assert.Same(audio, loops.ItemForFile(Path.Combine(_folder, "beat_100bpm.wav")));

        LoopItemViewModel? midi = loops.ItemForFile(WriteMidi(main, "riff.mid", 1));
        Assert.NotNull(midi);
        Assert.True(midi!.HasMidi);
        Assert.True(midi.IsUserMidi);
        Assert.Equal("riff", midi.Name);

        Assert.Null(loops.ItemForFile(WriteMidi(main, "song.mid", 3)));
        Assert.Null(loops.ItemForFile(Path.Combine(_folder, "x.sf2")));
        Assert.Null(loops.ItemForFile(null));
    }

    [Fact]
    public async Task ASingleTrackMidiFile_LandsAsAClipWhereItIsDropped_WithItsNotesUnchanged()
    {
        (MainViewModel main, _, TrackViewModel instrument) = Create();
        using MainViewModel owner = main;
        LoopItemViewModel midi = main.Browser.Loops.ItemForFile(WriteMidi(main, "riff.mid", 1))!;
        int before = instrument.Clips.Count;

        main.Browser.Loops.BeginDrag(midi);
        Assert.Equal(2, main.Arrangement.LoopDrag!.Notes.Count);
        Assert.True(main.Arrangement.UpdateLoopDrag(instrument, 16.0));
        double start = main.Arrangement.LoopDrag!.StartBeat;
        main.Browser.Loops.EndDrag();

        ClipViewModel? clip = await main.Browser.Loops.DropAsync(midi, instrument, start);
        Assert.NotNull(clip);
        Assert.Equal(before + 1, instrument.Clips.Count);
        Assert.Equal(16.0, clip!.StartBeat);
        Assert.Equal(4.0, clip.LengthBeats);
        Assert.Equal([60, 64], clip.Definition.Notes.Select(note => note.NoteNumber).ToArray());
    }

    [Fact]
    public async Task FileTab_PlusOnAMidiFile_PutsItOnTheInstrumentTrack_AndAudioFilesNeedAnAudioTrack()
    {
        (MainViewModel main, _, TrackViewModel instrument) = Create();
        using MainViewModel owner = main;
        string midiPath = WriteMidi(main, "riff.mid", 1);
        File.WriteAllBytes(Path.Combine(_folder, "take.mp3"), [1, 2, 3]);
        IReadOnlyList<FileEntryViewModel> entries = main.Browser.ReadFolder(_folder);
        int before = instrument.Clips.Count;

        await main.Browser.ApplyFileToTrackAsync(entries.First(entry => entry.FullPath == midiPath), instrument);
        Assert.Equal(before + 1, instrument.Clips.Count);
        Assert.False(instrument.Clips[^1].IsAudio);

        // MP3 auf einer Instrument-Spur: nichts geladen, die Statuszeile sagt warum.
        main.ShowStatus(string.Empty);
        await main.Browser.ApplyFileToTrackAsync(entries.First(entry => entry.FullPath.EndsWith(".mp3", StringComparison.Ordinal)), instrument);
        Assert.Equal(before + 1, instrument.Clips.Count);
        Assert.False(string.IsNullOrWhiteSpace(main.StatusText));
    }

    [Fact]
    public void AWavFile_LeavesInstrumentTracksNeutral_BecauseTheyLoadItAsASound()
    {
        (MainViewModel main, TrackViewModel audio, TrackViewModel instrument) = Create();
        using MainViewModel owner = main;
        LoopItemViewModel wav = main.Browser.Loops.ItemForFile(Path.Combine(_folder, "kick.wav"))!;

        main.Browser.Loops.BeginDrag(wav, isSoundFile: true);
        Assert.Equal(ClipDropKind.None, main.Arrangement.LoopDropKindFor(instrument));
        Assert.Equal(ClipDropKind.Possible, main.Arrangement.LoopDropKindFor(audio));
        Assert.False(main.Arrangement.UpdateLoopDrag(instrument, 4.0));
        Assert.True(main.Arrangement.UpdateLoopDrag(audio, 4.0));
        main.Browser.Loops.EndDrag();

        // MP3: Instrument-Spuren sind gesperrt.
        main.Browser.Loops.BeginDrag(main.Browser.Loops.ItemForFile(Path.Combine(_folder, "take.mp3"))!);
        Assert.Equal(ClipDropKind.Forbidden, main.Arrangement.LoopDropKindFor(instrument));
        main.Browser.Loops.EndDrag();
    }
}
