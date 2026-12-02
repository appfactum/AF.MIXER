using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bewegung beim Spielen in AF Mono: automatisierte und modulierte Regler zeigen die klingende Stellung.</summary>
public sealed class MonoLiveMotionTests
{
    [Fact]
    public void Synthesizer_ReportsTheModulationOfTheSoundingNote()
    {
        MonoSynthParameters sound = new() { VelocityToAmplitude = 0.0 };
        sound.AmplitudeEnvelope.SustainLevel = 1.0;
        sound.ModulationSlots[0] = new MonoModulationSlot { Source = MonoModulationSource.Velocity, Destination = MonoModulationDestination.Cutoff, Amount = 0.5 };
        sound.PadAssignments[0].Destination = MonoModulationDestination.Resonance;
        sound.PadAssignments[0].Amount = 0.4;
        sound.PadX = 0.5;
        MonoSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(48_000.0, 256);
        Assert.True(double.IsNaN(synthesizer.LiveModulation(MonoModulationDestination.Cutoff)));

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 1.0f));
        Render(synthesizer, 4);
        Assert.InRange(synthesizer.LiveModulation(MonoModulationDestination.Cutoff), 0.2, 0.5);
        Assert.Equal(0.2, synthesizer.LiveModulation(MonoModulationDestination.Resonance), 6);
        Assert.Equal(0.0, synthesizer.LiveModulation(MonoModulationDestination.Feedback), 9);
        Assert.True(double.IsNaN(synthesizer.LiveModulation(MonoModulationDestination.None)));
        Assert.True(double.IsNaN(synthesizer.LiveModulation((MonoModulationDestination)999)));
    }

    [Fact]
    public void Automation_ShowsTheSoundingPosition_AndFadesAfterItStops()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = MonoTrack(main);
        MonoEditorViewModel editor = OpenEditor(main, track);
        MonoSynthesizer synthesizer = Synthesizer(track);
        MonoSynthParameters stable = (MonoSynthParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        synthesizer.LoadParameters(stable);
        MonoKnobViewModel cutoff = Knob(editor.SynthSections.First(section => section.LayoutKey == "Mono_Filter"), "Mono_Cutoff");

        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(cutoff.HasLiveMotion);

        MonoSynthParameters automated = stable.Clone();
        automated.FilterCutoffHz = 200.0;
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
    public void Modulation_OfTheSoundingNote_MovesTheKnob_InTheColourOfItsSource()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = MonoTrack(main);
        MonoEditorViewModel editor = OpenEditor(main, track);
        foreach (MonoSlotViewModel slot in editor.Modulation.AllSlots)
        {
            slot.RemoveCommand.Execute(null);
        }

        MonoKnobViewModel level = Knob(editor.SynthSections.First(section => section.LayoutKey == "Mono_Mixer"), "Mono_Osc1Level");
        editor.Change("test.level", sound =>
        {
            sound.Oscillators[0].Level = 0.3;
            sound.AmplitudeEnvelope.SustainLevel = 1.0;
        });
        ModulationGroupViewModel performance = (ModulationGroupViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "performance").Content;
        level.AcceptModulation(performance.Sources.First(source => source.SourceId == (int)MonoModulationSource.Velocity));
        Assert.True(level.HasModulation);
        Assert.Equal("Brush.Track.Orange", level.ModulationColorKey);

        MonoSynthesizer synthesizer = Synthesizer(track);
        synthesizer.LoadParameters((MonoSynthParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition));
        synthesizer.Prepare(48_000.0, 256);
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(level.HasLiveMotion);

        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 1.0f));
        Render(synthesizer, 2);
        editor.RefreshLiveControls(2_100);
        Assert.True(level.HasLiveMotion);
        Assert.True(level.LivePosition > level.Position + 0.2, $"live {level.LivePosition}, set {level.Position}");
    }

    private static void Render(MonoSynthesizer synthesizer, int blocks)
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
    private static MonoSynthesizer Synthesizer(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (MonoSynthesizer)track.Runtime.InstrumentNode.Instrument;
    }

    private static TrackViewModel MonoTrack(MainViewModel main) => main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);

    private static MonoEditorViewModel OpenEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).MonoEditor!;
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
        return main;
    }
}
