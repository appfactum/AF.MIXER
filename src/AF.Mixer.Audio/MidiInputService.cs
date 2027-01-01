using AF.Mixer.ViewModels.Services;
using NAudio;
using NAudio.Midi;

namespace AF.Mixer.Audio;

/// <summary>
/// Öffnet alle MIDI-Eingänge über NAudio (Windows-Multimedia-MIDI) und meldet Noten.
/// Ausgewertet wird die rohe MIDI-Nachricht – unabhängig vom Kanal, damit jedes Keyboard sofort spielt; der Kanal
/// wird mitgeliefert, damit MPE-Controller jeder Note ihr eigenes Tonhöhenrad und ihren eigenen Druck geben können.
/// Ein Note-On mit Anschlagstärke 0 gilt nach MIDI-Standard als Loslassen.
/// </summary>
public sealed class MidiInputService : IMidiInputService
{
    private const int ChannelMask = 0x0F;
    private const int StatusTypeMask = 0xF0;
    private const int DataByteMask = 0x7F;

    private readonly List<MidiIn> _openInputs = [];
    private readonly List<string> _openDeviceNames = [];

    /// <inheritdoc />
    public event EventHandler<MidiInputMessage>? MessageReceived;

    /// <inheritdoc />
    public IReadOnlyList<string> OpenDeviceNames => [.. _openDeviceNames];

    /// <inheritdoc />
    public IReadOnlyList<string> RefreshAndOpenAllDevices()
    {
        CloseAllInputs();
        for (int deviceIndex = 0; deviceIndex < MidiIn.NumberOfDevices; deviceIndex++)
        {
            try
            {
                string deviceName = MidiIn.DeviceInfo(deviceIndex).ProductName;
                MidiIn midiInput = new(deviceIndex);
                midiInput.MessageReceived += OnMidiMessageReceived;
                midiInput.Start();
                _openInputs.Add(midiInput);
                _openDeviceNames.Add(deviceName);
            }
            catch (MmException)
            {
                // Gerät ist von einer anderen Anwendung belegt – überspringen, die übrigen funktionieren weiter.
            }
        }

        return [.. _openDeviceNames];
    }

    /// <inheritdoc />
    public void Dispose() => CloseAllInputs();

    private void CloseAllInputs()
    {
        foreach (MidiIn midiInput in _openInputs)
        {
            midiInput.MessageReceived -= OnMidiMessageReceived;
            try
            {
                midiInput.Stop();
            }
            catch (MmException)
            {
                // Beim Schließen ignorieren: Das Gerät wurde eventuell schon abgezogen.
            }

            midiInput.Dispose();
        }

        _openInputs.Clear();
        _openDeviceNames.Clear();
    }

    private void OnMidiMessageReceived(object? sender, MidiInMessageEventArgs messageEventArguments)
    {
        string deviceName = sender is MidiIn midiInput && _openInputs.IndexOf(midiInput) is int inputIndex and >= 0 && inputIndex < _openDeviceNames.Count
            ? _openDeviceNames[inputIndex]
            : string.Empty;
        int rawMessage = messageEventArguments.RawMessage;
        int statusType = rawMessage & StatusTypeMask;
        int noteNumber = (rawMessage >> 8) & DataByteMask;
        int velocityValue = (rawMessage >> 16) & DataByteMask;
        int channel = rawMessage & ChannelMask;
        MidiInputMessage? message = MidiMessageParser.Parse(statusType, noteNumber, velocityValue, channel, deviceName);
        if (message is MidiInputMessage parsed)
        {
            MessageReceived?.Invoke(this, parsed);
        }
    }
}
