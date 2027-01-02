namespace AF.Mixer.PluginHost.Vst3;

// Abbildung der VST3-Schnittstellen (pluginterfaces, MIT). Größen gegen die C++-Header geprüft:
// ProcessData 80, AudioBusBuffers 24, ProcessSetup 24, Event 48, ParameterInfo 792, PClassInfo2 440,
// PFactoryInfo 452, BusInfo 276, ProcessContext 112.
#pragma warning disable CA1051, IDE1006

/// <summary>Schnittstellen-Kennungen (TUID, 16 Byte) in der Byte-Reihenfolge der Plattform.</summary>
internal static unsafe class Vst3Iids
{
    public static readonly byte* FUnknown = Make(0x00000000, 0x00000000, 0xC0000000, 0x00000046);
    public static readonly byte* PluginBase = Make(0x22888DDB, 0x156E45AE, 0x8358B348, 0x08190625);
    public static readonly byte* PluginFactory = Make(0x7A4D811C, 0x52114A1F, 0xAED9D2EE, 0x0B43BF9F);
    public static readonly byte* PluginFactory2 = Make(0x0007B650, 0xF24B4C0B, 0xA464EDB9, 0xF00B2ABB);
    public static readonly byte* PluginFactory3 = Make(0x4555A2AB, 0xC1234E57, 0x9B122910, 0x36878931);
    public static readonly byte* Component = Make(0xE831FF31, 0xF2D54301, 0x928EBBEE, 0x25697802);
    public static readonly byte* AudioProcessor = Make(0x42043F99, 0xB7DA453C, 0xA569E79D, 0x9AAEC33D);
    public static readonly byte* EditController = Make(0xDCD7BBE3, 0x7742448D, 0xA874AACC, 0x979C759E);
    public static readonly byte* MidiMapping = Make(0xDF0FF9F7, 0x49B74669, 0xB63AB732, 0x7ADBF5E5);
    public static readonly byte* ComponentHandler = Make(0x93A0BEA3, 0x0BD045DB, 0x8E890B0C, 0xC1E46AC6);
    public static readonly byte* PlugView = Make(0x5BC32507, 0xD06049EA, 0xA6151B52, 0x2B755B29);
    public static readonly byte* PlugFrame = Make(0x367FAF01, 0xAFA94693, 0x8D4DA2A0, 0xED0882A3);
    public static readonly byte* ParamValueQueue = Make(0x01263A18, 0xED074F6F, 0x98C9D356, 0x4686F9BA);
    public static readonly byte* ParameterChanges = Make(0xA4779663, 0x0BB64A56, 0xB44384A8, 0x466FEB9D);
    public static readonly byte* EventList = Make(0x3A2C4214, 0x346349FE, 0xB2C4F397, 0xB9695A44);
    public static readonly byte* BStream = Make(0xC3BF6EA2, 0x30994752, 0x9B6BF990, 0x1EE33E9B);
    public static readonly byte* HostApplication = Make(0x58E595CC, 0xDB2D4969, 0x8B6AAF8C, 0x36A664E5);
    public static readonly byte* Message = Make(0x936F033B, 0xC6C047DB, 0xBB0882F8, 0x13C1E613);
    public static readonly byte* ConnectionPoint = Make(0x70A4156F, 0x6E6E4026, 0x989148BF, 0xAA60D8D1);
    // ARA (ARA_API, ARAVST3.h): Fabrik der Datei und Anbindung einer Instanz.
    public static readonly byte* AraMainFactory = Make(0xDB2A1669, 0xFAFD42A5, 0xA82F864F, 0x7B6872EA);
    public static readonly byte* AraPlugInEntryPoint = Make(0x12814E54, 0xA1CE4076, 0x82B96813, 0x16950BD6);
    public static readonly byte* AraPlugInEntryPoint2 = Make(0xCD9A5913, 0xC9EB46D7, 0x96CA53AD, 0xD1DB89F5);
    public static readonly byte* AttributeList = Make(0x1E5F0AEB, 0xCC7F4533, 0xA2544011, 0x38AD5EE4);

    public static bool Equal(byte* first, byte* second) => first != null && second != null && new ReadOnlySpan<byte>(first, 16).SequenceEqual(new ReadOnlySpan<byte>(second, 16));

    /// <summary>Kennung als Hex-Text (32 Zeichen, Bytes wie im Speicher).</summary>
    public static string ToHex(byte* uid) => Convert.ToHexString(new ReadOnlySpan<byte>(uid, 16));

    private static byte* Make(uint l1, uint l2, uint l3, uint l4)
    {
        byte* uid = (byte*)NativeMemory.Alloc(16);
        if (OperatingSystem.IsWindows())
        {
            // COM-kompatibel: wie eine Windows-GUID.
            uid[0] = (byte)l1;
            uid[1] = (byte)(l1 >> 8);
            uid[2] = (byte)(l1 >> 16);
            uid[3] = (byte)(l1 >> 24);
            uid[4] = (byte)(l2 >> 16);
            uid[5] = (byte)(l2 >> 24);
            uid[6] = (byte)l2;
            uid[7] = (byte)(l2 >> 8);
        }
        else
        {
            uid[0] = (byte)(l1 >> 24);
            uid[1] = (byte)(l1 >> 16);
            uid[2] = (byte)(l1 >> 8);
            uid[3] = (byte)l1;
            uid[4] = (byte)(l2 >> 24);
            uid[5] = (byte)(l2 >> 16);
            uid[6] = (byte)(l2 >> 8);
            uid[7] = (byte)l2;
        }

        uid[8] = (byte)(l3 >> 24);
        uid[9] = (byte)(l3 >> 16);
        uid[10] = (byte)(l3 >> 8);
        uid[11] = (byte)l3;
        uid[12] = (byte)(l4 >> 24);
        uid[13] = (byte)(l4 >> 16);
        uid[14] = (byte)(l4 >> 8);
        uid[15] = (byte)l4;
        return uid;
    }
}

/// <summary>Ergebniswerte (unter Windows HRESULT-kompatibel).</summary>
internal static class Vst3Result
{
    public const int Ok = 0;
    public const int False = 1;

    public static int NoInterface => OperatingSystem.IsWindows() ? unchecked((int)0x80004002) : OperatingSystem.IsMacOS() ? unchecked((int)0x80000004) : -1;

    public static int InvalidArgument => OperatingSystem.IsWindows() ? unchecked((int)0x80070057) : OperatingSystem.IsMacOS() ? unchecked((int)0x80000003) : 2;

    public static int NotImplemented => OperatingSystem.IsWindows() ? unchecked((int)0x80004001) : OperatingSystem.IsMacOS() ? unchecked((int)0x80000001) : 3;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PFactoryInfo
{
    public fixed byte Vendor[64];
    public fixed byte Url[256];
    public fixed byte Email[128];
    public int Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PClassInfo
{
    public fixed byte Cid[16];
    public int Cardinality;
    public fixed byte Category[32];
    public fixed byte Name[64];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PClassInfo2
{
    public fixed byte Cid[16];
    public int Cardinality;
    public fixed byte Category[32];
    public fixed byte Name[64];
    public uint ClassFlags;
    public fixed byte SubCategories[128];
    public fixed byte Vendor[64];
    public fixed byte Version[64];
    public fixed byte SdkVersion[64];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct BusInfo
{
    public int MediaType;
    public int Direction;
    public int ChannelCount;
    public fixed char Name[128];
    public int BusType;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ParameterInfo
{
    public uint Id;
    public fixed char Title[128];
    public fixed char ShortTitle[128];
    public fixed char Units[128];
    public int StepCount;
    public double DefaultNormalizedValue;
    public int UnitId;
    public int Flags;

    public const int CanAutomate = 1 << 0;
    public const int IsReadOnly = 1 << 1;
    public const int IsHidden = 1 << 4;
    public const int IsBypass = 1 << 16;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ProcessSetup
{
    public int ProcessMode;
    public int SymbolicSampleSize;
    public int MaxSamplesPerBlock;
    public double SampleRate;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct AudioBusBuffers
{
    public int NumChannels;
    public ulong SilenceFlags;
    public float** ChannelBuffers32;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ProcessData
{
    public int ProcessMode;
    public int SymbolicSampleSize;
    public int NumSamples;
    public int NumInputs;
    public int NumOutputs;
    public AudioBusBuffers* Inputs;
    public AudioBusBuffers* Outputs;
    public IntPtr InputParameterChanges;
    public IntPtr OutputParameterChanges;
    public IntPtr InputEvents;
    public IntPtr OutputEvents;
    public ProcessContext* Context;
}

[StructLayout(LayoutKind.Explicit, Size = 48)]
internal struct Vst3Event
{
    [FieldOffset(0)]
    public int BusIndex;
    [FieldOffset(4)]
    public int SampleOffset;
    [FieldOffset(8)]
    public double PpqPosition;
    [FieldOffset(16)]
    public ushort Flags;
    [FieldOffset(18)]
    public ushort Type;

    // NoteOnEvent
    [FieldOffset(24)]
    public short Channel;
    [FieldOffset(26)]
    public short Pitch;
    [FieldOffset(28)]
    public float OnTuning;
    [FieldOffset(32)]
    public float OnVelocity;
    [FieldOffset(36)]
    public int OnLength;
    [FieldOffset(40)]
    public int OnNoteId;

    // NoteOffEvent (Kanal und Tonhöhe wie oben)
    [FieldOffset(28)]
    public float OffVelocity;
    [FieldOffset(32)]
    public int OffNoteId;
    [FieldOffset(36)]
    public float OffTuning;

    // PolyPressureEvent (Kanal und Tonhöhe wie oben)
    [FieldOffset(28)]
    public float Pressure;
    [FieldOffset(32)]
    public int PressureNoteId;

    // NoteExpressionValueEvent
    [FieldOffset(24)]
    public uint ExpressionTypeId;
    [FieldOffset(28)]
    public int ExpressionNoteId;
    [FieldOffset(32)]
    public double ExpressionValue;

    public const ushort NoteOnType = 0;
    public const ushort NoteOffType = 1;
    public const ushort PolyPressureType = 3;
    public const ushort NoteExpressionValueType = 4;
    public const uint VolumeExpression = 0;
    public const uint PanExpression = 1;
    public const uint TuningExpression = 2;
    public const uint BrightnessExpression = 5;
}

[StructLayout(LayoutKind.Explicit, Size = 112)]
internal struct ProcessContext
{
    [FieldOffset(0)]
    public uint State;
    [FieldOffset(8)]
    public double SampleRate;
    [FieldOffset(16)]
    public long ProjectTimeSamples;
    [FieldOffset(24)]
    public long SystemTime;
    [FieldOffset(32)]
    public long ContinuousTimeSamples;
    [FieldOffset(40)]
    public double ProjectTimeMusic;
    [FieldOffset(48)]
    public double BarPositionMusic;
    [FieldOffset(72)]
    public double Tempo;
    [FieldOffset(80)]
    public int TimeSigNumerator;
    [FieldOffset(84)]
    public int TimeSigDenominator;

    public const uint Playing = 1 << 1;
    public const uint ContinuousTimeValid = 1 << 17;
    public const uint ProjectTimeMusicValid = 1 << 9;
    public const uint TempoValid = 1 << 10;
    public const uint BarPositionValid = 1 << 11;
    public const uint TimeSigValid = 1 << 13;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ViewRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

/// <summary>Aufruf von Methoden eines Plugin-Objekts über seine Vtable.</summary>
internal static unsafe class Com
{
    public static void* Method(IntPtr instance, int slot) => (*(void***)instance)[slot];

    public static IntPtr Query(IntPtr instance, byte* iid)
    {
        if (instance == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr result = IntPtr.Zero;
        int status = ((delegate* unmanaged<IntPtr, byte*, IntPtr*, int>)Method(instance, 0))(instance, iid, &result);
        return status == Vst3Result.Ok ? result : IntPtr.Zero;
    }

    public static uint AddRef(IntPtr instance) => instance == IntPtr.Zero ? 0 : ((delegate* unmanaged<IntPtr, uint>)Method(instance, 1))(instance);

    public static uint Release(IntPtr instance) => instance == IntPtr.Zero ? 0 : ((delegate* unmanaged<IntPtr, uint>)Method(instance, 2))(instance);

    // Häufige Signaturen
    public static int Call(IntPtr instance, int slot) => ((delegate* unmanaged<IntPtr, int>)Method(instance, slot))(instance);

    public static int CallPointer(IntPtr instance, int slot, IntPtr argument) => ((delegate* unmanaged<IntPtr, IntPtr, int>)Method(instance, slot))(instance, argument);

    public static int CallInt(IntPtr instance, int slot, int argument) => ((delegate* unmanaged<IntPtr, int, int>)Method(instance, slot))(instance, argument);

    public static uint CallUInt(IntPtr instance, int slot) => ((delegate* unmanaged<IntPtr, uint>)Method(instance, slot))(instance);
}

#pragma warning restore CA1051, IDE1006
