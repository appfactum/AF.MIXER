using static AF.Mixer.Audio.Linux.AlsaInterop;

namespace AF.Mixer.Audio.Linux;

/// <summary>Anschluss eines MIDI-Geräts oder Programms.</summary>
/// <param name="Client">Nummer des Geräts.</param>
/// <param name="Port">Nummer des Anschlusses.</param>
/// <param name="Name">Anzeigename.</param>
internal sealed record SequencerPort(int Client, int Port, string Name);

/// <summary>Verbindung zum MIDI-Sequencer von ALSA mit einem eigenen Anschluss.</summary>
internal sealed class AlsaSequencer : IDisposable
{
    private const int SystemClient = 0;
    private const string LoopThroughName = "Midi Through";
    private const string PipeWirePrefix = "PipeWire";

    private AlsaSequencer(IntPtr handle, int ownPort)
    {
        Handle = handle;
        OwnPort = ownPort;
    }

    /// <summary>Verbindung der Bibliothek.</summary>
    public IntPtr Handle { get; }

    /// <summary>Eigener Anschluss.</summary>
    public int OwnPort { get; }

    /// <summary>Öffnet den Sequencer; null, wenn das System kein MIDI hat.</summary>
    /// <param name="isInput">True: Der Anschluss empfängt; false: er sendet.</param>
    public static AlsaSequencer? TryOpen(bool isInput)
    {
        try
        {
            if (snd_seq_open(out IntPtr handle, "default", SequencerDuplex, NonBlocking) < 0)
            {
                return null;
            }

            _ = snd_seq_set_client_name(handle, "AF.MIXER");

            // Sichtbar für andere Programme, damit sich auch virtuelle Keyboards direkt verbinden lassen.
            int ownPort = snd_seq_create_simple_port(handle, isInput ? "In" : "Out",
                isInput ? PortWrite | PortWriteSubscription : PortRead | PortReadSubscription, PortTypeApplication);
            if (ownPort >= 0)
            {
                return new AlsaSequencer(handle, ownPort);
            }

            _ = snd_seq_close(handle);
            return null;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Anschlüsse, die senden (true) oder empfangen (false) – ohne das System selbst und ohne eigene.</summary>
    public IReadOnlyList<SequencerPort> Ports(bool isSending)
    {
        uint required = isSending ? PortRead | PortReadSubscription : PortWrite | PortWriteSubscription;
        List<SequencerPort> ports = [];
        _ = snd_seq_client_info_malloc(out IntPtr client);
        _ = snd_seq_port_info_malloc(out IntPtr port);
        snd_seq_client_info_set_client(client, -1);
        while (snd_seq_query_next_client(Handle, client) >= 0)
        {
            int clientNumber = snd_seq_client_info_get_client(client);
            string clientName = PulseConnection.Text(snd_seq_client_info_get_name(client));
            if (clientNumber == SystemClient || clientName is "AF.MIXER" or LoopThroughName || clientName.StartsWith(PipeWirePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            snd_seq_port_info_set_client(port, clientNumber);
            snd_seq_port_info_set_port(port, -1);
            while (snd_seq_query_next_port(Handle, port) >= 0)
            {
                uint capabilities = snd_seq_port_info_get_capability(port);
                if ((capabilities & required) == required && (capabilities & PortNoExport) == 0)
                {
                    string portName = PulseConnection.Text(snd_seq_port_info_get_name(port));
                    string name = portName.Contains(clientName, StringComparison.OrdinalIgnoreCase) ? portName : clientName + " " + portName;
                    ports.Add(new SequencerPort(clientNumber, snd_seq_port_info_get_port(port), name.Trim()));
                }
            }
        }

        snd_seq_port_info_free(port);
        snd_seq_client_info_free(client);
        return ports;
    }

    /// <inheritdoc />
    public void Dispose() => _ = snd_seq_close(Handle);
}
