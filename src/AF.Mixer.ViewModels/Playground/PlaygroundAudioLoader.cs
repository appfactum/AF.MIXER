using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>
/// Rechnet die Audio-Loops der Audio-Körper im Hintergrund (ein Auftrag nach dem anderen, damit die CPU frei bleibt)
/// und reicht sie an die Engine. Fertige Fassungen bleiben in einem Zwischenspeicher mit Obergrenze; die Engine hält
/// nur die Clips der laufenden und vorgemerkten Plätze.
/// </summary>
internal sealed class PlaygroundAudioLoader
{
    /// <summary>Obergrenze des Zwischenspeichers gerechneter Fassungen (Bytes).</summary>
    internal const long MaximumCachedBytes = 512L * 1024 * 1024;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, (float[] Left, float[] Right)> _rendered = [];
    private readonly LinkedList<string> _usage = [];
    private readonly Dictionary<(PlaygroundBodyRuntime Runtime, int SlotIndex), string> _wanted = [];
    private readonly Action<string> _reportError;
    private Task _tail = Task.CompletedTask;
    private long _cachedBytes;

    /// <summary>Erzeugt den Lader.</summary>
    /// <param name="reportError">Meldung, wenn eine Datei nicht gelesen werden kann (Dateipfad).</param>
    public PlaygroundAudioLoader(Action<string> reportError) => _reportError = reportError;

    /// <summary>Wartet, bis alle angefragten Fassungen gerechnet sind (Tests).</summary>
    internal Task WhenIdle()
    {
        lock (_lock)
        {
            return _tail;
        }
    }

    /// <summary>Bytes im Zwischenspeicher.</summary>
    internal long CachedBytes
    {
        get
        {
            lock (_lock)
            {
                return _cachedBytes;
            }
        }
    }

    /// <summary>
    /// Fordert den Clip eines Platzes an: aus dem Zwischenspeicher sofort, sonst im Hintergrund. Kommt eine neuere
    /// Anforderung für denselben Platz, wird die ältere nicht mehr angewandt.
    /// </summary>
    /// <param name="runtime">Laufzeit des Körpers.</param>
    /// <param name="slotIndex">Platz.</param>
    /// <param name="slot">Der Platz (Datei, Länge, Tempo, Einstellungen).</param>
    /// <param name="filePath">Aufgelöster Pfad der Datei.</param>
    /// <param name="sampleRate">Abtastrate der Engine.</param>
    /// <param name="tempo">Tempo des Spielplatzes.</param>
    /// <param name="semitones">Transposition.</param>
    public void Request(PlaygroundBodyRuntime runtime, int slotIndex, PlaygroundSlotDefinition slot, string filePath, double sampleRate, double tempo, int semitones)
    {
        double lengthBeats = slot.LengthBeats;
        double offset = slot.StartOffsetBeats;
        double sourceTempo = slot.SourceTempoBeatsPerMinute;
        AudioStretchMode mode = slot.StretchMode;
        float gain = (float)Math.Pow(10.0, Math.Clamp(slot.GainDecibels, -24.0, 12.0) / 20.0);
        bool isMuted = slot.IsMuted;
        string key = string.Create(CultureInfo.InvariantCulture, $"{filePath}|{sampleRate:0}|{tempo:0.00}|{sourceTempo:0.00}|{lengthBeats:0}|{offset:0.000}|{semitones}|{mode}");
        lock (_lock)
        {
            _wanted[(runtime, slotIndex)] = key;
            if (_rendered.TryGetValue(key, out (float[] Left, float[] Right) cached))
            {
                touch(key);
                runtime.SetAudioClip(slotIndex, new PlaygroundAudioClip(cached.Left, cached.Right, lengthBeats, gain, isMuted));
                return;
            }

            _tail = _tail.ContinueWith(_ => render(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        void render()
        {
            lock (_lock)
            {
                // Inzwischen überholt (anderes Tempo, andere Einstellung): nichts rechnen.
                if (!_wanted.TryGetValue((runtime, slotIndex), out string? wanted) || wanted != key)
                {
                    return;
                }
            }

            (float[] Left, float[] Right) channels;
            lock (_lock)
            {
                _rendered.TryGetValue(key, out channels);
            }

            if (channels.Left is null)
            {
                try
                {
                    AudioSource source = AudioSourceCache.Shared.Load(filePath);
                    PlaygroundAudioClip fresh = PlaygroundAudioClip.Render(source, sampleRate, sourceTempo, tempo, lengthBeats, offset, semitones, mode, gain, isMuted);
                    channels = (fresh.Left, fresh.Right);
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    _reportError(filePath);
                    return;
                }

                lock (_lock)
                {
                    store(key, channels);
                }
            }

            lock (_lock)
            {
                if (_wanted.TryGetValue((runtime, slotIndex), out string? stillWanted) && stillWanted == key)
                {
                    runtime.SetAudioClip(slotIndex, new PlaygroundAudioClip(channels.Left, channels.Right, lengthBeats, gain, isMuted));
                }
            }
        }
    }

    /// <summary>Gibt den Clip eines Platzes in der Engine frei (leerer oder nicht laufender Platz).</summary>
    public void Release(PlaygroundBodyRuntime runtime, int slotIndex)
    {
        lock (_lock)
        {
            _wanted.Remove((runtime, slotIndex));
        }

        runtime.SetAudioClip(slotIndex, null);
    }

    /// <summary>Vergisst alle Anforderungen einer Laufzeit (Körper entfernt oder neu erzeugt).</summary>
    public void Forget(PlaygroundBodyRuntime runtime)
    {
        lock (_lock)
        {
            foreach ((PlaygroundBodyRuntime Runtime, int SlotIndex) entry in _wanted.Keys.Where(entry => ReferenceEquals(entry.Runtime, runtime)).ToList())
            {
                _wanted.Remove(entry);
            }
        }
    }

    // Unter der Sperre: Fassung merken, älteste verwerfen, solange die Obergrenze überschritten ist.
    private void store(string key, (float[] Left, float[] Right) channels)
    {
        if (_rendered.ContainsKey(key))
        {
            return;
        }

        _rendered[key] = channels;
        _usage.AddFirst(key);
        _cachedBytes += (long)channels.Left.Length * sizeof(float) * 2;
        while (_cachedBytes > MaximumCachedBytes && _usage.Last is { } oldest && !ReferenceEquals(oldest.Value, key))
        {
            if (_rendered.Remove(oldest.Value, out (float[] Left, float[] Right) dropped))
            {
                _cachedBytes -= (long)dropped.Left.Length * sizeof(float) * 2;
            }

            _usage.RemoveLast();
        }
    }

    // Unter der Sperre: zuletzt benutzt nach vorn.
    private void touch(string key)
    {
        LinkedListNode<string>? node = _usage.Find(key);
        if (node is not null)
        {
            _usage.Remove(node);
            _usage.AddFirst(node);
        }
    }
}
