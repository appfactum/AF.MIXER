using AF.Mixer.Dsp;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Midi;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Midi;

/// <summary>Wohin die Ereignisse einer Spur gehen.</summary>
/// <param name="PortName">Name des MIDI-Ausgangs.</param>
/// <param name="Channel">Kanal 0 … 15.</param>
public readonly record struct MidiOutputRoute(string PortName, int Channel);

/// <summary>
/// Bringt die Noten der Spuren zum richtigen Zeitpunkt auf die MIDI-Ausgänge: ein eigener Thread liest die
/// Warteschlangen der Spuren. Kann die Schnittstelle selbst zeitgenau senden (Windows MIDI Services), gehen die Nachrichten
/// mit Zeitstempel sofort hinaus, sonst wartet der Thread bis zum Zeitpunkt.
/// </summary>
public sealed class MidiOutputPump : IDisposable
{
    private const int IdleMilliseconds = 250;
    private const double SpinMilliseconds = 1.2;

    private readonly IMidiOutputService _output;
    private readonly AutoResetEvent _wake = new(false);
    private readonly PriorityQueue<(MidiOutputRoute Route, MidiOutputItem Item), (long Due, long Order)> _waiting = new();
    private readonly Lock _startLock = new();
    private (MidiOutputRoute Route, MidiOutputFeed Feed)[] _feeds = [];
    private Thread? _thread;
    private volatile bool _isStopping;
    private long _order;

    /// <summary>Erzeugt den Sender; der Thread startet mit dem ersten Ausgang.</summary>
    public MidiOutputPump(IMidiOutputService output) => _output = output;

    /// <summary>Legt eine Warteschlange an, die dieser Sender bedient.</summary>
    public MidiOutputFeed CreateFeed() => new(_wake);

    /// <summary>Ersetzt alle Verbindungen (UI-Thread). Auf weggefallenen Ausgängen enden die Töne.</summary>
    public void SetFeeds(IReadOnlyList<(MidiOutputRoute Route, MidiOutputFeed Feed)> feeds)
    {
        ArgumentNullException.ThrowIfNull(feeds);
        (MidiOutputRoute Route, MidiOutputFeed Feed)[] previous = _feeds;
        Volatile.Write(ref _feeds, [.. feeds]);
        foreach (MidiOutputRoute gone in previous.Select(entry => entry.Route).Distinct().Where(route => !feeds.Any(entry => entry.Route == route)))
        {
            SendNow(gone, new MidiOutputItem(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f), null, 0));
        }

        if (feeds.Count == 0)
        {
            return;
        }

        lock (_startLock)
        {
            if (_thread is null && !_isStopping)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "MIDI-Ausgang", Priority = ThreadPriority.AboveNormal };
                _thread.Start();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SetFeeds([]);
        _isStopping = true;
        _wake.Set();
        _thread?.Join(1_000);
        _wake.Dispose();
    }

    private void Run()
    {
        while (!_isStopping)
        {
            foreach ((MidiOutputRoute route, MidiOutputFeed feed) in Volatile.Read(ref _feeds))
            {
                while (feed.TryRead(out MidiOutputItem item))
                {
                    if (_output.SchedulesMessages)
                    {
                        SendNow(route, item);
                    }
                    else
                    {
                        _waiting.Enqueue((route, item), (item.DueTimestamp, _order++));
                    }
                }
            }

            if (!_waiting.TryPeek(out (MidiOutputRoute Route, MidiOutputItem Item) next, out _))
            {
                _wake.WaitOne(IdleMilliseconds);
                continue;
            }

            double remaining = (next.Item.DueTimestamp - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency;
            if (remaining > SpinMilliseconds)
            {
                _wake.WaitOne(Math.Max(1, (int)(remaining - 1.0)));
                continue;
            }

            while (Stopwatch.GetTimestamp() < next.Item.DueTimestamp)
            {
                Thread.SpinWait(20);
            }

            _waiting.Dequeue();
            SendNow(next.Route, next.Item);
        }
    }

    private void SendNow(MidiOutputRoute route, in MidiOutputItem item)
    {
        if (item.SystemExclusive is { } message)
        {
            _output.SendSystemExclusiveTo(route.PortName, message, item.DueTimestamp);
            return;
        }

        Span<UniversalMidiPacket> packets = stackalloc UniversalMidiPacket[MidiEventEncoder.MaximumPackets];
        Span<uint> words = stackalloc uint[MidiEventEncoder.MaximumPackets * UniversalMidiPacket.MaximumWords];
        int packetCount = MidiEventEncoder.Encode(item.Event, route.Channel, 0, packets);
        int wordCount = 0;
        for (int packetIndex = 0; packetIndex < packetCount; packetIndex++)
        {
            wordCount += packets[packetIndex].CopyTo(words[wordCount..]);
        }

        if (wordCount > 0)
        {
            _output.SendPackets(route.PortName, words[..wordCount], item.DueTimestamp);
        }
    }
}
