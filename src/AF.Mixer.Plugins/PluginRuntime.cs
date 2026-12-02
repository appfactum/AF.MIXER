using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>Meldung einer Plugin-Instanz an die Oberfläche (aus beliebigen Threads).</summary>
/// <param name="OwnerKey">Effekt- bzw. Spurkennung.</param>
/// <param name="Kind">Art.</param>
/// <param name="ParameterId">Parameter (bei Änderungen).</param>
/// <param name="Value">Wert.</param>
/// <param name="Gesture">„begin“, „end“ oder leer.</param>
/// <param name="PluginName">Name des Plugins.</param>
public sealed record PluginInstanceEvent(Guid OwnerKey, PluginInstanceEventKind Kind, uint ParameterId, double Value, string Gesture, string PluginName);

/// <summary>Art einer Meldung.</summary>
public enum PluginInstanceEventKind
{
    /// <summary>Parameter in der Plugin-Oberfläche geändert.</summary>
    ParameterEdited,

    /// <summary>Abgestürzt (Spur stumm).</summary>
    Crashed,

    /// <summary>Neu gestartet.</summary>
    Restarted,

    /// <summary>Oberfläche geschlossen.</summary>
    EditorClosed,

    /// <summary>Latenz oder Parameter geändert.</summary>
    DescriptionChanged,

    /// <summary>Werte-Texte des Plugins sind eingetroffen (Regler-Beschriftungen neu lesen).</summary>
    ValueTextsArrived,
}

/// <summary>Verbindet Plugins mit Engine und Katalog (einmal beim Start aufrufen).</summary>
public static class PluginRuntime
{
    private static readonly ConditionalWeakTable<PluginSandbox, object> Subscribed = [];
    private static readonly Lock Gate = new();

    /// <summary>Meldungen aller Instanzen.</summary>
    public static event EventHandler<PluginInstanceEvent>? InstanceEvent;

    /// <summary>Plugin-Liste.</summary>
    public static PluginRegistry Registry => PluginRegistry.Shared;

    /// <summary>Hängt Plugins in Katalog, Effektketten und Instrumente ein.</summary>
    public static void Install()
    {
        EffectCatalog.ExternalKindResolver = ResolveKind;
        EffectChainRuntime.PluginEffectFactory = CreateEffect;
        InstrumentFactory.PluginInstrumentFactory = CreateInstrument;
        InstrumentMacros.PluginMacroResolver = track => Registry.Find(track.PresetIdentifier) is PluginDescription plugin ? PluginParameters.Infos(plugin, out _) : [];
        InstrumentCatalog.PluginNameResolver = key => Registry.Find(key)?.Name;
    }

    /// <summary>Plugin-Schlüssel aus einer Effektart („plugin:clap:…“ → „clap:…“).</summary>
    public static string? KeyFromKind(string kind)
        => kind.StartsWith(EffectChainRuntime.PluginKindPrefix, StringComparison.Ordinal) ? kind[EffectChainRuntime.PluginKindPrefix.Length..] : null;

    /// <summary>Effektdefinition für ein Plugin.</summary>
    public static EffectDefinition CreateEffectDefinition(PluginDescription plugin) => new() { Kind = PluginParameters.KindFor(plugin) };

    /// <summary>Spurdefinition für ein Instrument-Plugin.</summary>
    public static TrackDefinition CreateTrackDefinition(PluginDescription plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        return new TrackDefinition
        {
            Name = plugin.Name,
            InstrumentKind = InstrumentKind.Plugin,
            PresetIdentifier = plugin.Key,
            ColorToken = "track-violet",
            VolumeDecibels = -6.0,
        };
    }

    /// <summary>
    /// Startet schon einmal einen Sandbox-Prozess, damit das nächste Plugin sofort lädt (beim Programmstart, wenn
    /// Plugins installiert sind).
    /// </summary>
    public static void PrewarmHost()
    {
        if (Registry.Plugins.Count > 0)
        {
            PluginHostWarmPool.Prewarm();
        }
    }

    /// <summary>Laufende Sandbox einer Effekt- oder Spurkennung.</summary>
    public static PluginSandbox? SandboxFor(Guid ownerKey) => PluginInstancePool.Live(ownerKey);

    private static EffectKindInfo? ResolveKind(string kind)
    {
        if (KeyFromKind(kind) is not string key)
        {
            return null;
        }

        PluginDescription? plugin = Registry.Find(key);
        if (plugin is null)
        {
            return new EffectKindInfo(kind, new LocalizedName("Missing plug-in", "Fehlendes Plugin"), new LocalizedName(key, key), () => new MissingPluginEffect(kind), [new EffectPreset(new LocalizedName("Default", "Standard"), new Dictionary<string, double>())])
            {
                ParameterInfos = [],
                ExternalSource = key,
            };
        }

        IReadOnlyList<EffectParameterInfo> infos = PluginParameters.Infos(plugin, out _);
        string source = plugin.Vendor + " · " + (plugin.Format == PluginFormat.Vst3 ? "VST3" : "CLAP");
        return new EffectKindInfo(kind, new LocalizedName(plugin.Name, plugin.Name), new LocalizedName(source, source), () => new MissingPluginEffect(kind, infos), [new EffectPreset(new LocalizedName("Default", "Standard"), new Dictionary<string, double>())])
        {
            ParameterInfos = infos,
            ExternalSource = source,
        };
    }

    private static PluginEffect? CreateEffect(EffectDefinition definition)
    {
        if (KeyFromKind(definition.Kind) is not string key || Registry.Find(key) is not PluginDescription plugin || !PluginHostLocator.IsAvailable)
        {
            return null;
        }

        PluginEffect effect = new(plugin, definition.Identifier, RenderScope.IsOffline);
        Subscribe(effect.Sandbox, definition.Identifier, plugin.Name, (id, value) => effect.AdoptEditedValue(id, value));
        return effect;
    }

    private static InstrumentCreationResult CreateInstrument(TrackDefinition track)
    {
        if (Registry.Find(track.PresetIdentifier) is not PluginDescription plugin)
        {
            return new InstrumentCreationResult(new Engine.Audio.SilentInstrument(), "plugin-missing");
        }

        if (!PluginHostLocator.IsAvailable)
        {
            return new InstrumentCreationResult(new Engine.Audio.SilentInstrument(), "plugin-host-missing");
        }

        PluginInstrument instrument = new(plugin, track.Identifier, RenderScope.IsOffline);
        if (track.InstrumentData.Length > 0)
        {
            instrument.RestoreState(track.InstrumentData);
        }

        Subscribe(instrument.Sandbox, track.Identifier, plugin.Name, (id, value) => instrument.AdoptEditedValue(id, value));
        return new InstrumentCreationResult(instrument, null);
    }

    private static void Subscribe(PluginSandbox sandbox, Guid ownerKey, string name, Action<uint, double> adopt)
    {
        if (sandbox.IsOffline)
        {
            return;
        }

        // Wiederverwendete Sandbox: Meldungen gehen schon an diese Kennung, nur das neue Objekt übernimmt die Werte.
        CurrentAdopters[ownerKey] = adopt;
        lock (Gate)
        {
            if (Subscribed.TryGetValue(sandbox, out _))
            {
                return;
            }

            Subscribed.Add(sandbox, new object());
        }

        sandbox.ParameterEdited += (id, value, gesture) =>
        {
            if (gesture.Length == 0)
            {
                CurrentAdopters.GetValueOrDefault(ownerKey)?.Invoke(id, value);
            }

            InstanceEvent?.Invoke(null, new PluginInstanceEvent(ownerKey, PluginInstanceEventKind.ParameterEdited, id, value, gesture, name));
        };
        sandbox.Crashed += () => InstanceEvent?.Invoke(null, new PluginInstanceEvent(ownerKey, PluginInstanceEventKind.Crashed, 0, 0, string.Empty, name));
        sandbox.Restarted += () => InstanceEvent?.Invoke(null, new PluginInstanceEvent(ownerKey, PluginInstanceEventKind.Restarted, 0, 0, string.Empty, name));
        sandbox.EditorClosed += () => InstanceEvent?.Invoke(null, new PluginInstanceEvent(ownerKey, PluginInstanceEventKind.EditorClosed, 0, 0, string.Empty, name));
        sandbox.DescriptionChanged += () => InstanceEvent?.Invoke(null, new PluginInstanceEvent(ownerKey, PluginInstanceEventKind.DescriptionChanged, 0, 0, string.Empty, name));
        sandbox.ValueTextsArrived += () => InstanceEvent?.Invoke(null, new PluginInstanceEvent(ownerKey, PluginInstanceEventKind.ValueTextsArrived, 0, 0, string.Empty, name));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, Action<uint, double>> CurrentAdopters = new();

    /// <summary>Platzhalter, wenn ein Plugin fehlt oder nur seine Parameter gebraucht werden: Signal läuft unverändert durch.</summary>
    private sealed class MissingPluginEffect(string kind, IReadOnlyList<EffectParameterInfo>? parameters = null) : AudioEffect(parameters ?? [])
    {
        public override string KindIdentifier { get; } = kind;

        protected override void OnPrepare(double sampleRate, int maximumBlockSize)
        {
        }

        protected override void OnParametersChanged()
        {
        }

        protected override void OnReset()
        {
        }

        protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
        {
        }
    }
}
