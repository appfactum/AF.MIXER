using static AF.Mixer.Audio.Mac.CoreAudio;

namespace AF.Mixer.Audio.Mac;

/// <summary>Meldet, wenn sich Eigenschaften eines Core-Audio-Objekts ändern.</summary>
internal sealed unsafe class PropertyWatch : IDisposable
{
    private readonly uint _subject;
    private readonly string[] _selectors;
    private readonly Action _onChanged;
    private GCHandle _self;

    /// <summary>Beginnt zu beobachten.</summary>
    /// <param name="subject">Objekt.</param>
    /// <param name="onChanged">Läuft in einem Thread des Pools.</param>
    /// <param name="selectors">Eigenschaften.</param>
    public PropertyWatch(uint subject, Action onChanged, params string[] selectors)
    {
        _subject = subject;
        _onChanged = onChanged;
        _selectors = selectors;
        _self = GCHandle.Alloc(this);
        foreach (string selector in selectors)
        {
            PropertyAddress address = new() { Selector = Code(selector), Scope = Global };
            _ = AudioObjectAddPropertyListener(subject, &address, &onProperty, GCHandle.ToIntPtr(_self));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_self.IsAllocated)
        {
            return;
        }

        foreach (string selector in _selectors)
        {
            PropertyAddress address = new() { Selector = Code(selector), Scope = Global };
            _ = AudioObjectRemovePropertyListener(_subject, &address, &onProperty, GCHandle.ToIntPtr(_self));
        }

        // Ein Aufruf kann gerade noch laufen: Das Ziel verschwindet sofort, das Handle selbst erst etwas später.
        GCHandle handle = _self;
        _self = default;
        handle.Target = null;
        _ = Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ => handle.Free(), TaskScheduler.Default);
    }

    [UnmanagedCallersOnly]
    private static int onProperty(uint subject, uint count, PropertyAddress* addresses, nint context)
    {
        if (GCHandle.FromIntPtr(context).Target is PropertyWatch watch)
        {
            ThreadPool.QueueUserWorkItem(static changed => changed(), watch._onChanged, preferLocal: false);
        }

        return 0;
    }
}
