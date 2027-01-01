using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Ton von Programmen: eines, alle außer AF.MIXER oder alles. Startet ein Programm weitere Prozesse (Reiter eines
/// Browsers), wird neu angesetzt, damit sie dazugehören.
/// <para>
/// Das Ansetzen läuft im Hintergrund: Beim ersten Mal wartet macOS dabei, bis der Benutzer es erlaubt hat.
/// </para>
/// </summary>
internal sealed class ProgramFeed : IRecordingSourceFeed
{
    private const int ChannelsPerProgram = 2;
    private const double SilenceSeconds = 1.0;
    private const float SilenceLevel = 0.0005f;

    private readonly string _programPath;
    private readonly bool _includesSelf;
    private readonly double _engineSampleRate;
    private readonly Action? _onEnded;
    private readonly Lock _lock = new();
    private ProcessTap? _tap;
    private uint[] _processes = [];
    private long _lastSound = Stopwatch.GetTimestamp();
    private volatile bool _isMissing;
    private volatile bool _hasFailed;
    private volatile bool _isDisposed;

    /// <summary>Beginnt mitzuhören.</summary>
    /// <param name="programPath">Programm; leer = alles, was das System ausgibt.</param>
    /// <param name="includesSelf">Ob AF.MIXER selbst dazugehört (nur ohne Programm von Bedeutung).</param>
    /// <param name="engineSampleRate">Abtastrate der Engine.</param>
    /// <param name="onEnded">Das Programm ist beendet.</param>
    public ProgramFeed(string programPath, bool includesSelf, double engineSampleRate, Action? onEnded)
    {
        _programPath = programPath;
        _includesSelf = includesSelf;
        _engineSampleRate = engineSampleRate;
        _onEnded = onEnded;
        SampleRate = CoreAudioDevice.DefaultOutput()?.SampleRate ?? engineSampleRate;
        Buffer.ConfigureAdaptive(ChannelsPerProgram, SampleRate, engineSampleRate);
        Update();
    }

    /// <inheritdoc />
    public LiveInputBuffer Buffer { get; } = new();

    /// <inheritdoc />
    public int ChannelCount => ChannelsPerProgram;

    /// <inheritdoc />
    public double SampleRate { get; private set; }

    /// <inheritdoc />
    public string FormatText => string.Empty;

    /// <inheritdoc />
    public RecordingSourceProblem Problem => _isMissing ? RecordingSourceProblem.Missing
        : _hasFailed ? RecordingSourceProblem.Failed
        : Stopwatch.GetElapsedTime(Volatile.Read(ref _lastSound)).TotalSeconds > SilenceSeconds ? RecordingSourceProblem.Silent
        : RecordingSourceProblem.None;

    /// <inheritdoc />
    public string ProblemDetail => string.Empty;

    /// <summary>True, sobald die Quelle geschlossen ist.</summary>
    public bool IsDisposed => _isDisposed;

    /// <summary>Gleicht ab, welche Prozesse dazugehören, und setzt neu an, wenn es andere sind.</summary>
    public void Update() => _ = Task.Run(update);

    /// <inheritdoc />
    public void Dispose()
    {
        // Nicht auf ein laufendes Ansetzen warten: Es räumt hinterher selbst auf.
        _isDisposed = true;
        _ = Task.Run(() =>
        {
            lock (_lock)
            {
                _tap?.Dispose();
                _tap = null;
            }
        });
    }

    private void update()
    {
        // Läuft gerade ein Ansetzen (oder wartet es auf die Erlaubnis), genügt der nächste Anlauf.
        if (!_lock.TryEnter())
        {
            return;
        }

        bool hasEnded = false;
        try
        {
            hasEnded = match();
        }
        finally
        {
            _lock.Exit();
        }

        if (hasEnded)
        {
            _onEnded?.Invoke();
        }
    }

    // Setzt neu an, wenn andere Prozesse dazugehören; true, wenn das Programm gerade beendet wurde.
    private bool match()
    {
        if (_isDisposed)
        {
            return false;
        }

        bool isWholeSystem = _programPath.Length == 0;
        uint[] processes = isWholeSystem ? (_includesSelf || AudioProcess.Own() is 0 ? [] : [AudioProcess.Own()])
            : [.. AudioProcess.Others().Where(process => process.ProgramPath == _programPath).Select(process => process.Number).Order()];
        if ((_tap is not null || _hasFailed) && processes.AsSpan().SequenceEqual(_processes))
        {
            return false;
        }

        bool hasEnded = !isWholeSystem && processes.Length == 0 && !_isMissing;
        _isMissing = !isWholeSystem && processes.Length == 0;
        _tap?.Dispose();
        _tap = null;
        _processes = processes;
        if (!_isMissing)
        {
            attach(processes, isWholeSystem);
            if (_isDisposed)
            {
                _tap?.Dispose();
                _tap = null;
            }
        }

        return hasEnded;
    }

    private void attach(uint[] processes, bool isWholeSystem)
    {
        try
        {
            _tap = new ProcessTap(processes, isWholeSystem, receive);
            _hasFailed = false;
            Volatile.Write(ref _lastSound, Stopwatch.GetTimestamp());
            if (_tap.SampleRate != SampleRate)
            {
                SampleRate = _tap.SampleRate;
                Buffer.ConfigureAdaptive(ChannelsPerProgram, SampleRate, _engineSampleRate);
            }
        }
        catch (InvalidOperationException exception)
        {
            Model.DiagnosticsLog.Write("audio: recording source: " + exception.Message);
            _hasFailed = true;
        }
    }

    private void receive(ReadOnlySpan<float> samples)
    {
        if (samples.ContainsAnyExceptInRange(-SilenceLevel, SilenceLevel))
        {
            Volatile.Write(ref _lastSound, Stopwatch.GetTimestamp());
        }

        Buffer.Write(samples, ChannelsPerProgram);
    }
}
