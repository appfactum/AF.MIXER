namespace AF.Mixer.Engine.Audio;

/// <summary>Zustand einer Latenzmessung.</summary>
public enum LatencyProbeState
{
    /// <summary>Misst das Grundrauschen.</summary>
    Listening,

    /// <summary>Sendet Pulse und wartet auf ihre Rückkehr.</summary>
    Measuring,

    /// <summary>Fertig mit Ergebnis.</summary>
    Succeeded,

    /// <summary>Kein Puls kam zurück (Kabel nicht gesteckt, Eingang zu leise).</summary>
    Failed,
}

/// <summary>
/// Misst die Rundlauf-Latenz per Kabel vom Ausgang zum Eingang: Nach einer kurzen Rauschmessung sendet sie fünf kurze
/// Pulse und sucht ihren Beginn in allen Eingangskanälen. Ergebnis ist der Median in Frames – gezählt vom Schreiben in den
/// Ausgabeblock bis zum Lesen aus dem Eingangsblock, also genau die Verzögerung, die bei der Aufnahme auszugleichen ist.
/// Läuft im Audio-Thread über <see cref="Process"/>; Zustand und Ergebnis sind threadsicher lesbar.
/// </summary>
public sealed class LatencyProbe
{
    private const int PulseCount = 5;
    private const int PulseHalfLength = 24;

    private readonly int _listenFrames;
    private readonly int _pulseSpacingFrames;
    private readonly int _timeoutFrames;
    private readonly List<long> _results = [];
    private float[] _scratch = new float[1024];
    private long _frameCounter;
    private float _noisePeak;
    private long _emittedAt = -1;
    private long _nextEmitAt;
    private int _pulsesSent;
    private int _state;
    private long _roundTripFrames;

    /// <summary>Erzeugt eine Messung für die Abtastrate.</summary>
    public LatencyProbe(double sampleRate)
    {
        SampleRate = sampleRate;
        _listenFrames = (int)(sampleRate * 0.3);
        _pulseSpacingFrames = (int)(sampleRate * 0.6);
        _timeoutFrames = (int)(sampleRate * 0.5);
        _nextEmitAt = _listenFrames;
    }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Zustand.</summary>
    public LatencyProbeState State => (LatencyProbeState)Volatile.Read(ref _state);

    /// <summary>Gemessene Rundlauf-Latenz in Frames (bei Erfolg).</summary>
    public long RoundTripFrames => Interlocked.Read(ref _roundTripFrames);

    /// <summary>Rundlauf-Latenz in Millisekunden.</summary>
    public double RoundTripMilliseconds => RoundTripFrames * 1000.0 / SampleRate;

    /// <summary>Fortschritt 0 … 1.</summary>
    public double Progress => State is LatencyProbeState.Succeeded or LatencyProbeState.Failed ? 1.0 : Math.Min(1.0, (double)Volatile.Read(ref _pulsesSent) / PulseCount);

    /// <summary>True, wenn fertig (mit oder ohne Ergebnis).</summary>
    public bool IsFinished => State is LatencyProbeState.Succeeded or LatencyProbeState.Failed;

    /// <summary>
    /// Ein Audioblock: liest zuerst den Eingang dieses Blocks, schreibt dann gegebenenfalls einen Puls in die Ausgabe
    /// (Stereo, verschränkt).
    /// </summary>
    public void Process(Span<float> interleavedOutput, LiveInputBuffer liveInput, int frameCount)
    {
        ArgumentNullException.ThrowIfNull(liveInput);
        if (IsFinished)
        {
            return;
        }

        if (_scratch.Length < frameCount)
        {
            _scratch = new float[frameCount];
        }

        // Eingang: Spitze (Rauschmessung) bzw. Pulsbeginn suchen.
        int detectedOffset = -1;
        float threshold = Math.Max(0.02f, _noisePeak * 6f);
        for (int channel = 0; channel < liveInput.ChannelCount; channel++)
        {
            Span<float> input = _scratch.AsSpan(0, frameCount);
            liveInput.CopyChannel(channel, input);
            for (int index = 0; index < frameCount; index++)
            {
                float level = MathF.Abs(input[index]);
                if (_frameCounter + index < _listenFrames)
                {
                    _noisePeak = MathF.Max(_noisePeak, level);
                }
                else if (_emittedAt >= 0 && level > threshold && _frameCounter + index > _emittedAt)
                {
                    if (detectedOffset < 0 || index < detectedOffset)
                    {
                        detectedOffset = index;
                    }

                    break;
                }
            }
        }

        if (_emittedAt >= 0)
        {
            if (detectedOffset >= 0)
            {
                _results.Add(_frameCounter + detectedOffset - _emittedAt);
                _emittedAt = -1;
            }
            else if (_frameCounter + frameCount - _emittedAt > _timeoutFrames)
            {
                _emittedAt = -1;
            }
        }

        if (_frameCounter + frameCount > _listenFrames && State == LatencyProbeState.Listening)
        {
            Volatile.Write(ref _state, (int)LatencyProbeState.Measuring);
        }

        // Ausgabe: nächsten Puls einsetzen.
        if (_pulsesSent < PulseCount && _emittedAt < 0 && _nextEmitAt < _frameCounter + frameCount && _nextEmitAt >= _frameCounter)
        {
            int offset = (int)(_nextEmitAt - _frameCounter);
            for (int index = 0; index < 2 * PulseHalfLength && offset + index < frameCount; index++)
            {
                float value = index < PulseHalfLength ? 0.7f : -0.7f;
                interleavedOutput[(offset + index) * 2] = value;
                interleavedOutput[((offset + index) * 2) + 1] = value;
            }

            _emittedAt = _nextEmitAt;
            _nextEmitAt += _pulseSpacingFrames;
            Volatile.Write(ref _pulsesSent, _pulsesSent + 1);
        }
        else if (_nextEmitAt < _frameCounter)
        {
            _nextEmitAt = _frameCounter + frameCount;
        }

        _frameCounter += frameCount;
        if (_pulsesSent >= PulseCount && _emittedAt < 0)
        {
            Finish();
        }
    }

    private void Finish()
    {
        if (_results.Count >= 3)
        {
            List<long> sorted = [.. _results.Order()];
            Interlocked.Exchange(ref _roundTripFrames, sorted[sorted.Count / 2]);
            Volatile.Write(ref _state, (int)LatencyProbeState.Succeeded);
        }
        else
        {
            Volatile.Write(ref _state, (int)LatencyProbeState.Failed);
        }
    }
}
