using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Menus;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

public sealed class AudioViewModelTests
{
    [Fact]
    public void AddTrackMenu_OffersAnAudioTrackWithInputChoices()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        int before = mainViewModel.Tracks.Count;

        mainViewModel.AddTrackMenu[0].Command!.Execute(null);

        Assert.Equal(before + 1, mainViewModel.Tracks.Count);
        TrackViewModel audioTrack = mainViewModel.Tracks[^1];
        Assert.True(audioTrack.IsAudioTrack);
        // Kein Eingang, 2 × Mono, 1 × Stereo, „Aufnahmequelle …“ (+ Trenner).
        Assert.Equal(5, audioTrack.AudioInputMenu.Count(entry => !entry.IsSeparator));
        Assert.Equal("Menu_RecordingSource", audioTrack.AudioInputMenu[^1].Title);
        Assert.Equal("Audio_InputMono", audioTrack.AudioInputText);
    }

    [Fact]
    public void SetAudioInput_IsUndoable()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.AddAudioTrack();
        TrackViewModel audioTrack = mainViewModel.Tracks[^1];

        audioTrack.SetAudioInput(0, true);
        Assert.True(audioTrack.Runtime.Definition.IsAudioInputStereo);

        mainViewModel.UndoCommand.Execute(null);
        Assert.False(audioTrack.Runtime.Definition.IsAudioInputStereo);
    }

    [Fact]
    public void Recording_CreatesAnAudioClipWithItsFile()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        mainViewModel.AddAudioTrack();
        TrackViewModel audioTrack = mainViewModel.Tracks[^1];
        audioTrack.IsRecordArmed = true;
        PlaybackEngine engine = audioOutputService.Engine!;
        engine.LiveInput.Configure(2);
        mainViewModel.SelectTrack(audioTrack);
        // Ohne Vorzähler und Vorlauf (Standard ist je 1 Takt): die Aufnahme beginnt sofort.
        mainViewModel.CountInBars = 0;
        mainViewModel.PreRollBars = 0;

        mainViewModel.ToggleRecordCommand.Execute(null);
        Assert.True(mainViewModel.IsRecording);
        float[] input = new float[256 * 2];
        Array.Fill(input, 0.25f);
        float[] output = new float[256 * 2];
        for (int block = 0; block < 600; block++)
        {
            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        mainViewModel.ToggleRecordCommand.Execute(null);

        Assert.False(mainViewModel.IsRecording);
        ClipViewModel clip = Assert.Single(audioTrack.Clips);
        Assert.True(clip.IsAudio);
        string filePath = clip.Definition.Audio!.ActiveTake!.FilePath;
        try
        {
            Assert.True(File.Exists(filePath));
            AudioSource recorded = WaveFileReader.Read(filePath);
            Assert.True(recorded.FrameCount > 256 * 300, $"frames {recorded.FrameCount}");
            Assert.True(clip.LengthBeats > 3.0, $"length {clip.LengthBeats}");

            mainViewModel.UndoCommand.Execute(null);
            Assert.Empty(audioTrack.Clips);
        }
        finally
        {
            TestFiles.DeleteFile(filePath);
        }
    }

    /// <summary>
    /// Schleife mit zwei vollen Durchgängen und einem angefangenen: ein sehr kurzer Rest wird kein Take, ein längerer
    /// bleibt erhalten, spielt aber nicht (sonst wäre der Clip fast ganz still).
    /// </summary>
    [Theory]
    [InlineData(0.1, 2)]
    [InlineData(1.5, 3)]
    public void LoopRecording_StoppedShortlyAfterTheLoopStart_PlaysTheLastCompleteTake(double extraBeats, int expectedTakes)
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        mainViewModel.AddAudioTrack();
        TrackViewModel audioTrack = mainViewModel.Tracks[^1];
        audioTrack.IsRecordArmed = true;
        PlaybackEngine engine = audioOutputService.Engine!;
        engine.LiveInput.Configure(2);
        mainViewModel.SelectTrack(audioTrack);
        mainViewModel.CountInBars = 0;
        mainViewModel.PreRollBars = 0;
        mainViewModel.SetLoopRange(0.0, 4.0);
        mainViewModel.IsLoopEnabled = true;

        mainViewModel.ToggleRecordCommand.Execute(null);
        float[] input = new float[256 * 2];
        Array.Fill(input, 0.25f);
        float[] output = new float[256 * 2];
        double seconds = (8.0 + extraBeats) * 60.0 / mainViewModel.Project.TempoBeatsPerMinute;
        for (int block = 0; block < seconds * engine.SampleRate / 256.0; block++)
        {
            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        mainViewModel.ToggleRecordCommand.Execute(null);

        AudioClipContent audio = Assert.Single(audioTrack.Clips).Definition.Audio!;
        try
        {
            Assert.Equal(expectedTakes, audio.Takes.Count);
            Assert.Equal(1, audio.ActiveTakeIndex);
        }
        finally
        {
            TestFiles.DeleteFile(audio.ActiveTake!.FilePath);
        }
    }

    /// <summary>Zum Anfang springen und sofort aufnehmen: Die Aufnahme beginnt am Ziel des Sprungs, nicht an der alten Stelle.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Recording_StartedRightAfterASeek_BeginsAtTheSeekTarget(int preRollBars)
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        mainViewModel.AddAudioTrack();
        TrackViewModel audioTrack = mainViewModel.Tracks[^1];
        audioTrack.IsRecordArmed = true;
        PlaybackEngine engine = audioOutputService.Engine!;
        engine.LiveInput.Configure(2);
        mainViewModel.SelectTrack(audioTrack);
        mainViewModel.CountInBars = 0;
        mainViewModel.PreRollBars = preRollBars;
        float[] input = new float[256 * 2];
        Array.Fill(input, 0.25f);
        float[] output = new float[256 * 2];
        engine.SeekToBeat(6.0);
        engine.RenderInterleaved(output);

        engine.SeekToBeat(0.0);
        mainViewModel.ToggleRecordCommand.Execute(null);
        for (int block = 0; block < 600; block++)
        {
            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        mainViewModel.ToggleRecordCommand.Execute(null);

        ClipViewModel clip = Assert.Single(audioTrack.Clips);
        TestFiles.DeleteFile(clip.Definition.Audio!.ActiveTake!.FilePath);
        Assert.Equal(0.0, clip.StartBeat, 3);
        Assert.True(clip.LengthBeats > 3.0, $"length {clip.LengthBeats}");
    }

    [Fact]
    public void SplitClip_SplitsNotesAndAudioOffsets()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        TrackViewModel track = mainViewModel.Tracks[0];
        MidiClipDefinition definition = new()
        {
            StartBeat = 0,
            LengthBeats = 8,
            Notes = [new NoteDefinition { StartBeat = 1, LengthBeats = 4, NoteNumber = 60 }, new NoteDefinition { StartBeat = 6, LengthBeats = 1, NoteNumber = 62 }],
            Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "Take 1", FilePath = "x.wav" }], FadeInBeats = 1, FadeOutBeats = 1 },
        };
        ClipViewModel clip = track.AddClip(definition, "Edit_CreateClip");

        ClipViewModel back = track.SplitClip(clip, 4.0)!;

        Assert.Equal(4.0, clip.LengthBeats, 6);
        Assert.Equal(4.0, back.StartBeat, 6);
        Assert.Equal(3.0, clip.Definition.Notes[0].LengthBeats, 6);
        Assert.Equal(2.0, Assert.Single(back.Definition.Notes).StartBeat, 6);
        double secondsPerBeat = 60.0 / mainViewModel.Project.TempoBeatsPerMinute;
        Assert.Equal(4 * secondsPerBeat, back.Definition.Audio!.SourceOffsetSeconds, 6);
        Assert.Equal(0.0, clip.Definition.Audio!.FadeOutBeats);
        Assert.Equal(0.0, back.Definition.Audio.FadeInBeats);

        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(8.0, Assert.Single(track.Clips.Where(item => item.StartBeat < 1)).LengthBeats, 6);
    }

    [Fact]
    public void CollectAudioFiles_CopiesIntoTheProjectFolderAndStoresRelativePaths()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-collect-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string external = Path.Combine(root, "loop.wav");
            File.WriteAllBytes(external, [1, 2, 3]);
            ProjectDocument project = new();
            project.Tracks.Add(new TrackDefinition
            {
                InstrumentKind = InstrumentKind.Audio,
                Clips = [new MidiClipDefinition { Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = external }] } }],
            });
            string projectPath = Path.Combine(root, "Song", "Mein Song.afmix");

            MainViewModel.CollectAudioFiles(project, projectPath, path => path);

            string stored = project.Tracks[0].Clips[0].Audio!.Takes[0].FilePath;
            Assert.False(Path.IsPathRooted(stored));
            Assert.True(File.Exists(Path.Combine(root, "Song", "Mein Song Audio", "loop.wav")));
            Assert.Equal(Path.Combine("Mein Song Audio", "loop.wav"), stored);
        }
        finally
        {
            TestFiles.DeleteDirectory(root);
        }
    }

    [Fact]
    public void AudioClipEditor_ChangesGainAsOneUndoStepPerDrag()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.AddAudioTrack();
        TrackViewModel audioTrack = mainViewModel.Tracks[^1];
        ClipViewModel clip = audioTrack.AddClip(new MidiClipDefinition { LengthBeats = 4, Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "A" }, new AudioTakeDefinition { Name = "B" }] } }, "Edit_CreateClip");
        mainViewModel.Arrangement.SelectClip(clip);
        var editor = mainViewModel.SelectedAudioClip!;

        editor.BeginChangeCommand.Execute(null);
        editor.GainDecibels = -3;
        editor.GainDecibels = -6;
        editor.EndChangeCommand.Execute(null);
        editor.SelectedTakeIndex = 1;

        Assert.Equal(-6.0, clip.Definition.Audio!.GainDecibels);
        Assert.Equal("B", clip.TakeName);
        mainViewModel.UndoCommand.Execute(null);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(0.0, audioTrack.Clips[0].Definition.Audio!.GainDecibels);
    }

    [Fact]
    public void LoopLibrary_RendersEveryLoopInKeyAndTempo()
    {
        Assert.True(LoopLibrary.All.Count >= 20);
        Assert.Equal(LoopLibrary.All.Count, LoopLibrary.All.Select(loop => loop.Identifier).Distinct().Count());
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All.Where(loop => loop.Bars <= 1).Take(2).Concat(LoopLibrary.All.Where(loop => !loop.IsKeyless).Take(1)))
        {
            AudioSource rendered = LoopLibrary.Render(loop, 120.0, 9, isMinor: true, sampleRate: 24_000);
            Assert.Equal((int)Math.Round(loop.LengthBeats * 0.5 * 24_000), rendered.FrameCount);
            Assert.True(rendered.Left.Max(MathF.Abs) > 0.01f, loop.Identifier);
        }
    }

    [Theory]
    [InlineData("Funky Drums 92 BPM.wav", 92.0, null, false)]
    [InlineData("bass_Am_124bpm.wav", 124.0, 9, true)]
    [InlineData("Pad C#min 100bpm.wav", 100.0, 1, true)]
    [InlineData("Keys - F - 88 bpm.wav", 88.0, 5, false)]
    public void LoopLibrary_ReadsTempoAndKeyFromTheFileName(string fileName, double tempo, int? keyRoot, bool isMinor)
    {
        UserLoopFile loop = LoopLibrary.Describe(Path.Combine("x", fileName), 120.0);

        Assert.Equal(tempo, loop.TempoBeatsPerMinute);
        Assert.Equal(keyRoot, loop.KeyRootPitchClass);
        Assert.Equal(isMinor, loop.IsMinor);
        Assert.False(loop.IsTempoEstimated);
    }

    [Fact]
    public void LoopLibrary_EstimatesTempoFromWholeBars()
        => Assert.Equal(96.0, LoopLibrary.EstimateTempo(10.0, 100.0));

    [Fact]
    public void ClipLauncher_LaunchesOnTheNextBarAndSlotEditsAreUndoable()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        ClipLauncherViewModel launcher = mainViewModel.ClipLauncher;
        Assert.Equal(4, launcher.Scenes.Count);
        Assert.Equal(mainViewModel.Tracks.Count, launcher.Columns.Count);
        LauncherSlotViewModel slot = launcher.Columns[0].Slots[1];
        MidiClipDefinition clip = new() { Name = "Riff", LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 60 }] };

        launcher.SetSlot(slot, clip, "Edit_LauncherSetClip");
        Assert.True(slot.HasClip);
        Assert.Equal(LauncherSlotState.Stopped, slot.State);

        PlaybackEngine engine = audioOutputService.Engine!;
        slot.LaunchCommand.Execute(null);
        Assert.True(slot.State is LauncherSlotState.Queued or LauncherSlotState.Playing);
        float[] block = new float[256 * 2];
        for (int index = 0; index < 20; index++)
        {
            engine.RenderInterleaved(block);
        }

        launcher.Tick();
        Assert.Equal(LauncherSlotState.Playing, slot.State);
        Assert.True(launcher.IsAnyPlaying);

        launcher.StopAllCommand.Execute(null);
        mainViewModel.UndoCommand.Execute(null);
        Assert.False(slot.HasClip);
    }

    [Fact]
    public void ClipLauncher_IsOnlyVisibleForExperts()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.IsClipLauncherOpen = true;
        Assert.Equal(mainViewModel.Complexity.Arrangement.IsExpert, mainViewModel.IsClipLauncherVisible);
    }

    [Fact]
    public void InsertAudioLoop_CreatesAWarpedClipOnANewAudioTrackAtTheBar()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        int before = mainViewModel.Tracks.Count;

        ClipViewModel clip = mainViewModel.InsertAudioLoop("Pop-Beat", "loop.wav", 92.0, 4.0, "drums.pop", newTrack: true)!;

        Assert.Equal(before + 1, mainViewModel.Tracks.Count);
        Assert.Equal("Pop-Beat", mainViewModel.Tracks[^1].Name);
        Assert.Equal(0.0, clip.StartBeat);
        Assert.True(clip.Definition.Audio!.IsWarped);
        Assert.Equal(92.0, clip.Definition.Audio.SourceTempoBeatsPerMinute);

        ClipViewModel second = mainViewModel.InsertAudioLoop("Pop-Beat", "loop.wav", 92.0, 4.0, "drums.pop", newTrack: false)!;
        Assert.Equal(4.0, second.StartBeat);
    }

    [Fact]
    public void LoopKeyChip_FollowsTheProjectKey_AndFilters()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        LoopBrowserViewModel loops = mainViewModel.Browser.Loops;
        string before = mainViewModel.KeyText;
        List<string> changed = [];
        loops.PropertyChanged += (_, eventArguments) => changed.Add(eventArguments.PropertyName ?? string.Empty);

        mainViewModel.ChangeKey((mainViewModel.Project.KeyRootPitchClass + 2) % 12, !mainViewModel.Project.KeyIsMinor);
        Assert.NotEqual(before, mainViewModel.KeyText);
        Assert.Contains(nameof(LoopBrowserViewModel.KeyChipText), changed);
        Assert.Contains(nameof(LoopBrowserViewModel.FilteredLoops), changed);

        loops.IsKeyFilterActive = true;
        Assert.NotEmpty(loops.FilteredLoops);
        Assert.All(loops.FilteredLoops, loop => Assert.True(loop.MatchesKey || loop.Generated?.IsKeyless == true));
        changed.Clear();
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(before, mainViewModel.KeyText);
        Assert.Contains(nameof(LoopBrowserViewModel.KeyChipText), changed);
    }

    [Fact]
    public void Browser_HasALoopsTabWithKeyChip()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.Browser.ActiveTab = BrowserTab.Loops;

        Assert.True(mainViewModel.Browser.IsLoopsTab);
        Assert.Equal(LoopLibrary.All.Count, mainViewModel.Browser.Loops.FilteredLoops.Count);
        mainViewModel.Browser.Loops.SelectedCategory = mainViewModel.Browser.Loops.Categories.First(choice => choice.Category == LoopCategory.Bass);
        Assert.All(mainViewModel.Browser.Loops.FilteredLoops, loop => Assert.Equal(LoopCategory.Bass, loop.Category));
        Assert.All(mainViewModel.Browser.Loops.FilteredLoops, loop => Assert.True(loop.MatchesKey));
    }
}
