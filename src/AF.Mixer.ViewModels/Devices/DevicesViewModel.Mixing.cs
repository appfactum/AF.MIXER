using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Automation, Modulatoren (LFO) und Sidechain in der Geräte-Kette.</summary>
public sealed partial class DevicesViewModel
{
    private AutomationHub? _automation;

    /// <summary>
    /// Führt eine Strukturänderung aus, die einen Neuaufbau braucht (z. B. neue Sidechain-Quelle): Beschreibung und
    /// Änderung am Modell; das Hauptfenster macht daraus einen Rückgängig-Schritt.
    /// </summary>
    public Action<string, Action>? StructureChangeRequested { get; set; }

    /// <summary>Die Automationsspur eines Ziels soll gezeigt werden (Kanalschlüssel, Ziel).</summary>
    public event EventHandler<(string ChannelKey, string TargetKey)>? ShowAutomationRequested;

    /// <summary>Automation (vom Hauptfenster gesetzt).</summary>
    public AutomationHub? Automation
    {
        get => _automation;
        set
        {
            _automation = value;
            foreach (DeviceTargetViewModel target in Targets)
            {
                RebuildModulatorCards(target);
            }
        }
    }

    /// <summary>Formen der Modulatoren in Anzeigereihenfolge.</summary>
    public static IReadOnlyList<ModulatorShape> ModulatorShapes { get; } = [ModulatorShape.Sine, ModulatorShape.Triangle, ModulatorShape.Saw, ModulatorShape.Square, ModulatorShape.Random];

    /// <summary>Synchrone Perioden in Schlägen (4 Takte … 1/32).</summary>
    public static IReadOnlyList<double> SyncedPeriods { get; } = [16.0, 8.0, 4.0, 2.0, 1.0, 0.5, 0.25, 0.125];

    /// <summary>Text einer Periode: „1/8“, „1 Takt“, „4 Takte“.</summary>
    public string PeriodText(double periodBeats)
    {
        if (periodBeats >= 4.0 - 1e-9)
        {
            int barCount = (int)Math.Round(periodBeats / 4.0);
            return string.Format(Culture, _localizationService[barCount == 1 ? "Modulator_OneBar" : "Modulator_Bars"], barCount);
        }

        return "1/" + Math.Round(4.0 / periodBeats).ToString(Culture);
    }

    /// <summary>Name einer Form in der aktuellen Sprache.</summary>
    public string ShapeName(ModulatorShape shape) => _localizationService["Modulator_Shape" + shape];

    /// <summary>Wert eines Effektparameters, wenn eine Kurve ihn gerade steuert; sonst null.</summary>
    public double? AutomatedParameterValue(EffectViewModel effect, string parameterIdentifier)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return _automation?.AutomatedValue(effect.Target.ChannelKey, RoutingKeys.EffectParameter(effect.Definition.Identifier, parameterIdentifier));
    }

    /// <summary>Kontextmenü eines Reglers: Modulator zuweisen oder entfernen, Automation zeigen.</summary>
    public IReadOnlyList<MenuEntryViewModel> BuildParameterMenu(DeviceTargetViewModel target, string targetKey)
    {
        ArgumentNullException.ThrowIfNull(target);
        List<MenuEntryViewModel> entries = [];
        if (target.Modulators is List<ModulatorDefinition> modulators)
        {
            List<MenuEntryViewModel> modulatorEntries = [.. modulators.Select(modulator =>
            {
                bool isAssigned = modulator.Targets.Any(existing => existing.TargetKey == targetKey);
                return MenuEntryViewModel.Item(modulator.Name, new RelayCommand(() => ToggleModulatorTarget(target, modulator, targetKey)), isAssigned);
            })];
            modulatorEntries.Add(MenuEntryViewModel.Item(_localizationService["Modulator_New"], new RelayCommand(() =>
            {
                ModulatorDefinition newModulator = AddModulator(target);
                ToggleModulatorTarget(target, newModulator, targetKey);
            })));
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Modulator_Assign"], modulatorEntries));
        }

        entries.Add(MenuEntryViewModel.Item(_localizationService["Automation_ShowLane"], new RelayCommand(() => ShowAutomationRequested?.Invoke(this, (target.ChannelKey, targetKey)))));
        return entries;
    }

    /// <summary>Fügt einen LFO hinzu (Rückgängig-Schritt).</summary>
    public ModulatorDefinition AddModulator(DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        List<ModulatorDefinition> modulators = target.Modulators ?? throw new InvalidOperationException("Target has no modulators.");
        ModulatorDefinition[] before = [.. modulators];
        int number = 1;
        while (modulators.Any(existing => existing.Name == "LFO " + number.ToString(CultureInfo.InvariantCulture)))
        {
            number++;
        }

        ModulatorDefinition modulator = new() { Name = "LFO " + number.ToString(CultureInfo.InvariantCulture), PeriodBeats = 0.5 };
        modulators.Add(modulator);
        RecordModulatorListEdit(target, before, "Edit_ModulatorAdd");
        return modulator;
    }

    /// <summary>Entfernt einen LFO (Rückgängig-Schritt).</summary>
    public void RemoveModulator(DeviceTargetViewModel target, ModulatorDefinition modulator)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Modulators is not List<ModulatorDefinition> modulators)
        {
            return;
        }

        ModulatorDefinition[] before = [.. modulators];
        if (modulators.Remove(modulator))
        {
            RecordModulatorListEdit(target, before, "Edit_ModulatorRemove");
        }
    }

    /// <summary>Weist ein Ziel zu oder entfernt es (Rückgängig-Schritt).</summary>
    public void ToggleModulatorTarget(DeviceTargetViewModel target, ModulatorDefinition modulator, string targetKey)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(modulator);
        List<ModulatorTarget> before = [.. modulator.Targets];
        ModulatorTarget? existing = modulator.Targets.FirstOrDefault(candidate => candidate.TargetKey == targetKey);
        if (existing is null)
        {
            modulator.Targets.Add(new ModulatorTarget { TargetKey = targetKey, Depth = 0.25 });
        }
        else
        {
            modulator.Targets.Remove(existing);
        }

        List<ModulatorTarget> after = [.. modulator.Targets];
        void Apply(List<ModulatorTarget> targets)
        {
            modulator.Targets.Clear();
            modulator.Targets.AddRange(targets);
            OnModulatorsChanged(target);
        }

        OnModulatorsChanged(target);
        _undoHistory.Record(new ValueEdit<List<ModulatorTarget>>(modulator, "targets:" + targetKey, before, after, Apply, existing is null ? "Edit_ModulatorAssign" : "Edit_ModulatorUnassign"));
    }

    /// <summary>Ändert eine Einstellung eines Modulators (Rückgängig-Schritt, Reglerbewegungen verschmelzen).</summary>
    public void ChangeModulator<TValue>(DeviceTargetViewModel target, ModulatorDefinition modulator, string propertyIdentifier, TValue valueBefore, TValue valueAfter, Action<ModulatorDefinition, TValue> setValue)
    {
        ArgumentNullException.ThrowIfNull(setValue);
        void Apply(TValue value)
        {
            setValue(modulator, value);
            OnModulatorsChanged(target);
        }

        Apply(valueAfter);
        _undoHistory.Record(new ValueEdit<TValue>(modulator, propertyIdentifier, valueBefore, valueAfter, Apply, "Edit_Modulator"));
    }

    /// <summary>Wählt die Sidechain-Quelle eines Kompressors (baut das Projekt neu auf).</summary>
    public void SetSidechainSource(EffectDefinition effectDefinition, Guid sourceTrackIdentifier)
    {
        ArgumentNullException.ThrowIfNull(effectDefinition);
        if (effectDefinition.SidechainSourceIdentifier == sourceTrackIdentifier)
        {
            return;
        }

        void Change() => effectDefinition.SidechainSourceIdentifier = sourceTrackIdentifier;
        if (StructureChangeRequested is { } changeStructure)
        {
            changeStructure("Edit_Sidechain", Change);
        }
        else
        {
            Change();
        }
    }

    /// <summary>Sidechain vor oder nach dem Fader abgreifen (Rückgängig-Schritt).</summary>
    public void SetSidechainPreFader(EffectDefinition effectDefinition, bool isPreFader)
    {
        ArgumentNullException.ThrowIfNull(effectDefinition);
        if (effectDefinition.IsSidechainPreFader == isPreFader)
        {
            return;
        }

        void Apply(bool value)
        {
            effectDefinition.IsSidechainPreFader = value;
            _playbackEngine.RefreshEffectBindings();
            RefreshEffect(effectDefinition);
        }

        Apply(isPreFader);
        _undoHistory.Record(new ValueEdit<bool>(effectDefinition, nameof(EffectDefinition.IsSidechainPreFader), !isPreFader, isPreFader, Apply, "Edit_Sidechain"));
    }

    /// <summary>Filter des Sidechain-Signals (Rückgängig-Schritt).</summary>
    public void SetSidechainFilter(EffectDefinition effectDefinition, SidechainFilter filter)
    {
        ArgumentNullException.ThrowIfNull(effectDefinition);
        SidechainFilter filterBefore = effectDefinition.SidechainFilter;
        if (filterBefore == filter)
        {
            return;
        }

        void Apply(SidechainFilter value)
        {
            effectDefinition.SidechainFilter = value;
            _playbackEngine.RefreshEffectBindings();
            RefreshEffect(effectDefinition);
        }

        Apply(filter);
        _undoHistory.Record(new ValueEdit<SidechainFilter>(effectDefinition, nameof(EffectDefinition.SidechainFilter), filterBefore, filter, Apply, "Edit_Sidechain"));
    }

    /// <summary>Spuren, die als Sidechain-Quelle in Frage kommen.</summary>
    public IReadOnlyList<TrackRuntime> SidechainSources => _playbackEngine.Tracks;

    /// <summary>Text einer Sidechain-Quelle („Kick“ oder „Aus“).</summary>
    public string SidechainSourceName(Guid sourceTrackIdentifier)
        => _playbackEngine.Tracks.FirstOrDefault(track => track.Definition.Identifier == sourceTrackIdentifier)?.Definition.Name
            ?? _localizationService["Sidechain_None"];

    /// <summary>Übersetzt einen Text.</summary>
    public string Text(string resourceKey) => _localizationService[resourceKey];

    /// <summary>Texte (für Meldungen der Karten).</summary>
    public AF.Mixer.ViewModels.Services.ILocalizationService Localization => _localizationService;

    /// <summary>Erzeugt die Auswahl der Stimme für einen Vocoder-Effekt (vom Hauptfenster gesetzt).</summary>
    public Func<EffectViewModel, Voices.VoiceSourceViewModel>? VoiceSourceFactory { get; set; }

    /// <summary>Meldung für die Statuszeile (vom Hauptfenster gesetzt).</summary>
    public Action<string>? StatusReporter { get; set; }

    /// <summary>Projekt als geändert markieren (vom Hauptfenster gesetzt).</summary>
    public Action? ProjectChanged { get; set; }

    /// <summary>Zeigt eine Meldung in der Statuszeile.</summary>
    public void ReportStatus(string text) => StatusReporter?.Invoke(text);

    /// <summary>Markiert das Projekt als geändert (z. B. angeheftete Plugin-Regler).</summary>
    public void MarkProjectChanged() => ProjectChanged?.Invoke();

    /// <summary>Baut die LFO-Karten eines Ziels neu.</summary>
    public void RebuildModulatorCards(DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.ModulatorCards.Clear();
        if (target.Modulators is null)
        {
            return;
        }

        foreach (ModulatorDefinition modulator in target.Modulators)
        {
            target.ModulatorCards.Add(new ModulatorViewModel(this, target, modulator));
        }
    }

    /// <summary>Ziele eines Kanals (für das Menü „+ Ziel“ der LFO-Karte).</summary>
    public IReadOnlyList<AutomationTargetInfo> TargetsFor(DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return _automation?.FindChannel(target.ChannelKey) is AutomationChannel channel ? _automation.TargetsFor(channel) : [];
    }

    private bool IsHeldByAutomation(EffectDefinition effectDefinition, string parameterIdentifier, double newValue)
    {
        if (_automation is null || FindTarget(effectDefinition) is not DeviceTargetViewModel target)
        {
            return false;
        }

        double clampedValue = FindParameterInfo(effectDefinition, parameterIdentifier)?.Clamp(newValue) ?? newValue;
        AutomationControlResult result = _automation.HandleControlChange(target.ChannelKey, RoutingKeys.EffectParameter(effectDefinition.Identifier, parameterIdentifier), clampedValue);
        if (result is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
        {
            RefreshEffect(effectDefinition);
            return true;
        }

        return false;
    }

    private void RefreshEffect(EffectDefinition effectDefinition)
    {
        if (FindTarget(effectDefinition) is DeviceTargetViewModel target)
        {
            FindEffect(target, effectDefinition)?.Refresh();
        }
    }

    private void RefreshAutomatedParameters(DeviceTargetViewModel target)
    {
        if (_automation is null)
        {
            return;
        }

        foreach (EffectViewModel effect in target.Effects)
        {
            foreach (EffectParameterViewModel parameter in effect.Parameters)
            {
                if (_automation.AutomatedValue(target.ChannelKey, parameter.TargetKey) is not null)
                {
                    parameter.Refresh();
                }

                // LFO auf dem Regler: Der gerade klingende Wert wandert als Punkt mit.
                parameter.UpdateLive(_automation.ModulatedValue(target.ChannelKey, parameter.TargetKey));
            }
        }
    }

    private void RecordModulatorListEdit(DeviceTargetViewModel target, ModulatorDefinition[] before, string descriptionKey)
    {
        List<ModulatorDefinition> modulators = target.Modulators!;
        List<ModulatorDefinition> after = [.. modulators];
        void Apply(List<ModulatorDefinition> list)
        {
            modulators.Clear();
            modulators.AddRange(list);
            OnModulatorsChanged(target);
        }

        OnModulatorsChanged(target);
        _undoHistory.Record(new ValueEdit<List<ModulatorDefinition>>(modulators, "list", [.. before], after, Apply, descriptionKey));
    }

    private void OnModulatorsChanged(DeviceTargetViewModel target)
    {
        if (_automation is not null)
        {
            _automation.RefreshEngine();
        }
        else
        {
            _playbackEngine.RefreshAutomation();
        }

        target.InstrumentCard?.RefreshModulation();
        if (target.ModulatorCards.Count != (target.Modulators?.Count ?? 0)
            || target.ModulatorCards.Zip(target.Modulators ?? []).Any(pair => !ReferenceEquals(pair.First.Definition, pair.Second)))
        {
            RebuildModulatorCards(target);
        }
        else
        {
            foreach (ModulatorViewModel card in target.ModulatorCards)
            {
                card.Refresh();
            }
        }

        foreach (EffectViewModel effect in target.Effects)
        {
            foreach (EffectParameterViewModel parameter in effect.Parameters)
            {
                parameter.Refresh();
            }
        }
    }
}
