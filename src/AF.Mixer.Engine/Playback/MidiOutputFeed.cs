using AF.Mixer.Dsp;

namespace AF.Mixer.Engine.Playback;

/// <summary>Ein Ereignis für einen MIDI-Ausgang.</summary>
/// <param name="Event">Noten- oder Reglerereignis (ohne Bedeutung, wenn <paramref name="SystemExclusive"/> gesetzt ist).</param>
/// <param name="SystemExclusive">System-Exclusive-Nachricht mit Rahmen oder null.</param>
/// <param name="DueTimestamp">Zeitpunkt zum Senden (Zeitbasis von <see cref="Stopwatch.GetTimestamp"/>).</param>
public readonly record struct MidiOutputItem(MidiEvent Event, byte[]? SystemExclusive, long DueTimestamp);

/// <summary>
/// Warteschlange vom Audio-Thread einer Spur zum MIDI-Ausgang: ohne Sperren und ohne Speicheranforderung. Rechnet die
/// Stelle im Block in den Zeitpunkt um, zu dem der Ton hörbar wird, und glättet das Zittern der Audio-Aufrufe.
/// Genau ein schreibender (Audio) und ein lesender Thread.
/// </summary>
public sealed class MidiOutputFeed
{
    private const int Capacity = 4_096;
    private const double MaximumDriftSeconds = 0.05;
    private const double DriftCorrection = 0.02;

    private readonly MidiOutputItem[] _items = new MidiOutputItem[Capacity];
    private long _writeCount;
    private long _readCount;
    private double _blockTimestamp;
    private double _ticksPerSample;
    private double _latencySeconds;
    private double _nextBlockTicks;
    private readonly AutoResetEvent _itemsAvailable;

    /// <summary>Ausgabelatenz der Audiokarte in Sekunden: um so viel später erklingt auch das Gerät.</summary>
    public double LatencySeconds
    {
        get => Volatile.Read(ref _latencySeconds);
        set => Volatile.Write(ref _latencySeconds, double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0);
    }

    /// <summary>Erzeugt eine Warteschlange.</summary>
    /// <param name="itemsAvailable">Wird nach jedem Block mit Ereignissen gesetzt; mehrere Warteschlangen dürfen es teilen.</param>
    public MidiOutputFeed(AutoResetEvent itemsAvailable) => _itemsAvailable = itemsAvailable;

    /// <summary>Beginnt einen Block (Audio-Thread; für jeden Block aufrufen).</summary>
    public void BeginBlock(int frameCount, double sampleRate) => BeginBlock(frameCount, sampleRate, Stopwatch.GetTimestamp());

    /// <summary>Reiht ein Ereignis ein (Audio-Thread); false, wenn die Warteschlange voll ist.</summary>
    public bool TryWrite(in MidiEvent midiEvent, byte[]? systemExclusive = null)
    {
        long writeCount = _writeCount;
        if (writeCount - Volatile.Read(ref _readCount) >= Capacity)
        {
            return false;
        }

        long due = (long)(_blockTimestamp + (midiEvent.SampleOffset * _ticksPerSample) + (LatencySeconds * Stopwatch.Frequency));
        _items[writeCount & (Capacity - 1)] = new MidiOutputItem(midiEvent, systemExclusive, due);
        Volatile.Write(ref _writeCount, writeCount + 1);
        return true;
    }

    /// <summary>Beendet einen Block: weckt den lesenden Thread, wenn es etwas zu senden gibt (Audio-Thread).</summary>
    public void EndBlock()
    {
        if (_writeCount != Volatile.Read(ref _readCount))
        {
            _itemsAvailable.Set();
        }
    }

    /// <summary>Holt das nächste Ereignis (Sende-Thread).</summary>
    public bool TryRead(out MidiOutputItem item)
    {
        long readCount = _readCount;
        if (readCount >= Volatile.Read(ref _writeCount))
        {
            item = default;
            return false;
        }

        ref MidiOutputItem slot = ref _items[readCount & (Capacity - 1)];
        item = slot;
        slot = default;
        Volatile.Write(ref _readCount, readCount + 1);
        return true;
    }

    /// <summary>Wie oben mit vorgegebener Uhrzeit (Tests).</summary>
    internal void BeginBlock(int frameCount, double sampleRate, long now)
    {
        // Mehrere Blöcke eines Audio-Aufrufs werden in einem Rutsch gerechnet: fortlaufend weiterzählen und der echten Uhr
        // nur langsam folgen; bei großer Abweichung (Aussetzer, Neustart) neu beginnen.
        double expected = _blockTimestamp + _nextBlockTicks;
        double drift = now - expected;
        _blockTimestamp = Math.Abs(drift) > MaximumDriftSeconds * Stopwatch.Frequency ? now : expected + (drift * DriftCorrection);
        _ticksPerSample = Stopwatch.Frequency / sampleRate;
        _nextBlockTicks = frameCount * _ticksPerSample;
    }

}
