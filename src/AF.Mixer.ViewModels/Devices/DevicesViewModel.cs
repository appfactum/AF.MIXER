using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Geräte-Ansicht: links die Kanäle (Spuren, Return-Busse, Master), rechts die Geräte des gewählten Kanals –
/// Instrument, Arpeggiator und Effektkette. Alle Änderungen wirken sofort, auch während der Wiedergabe,
/// und lassen sich rückgängig machen.
/// </summary>
public sealed partial class DevicesViewModel : ObservableObject
{
    private readonly PlaybackEngine _playbackEngine;
    private long _displayFrame;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly Dsp.Analysis.SpectrumAnalyzer _spectrumAnalyzer = new(4_096);
    private DeviceTargetViewModel? _selectedTarget;
    private EffectViewModel? _highlightedEffect;

    /// <summary>Baut die Ziele für eine Engine und ihre Spur-Modelle.</summary>
    public DevicesViewModel(PlaybackEngine playbackEngine, IReadOnlyList<TrackViewModel> tracks, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;

        foreach (TrackViewModel track in tracks)
        {
            TrackRuntime trackRuntime = track.Runtime;
            ArpeggiatorViewModel arpeggiator = new(trackRuntime, playbackEngine, localizationService, undoHistory);
            arpeggiator.Changed += (_, _) => track.NotifyDevicesChanged();
            MidiEffectsViewModel midiEffects = new(trackRuntime, playbackEngine, localizationService, undoHistory);
            midiEffects.Changed += (_, _) => track.NotifyDevicesChanged();
            HumanizerViewModel humanizer = new(trackRuntime, playbackEngine, localizationService, undoHistory);
            humanizer.Changed += (_, _) => track.NotifyDevicesChanged();
            GrooveViewModel groove = new(trackRuntime, playbackEngine, localizationService, undoHistory);
            groove.Changed += (_, _) => track.NotifyDevicesChanged();
            DeviceTargetViewModel trackTarget = new(this, DeviceTargetKind.Track, () => track.Name, track.ColorResourceKey, trackRuntime.Effects, track, arpeggiator)
            {
                MidiEffects = midiEffects,
                Humanizer = humanizer,
                Groove = groove,
                InstrumentCard = new InstrumentCardViewModel(track, playbackEngine, localizationService, undoHistory),
                ChannelKey = track.ChannelKey,
                Modulators = trackRuntime.Definition.Modulators,
            };
            trackTarget.InstrumentCard.ParameterMenuProvider = targetKey => BuildParameterMenu(trackTarget, targetKey);
            trackTarget.InstrumentCard.AutomationProvider = targetKey => _automation?.AutomatedValue(trackTarget.ChannelKey, targetKey) is not null;
            trackTarget.InstrumentCard.ReportStatus = text => ReportStatus(text);
            trackTarget.InstrumentCard.PinsChanged = MarkProjectChanged;
            AddTarget(trackTarget);
        }

        foreach (GroupBusRuntime groupBus in playbackEngine.GroupBuses)
        {
            AddTarget(new DeviceTargetViewModel(this, DeviceTargetKind.GroupBus, () => groupBus.Definition.Name, DesignTokenKeys.BrushKeyForToken(groupBus.Definition.ColorToken), groupBus.Effects, null, null)
            {
                ChannelKey = Model.RoutingKeys.GroupBus(groupBus.Definition.Identifier),
            });
        }

        for (int busIndex = 0; busIndex < playbackEngine.ReturnBuses.Count; busIndex++)
        {
            ReturnBusRuntime busRuntime = playbackEngine.ReturnBuses[busIndex];
            AddTarget(new DeviceTargetViewModel(this, DeviceTargetKind.ReturnBus, () => ReturnBusNames.Display(busRuntime.Definition, _localizationService), "Brush.Text.Secondary", busRuntime.Effects, null, null)
            {
                ChannelKey = Model.RoutingKeys.ReturnBus(busIndex),
            });
        }

        MasterTarget = new DeviceTargetViewModel(this, DeviceTargetKind.Master, () => _localizationService["Master_Label"], "Brush.Text.Secondary", playbackEngine.MasterEffects, null, null)
        {
            ChannelKey = Model.RoutingKeys.Master,
        };
        AddTarget(MasterTarget);
        SelectTargetCommand = new RelayCommand<DeviceTargetViewModel>(target =>
        {
            if (target is not null)
            {
                SelectedTarget = target;
            }
        });
        SelectedTarget = Targets.FirstOrDefault();
    }

    /// <summary>Auswahl des Kanals (Menü im Kopf der Geräte-Kette).</summary>
    public IReadOnlyList<MenuEntryViewModel> TargetMenu => [.. Targets.Select(target => MenuEntryViewModel.Item(
        target.Name,
        new RelayCommand(() => SelectedTarget = target),
        ReferenceEquals(target, _selectedTarget)))];

    /// <summary>Hervorgehobener Effekt (aus dem Inspektor geöffnet); die Ansicht scrollt ihn in den Blick.</summary>
    public EffectViewModel? HighlightedEffect
    {
        get => _highlightedEffect;
        set => SetProperty(ref _highlightedEffect, value);
    }

    /// <summary>Wird ausgelöst, wenn sich eine Effektkette geändert hat (Mixer-Anzeigen aktualisieren).</summary>
    public event EventHandler<DeviceTargetViewModel>? ChainChanged;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Alle Kanäle in Anzeigereihenfolge.</summary>
    public ObservableCollection<DeviceTargetViewModel> Targets { get; } = [];

    /// <summary>Spuren.</summary>
    public IEnumerable<DeviceTargetViewModel> TrackTargets => Targets.Where(target => target.Kind == DeviceTargetKind.Track);

    /// <summary>Return-Busse und Master.</summary>
    public IEnumerable<DeviceTargetViewModel> BusTargets => Targets.Where(target => target.Kind != DeviceTargetKind.Track);

    /// <summary>Master-Summe.</summary>
    public DeviceTargetViewModel MasterTarget { get; }

    /// <summary>Wählt ein Ziel.</summary>
    public IRelayCommand<DeviceTargetViewModel> SelectTargetCommand { get; }

    /// <summary>Gewählter Kanal.</summary>
    public DeviceTargetViewModel? SelectedTarget
    {
        get => _selectedTarget;
        set
        {
            DeviceTargetViewModel? previousTarget = _selectedTarget;
            if (SetProperty(ref _selectedTarget, value))
            {
                previousTarget?.IsSelected = false;
                value?.IsSelected = true;
                OnPropertyChanged(nameof(TargetMenu));
            }
        }
    }

    /// <summary>Ziel einer Spur.</summary>
    public DeviceTargetViewModel? TargetFor(TrackViewModel track) => Targets.FirstOrDefault(target => ReferenceEquals(target.Track, track));

    /// <summary>Ziel eines Return-Busses.</summary>
    public DeviceTargetViewModel? TargetForBus(int busIndex) => BusTargets.Where(target => target.Kind == DeviceTargetKind.ReturnBus).ElementAtOrDefault(busIndex);

    /// <summary>Übernimmt die Pegelreduktion der Effekte des gewählten Kanals (UI-Thread, pro Bild).</summary>
    public void RefreshMeters()
    {
        if (_selectedTarget is null)
        {
            return;
        }

        _displayFrame++;
        _selectedTarget.RefreshMidiDisplays();
        double tempo = Tempo;
        bool isPlaying = IsPlaying;
        foreach (EffectViewModel effect in _selectedTarget.Effects)
        {
            if (effect.HasGainReduction)
            {
                effect.RefreshMeters();
            }

            if (effect.IsTuner)
            {
                effect.RefreshTuner();
            }
            else if (effect.IsEqualizer)
            {
                effect.RefreshSpectrum(_spectrumAnalyzer, _playbackEngine.SampleRate);
            }
            else if (effect.IsPlugin)
            {
                effect.RefreshPluginStatus();
            }
            else if (effect.HasDisplay)
            {
                // Spektren nur in jedem zweiten Bild: die Analyse ist der teuerste Teil.
                effect.RefreshDisplay(_displayFrame % 2 == 0 ? _spectrumAnalyzer : null, _playbackEngine.SampleRate, tempo, isPlaying);
            }
        }

        _selectedTarget.InstrumentCard?.RefreshWaveform();
        _selectedTarget.InstrumentCard?.RefreshLiveMacros();
        _selectedTarget.InstrumentCard?.RefreshPluginStatus();
        RefreshAutomatedParameters(_selectedTarget);
    }

    /// <summary>Abtastrate der Engine (Latenz in ms).</summary>
    public double SampleRate => _playbackEngine.SampleRate;

    /// <summary>Plugin-Karten einer Effekt- bzw. Spurkennung neu lesen (Latenz, Parameter, Oberfläche geschlossen).</summary>
    public void RefreshPluginState(Guid ownerKey)
    {
        foreach (DeviceTargetViewModel target in Targets)
        {
            foreach (EffectViewModel effect in target.Effects.Where(effect => effect.Definition.Identifier == ownerKey))
            {
                effect.RefreshPluginStatus();
                effect.Refresh();
            }

            if (target.Track?.Runtime.Definition.Identifier == ownerKey)
            {
                target.InstrumentCard?.RefreshPluginStatus();
            }
        }
    }

    /// <summary>Ein Parameter eines Effekt-Plugins wurde in dessen Oberfläche bewegt (erscheint als Regler).</summary>
    public void NotePluginParameterTouched(Guid effectIdentifier, string parameterKey) => NotePluginParametersTouched(effectIdentifier, [parameterKey]);

    /// <summary>Parameter eines Effekt-Plugins wurden in dessen Oberfläche bewegt (erscheinen als Regler; eine Aktualisierung).</summary>
    public void NotePluginParametersTouched(Guid effectIdentifier, IReadOnlyList<string> parameterKeys)
    {
        foreach (EffectViewModel effect in Targets.SelectMany(target => target.Effects).Where(effect => effect.Definition.Identifier == effectIdentifier))
        {
            effect.NotePluginParametersTouched(parameterKeys);
        }
    }

    /// <summary>
    /// Übernimmt viele Werte auf einmal aus der Plugin-Oberfläche (Preset-Wechsel dort): Das Plugin hat sie schon, hier
    /// werden sie nur ins Projekt geschrieben und die Karte einmal aufgefrischt – ohne Rückgängig-Schritt je Parameter.
    /// </summary>
    public void AdoptPluginValues(EffectDefinition effectDefinition, IReadOnlyList<KeyValuePair<string, double>> values)
    {
        ArgumentNullException.ThrowIfNull(effectDefinition);
        ArgumentNullException.ThrowIfNull(values);
        foreach ((string parameterIdentifier, double value) in values)
        {
            effectDefinition.Parameters[parameterIdentifier] = value;
        }

        if (FindTarget(effectDefinition) is DeviceTargetViewModel target)
        {
            FindEffect(target, effectDefinition)?.Refresh();
        }
    }

    /// <summary>Nur die Beschriftungen der Regler eines Plugins neu lesen (Texte aus dem Plugin sind eingetroffen).</summary>
    public void RefreshPluginValueTexts(Guid ownerKey)
    {
        foreach (DeviceTargetViewModel target in Targets)
        {
            foreach (EffectViewModel effect in target.Effects.Where(effect => effect.Definition.Identifier == ownerKey))
            {
                foreach (EffectParameterViewModel parameter in effect.Parameters)
                {
                    parameter.RefreshValueText();
                }
            }

            if (target.Track?.Runtime.Definition.Identifier == ownerKey && target.InstrumentCard is { } card)
            {
                foreach (InstrumentMacroViewModel macro in card.Macros)
                {
                    macro.RefreshValueText();
                }
            }
        }
    }

    /// <summary>Menüs „Effekt hinzufügen“ neu bauen (nach einer Plugin-Prüfung).</summary>
    public void RefreshAddEffectMenus()
    {
        foreach (DeviceTargetViewModel target in Targets)
        {
            target.AddEffectMenu = BuildAddEffectMenu(target);
        }
    }

    /// <summary>Aktualisiert Texte und Menüs nach einem Sprachwechsel.</summary>
    public void RefreshLocalization()
    {
        foreach (DeviceTargetViewModel target in Targets)
        {
            target.RefreshLocalization();
            target.AddEffectMenu = BuildAddEffectMenu(target);
        }
    }

    /// <summary>Ändert einen Parameter (als Rückgängig-Schritt; Reglerbewegungen verschmelzen).</summary>
    public void ChangeParameter(EffectDefinition effectDefinition, string parameterIdentifier, double newValue)
    {
        if (IsHeldByAutomation(effectDefinition, parameterIdentifier, newValue))
        {
            return;
        }

        double valueBefore = effectDefinition.Parameters.TryGetValue(parameterIdentifier, out double storedValue)
            ? storedValue
            : FindParameterInfo(effectDefinition, parameterIdentifier)?.DefaultValue ?? newValue;
        ApplyParameter(effectDefinition, parameterIdentifier, newValue);
        _undoHistory.Record(new EffectParameterEdit(effectDefinition, parameterIdentifier, valueBefore, newValue, ApplyParameter));
    }

    /// <summary>
    /// Ändert mehrere Werte eines Effekts zugleich (Griff im Bild der Karte) als ein Rückgängig-Schritt; Werte, die eine
    /// Automation hält, bleiben, wie sie sind.
    /// </summary>
    public void ChangeParameters(EffectDefinition effectDefinition, IReadOnlyDictionary<string, double> newValues)
    {
        ArgumentNullException.ThrowIfNull(effectDefinition);
        ArgumentNullException.ThrowIfNull(newValues);
        Dictionary<string, double> valuesBefore = [];
        Dictionary<string, double> valuesAfter = [];
        foreach ((string parameterIdentifier, double newValue) in newValues)
        {
            if (IsHeldByAutomation(effectDefinition, parameterIdentifier, newValue))
            {
                continue;
            }

            valuesBefore[parameterIdentifier] = effectDefinition.Parameters.TryGetValue(parameterIdentifier, out double storedValue)
                ? storedValue
                : FindParameterInfo(effectDefinition, parameterIdentifier)?.DefaultValue ?? newValue;
            ApplyParameter(effectDefinition, parameterIdentifier, newValue);
            valuesAfter[parameterIdentifier] = effectDefinition.Parameters[parameterIdentifier];
        }

        if (valuesAfter.Count == 1)
        {
            (string identifier, double after) = valuesAfter.First();
            _undoHistory.Record(new EffectParameterEdit(effectDefinition, identifier, valuesBefore[identifier], after, ApplyParameter));
        }
        else if (valuesAfter.Count > 1)
        {
            _undoHistory.Record(new EffectParametersEdit(effectDefinition, valuesBefore, valuesAfter, ApplyParameter));
        }
    }

    /// <summary>Tempo an der Abspielposition (Schläge je Minute).</summary>
    public double Tempo => 60.0 * _playbackEngine.SampleRate / Math.Max(1.0, _playbackEngine.SamplesPerBeat);

    /// <summary>True während der Wiedergabe.</summary>
    public bool IsPlaying => _playbackEngine.IsPlaying;

    /// <summary>Lädt ein Preset in einen Effekt.</summary>
    public void ApplyPreset(EffectDefinition effectDefinition, EffectPreset preset)
    {
        Dictionary<string, double> valuesBefore = new(effectDefinition.Parameters);
        Dictionary<string, double> valuesAfter = new(preset.ParameterValues);
        ApplyParameterValues(effectDefinition, valuesAfter);
        _undoHistory.Record(new EffectPresetEdit(effectDefinition, valuesBefore, valuesAfter, ApplyParameterValues));
    }

    /// <summary>Schaltet einen Effekt ein oder umgeht ihn.</summary>
    public void SetBypassed(EffectDefinition effectDefinition, bool isBypassed)
    {
        if (effectDefinition.IsBypassed == isBypassed)
        {
            return;
        }

        void ApplyBypass(bool bypassValue)
        {
            effectDefinition.IsBypassed = bypassValue;
            if (FindTarget(effectDefinition) is DeviceTargetViewModel target)
            {
                target.Chain.InstanceFor(effectDefinition)?.IsBypassed = bypassValue;
                FindEffect(target, effectDefinition)?.Refresh();
                target.Track?.NotifyDevicesChanged();
            }

            _playbackEngine.RefreshLatencyCompensation();
        }

        ApplyBypass(isBypassed);
        _undoHistory.Record(new ValueEdit<bool>(effectDefinition, nameof(EffectDefinition.IsBypassed), !isBypassed, isBypassed, ApplyBypass, isBypassed ? "Edit_EffectBypass" : "Edit_EffectEnable"));
    }

    /// <summary>Fügt einen Effekt hinzu – vor einen Limiter am Kettenende, sonst ans Ende.</summary>
    public void AddEffect(DeviceTargetViewModel target, string effectKindIdentifier)
    {
        if (EffectCatalog.Find(effectKindIdentifier) is null)
        {
            return;
        }

        EffectDefinition[] chainBefore = [.. target.ChainDefinitions];
        EffectDefinition newEffect = new() { Kind = effectKindIdentifier };
        int insertIndex = target.ChainDefinitions.Count;
        if (effectKindIdentifier != "limiter" && insertIndex > 0 && target.ChainDefinitions[^1].Kind == "limiter")
        {
            insertIndex--;
        }

        target.ChainDefinitions.Insert(insertIndex, newEffect);
        RecordChainEdit(target, chainBefore, "Edit_EffectAdd");
    }

    /// <summary>
    /// Hängt eine gespeicherte Kette an (Kopien mit eigenen Kennungen) – vor einen Limiter am Kettenende, sonst ans Ende.
    /// Ein Rückgängig-Schritt.
    /// </summary>
    /// <returns>Zahl der eingefügten Effekte (unbekannte Effektarten werden übersprungen).</returns>
    public int AddEffects(DeviceTargetViewModel target, IEnumerable<EffectDefinition> effects)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effects);
        List<EffectDefinition> copies = [.. effects.Where(effect => EffectCatalog.Find(effect.Kind) is not null).Select(EffectChainLibrary.Detach)];
        if (copies.Count == 0)
        {
            return 0;
        }

        EffectDefinition[] chainBefore = [.. target.ChainDefinitions];
        int insertIndex = target.ChainDefinitions.Count;
        if (insertIndex > 0 && target.ChainDefinitions[^1].Kind == "limiter" && copies.All(copy => copy.Kind != "limiter"))
        {
            insertIndex--;
        }

        target.ChainDefinitions.InsertRange(insertIndex, copies);
        RecordChainEdit(target, chainBefore, "Edit_EffectAdd");
        return copies.Count;
    }

    /// <summary>Entfernt einen Effekt.</summary>
    public void RemoveEffect(DeviceTargetViewModel target, EffectDefinition effectDefinition)
    {
        EffectDefinition[] chainBefore = [.. target.ChainDefinitions];
        if (target.ChainDefinitions.Remove(effectDefinition))
        {
            RecordChainEdit(target, chainBefore, "Edit_EffectRemove");
        }
    }

    /// <summary>Verschiebt einen Effekt um <paramref name="offset"/> Plätze.</summary>
    public void MoveEffect(DeviceTargetViewModel target, EffectDefinition effectDefinition, int offset)
    {
        int currentIndex = target.ChainDefinitions.IndexOf(effectDefinition);
        int newIndex = currentIndex + offset;
        if (currentIndex < 0 || newIndex < 0 || newIndex >= target.ChainDefinitions.Count)
        {
            return;
        }

        EffectDefinition[] chainBefore = [.. target.ChainDefinitions];
        target.ChainDefinitions.RemoveAt(currentIndex);
        target.ChainDefinitions.Insert(newIndex, effectDefinition);
        RecordChainEdit(target, chainBefore, "Edit_EffectMove");
    }

    private void AddTarget(DeviceTargetViewModel target)
    {
        target.RebuildEffects(definition => CreateEffectViewModel(target, definition));
        target.AddEffectMenu = BuildAddEffectMenu(target);
        Targets.Add(target);
    }

    private EffectViewModel? CreateEffectViewModel(DeviceTargetViewModel target, EffectDefinition definition)
        => EffectCatalog.Find(definition.Kind) is EffectKindInfo kindInfo ? new EffectViewModel(this, target, definition, kindInfo) : null;

    private List<MenuEntryViewModel> BuildAddEffectMenu(DeviceTargetViewModel target)
    {
        List<MenuEntryViewModel> entries = [.. EffectCatalog.Kinds.Select(kindInfo => MenuEntryViewModel.GlyphItem(
            kindInfo.Name.ForCulture(Culture),
            new RelayCommand(() => AddEffect(target, kindInfo.Identifier)),
            kindInfo.Identifier))];
        List<MenuEntryViewModel> plugins = [.. AF.Mixer.Plugins.PluginRuntime.Registry.Plugins
            .Where(plugin => plugin.Kind == AF.Mixer.PluginInterop.PluginKind.Effect)
            .GroupBy(plugin => plugin.Vendor.Length > 0 ? plugin.Vendor : "—")
            .OrderBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(group => MenuEntryViewModel.Submenu(group.Key, [.. group.Select(plugin => MenuEntryViewModel.Item(
                plugin.Name,
                new RelayCommand(() => AddEffect(target, AF.Mixer.Plugins.PluginParameters.KindFor(plugin)))))]))];
        if (plugins.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Plugins_Menu"], plugins, "plugin"));
        }

        return entries;
    }

    /// <summary>Übernimmt eine von außen geänderte Kette in Engine und Oberfläche (z. B. „Build-up einfügen“).</summary>
    public void RefreshChain(DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        OnChainDefinitionsChanged(target.ChainDefinitions);
    }

    /// <summary>
    /// Übernimmt geänderte Definitionen einer Kette (Geräte eingefügt, entfernt, umgangen, Werte) ohne Rückgängig-Schritt –
    /// für die Vorschau des Master-Assistenten.
    /// </summary>
    internal void RefreshChainWithoutUndo(DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        OnChainDefinitionsChanged(target.ChainDefinitions);
    }

    private void RecordChainEdit(DeviceTargetViewModel target, EffectDefinition[] chainBefore, string descriptionKey)
    {
        EffectDefinition[] chainAfter = [.. target.ChainDefinitions];
        OnChainDefinitionsChanged(target.ChainDefinitions);
        _undoHistory.Record(new EffectChainEdit(target.ChainDefinitions, chainBefore, chainAfter, OnChainDefinitionsChanged, descriptionKey));
    }

    private void OnChainDefinitionsChanged(List<EffectDefinition> chainDefinitions)
    {
        DeviceTargetViewModel? target = Targets.FirstOrDefault(candidate => ReferenceEquals(candidate.ChainDefinitions, chainDefinitions));
        if (target is null)
        {
            return;
        }

        target.Chain.Synchronize();
        _playbackEngine.RefreshEffectBindings();
        target.RebuildEffects(definition => CreateEffectViewModel(target, definition));
        target.Track?.NotifyDevicesChanged();
        Automation?.RefreshEngine();
        ChainChanged?.Invoke(this, target);
    }

    private void ApplyParameter(EffectDefinition effectDefinition, string parameterIdentifier, double value)
    {
        EffectParameterInfo? parameterInfo = FindParameterInfo(effectDefinition, parameterIdentifier);
        double clampedValue = parameterInfo?.Clamp(value) ?? value;
        effectDefinition.Parameters[parameterIdentifier] = clampedValue;
        if (FindTarget(effectDefinition) is not DeviceTargetViewModel target)
        {
            return;
        }

        if (target.Chain.InstanceFor(effectDefinition) is AudioEffect effect)
        {
            int parameterIndex = effect.IndexOf(parameterIdentifier);
            if (parameterIndex >= 0)
            {
                effect.SetParameter(parameterIndex, clampedValue);
            }
        }

        if (FindEffect(target, effectDefinition) is EffectViewModel effectViewModel)
        {
            foreach (EffectParameterViewModel parameter in effectViewModel.Parameters.Where(parameter => parameter.Info.Identifier == parameterIdentifier))
            {
                parameter.Refresh();
            }
        }
    }

    private void ApplyParameterValues(EffectDefinition effectDefinition, IReadOnlyDictionary<string, double> parameterValues)
    {
        effectDefinition.Parameters = new Dictionary<string, double>(parameterValues);
        if (FindTarget(effectDefinition) is DeviceTargetViewModel target)
        {
            target.Chain.Synchronize();
            FindEffect(target, effectDefinition)?.Refresh();
        }
    }

    internal DeviceTargetViewModel? FindTarget(EffectDefinition effectDefinition)
        => Targets.FirstOrDefault(target => target.ChainDefinitions.Contains(effectDefinition));

    private static EffectViewModel? FindEffect(DeviceTargetViewModel target, EffectDefinition effectDefinition)
        => target.Effects.FirstOrDefault(effect => ReferenceEquals(effect.Definition, effectDefinition));

    private EffectParameterInfo? FindParameterInfo(EffectDefinition effectDefinition, string parameterIdentifier)
    {
        IReadOnlyList<EffectParameterInfo>? parameterInfos = FindTarget(effectDefinition)?.Chain.InstanceFor(effectDefinition)?.Parameters
            ?? EffectCatalog.Find(effectDefinition.Kind)?.ResolveParameters();
        return parameterInfos?.FirstOrDefault(parameter => parameter.Identifier == parameterIdentifier);
    }
}
