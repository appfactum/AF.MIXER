using System.Text;

namespace AF.Mixer.Audio.Mac;

/// <summary>Adresse einer Eigenschaft: was, in welcher Richtung, für welchen Kanal.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PropertyAddress
{
    /// <summary>Eigenschaft.</summary>
    public uint Selector;

    /// <summary>Richtung oder „global“.</summary>
    public uint Scope;

    /// <summary>Kanal; 0 = ganzes Gerät.</summary>
    public uint Element;
}

/// <summary>Puffer mit einem oder mehreren Kanälen.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct AudioBuffer
{
    /// <summary>Kanäle, verschachtelt.</summary>
    public uint ChannelCount;

    /// <summary>Größe in Bytes.</summary>
    public uint ByteCount;

    /// <summary>Samples.</summary>
    public void* Data;
}

/// <summary>Kopf einer Pufferliste; die Puffer folgen direkt dahinter.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct AudioBufferList
{
    /// <summary>Anzahl der Puffer.</summary>
    public uint Count;

    /// <summary>Erster Puffer.</summary>
    public AudioBuffer First;

    /// <summary>Puffer nach Nummer.</summary>
    public static ref AudioBuffer At(AudioBufferList* list, int index) => ref (&list->First)[index];
}

/// <summary>Beschreibung eines Tonformats.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct StreamFormat
{
    /// <summary>Abtastrate.</summary>
    public double SampleRate;

    /// <summary>Kennung des Formats („lpcm“ …).</summary>
    public uint Format;

    /// <summary>Merkmale (Fließkomma, gepackt …).</summary>
    public uint Flags;

    /// <summary>Bytes je Paket.</summary>
    public uint BytesPerPacket;

    /// <summary>Frames je Paket.</summary>
    public uint FramesPerPacket;

    /// <summary>Bytes je Frame.</summary>
    public uint BytesPerFrame;

    /// <summary>Kanäle je Frame.</summary>
    public uint ChannelCount;

    /// <summary>Bits je Kanal.</summary>
    public uint BitsPerChannel;

    /// <summary>Füllung.</summary>
    public uint Reserved;

    /// <summary>32-Bit-Fließkomma, verschachtelt – so rechnet die Engine.</summary>
    public static StreamFormat Float(double sampleRate, int channelCount) => new()
    {
        SampleRate = sampleRate,
        Format = CoreAudio.Code("lpcm"),
        Flags = 1 | 8,
        BytesPerPacket = (uint)channelCount * 4,
        FramesPerPacket = 1,
        BytesPerFrame = (uint)channelCount * 4,
        ChannelCount = (uint)channelCount,
        BitsPerChannel = 32,
    };
}

/// <summary>Zugang zu Core Audio: Eigenschaften lesen, setzen und beobachten, Takt eines Geräts übernehmen.</summary>
internal static unsafe partial class CoreAudio
{
    private const string Library = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";

    /// <summary>Objekt, das für das ganze Tonsystem steht.</summary>
    public const uint SystemObject = 1;

    /// <summary>Eigenschaft ohne Richtung.</summary>
    public static readonly uint Global = Code("glob");

    /// <summary>Eingangsseite.</summary>
    public static readonly uint Input = Code("inpt");

    /// <summary>Ausgangsseite.</summary>
    public static readonly uint Output = Code("outp");

    /// <summary>Kennung aus vier Zeichen.</summary>
    public static uint Code(string characters) => ((uint)characters[0] << 24) | ((uint)characters[1] << 16) | ((uint)characters[2] << 8) | characters[3];

    /// <summary>Fehlernummer als lesbarer Text.</summary>
    public static string ErrorText(int status)
    {
        Span<char> characters = [(char)((status >> 24) & 0xFF), (char)((status >> 16) & 0xFF), (char)((status >> 8) & 0xFF), (char)(status & 0xFF)];
        foreach (char character in characters)
        {
            if (!char.IsAscii(character) || char.IsControl(character))
            {
                return "Core Audio " + status.ToString(CultureInfo.InvariantCulture);
            }
        }

        return "Core Audio " + new StringBuilder(6).Append('\'').Append(characters).Append('\'');
    }

    /// <summary>Wirft bei einem Fehler.</summary>
    /// <exception cref="InvalidOperationException">Status ungleich 0.</exception>
    public static void Check(int status, string subject)
    {
        if (status != 0)
        {
            throw new InvalidOperationException(subject + ": " + ErrorText(status));
        }
    }

    /// <summary>Liest einen einzelnen Wert; der Ersatzwert gilt, wenn das Objekt ihn nicht hat.</summary>
    public static T Read<T>(uint subject, string selector, uint scope, T fallback = default, uint element = 0)
        where T : unmanaged
    {
        PropertyAddress address = new() { Selector = Code(selector), Scope = scope, Element = element };
        T value = fallback;
        uint size = (uint)sizeof(T);
        return AudioObjectGetPropertyData(subject, &address, 0, null, &size, &value) == 0 ? value : fallback;
    }

    /// <summary>Liest eine Liste von Werten; leer, wenn es sie nicht gibt.</summary>
    public static T[] ReadList<T>(uint subject, string selector, uint scope)
        where T : unmanaged
    {
        PropertyAddress address = new() { Selector = Code(selector), Scope = scope };
        uint size = 0;
        if (AudioObjectGetPropertyDataSize(subject, &address, 0, null, &size) != 0 || size < sizeof(T))
        {
            return [];
        }

        T[] values = new T[size / sizeof(T)];
        fixed (T* target = values)
        {
            return AudioObjectGetPropertyData(subject, &address, 0, null, &size, target) == 0 ? values[..(int)(size / sizeof(T))] : [];
        }
    }

    /// <summary>Liest einen Text.</summary>
    public static string ReadText(uint subject, string selector, uint scope, uint element = 0)
        => CoreFoundation.TakeText(Read<nint>(subject, selector, scope, 0, element));

    /// <summary>Setzt einen Wert; liefert den Status.</summary>
    public static int Write<T>(uint subject, string selector, uint scope, T value)
        where T : unmanaged
    {
        PropertyAddress address = new() { Selector = Code(selector), Scope = scope };
        return AudioObjectSetPropertyData(subject, &address, 0, null, (uint)sizeof(T), &value);
    }

    /// <summary>Kanäle einer Richtung über alle Ströme des Geräts.</summary>
    public static int ChannelCount(uint device, uint scope)
    {
        byte[] bytes = ReadList<byte>(device, "slay", scope);
        if (bytes.Length < sizeof(AudioBufferList))
        {
            return 0;
        }

        int count = 0;
        fixed (byte* content = bytes)
        {
            AudioBufferList* list = (AudioBufferList*)content;
            for (int index = 0; index < list->Count; index++)
            {
                count += (int)AudioBufferList.At(list, index).ChannelCount;
            }
        }

        return count;
    }

    /// <summary>Liest eine Eigenschaft, die einen Schlüssel braucht.</summary>
    [LibraryImport(Library)]
    public static partial int AudioObjectGetPropertyData(uint subject, PropertyAddress* address, uint qualifierSize, void* qualifier, uint* size, void* value);

    [LibraryImport(Library)]
    private static partial int AudioObjectGetPropertyDataSize(uint subject, PropertyAddress* address, uint qualifierSize, void* qualifier, uint* size);

    /// <summary>Setzt eine Eigenschaft.</summary>
    [LibraryImport(Library)]
    public static partial int AudioObjectSetPropertyData(uint subject, PropertyAddress* address, uint qualifierSize, void* qualifier, uint size, void* value);

    /// <summary>Beobachtet eine Eigenschaft.</summary>
    [LibraryImport(Library)]
    public static partial int AudioObjectAddPropertyListener(uint subject, PropertyAddress* address, delegate* unmanaged<uint, uint, PropertyAddress*, nint, int> listener, nint context);

    /// <summary>Beendet das Beobachten.</summary>
    [LibraryImport(Library)]
    public static partial int AudioObjectRemovePropertyListener(uint subject, PropertyAddress* address, delegate* unmanaged<uint, uint, PropertyAddress*, nint, int> listener, nint context);

    /// <summary>Meldet eine Funktion an, die im Takt des Geräts gerufen wird.</summary>
    [LibraryImport(Library)]
    public static partial int AudioDeviceCreateIOProcID(uint device, delegate* unmanaged<uint, void*, AudioBufferList*, void*, AudioBufferList*, void*, nint, int> callback, nint context, nint* identifier);

    /// <summary>Meldet die Funktion ab.</summary>
    [LibraryImport(Library)]
    public static partial int AudioDeviceDestroyIOProcID(uint device, nint identifier);

    /// <summary>Startet den Takt.</summary>
    [LibraryImport(Library)]
    public static partial int AudioDeviceStart(uint device, nint identifier);

    /// <summary>Hält den Takt an.</summary>
    [LibraryImport(Library)]
    public static partial int AudioDeviceStop(uint device, nint identifier);

    /// <summary>Beginnt, Programme mitzuhören (ab macOS 14.2).</summary>
    [LibraryImport(Library)]
    public static partial int AudioHardwareCreateProcessTap(nint description, uint* tap);

    /// <summary>Beendet das Mithören.</summary>
    [LibraryImport(Library)]
    public static partial int AudioHardwareDestroyProcessTap(uint tap);

    /// <summary>Legt ein zusammengesetztes Gerät an.</summary>
    [LibraryImport(Library)]
    public static partial int AudioHardwareCreateAggregateDevice(nint description, uint* device);

    /// <summary>Entfernt ein zusammengesetztes Gerät.</summary>
    [LibraryImport(Library)]
    public static partial int AudioHardwareDestroyAggregateDevice(uint device);
}
