using AF.Mixer.ViewModels.Services;
using static AF.Mixer.Audio.Mac.CoreMidi;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// MIDI-Ausgang über Core MIDI für Rückmeldungen an Controller (Motorfader, Leuchttasten, Display). Fehler beim Senden
/// (Gerät abgezogen) bleiben ohne Folgen.
/// </summary>
public sealed unsafe class MidiOutputService : IMidiOutputService
{
    private const int MaximumPacketBytes = 32_000;

    private readonly Lock _gate = new();
    private uint _port;
    private uint _destination;

    /// <inheritdoc />
    public IReadOnlyList<string> DeviceNames => [.. Destinations().Select(destination => destination.Name)];

    /// <inheritdoc />
    public string OpenDeviceName { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool Open(string deviceName)
    {
        Close();
        uint destination = string.IsNullOrEmpty(deviceName) ? 0 : Destinations().FirstOrDefault(candidate => candidate.Name == deviceName).Endpoint;
        if (destination == 0)
        {
            return false;
        }

        nint portName = CoreFoundation.NewString("AF.MIXER Out");
        uint port = 0;
        int status = MIDIOutputPortCreate(Client, portName, &port);
        CoreFoundation.Release(portName);
        if (status != 0)
        {
            return false;
        }

        lock (_gate)
        {
            _port = port;
            _destination = destination;
            OpenDeviceName = deviceName;
        }

        return true;
    }

    /// <inheritdoc />
    public void Close()
    {
        lock (_gate)
        {
            if (_port != 0)
            {
                _ = MIDIPortDispose(_port);
            }

            _port = 0;
            _destination = 0;
            OpenDeviceName = string.Empty;
        }
    }

    /// <inheritdoc />
    public void SendShortMessage(int status, int data1, int data2)
    {
        ReadOnlySpan<byte> message = [(byte)status, (byte)(data1 & 0x7F), (byte)(data2 & 0x7F)];
        send((status & 0xF0) is 0xC0 or 0xD0 ? message[..2] : message);
    }

    /// <inheritdoc />
    public void SendSystemExclusive(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        for (int start = 0; start < message.Length; start += MaximumPacketBytes)
        {
            send(message.AsSpan(start, Math.Min(MaximumPacketBytes, message.Length - start)));
        }
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private void send(ReadOnlySpan<byte> message)
    {
        int length = message.Length + HeaderByteCount;
        Span<byte> packets = length <= 512 ? stackalloc byte[512] : new byte[length];
        WritePacket(message, packets);
        lock (_gate)
        {
            if (_port != 0)
            {
                fixed (byte* content = packets)
                {
                    _ = MIDISend(_port, _destination, content);
                }
            }
        }
    }
}
