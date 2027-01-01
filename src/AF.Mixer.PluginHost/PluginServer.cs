using System.Collections.Concurrent;
using System.IO.Pipes;
using AF.Mixer.PluginHost.Editor;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost;

/// <summary>
/// Sandbox-Betrieb: verbindet sich mit AF.MIXER über eine Named Pipe, lädt das Plugin, rechnet im eigenen
/// Audio-Thread über den gemeinsamen Speicher und zeigt auf Wunsch die Oberfläche. Der Hauptthread
/// bearbeitet Befehle und Fensternachrichten.
/// </summary>
internal sealed unsafe class PluginServer : IDisposable
{
    private readonly string _pipeName;
    private readonly ConcurrentQueue<ControlMessage> _commands = new();
    private readonly AutoResetEvent _commandArrived = new(false);

    // Ausgang: Meldungen an AF.MIXER schreibt ein eigener Thread. So wartet nie ein Aufruf aus dem Plugin (oder der
    // Hauptthread mitten im Plugin) auf die Leitung.
    private readonly ConcurrentQueue<ControlMessage> _outbox = new();
    private readonly AutoResetEvent _outboxSignal = new(false);
    private long _writingSinceTicks;
    private readonly HostThreads _threads = new();
    private ControlChannel? _channel;
    private HostedModule? _module;
    private HostedPlugin? _plugin;
    private Ara.AraHostSession? _ara;
    private SharedAudioBlock? _block;
    private WakeSignal? _signal;
    private Thread? _audioThread;
    private volatile bool _isRunning = true;
    private float* _outputLeft;
    private float* _outputRight;
    private IEditorWindow? _editor;

    public PluginServer(string pipeName) => _pipeName = pipeName;

    public int Run()
    {
        // Asynchronous (überlappend) ist unter Windows Pflicht: Bei einer synchronen Pipe wartet jedes Schreiben, bis
        // das gleichzeitige Lesen des Lese-Threads fertig ist – Antworten kämen erst an, wenn AF.MIXER wieder etwas schickt.
        using NamedPipeClientStream pipe = new(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(15_000);
        _channel = new ControlChannel(pipe);
        Thread reader = new(ReadCommands) { IsBackground = true, Name = "AF.MIXER plugin control" };
        reader.Start();
        if (OperatingSystem.IsWindows())
        {
            EditorWindow.EnableDpiAwareness();
        }

        Thread sender = new(SendLoop) { IsBackground = true, Name = "AF.MIXER plugin sender" };
        sender.Start();
        HostWatch.Start(
            text => Send(new ControlMessage { Command = ControlCommands.Log, Text = text }),
            () => _isRunning,
            () =>
            {
                long since = Volatile.Read(ref _writingSinceTicks);
                return (_outbox.Count, since == 0 ? 0 : Environment.TickCount64 - since);
            });
        while (_isRunning)
        {
            HostWatch.Step("window messages (inside the plug-in's editor)");
            if (OperatingSystem.IsWindows())
            {
                EditorWindow.PumpMessages(5, _commandArrived);
            }
            else if (OperatingSystem.IsLinux())
            {
                // Wartet ein Befehl schon, nur kurz nachsehen, was Oberfläche und Zeitgeber wollen.
                HostEventLoop.Pump(_commandArrived.WaitOne(0) ? 0 : 5);
            }
            else if (OperatingSystem.IsMacOS())
            {
                CocoaEditorWindow.Pump(_commandArrived.WaitOne(0) ? 0 : 5);
            }
            else
            {
                _commandArrived.WaitOne(5);
            }

            while (_commands.TryDequeue(out ControlMessage? message))
            {
                HostWatch.Step("command " + message.Command);
                Handle(message);
            }

            HostWatch.Step("plug-in idle");
            _plugin?.Idle();
            HostWatch.Step("ARA idle (model updates)");
            _ara?.Idle();
        }

        // Letzte Antworten noch hinausschreiben.
        _outboxSignal.Set();
        sender.Join(1_000);
        return 0;
    }

    public void Dispose()
    {
        _isRunning = false;
        _audioThread?.Join(1_000);
        CloseEditor(notify: false);
        if (_ara is not null)
        {
            // Die Sitzung gibt ihre Instanz selbst frei (vor dem Dokument).
            _ara.Dispose();
            _plugin = null;
        }

        _plugin?.Dispose();
        _module?.Dispose();
        _block?.Dispose();
        _signal?.Dispose();
        if (_outputLeft != null)
        {
            NativeMemory.Free(_outputLeft);
            NativeMemory.Free(_outputRight);
        }

        _commandArrived.Dispose();
    }

    private void ReadCommands()
    {
        try
        {
            while (_channel?.Receive() is ControlMessage message)
            {
                _commands.Enqueue(message);
                _commandArrived.Set();
            }
        }
        catch (IOException)
        {
        }

        // AF.MIXER ist weg: beenden.
        _commands.Enqueue(new ControlMessage { Command = ControlCommands.Shutdown });
        _commandArrived.Set();
    }

    private void Handle(ControlMessage message)
    {
        ControlMessage reply = new() { Id = message.Id, Ok = true };
        try
        {
            switch (message.Command)
            {
                case ControlCommands.Load:
                    reply.Text = Load(message);
                    reply.Description = _plugin!.Description;
                    break;
                case ControlCommands.AraOpen:
                    reply.Text = OpenAra(message);
                    reply.Width = _ara!.IsArchiveRestored ? 1 : 0;
                    reply.Description = _plugin!.Description;
                    break;
                case ControlCommands.AraStore:
                    reply.Data = Convert.ToBase64String((_ara ?? throw new InvalidOperationException("no ARA session")).Store(out string archiveId));
                    reply.Data2 = archiveId;
                    break;
                case ControlCommands.AraRender:
                    // Die Antwort schickt der Rechen-Thread, wenn die Datei fertig ist.
                    int renderId = message.Id;
                    (_ara ?? throw new InvalidOperationException("no ARA session")).Render(
                        message.Text,
                        (isDone, error) => Send(new ControlMessage { Id = renderId, Ok = isDone, Error = error, Text = message.Text }));
                    return;
                case ControlCommands.GetState:
                    reply.Data = Convert.ToBase64String(_plugin?.SaveState() ?? []);
                    break;
                case ControlCommands.SetState:
                    _plugin?.LoadState(Convert.FromBase64String(message.Data));
                    break;
                case ControlCommands.ValueText:
                    reply.Text = _plugin?.ValueToText(message.ParameterId, message.Number) ?? string.Empty;
                    break;
                case ControlCommands.OpenEditor:
                    reply.Ok = OpenEditor(message.Text, out int width, out int height);
                    reply.Width = width;
                    reply.Height = height;
                    // Fenster-Handle: AF.MIXER dockt das Fenster an sein Instrument-Fenster an.
                    reply.Number = OperatingSystem.IsWindows() && _editor is { } openWindow ? openWindow.Handle.ToInt64() : 0;
                    if (reply.Ok)
                    {
                        _ara?.SelectRegionInEditor();
                    }

                    if (!reply.Ok)
                    {
                        reply.Error = _plugin?.EditorError is { Length: > 0 } editorError ? editorError
                            : _plugin?.Description.HasEditor == true ? "no window system" : "plug-in has no editor";
                    }
                    break;
                case ControlCommands.CloseEditor:
                    CloseEditor(notify: false);
                    break;
                case ControlCommands.EmbedEditor:
                    if (_editor is { } embedded && message.Count != 0)
                    {
                        embedded.Embed(new IntPtr(message.Count), message.Width, message.Height);
                    }
                    else
                    {
                        reply.Ok = false;
                        reply.Error = "no open editor";
                    }

                    break;
                case ControlCommands.Ping:
                    break;
                case ControlCommands.Shutdown:
                    _isRunning = false;
                    break;
                default:
                    reply.Ok = false;
                    reply.Error = "Unknown command " + message.Command;
                    break;
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            reply.Ok = false;
            reply.Error = exception.Message;
        }

        if (message.Id != 0)
        {
            Send(reply);
        }
    }

    // Lädt das Plugin; liefert die Dauer der Schritte („Modul 240 ms, Instanz 900 ms, Aktivieren 30 ms“) für die Diagnose.
    private string Load(ControlMessage message)
    {
        int maximumFrames = Math.Clamp(message.Width, 16, 8_192);
        long stepStart = Stopwatch.GetTimestamp();
        _module = HostedModule.Open(message.Format, message.Path);
        double moduleMilliseconds = Stopwatch.GetElapsedTime(stepStart).TotalMilliseconds;
        stepStart = Stopwatch.GetTimestamp();
        _plugin = _module.CreateInstance(message.ClassId, _threads);
        double instanceMilliseconds = Stopwatch.GetElapsedTime(stepStart).TotalMilliseconds;
        _plugin.ParameterEdited += (id, value, gesture) => Send(new ControlMessage
        {
            Command = ControlCommands.ParameterEdited,
            ParameterId = id,
            Number = double.IsFinite(value) ? value : 0.0,
            Text = gesture switch { 1 => "begin", 2 => "end", _ => string.Empty },
        });
        _plugin.DescriptionChanged += () =>
        {
            if (_block is not null)
            {
                _block.PluginLatency = _plugin.Description.LatencySamples;
            }

            Send(new ControlMessage { Command = ControlCommands.DescriptionChanged, Description = _plugin.Description });
        };
        _plugin.Logged += text => Send(new ControlMessage { Command = ControlCommands.Log, Text = text });
        _plugin.EditorResizeRequested += OnEditorResizeRequested;
        _plugin.EditorClosedByPlugin += () => CloseEditor(notify: true);
        stepStart = Stopwatch.GetTimestamp();
        _plugin.Activate(message.Number > 0 ? message.Number : 48_000, maximumFrames);
        double activateMilliseconds = Stopwatch.GetElapsedTime(stepStart).TotalMilliseconds;

        _block = SharedAudioBlock.Open(message.Text, maximumFrames);
        _block.PluginLatency = _plugin.Description.LatencySamples;
        _signal = WakeSignal.Open(message.Data2);
        _outputLeft = (float*)NativeMemory.AllocZeroed((nuint)(maximumFrames * sizeof(float)));
        _outputRight = (float*)NativeMemory.AllocZeroed((nuint)(maximumFrames * sizeof(float)));
        _audioThread = new Thread(AudioLoop) { IsBackground = true, Name = "AF.MIXER plugin audio", Priority = ThreadPriority.Highest };
        _audioThread.Start();
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"module {moduleMilliseconds:0} ms, instance {instanceMilliseconds:0} ms, activate {activateMilliseconds:0} ms, {_plugin.Description.Parameters.Count} raw parameters");
    }

    // Öffnet eine ARA-Sitzung: Das Plugin sieht eine ganze Aufnahme; gerechnet wird auf Anforderung in eine Datei
    // (kein gemeinsamer Audio-Speicher, kein Audio-Thread).
    private string OpenAra(ControlMessage message)
    {
        _module = HostedModule.Open(PluginFormat.Vst3, message.Path);
        _ara = new Ara.AraHostSession(
            (Vst3.Vst3Module)_module,
            new Ara.AraOpenRequest(
                message.ClassId,
                message.Text,
                message.Count,
                message.Number > 0 ? message.Number : 48_000,
                message.Name,
                message.Key,
                message.Number2,
                message.Width,
                message.Height,
                message.Data.Length > 0 ? Convert.FromBase64String(message.Data) : [],
                message.LiveSampleRate,
                Math.Clamp(message.LiveFrames, 0, 8_192)),
            _threads);
        _plugin = _ara.Plugin;
        if (message.SharedPath.Length > 0 && message.LiveFrames > 0)
        {
            // Mithören in Echtzeit: Die Instanz mit dem Editor rechnet wie ein gewöhnliches Plugin Block für Block.
            int maximumFrames = Math.Clamp(message.LiveFrames, 16, 8_192);
            _block = SharedAudioBlock.Open(message.SharedPath, maximumFrames);
            _block.PluginLatency = 0;
            _signal = WakeSignal.Open(message.Data2);
            _outputLeft = (float*)NativeMemory.AllocZeroed((nuint)(maximumFrames * sizeof(float)));
            _outputRight = (float*)NativeMemory.AllocZeroed((nuint)(maximumFrames * sizeof(float)));
            _audioThread = new Thread(AudioLoop) { IsBackground = true, Name = "AF.MIXER ARA audio", Priority = ThreadPriority.Highest };
            _audioThread.Start();
        }

        HostWatch.Note("ARA open: " + message.Text + ", real time " + (message.SharedPath.Length > 0 && message.LiveFrames > 0 ? "on" : "off"));
        _ara.Changed += () => HostWatch.Note("ARA: change reported to AF.MIXER");
        _ara.TransportRequested += (kind, seconds) => HostWatch.Note("ARA: plug-in asks for transport " + kind + " " + seconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        _ara.Logged += HostWatch.Note;
        _plugin.Logged += HostWatch.Note;
        _ara.Changed += () => Send(new ControlMessage { Command = ControlCommands.AraChanged });
        _ara.AnalysisProgress += (state, value) => Send(new ControlMessage { Command = ControlCommands.AraProgress, Width = state, Number = float.IsFinite(value) ? value : 0.0 });
        _ara.TransportRequested += (kind, seconds) => Send(new ControlMessage { Command = ControlCommands.AraTransport, Text = kind, Number = double.IsFinite(seconds) ? seconds : 0.0 });
        _ara.Logged += text => Send(new ControlMessage { Command = ControlCommands.Log, Text = text });
        _plugin.Logged += text => Send(new ControlMessage { Command = ControlCommands.Log, Text = text });
        _plugin.EditorResizeRequested += OnEditorResizeRequested;
        _plugin.EditorClosedByPlugin += () => CloseEditor(notify: true);
        return "ARA session, " + _plugin.Description.Name;
    }

    private void AudioLoop()
    {
        _threads.AudioThreadId = Environment.CurrentManagedThreadId;
        SharedAudioBlock block = _block!;
        WakeSignal signal = _signal!;
        long done = block.DoneSequence;
        while (_isRunning)
        {
            signal.Wait(() => block.RequestSequence > done || !_isRunning, 50);
            block.Heartbeat++;
            _plugin?.AudioThreadIdle();
            while (_isRunning && block.RequestSequence > done)
            {
                long sequence = done + 1;
                long start = Stopwatch.GetTimestamp();
                ProcessSlot(block, sequence);
                block.LastProcessTicks = Stopwatch.GetTimestamp() - start;
                done = sequence;
                block.DoneSequence = sequence;
            }
        }
    }

    private void ProcessSlot(SharedAudioBlock block, long sequence)
    {
        (int frames, long ringStart, int eventCount, int parameterCount, PluginTransport transport, _) = block.ReadSlotHeader(sequence);
        if (frames <= 0)
        {
            block.DoneFrameEnd = ringStart;
            return;
        }

        Span<float> left = block.InputChannel(sequence, 0);
        Span<float> right = block.InputChannel(sequence, 1);
        fixed (float* inputLeft = left)
        fixed (float* inputRight = right)
        {
            ProcessRequest request = new()
            {
                Frames = frames,
                InputLeft = inputLeft,
                InputRight = inputRight,
                OutputLeft = _outputLeft,
                OutputRight = _outputRight,
                Events = block.Events(sequence)[..eventCount],
                ParameterChanges = block.ParameterChanges(sequence)[..parameterCount],
                Transport = transport,
                OutputParameterChanges = block.OutputParameterChanges(sequence),
            };
            // Solange das Ergebnis einer ARA-Bearbeitung gerechnet wird, rechnet die Editor-Instanz nicht mit: Rechnen
            // (nicht in Echtzeit) und Echtzeit laufen nie gleichzeitig im selben Plugin.
            HostWatch.AudioInside(true);
            bool isProcessed = _plugin is not null && _ara is not { IsRendering: true } && _plugin.TryProcess(ref request);
            HostWatch.AudioInside(false);
            if (!isProcessed)
            {
                new Span<float>(_outputLeft, frames).Clear();
                new Span<float>(_outputRight, frames).Clear();
            }
        }

        block.WriteOutput(0, ringStart, new ReadOnlySpan<float>(_outputLeft, frames));
        block.WriteOutput(1, ringStart, new ReadOnlySpan<float>(_outputRight, frames));
        block.DoneFrameEnd = ringStart + frames;
    }

    private bool OpenEditor(string title, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (_plugin is null || !_plugin.Description.HasEditor)
        {
            return false;
        }

        if (_editor is { } existing)
        {
            // Schon offen: nur nach vorn holen (Größe bleibt).
            existing.BringToFront();
            return true;
        }

        if (IEditorWindow.Create(title) is not { } window)
        {
            return false;
        }

        bool isAttached;
        try
        {
            isAttached = _plugin.AttachEditor(window.Handle, out width, out height);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            window.Dispose();
            throw new InvalidOperationException("editor: " + exception.Message, exception);
        }

        if (!isAttached)
        {
            window.Dispose();
            return false;
        }

        window.SetResizable(_plugin.CanResizeEditor);
        window.CloseRequested += () => CloseEditor(notify: true);
        window.Resized += (newWidth, newHeight) => _plugin?.ResizeEditor(newWidth, newHeight);
        window.ShowWithClientSize(width, height);
        _editor = window;
        return true;
    }

    private void OnEditorResizeRequested(int width, int height)
    {
        if (_editor is { } window)
        {
            window.SetClientSize(width, height);
            _plugin?.ResizeEditor(width, height);
        }
    }

    private void CloseEditor(bool notify)
    {
        if (_editor is not { } window)
        {
            return;
        }

        _editor = null;
        _plugin?.DetachEditor();
        window.Dispose();
        if (notify)
        {
            Send(new ControlMessage { Command = ControlCommands.EditorClosed });
        }
    }

    // Reiht eine Meldung ein; geschrieben wird im Sende-Thread (wartet nie).
    private void Send(ControlMessage message)
    {
        _outbox.Enqueue(message);
        _outboxSignal.Set();
    }

    private void SendLoop()
    {
        while (_isRunning || !_outbox.IsEmpty)
        {
            if (!_outbox.TryDequeue(out ControlMessage? message))
            {
                _outboxSignal.WaitOne(50);
                continue;
            }

            try
            {
                Volatile.Write(ref _writingSinceTicks, Environment.TickCount64);
                _channel?.Send(message);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                _isRunning = false;
                return;
            }
            finally
            {
                Volatile.Write(ref _writingSinceTicks, 0);
            }
        }
    }
}
