namespace AF.Mixer.PluginHost.Vst3;

/// <summary>
/// Grundlage der Objekte, die der Host einem VST3-Plugin gibt: Je Schnittstelle ein nativer Block
/// [Vtable-Zeiger, GCHandle], der auf dieses verwaltete Objekt zeigt.
/// </summary>
internal abstract unsafe class HostComObject : IDisposable
{
    private readonly GCHandle _handle;
    private readonly List<(IntPtr Block, IntPtr Iid)> _interfaces = [];
    private int _references = 1;
    private bool _isDisposed;

    protected HostComObject() => _handle = GCHandle.Alloc(this);

    /// <summary>Zeiger der ersten Schnittstelle.</summary>
    public IntPtr Pointer => _interfaces[0].Block;

    /// <summary>Wird beim letzten Release freigegeben (vom Plugin erzeugte Nachrichten).</summary>
    protected virtual bool FreesOnLastRelease => false;

    public static T? From<T>(IntPtr self)
        where T : class => self == IntPtr.Zero ? null : GCHandle.FromIntPtr(((IntPtr*)self)[1]).Target as T;

    public int QueryInterface(byte* iid, IntPtr* result)
    {
        if (Vst3Iids.Equal(iid, Vst3Iids.FUnknown))
        {
            *result = Pointer;
            AddRef();
            return Vst3Result.Ok;
        }

        foreach ((IntPtr block, IntPtr interfaceId) in _interfaces)
        {
            if (Vst3Iids.Equal(iid, (byte*)interfaceId))
            {
                *result = block;
                AddRef();
                return Vst3Result.Ok;
            }
        }

        *result = IntPtr.Zero;
        return Vst3Result.NoInterface;
    }

    public uint AddRef() => (uint)Interlocked.Increment(ref _references);

    public uint Release()
    {
        int remaining = Interlocked.Decrement(ref _references);
        if (remaining <= 0 && FreesOnLastRelease)
        {
            Dispose();
        }

        return (uint)Math.Max(0, remaining);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        DisposeCore();
        foreach ((IntPtr block, _) in _interfaces)
        {
            NativeMemory.Free((void*)block);
        }

        _interfaces.Clear();
        _handle.Free();
        GC.SuppressFinalize(this);
    }

    protected virtual void DisposeCore()
    {
    }

    protected IntPtr AddInterface(byte* iid, void** vtable)
    {
        IntPtr* block = (IntPtr*)NativeMemory.Alloc((nuint)(2 * sizeof(IntPtr)));
        block[0] = (IntPtr)vtable;
        block[1] = GCHandle.ToIntPtr(_handle);
        _interfaces.Add(((IntPtr)block, (IntPtr)iid));
        return (IntPtr)block;
    }

    protected static void** BuildVtable(params IntPtr[] methods)
    {
        void** table = (void**)NativeMemory.Alloc((nuint)((methods.Length + 3) * sizeof(void*)));
        table[0] = (delegate* unmanaged<IntPtr, byte*, IntPtr*, int>)&QueryInterfaceThunk;
        table[1] = (delegate* unmanaged<IntPtr, uint>)&AddRefThunk;
        table[2] = (delegate* unmanaged<IntPtr, uint>)&ReleaseThunk;
        for (int index = 0; index < methods.Length; index++)
        {
            table[index + 3] = (void*)methods[index];
        }

        return table;
    }

    [UnmanagedCallersOnly]
    private static int QueryInterfaceThunk(IntPtr self, byte* iid, IntPtr* result)
        => From<HostComObject>(self)?.QueryInterface(iid, result) ?? Vst3Result.NoInterface;

    [UnmanagedCallersOnly]
    private static uint AddRefThunk(IntPtr self) => From<HostComObject>(self)?.AddRef() ?? 0;

    [UnmanagedCallersOnly]
    private static uint ReleaseThunk(IntPtr self) => From<HostComObject>(self)?.Release() ?? 0;
}

/// <summary>IHostApplication: Name des Hosts, Nachrichten und Attributlisten für das Plugin.</summary>
internal sealed unsafe class Vst3HostApplication : HostComObject
{
    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, char*, int>)&GetName,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, byte*, IntPtr*, int>)&CreateInstance);

    private static readonly void** RunLoopVtable = BuildVtable(Vst3RunLoop.Methods);

    public Vst3HostApplication()
    {
        AddInterface(Vst3Iids.HostApplication, Vtable);
        if (OperatingSystem.IsLinux())
        {
            AddInterface(Vst3Iids.RunLoop, RunLoopVtable);
        }
    }

    [UnmanagedCallersOnly]
    private static int GetName(IntPtr self, char* name)
    {
        NativeText.WriteUtf16(name, 128, "AF.MIXER");
        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int CreateInstance(IntPtr self, byte* classId, byte* interfaceId, IntPtr* result)
    {
        HostComObject? created = Vst3Iids.Equal(classId, Vst3Iids.Message) ? new Vst3Message()
            : Vst3Iids.Equal(classId, Vst3Iids.AttributeList) ? new Vst3AttributeList()
            : null;
        if (created is null)
        {
            *result = IntPtr.Zero;
            return Vst3Result.False;
        }

        int status = created.QueryInterface(interfaceId, result);
        created.Release();
        return status;
    }
}

/// <summary>IComponentHandler: Änderungen aus der Plugin-Oberfläche.</summary>
/// <summary>Merkt Fehler in Rückrufen des Plugins (statt sie durch Plugin-Code zu werfen) für die Prüfung und das Protokoll.</summary>
internal static class HostDiagnostics
{
    /// <summary>Letzter Fehler in einem Rückruf (leer = keiner).</summary>
    public static string LastCallbackError { get; private set; } = string.Empty;

    public static void Report(Exception exception)
    {
        LastCallbackError = exception.GetType().Name + ": " + exception.Message;
        Console.Error.WriteLine("callback: " + LastCallbackError);
    }
}

internal sealed unsafe class Vst3ComponentHandler : HostComObject
{
    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, uint, int>)&BeginEdit,
        (IntPtr)(delegate* unmanaged<IntPtr, uint, double, int>)&PerformEdit,
        (IntPtr)(delegate* unmanaged<IntPtr, uint, int>)&EndEdit,
        (IntPtr)(delegate* unmanaged<IntPtr, int, int>)&RestartComponent);

    public Vst3ComponentHandler() => AddInterface(Vst3Iids.ComponentHandler, Vtable);

    public Action<uint, double, int>? Edited { get; set; }

    public Action<int>? RestartRequested { get; set; }

    [UnmanagedCallersOnly]
    private static int BeginEdit(IntPtr self, uint id)
    {
        // Nie eine Ausnahme ins Plugin zurückwerfen (unter Windows liefe sie durch fremden Code).
        try
        {
            From<Vst3ComponentHandler>(self)?.Edited?.Invoke(id, double.NaN, 1);
            return Vst3Result.Ok;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            HostDiagnostics.Report(exception);
            return Vst3Result.False;
        }
    }

    [UnmanagedCallersOnly]
    private static int PerformEdit(IntPtr self, uint id, double value)
    {
        // Nie eine Ausnahme ins Plugin zurückwerfen (unter Windows liefe sie durch fremden Code).
        try
        {
            From<Vst3ComponentHandler>(self)?.Edited?.Invoke(id, value, 0);
            return Vst3Result.Ok;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            HostDiagnostics.Report(exception);
            return Vst3Result.False;
        }
    }

    [UnmanagedCallersOnly]
    private static int EndEdit(IntPtr self, uint id)
    {
        // Nie eine Ausnahme ins Plugin zurückwerfen (unter Windows liefe sie durch fremden Code).
        try
        {
            From<Vst3ComponentHandler>(self)?.Edited?.Invoke(id, double.NaN, 2);
            return Vst3Result.Ok;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            HostDiagnostics.Report(exception);
            return Vst3Result.False;
        }
    }

    [UnmanagedCallersOnly]
    private static int RestartComponent(IntPtr self, int flags)
    {
        // Nie eine Ausnahme ins Plugin zurückwerfen (unter Windows liefe sie durch fremden Code).
        try
        {
            From<Vst3ComponentHandler>(self)?.RestartRequested?.Invoke(flags);
            return Vst3Result.Ok;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            HostDiagnostics.Report(exception);
            return Vst3Result.False;
        }
    }
}

/// <summary>IParamValueQueue: Werte eines Parameters in einem Block.</summary>
internal sealed unsafe class Vst3ParamValueQueue : HostComObject
{
    private const int Capacity = 64;

    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, uint>)&GetParameterId,
        (IntPtr)(delegate* unmanaged<IntPtr, int>)&GetPointCount,
        (IntPtr)(delegate* unmanaged<IntPtr, int, int*, double*, int>)&GetPoint,
        (IntPtr)(delegate* unmanaged<IntPtr, int, double, int*, int>)&AddPoint);

    private readonly int[] _offsets = new int[Capacity];
    private readonly double[] _values = new double[Capacity];

    public Vst3ParamValueQueue() => AddInterface(Vst3Iids.ParamValueQueue, Vtable);

    public uint ParameterId { get; set; }

    public int Count { get; private set; }

    public double LastValue => Count > 0 ? _values[Count - 1] : double.NaN;

    public void Reset(uint id)
    {
        ParameterId = id;
        Count = 0;
    }

    public int Add(int offset, double value)
    {
        // Gleicher Zeitpunkt: letzten Wert ersetzen; Punkte müssen aufsteigend sein.
        if (Count > 0 && _offsets[Count - 1] >= offset)
        {
            _values[Count - 1] = value;
            return Count - 1;
        }

        if (Count >= Capacity)
        {
            _values[Count - 1] = value;
            return Count - 1;
        }

        _offsets[Count] = offset;
        _values[Count] = value;
        return Count++;
    }

    [UnmanagedCallersOnly]
    private static uint GetParameterId(IntPtr self) => From<Vst3ParamValueQueue>(self)?.ParameterId ?? 0;

    [UnmanagedCallersOnly]
    private static int GetPointCount(IntPtr self) => From<Vst3ParamValueQueue>(self)?.Count ?? 0;

    [UnmanagedCallersOnly]
    private static int GetPoint(IntPtr self, int index, int* offset, double* value)
    {
        Vst3ParamValueQueue? queue = From<Vst3ParamValueQueue>(self);
        if (queue is null || (uint)index >= (uint)queue.Count)
        {
            return Vst3Result.InvalidArgument;
        }

        *offset = queue._offsets[index];
        *value = queue._values[index];
        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int AddPoint(IntPtr self, int offset, double value, int* index)
    {
        Vst3ParamValueQueue? queue = From<Vst3ParamValueQueue>(self);
        if (queue is null)
        {
            return Vst3Result.InvalidArgument;
        }

        int added = queue.Add(offset, value);
        if (index != null)
        {
            *index = added;
        }

        return Vst3Result.Ok;
    }
}

/// <summary>IParameterChanges: alle Parameteränderungen eines Blocks (ohne Allokation im Audio-Thread).</summary>
internal sealed unsafe class Vst3ParameterChanges : HostComObject
{
    private const int Capacity = 512;

    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, int>)&GetParameterCount,
        (IntPtr)(delegate* unmanaged<IntPtr, int, IntPtr>)&GetParameterData,
        (IntPtr)(delegate* unmanaged<IntPtr, uint*, int*, IntPtr>)&AddParameterData);

    private readonly Vst3ParamValueQueue[] _queues = [.. Enumerable.Range(0, Capacity).Select(_ => new Vst3ParamValueQueue())];

    public Vst3ParameterChanges() => AddInterface(Vst3Iids.ParameterChanges, Vtable);

    public int Count { get; private set; }

    public Vst3ParamValueQueue QueueAt(int index) => _queues[index];

    public void Reset() => Count = 0;

    public void Add(uint id, int offset, double value) => FindOrAdd(id)?.Add(offset, value);

    protected override void DisposeCore()
    {
        foreach (Vst3ParamValueQueue queue in _queues)
        {
            queue.Dispose();
        }
    }

    private Vst3ParamValueQueue? FindOrAdd(uint id)
    {
        for (int index = 0; index < Count; index++)
        {
            if (_queues[index].ParameterId == id)
            {
                return _queues[index];
            }
        }

        if (Count >= Capacity)
        {
            return null;
        }

        Vst3ParamValueQueue queue = _queues[Count++];
        queue.Reset(id);
        return queue;
    }

    [UnmanagedCallersOnly]
    private static int GetParameterCount(IntPtr self) => From<Vst3ParameterChanges>(self)?.Count ?? 0;

    [UnmanagedCallersOnly]
    private static IntPtr GetParameterData(IntPtr self, int index)
    {
        Vst3ParameterChanges? changes = From<Vst3ParameterChanges>(self);
        return changes is null || (uint)index >= (uint)changes.Count ? IntPtr.Zero : changes._queues[index].Pointer;
    }

    [UnmanagedCallersOnly]
    private static IntPtr AddParameterData(IntPtr self, uint* id, int* index)
    {
        Vst3ParameterChanges? changes = From<Vst3ParameterChanges>(self);
        if (changes is null || id == null)
        {
            return IntPtr.Zero;
        }

        Vst3ParamValueQueue? queue = changes.FindOrAdd(*id);
        if (queue is null)
        {
            return IntPtr.Zero;
        }

        if (index != null)
        {
            *index = Array.IndexOf(changes._queues, queue);
        }

        return queue.Pointer;
    }
}

/// <summary>IEventList: Noten eines Blocks.</summary>
internal sealed unsafe class Vst3EventList : HostComObject
{
    private const int Capacity = 2_048;

    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, int>)&GetEventCount,
        (IntPtr)(delegate* unmanaged<IntPtr, int, Vst3Event*, int>)&GetEvent,
        (IntPtr)(delegate* unmanaged<IntPtr, Vst3Event*, int>)&AddEvent);

    private readonly Vst3Event[] _events = new Vst3Event[Capacity];

    public Vst3EventList() => AddInterface(Vst3Iids.EventList, Vtable);

    public int Count { get; private set; }

    public void Reset() => Count = 0;

    public void Add(in Vst3Event item)
    {
        if (Count < Capacity)
        {
            _events[Count++] = item;
        }
    }

    [UnmanagedCallersOnly]
    private static int GetEventCount(IntPtr self) => From<Vst3EventList>(self)?.Count ?? 0;

    [UnmanagedCallersOnly]
    private static int GetEvent(IntPtr self, int index, Vst3Event* destination)
    {
        Vst3EventList? list = From<Vst3EventList>(self);
        if (list is null || (uint)index >= (uint)list.Count)
        {
            return Vst3Result.InvalidArgument;
        }

        *destination = list._events[index];
        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int AddEvent(IntPtr self, Vst3Event* item) => Vst3Result.Ok;
}

/// <summary>IBStream über einem Speicherstrom (Zustand).</summary>
internal sealed unsafe class Vst3Stream : HostComObject
{
    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, void*, int, int*, int>)&Read,
        (IntPtr)(delegate* unmanaged<IntPtr, void*, int, int*, int>)&Write,
        (IntPtr)(delegate* unmanaged<IntPtr, long, int, long*, int>)&Seek,
        (IntPtr)(delegate* unmanaged<IntPtr, long*, int>)&Tell);

    public Vst3Stream(byte[]? content = null)
    {
        Memory = content is null ? new MemoryStream() : new MemoryStream(content, 0, content.Length, writable: false, publiclyVisible: true);
        AddInterface(Vst3Iids.BStream, Vtable);
    }

    public MemoryStream Memory { get; }

    [UnmanagedCallersOnly]
    private static int Read(IntPtr self, void* buffer, int count, int* read)
    {
        Vst3Stream? stream = From<Vst3Stream>(self);
        if (stream is null || count < 0)
        {
            return Vst3Result.InvalidArgument;
        }

        int done = stream.Memory.Read(new Span<byte>(buffer, count));
        if (read != null)
        {
            *read = done;
        }

        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int Write(IntPtr self, void* buffer, int count, int* written)
    {
        Vst3Stream? stream = From<Vst3Stream>(self);
        if (stream is null || count < 0 || !stream.Memory.CanWrite)
        {
            return Vst3Result.InvalidArgument;
        }

        stream.Memory.Write(new ReadOnlySpan<byte>(buffer, count));
        if (written != null)
        {
            *written = count;
        }

        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int Seek(IntPtr self, long position, int mode, long* result)
    {
        Vst3Stream? stream = From<Vst3Stream>(self);
        if (stream is null)
        {
            return Vst3Result.InvalidArgument;
        }

        long target = mode switch
        {
            1 => stream.Memory.Position + position,
            2 => stream.Memory.Length + position,
            _ => position,
        };
        if (target < 0)
        {
            return Vst3Result.InvalidArgument;
        }

        stream.Memory.Position = target;
        if (result != null)
        {
            *result = target;
        }

        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int Tell(IntPtr self, long* position)
    {
        Vst3Stream? stream = From<Vst3Stream>(self);
        if (stream is null || position == null)
        {
            return Vst3Result.InvalidArgument;
        }

        *position = stream.Memory.Position;
        return Vst3Result.Ok;
    }
}

/// <summary>IPlugFrame: Größenwunsch der Plugin-Oberfläche.</summary>
internal sealed unsafe class Vst3PlugFrame : HostComObject
{
    private static readonly void** Vtable = BuildVtable((IntPtr)(delegate* unmanaged<IntPtr, IntPtr, ViewRect*, int>)&ResizeView);

    private static readonly void** RunLoopVtable = BuildVtable(Vst3RunLoop.Methods);

    public Vst3PlugFrame()
    {
        AddInterface(Vst3Iids.PlugFrame, Vtable);
        if (OperatingSystem.IsLinux())
        {
            AddInterface(Vst3Iids.RunLoop, RunLoopVtable);
        }
    }

    public Action<int, int>? ResizeRequested { get; set; }

    [UnmanagedCallersOnly]
    private static int ResizeView(IntPtr self, IntPtr view, ViewRect* rect)
    {
        if (rect == null)
        {
            return Vst3Result.InvalidArgument;
        }

        From<Vst3PlugFrame>(self)?.ResizeRequested?.Invoke(rect->Right - rect->Left, rect->Bottom - rect->Top);
        return Vst3Result.Ok;
    }
}

/// <summary>IMessage (vom Plugin über IHostApplication angelegt; Austausch zwischen Prozessor und Controller).</summary>
internal sealed unsafe class Vst3Message : HostComObject
{
    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, byte*>)&GetMessageId,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, void>)&SetMessageId,
        (IntPtr)(delegate* unmanaged<IntPtr, IntPtr>)&GetAttributes);

    private readonly Vst3AttributeList _attributes = new();
    private byte* _messageId;

    public Vst3Message() => AddInterface(Vst3Iids.Message, Vtable);

    protected override bool FreesOnLastRelease => true;

    protected override void DisposeCore()
    {
        if (_messageId != null)
        {
            NativeMemory.Free(_messageId);
        }

        _attributes.Release();
    }

    [UnmanagedCallersOnly]
    private static byte* GetMessageId(IntPtr self) => From<Vst3Message>(self) is Vst3Message message ? message._messageId : null;

    [UnmanagedCallersOnly]
    private static void SetMessageId(IntPtr self, byte* id)
    {
        if (From<Vst3Message>(self) is not Vst3Message message)
        {
            return;
        }

        if (message._messageId != null)
        {
            NativeMemory.Free(message._messageId);
            message._messageId = null;
        }

        if (id != null)
        {
            int length = 0;
            while (id[length] != 0)
            {
                length++;
            }

            message._messageId = (byte*)NativeMemory.AllocZeroed((nuint)length + 1);
            Buffer.MemoryCopy(id, message._messageId, length, length);
        }
    }

    [UnmanagedCallersOnly]
    private static IntPtr GetAttributes(IntPtr self) => From<Vst3Message>(self)?._attributes.Pointer ?? IntPtr.Zero;
}

/// <summary>IAttributeList (Werte einer Nachricht).</summary>
internal sealed unsafe class Vst3AttributeList : HostComObject
{
    private static readonly void** Vtable = BuildVtable(
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, long, int>)&SetInt,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, long*, int>)&GetInt,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, double, int>)&SetFloat,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, double*, int>)&GetFloat,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, char*, int>)&SetString,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, char*, uint, int>)&GetString,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, void*, uint, int>)&SetBinary,
        (IntPtr)(delegate* unmanaged<IntPtr, byte*, void**, uint*, int>)&GetBinary);

    private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IntPtr> _binaryCopies = new(StringComparer.Ordinal);

    public Vst3AttributeList() => AddInterface(Vst3Iids.AttributeList, Vtable);

    protected override bool FreesOnLastRelease => true;

    protected override void DisposeCore()
    {
        foreach (IntPtr copy in _binaryCopies.Values)
        {
            NativeMemory.Free((void*)copy);
        }
    }

    private static string Key(byte* id) => NativeText.FromUtf8(id);

    [UnmanagedCallersOnly]
    private static int SetInt(IntPtr self, byte* id, long value) => Set(self, id, value);

    [UnmanagedCallersOnly]
    private static int GetInt(IntPtr self, byte* id, long* value)
    {
        if (From<Vst3AttributeList>(self)?._values.GetValueOrDefault(Key(id)) is long stored)
        {
            *value = stored;
            return Vst3Result.Ok;
        }

        return Vst3Result.False;
    }

    [UnmanagedCallersOnly]
    private static int SetFloat(IntPtr self, byte* id, double value) => Set(self, id, value);

    [UnmanagedCallersOnly]
    private static int GetFloat(IntPtr self, byte* id, double* value)
    {
        if (From<Vst3AttributeList>(self)?._values.GetValueOrDefault(Key(id)) is double stored)
        {
            *value = stored;
            return Vst3Result.Ok;
        }

        return Vst3Result.False;
    }

    [UnmanagedCallersOnly]
    private static int SetString(IntPtr self, byte* id, char* text)
    {
        int length = 0;
        while (text != null && text[length] != '\0')
        {
            length++;
        }

        return Set(self, id, text == null ? string.Empty : new string(text, 0, length));
    }

    [UnmanagedCallersOnly]
    private static int GetString(IntPtr self, byte* id, char* text, uint sizeInBytes)
    {
        if (From<Vst3AttributeList>(self)?._values.GetValueOrDefault(Key(id)) is string stored && sizeInBytes >= 2)
        {
            NativeText.WriteUtf16(text, (int)(sizeInBytes / 2), stored);
            return Vst3Result.Ok;
        }

        return Vst3Result.False;
    }

    [UnmanagedCallersOnly]
    private static int SetBinary(IntPtr self, byte* id, void* data, uint size)
        => Set(self, id, data == null ? Array.Empty<byte>() : new ReadOnlySpan<byte>(data, (int)size).ToArray());

    [UnmanagedCallersOnly]
    private static int GetBinary(IntPtr self, byte* id, void** data, uint* size)
    {
        Vst3AttributeList? list = From<Vst3AttributeList>(self);
        string key = Key(id);
        if (list?._values.GetValueOrDefault(key) is not byte[] stored)
        {
            return Vst3Result.False;
        }

        if (!list._binaryCopies.TryGetValue(key, out IntPtr copy))
        {
            copy = (IntPtr)NativeMemory.Alloc((nuint)Math.Max(1, stored.Length));
            stored.CopyTo(new Span<byte>((void*)copy, stored.Length));
            list._binaryCopies[key] = copy;
        }

        *data = (void*)copy;
        *size = (uint)stored.Length;
        return Vst3Result.Ok;
    }

    private static int Set(IntPtr self, byte* id, object value)
    {
        Vst3AttributeList? list = From<Vst3AttributeList>(self);
        if (list is null || id == null)
        {
            return Vst3Result.InvalidArgument;
        }

        string key = Key(id);
        list._values[key] = value;
        if (list._binaryCopies.Remove(key, out IntPtr copy))
        {
            NativeMemory.Free((void*)copy);
        }

        return Vst3Result.Ok;
    }
}
