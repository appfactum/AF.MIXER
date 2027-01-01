using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Ton von Programmen: eines, alle außer AF.MIXER oder alles. Startet ein Programm weitere Prozesse (Reiter eines
/// Browsers), wird neu angesetzt, damit sie dazugehören.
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
    private volatile bool _isDisposed;

    /// <summary>Beginnt mitzuhören.</summary>
    /// <param name="programPath">Programm; leer = alles, was das System ausgibt.</param>
    /// <param name="includesSelf">Ob AF.MIXER selbst dazugehört (nur ohne Programm von Bedeutung).</param>
    /// <param name="engineSampleRate">Abtastrate der Engine.</param>
    /// <param name="onEnded">Das Programm ist beendet.</param>
    /// <exception cref="InvalidOperationException">macOS lehnt ab.</exception>
    public ProgramFeed(string programPath, bool includesSelf, double engineSampleRate, Action? onEnded)
    {
        _programPath = programPath;
        _includesSelf = includesSelf;
        _engineSampleRate = engineSampleRate;
        _onEnded = onEnded;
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
        : Stopwatch.GetElapsedTime(Volatile.Read(ref _lastSound)).TotalSeconds > SilenceSeconds ? RecordingSourceProblem.Silent
        : RecordingSourceProblem.None;

    /// <inheritdoc />
    public string ProblemDetail => string.Empty;

    /// <summary>True, sobald die Quelle geschlossen ist.</summary>
    public bool IsDisposed => _isDisposed;

    /// <summary>Gleicht ab, welche Prozesse dazugehören, und setzt neu an, wenn es andere sind.</summary>
    public void Update()
    {
        bool hasEnded = false;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            bool isWholeSystem = _programPath.Length == 0;
            uint[] processes = isWholeSystem ? (_includesSelf || AudioProcess.Own() is 0 ? [] : [AudioProcess.Own()])
                : [.. AudioProcess.Others().Where(process => process.ProgramPath == _programPath).Select(process => process.Number).Order()];
            if (_tap is not null && processes.AsSpan().SequenceEqual(_processes))
            {
                return;
            }

            hasEnded = !isWholeSystem && processes.Length == 0 && !_isMissing;
            _isMissing = !isWholeSystem && processes.Length == 0;
            _tap?.Dispose();
            _tap = null;
            _processes = processes;
            if (!_isMissing)
            {
                _tap = new ProcessTap(processes, isWholeSystem, receive);
                SampleRate = _tap.SampleRate;
                Buffer.ConfigureAdaptive(ChannelsPerProgram, SampleRate, _engineSampleRate);
            }
        }

        if (hasEnded)
        {
            _onEnded?.Invoke();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            _isDisposed = true;
            _tap?.Dispose();
            _tap = null;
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
