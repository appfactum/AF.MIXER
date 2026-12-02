using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Bewegung beim Spielen: automatisierte und modulierte Regler zeigen die klingende Stellung (AF Poly).</summary>
public sealed class PolyLiveMotionTests
{
    [Fact]
    public void Automation_ShowsTheSoundingPosition_AndFadesAfterItStops()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenEditor(main, track);
        PolySynthesizer synthesizer = Synthesizer(track);
        PolyParameters stable = (PolyParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        synthesizer.LoadParameters(stable);
        MonoKnobViewModel cutoff = Knob(editor, "Mono_Filter", "Mono_Cutoff");

        // Erster Blick: erst nach der kurzen Ruhezeit wird verglichen; ohne Automation bewegt sich nichts.
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(cutoff.HasLiveMotion);
        Assert.True(double.IsNaN(cutoff.LivePosition));

        // Automation (über einen Schnellregler) gibt dem Instrument einen anderen Cutoff: der Punkt wandert dorthin.
        PolyParameters automated = stable.Clone();
        automated.FilterCutoffHz = 200.0;
        synthesizer.LoadParameters(automated);
        editor.RefreshLiveControls(2_100);
        Assert.True(cutoff.HasLiveMotion);
        Assert.True(cutoff.ShowsRing);
        Assert.Equal(cutoff.Scale.ToPosition(200.0), cutoff.LivePosition, 3);
        Assert.True(Math.Abs(cutoff.Position - cutoff.LivePosition) > 0.01);

        // Zurück auf dem gespeicherten Wert: der Punkt bleibt kurz stehen und verschwindet dann.
        synthesizer.LoadParameters(stable);
        editor.RefreshLiveControls(2_500);
        Assert.True(cutoff.HasLiveMotion);
        editor.RefreshLiveControls(3_000);
        Assert.False(cutoff.HasLiveMotion, "still moving after the hold");
        Assert.Equal(cutoff.HasModulation, cutoff.ShowsRing);
    }

    [Fact]
    public void Editing_IsNotMistakenForMotion_WhileTheEngineCatchesUp()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenEditor(main, track);
        PolySynthesizer synthesizer = Synthesizer(track);
        synthesizer.LoadParameters((PolyParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition));
        MonoKnobViewModel cutoff = Knob(editor, "Mono_Filter", "Mono_Cutoff");
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);

        // Die Engine hat die Änderung noch nicht übernommen: in der Ruhezeit kein Punkt.
        cutoff.Position = 0.2;
        editor.RefreshLiveControls(2_050);
        Assert.False(cutoff.HasLiveMotion);
        synthesizer.LoadParameters((PolyParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition));
        editor.RefreshLiveControls(2_400);
        Assert.False(cutoff.HasLiveMotion);
    }

    [Fact]
    public void Modulation_OfThePlayingVoice_MovesTheKnob()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenEditor(main, track);
        MonoKnobViewModel cutoff = Knob(editor, "Mono_Filter", "Mono_Cutoff");
        foreach (PolySlotViewModel slot in editor.Slots.Where(candidate => !candidate.IsEmpty))
        {
            slot.ClearCommand.Execute(null);
        }

        ModulationGroupViewModel performance = (ModulationGroupViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "performance").Content;
        IModulationDragSource velocity = performance.Sources.First(source => source.Name == "Poly_PolyModSource_Velocity");
        cutoff.AcceptModulation(velocity);
        Assert.True(cutoff.HasModulation);

        PolySynthesizer synthesizer = Synthesizer(track);
        synthesizer.LoadParameters((PolyParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition));
        synthesizer.Prepare(48_000.0, 256);
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(cutoff.HasLiveMotion);

        AfPolyCoreTests.NoteOn(synthesizer, 60, 1.0f);
        AfPolyCoreTests.Render(synthesizer, 512);
        editor.RefreshLiveControls(2_100);
        Assert.True(cutoff.HasLiveMotion);
        Assert.Equal(Math.Min(1.0, cutoff.Position + 0.5), cutoff.LivePosition, 2);
    }

    [Fact]
    public void AutomatedCardMacros_ShowTheirMotion_AndThePadFollows()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenEditor(main, track);
        InstrumentCardViewModel card = main.InstrumentEditors.Single(window => ReferenceEquals(window.Track, track)).Card;
        InstrumentMacroViewModel padX = card.Macros.First(macro => macro.Identifier == "padX");
        InstrumentMacroViewModel brightness = card.Macros.First(macro => macro.Identifier == "brightness");
        double resting = editor.Pad.DisplayX;

        // Ohne Automation: nichts bewegt sich.
        card.RefreshLiveMacros(1_000);
        Assert.False(padX.HasLiveMotion);

        // Automation spielt Pad X = 90 und Helligkeit: beide zeigen die klingende Stellung, das Pad folgt.
        TrackRuntime runtime = track.Runtime;
        runtime.MacroAutomations = [new MacroAutomation("padX", padX.Info, new ParameterAutomation("track", "inst:padX", 0, 100, 50), 50)];
        lock (runtime.LastAppliedMacros)
        {
            runtime.LastAppliedMacros["padX"] = 90.0;
            runtime.LastAppliedMacros["brightness"] = brightness.Info.FromNormalized(Math.Clamp(brightness.KnobPosition + 0.3, 0.0, 1.0));
        }

        bool padChanged = false;
        editor.Pad.PropertyChanged += (_, args) => padChanged |= args.PropertyName == nameof(SoundPadViewModel.DisplayX);
        card.RefreshLiveMacros(1_100);
        Assert.True(padX.HasLiveMotion, $"padX {padX.KnobPosition} live {padX.LiveKnobPosition} bindings {runtime.MacroAutomations.Count} rotary {padX.IsRotary} choice {padX.IsChoice}");
        Assert.Equal(padX.Info.ToNormalized(90.0), padX.LiveKnobPosition, 3);
        Assert.Equal("Brush.Modulation", padX.LiveColorKey);
        Assert.True(brightness.HasLiveMotion, $"brightness {brightness.KnobPosition} rotary {brightness.IsRotary}");
        Assert.True(padChanged, "pad not told");
        Assert.Equal(padX.LiveKnobPosition, editor.Pad.DisplayX, 3);
        Assert.True(Math.Abs(resting - editor.Pad.DisplayX) > 0.01);

        // Die Kurve kommt beim eingestellten Wert an: der Punkt bleibt kurz stehen, damit er nicht flackert.
        lock (runtime.LastAppliedMacros)
        {
            runtime.LastAppliedMacros["padX"] = padX.Value;
        }

        card.RefreshLiveMacros(1_500);
        Assert.True(padX.HasLiveMotion, "hold");
        card.RefreshLiveMacros(2_000);
        Assert.False(padX.HasLiveMotion, "after hold");

        // Automation gelöscht: sofort in Ruhe.
        lock (runtime.LastAppliedMacros)
        {
            runtime.LastAppliedMacros["padX"] = 90.0;
        }

        card.RefreshLiveMacros(2_100);
        Assert.True(padX.HasLiveMotion, "moving again");
        runtime.MacroAutomations = [];
        card.RefreshLiveMacros(2_150);
        Assert.False(padX.HasLiveMotion, "automation removed");
        Assert.Equal(resting, editor.Pad.DisplayX, 3);
    }

    [Fact]
    public void Window_OpensLargerThanBefore_AndGrowsAnOldDefault()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        OpenEditor(main, track);
        Assert.Equal(InstrumentEditorWindowState.PolyDefaultWidth, track.Runtime.Definition.InstrumentEditor.Width);
        Assert.Equal(InstrumentEditorWindowState.PolyDefaultHeight, track.Runtime.Definition.InstrumentEditor.Height);
        Assert.Equal(1280.0, InstrumentEditorWindowState.PolyDefaultWidth);
        Assert.Equal(860.0, InstrumentEditorWindowState.PolyDefaultHeight);
    }

    // Ein Block im Instrument-Knoten übernimmt das neue Instrument (sonst erst im Audio-Thread).
    private static PolySynthesizer Synthesizer(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (PolySynthesizer)track.Runtime.InstrumentNode.Instrument;
    }

    private static MonoKnobViewModel Knob(PolyEditorViewModel editor, string sectionKey, string label)
        => (MonoKnobViewModel)editor.SynthSections.First(section => section.LayoutKey == sectionKey).AllControls.First(control => control.Label == label);

    private static PolyEditorViewModel OpenEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).PolyEditor!;
    }

    private static TrackViewModel PolyTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Poly, PolyPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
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
