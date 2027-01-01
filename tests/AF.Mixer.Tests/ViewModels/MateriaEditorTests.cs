using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.Visuals.Instruments;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Materia: Signalweg, Bühne, Material, Kopplung, Matrix, Variation, Texte und das Bild der Bühne.</summary>
public sealed class MateriaEditorTests
{
    [Fact]
    public void Window_ShowsTheEditorWithItsCards()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = materiaTrack(main);
        InstrumentEditorViewModel window = openWindow(main, track);
        MateriaEditorViewModel editor = window.MateriaEditor!;
        Assert.True(window.ShowsMateriaEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        Assert.Contains("Materia|Sound", window.LayoutScope, StringComparison.Ordinal);
        Assert.Contains("strike", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.Contains("bodyB", editor.SignalPath.Modules.Select(module => module.Id));
        Assert.All(editor.SignalPath.Modules, module => Assert.InRange(module.PrimaryControls.Count, 1, 2));
        Assert.All(editor.SynthSections, section => Assert.InRange(section.VisibleControls.Count, 1, 12));
        Assert.Equal(3, window.Demos.Count);
        editor.IsEffectsPage = true;
        Assert.Equal(4, editor.EffectSections.Count);
        editor.IsPresetsPage = true;
        Assert.True(editor.ShowsPresetsPage);
    }

    [Fact]
    public void MaterialAndShape_ChangeTheSound_AndUndoRestoresThem()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = materiaTrack(main);
        MateriaEditorViewModel editor = openWindow(main, track).MateriaEditor!;
        MateriaShape before = editor.Sound.Bodies[0].Shape;
        MateriaShape other = before == MateriaShape.Glass ? MateriaShape.Bell : MateriaShape.Glass;
        editor.MaterialA.Shapes.First(choice => choice.Shape == other).IsSelected = true;
        Assert.Equal(other, MateriaSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Bodies[0].Shape);
        Assert.True(editor.IsEdited);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, editor.Sound.Bodies[0].Shape);

        editor.MaterialA.Material = 0.0;
        Assert.StartsWith("Materia_Material_0", editor.MaterialA.MaterialText, StringComparison.Ordinal);
        editor.MaterialA.Material = 1.0;
        Assert.StartsWith("Materia_Material_4", editor.MaterialA.MaterialText, StringComparison.Ordinal);
        editor.RevertToPresetCommand.Execute(null);
        Assert.False(editor.IsEdited);
    }

    [Fact]
    public void ClickOnTheStage_SetsTheStrikePoint_AndSwitchesBodyBOn()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        MateriaEditorViewModel editor = openWindow(main, materiaTrack(main)).MateriaEditor!;
        editor.StrikeStage(false, 0.41);
        editor.ReleaseStage();
        Assert.Equal(0.41, editor.Sound.Bodies[0].Position, 3);
        Assert.Equal("bodyA", editor.SignalPath.SelectedModule!.Id);

        editor.MaterialB.IsEnabled = false;
        Assert.True(editor.IsBodyBOff);
        editor.StrikeStage(true, 0.7);
        editor.ReleaseStage();
        Assert.False(editor.IsBodyBOff);
        Assert.Equal("bodyB", editor.SignalPath.SelectedModule!.Id);
        editor.IsInteraction = true;
        Assert.Equal(MateriaCoupling.Interaction, editor.Sound.Coupling);
        Assert.False(editor.IsSeries);
    }

    [Fact]
    public void Variation_ChangesTheMaterial_ButKeepsShapesAndVolume_InOneUndoStep()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        MateriaEditorViewModel editor = openWindow(main, materiaTrack(main)).MateriaEditor!;
        string before = MateriaSerializer.Encode(editor.Sound);
        MateriaShape shape = editor.Sound.Bodies[0].Shape;
        double volume = editor.Sound.Volume;
        editor.VariationCommand.Execute(null);
        Assert.NotEqual(before, MateriaSerializer.Encode(editor.Sound));
        Assert.Equal(shape, editor.Sound.Bodies[0].Shape);
        Assert.Equal(volume, editor.Sound.Volume);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, MateriaSerializer.Encode(editor.Sound));
    }

    [Fact]
    public void EveryTextOfTheEditor_HasEnglishAndGermanText()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        MateriaEditorViewModel editor = openWindow(main, materiaTrack(main)).MateriaEditor!;
        List<string> needed = ["Edit_MateriaSound", "Materia_StageBodyBOff", .. Enumerable.Range(0, 5).Select(index => $"Materia_Material_{index}")];
        needed.AddRange(Enum.GetNames<MateriaShape>().Select(name => "Materia_MateriaShape_" + name));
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
        IEnumerable<string> sources = Directory.EnumerateFiles(Path.Combine(folder, "src", "AF.Mixer.ViewModels", "Instruments"), "Materia*.cs")
            .Append(Path.Combine(folder, "src", "AF.Mixer.App", "Views", "MateriaEditorView.axaml"));
        foreach (string source in sources)
        {
            needed.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(source), "\"((?:Help_)?Materia_[A-Za-z0-9_]*[A-Za-z0-9])\"|Loc (?<key>[A-Za-z0-9_]+)")
                .Select(match => match.Groups["key"].Success ? match.Groups["key"].Value : match.Groups[1].Value));
        }

        needed.RemoveAll(key => key is "Materia_SignalPath" or "Materia_Detail" or "Materia_ModulationStrip" or "Materia_Desc");
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            string[] missing = [.. needed.Where(key => !string.IsNullOrEmpty(key)).Distinct().Where(key => !keys.Contains(key))];
            Assert.True(missing.Length == 0, $"{file}: {string.Join(", ", missing)}");
        }
    }

    [Fact]
    public void StagePicture_MovesWithTheSound_AndLocatesClicks()
    {
        using MateriaStagePainter painter = new();
        painter.Resize(781, 177);
        float[] loud = [.. Enumerable.Range(0, MateriaSynthesizer.StagePartials).Select(partial => 0.8f / (partial + 1))];
        foreach (MateriaShape shape in Enum.GetValues<MateriaShape>())
        {
            MateriaParameters sound = new();
            sound.Bodies[0].Shape = shape;
            sound.Bodies[1].IsEnabled = true;
            painter.Draw(sound, new float[loud.Length], new float[loud.Length], default, 0.02);
            uint[] still = painter.Pixels.ToArray();
            painter.Draw(sound, loud, loud, new MateriaStageState(1, 0.9f, 0f), 0.02);
            Assert.False(painter.Pixels.SequenceEqual(still), shape.ToString());
            Assert.False(painter.Locate(0.1, shape, MateriaShape.Plate).IsBodyB);
            Assert.True(painter.Locate(0.9, shape, MateriaShape.Plate).IsBodyB);
            Assert.InRange(painter.Locate(0.02, shape, MateriaShape.Plate).Position, 0.0, 1.0);
        }
    }

    private static TrackViewModel materiaTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Materia, MateriaPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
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
