using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Ein- und Ausgabe über JACK: geringste Latenz, Ein- und Ausgänge im selben Takt, frei verschaltbar mit anderen
/// Programmen. Auf heutigen Distributionen beantwortet PipeWire auch JACK (Paket „pipewire-jack“).
/// </summary>
internal sealed unsafe partial class JackOutput : IDisposable
{
    private const string Library = "libjack.so.0";
    private const string AudioPortType = "32 bit float mono audio";
    private const int NoStartServer = 1;
    private const uint IsInput = 0x1;
    private const uint IsOutput = 0x2;
    private const uint IsPhysical = 0x4;

    private static readonly IntPtr s_library = loadLibrary();

    private readonly IntPtr _client;
    private readonly GCHandle _self;
    private IntPtr[] _inputPorts = [];
    private IntPtr[] _outputPorts = [];
    private PlaybackEngine? _engine;
    private EngineRenderer? _renderer;
    private float[] _interleaved = [];
    private volatile bool _isRunning;

    static JackOutput() => NativeLibrary.SetDllImportResolver(typeof(JackOutput).Assembly,
        (name, _, _) => name == Library ? s_library : IntPtr.Zero);

    private JackOutput(IntPtr client)
    {
        _client = client;
        _self = GCHandle.Alloc(this);
        SampleRate = (int)jack_get_sample_rate(client);
        BufferFrames = (int)jack_get_buffer_size(client);
    }

    /// <summary>JACK wurde beendet oder hat uns getrennt; Thread des Pools.</summary>
    public event EventHandler? Failed;

    /// <summary>Abtastrate oder Puffergröße wurde außerhalb geändert; Thread des Pools.</summary>
    public event EventHandler? FormatChanged;

    /// <summary>Abtastrate des Servers in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Puffer des Servers in Samples.</summary>
    public int BufferFrames { get; private set; }

    /// <summary>Ausgänge des Interfaces.</summary>
    public int PhysicalOutputCount => devicePortNames(IsInput, ":playback_").Count;

    /// <summary>Eingänge des Interfaces.</summary>
    public IReadOnlyList<string> PhysicalInputNames => devicePortNames(IsOutput, ":capture_");

    /// <summary>Latenz der Ausgänge in Samples laut Server.</summary>
    public int OutputLatencyFrames => latency(_outputPorts, isPlayback: true);

    /// <summary>Latenz der Eingänge in Samples laut Server.</summary>
    public int InputLatencyFrames => latency(_inputPorts, isPlayback: false);

    /// <summary>Meldet sich bei einem laufenden JACK an; null, wenn keiner läuft.</summary>
    public static JackOutput? TryOpen()
    {
        if (s_library == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            // Ohne diese Rückrufe schreibt die Bibliothek jeden vergeblichen Versuch auf die Konsole.
            jack_set_error_function(&ignoreText);
            jack_set_info_function(&ignoreText);
            int status;
            IntPtr client = jack_client_open("AF.MIXER", NoStartServer, &status);
            return client == IntPtr.Zero ? null : new JackOutput(client);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Stellt die Puffergröße des Servers um (gilt für alle Programme an JACK).</summary>
    public void RequestBufferFrames(int frameCount)
    {
        if (frameCount > 0 && frameCount != BufferFrames && jack_set_buffer_size(_client, (uint)frameCount) == 0)
        {
            BufferFrames = (int)jack_get_buffer_size(_client);
        }
    }

    /// <summary>Beginnt zu spielen und verbindet sich mit den Anschlüssen des Interfaces.</summary>
    /// <param name="engine">Engine; ihr Eingangspuffer bekommt die Eingänge.</param>
    /// <param name="renderer">Liefert die Ausgänge.</param>
    /// <param name="inputChannelCount">Eingänge.</param>
    /// <exception cref="InvalidOperationException">JACK lehnt ab.</exception>
    public void Start(PlaybackEngine engine, EngineRenderer renderer, int inputChannelCount)
    {
        _engine = engine;
        _renderer = renderer;
        _interleaved = new float[Math.Max(8_192, BufferFrames) * renderer.ChannelCount];
        _outputPorts = registerPorts("out_", renderer.ChannelCount, IsOutput);
        _inputPorts = registerPorts("in_", inputChannelCount, IsInput);
        IntPtr userData = GCHandle.ToIntPtr(_self);
        _ = jack_set_process_callback(_client, &onProcess, userData);
        _ = jack_set_buffer_size_callback(_client, &onFormat, userData);
        _ = jack_set_sample_rate_callback(_client, &onFormat, userData);
        jack_on_shutdown(_client, &onShutdown, userData);
        if (jack_activate(_client) != 0)
        {
            throw new InvalidOperationException("JACK refused to start.");
        }

        connect(devicePortNames(IsInput, ":playback_"), _outputPorts, isOutput: true);
        connect(devicePortNames(IsOutput, ":capture_"), _inputPorts, isOutput: false);
        _isRunning = true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _isRunning = false;
        _ = jack_client_close(_client);
        _self.Free();
    }

    // Läuft PipeWire, ist dessen JACK gemeint, auch wenn zusätzlich das eigenständige installiert ist.
    private static IntPtr loadLibrary()
    {
        string runtimeFolder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? string.Empty;
        List<string> candidates = [Library];
        if (File.Exists(Path.Combine(runtimeFolder, "pipewire-0")))
        {
            string architecture = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "aarch64" : "x86_64";
            candidates.Insert(0, "/usr/lib/" + architecture + "-linux-gnu/pipewire-0.3/jack/" + Library);
            candidates.Insert(1, "/usr/lib64/pipewire-0.3/jack/" + Library);
        }

        foreach (string candidate in candidates)
        {
            if (NativeLibrary.TryLoad(candidate, out IntPtr library))
            {
                return library;
            }
        }

        return IntPtr.Zero;
    }

    private IntPtr[] registerPorts(string prefix, int count, uint flags)
    {
        IntPtr[] ports = new IntPtr[count];
        for (int portIndex = 0; portIndex < count; portIndex++)
        {
            ports[portIndex] = jack_port_register(_client, prefix + (portIndex + 1).ToString(CultureInfo.InvariantCulture), AudioPortType, flags, 0);
            if (ports[portIndex] == IntPtr.Zero)
            {
                throw new InvalidOperationException("JACK has no free port.");
            }
        }

        return ports;
    }

    // Anschlüsse der Soundkarte. Kennt PipeWire nur virtuelle Geräte, zählt das erste davon – das ist das Standardgerät.
    private List<string> devicePortNames(uint direction, string marker)
    {
        List<string> names = portNames(direction | IsPhysical);
        if (names.Count == 0)
        {
            names = portNames(direction);
            names.RemoveAll(name => !name.Contains(marker, StringComparison.Ordinal));
            if (names.Count > 0)
            {
                string device = names[0][..(names[0].IndexOf(marker, StringComparison.Ordinal) + 1)];
                names.RemoveAll(name => !name.StartsWith(device, StringComparison.Ordinal));
            }
        }

        return names;
    }

    private List<string> portNames(uint flags)
    {
        List<string> names = [];
        IntPtr* ports = jack_get_ports(_client, null, AudioPortType, flags);
        if (ports is null)
        {
            return names;
        }

        for (IntPtr* port = ports; *port != IntPtr.Zero; port++)
        {
            names.Add(PulseConnection.Text(*port));
        }

        jack_free(ports);
        return names;
    }

    private void connect(List<string> physicalPorts, IntPtr[] ownPorts, bool isOutput)
    {
        for (int portIndex = 0; portIndex < Math.Min(physicalPorts.Count, ownPorts.Length); portIndex++)
        {
            string ownName = PulseConnection.Text(jack_port_name(ownPorts[portIndex]));
            _ = isOutput ? jack_connect(_client, ownName, physicalPorts[portIndex]) : jack_connect(_client, physicalPorts[portIndex], ownName);
        }
    }

    private int latency(IntPtr[] ports, bool isPlayback)
    {
        if (ports.Length == 0)
        {
            return BufferFrames;
        }

        LatencyRange range;
        jack_port_get_latency_range(ports[0], isPlayback ? 1 : 0, &range);
        return range.Maximum > 0 ? (int)range.Maximum : BufferFrames;
    }

    private void process(int frameCount)
    {
        PlaybackEngine? engine = _engine;
        EngineRenderer? renderer = _renderer;
        int outputCount = _outputPorts.Length;
        int sampleCount = frameCount * outputCount;
        if (engine is null || renderer is null || !_isRunning || sampleCount > _interleaved.Length)
        {
            foreach (IntPtr port in _outputPorts)
            {
                new Span<float>(jack_port_get_buffer(port, (uint)frameCount), frameCount).Clear();
            }

            return;
        }

        for (int channelIndex = 0; channelIndex < _inputPorts.Length; channelIndex++)
        {
            engine.LiveInput.WriteChannel(channelIndex, new ReadOnlySpan<float>(jack_port_get_buffer(_inputPorts[channelIndex], (uint)frameCount), frameCount),
                channelIndex == _inputPorts.Length - 1);
        }

        Span<float> interleaved = _interleaved.AsSpan(0, sampleCount);
        renderer.Render(interleaved);
        for (int channelIndex = 0; channelIndex < outputCount; channelIndex++)
        {
            float* output = (float*)jack_port_get_buffer(_outputPorts[channelIndex], (uint)frameCount);
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                output[frameIndex] = interleaved[(frameIndex * outputCount) + channelIndex];
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int onProcess(uint frameCount, IntPtr userData)
    {
        (GCHandle.FromIntPtr(userData).Target as JackOutput)?.process((int)frameCount);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int onFormat(uint value, IntPtr userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is JackOutput { _isRunning: true } output && value != output.BufferFrames && value != output.SampleRate)
        {
            ThreadPool.QueueUserWorkItem(static changed => changed.FormatChanged?.Invoke(changed, EventArgs.Empty), output, preferLocal: false);
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onShutdown(IntPtr userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is JackOutput { _isRunning: true } output)
        {
            output._isRunning = false;
            ThreadPool.QueueUserWorkItem(static failed => failed.Failed?.Invoke(failed, EventArgs.Empty), output, preferLocal: false);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ignoreText(IntPtr text)
    {
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LatencyRange
    {
        public uint Minimum;
        public uint Maximum;
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr jack_client_open(string name, int options, int* status);

    [LibraryImport(Library)]
    private static partial int jack_client_close(IntPtr client);

    [LibraryImport(Library)]
    private static partial int jack_activate(IntPtr client);

    [LibraryImport(Library)]
    private static partial uint jack_get_sample_rate(IntPtr client);

    [LibraryImport(Library)]
    private static partial uint jack_get_buffer_size(IntPtr client);

    [LibraryImport(Library)]
    private static partial int jack_set_buffer_size(IntPtr client, uint frameCount);

    [LibraryImport(Library)]
    private static partial int jack_set_process_callback(IntPtr client, delegate* unmanaged[Cdecl]<uint, IntPtr, int> callback, IntPtr userData);

    [LibraryImport(Library)]
    private static partial int jack_set_buffer_size_callback(IntPtr client, delegate* unmanaged[Cdecl]<uint, IntPtr, int> callback, IntPtr userData);

    [LibraryImport(Library)]
    private static partial int jack_set_sample_rate_callback(IntPtr client, delegate* unmanaged[Cdecl]<uint, IntPtr, int> callback, IntPtr userData);

    [LibraryImport(Library)]
    private static partial void jack_on_shutdown(IntPtr client, delegate* unmanaged[Cdecl]<IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    private static partial void jack_set_error_function(delegate* unmanaged[Cdecl]<IntPtr, void> callback);

    [LibraryImport(Library)]
    private static partial void jack_set_info_function(delegate* unmanaged[Cdecl]<IntPtr, void> callback);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr jack_port_register(IntPtr client, string name, string type, nuint flags, nuint bufferSize);

    [LibraryImport(Library)]
    private static partial void* jack_port_get_buffer(IntPtr port, uint frameCount);

    [LibraryImport(Library)]
    private static partial IntPtr jack_port_name(IntPtr port);

    [LibraryImport(Library)]
    private static partial void jack_port_get_latency_range(IntPtr port, int mode, LatencyRange* range);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr* jack_get_ports(IntPtr client, string? namePattern, string typePattern, nuint flags);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int jack_connect(IntPtr client, string source, string destination);

    [LibraryImport(Library)]
    private static partial void jack_free(void* pointer);
}
