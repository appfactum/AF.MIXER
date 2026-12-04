using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.PluginHost.Ara;
using AF.Mixer.PluginInterop;
using AF.Mixer.Plugins;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>ARA: Clip an ein Plugin binden, Ergebnis abspielen, Stand speichern – mit einer nachgestellten Sitzung.</summary>
public sealed class AraEditTests
{
    private const int SampleRate = 48_000;

    private static readonly PluginDescription Plugin = new()
    {
        Format = PluginFormat.Vst3,
        ClassId = "0123456789ABCDEF0123456789ABCDEF",
        Name = "Tonwerk",
        Ara = new AraFactoryInfo { LowestGeneration = 2, HighestGeneration = 4, PluginName = "Tonwerk" },
    };

    // Stellt ein ARA-Plugin nach: Das „Ergebnis“ ist die Aufnahme, leiser gemacht um den Faktor Gain.
    private sealed class FakeAraSession(AraOpenParameters parameters) : IAraSession
    {
        public AraOpenParameters Parameters { get; } = parameters;

        public float Gain { get; set; } = 0.5f;

        public bool IsDisposed { get; private set; }

        public int EditorOpenCount { get; private set; }

        public bool IsRunning => !IsDisposed;

        public bool IsArchiveRestored => true;

        public string LastError => string.Empty;

        public event Action? Changed;

        public event Action<int, double>? AnalysisProgress;

        public event Action<string, double>? TransportRequested;

        public event Action? EditorClosed;

        public event Action<bool>? ResponsivenessChanged;

        public void RaiseResponsiveness(bool isAnswering) => ResponsivenessChanged?.Invoke(isAnswering);

        public event Action? Closed;

        public bool OpenEditor(string title)
        {
            EditorOpenCount++;
            EditorWindowHandle = 4711;
            return true;
        }

        public void CloseEditor()
        {
            EditorWindowHandle = IntPtr.Zero;
            EditorClosed?.Invoke();
        }

        public IntPtr EditorWindowHandle { get; private set; }

        public (IntPtr Parent, int Width, int Height) Embedded { get; private set; }

        public bool EmbedEditor(IntPtr parentWindow, int width, int height)
        {
            Embedded = (parentWindow, width, height);
            return true;
        }

        public bool IsLive => Parameters.LiveMaximumFrames > 0;

        public List<PluginTransport> LiveBlocks { get; } = [];

        public void ProcessLive(Span<float> left, Span<float> right, in PluginTransport transport)
        {
            LiveBlocks.Add(transport);
            left[0] += 0.25f;
        }

        public (byte[] Archive, string ArchiveId)? Store() => ([1, 2, (byte)(Gain * 100)], "tonwerk.archive");

        public (float[] Left, float[] Right)? Render()
            => ([.. Parameters.Left.Select(sample => sample * Gain)], [.. Parameters.Right.Select(sample => sample * Gain)]);

        public void Edit(float gain)
        {
            Gain = gain;
            Changed?.Invoke();
        }

        public void Ask(string kind, double seconds) => TransportRequested?.Invoke(kind, seconds);

        public void Report(int state, double value) => AnalysisProgress?.Invoke(state, value);

        public void Crash() => Closed?.Invoke();

        public void Dispose() => IsDisposed = true;
    }

    private static string WriteTone()
    {
        float[] samples = [.. Enumerable.Range(0, 2 * SampleRate).Select(index => (float)(0.4 * Math.Sin(2.0 * Math.PI * 330.0 * index / SampleRate)))];
        string path = Path.Combine(Path.GetTempPath(), "afmixer-ara-" + Guid.NewGuid().ToString("N") + ".wav");
        LoopLibrary.WriteWave(new AudioSource(samples, (float[])samples.Clone(), SampleRate), path);
        return path;
    }

    private static (MainViewModel Main, ClipViewModel Clip, List<FakeAraSession> Sessions, string Path) Open()
    {
        string path = WriteTone();
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Project.TempoBeatsPerMinute = 120.0;
        List<FakeAraSession> sessions = [];
        main.AraSessionFactory = parameters =>
        {
            FakeAraSession session = new(parameters);
            sessions.Add(session);
            return session;
        };
        main.AraPluginsOverride = [Plugin];
        ClipViewModel clip = main.InsertAudioLoop("Stimme", path, 120.0, 4.0, string.Empty, newTrack: true)!;
        main.Arrangement.SelectClip(clip);
        return (main, clip, sessions, path);
    }

    private static AudioTakeDefinition Take(MainViewModel main) => main.Arrangement.SelectedClip!.Definition.Audio!.ActiveTake!;

    [Fact]
    public void StructSizes_MatchTheAraHeader()
    {
        // Packung 1 auf x64: Größen aus ARAInterface.h nachgerechnet.
        IReadOnlyDictionary<string, int> sizes = AraLayout.Sizes;
        Assert.Equal(20, sizes["ARAInterfaceConfiguration"]);
        Assert.Equal(88, sizes["ARADocumentControllerHostInstance"]);
        Assert.Equal(24, sizes["ARADocumentControllerInstance"]);
        Assert.Equal(16, sizes["ARADocumentProperties"]);
        Assert.Equal(28, sizes["ARAMusicalContextProperties"]);
        Assert.Equal(36, sizes["ARARegionSequenceProperties"]);
        Assert.Equal(60, sizes["ARAAudioSourceProperties"]);
        Assert.Equal(24, sizes["ARAAudioModificationProperties"]);
        Assert.Equal(76, sizes["ARAPlaybackRegionProperties"]);
        Assert.Equal(72, sizes["ARAPlugInExtensionInstance"]);
        Assert.Equal(48, sizes["ARAViewSelection"]);
        Assert.Equal(16, sizes["ARAContentTempoEntry"]);
        Assert.Equal(16, sizes["ARAContentBarSignature"]);
    }

    [Fact]
    public async Task Binding_OpensTheEditor_AndAChangeIsRenderedAndPlayed()
    {
        (MainViewModel main, _, List<FakeAraSession> sessions, string path) = Open();
        using MainViewModel disposable = main;
        List<string> created = [];
        try
        {
            Assert.False(main.AudioEditor.IsAraBound);
            Assert.True(main.AudioEditor.CanChooseAraPlugin);
            Assert.Equal("Tonwerk", main.AudioEditor.AraPluginNames[0]);
            Assert.True(main.AudioEditor.EditWithAraCommand.CanExecute(null));

            main.AudioEditor.EditWithAraCommand.Execute(null);
            Assert.True(await main.AudioEditor.AraTask);
            FakeAraSession session = Assert.Single(sessions);
            Assert.Equal(1, session.EditorOpenCount);
            Assert.Equal(2 * SampleRate, session.Parameters.Left.Length);
            Assert.Equal(SampleRate, session.Parameters.SampleRate);
            Assert.Equal(120.0, session.Parameters.Tempo);
            Assert.Empty(session.Parameters.Archive);
            AraTakeEdit ara = Take(main).Ara!;
            Assert.Equal(Plugin.Key, ara.PluginKey);
            Assert.Equal(ara.SourceKey, session.Parameters.PersistentKey);
            Assert.True(main.AudioEditor.IsAraBound);
            Assert.False(main.AudioEditor.CanChooseAraPlugin);
            // Noch nichts geändert: es spielt die Aufnahme.
            Assert.Equal(path, Take(main).PlaybackPath(main.ResolveAudioPath));

            // Änderung im Plugin: Ergebnis wird gerechnet und spielt an Stelle der Aufnahme.
            session.Edit(0.5f);
            await main.AraRenderTask;
            ara = Take(main).Ara!;
            string first = ara.RenderedFilePath;
            created.Add(first);
            Assert.True(File.Exists(first));
            Assert.Equal(first, Take(main).PlaybackPath(main.ResolveAudioPath));
            Assert.Equal(Convert.ToBase64String([1, 2, 50]), ara.Archive);
            Assert.Equal("tonwerk.archive", ara.ArchiveId);
            AudioSource result = AudioSourceCache.Decode(first);
            Assert.Equal(2 * SampleRate, result.FrameCount);
            Assert.InRange(result.Left.Max(), 0.19f, 0.21f);
            // Die Aufnahme selbst bleibt, wie sie war.
            Assert.InRange(AudioSourceCache.Decode(path).Left.Max(), 0.39f, 0.41f);
            Assert.True(main.AudioEditor.WriteCommand.CanExecute(null));

            // Nächste Änderung: neue Datei, die alte wird entfernt. Der Editor wird nicht noch einmal gestartet.
            session.Edit(0.25f);
            await main.AraRenderTask;
            string second = Take(main).Ara!.RenderedFilePath;
            created.Add(second);
            Assert.NotEqual(first, second);

            // Unter Windows kann die alte Datei noch kurz belegt sein; dann wird sie im Hintergrund gelöscht.
            for (int wait = 0; wait < 100 && File.Exists(first); wait++)
            {
                await Task.Delay(50);
            }

            Assert.False(File.Exists(first));
            Assert.InRange(AudioSourceCache.Decode(second).Left.Max(), 0.09f, 0.11f);
            main.AudioEditor.EditWithAraCommand.Execute(null);
            Assert.True(await main.AudioEditor.AraTask);
            Assert.Single(sessions);
            Assert.Equal(2, session.EditorOpenCount);

            // Editor schließen ohne weitere Änderung: nichts wird neu gerechnet. „Neu rechnen“ rechnet auf Wunsch.
            session.CloseEditor();
            await main.AraRenderTask;
            Assert.Equal(second, Take(main).Ara!.RenderedFilePath);
            Assert.True(main.AudioEditor.RefreshAraCommand.CanExecute(null));
            session.Gain = 0.75f;
            main.AudioEditor.RefreshAraCommand.Execute(null);
            await main.AraRenderTask;
            string third = Take(main).Ara!.RenderedFilePath;
            created.Add(third);
            Assert.InRange(AudioSourceCache.Decode(third).Left.Max(), 0.29f, 0.31f);
            // Schließen nach einer nicht gemeldeten Änderung: wird bemerkt und gerechnet.
            session.Gain = 0.5f;
            session.CloseEditor();
            await main.AraRenderTask;
            second = Take(main).Ara!.RenderedFilePath;
            created.Add(second);
            Assert.NotEqual(third, second);

            // Fehlt das Ergebnis (z. B. von Hand gelöscht), spielt wieder die Aufnahme.
            AudioTakeDefinition copy = Take(main).Clone();
            Assert.Equal(second, copy.Ara!.RenderedFilePath);
            copy.Ara.RenderedFilePath = Path.Combine(Path.GetTempPath(), "gibt-es-nicht.wav");
            Assert.Equal(path, copy.PlaybackPath(main.ResolveAudioPath));
        }
        finally
        {
            TestFiles.DeleteFile(path);
            created.ForEach(TestFiles.DeleteFile);
        }
    }

    [Fact]
    public async Task Removing_IsUndoable_AndReopeningRestoresTheSavedState()
    {
        (MainViewModel main, _, List<FakeAraSession> sessions, string path) = Open();
        using MainViewModel disposable = main;
        string? rendered = null;
        try
        {
            Assert.True(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!, Plugin));
            sessions[0].Edit(0.5f);
            await main.AraRenderTask;
            rendered = Take(main).Ara!.RenderedFilePath;

            // Lösen: es spielt die Aufnahme, die Sitzung endet.
            main.AudioEditor.RemoveAraCommand.Execute(null);
            Assert.Null(Take(main).Ara);
            Assert.True(sessions[0].IsDisposed);
            Assert.Equal(path, Take(main).PlaybackPath(main.ResolveAudioPath));

            // Rückgängig: wieder gebunden, das Ergebnis spielt wieder.
            main.UndoCommand.Execute(null);
            Assert.NotNull(Take(main).Ara);
            Assert.Equal(rendered, Take(main).PlaybackPath(main.ResolveAudioPath));

            // Editor erneut öffnen (ohne Plugin anzugeben): neue Sitzung mit dem gespeicherten Stand.
            Assert.True(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!));
            Assert.Equal(2, sessions.Count);
            Assert.Equal(new byte[] { 1, 2, 50 }.Length, sessions[1].Parameters.Archive.Length);
            Assert.Equal(50, sessions[1].Parameters.Archive[2]);
            Assert.Equal(sessions[0].Parameters.PersistentKey, sessions[1].Parameters.PersistentKey);

            // Absturz des Plugins: Sitzung weg, Ergebnis spielt weiter; erneutes Öffnen startet neu.
            sessions[1].Crash();
            Assert.Equal(rendered, Take(main).PlaybackPath(main.ResolveAudioPath));
            Assert.True(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!));
            Assert.Equal(3, sessions.Count);

            // Projekt speichern und laden: Bindung, Stand und Ergebnis bleiben.
            string projectPath = Path.Combine(Path.GetTempPath(), "afmixer-ara-" + Guid.NewGuid().ToString("N") + ".afmix");
            try
            {
                await ProjectSerializer.SaveAsync(main.Project, projectPath);
                ProjectDocument loaded = await ProjectSerializer.LoadAsync(projectPath);
                AraTakeEdit saved = loaded.Tracks.SelectMany(track => track.Clips).Select(clip => clip.Audio?.ActiveTake?.Ara).Single(ara => ara is not null)!;
                Assert.Equal(Plugin.Key, saved.PluginKey);
                Assert.Equal("Tonwerk", saved.PluginName);
                Assert.Equal(Convert.ToBase64String([1, 2, 50]), saved.Archive);
                Assert.Equal(rendered, saved.RenderedFilePath);
            }
            finally
            {
                TestFiles.DeleteFile(projectPath);
            }
        }
        finally
        {
            // Die Wellenform des Ergebnisses wird im Hintergrund geladen: Unter Windows ist die Datei so lange belegt.
            TestFiles.DeleteFile(path);
            if (rendered is not null)
            {
                TestFiles.DeleteFile(rendered);
            }
        }
    }

    [Fact]
    public async Task PluginRequests_DriveTheTransport_AndStatusFollows()
    {
        (MainViewModel main, _, List<FakeAraSession> sessions, string path) = Open();
        using MainViewModel disposable = main;
        try
        {
            Assert.True(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!, Plugin));
            FakeAraSession session = sessions[0];
            string idle = main.AudioEditor.AraStatusText;
            session.Report(1, 0.4);
            Assert.NotEqual(idle, main.AudioEditor.AraStatusText);
            session.Report(2, 1.0);
            Assert.Equal(idle, main.AudioEditor.AraStatusText);

            // Bitten des Plugins um Sprung und Stopp werden angenommen (ohne laufende Wiedergabe ändert sich nichts).
            session.Ask("position", 1.0);
            session.Ask("stop", 0.0);
            Assert.False(main.IsPlaying);

            // Ohne Plugin in der Liste und ohne Angabe lässt sich ein ungebundener Clip nicht binden.
            main.AudioEditor.RemoveAraCommand.Execute(null);
            main.AraPluginsOverride = [];
            Assert.False(main.AudioEditor.EditWithAraCommand.CanExecute(null));
            Assert.False(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!));
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task EditorInDock_IsALayer_AndCanBeSwitchedOff()
    {
        (MainViewModel main, _, List<FakeAraSession> sessions, string path) = Open();
        using MainViewModel disposable = main;
        try
        {
            AF.Mixer.ViewModels.Recording.AudioEditorViewModel editor = main.AudioEditor;
            // Voreinstellung: im Dock. Ohne Bindung gibt es die Ebene „Plugin“ nicht.
            main.IsAraEditorInDock = true;
            Assert.True(editor.IsAraEditorInDock);
            Assert.False(editor.ShowPluginLayer);
            editor.Layer = AF.Mixer.ViewModels.Recording.AudioEditorLayer.Plugin;
            Assert.False(editor.IsPluginLayer);

            // Binden: Die Ebene „Plugin“ wird gewählt; sobald der Editor offen ist, steht er an Stelle der Wellenform.
            editor.EditWithAraCommand.Execute(null);
            Assert.True(editor.IsPluginLayer);
            Assert.True(await editor.AraTask);
            FakeAraSession session = Assert.Single(sessions);
            Assert.True(editor.ShowPluginLayer);
            Assert.True(editor.IsAraEditorOpen);
            Assert.True(editor.IsAraDockVisible);
            Assert.Equal(new IntPtr(4711), editor.AraEditorWindowHandle);
            Assert.True(editor.EmbedAraEditor(new IntPtr(99), 800, 300));
            Assert.Equal((new IntPtr(99), 800, 300), session.Embedded);

            // Andere Ebene: Wellenform wieder da, Editor bleibt offen. Zurück zur Ebene „Plugin“: kein zweites Öffnen.
            editor.Layer = AF.Mixer.ViewModels.Recording.AudioEditorLayer.Level;
            Assert.False(editor.IsAraDockVisible);
            Assert.True(editor.IsAraEditorOpen);
            editor.Layer = AF.Mixer.ViewModels.Recording.AudioEditorLayer.Plugin;
            Assert.True(editor.IsAraDockVisible);
            Assert.Equal(1, session.EditorOpenCount);

            // „Editor schließen“: zurück zur Wellenform.
            Assert.True(editor.CloseAraEditorCommand.CanExecute(null));
            editor.CloseAraEditorCommand.Execute(null);
            await main.AraRenderTask;
            Assert.False(editor.IsAraEditorOpen);
            Assert.False(editor.IsPluginLayer);
            Assert.False(editor.CloseAraEditorCommand.CanExecute(null));

            // Ebene „Plugin“ wählen öffnet den Editor wieder.
            editor.Layer = AF.Mixer.ViewModels.Recording.AudioEditorLayer.Plugin;
            Assert.True(await editor.AraTask);
            Assert.True(editor.IsAraDockVisible);
            Assert.Equal(2, session.EditorOpenCount);

            // Ausschalten: offener Editor wird geschlossen, die Ebene verschwindet; Öffnen bleibt bei der Wellenform.
            editor.IsAraEditorInDock = false;
            Assert.False(main.IsAraEditorInDock);
            Assert.False(editor.ShowPluginLayer);
            Assert.False(editor.IsPluginLayer);
            Assert.False(editor.IsAraEditorOpen);
            editor.EditWithAraCommand.Execute(null);
            Assert.True(await editor.AraTask);
            Assert.True(editor.IsAraEditorOpen);
            Assert.False(editor.IsAraDockVisible);
            Assert.False(editor.IsPluginLayer);
            main.IsAraEditorInDock = true;
        }
        finally
        {
            main.IsAraEditorInDock = true;
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void Monitor_GivesThePluginThePositionInsideTheRecording()
    {
        float[] silence = new float[16];
        FakeAraSession session = new(new AraOpenParameters(Plugin, silence, silence, SampleRate, "x", "k", 120.0, 4, 4, []) { LiveSampleRate = SampleRate, LiveMaximumFrames = 256 });
        AraMonitorSource monitor = new(session);
        float[] left = new float[256];
        float[] right = new float[256];

        // Clip ab Schlag 8, 4 Schläge lang; die Aufnahme läuft darin von Sekunde 1,0 bis 3,0 (also gedehnt: 2 s auf 4 Schläge bei 120 BPM wären 2 s – hier gleichmäßig).
        monitor.SetMapping(8.0, 4.0, [1.0, 1.5, 2.0, 2.5, 3.0]);
        Assert.Null(monitor.FileSecondsAt(7.9));
        Assert.Equal(1.0, monitor.FileSecondsAt(8.0)!.Value, 9);
        Assert.Equal(2.25, monitor.FileSecondsAt(10.5)!.Value, 9);
        Assert.Null(monitor.FileSecondsAt(12.0));

        // Wiedergabe bei Schlag 10 (120 BPM: 0,5 s je Schlag → Sample 5 s · 48000): Stelle 2,0 s in der Aufnahme.
        // Das Plugin bekommt die Stelle, aber nie „läuft“ (den Clip spielt AF.MIXER selbst).
        AF.Mixer.Engine.Graph.ProcessContext playing = new(SampleRate, 256, (long)(10 * 0.5 * SampleRate), 120.0, true);
        monitor.Render(left, right, in playing);
        PluginTransport transport = Assert.Single(session.LiveBlocks);
        Assert.False(transport.IsPlaying);
        Assert.Equal(2L * SampleRate, transport.TimelineSample);
        Assert.Equal(120.0, transport.Tempo);
        // Was das Plugin hören lässt, landet auf dem Ausgang.
        Assert.Equal(0.25f, left[0]);

        // Außerhalb des Clips: Das Plugin bleibt an der letzten Stelle stehen.
        AF.Mixer.Engine.Graph.ProcessContext outside = new(SampleRate, 256, (long)(20 * 0.5 * SampleRate), 120.0, true);
        monitor.Render(left, right, in outside);
        Assert.False(session.LiveBlocks[1].IsPlaying);
        Assert.Equal(2L * SampleRate, session.LiveBlocks[1].TimelineSample);

        // Angehalten im Clip: Die Stelle folgt der Abspielposition, ohne zu laufen.
        AF.Mixer.Engine.Graph.ProcessContext stopped = new(SampleRate, 256, (long)(9 * 0.5 * SampleRate), 120.0, false);
        monitor.Render(left, right, in stopped);
        Assert.False(session.LiveBlocks[2].IsPlaying);
        Assert.Equal((long)(1.5 * SampleRate), session.LiveBlocks[2].TimelineSample);

        // Laufende Wiedergabe: Die Stelle wird nur etwa alle 40 ms erneuert (1920 Samples = 7,5 Blöcke), nicht je Block.
        int before = session.LiveBlocks.Count;
        long start = (long)(8.5 * 0.5 * SampleRate);
        for (int block = 0; block < 16; block++)
        {
            AF.Mixer.Engine.Graph.ProcessContext running = new(SampleRate, 256, start + (block * 256L), 120.0, true);
            monitor.Render(left, right, in running);
        }

        List<long> positions = [.. session.LiveBlocks.Skip(before).Select(block => block.TimelineSample)];
        Assert.Equal(16, positions.Count);
        Assert.Equal(2, positions.Distinct().Count());
        Assert.Equal(positions[0], positions[7]);
        Assert.InRange(positions[8] - positions[0], (8 * 256) - 2, (8 * 256) + 2);

        // Ein Sprung (Schleife) geht sofort durch.
        AF.Mixer.Engine.Graph.ProcessContext jumped = new(SampleRate, 256, (long)(11 * 0.5 * SampleRate), 120.0, true);
        monitor.Render(left, right, in jumped);
        Assert.Equal((long)(2.5 * SampleRate), session.LiveBlocks[^1].TimelineSample);

        // Ohne bekannte Lage (z. B. rückwärts gespielter Clip) läuft nichts.
        monitor.SetMapping(0.0, 0.0, []);
        Assert.Null(monitor.FileSecondsAt(9.0));
    }

    [Fact]
    public async Task RealtimeSwitch_EndsThePlugin_AndTheNextStartUsesTheNewMode()
    {
        (MainViewModel main, _, List<FakeAraSession> sessions, string path) = Open();
        using MainViewModel disposable = main;
        try
        {
            main.IsAraRealtime = true;
            main.IsAraEditorInDock = false;
            Assert.True(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!, Plugin));
            Assert.Single(sessions);
            Assert.True(main.AudioEditor.IsAraEditorOpen);

            // Ausschalten: das laufende Plugin endet, die Bindung bleibt; der nächste Start läuft ohne Echtzeit.
            main.AudioEditor.IsAraRealtime = false;
            Assert.False(main.IsAraRealtime);
            Assert.True(sessions[0].IsDisposed);
            Assert.True(main.AudioEditor.IsAraBound);
            Assert.False(main.AudioEditor.IsAraEditorOpen);
            Assert.True(await main.OpenAraEditorAsync(main.Arrangement.SelectedClip!));
            Assert.Equal(2, sessions.Count);
            Assert.Equal(0, sessions[1].Parameters.LiveMaximumFrames);
            Assert.False(sessions[1].IsLive);
        }
        finally
        {
            main.IsAraRealtime = true;
            main.IsAraEditorInDock = true;
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task HangingPlugin_IsShown_AndCanBeRestartedWithoutLosingTheEdit()
    {
        (MainViewModel main, _, List<FakeAraSession> sessions, string path) = Open();
        using MainViewModel disposable = main;
        try
        {
            main.IsAraEditorInDock = false;
            ClipViewModel clip = main.Arrangement.SelectedClip!;
            Assert.True(await main.OpenAraEditorAsync(clip, Plugin));
            Assert.True(main.AudioEditor.RestartAraCommand.CanExecute(null));

            // Das Plugin antwortet nicht mehr: Hinweis im Status; antwortet es wieder, verschwindet er.
            sessions[0].RaiseResponsiveness(false);
            Assert.Equal("AudioEditor_AraNotResponding", main.AraStatusText(clip));
            sessions[0].RaiseResponsiveness(true);
            Assert.NotEqual("AudioEditor_AraNotResponding", main.AraStatusText(clip));

            // Neu starten: Prozess endet, Bindung bleibt, „Editor öffnen“ startet eine neue Sitzung.
            sessions[0].RaiseResponsiveness(false);
            main.AudioEditor.RestartAraCommand.Execute(null);
            Assert.True(sessions[0].IsDisposed);
            Assert.True(main.AudioEditor.IsAraBound);
            Assert.NotEqual("AudioEditor_AraNotResponding", main.AraStatusText(clip));
            Assert.False(main.AudioEditor.RestartAraCommand.CanExecute(null));
            Assert.True(await main.OpenAraEditorAsync(clip));
            Assert.Equal(2, sessions.Count);
        }
        finally
        {
            main.IsAraEditorInDock = true;
            TestFiles.DeleteFile(path);
        }
    }
}
