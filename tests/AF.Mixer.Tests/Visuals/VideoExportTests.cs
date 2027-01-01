using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Visualizer;
using AF.Mixer.Visuals;

namespace AF.Mixer.Tests.Visuals;

/// <summary>Song als Video: Farbumrechnung, Texteinblendung, Encoder und der ganze Weg bis zur Datei.</summary>
public sealed class VideoExportTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly VideoFormat SmallFormat = new(320, 180, 30);

    /// <summary>Schwarz, Weiß und die Grundfarben landen auf den Werten der Norm BT.709 (16 bis 235).</summary>
    [Theory]
    [InlineData(0, 0, 0, 16, 128, 128)]
    [InlineData(255, 255, 255, 235, 128, 128)]
    [InlineData(255, 0, 0, 63, 102, 240)]
    [InlineData(0, 255, 0, 173, 42, 26)]
    [InlineData(0, 0, 255, 32, 240, 118)]
    public void Nv12_FollowsTheStandard(byte red, byte green, byte blue, int luma, int blueness, int redness)
    {
        const int Width = 4;
        const int Height = 2;
        byte[] source = new byte[Width * Height * 4];
        for (int pixel = 0; pixel < Width * Height; pixel++)
        {
            (source[pixel * 4], source[(pixel * 4) + 1], source[(pixel * 4) + 2], source[(pixel * 4) + 3]) = (blue, green, red, 255);
        }

        byte[] target = new byte[Width * Height * 3 / 2];
        VideoColors.ToNv12(source, target, Width, Height);
        Assert.All(target[..8], value => Assert.InRange(value, luma - 1, luma + 1));
        Assert.InRange(target[8], blueness - 1, blueness + 1);
        Assert.InRange(target[9], redness - 1, redness + 1);
    }

    /// <summary>Jede Animation in jeder Schrift: Vor und nach ihrer Zeit bleibt das Bild unberührt, dazwischen steht der Text.</summary>
    [Fact]
    public void Text_AppearsOnlyInItsTime()
    {
        foreach (string animation in TextOverlay.Animations)
        {
            foreach (string font in TextOverlay.Fonts)
            {
                TextOverlay overlay = new() { Title = "Zeile 夜 🎵 é", Artist = "\ud800", Album = new string('W', 200), Animation = animation, Font = font, Place = "center" };
                Assert.Equal(draw(null, 0.2), draw(overlay, 0.2));
                Assert.NotEqual(draw(null, 4.0), draw(overlay, 4.0));
                Assert.Equal(draw(null, 9.5), draw(overlay, 9.5));
            }
        }

        // Das Beispiel dauert 16 Sekunden: zu kurz für zwei getrennte Einblendungen von je 8 Sekunden.
        Assert.Equal(draw(null, 14.0), draw(new TextOverlay { Title = "Titel", Moment = "startEnd" }, 14.0));
        Assert.NotEqual(draw(null, 14.0), draw(new TextOverlay { Title = "Titel", Moment = "always" }, 14.0));
    }

    /// <summary>Ohne eigenen Titel steht der Name des Songs da; ausgeschaltet oder ganz leer gibt es keine Einblendung.</summary>
    [Fact]
    public void Text_UsesTheSongName()
    {
        Assert.Null(TextOverlay.From(new VisualizerTextDefinition(), "Song"));
        Assert.Equal("Song", TextOverlay.From(new VisualizerTextDefinition { IsEnabled = true }, "Song")?.Title);
        Assert.Null(TextOverlay.From(new VisualizerTextDefinition { IsEnabled = true, Title = string.Empty }, "Song"));
        Assert.Equal("Anders", TextOverlay.From(new VisualizerTextDefinition { IsEnabled = true, Title = "Anders" }, "Song")?.Title);
    }

    /// <summary>Eine Änderung am Text führt ihn vor, gehört zum Song und übersteht Speichern und Laden.</summary>
    [Fact]
    public void TextOptions_BelongToTheProject()
    {
        using MainViewModel main = createMainViewModel();
        main.LoadProject(new ProjectDocument { Name = "Nachtfahrt" }, null);
        VisualizerTextViewModel text = main.Visualizer.TextOptions;
        VisualFrameRequest request = new();
        main.Visualizer.Fill(request);
        Assert.Null(request.Overlay);

        text.IsEnabled = true;
        text.Artist = "Heiko";
        text.Animation = text.Animations.Single(choice => choice.Identifier == "neon");
        text.Colors[2].IsSelected = true;
        main.Visualizer.Fill(request);
        Assert.Equal("Nachtfahrt", request.Overlay?.Title);
        Assert.Equal("neon", request.Overlay?.Animation);
        Assert.Equal(1, request.Overlay?.ColorIndex);
        Assert.NotNull(request.OverlayPreviewTime);
        Assert.True(main.HasUnsavedChanges);

        ProjectDocument restored = ProjectSerializer.FromJson(ProjectSerializer.ToJson(main.Project));
        Assert.Equal("Heiko", restored.Visualizer.Text.Artist);
        Assert.Null(restored.Visualizer.Text.Title);

        // Eine Liste, die sich leert (Sprachwechsel), darf die Auswahl nicht löschen.
        text.Font = null;
        Assert.Equal("modern", text.Font?.Identifier);
    }

    /// <summary>Bild für Bild: Anzahl, Ende in Schwarz, Ziel erst am Schluss, nichts bleibt liegen.</summary>
    [Fact]
    public async Task Export_WritesEveryPicture()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = createSong();
        RecordingEncoder encoder = new();
        main.VideoEncoder = encoder;
        string target = Path.Combine(folder.Path, "Song.mp4");
        await main.RunVideoExportAsync(target, SmallFormat, usesGraphicsCard: false);
        Assert.False(main.IsExporting);
        Assert.True(File.Exists(target), main.StatusText);
        Assert.Equal([target], Directory.GetFiles(folder.Path));
        Assert.Equal((long)Math.Ceiling(encoder.SoundSeconds * 30.0), encoder.PictureCount);
        Assert.True(encoder.BrightestStart > 60, "Der Anfang ist dunkel.");
        Assert.True(encoder.BrightestEnd < 40, "Das Ende blendet nicht aus.");
    }

    /// <summary>Ein Ausschnitt ist kürzer als der Song; ohne Ausblenden bleibt das letzte Bild hell.</summary>
    [Fact]
    public async Task Export_CanTakeTheLoop()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = createSong();
        main.Project.LoopStartBeat = 1.0;
        main.Project.LoopEndBeat = 2.0;
        RecordingEncoder encoder = new();
        main.VideoEncoder = encoder;
        await main.RunVideoExportAsync(Path.Combine(folder.Path, "Ganz.mp4"), SmallFormat, usesGraphicsCard: false);
        double whole = encoder.SoundSeconds;

        main.ShowVideoExportCommand.Execute(null);
        Assert.True(main.IsVisualizerActive);
        Assert.True(main.Visualizer.IsVideoTabOpen);
        main.Visualizer.VideoRange = main.Visualizer.VideoRanges.Single(range => range.Key == "loop");
        main.Visualizer.FadesOutVideo = false;
        encoder = new RecordingEncoder();
        main.VideoEncoder = encoder;
        await main.RunVideoExportAsync(Path.Combine(folder.Path, "Schleife.mp4"), SmallFormat, usesGraphicsCard: false);
        Assert.InRange(whole - encoder.SoundSeconds, 0.5, 3.0);
        Assert.True(encoder.BrightestEnd > 60);

        // Ein anderes Projekt beginnt wieder mit dem ganzen Song.
        main.LoadProject(createProject(), null);
        main.RefreshFromEngine();
        Assert.Equal("song", main.Visualizer.VideoRange?.Key);
    }

    /// <summary>Die Breite des Einstellbereichs bleibt in ihren Grenzen; die Reiter schließen einander aus.</summary>
    [Fact]
    public void Panel_RemembersItsWidth()
    {
        using MainViewModel main = createMainViewModel();
        VisualizerViewModel visualizer = main.Visualizer;
        Assert.Equal(VisualizerViewModel.DefaultPanelWidth, visualizer.PanelWidth);
        visualizer.PanelWidth = 420.0;
        Assert.Equal(420.0, main.AppSettings.VisualizerPanelWidth);
        visualizer.PanelWidth = 9_000.0;
        Assert.Equal(VisualizerViewModel.MaximumPanelWidth, visualizer.PanelWidth);
        visualizer.PanelWidth = double.NaN;
        Assert.Equal(VisualizerViewModel.DefaultPanelWidth, visualizer.PanelWidth);

        Assert.True(visualizer.IsStyleTabOpen);
        visualizer.PanelTab = VisualizerPanelTab.Text;
        Assert.True(visualizer.IsTextTabOpen);
        Assert.False(visualizer.IsStyleTabOpen || visualizer.IsVideoTabOpen);
    }

    /// <summary>Ein Ausschnitt zeigt den Text an seinem eigenen Anfang.</summary>
    [Fact]
    public void Text_StartsWithTheClip()
    {
        TextOverlay overlay = new() { Title = "Titel" };
        Assert.NotEqual(draw(null, 11.0), draw(overlay, 11.0, clipStart: 8.0));
        Assert.Equal(draw(null, 4.0), draw(overlay, 4.0, clipStart: 8.0));
    }

    /// <summary>Ein Abbruch lässt eine frühere Datei unberührt und räumt auf; ein Fehler des Encoders erscheint als Meldung.</summary>
    [Fact]
    public async Task Export_KeepsTheOldFileWhenItFails()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = createSong();
        string target = Path.Combine(folder.Path, "Song.mp4");
        await File.WriteAllTextAsync(target, "alt");
        main.VideoEncoder = new RecordingEncoder { OnPicture = index => cancelAt(main, index) };
        await main.RunVideoExportAsync(target, SmallFormat, usesGraphicsCard: false);
        Assert.Equal("alt", await File.ReadAllTextAsync(target));

        main.VideoEncoder = new RecordingEncoder { OnPicture = index => throw new IOException("Platte voll") };
        await main.RunVideoExportAsync(target, SmallFormat, usesGraphicsCard: false);
        Assert.Contains("Platte voll", main.StatusText, StringComparison.Ordinal);
        Assert.Equal("alt", await File.ReadAllTextAsync(target));
        Assert.Single(Directory.GetFiles(folder.Path));
        Assert.False(main.IsExporting);

        static void cancelAt(MainViewModel main, long index)
        {
            if (index == 5)
            {
                main.CancelExportCommand.Execute(null);
            }
        }
    }

    /// <summary>Mit den Encodern dieses Rechners (Windows, macOS, ffmpeg) entsteht eine echte MP4-Datei mit Bild und Ton.</summary>
    [Fact]
    public void Encoders_WriteAnMp4()
    {
        List<IVideoEncoder> encoders = [new MediaFoundationVideoEncoder(), new AvFoundationVideoEncoder()];
        if (FfmpegAudioEncoder.FindExecutable(null) is string executablePath)
        {
            encoders.Add(new FfmpegVideoEncoder(executablePath));
        }

        foreach (IVideoEncoder encoder in encoders.Where(encoder => encoder.IsAvailable))
        {
            using TemporaryFolder folder = new();
            ProjectDocument project = createProject();
            project.Visualizer.StyleIdentifier = "pixel";
            string target = Path.Combine(folder.Path, encoder.Name + ".mp4");
            TimeSpan duration = VisualizerVideoExporter.Export(project, new VideoExportRequest(target, new VideoFormat(1_280, 720, 30)), encoder, usesGraphicsCard: false, null, null, CancellationToken.None);
            Assert.True(duration > TimeSpan.FromSeconds(2.0));
            byte[] content = File.ReadAllBytes(target);
            Assert.True(content.Length > 50_000, encoder.Name + ": " + content.Length);
            output.WriteLine($"{encoder.Name}: {content.Length} Bytes, {duration.TotalSeconds:0.0} s");
            string text = System.Text.Encoding.Latin1.GetString(content);
            Assert.Equal("ftyp", text.Substring(4, 4));
            Assert.Contains("avc1", text, StringComparison.Ordinal);
            Assert.Contains("mp4a", text, StringComparison.Ordinal);
        }
    }

    private static byte[] draw(TextOverlay? overlay, double time, double clipStart = 0.0)
    {
        byte[] pixels = new byte[320 * 180 * 4];
        using VisualSurface surface = new(usesGraphicsCard: false, processorCount: 1);
        VisualStyle style = VisualStyle.Find("pixel");
        VisualScene scene = VisualSamples.CreateScene(style, VisualPalette.All[0], time);
        scene.Overlay = overlay;
        scene.OverlayStart = clipStart;
        surface.Render(style, scene, 320, 180, pixels);
        return pixels;
    }

    private static ProjectDocument createProject()
    {
        ProjectDocument project = new() { Name = "Kurz" };
        TrackDefinition track = new() { Name = "Melodie", InstrumentKind = InstrumentKind.MonoSynth };
        track.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { LengthBeats = 3, NoteNumber = 60, Velocity = 0.9 }] });
        project.Tracks.Add(track);
        return project;
    }

    private static MainViewModel createSong()
    {
        MainViewModel main = createMainViewModel();
        ProjectDocument project = createProject();
        project.Visualizer.StyleIdentifier = "pixel";
        main.LoadProject(project, null);
        return main;
    }

    private static MainViewModel createMainViewModel()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        return main;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder() => Directory.CreateDirectory(Path);

        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-test-" + Guid.NewGuid().ToString("N"));

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    /// <summary>Zählt die Bilder, statt sie zu komprimieren.</summary>
    private sealed class RecordingEncoder : IVideoEncoder, IVideoWriter
    {
        private string _path = string.Empty;

        public string Name => "Test";

        public bool IsAvailable => true;

        public Action<long>? OnPicture { get; init; }

        public long PictureCount { get; private set; }

        public double SoundSeconds { get; private set; }

        public int BrightestStart { get; private set; }

        public int BrightestEnd { get; private set; }

        public IVideoWriter Create(string outputFilePath, string waveFilePath, VideoFormat format)
        {
            _path = outputFilePath;
            File.WriteAllText(_path, "halb");
            using ExportedWaveReader sound = new(waveFilePath);
            SoundSeconds = sound.FrameCount / (double)sound.SampleRate;
            return this;
        }

        public void WriteFrame(ReadOnlySpan<byte> picture)
        {
            OnPicture?.Invoke(PictureCount);
            int brightest = 0;
            foreach (byte value in picture[..(320 * 180)])
            {
                brightest = Math.Max(brightest, value);
            }

            BrightestStart = PictureCount == 0 ? brightest : BrightestStart;
            BrightestEnd = brightest;
            PictureCount++;
        }

        public void Complete() => File.WriteAllText(_path, "fertig");

        public void Dispose()
        {
        }
    }
}
