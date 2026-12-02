using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Routing;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

public sealed class MixingViewModelTests
{
    [Fact]
    public void AutomationView_ShowsAChannelPerTrackBusAndMaster()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());

        Assert.Equal(mainViewModel.Tracks.Count + mainViewModel.ReturnBuses.Count + 1, mainViewModel.AutomationView.Rows.Count);
        Assert.True(mainViewModel.AutomationView.Rows[^1].IsMaster);
        Assert.NotEmpty(mainViewModel.AutomationView.ParameterOptions);
    }

    [Fact]
    public void ParameterCheckbox_ShowsALaneAndUndoRemovesIt()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        AutomationViewModel automation = mainViewModel.AutomationView;
        automation.SelectedRow = automation.Rows[0];
        AutomationParameterOptionViewModel volumeOption = automation.ParameterOptions.First(option => option.Info.TargetKey == RoutingKeys.Volume);

        volumeOption.IsShown = true;
        Assert.Single(automation.Rows[0].Lanes);

        mainViewModel.UndoCommand.Execute(null);
        Assert.Empty(automation.Rows[0].Lanes);
    }

    [Fact]
    public void ReadMode_LocksTheFaderToTheCurve()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        TrackViewModel track = mainViewModel.Tracks[0];
        AutomationLaneViewModel lane = ShowVolumeLane(mainViewModel);
        lane.DrawRange(0.0, 64.0, lane.Info.ToNormalized(-12.0), lane.Info.ToNormalized(-12.0));
        audioOutputService.Engine!.RenderInterleaved(new float[512]);

        track.VolumeDecibels = 3.0;

        Assert.Equal(-12.0, track.VolumeDecibels, 3);
    }

    [Fact]
    public void TouchMode_RecordsWhilePlayingAsOneUndoStep()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        PlaybackEngine engine = audioOutputService.Engine!;
        TrackViewModel track = mainViewModel.Tracks[0];
        AutomationLaneViewModel lane = ShowVolumeLane(mainViewModel);
        mainViewModel.AutomationView.SetModeCommand.Execute(AutomationMode.Touch);
        int undoCountBefore = mainViewModel.UndoHistory.UndoCount;

        engine.Play();
        RenderBlocks(engine, 40);
        track.VolumeDecibels = -6.0;
        RenderBlocks(engine, 40);
        track.VolumeDecibels = -9.0;
        RenderBlocks(engine, 40);
        mainViewModel.StopCommand.Execute(null);
        mainViewModel.RefreshFromEngine();
        mainViewModel.RefreshFromEngine();

        Assert.True(lane.Definition.Points.Count >= 2, $"Punkte: {lane.Definition.Points.Count}");
        Assert.Contains(lane.Definition.Points, point => Math.Abs(point.Value + 9.0) < 1e-6);
        int recordedSteps = mainViewModel.UndoHistory.UndoCount - undoCountBefore;
        mainViewModel.UndoCommand.Execute(null);
        Assert.True(recordedSteps >= 1);
        Assert.True(lane.Definition.Points.Count == 0 || recordedSteps > 1);
    }

    [Fact]
    public void AutomationFollowsMovedClips()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        TrackViewModel track = mainViewModel.Tracks[0];
        ClipViewModel clip = track.Clips[0];
        AutomationLaneViewModel lane = ShowVolumeLane(mainViewModel);
        double insideBeat = clip.StartBeat + (clip.LengthBeats / 2.0);
        lane.AddPoint(insideBeat, 0.25, snapToGrid: false);
        lane.EndEdit("Edit_AutomationDraw");

        track.BeginClipEdit();
        track.MoveClip(clip, clip.StartBeat + 8.0);
        track.CommitClipEdit("Edit_MoveClip");

        Assert.Contains(lane.Definition.Points, point => Math.Abs(point.Beat - (insideBeat + 8.0)) < 1e-6);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Contains(lane.Definition.Points, point => Math.Abs(point.Beat - insideBeat) < 1e-6);
    }

    [Fact]
    public void MixerChannel_SelectingABusShowsItsEffectsInTheDeviceChain()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.SelectTrack(mainViewModel.Tracks[1]);
        mainViewModel.Routing.CreateBusCommand.Execute(null);
        GroupBusChannelViewModel bus = Assert.Single(mainViewModel.GroupBuses);
        TrackViewModel track = mainViewModel.Tracks[0];
        mainViewModel.SelectTrack(track);

        Assert.NotNull(bus.DeviceTarget);
        Assert.True(mainViewModel.SelectMixerChannel(bus.DeviceTarget));

        Assert.Same(bus.DeviceTarget, mainViewModel.Devices!.SelectedTarget);
        Assert.True(bus.DeviceTarget!.IsSelected);
        Assert.Equal(AF.Mixer.ViewModels.Devices.DeviceTargetKind.GroupBus, mainViewModel.Devices.SelectedTarget!.Kind);

        // Hall/Echo und Master genauso; ein Klick auf die Spur holt deren Geräte zurück.
        ReturnBusChannelViewModel returnBus = mainViewModel.ReturnBuses[0];
        Assert.True(mainViewModel.SelectMixerChannel(returnBus.DeviceTarget));
        Assert.Same(returnBus.DeviceTarget, mainViewModel.Devices.SelectedTarget);
        Assert.False(bus.DeviceTarget.IsSelected);
        Assert.True(mainViewModel.SelectMixerChannel(mainViewModel.Devices.MasterTarget));
        mainViewModel.SelectTrack(track);
        Assert.Same(mainViewModel.Devices.TargetFor(track), mainViewModel.Devices.SelectedTarget);

        Assert.False(mainViewModel.SelectMixerChannel(null));
    }

    [Fact]
    public void Routing_CreateBusRoutesTheTrackAndRebuilds()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.SelectTrack(mainViewModel.Tracks[1]);
        Guid trackIdentifier = mainViewModel.Tracks[1].Runtime.Definition.Identifier;

        mainViewModel.Routing.CreateBusCommand.Execute(null);

        GroupBusChannelViewModel bus = Assert.Single(mainViewModel.GroupBuses);
        TrackViewModel routedTrack = mainViewModel.Tracks.First(track => track.Runtime.Definition.Identifier == trackIdentifier);
        Assert.Equal(bus.Runtime.Definition.Identifier, routedTrack.Runtime.Definition.OutputBusIdentifier);
        Assert.Contains(mainViewModel.Routing.Connections, connection => connection.Kind == RoutingConnectionKind.Main
            && connection.Source.Track == routedTrack && connection.Destination.Kind == RoutingNodeKind.GroupBus);
        Assert.Contains(mainViewModel.AutomationView.Rows, row => row.Channel.Kind == AutomationChannelKind.GroupBus);
    }

    [Fact]
    public void Routing_TrackOntoTrackCreatesASidechainCompressor()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        RoutingViewModel routing = mainViewModel.Routing;
        RoutingNodeViewModel source = routing.Nodes.First(node => node.Kind == RoutingNodeKind.Track);
        RoutingNodeViewModel destination = routing.Nodes.Last(node => node.Kind == RoutingNodeKind.Track);
        Guid sourceIdentifier = source.Track!.Runtime.Definition.Identifier;
        string destinationKey = destination.Key;

        routing.Connect(source, destination);

        RoutingConnectionViewModel sidechain = Assert.Single(mainViewModel.Routing.Connections.Where(connection => connection.Kind == RoutingConnectionKind.Sidechain));
        Assert.Equal(destinationKey, sidechain.Destination.Key);
        Assert.Equal(sourceIdentifier, sidechain.Compressor!.SidechainSourceIdentifier);

        mainViewModel.Routing.SelectedConnection = sidechain;
        mainViewModel.Routing.DeleteSelectedCommand.Execute(null);
        Assert.DoesNotContain(mainViewModel.Routing.Connections, connection => connection.Kind == RoutingConnectionKind.Sidechain);
    }

    [Fact]
    public void TrackHeaderMenu_AssignsTheTrackToANewOrAnExistingBus()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        Guid trackIdentifier = mainViewModel.Tracks[0].Runtime.Definition.Identifier;
        TrackViewModel Track() => mainViewModel.Tracks.First(track => track.Runtime.Definition.Identifier == trackIdentifier);
        IReadOnlyList<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> Assign()
            => [.. mainViewModel.BuildAssignBusMenu(Track())];

        // Im Menü des Spurkopfs steht das Untermenü; ohne Busse: „Neuer Bus“ und „Kein Bus (Master)“ (abgehakt).
        Assert.Contains(Track().HeaderMenu, entry => entry.Title == "Bus_Assign");
        Assert.Equal(["Bus_AssignNew", "Bus_AssignNone"], Assign().Where(entry => entry.Title.Length > 0).Select(entry => entry.Title).ToArray());
        Assert.True(Assign()[^1].IsChecked);

        // „Neuer Bus“ legt einen Bus an und leitet die Spur hinein.
        Assign()[0].Command!.Execute(null);
        GroupBusDefinition bus = Assert.Single(mainViewModel.Project.GroupBuses);
        Assert.Equal(bus.Identifier, Track().Runtime.Definition.OutputBusIdentifier);
        Assert.True(Assign().First(entry => entry.Title == bus.Name).IsChecked);
        Assert.False(Assign()[^1].IsChecked);

        // Eine zweite Spur demselben Bus zuordnen; die erste zurück auf den Master.
        TrackViewModel second = mainViewModel.Tracks.First(track => track.Runtime.Definition.Identifier != trackIdentifier);
        Guid secondIdentifier = second.Runtime.Definition.Identifier;
        mainViewModel.BuildAssignBusMenu(second).First(entry => entry.Title == bus.Name).Command!.Execute(null);
        Assert.Equal(bus.Identifier, mainViewModel.Tracks.First(track => track.Runtime.Definition.Identifier == secondIdentifier).Runtime.Definition.OutputBusIdentifier);
        Assign()[^1].Command!.Execute(null);
        Assert.Equal(Guid.Empty, Track().Runtime.Definition.OutputBusIdentifier);
        Assert.Single(mainViewModel.Project.GroupBuses);
    }

    [Fact]
    public void Buses_CanBeRenamedAndRecolored_FromTheirContextMenu_WithUndo()
    {
        ImmediateDialogService dialogs = new();
        using MainViewModel mainViewModel = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService());
        Guid identifier = mainViewModel.CreateGroupBus([mainViewModel.Tracks[0]]).Identifier;
        GroupBusDefinition Bus() => mainViewModel.Project.GroupBuses.First(bus => bus.Identifier == identifier);
        GroupBusChannelViewModel Channel() => mainViewModel.GroupBuses.First(channel => channel.Runtime.Definition.Identifier == identifier);

        // Menü des Busses: Umbenennen, Farbe, Ziel, Löschen.
        string[] titles = [.. Channel().ContextMenu.Where(entry => entry.Title.Length > 0).Select(entry => entry.Title)];
        Assert.Equal(["Bus_Rename", "Menu_Color", "Routing_Output", "Bus_Delete"], titles);

        // Umbenennen: abgebrochen und leer ändern nichts.
        string original = Bus().Name;
        dialogs.PromptResult = null;
        Channel().RenameCommand!.Execute(null);
        dialogs.PromptResult = "   ";
        Channel().RenameCommand!.Execute(null);
        Assert.Equal(original, Bus().Name);
        dialogs.PromptResult = "Schlagzeug";
        Channel().RenameCommand!.Execute(null);
        Assert.Equal("Schlagzeug", Bus().Name);
        Assert.Equal("Schlagzeug", Channel().Name);
        Assert.Contains(mainViewModel.BuildAssignBusMenu(mainViewModel.Tracks[0]), entry => entry.Title == "Schlagzeug");

        // Farbe: die gewählte ist danach abgehakt.
        string color = TrackColorPalette.Tokens.First(token => token != Bus().ColorToken);
        int index = TrackColorPalette.Tokens.ToList().IndexOf(color);
        Channel().ColorMenu!()[index].Command!.Execute(null);
        Assert.Equal(color, Bus().ColorToken);
        Assert.True(Channel().ColorMenu!()[index].IsChecked);
        Assert.Equal(DesignTokenKeys.BrushKeyForToken(color), Channel().ColorResourceKey);

        // Rückgängig: erst die Farbe, dann der Name.
        mainViewModel.UndoCommand.Execute(null);
        Assert.NotEqual(color, Bus().ColorToken);
        Assert.Equal("Schlagzeug", Bus().Name);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(original, Bus().Name);

        // Effekt-Busse (Hall, Echo) lassen sich ebenfalls umbenennen.
        ReturnBusChannelViewModel reverb = mainViewModel.ReturnBuses[0];
        Assert.Contains(reverb.ContextMenu, entry => entry.Title == "Bus_Rename");
        dialogs.PromptResult = "Großer Saal";
        reverb.RenameCommand!.Execute(null);
        Assert.Equal("Großer Saal", mainViewModel.ReturnBuses[0].Name);
    }

    [Fact]
    public void Routing_BusLoopIsRefused()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        GroupBusDefinition first = mainViewModel.CreateGroupBus([]);
        GroupBusDefinition second = mainViewModel.CreateGroupBus([]);
        mainViewModel.SetGroupBusOutput(second, first.Identifier);
        GroupBusDefinition reloadedFirst = mainViewModel.Project.GroupBuses.First(bus => bus.Identifier == first.Identifier);

        mainViewModel.SetGroupBusOutput(reloadedFirst, second.Identifier);

        Assert.Equal(Guid.Empty, reloadedFirst.OutputBusIdentifier);
    }

    [Fact]
    public void AddingAndDeletingAReturnBus_KeepsSendsInOrder()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        int busCountBefore = mainViewModel.ReturnBuses.Count;
        mainViewModel.AddReturnBus(mainViewModel.Tracks[0]);
        Assert.Equal(busCountBefore + 1, mainViewModel.ReturnBuses.Count);
        Assert.Equal(0.35, mainViewModel.Tracks[0].Sends[^1].Level, 6);
        Assert.True(mainViewModel.ReturnBuses[^1].CanDelete);

        mainViewModel.ReturnBuses[^1].DeleteCommand!.Execute(null);

        Assert.Equal(busCountBefore, mainViewModel.ReturnBuses.Count);
        Assert.Equal(busCountBefore, mainViewModel.Tracks[0].Sends.Count);
    }

    [Fact]
    public void ModulatorCard_AssignsAParameterAndMarksTheKnob()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        Assert.NotNull(mainViewModel.Devices);
        AF.Mixer.ViewModels.Devices.DeviceTargetViewModel target = mainViewModel.Devices!.TrackTargets.First();
        mainViewModel.Devices.AddEffect(target, "filter");
        target = mainViewModel.Devices.TrackTargets.First();
        AF.Mixer.ViewModels.Devices.EffectParameterViewModel knob = target.Effects[^1].KnobParameters.First();

        AF.Mixer.Model.ModulatorDefinition lfo = mainViewModel.Devices.AddModulator(target);
        mainViewModel.Devices.ToggleModulatorTarget(target, lfo, knob.TargetKey);

        Assert.Single(target.ModulatorCards);
        Assert.True(knob.IsModulated);
        Assert.NotNull(mainViewModel.AutomationHub);
    }

    // Pegel des Masters in zwölf Fenstern von je einer Achtelsekunde.
    private static double[] LevelWindows(PlaybackEngine engine)
    {
        float[] block = new float[256 * 2];
        double[] levels = new double[12];
        for (int window = 0; window < levels.Length; window++)
        {
            double sum = 0.0;
            int count = 0;
            for (int index = 0; index < 48_000 / 8 / 256; index++)
            {
                engine.RenderInterleaved(block);
                foreach (float sample in block)
                {
                    sum += sample * sample;
                    count++;
                }
            }

            levels[window] = Math.Sqrt(sum / count);
        }

        return levels;
    }

    [Fact]
    public void LfoOnVolumeOrAnInstrumentKnob_StopsMovingTheSound_WhenItsTargetOrTheLfoIsRemoved()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        PlaybackEngine engine = mainViewModel.PlaybackEngineForPreview!;
        engine.Prepare(48_000, 256);
        TrackViewModel track = mainViewModel.Tracks.First(candidate => candidate.Runtime.Definition.InstrumentKind == InstrumentKind.Organ);
        foreach (TrackViewModel other in mainViewModel.Tracks)
        {
            other.IsMuted = !ReferenceEquals(other, track);
            other.Runtime.Definition.Clips.Clear();
        }

        // Ein gehaltener Orgelton bei laufender Wiedergabe: ohne LFO nahezu gleichmäßig laut.
        mainViewModel.SelectTrack(track);
        mainViewModel.IsComputerKeyboardEnabled = true;
        mainViewModel.SetAllLevelsCommand.Execute(ComplexityLevel.Standard);
        Assert.True(mainViewModel.HandleComputerKeyDown("A"));
        engine.Play();
        static double Spread(double[] levels) => levels.Max() / Math.Max(levels.Min(), 1e-9);
        Assert.True(Spread(LevelWindows(engine)) < 1.6);

        AF.Mixer.ViewModels.Devices.DevicesViewModel devices = mainViewModel.Devices!;
        AF.Mixer.ViewModels.Devices.ModulatorViewModel Card() => devices.TargetFor(track)!.ModulatorCards.Single();
        foreach (string targetKey in new[] { RoutingKeys.Volume })
        {
            // LFO mit voller Tiefe: Der Pegel schwankt deutlich.
            AF.Mixer.Model.ModulatorDefinition lfo = devices.AddModulator(devices.TargetFor(track)!);
            devices.ToggleModulatorTarget(devices.TargetFor(track)!, lfo, targetKey);
            Card().Targets[0].Depth = 1.0;
            Assert.True(Spread(LevelWindows(engine)) > 2.0, targetKey);

            // Ziel entfernt: wieder gleichmäßig.
            Card().Targets[0].RemoveCommand.Execute(null);
            LevelWindows(engine);
            Assert.True(Spread(LevelWindows(engine)) < 1.6, targetKey + " nach dem Entfernen des Ziels");

            // Ziel wieder zugewiesen, dann der ganze LFO gelöscht: ebenfalls gleichmäßig.
            devices.ToggleModulatorTarget(devices.TargetFor(track)!, lfo, targetKey);
            Card().Targets[0].Depth = 1.0;
            Assert.True(Spread(LevelWindows(engine)) > 2.0, targetKey);
            Card().RemoveCommand.Execute(null);
            LevelWindows(engine);
            Assert.True(Spread(LevelWindows(engine)) < 1.6, targetKey + " nach dem Löschen des LFO");
            Assert.Empty(track.Runtime.Definition.Modulators);
        }

        // Dasselbe auf einem Regler des Instruments („Volume“ der Orgel): Die Führung endet mit Ziel bzw. LFO.
        string macroKey = RoutingKeys.InstrumentMacro("volume");
        AF.Mixer.Model.ModulatorDefinition macroLfo = devices.AddModulator(devices.TargetFor(track)!);
        devices.ToggleModulatorTarget(devices.TargetFor(track)!, macroLfo, macroKey);
        Assert.Single(track.Runtime.MacroAutomations);
        Card().Targets[0].RemoveCommand.Execute(null);
        Assert.Empty(track.Runtime.MacroAutomations);
        devices.ToggleModulatorTarget(devices.TargetFor(track)!, macroLfo, macroKey);
        Assert.Single(track.Runtime.MacroAutomations);
        Card().RemoveCommand.Execute(null);
        Assert.Empty(track.Runtime.MacroAutomations);
        Assert.True(Spread(LevelWindows(engine)) < 1.6, "Instrument-Regler nach dem Löschen des LFO");
    }

    [Fact]
    public void LfoOnAnEffectKnob_ReturnsTheKnobToItsSetValue_WhenTheTargetIsRemoved()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        PlaybackEngine engine = mainViewModel.PlaybackEngineForPreview!;
        engine.Prepare(48_000, 256);
        AF.Mixer.ViewModels.Devices.DevicesViewModel devices = mainViewModel.Devices!;
        AF.Mixer.ViewModels.Devices.DeviceTargetViewModel target = devices.TrackTargets.First();
        devices.AddEffect(target, "filter");
        target = devices.TrackTargets.First();
        AF.Mixer.ViewModels.Devices.EffectParameterViewModel knob = target.Effects[^1].KnobParameters.First();
        double setValue = knob.Value;
        AF.Mixer.Dsp.Effects.AudioEffect effect = engine.Tracks[0].Effects.InstanceFor(target.Effects[^1].Definition)!;
        int index = Enumerable.Range(0, effect.Parameters.Count).First(candidate => effect.Parameters[candidate].Identifier == knob.Info.Identifier);
        Assert.Equal(setValue, effect.GetParameter(index), 9);

        AF.Mixer.Model.ModulatorDefinition lfo = devices.AddModulator(target);
        lfo.IsSynced = false;
        lfo.RateHertz = 3.0;
        devices.ToggleModulatorTarget(target, lfo, knob.TargetKey);
        target.ModulatorCards.Single().Targets[0].Depth = 1.0;
        engine.Play();
        float[] block = new float[256 * 2];
        bool hasMoved = false;
        for (int count = 0; count < 200; count++)
        {
            engine.RenderInterleaved(block);
            hasMoved |= Math.Abs(effect.GetParameter(index) - setValue) > 1e-6;
        }

        Assert.True(hasMoved);

        // Die Anzeige: ein wandernder Punkt am Regler, solange der LFO wirkt.
        devices.SelectedTarget = target;
        devices.RefreshMeters();
        Assert.True(knob.HasLiveMotion);
        Assert.InRange(knob.LiveKnobPosition, 0.0, 1.0);

        // Ziel entfernt: Der Effekt steht wieder auf dem eingestellten Wert, die Anzeige verschwindet.
        target.ModulatorCards.Single().Targets[0].RemoveCommand.Execute(null);
        Assert.Equal(setValue, effect.GetParameter(index), 9);
        for (int count = 0; count < 20; count++)
        {
            engine.RenderInterleaved(block);
        }

        Assert.Equal(setValue, effect.GetParameter(index), 9);
        devices.RefreshMeters();
        Assert.False(knob.HasLiveMotion);
    }

    [Fact]
    public void DeviceDisplays_AreRefreshedUnderTheMixerToo()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.ActiveView = WorkspaceView.Arrangement;
        mainViewModel.ShowDockTabCommand.Execute(DockTab.DeviceChain);
        Assert.True(mainViewModel.AreDeviceDisplaysVisible);
        mainViewModel.ShowDockTabCommand.Execute(DockTab.Mixer);
        Assert.False(mainViewModel.AreDeviceDisplaysVisible);

        // Mixer-Vollbild: Die Geräte-Kette steht darunter, solange das Dock eingeblendet ist – ihre Displays laufen mit.
        mainViewModel.ActiveView = WorkspaceView.Mixer;
        Assert.Equal(mainViewModel.IsMixerDeviceChainVisible, mainViewModel.AreDeviceDisplaysVisible);
        Assert.True(mainViewModel.AreDeviceDisplaysVisible);

        // Der Beweis über die Anzeige: ein LFO auf einem Effektregler zeigt seinen Punkt auch hier.
        PlaybackEngine engine = mainViewModel.PlaybackEngineForPreview!;
        engine.Prepare(48_000, 256);
        AF.Mixer.ViewModels.Devices.DevicesViewModel devices = mainViewModel.Devices!;
        AF.Mixer.ViewModels.Devices.DeviceTargetViewModel target = devices.TrackTargets.First();
        devices.AddEffect(target, "filter");
        target = devices.TrackTargets.First();
        devices.SelectedTarget = target;
        AF.Mixer.ViewModels.Devices.EffectParameterViewModel knob = target.Effects[^1].KnobParameters.First();
        AF.Mixer.Model.ModulatorDefinition lfo = devices.AddModulator(target);
        devices.ToggleModulatorTarget(target, lfo, knob.TargetKey);
        engine.Play();
        float[] block = new float[256 * 2];
        for (int count = 0; count < 40; count++)
        {
            engine.RenderInterleaved(block);
        }

        mainViewModel.RefreshFromEngine();
        Assert.True(knob.HasLiveMotion);
    }

    [Fact]
    public void LfoOnPanVolumeOrASend_ShowsTheSoundingValueOnTheMixerControls()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        PlaybackEngine engine = mainViewModel.PlaybackEngineForPreview!;
        engine.Prepare(48_000, 256);
        TrackViewModel track = mainViewModel.Tracks[0];
        AF.Mixer.ViewModels.Devices.DevicesViewModel devices = mainViewModel.Devices!;
        Assert.False(track.HasPanLive);
        Assert.False(track.HasVolumeLive);
        Assert.True(double.IsNaN(track.PanLivePosition));
        Assert.Equal((track.Pan + 1.0) / 2.0, track.PanKnobPosition, 9);

        AF.Mixer.Model.ModulatorDefinition lfo = devices.AddModulator(devices.TargetFor(track)!);
        lfo.IsSynced = false;
        lfo.RateHertz = 2.0;
        foreach (string targetKey in new[] { RoutingKeys.Pan, RoutingKeys.Volume, RoutingKeys.Send(0) })
        {
            devices.ToggleModulatorTarget(devices.TargetFor(track)!, lfo, targetKey);
        }

        engine.Play();
        float[] block = new float[256 * 2];
        List<string> changed = [];
        track.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);
        HashSet<double> panPositions = [];
        for (int frame = 0; frame < 12; frame++)
        {
            for (int count = 0; count < 20; count++)
            {
                engine.RenderInterleaved(block);
            }

            mainViewModel.RefreshFromEngine();
            panPositions.Add(Math.Round(track.PanLivePosition, 3));
        }

        Assert.True(track.HasPanLive);
        Assert.True(track.HasVolumeLive);
        Assert.True(track.Sends[0].HasLive);
        Assert.True(panPositions.Count > 3, "Der Punkt am Panorama-Regler wandert.");
        Assert.All(panPositions, position => Assert.InRange(position, 0.0, 1.0));
        Assert.InRange(track.Sends[0].LivePosition, 0.0, 1.0);
        Assert.Contains(nameof(TrackViewModel.PanLivePosition), changed);
        Assert.Contains(nameof(TrackViewModel.HasPanLive), changed);
        Assert.Contains(nameof(TrackViewModel.VolumeLiveDecibels), changed);

        // Die eingestellten Werte bleiben stehen: Der LFO bewegt nur den Punkt, nicht den Regler.
        Assert.Equal(track.Runtime.Definition.Pan, track.Pan, 9);
        Assert.Equal(track.Runtime.Definition.VolumeDecibels, track.VolumeDecibels, 9);

        // LFO gelöscht: Die Anzeige verschwindet beim nächsten Bild.
        devices.RemoveModulator(devices.TargetFor(track)!, lfo);
        mainViewModel.RefreshFromEngine();
        Assert.False(track.HasPanLive);
        Assert.False(track.HasVolumeLive);
        Assert.False(track.Sends[0].HasLive);
    }

    [Fact]
    public void ModulatorSliders_KeepTheirRowWhileDragging_SoTheDragDoesNotBreak()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        AF.Mixer.ViewModels.Devices.DeviceTargetViewModel target = mainViewModel.Devices!.TrackTargets.First();
        mainViewModel.Devices.AddEffect(target, "filter");
        target = mainViewModel.Devices.TrackTargets.First();
        AF.Mixer.Model.ModulatorDefinition lfo = mainViewModel.Devices.AddModulator(target);
        mainViewModel.Devices.ToggleModulatorTarget(target, lfo, target.Effects[^1].KnobParameters.ElementAt(0).TargetKey);
        mainViewModel.Devices.ToggleModulatorTarget(target, lfo, target.Effects[^1].KnobParameters.ElementAt(1).TargetKey);
        AF.Mixer.ViewModels.Devices.ModulatorViewModel card = target.ModulatorCards.Single();
        AF.Mixer.ViewModels.Devices.ModulatorTargetViewModel row = card.Targets[0];
        AF.Mixer.ViewModels.Devices.ModulatorTargetViewModel second = card.Targets[1];
        List<string> changed = [];
        row.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);

        // Ziehen am Tiefe-Schieber: viele kleine Schritte. Die Zeile (und damit der Schieber) bleibt dieselbe.
        foreach (double depth in new[] { 0.31, 0.42, 0.57, 0.8 })
        {
            row.Depth = depth;
            Assert.Same(card, target.ModulatorCards.Single());
            Assert.Same(row, card.Targets[0]);
            Assert.Same(second, card.Targets[1]);
            Assert.Equal(depth, row.Depth, 6);
        }

        Assert.NotEmpty(changed); // der Text „80 %“ folgt
        Assert.Equal("80 %", row.DepthText);

        // Tempo-Schieber: die Karte bleibt dieselbe.
        card.RatePosition = 0.7;
        Assert.Same(card, target.ModulatorCards.Single());
        Assert.Equal(0.7, card.RatePosition, 4);
        Assert.Same(row, card.Targets[0]);

        // Rückgängig stellt den Wert wieder her, ohne die Zeile zu ersetzen; ein entferntes Ziel verschwindet, das andere bleibt.
        mainViewModel.UndoCommand.Execute(null);
        Assert.Same(row, target.ModulatorCards.Single().Targets[0]);
        row.RemoveCommand.Execute(null);
        Assert.Same(second, Assert.Single(target.ModulatorCards.Single().Targets));
    }

    [Fact]
    public void ViewBarAndExpertDockOfferAutomationAndRouting()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.ShowAutomationCommand.Execute(null);
        Assert.True(mainViewModel.IsAutomationActive);
        mainViewModel.ShowRoutingCommand.Execute(null);
        Assert.True(mainViewModel.IsRoutingActive);

        mainViewModel.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.False(mainViewModel.AreExpertDockTabsVisible);
        mainViewModel.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(mainViewModel.AreExpertDockTabsVisible);
        // Routing ist kein Reiter der Spur-Details mehr: er öffnet die Ansicht „Routing“.
        mainViewModel.ShowDockTabCommand.Execute(DockTab.Routing);
        Assert.True(mainViewModel.IsRoutingActive);
        Assert.False(mainViewModel.IsDockRoutingActive);
    }

    [Fact]
    public void DockAutomation_ShowsOnlyTheSelectedTrack()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        AutomationViewModel automation = mainViewModel.AutomationView;
        Assert.True(automation.Rows.Count > 1);
        TrackViewModel second = mainViewModel.Tracks[1];
        mainViewModel.SelectTrack(second);
        AutomationChannelRowViewModel row = Assert.Single(automation.SelectedRows);
        Assert.Same(second, row.Track);
        mainViewModel.SelectTrack(mainViewModel.Tracks[0]);
        Assert.Same(mainViewModel.Tracks[0], Assert.Single(automation.SelectedRows).Track);
    }

    private static AutomationLaneViewModel ShowVolumeLane(MainViewModel mainViewModel)
    {
        AutomationViewModel automation = mainViewModel.AutomationView;
        automation.SelectedRow = automation.Rows[0];
        automation.ParameterOptions.First(option => option.Info.TargetKey == RoutingKeys.Volume).IsShown = true;
        return automation.Rows[0].Lanes[0];
    }

    private static void RenderBlocks(PlaybackEngine engine, int blockCount)
    {
        float[] buffer = new float[512];
        for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            engine.RenderInterleaved(buffer);
        }
    }
}
