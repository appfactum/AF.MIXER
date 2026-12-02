using AF.Mixer.ViewModels.Services;
using NAudio;
using NAudio.Midi;

namespace AF.Mixer.Audio;

/// <summary>
/// MIDI-Ausgang über NAudio (Windows-Multimedia-MIDI) für Rückmeldungen an Controller: Motorfader, Leuchttasten und
/// Display einer Mackie Control. Fehler beim Senden (Gerät abgezogen) werden geschluckt – die Bedienung geht weiter.
/// </summary>
public sealed class MidiOutputService : IMidiOutputService
{
    private readonly Lock _gate = new();
    private MidiOut? _output;
    private string _openDeviceName = string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<string> DeviceNames
    {
        get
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

        for (int deviceIndex = 0; deviceIndex < MidiOut.NumberOfDevices; deviceIndex++)
        {
            try
            {
                if (MidiOut.DeviceInfo(deviceIndex).ProductName != deviceName)
                {
                    continue;
                }

                MidiOut output = new(deviceIndex);
                lock (_gate)
                {
                    _output = output;
                    _openDeviceName = deviceName;
                }

                return true;
            }
            catch (MmException)
            {
                return false;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public void Close()
    {
        MidiOut? output;
        lock (_gate)
        {
            output = _output;
            _output = null;
            _openDeviceName = string.Empty;
        }

        output?.Dispose();
    }

    /// <inheritdoc />
    public void SendShortMessage(int status, int data1, int data2)
    {
        lock (_gate)
        {
            try
            {
                _output?.Send((status & 0xFF) | ((data1 & 0x7F) << 8) | ((data2 & 0x7F) << 16));
            }
            catch (MmException)
            {
                // Gerät abgezogen.
            }
        }
    }

    /// <inheritdoc />
    public void SendSystemExclusive(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_gate)
        {
            try
            {
                _output?.SendBuffer(message);
            }
            catch (MmException)
            {
                // Gerät abgezogen.
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => Close();
}
