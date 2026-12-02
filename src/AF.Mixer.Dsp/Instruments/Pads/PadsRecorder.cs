namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Zustand der Aufnahme aufs Pad.</summary>
public enum PadsRecorderState
{
    /// <summary>Aus.</summary>
    Idle,

    /// <summary>Bereit: wartet, bis der Pegel die Schwelle überschreitet.</summary>
    Armed,

    /// <summary>Nimmt auf.</summary>
    Recording,

    /// <summary>Fertig (gestoppt, voll oder nach Stille beendet); die Aufnahme kann abgeholt werden.</summary>
    Finished,
}

/// <summary>
/// Aufnahme aufs Pad mit Pegelschwelle: Bereit gemacht, beginnt sie, sobald der Pegel die Schwelle überschreitet –
/// mit 10 ms Vorlauf, damit der Anschlag vollständig ist. Sie endet auf Wunsch, wenn der Speicher voll ist oder nach
/// einer eingestellten Zeit Stille. Der Audio-Thread schreibt ohne Sperren und Allokation; Bereitmachen und Abholen
/// laufen im UI-Thread.
/// </summary>
public sealed class PadsRecorder
{
    private const double PreRollSeconds = 0.010;

    private readonly float[] _preLeft;
    private readonly float[] _preRight;
    private float[] _left = [];
    private float[] _right = [];
    private long _preWritten;
    private int _length;
    private int _quietFrames;
    private int _state;
    private float _threshold;
    private int _silenceLimit;

    /// <summary>Erzeugt den Recorder für eine Abtastrate.</summary>
    public PadsRecorder(double sampleRate)
    {
        SampleRate = sampleRate;
        int preRoll = Math.Max(1, (int)(PreRollSeconds * sampleRate));
        _preLeft = new float[preRoll];
        _preRight = new float[preRoll];
    }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Aktueller Zustand.</summary>
    public PadsRecorderState State => (PadsRecorderState)Volatile.Read(ref _state);

    /// <summary>Bisher aufgenommene Frames.</summary>
    public int RecordedFrames => Volatile.Read(ref _length);

    /// <summary>
    /// Macht bereit (UI-Thread; legt den Speicher an). Schwelle in dBFS (−∞ … 0; sehr niedrig = sofort), längste
    /// Aufnahme in Sekunden, Stille bis zum automatischen Ende in Sekunden (0 = nur von Hand beenden).
    /// </summary>
    public void Arm(double thresholdDecibels = -40.0, double maximumSeconds = 30.0, double stopAfterSilenceSeconds = 0.0)
    {
        Volatile.Write(ref _state, (int)PadsRecorderState.Idle);
        int capacity = Math.Max(1, (int)(Math.Clamp(maximumSeconds, 0.1, 600.0) * SampleRate));
        if (_left.Length != capacity)
        {
            _left = new float[capacity];
            _right = new float[capacity];
        }

        _threshold = (float)Math.Pow(10.0, Math.Clamp(thresholdDecibels, -120.0, 0.0) / 20.0);
        _silenceLimit = stopAfterSilenceSeconds > 0.0 ? (int)(stopAfterSilenceSeconds * SampleRate) : int.MaxValue;
        _preWritten = 0;
        _quietFrames = 0;
        Volatile.Write(ref _length, 0);
        Volatile.Write(ref _state, (int)PadsRecorderState.Armed);
    }

    /// <summary>Beendet die Aufnahme (bzw. bricht das Warten ab).</summary>
    public void Stop()
    {
        int state = Volatile.Read(ref _state);
        int next = state == (int)PadsRecorderState.Recording ? (int)PadsRecorderState.Finished : (int)PadsRecorderState.Idle;
        Interlocked.CompareExchange(ref _state, next, state);
    }

    /// <summary>Verwirft alles.</summary>
    public void Reset() => Volatile.Write(ref _state, (int)PadsRecorderState.Idle);

    /// <summary>Schreibt einen Block (Audio-Thread).</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        int state = Volatile.Read(ref _state);
        if (state is not ((int)PadsRecorderState.Armed or (int)PadsRecorderState.Recording))
        {
            return;
        }

        int count = Math.Min(left.Length, right.Length);
        int frame = 0;
        if (state == (int)PadsRecorderState.Armed)
        {
            // Bis zur Schwelle: in den Vorlauf schreiben.
            for (; frame < count; frame++)
            {
                if (Math.Abs(left[frame]) >= _threshold || Math.Abs(right[frame]) >= _threshold)
                {
                    break;
                }

                int slot = (int)(_preWritten % _preLeft.Length);
                _preLeft[slot] = left[frame];
                _preRight[slot] = right[frame];
                _preWritten++;
            }

            if (frame == count)
            {
                return;
            }

            // Schwelle erreicht: den Vorlauf voranstellen.
            int preCount = (int)Math.Min(_preWritten, _preLeft.Length);
            for (int index = 0; index < preCount; index++)
            {
                int slot = (int)((_preWritten - preCount + index) % _preLeft.Length);
                _left[index] = _preLeft[slot];
                _right[index] = _preRight[slot];
            }

            Volatile.Write(ref _length, preCount);
            if (Interlocked.CompareExchange(ref _state, (int)PadsRecorderState.Recording, (int)PadsRecorderState.Armed) != (int)PadsRecorderState.Armed)
            {
                // Inzwischen abgebrochen.
                return;
            }
        }

        int length = _length;
        float quietLevel = _threshold * 0.5f;
        for (; frame < count; frame++)
        {
            if (length >= _left.Length)
            {
                Volatile.Write(ref _length, length);
                Interlocked.CompareExchange(ref _state, (int)PadsRecorderState.Finished, (int)PadsRecorderState.Recording);
                return;
            }

            _left[length] = left[frame];
            _right[length] = right[frame];
            length++;
            _quietFrames = Math.Abs(left[frame]) < quietLevel && Math.Abs(right[frame]) < quietLevel ? _quietFrames + 1 : 0;
            if (_quietFrames >= _silenceLimit)
            {
                // Nach der Stille beenden; die Stille selbst bleibt bis auf 50 ms weg.
                length = Math.Max(1, length - _quietFrames + (int)(0.05 * SampleRate));
                Volatile.Write(ref _length, length);
                Interlocked.CompareExchange(ref _state, (int)PadsRecorderState.Finished, (int)PadsRecorderState.Recording);
                return;
            }
        }

        Volatile.Write(ref _length, length);
    }

    /// <summary>Die Aufnahme als Klang (nach dem Ende; vorher eine Momentaufnahme); null, wenn nichts aufgenommen ist.</summary>
    public PadSample? TakeRecording(string name)
    {
        int length = RecordedFrames;
        if (length == 0 || State is PadsRecorderState.Idle or PadsRecorderState.Armed)
        {
            return null;
        }

        bool isStereo = !_left.AsSpan(0, length).SequenceEqual(_right.AsSpan(0, length));
        return new PadSample(name, _left[..length], isStereo ? _right[..length] : null, (int)Math.Round(SampleRate));
    }
}
