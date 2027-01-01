namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Aufrufe der Client-Bibliothek von PulseAudio. PipeWire spricht dasselbe Protokoll (pipewire-pulse) – auf heutigen
/// Distributionen antwortet dort PipeWire, auf älteren PulseAudio selbst.
/// </summary>
internal static unsafe partial class PulseInterop
{
    public const int FormatFloat32LittleEndian = 5;
    public const uint InvalidIndex = uint.MaxValue;
    public const int ContextReady = 4;
    public const int ContextFailed = 5;
    public const int ContextTerminated = 6;
    public const int StreamReady = 2;
    public const int StreamFailed = 3;
    public const int StreamTerminated = 4;
    public const int OperationRunning = 0;
    public const int SeekRelative = 0;
    public const uint VolumeNormal = 0x10000;

    public const uint SubscribeSink = 0x0001;
    public const uint SubscribeSource = 0x0002;
    public const uint SubscribeSinkInput = 0x0004;
    public const uint SubscribeServer = 0x0080;

    public const int StreamInterpolateTiming = 0x0002;
    public const int StreamAutoTimingUpdate = 0x0008;
    public const int StreamDontMove = 0x0200;
    public const int StreamPeakDetect = 0x0800;
    public const int StreamAdjustLatency = 0x2000;
    public const int StreamDontInhibitAutoSuspend = 0x8000;
    public const int PortUnavailable = 1;

    private const string Library = "libpulse.so.0";

    /// <summary>Abtastformat.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SampleSpecification
    {
        public int Format;
        public uint Rate;
        public byte Channels;
    }

    /// <summary>Kanalbelegung.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ChannelMap
    {
        public byte Channels;
        public fixed int Positions[32];
    }

    /// <summary>Lautstärke je Kanal.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ChannelVolume
    {
        public byte Channels;
        public fixed uint Values[32];
    }

    /// <summary>Puffer in Bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BufferAttributes
    {
        public uint MaximumLength;
        public uint TargetLength;
        public uint Prebuffer;
        public uint MinimumRequest;
        public uint FragmentSize;
    }

    /// <summary>Wiedergabe- oder Aufnahmegerät (pa_sink_info und pa_source_info haben bis hierher denselben Aufbau).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DeviceInfo
    {
        public byte* Name;
        public uint Index;
        public byte* Description;
        public SampleSpecification Specification;
        public ChannelMap Map;
        public uint OwnerModule;
        public ChannelVolume Volume;
        public int IsMuted;
        public uint MonitorIndex;
        public byte* MonitorName;
        public ulong Latency;
        public byte* Driver;
        public int Flags;
        public IntPtr Properties;
        public ulong ConfiguredLatency;
        public uint BaseVolume;
        public int State;
        public uint VolumeStepCount;
        public uint Card;
        public uint PortCount;
        public IntPtr Ports;
        public PortInfo* ActivePort;
    }

    /// <summary>Anschluss eines Geräts.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PortInfo
    {
        public byte* Name;
        public byte* Description;
        public uint Priority;
        public int Availability;
    }

    /// <summary>Tonstrom eines Programms.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ProgramStreamInfo
    {
        public uint Index;
        public byte* Name;
        public uint OwnerModule;
        public uint Client;
        public uint Sink;
        public SampleSpecification Specification;
        public ChannelMap Map;
        public ChannelVolume Volume;
        public ulong BufferMicroseconds;
        public ulong SinkMicroseconds;
        public byte* ResampleMethod;
        public byte* Driver;
        public int IsMuted;
        public IntPtr Properties;
        public int IsCorked;
    }

    /// <summary>Angaben zum Tonserver.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ServerInfo
    {
        public byte* UserName;
        public byte* HostName;
        public byte* ServerVersion;
        public byte* ServerName;
        public SampleSpecification Specification;
        public byte* DefaultSinkName;
        public byte* DefaultSourceName;
    }

    [LibraryImport(Library)]
    public static partial IntPtr pa_threaded_mainloop_new();

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_free(IntPtr mainLoop);

    [LibraryImport(Library)]
    public static partial int pa_threaded_mainloop_start(IntPtr mainLoop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_stop(IntPtr mainLoop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_lock(IntPtr mainLoop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_unlock(IntPtr mainLoop);

    [LibraryImport(Library)]
    public static partial int pa_threaded_mainloop_in_thread(IntPtr mainLoop);

    [LibraryImport(Library)]
    public static partial IntPtr pa_threaded_mainloop_get_api(IntPtr mainLoop);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial IntPtr pa_context_new_with_proplist(IntPtr api, string name, IntPtr properties);

    [LibraryImport(Library)]
    public static partial int pa_context_connect(IntPtr context, IntPtr server, int flags, IntPtr spawnApi);

    [LibraryImport(Library)]
    public static partial void pa_context_disconnect(IntPtr context);

    [LibraryImport(Library)]
    public static partial void pa_context_unref(IntPtr context);

    [LibraryImport(Library)]
    public static partial int pa_context_get_state(IntPtr context);

    [LibraryImport(Library)]
    public static partial int pa_context_errno(IntPtr context);

    [LibraryImport(Library)]
    public static partial void pa_context_set_state_callback(IntPtr context, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial void pa_context_set_subscribe_callback(IntPtr context, delegate* unmanaged[Cdecl]<IntPtr, int, uint, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial IntPtr pa_context_subscribe(IntPtr context, uint mask, IntPtr callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial IntPtr pa_context_get_server_info(IntPtr context, delegate* unmanaged[Cdecl]<IntPtr, ServerInfo*, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial IntPtr pa_context_get_sink_info_list(IntPtr context, delegate* unmanaged[Cdecl]<IntPtr, DeviceInfo*, int, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial IntPtr pa_context_get_source_info_list(IntPtr context, delegate* unmanaged[Cdecl]<IntPtr, DeviceInfo*, int, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial IntPtr pa_context_get_sink_input_info_list(IntPtr context, delegate* unmanaged[Cdecl]<IntPtr, ProgramStreamInfo*, int, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial IntPtr pa_context_suspend_sink_by_name(IntPtr context, string sinkName, int isSuspended, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial int pa_operation_get_state(IntPtr operation);

    [LibraryImport(Library)]
    public static partial void pa_operation_unref(IntPtr operation);

    [LibraryImport(Library)]
    public static partial IntPtr pa_strerror(int error);

    [LibraryImport(Library)]
    public static partial IntPtr pa_proplist_new();

    [LibraryImport(Library)]
    public static partial void pa_proplist_free(IntPtr properties);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int pa_proplist_sets(IntPtr properties, string key, string value);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial IntPtr pa_proplist_gets(IntPtr properties, string key);

    [LibraryImport(Library)]
    public static partial double pa_sw_volume_to_linear(uint volume);

    [LibraryImport(Library)]
    public static partial ChannelMap* pa_channel_map_init_extend(ChannelMap* map, uint channels, int definition);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial IntPtr pa_stream_new(IntPtr context, string name, SampleSpecification* specification, ChannelMap* map);

    [LibraryImport(Library)]
    public static partial void pa_stream_unref(IntPtr stream);

    [LibraryImport(Library)]
    public static partial int pa_stream_get_state(IntPtr stream);

    [LibraryImport(Library)]
    public static partial int pa_stream_connect_playback(IntPtr stream, byte* device, BufferAttributes* attributes, int flags, IntPtr volume, IntPtr synchronizedStream);

    [LibraryImport(Library)]
    public static partial int pa_stream_connect_record(IntPtr stream, byte* device, BufferAttributes* attributes, int flags);

    [LibraryImport(Library)]
    public static partial int pa_stream_set_monitor_stream(IntPtr stream, uint sinkInputIndex);

    [LibraryImport(Library)]
    public static partial int pa_stream_disconnect(IntPtr stream);

    [LibraryImport(Library)]
    public static partial void pa_stream_set_state_callback(IntPtr stream, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial void pa_stream_set_write_callback(IntPtr stream, delegate* unmanaged[Cdecl]<IntPtr, nuint, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial void pa_stream_set_read_callback(IntPtr stream, delegate* unmanaged[Cdecl]<IntPtr, nuint, IntPtr, void> callback, IntPtr userData);

    [LibraryImport(Library)]
    public static partial int pa_stream_begin_write(IntPtr stream, void** data, nuint* byteCount);

    [LibraryImport(Library)]
    public static partial int pa_stream_write(IntPtr stream, void* data, nuint byteCount, IntPtr freeCallback, long offset, int seek);

    [LibraryImport(Library)]
    public static partial int pa_stream_peek(IntPtr stream, void** data, nuint* byteCount);

    [LibraryImport(Library)]
    public static partial int pa_stream_drop(IntPtr stream);

    [LibraryImport(Library)]
    public static partial nuint pa_stream_readable_size(IntPtr stream);

    [LibraryImport(Library)]
    public static partial int pa_stream_get_latency(IntPtr stream, ulong* microseconds, int* isNegative);

    [LibraryImport(Library)]
    public static partial BufferAttributes* pa_stream_get_buffer_attr(IntPtr stream);

    [LibraryImport(Library)]
    public static partial byte* pa_stream_get_device_name(IntPtr stream);
}
