using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Automation oder LFO auf einem Instrument-Schnellregler.</summary>
/// <param name="MacroIdentifier">Regler („cutoff“).</param>
/// <param name="Info">Bereich und Einheit.</param>
/// <param name="Automation">Kurve und Modulatoren.</param>
/// <param name="BaseValue">Reglerwert ohne Automation.</param>
public sealed record MacroAutomation(string MacroIdentifier, EffectParameterInfo Info, ParameterAutomation Automation, double BaseValue);

/// <summary>
/// Instrument-Schnellregler mit Automation und LFO: Ein Steuer-Thread rechnet etwa 200-mal pro Sekunde die Werte und
/// übergibt sie dem Instrument (dessen Parameter werden im Audio-Thread übernommen). Beim Offline-Rechnen (Export,
/// Vorausberechnung) geschieht das blockgenau im Rechen-Thread.
/// </summary>
public sealed partial class PlaybackEngine
{
    private Thread? _macroThread;
    private volatile bool _isMacroThreadRunning;

    /// <summary>Schnellregler blockgenau im Rechen-Thread anwenden statt im Steuer-Thread (Offline-Rechnen).</summary>
    public bool AppliesMacrosSynchronously { get; set; }

    private void BindMacroAutomation(TrackRuntime track, string channelKey, HashSet<(string ChannelKey, string TargetKey)> usedKeys)
    {
        TrackDefinition definition = track.Definition;
        IReadOnlyList<EffectParameterInfo> infos = InstrumentMacros.ForTrack(definition);
        List<MacroAutomation> bindings = [];
        IEnumerable<string> keys = definition.AutomationLanes.Where(lane => lane.Points.Count > 0).Select(lane => lane.TargetKey)
            .Concat(definition.Modulators.Where(modulator => modulator.IsEnabled).SelectMany(modulator => modulator.Targets).Select(target => target.TargetKey))
            .Concat(track.RondoMotionTargets.Select(RoutingKeys.InstrumentMacro))
            .Distinct(StringComparer.Ordinal);
        foreach (string key in keys)
        {
            if (!RoutingKeys.TryParseInstrumentMacro(key, out string macroIdentifier) || infos.FirstOrDefault(info => info.Identifier == macroIdentifier) is not EffectParameterInfo info)
            {
                continue;
            }

            double baseValue = InstrumentMacros.CurrentValue(definition, macroIdentifier);
            ParameterAutomation automation = new(channelKey, key, info.Minimum, info.Maximum, baseValue);
            AutomationLaneDefinition? lane = definition.AutomationLanes.FirstOrDefault(candidate => candidate.TargetKey == key);
            automation.Curve = lane is { Points.Count: > 0 } ? new AutomationCurve(lane.Points) : null;
            automation.TrimOffset = lane?.TrimOffset ?? 0.0;
            automation.Modulators = [.. definition.Modulators
                .Where(modulator => modulator.IsEnabled)
                .SelectMany(modulator => modulator.Targets.Where(target => target.TargetKey == key && target.Depth > 0.0).Select(target => new ModulatorState(modulator, target.Depth)))];
            bindings.Add(new MacroAutomation(macroIdentifier, info, automation, baseValue));
            usedKeys.Add((channelKey, key));
        }

        lock (track.LastAppliedMacros)
        {
            track.MacroAutomations = bindings;
            track.LastAppliedMacros.Clear();
        }

        if (bindings.Count == 0)
        {
            // Ohne Automation gelten wieder die gespeicherten Reglerwerte.
            RefreshInstrumentMacros(track);
        }

        if (bindings.Count > 0 && !AppliesMacrosSynchronously)
        {
            EnsureMacroThread();
        }
    }

    /// <summary>Rechnet die Schnellregler an einer Stelle und gibt sie an die Instrumente (falls geändert).</summary>
    internal void ApplyMacroAutomation(double beat)
    {
        double seconds = TempoMap.BeatToSeconds(beat);
        foreach (TrackRuntime track in _tracks)
        {
            IReadOnlyList<MacroAutomation> bindings = track.MacroAutomations;
            if (bindings.Count == 0)
            {
                continue;
            }

            lock (track.LastAppliedMacros)
            {
                ApplyMacros(track, track.MacroAutomations, beat, seconds);
            }
        }
    }

    private void ApplyMacros(TrackRuntime track, IReadOnlyList<MacroAutomation> bindings, double beat, double seconds)
    {
        bool isChanged = false;
        Dictionary<string, double> values = new(track.Definition.InstrumentMacros);
        foreach (MacroAutomation binding in bindings)
        {
            double value = binding.Automation.Resolve(binding.BaseValue, beat, seconds);
            double motion = rondoMotionAt(track, binding.MacroIdentifier, beat, out double motionDepth);
            if (!double.IsNaN(motion))
            {
                // Ring „Bewegung“: um den eingestellten Wert herum, Mitte = keine Änderung.
                value = shiftByMotion(binding.Info, value, (motion - 0.5) * motionDepth);
            }

            values[binding.MacroIdentifier] = value;
            double tolerance = (binding.Info.Maximum - binding.Info.Minimum) * 0.002;
            if (!track.LastAppliedMacros.TryGetValue(binding.MacroIdentifier, out double previous) || Math.Abs(previous - value) > tolerance)
            {
                isChanged = true;
            }
        }

        if (!isChanged)
        {
            return;
        }

        foreach (MacroAutomation binding in bindings)
        {
            track.LastAppliedMacros[binding.MacroIdentifier] = values[binding.MacroIdentifier];
        }

        TrackDefinition modulated = new()
        {
            InstrumentKind = track.Definition.InstrumentKind,
            PresetIdentifier = track.Definition.PresetIdentifier,
            InstrumentData = track.Definition.InstrumentData,
            SoundFilePath = track.Definition.SoundFilePath,
            SoundFilePresetIndex = track.Definition.SoundFilePresetIndex,
            InstrumentMacros = values,
        };
        track.InstrumentNode.ScheduleParameterUpdate(InstrumentFactory.CreateParameters(modulated));
    }

    private void EnsureMacroThread()
    {
        if (_macroThread is not null)
        {
            return;
        }

        _isMacroThreadRunning = true;
        _macroThread = new Thread(() =>
        {
            while (_isMacroThreadRunning)
            {
                try
                {
                    ApplyMacroAutomation(PositionBeats);
                }
                catch (InvalidOperationException)
                {
                    // Liste wurde gerade umgebaut – nächster Durchlauf.
                }

                Thread.Sleep(5);
            }
        })
        {
            IsBackground = true,
            Name = "AF.MIXER macro modulation",
            Priority = ThreadPriority.AboveNormal,
        };
        _macroThread.Start();
    }

    private void StopMacroThread()
    {
        _isMacroThreadRunning = false;
        _macroThread?.Join(200);
        _macroThread = null;
    }
}
