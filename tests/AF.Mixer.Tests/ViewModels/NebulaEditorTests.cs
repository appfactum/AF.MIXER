using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Nebula: Signalweg, Wolken, Aufnahmen, Bühne, Live-Eingang, Variation, Texte und das Bild.</summary>
public sealed class NebulaEditorTests
{
    [Fact]
    public void Window_ShowsTheEditorWithItsCards()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = nebulaTrack(main);
        InstrumentEditorViewModel window = openWindow(main, track);
        NebulaEditorViewModel editor = window.NebulaEditor!;
        Assert.True(window.ShowsNebulaEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        Assert.Contains("Nebula|Sound", window.LayoutScope, StringComparison.Ordinal);
        Assert.Contains("recording", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.Contains("grains", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.All(editor.SignalPath.Modules, module => Assert.InRange(module.PrimaryControls.Count, 1, 2));
        Assert.All(editor.SynthSections, section => Assert.InRange(section.VisibleControls.Count, 1, 10));
        Assert.Equal(3, window.Demos.Count);
        editor.IsEffectsPage = true;
        Assert.Equal(4, editor.EffectSections.Count);
        editor.IsPresetsPage = true;
        Assert.True(editor.ShowsPresetsPage);
    }

    [Fact]
    public void DraggingTheMarker_MovesThePlace_AndUndoRestoresIt()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = nebulaTrack(main);
        NebulaEditorViewModel editor = openWindow(main, track).NebulaEditor!;
        double before = editor.Sound.Clouds[0].Position;
        editor.PressStage(0.4, 0.05);
        Assert.Equal("place", editor.SignalPath.SelectedModule!.Id);
        editor.MoveStage(0.62, 0.48);
        editor.ReleaseStage();
        editor.MoveStage(0.1, 0.1);
        NebulaCloudSettings stored = NebulaSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Clouds[0];
        Assert.Equal((0.62 - stored.Begin) / (stored.End - stored.Begin), stored.Position, 2);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, editor.Sound.Clouds[0].Position, 3);

        // Rand des Umkreises, dann das Kreuz auf der Sternkarte.
        editor.NewSoundCommand.Execute(null);
        NebulaCloudSettings cloud = editor.Sound.Clouds[0];
        double edge = cloud.Begin + (cloud.Position * (cloud.End - cloud.Begin)) + (cloud.Spray * 0.5 * (cloud.End - cloud.Begin));
        editor.PressStage(edge, 0.5);
        editor.MoveStage(edge + 0.05, 0.5);
        editor.ReleaseStage();
        Assert.Equal(cloud.Spray + 0.1, editor.Sound.Clouds[0].Spray, 2);
        editor.IsTimbreOrder = true;
        editor.PressStage(editor.Sound.Clouds[0].Position, editor.Sound.Clouds[0].Texture);
        editor.MoveStage(0.7, 0.2);
        editor.ReleaseStage();
        Assert.Equal((0.7, 0.2), (editor.Sound.Clouds[0].Position, editor.Sound.Clouds[0].Texture));
    }

    [Fact]
    public void Clouds_CanBeAddedRemovedAndChosen()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        NebulaEditorViewModel editor = openWindow(main, nebulaTrack(main)).NebulaEditor!;
        editor.NewSoundCommand.Execute(null);
        Assert.Single(editor.Sound.Clouds, cloud => cloud.IsEnabled);
        Assert.False(editor.RemoveCloudCommand.CanExecute(null));
        Assert.Equal("+", editor.CloudChips[2].Name);
        editor.CloudChips[2].SelectCommand.Execute(null);
        Assert.True(editor.Sound.Clouds[2].IsEnabled);
        Assert.True(editor.CloudChips[2].IsSelected);

        // Die Regler gelten immer für die gewählte Wolke, auch als Ziel der Modulation.
        MonoKnobViewModel position = (MonoKnobViewModel)editor.SynthSections[1].AllControls[0];
        position.Position = 0.77;
        Assert.Equal(0.77, editor.Sound.Clouds[2].Position, 2);
        Assert.Equal((int)NebulaModDestination.Position3, position.ModulationDestination);
        editor.CloudLevels[2].Level = 0.4;
        Assert.Equal(0.4, editor.Sound.Clouds[2].Level);
        editor.RemoveCloudCommand.Execute(null);
        Assert.False(editor.Sound.Clouds[2].IsEnabled);
        Assert.Equal(0, editor.SelectedCloud);
        Assert.Equal((int)NebulaModDestination.Position1, position.ModulationDestination);
    }

    [Fact]
    public void Recordings_ComeFromFactory_File_Library_OtherTracks_AndLiveInput()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = nebulaTrack(main);
        NebulaEditorViewModel editor = openWindow(main, track).NebulaEditor!;
        editor.RecordingMenu[0].Children[1].Command!.Execute(null);
        Assert.Equal(NebulaFactoryRecordings.All[1].Identifier, editor.Sound.Clouds[0].FactoryIdentifier);
        Assert.False(editor.UseRecording("gibt es nicht.wav"));

        string folder = Path.Combine(Path.GetTempPath(), "afnebula-" + Guid.NewGuid().ToString("N"));
        string previousRoot = LibrarySamplePaths.Root;
        try
        {
            string library = Path.Combine(folder, "Bibliothek");
            Directory.CreateDirectory(Path.Combine(library, "Flöten"));
            LibrarySamplePaths.Root = library;
            string own = Path.Combine(folder, "Eigene.wav");
            string shared = Path.Combine(library, "Flöten", "Ton.wav");
            AF.Mixer.Tests.Dsp.AfNebulaCoreTests.WriteWave(own, AF.Mixer.Tests.Dsp.AfNebulaCoreTests.Harmonics(220.0, 1.5));
            File.Copy(own, shared);

            // Eigene Datei: im Klang gespeichert, der Klang selbst bleibt klein.
            Assert.True(editor.UseRecording(own));
            NebulaCloudSettings cloud = editor.Sound.Clouds[0];
            Assert.Equal(NebulaSourceKind.Recording, cloud.Source);
            Assert.True(EmbeddedAudio.IsIdentifier(cloud.AudioIdentifier));
            Assert.True(track.Runtime.Definition.InstrumentData.Length < 20_000);
            Assert.Equal("Eigene", editor.CloudChips[0].Name);

            // Datei aus der Sample-Bibliothek: nur verknüpft.
            Assert.True(editor.UseRecording(shared));
            Assert.Equal(string.Empty, editor.Sound.Clouds[0].AudioIdentifier);
            Assert.True(LibrarySamplePaths.IsLibraryPath(editor.Sound.Clouds[0].FilePath));
            Assert.NotNull(NebulaPreview.RecordingOf(editor.Sound.Clouds[0]));
        }
        finally
        {
            LibrarySamplePaths.Root = previousRoot;
            Directory.Delete(folder, recursive: true);
        }

        // Klang einer anderen Spur.
        MenuEntryViewModel tracks = editor.RecordingMenu.Single(entry => entry.Title == "Nebula_FromTrack");
        string otherName = main.Tracks.First(other => other != track && other.InstrumentKind == InstrumentKind.MonoSynth || (other != track && other.IsInstrumentTrack && !other.IsDrumTrack)).Name;
        tracks.Children.First(entry => entry.Title == otherName).Command!.Execute(null);
        Assert.True(EmbeddedAudio.IsIdentifier(editor.Sound.Clouds[0].AudioIdentifier));
        Assert.Equal(otherName, editor.Sound.Clouds[0].Name);

        editor.RecordingMenu.Single(entry => entry.Title == "Nebula_UseLive").Command!.Execute(null);
        Assert.True(editor.IsLiveCloud);
        Assert.True(editor.ShowsLive);
        Assert.NotNull(editor.VoiceSource);
        editor.IsLiveFrozen = true;
        Assert.True(editor.Sound.IsLiveFrozen);
        editor.CaptureLiveCommand.Execute(null);
        Assert.True(editor.IsLiveCloud);
    }

    [Fact]
    public void Variation_MovesThePlaces_ButKeepsRecordingsAndVolume_InOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        NebulaEditorViewModel editor = openWindow(main, nebulaTrack(main)).NebulaEditor!;
        string before = NebulaSerializer.Encode(editor.Sound);
        string recording = editor.Sound.Clouds[0].FactoryIdentifier;
        double volume = editor.Sound.Volume;
        editor.VariationCommand.Execute(null);
        Assert.NotEqual(before, NebulaSerializer.Encode(editor.Sound));
        Assert.Equal(recording, editor.Sound.Clouds[0].FactoryIdentifier);
        Assert.Equal(volume, editor.Sound.Volume);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, NebulaSerializer.Encode(editor.Sound));
    }

    [Fact]
    public void EveryTextOfTheEditor_HasEnglishAndGermanText()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        NebulaEditorViewModel editor = openWindow(main, nebulaTrack(main)).NebulaEditor!;
        List<string> needed = ["Edit_NebulaSound", .. editor.StageView.Labels, .. Enum.GetNames<NebulaFlow>().Select(name => "Nebula_Desc" + name), .. Enum.GetNames<NebulaTuning>().Select(name => "Nebula_Desc" + name),
            .. Enum.GetNames<NebulaOrder>().Select(name => "Nebula_DescOrder" + name), .. Enum.GetNames<NebulaSourceKind>().Select(name => "Nebula_NebulaSourceKind_" + name), .. Enum.GetNames<NebulaRecordingFamily>().Select(name => "Nebula_NebulaRecordingFamily_" + name)];
        needed.AddRange(editor.Travels.Concat(editor.Scopes).Concat(editor.Flows).Concat(editor.Tunings).Concat(editor.IntervalKinds).Select(option => option.Name));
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
        IEnumerable<string> sources = Directory.EnumerateFiles(Path.Combine(folder, "src", "AF.Mixer.ViewModels", "Instruments"), "Nebula*.cs")
            .Append(Path.Combine(folder, "src", "AF.Mixer.App", "Views", "NebulaEditorView.axaml"));
        foreach (string source in sources)
        {
            needed.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(source), "\"((?:Help_)?Nebula_[A-Za-z0-9_]*[A-Za-z0-9])\"|Loc (?<key>[A-Za-z0-9_]+)")
                .Select(match => match.Groups["key"].Success ? match.Groups["key"].Value : match.Groups[1].Value));
        }

        needed.RemoveAll(key => key.Contains(' ', StringComparison.Ordinal) || key is "Nebula_SignalPath" or "Nebula_Detail" or "Nebula_ModulationStrip" or "Nebula_Desc" or "Nebula_DescOrder");
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            string[] missing = [.. needed.Where(key => !string.IsNullOrEmpty(key)).Distinct().Where(key => !keys.Contains(key))];
            Assert.True(missing.Length == 0, $"{file}: {string.Join(", ", missing)}");
        }
    }

    [Fact]
    public void StagePicture_ShowsGrains_AndLocatesClicks()
    {
        using NebulaStagePainter painter = new();
        painter.Resize(1_562, 372);
        foreach (NebulaOrder order in Enum.GetValues<NebulaOrder>())
        {
            NebulaParameters sound = NebulaPresets.All.First(preset => preset.CreateParameters().Clouds.Count(cloud => cloud.IsEnabled) >= 2).CreateParameters();
            sound.Order = order;
            NebulaSynthesizer synthesizer = new(sound.Clone());
            synthesizer.Prepare(48_000, 512);
            NebulaStageView view = new(0, [.. Enumerable.Range(0, NebulaParameters.CloudCount).Select(synthesizer.RecordingOf)], synthesizer.StarMap, ["dunkel", "hell", "glatt", "rau", "jetzt", "vor {0} s", "Warte"]);
            painter.Draw(sound, view, [], 0, 48_000, [], 0.02);
            uint[] still = painter.Pixels.ToArray();
            NebulaGrainEvent[] grains = new NebulaGrainEvent[1_024];
            long cursor = 0;
            foreach (int note in (int[])[45, 57, 64, 69])
            {
                synthesizer.HandleEvent(new Mixer.Dsp.MidiEvent(0, Mixer.Dsp.MidiEventType.NoteOn, note, 0.8f));
            }

            for (int frame = 0; frame < 90; frame++)
            {
                synthesizer.Render(new float[512], new float[512]);
                synthesizer.Render(new float[512], new float[512]);
                synthesizer.Render(new float[512], new float[512]);
                int count = synthesizer.CopyGrains(ref cursor, grains);
                painter.Draw(sound, view, grains.AsSpan(0, count), synthesizer.RenderedFrames, 48_000, [], 0.032);
            }

            Assert.False(painter.Pixels.SequenceEqual(still));
            Assert.True(painter.IsMoving);
            savePicture(painter, order.ToString());
            for (int frame = 0; frame < 200; frame++)
            {
                painter.Draw(sound, view, [], synthesizer.RenderedFrames + (frame * 4_800L), 48_000, [], 0.1);
            }

            Assert.False(painter.IsMoving);
        }

        (double x, double y) = NebulaStagePainter.Locate(NebulaStagePainter.PictureWidth / NebulaStagePainter.DesignWidth / 2.0, 0.25, 1_562, 372);
        Assert.Equal(0.5, x, 6);
        Assert.Equal(0.25, y, 6);
        Assert.True(NebulaStagePainter.Locate(0.95, 0.5, 1_562, 372).X > 1.0);
    }

    // Zum Ansehen: legt das Bild ab, wenn die Umgebungsvariable einen Pfad nennt.
    private static void savePicture(NebulaStagePainter painter, string name)
    {
        if (Environment.GetEnvironmentVariable("AFNEBULA_PICTURE") is not { Length: > 0 } picture)
        {
            return;
        }

        using SkiaSharp.SKBitmap bitmap = new();
        bitmap.InstallPixels(new SkiaSharp.SKImageInfo(painter.Width, painter.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul), painter.PixelAddress, painter.RowBytes);
        using FileStream file = File.Create(picture + name + ".png");
        bitmap.Encode(file, SkiaSharp.SKEncodedImageFormat.Png, 90);
    }

    private static TrackViewModel nebulaTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Nebula, NebulaPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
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
