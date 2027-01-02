using System.Collections.Concurrent;

namespace AF.Mixer.Mac;

/// <summary>Rechteck in Punkten, wie Cocoa es erwartet.</summary>
/// <param name="X">Links.</param>
/// <param name="Y">Unten (Cocoa zählt von unten).</param>
/// <param name="Width">Breite.</param>
/// <param name="Height">Höhe.</param>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct CocoaRectangle(double X, double Y, double Width, double Height);

/// <summary>
/// Aufrufe der Objective-C-Laufzeit von macOS. Diese Datei gehört zu mehreren Projekten (src/Shared); sie braucht keine
/// weiteren Pakete, und unter anderen Systemen wird nichts davon berührt.
/// </summary>
internal static unsafe partial class ObjectiveC
{
    private const string Library = "/usr/lib/libobjc.A.dylib";

    private static readonly ConcurrentDictionary<string, nint> s_classes = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, nint> s_selectors = new(StringComparer.Ordinal);

    /// <summary>Adresse von <c>objc_msgSend</c>; der Aufrufer wählt die passende Signatur.</summary>
    public static nint MessageSend { get; } = NativeLibrary.GetExport(NativeLibrary.Load(Library), "objc_msgSend");

    /// <summary>Lädt ein Framework des Systems, damit seine Klassen bekannt sind.</summary>
    public static nint LoadFramework(string name) => NativeLibrary.Load("/System/Library/Frameworks/" + name + ".framework/" + name);

    /// <summary>Klasse nach Namen; 0, wenn es sie in dieser Fassung von macOS nicht gibt.</summary>
    /// <remarks>Fehlschläge merkt sie sich nicht: Das Framework kann noch geladen werden.</remarks>
    public static nint Class(string name)
    {
        if (!s_classes.TryGetValue(name, out nint found) && (found = objc_getClass(name)) != 0)
        {
            s_classes[name] = found;
        }

        return found;
    }

    /// <summary>Selektor nach Namen.</summary>
    public static nint Selector(string name) => s_selectors.GetOrAdd(name, static selectorName => sel_registerName(selectorName));

    /// <summary>Ruft eine Methode ohne Argumente.</summary>
    public static nint Send(nint receiver, string selector)
        => ((delegate* unmanaged<nint, nint, nint>)MessageSend)(receiver, Selector(selector));

    /// <summary>Ruft eine Methode mit einem Argument.</summary>
    public static nint Send(nint receiver, string selector, nint argument)
        => ((delegate* unmanaged<nint, nint, nint, nint>)MessageSend)(receiver, Selector(selector), argument);

    /// <summary>Ruft eine Methode mit zwei Argumenten.</summary>
    public static nint Send(nint receiver, string selector, nint first, nint second)
        => ((delegate* unmanaged<nint, nint, nint, nint, nint>)MessageSend)(receiver, Selector(selector), first, second);

    /// <summary>Ruft eine Methode mit drei Argumenten.</summary>
    public static nint Send(nint receiver, string selector, nint first, nint second, nint third)
        => ((delegate* unmanaged<nint, nint, nint, nint, nint, nint>)MessageSend)(receiver, Selector(selector), first, second, third);

    /// <summary>Ruft eine Methode mit einem Ja/Nein-Argument.</summary>
    public static void SendFlag(nint receiver, string selector, bool value)
        => ((delegate* unmanaged<nint, nint, byte, void>)MessageSend)(receiver, Selector(selector), value ? (byte)1 : (byte)0);

    /// <summary>Ruft eine Methode, die Ja oder Nein liefert.</summary>
    public static bool Ask(nint receiver, string selector)
        => ((delegate* unmanaged<nint, nint, byte>)MessageSend)(receiver, Selector(selector)) != 0;

    /// <summary>Ruft eine Methode mit einem Argument, die Ja oder Nein liefert.</summary>
    public static bool Ask(nint receiver, string selector, nint argument)
        => ((delegate* unmanaged<nint, nint, nint, byte>)MessageSend)(receiver, Selector(selector), argument) != 0;

    /// <summary>Lage einer Ansicht oder eines Fensters (<c>frame</c>).</summary>
    public static CocoaRectangle Frame(nint receiver)
    {
        CocoaRectangle frame;
        if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            // Große Strukturen kommen auf Intel-Rechnern über einen eigenen Weg zurück.
            ((delegate* unmanaged<CocoaRectangle*, nint, nint, void>)NativeLibrary.GetExport(NativeLibrary.Load(Library), "objc_msgSend_stret"))(&frame, receiver, Selector("frame"));
        }
        else
        {
            frame = ((delegate* unmanaged<nint, nint, CocoaRectangle>)MessageSend)(receiver, Selector("frame"));
        }

        return frame;
    }

    /// <summary>Setzt die Lage einer Ansicht.</summary>
    public static void SetFrame(nint receiver, CocoaRectangle frame)
        => ((delegate* unmanaged<nint, nint, CocoaRectangle, void>)MessageSend)(receiver, Selector("setFrame:"), frame);

    /// <summary>Legt ein Objekt mit <c>alloc</c>/<c>init</c> an.</summary>
    public static nint Create(string className) => Send(Send(Class(className), "alloc"), "init");

    /// <summary>Gibt ein Objekt frei (0 ist erlaubt).</summary>
    public static void Release(nint instance)
    {
        if (instance != 0)
        {
            _ = Send(instance, "release");
        }
    }

    /// <summary>Beschreibung eines Objekts, etwa eines NSError.</summary>
    public static string Describe(nint instance)
        => instance == 0 ? string.Empty : CoreFoundation.Text(Send(instance, "localizedDescription"));

    /// <summary>Legt eine eigene Klasse an, der danach Methoden gegeben werden.</summary>
    public static nint NewClass(string baseClass, string name) => objc_allocateClassPair(Class(baseClass), name, 0);

    /// <summary>Gibt einer neuen Klasse eine Methode.</summary>
    public static void AddMethod(nint newClass, string selector, nint implementation, string signature)
        => _ = class_addMethod(newClass, Selector(selector), implementation, signature);

    /// <summary>Macht eine neue Klasse benutzbar.</summary>
    public static void Register(nint newClass) => objc_registerClassPair(newClass);

    /// <summary>Beginnt einen Bereich, an dessen Ende zurückgegebene Objekte aufgeräumt werden.</summary>
    public static Pool NewPool() => new(objc_autoreleasePoolPush());

    /// <summary>Bereich für zurückgegebene Objekte; Ende mit Dispose.</summary>
    /// <param name="handle">Handle der Laufzeit.</param>
    public readonly ref struct Pool(nint handle)
    {
        private readonly nint _handle = handle;

        /// <summary>Räumt auf.</summary>
        public void Dispose() => objc_autoreleasePoolPop(_handle);
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_allocateClassPair(nint baseClass, string name, nuint extraBytes);

    [LibraryImport(Library)]
    private static partial void objc_registerClassPair(nint newClass);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial byte class_addMethod(nint newClass, nint selector, nint implementation, string signature);

    [LibraryImport(Library)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(Library)]
    private static partial void objc_autoreleasePoolPop(nint pool);
}

/// <summary>Texte, Pfade und Sammlungen von Core Foundation.</summary>
internal static unsafe partial class CoreFoundation
{
    private const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const uint Utf8 = 0x0800_0100;

    /// <summary>Gibt ein Objekt frei (0 ist erlaubt).</summary>
    public static void Release(nint instance)
    {
        if (instance != 0)
        {
            CFRelease(instance);
        }
    }

    /// <summary>Neuer CFString; gehört dem Aufrufer.</summary>
    public static nint NewString(string text)
    {
        fixed (char* characters = text)
        {
            return CFStringCreateWithCharacters(0, characters, text.Length);
        }
    }

    /// <summary>Text eines CFString; leer bei 0. Das Objekt bleibt beim Aufrufer.</summary>
    public static string Text(nint instance)
    {
        if (instance == 0)
        {
            return string.Empty;
        }

        int capacity = ((int)CFStringGetLength(instance) * 4) + 1;
        byte[] bytes = new byte[capacity];
        fixed (byte* target = bytes)
        {
            return CFStringGetCString(instance, target, capacity, Utf8) != 0 ? Marshal.PtrToStringUTF8((nint)target) ?? string.Empty : string.Empty;
        }
    }

    /// <summary>Wie <see cref="Text"/>, gibt das Objekt danach frei.</summary>
    public static string TakeText(nint instance)
    {
        string text = Text(instance);
        Release(instance);
        return text;
    }

    /// <summary>Neue CFURL einer Datei; gehört dem Aufrufer.</summary>
    public static nint NewFileAddress(string path, bool isDirectory = false)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(path);
        fixed (byte* characters = bytes)
        {
            return CFURLCreateFromFileSystemRepresentation(0, characters, bytes.Length, isDirectory ? (byte)1 : (byte)0);
        }
    }

    /// <summary>Neues Bundle zu einem Ordner; gehört dem Aufrufer, 0 bei ungültigem Ordner.</summary>
    public static nint NewBundle(string path)
    {
        nint address = NewFileAddress(path, isDirectory: true);
        nint bundle = CFBundleCreate(0, address);
        Release(address);
        return bundle;
    }

    /// <summary>Programmdatei eines Bundles; leer, wenn es keine hat.</summary>
    public static string ExecutablePath(nint bundle)
    {
        nint address = bundle == 0 ? 0 : CFBundleCopyExecutableURL(bundle);
        if (address == 0)
        {
            return string.Empty;
        }

        const int Capacity = 4_096;
        byte* path = stackalloc byte[Capacity];
        bool isKnown = CFURLGetFileSystemRepresentation(address, 1, path, Capacity) != 0;
        Release(address);
        return isKnown ? Marshal.PtrToStringUTF8((nint)path) ?? string.Empty : string.Empty;
    }

    [LibraryImport(Library)]
    private static partial void CFRelease(nint instance);

    [LibraryImport(Library)]
    private static partial nint CFStringCreateWithCharacters(nint allocator, char* characters, nint length);

    [LibraryImport(Library)]
    private static partial nint CFStringGetLength(nint text);

    [LibraryImport(Library)]
    private static partial byte CFStringGetCString(nint text, byte* target, nint capacity, uint encoding);

    [LibraryImport(Library)]
    private static partial nint CFURLCreateFromFileSystemRepresentation(nint allocator, byte* path, nint length, byte isDirectory);

    [LibraryImport(Library)]
    private static partial byte CFURLGetFileSystemRepresentation(nint address, byte resolvesAgainstBase, byte* path, nint capacity);

    [LibraryImport(Library)]
    private static partial nint CFBundleCreate(nint allocator, nint address);

    [LibraryImport(Library)]
    private static partial nint CFBundleCopyExecutableURL(nint bundle);
}
