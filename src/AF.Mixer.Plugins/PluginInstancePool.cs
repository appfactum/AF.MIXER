using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>
/// Hält laufende Sandboxen über einen Neuaufbau der Engine hinweg: Die neue Engine übernimmt die Sandbox derselben
/// Effekt- bzw. Spurkennung samt Zustand, statt den Prozess neu zu starten. Nicht wieder übernommene Sandboxen
/// werden nach wenigen Sekunden beendet.
/// </summary>
public static class PluginInstancePool
{
    private const int IdleMilliseconds = 4_000;

    private static readonly Lock Gate = new();
    private static readonly Dictionary<Guid, Entry> Entries = [];
    private static Timer? _sweeper;

    /// <summary>Anzahl laufender Sandboxen.</summary>
    public static int Count
    {
        get
        {
            lock (Gate)
            {
                return Entries.Count;
            }
        }
    }

    /// <summary>Alle laufenden Sandboxen (für Anzeigen und Tests).</summary>
    public static IReadOnlyList<(Guid Owner, PluginSandbox Sandbox)> Snapshot()
    {
        lock (Gate)
        {
            return [.. Entries.Select(pair => (pair.Key, pair.Value.Sandbox))];
        }
    }

    /// <summary>Sandbox für eine Kennung übernehmen oder neu anlegen.</summary>
    public static PluginSandbox Acquire(Guid ownerKey, PluginDescription plugin, object owner)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        lock (Gate)
        {
            if (Entries.TryGetValue(ownerKey, out Entry? entry) && entry.Sandbox.Plugin.Key == plugin.Key && !entry.Sandbox.HasGivenUp)
            {
                entry.Owner = owner;
                return entry.Sandbox;
            }

            if (entry is not null)
            {
                entry.Sandbox.Dispose();
            }

            PluginSandbox sandbox = new(plugin, isOffline: false);
            Entries[ownerKey] = new Entry(sandbox) { Owner = owner };
            return sandbox;
        }
    }

    /// <summary>Gibt eine Sandbox frei (sie läuft kurz weiter, falls die neue Engine sie übernimmt).</summary>
    public static void Release(Guid ownerKey, object owner)
    {
        lock (Gate)
        {
            if (Entries.TryGetValue(ownerKey, out Entry? entry) && ReferenceEquals(entry.Owner, owner))
            {
                entry.Owner = null;
                entry.ReleasedAt = Environment.TickCount64;
                _sweeper ??= new Timer(_ => Sweep(), null, 1_000, 1_000);
            }
        }
    }

    /// <summary>Laufende Sandbox einer Kennung (für den Zustand beim Export).</summary>
    public static PluginSandbox? Live(Guid ownerKey)
    {
        lock (Gate)
        {
            return Entries.TryGetValue(ownerKey, out Entry? entry) ? entry.Sandbox : null;
        }
    }

    /// <summary>Beendet alle Sandboxen (Programmende).</summary>
    public static void ShutdownAll()
    {
        List<PluginSandbox> sandboxes;
        lock (Gate)
        {
            sandboxes = [.. Entries.Values.Select(entry => entry.Sandbox)];
            Entries.Clear();
        }

        sandboxes.ForEach(sandbox => sandbox.Dispose());
        PluginHostWarmPool.Shutdown();
    }

    /// <summary>Beendet nicht wieder übernommene Sandboxen.</summary>
    public static void Sweep(bool force = false)
    {
        List<PluginSandbox> expired = [];
        lock (Gate)
        {
            foreach ((Guid key, Entry entry) in Entries.ToList())
            {
                if (entry.Owner is null && (force || Environment.TickCount64 - entry.ReleasedAt > IdleMilliseconds))
                {
                    Entries.Remove(key);
                    expired.Add(entry.Sandbox);
                }
            }
        }

        expired.ForEach(sandbox => sandbox.Dispose());
    }

    private sealed class Entry(PluginSandbox sandbox)
    {
        public PluginSandbox Sandbox { get; } = sandbox;

        public object? Owner { get; set; }

        public long ReleasedAt { get; set; }
    }
}
