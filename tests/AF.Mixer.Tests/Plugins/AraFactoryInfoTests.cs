using System.Runtime.InteropServices;
using AF.Mixer.PluginInterop;
using Xunit;

namespace AF.Mixer.Tests.Plugins;

/// <summary>Lesen der ARA-Fabrik eines Plugins (Aufbau wie in ARAInterface.h, Byte-Packung 1).</summary>
public sealed class AraFactoryInfoTests
{
    [Fact]
    public unsafe void Factory_IsReadFieldByField()
    {
        IntPtr name = Marshal.StringToCoTaskMemUTF8("Tonwerk");
        IntPtr maker = Marshal.StringToCoTaskMemUTF8("Beispiel GmbH");
        IntPtr version = Marshal.StringToCoTaskMemUTF8("5.4.1");
        IntPtr factoryId = Marshal.StringToCoTaskMemUTF8("com.beispiel.tonwerk.factory");
        IntPtr archiveId = Marshal.StringToCoTaskMemUTF8("com.beispiel.tonwerk.archive.5");
        int* types = (int*)NativeMemory.Alloc(3 * sizeof(int));
        types[0] = 10;
        types[1] = 20;
        types[2] = 42;
        byte* factory = (byte*)NativeMemory.AllocZeroed(128);
        try
        {
            *(ulong*)factory = 128;
            *(int*)(factory + 8) = 2;
            *(int*)(factory + 12) = 6;
            *(IntPtr*)(factory + 16) = factoryId;
            *(IntPtr*)(factory + 40) = name;
            *(IntPtr*)(factory + 48) = maker;
            *(IntPtr*)(factory + 64) = version;
            *(IntPtr*)(factory + 80) = archiveId;
            *(ulong*)(factory + 104) = 3;
            *(int**)(factory + 112) = types;
            *(int*)(factory + 120) = 0b0011;

            AraFactoryInfo info = AraFactoryInfo.Read((IntPtr)factory)!;
            Assert.Equal(2, info.LowestGeneration);
            Assert.Equal(6, info.HighestGeneration);
            Assert.Equal("Tonwerk", info.PluginName);
            Assert.Equal("Beispiel GmbH", info.Manufacturer);
            Assert.Equal("5.4.1", info.Version);
            Assert.Equal("com.beispiel.tonwerk.factory", info.FactoryId);
            Assert.Equal("com.beispiel.tonwerk.archive.5", info.DocumentArchiveId);
            Assert.Equal(3, info.AnalyzableContentTypes.Count);
            Assert.Equal(42, info.AnalyzableContentTypes[2]);
            Assert.Equal(3, info.PlaybackTransformations);
            Assert.True(new PluginDescription { Ara = info }.SupportsAra);

            // Nur ARA 1: wird erkannt, gilt aber nicht als nutzbar.
            *(int*)(factory + 8) = 1;
            *(int*)(factory + 12) = 2;
            Assert.False(new PluginDescription { Ara = AraFactoryInfo.Read((IntPtr)factory) }.SupportsAra);

            // Unplausible Strukturen werden abgelehnt statt gelesen.
            *(ulong*)factory = 40;
            Assert.Null(AraFactoryInfo.Read((IntPtr)factory));
            *(ulong*)factory = 128;
            *(int*)(factory + 12) = 0;
            Assert.Null(AraFactoryInfo.Read((IntPtr)factory));
            Assert.Null(AraFactoryInfo.Read(IntPtr.Zero));
            Assert.False(new PluginDescription().SupportsAra);
        }
        finally
        {
            NativeMemory.Free(factory);
            NativeMemory.Free(types);
            Marshal.FreeCoTaskMem(name);
            Marshal.FreeCoTaskMem(maker);
            Marshal.FreeCoTaskMem(version);
            Marshal.FreeCoTaskMem(factoryId);
            Marshal.FreeCoTaskMem(archiveId);
        }
    }

    [Fact]
    public void Description_KeepsAraThroughJson()
    {
        PluginDescription description = new() { Name = "Tonwerk", Ara = new AraFactoryInfo { HighestGeneration = 4, LowestGeneration = 2, PluginName = "Tonwerk", AnalyzableContentTypes = [10] } };
        string json = System.Text.Json.JsonSerializer.Serialize(description);
        PluginDescription back = System.Text.Json.JsonSerializer.Deserialize<PluginDescription>(json)!;
        Assert.True(back.SupportsAra);
        Assert.Equal(10, back.Ara!.AnalyzableContentTypes[0]);
        Assert.False(json.Contains("SupportsAra", StringComparison.Ordinal));
    }
}
