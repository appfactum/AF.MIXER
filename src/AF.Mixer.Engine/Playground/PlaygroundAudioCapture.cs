using AF.Mixer.Engine.Audio;

namespace AF.Mixer.Engine.Playground;

/// <summary>
/// Mikrofon-Aufnahme des Play-Bereichs für einen Audio-Körper: ein Endlos-Loop über 1, 2, 4 oder 8 Takte. Jeder
/// Durchlauf eines Takts wird mitgeschnitten; lag der Eingang dabei mindestens 30 ms über der Schwelle, ersetzt der
/// Mitschnitt am Ende des Durchlaufs den Takt im Loop (oder kommt im Modus „Dazu“ hinzu), sonst bleibt der Takt, wie er
/// ist. Gesperrte Takte bleiben unberührt. Nachklang bis 250 ms über das Taktende wird ausgeblendet mitgenommen, der
/// Anfang des Takts 5 ms überblendet. Der Loop spielt als Aufnahme-Clip des Körpers mit.
/// </summary>
/// <remarks>
/// Einstellen und Befehle im Bedien-Thread; <see cref="Process"/> im Audio-Thread ohne Speicheranforderung.
/// </remarks>
public sealed class PlaygroundAudioCapture
{
    /// <summary>Höchstzahl der Takte eines Loops.</summary>
    public const int MaximumBars = 8;

    /// <summary>Spalten (Min/Max-Paare) der Live-Wellenform des Takts, der gerade aufgenommen wird.</summary>
    public const int LivePeakCount = 128;

    private const double TailSeconds = 0.25;
    private const double FadeSeconds = 0.005;
    private const double MinimumSignalSeconds = 0.03;
    private const double EnvelopeReleaseSeconds = 0.01;

    private CaptureState? _state;
    private float _inputPeak;
    private int _inputChannel;
    private int _isStereo;
    private int _isArmed;
    private int _isMonitoring;
    private int _isOverdub;
    private float _threshold = 0.01f;
    private long _latencyFrames;
    private float[] _monitorLeft = [];
    private float[] _monitorRight = [];
    private int _monitorFrames;

    /// <summary>Eingangskanal (0 = Kanal 1).</summary>
    public int InputChannel
    {
        get => Volatile.Read(ref _inputChannel);
        set => Volatile.Write(ref _inputChannel, Math.Clamp(value, 0, LiveInputBuffer.MaximumChannelCount - 2));
    }

    /// <summary>Stereo: Kanal und der folgende als Paar.</summary>
    public bool IsStereo
    {
        get => Volatile.Read(ref _isStereo) != 0;
        set => Volatile.Write(ref _isStereo, value ? 1 : 0);
    }

    /// <summary>Aufnahme scharf: nur dann wird mitgeschnitten.</summary>
    public bool IsArmed
    {
        get => Volatile.Read(ref _isArmed) != 0;
        set => Volatile.Write(ref _isArmed, value ? 1 : 0);
    }

    /// <summary>Mithören: der Eingang klingt über den Spielplatz (einen Block später).</summary>
    public bool IsMonitoring
    {
        get => Volatile.Read(ref _isMonitoring) != 0;
        set => Volatile.Write(ref _isMonitoring, value ? 1 : 0);
    }

    /// <summary>„Dazu“: neue Durchläufe kommen zum Takt hinzu statt ihn zu ersetzen.</summary>
    public bool IsOverdub
    {
        get => Volatile.Read(ref _isOverdub) != 0;
        set => Volatile.Write(ref _isOverdub, value ? 1 : 0);
    }

    /// <summary>Schwelle in dBFS: darunter gilt ein Takt als nicht gespielt.</summary>
    public double ThresholdDecibels
    {
        get => 20.0 * Math.Log10(Math.Max(1e-6, Volatile.Read(ref _threshold)));
        set => Volatile.Write(ref _threshold, (float)Math.Pow(10.0, Math.Clamp(value, -80.0, 0.0) / 20.0));
    }

    /// <summary>Ein- und Ausgabe-Latenz in Frames: um so viel wird der Mitschnitt nach vorn verschoben.</summary>
    public long LatencyFrames
    {
        get => Interlocked.Read(ref _latencyFrames);
        set => Interlocked.Exchange(ref _latencyFrames, Math.Max(0L, value));
    }

    /// <summary>Takte des Loops (0 = nicht eingerichtet).</summary>
    public int BarCount => Volatile.Read(ref _state)?.BarCount ?? 0;

    /// <summary>Frames je Takt.</summary>
    public int BarFrames => Volatile.Read(ref _state)?.BarFrames ?? 0;

    /// <summary>Der Loop (links), genau eine Loop-Länge; nur lesen.</summary>
    public float[] LoopLeft => Volatile.Read(ref _state)?.LoopLeft ?? [];

    /// <summary>Der Loop (rechts), genau eine Loop-Länge; nur lesen.</summary>
    public float[] LoopRight => Volatile.Read(ref _state)?.LoopRight ?? [];

    /// <summary>Höchster Eingangspegel seit der letzten Abfrage (setzt zurück).</summary>
    public float TakeInputPeak() => Interlocked.Exchange(ref _inputPeak, 0f);

    /// <summary>Zählt hoch, sobald ein Takt neuen Inhalt bekommt (Wellenform neu zeichnen).</summary>
    public int BarVersion(int barIndex) => Volatile.Read(ref _state) is { } state && (uint)barIndex < (uint)state.BarCount ? Volatile.Read(ref state.Versions[barIndex]) : 0;

    /// <summary>Takt der Spielplatz-Uhr (absolut), in dem der Takt zuletzt aufgenommen wurde (−1 = nie).</summary>
    public long RecordedPass(int barIndex) => Volatile.Read(ref _state) is { } state && (uint)barIndex < (uint)state.BarCount ? Interlocked.Read(ref state.RecordedPasses[barIndex]) : -1;

    /// <summary>True, wenn der Loop irgendwo Aufnahme enthält.</summary>
    public bool HasAudio => Volatile.Read(ref _state) is { } state && Volatile.Read(ref state.RecordedMask) != 0;

    /// <summary>Takt, der gerade mitgeschnitten wird (−1 = keiner).</summary>
    public int RecordingBar => Volatile.Read(ref _state) is { } state ? Volatile.Read(ref state.CurrentBar) : -1;

    /// <summary>True, wenn im laufenden Durchlauf schon genug Signal war (der Takt wird ersetzt).</summary>
    public bool IsPassPlayed => Volatile.Read(ref _state) is { } state && Volatile.Read(ref state.CurrentPlayed) != 0;

    /// <summary>
    /// Richtet den Loop neu ein (leer) und hängt ihn als Aufnahme-Clip an den Körper (null: Aufnahme aus).
    /// </summary>
    /// <param name="target">Laufzeit des Audio-Körpers.</param>
    /// <param name="bars">Takte (1, 2, 4, 8).</param>
    /// <param name="tempo">Tempo (BPM).</param>
    /// <param name="sampleRate">Abtastrate der Engine.</param>
    /// <param name="maximumBlockSize">Größte Blockgröße (für das Mithören).</param>
    public void Configure(PlaygroundBodyRuntime? target, int bars, double tempo, double sampleRate, int maximumBlockSize)
    {
        CaptureState? previous = Volatile.Read(ref _state);
        previous?.Target?.SetTakeAudio(null);
        if (target is null)
        {
            Volatile.Write(ref _state, null);
            return;
        }

        CaptureState state = new(target, Math.Clamp(bars, 1, MaximumBars), Math.Max(20.0, tempo), sampleRate);
        if (_monitorLeft.Length < maximumBlockSize)
        {
            _monitorLeft = new float[maximumBlockSize];
            _monitorRight = new float[maximumBlockSize];
        }

        Volatile.Write(ref _state, state);
        target.SetTakeAudio(state.Clip);
    }

    /// <summary>Takt sperren oder freigeben (Bitmaske, Takt 1 = Bit 0).</summary>
    public void SetLockedBars(int mask)
    {
        if (Volatile.Read(ref _state) is { } state)
        {
            Volatile.Write(ref state.LockedMask, mask);
        }
    }

    /// <summary>Leert einen Takt (wirkt im nächsten Block).</summary>
    public void ClearBar(int barIndex)
    {
        if (Volatile.Read(ref _state) is { } state && (uint)barIndex < (uint)state.BarCount)
        {
            int bit = 1 << barIndex;
            int current;
            do
            {
                current = Volatile.Read(ref state.ClearRequestMask);
            }
            while (Interlocked.CompareExchange(ref state.ClearRequestMask, current | bit, current) != current);
        }
    }

    /// <summary>Leert den ganzen Loop (wirkt im nächsten Block).</summary>
    public void Clear()
    {
        if (Volatile.Read(ref _state) is { } state)
        {
            Volatile.Write(ref state.ClearRequestMask, (1 << state.BarCount) - 1);
        }
    }

    /// <summary>Kopie des Loops (links, rechts) zum Speichern.</summary>
    public (float[] Left, float[] Right) Snapshot() => (LoopLeft.ToArray(), LoopRight.ToArray());

    /// <summary>
    /// Kopiert die Live-Wellenform des Takts, der gerade aufgenommen wird (Min/Max-Paare, nur zur Anzeige), und liefert,
    /// wie viele Spalten davon schon aufgenommen sind (0: keine Aufnahme).
    /// </summary>
    public int CopyLivePeaks(float[] destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (Volatile.Read(ref _state) is not { } state || Volatile.Read(ref state.CurrentBar) < 0)
        {
            return 0;
        }

        int filled = Volatile.Read(ref state.LiveFilled);
        int length = Math.Min(destination.Length, filled * 2);
        Array.Copy(state.LivePeaks, destination, length);
        return length / 2;
    }

    /// <summary>Mithören: den Eingang des letzten Blocks in den Bus mischen (Audio-Thread, vor dem Eingang dieses Blocks).</summary>
    internal void MixMonitor(Span<float> busLeft, Span<float> busRight)
    {
        int frames = Math.Min(_monitorFrames, busLeft.Length);
        if (frames == 0 || !IsMonitoring)
        {
            return;
        }

        for (int frameIndex = 0; frameIndex < frames; frameIndex++)
        {
            busLeft[frameIndex] += _monitorLeft[frameIndex];
            busRight[frameIndex] += _monitorRight[frameIndex];
        }
    }

    /// <summary>
    /// Ein Block Eingang (Audio-Thread): Pegel, Mithören, Mitschnitt in die Takt-Durchläufe, Ersetzen am Taktende.
    /// </summary>
    /// <param name="input">Eingang des Interfaces (Block schon bereitgestellt).</param>
    /// <param name="blockStartBeat">Schlag der Spielplatz-Uhr am Blockanfang.</param>
    /// <param name="beatsPerFrame">Schläge je Frame.</param>
    /// <param name="frameCount">Frames des Blocks.</param>
    public void Process(LiveInputBuffer input, double blockStartBeat, double beatsPerFrame, int frameCount)
    {
        ArgumentNullException.ThrowIfNull(input);
        CaptureState? state = Volatile.Read(ref _state);
        _monitorFrames = 0;
        int channel = InputChannel;
        if (input.ChannelCount <= channel || state is null || frameCount > state.InputLeft.Length)
        {
            return;
        }

        Span<float> left = state.InputLeft.AsSpan(0, frameCount);
        Span<float> right = state.InputRight.AsSpan(0, frameCount);
        input.CopyChannel(channel, left);
        if (IsStereo && input.ChannelCount > channel + 1)
        {
            input.CopyChannel(channel + 1, right);
        }
        else
        {
            left.CopyTo(right);
        }

        float peak = 0f;
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(left[frameIndex]), MathF.Abs(right[frameIndex])));
        }

        float previousPeak;
        do
        {
            previousPeak = Volatile.Read(ref _inputPeak);
        }
        while (peak > previousPeak && Interlocked.CompareExchange(ref _inputPeak, peak, previousPeak) != previousPeak);

        if (IsMonitoring && _monitorLeft.Length >= frameCount)
        {
            left.CopyTo(_monitorLeft);
            right.CopyTo(_monitorRight);
            _monitorFrames = frameCount;
        }

        state.ApplyClearRequests();
        if (!IsArmed)
        {
            state.AbortPasses(IsOverdub);
            return;
        }

        double latencyBeats = LatencyFrames * beatsPerFrame;
        state.Record(left, right, blockStartBeat - latencyBeats, beatsPerFrame, Volatile.Read(ref _threshold), IsOverdub);
    }

    // Zustand eines eingerichteten Loops: Puffer fest angelegt, Durchläufe A und B im Wechsel (einer nimmt auf, der
    // vorige sammelt noch den Nachklang).
    private sealed class CaptureState
    {
        public readonly int BarCount;
        public readonly int BarFrames;
        public readonly int TailFrames;
        public readonly int FadeFrames;
        public readonly int SignalFrames;
        public readonly float EnvelopeDecay;
        public readonly float[] LoopLeft;
        public readonly float[] LoopRight;
        public readonly float[] InputLeft;
        public readonly float[] InputRight;
        public readonly int[] Versions = new int[MaximumBars];
        public readonly long[] RecordedPasses = [-1, -1, -1, -1, -1, -1, -1, -1];
        public readonly Pass[] Passes;
        public readonly PlaygroundAudioClip Clip;
        public readonly PlaygroundBodyRuntime? Target;
        public int LockedMask;
        public int ClearRequestMask;
        public int RecordedMask;
        public int CurrentBar = -1;
        public readonly float[] LivePeaks = new float[LivePeakCount * 2];
        public int LiveFilled;
        public int CurrentPlayed;
        private readonly double _framesPerBeat;
        private int _current = -1;
        private float _envelope;

        public CaptureState(PlaygroundBodyRuntime target, int bars, double tempo, double sampleRate)
        {
            Target = target;
            BarCount = bars;
            _framesPerBeat = sampleRate * 60.0 / tempo;
            BarFrames = (int)Math.Round(4.0 * _framesPerBeat);
            TailFrames = (int)(TailSeconds * sampleRate);
            FadeFrames = Math.Max(1, (int)(FadeSeconds * sampleRate));
            SignalFrames = (int)(MinimumSignalSeconds * sampleRate);
            EnvelopeDecay = (float)Math.Exp(-1.0 / (EnvelopeReleaseSeconds * sampleRate));
            LoopLeft = new float[BarFrames * bars];
            LoopRight = new float[BarFrames * bars];
            InputLeft = new float[8192];
            InputRight = new float[8192];
            Passes = [new Pass(BarFrames + TailFrames), new Pass(BarFrames + TailFrames)];
            Clip = new PlaygroundAudioClip(LoopLeft, LoopRight, bars * 4.0, 1f, isMuted: false);
        }

        // Leeren auf Wunsch der Bedienung (am Blockanfang, damit nichts halb gelöscht klingt).
        public void ApplyClearRequests()
        {
            int mask = Interlocked.Exchange(ref ClearRequestMask, 0);
            if (mask == 0)
            {
                return;
            }

            for (int barIndex = 0; barIndex < BarCount; barIndex++)
            {
                if ((mask & (1 << barIndex)) != 0)
                {
                    Array.Clear(LoopLeft, barIndex * BarFrames, BarFrames);
                    Array.Clear(LoopRight, barIndex * BarFrames, BarFrames);
                    Interlocked.Exchange(ref RecordedPasses[barIndex], -1);
                    Interlocked.Increment(ref Versions[barIndex]);
                }
            }

            Volatile.Write(ref RecordedMask, Volatile.Read(ref RecordedMask) & ~mask);
        }

        // Nicht scharf: laufende Durchläufe verwerfen.
        public void AbortPasses(bool isOverdub)
        {
            foreach (Pass pass in Passes)
            {
                // Ein schon zu Ende gespielter Takt (sammelt nur noch den Nachklang) zählt noch; der laufende entfällt.
                if (pass.IsTail)
                {
                    finish(pass, isOverdub);
                }

                pass.IsActive = false;
                pass.IsTail = false;
            }

            _current = -1;
            Volatile.Write(ref LiveFilled, 0);
            Volatile.Write(ref CurrentBar, -1);
            Volatile.Write(ref CurrentPlayed, 0);
        }

        public void Record(ReadOnlySpan<float> left, ReadOnlySpan<float> right, double startBeat, double beatsPerFrame, float threshold, bool isOverdub)
        {
            for (int frameIndex = 0; frameIndex < left.Length; frameIndex++)
            {
                double beat = startBeat + (frameIndex * beatsPerFrame);
                if (beat < 0)
                {
                    continue;
                }

                long absoluteBar = (long)Math.Floor(beat / 4.0);
                float sampleLeft = left[frameIndex];
                float sampleRight = right[frameIndex];

                // Nachklang des vorigen Durchlaufs.
                foreach (Pass pass in Passes)
                {
                    if (pass.IsTail)
                    {
                        pass.Left[BarFrames + pass.TailWritten] = sampleLeft;
                        pass.Right[BarFrames + pass.TailWritten] = sampleRight;
                        pass.TailWritten++;
                        if (pass.TailWritten >= TailFrames)
                        {
                            finish(pass, isOverdub);
                        }
                    }
                }

                Pass? current = _current >= 0 ? Passes[_current] : null;
                if (current is null || current.AbsoluteBar != absoluteBar)
                {
                    if (current is { IsActive: true })
                    {
                        current.IsTail = true;
                        current.TailWritten = 0;
                    }

                    int next = _current == 0 ? 1 : 0;
                    Pass fresh = Passes[next];
                    if (fresh.IsTail)
                    {
                        finish(fresh, isOverdub);
                    }

                    fresh.Start(absoluteBar, (int)(absoluteBar % BarCount));
                    Array.Clear(LivePeaks);
                    Volatile.Write(ref LiveFilled, 0);
                    _current = next;
                    current = fresh;
                    Volatile.Write(ref CurrentBar, current.Bar);
                    Volatile.Write(ref CurrentPlayed, 0);
                }

                int offset = (int)((beat - (absoluteBar * 4.0)) * _framesPerBeat);
                if ((uint)offset < (uint)BarFrames)
                {
                    current.Left[offset] = sampleLeft;
                    current.Right[offset] = sampleRight;

                    // Live-Wellenform für die Anzeige.
                    int column = (int)((long)offset * LivePeakCount / BarFrames);
                    float mono = 0.5f * (sampleLeft + sampleRight);
                    LivePeaks[column * 2] = MathF.Min(LivePeaks[column * 2], mono);
                    LivePeaks[(column * 2) + 1] = MathF.Max(LivePeaks[(column * 2) + 1], mono);
                    if (column + 1 > LiveFilled)
                    {
                        Volatile.Write(ref LiveFilled, column + 1);
                    }
                }

                float level = MathF.Max(MathF.Abs(sampleLeft), MathF.Abs(sampleRight));
                _envelope = level > _envelope ? level : _envelope * EnvelopeDecay;
                if (_envelope > threshold && ++current.SignalCount == SignalFrames)
                {
                    Volatile.Write(ref CurrentPlayed, 1);
                }
            }
        }

        // Ende eines Durchlaufs samt Nachklang: Takt ersetzen (oder dazu), wenn gespielt wurde und er nicht gesperrt ist.
        private void finish(Pass pass, bool isOverdub)
        {
            pass.IsTail = false;
            pass.IsActive = false;
            int bit = 1 << pass.Bar;
            if (pass.SignalCount < SignalFrames || (Volatile.Read(ref LockedMask) & bit) != 0)
            {
                return;
            }

            int loopFrames = LoopLeft.Length;
            int barStart = pass.Bar * BarFrames;
            for (int frameIndex = 0; frameIndex < BarFrames; frameIndex++)
            {
                int target = barStart + frameIndex;
                if (isOverdub)
                {
                    LoopLeft[target] += pass.Left[frameIndex];
                    LoopRight[target] += pass.Right[frameIndex];
                }
                else
                {
                    // Anfang überblenden, sonst ersetzen.
                    float gain = frameIndex < FadeFrames ? (frameIndex + 0.5f) / FadeFrames : 1f;
                    LoopLeft[target] = (LoopLeft[target] * (1f - gain)) + (pass.Left[frameIndex] * gain);
                    LoopRight[target] = (LoopRight[target] * (1f - gain)) + (pass.Right[frameIndex] * gain);
                }
            }

            // Nachklang ausgeblendet über den Anfang des nächsten Takts.
            for (int tailIndex = 0; tailIndex < TailFrames; tailIndex++)
            {
                int target = (barStart + BarFrames + tailIndex) % loopFrames;
                float gain = 1f - ((float)tailIndex / TailFrames);
                LoopLeft[target] += pass.Left[BarFrames + tailIndex] * gain;
                LoopRight[target] += pass.Right[BarFrames + tailIndex] * gain;
            }

            Interlocked.Exchange(ref RecordedPasses[pass.Bar], pass.AbsoluteBar);
            Interlocked.Increment(ref Versions[pass.Bar]);
            Volatile.Write(ref RecordedMask, Volatile.Read(ref RecordedMask) | bit);
        }
    }

    // Ein Takt-Durchlauf: Mitschnitt eines Takts plus Platz für den Nachklang.
    private sealed class Pass(int frames)
    {
        public readonly float[] Left = new float[frames];
        public readonly float[] Right = new float[frames];
        public long AbsoluteBar = -1;
        public int Bar;
        public int SignalCount;
        public int TailWritten;
        public bool IsActive;
        public bool IsTail;

        public void Start(long absoluteBar, int bar)
        {
            Array.Clear(Left);
            Array.Clear(Right);
            AbsoluteBar = absoluteBar;
            Bar = bar;
            SignalCount = 0;
            TailWritten = 0;
            IsActive = true;
            IsTail = false;
        }
    }
}
