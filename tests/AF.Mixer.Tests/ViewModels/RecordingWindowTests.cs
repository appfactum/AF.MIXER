using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Fenster „Aufnahme“ einer Audiospur: Quellenarten, Liste, Wahl, Einstellungen, Pegel, Probe.</summary>
public sealed class RecordingWindowTests
{
    [Fact]
    public void Window_OpensOncePerTrack_OnTheInputsPage()
    {
        using MainViewModel main = CreateMain(out _, out _);
        TrackViewModel track = AddAudioTrack(main);
        int activations = 0;
        main.RecordingWindowActivationRequested += (_, _) => activations++;

        main.OpenRecordingWindow(track);
        main.OpenRecordingWindow(track);

        RecordingWindowViewModel window = Assert.Single(main.RecordingWindows);
        Assert.Equal(1, activations);
        Assert.Equal(RecordingPage.Inputs, window.SelectedPage);
        Assert.Equal("Rec_WindowTitle", window.Title);
        Assert.Equal(5, window.Pages.Count);
        Assert.Equal(0, window.Pages[(int)RecordingPage.Playground].Count);
        // Interface mit zwei Kanälen: 2 × Mono und 1 × Stereo; das Gerät „Line“ steht unter „Weitere Eingänge“.
        Assert.Equal(3, window.Pages[0].Count);
        Assert.Equal(2, window.Pages[1].Count);
        Assert.Equal(["Rec_Group_Interface", "Rec_Group_MoreInputs"], window.Rows.OfType<RecordingListHeader>().Select(header => header.Text));
        Assert.Equal(4, window.Rows.OfType<RecordingSourceItem>().Count());
        RecordingSourceItem selected = Assert.Single(window.Rows.OfType<RecordingSourceItem>(), item => item.IsSelected);
        Assert.Equal(0, selected.Channel);
        Assert.False(selected.IsStereo);
        Assert.True(window.HasSelection);

        main.CloseRecordingWindow(window);
        Assert.Empty(main.RecordingWindows);
    }

    [Fact]
    public void PlaygroundPage_OffersTheSumAndEachBody_WithoutMonitoring()
    {
        using MainViewModel main = CreateMain(out _, out _);
        main.ShowPlaygroundCommand.Execute(null);
        int bodies = main.Playground.Bodies.Count;
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = Assert.Single(main.RecordingWindows);
        Assert.Equal(bodies + 1, window.Pages[(int)RecordingPage.Playground].Count);

        window.SelectedPage = RecordingPage.Playground;
        RecordingSourceItem[] items = [.. window.Rows.OfType<RecordingSourceItem>()];
        Assert.Equal(bodies + 1, items.Length);
        Assert.All(items, item => Assert.Equal(RecordingSourceKind.Playground, item.Source.Kind));
        Assert.Equal(string.Empty, items[0].Source.Identifier);

        // Einzelner Klangkörper: Quelle der Spur, kein Mithören (der Spielplatz klingt schon direkt).
        items[1].ChooseCommand!.Execute(null);
        TrackViewModel chosen = main.Tracks.Single(candidate => candidate.Runtime.Definition.Identifier == window.TrackIdentifier);
        Assert.Equal(RecordingSourceKind.Playground, chosen.RecordingSource.Kind);
        Assert.Equal(main.Playground.Bodies[0].Identifier.ToString("D"), chosen.RecordingSource.Identifier);
        Assert.False(chosen.Runtime.Definition.IsInputMonitoringEnabled);
        Assert.Equal(RecordingPage.Playground, window.SelectedPage);
        Assert.Single(window.Rows.OfType<RecordingSourceItem>(), item => item.IsSelected);
        main.CloseRecordingWindow(window);
    }

    [Fact]
    public void ChoosingAnInterfacePair_SetsTheTrack_AndIsUndoable()
    {
        using MainViewModel main = CreateMain(out _, out _);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        RecordingSourceItem pair = window.Rows.OfType<RecordingSourceItem>().Single(item => item.Source.Kind == RecordingSourceKind.Interface && item.IsStereo);
        pair.ChooseCommand!.Execute(null);

        Assert.True(track.Runtime.Definition.IsAudioInputStereo);
        Assert.True(pair.IsSelected);
        Assert.Equal(["Rec_Channel_Stereo", "Rec_Channel_Sum"], window.ChannelChoices.Select(choice => choice.Name));
        Assert.True(window.ChannelChoices[0].IsSelected);
        Assert.True(window.HasLastSource);

        window.ChannelChoices[1].SelectCommand.Execute(null);
        Assert.True(track.RecordingSource.SumsToMono);
        Assert.True(window.ChannelChoices[1].IsSelected);

        main.UndoCommand.Execute(null);
        Assert.False(track.RecordingSource.SumsToMono);
        main.UndoCommand.Execute(null);
        Assert.False(track.Runtime.Definition.IsAudioInputStereo);
        Assert.Equal(0, track.Runtime.Definition.AudioInputChannel);
    }

    [Fact]
    public void ChoosingAMicrophone_OpensItsStream_AndTheLastSourceComesBack()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        window.SelectedPage = RecordingPage.Microphones;
        Assert.Equal("Rec_List_AvailableUnplugged", window.ListNote);
        RecordingSourceItem webcam = window.Rows.OfType<RecordingSourceItem>().Single(item => item.Icon == RecordingIcon.Webcam);
        RecordingSourceItem unplugged = window.Rows.OfType<RecordingSourceItem>().Single(item => !item.IsAvailable);
        Assert.Equal("Rec_Chip_Unplugged", unplugged.ChipText);
        // Die Geräte der Seite laufen für die kleinen Pegel mit.
        Assert.Contains(service.OpenedKeys, key => key.Contains("webcam", StringComparison.Ordinal));

        webcam.ChooseCommand!.Execute(null);

        Assert.Equal(RecordingSourceKind.Device, track.RecordingSource.Kind);
        Assert.Equal("webcam", track.RecordingSource.Identifier);
        Assert.Equal("Rec_Device_Webcam", track.RecordingSource.DisplayName);
        Assert.True(webcam.IsSelected);
        Assert.Equal(["Rec_Channel_Mono", "Rec_Channel_Stereo"], window.ChannelChoices.Select(choice => choice.Name));
        Assert.False(window.ChannelChoices[1].IsEnabled);
        Assert.Equal("Rec_Channel_DeviceMono", window.ChannelNote);
        Assert.Equal("Rec_Coach_Webcam", window.CoachText);
        Assert.Equal("Rec_Status_Ready", window.StatusText);
        Assert.Equal("Rec_InterfaceName", window.LastSourceText);
        Assert.Equal("Rec_Device_Webcam", track.AudioInputText);

        // Unplugged Gerät: nichts passiert.
        unplugged.ChooseCommand!.Execute(null);
        Assert.Equal("webcam", track.RecordingSource.Identifier);

        window.RestoreLastSourceCommand.Execute(null);
        Assert.Equal(RecordingSourceKind.Interface, track.RecordingSource.Kind);
        Assert.Equal(RecordingPage.Inputs, window.SelectedPage);

        main.CloseRecordingWindow(window);
        Assert.Empty(service.OpenFeeds);
    }

    [Fact]
    public void GainDrag_IsOneUndoStep_AndShowsDecibels()
    {
        using MainViewModel main = CreateMain(out _, out _);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        window.GainDecibels = 1;
        window.GainDecibels = 3.5;
        window.GainDecibels = 6;
        Assert.Equal(6, track.RecordingSource.GainDecibels);
        Assert.Equal("+6.0 dB", window.GainText);
        window.GainDecibels = 99;
        Assert.Equal(24, track.RecordingSource.GainDecibels);

        main.UndoCommand.Execute(null);
        Assert.Equal(0, track.RecordingSource.GainDecibels);
        Assert.Equal("+0.0 dB", window.GainText);
    }

    [Fact]
    public void Monitoring_HasThreeChoices_AndProgramsStartWithoutIt()
    {
        using MainViewModel main = CreateMain(out _, out _);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        window.MonitorChoices[2].SelectCommand.Execute(null);
        Assert.True(track.RecordingSource.MonitorsAlways);
        Assert.True(window.MonitorChoices[2].IsSelected);
        window.MonitorChoices[0].SelectCommand.Execute(null);
        Assert.False(track.RecordingSource.MonitorsAlways);
        Assert.False(track.IsInputMonitoringEnabled);
        window.MonitorChoices[1].SelectCommand.Execute(null);
        Assert.True(track.IsInputMonitoringEnabled);

        window.SelectedPage = RecordingPage.Applications;
        Assert.Equal(["Rec_App_ExceptSelf", "Rec_App_System"], window.Rows.OfType<RecordingSourceItem>().Take(2).Select(item => item.Name));
        Assert.Equal("Rec_Chip_Recommended", window.Rows.OfType<RecordingSourceItem>().First().ChipText);
        RecordingListHeader header = Assert.Single(window.Rows.OfType<RecordingListHeader>(), item => item.HasSwitch);
        Assert.Equal("Rec_Group_ProgramsWithSound", header.Text);
        // „Nur mit Ton“: der Player spielt, der Editor nicht.
        Assert.Single(window.Rows.OfType<RecordingSourceItem>(), item => item.Source.Kind == RecordingSourceKind.Application);
        window.ShowsOnlyApplicationsWithSound = false;
        Assert.Equal(2, window.Rows.OfType<RecordingSourceItem>().Count(item => item.Source.Kind == RecordingSourceKind.Application));
        window.ApplicationFilter = "edit";
        RecordingSourceItem editor = Assert.Single(window.Rows.OfType<RecordingSourceItem>(), item => item.Source.Kind == RecordingSourceKind.Application);
        Assert.Equal("Editor · notes.txt", editor.Name);
        window.IsApplicationSearchOpen = true;
        window.IsApplicationSearchOpen = false;
        Assert.Equal(string.Empty, window.ApplicationFilter);

        RecordingSourceItem player = window.Rows.OfType<RecordingSourceItem>().Single(item => item.Source.Identifier.EndsWith("Spotify.exe", StringComparison.Ordinal));
        Assert.Equal(RecordingIcon.Note, player.Icon);
        player.ChooseCommand!.Execute(null);

        Assert.Equal(RecordingSourceKind.Application, track.RecordingSource.Kind);
        Assert.False(track.IsInputMonitoringEnabled);
        Assert.True(window.MonitorChoices[0].IsSelected);
        Assert.Equal("Rec_Monitor_AppNote", window.MonitorNote);
        Assert.Equal("Rec_Note_Consent", window.NoteText);
        Assert.True(window.HasTopCoach);
        Assert.Equal("Rec_Status_Playing", window.StatusText);
        Assert.Equal(["Rec_Channel_Stereo", "Rec_Channel_Sum"], window.ChannelChoices.Select(choice => choice.Name));
    }

    [Fact]
    public void Levels_ShowMoreOrFewerSettings()
    {
        using MainViewModel main = CreateMain(out _, out _);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        window.LevelChoices[0].SelectCommand.Execute(null);
        Assert.False(window.ShowsStandardFields);
        Assert.True(window.LevelChoices[0].IsSelected);
        window.LevelChoices[2].SelectCommand.Execute(null);
        Assert.True(window.ShowsStandardFields);
        Assert.True(window.ShowsExpertFields);
        Assert.Equal(main.Complexity.Editor.Level, ComplexityLevel.Expert);

        window.InvertsPhase = true;
        window.LatencyOffsetMilliseconds = 12.34;
        Assert.True(track.RecordingSource.InvertsPhase);
        Assert.Equal(12.3, track.RecordingSource.LatencyOffsetMilliseconds, 3);
        Assert.Equal("+12.3 ms", window.LatencyOffsetText);
        Assert.Equal("Rec_Buffer_Interface", window.BufferText);
    }

    [Fact]
    public void Meter_JudgesTheLevelInWords()
    {
        using MainViewModel main = CreateMain(out _, out FakeAudioOutputService audio);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        PlaybackEngine engine = audio.Engine!;
        engine.LiveInput.Configure(2);

        Feed(main, engine.LiveInput, 0.0f, 1.5, window);
        Assert.Equal("Rec_Verdict_Silent", window.VerdictText);

        Feed(main, engine.LiveInput, 0.25f, 1.0, window);
        Assert.Equal("Rec_Verdict_Good", window.VerdictText);
        Assert.Equal(RecordingTone.Ok, window.VerdictTone);
        Assert.InRange(window.MeterLeft, 0.5, 0.85);

        Feed(main, engine.LiveInput, 1.0f, 0.5, window);
        Assert.Equal("Rec_Verdict_Clipping", window.VerdictText);
        Assert.True(window.IsPeakClipped);
        window.ResetPeakCommand.Execute(null);
        Assert.False(window.IsPeakClipped);
        Assert.Equal("−∞ dB", window.PeakText);
    }

    [Fact]
    public void Probe_RecordsFiveSeconds_ThenPlaysThem()
    {
        using MainViewModel main = CreateMain(out _, out FakeAudioOutputService audio);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        PlaybackEngine engine = audio.Engine!;
        engine.LiveInput.Configure(2);

        window.ProbeCommand.Execute(null);
        Assert.True(window.IsProbeBusy);
        Assert.Equal("Rec_Probe_Recording", window.ProbeText);

        float[] input = Enumerable.Repeat(0.3f, 256 * 2).ToArray();
        float[] output = new float[256 * 2];
        int blocks = (int)Math.Ceiling(RecordingWindowViewModel.ProbeSeconds * engine.SampleRate / 256) + 2;
        for (int block = 0; block < blocks; block++)
        {
            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        window.Tick(0.05);
        Assert.Equal("Rec_Probe_Playing", window.ProbeText);
        Assert.True(engine.Preview.IsActive || window.IsProbeBusy);

        window.ProbeCommand.Execute(null);
        Assert.False(window.IsProbeBusy);
        Assert.Equal("Rec_Probe", window.ProbeText);
    }

    [Fact]
    public void ArmingWithoutInput_OpensTheWindow_AndArmedSourcesKeepRunning()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        TrackViewModel track = AddAudioTrack(main);
        track.SetAudioInput(-1, false);

        track.IsRecordArmed = true;
        RecordingWindowViewModel window = Assert.Single(main.RecordingWindows);
        Assert.True(window.IsArmed);
        Assert.Equal("Rec_NoSelection_None", window.NoSelectionText);
        Assert.False(window.HasSelection);

        window.SelectedPage = RecordingPage.Microphones;
        window.Rows.OfType<RecordingSourceItem>().Single(item => item.Icon == RecordingIcon.Microphone && item.IsAvailable).ChooseCommand!.Execute(null);
        main.CloseRecordingWindow(window);

        // Scharf geschaltet: Die Quelle bleibt offen, auch ohne Fenster.
        Assert.Single(service.OpenFeeds);
        Assert.NotNull(main.RecordingSources.StreamOf(track.RecordingSource));
        track.IsRecordArmed = false;
        Assert.Empty(service.OpenFeeds);
    }

    [Fact]
    public void MissingSource_StaysDimmed_WithAHint()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        TrackViewModel track = AddAudioTrack(main);
        track.SetRecordingSource(new RecordingSourceDefinition { Kind = RecordingSourceKind.Device, Identifier = "gone", DisplayName = "Old USB mic" }, 0, false, true);
        service.FailingIdentifiers.Add("gone");
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        Assert.Equal(RecordingPage.Microphones, window.SelectedPage);
        RecordingSourceItem missing = Assert.Single(window.Rows.OfType<RecordingSourceItem>(), item => item.ChipText == "Rec_Chip_Missing");
        Assert.True(missing.IsSelected);
        Assert.False(missing.IsAvailable);
        Assert.Equal("Rec_Status_Missing", window.StatusText);
        Assert.Equal(RecordingTone.Warn, window.CoachTone);
        Assert.StartsWith("Rec_Problem_Missing Rec_Problem_Similar", window.CoachText, StringComparison.Ordinal);
        Assert.Equal("Rec_Track_Missing", track.AudioInputText);
    }

    [Fact]
    public void EmptyPages_SayWhy()
    {
        FakeRecordingSourceService service = new() { Devices = [], Applications = [], IsApplicationCaptureSupported = false };
        FakeAudioOutputService audio = new() { InputChannelNames = [] };
        using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), audio, new FakeFileDialogService(), new ImmediateDialogService(),
            new FakeMidiInputService(), recordingSourceService: service);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];

        Assert.True(window.IsListEmpty);
        Assert.Equal("Rec_Empty_Inputs", window.EmptyText);
        Assert.True(window.HasEmptyAction);
        window.SelectedPage = RecordingPage.Microphones;
        Assert.Equal("Rec_Empty_Microphones", window.EmptyText);
        window.SelectedPage = RecordingPage.AudioCd;
        Assert.Equal("Rec_Empty_Drives", window.EmptyText);
        Assert.Equal("Rec_List_Drives", window.ListTitle);
        window.SelectedPage = RecordingPage.Applications;
        Assert.Equal("Rec_Empty_ApplicationsUnsupported", window.EmptyText);
        Assert.All(window.Pages, page => Assert.Equal(0, page.Count));
    }

    [Fact]
    public void TrackMenus_OfferTheRecordingWindow()
    {
        using MainViewModel main = CreateMain(out _, out _);
        TrackViewModel track = AddAudioTrack(main);

        Assert.Contains(track.AudioInputMenu, entry => entry.Title == "Menu_RecordingSource");
        Assert.Contains(track.HeaderMenu, entry => entry.Title == "Menu_RecordingSource");
        track.OpenRecordingWindowCommand.Execute(null);
        Assert.Single(main.RecordingWindows);
    }

    [Fact]
    public void Manager_SharesOneStreamPerSource_AndReopensFailedOnes()
    {
        FakeRecordingSourceService service = new();
        service.FailingIdentifiers.Add("mic");
        using PlaybackEngine engine = new(new ProjectDocument(), workerThreadCount: 0);
        engine.Prepare(48_000, 256);
        using RecordingSourceManager manager = new(service, () => engine);
        RecordingSourceDefinition webcam = new() { Kind = RecordingSourceKind.Device, Identifier = "webcam" };
        RecordingSourceDefinition mic = new() { Kind = RecordingSourceKind.Device, Identifier = "mic" };

        manager.Sync([webcam, webcam.Clone(), mic]);
        Assert.Single(service.OpenFeeds);
        Assert.NotNull(engine.FindInputSource(webcam.SourceKey()));
        Assert.Equal(RecordingSourceProblem.Missing, manager.ProblemOf(mic));
        Assert.Null(manager.BufferOf(mic));
        Assert.Same(engine.LiveInput, manager.BufferOf(new RecordingSourceDefinition()));

        service.FailingIdentifiers.Clear();
        manager.Sync([webcam, mic]);
        Assert.Single(service.OpenFeeds);
        manager.Sync([webcam, mic], retryFailed: true);
        Assert.Equal(2, service.OpenFeeds.Count);
        Assert.Equal(RecordingSourceProblem.None, manager.ProblemOf(mic));

        manager.Sync([]);
        Assert.Empty(service.OpenFeeds);
        Assert.Empty(engine.RegisteredInputSourceKeys);
    }

    [Fact]
    public void UnpluggedDevice_IsOpenedAgainWhenItComesBack()
    {
        FakeRecordingSourceService service = new();
        using PlaybackEngine engine = new(new ProjectDocument(), workerThreadCount: 0);
        engine.Prepare(48_000, 256);
        using RecordingSourceManager manager = new(service, () => engine);
        RecordingSourceDefinition webcam = new() { Kind = RecordingSourceKind.Device, Identifier = "webcam" };
        manager.Sync([webcam]);
        FakeFeed first = Assert.Single(service.OpenFeeds);

        // Abgezogen: Der Strom meldet „fehlt“; erst eine Meldung von Windows (retryFailed) öffnet neu.
        first.Problem = RecordingSourceProblem.Missing;
        Assert.Equal(RecordingSourceProblem.Missing, manager.ProblemOf(webcam));
        Assert.False(manager.Sync([webcam]));
        Assert.Same(first, Assert.Single(service.OpenFeeds));
        Assert.True(manager.Sync([webcam], retryFailed: true));
        FakeFeed second = Assert.Single(service.OpenFeeds);
        Assert.NotSame(first, second);
        Assert.Equal(RecordingSourceProblem.None, manager.ProblemOf(webcam));

        // „Spielt nichts“ ist ein Zustand des laufenden Stroms: kein neues Öffnen.
        second.Problem = RecordingSourceProblem.Silent;
        Assert.False(manager.Sync([webcam], retryFailed: true));
        Assert.Same(second, Assert.Single(service.OpenFeeds));
    }

    [Fact]
    public void BlockedMicrophones_ShowAChip_AndOpenTheWindowsSetting()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        service.IsMicrophoneAccessBlocked = true;
        int privacyCalls = 0;
        main.OpenMicrophonePrivacySettings = () => privacyCalls++;
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        window.SelectedPage = RecordingPage.Microphones;

        RecordingSourceItem webcam = window.Rows.OfType<RecordingSourceItem>().Single(item => item.Icon == RecordingIcon.Webcam);
        Assert.Equal("Rec_Chip_Blocked", webcam.ChipText);
        Assert.Equal(RecordingTone.Error, webcam.ChipTone);
        webcam.ChooseCommand!.Execute(null);

        Assert.Equal("Rec_Status_Blocked", window.StatusText);
        Assert.Equal("lock", window.StatusIcon);
        Assert.Equal("Rec_Problem_AccessBlocked", window.CoachText);
        Assert.True(window.HasStatusAction);
        window.StatusActionCommand.Execute(null);
        Assert.Equal(1, privacyCalls);
    }

    [Fact]
    public void PluggingInADevice_RefreshesTheOpenWindow()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        window.SelectedPage = RecordingPage.Microphones;
        Assert.Equal(2, window.Pages[(int)RecordingPage.Microphones].Count);

        service.Devices = [.. service.Devices, new CaptureDeviceInfo("bt", "Headphones Hands-Free", CaptureDeviceForm.Headset, CaptureDeviceState.Active, 1, 16_000, 16, true, false)];
        service.RaiseSourcesChanged();

        Assert.Equal(3, window.Pages[(int)RecordingPage.Microphones].Count);
        RecordingSourceItem headset = window.Rows.OfType<RecordingSourceItem>().Single(item => item.Icon == RecordingIcon.Headset);
        Assert.Equal("Rec_Chip_Hint", headset.ChipText);
        headset.ChooseCommand!.Execute(null);
        Assert.Equal("Rec_Coach_Bluetooth", window.CoachText);
        Assert.Equal(RecordingTone.Warn, window.CoachTone);
        Assert.Contains(service.OpenedKeys, key => key.Contains("bt", StringComparison.Ordinal));
    }

    [Fact]
    public void Programs_ReportSilenceProtectionAndEnding()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out FakeAudioOutputService audio);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        window.SelectedPage = RecordingPage.Applications;
        RecordingSourceItem player = window.Rows.OfType<RecordingSourceItem>().Single(item => item.Source.Kind == RecordingSourceKind.Application);
        player.ChooseCommand!.Execute(null);
        FakeFeed feed = Assert.Single(service.OpenFeeds);

        // Spielt nichts: Zustand und Urteil sagen es, ohne Fehler.
        feed.Problem = RecordingSourceProblem.Silent;
        window.Tick(0.6);
        Assert.Equal("Rec_Status_Silent", window.StatusText);
        Assert.Equal("Rec_Verdict_AppSilent", window.VerdictText);
        Assert.Equal(RecordingTone.Warn, window.VerdictTone);

        // Geschützter Inhalt: „Bleibt stumm“ in der Liste und rechts die Erklärung.
        feed.Problem = RecordingSourceProblem.Protected;
        window.Tick(0.6);
        Assert.Equal("Rec_Chip_Protected", player.ChipText);
        Assert.Equal(RecordingTone.Error, player.ChipTone);
        Assert.Equal("Rec_Status_Protected", window.StatusText);
        Assert.Equal("Rec_Problem_Protected", window.CoachText);
        Assert.True(window.HasTopCoach);

        feed.Problem = RecordingSourceProblem.None;
        window.Tick(0.6);
        Assert.Equal(string.Empty, player.ChipText);

        // Programm beendet: Die Spur meldet „Quelle beendet“, bis es wieder läuft.
        feed.Problem = RecordingSourceProblem.Missing;
        service.FailingIdentifiers.Add(track.RecordingSource.Identifier);
        service.RaiseSourcesChanged();
        Assert.Equal("Rec_Track_Ended", track.AudioInputText);
        service.FailingIdentifiers.Clear();
        service.RaiseSourcesChanged();
        Assert.Equal("Spotify", track.AudioInputText);
        Assert.Single(service.OpenFeeds);
        _ = audio;
    }

    [Fact]
    public async Task AudioCd_ImportsTheCheckedTracks_OneAfterAnother_WithARange()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        AddCd(service);
        service.UncertainTracks.Add(3);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        window.SelectedPage = RecordingPage.AudioCd;

        Assert.True(window.HasCdPanel);
        Assert.True(window.IsCdImportFooter);
        Assert.False(window.HasStandardDetail);
        Assert.Equal("Rec_List_Drives", window.ListTitle);
        Assert.Equal(3, window.CdTracks.Count);
        Assert.All(window.CdTracks, item => Assert.True(item.IsChecked));
        Assert.Equal("Intro", window.CdTracks[0].Title);
        Assert.Equal("Rec_Cd_TrackName", window.CdTracks[1].Title);
        Assert.Equal("Demo – Band", window.CdAlbumText);
        Assert.True(window.CdTargetChoices[0].IsSelected);
        Assert.Equal(CdImportTarget.AppendToTrack, window.CdTarget);

        // Titel 2 nicht, aus Titel 3 nur 0:10 bis 0:20 (Teilstück).
        window.CdTracks[1].IsChecked = false;
        window.CdTracks[2].FocusCommand.Execute(null);
        Assert.True(window.HasFocusedCdTrack);
        window.CdRangeStartText = "0:10";
        window.CdRangeEndText = "0:20";
        Assert.Equal(10, window.CdTracks[2].RangeSeconds, 3);
        Assert.Equal("0:10", window.CdRangeStartText);
        Assert.Equal("0:10", window.CdTracks[2].LengthText);

        await window.ImportCdCommand.ExecuteAsync(null);

        Assert.Equal([1, 3], service.ReadRequests.Select(request => request.Track.Number));
        Assert.Equal(10, service.ReadRequests[1].StartSeconds);
        Assert.Equal(20, service.ReadRequests[1].EndSeconds);
        Assert.Equal("Rec_Cd_StateDone", window.CdTracks[0].StateText);
        Assert.Equal("Rec_Cd_StateUncertain", window.CdTracks[2].StateText);
        Assert.Equal(RecordingTone.Warn, window.CdTracks[2].StateTone);
        Assert.Equal(string.Empty, window.CdTracks[1].StateText);
        Assert.False(window.IsCdImporting);
        Assert.Equal(2, track.Clips.Count);
        Assert.Equal(track.Clips[0].StartBeat + track.Clips[0].LengthBeats, track.Clips[1].StartBeat, 6);
        Assert.Equal("Rec_Cd_Imported", main.StatusText);
    }

    [Fact]
    public async Task AudioCd_OneTrackPerTitle_AddsAudioTracks()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        AddCd(service);
        TrackViewModel track = AddAudioTrack(main);
        int before = main.Tracks.Count;
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        window.SelectedPage = RecordingPage.AudioCd;
        window.CdTargetChoices[1].SelectCommand.Execute(null);
        window.CdTracks[0].IsChecked = false;

        await window.ImportCdCommand.ExecuteAsync(null);

        Assert.Equal(before + 2, main.Tracks.Count);
        Assert.Equal("Rec_Cd_TrackName", main.Tracks[^1].Name);
        Assert.Single(main.Tracks[^1].Clips);
    }

    [Fact]
    public void AudioCd_InRealTime_PutsTheTrackAndRangeOnTheSpur()
    {
        using MainViewModel main = CreateMain(out FakeRecordingSourceService service, out _);
        AddCd(service);
        TrackViewModel track = AddAudioTrack(main);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel window = main.RecordingWindows[0];
        window.SelectedPage = RecordingPage.AudioCd;

        window.CdModeChoices[1].SelectCommand.Execute(null);
        Assert.True(window.IsCdRealtime);
        Assert.True(window.IsMeterFooter);
        Assert.Equal(RecordingSourceKind.AudioCd, track.RecordingSource.Kind);
        Assert.Equal("E:", track.RecordingSource.Identifier);
        Assert.Equal(1, track.RecordingSource.CdTrackNumber);

        window.CdTracks[1].FocusCommand.Execute(null);
        window.CdRangeStartText = "1:00";
        Assert.Equal(2, track.RecordingSource.CdTrackNumber);
        Assert.Equal(60, track.RecordingSource.CdStartSeconds);
        Assert.True(track.IsInputMonitoringEnabled);
        Assert.Contains(service.OpenedKeys, key => key.Contains("AudioCd", StringComparison.Ordinal));

        // Wieder geöffnet: Das Fenster zeigt „In Echtzeit“ mit Titel 2.
        main.CloseRecordingWindow(window);
        main.OpenRecordingWindow(track);
        RecordingWindowViewModel reopened = main.RecordingWindows[0];
        Assert.Equal(RecordingPage.AudioCd, reopened.SelectedPage);
        Assert.True(reopened.IsCdRealtime);
        Assert.True(reopened.CdTracks[1].IsFocused);
        Assert.Equal("1:00", reopened.CdRangeStartText);
    }

    [Fact]
    public void CdTimes_AreReadAndWrittenAsMinutesAndSeconds()
    {
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal("1:02,5", RecordingWindowViewModel.FormatTime(62.5, german));
        Assert.Equal("0:00", RecordingWindowViewModel.FormatTime(-3, german));
        Assert.True(RecordingWindowViewModel.TryParseTime("1:30,5", out double seconds));
        Assert.Equal(90.5, seconds, 6);
        Assert.True(RecordingWindowViewModel.TryParseTime("1:00:00", out seconds));
        Assert.Equal(3_600, seconds, 6);
        Assert.True(RecordingWindowViewModel.TryParseTime("45", out seconds));
        Assert.Equal(45, seconds, 6);
        Assert.False(RecordingWindowViewModel.TryParseTime("ab", out _));
        Assert.False(RecordingWindowViewModel.TryParseTime("-1", out _));
    }

    private static void AddCd(FakeRecordingSourceService service)
    {
        service.Drives = [new OpticalDriveInfo("E:", "DVD-RW", OpticalDiscKind.AudioCd, 3, 600), new OpticalDriveInfo("F:", "BD", OpticalDiscKind.Video, 0, 0)];
        service.Discs["E:"] = new AudioCdInfo("E:", "Demo", "Band",
        [
            new AudioCdTrack(1, 0, 75 * 120, "Intro", string.Empty),
            new AudioCdTrack(2, 75 * 120, 75 * 240, string.Empty, string.Empty),
            new AudioCdTrack(3, 75 * 360, 75 * 240, string.Empty, string.Empty),
        ]);
    }

    [Fact]
    public void MeterScale_MatchesTheDesign()
    {
        Assert.Equal(0.0, RecordingMeterScale.ToPosition(-60), 6);
        Assert.Equal(0.8, RecordingMeterScale.ToPosition(-12), 6);
        Assert.Equal(0.95, RecordingMeterScale.ToPosition(-3), 6);
        Assert.Equal(1.0, RecordingMeterScale.ToPosition(3), 6);
        Assert.Equal(0.7, RecordingWindowViewModel.TargetStart, 6);
        Assert.Equal(0.2, RecordingWindowViewModel.TargetWidth, 6);
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal("−9,4 dB", RecordingMeterScale.FormatDecibels(-9.4, german));
        Assert.Equal("+6,0 dB", RecordingMeterScale.FormatDecibels(6, german));
        Assert.Equal("47:32", RecordingWindowViewModel.FormatDuration(2852));
        Assert.Equal(RecordingIcon.Globe, RecordingIcons.ForApplication(@"C:\Program Files\Mozilla Firefox\firefox.exe"));
        Assert.Equal(RecordingIcon.Application, RecordingIcons.ForApplication("tool.exe"));
    }

    private static void Feed(MainViewModel main, LiveInputBuffer buffer, float level, double seconds, RecordingWindowViewModel window)
    {
        float[] input = Enumerable.Repeat(level, 480 * 2).ToArray();
        int ticks = (int)Math.Round(seconds / 0.02);
        for (int tick = 0; tick < ticks; tick++)
        {
            buffer.Write(input, 2);
            main.RecordingPeaks.Sample([buffer]);
            window.Tick(0.02);
        }
    }

    private static MainViewModel CreateMain(out FakeRecordingSourceService service, out FakeAudioOutputService audio)
    {
        service = new FakeRecordingSourceService();
        audio = new FakeAudioOutputService();
        return new MainViewModel(new KeyEchoLocalization(), new FakeThemeService(), audio, new FakeFileDialogService(), new ImmediateDialogService(),
            new FakeMidiInputService(), recordingSourceService: service);
    }

    private static TrackViewModel AddAudioTrack(MainViewModel main)
    {
        main.AddAudioTrack();
        // Eine neue Audiospur öffnet ihr Fenster gleich (NewTrackAndOutputTests); die Fälle hier öffnen es selbst.
        foreach (RecordingWindowViewModel opened in main.RecordingWindows.ToList())
        {
            main.CloseRecordingWindow(opened);
        }

        return main.Tracks[^1];
    }

    /// <summary>Geräte, Programme und Ströme zum Prüfen (ohne Windows).</summary>
    internal sealed class FakeRecordingSourceService : IRecordingSourceService
    {
        public event EventHandler? SourcesChanged;

        public bool IsApplicationCaptureSupported { get; set; } = true;

        public bool IsMicrophoneAccessBlocked { get; set; }

        public string SystemPlaybackDeviceName => "Speakers";

        public IReadOnlyList<CaptureDeviceInfo> Devices { get; set; } =
        [
            new("line", "Line In", CaptureDeviceForm.Line, CaptureDeviceState.Active, 2, 48_000, 24, false, false),
            new("webcam", "USB Camera", CaptureDeviceForm.Webcam, CaptureDeviceState.Active, 1, 48_000, 16, false, true),
            new("mic", "Array", CaptureDeviceForm.Microphone, CaptureDeviceState.Active, 2, 48_000, 16, false, false),
            new("usb", "USB Mic", CaptureDeviceForm.Microphone, CaptureDeviceState.Unplugged, 1, 0, 0, false, false),
        ];

        public IReadOnlyList<AudioApplicationInfo> Applications { get; set; } =
        [
            new(101, @"C:\Apps\Spotify.exe", "Spotify", "Practice playlist", 1, 0.2f, true, 1.0f, false),
            new(102, @"C:\Apps\editor.exe", "Editor", "notes.txt", 1, 0f, false, 1.0f, false),
        ];

        public HashSet<string> FailingIdentifiers { get; } = new(StringComparer.Ordinal);

        public List<FakeFeed> OpenFeeds { get; } = [];

        public List<string> OpenedKeys { get; } = [];

        public IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices() => Devices;

        public IReadOnlyList<AudioApplicationInfo> GetApplications() => Applications;

        public IReadOnlyDictionary<int, float> GetSessionPeaks() => Applications.ToDictionary(application => application.ProcessId, application => application.Peak);

        public IReadOnlyList<OpticalDriveInfo> Drives { get; set; } = [];

        public Dictionary<string, AudioCdInfo> Discs { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<AudioCdReadRequest> ReadRequests { get; } = [];

        public HashSet<int> UncertainTracks { get; } = [];

        public IReadOnlyList<OpticalDriveInfo> GetOpticalDrives() => Drives;

        public AudioCdInfo? ReadAudioCd(string drive) => Discs.GetValueOrDefault(drive);

        public Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReadRequests.Add(request);
            double end = request.EndSeconds > 0 ? request.EndSeconds : request.Track.Seconds;
            long frames = (long)Math.Round((end - request.StartSeconds) * 44_100);
            // Eine echte (kurze, stille) Datei: Das Programm lädt Audio-Clips im Hintergrund nach; fehlt die Datei, meldet es
            // „Datei fehlt“ in der Statuszeile – je nach Zeitpunkt über die erwartete Meldung hinweg (Windows-Build).
            Directory.CreateDirectory(Path.GetDirectoryName(request.TargetFilePath)!);
            float[] silence = new float[441];
            AF.Mixer.ViewModels.Loops.LoopLibrary.WriteWave(new AF.Mixer.Engine.Audio.AudioSource(silence, (float[])silence.Clone(), 44_100), request.TargetFilePath);
            return Task.FromResult(new AudioCdReadResult(request.TargetFilePath, frames, UncertainTracks.Contains(request.Track.Number) ? 2 : 0));
        }

        public IRecordingSourceFeed? Open(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
        {
            if (FailingIdentifiers.Contains(source.Identifier))
            {
                problem = RecordingSourceProblem.Missing;
                return null;
            }

            if (IsMicrophoneAccessBlocked && source.Kind == RecordingSourceKind.Device)
            {
                problem = RecordingSourceProblem.AccessBlocked;
                return null;
            }

            problem = RecordingSourceProblem.None;
            int channels = Devices.FirstOrDefault(device => device.Identifier == source.Identifier)?.ChannelCount ?? 2;
            FakeFeed feed = new(this, channels, engineSampleRate);
            OpenFeeds.Add(feed);
            OpenedKeys.Add(source.SourceKey());
            return feed;
        }

        public void RaiseSourcesChanged() => SourcesChanged?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
        }
    }

    internal sealed class FakeFeed : IRecordingSourceFeed
    {
        private readonly FakeRecordingSourceService _owner;

        public FakeFeed(FakeRecordingSourceService owner, int channelCount, double engineSampleRate)
        {
            _owner = owner;
            ChannelCount = channelCount;
            Buffer.ConfigureAdaptive(channelCount, 48_000, engineSampleRate);
        }

        public LiveInputBuffer Buffer { get; } = new();

        public int ChannelCount { get; }

        public double SampleRate => 48_000;

        public string FormatText => "WASAPI · 48 kHz";

        public RecordingSourceProblem Problem { get; set; }

        public string ProblemDetail => string.Empty;

        public void Dispose() => _owner.OpenFeeds.Remove(this);
    }
}
