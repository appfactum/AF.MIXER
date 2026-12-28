using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using AF.Mixer.Model;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>
/// Eine Plugin-Instanz in ihrem eigenen Prozess. Audio läuft über gemeinsamen Speicher mit einem Block Verzögerung
/// (der Prozess hat so einen ganzen Block Zeit); Befehle über eine Named Pipe. Stürzt der Prozess ab oder hängt er,
/// wird die Ausgabe stumm, das Ereignis <see cref="Crashed"/> gemeldet und das Plugin mit seinem letzten Zustand
/// neu gestartet (höchstens dreimal je Minute).
/// </summary>
public sealed class PluginSandbox : IDisposable
{
    // Obergrenze für das Laden. Ein abgestürzter Prozess fällt sofort auf (die Leitung bricht ab); wer noch lebt,
    // darf arbeiten: Große Plugins (WaveShell) brauchen beim ersten Mal Minuten.
    private const int StartTimeoutMilliseconds = 600_000;
    private const int RequestTimeoutMilliseconds = 5_000;
    private const int EditorTimeoutMilliseconds = 120_000;
    private const int HangTimeoutMilliseconds = 5_000;

    // Direkt nach dem Laden richten sich manche Plugins im ersten Block noch ein.
    private const int WarmUpMilliseconds = 60_000;
    private const int WarmUpHangTimeoutMilliseconds = 30_000;
    private const int MaximumRestartsPerMinute = 3;

    private readonly ConcurrentQueue<PluginParameterChange> _queuedChanges = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<ControlMessage>> _pending = new();
    private readonly Lock _lifecycleLock = new();
    private readonly ConcurrentDictionary<(uint Id, long Value), string> _valueTexts = new();
    private readonly ConcurrentDictionary<uint, byte> _valueTextRequests = new();
    private int _valueTextsArrivedQueued;
    private readonly List<long> _restartTimes = [];
    private Connection? _connection;
    private Timer? _watchdog;
    private Dictionary<uint, int> _parameterIndex = [];
    private double[] _cachedValues = [];
    private bool[] _hasCachedValue = [];
    private byte[]? _lastState;
    private int _nextRequestId;
    private long _lastHeartbeat;
    private long _lastHeartbeatChange;
    private volatile bool _isCrashed;
    private volatile bool _isDisposed;
    private int _disposeStarted;
    private Process? _startingProcess;
    private long _startedTicks;
    private double _sampleRate = 48_000;
    private int _maximumFrames = 512;
    private int _lastFrames = 1;

    /// <summary>Legt die Sandbox an (noch ohne Prozess; siehe <see cref="EnsureStarted"/>).</summary>
    public PluginSandbox(PluginDescription plugin, bool isOffline)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        Plugin = plugin;
        IsOffline = isOffline;
        BuildParameterIndex();
    }

    /// <summary>Beschreibung (nach dem Laden die des Plugins selbst).</summary>
    public PluginDescription Plugin { get; private set; }

    /// <summary>Für Export/Vorausberechnung: wartet auf jeden Block statt ihn auszulassen.</summary>
    public bool IsOffline { get; }

    /// <summary>Prozess läuft und rechnet.</summary>
    public bool IsRunning => Volatile.Read(ref _connection) is not null && !_isCrashed;

    /// <summary>Abgestürzt (Ausgabe stumm), Neustart läuft oder wurde aufgegeben.</summary>
    public bool IsCrashed => _isCrashed;

    /// <summary>Nach drei Abstürzen in einer Minute aufgegeben.</summary>
    public bool HasGivenUp { get; private set; }

    /// <summary>Letzter Fehler (Laden, Absturz).</summary>
    public string LastError { get; private set; } = string.Empty;

    /// <summary>Gesamtverzögerung: ein Block Sandbox plus Latenz des Plugins.</summary>
    public int LatencySamples => Volatile.Read(ref _connection) is Connection connection ? connection.Block.MaximumFrames + connection.Block.PluginLatency : _maximumFrames + Plugin.LatencySamples;

    /// <summary>Eigene Latenz des Plugins.</summary>
    public int PluginLatency => Volatile.Read(ref _connection)?.Block.PluginLatency ?? Plugin.LatencySamples;

    /// <summary>Rechenzeit des letzten Blocks im Verhältnis zur Blockdauer (0 … 1+).</summary>
    public double CpuLoad
    {
        get
        {
            if (Volatile.Read(ref _connection) is not Connection connection)
            {
                return 0.0;
            }

            double seconds = connection.Block.LastProcessTicks / (double)Math.Max(1, connection.Block.TicksPerSecond);
            return seconds / Math.Max(1e-6, Volatile.Read(ref _lastFrames) / _sampleRate);
        }
    }

    /// <summary>Blöcke, die nicht rechtzeitig fertig wurden.</summary>
    public long OverloadCount => Volatile.Read(ref _connection)?.Block.OverloadCount ?? 0;

    /// <summary>Parameter in der Plugin-Oberfläche geändert (Kennung, Wert, „begin“/„end“/leer). Läuft im Pipe-Thread.</summary>
    public event Action<uint, double, string>? ParameterEdited;

    /// <summary>Abgestürzt.</summary>
    public event Action? Crashed;

    /// <summary>Nach einem Absturz neu gestartet.</summary>
    public event Action? Restarted;

    /// <summary>Oberfläche geschlossen.</summary>
    public event Action? EditorClosed;

    /// <summary>Parameter oder Latenz geändert.</summary>
    public event Action? DescriptionChanged;

    /// <summary>Startet den Prozess (falls nötig neu, wenn sich Abtastrate oder Blocklänge ändern). Blockiert.</summary>
    public void EnsureStarted(double sampleRate, int maximumFrames)
    {
        lock (_lifecycleLock)
        {
            if (_isDisposed)
            {
                return;
            }

            if (Volatile.Read(ref _connection) is Connection running && Math.Abs(_sampleRate - sampleRate) < 0.5 && _maximumFrames == maximumFrames && !_isCrashed)
            {
                return;
            }

            if (Volatile.Read(ref _connection) is not null && !_isCrashed)
            {
                _lastState = RequestState() ?? _lastState;
            }

            _sampleRate = sampleRate;
            _maximumFrames = maximumFrames;
            StartLocked();
        }
    }

    /// <summary>
    /// Rechnet einen Block (Audio-Thread, ohne Allokation). Eingang wird zuerst übernommen, danach die Ausgabe
    /// geschrieben – Ein- und Ausgabe dürfen dieselben Puffer sein.
    /// </summary>
    public void Process(
        ReadOnlySpan<float> inputLeft,
        ReadOnlySpan<float> inputRight,
        Span<float> outputLeft,
        Span<float> outputRight,
        ReadOnlySpan<PluginEvent> events,
        ReadOnlySpan<PluginParameterChange> changes,
        in PluginTransport transport)
    {
        Connection? connection = Volatile.Read(ref _connection);
        int frames = Math.Min(outputLeft.Length, outputRight.Length);
        if (connection is null || _isCrashed)
        {
            outputLeft[..frames].Clear();
            outputRight[..frames].Clear();
            return;
        }

        SharedAudioBlock block = connection.Block;
        if (frames > block.MaximumFrames)
        {
            // Größere Blöcke in Stücken (kommt nur vor, wenn sich die Blocklänge ohne Prepare ändert).
            for (int offset = 0; offset < frames; offset += block.MaximumFrames)
            {
                int length = Math.Min(block.MaximumFrames, frames - offset);
                Process(inputLeft.Slice(offset, length), inputRight.Slice(offset, length), outputLeft.Slice(offset, length), outputRight.Slice(offset, length), offset == 0 ? events : [], offset == 0 ? changes : [], transport);
            }

            return;
        }

        Volatile.Write(ref _lastFrames, Math.Max(1, frames));
        long sequence = connection.NextSequence;
        long position = connection.Position;
        bool isSlotFree = block.DoneSequence >= sequence - 2;
        if (!isSlotFree && IsOffline)
        {
            long deadline = Environment.TickCount64 + 10_000;
            while (block.DoneSequence < sequence - 2 && !_isCrashed && Environment.TickCount64 < deadline)
            {
                Thread.Sleep(0);
            }

            isSlotFree = block.DoneSequence >= sequence - 2;
        }

        if (isSlotFree)
        {
            inputLeft[..Math.Min(frames, inputLeft.Length)].CopyTo(block.InputChannel(sequence, 0));
            inputRight[..Math.Min(frames, inputRight.Length)].CopyTo(block.InputChannel(sequence, 1));
            int eventCount = Math.Min(events.Length, SharedAudioBlock.MaximumEvents);
            events[..eventCount].CopyTo(block.Events(sequence));
            Span<PluginParameterChange> parameterSlots = block.ParameterChanges(sequence);
            int parameterCount = 0;
            while (parameterCount < SharedAudioBlock.MaximumParameterChanges / 2 && _queuedChanges.TryDequeue(out PluginParameterChange queued))
            {
                parameterSlots[parameterCount++] = queued;
            }

            foreach (PluginParameterChange change in changes)
            {
                if (parameterCount >= SharedAudioBlock.MaximumParameterChanges)
                {
                    _queuedChanges.Enqueue(change);
                    continue;
                }

                parameterSlots[parameterCount++] = change;
                RememberValue(change.Id, change.Value);
            }

            block.WriteSlotHeader(sequence, frames, position, eventCount, parameterCount, transport, isReset: false);
            block.RequestSequence = sequence;
            connection.Signal.Set();
            connection.NextSequence = sequence + 1;
        }
        else
        {
            block.OverloadCount++;
        }

        // Ergebnis des vorigen Blocks (eine Blocklänge zurück).
        long readStart = position - block.MaximumFrames;
        long needed = readStart + frames;
        if (block.DoneFrameEnd < needed)
        {
            // Echtzeit: höchstens ~0,3 ms drehen; offline warten, bis der Block fertig ist.
            long spinUntil = Stopwatch.GetTimestamp() + (Stopwatch.Frequency * 3 / 10_000);
            while (block.DoneFrameEnd < needed && !_isCrashed && Stopwatch.GetTimestamp() < spinUntil)
            {
                Thread.SpinWait(20);
            }

            if (IsOffline)
            {
                long deadline = Environment.TickCount64 + 10_000;
                while (block.DoneFrameEnd < needed && !_isCrashed && Environment.TickCount64 < deadline)
                {
                    Thread.Sleep(0);
                }
            }

            if (block.DoneFrameEnd < needed && readStart + frames > 0)
            {
                block.OverloadCount++;
            }
        }

        long available = block.DoneFrameEnd;
        block.ReadOutput(0, readStart, outputLeft[..frames], available);
        block.ReadOutput(1, readStart, outputRight[..frames], available);
        connection.Position = position + frames;
    }

    /// <summary>Parameterwert vormerken (beliebiger Thread); geht mit dem nächsten Block an das Plugin.</summary>
    public void QueueParameter(uint id, double value)
    {
        _queuedChanges.Enqueue(new PluginParameterChange(id, 0, value));
        RememberValue(id, value);
    }

    /// <summary>Zustand holen (UI-Thread). Null bei Fehler.</summary>
    public byte[]? GetState()
    {
        byte[]? state = IsRunning ? RequestState() : null;
        if (state is not null)
        {
            _lastState = state;
        }

        return state ?? _lastState;
    }

    /// <summary>Zustand setzen (UI-Thread); wird bei einem Neustart wiederhergestellt.</summary>
    public void SetState(byte[] state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _lastState = state;
        if (IsRunning)
        {
            Request(new ControlMessage { Command = ControlCommands.SetState, Data = Convert.ToBase64String(state) });
        }
    }

    /// <summary>
    /// Wert als Text, wie das Plugin ihn anzeigt. Wartet nie: Ist der Text noch nicht da, wird er im Hintergrund
    /// erfragt (je Parameter höchstens eine Anfrage gleichzeitig) und <see cref="ValueTextsArrived"/> meldet ihn.
    /// Bis dahin null (die Oberfläche zeigt solange die eigene Zahl).
    /// </summary>
    public string? ValueText(uint parameterId, double value)
    {
        (uint, long) key = (parameterId, (long)Math.Round(value * 10_000));
        if (_valueTexts.TryGetValue(key, out string? cached))
        {
            return cached;
        }

        if (!IsRunning || Volatile.Read(ref _connection) is not Connection connection || !_valueTextRequests.TryAdd(parameterId, 0))
        {
            return null;
        }

        _ = Task.Run(() =>
        {
            try
            {
                ControlMessage? reply = Send(connection, new ControlMessage { Command = ControlCommands.ValueText, ParameterId = parameterId, Number = value }, RequestTimeoutMilliseconds);
                if (reply is { Ok: true })
                {
                    if (_valueTexts.Count > 8_192)
                    {
                        _valueTexts.Clear();
                    }

                    _valueTexts[key] = reply.Text;
                    if (Interlocked.Exchange(ref _valueTextsArrivedQueued, 1) == 0)
                    {
                        // Gesammelt melden: viele Antworten kurz nacheinander ergeben eine Meldung.
                        _ = Task.Delay(40).ContinueWith(_ =>
                        {
                            Volatile.Write(ref _valueTextsArrivedQueued, 0);
                            ValueTextsArrived?.Invoke();
                        }, TaskScheduler.Default);
                    }
                }
            }
            finally
            {
                _valueTextRequests.TryRemove(parameterId, out _);
            }
        });
        return null;
    }

    /// <summary>Neue Werte-Texte sind da (aus einem Hintergrund-Thread).</summary>
    public event Action? ValueTextsArrived;

    /// <summary>
    /// Startet den Prozess im Hintergrund (Live-Betrieb): AF.MIXER bleibt bedienbar, bis das Plugin geladen ist
    /// klingt es still. <paramref name="whenStarted"/> läuft danach (z. B. Zustand setzen).
    /// </summary>
    public Task StartInBackground(double sampleRate, int maximumFrames, Action? whenStarted = null)
        => Task.Run(() =>
        {
            try
            {
                EnsureStarted(sampleRate, maximumFrames);
                whenStarted?.Invoke();
            }
            catch (PluginLoadException)
            {
                // Fehler steht in LastError; die Spur bleibt stumm.
            }
        });

    /// <summary>Öffnet die eigene Oberfläche des Plugins in einem Fenster.</summary>
    public bool OpenEditor(string title)
    {
        LastEditorError = string.Empty;
        if (!IsRunning)
        {
            LastEditorError = _isCrashed ? "crashed: " + LastError : _hasFailedToStart ? "could not be loaded: " + LastError : "still loading";
            return false;
        }

        // Windows lässt sonst ein Fenster eines anderen Prozesses nicht nach vorn (es bliebe hinter AF.MIXER).
        if (OperatingSystem.IsWindows() && Volatile.Read(ref _connection) is Connection connection)
        {
            try
            {
                _ = NativeMethods.AllowSetForegroundWindow(connection.Process.Id);
            }
            catch (InvalidOperationException)
            {
            }
        }

        // Großzügig warten: Manche Oberflächen bauen beim ersten Öffnen lange auf (läuft im Hintergrund).
        ControlMessage? reply = Request(new ControlMessage { Command = ControlCommands.OpenEditor, Text = title }, EditorTimeoutMilliseconds);
        LastEditorError = reply is null ? "no answer within " + (EditorTimeoutMilliseconds / 1_000).ToString(CultureInfo.InvariantCulture) + " s" : reply.Ok ? string.Empty : reply.Error;
        EditorWindowHandle = reply is { Ok: true } ? new IntPtr((long)reply.Number) : IntPtr.Zero;
        DiagnosticsLog.Write("editor " + Plugin.Name + ": " + (reply is { Ok: true } ? string.Create(CultureInfo.InvariantCulture, $"open {reply.Width}x{reply.Height}") : "failed – " + LastEditorError));
        return reply is { Ok: true };
    }

    private bool _hasFailedToStart;

    // „, Prozess beendet: access violation …“ – hilft bei der Fehlersuche.
    private static string ExitText(Process? process)
    {
        try
        {
            return process is { HasExited: true } ? ", process exited: " + PluginScanner.DescribeExitCode(process.ExitCode) : string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }

    /// <summary>Grund, warum das letzte Öffnen der Oberfläche fehlschlug (leer = geklappt).</summary>
    public string LastEditorError { get; private set; } = string.Empty;

    /// <summary>Fenster der offenen Plugin-Oberfläche (im Host-Prozess); null-Zeiger = keine offen.</summary>
    public IntPtr EditorWindowHandle { get; private set; }

    /// <summary>Schließt die Oberfläche.</summary>
    public void CloseEditor()
    {
        EditorWindowHandle = IntPtr.Zero;
        if (IsRunning)
        {
            Request(new ControlMessage { Command = ControlCommands.CloseEditor }, 1_000);
        }
    }

    /// <summary>Beendet den Prozess (zu Testzwecken: simuliert einen Absturz).</summary>
    public void KillForTest() => Volatile.Read(ref _connection)?.Process.Kill(entireProcessTree: true);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeStarted, 1) != 0)
        {
            return;
        }

        // Lädt das Plugin gerade, hält der Lader die Sperre: seinen Prozess beenden, statt auf ihn zu warten.
        _isDisposed = true;
        killStartingProcess();
        lock (_lifecycleLock)
        {
            _watchdog?.Dispose();
            Connection? connection = Interlocked.Exchange(ref _connection, null);
            if (connection is not null)
            {
                try
                {
                    connection.Channel.Send(new ControlMessage { Command = ControlCommands.Shutdown });
                }
                catch (IOException)
                {
                }

                CloseConnection(connection, waitForExit: true);
            }
        }
    }

    private void killStartingProcess()
    {
        try
        {
            Volatile.Read(ref _startingProcess)?.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    private void StartLocked()
    {
        Connection? previous = Interlocked.Exchange(ref _connection, null);
        if (previous is not null)
        {
            try
            {
                previous.Channel.Send(new ControlMessage { Command = ControlCommands.Shutdown });
            }
            catch (IOException)
            {
            }

            CloseConnection(previous, waitForExit: false);
        }

        long startTimestamp = Stopwatch.GetTimestamp();
        string name = "AFMixer.Plugin." + Guid.NewGuid().ToString("N");
        string sharedPath = Path.Combine(Path.GetTempPath(), name + ".shm");
        string signalName = WakeSignal.NewName();
        NamedPipeServerStream? pipe = null;
        SharedAudioBlock? block = null;
        WakeSignal? signal = null;
        Process? process = null;
        try
        {
            block = SharedAudioBlock.Create(sharedPath, _maximumFrames);
            signal = WakeSignal.Create(signalName);

            // Einen schon gestarteten Sandbox-Prozess nehmen (spart den Prozessstart), im Hintergrund kommt der nächste.
            (process, pipe) = PluginHostWarmPool.Take();
            Volatile.Write(ref _startingProcess, process);
            if (_isDisposed)
            {
                throw new InvalidOperationException("Plugin was removed while loading.");
            }

            double connectedMilliseconds = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

            Connection connection = new(process, pipe, new ControlChannel(pipe), block, signal);
            Thread reader = new(() => ReadMessages(connection)) { IsBackground = true, Name = "AF.MIXER plugin pipe " + Plugin.Name };
            reader.Start();
            ControlMessage? reply = Send(connection, new ControlMessage
            {
                Command = ControlCommands.Load,
                Path = Plugin.Path,
                Format = Plugin.Format,
                ClassId = Plugin.ClassId,
                Number = _sampleRate,
                Width = _maximumFrames,
                Text = sharedPath,
                Data2 = signalName,
            }, StartTimeoutMilliseconds);
            if (reply is not { Ok: true } || reply.Description is null)
            {
                throw new InvalidDataException(reply?.Error is { Length: > 0 } error ? error : "Plugin could not be loaded.");
            }

            Plugin = reply.Description;
            BuildParameterIndex();
            DiagnosticsLog.Write(string.Create(CultureInfo.InvariantCulture, $"plugin start {Plugin.Name}: host connected after {connectedMilliseconds:0} ms, loaded after {Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds:0} ms, {Plugin.Parameters.Count} parameters, editor {Plugin.HasEditor}; host: {reply.Text}"));
            if (_lastState is { Length: > 0 } state)
            {
                Send(connection, new ControlMessage { Command = ControlCommands.SetState, Data = Convert.ToBase64String(state) }, RequestTimeoutMilliseconds);
            }

            for (int index = 0; index < _cachedValues.Length; index++)
            {
                if (_hasCachedValue[index])
                {
                    _queuedChanges.Enqueue(new PluginParameterChange(Plugin.Parameters[index].Id, 0, _cachedValues[index]));
                }
            }

            _lastHeartbeat = block.Heartbeat;
            _lastHeartbeatChange = Environment.TickCount64;
            _startedTicks = _lastHeartbeatChange;
            _isCrashed = false;
            _hasFailedToStart = false;
            LastError = string.Empty;
            Volatile.Write(ref _connection, connection);
            _watchdog ??= new Timer(_ => Watch(), null, 250, 250);
            DiagnosticsLog.WriteIfSlow("plugin start " + Plugin.Name + " total", startTimestamp, 0);
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or InvalidDataException or InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException or FileNotFoundException)
        {
            LastError = exception.Message + ExitText(process);
            _hasFailedToStart = true;
            DiagnosticsLog.Write("plugin start " + Plugin.Name + " failed after " + Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms: " + exception.Message);
            try
            {
                process?.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            process?.Dispose();
            pipe?.Dispose();
            block?.Dispose();
            signal?.Dispose();
            throw new PluginLoadException(Plugin.Name + ": " + exception.Message, exception);
        }
        finally
        {
            Volatile.Write(ref _startingProcess, null);
        }
    }

    private void Watch()
    {
        if (_isDisposed || Volatile.Read(ref _connection) is not Connection connection || _isCrashed)
        {
            return;
        }

        bool hasExited;
        try
        {
            hasExited = connection.Process.HasExited;
        }
        catch (InvalidOperationException)
        {
            hasExited = true;
        }

        long heartbeat = connection.Block.Heartbeat;
        if (heartbeat != _lastHeartbeat)
        {
            _lastHeartbeat = heartbeat;
            _lastHeartbeatChange = Environment.TickCount64;
        }

        long now = Environment.TickCount64;
        int hangLimit = now - _startedTicks < WarmUpMilliseconds ? WarmUpHangTimeoutMilliseconds : HangTimeoutMilliseconds;
        bool isHanging = now - _lastHeartbeatChange > hangLimit;
        if (hasExited || isHanging)
        {
            OnCrashed(connection, hasExited ? "exited" : "not responding");
        }
    }

    private void OnCrashed(Connection connection, string reason)
    {
        lock (_lifecycleLock)
        {
            if (_isDisposed || !ReferenceEquals(Volatile.Read(ref _connection), connection) || _isCrashed)
            {
                return;
            }

            _isCrashed = true;
            EditorWindowHandle = IntPtr.Zero;
            LastError = reason;
            DiagnosticsLog.Write("plugin " + Plugin.Name + " crashed: " + reason);
        }

        Crashed?.Invoke();
        try
        {
            connection.Process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }

        long now = Environment.TickCount64;
        _restartTimes.RemoveAll(time => now - time > 60_000);
        if (IsOffline || _restartTimes.Count >= MaximumRestartsPerMinute)
        {
            HasGivenUp = true;
            return;
        }

        _restartTimes.Add(now);
        _ = Task.Run(() =>
        {
            try
            {
                lock (_lifecycleLock)
                {
                    if (_isDisposed)
                    {
                        return;
                    }

                    StartLocked();
                }

                Restarted?.Invoke();
            }
            catch (PluginLoadException)
            {
                HasGivenUp = true;
            }
        });
    }

    private byte[]? RequestState()
    {
        ControlMessage? reply = Request(new ControlMessage { Command = ControlCommands.GetState });
        return reply is { Ok: true } ? Convert.FromBase64String(reply.Data) : null;
    }

    private ControlMessage? Request(ControlMessage message, int timeoutMilliseconds = RequestTimeoutMilliseconds)
        => Volatile.Read(ref _connection) is Connection connection ? Send(connection, message, timeoutMilliseconds) : null;

    private ControlMessage? Send(Connection connection, ControlMessage message, int timeoutMilliseconds)
    {
        message.Id = Interlocked.Increment(ref _nextRequestId);
        long requestStart = Stopwatch.GetTimestamp();
        // Der Name des Schritts wird nur bei eingeschaltetem Protokoll gebildet (Anfragen kommen oft und schnell).
        using SlowStepScope slow = DiagnosticsLog.IsEnabled ? new("plugin request " + message.Command + " (" + Plugin.Name + ")", requestStart) : default;
        TaskCompletionSource<ControlMessage> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[message.Id] = completion;
        try
        {
            connection.Channel.Send(message);
            return completion.Task.Wait(timeoutMilliseconds) ? completion.Task.Result : null;
        }
        catch (IOException)
        {
            return null;
        }
        finally
        {
            _pending.TryRemove(message.Id, out _);
        }
    }

    private void ReadMessages(Connection connection)
    {
        try
        {
            while (connection.Channel.Receive() is ControlMessage message)
            {
                if (message.Id != 0 && _pending.TryGetValue(message.Id, out TaskCompletionSource<ControlMessage>? completion))
                {
                    completion.TrySetResult(message);
                    continue;
                }

                switch (message.Command)
                {
                    case ControlCommands.ParameterEdited:
                        if (message.Text.Length == 0)
                        {
                            RememberValue(message.ParameterId, message.Number);
                        }

                        ParameterEdited?.Invoke(message.ParameterId, message.Number, message.Text);
                        break;
                    case ControlCommands.EditorClosed:
                        EditorWindowHandle = IntPtr.Zero;
                        EditorClosed?.Invoke();
                        break;
                    case ControlCommands.Log:
                        DiagnosticsLog.Write("host " + Plugin.Name + ": " + message.Text);
                        break;
                    case ControlCommands.DescriptionChanged when message.Description is not null:
                        Plugin = message.Description;
                        BuildParameterIndex();
                        DescriptionChanged?.Invoke();
                        break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or System.Text.Json.JsonException or InvalidDataException)
        {
        }

        // Pipe zu: offene Anfragen sofort beenden (nicht bis zur Zeitgrenze warten); Absturz erkennt der Wächter.
        foreach (TaskCompletionSource<ControlMessage> pending in _pending.Values)
        {
            pending.TrySetResult(new ControlMessage { Ok = false, Error = "plug-in process closed the connection" + ExitText(connection.Process) });
        }
    }

    private void BuildParameterIndex()
    {
        Dictionary<uint, int> index = [];
        double[] values = new double[Plugin.Parameters.Count];
        bool[] hasValue = new bool[Plugin.Parameters.Count];
        for (int position = 0; position < Plugin.Parameters.Count; position++)
        {
            uint id = Plugin.Parameters[position].Id;
            index[id] = position;
            if (_parameterIndex.TryGetValue(id, out int previous) && previous < _hasCachedValue.Length && _hasCachedValue[previous])
            {
                values[position] = _cachedValues[previous];
                hasValue[position] = true;
            }
        }

        _cachedValues = values;
        _hasCachedValue = hasValue;
        _parameterIndex = index;
    }

    private void RememberValue(uint id, double value)
    {
        if (_parameterIndex.TryGetValue(id, out int position) && position < _cachedValues.Length)
        {
            Volatile.Write(ref _cachedValues[position], value);
            _hasCachedValue[position] = true;
        }
    }

    private static void CloseConnection(Connection connection, bool waitForExit)
    {
        _ = Task.Run(async () =>
        {
            if (waitForExit)
            {
                try
                {
                    using CancellationTokenSource timeout = new(2_000);
                    await connection.Process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            try
            {
                if (!connection.Process.HasExited)
                {
                    connection.Process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }

            // Der Audio-Thread könnte noch einen Block lang auf den Speicher zugreifen.
            await Task.Delay(500).ConfigureAwait(false);
            connection.Channel.Dispose();
            connection.Pipe.Dispose();
            connection.Block.Dispose();
            connection.Signal.Dispose();
            connection.Process.Dispose();
        });
    }

    private sealed class Connection(Process process, NamedPipeServerStream pipe, ControlChannel channel, SharedAudioBlock block, WakeSignal signal)
    {
        public Process Process { get; } = process;

        public NamedPipeServerStream Pipe { get; } = pipe;

        public ControlChannel Channel { get; } = channel;

        public SharedAudioBlock Block { get; } = block;

        public WakeSignal Signal { get; } = signal;

        public long NextSequence { get; set; } = 1;

        public long Position { get; set; }
    }
}

/// <summary>Plugin konnte nicht gestartet werden.</summary>
public sealed class PluginLoadException : Exception
{
    /// <summary>Erzeugt die Ausnahme.</summary>
    public PluginLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Erzeugt die Ausnahme.</summary>
    public PluginLoadException()
    {
    }

    /// <summary>Erzeugt die Ausnahme.</summary>
    public PluginLoadException(string message)
        : base(message)
    {
    }
}

/// <summary>Windows-Funktionen für die Sandbox.</summary>
internal static partial class NativeMethods
{
    /// <summary>Erlaubt einem Prozess, sein Fenster in den Vordergrund zu holen.</summary>
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    internal static partial bool AllowSetForegroundWindow(int processId);
}
