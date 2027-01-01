using System.Xml.Linq;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Swarm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor und Bühne von AF Schwarm: Fenster, Klang ändern, Flug, Akkorde, Presets, Texte und Bild.</summary>
public sealed class SwarmEditorTests
{
    [Fact]
    public void Window_ShowsTheSwarmEditor()
    {
        using MainViewModel main = createMainViewModel();
        InstrumentEditorViewModel window = openWindow(main);
        Assert.True(window.ShowsSwarmEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        SwarmEditorViewModel editor = window.SwarmEditor!;
        Assert.Equal(["tension", "size", "light", "pulse", "drive", "voices"], editor.MainMacros.Select(macro => macro.Identifier).ToArray());
        Assert.Equal(8, editor.Chords.Count);
        Assert.All(editor.Chords, chord => Assert.Equal(3, chord.Notes.Count));
        Assert.Equal(3, window.Demos.Count);
    }

    [Fact]
    public void Sound_IsEditable_Undoable_AndRevertable()
    {
        using MainViewModel main = createMainViewModel();
        InstrumentEditorViewModel window = openWindow(main);
        SwarmEditorViewModel editor = window.SwarmEditor!;
        TrackDefinition definition = window.Track.Runtime.Definition;
        editor.Layers[1].SelectSource(SwarmSource.Choir);
        Assert.Equal(SwarmSource.Choir, SwarmSerializer.TryDecode(definition.InstrumentData)!.Layers[1].Source);
        Assert.True(editor.IsEdited);
        Assert.False(string.IsNullOrEmpty(editor.SoundName));

        bool wasOn = editor.PatternSteps[1].IsOn;
        editor.PatternSteps[1].IsOn = !wasOn;
        Assert.Equal(!wasOn, editor.PatternSteps[1].IsOn);
        editor.WayOptions[2].SelectCommand.Execute(null);
        Assert.Equal(SwarmFlightWay.Scatter, editor.Sound.Way);
        editor.Layers[0].OctaveUpCommand.Execute(null);
        Assert.Equal("+1", editor.Layers[0].OctaveText);
        Assert.False(editor.Layers[0].OctaveUpCommand.CanExecute(null));

        main.UndoHistory.Undo();
        Assert.Equal(0, editor.Sound.Layers[0].Octave);
        Assert.True(window.ResetCommand.CanExecute(null));
        window.ResetCommand.Execute(null);
        Assert.Empty(definition.InstrumentData);
        Assert.False(editor.IsEdited);
        Assert.Equal(SwarmSource.Synth, editor.Sound.Layers[1].Source);
    }

    [Fact]
    public void FlightButtons_SetTheAutomatableControl()
    {
        using MainViewModel main = createMainViewModel();
        InstrumentEditorViewModel window = openWindow(main);
        SwarmEditorViewModel editor = window.SwarmEditor!;
        editor.FlightOptions[4].SelectCommand.Execute(null);
        Assert.True(editor.FlightOptions[4].IsSelected);
        Assert.Equal(4.0, window.Track.Runtime.Definition.InstrumentMacros["flight"], 6);
        Assert.Single(editor.FlightOptions, option => option.IsSelected);
    }

    [Fact]
    public async Task PresetChange_KeepsTheEditorAlive()
    {
        using MainViewModel main = createMainViewModel();
        InstrumentEditorViewModel window = openWindow(main);
        SwarmEditorViewModel editor = window.SwarmEditor!;
        await window.Track.ApplySoundAsync(new AF.Mixer.ViewModels.Editing.TrackSoundState(InstrumentKind.Swarm, "swarm.cathedral", string.Empty, string.Empty, 0), "Edit_ChangeSound");
        Assert.Same(editor, window.SwarmEditor);
        Assert.Equal(SwarmSource.Choir, editor.Sound.Layers[1].Source);

        // Die Regler im Editor sind dieselben wie auf der Karte (die Karte legt sie beim Wechsel neu an).
        Assert.Same(window.Card.Macros.First(macro => macro.Identifier == "tension"), editor.MainMacros[0]);
        Assert.Equal(95.0, editor.Layers[1].Level!.Value, 6);
    }

    [Fact]
    public void Chords_FollowTheKeyOfTheProject()
    {
        using MainViewModel main = createMainViewModel();
        InstrumentEditorViewModel window = openWindow(main);
        SwarmEditorViewModel editor = window.SwarmEditor!;
        SwarmChordViewModel first = editor.Chords[0];
        first.ToggleCommand.Execute(null);
        Assert.True(first.IsPlaying);
        editor.Chords[1].ToggleCommand.Execute(null);
        Assert.False(first.IsPlaying);
        Assert.True(editor.Chords[1].IsPlaying);
        editor.StopCommand.Execute(null);
        Assert.DoesNotContain(editor.Chords, chord => chord.IsPlaying);
    }

    /// <summary>Ein Punkt der Bühne liegt genau dort, wo die Stimme klingt.</summary>
    [Fact]
    public void Stage_ShowsEveryVoiceWhereItSounds()
    {
        SwarmSynthesizer swarm = new(new SwarmParameters { AttackMilliseconds = 5.0 });
        swarm.Prepare(48_000, 480);
        SwarmStageRenderer stage = new();
        stage.Resize(800, 360);
        stage.Draw(swarm, 0.016);
        Assert.False(stage.HasLight);

        foreach (int note in new[] { 57, 60, 64 })
        {
            swarm.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.9f));
        }

        float[] left = new float[480];
        float[] right = new float[480];
        for (int block = 0; block < 100; block++)
        {
            swarm.Render(left, right);
        }

        stage.Draw(swarm, 0.016);
        Assert.True(stage.HasLight);
        SwarmVoiceState[] voices = new SwarmVoiceState[SwarmSynthesizer.VoiceCount];
        swarm.CopyStage(voices);
        foreach (SwarmVoiceState voice in voices.Where(voice => voice.Level > 0.05f))
        {
            int column = (int)(SwarmStageRenderer.HorizontalShare(voice.Pan) * stage.Width);
            int line = (int)(SwarmStageRenderer.VerticalShare(voice.Pitch) * stage.Height);
            uint pixel = stage.Pixels[(line * stage.Width) + column];
            Assert.True(((pixel >> 16) & 0xFF) + ((pixel >> 8) & 0xFF) + (pixel & 0xFF) > 150, $"{voice}");
        }

        Assert.Equal(60.0, SwarmStageRenderer.PitchAt(SwarmStageRenderer.VerticalShare(60.0)), 9);
        Assert.Equal(-0.4, SwarmStageRenderer.PanAt(SwarmStageRenderer.HorizontalShare(-0.4)), 9);
        for (int frame = 0; frame < 200; frame++)
        {
            stage.Draw(null, 0.016);
        }

        Assert.False(stage.HasLight);
    }

    /// <summary>Alle Texte der Ansicht gibt es in beiden Sprachen.</summary>
    [Fact]
    public void Texts_ExistInBothLanguages()
    {
        string folder = RepositoryFolder();
        string view = File.ReadAllText(Path.Combine(folder, "src", "AF.Mixer.App", "Views", "SwarmEditorView.axaml"));
        List<string> needed =
        [
            .. System.Text.RegularExpressions.Regex.Matches(view, "loc:Loc ([A-Za-z_]+)").Select(match => match.Groups[1].Value),
            .. System.Text.RegularExpressions.Regex.Matches(view, "Key=\"(Help_[A-Za-z_]+)\"").Select(match => match.Groups[1].Value),
            .. SwarmMacros.Definitions.Where(definition => definition.Identifier is not ("low" or "middle" or "high")).Select(definition => "Help_SwarmMacro_" + definition.Identifier),
            .. Enum.GetNames<SwarmFlightWay>().Select(name => "Swarm_Way" + name),
            .. Enum.GetNames<SwarmEntry>().Select(name => "Swarm_Entry" + name),
            .. Enum.GetNames<SwarmChordHelper>().Select(name => "Swarm_Chord" + name),
            "Edit_SwarmSound", "Swarm_FlightBeats", "Demo_SwarmJourney", "Demo_SwarmProgression", "Demo_SwarmMelody",
        ];
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            Assert.Empty(needed.Distinct().Where(key => !keys.Contains(key)));
        }
    }

    private static InstrumentEditorViewModel openWindow(MainViewModel main)
    {
        main.AddTrack(InstrumentKind.Swarm);
        TrackViewModel track = main.Tracks[^1];
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors[^1];
    }

    internal static string RepositoryFolder()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        if (folder is null)
        {
            string sibling = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "afmixer"));
            folder = File.Exists(Path.Combine(sibling, "src", "AF.Mixer.App", "Resources", "Strings.resx")) ? sibling : null;
        }

        return folder ?? throw new InvalidOperationException("Repository nicht gefunden.");
    }

    private static MainViewModel createMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        main.SwarmPresetLibrary.FolderPath = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        return main;
    }
}
