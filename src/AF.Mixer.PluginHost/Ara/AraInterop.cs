using System.Runtime.InteropServices;

namespace AF.Mixer.PluginHost.Ara;

#pragma warning disable CA1051, IDE1006 // Felder sind die Abbildung der C-Strukturen

// Strukturen und Konstanten der ARA-Schnittstelle (ARA_API von Celemony, ARAInterface.h, Apache-Lizenz 2.0).
// Auf x86/x64 gibt ARA die Byte-Packung 1 vor – jede Struktur hier trägt deshalb Pack = 1.

/// <summary>Konstanten der ARA-Schnittstelle.</summary>
internal static class AraConstants
{
    public const int Generation20Final = 4;

    public const int ContentTypeTempoEntries = 20;
    public const int ContentTypeBarSignatures = 21;
    public const int ContentGradeApproved = 3;

    public const int RolePlaybackRenderer = 1;
    public const int RoleEditorRenderer = 2;
    public const int RoleEditorView = 4;

    /// <summary>Bit in den Änderungs-Flags: Der Klang ist gleich geblieben (nur Noten/Timing-Angaben haben sich geändert).</summary>
    public const int UpdateSignalScopeRemainsUnchanged = 1;

    // Plätze der Funktionen in ARADocumentControllerInterface (nach structSize).
    public const int DestroyDocumentController = 0;
    public const int BeginEditing = 2;
    public const int EndEditing = 3;
    public const int NotifyModelUpdates = 4;
    public const int CreateMusicalContext = 9;
    public const int DestroyMusicalContext = 12;
    public const int CreateAudioSource = 13;
    public const int EnableAudioSourceSamplesAccess = 16;
    public const int DestroyAudioSource = 18;
    public const int CreateAudioModification = 19;
    public const int DestroyAudioModification = 23;
    public const int CreatePlaybackRegion = 24;
    public const int DestroyPlaybackRegion = 26;
    public const int CreateRegionSequence = 41;
    public const int DestroyRegionSequence = 43;
    public const int RestoreObjectsFromArchive = 45;
    public const int StoreObjectsToArchive = 46;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraInterfaceConfiguration
{
    public nuint StructSize;
    public int DesiredApiGeneration;
    public void** AssertFunctionAddress;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraDocumentControllerHostInstance
{
    public nuint StructSize;
    public IntPtr AudioAccessControllerHostRef;
    public void* AudioAccessControllerInterface;
    public IntPtr ArchivingControllerHostRef;
    public void* ArchivingControllerInterface;
    public IntPtr ContentAccessControllerHostRef;
    public void* ContentAccessControllerInterface;
    public IntPtr ModelUpdateControllerHostRef;
    public void* ModelUpdateControllerInterface;
    public IntPtr PlaybackControllerHostRef;
    public void* PlaybackControllerInterface;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraDocumentControllerInstance
{
    public nuint StructSize;
    public IntPtr DocumentControllerRef;
    public byte* DocumentControllerInterface;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraDocumentProperties
{
    public nuint StructSize;
    public byte* Name;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraMusicalContextProperties
{
    public nuint StructSize;
    public byte* Name;
    public int OrderIndex;
    public void* Color;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraRegionSequenceProperties
{
    public nuint StructSize;
    public byte* Name;
    public int OrderIndex;
    public IntPtr MusicalContextRef;
    public void* Color;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraAudioSourceProperties
{
    public nuint StructSize;
    public byte* Name;
    public byte* PersistentId;
    public long SampleCount;
    public double SampleRate;
    public int ChannelCount;
    public int Merits64BitSamples;
    public int ChannelArrangementDataType;
    public void* ChannelArrangement;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraAudioModificationProperties
{
    public nuint StructSize;
    public byte* Name;
    public byte* PersistentId;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraPlaybackRegionProperties
{
    public nuint StructSize;
    public int TransformationFlags;
    public double StartInModificationTime;
    public double DurationInModificationTime;
    public double StartInPlaybackTime;
    public double DurationInPlaybackTime;
    public IntPtr MusicalContextRef;
    public IntPtr RegionSequenceRef;
    public byte* Name;
    public void* Color;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraPlugInExtensionInstance
{
    public nuint StructSize;
    public IntPtr PlugInExtensionRef;
    public void* PlugInExtensionInterface;
    public IntPtr PlaybackRendererRef;
    public byte* PlaybackRendererInterface;
    public IntPtr EditorRendererRef;
    public byte* EditorRendererInterface;
    public IntPtr EditorViewRef;
    public byte* EditorViewInterface;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct AraViewSelection
{
    public nuint StructSize;
    public nuint PlaybackRegionRefsCount;
    public IntPtr* PlaybackRegionRefs;
    public nuint RegionSequenceRefsCount;
    public IntPtr* RegionSequenceRefs;
    public void* TimeRange;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct AraContentTempoEntry
{
    public double TimePosition;
    public double QuarterPosition;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct AraContentBarSignature
{
    public int Numerator;
    public int Denominator;
    public double Position;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct AraContentTimeRange
{
    public double Start;
    public double Duration;
}

#pragma warning restore CA1051, IDE1006

/// <summary>Größen der ARA-Strukturen in Bytes – zum Abgleich mit ARAInterface.h (Packung 1, 64 Bit).</summary>
public static class AraLayout
{
    /// <summary>Name der Struktur und ihre Größe.</summary>
    public static unsafe IReadOnlyDictionary<string, int> Sizes => new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["ARAInterfaceConfiguration"] = sizeof(AraInterfaceConfiguration),
        ["ARADocumentControllerHostInstance"] = sizeof(AraDocumentControllerHostInstance),
        ["ARADocumentControllerInstance"] = sizeof(AraDocumentControllerInstance),
        ["ARADocumentProperties"] = sizeof(AraDocumentProperties),
        ["ARAMusicalContextProperties"] = sizeof(AraMusicalContextProperties),
        ["ARARegionSequenceProperties"] = sizeof(AraRegionSequenceProperties),
        ["ARAAudioSourceProperties"] = sizeof(AraAudioSourceProperties),
        ["ARAAudioModificationProperties"] = sizeof(AraAudioModificationProperties),
        ["ARAPlaybackRegionProperties"] = sizeof(AraPlaybackRegionProperties),
        ["ARAPlugInExtensionInstance"] = sizeof(AraPlugInExtensionInstance),
        ["ARAViewSelection"] = sizeof(AraViewSelection),
        ["ARAContentTempoEntry"] = sizeof(AraContentTempoEntry),
        ["ARAContentBarSignature"] = sizeof(AraContentBarSignature),
    };
}
