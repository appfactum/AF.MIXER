using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Clips aus dem Arrangement in den Browser ziehen: als Loop speichern (Loops-Reiter), als Datei exportieren (Datei-Reiter).</summary>
public sealed class ClipToBrowserTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-clipdrop-" + Guid.NewGuid().ToString("N"));

    public ClipToBrowserTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private (MainViewModel Main, ClipViewModel Clip) Create()
    {
        MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), new ImmediateDialogService { PromptResult = "nicht gefragt" }, new FakeMidiInputService());
        main.AppSettings.ProjectsFolder = _folder;
        main.Project.TempoBeatsPerMinute = 120.0;
        main.AddTrack(InstrumentKind.MonoSynth);
        ClipViewModel clip = main.Tracks[^1].AddClip(new MidiClipDefinition
        {
            Name = "Riff",
            StartBeat = 8.0,
            LengthBeats = 4.0,
            Notes = [new NoteDefinition { NoteNumber = 57, StartBeat = 0.0, LengthBeats = 1.0 }, new NoteDefinition { NoteNumber = 64, StartBeat = 2.0, LengthBeats = 1.0 }],
        }, "Edit_AddClip");
        return (main, clip);
    }

    [Fact]
    public async Task OnTheLoopsTab_TheClipIsSavedAsALoop_WithoutAsking_AndAMidiClipAlsoAsMidiLoop()
    {
        (MainViewModel main, ClipViewModel clip) = Create();
        using MainViewModel owner = main;
        BrowserViewModel browser = main.Browser;
        browser.ActiveTab = BrowserTab.Loops;

        Assert.False(browser.HasDropHint);
        Assert.True(browser.UpdateClipDropHover(clip, null));
        Assert.True(browser.HasDropHint);

        string? path = await browser.DropClipAsync(clip, null);
        Assert.False(browser.HasDropHint);
        Assert.NotNull(path);
        Assert.Equal("Riff - 120 BPM - Am", Path.GetFileNameWithoutExtension(path));
        Assert.True(File.Exists(path));

        // Die Noten liegen daneben und sind als MIDI-Loop lesbar.
        string midiPath = Path.Combine(Path.GetDirectoryName(path)!, "Riff.mid");
        Assert.True(File.Exists(midiPath));
        GeneratedLoopDefinition midi = Assert.Single(LoopLibrary.ScanMidiFolder(Path.GetDirectoryName(path)!));
        Assert.Equal([57, 64], midi.CreateNotes(0, false).Select(note => note.NoteNumber).ToArray());
        Assert.Equal(1, midi.Bars);

        // Der Clip bleibt im Arrangement, wo er war.
        Assert.Equal(8.0, clip.StartBeat);
        Assert.Contains(clip, clip.Track.Clips);
    }

    [Fact]
    public async Task OnTheFilesTab_TheClipIsExportedIntoTheFolderUnderTheMouse_OrTheOpenOne()
    {
        (MainViewModel main, ClipViewModel clip) = Create();
        using MainViewModel owner = main;
        BrowserViewModel browser = main.Browser;
        browser.ActiveTab = BrowserTab.Files;
        string target = Path.Combine(_folder, "Export");
        Directory.CreateDirectory(target);

        // Kein Ordner geöffnet und keiner unter der Maus: nichts zu tun.
        browser.CurrentFolder = string.Empty;
        Assert.False(browser.UpdateClipDropHover(clip, null));
        Assert.False(browser.HasDropHint);
        Assert.Null(await browser.DropClipAsync(clip, null));

        FileEntryViewModel folderEntry = new(target, isFolder: true, "Ordner");
        Assert.True(browser.UpdateClipDropHover(clip, folderEntry));
        string? path = await browser.DropClipAsync(clip, folderEntry);
        Assert.Equal(Path.Combine(target, "Riff.mid"), path);
        Assert.True(File.Exists(path));

        // Zweites Mal: der Name wird hochgezählt, nichts überschrieben.
        Assert.Equal(Path.Combine(target, "Riff (2).mid"), await browser.DropClipAsync(clip, folderEntry));
    }

    [Fact]
    public void OnTheSoundsOrPluginsTab_AClipCannotBeDropped()
    {
        (MainViewModel main, ClipViewModel clip) = Create();
        using MainViewModel owner = main;
        main.Browser.ActiveTab = BrowserTab.Plugins;
        Assert.False(main.Browser.UpdateClipDropHover(clip, null));
        Assert.False(main.Browser.HasDropHint);
    }
}
