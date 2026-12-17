using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Playground;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio-Körper im Spielplatz: Audio-Loops einlegen, rechnen, im Takt abspielen, speichern.</summary>
public sealed class PlaygroundAudioTests : IDisposable
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-playground-audio-" + Guid.NewGuid().ToString("N"));

    /// <summary>Spielplatz mit Engine (Transport steht, freie Uhr), ohne Startband.</summary>
    private sealed class Stage : IDisposable
    {
        public Stage(string folder)
        {
            Project = new ProjectDocument { TempoBeatsPerMinute = 120.0 };
            Engine = new PlaybackEngine(Project);
            Engine.Prepare(SampleRate, BlockSize);
            Playground = new PlaygroundViewModel(new PlaygroundContext
            {
                Localization = new AudioRecoveryTests.KeyEchoLocalization(),
                Engine = () => Engine,
                Project = () => Project,
                MarkChanged = () => { },
                ShowStatus = text => Status = text,
                ToggleRecording = () => { },
                IsRecording = () => false,
                SaveRetroClip = (_, _, _) => { },
                AudioFolder = () => folder,
            });
            Playground.Load();
        }

        public ProjectDocument Project { get; }

        public PlaybackEngine Engine { get; }

        public PlaygroundViewModel Playground { get; }

        public string Status { get; private set; } = string.Empty;

        /// <summary>Lässt die Engine laufen und liefert den lautesten Wert der Ausgabe.</summary>
        public float Run(double seconds)
        {
            float[] buffer = new float[BlockSize * 2];
            int blocks = (int)Math.Ceiling(seconds * SampleRate / BlockSize);
            float peak = 0f;
            for (int blockIndex = 0; blockIndex < blocks; blockIndex++)
            {
                Engine.RenderInterleaved(buffer);
                foreach (float sample in buffer)
                {
                    peak = Math.Max(peak, Math.Abs(sample));
                }
            }

            Playground.RefreshLive();
            return peak;
        }

        public void Dispose() => Engine.Dispose();
    }

    public PlaygroundAudioTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // Aufräumen ist Nebensache.
        }
    }

    // Schreibt einen Sinus-Loop (Dauer in Sekunden) als WAV.
    private string writeLoop(string name, double seconds, double frequency = 220.0)
    {
        int frames = (int)(seconds * SampleRate);
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int frameIndex = 0; frameIndex < frames; frameIndex++)
        {
            float value = 0.5f * MathF.Sin(2f * MathF.PI * (float)frequency * frameIndex / SampleRate);
            left[frameIndex] = value;
            right[frameIndex] = value;
        }

        string path = Path.Combine(_folder, name + ".wav");
        LoopLibrary.WriteWave(new AudioSource(left, right, SampleRate), path);
        return path;
    }

    [Theory]
    [InlineData(2.0, 120.0, 1, false)]
    [InlineData(8.0, 120.0, 4, false)]
    [InlineData(4.1, 120.0, 2, false)]
    [InlineData(4.5, 120.0, 2, true)]
    [InlineData(15.0, 128.0, 8, false)]
    public void BarsOfAFile_RoundToOneTwoFourOrEight_AndFlagUncertainLengths(double seconds, double tempo, int expectedBars, bool expectedUncertain)
    {
        Assert.Equal(expectedBars, PlaygroundViewModel.BarsOf(seconds, tempo, out bool isUncertain));
        Assert.Equal(expectedUncertain, isUncertain);
    }

    [Fact]
    public void AnAudioLoopOnTheStage_BecomesAnAudioBody_ThatPlaysInTime()
    {
        using Stage stage = new(_folder);
        string path = writeLoop("Gitarre - 120 BPM - Am", 4.0);
        PlaygroundAudioLoop loop = new(path, "Gitarre", 120.0, false, 9, true, false, "track-teal");

        PlaygroundBodyViewModel body = stage.Playground.PlaceAudioLoop(loop, pan: 0.5, depth: 0.2)!;
        Assert.NotNull(body);
        Assert.True(body.IsAudio, "audio");
        Assert.Equal("Gitarre", body.Name);
        Assert.Equal(0.5, body.Pan, 3);
        Assert.Equal("Play_AudioBodySound", body.SoundText);
        PlaygroundSlotDefinition slot = body.Definition.Slots[0];
        Assert.Equal(2, slot.Bars);
        Assert.True(slot.IsAudio);
        Assert.True(slot.IsActive, "active");
        Assert.True(slot.FollowsKey, "key");
        Assert.Equal(AudioStretchMode.Tonal, slot.StretchMode);
        Assert.False(body.Slots[0].AudioHint.Length > 0);

        // Gerechnet im Hintergrund; die Engine bekommt genau zwei Takte bei 120 BPM.
        Assert.True(stage.Playground.WhenAudioReady().Wait(TimeSpan.FromSeconds(30)));
        PlaygroundAudioClip clip = body.Runtime!.AudioClip(0)!;
        Assert.NotNull(clip);
        Assert.Equal(4.0 * SampleRate, clip.Left.Length);

        // Am nächsten Takt setzt der Loop ein und klingt.
        float peak = stage.Run(2.5);
        Assert.True(peak > 0.05f, $"peak {peak}");
        Assert.True(body.Runtime.ActiveMask == 1, $"mask {body.Runtime.ActiveMask}");
    }

    [Fact]
    public void TheLoopFollowsTheTempo_AndInactiveSlotsAreReleased()
    {
        using Stage stage = new(_folder);
        PlaygroundAudioLoop loop = new(writeLoop("Beat - 100 BPM", 4.8), "Beat", 100.0, false, null, false, true, "track-red");
        PlaygroundBodyViewModel body = stage.Playground.PlaceAudioLoop(loop)!;
        Assert.Equal(AudioStretchMode.Rhythmic, body.Definition.Slots[0].StretchMode);
        Assert.False(body.Definition.Slots[0].FollowsKey);
        Assert.True(stage.Playground.WhenAudioReady().Wait(TimeSpan.FromSeconds(30)));

        // Bei 120 BPM sind zwei Takte vier Sekunden (statt 4,8 s im Tempo der Datei).
        Assert.Equal(4.0 * SampleRate, body.Runtime!.AudioClip(0)!.Left.Length);

        // Neues Tempo: nach kurzer Ruhe neu gerechnet.
        stage.Project.TempoBeatsPerMinute = 96.0;
        stage.Run(0.05);
        Thread.Sleep(350);
        stage.Run(0.05);
        Assert.True(stage.Playground.WhenAudioReady().Wait(TimeSpan.FromSeconds(30)));
        Assert.Equal(5.0 * SampleRate, body.Runtime.AudioClip(0)!.Left.Length);

        // Platz aus: Die Engine gibt den Clip frei.
        stage.Playground.ToggleSlotCommand.Execute(body.Slots[0]);
        Assert.False(body.Definition.Slots[0].IsActive);
        Assert.Null(body.Runtime.AudioClip(0));
    }

    [Fact]
    public void AudioAndNoteLoops_OnlyGoOnBodiesOfTheirKind()
    {
        using Stage stage = new(_folder);
        PlaygroundAudioLoop loop = new(writeLoop("Pad", 2.0), "Pad", 120.0, true, null, false, false, "track-violet");
        PlaygroundBodyViewModel keys = stage.Playground.AddBody(InstrumentKind.Keys)!;
        Assert.Null(stage.Playground.DropAudioLoop(keys, loop));
        Assert.Equal("Play_AudioNeedsAudioBody", stage.Status);
        Assert.False(PlaygroundViewModel.CanAcceptAudioLoop(keys));

        PlaygroundBodyViewModel audio = stage.Playground.PlaceAudioLoop(loop)!;
        Assert.True(audio.Definition.Slots[0].IsTempoEstimated);
        Assert.True(audio.Slots[0].AudioHint.Length > 0);
        Assert.True(PlaygroundViewModel.CanAcceptAudioLoop(audio));
        GeneratedLoopDefinition melodic = LoopLibrary.All.First(candidate => candidate.SourceFilePath is null && candidate.InstrumentKind == InstrumentKind.Keys);
        Assert.False(PlaygroundViewModel.CanAcceptLoop(audio, melodic));
        Assert.Null(stage.Playground.DropLoop(audio, melodic));

        // Zweiter Loop in den nächsten freien Platz; Doppelklick mit gewähltem Audio-Körper ebenso.
        PlaygroundSlotViewModel second = stage.Playground.DropAudioLoop(audio, loop)!;
        Assert.Equal(1, second.Index);
        stage.Playground.SelectedBody = audio;
        Assert.Equal(2, stage.Playground.DropAudioLoopOnSelectedBody(loop)!.Index);

        // Doppelklick mit gewähltem Instrument: neuer Audio-Körper.
        stage.Playground.SelectedBody = keys;
        PlaygroundSlotViewModel placed = stage.Playground.DropAudioLoopOnSelectedBody(loop)!;
        Assert.NotSame(audio, placed.Body);
        Assert.True(placed.Body.IsAudio);

        // Leeren entfernt auch das Audio.
        stage.Playground.ClearSlotCommand.Execute(second);
        Assert.False(second.HasLoop);
        Assert.Equal(string.Empty, second.Definition.AudioFilePath);
    }

    [Fact]
    public void SavingTheProject_CopiesPlaygroundAudioIntoTheProjectFolder()
    {
        string outside = Path.Combine(_folder, "outside");
        Directory.CreateDirectory(outside);
        string source = Path.Combine(outside, "Vocal.wav");
        LoopLibrary.WriteWave(new AudioSource(new float[480], new float[480], SampleRate), source);
        ProjectDocument project = new();
        PlaygroundBodyDefinition body = new() { InstrumentKind = InstrumentKind.Audio };
        body.EnsureSlots();
        body.Slots[0].AudioFilePath = source;
        body.Slots[0].Bars = 2;
        project.Playground.Bodies.Add(body);
        string projectPath = Path.Combine(_folder, "Song", "Song.afmix");
        Directory.CreateDirectory(Path.GetDirectoryName(projectPath)!);

        MainViewModel.CollectAudioFiles(project, projectPath, path => path);

        string stored = body.Slots[0].AudioFilePath;
        Assert.False(Path.IsPathRooted(stored));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(projectPath)!, stored)));

        // Kopie für Rückgängig behält alle Audio-Angaben.
        PlaygroundSlotDefinition clone = body.Slots[0].Clone();
        Assert.Equal(stored, clone.AudioFilePath);
        Assert.Equal(2, clone.Bars);
        Assert.True(clone.HasLoop);
    }
    [Fact]
    public void TheSequenceTab_EditsTheAudioLoop_AndTheEngineGetsTheChange()
    {
        using Stage stage = new(_folder);
        string path = writeLoop("Fläche - 120 BPM - C", 8.0);
        PlaygroundAudioLoop loop = new(path, "Fläche", 120.0, false, 0, false, false, "track-teal");
        PlaygroundBodyViewModel body = stage.Playground.PlaceAudioLoop(loop)!;
        Assert.True(stage.Playground.WhenAudioReady().Wait(TimeSpan.FromSeconds(30)));

        stage.Playground.EditSlot(body.Slots[0]);
        PlaygroundAudioSlotEditorViewModel editor = stage.Playground.Sequence.Audio;
        Assert.True(stage.Playground.Sequence.IsAudioBody);
        Assert.False(stage.Playground.Sequence.ShowsNoteTools);
        Assert.True(editor.HasAudio);
        Assert.Equal(16.0, editor.FileBeats, 3);
        Assert.Equal(PlaygroundAudioSlotEditorViewModel.PeakCount * 2, editor.Peaks.Count);
        Assert.Equal(4, body.Definition.Slots[0].Bars);
        Assert.Equal(1.0, editor.RegionLength, 3);

        editor.StartOffsetBeats = 4.1;
        Assert.Equal(4.0, body.Definition.Slots[0].StartOffsetBeats, 3);
        Assert.Equal(0.25, editor.RegionStart, 3);

        editor.GainDecibels = -6;
        Assert.Equal(-6.0, body.Definition.Slots[0].GainDecibels, 3);
        Assert.True(stage.Playground.WhenAudioReady().Wait(TimeSpan.FromSeconds(30)));
        PlaygroundAudioClip clip = body.Runtime!.AudioClip(0)!;
        Assert.InRange(clip.Gain, 0.49f, 0.52f);

        editor.SelectedStretchMode = editor.StretchModes.First(item => item.Mode == AudioStretchMode.Repitch);
        Assert.Equal(AudioStretchMode.Repitch, body.Definition.Slots[0].StretchMode);
    }

    [Fact]
    public void TheMicrophoneLooper_RecordsInThePlayArea_AndSavesIntoAFreeSlot()
    {
        using Stage stage = new(_folder);
        stage.Engine.LiveInput.Configure(1);
        PlaygroundBodyViewModel body = stage.Playground.AddAudioBody()!;
        Assert.NotNull(body);
        stage.Playground.IsActive = true;
        stage.Playground.SelectedTab = PlaygroundTab.Play;
        PlaygroundAudioLooperViewModel looper = stage.Playground.AudioLooper;
        Assert.Same(looper, stage.Playground.ActiveLooper);
        Assert.True(looper.HasInputs);
        looper.BarCount = 1;

        // Bereit: Record pulsiert, Hinweis sagt, was zu tun ist; SPEICHERN ist noch aus.
        Assert.True(looper.IsReady);
        Assert.False(looper.IsSaveHighlighted);
        Assert.Contains("Play_MicHintReady", looper.HintText, StringComparison.Ordinal);
        Assert.Contains("Play_MicSaveTarget", looper.SaveTargetText, StringComparison.Ordinal);

        // Schwelle über die Pegelanzeige (0 … 1 = −60 … 0 dB).
        looper.ThresholdLevel = 0.5;
        Assert.Equal(-30.0, looper.ThresholdDecibels, 3);
        Assert.Equal(-30.0, body.Definition.InputThresholdDecibels, 3);
        looper.ThresholdLevel = 1.0;
        Assert.Equal(-6.0, looper.ThresholdDecibels, 3);
        looper.ThresholdLevel = 0.4;

        looper.IsArmed = true;
        Assert.False(looper.IsReady);
        Assert.Contains("Play_MicHintRecording", looper.HintText, StringComparison.Ordinal);
        Assert.Equal(0, looper.TargetIndex);

        // Drei Takte lang in das Mikrofon singen (Sinus), Engine wie im Betrieb.
        float[] chunk = new float[BlockSize];
        float[] output = new float[BlockSize * 2];
        double phase = 0;
        int blocks = (int)(6.5 * SampleRate / BlockSize);
        for (int blockIndex = 0; blockIndex < blocks; blockIndex++)
        {
            for (int sampleIndex = 0; sampleIndex < chunk.Length; sampleIndex++)
            {
                chunk[sampleIndex] = 0.4f * (float)Math.Sin(phase);
                phase += 2 * Math.PI * 330 / SampleRate;
            }

            stage.Engine.LiveInput.Write(chunk, 1);
            stage.Engine.RenderInterleaved(output);
        }

        stage.Playground.RefreshLive();
        Assert.True(looper.HasAudio, "Aufnahme");
        Assert.True(looper.CanSave);
        Assert.Contains("Play_MicPosition", looper.PositionText, StringComparison.Ordinal);
        Assert.Contains(looper.Bars, bar => bar.IsRecordingNow && bar.LiveCount > 0);

        // Record aus: fertig – SPEICHERN leuchtet.
        looper.IsArmed = false;
        Assert.True(looper.IsSaveHighlighted);
        Assert.Contains("Play_MicHintDone", looper.HintText, StringComparison.Ordinal);

        stage.Playground.SaveAudioTake();
        PlaygroundSlotDefinition slot = body.Definition.Slots[0];
        Assert.True(slot.IsAudio);
        Assert.True(File.Exists(slot.AudioFilePath));
        Assert.Equal(1, slot.Bars);
        Assert.Equal(PlaygroundSlotSource.Captured, slot.Source);
        Assert.True(slot.IsActive);
        Assert.Contains("Play_MicSaved", stage.Status, StringComparison.Ordinal);
        Assert.False(looper.HasAudio);
        Assert.Equal(1, looper.TargetIndex);
    }

    [Theory]
    [InlineData(7.5, 120.0, 128.0)]
    [InlineData(2.0, 120.0, 120.0)]
    [InlineData(3.0, 90.0, 80.0)]
    [InlineData(16.0, 100.0, 120.0)]
    [InlineData(0.5, 120.0, 120.0)]
    public void WithoutATempo_TheFileBecomesWholeBars_NearThePlaygroundTempo(double seconds, double projectTempo, double expectedTempo)
        => Assert.Equal(expectedTempo, PlaygroundViewModel.FittingTempo(seconds, projectTempo), 2);

    [Fact]
    public void TheMicrophoneEntry_PutsAnEmptyAudioBodyOnTheStage_WithThePlayArea()
    {
        using Stage stage = new(_folder);
        Assert.True(PlaygroundViewModel.CanPlaceSound(InstrumentKind.Audio));
        PlaygroundBodyViewModel body = stage.Playground.AddBodyFromSound(InstrumentKind.Audio, SoundItemViewModel.MicrophoneIdentifier, string.Empty, "Mikrofon / Audio")!;
        Assert.NotNull(body);
        Assert.True(body.IsAudio);
        Assert.All(body.Definition.Slots, slot => Assert.False(slot.HasLoop));
        Assert.Same(body, stage.Playground.SelectedBody);
        Assert.Equal(PlaygroundTab.Play, stage.Playground.SelectedTab);
    }

    [Fact]
    public void AudioFilesFromExplorer_LandOnOneAudioBody_WithFittedTempoAndDrumsDetected()
    {
        using Stage stage = new(_folder);
        string groove = writeLoop("Mein Groove", 7.5);
        string pad = writeLoop("Fläche - 100 BPM - Am", 4.8);
        string text = Path.Combine(_folder, "Notizen.txt");
        File.WriteAllText(text, "kein Audio");

        PlaygroundBodyViewModel body = stage.Playground.ImportAudioFiles([text, groove, pad], pan: 0.2, depth: 0.4)!;
        Assert.NotNull(body);
        Assert.True(body.IsAudio);
        Assert.Single(stage.Playground.Bodies);
        Assert.Equal(0.2, body.Pan, 3);

        PlaygroundSlotDefinition first = body.Definition.Slots[0];
        Assert.Equal(groove, first.AudioFilePath);
        Assert.True(first.IsTempoEstimated);
        Assert.Equal(128.0, first.SourceTempoBeatsPerMinute, 2);
        Assert.Equal(4, first.Bars);
        Assert.False(first.IsLengthUncertain);
        Assert.Equal(AudioStretchMode.Rhythmic, first.StretchMode);

        PlaygroundSlotDefinition second = body.Definition.Slots[1];
        Assert.Equal(pad, second.AudioFilePath);
        Assert.False(second.IsTempoEstimated);
        Assert.Equal(100.0, second.SourceTempoBeatsPerMinute, 2);
        Assert.Equal(2, second.Bars);
        Assert.Equal(9, second.SourceKeyRootPitchClass);
        Assert.True(second.FollowsKey);

        // Auf den vorhandenen Körper: nächster freier Platz.
        Assert.Same(body, stage.Playground.ImportAudioFiles([writeLoop("Noch eins - 120 BPM", 2.0)], body));
        Assert.True(body.Definition.Slots[2].IsAudio);
        Assert.Null(stage.Playground.ImportAudioFiles([text]));
    }

    [Theory]
    [InlineData(8.4, 4, 120.0, 114.2857)]
    [InlineData(7.6, 4, 120.0, 126.3158)]
    [InlineData(4.0, 2, 120.0, 120.0)]
    [InlineData(0.0, 4, 98.0, 98.0)]
    public void ALoopIsStretchedToWholeBars(double seconds, int bars, double fileTempo, double expectedTempo)
        => Assert.Equal(expectedTempo, PlaygroundViewModel.FitToBars(seconds, bars, fileTempo), 3);

    [Fact]
    public void ADroppedAudioLoop_IsStretchedToTheNextSensibleBarLength()
    {
        using Stage stage = new(_folder);

        // 120 BPM laut Name, aber 8,4 s lang (4,2 Takte): wird auf genau 4 Takte gedehnt, ohne Hinweis.
        string path = writeLoop("Gitarre - 120 BPM", 8.4);
        PlaygroundAudioLoop loop = new(path, "Gitarre", 120.0, false, null, false, false, "track-teal");
        PlaygroundBodyViewModel body = stage.Playground.PlaceAudioLoop(loop)!;
        PlaygroundSlotDefinition slot = body.Definition.Slots[0];
        Assert.Equal(4, slot.Bars);
        Assert.Equal(114.2857, slot.SourceTempoBeatsPerMinute, 3);
        Assert.False(slot.IsLengthUncertain);
        Assert.False(slot.IsTempoEstimated);
        Assert.Equal(string.Empty, body.Slots[0].AudioHint);

        // Der Clip füllt die 4 Takte bis zum Ende (keine Stille, kein Abschneiden).
        Assert.True(stage.Playground.WhenAudioReady().Wait(TimeSpan.FromSeconds(30)));
        PlaygroundAudioClip clip = body.Runtime!.AudioClip(0)!;
        Assert.Equal(16.0, clip.LengthBeats, 3);
        int frames = clip.Left.Length;
        float tailPeak = 0f;
        for (int frameIndex = frames - (frames / 20); frameIndex < frames - 200; frameIndex++)
        {
            tailPeak = Math.Max(tailPeak, Math.Abs(clip.Left[frameIndex]));
        }

        Assert.True(tailPeak > 0.05f, $"Ende des Clips zu leise: {tailPeak}");
    }
}
