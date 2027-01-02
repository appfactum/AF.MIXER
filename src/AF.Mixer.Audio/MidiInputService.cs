using AF.Mixer.Audio.Midi;
using AF.Mixer.Midi;
using AF.Mixer.ViewModels.Midi;
using AF.Mixer.ViewModels.Services;
using NAudio;
using NAudio.Midi;

namespace AF.Mixer.Audio;

/// <summary>
/// Öffnet alle MIDI-Eingänge und meldet Noten, Regler und System Exclusive. Ab Windows 11 25H2 über die Windows MIDI
/// Services (MIDI 1.0 und 2.0), sonst über die Windows-Multimedia-Schnittstelle (MIDI 1.0). Beide Wege laufen durch
/// denselben Decoder, damit jedes Keyboard sofort und mit voller Auflösung spielt.
/// </summary>
public sealed class MidiInputService : IMidiInputService
{
    private const int ChangeSettleMilliseconds = 700;

    private readonly Lock _gate = new();
    private readonly List<LegacyInput> _legacyInputs = [];
    private readonly Timer _settleTimer;
    private IReadOnlyList<WindowsMidiPort> _servicePorts = [];
    private IReadOnlyList<MidiPortInformation> _ports = [];
    private bool _isWatching;

    /// <summary>Erzeugt den Dienst; Geräte öffnet erst <see cref="RefreshAndOpenAllDevices"/>.</summary>
    public MidiInputService() => _settleTimer = new Timer(_ => OnEndpointsSettled());

    /// <inheritdoc />
    public event EventHandler<MidiInputMessage>? MessageReceived;

    /// <inheritdoc />
    public event EventHandler<MidiSystemExclusiveInput>? SystemExclusiveReceived;

    /// <inheritdoc />
    public event EventHandler? DevicesChanged;

    /// <inheritdoc />
    public IReadOnlyList<MidiPortInformation> Ports => Volatile.Read(ref _ports);

    /// <inheritdoc />
    public IReadOnlyList<string> OpenDeviceNames => [.. Ports.Select(port => port.Name)];

    /// <inheritdoc />
    public bool UsesMidi2Services => WindowsMidiServices.Shared is not null;

    /// <inheritdoc />
    public bool SetVirtualPort(bool isOpen, string softwareVersion) => WindowsMidiServices.Shared is { } services
        ? services.SetVirtualPort(isOpen, softwareVersion)
        : !isOpen;

    /// <inheritdoc />
    public IReadOnlyList<string> RefreshAndOpenAllDevices()
    {
        lock (_gate)
        {
            CloseLegacyInputs();
            List<MidiPortInformation> ports = [];
            WindowsMidiServices? services = WindowsMidiServices.Shared;
            if (services is not null)
            {
                if (!_isWatching)
                {
                    _isWatching = true;
                    services.EndpointsChanged += (_, _) => _settleTimer.Change(ChangeSettleMilliseconds, Timeout.Infinite);
                }

                OpenServiceInputs(services, ports);
            }

            if (services is null || services.IsHybrid)
            {
                OpenLegacyInputs(ports);
            }

            Volatile.Write(ref _ports, ports);
            return [.. ports.Select(port => port.Name)];
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _settleTimer.Dispose();
        lock (_gate)
        {
            CloseLegacyInputs();
            if (_isWatching)
            {
                WindowsMidiServices.Shared?.StopListening();
            }
        }
    }

    private void OpenServiceInputs(WindowsMidiServices services, List<MidiPortInformation> ports)
    {
        services.StopListening();
        _servicePorts = services.FindPorts();
        services.Forget(_servicePorts.Select(port => port.EndpointIdentifier).ToHashSet(StringComparer.Ordinal));
        foreach (IGrouping<string, WindowsMidiPort> endpoint in _servicePorts.Where(port => port.IsInput).GroupBy(port => port.EndpointIdentifier))
        {
            // Je Gruppe ein Decoder; Gruppen ohne eigenen Anschluss gehören zum ersten.
            UmpInputDecoder[] decoders = new UmpInputDecoder[16];
            foreach (WindowsMidiPort port in endpoint)
            {
                for (int group = port.FirstGroup; group < Math.Min(16, port.FirstGroup + port.GroupCount); group++)
                {
                    decoders[group] ??= CreateDecoder(port.Name);
                }
            }

            string firstName = endpoint.First().Name;
            for (int group = 0; group < decoders.Length; group++)
            {
                decoders[group] ??= CreateDecoder(firstName);
            }

            bool isOpen = services.Listen(endpoint.Key, words =>
            {
                while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
                {
                    decoders[packet.Group].Process(packet);
                }
            });
            if (isOpen)
            {
                ports.AddRange(endpoint.Select(port => new MidiPortInformation(port.Name, port.IsMidi2)));
            }
        }
    }

    private void OpenLegacyInputs(List<MidiPortInformation> ports)
    {
        for (int deviceIndex = 0; deviceIndex < MidiIn.NumberOfDevices; deviceIndex++)
        {
            try
            {
                string deviceName = MidiIn.DeviceInfo(deviceIndex).ProductName;
                _legacyInputs.Add(new LegacyInput(new MidiIn(deviceIndex), CreateDecoder(deviceName)));
                ports.Add(new MidiPortInformation(deviceName, IsMidi2: false));
            }
            catch (MmException)
            {
                // Gerät ist von einer anderen Anwendung belegt – überspringen, die übrigen funktionieren weiter.
            }
        }
    }

    private UmpInputDecoder CreateDecoder(string deviceName)
    {
        UmpInputDecoder? decoder = null;
        decoder = new UmpInputDecoder(
            deviceName,
            message => MessageReceived?.Invoke(this, message),
            message => SystemExclusiveReceived?.Invoke(this, new MidiSystemExclusiveInput(deviceName, message) { InquiryHost = decoder }));
        return decoder;
    }

    private void CloseLegacyInputs()
    {
        foreach (LegacyInput input in _legacyInputs)
        {
            input.Dispose();
        }

        _legacyInputs.Clear();
    }

    // Windows meldet beim Anstecken mehrere Änderungen kurz nacheinander: erst danach vergleichen, und nur bei echten
    // Unterschieden neu öffnen lassen.
    private void OnEndpointsSettled()
    {
        if (WindowsMidiServices.Shared is { } services && !services.FindPorts().SequenceEqual(_servicePorts))
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Ein Eingang der Windows-Multimedia-Schnittstelle.</summary>
    private sealed class LegacyInput : IDisposable
    {
        private readonly MidiIn _input;
        private readonly UmpInputDecoder _decoder;
        private readonly List<byte> _openMessage = [];

        public LegacyInput(MidiIn input, UmpInputDecoder decoder)
        {
            _input = input;
            _decoder = decoder;
            input.MessageReceived += OnMessageReceived;
            input.SysexMessageReceived += OnSystemExclusiveReceived;
            input.Start();
        }

        public void Dispose()
        {
            _input.MessageReceived -= OnMessageReceived;
            _input.SysexMessageReceived -= OnSystemExclusiveReceived;
            try
            {
                _input.Stop();
            }
            catch (MmException)
            {
                // Beim Schließen ignorieren: Das Gerät wurde eventuell schon abgezogen.
            }

            _input.Dispose();
        }

        private void OnMessageReceived(object? sender, MidiInMessageEventArgs messageEventArguments)
        {
            int rawMessage = messageEventArguments.RawMessage;
            _decoder.Process(UniversalMidiPacket.FromMidi1(rawMessage & 0xFF, (rawMessage >> 8) & 0x7F, (rawMessage >> 16) & 0x7F));
        }

        // Lange Nachrichten kommen in Stücken von Puffergröße an.
        private void OnSystemExclusiveReceived(object? sender, MidiInSysexMessageEventArgs messageEventArguments)
        {
            byte[] bytes = messageEventArguments.SysexBytes;
            if (bytes.Length == 0)
            {
                return;
            }

            if (bytes[0] == 0xF0)
            {
                _openMessage.Clear();
            }

            _openMessage.AddRange(bytes);
            if (_openMessage[0] != 0xF0 || _openMessage.Count > SystemExclusiveAssembler.MaximumBytes)
            {
                _openMessage.Clear();
                return;
            }

            if (_openMessage[^1] != 0xF7)
            {
                return;
            }

            ReadOnlySpan<uint> words = SystemExclusivePackets.FromSevenBit(CollectionsMarshal.AsSpan(_openMessage));
            _openMessage.Clear();
            while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
            {
                _decoder.Process(packet);
            }
        }
    }
}
