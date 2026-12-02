using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Physik-Modus des Pads im Editor (gemeinsam für AF Mono, AF Organ und AF Keys).</summary>
public sealed class PadPhysicsViewModelTests
{
    [Fact]
    public void PhysicsOptions_AreForExperts_AndSwitchTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;
        Assert.False(editor.Pad.ShowsPhysicsOptions);

        main.Complexity.SetAll(ComplexityLevel.Expert);
        editor.Pad.Refresh();
        Assert.True(editor.Pad.ShowsPhysicsOptions);
        Assert.False(editor.Pad.ShowsPhysicsControls);
        Assert.Equal(0.0, editor.Pad.Surface.Height);

        editor.Pad.PhysicsEnabled.IsChecked = true;
        Assert.True(editor.Sound.PadPhysics.IsEnabled);
        Assert.True(editor.Pad.IsPhysics);
        Assert.True(editor.Pad.ShowsPhysicsControls);
        Assert.Equal(-0.5, editor.Pad.Surface.Height, 9);
        Assert.True(editor.Pad.ShowsPoint, "the ball is always visible");

        editor.Pad.PhysicsBump.Position = editor.Pad.PhysicsBump.Scale.ToPosition(0.8);
        Assert.Equal(0.8, editor.Sound.PadPhysics.BumpHeight, 9);
        Assert.Equal("+80 %", editor.Pad.PhysicsBump.ValueText);
        editor.Pad.PhysicsWalls.Select((int)PadWallMode.Wrap);
        Assert.True(editor.Pad.Surface.IsWrapping);
    }

    [Fact]
    public void Kick_RollsTheBall_AndMovesThePadAxes()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;
        editor.Pad.PhysicsEnabled.IsChecked = true;
        editor.Pad.PhysicsBump.Position = editor.Pad.PhysicsBump.Scale.ToPosition(0.0);
        editor.Pad.PhysicsLaunchAngle.Position = editor.Pad.PhysicsLaunchAngle.Scale.ToPosition(0.0);
        editor.Pad.MoveTo(0.2, 0.5);

        editor.Pad.KickCommand.Execute(null);
        for (int frame = 0; frame < 10; frame++)
        {
            editor.Pad.StepPhysics(1.0 / 60.0);
        }

        Assert.True(editor.Pad.X > 0.3, $"X {editor.Pad.X}");
        Assert.Equal(0.5, editor.Pad.Y, 2);
        Assert.True(track.Runtime.Definition.InstrumentMacros["padX"] > 30.0);

        // Loslassen federt im Physik-Modus nicht zurück: die Kugel rollt weiter.
        editor.Pad.Press(0.5, 0.5);
        editor.Pad.Drag(0.6, 0.5);
        Assert.Null(editor.Pad.Release());
    }

    [Fact]
    public void WithoutPhysics_NothingRolls()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;
        editor.Pad.MoveTo(0.3, 0.3);
        editor.Pad.KickCommand.Execute(null);
        Assert.False(editor.Pad.StepPhysics(0.1));
        Assert.Equal(0.3, editor.Pad.X, 3);
    }

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static MainViewModel CreateMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        string empty = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = empty;
        return main;
    }
}
