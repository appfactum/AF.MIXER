namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Eingänge für die Engine: Der Eingabe-Thread schreibt verschachtelte Samples, der Audio-Thread holt zu Beginn jedes
/// Blocks genau einen Block ab (<see cref="BeginBlock"/>) und die Spuren kopieren daraus ihre Kanäle. Läuft der Eingang
/// zu schnell oder zu langsam (zwei Geräte, zwei Uhren), wird nachgeführt: beim Interface, indem je Block höchstens ein
/// Frame doppelt gelesen oder übersprungen wird (unhörbar), bei einem Abriss durch Auffüllen bzw. Springen; bei weiteren
/// Quellen (<see cref="ConfigureAdaptive"/>) durch fortlaufendes Umrechnen mit nachgeregeltem Verhältnis.
/// </summary>
public sealed class LiveInputBuffer
{
    /// <summary>Höchste Kanalzahl.</summary>
    public const int MaximumChannelCount = 32;

    private const int CapacityFrames = 1 << 16;
    private const int CapacityMask = CapacityFrames - 1;
    private const int TargetBacklogFrames = 1_024;
    private const int DriftDeadZoneFrames = 384;
    private const double DriftSmoothing = 0.005;

    private readonly float[][] _channels;
    private readonly float[] _blockPeaks = new float[MaximumChannelCount];
    private long _writtenFrames;
    private long _readFrame;
    private long _blockStart;
    private int _blockAvailable;
    private int _blockFrameCount;
    private int _channelCount;
    private long _lastWriteTimestamp;

    // Nachführen beim Interface: Auffüllen nach einem Abriss, geglätteter Vorrat und Ausgleich des aktuellen Blocks
    // (−1 = ein Frame doppelt, +1 = einer übersprungen, 0 = genau ein Block).
    private bool _isRefilling;
    private double _smoothedPlainBacklog = -1.0;
    private int _blockCorrection;
    private readonly float[] _writePeaks = new float[MaximumChannelCount];

    // Fortlaufendes Umrechnen (weitere Quellen mit eigener Uhr oder Abtastrate).
    private bool _isAdaptive;
    private bool _isAdaptiveStarted;
    private double _nominalStep = 1.0;
    private double _readPosition;
    private double _smoothedBacklog;
    private int _adaptiveTargetFrames = TargetBacklogFrames;
    private float[][] _adaptiveBlock = [];

    private readonly int _allocatedChannelCount;

    /// <summary>Erzeugt den Puffer für bis zu <see cref="MaximumChannelCount"/> Kanäle.</summary>
    public LiveInputBuffer()
        : this(MaximumChannelCount)
    {
    }

    /// <summary>
    /// Erzeugt den Puffer für höchstens <paramref name="channelCapacity"/> Kanäle (spart Speicher, z. B. Stereo-Quellen
    /// des Spielplatzes: 0,5 MB statt 8 MB).
    /// </summary>
    public LiveInputBuffer(int channelCapacity)
    {
        _allocatedChannelCount = Math.Clamp(channelCapacity, 1, MaximumChannelCount);
        _channels = new float[_allocatedChannelCount][];
        for (int channelIndex = 0; channelIndex < _allocatedChannelCount; channelIndex++)
        {
            _channels[channelIndex] = new float[CapacityFrames];
        }
    }

    /// <summary>Anzahl der Eingangskanäle (0 = kein Eingang).</summary>
    public int ChannelCount => Volatile.Read(ref _channelCount);

    /// <summary>True, wenn in der letzten halben Sekunde Daten kamen.</summary>
    public bool IsReceiving => Volatile.Read(ref _lastWriteTimestamp) != 0 && Stopwatch.GetElapsedTime(Volatile.Read(ref _lastWriteTimestamp)).TotalSeconds < 0.5;

    /// <summary>Verzögerung durch die Pufferung in Frames (für den Latenzausgleich der Aufnahme).</summary>
    public static int BufferingFrames => TargetBacklogFrames;

    /// <summary>Latenz der Quelle selbst (Gerät, Treiber) in Sekunden; die Pufferung zählt <see cref="BufferingSeconds"/>.</summary>
    public double LatencySeconds { get; set; }

    /// <summary>True, wenn der Puffer fortlaufend umrechnet (weitere Quelle mit eigener Uhr).</summary>
    public bool IsAdaptive => _isAdaptive;

    /// <summary>Abtastrate der Quelle (0 = wie die Engine).</summary>
    public double SourceSampleRate { get; private set; }

    /// <summary>Verzögerung durch die Pufferung in Sekunden bei der Abtastrate der Engine.</summary>
    public double BufferingSeconds(double engineSampleRate) => _isAdaptive && SourceSampleRate > 0
        ? _adaptiveTargetFrames / SourceSampleRate
        : TargetBacklogFrames / Math.Max(1.0, engineSampleRate);

    /// <summary>Aktuelles Verhältnis Quelle zu Engine einschließlich Nachregelung (1 = gleich schnell).</summary>
    public double CurrentStep { get; private set; } = 1.0;

    /// <summary>Gepufferte Frames der Quelle, die noch nicht gelesen sind.</summary>
    public long Backlog => _isAdaptive
        ? Math.Max(0, Interlocked.Read(ref _writtenFrames) - (long)_readPosition)
        : Math.Max(0, Interlocked.Read(ref _writtenFrames) - _readFrame);

    /// <summary>Wie oft der Eingang nicht rechtzeitig Daten hatte.</summary>
    public long UnderrunCount { get; private set; }

    /// <summary>Setzt die Kanalzahl (beim Start des Eingangs) und leert den Puffer.</summary>
    public void Configure(int channelCount)
    {
        _isAdaptive = false;
        SourceSampleRate = 0;
        Volatile.Write(ref _channelCount, Math.Clamp(channelCount, 0, _allocatedChannelCount));
        Interlocked.Exchange(ref _writtenFrames, 0);
        _readFrame = 0;
        _isRefilling = false;
        _smoothedPlainBacklog = -1.0;
        _blockCorrection = 0;
    }

    /// <summary>
    /// Bereitet den Puffer für eine weitere Quelle vor: Sie liefert mit <paramref name="sourceSampleRate"/> und eigener Uhr;
    /// der Audio-Thread rechnet fortlaufend auf <paramref name="engineSampleRate"/> um und regelt das Verhältnis so nach,
    /// dass der Vorrat nahe der Soll-Verzögerung bleibt (kein Springen, keine Knackser bei leichtem Taktunterschied).
    /// </summary>
    public void ConfigureAdaptive(int channelCount, double sourceSampleRate, double engineSampleRate, int maximumBlockFrames = 8_192)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceSampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(engineSampleRate);
        int channels = Math.Clamp(channelCount, 0, _allocatedChannelCount);
        float[][] block = new float[channels][];
        for (int channelIndex = 0; channelIndex < channels; channelIndex++)
        {
            block[channelIndex] = new float[Math.Max(64, maximumBlockFrames)];
        }

        _adaptiveBlock = block;
        SourceSampleRate = sourceSampleRate;
        _nominalStep = sourceSampleRate / engineSampleRate;
        CurrentStep = _nominalStep;
        _adaptiveTargetFrames = Math.Clamp((int)Math.Round(sourceSampleRate * 0.045), 512, CapacityFrames / 8);
        _isAdaptiveStarted = false;
        _readPosition = 0;
        _smoothedBacklog = _adaptiveTargetFrames;
        _isAdaptive = true;
        Volatile.Write(ref _channelCount, channels);
        Interlocked.Exchange(ref _writtenFrames, 0);
        _readFrame = 0;
    }

    /// <summary>
    /// Höchster Betrag seit der letzten Abfrage, gemessen beim Schreiben (für Pegel auch ohne laufende Engine); setzt
    /// den Wert zurück.
    /// </summary>
    public float TakeWritePeak(int channelIndex)
    {
        if ((uint)channelIndex >= MaximumChannelCount)
        {
            return 0f;
        }

        float peak = Volatile.Read(ref _writePeaks[channelIndex]);
        Volatile.Write(ref _writePeaks[channelIndex], 0f);
        return peak;
    }

    /// <summary>Schreibt verschachtelte Samples (Eingabe-Thread).</summary>
    public void Write(ReadOnlySpan<float> interleavedSamples, int channelCount)
    {
        int usedChannels = Math.Min(Math.Min(channelCount, ChannelCount), MaximumChannelCount);
        if (channelCount <= 0 || usedChannels <= 0)
        {
            return;
        }

        int frameCount = interleavedSamples.Length / channelCount;
        long written = Interlocked.Read(ref _writtenFrames);
        for (int channelIndex = 0; channelIndex < usedChannels; channelIndex++)
        {
            float[] ring = _channels[channelIndex];
            float peak = 0f;
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                float sample = interleavedSamples[(frameIndex * channelCount) + channelIndex];
                ring[(int)((written + frameIndex) & CapacityMask)] = sample;
                peak = MathF.Max(peak, MathF.Abs(sample));
            }

            if (peak > Volatile.Read(ref _writePeaks[channelIndex]))
            {
                Volatile.Write(ref _writePeaks[channelIndex], peak);
            }
        }

        Interlocked.Exchange(ref _writtenFrames, written + frameCount);
        Volatile.Write(ref _lastWriteTimestamp, Stopwatch.GetTimestamp());
    }

    /// <summary>Schreibt einen Kanal getrennt (ASIO liefert je Kanal einen Puffer); <paramref name="isLastChannel"/> schließt den Block ab.</summary>
    public void WriteChannel(int channelIndex, ReadOnlySpan<float> samples, bool isLastChannel)
    {
        if ((uint)channelIndex >= (uint)ChannelCount)
        {
            if (isLastChannel)
            {
                CommitPlanar(samples.Length);
            }

            return;
        }

        long written = Interlocked.Read(ref _writtenFrames);
        float[] ring = _channels[channelIndex];
        float peak = 0f;
        for (int frameIndex = 0; frameIndex < samples.Length; frameIndex++)
        {
            ring[(int)((written + frameIndex) & CapacityMask)] = samples[frameIndex];
            peak = MathF.Max(peak, MathF.Abs(samples[frameIndex]));
        }

        if (peak > Volatile.Read(ref _writePeaks[channelIndex]))
        {
            Volatile.Write(ref _writePeaks[channelIndex], peak);
        }

        if (isLastChannel)
        {
            CommitPlanar(samples.Length);
        }
    }

    /// <summary>Holt einen Block ab (Audio-Thread, einmal je Block vor den Knoten).</summary>
    public void BeginBlock(int frameCount)
    {
        if (_isAdaptive)
        {
            BeginAdaptiveBlock(frameCount);
            return;
        }

        _blockFrameCount = frameCount;
        int channelCount = ChannelCount;
        long written = Interlocked.Read(ref _writtenFrames);
        if (channelCount == 0 || written == 0)
        {
            _blockAvailable = 0;
            _blockStart = _readFrame;
            Array.Clear(_blockPeaks);
            return;
        }

        // Soll-Vorrat zu Beginn eines Blocks: die feste Pufferung plus ein ganzer Block.
        long targetBacklog = TargetBacklogFrames + frameCount;
        long backlog = written - _readFrame;
        if (backlog > targetBacklog + frameCount + 4_096 || backlog < 0)
        {
            // Zu weit hinten (Eingang schneller, oder Neustart): auf die Soll-Verzögerung springen.
            _readFrame = Math.Max(0, written - targetBacklog);
            backlog = written - _readFrame;
            _smoothedPlainBacklog = backlog;
        }

        _blockCorrection = 0;
        _blockStart = _readFrame;
        if (_isRefilling || backlog < frameCount)
        {
            // Abriss (Eingang langsamer als die Ausgabe): Stille, bis der Soll-Vorrat wieder da ist – nie dauerhaft
            // Teilblöcke, deren Lücken im Blocktakt als Brummen zu hören wären.
            _isRefilling = backlog < targetBacklog;
            if (_isRefilling)
            {
                _blockAvailable = 0;
                Array.Clear(_blockPeaks);
                UnderrunCount++;
                return;
            }

            _smoothedPlainBacklog = backlog;
        }

        // Uhren nachführen: liegt der Vorrat im Mittel deutlich unter bzw. über dem Soll, wird in diesem Block ein Frame
        // doppelt gelesen bzw. übersprungen.
        _smoothedPlainBacklog = _smoothedPlainBacklog < 0.0 ? backlog : _smoothedPlainBacklog + (DriftSmoothing * (backlog - _smoothedPlainBacklog));
        if (_smoothedPlainBacklog < targetBacklog - DriftDeadZoneFrames)
        {
            _blockCorrection = -1;
        }
        else if (_smoothedPlainBacklog > targetBacklog + DriftDeadZoneFrames && backlog > frameCount)
        {
            _blockCorrection = 1;
        }

        _blockAvailable = frameCount;
        _readFrame += frameCount + _blockCorrection;
        for (int channelIndex = 0; channelIndex < channelCount; channelIndex++)
        {
            float peak = 0f;
            float[] ring = _channels[channelIndex];
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                peak = MathF.Max(peak, MathF.Abs(ring[(int)(SourceFrame(frameIndex) & CapacityMask)]));
            }

            _blockPeaks[channelIndex] = peak;
        }
    }

    // Quell-Frame eines Frames im aktuellen Block: beim Nachführen in der Blockmitte einer doppelt bzw. einer ausgelassen.
    private long SourceFrame(int frameIndex)
    {
        int middle = _blockFrameCount / 2;
        return _blockCorrection switch
        {
            < 0 => _blockStart + (frameIndex <= middle ? frameIndex : frameIndex - 1),
            > 0 => _blockStart + (frameIndex < middle ? frameIndex : frameIndex + 1),
            _ => _blockStart + frameIndex,
        };
    }

    /// <summary>Kopiert einen Kanal des aktuellen Blocks (fehlende Frames = Stille).</summary>
    public void CopyChannel(int channelIndex, Span<float> destination)
    {
        int frameCount = Math.Min(destination.Length, _blockFrameCount);
        if ((uint)channelIndex >= (uint)ChannelCount)
        {
            destination[..frameCount].Clear();
            return;
        }

        int available = Math.Min(_blockAvailable, frameCount);
        if (_isAdaptive)
        {
            float[][] block = _adaptiveBlock;
            if ((uint)channelIndex < (uint)block.Length)
            {
                block[channelIndex].AsSpan(0, available).CopyTo(destination);
            }
            else
            {
                available = 0;
            }

            destination[available..frameCount].Clear();
            return;
        }

        float[] ring = _channels[channelIndex];
        for (int frameIndex = 0; frameIndex < available; frameIndex++)
        {
            destination[frameIndex] = ring[(int)(SourceFrame(frameIndex) & CapacityMask)];
        }

        destination[available..frameCount].Clear();
    }

    // Kubische Hermite-Interpolation zwischen vier Stützstellen; das Verhältnis regelt sanft nach (höchstens ±0,5 %).
    private void BeginAdaptiveBlock(int frameCount)
    {
        float[][] block = _adaptiveBlock;
        int channelCount = Math.Min(ChannelCount, block.Length);
        int capacity = block.Length > 0 ? block[0].Length : 0;
        frameCount = Math.Min(frameCount, capacity);
        _blockFrameCount = frameCount;
        long written = Interlocked.Read(ref _writtenFrames);
        int target = _adaptiveTargetFrames;
        if (channelCount == 0 || frameCount == 0)
        {
            _blockAvailable = 0;
            Array.Clear(_blockPeaks);
            return;
        }

        double backlog = written - _readPosition;
        if (!_isAdaptiveStarted || backlog < 2 || backlog > (target * 4) + (frameCount * _nominalStep * 2) + 4_096)
        {
            if (written < target + 4)
            {
                // Noch zu wenig Vorrat: Stille, bis die Soll-Verzögerung erreicht ist.
                _isAdaptiveStarted = false;
                _blockAvailable = 0;
                Array.Clear(_blockPeaks);
                UnderrunCount++;
                return;
            }

            _readPosition = written - target;
            _smoothedBacklog = target;
            backlog = target;
            _isAdaptiveStarted = true;
        }

        _smoothedBacklog += 0.02 * (backlog - _smoothedBacklog);
        double error = (_smoothedBacklog - target) / target;
        double step = _nominalStep * (1.0 + Math.Clamp(error * 0.02, -0.005, 0.005));
        CurrentStep = step;
        int produced = 0;
        double position = _readPosition;
        for (; produced < frameCount; produced++)
        {
            long index = (long)Math.Floor(position);
            if (index + 2 >= written || index < 1)
            {
                break;
            }

            float fraction = (float)(position - index);
            for (int channelIndex = 0; channelIndex < channelCount; channelIndex++)
            {
                float[] ring = _channels[channelIndex];
                float y0 = ring[(int)((index - 1) & CapacityMask)];
                float y1 = ring[(int)(index & CapacityMask)];
                float y2 = ring[(int)((index + 1) & CapacityMask)];
                float y3 = ring[(int)((index + 2) & CapacityMask)];
                block[channelIndex][produced] = Hermite(y0, y1, y2, y3, fraction);
            }

            position += step;
        }

        _readPosition = position;
        _blockAvailable = produced;
        if (produced < frameCount)
        {
            UnderrunCount++;
        }

        for (int channelIndex = 0; channelIndex < channelCount; channelIndex++)
        {
            float peak = 0f;
            float[] samples = block[channelIndex];
            for (int frameIndex = 0; frameIndex < produced; frameIndex++)
            {
                peak = MathF.Max(peak, MathF.Abs(samples[frameIndex]));
            }

            _blockPeaks[channelIndex] = peak;
        }
    }

    private static float Hermite(float y0, float y1, float y2, float y3, float fraction)
    {
        float c1 = 0.5f * (y2 - y0);
        float c2 = y0 - (2.5f * y1) + (2f * y2) - (0.5f * y3);
        float c3 = (0.5f * (y3 - y0)) + (1.5f * (y1 - y2));
        return (((((c3 * fraction) + c2) * fraction) + c1) * fraction) + y1;
    }

    /// <summary>Spitzenpegel eines Kanals im letzten Block (0 … 1).</summary>
    public float PeakOf(int channelIndex) => (uint)channelIndex < MaximumChannelCount ? _blockPeaks[channelIndex] : 0f;

    private void CommitPlanar(int frameCount)
    {
        Interlocked.Add(ref _writtenFrames, frameCount);
        Volatile.Write(ref _lastWriteTimestamp, Stopwatch.GetTimestamp());
    }
}

/// <summary>
/// Puffer zwischen Audio-Thread und Schreib-Thread einer Aufnahme: Der Audio-Thread legt je Block die Eingangs-Samples
/// mit ihrer Song-Position ab, der Schreib-Thread holt sie ab und schreibt die Datei. Sprünge der Position
/// (Schleife) werden als Abschnitte vermerkt – daraus entstehen später die Takes.
/// </summary>
public sealed class RecordingTap
{
    private const int MaximumSegments = 4_096;

    private readonly float[] _ring;
    private readonly int _capacityFrames;
    private readonly long[] _segmentFileFrames = new long[MaximumSegments];
    private readonly long[] _segmentTimelineSamples = new long[MaximumSegments];
    private long _writtenFrames;
    private long _readFrames;
    private int _segmentCount;
    private long _expectedNextTimelineSample = long.MinValue;
    private long _droppedFrames;

    /// <summary>Erzeugt den Puffer.</summary>
    /// <param name="channelCount">1 (Mono) oder 2 (Stereo).</param>
    /// <param name="capacityFrames">Größe in Frames (Puffer für Verzögerungen beim Schreiben).</param>
    public RecordingTap(int channelCount, int capacityFrames)
    {
        ChannelCount = Math.Clamp(channelCount, 1, 2);
        _capacityFrames = Math.Max(1_024, capacityFrames);
        _ring = new float[_capacityFrames * ChannelCount];
    }

    /// <summary>1 oder 2.</summary>
    public int ChannelCount { get; }

    /// <summary>Verlorene Frames (Schreib-Thread zu langsam).</summary>
    public long DroppedFrames => Interlocked.Read(ref _droppedFrames);

    /// <summary>Geschriebene Frames gesamt.</summary>
    public long WrittenFrames => Interlocked.Read(ref _writtenFrames);

    /// <summary>Abschnitte (Frame in der Datei, Song-Position in Samples); zu jedem Sprung der Position ein neuer.</summary>
    public IReadOnlyList<(long FileFrame, long TimelineSample)> Segments
    {
        get
        {
            int count = Volatile.Read(ref _segmentCount);
            List<(long, long)> segments = new(count);
            for (int index = 0; index < count; index++)
            {
                segments.Add((_segmentFileFrames[index], _segmentTimelineSamples[index]));
            }

            return segments;
        }
    }

    /// <summary>Legt einen Block ab (Audio-Thread).</summary>
    public void Write(ReadOnlySpan<float> leftChannel, ReadOnlySpan<float> rightChannel, long timelineSample)
    {
        int frameCount = leftChannel.Length;
        long written = Interlocked.Read(ref _writtenFrames);
        long read = Interlocked.Read(ref _readFrames);
        if (written - read + frameCount > _capacityFrames)
        {
            Interlocked.Add(ref _droppedFrames, frameCount);
            return;
        }

        if (timelineSample != _expectedNextTimelineSample && _segmentCount < MaximumSegments)
        {
            _segmentFileFrames[_segmentCount] = written;
            _segmentTimelineSamples[_segmentCount] = timelineSample;
            Volatile.Write(ref _segmentCount, _segmentCount + 1);
        }

        _expectedNextTimelineSample = timelineSample + frameCount;
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            int ringFrame = (int)((written + frameIndex) % _capacityFrames);
            if (ChannelCount == 1)
            {
                _ring[ringFrame] = leftChannel[frameIndex];
            }
            else
            {
                _ring[ringFrame * 2] = leftChannel[frameIndex];
                _ring[(ringFrame * 2) + 1] = rightChannel[frameIndex];
            }
        }

        Interlocked.Exchange(ref _writtenFrames, written + frameCount);
    }

    /// <summary>Holt abgelegte Samples ab (Schreib-Thread); liefert die Anzahl der Frames.</summary>
    public int Drain(Span<float> interleavedDestination)
    {
        long written = Interlocked.Read(ref _writtenFrames);
        long read = Interlocked.Read(ref _readFrames);
        int frameCount = (int)Math.Min(written - read, interleavedDestination.Length / ChannelCount);
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            int ringFrame = (int)((read + frameIndex) % _capacityFrames);
            for (int channelIndex = 0; channelIndex < ChannelCount; channelIndex++)
            {
                interleavedDestination[(frameIndex * ChannelCount) + channelIndex] = _ring[(ringFrame * ChannelCount) + channelIndex];
            }
        }

        Interlocked.Exchange(ref _readFrames, read + frameCount);
        return frameCount;
    }
}

/// <summary>
/// Kurze Probeaufnahme eines Eingangs (z. B. 5 Sekunden), unabhängig vom Transport und ohne Clip im Projekt; danach
/// als Klang abspielbar (<see cref="ToAudioSource"/>).
/// </summary>
public sealed class ProbeTap
{
    private readonly float[] _left;
    private readonly float[] _right;
    private int _writtenFrames;

    /// <summary>Erzeugt die Probe mit fester Länge in Frames.</summary>
    public ProbeTap(int capacityFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacityFrames);
        _left = new float[capacityFrames];
        _right = new float[capacityFrames];
    }

    /// <summary>Aufgenommene Frames.</summary>
    public int WrittenFrames => Volatile.Read(ref _writtenFrames);

    /// <summary>Anteil 0 … 1.</summary>
    public double Progress => WrittenFrames / (double)_left.Length;

    /// <summary>True, wenn die Probe voll ist.</summary>
    public bool IsComplete => WrittenFrames >= _left.Length;

    /// <summary>Legt einen Block ab (Audio-Thread); was über die Länge hinausgeht, entfällt.</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        int written = _writtenFrames;
        int count = Math.Min(left.Length, _left.Length - written);
        if (count <= 0)
        {
            return;
        }

        left[..count].CopyTo(_left.AsSpan(written));
        right[..count].CopyTo(_right.AsSpan(written));
        Volatile.Write(ref _writtenFrames, written + count);
    }

    /// <summary>Höchster Betrag der Probe.</summary>
    public float Peak()
    {
        int written = WrittenFrames;
        float peak = 0f;
        for (int frameIndex = 0; frameIndex < written; frameIndex++)
        {
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(_left[frameIndex]), MathF.Abs(_right[frameIndex])));
        }

        return peak;
    }

    /// <summary>Das Aufgenommene als Klang zum Abspielen.</summary>
    public AudioSource ToAudioSource(double sampleRate)
    {
        int written = Math.Max(1, WrittenFrames);
        return new AudioSource(_left[..written], _right[..written], sampleRate);
    }
}
