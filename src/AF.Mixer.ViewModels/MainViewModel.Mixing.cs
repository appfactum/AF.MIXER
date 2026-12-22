using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Routing;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Automation, Routing, Gruppenbusse und Sidechain im Hauptfenster.</summary>
public sealed partial class MainViewModel
{
    private Analysis.OutputAnalyzerViewModel? _outputAnalyzer;

    /// <summary>Grafische Anzeige des Ausgangssignals im Mixer (Spektrum, Terzbänder, Spektrogramm, Oszilloskop, Stereobild, Lautheit).</summary>
    public Analysis.OutputAnalyzerViewModel OutputAnalyzer => _outputAnalyzer ??= new(_localizationService, _settings, SaveSettings);

    /// <summary>Schaltet <paramref name="track"/> solo und das Solo aller anderen Spuren aus (Solo-Knopf im Spurkopf).</summary>
    public void SoloOnly(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        foreach (TrackViewModel other in Tracks.Where(other => other.IsSoloed && !ReferenceEquals(other, track)).ToList())
        {
            other.IsSoloed = false;
        }

        track.IsSoloed = true;
    }

    private static readonly string[] GroupBusColorTokens = ["track-violet", "track-teal", "track-amber", "track-blue", "track-red", "track-green"];

    private AutomationHub? _automationHub;
    private AutomationViewModel? _automationView;
    private RoutingViewModel? _routing;

    /// <summary>Gruppenbusse im Mixer.</summary>
    public ObservableCollection<GroupBusChannelViewModel> GroupBuses { get; } = [];

    /// <summary>True, wenn das Projekt Gruppenbusse hat.</summary>
    public bool HasGroupBuses => GroupBuses.Count > 0;

    /// <summary>Automation-Ansicht.</summary>
    public AutomationViewModel AutomationView => _automationView ??= new AutomationViewModel(_localizationService, Complexity.Automation, () => _project)
    {
        SectionNameProvider = beat => Arrangement.Sections.FirstOrDefault(section => beat >= section.StartBeat && beat < section.StartBeat + section.LengthBeats)?.DisplayName,
    };

    /// <summary>Routing-Ansicht.</summary>
    public RoutingViewModel Routing => _routing ??= new RoutingViewModel(this, _localizationService);

    /// <summary>Zentrale der Automation des geladenen Projekts.</summary>
    public AutomationHub? AutomationHub => _automationHub;

    /// <summary>True, wenn die Automation im Vollbild sichtbar ist.</summary>
    public bool IsAutomationActive => _activeView == WorkspaceView.Automation;

    /// <summary>True, wenn das Routing im Vollbild sichtbar ist.</summary>
    public bool IsRoutingActive => _activeView == WorkspaceView.Routing;

    /// <summary>Dock zeigt die Automation (Experte).</summary>
    public bool IsDockAutomationActive => _activeDockTab == DockTab.Automation;

    /// <summary>Dock zeigt das Routing (Experte).</summary>
    public bool IsDockRoutingActive => _activeDockTab == DockTab.Routing;

    /// <summary>Reiter Automation und Routing im Dock (Experte).</summary>
    public bool AreExpertDockTabsVisible => Complexity.Arrangement.IsExpert;

    /// <summary>True, wenn die Automation sichtbar ist (Vollbild oder Dock).</summary>
    public bool IsAutomationVisible => IsAutomationActive || IsMixerWindowAutomationShown || (_activeView == WorkspaceView.Arrangement && IsDockVisible && _activeDockTab == DockTab.Automation);

    /// <summary>True, wenn das Routing sichtbar ist (Vollbild oder Dock).</summary>
    public bool IsRoutingVisible => IsRoutingActive || (_activeView == WorkspaceView.Arrangement && IsDockVisible && _activeDockTab == DockTab.Routing);

    /// <summary>Zeigt die Automation im Vollbild.</summary>
    public IRelayCommand ShowAutomationCommand { get; private set; } = null!;

    /// <summary>Zeigt das Routing im Vollbild.</summary>
    public IRelayCommand ShowRoutingCommand { get; private set; } = null!;

    /// <summary>Legt einen Gruppenbus an (gewählte Spur läuft hinein).</summary>
    public IRelayCommand CreateGroupBusCommand { get; private set; } = null!;

    /// <summary>Zeigt die Effekte eines Gruppenbusses.</summary>
    public IRelayCommand<GroupBusChannelViewModel> ShowGroupBusDevicesCommand { get; private set; } = null!;

    /// <summary>Stand des Latenzausgleichs.</summary>
    internal LatencyCompensationReport? EngineReport => _playbackEngine?.LatencyReport;

    /// <summary>Beschreibung des Audiogeräts.</summary>
    internal string OutputDeviceDescription => _audioOutputService.DeviceDescription;

    /// <summary>Markiert das Projekt als geändert (Änderungen ohne Rückgängig-Schritt, z. B. Knoten verschoben).</summary>
    internal void MarkProjectChanged() => markEdited();

    /// <summary>
    /// Merkt eine Änderung am Projekt: ungesichert, und die Vorausberechnung prüft vorausberechnete Spuren sofort
    /// (gleich beim nächsten Bild), ob ihr Inhalt noch stimmt.
    /// </summary>
    private void markEdited()
    {
        _hasUnsavedChanges = true;
        _precomputeEditVersion++;
    }

    /// <summary>Leitet eine Spur in einen Gruppenbus oder den Master (baut das Projekt neu auf).</summary>
    public void SetTrackOutput(TrackViewModel track, Guid busIdentifier)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Runtime.Definition.OutputBusIdentifier == busIdentifier)
        {
            return;
        }

        int trackIndex = Tracks.IndexOf(track);
        TrackDefinition definition = track.Runtime.Definition;
        ChangeStructure("Edit_TrackOutput", () => definition.OutputBusIdentifier = busIdentifier, () => trackIndex);
    }

    /// <summary>Leitet einen Gruppenbus in einen anderen oder den Master (keine Rückkopplung möglich).</summary>
    public void SetGroupBusOutput(GroupBusDefinition bus, Guid targetIdentifier)
    {
        ArgumentNullException.ThrowIfNull(bus);
        if (bus.OutputBusIdentifier == targetIdentifier || bus.Identifier == targetIdentifier)
        {
            return;
        }

        // Rückkopplung verhindern: das Ziel darf nicht (über andere Busse) in diesen Bus laufen.
        Guid current = targetIdentifier;
        HashSet<Guid> visited = [];
        while (current != Guid.Empty && visited.Add(current))
        {
            if (current == bus.Identifier)
            {
                StatusText = _localizationService["Routing_Loop"];
                return;
            }

            current = _project.GroupBuses.FirstOrDefault(candidate => candidate.Identifier == current)?.OutputBusIdentifier ?? Guid.Empty;
        }

        ChangeStructure("Edit_BusOutput", () => bus.OutputBusIdentifier = targetIdentifier, () => SelectedTrackIndex);
    }

    /// <summary>Legt einen Gruppenbus an; die angegebenen Spuren laufen hinein.</summary>
    public GroupBusDefinition CreateGroupBus(IReadOnlyList<TrackViewModel> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        int number = _project.GroupBuses.Count + 1;
        string baseName = _localizationService["Bus_DefaultName"];
        string BusName(int busNumber) => baseName.Contains("{0}", StringComparison.Ordinal)
            ? string.Format(_localizationService.CurrentCulture, baseName, busNumber)
            : baseName + " " + busNumber.ToString(_localizationService.CurrentCulture);
        string name = BusName(number);
        while (_project.GroupBuses.Any(bus => bus.Name == name))
        {
            number++;
            name = BusName(number);
        }

        GroupBusDefinition newBus = new() { Name = name, ColorToken = GroupBusColorTokens[(number - 1) % GroupBusColorTokens.Length] };
        TrackDefinition[] routedTracks = [.. tracks.Select(track => track.Runtime.Definition)];
        ChangeStructure("Edit_CreateBus", () =>
        {
            _project.GroupBuses.Add(newBus);
            foreach (TrackDefinition definition in routedTracks)
            {
                definition.OutputBusIdentifier = newBus.Identifier;
            }
        }, () => SelectedTrackIndex);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_BusCreated"], name);
        return newBus;
    }

    /// <summary>
    /// Gibt einem Gruppenbus einen neuen Namen (leer oder unverändert: nichts geschieht; rückgängig zu machen). Der Name
    /// erscheint überall neu – im Mixer, im Arrangement, in den Zielen der Spuren und in der Geräte-Kette.
    /// </summary>
    /// <returns>True, wenn umbenannt wurde.</returns>
    public bool RenameGroupBus(GroupBusDefinition bus, string? name)
    {
        ArgumentNullException.ThrowIfNull(bus);
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0 || string.Equals(trimmed, bus.Name, StringComparison.Ordinal) || !_project.GroupBuses.Contains(bus))
        {
            return false;
        }

        ChangeStructure("Edit_RenameBus", () => bus.Name = trimmed, () => SelectedTrackIndex);
        return true;
    }

    /// <summary>Setzt die Farbe eines Gruppenbusses (rückgängig zu machen).</summary>
    /// <returns>True, wenn die Farbe geändert wurde.</returns>
    public bool SetGroupBusColor(GroupBusDefinition bus, string colorToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        if (string.IsNullOrEmpty(colorToken) || string.Equals(colorToken, bus.ColorToken, StringComparison.Ordinal) || !_project.GroupBuses.Contains(bus))
        {
            return false;
        }

        ChangeStructure("Edit_BusColor", () => bus.ColorToken = colorToken, () => SelectedTrackIndex);
        return true;
    }

    /// <summary>Gibt einem Effekt-Bus (Return) einen neuen Namen (leer oder unverändert: nichts geschieht; rückgängig zu machen).</summary>
    /// <returns>True, wenn umbenannt wurde.</returns>
    public bool RenameReturnBus(ReturnBusDefinition bus, string? name)
    {
        ArgumentNullException.ThrowIfNull(bus);
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0 || string.Equals(trimmed, ReturnBusNames.Display(bus, _localizationService), StringComparison.Ordinal) || !_project.ReturnBuses.Contains(bus))
        {
            return false;
        }

        ChangeStructure("Edit_RenameBus", () => bus.Name = trimmed, () => SelectedTrackIndex);
        return true;
    }

    private void PromptRenameGroupBus(GroupBusDefinition bus)
        => RenameGroupBus(bus, _dialogService.PromptText(_localizationService["Bus_RenameTitle"], _localizationService["Browser_RenameLabel"], bus.Name));

    private void PromptRenameReturnBus(ReturnBusDefinition bus, string currentName)
        => RenameReturnBus(bus, _dialogService.PromptText(_localizationService["Bus_RenameTitle"], _localizationService["Browser_RenameLabel"], currentName));

    /// <summary>
    /// Untermenü „Einem Bus zuordnen“ im Spurkopf: „Neuer Bus“ (legt einen Bus an und leitet die Spur hinein), darunter je
    /// vorhandenem Bus ein Eintrag (der aktuelle abgehakt) und zuletzt „Kein Bus (Master)“.
    /// </summary>
    internal IReadOnlyList<MenuEntryViewModel> BuildAssignBusMenu(TrackViewModel track)
    {
        Guid current = track.Runtime.Definition.OutputBusIdentifier;
        List<MenuEntryViewModel> entries = [MenuEntryViewModel.Item(_localizationService["Bus_AssignNew"], new RelayCommand(() => CreateGroupBus([track])))];
        if (_project.GroupBuses.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Separator());
            entries.AddRange(_project.GroupBuses.Select(bus => MenuEntryViewModel.Item(bus.Name, new RelayCommand(() => SetTrackOutput(track, bus.Identifier)), bus.Identifier == current)));
        }

        entries.Add(MenuEntryViewModel.Separator());
        entries.Add(MenuEntryViewModel.Item(_localizationService["Bus_AssignNone"], new RelayCommand(() => SetTrackOutput(track, Guid.Empty)), current == Guid.Empty));
        return entries;
    }

    /// <summary>Löscht einen Gruppenbus; seine Spuren und Busse laufen in sein bisheriges Ziel.</summary>
    public void DeleteGroupBus(GroupBusDefinition bus)
    {
        ArgumentNullException.ThrowIfNull(bus);
        if (!_project.GroupBuses.Contains(bus))
        {
            return;
        }

        ChangeStructure("Edit_DeleteBus", () =>
        {
            _project.GroupBuses.Remove(bus);
            foreach (TrackDefinition track in _project.Tracks.Where(track => track.OutputBusIdentifier == bus.Identifier))
            {
                track.OutputBusIdentifier = bus.OutputBusIdentifier;
            }

            foreach (GroupBusDefinition child in _project.GroupBuses.Where(child => child.OutputBusIdentifier == bus.Identifier))
            {
                child.OutputBusIdentifier = bus.OutputBusIdentifier;
            }

            _project.AutomationModes.Remove(RoutingKeys.GroupBus(bus.Identifier));
            _project.RoutingLayout.RemoveAll(position => position.NodeKey == RoutingKeys.GroupBus(bus.Identifier));
        }, () => SelectedTrackIndex);
    }

    /// <summary>VCA-Gruppen im Mischpult.</summary>
    public ObservableCollection<VcaGroupViewModel> VcaGroups { get; } = [];

    /// <summary>Legt eine VCA-Gruppe mit der gewählten Spur an.</summary>
    public IRelayCommand CreateVcaGroupCommand => _createVcaGroupCommand ??= new RelayCommand(() => CreateVcaGroup(_selectedTrack is null ? [] : [_selectedTrack]));

    private IRelayCommand? _createVcaGroupCommand;

    /// <summary>True, wenn das Projekt VCA-Gruppen hat.</summary>
    public bool HasVcaGroups => VcaGroups.Count > 0;

    /// <summary>Legt eine VCA-Gruppe an; die angegebenen Spuren werden zugeordnet.</summary>
    public VcaGroupDefinition CreateVcaGroup(IReadOnlyList<TrackViewModel> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        int number = _project.VcaGroups.Count + 1;
        string name;
        do
        {
            name = string.Format(_localizationService.CurrentCulture, _localizationService["Vca_DefaultName"], number++);
        }
        while (_project.VcaGroups.Any(group => group.Name == name));

        VcaGroupDefinition group = new() { Name = name, ColorToken = GroupBusColorTokens[(_project.VcaGroups.Count + 2) % GroupBusColorTokens.Length] };
        _project.VcaGroups.Add(group);
        foreach (TrackViewModel track in tracks)
        {
            track.Runtime.Definition.VcaGroupIdentifier = group.Identifier;
        }

        markEdited();
        RefreshVcaGroups();
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_VcaCreated"], name);
        return group;
    }

    /// <summary>Löscht eine VCA-Gruppe; ihre Spuren behalten ihre eigenen Fader.</summary>
    public void DeleteVcaGroup(VcaGroupDefinition group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (!_project.VcaGroups.Remove(group))
        {
            return;
        }

        foreach (TrackDefinition track in _project.Tracks.Where(track => track.VcaGroupIdentifier == group.Identifier))
        {
            track.VcaGroupIdentifier = Guid.Empty;
        }

        markEdited();
        RefreshVcaGroups();
    }

    /// <summary>Ordnet eine Spur einer VCA-Gruppe zu (<see cref="Guid.Empty"/> = keine); rückgängig zu machen.</summary>
    public void SetTrackVca(TrackViewModel track, Guid vcaIdentifier)
    {
        ArgumentNullException.ThrowIfNull(track);
        TrackDefinition definition = track.Runtime.Definition;
        Guid before = definition.VcaGroupIdentifier;
        if (before == vcaIdentifier)
        {
            return;
        }

        void Apply(Guid identifier)
        {
            definition.VcaGroupIdentifier = identifier;
            markEdited();
            RefreshVcaGroups();
        }

        Apply(vcaIdentifier);
        UndoHistory.Record(new ValueEdit<Guid>(definition, nameof(TrackDefinition.VcaGroupIdentifier), before, vcaIdentifier, Apply, "Edit_VcaAssignment"));
    }

    // Engine, Fader der Gruppen, Menüs und Texte der Spuren nach jeder Änderung an Gruppen oder Zuordnungen.
    private void RefreshVcaGroups()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        _playbackEngine.RefreshVcaGroups();
        HashSet<VcaGroupDefinition> existing = [.. VcaGroups.Select(group => group.Definition)];
        if (!existing.SetEquals(_project.VcaGroups))
        {
            VcaGroups.Clear();
            foreach (VcaGroupDefinition definition in _project.VcaGroups)
            {
                VcaGroups.Add(new VcaGroupViewModel(definition, _playbackEngine, _localizationService, UndoHistory)
                {
                    DeleteCommand = new RelayCommand(() => DeleteVcaGroup(definition)),
                });
            }

            OnPropertyChanged(nameof(HasVcaGroups));
        }

        foreach (VcaGroupViewModel group in VcaGroups)
        {
            VcaGroupDefinition definition = group.Definition;
            group.MemberMenu = [.. Tracks.Select(track => MenuEntryViewModel.Item(
                track.Name,
                new RelayCommand(() => SetTrackVca(track, track.Runtime.Definition.VcaGroupIdentifier == definition.Identifier ? Guid.Empty : definition.Identifier)),
                track.Runtime.Definition.VcaGroupIdentifier == definition.Identifier))];
            group.Refresh();
        }

        foreach (TrackViewModel track in Tracks)
        {
            Guid current = track.Runtime.Definition.VcaGroupIdentifier;
            track.VcaName = _project.VcaGroups.FirstOrDefault(group => group.Identifier == current)?.Name ?? "–";
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Item(_localizationService["Vca_None"], new RelayCommand(() => SetTrackVca(track, Guid.Empty)), current == Guid.Empty),
            ];
            entries.AddRange(_project.VcaGroups.Select(group => MenuEntryViewModel.Item(group.Name, new RelayCommand(() => SetTrackVca(track, group.Identifier)), group.Identifier == current)));
            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(_localizationService["Vca_CreateFromTrack"], new RelayCommand(() => CreateVcaGroup([track]))));
            track.VcaMenu = entries;
        }
    }

    /// <summary>Legt einen Effekt-Bus (Return) mit Hall an; die Spur bekommt einen Send dorthin.</summary>
    public void AddReturnBus(TrackViewModel? sendingTrack)
    {
        string name = string.Format(_localizationService.CurrentCulture, _localizationService["Bus_ReturnDefaultName"], (char)('A' + _project.ReturnBuses.Count));
        TrackDefinition? sendingDefinition = sendingTrack?.Runtime.Definition;
        int trackIndex = sendingTrack is null ? SelectedTrackIndex : Tracks.IndexOf(sendingTrack);
        ChangeStructure("Edit_AddReturn", () =>
        {
            _project.ReturnBuses.Add(new ReturnBusDefinition
            {
                Name = name,
                Effects = [new EffectDefinition { Kind = "reverb", Parameters = new() { ["mix"] = 100 } }],
            });
            sendingDefinition?.SetSendLevel(_project.ReturnBuses.Count - 1, 0.35);
        }, () => trackIndex);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_BusCreated"], name);
    }

    /// <summary>
    /// Löscht einen Return-Bus (nicht die mitgelieferten Hall und Echo): Sends und Automation der folgenden Busse
    /// rücken nach.
    /// </summary>
    public void DeleteReturnBus(int busIndex)
    {
        if (busIndex < 2 || busIndex >= _project.ReturnBuses.Count)
        {
            return;
        }

        ChangeStructure("Edit_DeleteReturn", () =>
        {
            _project.ReturnBuses.RemoveAt(busIndex);
            foreach (TrackDefinition track in _project.Tracks)
            {
                if (busIndex < track.SendLevels.Count)
                {
                    track.SendLevels.RemoveAt(busIndex);
                }

                track.AutomationLanes.RemoveAll(lane => lane.TargetKey == RoutingKeys.Send(busIndex));
                foreach (AutomationLaneDefinition lane in track.AutomationLanes)
                {
                    if (RoutingKeys.TryParseSend(lane.TargetKey, out int laneBus) && laneBus > busIndex)
                    {
                        lane.TargetKey = RoutingKeys.Send(laneBus - 1);
                    }
                }

                foreach (ModulatorDefinition modulator in track.Modulators)
                {
                    modulator.Targets.RemoveAll(target => target.TargetKey == RoutingKeys.Send(busIndex));
                    foreach (ModulatorTarget target in modulator.Targets)
                    {
                        if (RoutingKeys.TryParseSend(target.TargetKey, out int targetBus) && targetBus > busIndex)
                        {
                            target.TargetKey = RoutingKeys.Send(targetBus - 1);
                        }
                    }
                }
            }

            Dictionary<string, AutomationMode> modes = new(_project.AutomationModes);
            _project.AutomationModes.Clear();
            foreach ((string key, AutomationMode mode) in modes)
            {
                string newKey = ShiftReturnKey(key, busIndex);
                if (newKey.Length > 0)
                {
                    _project.AutomationModes[newKey] = mode;
                }
            }

            foreach (RoutingNodePosition position in _project.RoutingLayout.ToList())
            {
                string newKey = ShiftReturnKey(position.NodeKey, busIndex);
                if (newKey.Length == 0)
                {
                    _project.RoutingLayout.Remove(position);
                }
                else
                {
                    position.NodeKey = newKey;
                }
            }
        }, () => SelectedTrackIndex);
    }

    /// <summary>Setzt eine Sidechain: der erste Kompressor der Kette (sonst ein neuer) regelt nach der Quelle.</summary>
    public void SetSidechain(Guid sourceTrackIdentifier, List<EffectDefinition> destinationEffects)
    {
        ArgumentNullException.ThrowIfNull(destinationEffects);
        ChangeStructure("Edit_Sidechain", () =>
        {
            EffectDefinition? compressor = destinationEffects.FirstOrDefault(effect => effect.Kind == CompressorEffect.Kind);
            if (compressor is null)
            {
                compressor = new EffectDefinition
                {
                    Kind = CompressorEffect.Kind,
                    Parameters = new Dictionary<string, double> { ["threshold"] = -30.0, ["ratio"] = 4.0, ["attack"] = 5.0, ["release"] = 150.0 },
                    SidechainFilter = SidechainFilter.LowPass,
                };
                int insertIndex = destinationEffects.Count > 0 && destinationEffects[^1].Kind == LimiterEffect.Kind ? destinationEffects.Count - 1 : destinationEffects.Count;
                destinationEffects.Insert(insertIndex, compressor);
            }

            compressor.SidechainSourceIdentifier = sourceTrackIdentifier;
        }, () => SelectedTrackIndex);
    }

    /// <summary>Entfernt eine Sidechain (der Kompressor regelt wieder auf das eigene Signal).</summary>
    public void ClearSidechain(EffectDefinition compressor)
    {
        ArgumentNullException.ThrowIfNull(compressor);
        ChangeStructure("Edit_Sidechain", () => compressor.SidechainSourceIdentifier = Guid.Empty, () => SelectedTrackIndex);
    }

    private static string ShiftReturnKey(string key, int removedIndex)
    {
        if (!key.StartsWith("return:", StringComparison.Ordinal) || !int.TryParse(key.AsSpan(7), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
        {
            return key;
        }

        return index == removedIndex ? string.Empty : index > removedIndex ? RoutingKeys.ReturnBus(index - 1) : key;
    }

    private int SelectedTrackIndex => _selectedTrack is null ? -1 : Tracks.IndexOf(_selectedTrack);

    private void InitializeMixing()
    {
        ShowAutomationCommand = new RelayCommand(() => ActiveView = WorkspaceView.Automation);
        ShowRoutingCommand = new RelayCommand(() => ActiveView = WorkspaceView.Routing);
        CreateGroupBusCommand = new RelayCommand(() => CreateGroupBus(_selectedTrack is null ? [] : [_selectedTrack]));
        ShowGroupBusDevicesCommand = new RelayCommand<GroupBusChannelViewModel>(bus => ShowDeviceTarget(bus?.DeviceTarget));
    }

    // Nach dem Aufbau von Spuren, Geräten, Return-Bussen und Master im neuen Projekt.
    private void BuildMixingViewModels()
    {
        PlaybackEngine playbackEngine = _playbackEngine!;
        GroupBuses.Clear();
        foreach (GroupBusRuntime groupBus in playbackEngine.GroupBuses)
        {
            DeviceTargetViewModel? target = Devices?.Targets.FirstOrDefault(candidate => candidate.ChannelKey == RoutingKeys.GroupBus(groupBus.Definition.Identifier));
            GroupBusDefinition definition = groupBus.Definition;
            GroupBuses.Add(new GroupBusChannelViewModel(groupBus, _localizationService, UndoHistory, target)
            {
                DeleteCommand = new RelayCommand(() => DeleteGroupBus(definition)),
                RenameCommand = new RelayCommand(() => PromptRenameGroupBus(definition)),
                ColorMenu = () => TrackColorPalette.Menu(_localizationService, definition.ColorToken, token => SetGroupBusColor(definition, token)),
                SourceCount = playbackEngine.Tracks.Count(track => track.OutputTarget == groupBus),
                OutputName = groupBus.OutputTarget?.Definition.Name ?? _localizationService["Master_Label"],
            });
        }

        OnPropertyChanged(nameof(HasGroupBuses));
        Arrangement.AttachBusChannels(GroupBuses);
        VcaGroups.Clear();
        RefreshVcaGroups();

        _automationHub = new AutomationHub(playbackEngine, _project, UndoHistory, _localizationService);
        _automationHub.ControlTouched += (_, touched) => NotifyControlTouched(touched.ChannelKey, touched.TargetKey);
        List<AutomationChannel> channels = [];
        IReadOnlyList<string> sendNames = [.. ReturnBuses.Select(bus => bus.Name)];
        foreach (TrackViewModel track in Tracks)
        {
            TrackViewModel currentTrack = track;
            TrackDefinition definition = track.Runtime.Definition;
            channels.Add(new AutomationChannel(track.ChannelKey, AutomationChannelKind.Track, () => currentTrack.Name, track.ColorResourceKey, definition.AutomationLanes, track.Runtime.Effects, targetKey => RoutingKeys.TryParseInstrumentMacro(targetKey, out string macroIdentifier)
                ? InstrumentMacros.CurrentValue(definition, macroIdentifier)
                : ManualValue(targetKey, definition.VolumeDecibels, definition.Pan, definition.SendLevel, track.Runtime.Effects.Definitions))
            {
                Modulators = definition.Modulators,
                Track = track,
                SendNames = sendNames,
            });
            track.Automation = _automationHub;
            foreach (SendViewModel send in track.Sends)
            {
                send.Automation = _automationHub;
            }

            track.OutputName = _project.GroupBuses.FirstOrDefault(bus => bus.Identifier == definition.OutputBusIdentifier)?.Name ?? _localizationService["Master_Label"];
            track.OutputMenu = BuildTrackOutputMenu(track);
            track.ClipMoveFollower = moves => _automationHub?.FollowClipMoves(currentTrack.ChannelKey, moves);
        }

        foreach (GroupBusChannelViewModel bus in GroupBuses)
        {
            GroupBusDefinition definition = bus.Runtime.Definition;
            channels.Add(new AutomationChannel(bus.ChannelKey, AutomationChannelKind.GroupBus, () => definition.Name, bus.ColorResourceKey, definition.AutomationLanes, bus.Runtime.Effects, targetKey => ManualValue(targetKey, definition.VolumeDecibels, definition.Pan, _ => 0.0, definition.Effects)));
            bus.Automation = _automationHub;
            bus.OutputMenu = BuildBusOutputMenu(definition);
        }

        foreach (ReturnBusChannelViewModel returnBus in ReturnBuses)
        {
            ReturnBusDefinition definition = playbackEngine.ReturnBuses[returnBus.BusIndex].Definition;
            ReturnBusChannelViewModel currentBus = returnBus;
            channels.Add(new AutomationChannel(returnBus.ChannelKey, AutomationChannelKind.ReturnBus, () => currentBus.Name, "Brush.Text.Secondary", definition.AutomationLanes, playbackEngine.ReturnBuses[returnBus.BusIndex].Effects, targetKey => ManualValue(targetKey, definition.VolumeDecibels, 0.0, _ => 0.0, definition.Effects)));
            returnBus.Automation = _automationHub;
            returnBus.RenameCommand = new RelayCommand(() => PromptRenameReturnBus(definition, currentBus.Name));
            if (returnBus.BusIndex >= 2)
            {
                int busIndex = returnBus.BusIndex;
                returnBus.DeleteCommand = new RelayCommand(() => DeleteReturnBus(busIndex));
            }
        }

        channels.Add(new AutomationChannel(RoutingKeys.Master, AutomationChannelKind.Master, () => _localizationService["Master_Label"], "Brush.Accent", _project.MasterAutomation, playbackEngine.MasterEffects, targetKey => ManualValue(targetKey, _project.MasterVolumeDecibels, 0.0, _ => 0.0, _project.MasterEffects)));
        if (MasterChannel is not null)
        {
            MasterChannel.Automation = _automationHub;
        }

        _automationHub.SetChannels(channels);
        if (Devices is not null)
        {
            Devices.Automation = _automationHub;
            Devices.StructureChangeRequested = (descriptionKey, change) => ChangeStructure(descriptionKey, change, () => SelectedTrackIndex);
            Devices.ShowAutomationRequested += (_, request) =>
            {
                if (IsMixerDetached)
                {
                    showInMixerWindow(DockTab.Automation);
                }
                else
                {
                    ActiveView = WorkspaceView.Automation;
                }

                AutomationView.ShowLane(request.ChannelKey, request.TargetKey);
            };
        }

        _automationHub.LanesChanged += (_, _) => Inspector.RefreshAll();
        AutomationView.Load(_automationHub);
        if (_selectedTrack is not null)
        {
            AutomationView.SelectChannel(_selectedTrack.ChannelKey);
        }
        foreach (TrackViewModel track in Tracks)
        {
            track.PropertyChanged += (_, eventArguments) =>
            {
                if (eventArguments.PropertyName is nameof(TrackViewModel.IsRecordArmed) or nameof(TrackViewModel.MidiInputDevice) && IsRoutingVisible)
                {
                    Routing.Refresh();
                }
            };
        }

        Routing.Refresh();
        OnPropertyChanged(nameof(AutomationHub));
    }

    private static double ManualValue(string targetKey, double volumeDecibels, double pan, Func<int, double> sendLevel, List<EffectDefinition> effects)
    {
        if (targetKey == RoutingKeys.Volume)
        {
            return volumeDecibels;
        }

        if (targetKey == RoutingKeys.Pan)
        {
            return pan;
        }

        if (RoutingKeys.TryParseSend(targetKey, out int busIndex))
        {
            return sendLevel(busIndex);
        }

        if (RoutingKeys.TryParseEffectParameter(targetKey, out Guid effectIdentifier, out string parameterIdentifier)
            && effects.FirstOrDefault(effect => effect.Identifier == effectIdentifier) is EffectDefinition effect)
        {
            if (effect.Parameters.TryGetValue(parameterIdentifier, out double storedValue))
            {
                return storedValue;
            }

            return EffectCatalog.Find(effect.Kind)?.ResolveParameters().FirstOrDefault(parameter => parameter.Identifier == parameterIdentifier)?.DefaultValue ?? 0.0;
        }

        return 0.0;
    }

    private List<MenuEntryViewModel> BuildTrackOutputMenu(TrackViewModel track)
    {
        Guid current = track.Runtime.Definition.OutputBusIdentifier;
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_localizationService["Master_Label"], new RelayCommand(() => SetTrackOutput(track, Guid.Empty)), current == Guid.Empty),
        ];
        entries.AddRange(_project.GroupBuses.Select(bus => MenuEntryViewModel.Item(bus.Name, new RelayCommand(() => SetTrackOutput(track, bus.Identifier)), bus.Identifier == current)));
        entries.Add(MenuEntryViewModel.Separator());
        entries.Add(MenuEntryViewModel.Item(_localizationService["Bus_CreateFromTrack"], new RelayCommand(() => CreateGroupBus([track]))));
        return entries;
    }

    private List<MenuEntryViewModel> BuildBusOutputMenu(GroupBusDefinition bus)
    {
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_localizationService["Master_Label"], new RelayCommand(() => SetGroupBusOutput(bus, Guid.Empty)), bus.OutputBusIdentifier == Guid.Empty),
        ];
        entries.AddRange(_project.GroupBuses.Where(other => other.Identifier != bus.Identifier)
            .Select(other => MenuEntryViewModel.Item(other.Name, new RelayCommand(() => SetGroupBusOutput(bus, other.Identifier)), other.Identifier == bus.OutputBusIdentifier)));
        return entries;
    }

    // Einmal pro Bild aus RefreshFromEngine.
    private void RefreshMixingFromEngine()
    {
        _automationHub?.Tick();
        foreach (TrackViewModel track in Tracks)
        {
            track.RefreshAutomatedValues();
        }

        foreach (GroupBusChannelViewModel bus in GroupBuses)
        {
            bus.RefreshMeter();
        }

        if (IsAutomationVisible)
        {
            AutomationView.RefreshValues();
        }

        if (IsRoutingVisible)
        {
            Routing.RefreshLive();
        }

        if (IsClipLauncherVisible)
        {
            ClipLauncher.Tick();
        }
    }

    private void RaiseMixingViewChanged()
    {
        OnPropertyChanged(nameof(IsAutomationActive));
        OnPropertyChanged(nameof(IsRoutingActive));
        OnPropertyChanged(nameof(IsAutomationVisible));
        OnPropertyChanged(nameof(IsRoutingVisible));
        OnPropertyChanged(nameof(IsDockAutomationActive));
        OnPropertyChanged(nameof(IsDockRoutingActive));
        OnPropertyChanged(nameof(AreExpertDockTabsVisible));
        OnPropertyChanged(nameof(IsDockAutomationTabVisible));
        OnPropertyChanged(nameof(IsClipLauncherVisible));
        ToggleClipLauncherCommand?.NotifyCanExecuteChanged();
        if (Tracks.Count > 0)
        {
            RefreshLaneHints();
        }
        if (IsRoutingVisible)
        {
            Routing.Refresh();
        }
    }
}
