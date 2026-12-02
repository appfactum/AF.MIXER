using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bewegung beim Spielen in AF Wave: automatisierte und modulierte Regler, laufender Schritt, Positions-Bahn.</summary>
public sealed class WaveLiveMotionTests
{
    [Fact]
    public void Synthesizer_ReportsModulationAndStepOfTheNewestVoice()
    {
        WaveParameters sound = new() { VelocityToAmplitude = 0.0 };
        sound.Envelopes[0].SustainLevel = 1.0;
        sound.Matrix[0] = new WaveModulationSlot { Source = WaveModSource.Velocity, Destination = WaveModDestination.PositionA, Amount = 0.5 };
        sound.StepModulator.Length = 4;
        WavetableSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(48_000.0, 256);
        synthesizer.SetTempo(120.0);
        Assert.True(double.IsNaN(synthesizer.LiveModulation(WaveModDestination.PositionA)));
        Assert.Equal(-1, synthesizer.LiveStep);

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 1.0f));
        Render(synthesizer, 4);
        Assert.InRange(synthesizer.LiveModulation(WaveModDestination.PositionA), 0.2, 0.5);
        Assert.Equal(0.0, synthesizer.LiveModulation(WaveModDestination.Filter1Cutoff), 9);
        Assert.True(double.IsNaN(synthesizer.LiveModulation((WaveModDestination)999)));
        Assert.InRange(synthesizer.LiveStep, 0, 3);
    }

    [Fact]
    public void Automation_ShowsTheSoundingPosition_AndFadesAfterItStops()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenEditor(main, track);
        editor.Change("test.filter", sound => sound.Filters[0].IsEnabled = true);
        WavetableSynthesizer synthesizer = Synthesizer(track);
        WaveParameters stable = (WaveParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        synthesizer.LoadParameters(stable);
        MonoKnobViewModel cutoff = Knob(editor.SynthSections.First(section => section.LayoutKey == "Wave_Filter1"), "Wave_Cutoff");

        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(cutoff.HasLiveMotion);

        WaveParameters automated = stable.Clone();
        automated.Filters[0].CutoffHz = 200.0;
        synthesizer.LoadParameters(automated);
        editor.RefreshLiveControls(2_100);
        Assert.True(cutoff.HasLiveMotion);
        Assert.True(cutoff.ShowsRing);
        Assert.Equal(cutoff.Scale.ToPosition(200.0), cutoff.LivePosition, 3);

        synthesizer.LoadParameters(stable);
        editor.RefreshLiveControls(2_500);
        Assert.True(cutoff.HasLiveMotion, "hold");
        editor.RefreshLiveControls(3_000);
        Assert.False(cutoff.HasLiveMotion, "still moving after the hold");

        // Eine Änderung im Editor ist keine Bewegung, solange die Engine sie noch nicht übernommen hat.
        cutoff.Position = 0.2;
        editor.RefreshLiveControls(3_050);
        Assert.False(cutoff.HasLiveMotion);
    }

    [Fact]
    public void Modulation_OfThePlayingVoice_MovesTheKnob_AndTheStepIsHighlighted()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenEditor(main, track);
        foreach (WaveMatrixSlotViewModel slot in editor.Modulation.Slots)
        {
            slot.RemoveCommand.Execute(null);
        }

        MonoKnobViewModel level = Knob(editor.Oscillators[0].Section, "Wave_Level");
        editor.Change("test.level", sound => sound.Oscillators[0].Level = 0.3);
        ModulationGroupViewModel performance = (ModulationGroupViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "performance").Content;
        level.AcceptModulation(performance.Sources.First(source => source.SourceId == (int)WaveModSource.Velocity));
        Assert.True(level.HasModulation);
        Assert.Equal("Brush.Track.Orange", level.ModulationColorKey);

        WavetableSynthesizer synthesizer = Synthesizer(track);
        synthesizer.LoadParameters((WaveParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition));
        synthesizer.Prepare(48_000.0, 256);
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(level.HasLiveMotion);
        Assert.Equal(-1, editor.Modulation.Steps.HighlightedIndex);

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 1.0f));
        Render(synthesizer, 2);
        editor.RefreshLiveControls(2_100);
        Assert.True(level.HasLiveMotion);
        Assert.True(level.LivePosition > level.Position + 0.2, $"live {level.LivePosition}, set {level.Position}");
        Assert.InRange(editor.Modulation.Steps.HighlightedIndex, 0, editor.Sound.StepModulator.Length - 1);
    }

    [Fact]
    public void ModulatedPosition_ShowsItsPathInTheWaveStack()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenEditor(main, track);
        foreach (WaveMatrixSlotViewModel slot in editor.Modulation.Slots)
        {
            slot.RemoveCommand.Execute(null);
        }

        WaveOscillatorCardViewModel oscillator = editor.Oscillators[0];
        editor.Change("test.position", sound => sound.Oscillators[0].Position = 0.4);
        Assert.False(oscillator.HasPositionBand);
        Assert.True(double.IsNaN(oscillator.PositionBandFrom));

        ModulatorSetViewModel envelopes = editor.Envelopes;
        Knob(oscillator.Section, "Wave_Position").AcceptModulation(envelopes.Items[0]);
        Assert.True(oscillator.HasPositionBand);
        Assert.Equal(0.4, oscillator.PositionBandFrom, 6);
        Assert.Equal(0.9, oscillator.PositionBandTo, 6);
        Assert.Equal("Brush.Track.Amber", oscillator.PositionBandColorKey);
    }

    private static void Render(WavetableSynthesizer synthesizer, int blocks)
    {
        float[] left = new float[256];
        float[] right = new float[256];
        for (int block = 0; block < blocks; block++)
        {
            synthesizer.Render(left, right);
        }
    }

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label)
        => (MonoKnobViewModel)section.AllControls.First(control => control.LabelKey == label);

    // Ein Block im Instrument-Knoten übernimmt das neue Instrument (sonst erst im Audio-Thread).
    private static WavetableSynthesizer Synthesizer(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (WavetableSynthesizer)track.Runtime.InstrumentNode.Instrument;
    }

    private static TrackViewModel WaveTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Wavetable, "wave.wide-saw", string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static WaveEditorViewModel OpenEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).WaveEditor!;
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
        main.WavePresetLibrary.FolderPath = empty;
        main.PolyPresetLibrary.FolderPath = empty;
        return main;
    }
}
