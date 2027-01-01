using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.Visuals;
using AF.Mixer.Visuals.Styles;

namespace AF.Mixer.Tests.Visuals;

/// <summary>Visualizer: Zeitleiste, Klangmessung, Bilder, Zeichen-Thread und Bedienung.</summary>
public sealed class VisualizerTests
{
    private const int PictureWidth = 320;
    private const int PictureHeight = 180;

    /// <summary>Gezeigt wird, was klingt: Swing, Wirbel, Clipgrenzen, Stumm und Solo wie bei der Wiedergabe.</summary>
    [Fact]
    public void Song_ContainsWhatIsAudible()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        TrackDefinition lead = track(InstrumentKind.MonoSynth, new NoteDefinition { StartBeat = 1, LengthBeats = 2, NoteNumber = 60, Velocity = 0.5 },
            new NoteDefinition { StartBeat = 3, LengthBeats = 4, NoteNumber = 64, Velocity = 1 }, new NoteDefinition { StartBeat = 5, LengthBeats = 1, NoteNumber = 65, Velocity = 1 },
            new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 67, Velocity = 1, IsMuted = true });
        TrackDefinition drums = track(InstrumentKind.Pads, new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 36, Velocity = 1, Repeats = 2 },
            new NoteDefinition { StartBeat = 1, LengthBeats = 0.25, NoteNumber = 38, Velocity = 1 }, new NoteDefinition { StartBeat = 1, LengthBeats = 0.25, NoteNumber = 42, Velocity = 1 });
        TrackDefinition muted = track(InstrumentKind.Poly, new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 80, Velocity = 1 });
        muted.IsMuted = true;
        project.Tracks.AddRange([muted, lead, drums]);

        VisualSong song = VisualSong.FromProject(project);
        VisualNote[] notes = song.Notes.ToArray();
        Assert.Equal([60, 64], notes.Select(note => note.Pitch));
        Assert.Equal(0.5, notes[0].Time, 6);
        Assert.Equal(1.0, notes[0].Length, 6);
        Assert.Equal(2.0, notes[1].End, 6);
        Assert.All(notes, note => Assert.Equal(0, note.Part));
        Assert.Equal([0.0, 0.25], song.Kicks.ToArray().Select(hit => hit.Time));
        Assert.Equal(1, song.Snares.Length);
        Assert.Equal(1, song.Hats.Length);

        lead.IsSoloed = true;
        Assert.Equal(0, VisualSong.FromProject(project).Kicks.Length);
    }

    /// <summary>Lange Noten bleiben sichtbar, auch wenn sie weit vor dem Ausschnitt begonnen haben.</summary>
    [Fact]
    public void NotesAround_IncludesLongSustainedNotes()
    {
        VisualSong song = new(TempoMap.Constant(120.0), [new VisualNote(0.0, 20.0, 60, 1f, 0), new VisualNote(30.0, 1.0, 62, 1f, 0)], [new VisualHit(1.0, 0.5f)], [], []);
        Assert.Equal(60, Assert.Single(song.NotesAround(19.0, 1.0, 3.0).ToArray()).Pitch);
        Assert.Equal(0f, VisualSong.Pulse(song.Kicks, 0.9, 0.2));
        Assert.Equal(0.5f, VisualSong.Pulse(song.Kicks, 1.0, 0.2), 3);
        Assert.True(VisualSong.Pulse(song.Kicks, 1.4, 0.2) < 0.1f);
    }

    /// <summary>Ein Ton schlägt in seinem Band aus, leise Musik ebenso stark wie laute; Stille gilt als Stille.</summary>
    [Theory]
    [InlineData(0.8f)]
    [InlineData(0.03f)]
    public void Analyzer_FindsTheTone(float amplitude)
    {
        const double SampleRate = 48_000.0;
        const double Frequency = 1_000.0;
        SoundAnalyzer analyzer = new();
        float[] samples = new float[SoundAnalyzer.SampleCount];
        analyzer.Measure(samples, SampleRate, 0.016);
        Assert.True(analyzer.Frame.IsSilent);

        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = amplitude * (float)Math.Sin(2.0 * Math.PI * Frequency * index / SampleRate);
        }

        analyzer.Measure(samples, SampleRate, 0.016);
        int expected = (int)(Math.Log(Frequency / 35.0) / Math.Log(15_000.0 / 35.0) * SoundFrame.BandCount);
        int loudest = Array.IndexOf(analyzer.Frame.Bands, analyzer.Frame.Bands.Max());
        Assert.InRange(loudest, expected - 1, expected + 1);
        Assert.True(analyzer.Frame.Bands[loudest] > 0.6f);
        Assert.True(analyzer.Frame.Bands[5] < 0.2f);
        Assert.True(analyzer.Frame.Level > 0.9f);
        Assert.False(analyzer.Frame.IsSilent);
    }

    /// <summary>Jeder Stil zeichnet, in jeder Farbwelt; dieselbe Szene ergibt dasselbe Bild, eine andere Zeit ein anderes.</summary>
    [Fact]
    public void Styles_DrawTheSamePictureForTheSameTime()
    {
        foreach (VisualStyle style in VisualStyle.All)
        {
            foreach (VisualPalette palette in VisualPalette.All)
            {
                byte[] picture = draw(style, palette, 9.3, processorCount: 1);
                Assert.True(distinctColors(picture) > 8, style.Identifier + "/" + palette.Identifier);
                Assert.Equal(picture, draw(style, palette, 9.3, processorCount: 1));

                // Manche Stile folgen nur dem Klang: Zur anderen Zeit gehört deshalb auch eine andere Lautstärke.
                Assert.NotEqual(picture, draw(style, palette, 12.05, processorCount: 1, loudness: 0.5f));
            }
        }
    }

    /// <summary>Die Farbwelt „Schwarz-Weiß“ bleibt in den sachlichen Stilen frei von Farbe.</summary>
    [Fact]
    public void BlackAndWhite_HasNoColour()
    {
        foreach (VisualStyle style in VisualStyle.All.OfType<AF.Mixer.Visuals.Styles.Graphs.GraphStyle>())
        {
            byte[] picture = draw(style, VisualPalette.Find("mono"), 9.3, processorCount: 1);
            for (int pixel = 0; pixel < picture.Length; pixel += 4)
            {
                Assert.True(Math.Abs(picture[pixel] - picture[pixel + 1]) <= 1 && Math.Abs(picture[pixel + 1] - picture[pixel + 2]) <= 1, style.Identifier);
            }
        }
    }

    /// <summary>Der gerenderte Kopf sieht mit und ohne Grafikkarte gleich aus: Shader und Tabellen mischen dasselbe Licht.</summary>
    [Fact]
    public void AndroidPortrait_ShaderAndProcessorAgree()
    {
        byte[] byTable = drawPortrait(isOnGraphicsCard: false);
        byte[] byShader = drawPortrait(isOnGraphicsCard: true);
        Assert.True(distinctColors(byTable) > 500);
        int different = byTable.Zip(byShader).Count(pair => Math.Abs(pair.First - pair.Second) > 6);
        Assert.True(different < byTable.Length / 200, different.ToString(System.Globalization.CultureInfo.InvariantCulture));

        static byte[] drawPortrait(bool isOnGraphicsCard)
        {
            using SkiaSharp.SKBitmap picture = new(new SkiaSharp.SKImageInfo(1_920, 1_080, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul));
            using SkiaSharp.SKCanvas canvas = new(picture);
            using VisualPainter painter = new() { IsOnGraphicsCard = isOnGraphicsCard };
            VisualStyle style = VisualStyle.Find("android");
            painter.Render(canvas, picture.Width, picture.Height, style, VisualSamples.CreateScene(style, VisualPalette.All[0]));
            return picture.Bytes;
        }
    }

    /// <summary>Die Turnschuhe tanzen ohne Sprünge, auch von Figur zu Figur, und bleiben über dem Boden.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void Sneakers_MoveWithoutJumps(float energy)
    {
        const double StepBeats = 0.01;
        SneakerMoves.Pair before = SneakerMoves.At(0.0, energy);
        for (int step = 1; step < 20_000; step++)
        {
            double beat = step * StepBeats;
            SneakerMoves.Pair now = SneakerMoves.At(beat, energy);
            check(before.Left, now.Left, beat);
            check(before.Right, now.Right, beat);
            before = now;
        }

        static void check(SneakerPose earlier, SneakerPose later, double beat)
        {
            string place = beat.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": " + earlier + " → " + later;
            Assert.True(later.Lift >= -0.001f, place);
            Assert.True(Math.Abs(later.Across - earlier.Across) + Math.Abs(later.Near - earlier.Near) + Math.Abs(later.Lift - earlier.Lift) < 0.25f, place);
            Assert.True(turned(earlier.Yaw, later.Yaw) + turned(earlier.Pitch, later.Pitch) + turned(earlier.Roll, later.Roll) < 40f, place);
        }

        // Ganze Umdrehungen zählen nicht: 657° und −63° sind dieselbe Lage.
        static float turned(float earlier, float later) => MathF.Abs(MathF.IEEERemainder(later - earlier, 360f));
    }

    /// <summary>Die Achterbahn fährt zu jedem Beispielsong weich, bleibt über dem Boden und kippt nie ruckartig.</summary>
    [Fact]
    public void Coaster_RidesSmoothlyThroughEverySong()
    {
        const double StepSeconds = 1.0 / 60.0;
        const float FarthestStep = 0.8f;
        const float SmallestCosine = 0.990f;
        foreach (ExampleProjectKind kind in Enum.GetValues<ExampleProjectKind>())
        {
            VisualSong song = VisualSong.FromProject(ExampleProjects.Create(kind, name => name));
            CoasterTrack track = CoasterTrack.For(song);
            CoasterPoint before = track.At(0.0);
            for (double time = StepSeconds; time < song.Duration; time += StepSeconds)
            {
                CoasterPoint now = track.At(time);
                string place = kind + " " + time.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ": " + now;
                Assert.True(now.Place.Y > 2.5f, place);
                Assert.True(System.Numerics.Vector3.Distance(now.Place, before.Place) is > 0.05f and < FarthestStep, place);
                Assert.True(System.Numerics.Vector3.Dot(now.Forward, before.Forward) > SmallestCosine, place);
                Assert.True(System.Numerics.Vector3.Dot(now.Up, before.Up) > SmallestCosine, place);
                before = now;
            }

            // Jeder Sturz beginnt oben: kurz danach liegt die Bahn deutlich tiefer.
            Assert.All(track.Drops, drop => Assert.True(track.At(drop).Place.Y - track.At(drop + 3.0).Place.Y > 15f, kind + " " + drop));
        }
    }

    /// <summary>Die Flipperkugel trifft auf jedem Ton der Melodie ein Ziel, bleibt auf dem Tisch und springt nie.</summary>
    [Fact]
    public void Pinball_HitsATargetOnEveryNoteOfTheMelody()
    {
        const double StepSeconds = 1.0 / 120.0;
        const double ShortestFlight = 0.111;
        foreach (ExampleProjectKind kind in Enum.GetValues<ExampleProjectKind>())
        {
            VisualSong song = VisualSong.FromProject(ExampleProjects.Create(kind, name => name));
            PinballGame game = PinballGame.For(song);
            double last = double.MinValue;
            foreach (VisualNote note in song.LeadNotes)
            {
                if (note.Time - last > ShortestFlight)
                {
                    int count = game.CountUntil(note.Time);
                    Assert.True(count > 0 && note.Time - game.Hits[count - 1].Time < ShortestFlight, kind + " " + note.Time);
                    last = note.Time;
                }
            }

            System.Numerics.Vector2 before = game.BallAt(0.0);
            for (double time = StepSeconds; time < song.Duration; time += StepSeconds)
            {
                System.Numerics.Vector2 now = game.BallAt(time);
                Assert.True(Math.Abs(now.X) < PinballGame.HalfWidth && now.Y is > 1f and < PinballGame.Length, kind + " " + time + ": " + now);
                Assert.True(System.Numerics.Vector2.Distance(now, before) < 1.2f, kind + " " + time + ": " + before + " → " + now);
                before = now;
            }
        }
    }

    /// <summary>Das Graffiti zeigt den Songtitel: ein anderer Titel, ein anderes Bild.</summary>
    [Fact]
    public void Graffiti_ShowsTheTitle()
    {
        Assert.NotEqual(drawTitle("Neonherz"), drawTitle("Sperrstunde"));
        Assert.Equal(drawTitle("Neonherz"), drawTitle("Neonherz"));

        static byte[] drawTitle(string title)
        {
            VisualStyle style = VisualStyle.Find("breakdance");
            VisualScene scene = VisualSamples.CreateScene(style, VisualPalette.All[0]);
            scene.Title = title;
            byte[] pixels = new byte[PictureWidth * PictureHeight * 4];
            using VisualSurface surface = new(usesGraphicsCard: false, processorCount: 1);
            Assert.True(surface.Render(style, scene, PictureWidth, PictureHeight, pixels));
            return pixels;
        }
    }

    /// <summary>Auch nach Stunden zeichnet jeder Stil noch ein Bild voller Farben.</summary>
    [Fact]
    public void Styles_KeepDrawingLateInASong()
        => Assert.All(VisualStyle.All, style => Assert.True(distinctColors(draw(style, VisualPalette.All[0], 20_000.4, processorCount: 1)) > 8, style.Identifier));

    /// <summary>Der Klangverlauf füllt Lücken, beginnt nach einem Sprung zurück neu und ist außerhalb still.</summary>
    [Fact]
    public void History_FollowsTheClock()
    {
        SoundHistory history = new();
        SoundFrame frame = new();
        frame.Bands[3] = 0.5f;
        history.Add(frame, 0.0);
        frame.Bands[3] = 0.8f;
        history.Add(frame, 5 * SoundHistory.StepSeconds);
        Assert.Equal(0.5f, history.At(0.0)[3]);
        Assert.Equal(0.8f, history.At(3 * SoundHistory.StepSeconds)[3]);
        Assert.Equal(0f, history.At(-1.0)[3]);

        // Der jüngste Klang ist bei jeder Bildzeit zu lesen, auch wenn sie sich nicht genau darstellen lässt.
        for (int picture = 6; picture < 20_000; picture++)
        {
            history.Add(frame, picture / 30.0);
            Assert.Equal(0.8f, history.At(history.Clock)[3]);
        }

        history.Add(frame, 1_000.0);
        Assert.Equal(0f, history.At(0.0)[3]);
        history.Add(frame, 0.0);
        Assert.Equal(0f, history.At(1_000.0)[3]);
    }

    /// <summary>Mehrere Kerne zeichnen in Streifen: Das Bild ist (bis auf Rundung an feinen Kanten) dasselbe wie mit einem.</summary>
    [Fact]
    public void Strips_LeaveNoSeams()
    {
        foreach (VisualStyle style in VisualStyle.All)
        {
            byte[] single = draw(style, VisualPalette.All[0], 9.3, processorCount: 1);
            byte[] several = draw(style, VisualPalette.All[0], 9.3, processorCount: 3);
            int different = single.Zip(several).Count(pair => Math.Abs(pair.First - pair.Second) > 6);
            Assert.True(different < single.Length / 100, $"{style.Identifier}: {different}");
        }
    }

    /// <summary>Leerer Song, sehr hohe und tiefe Noten, leerer und langer Titel, andere Schriften: nichts stürzt ab.</summary>
    [Fact]
    public void Styles_SurviveUnusualSongs()
    {
        VisualSong extreme = new(TempoMap.Constant(20.0), [new VisualNote(0.0, 90.0, 0, 1f, 0), new VisualNote(0.1, 0.001, 127, 1f, 40)], [], [], []);
        foreach (VisualStyle style in VisualStyle.All)
        {
            foreach (VisualSong song in new[] { VisualSong.Empty, extreme })
            {
                foreach (string title in new[] { string.Empty, "Ein sehr langer Titel mit überraschend vielen Wörtern darin", "夜の街 – ноч", "…" })
                {
                    VisualScene scene = new() { Song = song, Time = 0.2, Title = title, Colors = VisualPalette.All[0].ColorsFor(style) };
                    scene.Prepare(1f);
                    byte[] pixels = new byte[PictureWidth * PictureHeight * 4];
                    using VisualSurface surface = new(usesGraphicsCard: false, processorCount: 1);
                    Assert.True(surface.Render(style, scene, PictureWidth, PictureHeight, pixels));
                }
            }
        }
    }

    /// <summary>Der Titel steht auf höchstens drei Zeilen, kein Wort geht verloren.</summary>
    [Theory]
    [InlineData("Neon Coast", "NEON|COAST")]
    [InlineData("Letters at Midnight", "LETTERS|AT|MIDNIGHT")]
    [InlineData("One Night in the City", "ONE NIGHT|IN THE|CITY")]
    [InlineData("  ", "AF.MIXER")]
    public void Poster_WrapsTheTitle(string title, string expected) => Assert.Equal(expected.Split('|'), TypePosterStyle.Lines(title));

    /// <summary>Der Zeichen-Thread liefert Bilder und ruht, solange sich nichts ändert.</summary>
    [Fact]
    public void Worker_DrawsOnlyWhenSomethingChanges()
    {
        using VisualRenderWorker worker = new(usesGraphicsCard: false);
        worker.Request.Song = VisualSamples.Song;
        worker.Request.Time = 9.3;
        worker.Request.PixelWidth = PictureWidth;
        worker.Request.PixelHeight = PictureHeight;
        Assert.True(drawNext());
        Assert.Equal(PictureWidth, worker.FrameWidth);
        Assert.False(drawNext());
        worker.Request.Time = 9.4;
        Assert.True(drawNext());

        bool drawNext()
        {
            Assert.True(SpinWait.SpinUntil(() => worker.IsIdle, 10_000));
            worker.Submit();
            Assert.True(SpinWait.SpinUntil(() => worker.IsFrameReady || worker.IsIdle, 10_000));
            return worker.TakeFrame(pixels => Assert.True(pixels.Length >= PictureWidth * PictureHeight * 4));
        }
    }

    /// <summary>Stil, Farben und Stärke gehören zum Song: ein anderes Projekt zeigt seine eigenen.</summary>
    [Fact]
    public void Settings_BelongToTheProject()
    {
        using MainViewModel main = createMainViewModel();
        VisualStyle city = VisualStyle.Find("city");
        main.Visualizer.Styles.Single(style => ReferenceEquals(style.Style, city)).IsSelected = true;
        main.Visualizer.Palettes[2].IsSelected = true;
        main.Visualizer.Strength = 9.0;
        Assert.True(main.HasUnsavedChanges);
        Assert.Equal("city", main.Project.Visualizer.StyleIdentifier);
        Assert.Equal("ocean", main.Project.Visualizer.PaletteIdentifier);
        Assert.Equal(1.6, main.Visualizer.Strength);
        Assert.Same(city, main.Visualizer.Style);

        main.LoadProject(new ProjectDocument { Name = "Anderer Song", Visualizer = new VisualizerDefinition { StyleIdentifier = "gibt-es-nicht" } }, null);
        List<string?> changed = [];
        main.Visualizer.PropertyChanged += (_, changeArguments) => changed.Add(changeArguments.PropertyName);
        main.RefreshFromEngine();
        Assert.Contains(string.Empty, changed);
        Assert.Same(VisualStyle.All[0], main.Visualizer.Style);
        Assert.Equal(1.0, main.Visualizer.Strength);
    }

    /// <summary>Der Auftrag trägt Song und Titel; Stummschalten ändert sofort, was zu sehen ist.</summary>
    [Fact]
    public void Fill_FollowsEditsAndMute()
    {
        using MainViewModel main = createMainViewModel();
        ProjectDocument project = new() { Name = "Probe" };
        project.Tracks.Add(track(InstrumentKind.MonoSynth, new NoteDefinition { StartBeat = 1, LengthBeats = 2, NoteNumber = 60, Velocity = 0.5 }));
        main.LoadProject(project, null);
        VisualFrameRequest request = new();
        main.Visualizer.Fill(request);
        Assert.Equal("Probe", request.Title);
        Assert.Equal(1, request.Song.Notes.Length);
        VisualSong before = request.Song;
        main.Visualizer.Fill(request);
        Assert.Same(before, request.Song);

        main.Project.Tracks[0].IsMuted = true;
        main.Visualizer.Fill(request);
        Assert.Equal(0, request.Song.Notes.Length);
    }

    /// <summary>Abdocken wie beim Mixer; Mixer und Visualizer können gleichzeitig ausgelagert sein.</summary>
    [Fact]
    public void Window_DetachesIndependentlyOfTheMixer()
    {
        using MainViewModel main = createMainViewModel();
        main.ShowVisualizerCommand.Execute(null);
        Assert.True(main.IsVisualizerActive);

        main.ToggleVisualizerWindowCommand.Execute(null);
        main.DetachMixer();
        Assert.True(main.IsVisualizerDetached);
        Assert.True(main.IsMixerDetached);
        Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);

        int requestCount = 0;
        main.VisualizerWindowActivationRequested += (_, _) => requestCount++;
        main.ShowVisualizerCommand.Execute(null);
        Assert.Equal(1, requestCount);
        Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);

        MixerWindowPlacement placement = new(10, 20, 800, 600, false);
        main.RememberVisualizerWindowPlacement(placement);
        Assert.Equal(placement, main.VisualizerWindowPlacement);
        main.DockVisualizer(showsVisualizer: false);
        Assert.False(main.IsVisualizerDetached);
        Assert.True(main.IsMixerDetached);
    }

    /// <summary>Alle Stile und Farbwelten haben Namen in beiden Sprachen.</summary>
    [Theory]
    [InlineData("Strings.resx")]
    [InlineData("Strings.de.resx")]
    public void Texts_AreComplete(string fileName)
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !Directory.Exists(Path.Combine(folder, "src", "AF.Mixer.App")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        Assert.NotNull(folder);
        string resources = File.ReadAllText(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", fileName));
        Assert.All(VisualStyle.All, style =>
        {
            Assert.Contains($"\"Visualizer_Style_{style.Identifier}\"", resources, StringComparison.Ordinal);
            Assert.Contains($"\"Visualizer_StyleInfo_{style.Identifier}\"", resources, StringComparison.Ordinal);
        });
        Assert.All(VisualPalette.All, palette => Assert.Contains($"\"Visualizer_Palette_{(palette.Identifier.Length == 0 ? "own" : palette.Identifier)}\"", resources, StringComparison.Ordinal));
    }

    private static TrackDefinition track(InstrumentKind kind, params NoteDefinition[] notes)
    {
        TrackDefinition definition = new() { Name = kind.ToString(), InstrumentKind = kind };
        definition.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [.. notes] });
        return definition;
    }

    private static byte[] draw(VisualStyle style, VisualPalette palette, double time, int processorCount, float loudness = 1f)
    {
        byte[] pixels = new byte[PictureWidth * PictureHeight * 4];
        using VisualSurface surface = new(usesGraphicsCard: false, processorCount);
        VisualScene scene = VisualSamples.CreateScene(style, palette, time);
        for (int band = 0; band < SoundFrame.BandCount; band++)
        {
            scene.Sound.Bands[band] *= loudness;
        }

        Assert.True(surface.Render(style, scene, PictureWidth, PictureHeight, pixels));
        return pixels;
    }

    private static int distinctColors(byte[] pixels) => MemoryMarshal.Cast<byte, uint>(pixels).ToArray().Distinct().Count();

    private static MainViewModel createMainViewModel()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        return main;
    }
}
