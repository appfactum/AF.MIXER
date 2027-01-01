using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Ton von Programmen: eines oder alle außer AF.MIXER. Ein Programm kann mehrere Ströme haben (Reiter eines Browsers);
/// jeder wird einzeln mitgehört, und ein eigener Takt mischt sie. Neue Ströme kommen von selbst dazu.
/// </summary>
internal sealed class ProgramFeed : IRecordingSourceFeed
{
    private const int ChannelsPerStream = 2;
    private const int TickMilliseconds = 10;
    private const double HeadStartSeconds = 0.03;
    private const double SilenceSeconds = 1.0;
    private const float SilenceLevel = 0.0005f;
    private const float MaximumCompensation = 100f;

    private readonly PulseConnection _connection;
    private readonly Func<PulseProgramStream, bool> _isWanted;
    private readonly bool _compensatesVolume;
    private readonly Action? _onEnded;
    private readonly int _sampleRate;
    private readonly Lock _lock = new();
    private readonly Dictionary<uint, StreamTap> _taps = [];
    private readonly Thread _mixer;
    private volatile RecordingSourceProblem _problem;
    private volatile bool _isMuted;
    private volatile bool _isDisposed;

    /// <summary>Beginnt mitzuhören.</summary>
    /// <param name="connection">Verbindung.</param>
    /// <param name="engineSampleRate">Abtastrate der Engine.</param>
    /// <param name="compensatesVolume">True: gleicht die Lautstärke aus, die in der Lautstärkeregelung des Systems eingestellt ist.</param>
    /// <param name="isWanted">Welche Ströme dazugehören.</param>
    /// <param name="onEnded">Kein Strom mehr da (Programm beendet); null, wenn das keine Rolle spielt.</param>
    public ProgramFeed(PulseConnection connection, double engineSampleRate, bool compensatesVolume, Func<PulseProgramStream, bool> isWanted, Action? onEnded)
    {
        _connection = connection;
        _sampleRate = (int)engineSampleRate;
        _compensatesVolume = compensatesVolume;
        _isWanted = isWanted;
        _onEnded = onEnded;
        Buffer.ConfigureAdaptive(ChannelsPerStream, engineSampleRate, engineSampleRate);
        Buffer.LatencySeconds = HeadStartSeconds;
        Update(connection.ProgramStreams());
        _mixer = new Thread(mix) { IsBackground = true, Name = "AF.MIXER Programme", Priority = ThreadPriority.AboveNormal };
        _mixer.Start();
    }

    /// <inheritdoc />
    public LiveInputBuffer Buffer { get; } = new();

    /// <inheritdoc />
    public int ChannelCount => ChannelsPerStream;

    /// <inheritdoc />
    public double SampleRate => _sampleRate;

    /// <inheritdoc />
    public string FormatText => string.Empty;

    /// <inheritdoc />
    public RecordingSourceProblem Problem => _problem;

    /// <inheritdoc />
    public string ProblemDetail => string.Empty;

    /// <summary>True, sobald die Quelle geschlossen ist.</summary>
    public bool IsDisposed => _isDisposed;

    /// <summary>Gleicht die mitgehörten Ströme mit denen ab, die es gerade gibt.</summary>
    public void Update(IReadOnlyList<PulseProgramStream> programStreams)
    {
        List<PulseProgramStream> wanted = [.. programStreams.Where(_isWanted)];
        bool hasEnded = false;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            foreach (uint index in _taps.Keys.Where(index => wanted.All(stream => stream.Index != index)).ToList())
            {
                _taps.Remove(index, out StreamTap? ended);
                ended?.Dispose();
                hasEnded = _taps.Count == 0;
            }

            foreach (PulseProgramStream stream in wanted)
            {
                if (!_taps.TryGetValue(stream.Index, out StreamTap? tap))
                {
                    tap = StreamTap.TryOpen(_connection, stream, _sampleRate);
                    if (tap is null)
                    {
                        continue;
                    }

                    _taps[stream.Index] = tap;
                }

                tap.Gain = _compensatesVolume && !stream.IsMuted && stream.Volume > 0.001f ? Math.Min(1f / stream.Volume, MaximumCompensation) : 1f;
            }

            _isMuted = wanted.Count > 0 && wanted.All(stream => stream.IsMuted);
        }

        if (hasEnded && _onEnded is not null)
        {
            _problem = RecordingSourceProblem.Missing;
            _onEnded();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
        }

        _mixer.Join();
        foreach (StreamTap tap in _taps.Values)
        {
            tap.Dispose();
        }

        _taps.Clear();
    }

    // Eigener Takt nach der Uhr des Rechners: Angehaltene Programme liefern nichts, die Aufnahme läuft trotzdem weiter.
    private void mix()
    {
        float[] block = new float[_sampleRate / 5 * ChannelsPerStream];
        long start = Stopwatch.GetTimestamp();
        long writtenFrames = 0;
        double silentSeconds = 0.0;
        while (!_isDisposed)
        {
            Thread.Sleep(TickMilliseconds);
            long dueFrames = (long)(Stopwatch.GetElapsedTime(start).TotalSeconds * _sampleRate) - writtenFrames;
            int frameCount = (int)Math.Min(dueFrames, block.Length / ChannelsPerStream);
            if (frameCount <= 0)
            {
                continue;
            }

            writtenFrames += dueFrames;
            Span<float> mixed = block.AsSpan(0, frameCount * ChannelsPerStream);
            mixed.Clear();
            lock (_lock)
            {
                foreach (StreamTap tap in _taps.Values)
                {
                    tap.AddTo(mixed);
                }
            }

            bool isSilent = !mixed.ContainsAnyExceptInRange(-SilenceLevel, SilenceLevel);
            silentSeconds = isSilent ? silentSeconds + (frameCount / (double)_sampleRate) : 0.0;
            if (_problem != RecordingSourceProblem.Missing)
            {
                _problem = _isMuted ? RecordingSourceProblem.MutedInMixer : silentSeconds >= SilenceSeconds ? RecordingSourceProblem.Silent : RecordingSourceProblem.None;
            }

            Buffer.Write(mixed, ChannelsPerStream);
        }
    }

    /// <summary>Hört einen Strom mit und hält ihn kurz vor, bis der Mischer ihn holt (ein Schreiber, ein Leser).</summary>
    private sealed class StreamTap : IDisposable
    {
        private readonly float[] _ring;
        private readonly int _headStart;
        private PulseStream? _stream;
        private long _written;
        private long _read;
        private bool _isPrimed;

        private StreamTap(int sampleRate)
        {
            _ring = new float[(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)(sampleRate * ChannelsPerStream))];
            _headStart = (int)(sampleRate * HeadStartSeconds) * ChannelsPerStream;
        }

        /// <summary>Ausgleich der Lautstärke.</summary>
        public float Gain { get; set; } = 1f;

        /// <summary>Öffnet den Strom; null, wenn er schon wieder weg ist.</summary>
        public static StreamTap? TryOpen(PulseConnection connection, PulseProgramStream stream, int sampleRate)
        {
            StreamTap tap = new(sampleRate);
            try
            {
                tap._stream = PulseStream.OpenCapture(connection, stream.SinkName + ".monitor", ChannelsPerStream, sampleRate, sampleRate / 100, tap.write, stream.Index);
                return tap;
            }
            catch (InvalidOperationException exception)
            {
                Model.DiagnosticsLog.Write("audio: program stream " + stream.ProgramName + ": " + exception.Message);
                return null;
            }
        }

        /// <summary>Addiert, was vorliegt; fehlt etwas, bleibt es still, bis wieder genug Vorlauf da ist.</summary>
        public void AddTo(Span<float> target)
        {
            long available = Volatile.Read(ref _written) - _read;
            if (available > _ring.Length)
            {
                // Zu weit zurück: zum aktuellen Ton springen.
                _read = Volatile.Read(ref _written) - _headStart;
                available = _headStart;
            }

            if (!_isPrimed && available < _headStart)
            {
                return;
            }

            _isPrimed = available >= target.Length;
            int count = (int)Math.Min(available, target.Length);
            int mask = _ring.Length - 1;
            float gain = Gain;
            for (int sampleIndex = 0; sampleIndex < count; sampleIndex++)
            {
                target[sampleIndex] += _ring[(int)(_read + sampleIndex) & mask] * gain;
            }

            _read += count;
        }

        public void Dispose() => _stream?.Dispose();

        private void write(ReadOnlySpan<float> samples)
        {
            long position = _written;
            int mask = _ring.Length - 1;
            foreach (float sample in samples)
            {
                _ring[(int)position++ & mask] = sample;
            }

            Volatile.Write(ref _written, position);
        }
    }
}
