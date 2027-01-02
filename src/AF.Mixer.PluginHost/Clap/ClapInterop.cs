namespace AF.Mixer.PluginHost.Clap;

// Abbildung der CLAP-Strukturen (clap/include, MIT). Größen und Versätze wurden gegen die C-Header geprüft
// (siehe Tests): clap_plugin 96, clap_host 88, clap_process 64, clap_event_note 40, clap_param_info 1320.
#pragma warning disable SA1600, CA1051, IDE1006

[StructLayout(LayoutKind.Sequential)]
internal struct ClapVersion
{
    public uint Major;
    public uint Minor;
    public uint Revision;

    public static ClapVersion Current => new() { Major = 1, Minor = 2, Revision = 2 };
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginEntry
{
    public ClapVersion Version;
    public delegate* unmanaged<byte*, byte> Init;
    public delegate* unmanaged<void> Deinit;
    public delegate* unmanaged<byte*, void*> GetFactory;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginFactory
{
    public delegate* unmanaged<ClapPluginFactory*, uint> GetPluginCount;
    public delegate* unmanaged<ClapPluginFactory*, uint, ClapPluginDescriptor*> GetPluginDescriptor;
    public delegate* unmanaged<ClapPluginFactory*, ClapHost*, byte*, ClapPlugin*> CreatePlugin;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginDescriptor
{
    public ClapVersion Version;
    public byte* Id;
    public byte* Name;
    public byte* Vendor;
    public byte* Url;
    public byte* ManualUrl;
    public byte* SupportUrl;
    public byte* PluginVersion;
    public byte* Description;
    public byte** Features;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPlugin
{
    public ClapPluginDescriptor* Descriptor;
    public void* PluginData;
    public delegate* unmanaged<ClapPlugin*, byte> Init;
    public delegate* unmanaged<ClapPlugin*, void> Destroy;
    public delegate* unmanaged<ClapPlugin*, double, uint, uint, byte> Activate;
    public delegate* unmanaged<ClapPlugin*, void> Deactivate;
    public delegate* unmanaged<ClapPlugin*, byte> StartProcessing;
    public delegate* unmanaged<ClapPlugin*, void> StopProcessing;
    public delegate* unmanaged<ClapPlugin*, void> Reset;
    public delegate* unmanaged<ClapPlugin*, ClapProcess*, int> Process;
    public delegate* unmanaged<ClapPlugin*, byte*, void*> GetExtension;
    public delegate* unmanaged<ClapPlugin*, void> OnMainThread;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHost
{
    public ClapVersion Version;
    public void* HostData;
    public byte* Name;
    public byte* Vendor;
    public byte* Url;
    public byte* HostVersion;
    public delegate* unmanaged<ClapHost*, byte*, void*> GetExtension;
    public delegate* unmanaged<ClapHost*, void> RequestRestart;
    public delegate* unmanaged<ClapHost*, void> RequestProcess;
    public delegate* unmanaged<ClapHost*, void> RequestCallback;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapAudioBuffer
{
    public float** Data32;
    public double** Data64;
    public uint ChannelCount;
    public uint Latency;
    public ulong ConstantMask;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapProcess
{
    public long SteadyTime;
    public uint FramesCount;
    public ClapEventTransport* Transport;
    public ClapAudioBuffer* AudioInputs;
    public ClapAudioBuffer* AudioOutputs;
    public uint AudioInputsCount;
    public uint AudioOutputsCount;
    public ClapInputEvents* InEvents;
    public ClapOutputEvents* OutEvents;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ClapEventHeader
{
    public uint Size;
    public uint Time;
    public ushort SpaceId;
    public ushort Type;
    public uint Flags;

    public const ushort NoteOn = 0;
    public const ushort NoteOff = 1;
    public const ushort NoteExpression = 4;
    public const ushort ParamValue = 5;
    public const ushort ParamGestureBegin = 7;
    public const ushort ParamGestureEnd = 8;
    public const ushort Midi = 10;
    public const ushort Midi2 = 12;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ClapEventNoteExpression
{
    public ClapEventHeader Header;
    public int ExpressionId;
    public int NoteId;
    public short PortIndex;
    public short Channel;
    public short Key;
    public double Value;

    public const int Volume = 0;
    public const int Pan = 1;
    public const int Tuning = 2;
    public const int Brightness = 5;
    public const int Pressure = 6;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapEventMidi2
{
    public ClapEventHeader Header;
    public ushort PortIndex;
    public fixed uint Data[4];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapNotePortInfo
{
    public uint Id;
    public uint SupportedDialects;
    public uint PreferredDialect;
    public fixed byte Name[256];

    public const uint Clap = 1;
    public const uint Midi = 2;
    public const uint Midi2 = 8;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginNotePorts
{
    public delegate* unmanaged<ClapPlugin*, byte, uint> Count;
    public delegate* unmanaged<ClapPlugin*, uint, byte, ClapNotePortInfo*, byte> Get;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ClapEventNote
{
    public ClapEventHeader Header;
    public int NoteId;
    public short PortIndex;
    public short Channel;
    public short Key;
    public double Velocity;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapEventParamValue
{
    public ClapEventHeader Header;
    public uint ParamId;
    public void* Cookie;
    public int NoteId;
    public short PortIndex;
    public short Channel;
    public short Key;
    public double Value;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ClapEventParamGesture
{
    public ClapEventHeader Header;
    public uint ParamId;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapEventMidi
{
    public ClapEventHeader Header;
    public ushort PortIndex;
    public fixed byte Data[3];
}

[StructLayout(LayoutKind.Sequential)]
internal struct ClapEventTransport
{
    public ClapEventHeader Header;
    public uint Flags;
    public long SongPositionBeats;
    public long SongPositionSeconds;
    public double Tempo;
    public double TempoIncrement;
    public long LoopStartBeats;
    public long LoopEndBeats;
    public long LoopStartSeconds;
    public long LoopEndSeconds;
    public long BarStart;
    public int BarNumber;
    public ushort TimeSignatureNumerator;
    public ushort TimeSignatureDenominator;

    public const uint HasTempo = 1;
    public const uint HasBeatsTimeline = 2;
    public const uint HasSecondsTimeline = 4;
    public const uint HasTimeSignature = 8;
    public const uint IsPlaying = 16;
    public const long BeatTimeFactor = 1L << 31;
    public const long SecondsTimeFactor = 1L << 31;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapInputEvents
{
    public void* Context;
    public delegate* unmanaged<ClapInputEvents*, uint> Size;
    public delegate* unmanaged<ClapInputEvents*, uint, ClapEventHeader*> Get;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapOutputEvents
{
    public void* Context;
    public delegate* unmanaged<ClapOutputEvents*, ClapEventHeader*, byte> TryPush;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapParamInfo
{
    public uint Id;
    public uint Flags;
    public void* Cookie;
    public fixed byte Name[256];
    public fixed byte Module[1024];
    public double MinValue;
    public double MaxValue;
    public double DefaultValue;

    public const uint IsStepped = 1 << 0;
    public const uint IsHidden = 1 << 2;
    public const uint IsReadOnly = 1 << 3;
    public const uint IsBypass = 1 << 4;
    public const uint IsAutomatable = 1 << 5;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginParams
{
    public delegate* unmanaged<ClapPlugin*, uint> Count;
    public delegate* unmanaged<ClapPlugin*, uint, ClapParamInfo*, byte> GetInfo;
    public delegate* unmanaged<ClapPlugin*, uint, double*, byte> GetValue;
    public delegate* unmanaged<ClapPlugin*, uint, double, byte*, uint, byte> ValueToText;
    public delegate* unmanaged<ClapPlugin*, uint, byte*, double*, byte> TextToValue;
    public delegate* unmanaged<ClapPlugin*, ClapInputEvents*, ClapOutputEvents*, void> Flush;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapIStream
{
    public void* Context;
    public delegate* unmanaged<ClapIStream*, void*, ulong, long> Read;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapOStream
{
    public void* Context;
    public delegate* unmanaged<ClapOStream*, void*, ulong, long> Write;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginState
{
    public delegate* unmanaged<ClapPlugin*, ClapOStream*, byte> Save;
    public delegate* unmanaged<ClapPlugin*, ClapIStream*, byte> Load;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapAudioPortInfo
{
    public uint Id;
    public fixed byte Name[256];
    public uint Flags;
    public uint ChannelCount;
    public byte* PortType;
    public uint InPlacePair;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginAudioPorts
{
    public delegate* unmanaged<ClapPlugin*, byte, uint> Count;
    public delegate* unmanaged<ClapPlugin*, uint, byte, ClapAudioPortInfo*, byte> Get;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginLatency
{
    public delegate* unmanaged<ClapPlugin*, uint> Get;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapWindow
{
    public byte* Api;
    public IntPtr Handle;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapPluginGui
{
    public delegate* unmanaged<ClapPlugin*, byte*, byte, byte> IsApiSupported;
    public delegate* unmanaged<ClapPlugin*, byte**, byte*, byte> GetPreferredApi;
    public delegate* unmanaged<ClapPlugin*, byte*, byte, byte> Create;
    public delegate* unmanaged<ClapPlugin*, void> Destroy;
    public delegate* unmanaged<ClapPlugin*, double, byte> SetScale;
    public delegate* unmanaged<ClapPlugin*, uint*, uint*, byte> GetSize;
    public delegate* unmanaged<ClapPlugin*, byte> CanResize;
    public void* GetResizeHints;
    public delegate* unmanaged<ClapPlugin*, uint*, uint*, byte> AdjustSize;
    public delegate* unmanaged<ClapPlugin*, uint, uint, byte> SetSize;
    public delegate* unmanaged<ClapPlugin*, ClapWindow*, byte> SetParent;
    public delegate* unmanaged<ClapPlugin*, ClapWindow*, byte> SetTransient;
    public delegate* unmanaged<ClapPlugin*, byte*, void> SuggestTitle;
    public delegate* unmanaged<ClapPlugin*, byte> Show;
    public delegate* unmanaged<ClapPlugin*, byte> Hide;
}

// Erweiterungen des Hosts
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostLog
{
    public delegate* unmanaged<ClapHost*, int, byte*, void> Log;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostThreadCheck
{
    public delegate* unmanaged<ClapHost*, byte> IsMainThread;
    public delegate* unmanaged<ClapHost*, byte> IsAudioThread;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostParams
{
    public delegate* unmanaged<ClapHost*, uint, void> Rescan;
    public delegate* unmanaged<ClapHost*, uint, uint, void> Clear;
    public delegate* unmanaged<ClapHost*, void> RequestFlush;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostLatency
{
    public delegate* unmanaged<ClapHost*, void> Changed;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostGui
{
    public delegate* unmanaged<ClapHost*, void> ResizeHintsChanged;
    public delegate* unmanaged<ClapHost*, uint, uint, byte> RequestResize;
    public delegate* unmanaged<ClapHost*, byte> RequestShow;
    public delegate* unmanaged<ClapHost*, byte> RequestHide;
    public delegate* unmanaged<ClapHost*, byte, void> Closed;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostState
{
    public delegate* unmanaged<ClapHost*, void> MarkDirty;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClapHostAudioPorts
{
    public delegate* unmanaged<ClapHost*, uint, byte> IsRescanFlagSupported;
    public delegate* unmanaged<ClapHost*, uint, void> Rescan;
}

#pragma warning restore SA1600, CA1051, IDE1006
