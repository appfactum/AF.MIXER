using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using AF.Mixer.Model;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>
/// Eine ARA-Sitzung: ein Plugin (z. B. Melodyne) sieht eine ganze Aufnahme, zeigt seinen Editor und rechnet auf
/// Anforderung das Ergebnis der Bearbeitung in eine Datei. Das Plugin läuft wie alle Plugins in einem eigenen
/// Prozess; stürzt es ab, endet nur die Sitzung (<see cref="Closed"/>).
/// Die Aufnahme und das Ergebnis wandern als Dateien mit rohen Abtastwerten (float, erst links, dann rechts).
/// </summary>
public sealed class AraSession : IAraSession
{
    private const int OpenTimeoutMilliseconds = 60_000;
    private const int RequestTimeoutMilliseconds = 30_000;

    private readonly ConcurrentDictionary<int, TaskCompletionSource<ControlMessage>> _pending = new();
    private readonly Process _process;
    private readonly NamedPipeServerStream _pipe;
    private readonly ControlChannel _channel;
    private readonly string _audioPath;
    private readonly long _frames;
    private readonly SharedAudioBlock? _block;
    private readonly WakeSignal? _signal;
    private readonly string _sharedPath;
    private readonly float[] _scratchLeft;
    private readonly float[] _scratchRight;
    private long _liveSequence = 1;
    private int _liveUsers;
    private long _livePosition;
    private int _nextRequestId;
    private volatile bool _isClosed;

    private AraSession(Process process, NamedPipeServerStream pipe, string audioPath, long frames, PluginDescription plugin, SharedAudioBlock? block, WakeSignal? signal, string sharedPath)
    {
        _block = block;
        _signal = signal;
        _sharedPath = sharedPath;
        _scratchLeft = new float[block?.MaximumFrames ?? 0];
        _scratchRight = new float[block?.MaximumFrames ?? 0];
        _process = process;
        _pipe = pipe;
        _channel = new ControlChannel(pipe);
        _audioPath = audioPath;
        _frames = frames;
        Plugin = plugin;
    }

    /// <summary>Das Plugin.</summary>
    public PluginDescription Plugin { get; }

    /// <summary>True, solange der Plugin-Prozess läuft.</summary>
    public bool IsRunning => !_isClosed;

    /// <summary>False, wenn das Plugin den gespeicherten Stand nicht lesen konnte (es beginnt dann neu).</summary>
    public bool IsArchiveRestored { get; private set; } = true;

    /// <summary>Fenster-Handle des offenen Editors (0 = zu).</summary>
    public IntPtr EditorWindowHandle { get; private set; }

    /// <summary>Letzter Fehler (zum Anzeigen).</summary>
    public string LastError { get; private set; } = string.Empty;

    /// <summary>Der Klang hat sich geändert (aus einem Hintergrund-Thread).</summary>
    public event Action? Changed;

    /// <summary>Fortschritt der Analyse: 0 begonnen, 1 läuft, 2 fertig; Wert 0 … 1 (Hintergrund-Thread).</summary>
    public event Action<int, double>? AnalysisProgress;

    /// <summary>Das Plugin bittet um „start“, „stop“ oder „position“ (Sekunden in der Aufnahme).</summary>
    public event Action<string, double>? TransportRequested;

    /// <summary>Der Editor wurde vom Nutzer geschlossen.</summary>
    public event Action? EditorClosed;

    /// <summary>Die Sitzung ist zu Ende (Prozess beendet oder abgestürzt).</summary>
    public event Action? Closed;

    /// <summary>
    /// Das Plugin antwortet nicht mehr (false) oder wieder (true) – aus einem Hintergrund-Thread. Solange es nicht
    /// antwortet, hängt sein Hauptthread; AF.MIXER selbst läuft weiter.
    /// </summary>
    public event Action<bool>? ResponsivenessChanged;

    /// <summary>Öffnet eine Sitzung aus gebündelten Angaben.</summary>
    /// <param name="parameters">Angaben.</param>
    public static AraSession Open(AraOpenParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Open(
            parameters.Plugin, parameters.Left, parameters.Right, parameters.SampleRate, parameters.Name, parameters.PersistentKey,
            parameters.Tempo, parameters.TimeSignatureNumerator, parameters.TimeSignatureDenominator, parameters.Archive,
            parameters.LiveSampleRate, parameters.LiveMaximumFrames);
    }

    /// <summary>
    /// Öffnet eine Sitzung (blockiert, bis das Plugin geladen ist – im Hintergrund aufrufen).
    /// </summary>
    /// <param name="plugin">ARA-fähiges VST3-Plugin.</param>
    /// <param name="left">Linker Kanal der Aufnahme.</param>
    /// <param name="right">Rechter Kanal.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="name">Name der Aufnahme (erscheint im Plugin).</param>
    /// <param name="persistentKey">Bleibende Kennung der Aufnahme (gleich beim Wiederöffnen).</param>
    /// <param name="tempo">Tempo des Projekts.</param>
    /// <param name="timeSignatureNumerator">Zähler der Taktart.</param>
    /// <param name="timeSignatureDenominator">Nenner der Taktart.</param>
    /// <param name="archive">Stand der letzten Sitzung; leer für eine neue.</param>
    /// <param name="liveSampleRate">Abtastrate der Wiedergabe von AF.MIXER (Mithören in Echtzeit); 0 = ohne.</param>
    /// <param name="liveMaximumFrames">Größte Blocklänge der Wiedergabe; 0 = ohne Mithören.</param>
    public static AraSession Open(
        PluginDescription plugin,
        float[] left,
        float[] right,
        int sampleRate,
        string name,
        string persistentKey,
        double tempo,
        int timeSignatureNumerator,
        int timeSignatureDenominator,
        byte[] archive,
        double liveSampleRate = 0.0,
        int liveMaximumFrames = 0)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(archive);
        if (plugin.Format != PluginFormat.Vst3 || !plugin.SupportsAra)
        {
            throw new PluginLoadException(plugin.Name + ": no ARA 2 support.");
        }

        long frames = Math.Min(left.LongLength, right.LongLength);
        string audioPath = Path.Combine(Path.GetTempPath(), "AFMixer.Ara." + Guid.NewGuid().ToString("N") + ".f32");
        Process? process = null;
        NamedPipeServerStream? pipe = null;
        SharedAudioBlock? block = null;
        WakeSignal? signal = null;
        bool isLive = liveSampleRate > 0 && liveMaximumFrames > 0;
        string sharedPath = isLive ? Path.Combine(Path.GetTempPath(), "AFMixer.Ara." + Guid.NewGuid().ToString("N") + ".shm") : string.Empty;
        string signalName = isLive ? WakeSignal.NewName() : string.Empty;
        try
        {
            if (isLive)
            {
                block = SharedAudioBlock.Create(sharedPath, liveMaximumFrames);
                signal = WakeSignal.Create(signalName);
            }

            using (FileStream stream = new(audioPath, FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                stream.Write(MemoryMarshal.AsBytes(left.AsSpan(0, (int)frames)));
                stream.Write(MemoryMarshal.AsBytes(right.AsSpan(0, (int)frames)));
            }

            (process, pipe) = PluginHostWarmPool.Take();
            AraSession session = new(process, pipe, audioPath, frames, plugin, block, signal, sharedPath);
            Thread reader = new(session.ReadMessages) { IsBackground = true, Name = "AF.MIXER ARA pipe " + plugin.Name };
            reader.Start();
            ControlMessage? reply = session.Send(
                new ControlMessage
                {
                    Command = ControlCommands.AraOpen,
                    Path = plugin.Path,
                    Format = plugin.Format,
                    ClassId = plugin.ClassId,
                    Text = audioPath,
                    Count = frames,
                    Number = sampleRate,
                    Number2 = tempo,
                    Width = timeSignatureNumerator,
                    Height = timeSignatureDenominator,
                    Name = name,
                    Key = persistentKey,
                    Data = archive.Length > 0 ? Convert.ToBase64String(archive) : string.Empty,
                    Data2 = signalName,
                    SharedPath = sharedPath,
                    LiveSampleRate = liveSampleRate,
                    LiveFrames = liveMaximumFrames,
                },
                OpenTimeoutMilliseconds);
            if (reply is not { Ok: true })
            {
                string error = reply?.Error is { Length: > 0 } text ? text : "no answer from the plug-in";
                session.Dispose();
                throw new PluginLoadException(plugin.Name + ": " + error);
            }

            session.IsArchiveRestored = archive.Length == 0 || reply.Width == 1;
            DiagnosticsLog.Write("ARA session " + plugin.Name + ": open, " + frames + " frames, archive " + archive.Length + " bytes, restored " + session.IsArchiveRestored
                + ", real time " + (isLive ? "on" : "off") + ", host process " + process.Id.ToString(CultureInfo.InvariantCulture));
            new Thread(session.WatchHost) { IsBackground = true, Name = "AF.MIXER ARA watch" }.Start();
            return session;
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or FileNotFoundException)
        {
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
            TryDelete(audioPath);
            if (sharedPath.Length > 0)
            {
                TryDelete(sharedPath);
            }

            throw new PluginLoadException(plugin.Name + ": " + exception.Message, exception);
        }
    }

    /// <summary>Öffnet den Editor des Plugins in einem Fenster.</summary>
    /// <param name="title">Fenstertitel.</param>
    public bool OpenEditor(string title)
    {
        if (!IsRunning)
        {
            LastError = "plug-in is not running";
            return false;
        }

        if (OperatingSystem.IsWindows())
        {
            try
            {
                _ = NativeMethods.AllowSetForegroundWindow(_process.Id);
            }
            catch (InvalidOperationException)
            {
            }
        }

        ControlMessage? reply = Send(new ControlMessage { Command = ControlCommands.OpenEditor, Text = title }, RequestTimeoutMilliseconds);
        LastError = reply is null ? "no answer" : reply.Ok ? string.Empty : reply.Error;
        EditorWindowHandle = reply is { Ok: true } ? new IntPtr((long)reply.Number) : IntPtr.Zero;
        return reply is { Ok: true };
    }

    /// <summary>
    /// Bettet den offenen Editor als Kind in ein Fenster von AF.MIXER ein (Editor im Dock).
    /// </summary>
    /// <param name="parentWindow">Fenster-Handle des Elternfensters.</param>
    /// <param name="width">Breite in Pixeln.</param>
    /// <param name="height">Höhe in Pixeln.</param>
    public bool EmbedEditor(IntPtr parentWindow, int width, int height)
    {
        if (!IsRunning || EditorWindowHandle == IntPtr.Zero || parentWindow == IntPtr.Zero)
        {
            return false;
        }

        // Ohne auf die Antwort zu warten: Der Aufruf kommt aus dem UI-Thread, und der Plugin-Prozess kann beschäftigt sein.
        Post(new ControlMessage { Command = ControlCommands.EmbedEditor, Count = parentWindow.ToInt64(), Width = width, Height = height });
        return true;
    }

    /// <summary>True, wenn das Plugin in Echtzeit mitläuft (<see cref="ProcessLive"/>).</summary>
    public bool IsLive => _block is not null && !_isClosed;

    /// <summary>
    /// Echtzeit (Audio-Thread von AF.MIXER): gibt dem Plugin die Abspielposition und addiert auf die Kanäle, was sein
    /// Editor hören lässt (Anspielen von Noten). Das Signal kommt eine Blocklänge später; ist das Plugin nicht
    /// rechtzeitig fertig, bleibt der Block still.
    /// </summary>
    /// <param name="left">Linker Kanal.</param>
    /// <param name="right">Rechter Kanal.</param>
    /// <param name="transport">Tempo, Abspielposition (in der Aufnahme) und ob die Wiedergabe läuft.</param>
    public void ProcessLive(Span<float> left, Span<float> right, in PluginTransport transport)
    {
        SharedAudioBlock? block = _block;
        if (block is null || _isClosed)
        {
            return;
        }

        // Solange hier gerechnet wird, bleibt der gemeinsame Speicher bestehen (siehe Cleanup).
        Interlocked.Increment(ref _liveUsers);
        try
        {
            if (!_isClosed)
            {
                ProcessLiveCore(block, left, right, in transport);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _liveUsers);
        }
    }

    private void ProcessLiveCore(SharedAudioBlock block, Span<float> left, Span<float> right, in PluginTransport transport)
    {
        int total = Math.Min(left.Length, right.Length);
        for (int offset = 0; offset < total; offset += block.MaximumFrames)
        {
            int frames = Math.Min(block.MaximumFrames, total - offset);
            long sequence = _liveSequence;
            long position = _livePosition;
            if (block.DoneSequence >= sequence - 2)
            {
                block.InputChannel(sequence, 0)[..frames].Clear();
                block.InputChannel(sequence, 1)[..frames].Clear();
                PluginTransport blockTransport = offset == 0 ? transport : transport with { TimelineSample = transport.TimelineSample + (transport.IsPlaying ? offset : 0) };
                block.WriteSlotHeader(sequence, frames, position, 0, 0, blockTransport, isReset: false);
                block.RequestSequence = sequence;
                _signal?.Set();
                _liveSequence = sequence + 1;
            }

            // Ergebnis des vorigen Blocks (eine Blocklänge zurück); nicht warten.
            long readStart = position - block.MaximumFrames;
            long available = block.DoneFrameEnd;
            if (readStart >= 0 && available >= readStart + frames)
            {
                Span<float> scratchLeft = _scratchLeft.AsSpan(0, frames);
                Span<float> scratchRight = _scratchRight.AsSpan(0, frames);
                block.ReadOutput(0, readStart, scratchLeft, available);
                block.ReadOutput(1, readStart, scratchRight, available);
                for (int index = 0; index < frames; index++)
                {
                    left[offset + index] += scratchLeft[index];
                    right[offset + index] += scratchRight[index];
                }
            }

            _livePosition = position + frames;
        }
    }

    /// <summary>Schließt den Editor.</summary>
    public void CloseEditor()
    {
        if (IsRunning)
        {
            // Ohne zu warten (UI-Thread).
            Post(new ControlMessage { Command = ControlCommands.CloseEditor });
        }

        EditorWindowHandle = IntPtr.Zero;
    }

    /// <summary>Holt den Stand der Bearbeitung; null bei einem Fehler.</summary>
    public (byte[] Archive, string ArchiveId)? Store()
    {
        ControlMessage? reply = IsRunning ? Send(new ControlMessage { Command = ControlCommands.AraStore }, RequestTimeoutMilliseconds) : null;
        if (reply is not { Ok: true })
        {
            LastError = reply?.Error ?? "no answer";
            return null;
        }

        return (Convert.FromBase64String(reply.Data), reply.Data2);
    }

    /// <summary>
    /// Lässt das Plugin das Ergebnis über die ganze Aufnahme rechnen (blockiert – im Hintergrund aufrufen).
    /// Liefert die beiden Kanäle oder null bei einem Fehler.
    /// </summary>
    public (float[] Left, float[] Right)? Render()
    {
        if (!IsRunning)
        {
            return null;
        }

        string outputPath = Path.Combine(Path.GetTempPath(), "AFMixer.Ara." + Guid.NewGuid().ToString("N") + ".out.f32");
        try
        {
            // Großzügig: lange Aufnahmen und eine noch laufende Analyse brauchen Zeit.
            ControlMessage? reply = Send(new ControlMessage { Command = ControlCommands.AraRender, Text = outputPath }, 15 * 60_000);
            if (reply is not { Ok: true })
            {
                LastError = reply?.Error ?? "no answer";
                return null;
            }

            using FileStream stream = new(outputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length < _frames * 2 * sizeof(float))
            {
                LastError = "rendered file is too short";
                return null;
            }

            float[] left = new float[_frames];
            float[] right = new float[_frames];
            stream.ReadExactly(MemoryMarshal.AsBytes(left.AsSpan()));
            stream.ReadExactly(MemoryMarshal.AsBytes(right.AsSpan()));
            return (left, right);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LastError = exception.Message;
            return null;
        }
        finally
        {
            TryDelete(outputPath);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isClosed && _process.HasExitedSafely())
        {
            Cleanup();
            return;
        }

        try
        {
            _channel.Send(new ControlMessage { Command = ControlCommands.Shutdown });
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }

        _isClosed = true;
        _ = Task.Run(async () =>
        {
            try
            {
                using CancellationTokenSource timeout = new(3_000);
                await _process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }

            Cleanup();
        });
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void Cleanup()
    {
        _isClosed = true;
        SpinWait.SpinUntil(() => Volatile.Read(ref _liveUsers) == 0, 500);
        _channel.Dispose();
        _pipe.Dispose();
        _process.Dispose();
        _block?.Dispose();
        _signal?.Dispose();
        TryDelete(_audioPath);
        if (_sharedPath.Length > 0)
        {
            TryDelete(_sharedPath);
        }
    }

    // Fragt den Hauptthread des Plugin-Prozesses regelmäßig nach einem Lebenszeichen. Bleibt es zweimal aus, steht im
    // Protokoll, was von außen zu sehen ist (läuft der Audio-Thread noch, welche Threads rechnen, welche warten) –
    // und die Oberfläche kann anbieten, das Plugin neu zu starten.
    private void WatchHost()
    {
        const int IntervalMilliseconds = 2_000;
        const int AnswerMilliseconds = 3_000;
        int misses = 0;
        bool isReported = false;
        while (!_isClosed)
        {
            long heartbeatBefore = _block?.Heartbeat ?? -1;
            Thread.Sleep(IntervalMilliseconds);
            if (_isClosed)
            {
                break;
            }

            // Das Schreiben selbst in einer Aufgabe: Hinge es (Leitung voll), bliebe sonst auch dieser Wächter stehen.
            Task<ControlMessage?> ping = Task.Run(() => Send(new ControlMessage { Command = ControlCommands.Ping }, AnswerMilliseconds));
            bool hasReturned = ping.Wait(AnswerMilliseconds + 1_000);
            if (_isClosed)
            {
                break;
            }

            if (hasReturned && ping.Result is not null)
            {
                misses = 0;
                if (isReported)
                {
                    isReported = false;
                    DiagnosticsLog.Write("ARA session " + Plugin.Name + ": plug-in answers again");
                    ResponsivenessChanged?.Invoke(true);
                }

                continue;
            }

            misses++;
            if (misses >= 2 && !isReported)
            {
                isReported = true;
                long heartbeatNow = _block?.Heartbeat ?? -1;
                string audio = heartbeatNow < 0 ? "not used" : heartbeatNow != heartbeatBefore ? "alive" : "stopped";
                DiagnosticsLog.Write("ARA session " + Plugin.Name + ": plug-in does not answer (" + (hasReturned ? "no reply from its main thread" : "writing to the plug-in process is stuck")
                    + "); its audio thread: " + audio + "; " + DescribeHostThreads());
                if (audio == "stopped")
                {
                    // Hauptthread und Audio-Thread stehen beide: Das ist sicher ein Hänger (ein offener Dialog im
                    // Plugin hielte nur den Hauptthread an). Beenden, damit niemand den Task-Manager braucht;
                    // die Sitzung meldet sich darauf als unerwartet beendet.
                    DiagnosticsLog.Write("ARA session " + Plugin.Name + ": ended by AF.MIXER because it hung");
                    try
                    {
                        _process.Kill(entireProcessTree: true);
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                    {
                    }

                    break;
                }

                ResponsivenessChanged?.Invoke(false);
            }
        }
    }

    // Was das Betriebssystem über die Threads des Plugin-Prozesses weiß: Wer in 300 ms Rechenzeit verbraucht (rechnet,
    // womöglich in einer Schleife) und worauf die übrigen warten.
    private string DescribeHostThreads()
    {
        try
        {
            using Process snapshot = Process.GetProcessById(_process.Id);
            Dictionary<int, TimeSpan> before = [];
            foreach (ProcessThread thread in snapshot.Threads)
            {
                before[thread.Id] = thread.TotalProcessorTime;
            }

            Thread.Sleep(300);
            using Process later = Process.GetProcessById(_process.Id);
            List<string> busy = [];
            Dictionary<string, int> waiting = [];
            int count = 0;
            foreach (ProcessThread thread in later.Threads)
            {
                count++;
                double milliseconds = before.TryGetValue(thread.Id, out TimeSpan earlier) ? (thread.TotalProcessorTime - earlier).TotalMilliseconds : 0.0;
                if (milliseconds >= 30.0)
                {
                    busy.Add(thread.Id.ToString(CultureInfo.InvariantCulture) + " +" + milliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms");
                }
                else
                {
                    string reason = thread.ThreadState == System.Diagnostics.ThreadState.Wait ? thread.WaitReason.ToString() : thread.ThreadState.ToString();
                    waiting[reason] = waiting.GetValueOrDefault(reason) + 1;
                }
            }

            return "threads " + count.ToString(CultureInfo.InvariantCulture)
                + ", computing: " + (busy.Count == 0 ? "none" : string.Join(", ", busy))
                + ", others: " + string.Join(", ", waiting.Select(pair => pair.Key + " " + pair.Value.ToString(CultureInfo.InvariantCulture)));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or NotSupportedException or PlatformNotSupportedException)
        {
            return "threads unknown (" + exception.Message + ")";
        }
    }

    // Schickt einen Auftrag, ohne auf die Antwort zu warten.
    private void Post(ControlMessage message)
    {
        ControlChannel channel = _channel;
        _ = Task.Run(() =>
        {
            try
            {
                channel.Send(message);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
            }
        });
    }

    private ControlMessage? Send(ControlMessage message, int timeoutMilliseconds)
    {
        message.Id = Interlocked.Increment(ref _nextRequestId);
        TaskCompletionSource<ControlMessage> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[message.Id] = completion;
        try
        {
            _channel.Send(message);
            return completion.Task.Wait(timeoutMilliseconds) ? completion.Task.Result : null;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            return null;
        }
        finally
        {
            _pending.TryRemove(message.Id, out _);
        }
    }

    private void ReadMessages()
    {
        try
        {
            while (_channel.Receive() is ControlMessage message)
            {
                if (message.Id != 0 && _pending.TryGetValue(message.Id, out TaskCompletionSource<ControlMessage>? completion))
                {
                    completion.TrySetResult(message);
                    continue;
                }

                switch (message.Command)
                {
                    case ControlCommands.AraChanged:
                        Changed?.Invoke();
                        break;
                    case ControlCommands.AraProgress:
                        AnalysisProgress?.Invoke(message.Width, message.Number);
                        break;
                    case ControlCommands.AraTransport:
                        TransportRequested?.Invoke(message.Text, message.Number);
                        break;
                    case ControlCommands.EditorClosed:
                        EditorWindowHandle = IntPtr.Zero;
                        EditorClosed?.Invoke();
                        break;
                    case ControlCommands.Log:
                        DiagnosticsLog.Write("ARA host " + Plugin.Name + ": " + message.Text);
                        break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or System.Text.Json.JsonException or InvalidDataException)
        {
        }

        bool wasOpen = !_isClosed;
        _isClosed = true;
        foreach (TaskCompletionSource<ControlMessage> pending in _pending.Values)
        {
            pending.TrySetResult(new ControlMessage { Ok = false, Error = "plug-in process closed the connection" });
        }

        if (wasOpen)
        {
            DiagnosticsLog.Write("ARA session " + Plugin.Name + ": process ended unexpectedly");
            Closed?.Invoke();
        }
    }
}

/// <summary>Kleine Helfer für Prozesse.</summary>
internal static class ProcessExtensions
{
    /// <summary>True, wenn der Prozess beendet ist (auch wenn sich das nicht mehr abfragen lässt).</summary>
    public static bool HasExitedSafely(this Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }
}

/// <summary>Angaben zum Öffnen einer ARA-Sitzung.</summary>
/// <param name="Plugin">ARA-fähiges Plugin.</param>
/// <param name="Left">Linker Kanal der Aufnahme.</param>
/// <param name="Right">Rechter Kanal.</param>
/// <param name="SampleRate">Abtastrate.</param>
/// <param name="Name">Name der Aufnahme.</param>
/// <param name="PersistentKey">Bleibende Kennung der Aufnahme.</param>
/// <param name="Tempo">Tempo des Projekts.</param>
/// <param name="TimeSignatureNumerator">Zähler der Taktart.</param>
/// <param name="TimeSignatureDenominator">Nenner der Taktart.</param>
/// <param name="Archive">Stand der letzten Sitzung; leer für eine neue.</param>
public sealed record AraOpenParameters(
    PluginDescription Plugin,
    float[] Left,
    float[] Right,
    int SampleRate,
    string Name,
    string PersistentKey,
    double Tempo,
    int TimeSignatureNumerator,
    int TimeSignatureDenominator,
    byte[] Archive)
{
    /// <summary>Abtastrate der Wiedergabe von AF.MIXER (Mithören in Echtzeit); 0 = ohne.</summary>
    public double LiveSampleRate { get; init; }

    /// <summary>Größte Blocklänge der Wiedergabe; 0 = ohne Mithören.</summary>
    public int LiveMaximumFrames { get; init; }
}

/// <summary>Eine ARA-Sitzung aus Sicht von AF.MIXER (austauschbar für Tests).</summary>
public interface IAraSession : IDisposable
{
    /// <summary>True, solange das Plugin läuft.</summary>
    bool IsRunning { get; }

    /// <summary>False, wenn das Plugin den gespeicherten Stand nicht lesen konnte.</summary>
    bool IsArchiveRestored { get; }

    /// <summary>Letzter Fehler.</summary>
    string LastError { get; }

    /// <summary>Der Klang hat sich geändert.</summary>
    event Action? Changed;

    /// <summary>Fortschritt der Analyse (0 begonnen, 1 läuft, 2 fertig; Wert 0 … 1).</summary>
    event Action<int, double>? AnalysisProgress;

    /// <summary>Bitte des Plugins um „start“, „stop“ oder „position“ (Sekunden in der Aufnahme).</summary>
    event Action<string, double>? TransportRequested;

    /// <summary>Der Editor wurde geschlossen.</summary>
    event Action? EditorClosed;

    /// <summary>Die Sitzung ist unerwartet zu Ende.</summary>
    event Action? Closed;

    /// <summary>Das Plugin antwortet nicht mehr (false) oder wieder (true).</summary>
    event Action<bool>? ResponsivenessChanged;

    /// <summary>Öffnet den Editor des Plugins.</summary>
    /// <param name="title">Fenstertitel.</param>
    bool OpenEditor(string title);

    /// <summary>Schließt den Editor.</summary>
    void CloseEditor();

    /// <summary>Fenster-Handle des offenen Editors (0 = zu).</summary>
    IntPtr EditorWindowHandle { get; }

    /// <summary>Bettet den offenen Editor in ein Fenster von AF.MIXER ein.</summary>
    /// <param name="parentWindow">Elternfenster.</param>
    /// <param name="width">Breite in Pixeln.</param>
    /// <param name="height">Höhe in Pixeln.</param>
    bool EmbedEditor(IntPtr parentWindow, int width, int height);

    /// <summary>True, wenn das Plugin in Echtzeit mitläuft.</summary>
    bool IsLive { get; }

    /// <summary>Echtzeit: Abspielposition an das Plugin geben und sein Mithör-Signal auf die Kanäle addieren.</summary>
    /// <param name="left">Linker Kanal.</param>
    /// <param name="right">Rechter Kanal.</param>
    /// <param name="transport">Tempo und Abspielposition in der Aufnahme.</param>
    void ProcessLive(Span<float> left, Span<float> right, in PluginTransport transport);

    /// <summary>Holt den Stand der Bearbeitung.</summary>
    (byte[] Archive, string ArchiveId)? Store();

    /// <summary>Rechnet das Ergebnis über die ganze Aufnahme.</summary>
    (float[] Left, float[] Right)? Render();
}
