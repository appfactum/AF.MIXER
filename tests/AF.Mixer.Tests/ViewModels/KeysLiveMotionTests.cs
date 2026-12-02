using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bewegung beim Spielen in der AF Keys: Regler, die das Pad oder die Automation bewegt, zeigen die klingende Stellung.</summary>
public sealed class KeysLiveMotionTests
{
    [Fact]
    public void PadTarget_ShowsTheSoundingLid_OnTheKnobAndInThePicture_AndFadesWhenThePadRests()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = KeysTrack(main);
        KeysEditorViewModel editor = OpenEditor(main, track);
        editor.Families.Single(family => family.Family == KeysFamily.Grand).IsSelected = true;
        editor.Change("test.lid", sound =>
        {
            sound.LayerA.Lid = 0.4;
            foreach (KeysPadAssignment assignment in sound.PadAssignments)
            {
                assignment.Target = KeysPadTarget.None;
            }

            sound.PadAssignments[3].Target = KeysPadTarget.Lid;
            sound.PadAssignments[3].Amount = 0.5;
        });
        KeysInstrument instrument = Instrument(track);
        KeysParameters resting = (KeysParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        instrument.LoadParameters(resting);
        SoundModuleViewModel mechanics = editor.SignalPath.Modules.First(module => module.Id == "mechanics");
        MonoKnobViewModel lid = (MonoKnobViewModel)mechanics.PrimaryControls[0];
        KeysMechanicsDisplayViewModel picture = (KeysMechanicsDisplayViewModel)mechanics.Display!;
        Assert.Equal("Keys_Lid", lid.LabelKey);

        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(lid.HasLiveMotion);
        Assert.False(picture.HasSoundingLid);

        // Pad Y ganz oben: der Deckel klingt um die halbe Strecke weiter offen – ein Punkt auf dem Ring, gestrichelt im Bild.
        KeysParameters moved = resting.Clone();
        moved.PadY = 1.0;
        instrument.LoadParameters(KeysPad.Resolve(moved));
        editor.RefreshLiveControls(2_100);
        Assert.True(lid.HasLiveMotion);
        Assert.Equal(lid.Scale.ToPosition(0.9), lid.LivePosition, 3);
        Assert.Equal(0.4, lid.Value, 6);
        Assert.True(picture.HasSoundingLid);
        Assert.True(picture.SoundingLidEndY < picture.LidEndY);

        instrument.LoadParameters(resting);
        editor.RefreshLiveControls(2_500);
        Assert.True(lid.HasLiveMotion, "hold");
        Assert.False(picture.HasSoundingLid);
        editor.RefreshLiveControls(3_000);
        Assert.False(lid.HasLiveMotion, "still moving after the hold");
    }

    [Fact]
    public void AutomatedCardBrightness_MovesThePointOnTheBrightnessKnob()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = KeysTrack(main);
        KeysEditorViewModel editor = OpenEditor(main, track);
        track.Runtime.Definition.InstrumentMacros["brightness"] = 40.0;
        editor.RefreshFromCard();
        KeysInstrument instrument = Instrument(track);
        KeysParameters resting = (KeysParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        instrument.LoadParameters(resting);
        MonoKnobViewModel brightness = (MonoKnobViewModel)editor.SignalPath.Modules.First(module => module.Id == "instrument").PrimaryControls[0];
        Assert.Equal("Keys_Brightness", brightness.LabelKey);
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(brightness.HasLiveMotion);

        // Die Automation der Karte spielt gerade 80 %: Punkt bei 80 %, der Wert unter dem Regler bleibt der gespeicherte.
        KeysParameters automated = resting.Clone();
        automated.LayerA.Brightness = 0.8;
        instrument.LoadParameters(automated);
        editor.RefreshLiveControls(2_100);
        Assert.True(brightness.HasLiveMotion);
        Assert.Equal(0.8, brightness.LivePosition, 3);
        Assert.Equal(0.4, brightness.Value, 6);
    }

    // Ein Block im Instrument-Knoten übernimmt das neue Instrument (sonst erst im Audio-Thread).
    private static KeysInstrument Instrument(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (KeysInstrument)track.Runtime.InstrumentNode.Instrument;
    }

    private static TrackViewModel KeysTrack(MainViewModel main) => main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.Keys);

    private static KeysEditorViewModel OpenEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).KeysEditor!;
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
        main.KeysPresetLibrary.FolderPath = empty;
        return main;
    }
}
