using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost;

/// <summary>Daten eines Blocks für ein Plugin (Audio-Thread des Hosts).</summary>
internal unsafe ref struct ProcessRequest
{
    /// <summary>Samples.</summary>
    public int Frames;

    /// <summary>Eingang links/rechts (Effekte).</summary>
    public float* InputLeft;

    /// <summary>Eingang rechts.</summary>
    public float* InputRight;

    /// <summary>Ausgang links.</summary>
    public float* OutputLeft;

    /// <summary>Ausgang rechts.</summary>
    public float* OutputRight;

    /// <summary>Ereignisse (nach Sample sortiert).</summary>
    public ReadOnlySpan<PluginEvent> Events;

    /// <summary>Parameteränderungen (nach Sample sortiert).</summary>
    public ReadOnlySpan<PluginParameterChange> ParameterChanges;

    /// <summary>Takt.</summary>
    public PluginTransport Transport;

    /// <summary>Rückmeldungen des Plugins.</summary>
    public Span<PluginParameterChange> OutputParameterChanges;

    /// <summary>Anzahl Rückmeldungen.</summary>
    public int OutputParameterCount;
}

/// <summary>Sperre zwischen Haupt- und Audio-Thread des Hosts (Zustand laden, Aktivieren).</summary>
internal sealed class AudioGate
{
    private int _isClosed;
    private int _inside;

    /// <summary>Audio-Thread: darf gerechnet werden?</summary>
    public bool TryEnter()
    {
        if (Volatile.Read(ref _isClosed) != 0)
        {
            return false;
        }

        Interlocked.Increment(ref _inside);
        if (Volatile.Read(ref _isClosed) != 0)
        {
            Interlocked.Decrement(ref _inside);
            return false;
        }

        return true;
    }

    /// <summary>Audio-Thread: fertig.</summary>
    public void Exit() => Interlocked.Decrement(ref _inside);

    /// <summary>Hauptthread: sperren und warten, bis der Audio-Thread draußen ist.</summary>
    public void Close()
    {
        Volatile.Write(ref _isClosed, 1);
        SpinWait spinner = default;
        while (Volatile.Read(ref _inside) != 0)
        {
            spinner.SpinOnce();
        }
    }

    /// <summary>
    /// Hauptthread: sperren und höchstens so lange warten, bis der Audio-Thread draußen ist. Kommt er in der Zeit
    /// nicht heraus (das Plugin hält ihn fest), wird wieder freigegeben und false geliefert.
    /// </summary>
    public bool TryClose(int timeoutMilliseconds)
    {
        Volatile.Write(ref _isClosed, 1);
        long deadline = Environment.TickCount64 + timeoutMilliseconds;
        SpinWait spinner = default;
        while (Volatile.Read(ref _inside) != 0)
        {
            if (Environment.TickCount64 > deadline)
            {
                Volatile.Write(ref _isClosed, 0);
                return false;
            }

            spinner.SpinOnce();
        }

        return true;
    }

    /// <summary>Hauptthread: freigeben.</summary>
    public void Open() => Volatile.Write(ref _isClosed, 0);
}

/// <summary>Eine Plugin-Datei (Modul) mit ihren Klassen.</summary>
internal abstract class HostedModule : IDisposable
{
    /// <summary>Klassen der Datei (ohne Parameter; die liefert <see cref="HostedPlugin.Description"/>).</summary>
    public abstract IReadOnlyList<PluginDescription> Classes { get; }

    /// <summary>Öffnet eine Datei.</summary>
    public static HostedModule Open(PluginFormat format, string path)
        => format == PluginFormat.Clap ? new Clap.ClapModule(path) : new Vst3.Vst3Module(path);

    /// <summary>Erzeugt eine Instanz.</summary>
    public abstract HostedPlugin CreateInstance(string classId, HostThreads threads);

    /// <summary>Angaben der Klasse zu ARA (nur VST3); null, wenn sie kein ARA anbietet.</summary>
    public virtual AraFactoryInfo? ReadAraInfo(string classId) => null;

    /// <inheritdoc />
    public abstract void Dispose();
}

/// <summary>Kennungen der Threads (CLAP prüft, auf welchem Thread es aufgerufen wird).</summary>
internal sealed class HostThreads
{
    /// <summary>Haupt-/Oberflächenthread.</summary>
    public int MainThreadId { get; set; } = Environment.CurrentManagedThreadId;

    /// <summary>Audio-Thread.</summary>
    public int AudioThreadId { get; set; } = -1;
}

/// <summary>Ein geladenes Plugin. Methoden ohne Hinweis laufen im Hauptthread.</summary>
internal abstract class HostedPlugin : IDisposable
{
    /// <summary>True im Prüfmodus (--scan): keine Oberflächen erzeugen, nur Beschreibung lesen.</summary>
    public static bool IsScanning { get; set; }

    /// <summary>Sperre für Aufrufe, die nicht parallel zur Verarbeitung laufen dürfen.</summary>
    protected AudioGate Gate { get; } = new();

    /// <summary>Beschreibung mit Parametern und Latenz.</summary>
    public abstract PluginDescription Description { get; }

    /// <summary>Parameter in der Plugin-Oberfläche geändert (Kennung, Wert, 0 = Änderung, 1 = Beginn, 2 = Ende).</summary>
    public event Action<uint, double, int>? ParameterEdited;

    /// <summary>Plugin möchte seine Oberfläche in anderer Größe.</summary>
    public event Action<int, int>? EditorResizeRequested;

    /// <summary>Parameter oder Latenz haben sich geändert.</summary>
    public event Action? DescriptionChanged;

    /// <summary>Oberfläche wurde vom Plugin geschlossen.</summary>
    public event Action? EditorClosedByPlugin;

    /// <summary>Meldung des Plugins.</summary>
    public event Action<string>? Logged;

    /// <summary>Startet die Verarbeitung.</summary>
    public abstract void Activate(double sampleRate, int maximumFrames);

    /// <summary>Beendet die Verarbeitung.</summary>
    public abstract void Deactivate();

    /// <summary>Rechnet einen Block (Audio-Thread). False: gesperrt (Ausgabe bleibt still).</summary>
    public bool TryProcess(ref ProcessRequest request)
    {
        if (!Gate.TryEnter())
        {
            return false;
        }

        try
        {
            ProcessCore(ref request);
            return true;
        }
        finally
        {
            Gate.Exit();
        }
    }

    /// <summary>Zustand speichern.</summary>
    public abstract byte[] SaveState();

    /// <summary>Zustand laden.</summary>
    public abstract void LoadState(byte[] state);

    /// <summary>Wert als Text, wie das Plugin ihn anzeigt.</summary>
    public abstract string ValueToText(uint parameterId, double value);

    /// <summary>Warum die Oberfläche zuletzt nicht geöffnet werden konnte (für die Meldung in AF.MIXER).</summary>
    public string EditorError { get; protected set; } = string.Empty;

    /// <summary>Oberfläche in ein Fenster setzen (Windows: HWND).</summary>
    public abstract bool AttachEditor(IntPtr parentWindow, out int width, out int height);

    /// <summary>Fenstergröße geändert (nur bei veränderbarer Oberfläche).</summary>
    public abstract void ResizeEditor(int width, int height);

    /// <summary>Oberfläche ist veränderbar.</summary>
    public abstract bool CanResizeEditor { get; }

    /// <summary>Oberfläche lösen.</summary>
    public abstract void DetachEditor();

    /// <summary>Regelmäßige Arbeit im Hauptthread (Rückrufe, Weitergabe an den Controller).</summary>
    public abstract void Idle();

    /// <summary>Regelmäßige Arbeit im Audio-Thread, auch ohne Anfragen.</summary>
    public virtual void AudioThreadIdle()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Beim Freigeben nicht ewig auf einen Audio-Thread warten, den das Plugin festhält.
        Gate.TryClose(3_000);
        DisposeCore();
        GC.SuppressFinalize(this);
    }

    /// <summary>Rechnet einen Block.</summary>
    protected abstract void ProcessCore(ref ProcessRequest request);

    /// <summary>Gibt alles frei.</summary>
    protected abstract void DisposeCore();

    /// <summary>Meldet eine Änderung aus der Oberfläche.</summary>
    protected void RaiseParameterEdited(uint id, double value, int gesture) => ParameterEdited?.Invoke(id, value, gesture);

    /// <summary>Meldet einen Größenwunsch.</summary>
    protected void RaiseEditorResize(int width, int height) => EditorResizeRequested?.Invoke(width, height);

    /// <summary>Meldet geänderte Beschreibung.</summary>
    protected void RaiseDescriptionChanged() => DescriptionChanged?.Invoke();

    /// <summary>Meldet geschlossene Oberfläche.</summary>
    protected void RaiseEditorClosed() => EditorClosedByPlugin?.Invoke();

    /// <summary>Protokoll.</summary>
    protected void RaiseLog(string message) => Logged?.Invoke(message);
}

/// <summary>Einfache Warteschlange ohne Sperren für genau einen Schreiber und einen Leser.</summary>
internal sealed class SingleProducerQueue<T>
    where T : struct
{
    private readonly T[] _items;
    private long _head;
    private long _tail;

    public SingleProducerQueue(int capacity) => _items = new T[capacity];

    public bool TryEnqueue(in T item)
    {
        long tail = Volatile.Read(ref _tail);
        if (tail - Volatile.Read(ref _head) >= _items.Length)
        {
            return false;
        }

        _items[tail % _items.Length] = item;
        Volatile.Write(ref _tail, tail + 1);
        return true;
    }

    public bool TryDequeue(out T item)
    {
        long head = Volatile.Read(ref _head);
        if (head >= Volatile.Read(ref _tail))
        {
            item = default;
            return false;
        }

        item = _items[head % _items.Length];
        Volatile.Write(ref _head, head + 1);
        return true;
    }
}

/// <summary>Hilfen für Zeichenketten im nativen Speicher.</summary>
internal static unsafe class NativeText
{
    /// <summary>Nullterminierte UTF-8-Zeichenkette lesen.</summary>
    public static string FromUtf8(byte* text) => text == null ? string.Empty : Marshal.PtrToStringUTF8((IntPtr)text) ?? string.Empty;

    /// <summary>UTF-8 aus einem festen Puffer (bis zur ersten 0).</summary>
    public static string FromUtf8(byte* text, int capacity)
    {
        int length = 0;
        while (length < capacity && text[length] != 0)
        {
            length++;
        }

        return System.Text.Encoding.UTF8.GetString(text, length);
    }

    /// <summary>UTF-16 aus einem festen Puffer (bis zur ersten 0).</summary>
    public static string FromUtf16(char* text, int capacity)
    {
        int length = 0;
        while (length < capacity && text[length] != 0)
        {
            length++;
        }

        return new string(text, 0, length);
    }

    /// <summary>Dauerhafte nullterminierte UTF-8-Kopie (wird nie freigegeben – nur für feste Texte).</summary>
    public static byte* Permanent(string text)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        byte* pointer = (byte*)NativeMemory.AllocZeroed((nuint)bytes.Length + 1);
        bytes.CopyTo(new Span<byte>(pointer, bytes.Length));
        return pointer;
    }

    /// <summary>Schreibt UTF-16 nullterminiert in einen Puffer.</summary>
    public static void WriteUtf16(char* destination, int capacity, string text)
    {
        int length = Math.Min(text.Length, capacity - 1);
        text.AsSpan(0, length).CopyTo(new Span<char>(destination, length));
        destination[length] = '\0';
    }
}
