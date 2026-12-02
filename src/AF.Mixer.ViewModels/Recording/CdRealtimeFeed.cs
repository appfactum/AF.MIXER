using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.AudioCd;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Audio-CD „In Echtzeit“: liest den gewählten Titel (ab der gewählten Zeit) digital vom Laufwerk in einen
/// Vorlesepuffer von einigen Sekunden – so stört ein Stocken des Laufwerks die Aufnahme nicht – und gibt ihn mit
/// <see cref="BeginPlayback"/> im Takt der Engine an die Spur. Ohne Wiedergabe liefert der Strom Stille.
/// </summary>
public sealed class CdRealtimeFeed : IRecordingSourceFeed
{
    private const int ChunkSectors = 12;
    private const double ReadAheadSeconds = 4.0;

    private readonly ICdSectorReader _reader;
    private readonly long _firstFrame;
    private readonly long _endFrame;
    private readonly long _discSectors;
    private readonly Lock _queueLock = new();
    private readonly Queue<float[]> _queue = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private long _readFrame;
    private int _queuedFrames;
    private float[]? _pending;
    private int _pendingOffset;
    private volatile bool _isPlaying;
    private volatile bool _isRestartRequested;
    private volatile bool _isDisposed;
    private volatile RecordingSourceProblem _problem;
    private string _problemDetail = string.Empty;

    /// <summary>
    /// Erzeugt den Strom für die Frames <paramref name="firstFrame"/> … <paramref name="endFrame"/> (absolut auf der
    /// Disc) und beginnt sofort mit dem Vorlesen.
    /// </summary>
    public CdRealtimeFeed(ICdSectorReader reader, long firstFrame, long endFrame, long discSectors, double engineSampleRate)
    {
        ArgumentNullException.ThrowIfNull(reader);
        _reader = reader;
        _firstFrame = Math.Max(0, firstFrame);
        _endFrame = Math.Max(_firstFrame, endFrame);
        _discSectors = discSectors;
        _readFrame = _firstFrame;
        Buffer.ConfigureAdaptive(2, CdAudioFormat.SampleRate, engineSampleRate);
        _thread = new Thread(Run) { IsBackground = true, Name = "AF.MIXER audio CD" };
        _thread.Start();
    }

    /// <inheritdoc />
    public LiveInputBuffer Buffer { get; } = new();

    /// <inheritdoc />
    public int ChannelCount => 2;

    /// <inheritdoc />
    public double SampleRate => CdAudioFormat.SampleRate;

    /// <inheritdoc />
    public string FormatText => string.Empty;

    /// <inheritdoc />
    public RecordingSourceProblem Problem => _problem;

    /// <inheritdoc />
    public string ProblemDetail => _problemDetail;

    /// <summary>Frames im Vorlesepuffer (für Tests und Anzeige).</summary>
    public int QueuedFrames => Volatile.Read(ref _queuedFrames);

    /// <summary>Gelieferte Frames seit dem Beginn der Wiedergabe.</summary>
    public long DeliveredFrames { get; private set; }

    /// <summary>True, solange der Titel spielt.</summary>
    public bool IsPlaying => _isPlaying;

    /// <inheritdoc />
    public void BeginPlayback()
    {
        DeliveredFrames = 0;
        _isPlaying = true;
        _wake.Set();
    }

    /// <inheritdoc />
    public void EndPlayback()
    {
        _isPlaying = false;
        _isRestartRequested = true;
        _wake.Set();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _wake.Set();
        if (_thread.Join(3_000))
        {
            _wake.Dispose();
            _reader.Dispose();
        }
    }

    private void Run()
    {
        byte[] raw = new byte[ChunkSectors * CdAudioFormat.BytesPerSector];
        int readAheadFrames = (int)(ReadAheadSeconds * CdAudioFormat.SampleRate);
        while (!_isDisposed)
        {
            if (_isRestartRequested)
            {
                // Nach der Aufnahme: für die nächste wieder ab dem Beginn bereitstehen.
                _isRestartRequested = false;
                lock (_queueLock)
                {
                    _queue.Clear();
                    _queuedFrames = 0;
                }

                _pending = null;
                _pendingOffset = 0;
                _readFrame = _firstFrame;
            }

            bool didWork = false;
            if (_readFrame < _endFrame && QueuedFrames < readAheadFrames && _problem is RecordingSourceProblem.None or RecordingSourceProblem.Silent)
            {
                didWork = ReadNextChunk(raw);
            }

            if (_isPlaying)
            {
                didWork |= Deliver();
            }

            if (!didWork)
            {
                _wake.WaitOne(_isPlaying ? 2 : 50);
            }
        }
    }

    private bool ReadNextChunk(byte[] raw)
    {
        long sector = _readFrame / CdAudioFormat.FramesPerSector;
        int skip = (int)(_readFrame - (sector * CdAudioFormat.FramesPerSector));
        int sectors = (int)Math.Min(ChunkSectors, Math.Max(0, _discSectors - sector));
        if (sectors <= 0)
        {
            _readFrame = _endFrame;
            return false;
        }

        try
        {
            _reader.ReadSectors(sector, sectors, raw.AsSpan(0, sectors * CdAudioFormat.BytesPerSector));
        }
        catch (IOException exception)
        {
            _problemDetail = exception.Message;
            _problem = RecordingSourceProblem.Failed;
            return false;
        }

        int frames = (int)Math.Min((sectors * CdAudioFormat.FramesPerSector) - skip, _endFrame - _readFrame);
        float[] samples = new float[frames * 2];
        ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(raw.AsSpan(skip * CdAudioFormat.BytesPerFrame, frames * CdAudioFormat.BytesPerFrame));
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = pcm[index] / 32_768f;
        }

        lock (_queueLock)
        {
            _queue.Enqueue(samples);
            _queuedFrames += frames;
        }

        _readFrame += frames;
        return true;
    }

    // Im Takt der Engine: genau so viel nachlegen, dass der Puffer seine Soll-Verzögerung hält (der Puffer regelt
    // dann nicht nach, die CD läuft genau mit 44,1 kHz). Nie weit darüber: Sonst spränge der Puffer beim Start nach
    // vorn, und der Anfang des Titels fehlte.
    private bool Deliver()
    {
        int target = (int)Math.Round(Buffer.BufferingSeconds(CdAudioFormat.SampleRate) * CdAudioFormat.SampleRate) + 8;
        bool didWork = false;
        while (Buffer.Backlog < target)
        {
            if (_pending is null || _pendingOffset >= _pending.Length)
            {
                lock (_queueLock)
                {
                    if (!_queue.TryDequeue(out _pending))
                    {
                        break;
                    }

                    _queuedFrames -= _pending.Length / 2;
                }

                _pendingOffset = 0;
            }

            int frames = (int)Math.Min((_pending.Length - _pendingOffset) / 2, Math.Max(1, target - Buffer.Backlog));
            Buffer.Write(_pending.AsSpan(_pendingOffset, frames * 2), 2);
            _pendingOffset += frames * 2;
            DeliveredFrames += frames;
            didWork = true;
        }

        return didWork;
    }
}
