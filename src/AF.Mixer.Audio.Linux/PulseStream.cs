using static AF.Mixer.Audio.Linux.PulseInterop;

namespace AF.Mixer.Audio.Linux;

/// <summary>Füllt einen Block mit verschachtelten Samples (Echtzeit-Thread, keine Speicheranforderung).</summary>
/// <param name="samples">Ziel.</param>
internal delegate void RenderSamples(Span<float> samples);

/// <summary>Nimmt einen Block verschachtelter Samples entgegen (Echtzeit-Thread, keine Speicheranforderung).</summary>
/// <param name="samples">Aufgenommene Samples.</param>
internal delegate void CaptureSamples(ReadOnlySpan<float> samples);

/// <summary>Ein Wiedergabe- oder Aufnahmestrom beim Tonserver, 32-Bit-Float.</summary>
internal sealed unsafe class PulseStream : IDisposable
{
    private const int OpenTimeoutMilliseconds = 4_000;

    private readonly PulseConnection _connection;
    private readonly GCHandle _self;
    private readonly int _channelCount;
    private readonly int _sampleRate;
    private readonly RenderSamples? _render;
    private readonly CaptureSamples? _capture;
    private readonly float[] _silence = new float[2_048];
    private IntPtr _stream;
    private bool _isPrioritized;
    private volatile bool _isOpen;

    private PulseStream(PulseConnection connection, int channelCount, int sampleRate, RenderSamples? render, CaptureSamples? capture)
    {
        _connection = connection;
        _channelCount = channelCount;
        _sampleRate = sampleRate;
        _render = render;
        _capture = capture;
        _self = GCHandle.Alloc(this);
    }

    /// <summary>Der Strom ist ohne eigenes Zutun abgebrochen (Gerät weg, Server beendet); Thread des Pools.</summary>
    public event EventHandler? Failed;

    /// <summary>Takt in Samples, in dem der Server Blöcke anfordert oder liefert.</summary>
    public int PeriodFrames { get; private set; }

    /// <summary>Gesamter Puffer in Samples.</summary>
    public int BufferFrames { get; private set; }

    /// <summary>Gerät, an dem der Strom gerade hängt.</summary>
    public string DeviceName
    {
        get
        {
            using PulseConnection.MainLoopHold hold = _connection.Hold();
            return _stream == IntPtr.Zero ? string.Empty : PulseConnection.Text((IntPtr)pa_stream_get_device_name(_stream));
        }
    }

    /// <summary>Gemessene Latenz in Sekunden (Puffer, Server und Gerät); 0, solange keine Messung vorliegt.</summary>
    public double MeasuredLatencySeconds
    {
        get
        {
            using PulseConnection.MainLoopHold hold = _connection.Hold();
            ulong microseconds = 0;
            int isNegative = 0;
            return _isOpen && pa_stream_get_latency(_stream, &microseconds, &isNegative) == 0 && isNegative == 0 ? microseconds / 1_000_000.0 : 0.0;
        }
    }

    /// <summary>Öffnet einen Wiedergabestrom.</summary>
    /// <param name="connection">Verbindung.</param>
    /// <param name="deviceName">Gerät; leer = Standardgerät (der Strom folgt dann dessen Wechsel).</param>
    /// <param name="channelCount">Kanäle.</param>
    /// <param name="sampleRate">Abtastrate; weicht das Gerät ab, rechnet der Server um.</param>
    /// <param name="periodFrames">Gewünschter Takt in Samples.</param>
    /// <param name="render">Liefert die Samples.</param>
    /// <exception cref="InvalidOperationException">Der Server lehnt den Strom ab.</exception>
    public static PulseStream OpenPlayback(PulseConnection connection, string deviceName, int channelCount, int sampleRate, int periodFrames, RenderSamples render)
    {
        PulseStream stream = new(connection, channelCount, sampleRate, render, capture: null);
        uint periodBytes = (uint)(periodFrames * channelCount * sizeof(float));
        BufferAttributes attributes = new()
        {
            MaximumLength = uint.MaxValue,
            TargetLength = periodBytes * 2,
            Prebuffer = uint.MaxValue,
            MinimumRequest = periodBytes,
            FragmentSize = uint.MaxValue,
        };
        int flags = StreamAdjustLatency | StreamAutoTimingUpdate | StreamInterpolateTiming | (deviceName.Length > 0 ? StreamDontMove : 0);
        stream.open("Output", deviceName, attributes, flags, monitoredProgram: InvalidIndex);
        return stream;
    }

    /// <summary>Öffnet einen Aufnahmestrom.</summary>
    /// <param name="connection">Verbindung.</param>
    /// <param name="deviceName">Gerät; leer = Standard-Aufnahmegerät.</param>
    /// <param name="channelCount">Kanäle.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="periodFrames">Gewünschter Takt in Samples.</param>
    /// <param name="capture">Nimmt die Samples entgegen.</param>
    /// <param name="monitoredProgram">Nummer eines Programm-Stroms: nur diesen mithören (das Gerät ist dann dessen Mithörquelle).</param>
    /// <param name="isPeakMeter">True: nur Spitzenwerte je Takt statt des Tons.</param>
    /// <exception cref="InvalidOperationException">Der Server lehnt den Strom ab.</exception>
    public static PulseStream OpenCapture(PulseConnection connection, string deviceName, int channelCount, int sampleRate, int periodFrames, CaptureSamples capture,
        uint monitoredProgram = InvalidIndex, bool isPeakMeter = false)
    {
        PulseStream stream = new(connection, channelCount, sampleRate, render: null, capture);
        BufferAttributes attributes = new()
        {
            MaximumLength = uint.MaxValue,
            TargetLength = uint.MaxValue,
            Prebuffer = uint.MaxValue,
            MinimumRequest = uint.MaxValue,
            FragmentSize = (uint)(periodFrames * channelCount * sizeof(float)),
        };
        int flags = StreamAdjustLatency | StreamAutoTimingUpdate | StreamInterpolateTiming
            | (deviceName.Length > 0 || monitoredProgram != InvalidIndex ? StreamDontMove : 0)
            | (isPeakMeter ? StreamPeakDetect | StreamDontInhibitAutoSuspend : 0);
        stream.open(isPeakMeter ? "Meter" : "Input", deviceName, attributes, flags, monitoredProgram);
        return stream;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_stream == IntPtr.Zero)
        {
            return;
        }

        using (_connection.Hold())
        {
            _isOpen = false;
            pa_stream_set_state_callback(_stream, null, IntPtr.Zero);
            pa_stream_set_write_callback(_stream, null, IntPtr.Zero);
            pa_stream_set_read_callback(_stream, null, IntPtr.Zero);
            _ = pa_stream_disconnect(_stream);
            pa_stream_unref(_stream);
            _stream = IntPtr.Zero;
        }

        _self.Free();
    }

    private void open(string name, string deviceName, BufferAttributes attributes, int flags, uint monitoredProgram)
    {
        if (!_connection.EnsureConnected())
        {
            _self.Free();
            throw new InvalidOperationException("No sound server (PipeWire or PulseAudio) is running.");
        }

        string error = string.Empty;
        using (_connection.Hold())
        {
            SampleSpecification specification = new() { Format = FormatFloat32LittleEndian, Rate = (uint)_sampleRate, Channels = (byte)_channelCount };
            ChannelMap map;

            // 1 = PA_CHANNEL_MAP_ALSA: vorne, hinten, Mitte/Bass, Seiten – Ausgang 3/4 ist damit das zweite Paar.
            _ = pa_channel_map_init_extend(&map, (uint)_channelCount, 1);
            _stream = pa_stream_new(_connection.Context, name, &specification, &map);
            if (_stream == IntPtr.Zero)
            {
                error = _connection.LastError();
            }
            else
            {
                error = connectStream(deviceName, attributes, flags, monitoredProgram);
            }
        }

        if (error.Length > 0)
        {
            Dispose();
            throw new InvalidOperationException(error);
        }
    }

    private string connectStream(string deviceName, BufferAttributes attributes, int flags, uint monitoredProgram)
    {
        IntPtr userData = GCHandle.ToIntPtr(_self);
        pa_stream_set_state_callback(_stream, &onState, userData);
        if (_render is not null)
        {
            pa_stream_set_write_callback(_stream, &onWrite, userData);
        }
        else
        {
            pa_stream_set_read_callback(_stream, &onRead, userData);
        }

        if (monitoredProgram != InvalidIndex)
        {
            _ = pa_stream_set_monitor_stream(_stream, monitoredProgram);
        }

        IntPtr device = deviceName.Length > 0 ? Marshal.StringToCoTaskMemUTF8(deviceName) : IntPtr.Zero;
        int result = _render is not null
            ? pa_stream_connect_playback(_stream, (byte*)device, &attributes, flags, IntPtr.Zero, IntPtr.Zero)
            : pa_stream_connect_record(_stream, (byte*)device, &attributes, flags);
        Marshal.FreeCoTaskMem(device);
        long start = Stopwatch.GetTimestamp();
        while (result >= 0 && pa_stream_get_state(_stream) is not (StreamReady or StreamFailed or StreamTerminated))
        {
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds > OpenTimeoutMilliseconds)
            {
                return "The sound server does not answer.";
            }

            // Kurz loslassen, damit der Thread der Verbindung weiterkommt.
            pa_threaded_mainloop_unlock(_connection.MainLoop);
            Thread.Sleep(2);
            pa_threaded_mainloop_lock(_connection.MainLoop);
        }

        if (result < 0 || pa_stream_get_state(_stream) != StreamReady)
        {
            return _connection.LastError();
        }

        BufferAttributes* actual = pa_stream_get_buffer_attr(_stream);
        int frameBytes = _channelCount * sizeof(float);
        PeriodFrames = (int)((_render is not null ? actual->MinimumRequest : actual->FragmentSize) / (uint)frameBytes);
        BufferFrames = (int)((_render is not null ? actual->TargetLength : actual->FragmentSize) / (uint)frameBytes);
        _isOpen = true;
        return string.Empty;
    }

    // Der Thread der Verbindung ruft; beim ersten Mal bekommt er seine höhere Priorität.
    private void prioritize()
    {
        if (!_isPrioritized)
        {
            _isPrioritized = true;
            _ = Engine.Graph.RealtimeThreadPriority.Enter();
        }
    }

    private void write(nuint requestedBytes)
    {
        prioritize();
        nuint frameBytes = (nuint)(_channelCount * sizeof(float));
        nuint remaining = requestedBytes - (requestedBytes % frameBytes);
        while (remaining >= frameBytes)
        {
            void* data = null;
            nuint blockBytes = remaining;
            if (pa_stream_begin_write(_stream, &data, &blockBytes) < 0 || data is null)
            {
                return;
            }

            blockBytes = Math.Min(blockBytes, remaining);
            blockBytes -= blockBytes % frameBytes;
            if (blockBytes == 0)
            {
                return;
            }

            // Direkt in den Speicher des Servers rechnen, ohne Zwischenkopie.
            _render!(new Span<float>(data, (int)(blockBytes / sizeof(float))));
            if (pa_stream_write(_stream, data, blockBytes, IntPtr.Zero, 0, SeekRelative) < 0)
            {
                return;
            }

            remaining -= blockBytes;
        }
    }

    private void read()
    {
        prioritize();
        while (pa_stream_readable_size(_stream) is var readableBytes && readableBytes > 0 && readableBytes != nuint.MaxValue)
        {
            void* data = null;
            nuint blockBytes = 0;
            if (pa_stream_peek(_stream, &data, &blockBytes) < 0 || blockBytes == 0)
            {
                return;
            }

            if (data is not null)
            {
                _capture!(new ReadOnlySpan<float>(data, (int)(blockBytes / sizeof(float))));
            }
            else
            {
                // Lücke im Strom: als Stille weitergeben, damit die Zeit stimmt.
                int missing = (int)(blockBytes / sizeof(float));
                int blockLength = _silence.Length - (_silence.Length % _channelCount);
                while (missing > 0)
                {
                    int part = Math.Min(missing, blockLength);
                    _capture!(_silence.AsSpan(0, part));
                    missing -= part;
                }
            }

            _ = pa_stream_drop(_stream);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onState(IntPtr stream, IntPtr userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is PulseStream owner && owner._isOpen
            && pa_stream_get_state(stream) is StreamFailed or StreamTerminated)
        {
            owner._isOpen = false;
            ThreadPool.QueueUserWorkItem(static failed => failed.Failed?.Invoke(failed, EventArgs.Empty), owner, preferLocal: false);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onWrite(IntPtr stream, nuint byteCount, IntPtr userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is PulseStream owner)
        {
            owner.write(byteCount);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onRead(IntPtr stream, nuint byteCount, IntPtr userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is PulseStream owner)
        {
            owner.read();
        }
    }
}
