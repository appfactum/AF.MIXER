using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Effects;

/// <summary>
/// Laufende Effektkette eines Kanals (Spur, Return-Bus oder Master). Die Definitionen im Projekt sind die Vorlage;
/// <see cref="Synchronize"/> gleicht die laufenden Effekte damit ab – im UI-Thread, während der Audio-Thread
/// ungestört weiterläuft (die neue Kette wird als Ganzes ausgetauscht). Unveränderte Effekte behalten ihren Zustand,
/// so reißt z. B. eine Hallfahne beim Hinzufügen eines EQ nicht ab.
/// </summary>
public sealed class EffectChainRuntime : IDisposable
{
    /// <summary>Präfix der Effektarten von Plugins („plugin:vst3:…“).</summary>
    public const string PluginKindPrefix = "plugin:";
    private readonly Dictionary<EffectDefinition, AudioEffect> _instancesByDefinition = new(ReferenceEqualityComparer.Instance);
    private AudioEffect[] _activeEffects = [];
    private double _sampleRate = 48_000.0;
    private int _maximumBlockSize = 256;
    private bool _isPrepared;

    /// <summary>Erzeugt die Kette für eine Definitionsliste aus dem Projekt.</summary>
    public EffectChainRuntime(List<EffectDefinition> definitions)
    {
        Definitions = definitions;
        Synchronize();
    }

    /// <summary>
    /// Erzeugt Plugin-Effekte zu ihrer Definition (Kennung für die Wiederverwendung der Sandbox);
    /// von der Plugin-Anbindung gesetzt. Null oder Ergebnis null: das Plugin fehlt, der Effekt wird übersprungen.
    /// </summary>
    public static Func<EffectDefinition, AudioEffect?>? PluginEffectFactory { get; set; }

    /// <summary>Die Effekte im Projekt (wird von der Oberfläche bearbeitet, danach <see cref="Synchronize"/>).</summary>
    public List<EffectDefinition> Definitions { get; }

    /// <summary>Laufende Effekte in Signalreihenfolge.</summary>
    public IReadOnlyList<AudioEffect> ActiveEffects => Volatile.Read(ref _activeEffects);

    /// <summary>Summe der Verzögerungen aller laufenden Effekte in Samples.</summary>
    public int LatencySamples
    {
        get
        {
            int totalLatency = 0;
            foreach (AudioEffect effect in Volatile.Read(ref _activeEffects))
            {
                totalLatency += effect.LatencySamples;
            }

            return totalLatency;
        }
    }

    /// <summary>Laufender Effekt zur Kennung einer Definition; null, wenn unbekannt.</summary>
    public AudioEffect? InstanceFor(Guid effectIdentifier)
    {
        EffectDefinition? definition = Definitions.FirstOrDefault(candidate => candidate.Identifier == effectIdentifier);
        return definition is null ? null : InstanceFor(definition);
    }

    /// <summary>Laufender Effekt zu einer Definition (für Regler und Anzeigen); null, wenn unbekannt.</summary>
    public AudioEffect? InstanceFor(EffectDefinition definition) => _instancesByDefinition.GetValueOrDefault(definition);

    /// <summary>Bereitet alle Effekte vor (nur bei angehaltener Audioausgabe).</summary>
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        _maximumBlockSize = maximumBlockSize;
        _isPrepared = true;
        foreach (AudioEffect effect in _instancesByDefinition.Values)
        {
            effect.Prepare(sampleRate, maximumBlockSize);
        }
    }

    /// <summary>
    /// Gleicht die laufende Kette mit den Definitionen ab: neue Effekte werden erzeugt und vorbereitet,
    /// Parameter und Umgehen übernommen, entfernte verworfen. Im UI-Thread aufrufen.
    /// </summary>
    public void Synchronize()
    {
        List<AudioEffect> chainEffects = new(Definitions.Count);
        HashSet<EffectDefinition> currentDefinitions = new(ReferenceEqualityComparer.Instance);
        foreach (EffectDefinition definition in Definitions)
        {
            currentDefinitions.Add(definition);
            if (!_instancesByDefinition.TryGetValue(definition, out AudioEffect? effect) || effect.KindIdentifier != definition.Kind)
            {
                effect = definition.Kind.StartsWith(PluginKindPrefix, StringComparison.Ordinal)
                    ? PluginEffectFactory?.Invoke(definition)
                    : EffectCatalog.Create(definition.Kind, null);
                if (effect is null)
                {
                    continue;
                }

                if (effect is Dsp.IStatefulProcessor stateful && definition.PluginState.Length > 0)
                {
                    stateful.RestoreState(definition.PluginState);
                }

                if (_isPrepared)
                {
                    effect.Prepare(_sampleRate, _maximumBlockSize);
                }

                _instancesByDefinition[definition] = effect;
            }

            ApplyDefinition(effect, definition);
            chainEffects.Add(effect);
        }

        List<AudioEffect> removed = [];
        foreach (EffectDefinition staleDefinition in _instancesByDefinition.Keys.Where(definition => !currentDefinitions.Contains(definition)).ToList())
        {
            if (_instancesByDefinition.Remove(staleDefinition, out AudioEffect? staleEffect))
            {
                removed.Add(staleEffect);
            }
        }

        Volatile.Write(ref _activeEffects, [.. chainEffects]);
        DisposeLater(removed);
    }

    /// <summary>Schreibt den Zustand aller Plugins in ihre Definitionen (vor dem Speichern).</summary>
    public void CaptureStates()
    {
        foreach ((EffectDefinition definition, AudioEffect effect) in _instancesByDefinition)
        {
            if (effect is Dsp.IStatefulProcessor stateful && stateful.CaptureState() is string state)
            {
                definition.PluginState = state;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        AudioEffect[] effects = [.. _instancesByDefinition.Values];
        _instancesByDefinition.Clear();
        Volatile.Write(ref _activeEffects, []);
        foreach (IDisposable disposable in effects.OfType<IDisposable>())
        {
            disposable.Dispose();
        }
    }

    // Entfernte Effekte erst freigeben, wenn der Audio-Thread die neue Kette sicher übernommen hat.
    private static void DisposeLater(List<AudioEffect> removed)
    {
        List<IDisposable> disposables = [.. removed.OfType<IDisposable>()];
        if (disposables.Count == 0)
        {
            return;
        }

        _ = Task.Delay(500).ContinueWith(_ => disposables.ForEach(disposable => disposable.Dispose()), TaskScheduler.Default);
    }

    /// <summary>Verarbeitet einen Block mit allen Effekten (Audio-Thread).</summary>
    public void Process(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        AudioEffect[] effects = Volatile.Read(ref _activeEffects);
        for (int effectIndex = 0; effectIndex < effects.Length; effectIndex++)
        {
            effects[effectIndex].Process(leftChannel, rightChannel, timing);
        }
    }

    private static void ApplyDefinition(AudioEffect effect, EffectDefinition definition)
    {
        for (int parameterIndex = 0; parameterIndex < effect.Parameters.Count; parameterIndex++)
        {
            EffectParameterInfo parameter = effect.Parameters[parameterIndex];
            double value = definition.Parameters.TryGetValue(parameter.Identifier, out double storedValue) ? storedValue : parameter.DefaultValue;
            if (Math.Abs(effect.GetParameter(parameterIndex) - parameter.Clamp(value)) > 1e-12)
            {
                effect.SetParameter(parameterIndex, value);
            }
        }

        effect.IsBypassed = definition.IsBypassed;
    }
}
