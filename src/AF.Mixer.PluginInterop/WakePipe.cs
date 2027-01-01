using Microsoft.Win32.SafeHandles;

namespace AF.Mixer.PluginInterop;

/// <summary>
/// Benannte Leitung (FIFO) als Wecker zwischen zwei Prozessen unter Linux und macOS: Ein Byte weckt, gewartet wird ohne
/// Rechenzeit. Beide Seiten halten sie zum Lesen und Schreiben offen, damit keine auf die andere warten muss.
/// </summary>
internal sealed unsafe partial class WakePipe : IDisposable
{
    private const int ReadWrite = 2;
    private const int NonBlockingLinux = 0x800;
    private const int NonBlockingMac = 0x4;
    private const int OwnerOnly = 0x180;
    private const short PollIn = 1;

    private readonly SafeFileHandle _file;
    private readonly string? _ownedPath;

    private WakePipe(SafeFileHandle file, string? ownedPath)
    {
        _file = file;
        _ownedPath = ownedPath;
    }

    /// <summary>Legt die Leitung an; null, wenn das System es nicht zulässt.</summary>
    public static WakePipe? Create(string name)
    {
        string path = pathOf(name);
        return mkfifo(path, OwnerOnly) == 0 ? openAt(path, isOwner: true) : null;
    }

    /// <summary>Öffnet eine vorhandene Leitung; null, wenn es sie nicht gibt.</summary>
    public static WakePipe? Open(string name) => openAt(pathOf(name), isOwner: false);

    /// <summary>Weckt (ohne Allokation, wartet nie).</summary>
    public void Set()
    {
        byte signal = 1;
        _ = write((int)_file.DangerousGetHandle(), &signal, 1);
    }

    /// <summary>Wartet auf das Wecken, höchstens die angegebene Zeit.</summary>
    public void Wait(int timeoutMilliseconds)
    {
        int file = (int)_file.DangerousGetHandle();
        PollDescriptor descriptor = new() { File = file, Events = PollIn };
        if (poll(&descriptor, 1, timeoutMilliseconds) > 0)
        {
            byte* drained = stackalloc byte[64];
            _ = read(file, drained, 64);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _file.Dispose();
        if (_ownedPath is not null)
        {
            File.Delete(_ownedPath);
        }
    }

    private static string pathOf(string name) => Path.Combine(Path.GetTempPath(), name + ".wake");

    private static WakePipe? openAt(string path, bool isOwner)
    {
        int file = open(path, ReadWrite | (OperatingSystem.IsMacOS() ? NonBlockingMac : NonBlockingLinux));
        return file < 0 ? null : new WakePipe(new SafeFileHandle(file, ownsHandle: true), isOwner ? path : null);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PollDescriptor
    {
        public int File;
        public short Events;
        public short ReturnedEvents;
    }

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int mkfifo(string path, uint mode);

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int open(string path, int flags);

    [LibraryImport("libc")]
    private static partial nint read(int file, byte* target, nuint count);

    [LibraryImport("libc")]
    private static partial nint write(int file, byte* source, nuint count);

    [LibraryImport("libc")]
    private static partial int poll(PollDescriptor* descriptors, nuint count, int timeoutMilliseconds);
}
