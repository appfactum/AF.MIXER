using System.Net;
using System.Security.Cryptography;
using System.Text;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Stems;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Stems;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor des AF Sampler, Schritt 5: Seite Sample mit Art Zonen, Song und Stems, Einstellungen › KI-Modelle.</summary>
public sealed class SamplerEditorTests
{
    [Fact]
    public void Editor_OpensForSamplerTracks_AndStartsWithTheDropAreas()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SamplerTrack(main);
        InstrumentEditorViewModel window = OpenWindow(main, track);
        SamplerEditorViewModel editor = window.SamplerEditor!;

        Assert.True(window.ShowsSamplerEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        Assert.Contains("Sampler|Zones", window.LayoutScope, StringComparison.Ordinal);
        Assert.True(editor.IsEmpty);
        Assert.True(editor.ShowsDropAreas);
        Assert.False(editor.ShowsProblem);
        Assert.Equal("Sampler_SummaryEmpty", editor.SoundSummary);
        Assert.Equal(4, editor.DropAreas.Count);
        Assert.Equal([SamplerDropKind.OnKey, SamplerDropKind.Spread, SamplerDropKind.Chromatic, SamplerDropKind.FromFileNames], editor.DropAreas.Select(area => area.Kind));
        Assert.True(editor.DropAreas[1].HasFillChoice);
        Assert.Equal(-1, editor.SelectedZoneIndex);
        Assert.Equal("Sampler_VelocityNormal", editor.VelocityText);
    }

    [Fact]
    public void DropAreas_SpreadOnKeyChromaticAndFileNames_AndUndo()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = OpenWindow(main, track).SamplerEditor!;
        string[] files = [folder.Tone("Klavier_C3.wav", 130.81), folder.Tone("Klavier_G3.wav", 196.0), folder.Tone("Klavier_C4.wav", 261.63)];

        editor.BeginDrag(files);
        Assert.True(editor.IsDragActive);
        Assert.Equal("Sampler_DragFiles", editor.DragFilesText);
        editor.DropFilesAsync(files, SamplerDropKind.Spread).GetAwaiter().GetResult();

        Assert.False(editor.IsDragActive);
        Assert.False(editor.IsEmpty);
        Assert.True(editor.HasOwnZones);
        Assert.Equal([48, 55, 60], editor.Sound.Zones.Select(zone => zone.RootKey).Order().ToArray());
        SamplerZoneSettings middle = editor.Sound.Zones.Single(zone => zone.RootKey == 55);
        Assert.Equal((52, 57), (middle.LowKey, middle.HighKey));
        Assert.Equal(0, editor.SelectedZoneIndex);
        Assert.Equal(3, SamplerSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Zones.Count);
        Assert.Equal(3, ((SamplerParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Zones.Count);
        Assert.Equal(36, editor.MapLowKey);
        Assert.Equal(83, editor.MapHighKey);

        // Auf eine Taste legt dazu, chromatisch ab einer Taste ebenso.
        editor.DropKey = 72;
        editor.DropFilesAsync([files[0]], SamplerDropKind.OnKey).GetAwaiter().GetResult();
        Assert.Equal(4, editor.Sound.Zones.Count);
        Assert.Contains(editor.Sound.Zones, zone => zone.LowKey == 72 && zone.HighKey == 72);
        editor.DropKey = 84;
        editor.DropFilesAsync(files, SamplerDropKind.Chromatic).GetAwaiter().GetResult();
        Assert.Equal(7, editor.Sound.Zones.Count);
        Assert.Equal([84, 85, 86], editor.Sound.Zones.Skip(4).Select(zone => zone.RootKey));

        // Aus Dateinamen ersetzt die Zonen.
        editor.DropFilesAsync(files, SamplerDropKind.FromFileNames).GetAwaiter().GetResult();
        Assert.Equal([48, 55, 60], editor.Sound.Zones.Select(zone => zone.RootKey).Order().ToArray());

        main.UndoCommand.Execute(null);
        Assert.Equal(7, editor.Sound.Zones.Count);
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.True(editor.IsEmpty);
    }

    [Fact]
    public void SelectedZone_ValuesTextsAndLoop()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = OpenWindow(main, track).SamplerEditor!;
        string file = folder.Tone("Pad.wav", 220.0, seconds: 2.0);
        editor.DropKey = 57;
        editor.DropFilesAsync([file], SamplerDropKind.OnKey).GetAwaiter().GetResult();

        Assert.True(editor.IsSelectedZoneEditable);
        Assert.Equal("Pad.wav", editor.ZoneFileText);
        Assert.True(editor.ZoneFileInfo.StartsWith("2.0 s · 44.1 kHz · Sampler_Mono", StringComparison.Ordinal), editor.ZoneFileInfo);
        Assert.Equal(800, editor.ZoneWaveform.Count);
        Assert.Equal("A3", editor.KeyRangeText);
        Assert.Equal("Sampler_LayerAll", editor.LayerText);

        editor.LowKeyText = "F♯3";
        editor.HighKeyText = "C4";
        editor.RootKeyText = "57";
        Assert.Equal((54, 60, 57), (editor.SelectedZone!.LowKey, editor.SelectedZone.HighKey, editor.SelectedZone.RootKey));
        Assert.Equal("Sampler_RangeValue", editor.KeyRangeText);
        editor.LowKeyText = "kein Ton";
        Assert.Equal(54, editor.SelectedZone.LowKey);

        editor.PitchModeChoices[1].IsSelected = true;
        Assert.Equal(SamplerPitchMode.KeepTempo, editor.SelectedZone.PitchMode);
        Assert.True(editor.PitchModeChoices[1].IsSelected);

        // Schleife beim Halten: die Punkte werden gleich gesucht.
        editor.LoopChoices[1].IsSelected = true;
        Assert.Equal(SampleLoopMode.Sustain, editor.SelectedZone.LoopMode);
        Assert.True(editor.ShowsLoop);
        Assert.True(editor.SelectedZone.LoopEnd > editor.SelectedZone.LoopStart);
        Assert.True(editor.ZoneLoopEnd > editor.ZoneLoopStart);

        editor.ZoneLoopStart = 0.25;
        float[] samples = SamplerZoneBuilder.LoadFile(file)!.Samples;
        long loopStart = editor.SelectedZone.LoopStart;
        Assert.True(samples[loopStart - 1] <= 0f && samples[loopStart] > 0f, "Schleifenanfang im steigenden Nulldurchgang");
        editor.ZoneStart = 0.1;
        Assert.InRange(editor.SelectedZone.Start, 8_819, 8_821);

        editor.ZoneVolume = -1.5;
        editor.ZonePan = -0.3;
        Assert.Equal("−1.5 dB · Sampler_PanLeft", editor.LevelPanText);
        editor.ZoneTune = 4.4;
        Assert.Equal(4.0, editor.SelectedZone.TuneCents);

        // Zweite Schicht derselben Tasten: Schichtnamen.
        editor.DuplicateZoneCommand.Execute(null);
        Assert.Equal(1, editor.SelectedZoneIndex);
        editor.LowKeyText = "F♯3";
        editor.HighKeyText = "C4";
        editor.LowVelocity = 90;
        editor.SelectedZoneIndex = 0;
        editor.HighVelocity = 89;
        Assert.Equal("Sampler_LayerSoft", editor.LayerText);
        editor.SelectedZoneIndex = 1;
        Assert.Equal("Sampler_LayerLoud", editor.LayerText);

        editor.DeleteZoneCommand.Execute(null);
        Assert.Single(editor.Sound.Zones);
    }

    [Fact]
    public void Map_SelectsResizesAndMovesZones()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = OpenWindow(main, track).SamplerEditor!;
        string[] files = [folder.Tone("A_C3.wav", 130.81), folder.Tone("B_C4.wav", 261.63)];
        editor.DropFilesAsync(files, SamplerDropKind.Spread).GetAwaiter().GetResult();
        int upper = editor.Zones.Single(zone => zone.RootKey == 60).Index;

        Assert.Equal(upper, editor.ZoneAt(70, 100));
        Assert.Equal(-1, editor.ZoneAt(70, 0));
        editor.MoveZoneEdge(upper, SamplerZoneEdge.LowVelocity, 64);
        Assert.Equal(-1, editor.ZoneAt(70, 30));
        editor.MoveZoneEdge(upper, SamplerZoneEdge.HighKey, 80);
        Assert.Equal(80, editor.Sound.Zones[upper].HighKey);
        editor.MoveZone(upper, 2);
        Assert.Equal((57, 82, 62), (editor.Sound.Zones[upper].LowKey, editor.Sound.Zones[upper].HighKey, editor.Sound.Zones[upper].RootKey));

        editor.SelectedZoneIndex = upper;
        Assert.True(editor.Zones[upper].IsSelected);
        Assert.False(editor.Zones[1 - upper].IsSelected);
        Assert.Equal("D4", editor.Zones[upper].Label);
        Assert.Equal(2, editor.Zones.Select(zone => zone.ColorKey).Distinct().Count());

        // Wechselfolge aus zwei Zonen mit gleichem Bereich.
        editor.DuplicateZoneCommand.Execute(null);
        editor.MoveZone(editor.SelectedZoneIndex, -26);
        Assert.True(editor.MakeSequenceCommand.CanExecute(null));
        editor.MakeSequenceCommand.Execute(null);
        Assert.Equal([2, 2], editor.Sound.Zones.Where(zone => zone.LowKey == 57).Select(zone => zone.SequenceLength));
        Assert.Equal("Sampler_SequenceValue", editor.SequenceText);
    }

    [Fact]
    public void Library_ShowsItsZonesReadOnly_AndOwnSamplesReplaceIt()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = OpenWindow(main, track).SamplerEditor!;
        folder.Tone("low.wav", 110.0);
        folder.Tone("high.wav", 440.0);
        string sfz = Path.Combine(folder.Path, "Set.sfz");
        File.WriteAllText(sfz, "<region> sample=low.wav lokey=0 hikey=59 pitch_keycenter=45\n<region> sample=high.wav lokey=60 hikey=127 pitch_keycenter=69\n");

        editor.DropFilesAsync([sfz], SamplerDropKind.Spread).GetAwaiter().GetResult();

        Assert.True(editor.IsLibrary);
        Assert.False(editor.HasOwnZones);
        Assert.Equal("Set.sfz", editor.LibraryName);
        Assert.True(editor.SoundSummary.StartsWith("SFZ · ", StringComparison.Ordinal), editor.SoundSummary);
        Assert.Equal(2, editor.Zones.Count);
        Assert.All(editor.Zones, zone => Assert.True(zone.IsReadOnly));
        Assert.False(editor.IsSelectedZoneEditable);
        Assert.Null(editor.SelectedZone);
        Assert.NotEmpty(editor.ZoneWaveform);
        editor.MoveZoneEdge(0, SamplerZoneEdge.HighKey, 10);
        Assert.True(editor.IsLibrary);

        editor.DropFilesAsync([Path.Combine(folder.Path, "low.wav")], SamplerDropKind.OnKey).GetAwaiter().GetResult();
        Assert.False(editor.IsLibrary);
        Assert.Empty(editor.Sound.LibraryPath);
        Assert.Single(editor.Sound.Zones);
    }

    [Fact]
    public void Song_LoadsWithChops_AndFollowsTheProjectKey()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = OpenWindow(main, track).SamplerEditor!;
        string song = folder.Tone("Song.wav", 220.0, seconds: 12.0, beats: 120.0);
        editor.IsChopsMode = true;

        editor.DropFilesAsync([song], SamplerDropKind.Spread).GetAwaiter().GetResult();

        Assert.True(editor.IsChopsMode);
        Assert.True(editor.HasSong);
        Assert.Equal("Song.wav", editor.SongFileText);
        Assert.Equal(16, editor.Sound.Chops.Count);
        Assert.Contains("Sampler_ChopMany", editor.SongInfoText, StringComparison.Ordinal);
        Assert.Equal("Sampler_StemsNotSeparated", editor.StemsStatusText);

        // a-Moll im Song, Projekt in D-Dur: über C-Dur zwei Halbtöne nach oben.
        editor.ChangeSound("test.key", sound =>
        {
            sound.Song.KeyRootPitchClass = 9;
            sound.Song.IsMinor = true;
        });
        main.ChangeKey(2, isMinor: false);
        Assert.Equal(2, editor.Sound.Song.ProjectKeyShiftSemitones);
        Assert.Equal(2, SamplerSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Song.ProjectKeyShiftSemitones);
        Assert.Equal("Sampler_ProjectKeyShift", editor.ProjectKeyText);
        main.ChangeKey(9, isMinor: true);
        Assert.Equal(0, editor.Sound.Song.ProjectKeyShiftSemitones);
        editor.FollowsProjectKey = false;
        main.ChangeKey(4, isMinor: true);
        Assert.Equal(0, editor.Sound.Song.ProjectKeyShiftSemitones);

        editor.SongStems[0].IsOn = false;
        Assert.False(SamplerStems.IsOn(editor.Sound.Song.StemMask, SamplerStem.Vocals));
        editor.SongStems[3].SoloCommand.Execute(null);
        Assert.Equal(SamplerStems.Bit(SamplerStem.Drums), editor.Sound.Song.StemMask);
    }

    [Fact]
    public void SeparateStems_RunsInTheBackground_AndTheSamplerPlaysThem()
    {
        using MainViewModel main = CreateMainViewModel();
        using TemporaryFolder folder = new();
        TrackViewModel track = SamplerTrack(main);
        SamplerEditorViewModel editor = OpenWindow(main, track).SamplerEditor!;
        string song = folder.Tone("Song.wav", 220.0, seconds: 10.0);
        editor.LoadSongAsync(song).GetAwaiter().GetResult();
        string model = Path.Combine(folder.Path, "own.onnx");
        File.WriteAllBytes(model, [1, 2, 3]);
        main.Stems.SelectModel(StemSettings.CustomModel, model);
        main.Stems.Settings.Location = StemStorageLocation.NextToSong;
        main.Stems.BackendFactory = (files, device) => new InProcessStemBackend(() => new LinearModel());
        List<StemJobState> states = [];
        // Die Meldung kommt aus dem Hintergrund und kann kurz nach dem Zustand selbst eintreffen: unter Sperre sammeln
        // und auf beides warten.
        main.Stems.JobChanged += (_, job) =>
        {
            lock (states)
            {
                states.Add(job.State);
            }
        };
        Assert.True(editor.CanSeparateStems);

        editor.SeparateStems();
        StemJobViewModel job = editor.StemJob!;
        for (int wait = 0; wait < 3_000 && (job.IsRunning || lastState() != StemJobState.Done); wait++)
        {
            Thread.Sleep(20);
        }

        StemJobState? lastState()
        {
            lock (states)
            {
                return states.Count > 0 ? states[^1] : null;
            }
        }

        Assert.True(job.State == StemJobState.Done, job.State + ": " + job.ErrorText);
        Assert.Equal(StemJobState.Done, states[^1]);
        Assert.Contains(StemJobState.Running, states);
        string expectedFolder = StemFiles.FolderFor(song, StemStorageLocation.NextToSong, null);
        Assert.Equal(expectedFolder, editor.Sound.Song.StemsFolder);
        Assert.True(editor.HasStems);
        Assert.False(editor.CanSeparateStems);
        Assert.True(editor.StemsStatusText.StartsWith("Stems_JobDone", StringComparison.Ordinal), editor.StemsStatusText);
        Assert.Equal(1.0, job.Fraction);

        // Nur Bass: der Chop spielt 0,2 × Song (Ersatzmodell).
        editor.SongStems[3].SoloCommand.Execute(null);
        editor.SongStems[2].SoloCommand.Execute(null);
        SamplerPrepared prepared = SamplerZoneBuilder.Build(editor.Sound);
        SampleData songData = SamplerZoneBuilder.LoadFile(song)!;
        SampleZone first = prepared.Zones[0];
        long start = editor.Sound.Chops[0].Start;
        int probe = (int)Math.Min(2_000, first.Sample.Samples.Length - 1);
        Assert.Equal(0.2 * songData.Samples[start + probe], first.Sample.Samples[probe], 3);

        // Schon getrennt: ein zweiter Song mit fertigen Stems wird ohne Rechnen übernommen.
        editor.ChangeSound("test.clear", sound => sound.Song.StemsFolder = string.Empty);
        editor.SeparateStems();
        Assert.Equal(expectedFolder, editor.Sound.Song.StemsFolder);
    }

    [Fact]
    public void StemService_ReportsMissingHostAndModel()
    {
        using TemporaryFolder folder = new();
        StemSettings settings = new() { ModelIdentifier = StemSettings.CustomModel, CustomModelPath = Path.Combine(folder.Path, "missing.onnx") };
        StemService service = new(new AudioRecoveryTests.KeyEchoLocalization(), new AudioRecoveryTests.ImmediateDialogService(), new StemModelStore(folder.Path), () => settings, () => { });

        Assert.False(service.IsModelReady);
        Assert.False(service.EnsureModel());
        StemJobViewModel noModel = service.Start(Path.Combine(folder.Path, "Song.wav"), Path.Combine(folder.Path, "Out"), 44_100);
        Assert.Equal(StemJobState.Failed, noModel.State);
        Assert.Equal("Stems_NoModel", noModel.ErrorText);

        File.WriteAllBytes(settings.CustomModelPath, [1]);
        service.IsHostAvailable = () => false;
        StemJobViewModel noHost = service.Start(Path.Combine(folder.Path, "Song.wav"), Path.Combine(folder.Path, "Out2"), 44_100);
        Assert.Equal("Stems_HostMissing", noHost.ErrorText);
        Assert.Equal("Stems_JobFailed", noHost.StatusText);
    }

    [Fact]
    public void ModelDialog_DownloadsTheChosenModel_AndReportsBrokenFiles()
    {
        using TemporaryFolder folder = new();
        StemSettings settings = new();
        int saves = 0;
        StemService service = new(new AudioRecoveryTests.KeyEchoLocalization(), new AudioRecoveryTests.ImmediateDialogService(), new StemModelStore(folder.Path), () => settings, () => saves++);
        byte[] content = Encoding.UTF8.GetBytes(new string('m', 50_000));
        string sha = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        service.HttpClientFactory = () => new HttpClient(new FakeHub(content, sha));
        using StemModelDialogViewModel dialog = new(service, new AudioRecoveryTests.KeyEchoLocalization());
        bool closed = false;
        dialog.CloseRequested += (_, _) => closed = true;

        Assert.Equal(3, dialog.Options.Count);
        Assert.True(dialog.Options[0].IsSelected);
        Assert.Equal("Stems_LoadAndSeparate", dialog.StartText);
        Assert.True(dialog.HasLicenseUrl);
        dialog.Options[1].IsSelected = true;
        Assert.True(dialog.Options[1].IsSelected);
        Assert.False(dialog.Options[0].IsSelected);
        dialog.Options[2].IsSelected = true;
        Assert.True(dialog.IsCustomSelected);
        Assert.False(dialog.StartCommand.CanExecute(null));
        Assert.Equal("Stems_CustomModelLicense", dialog.LicenseNote);
        dialog.Options[1].IsSelected = true;

        dialog.StartCommand.ExecuteAsync(null).GetAwaiter().GetResult();

        Assert.True(closed);
        Assert.True(dialog.Result);
        Assert.Equal("htdemucs_ft", settings.ModelIdentifier);
        Assert.True(service.IsModelReady);
        Assert.Equal(4, service.ModelFiles.Count);
        Assert.True(saves > 0);

        // Falsche Prüfsumme: Fehler im Dialog, kein Modell.
        service.Remove(StemModelCatalog.HtDemucsFineTuned);
        service.HttpClientFactory = () => new HttpClient(new FakeHub(content, new string('0', 64)));
        using StemModelDialogViewModel broken = new(service, new AudioRecoveryTests.KeyEchoLocalization());
        broken.StartCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        Assert.True(broken.HasError);
        Assert.False(broken.Result);
        Assert.False(service.IsModelReady);
        Assert.Equal("1.26 GB", StemModelDialogViewModel.FormatBytes(StemModelCatalog.HtDemucsFineTuned.ApproximateBytes, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void SettingsPage_ListsModels_AndStoresDeviceAndLocation()
    {
        using TemporaryFolder folder = new();
        StemSettings settings = new();
        AudioRecoveryTests.ImmediateDialogService dialogs = new() { ConfirmResult = true };
        ModelFileDialog files = new() { ModelFile = Path.Combine(folder.Path, "mine.onnx") };
        File.WriteAllBytes(files.ModelFile, new byte[3 * 1024 * 1024]);
        StemService service = new(new AudioRecoveryTests.KeyEchoLocalization(), dialogs, new StemModelStore(folder.Path), () => settings, () => { });
        byte[] content = Encoding.UTF8.GetBytes(new string('x', 10_000));
        service.HttpClientFactory = () => new HttpClient(new FakeHub(content, Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant()));
        StemSettingsViewModel page = new(service, new AudioRecoveryTests.KeyEchoLocalization(), dialogs, files);

        Assert.Equal(3, page.Rows.Count);
        Assert.Equal("HTDemucs v4", page.Rows[0].Name);
        Assert.Equal("Stems_StateNotLoaded", page.Rows[0].StateText);
        Assert.Equal("Stems_Load", page.Rows[0].ActionText);
        Assert.Equal("Stems_NoFileChosen", page.Rows[2].StateText);

        page.Rows[0].ActionCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        Assert.Equal("Stems_StateDefault · Stems_StateVerified", page.Rows[0].StateText);
        Assert.Equal("Stems_Remove", page.Rows[0].ActionText);
        page.Rows[0].ActionCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        Assert.Equal("Stems_StateNotLoaded", page.Rows[0].StateText);

        page.Rows[2].ActionCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        Assert.Equal(StemSettings.CustomModel, settings.ModelIdentifier);
        Assert.Equal("Stems_StateDefault · mine.onnx", page.Rows[2].StateText);
        Assert.Equal("3 MB", page.Rows[2].SizeText);
        Assert.True(service.IsModelReady);

        page.Devices[2].IsSelected = true;
        Assert.Equal(StemDevice.Cpu, settings.Device);
        Assert.True(page.Devices[2].IsSelected);
        page.Locations[2].IsSelected = true;
        Assert.Equal(StemStorageLocation.SharedCache, settings.Location);
        Assert.True(page.UsedSpaceText.StartsWith("Stems_UsedSpace", StringComparison.Ordinal), page.UsedSpaceText);

        AppSettings stored = AppSettings.FromJson(new AppSettings { Stems = settings }.ToJson());
        Assert.Equal(StemDevice.Cpu, stored.Stems.Device);
        Assert.Equal(StemStorageLocation.SharedCache, stored.Stems.Location);
        Assert.Equal(StemSettings.DefaultModel, AppSettings.FromJson("{}").Stems.ModelIdentifier);
    }

    [Theory]
    [InlineData("C3", 48)]
    [InlineData("c#3", 49)]
    [InlineData("F♯2", 42)]
    [InlineData("Gb2", 42)]
    [InlineData("H3", 59)]
    [InlineData("A-1", 9)]
    [InlineData("60", 60)]
    public void NoteNames_AreParsed(string text, int note)
    {
        Assert.Equal(note, SamplerEditorViewModel.ParseNote(text));
        Assert.Equal(SamplerEditorViewModel.NoteName(note), SamplerEditorViewModel.NoteName(SamplerEditorViewModel.ParseNote(SamplerEditorViewModel.NoteName(note))!.Value));
    }

    [Fact]
    public void NoteNames_RejectNonsense()
    {
        Assert.Null(SamplerEditorViewModel.ParseNote("X3"));
        Assert.Null(SamplerEditorViewModel.ParseNote("200"));
        Assert.Null(SamplerEditorViewModel.ParseNote(""));
        Assert.Null(SamplerEditorViewModel.ParseNote("C"));
    }

    private static TrackViewModel SamplerTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Sampler, string.Empty, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static MainViewModel CreateMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        string empty = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = empty;
        main.WavePresetLibrary.FolderPath = empty;
        main.PolyPresetLibrary.FolderPath = empty;
        main.PadsPresetLibrary.FolderPath = empty;
        main.SamplerPresetLibrary.FolderPath = empty;
        return main;
    }

    // Ersatzmodell: drums 0,1, bass 0,2, other 0,3, vocals 0,4 des Eingangs.
    private sealed class LinearModel : IStemModel
    {
        public void Separate(ReadOnlySpan<float> input, Span<float> output)
        {
            int length = StemModelInfo.SegmentLength;
            for (int stem = 0; stem < 4; stem++)
            {
                float share = 0.1f * (stem + 1);
                for (int index = 0; index < 2 * length; index++)
                {
                    output[(stem * 2 * length) + index] = input[index] * share;
                }
            }
        }
    }

    // Hugging Face im Kleinen: Dateiliste mit Prüfsummen für jedes Repository, danach die Datei.
    private sealed class FakeHub(byte[] content, string sha) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            HttpResponseMessage response = new(HttpStatusCode.OK);
            StemModelInfo? model = StemModelCatalog.All.FirstOrDefault(candidate => candidate.TreeUrl == url);
            if (model is not null)
            {
                string entries = string.Join(",", model.Files.Select(file => $"{{\"type\":\"file\",\"path\":\"{file.FileName}\",\"size\":{content.Length},\"lfs\":{{\"oid\":\"{sha}\",\"size\":{content.Length}}}}}"));
                response.Content = new StringContent("[" + entries + "]");
            }
            else
            {
                response.Content = new ByteArrayContent(content);
            }

            return Task.FromResult(response);
        }
    }

    private sealed class ModelFileDialog : IFileDialogService
    {
        public string ModelFile { get; set; } = string.Empty;

        public string? ShowOpenProjectDialog() => null;

        public string? ShowSaveProjectDialog(string suggestedFileName, string? initialDirectory = null) => null;

        public string? ShowFolderDialog(string title, string? initialDirectory) => null;

        public string? ShowOpenSoundFileDialog(SoundFileKind soundFileKind) => null;

        public string? ShowOpenMidiFileDialog() => null;

        public string? ShowSaveMidiFileDialog(string suggestedFileName, string? initialDirectory = null) => null;

        public string? ShowOpenProgramDialog(string title) => null;

        public string? ShowOpenModelFileDialog(string title) => ModelFile;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-sampler-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        // Sinus mit leichten Obertönen (mono, 44,1 kHz); mit beats zusätzlich Klicks auf jedem Schlag.
        public string Tone(string name, double frequency, double seconds = 1.0, double beats = 0.0)
        {
            const int Rate = 44_100;
            int length = (int)(seconds * Rate);
            float[] samples = new float[length];
            for (int index = 0; index < length; index++)
            {
                double time = index / (double)Rate;
                double value = (0.5 * Math.Sin(2.0 * Math.PI * frequency * time)) + (0.1 * Math.Sin(4.0 * Math.PI * frequency * time));
                if (beats > 0.0)
                {
                    double beatTime = time % (60.0 / beats);
                    value += 0.6 * Math.Exp(-beatTime * 40.0) * Math.Sin(2.0 * Math.PI * 60.0 * beatTime);
                }

                samples[index] = (float)(value * 0.8);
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
            SampleLibraryCache.Clear();
            try
            {
                TestFiles.DeleteDirectory(Path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
