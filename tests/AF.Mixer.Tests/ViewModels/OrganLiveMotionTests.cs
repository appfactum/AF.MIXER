using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bewegung beim Spielen in der AF Organ: Regler und Zugriegel, die das Pad oder die Automation bewegt, zeigen die klingende Stellung.</summary>
public sealed class OrganLiveMotionTests
{
    [Fact]
    public void PadTarget_ShowsTheSoundingDrive_AndFadesWhenThePadRests()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = OrganTrack(main);
        OrganEditorViewModel editor = OpenEditor(main, track);
        editor.Change("test.drive", sound =>
        {
            sound.Drive = 0.2;
            foreach (OrganPadAssignment assignment in sound.PadAssignments)
            {
                assignment.Target = OrganPadTarget.None;
            }

            sound.PadAssignments[3].Target = OrganPadTarget.Drive;
            sound.PadAssignments[3].Amount = 0.5;
        });
        track.Runtime.Definition.InstrumentMacros.Remove("drive");
        TonewheelOrgan organ = Organ(track);
        TonewheelOrganParameters resting = (TonewheelOrganParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        organ.LoadParameters(resting);
        MonoKnobViewModel drive = (MonoKnobViewModel)editor.SignalPath.Modules.First(module => module.Id == "preamp").PrimaryControls[1];
        Assert.Equal("Organ_Drive", drive.LabelKey);

        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(drive.HasLiveMotion);

        // Pad Y ganz oben: die Röhre klingt um die halbe Strecke weiter offen – ein Punkt auf dem Ring.
        TonewheelOrganParameters moved = resting.Clone();
        moved.PadY = 1.0;
        organ.LoadParameters(OrganPad.Resolve(moved));
        editor.RefreshLiveControls(2_100);
        Assert.True(drive.HasLiveMotion);
        Assert.Equal(drive.Scale.ToPosition(0.7), drive.LivePosition, 3);
        Assert.Equal(0.2, drive.Value, 6);

        organ.LoadParameters(resting);
        editor.RefreshLiveControls(2_500);
        Assert.True(drive.HasLiveMotion, "hold");
        editor.RefreshLiveControls(3_000);
        Assert.False(drive.HasLiveMotion, "still moving after the hold");
    }

    [Fact]
    public void AutomatedDrawbars_MoveTheirShadow_ToWhatSounds()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = OrganTrack(main);
        OrganEditorViewModel editor = OpenEditor(main, track);
        TonewheelOrgan organ = Organ(track);
        TonewheelOrganParameters resting = (TonewheelOrganParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        organ.LoadParameters(resting);
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        double before = editor.SoundingSound.ActiveUpperDrawbars[8];

        TonewheelOrganParameters automated = resting.Clone();
        automated.ActiveUpperDrawbars[8] = before >= 4.0 ? 0.0 : 8.0;
        organ.LoadParameters(automated);
        editor.RefreshLiveControls(2_100);
        Assert.Equal(automated.ActiveUpperDrawbars[8], editor.SoundingSound.ActiveUpperDrawbars[8]);

        organ.LoadParameters(resting);
        editor.RefreshLiveControls(2_200);
        Assert.Equal(before, editor.SoundingSound.ActiveUpperDrawbars[8]);
    }

    // Ein Block im Instrument-Knoten übernimmt das neue Instrument (sonst erst im Audio-Thread).
    private static TonewheelOrgan Organ(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (TonewheelOrgan)track.Runtime.InstrumentNode.Instrument;
    }

    private static TrackViewModel OrganTrack(MainViewModel main) => main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.Organ);

    private static OrganEditorViewModel OpenEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).OrganEditor!;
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
        string empty = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = empty;
        main.OrganPresetLibrary.FolderPath = empty;
        return main;
    }
}
