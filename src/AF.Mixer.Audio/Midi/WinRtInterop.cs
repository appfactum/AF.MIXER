namespace AF.Mixer.Audio.Midi;

/// <summary>
/// Kleinster gemeinsamer Nenner für WinRT-Aufrufe ohne erzeugte Projektion: Zeichenketten, Klassenfabriken und
/// Methodentabellen. So braucht AF.MIXER kein Vorschau-Paket und läuft unverändert auf Windows ohne die Schnittstelle.
/// </summary>
internal static unsafe partial class WinRtInterop
{
    /// <summary>Erster Platz nach IUnknown und IInspectable.</summary>
    public const int FirstSlot = 6;

    /// <summary>IID von IAgileObject: Das Objekt darf aus jedem Thread aufgerufen werden.</summary>
    public static readonly Guid AgileObject = new("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");

    /// <summary>IID von IUnknown.</summary>
    public static readonly Guid Unknown = new("00000000-0000-0000-c000-000000000046");

    /// <summary>Holt die Schnittstelle der statischen Methoden einer WinRT-Klasse; Null, wenn es die Klasse nicht gibt.</summary>
    public static IntPtr GetStatics(string className, Guid interfaceIdentifier)
    {
        IntPtr name = CreateString(className);
        try
        {
            return RoGetActivationFactory(name, interfaceIdentifier, out IntPtr factory) >= 0 ? factory : IntPtr.Zero;
        }
        finally
        {
            _ = WindowsDeleteString(name);
        }
    }

    /// <summary>Legt ein Objekt einer WinRT-Klasse an und liefert die gewünschte Schnittstelle; Null bei Fehlern.</summary>
    public static IntPtr Activate(string className, Guid interfaceIdentifier)
    {
        IntPtr name = CreateString(className);
        try
        {
            return RoActivateInstance(name, out IntPtr instance) >= 0 ? As(instance, interfaceIdentifier) : IntPtr.Zero;
        }
        finally
        {
            _ = WindowsDeleteString(name);
        }
    }

    /// <summary>Tauscht eine Schnittstelle gegen eine andere desselben Objekts und gibt die erste frei.</summary>
    public static IntPtr As(IntPtr instance, Guid interfaceIdentifier)
    {
        IntPtr queried = Query(instance, interfaceIdentifier);
        Release(instance);
        return queried;
    }

    /// <summary>Setzt eine Eigenschaft vom Typ Zeichenkette; true bei Erfolg.</summary>
    public static bool PutString(IntPtr instance, int slot, string value)
    {
        IntPtr text = CreateString(value);
        try
        {
            return PutObject(instance, slot, text);
        }
        finally
        {
            _ = WindowsDeleteString(text);
        }
    }

    /// <summary>Setzt eine Eigenschaft mit einer Schnittstelle; true bei Erfolg.</summary>
    public static bool PutObject(IntPtr instance, int slot, IntPtr value) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Method(instance, slot))(instance, value) >= 0;

    /// <summary>Setzt ein Byte oder einen Wahrheitswert; true bei Erfolg.</summary>
    public static bool PutByte(IntPtr instance, int slot, byte value) => ((delegate* unmanaged[Stdcall]<IntPtr, byte, int>)Method(instance, slot))(instance, value) >= 0;

    /// <summary>Setzt eine Ganzzahl oder Aufzählung (32 Bit); true bei Erfolg.</summary>
    public static bool PutInt32(IntPtr instance, int slot, int value) => ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Method(instance, slot))(instance, value) >= 0;

    /// <summary>Adresse einer Methode in der Methodentabelle.</summary>
    public static void* Method(IntPtr instance, int slot) => (*(void***)instance)[slot];

    /// <summary>Gibt eine Schnittstelle frei.</summary>
    public static void Release(IntPtr instance)
    {
        if (instance != IntPtr.Zero)
        {
            Marshal.Release(instance);
        }
    }

    /// <summary>Andere Schnittstelle desselben Objekts; Null, wenn es sie nicht gibt.</summary>
    public static IntPtr Query(IntPtr instance, Guid interfaceIdentifier)
        => instance != IntPtr.Zero && Marshal.QueryInterface(instance, in interfaceIdentifier, out IntPtr queried) >= 0 ? queried : IntPtr.Zero;

    /// <summary>Ruft eine Methode ohne Parameter auf; true bei Erfolg.</summary>
    public static bool Call(IntPtr instance, int slot) => ((delegate* unmanaged[Stdcall]<IntPtr, int>)Method(instance, slot))(instance) >= 0;

    /// <summary>Liest eine Schnittstelle (Eigenschaft oder Methode ohne Parameter); Null bei Fehlern.</summary>
    public static IntPtr GetObject(IntPtr instance, int slot)
    {
        IntPtr value = IntPtr.Zero;
        return instance != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Method(instance, slot))(instance, &value) >= 0 ? value : IntPtr.Zero;
    }

    /// <summary>Liest eine Ganzzahl oder Aufzählung (32 Bit).</summary>
    public static int GetInt32(IntPtr instance, int slot)
    {
        int value = 0;
        return instance != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Method(instance, slot))(instance, &value) >= 0 ? value : 0;
    }

    /// <summary>Liest ein Byte oder einen Wahrheitswert.</summary>
    public static byte GetByte(IntPtr instance, int slot)
    {
        byte value = 0;
        return instance != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)Method(instance, slot))(instance, &value) >= 0 ? value : (byte)0;
    }

    /// <summary>Liest eine Kennung (GUID).</summary>
    public static Guid GetGuid(IntPtr instance, int slot)
    {
        Guid value = Guid.Empty;
        return instance != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, int>)Method(instance, slot))(instance, &value) >= 0 ? value : Guid.Empty;
    }

    /// <summary>Liest eine Zeichenkette.</summary>
    public static string GetString(IntPtr instance, int slot)
    {
        IntPtr text = GetObject(instance, slot);
        if (text == IntPtr.Zero)
        {
            return string.Empty;
        }

        uint length = 0;
        string value = new(WindowsGetStringRawBuffer(text, &length), 0, (int)length);
        _ = WindowsDeleteString(text);
        return value;
    }

    /// <summary>Ruft eine Methode mit einer Zeichenkette auf, die eine Schnittstelle liefert.</summary>
    public static IntPtr GetObject(IntPtr instance, int slot, string argument)
    {
        IntPtr text = CreateString(argument);
        IntPtr value = IntPtr.Zero;
        try
        {
            return ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Method(instance, slot))(instance, text, &value) >= 0 ? value : IntPtr.Zero;
        }
        finally
        {
            _ = WindowsDeleteString(text);
        }
    }

    /// <summary>Liest alle Einträge einer Liste (IVectorView); die Einträge gibt der Aufrufer frei.</summary>
    public static List<IntPtr> ReadVector(IntPtr vector)
    {
        List<IntPtr> items = [];
        if (vector == IntPtr.Zero)
        {
            return items;
        }

        int count = GetInt32(vector, FirstSlot + 1);
        for (uint index = 0; index < count; index++)
        {
            IntPtr item = IntPtr.Zero;
            if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Method(vector, FirstSlot))(vector, index, &item) >= 0 && item != IntPtr.Zero)
            {
                items.Add(item);
            }
        }

        return items;
    }

    /// <summary>Legt eine WinRT-Zeichenkette an; freigeben mit <see cref="DeleteString"/>.</summary>
    public static IntPtr CreateString(string text)
    {
        fixed (char* characters = text)
        {
            IntPtr created = IntPtr.Zero;
            Marshal.ThrowExceptionForHR(WindowsCreateString(characters, (uint)text.Length, &created));
            return created;
        }
    }

    /// <summary>Gibt eine WinRT-Zeichenkette frei.</summary>
    public static void DeleteString(IntPtr text) => _ = WindowsDeleteString(text);

    [LibraryImport("combase.dll")]
    private static partial int RoActivateInstance(IntPtr className, out IntPtr instance);

    [LibraryImport("combase.dll")]
    private static partial int RoGetActivationFactory(IntPtr className, in Guid interfaceIdentifier, out IntPtr factory);

    [LibraryImport("combase.dll")]
    private static partial int WindowsCreateString(char* source, uint length, IntPtr* created);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(IntPtr text);

    [LibraryImport("combase.dll")]
    private static partial char* WindowsGetStringRawBuffer(IntPtr text, uint* length);
}

/// <summary>
/// Ein Objekt, das Windows zurückrufen kann: Methodentabelle mit IUnknown und einer Rückrufmethode. Lebt bis zum Ende
/// des Programms, weil Windows einen Rückruf noch während des Abmeldens ausführen darf.
/// </summary>
internal sealed unsafe class NativeCallback
{
    private readonly IntPtr* _instance;

    /// <summary>Legt das Objekt an.</summary>
    /// <param name="target">Empfänger der Rückrufe.</param>
    /// <param name="identifier">IID der Rückrufschnittstelle; leer bei Ereignissen (es genügt IUnknown).</param>
    /// <param name="method">Adresse der Rückrufmethode.</param>
    public NativeCallback(object target, Guid identifier, void* method)
    {
        void** table = (void**)NativeMemory.Alloc(4, (nuint)sizeof(void*));
        table[0] = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)&QueryInterface;
        table[1] = (delegate* unmanaged[Stdcall]<IntPtr, uint>)&AddReference;
        table[2] = (delegate* unmanaged[Stdcall]<IntPtr, uint>)&AddReference;
        table[3] = method;
        Guid* stored = (Guid*)NativeMemory.Alloc((nuint)sizeof(Guid));
        *stored = identifier;
        _instance = (IntPtr*)NativeMemory.Alloc(3, (nuint)sizeof(IntPtr));
        _instance[0] = (IntPtr)table;
        _instance[1] = GCHandle.ToIntPtr(GCHandle.Alloc(target));
        _instance[2] = (IntPtr)stored;
    }

    /// <summary>Zeiger für Windows.</summary>
    public IntPtr Pointer => (IntPtr)_instance;

    /// <summary>Der Empfänger zu einem Zeiger.</summary>
    public static T Target<T>(IntPtr instance)
        where T : class
        => (T)GCHandle.FromIntPtr(((IntPtr*)instance)[1]).Target!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(IntPtr instance, Guid* identifier, IntPtr* result)
    {
        const int NoInterface = unchecked((int)0x80004002);
        if (*identifier == WinRtInterop.Unknown || *identifier == WinRtInterop.AgileObject || *identifier == *(Guid*)((IntPtr*)instance)[2])
        {
            *result = instance;
            return 0;
        }

        *result = IntPtr.Zero;
        return NoInterface;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddReference(IntPtr instance) => 1;
}
