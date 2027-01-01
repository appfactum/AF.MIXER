namespace AF.Mixer.Audio.Linux;

/// <summary>Aufrufe von ALSA: direkte Tonausgabe an ein Gerät und der MIDI-Sequencer.</summary>
internal static unsafe partial class AlsaInterop
{
    public const int PlaybackDirection = 0;
    public const int AccessInterleaved = 3;
    public const int FormatFloatLittleEndian = 14;
    public const int SequencerDuplex = 3;
    public const int NonBlocking = 1;
    public const uint PortRead = 1;
    public const uint PortWrite = 2;
    public const uint PortReadSubscription = 32;
    public const uint PortWriteSubscription = 64;
    public const uint PortNoExport = 128;
    public const uint PortTypeApplication = (1 << 1) | (1 << 20);

    private const string Library = "libasound.so.2";

    /// <summary>Ereignis des Sequencers (28 Bytes).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 28)]
    public struct SequencerEvent
    {
        [FieldOffset(0)]
        public byte Type;

        [FieldOffset(1)]
        public byte Flags;

        [FieldOffset(3)]
        public byte Queue;

        [FieldOffset(12)]
        public byte SourceClient;

        [FieldOffset(13)]
        public byte SourcePort;

        [FieldOffset(14)]
        public byte DestinationClient;

        [FieldOffset(15)]
        public byte DestinationPort;

        [FieldOffset(16)]
        public byte Channel;

        [FieldOffset(17)]
        public byte Note;

        [FieldOffset(18)]
        public byte Velocity;

        [FieldOffset(20)]
        public uint Parameter;

        [FieldOffset(24)]
        public int Value;

        [FieldOffset(16)]
        public uint DataLength;
    }

    /// <summary>Warteeintrag für poll().</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PollDescriptor
    {
        public int File;
        public short Events;
        public short ReturnedEvents;
    }

    // Die Bibliothek schreibt jeden vergeblichen Versuch auf die Konsole; gemeldet wird hier über Rückgabewerte.
    static AlsaInterop()
    {
        if (NativeLibrary.TryLoad(Library, out _))
        {
            _ = snd_lib_error_set_handler(&ignoreError);
        }
    }

    /// <summary>Text zu einem Fehler.</summary>
    public static string ErrorText(int error) => Marshal.PtrToStringUTF8(snd_strerror(error)) ?? error.ToString(CultureInfo.InvariantCulture);

    [LibraryImport(Library)]
    private static partial IntPtr snd_strerror(int error);

    // In C mit veränderlicher Zahl von Argumenten; die festen davor genügen, um sie zu übergehen.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ignoreError(IntPtr file, int line, IntPtr function, int error, IntPtr format)
    {
    }

    [LibraryImport(Library)]
    private static partial int snd_lib_error_set_handler(delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, int, IntPtr, void> handler);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int snd_pcm_open(out IntPtr pcm, string name, int direction, int mode);

    [LibraryImport(Library)]
    public static partial int snd_pcm_close(IntPtr pcm);

    [LibraryImport(Library)]
    public static partial int snd_pcm_drop(IntPtr pcm);

    [LibraryImport(Library)]
    public static partial int snd_pcm_prepare(IntPtr pcm);

    [LibraryImport(Library)]
    public static partial int snd_pcm_recover(IntPtr pcm, int error, int isSilent);

    [LibraryImport(Library)]
    public static partial nint snd_pcm_writei(IntPtr pcm, void* samples, nuint frameCount);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_malloc(out IntPtr parameters);

    [LibraryImport(Library)]
    public static partial void snd_pcm_hw_params_free(IntPtr parameters);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_any(IntPtr pcm, IntPtr parameters);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_rate_resample(IntPtr pcm, IntPtr parameters, uint isAllowed);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_access(IntPtr pcm, IntPtr parameters, int access);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_format(IntPtr pcm, IntPtr parameters, int format);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_channels(IntPtr pcm, IntPtr parameters, uint channelCount);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_test_rate(IntPtr pcm, IntPtr parameters, uint rate, int direction);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_rate(IntPtr pcm, IntPtr parameters, uint rate, int direction);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_period_size_near(IntPtr pcm, IntPtr parameters, ref nuint frameCount, IntPtr direction);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_set_buffer_size_near(IntPtr pcm, IntPtr parameters, ref nuint frameCount);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_get_period_size_min(IntPtr parameters, out nuint frameCount, IntPtr direction);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params_get_channels_max(IntPtr parameters, out uint channelCount);

    [LibraryImport(Library)]
    public static partial int snd_pcm_hw_params(IntPtr pcm, IntPtr parameters);

    [LibraryImport(Library)]
    public static partial int snd_card_next(ref int card);

    [LibraryImport(Library)]
    public static partial int snd_card_get_name(int card, out IntPtr name);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int snd_seq_open(out IntPtr sequencer, string name, int direction, int mode);

    [LibraryImport(Library)]
    public static partial int snd_seq_close(IntPtr sequencer);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int snd_seq_set_client_name(IntPtr sequencer, string name);

    [LibraryImport(Library)]
    public static partial int snd_seq_client_id(IntPtr sequencer);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int snd_seq_create_simple_port(IntPtr sequencer, string name, uint capabilities, uint type);

    [LibraryImport(Library)]
    public static partial int snd_seq_connect_from(IntPtr sequencer, int ownPort, int client, int port);

    [LibraryImport(Library)]
    public static partial int snd_seq_connect_to(IntPtr sequencer, int ownPort, int client, int port);

    [LibraryImport(Library)]
    public static partial int snd_seq_disconnect_to(IntPtr sequencer, int ownPort, int client, int port);

    [LibraryImport(Library)]
    public static partial int snd_seq_event_input(IntPtr sequencer, out SequencerEvent* received);

    [LibraryImport(Library)]
    public static partial int snd_seq_event_output_direct(IntPtr sequencer, SequencerEvent* sent);

    [LibraryImport(Library)]
    public static partial int snd_seq_poll_descriptors(IntPtr sequencer, PollDescriptor* descriptors, uint space, short events);

    [LibraryImport(Library)]
    public static partial int snd_seq_client_info_malloc(out IntPtr client);

    [LibraryImport(Library)]
    public static partial void snd_seq_client_info_free(IntPtr client);

    [LibraryImport(Library)]
    public static partial void snd_seq_client_info_set_client(IntPtr client, int identifier);

    [LibraryImport(Library)]
    public static partial int snd_seq_client_info_get_client(IntPtr client);

    [LibraryImport(Library)]
    public static partial IntPtr snd_seq_client_info_get_name(IntPtr client);

    [LibraryImport(Library)]
    public static partial int snd_seq_query_next_client(IntPtr sequencer, IntPtr client);

    [LibraryImport(Library)]
    public static partial int snd_seq_port_info_malloc(out IntPtr port);

    [LibraryImport(Library)]
    public static partial void snd_seq_port_info_free(IntPtr port);

    [LibraryImport(Library)]
    public static partial void snd_seq_port_info_set_client(IntPtr port, int client);

    [LibraryImport(Library)]
    public static partial void snd_seq_port_info_set_port(IntPtr port, int identifier);

    [LibraryImport(Library)]
    public static partial int snd_seq_port_info_get_port(IntPtr port);

    [LibraryImport(Library)]
    public static partial IntPtr snd_seq_port_info_get_name(IntPtr port);

    [LibraryImport(Library)]
    public static partial uint snd_seq_port_info_get_capability(IntPtr port);

    [LibraryImport(Library)]
    public static partial int snd_seq_query_next_port(IntPtr sequencer, IntPtr port);

    [LibraryImport("libc")]
    public static partial int poll(PollDescriptor* descriptors, nuint count, int timeoutMilliseconds);
}
