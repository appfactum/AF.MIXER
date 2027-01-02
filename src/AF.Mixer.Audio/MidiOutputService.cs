using AF.Mixer.Audio.Midi;
using AF.Mixer.Midi;
using AF.Mixer.ViewModels.Midi;
using AF.Mixer.ViewModels.Services;
using NAudio;
using NAudio.Midi;

namespace AF.Mixer.Audio;

/// <summary>
/// MIDI-Ausgänge: Rückmeldungen an Controller (Mackie Control), Noten von Spuren und System Exclusive. Ab Windows 11 25H2
/// über die Windows MIDI Services (MIDI 1.0 und 2.0), sonst über die Windows-Multimedia-Schnittstelle; Geräte mit
/// MIDI 1.0 bekommen übersetzte Nachrichten. Fehler beim Senden (Gerät abgezogen) werden geschluckt – die Bedienung geht
/// weiter.
/// </summary>
public sealed partial class MidiOutputService : IMidiOutputService
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, MidiOut> _legacyOutputs = new(StringComparer.Ordinal);
    private IReadOnlyList<WindowsMidiPort>? _servicePorts;
    private string _openDeviceName = string.Empty;
    private string _openPortName = string.Empty;
    private bool _hasPreciseTimer;

    /// <inheritdoc />
    public IReadOnlyList<string> DeviceNames => [.. Ports.Select(port => port.Name)];

    /// <inheritdoc />
    public IReadOnlyList<MidiPortInformation> Ports
    {
        get
        {
            List<MidiPortInformation> ports = [];
            WindowsMidiServices? services = WindowsMidiServices.Shared;
            if (services is not null)
            {
                IReadOnlyList<WindowsMidiPort> found = services.FindPorts();
                lock (_gate)
                {
                    _servicePorts = found;
                }

                ports.AddRange(found.Where(port => port.IsOutput).Select(port => new MidiPortInformation(port.Name, port.IsMidi2)));
            }

            if (services is null || services.IsHybrid)
            {
                ports.AddRange(LegacyDeviceNames().Select(name => new MidiPortInformation(name, IsMidi2: false)));
            }

            return ports;
        }
    }

    /// <inheritdoc />
    public string OpenDeviceName
    {
        get
        {
            lock (_gate)
            {
                return _openDeviceName;
            }
        }
    }

    /// <inheritdoc />
    public bool Open(string deviceName)
    {
        Close();
        if (string.IsNullOrEmpty(deviceName))
        {
            return false;
        }

        string portName = MidiDeviceNames.Resolve(deviceName, DeviceNames);
        lock (_gate)
        {
            if (FindServicePort(portName) is null && FindLegacyOutput(portName) is null)
            {
                return false;
            }

            _openDeviceName = deviceName;
            _openPortName = portName;
            return true;
        }
    }

    /// <inheritdoc />
    public void Close()
    {
        MidiOut? output;
        lock (_gate)
        {
            _legacyOutputs.Remove(_openPortName, out output);
            _openDeviceName = string.Empty;
            _openPortName = string.Empty;
        }

        output?.Dispose();
    }

    /// <inheritdoc />
    public void SendShortMessage(int status, int data1, int data2)
    {
        string portName = Volatile.Read(ref _openPortName);
        if (portName.Length > 0)
        {
            _ = SendPackets(portName, [UniversalMidiPacket.FromMidi1(status, data1, data2).Word0]);
        }
    }

    /// <inheritdoc />
    public void SendSystemExclusive(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        string portName = Volatile.Read(ref _openPortName);
        if (portName.Length > 0)
        {
            _ = SendSystemExclusiveTo(portName, message);
        }
    }

    /// <inheritdoc />
    public bool SchedulesMessages => WindowsMidiServices.Shared is { IsHybrid: false };

    /// <inheritdoc />
    public bool SendPackets(string portName, ReadOnlySpan<uint> words, long dueTimestamp = 0)
    {
        lock (_gate)
        {
            if (FindServicePort(portName) is { } port)
            {
                return SendToService(port, words, dueTimestamp);
            }

            return FindLegacyOutput(portName) is { } output && SendToLegacy(portName, output, words);
        }
    }

    /// <inheritdoc />
    public bool SendSystemExclusiveTo(string portName, byte[] message, long dueTimestamp = 0)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_gate)
        {
            if (FindServicePort(portName) is { } port)
            {
                return WindowsMidiServices.Shared!.Send(port.EndpointIdentifier, SystemExclusivePackets.FromSevenBit(message, port.FirstGroup), dueTimestamp);
            }

            if (FindLegacyOutput(portName) is not { } output)
            {
                return false;
            }

            try
            {
                output.SendBuffer(message);
                return true;
            }
            catch (MmException)
            {
                ForgetLegacyOutput(portName);
                return false;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            foreach (MidiOut output in _legacyOutputs.Values)
            {
                output.Dispose();
            }

            _legacyOutputs.Clear();
            _openDeviceName = string.Empty;
            _openPortName = string.Empty;
        }
    }

    // Pakete für die Gruppe des Anschlusses; Geräte mit MIDI 1.0 bekommen MIDI-1.0-Nachrichten.
    private static bool SendToService(WindowsMidiPort port, ReadOnlySpan<uint> words, long dueTimestamp)
    {
        Span<uint> buffer = stackalloc uint[64];
        Span<int> messages = stackalloc int[MidiTranslator.MaximumMidi1Messages];
        int count = 0;
        bool isSent = true;
        while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
        {
            if (count > buffer.Length - 8)
            {
                isSent &= WindowsMidiServices.Shared!.Send(port.EndpointIdentifier, buffer[..count], dueTimestamp);
                count = 0;
            }

            if (port.IsMidi2 || packet.MessageType != UmpMessageType.Midi2ChannelVoice)
            {
                count += packet.WithGroup(port.FirstGroup).CopyTo(buffer[count..]);
                continue;
            }

            int messageCount = MidiTranslator.ToMidi1(packet, messages);
            for (int messageIndex = 0; messageIndex < messageCount; messageIndex++)
            {
                int message = messages[messageIndex];
                buffer[count++] = UniversalMidiPacket.FromMidi1(message & 0xFF, (message >> 8) & 0x7F, (message >> 16) & 0x7F, port.FirstGroup).Word0;
            }
        }

        return isSent && (count == 0 || WindowsMidiServices.Shared!.Send(port.EndpointIdentifier, buffer[..count], dueTimestamp));
    }

    private bool SendToLegacy(string portName, MidiOut output, ReadOnlySpan<uint> words)
    {
        Span<int> messages = stackalloc int[MidiTranslator.MaximumMidi1Messages];
        try
        {
            while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
            {
                int messageCount = MidiTranslator.ToMidi1(packet, messages);
                for (int messageIndex = 0; messageIndex < messageCount; messageIndex++)
                {
                    output.Send(messages[messageIndex]);
                }
            }

            return true;
        }
        catch (MmException)
        {
            // Gerät abgezogen.
            ForgetLegacyOutput(portName);
            return false;
        }
    }

    // Nur mit gehaltener Sperre aufrufen.
    private WindowsMidiPort? FindServicePort(string portName)
    {
        if (WindowsMidiServices.Shared is not { } services)
        {
            return null;
        }

        _servicePorts ??= services.FindPorts();
        foreach (WindowsMidiPort port in _servicePorts)
        {
            if (port.IsOutput && string.Equals(port.Name, portName, StringComparison.Ordinal))
            {
                return port;
            }
        }

        return null;
    }

    // Nur mit gehaltener Sperre aufrufen.
    private MidiOut? FindLegacyOutput(string portName)
    {
        if (_legacyOutputs.TryGetValue(portName, out MidiOut? open))
        {
            return open;
        }

        if (WindowsMidiServices.Shared is { IsHybrid: false })
        {
            return null;
        }

        for (int deviceIndex = 0; deviceIndex < MidiOut.NumberOfDevices; deviceIndex++)
        {
            try
            {
                if (MidiOut.DeviceInfo(deviceIndex).ProductName == portName)
                {
                    MidiOut output = new(deviceIndex);
                    RequestPreciseTimer();
                    _legacyOutputs[portName] = output;
                    return output;
                }
            }
            catch (MmException)
            {
                // Gerät verschwunden oder von einem anderen Programm belegt.
                return null;
            }
        }

        return null;
    }

    // Ohne feinere Uhr wartet Windows in Schritten von rund 15 ms – zu grob für Noten.
    private void RequestPreciseTimer()
    {
        if (!_hasPreciseTimer)
        {
            _hasPreciseTimer = true;
            _ = BeginTimerPeriod(1);
        }
    }

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint BeginTimerPeriod(uint milliseconds);

    private void ForgetLegacyOutput(string portName)
    {
        if (_legacyOutputs.Remove(portName, out MidiOut? output))
        {
            output.Dispose();
        }
    }

    private static List<string> LegacyDeviceNames()
    {
        List<string> names = [];
        for (int deviceIndex = 0; deviceIndex < MidiOut.NumberOfDevices; deviceIndex++)
        {
            try
            {
                names.Add(MidiOut.DeviceInfo(deviceIndex).ProductName);
            }
            catch (MmException)
            {
                // Gerät verschwunden – auslassen.
            }
        }

        return names;
    }
}
