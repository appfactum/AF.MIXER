using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Bericht des Latenzausgleichs für die Routing-Ansicht.</summary>
/// <param name="CompensatedSamples">Verzögerung, auf die alle Wege am Master ausgeglichen werden.</param>
/// <param name="TotalSamples">Gesamtverzögerung bis zum Ausgang (mit Master-Effekten).</param>
/// <param name="LongestPathName">Kanal mit dem längsten Weg (leer = keiner verzögert).</param>
/// <param name="SampleRate">Abtastrate.</param>
public sealed record LatencyCompensationReport(int CompensatedSamples, int TotalSamples, string LongestPathName, double SampleRate)
{
    /// <summary>True, wenn mindestens ein Weg verzögert und ausgeglichen wird.</summary>
    public bool IsCompensating => CompensatedSamples > 0;

    /// <summary>Gesamtverzögerung in Millisekunden.</summary>
    public double TotalMilliseconds => SampleRate > 0 ? TotalSamples * 1_000.0 / SampleRate : 0.0;

    /// <summary>Ausgeglichene Verzögerung in Millisekunden.</summary>
    public double CompensatedMilliseconds => SampleRate > 0 ? CompensatedSamples * 1_000.0 / SampleRate : 0.0;
}

/// <summary>Busse, Sidechain, Automation, Modulatoren und Latenzausgleich.</summary>
public sealed partial class PlaybackEngine
{
    /// <summary>Wertebereich der Lautstärke-Automation in dB (unten = stumm).</summary>
    public const double AutomationMaximumDecibels = 12.0;

    private readonly List<GroupBusRuntime> _groupBuses = [];
    private readonly List<(ChannelStripNode Destination, ChannelStripNode Source)> _sidechainLinks = [];
    private readonly List<string> _routingProblems = [];
    private readonly Dictionary<(string ChannelKey, string TargetKey), ParameterAutomation> _automationByKey = [];
    private readonly LatencyDelayNode _metronomeDelay;
    private LatencyCompensationReport _latencyReport = new(0, 0, string.Empty, 48_000.0);

    /// <summary>Gruppenbusse.</summary>
    public IReadOnlyList<GroupBusRuntime> GroupBuses => _groupBuses;

    /// <summary>Hinweise zum Routing (z. B. ein Sidechain, der eine Rückkopplung bilden würde).</summary>
    public IReadOnlyList<string> RoutingProblems => _routingProblems;

    /// <summary>Aktueller Stand des Latenzausgleichs.</summary>
    public LatencyCompensationReport LatencyReport => Volatile.Read(ref _latencyReport);

    /// <summary>
    /// Übernimmt Änderungen an Effekten (hinzugefügt, entfernt, umgangen) für Sidechain, Automation und
    /// Latenzausgleich. Im UI-Thread nach <see cref="EffectChainRuntime.Synchronize"/> aufrufen.
    /// </summary>
    public void RefreshEffectBindings()
    {
        RefreshSidechains();
        RefreshVoices();
        RefreshAutomation();
        RefreshLatencyCompensation();
    }

    /// <summary>Laufzeit-Automation eines Ziels (null, wenn im Projekt keine Spur dafür besteht).</summary>
    public ParameterAutomation? FindAutomation(string channelKey, string targetKey)
        => _automationByKey.GetValueOrDefault((channelKey, targetKey));

    /// <summary>Kanalzug zu einem Kanalschlüssel (Spur, Gruppen- oder Return-Bus); null für den Master oder unbekannt.</summary>
    public ChannelStripNode? FindChannelStrip(string channelKey)
    {
        foreach (TrackRuntime track in _tracks)
        {
            if (RoutingKeys.Track(track.Definition.Identifier) == channelKey)
            {
                return track.ChannelStrip;
            }
        }

        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            if (RoutingKeys.GroupBus(groupBus.Definition.Identifier) == channelKey)
            {
                return groupBus.ChannelStrip;
            }
        }

        for (int busIndex = 0; busIndex < _returnBuses.Count; busIndex++)
        {
            if (RoutingKeys.ReturnBus(busIndex) == channelKey)
            {
                return _returnBuses[busIndex].ChannelStrip;
            }
        }

        return null;
    }

    /// <summary>
    /// Übernimmt Automationskurven, Trim und Modulatoren aus dem Projekt. Im UI-Thread nach jeder Änderung aufrufen;
    /// der Audio-Thread arbeitet ab dem nächsten Abschnitt mit den neuen Kurven.
    /// </summary>
    public void RefreshAutomation()
    {
        HashSet<(string ChannelKey, string TargetKey)> usedKeys = [];
        foreach (TrackRuntime track in _tracks)
        {
            TrackDefinition definition = track.Definition;
            string channelKey = RoutingKeys.Track(definition.Identifier);
            Dictionary<string, ParameterAutomation> automations = BindLanes(channelKey, definition.AutomationLanes, definition.Modulators, track.Effects, track.Sends.Count, usedKeys, definition.VolumeDecibels, definition.Pan, busIndex => definition.SendLevel(busIndex));
            ApplyStripAutomation(track.ChannelStrip, automations, track.Effects);
            BindMacroAutomation(track, channelKey, usedKeys);
            for (int busIndex = 0; busIndex < track.Sends.Count; busIndex++)
            {
                track.Sends[busIndex].LevelAutomation = ActiveOrNull(automations.GetValueOrDefault(RoutingKeys.Send(busIndex)));
            }
        }

        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            GroupBusDefinition definition = groupBus.Definition;
            Dictionary<string, ParameterAutomation> automations = BindLanes(RoutingKeys.GroupBus(definition.Identifier), definition.AutomationLanes, [], groupBus.Effects, 0, usedKeys, definition.VolumeDecibels, definition.Pan, _ => 0.0);
            ApplyStripAutomation(groupBus.ChannelStrip, automations, groupBus.Effects);
        }

        for (int busIndex = 0; busIndex < _returnBuses.Count; busIndex++)
        {
            ReturnBusRuntime returnBus = _returnBuses[busIndex];
            Dictionary<string, ParameterAutomation> automations = BindLanes(RoutingKeys.ReturnBus(busIndex), returnBus.Definition.AutomationLanes, [], returnBus.Effects, 0, usedKeys, returnBus.Definition.VolumeDecibels, 0.0, _ => 0.0);
            ApplyStripAutomation(returnBus.ChannelStrip, automations, returnBus.Effects);
        }

        Dictionary<string, ParameterAutomation> masterAutomations = BindLanes(RoutingKeys.Master, Project.MasterAutomation, [], MasterEffects, 0, usedKeys, Project.MasterVolumeDecibels, 0.0, _ => 0.0);
        Master.VolumeAutomation = ActiveOrNull(masterAutomations.GetValueOrDefault(RoutingKeys.Volume));

        foreach ((string ChannelKey, string TargetKey) staleKey in _automationByKey.Keys.Where(key => !usedKeys.Contains(key)).ToList())
        {
            _automationByKey.Remove(staleKey);
        }
    }

    /// <summary>
    /// Berechnet den Latenzausgleich: Alle Wege, die sich an einem Bus oder am Master treffen, werden auf den
    /// längsten Weg verzögert, damit sie gleichzeitig ankommen. Im UI-Thread aufrufen.
    /// </summary>
    public void RefreshLatencyCompensation()
    {
        int longestTrackLatency = _tracks.Count == 0 ? 0 : _tracks.Max(track => track.ChannelStrip.LatencySamples);

        // Return-Busse: alle Sends treffen sich dort und werden auf die längste Spur ausgeglichen.
        foreach (TrackRuntime track in _tracks)
        {
            int sendDelay = longestTrackLatency - track.ChannelStrip.LatencySamples;
            foreach (SendNode sendNode in track.Sends)
            {
                sendNode.DelaySamples = sendDelay;
            }
        }

        Dictionary<GroupBusRuntime, int> arrivalByBus = [];
        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            ArrivalAtBusOutput(groupBus, arrivalByBus);
        }

        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            int inputArrival = arrivalByBus[groupBus] - groupBus.ChannelStrip.LatencySamples;
            foreach (TrackRuntime track in _tracks.Where(track => track.OutputTarget == groupBus))
            {
                track.OutputDelay.DelaySamples = inputArrival - track.ChannelStrip.LatencySamples;
            }

            foreach (GroupBusRuntime childBus in _groupBuses.Where(bus => bus.OutputTarget == groupBus))
            {
                childBus.OutputDelay.DelaySamples = inputArrival - arrivalByBus[childBus];
            }
        }

        List<(string Name, int Arrival, Action<int> SetDelay)> masterInputs = [(Metronome.Name, 0, delay => _metronomeDelay.DelaySamples = delay)];
        foreach (TrackRuntime track in _tracks.Where(track => track.OutputTarget is null))
        {
            masterInputs.Add((track.Definition.Name, track.ChannelStrip.LatencySamples, delay => track.OutputDelay.DelaySamples = delay));
        }

        foreach (GroupBusRuntime groupBus in _groupBuses.Where(bus => bus.OutputTarget is null))
        {
            masterInputs.Add((groupBus.Definition.Name, arrivalByBus[groupBus], delay => groupBus.OutputDelay.DelaySamples = delay));
        }

        foreach (ReturnBusRuntime returnBus in _returnBuses)
        {
            masterInputs.Add((returnBus.Definition.Name, longestTrackLatency + returnBus.ChannelStrip.LatencySamples, delay => returnBus.OutputDelay.DelaySamples = delay));
        }

        (string longestName, int longestArrival, _) = masterInputs.MaxBy(input => input.Arrival);
        foreach ((_, int arrival, Action<int> setDelay) in masterInputs)
        {
            setDelay(longestArrival - arrival);
        }

        string pathName = longestArrival > 0 ? LongestPathDescription(longestName) : string.Empty;
        Volatile.Write(ref _latencyReport, new LatencyCompensationReport(longestArrival, longestArrival + Master.LatencySamples, pathName, _sampleRate));
    }

    private static ParameterAutomation? ActiveOrNull(ParameterAutomation? automation) => automation is { IsActive: true } ? automation : null;

    private static (double Minimum, double Maximum) RangeFor(string targetKey, EffectChainRuntime effects, out AudioEffect? effect, out int parameterIndex, out double defaultValue)
    {
        effect = null;
        parameterIndex = -1;
        defaultValue = 0.0;
        if (targetKey == RoutingKeys.Volume)
        {
            return (ChannelStripNode.AutomationMinimumDecibels, AutomationMaximumDecibels);
        }

        if (targetKey == RoutingKeys.Pan)
        {
            return (-1.0, 1.0);
        }

        if (RoutingKeys.TryParseSend(targetKey, out _))
        {
            return (0.0, 1.0);
        }

        if (RoutingKeys.TryParseEffectParameter(targetKey, out Guid effectIdentifier, out string parameterIdentifier))
        {
            effect = effects.InstanceFor(effectIdentifier);
            if (effect is not null)
            {
                for (int index = 0; index < effect.Parameters.Count; index++)
                {
                    if (effect.Parameters[index].Identifier == parameterIdentifier)
                    {
                        parameterIndex = index;
                        defaultValue = effect.Parameters[index].DefaultValue;
                        return (effect.Parameters[index].Minimum, effect.Parameters[index].Maximum);
                    }
                }
            }
        }

        return (double.NaN, double.NaN);
    }

    private Dictionary<string, ParameterAutomation> BindLanes(
        string channelKey,
        List<AutomationLaneDefinition> lanes,
        List<ModulatorDefinition> modulators,
        EffectChainRuntime effects,
        int sendCount,
        HashSet<(string ChannelKey, string TargetKey)> usedKeys,
        double volumeDecibels,
        double pan,
        Func<int, double> sendLevel)
    {
        Dictionary<string, ParameterAutomation> automations = [];
        IEnumerable<string> targetKeys = lanes.Select(lane => lane.TargetKey)
            .Concat(modulators.Where(modulator => modulator.IsEnabled).SelectMany(modulator => modulator.Targets).Where(target => target.Depth > 0.0).Select(target => target.TargetKey))
            .Where(targetKey => !string.IsNullOrEmpty(targetKey))
            .Distinct(StringComparer.Ordinal);
        foreach (string targetKey in targetKeys)
        {
            (double minimum, double maximum) = RangeFor(targetKey, effects, out _, out _, out double defaultValue);
            if (double.IsNaN(minimum) || (RoutingKeys.TryParseSend(targetKey, out int sendIndex) && sendIndex >= sendCount))
            {
                continue;
            }

            double manualValue = targetKey switch
            {
                RoutingKeys.Volume => volumeDecibels,
                RoutingKeys.Pan => pan,
                _ when RoutingKeys.TryParseSend(targetKey, out int busIndex) => sendLevel(busIndex),
                _ => ManualEffectValue(effects, targetKey, defaultValue),
            };

            if (!_automationByKey.TryGetValue((channelKey, targetKey), out ParameterAutomation? automation)
                || Math.Abs(automation.Minimum - minimum) > 1e-12
                || Math.Abs(automation.Maximum - maximum) > 1e-12)
            {
                automation = new ParameterAutomation(channelKey, targetKey, minimum, maximum, manualValue);
                _automationByKey[(channelKey, targetKey)] = automation;
            }

            AutomationLaneDefinition? lane = lanes.FirstOrDefault(candidate => candidate.TargetKey == targetKey);
            automation.Curve = lane is { Points.Count: > 0 } ? new AutomationCurve(lane.Points) : null;
            automation.TrimOffset = lane?.TrimOffset ?? 0.0;
            automation.Modulators = [.. modulators
                .Where(modulator => modulator.IsEnabled)
                .SelectMany(modulator => modulator.Targets.Where(target => target.TargetKey == targetKey && target.Depth > 0.0).Select(target => new ModulatorState(modulator, target.Depth)))];
            if (!automation.IsOverridden)
            {
                automation.ManualValue = manualValue;
            }

            usedKeys.Add((channelKey, targetKey));
            automations[targetKey] = automation;
        }

        return automations;
    }

    private static double ManualEffectValue(EffectChainRuntime effects, string targetKey, double defaultValue)
    {
        if (RoutingKeys.TryParseEffectParameter(targetKey, out Guid effectIdentifier, out string parameterIdentifier))
        {
            EffectDefinition? definition = effects.Definitions.FirstOrDefault(candidate => candidate.Identifier == effectIdentifier);
            if (definition is not null && definition.Parameters.TryGetValue(parameterIdentifier, out double storedValue))
            {
                return storedValue;
            }
        }

        return defaultValue;
    }

    private static void ApplyStripAutomation(ChannelStripNode strip, Dictionary<string, ParameterAutomation> automations, EffectChainRuntime effects)
    {
        strip.VolumeAutomation = ActiveOrNull(automations.GetValueOrDefault(RoutingKeys.Volume));
        strip.PanAutomation = ActiveOrNull(automations.GetValueOrDefault(RoutingKeys.Pan));
        List<EffectParameterAutomation> effectBindings = [];
        foreach ((string targetKey, ParameterAutomation automation) in automations)
        {
            if (!automation.IsActive)
            {
                continue;
            }

            RangeFor(targetKey, effects, out AudioEffect? effect, out int parameterIndex, out _);
            if (effect is not null && parameterIndex >= 0)
            {
                effectBindings.Add(new EffectParameterAutomation(effect, parameterIndex, automation));
            }
        }

        // Ein Regler, den Kurve oder LFO eben noch geführt haben und jetzt nicht mehr: zurück auf den eingestellten Wert –
        // sonst bliebe er dort stehen, wo die Bewegung zuletzt war.
        foreach (EffectParameterAutomation previous in strip.EffectAutomations)
        {
            if (!effectBindings.Exists(binding => ReferenceEquals(binding.Effect, previous.Effect) && binding.ParameterIndex == previous.ParameterIndex))
            {
                previous.Effect.SetParameter(previous.ParameterIndex, previous.Automation.ManualValue);
            }
        }

        strip.EffectAutomations = effectBindings;
    }

    private GroupBusRuntime? FindGroupBus(Guid busIdentifier)
        => busIdentifier == Guid.Empty ? null : _groupBuses.FirstOrDefault(bus => bus.Definition.Identifier == busIdentifier);

    private void BuildGroupBuses(ProjectDocument projectDocument)
    {
        foreach (GroupBusDefinition busDefinition in projectDocument.GroupBuses)
        {
            ChannelStripNode busStrip = _graph.AddNode(new ChannelStripNode(busDefinition.Name)
            {
                VolumeDecibels = busDefinition.VolumeDecibels,
                Pan = busDefinition.Pan,
                IsMuted = busDefinition.IsMuted,
                Inserts = new EffectChainRuntime(busDefinition.Effects),
            });
            LatencyDelayNode busDelay = _graph.AddNode(new LatencyDelayNode($"{busDefinition.Name} delay"));
            _graph.Connect(busStrip, busDelay);
            _groupBuses.Add(new GroupBusRuntime(busDefinition, busStrip, busDelay));
        }

        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            GroupBusRuntime? target = FindGroupBus(groupBus.Definition.OutputBusIdentifier);
            if (target is not null && LeadsBackTo(target, groupBus))
            {
                _routingProblems.Add($"{groupBus.Definition.Name} → {target.Definition.Name}: loop");
                target = null;
            }

            groupBus.OutputTarget = target;
            _graph.Connect(groupBus.OutputDelay, target is null ? Master : target.ChannelStrip);
        }
    }

    // True, wenn die Kette der Ziele ab start zu bus zurückführt (Rückkopplung).
    private bool LeadsBackTo(GroupBusRuntime start, GroupBusRuntime bus)
    {
        HashSet<GroupBusRuntime> visited = [];
        GroupBusRuntime? current = start;
        while (current is not null && visited.Add(current))
        {
            if (current == bus)
            {
                return true;
            }

            current = FindGroupBus(current.Definition.OutputBusIdentifier);
        }

        return current is not null;
    }

    private IEnumerable<(ChannelStripNode Strip, EffectChainRuntime Effects)> AllStrips()
    {
        foreach (TrackRuntime track in _tracks)
        {
            yield return (track.ChannelStrip, track.Effects);
        }

        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            yield return (groupBus.ChannelStrip, groupBus.Effects);
        }

        foreach (ReturnBusRuntime returnBus in _returnBuses)
        {
            yield return (returnBus.ChannelStrip, returnBus.Effects);
        }
    }

    private void BuildSidechainDependencies()
    {
        foreach ((ChannelStripNode destinationStrip, EffectChainRuntime effects) in AllStrips().ToList())
        {
            foreach (EffectDefinition definition in effects.Definitions.Where(definition => definition.SidechainSourceIdentifier != Guid.Empty))
            {
                TrackRuntime? sourceTrack = _tracks.FirstOrDefault(track => track.Definition.Identifier == definition.SidechainSourceIdentifier);
                if (sourceTrack is null || ReferenceEquals(sourceTrack.ChannelStrip, destinationStrip) || _sidechainLinks.Contains((destinationStrip, sourceTrack.ChannelStrip)))
                {
                    continue;
                }

                if (_graph.WouldCreateCycle(sourceTrack.ChannelStrip, destinationStrip))
                {
                    _routingProblems.Add($"Sidechain {sourceTrack.Definition.Name} → {destinationStrip.Name}: loop");
                    continue;
                }

                _graph.AddDependency(sourceTrack.ChannelStrip, destinationStrip);
                _sidechainLinks.Add((destinationStrip, sourceTrack.ChannelStrip));
            }
        }
    }

    private void RefreshSidechains()
    {
        HashSet<ChannelStripNode> preFaderSources = new(ReferenceEqualityComparer.Instance);
        foreach ((ChannelStripNode destinationStrip, EffectChainRuntime effects) in AllStrips())
        {
            foreach (EffectDefinition definition in effects.Definitions)
            {
                if (effects.InstanceFor(definition) is not CompressorEffect compressor)
                {
                    continue;
                }

                TrackRuntime? sourceTrack = definition.SidechainSourceIdentifier == Guid.Empty
                    ? null
                    : _tracks.FirstOrDefault(track => track.Definition.Identifier == definition.SidechainSourceIdentifier);
                if (sourceTrack is null || !_sidechainLinks.Contains((destinationStrip, sourceTrack.ChannelStrip)))
                {
                    compressor.SidechainSignal = null;
                    compressor.SidechainFilterMode = 0;
                    continue;
                }

                if (compressor.SidechainSignal is not StripSidechainSignal existingSignal
                    || !ReferenceEquals(existingSignal.SourceStrip, sourceTrack.ChannelStrip)
                    || existingSignal.IsPreFader != definition.IsSidechainPreFader)
                {
                    compressor.SidechainSignal = new StripSidechainSignal(sourceTrack.ChannelStrip, definition.IsSidechainPreFader);
                }

                compressor.SidechainFilterMode = (int)definition.SidechainFilter;
                if (definition.IsSidechainPreFader)
                {
                    preFaderSources.Add(sourceTrack.ChannelStrip);
                }
            }
        }

        addPreFaderVoices(preFaderSources);
        foreach ((ChannelStripNode strip, _) in AllStrips())
        {
            strip.IsPreFaderTapNeeded = preFaderSources.Contains(strip);
        }
    }

    private int ArrivalAtBusOutput(GroupBusRuntime groupBus, Dictionary<GroupBusRuntime, int> arrivalByBus)
    {
        if (arrivalByBus.TryGetValue(groupBus, out int knownArrival))
        {
            return knownArrival;
        }

        int inputArrival = 0;
        foreach (TrackRuntime track in _tracks.Where(track => track.OutputTarget == groupBus))
        {
            inputArrival = Math.Max(inputArrival, track.ChannelStrip.LatencySamples);
        }

        foreach (GroupBusRuntime childBus in _groupBuses.Where(bus => bus.OutputTarget == groupBus))
        {
            inputArrival = Math.Max(inputArrival, ArrivalAtBusOutput(childBus, arrivalByBus));
        }

        int arrival = inputArrival + groupBus.ChannelStrip.LatencySamples;
        arrivalByBus[groupBus] = arrival;
        return arrival;
    }

    private string LongestPathDescription(string masterInputName)
    {
        // Den Weg rückwärts bis zur Spur mit der größten Verzögerung verfolgen.
        TrackRuntime? slowestTrack = _tracks.Count == 0 ? null : _tracks.MaxBy(track => track.ChannelStrip.LatencySamples);
        return slowestTrack is not null && slowestTrack.ChannelStrip.LatencySamples > 0 && slowestTrack.Definition.Name != masterInputName
            ? $"{slowestTrack.Definition.Name} → {masterInputName}"
            : masterInputName;
    }
}
