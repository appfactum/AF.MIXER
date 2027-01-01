using static AF.Mixer.Audio.Linux.PulseInterop;

namespace AF.Mixer.Audio.Linux;

/// <summary>Ein Wiedergabe- oder Aufnahmegerät des Tonservers.</summary>
/// <param name="Name">Kennung („alsa_output.pci-0000_00_1f.3.analog-stereo“).</param>
/// <param name="Description">Anzeigename.</param>
/// <param name="ChannelCount">Kanäle.</param>
/// <param name="SampleRate">Abtastrate des Geräts in Hz.</param>
/// <param name="SampleFormat">Zahlenformat (pa_sample_format).</param>
/// <param name="MonitorName">Bei Wiedergabegeräten: Quelle, die alles mithört, was dort läuft.</param>
/// <param name="IsMonitor">Bei Aufnahmegeräten: hört nur ein Wiedergabegerät mit.</param>
/// <param name="FormFactor">Bauform („headset“, „webcam“ …); leer, wenn unbekannt.</param>
/// <param name="Bus">Anschluss („usb“, „bluetooth“, „pci“); leer, wenn unbekannt.</param>
/// <param name="AlsaDevice">ALSA-Gerät dahinter („0,3“ = Karte 0, Gerät 3); leer, wenn keins.</param>
/// <param name="PortName">Aktiver Anschluss („analog-output-headphones“).</param>
/// <param name="IsPluggedIn">False, wenn am aktiven Anschluss nichts steckt.</param>
internal sealed record PulseDevice(
    string Name,
    string Description,
    int ChannelCount,
    int SampleRate,
    int SampleFormat,
    string MonitorName,
    bool IsMonitor,
    string FormFactor,
    string Bus,
    string AlsaDevice,
    string PortName,
    bool IsPluggedIn)
{
    /// <summary>Bittiefe des Geräts; 0 = unbekannt.</summary>
    public int BitsPerSample => SampleFormat switch
    {
        0 => 8,
        3 or 4 => 16,
        5 or 6 or 7 or 8 => 32,
        9 or 10 or 11 or 12 => 24,
        _ => 0,
    };

    /// <summary>True für Kopfhörer und Headsets, false für andere bekannte Bauformen, sonst null.</summary>
    public bool? IsHeadphone
        => FormFactor is "headphone" or "headset" or "hands-free" || PortName.Contains("headphone", StringComparison.OrdinalIgnoreCase) ? true
            : FormFactor.Length > 0 || PortName.Contains("speaker", StringComparison.OrdinalIgnoreCase) || PortName.Contains("lineout", StringComparison.OrdinalIgnoreCase) ? false
            : null;
}

/// <summary>Ein Programm, das gerade Ton ausgibt (ein Strom; ein Programm kann mehrere haben).</summary>
/// <param name="Index">Nummer des Stroms.</param>
/// <param name="SinkName">Wiedergabegerät.</param>
/// <param name="ProcessId">Prozess; 0, wenn unbekannt.</param>
/// <param name="ProgramName">Name des Programms.</param>
/// <param name="BinaryName">Dateiname des Programms.</param>
/// <param name="Title">Was läuft (Titel, den das Programm angibt).</param>
/// <param name="Volume">Lautstärke, linear (1 = unverändert).</param>
/// <param name="IsMuted">Stumm geschaltet.</param>
/// <param name="IsCorked">Angehalten.</param>
internal sealed record PulseProgramStream(
    uint Index,
    string SinkName,
    int ProcessId,
    string ProgramName,
    string BinaryName,
    string Title,
    float Volume,
    bool IsMuted,
    bool IsCorked);

/// <summary>
/// Verbindung zum Tonserver (PipeWire oder PulseAudio) mit eigenem Thread. Startet der Server neu, verbindet sie sich
/// beim nächsten Gebrauch wieder. Meldungen kommen in einem Thread des Pools, nie im Thread der Verbindung.
/// </summary>
internal sealed unsafe class PulseConnection : IDisposable
{
    private const int ConnectTimeoutMilliseconds = 3_000;
    private const int NotificationDelayMilliseconds = 120;

    private readonly string _purpose;
    private readonly bool _isObserving;
    private readonly GCHandle _self;
    private readonly Timer _notification;
    private readonly Lock _connectLock = new();
    private IntPtr _mainLoop;
    private IntPtr _context;
    private IReadOnlyDictionary<uint, string> _sinkNames = new Dictionary<uint, string>();
    private bool _isDisposed;

    /// <summary>Erzeugt die Verbindung, ohne sie schon aufzubauen.</summary>
    /// <param name="purpose">Zweck, steht in der Lautstärkeregelung des Systems hinter dem Programmnamen.</param>
    /// <param name="isObserving">True: meldet Änderungen an Geräten und Programmen.</param>
    public PulseConnection(string purpose, bool isObserving)
    {
        _purpose = purpose;
        _isObserving = isObserving;
        _self = GCHandle.Alloc(this, GCHandleType.Weak);
        _notification = new Timer(_ => Changed?.Invoke(this, EventArgs.Empty), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Geräte oder Programme haben sich geändert (mehrere Änderungen kurz nacheinander zusammengefasst).</summary>
    public event EventHandler? Changed;

    /// <summary>Hauptschleife der Bibliothek (für Ströme).</summary>
    internal IntPtr MainLoop => _mainLoop;

    /// <summary>Verbindung der Bibliothek (für Ströme).</summary>
    internal IntPtr Context => _context;

    /// <summary>Stellt die Verbindung her, falls sie fehlt oder abgebrochen ist.</summary>
    /// <returns>False ohne Tonserver (oder ohne dessen Bibliothek).</returns>
    public bool EnsureConnected()
    {
        lock (_connectLock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            try
            {
                if (_context != IntPtr.Zero)
                {
                    using (Hold())
                    {
                        if (pa_context_get_state(_context) == ContextReady)
                        {
                            return true;
                        }
                    }

                    disconnect();
                }

                return connect();
            }
            catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
            {
                return false;
            }
        }
    }

    /// <summary>Hält den Thread der Verbindung an, solange das Ergebnis nicht freigegeben ist.</summary>
    public MainLoopHold Hold() => new(_mainLoop);

    /// <summary>Namen von Standard-Wiedergabe- und Standard-Aufnahmegerät; leer ohne Server.</summary>
    public (string Sink, string Source) DefaultDevices()
    {
        (string Sink, string Source) result = (string.Empty, string.Empty);
        query<(string, string)>(collector => pa_context_get_server_info(_context, &onServerInfo, collector), found => result = found);
        return result;
    }

    /// <summary>Alle Wiedergabegeräte.</summary>
    public IReadOnlyList<PulseDevice> Sinks()
    {
        List<PulseDevice> sinks = [];
        query<PulseDevice>(collector => pa_context_get_sink_info_list(_context, &onSinkInfo, collector), sinks.Add);
        return sinks;
    }

    /// <summary>Alle Aufnahmegeräte, auch die mithörenden.</summary>
    public IReadOnlyList<PulseDevice> Sources()
    {
        List<PulseDevice> sources = [];
        query<PulseDevice>(collector => pa_context_get_source_info_list(_context, &onSourceInfo, collector), sources.Add);
        return sources;
    }

    /// <summary>Alle Programme, die gerade Ton ausgeben.</summary>
    public IReadOnlyList<PulseProgramStream> ProgramStreams()
    {
        Dictionary<uint, string> sinkNames = [];
        query<(uint Index, string Name)>(collector => pa_context_get_sink_info_list(_context, &onSinkName, collector), sink => sinkNames[sink.Index] = sink.Name);
        _sinkNames = sinkNames;
        List<PulseProgramStream> streams = [];
        query<PulseProgramStream>(collector => pa_context_get_sink_input_info_list(_context, &onProgramStream, collector), streams.Add);
        return streams;
    }

    /// <summary>Gibt ein Wiedergabegerät für den exklusiven Zugriff frei (true) oder dem Server zurück (false).</summary>
    public void SuspendSink(string sinkName, bool isSuspended)
        => query<int>(collector => pa_context_suspend_sink_by_name(_context, sinkName, isSuspended ? 1 : 0, &onSuccess, collector), static _ => { });

    /// <summary>Fehlertext der Verbindung.</summary>
    public string LastError() => _context == IntPtr.Zero ? "no sound server" : Text(pa_strerror(pa_context_errno(_context)));

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_connectLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            disconnect();
        }

        _notification.Dispose();
        _self.Free();
    }

    /// <summary>Text der Bibliothek; leer bei null.</summary>
    internal static string Text(IntPtr text) => Marshal.PtrToStringUTF8(text) ?? string.Empty;

    private static string text(byte* value) => Text((IntPtr)value);

    private static string property(IntPtr properties, string key) => Text(pa_proplist_gets(properties, key));

    private bool connect()
    {
        _mainLoop = pa_threaded_mainloop_new();
        IntPtr properties = pa_proplist_new();
        _ = pa_proplist_sets(properties, "application.name", "AF.MIXER");
        _ = pa_proplist_sets(properties, "application.id", "de.appfactum.afmixer");
        _ = pa_proplist_sets(properties, "application.icon_name", "af-mixer");
        _ = pa_proplist_sets(properties, "media.role", "production");
        _context = pa_context_new_with_proplist(pa_threaded_mainloop_get_api(_mainLoop), "AF.MIXER " + _purpose, properties);
        pa_proplist_free(properties);
        pa_context_set_state_callback(_context, &onContextState, GCHandle.ToIntPtr(_self));

        // Ohne PA_CONTEXT_NOFAIL: Fehlt der Server, soll der Aufruf gleich scheitern statt auf ihn zu warten.
        if (pa_context_connect(_context, IntPtr.Zero, 0, IntPtr.Zero) < 0 || pa_threaded_mainloop_start(_mainLoop) < 0)
        {
            disconnect();
            return false;
        }

        bool isReady;
        using (Hold())
        {
            isReady = waitFor(() => pa_context_get_state(_context) is ContextReady or ContextFailed or ContextTerminated) && pa_context_get_state(_context) == ContextReady;
            if (isReady && _isObserving)
            {
                pa_context_set_subscribe_callback(_context, &onChanged, GCHandle.ToIntPtr(_self));
                releaseOperation(pa_context_subscribe(_context, SubscribeSink | SubscribeSource | SubscribeSinkInput | SubscribeServer, IntPtr.Zero, IntPtr.Zero));
            }
        }

        if (!isReady)
        {
            disconnect();
        }

        return isReady;
    }

    private void disconnect()
    {
        if (_context != IntPtr.Zero)
        {
            using (Hold())
            {
                pa_context_set_state_callback(_context, null, IntPtr.Zero);
                pa_context_set_subscribe_callback(_context, null, IntPtr.Zero);
                pa_context_disconnect(_context);
                pa_context_unref(_context);
                _context = IntPtr.Zero;
            }
        }

        if (_mainLoop != IntPtr.Zero)
        {
            pa_threaded_mainloop_stop(_mainLoop);
            pa_threaded_mainloop_free(_mainLoop);
            _mainLoop = IntPtr.Zero;
        }
    }

    // Wartet auf eine Bedingung, die der Thread der Verbindung erfüllt; dafür wird die Schleife immer wieder kurz losgelassen.
    private bool waitFor(Func<bool> isDone)
    {
        long start = Stopwatch.GetTimestamp();
        while (!isDone())
        {
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= ConnectTimeoutMilliseconds)
            {
                return false;
            }

            pa_threaded_mainloop_unlock(_mainLoop);
            Thread.Sleep(1);
            pa_threaded_mainloop_lock(_mainLoop);
        }

        return true;
    }

    // Stellt eine Anfrage und sammelt die Antworten ein.
    private void query<TResult>(Func<IntPtr, IntPtr> start, Action<TResult> add)
    {
        if (!EnsureConnected())
        {
            return;
        }

        Collector<TResult> collector = new(this);
        GCHandle handle = GCHandle.Alloc(collector);
        try
        {
            using (Hold())
            {
                IntPtr operation = start(GCHandle.ToIntPtr(handle));
                if (operation == IntPtr.Zero)
                {
                    return;
                }

                _ = waitFor(() => pa_operation_get_state(operation) != OperationRunning || pa_context_get_state(_context) != ContextReady);
                releaseOperation(operation);
            }
        }
        finally
        {
            handle.Free();
        }

        foreach (TResult result in collector.Results)
        {
            add(result);
        }
    }

    private static void releaseOperation(IntPtr operation)
    {
        if (operation != IntPtr.Zero)
        {
            pa_operation_unref(operation);
        }
    }

    private static void collect<TResult>(IntPtr userData, Func<PulseConnection, TResult>? create)
    {
        if (create is not null && GCHandle.FromIntPtr(userData).Target is Collector<TResult> collector)
        {
            collector.Results.Add(create(collector.Owner));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onContextState(IntPtr context, IntPtr userData)
    {
        if (pa_context_get_state(context) is ContextFailed or ContextTerminated && GCHandle.FromIntPtr(userData).Target is PulseConnection connection)
        {
            connection._notification.Change(NotificationDelayMilliseconds, Timeout.Infinite);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onChanged(IntPtr context, int eventType, uint index, IntPtr userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is PulseConnection connection)
        {
            connection._notification.Change(NotificationDelayMilliseconds, Timeout.Infinite);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onSuccess(IntPtr context, int isSuccess, IntPtr userData) => collect(userData, _ => isSuccess);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onServerInfo(IntPtr context, ServerInfo* info, IntPtr userData)
        => collect<(string, string)>(userData, info is null ? null : _ => (text(info->DefaultSinkName), text(info->DefaultSourceName)));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onSinkInfo(IntPtr context, DeviceInfo* info, int endOfList, IntPtr userData)
        => collect<PulseDevice>(userData, info is null || endOfList != 0 ? null : _ => readDevice(info, isSource: false));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onSourceInfo(IntPtr context, DeviceInfo* info, int endOfList, IntPtr userData)
        => collect<PulseDevice>(userData, info is null || endOfList != 0 ? null : _ => readDevice(info, isSource: true));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onSinkName(IntPtr context, DeviceInfo* info, int endOfList, IntPtr userData)
        => collect<(uint, string)>(userData, info is null || endOfList != 0 ? null : _ => (info->Index, text(info->Name)));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void onProgramStream(IntPtr context, ProgramStreamInfo* info, int endOfList, IntPtr userData)
        => collect<PulseProgramStream>(userData, info is null || endOfList != 0 ? null : owner => readProgramStream(info, owner._sinkNames));

    private static PulseDevice readDevice(DeviceInfo* info, bool isSource)
    {
        string card = property(info->Properties, "alsa.card");
        string device = property(info->Properties, "alsa.device");
        return new PulseDevice(
            text(info->Name),
            text(info->Description),
            info->Specification.Channels,
            (int)info->Specification.Rate,
            info->Specification.Format,
            isSource ? string.Empty : text(info->MonitorName),
            isSource && info->MonitorIndex != InvalidIndex,
            property(info->Properties, "device.form_factor"),
            property(info->Properties, "device.bus"),
            card.Length > 0 ? card + "," + (device.Length > 0 ? device : "0") : string.Empty,
            info->ActivePort is null ? string.Empty : text(info->ActivePort->Name),
            info->ActivePort is null || info->ActivePort->Availability != PortUnavailable);
    }

    private static PulseProgramStream readProgramStream(ProgramStreamInfo* info, IReadOnlyDictionary<uint, string> sinkNames)
    {
        uint loudest = 0;
        for (int channelIndex = 0; channelIndex < info->Volume.Channels; channelIndex++)
        {
            loudest = Math.Max(loudest, info->Volume.Values[channelIndex]);
        }

        string programName = property(info->Properties, "application.name");
        string binaryName = property(info->Properties, "application.process.binary");
        return new PulseProgramStream(
            info->Index,
            sinkNames.GetValueOrDefault(info->Sink, string.Empty),
            int.TryParse(property(info->Properties, "application.process.id"), CultureInfo.InvariantCulture, out int processId) ? processId : 0,
            programName.Length > 0 ? programName : binaryName,
            binaryName,
            property(info->Properties, "media.name"),
            info->Volume.Channels == 0 ? 1f : (float)pa_sw_volume_to_linear(loudest),
            info->IsMuted != 0,
            info->IsCorked != 0);
    }

    /// <summary>Gibt den Thread der Verbindung am Ende eines using-Blocks wieder frei.</summary>
    internal readonly ref struct MainLoopHold
    {
        private readonly IntPtr _heldLoop;

        /// <summary>Hält die Schleife an (außer im Thread der Schleife selbst).</summary>
        public MainLoopHold(IntPtr mainLoop)
        {
            _heldLoop = mainLoop == IntPtr.Zero || pa_threaded_mainloop_in_thread(mainLoop) != 0 ? IntPtr.Zero : mainLoop;
            if (_heldLoop != IntPtr.Zero)
            {
                pa_threaded_mainloop_lock(_heldLoop);
            }
        }

        /// <summary>Gibt sie frei.</summary>
        public void Dispose()
        {
            if (_heldLoop != IntPtr.Zero)
            {
                pa_threaded_mainloop_unlock(_heldLoop);
            }
        }
    }

    private sealed class Collector<TResult>(PulseConnection owner)
    {
        public PulseConnection Owner { get; } = owner;

        public List<TResult> Results { get; } = [];
    }
}
