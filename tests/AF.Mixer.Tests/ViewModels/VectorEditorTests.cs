using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Vector: Signalweg, Klangkarte, Quellen, Weg, Variation, Texte und das Bild der Karte.</summary>
public sealed class VectorEditorTests
{
    [Fact]
    public void Window_ShowsTheEditorWithItsCards()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = vectorTrack(main);
        InstrumentEditorViewModel window = openWindow(main, track);
        VectorEditorViewModel editor = window.VectorEditor!;
        Assert.True(window.ShowsVectorEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        Assert.Contains("Vector|Sound", window.LayoutScope, StringComparison.Ordinal);
        Assert.Contains("source", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.Contains("orbit", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.All(editor.SignalPath.Modules, module => Assert.InRange(module.PrimaryControls.Count, 1, 2));
        Assert.All(editor.SynthSections, section => Assert.InRange(section.VisibleControls.Count, 1, 10));
        Assert.Equal(3, window.Demos.Count);
        editor.IsEffectsPage = true;
        Assert.Equal(4, editor.EffectSections.Count);
        editor.IsPresetsPage = true;
        Assert.True(editor.ShowsPresetsPage);
    }

    [Fact]
    public void DraggingASource_MovesIt_AndUndoRestoresIt()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = vectorTrack(main);
        VectorEditorViewModel editor = openWindow(main, track).VectorEditor!;
        VectorSourceSettings before = editor.Sound.Sources[3].Clone();
        editor.SignalPath.Select("map");
        editor.PressStage(before.X + 0.005, before.Y);
        Assert.Equal(3, editor.SelectedSource);
        Assert.Equal("source", editor.SignalPath.SelectedModule!.Id);
        editor.MoveStage(0.62, 0.48);
        editor.ReleaseStage();
        editor.MoveStage(0.1, 0.1);
        VectorParameters stored = VectorSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!;
        Assert.Equal(0.62, stored.Sources[3].X, 3);
        Assert.Equal(0.48, stored.Sources[3].Y, 3);
        main.UndoCommand.Execute(null);
        Assert.Equal(before.X, editor.Sound.Sources[3].X, 3);
    }

    [Fact]
    public void Sources_CanBeAddedRemovedAndChosen()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        VectorEditorViewModel editor = openWindow(main, vectorTrack(main)).VectorEditor!;
        editor.SelectedSource = 5;
        editor.RemoveSourceCommand.Execute(null);
        Assert.False(editor.Sound.Sources[5].IsEnabled);
        Assert.Equal("+", editor.SourceChips[5].Name);
        editor.SourceChips[5].SelectCommand.Execute(null);
        Assert.True(editor.Sound.Sources[5].IsEnabled);
        Assert.True(editor.SourceChips[5].IsSelected);

        // Position gilt immer für die gewählte Quelle, auch als Ziel der Modulation.
        MonoKnobViewModel position = (MonoKnobViewModel)editor.SynthSections[0].AllControls[0];
        position.Position = 0.77;
        Assert.Equal(0.77, editor.Sound.Sources[5].Position, 2);
        Assert.Equal((int)VectorModDestination.Wave6, position.ModulationDestination);
        editor.SelectedSource = 0;
        Assert.Equal((int)VectorModDestination.Wave1, position.ModulationDestination);

        editor.SourceMenu.First(entry => entry.Title == "Vector_VectorSourceKind_Noise").Command!.Execute(null);
        Assert.Equal(VectorSourceKind.Noise, editor.Sound.Sources[0].Kind);
        editor.SourceMenu[0].Children[1].Command!.Execute(null);
        Assert.Equal(VectorSourceKind.Wave, editor.Sound.Sources[0].Kind);
        Assert.False(editor.UseRecording("gibt es nicht.wav"));

        while (editor.RemoveSourceCommand.CanExecute(null))
        {
            editor.RemoveSourceCommand.Execute(null);
        }

        Assert.Single(editor.Sound.Sources, source => source.IsEnabled);
    }

    [Fact]
    public void NewSound_StartsWithFourSourcesInTheCorners()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        VectorEditorViewModel editor = openWindow(main, vectorTrack(main)).VectorEditor!;
        string before = VectorSerializer.Encode(editor.Sound);
        editor.NewSoundCommand.Execute(null);
        VectorSourceSettings[] sources = [.. editor.Sound.Sources.Where(source => source.IsEnabled)];
        Assert.Equal(4, sources.Length);
        Assert.Equal(4, sources.Select(source => (source.X < 0.5, source.Y < 0.5)).Distinct().Count());
        main.UndoCommand.Execute(null);
        Assert.Equal(before, VectorSerializer.Encode(editor.Sound));
    }

    [Fact]
    public void DrawnPath_BecomesTheOwnPath_AndItsPointsCanBeMoved()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        VectorEditorViewModel editor = openWindow(main, vectorTrack(main)).VectorEditor!;
        editor.DrawCommand.Execute(null);
        Assert.True(editor.IsDrawing);
        editor.PressStage(0.1, 0.5);
        for (int step = 1; step <= 20; step++)
        {
            editor.MoveStage(0.1 + (step * 0.04), 0.5 + (0.3 * Math.Sin(step * 0.5)));
        }

        Assert.NotNull(editor.StageView.Draft);
        editor.ReleaseStage();
        Assert.False(editor.IsDrawing);
        Assert.Equal(VectorPathShape.Custom, editor.Sound.Path.Shape);
        Assert.InRange(editor.Sound.Path.Points.Length, 8, 16);
        Assert.Equal(0.1, editor.Sound.Path.Points[0].X, 3);
        Assert.Equal("path", editor.SignalPath.SelectedModule!.Id);
        editor.PressStage(0.1, 0.5);
        editor.MoveStage(0.2, 0.7);
        editor.ReleaseStage();
        Assert.Equal(new VectorPoint(0.2, 0.7), editor.Sound.Path.Points[0]);

        editor.PathShapes.First(option => option.Name.EndsWith("_Star", StringComparison.Ordinal)).IsSelected = true;
        Assert.Equal(VectorPathShape.Star, editor.Sound.Path.Shape);
        editor.IsModulate = true;
        Assert.Equal(VectorBlend.Modulate, editor.Sound.Blend);
        Assert.False(editor.IsMerge);
        editor.ShowsPad = true;
        Assert.False(editor.ShowsMix);
    }

    [Fact]
    public void Variation_MovesThePlaces_ButKeepsWavesAndVolume_InOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        VectorEditorViewModel editor = openWindow(main, vectorTrack(main)).VectorEditor!;
        string before = VectorSerializer.Encode(editor.Sound);
        string table = editor.Sound.Sources[0].TableIdentifier;
        double volume = editor.Sound.Volume;
        editor.VariationCommand.Execute(null);
        Assert.NotEqual(before, VectorSerializer.Encode(editor.Sound));
        Assert.Equal(table, editor.Sound.Sources[0].TableIdentifier);
        Assert.Equal(volume, editor.Sound.Volume);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, VectorSerializer.Encode(editor.Sound));
    }

    [Fact]
    public void EveryTextOfTheEditor_HasEnglishAndGermanText()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        VectorEditorViewModel editor = openWindow(main, vectorTrack(main)).VectorEditor!;
        List<string> needed = ["Edit_VectorSound", .. Enum.GetNames<VectorBlend>().Select(name => "Vector_Desc" + name), .. Enum.GetNames<VectorSourceKind>().Select(name => "Vector_VectorSourceKind_" + name)];
        needed.AddRange(editor.PathShapes.Concat(editor.PathScopes).Concat(editor.OrbitShapes).Concat(editor.SequenceModes).Select(option => option.Name));
        foreach (MonoSectionViewModel section in editor.SynthSections.Concat(editor.ModulationSections).Concat(editor.EffectSections).Concat(editor.SoundSections))
        {
            needed.Add(section.Title);
            needed.Add(section.HelpKey);
            foreach (MonoControlViewModel control in section.AllControls.SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (MonoControlViewModel[])[control]))
            {
                needed.Add(control.Label);
                needed.Add(control.HelpKey);
                if (control is MonoChoiceViewModel choice)
                {
                    needed.AddRange(choice.OptionNames.Where(name => name.Contains('_', StringComparison.Ordinal)));
                }
            }
        }

        foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
        {
            needed.Add(module.ShortTitle);
            needed.Add(module.HelpKey);
        }

        foreach (ModulationTabViewModel tab in editor.ModulationStrip.Tabs)
        {
            needed.Add(tab.Title);
            needed.Add(tab.HelpKey);
        }

        needed.AddRange(editor.Slots[0].Source.OptionNames);
        needed.AddRange(editor.Slots[0].Destination.OptionNames);

        // Texte aus dem Quelltext (Beschreibungen, Gründe, Lösungen) und aus der Oberfläche.
        string folder = repositoryFolder();
        IEnumerable<string> sources = Directory.EnumerateFiles(Path.Combine(folder, "src", "AF.Mixer.ViewModels", "Instruments"), "Vector*.cs")
            .Append(Path.Combine(folder, "src", "AF.Mixer.App", "Views", "VectorEditorView.axaml"));
        foreach (string source in sources)
        {
            needed.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(source), "\"((?:Help_)?Vector_[A-Za-z0-9_]*[A-Za-z0-9])\"|Loc (?<key>[A-Za-z0-9_]+)")
                .Select(match => match.Groups["key"].Success ? match.Groups["key"].Value : match.Groups[1].Value));
        }

        needed.RemoveAll(key => key.Contains(' ', StringComparison.Ordinal) || key is "Vector_SignalPath" or "Vector_Detail" or "Vector_ModulationStrip" or "Vector_Desc");
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            string[] missing = [.. needed.Where(key => !string.IsNullOrEmpty(key)).Distinct().Where(key => !keys.Contains(key))];
            Assert.True(missing.Length == 0, $"{file}: {string.Join(", ", missing)}");
        }
    }

    [Fact]
    public void StagePicture_MovesWithTheNotes_AndLocatesClicks()
    {
        using VectorStagePainter painter = new();
        painter.Resize(1_562, 372);
        VectorParameters sound = VectorPresets.Default.CreateParameters();
        VectorStageView view = new(2, true, null, ["Säge", "Chor", "Flöte", "Glas", "Puls", "Digital", "Glocke", "Vokale"]);
        float[] weights = [0.5f, 0.3f, 0.2f, 0f, 0f, 0f, 0f, 0f];
        float[] harmonics = [.. Enumerable.Range(1, VectorSynthesizer.StageHarmonics).Select(harmonic => 0.8f / harmonic)];
        painter.Draw(sound, [], new float[8], new float[harmonics.Length], view, 0.02);
        uint[] still = painter.Pixels.ToArray();
        VectorPoint[] path = VectorMap.PointsOf(sound.Path);
        for (int frame = 0; frame < 120; frame++)
        {
            VectorPoint first = VectorMap.Along(path, frame * 0.05, sound.Path.End, 0, 1.0);
            VectorPoint second = VectorMap.Along(path, 4.0 + (frame * 0.05), sound.Path.End, 0, 1.0);
            harmonics[7] = 0.5f + (0.4f * MathF.Sin(frame * 0.1f));
            painter.Draw(sound, [new VectorTraveller((float)first.X, (float)first.Y, 0.8f, 1), new VectorTraveller((float)second.X, (float)second.Y, 0.6f, 2)], weights, harmonics, view, 0.03);
        }

        Assert.False(painter.Pixels.SequenceEqual(still));
        Assert.True(painter.IsMoving);
        savePicture(painter);
        for (int frame = 0; frame < 60; frame++)
        {
            painter.Draw(sound, [], new float[8], new float[harmonics.Length], view, 0.03);
        }

        Assert.False(painter.IsMoving);
        VectorPoint place = VectorStagePainter.Locate(VectorStagePainter.MapWidth / VectorStagePainter.DesignWidth / 2.0, 0.25, 1_562, 372);
        Assert.Equal(0.5, place.X, 6);
        Assert.Equal(0.25, place.Y, 6);
        Assert.True(VectorStagePainter.Locate(0.95, 0.5, 1_562, 372).X > 1.0);
    }

    // Zum Ansehen: legt das Bild ab, wenn die Umgebungsvariable einen Pfad nennt.
    private static void savePicture(VectorStagePainter painter)
    {
        if (Environment.GetEnvironmentVariable("AFVECTOR_PICTURE") is not { Length: > 0 } picture)
        {
            return;
        }

        using SkiaSharp.SKBitmap bitmap = new();
        bitmap.InstallPixels(new SkiaSharp.SKImageInfo(painter.Width, painter.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul), painter.PixelAddress, painter.RowBytes);
        using FileStream file = File.Create(picture);
        bitmap.Encode(file, SkiaSharp.SKEncodedImageFormat.Png, 90);
    }

    private static TrackViewModel vectorTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Vector, VectorPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel openWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static string repositoryFolder()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return folder ?? throw new InvalidOperationException("Repository nicht gefunden.");
    }
}
