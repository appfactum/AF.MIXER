using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playground;

/// <summary>
/// Klangerzeugung des Spielplatzes: spielt die Klangkörper (eigene Instrumente, unabhängig von den Spuren des
/// Projekts) mit ihren Schleifen taktgenau im Projekttempo, mischt sie auf einen eigenen Bus und stellt Summe und
/// Einzelkörper als Aufnahmequellen bereit. Läuft der Transport, folgt die Uhr der Projektposition; sonst läuft sie frei
/// weiter. Der Audio-Thread ruft <see cref="Process"/> einmal je Block vor den Knoten auf; keine Allokation, keine Sperre.
/// </summary>
public sealed class PlaygroundEngine
{
    /// <summary>Schläge je Takt (der Spielplatz rechnet in 4/4).</summary>
    public const double BeatsPerBar = 4.0;

    /// <summary>Länge des Rückblicks in Sekunden.</summary>
    public const double RetroSeconds = 60.0;

    private const double BuildUpSmoothingSeconds = 0.25;
    // Ein- und Ausblenden der Audio-Loops (gegen Knacken beim Wechsel).
    private const double AudioRampSeconds = 0.005;

    private const double GainSmoothingSeconds = 0.03;
    private const double MinimumHighPassHz = 20.0;
    private const double BuildUpOctaves = 8.0;
    private const double BeatEpsilon = 1e-9;

    private PlaygroundBodyRuntime[] _bodies = [];
    private int[] _chordOffsets = [0];
    private int _launchMode;
    private long _currentBeatBits;
    private double _freeBeat;
    private double _sampleRate = 48_000.0;
    private int _maximumBlockSize = 512;
    private float[] _busLeft = new float[512];
    private float[] _busRight = new float[512];
    private float[] _interleaved = new float[1024];
    private float _buildUpTarget;
    private double _buildUpCurrent;
    private double _highPassStateLeft;
    private double _highPassStateRight;
    private double _highPassInputLeft;
    private double _highPassInputRight;
    private float _peakLeft;
    private float _peakRight;
    private float[] _retroLeft = [];
    private float[] _retroRight = [];
    private long _retroWritten;
    private int _isMuted;
    private double _lastEndBeat = double.NaN;
    private double _lastBlockStartBeat;
    private double _lastBeatsPerFrame;

    /// <summary>Erzeugt die Klangerzeugung.</summary>
    public PlaygroundEngine()
    {
        Output.Configure(2);
    }

    /// <summary>Summe aller Klangkörper (Aufnahmequelle „Spielplatz“).</summary>
    public LiveInputBuffer Output { get; } = new(2);

    /// <summary>Mikrofon-Aufnahme des Play-Bereichs (Audio-Körper).</summary>
    public PlaygroundAudioCapture AudioCapture { get; } = new();

    /// <summary>
    /// Eingang dieses Blocks an die Mikrofon-Aufnahme (Audio-Thread, nach <see cref="Process"/> und nachdem der Eingang
    /// des Blocks bereitsteht).
    /// </summary>
    public void CaptureInput(LiveInputBuffer input, int frameCount) => AudioCapture.Process(input, _lastBlockStartBeat, _lastBeatsPerFrame, frameCount);

    /// <summary>Die Klangkörper (Bedien-Thread ersetzt die ganze Liste).</summary>
    public IReadOnlyList<PlaygroundBodyRuntime> Bodies => Volatile.Read(ref _bodies);

    /// <summary>Aktuelle Stelle der Uhr des Spielplatzes in Schlägen.</summary>
    public double CurrentBeat => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _currentBeatBits));

    /// <summary>Abtastrate, mit der Instrumente vorbereitet werden.</summary>
    public double SampleRate => _sampleRate;

    /// <summary>Größte Blockgröße, mit der Instrumente vorbereitet werden.</summary>
    public int MaximumBlockSize => _maximumBlockSize;

    /// <summary>Wann Plätze einsetzen.</summary>
    public PlaygroundLaunchMode LaunchMode
    {
        get => (PlaygroundLaunchMode)Volatile.Read(ref _launchMode);
        set => Volatile.Write(ref _launchMode, (int)value);
    }

    /// <summary>Aufbau 0 … 1: ein Hochpass steigt mit; 0 nach einem Aufbau = Drop (sofort zurück).</summary>
    public float BuildUp
    {
        get => Volatile.Read(ref _buildUpTarget);
        set => Volatile.Write(ref _buildUpTarget, Math.Clamp(value, 0f, 1f));
    }

    /// <summary>Stumm (z. B. während der Spielplatz geschlossen wird).</summary>
    public bool IsMuted
    {
        get => Volatile.Read(ref _isMuted) != 0;
        set => Volatile.Write(ref _isMuted, value ? 1 : 0);
    }

    /// <summary>True, wenn der Rückblick eingeschaltet ist.</summary>
    public bool IsRetroEnabled => Volatile.Read(ref _retroLeft).Length > 0;

    /// <summary>Höchster Pegel der Summe seit der letzten Abfrage (setzt zurück).</summary>
    public float TakePeak() => Math.Max(Interlocked.Exchange(ref _peakLeft, 0f), Interlocked.Exchange(ref _peakRight, 0f));

    /// <summary>Bereitet auf Abtastrate und Blockgröße vor (Bedien-Thread); bereitet auch die Instrumente neu vor.</summary>
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate > 0 ? sampleRate : 48_000.0;
        _maximumBlockSize = Math.Max(16, maximumBlockSize);
        _busLeft = new float[_maximumBlockSize];
        _busRight = new float[_maximumBlockSize];
        _interleaved = new float[_maximumBlockSize * 2];
        foreach (PlaygroundBodyRuntime body in Volatile.Read(ref _bodies))
        {
            body.Instrument.Prepare(_sampleRate, _maximumBlockSize);
            body.EnsureScratch(_maximumBlockSize);
        }
    }

    /// <summary>Ersetzt die Klangkörper (Bedien-Thread); Instrumente müssen mit <see cref="SampleRate"/> vorbereitet sein.</summary>
    public void SetBodies(IReadOnlyList<PlaygroundBodyRuntime> bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        foreach (PlaygroundBodyRuntime body in bodies)
        {
            body.EnsureScratch(_maximumBlockSize);
        }

        Volatile.Write(ref _bodies, [.. bodies]);
    }

    /// <summary>Halbtöne je Takt der Akkordfolge (relativ zum Grundton); leer = kein Transponieren.</summary>
    public void SetChordOffsets(IReadOnlyList<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(offsets);
        Volatile.Write(ref _chordOffsets, offsets.Count == 0 ? [0] : [.. offsets]);
    }

    /// <summary>
    /// Übernimmt Uhr und Rückblick einer vorigen Engine (Neuaufbau nach Strukturänderung, z. B. neue Spur): die Schleifen
    /// laufen im Takt weiter, und die letzten 60 Sekunden gehen nicht verloren. Vor dem ersten Block aufrufen.
    /// </summary>
    public void ContinueFrom(PlaygroundEngine previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        _freeBeat = previous._freeBeat;
        _lastEndBeat = previous._lastEndBeat;
        LaunchMode = previous.LaunchMode;
        if (previous.IsRetroEnabled && Math.Abs(previous._sampleRate - _sampleRate) < 0.5)
        {
            Interlocked.Exchange(ref _retroWritten, Interlocked.Read(ref previous._retroWritten));
            Volatile.Write(ref _retroRight, Volatile.Read(ref previous._retroRight));
            Volatile.Write(ref _retroLeft, Volatile.Read(ref previous._retroLeft));
        }
    }

    /// <summary>Schaltet den Rückblick ein (2 × 60 s Stereo, etwa 23 MB bei 48 kHz); mehrfacher Aufruf schadet nicht.</summary>
    public void EnableRetro()
    {
        if (IsRetroEnabled)
        {
            return;
        }

        int length = (int)(RetroSeconds * _sampleRate);
        Interlocked.Exchange(ref _retroWritten, 0);
        Volatile.Write(ref _retroRight, new float[length]);
        Volatile.Write(ref _retroLeft, new float[length]);
    }

    /// <summary>
    /// Kopiert die letzten <paramref name="seconds"/> Sekunden der Summe (Bedien-Thread). Liefert auch die Stelle im
    /// Projekt in Samples, an der die Kopie endet (für das Anlegen als Clip).
    /// </summary>
    public (float[] Left, float[] Right) CopyRetro(double seconds)
    {
        float[] left = Volatile.Read(ref _retroLeft);
        float[] right = Volatile.Read(ref _retroRight);
        if (left.Length == 0)
        {
            return ([], []);
        }

        long written = Interlocked.Read(ref _retroWritten);
        int count = (int)Math.Min(Math.Min(written, left.Length), Math.Max(0.0, seconds) * _sampleRate);
        float[] copyLeft = new float[count];
        float[] copyRight = new float[count];
        long start = written - count;
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            int ringIndex = (int)((start + frameIndex) % left.Length);
            copyLeft[frameIndex] = left[ringIndex];
            copyRight[frameIndex] = right[ringIndex];
        }

        return (copyLeft, copyRight);
    }

    /// <summary>
    /// Rechnet einen Block (Audio-Thread, vor den Knoten): Uhr, Einsätze, Noten, Instrumente, Bus, Aufbau, Ausgaben.
    /// </summary>
    /// <param name="blockStartSample">Position des Transports am Blockanfang.</param>
    /// <param name="frameCount">Frames des Blocks.</param>
    /// <param name="isTransportPlaying">True, wenn der Transport läuft (die Uhr folgt dann dem Projekt).</param>
    /// <param name="tempoMap">Tempo des Projekts.</param>
    public void Process(long blockStartSample, int frameCount, bool isTransportPlaying, TempoMap tempoMap)
    {
        ArgumentNullException.ThrowIfNull(tempoMap);
        frameCount = Math.Min(frameCount, _busLeft.Length);
        double startBeat = isTransportPlaying ? tempoMap.SampleToBeat(blockStartSample, _sampleRate) : _freeBeat;
        double beatsPerFrame = tempoMap.TempoAt(Math.Max(0.0, startBeat)) / 60.0 / _sampleRate;
        double endBeat = startBeat + (frameCount * beatsPerFrame);
        // Sprung der Uhr (Transport gestartet, gespult, Schleife): laufende Plätze rasten auf das Raster ihrer Länge ein.
        bool isJump = double.IsNaN(_lastEndBeat) || Math.Abs(startBeat - _lastEndBeat) > beatsPerFrame * 2.0;
        _lastEndBeat = endBeat;
        _freeBeat = endBeat;
        _lastBlockStartBeat = startBeat;
        _lastBeatsPerFrame = beatsPerFrame;
        Interlocked.Exchange(ref _currentBeatBits, BitConverter.DoubleToInt64Bits(startBeat));

        Span<float> busLeft = _busLeft.AsSpan(0, frameCount);
        Span<float> busRight = _busRight.AsSpan(0, frameCount);
        busLeft.Clear();
        busRight.Clear();
        PlaygroundBodyRuntime[] bodies = Volatile.Read(ref _bodies);
        int[] chordOffsets = Volatile.Read(ref _chordOffsets);
        PlaygroundLaunchMode launchMode = LaunchMode;
        float gainStep = (float)(1.0 - Math.Exp(-1.0 / (GainSmoothingSeconds * _sampleRate)));
        float audioRampStep = (float)(1.0 / (AudioRampSeconds * _sampleRate));
        for (int bodyIndex = 0; bodyIndex < bodies.Length; bodyIndex++)
        {
            processBody(bodies[bodyIndex], bodyIndex, startBeat, endBeat, beatsPerFrame, frameCount, chordOffsets, launchMode, tempoMap, busLeft, busRight, gainStep, audioRampStep, isJump);
        }

        AudioCapture.MixMonitor(busLeft, busRight);
        applyBuildUp(busLeft, busRight);
        if (IsMuted)
        {
            busLeft.Clear();
            busRight.Clear();
        }

        float peakLeft = 0f;
        float peakRight = 0f;
        Span<float> interleaved = _interleaved.AsSpan(0, frameCount * 2);
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            interleaved[frameIndex * 2] = busLeft[frameIndex];
            interleaved[(frameIndex * 2) + 1] = busRight[frameIndex];
            peakLeft = MathF.Max(peakLeft, MathF.Abs(busLeft[frameIndex]));
            peakRight = MathF.Max(peakRight, MathF.Abs(busRight[frameIndex]));
        }

        Output.Write(interleaved, 2);
        writeRetro(busLeft, busRight);
        if (peakLeft > Volatile.Read(ref _peakLeft))
        {
            Volatile.Write(ref _peakLeft, peakLeft);
        }

        if (peakRight > Volatile.Read(ref _peakRight))
        {
            Volatile.Write(ref _peakRight, peakRight);
        }
    }

    /// <summary>Mischt den zuletzt gerechneten Block auf den verschachtelten Ausgang (Audio-Thread, nach dem Master).</summary>
    public void MixInto(Span<float> interleavedDestination, int frameCount)
    {
        int count = Math.Min(frameCount, _busLeft.Length);
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            interleavedDestination[frameIndex * 2] += _busLeft[frameIndex];
            interleavedDestination[(frameIndex * 2) + 1] += _busRight[frameIndex];
        }
    }

    /// <summary>
    /// Nächster Einsatzpunkt ab <paramref name="beat"/>: nächster Taktanfang, der übernächste oder das Ende der längsten
    /// laufenden Schleife (ohne laufende Schleife: nächster Taktanfang).
    /// </summary>
    public static double NextLaunchBeat(double beat, PlaygroundLaunchMode mode, PlaygroundBodyRuntime? body)
    {
        double nextBar = Math.Ceiling((beat - BeatEpsilon) / BeatsPerBar) * BeatsPerBar;
        switch (mode)
        {
            case PlaygroundLaunchMode.TwoBars:
                return nextBar + BeatsPerBar;
            case PlaygroundLaunchMode.LoopEnd when body is not null:
                double latest = double.NaN;
                PlaygroundPattern?[] patterns = body.Patterns;
                int activeMask = body.ActiveMaskField;
                for (int slotIndex = 0; slotIndex < patterns.Length; slotIndex++)
                {
                    if ((activeMask & (1 << slotIndex)) != 0 && patterns[slotIndex] is { } pattern)
                    {
                        double start = body.SlotStartBeats[slotIndex];
                        double passes = Math.Ceiling(((beat - start) / pattern.LengthBeats) - BeatEpsilon);
                        double end = start + (Math.Max(0.0, passes) * pattern.LengthBeats);
                        latest = double.IsNaN(latest) ? end : Math.Max(latest, end);
                    }
                }

                return double.IsNaN(latest) ? nextBar : latest;
            default:
                return nextBar;
        }
    }

    // Ein Klangkörper: Wechsel der Plätze, Noten des Blocks, Instrument in Abschnitten, Verstärkung, Bus und Einzelausgabe.
    private static void processBody(PlaygroundBodyRuntime body, int bodyIndex, double startBeat, double endBeat, double beatsPerFrame, int frameCount, int[] chordOffsets, PlaygroundLaunchMode launchMode, TempoMap tempoMap, Span<float> busLeft, Span<float> busRight, float gainStep, float audioRampStep, bool isJump)
    {
        body.EventCount = 0;
        if (body.TakeStopRequest())
        {
            releaseHeld(body, -1, 0);
        }

        if (isJump)
        {
            releaseHeld(body, -1, 0);
            Volatile.Write(ref body.PendingSwitchBeatField, double.NaN);
            PlaygroundPattern?[] current = body.Patterns;
            for (int slotIndex = 0; slotIndex < current.Length; slotIndex++)
            {
                if (current[slotIndex] is { } pattern)
                {
                    Volatile.Write(ref body.SlotStartBeats[slotIndex], Math.Floor(startBeat / pattern.LengthBeats) * pattern.LengthBeats);
                }
            }
        }

        // Wechsel der Plätze: am Einsatzpunkt (Takt, zwei Takte oder Schleifenende), Ausschalten ebenso.
        int desired = body.DesiredMask;
        int active = body.ActiveMaskField;
        double switchBeat = double.NaN;
        if (desired != active)
        {
            double pending = body.PendingSwitchBeatField;
            if (double.IsNaN(pending) || pending < startBeat - beatsPerFrame || pending > startBeat + (16.0 * BeatsPerBar))
            {
                pending = active == 0 ? NextLaunchBeat(startBeat, PlaygroundLaunchMode.NextBar, body) : NextLaunchBeat(startBeat, launchMode, body);
                Volatile.Write(ref body.PendingSwitchBeatField, pending);
            }

            if (pending < endBeat)
            {
                switchBeat = Math.Max(pending, startBeat);
            }
        }
        else if (!double.IsNaN(body.PendingSwitchBeatField))
        {
            Volatile.Write(ref body.PendingSwitchBeatField, double.NaN);
        }

        PlaygroundPattern?[] patterns = body.Patterns;
        int maskBefore = active;
        int maskAfter = active;
        int audioSwitchFrame = frameCount;
        if (double.IsNaN(switchBeat))
        {
            scheduleSegment(body, bodyIndex, patterns, active, startBeat, endBeat, startBeat, beatsPerFrame, chordOffsets);
        }
        else
        {
            scheduleSegment(body, bodyIndex, patterns, active, startBeat, switchBeat, startBeat, beatsPerFrame, chordOffsets);
            int switchFrame = frameOf(switchBeat, startBeat, beatsPerFrame, frameCount);
            for (int slotIndex = 0; slotIndex < PlaygroundDefinition.SlotCount; slotIndex++)
            {
                int bit = 1 << slotIndex;
                if ((active & bit) != 0 && (desired & bit) == 0)
                {
                    releaseHeld(body, slotIndex, switchFrame);
                }
                else if ((active & bit) == 0 && (desired & bit) != 0)
                {
                    Volatile.Write(ref body.SlotStartBeats[slotIndex], switchBeat);
                }
            }

            Volatile.Write(ref body.ActiveMaskField, desired);
            Volatile.Write(ref body.PendingSwitchBeatField, double.NaN);
            maskAfter = desired;
            audioSwitchFrame = switchFrame;
            scheduleSegment(body, bodyIndex, patterns, desired, switchBeat, endBeat, startBeat, beatsPerFrame, chordOffsets);
        }

        // Loop-Aufnahme des Play-Bereichs: läuft im Raster ihrer Länge ab Schlag 0, unabhängig von den Plätzen. Eine neue
        // Fassung lässt klingende Noten auslaufen; endet die Aufnahme, verstummen sie.
        PlaygroundPattern? take = body.TakePattern;
        if (take is null && body.PlayedTakePattern is not null)
        {
            releaseHeld(body, PlaygroundBodyRuntime.TakeSlotIndex, 0);
        }

        body.PlayedTakePattern = take;

        if (take is not null)
        {
            schedulePattern(body, bodyIndex, take, PlaygroundBodyRuntime.TakeSlotIndex, 0.0, startBeat, endBeat, startBeat, beatsPerFrame, chordOffsets);
        }

        // Fällige Note-Offs der Schleifen.
        for (int heldIndex = body.HeldCount - 1; heldIndex >= 0; heldIndex--)
        {
            if (body.HeldOffBeats[heldIndex] < endBeat)
            {
                addEvent(body, new MidiEvent(frameOf(body.HeldOffBeats[heldIndex], startBeat, beatsPerFrame, frameCount), MidiEventType.NoteOff, body.HeldNotes[heldIndex], 0f));
                removeHeld(body, heldIndex);
            }
        }

        // Live gespielte Noten am Blockanfang.
        while (body.EventCount < PlaygroundBodyRuntime.MaximumEventsPerBlock && body.TryDequeueLiveEvent(out MidiEvent liveEvent))
        {
            addEvent(body, liveEvent);
        }

        sortEvents(body);
        if (body.Instrument is ITempoAwareInstrument tempoAware)
        {
            tempoAware.SetTempo(tempoMap.TempoAt(Math.Max(0.0, startBeat)));
        }

        if (body.Instrument is ITransportAwareInstrument transportAware)
        {
            transportAware.SetTransport(startBeat, true);
        }

        Span<float> left = body.ScratchLeft.AsSpan(0, frameCount);
        Span<float> right = body.ScratchRight.AsSpan(0, frameCount);
        int rendered = 0;
        for (int eventIndex = 0; eventIndex < body.EventCount; eventIndex++)
        {
            MidiEvent midiEvent = body.Events[eventIndex];
            int eventFrame = Math.Clamp(midiEvent.SampleOffset, rendered, frameCount);
            if (eventFrame > rendered)
            {
                body.Instrument.Render(left[rendered..eventFrame], right[rendered..eventFrame]);
                rendered = eventFrame;
            }

            body.Instrument.HandleEvent(in midiEvent);
        }

        if (rendered < frameCount)
        {
            body.Instrument.Render(left[rendered..], right[rendered..]);
        }

        mixAudio(body, left, right, startBeat, beatsPerFrame, maskBefore, maskAfter, audioSwitchFrame, audioRampStep);

        // Verstärkung gleitet zum Ziel (Lage, Tiefe, Lautstärke, Pegelabgleich); in Bus und Einzelausgabe.
        float targetLeft = body.TargetLeftGain * body.LevelTrim;
        float targetRight = body.TargetRightGain * body.LevelTrim;
        float currentLeft = body.CurrentLeftGain;
        float currentRight = body.CurrentRightGain;
        float peakLeft = 0f;
        float peakRight = 0f;
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            currentLeft += (targetLeft - currentLeft) * gainStep;
            currentRight += (targetRight - currentRight) * gainStep;
            float sampleLeft = left[frameIndex] * currentLeft;
            float sampleRight = right[frameIndex] * currentRight;
            left[frameIndex] = sampleLeft;
            right[frameIndex] = sampleRight;
            busLeft[frameIndex] += sampleLeft;
            busRight[frameIndex] += sampleRight;
            peakLeft = MathF.Max(peakLeft, MathF.Abs(sampleLeft));
            peakRight = MathF.Max(peakRight, MathF.Abs(sampleRight));
        }

        body.CurrentLeftGain = currentLeft;
        body.CurrentRightGain = currentRight;
        body.ReportPeaks(peakLeft, peakRight);
        body.Output.WriteChannel(0, left, false);
        body.Output.WriteChannel(1, right, true);
    }

    // Audio-Loops der Plätze (und die Mikrofon-Aufnahme) in den Block mischen: Stelle aus dem Schlag, also im Takt auch bei
    // einer Fassung, die noch für ein anderes Tempo gerechnet ist; Ein- und Ausschalten mit kurzer Rampe statt Knacken.
    private static void mixAudio(PlaygroundBodyRuntime body, Span<float> left, Span<float> right, double startBeat, double beatsPerFrame, int maskBefore, int maskAfter, int switchFrame, float rampStep)
    {
        PlaygroundAudioClip?[] clips = body.AudioClips;
        float[] gains = body.AudioSlotGains;
        int frameCount = left.Length;
        for (int slotIndex = 0; slotIndex <= PlaygroundDefinition.SlotCount; slotIndex++)
        {
            bool isTake = slotIndex == PlaygroundDefinition.SlotCount;
            PlaygroundAudioClip? clip = isTake ? body.TakeAudio : clips[slotIndex];
            float gain = gains[slotIndex];
            if (clip is null)
            {
                gains[slotIndex] = 0f;
                continue;
            }

            bool onBefore = !clip.IsMuted && (isTake || (maskBefore & (1 << slotIndex)) != 0);
            bool onAfter = !clip.IsMuted && (isTake || (maskAfter & (1 << slotIndex)) != 0);
            if (!onBefore && !onAfter && gain <= 0f)
            {
                continue;
            }

            double slotStart = isTake ? 0.0 : body.SlotStartBeats[slotIndex];
            double lengthBeats = clip.LengthBeats;
            float[] clipLeft = clip.Left;
            float[] clipRight = clip.Right;
            int clipFrames = clipLeft.Length;
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                float target = (frameIndex < switchFrame ? onBefore : onAfter) ? 1f : 0f;
                gain = target > gain ? MathF.Min(target, gain + rampStep) : MathF.Max(target, gain - rampStep);
                if (gain <= 0f)
                {
                    continue;
                }

                double beat = startBeat + (frameIndex * beatsPerFrame) - slotStart;
                double phase = beat / lengthBeats;
                phase -= Math.Floor(phase);
                double position = phase * clipFrames;
                int index = (int)position;
                if (index >= clipFrames)
                {
                    index = 0;
                }

                int next = index + 1 < clipFrames ? index + 1 : 0;
                float fraction = (float)(position - index);
                float scale = gain * clip.Gain;
                left[frameIndex] += (clipLeft[index] + ((clipLeft[next] - clipLeft[index]) * fraction)) * scale;
                right[frameIndex] += (clipRight[index] + ((clipRight[next] - clipRight[index]) * fraction)) * scale;
            }

            gains[slotIndex] = gain;
        }
    }

    // Noten aller laufenden Plätze, deren Start in [segmentStart, segmentEnd) fällt.
    private static void scheduleSegment(PlaygroundBodyRuntime body, int bodyIndex, PlaygroundPattern?[] patterns, int mask, double segmentStart, double segmentEnd, double blockStart, double beatsPerFrame, int[] chordOffsets)
    {
        if (mask == 0 || segmentEnd <= segmentStart)
        {
            return;
        }

        for (int slotIndex = 0; slotIndex < patterns.Length; slotIndex++)
        {
            if ((mask & (1 << slotIndex)) != 0 && patterns[slotIndex] is { } pattern)
            {
                schedulePattern(body, bodyIndex, pattern, slotIndex, body.SlotStartBeats[slotIndex], segmentStart, segmentEnd, blockStart, beatsPerFrame, chordOffsets);
            }
        }
    }

    // Noten einer Schleife (ab slotStart im Raster ihrer Länge), deren Start in [segmentStart, segmentEnd) fällt.
    private static void schedulePattern(PlaygroundBodyRuntime body, int bodyIndex, PlaygroundPattern pattern, int slotIndex, double slotStart, double segmentStart, double segmentEnd, double blockStart, double beatsPerFrame, int[] chordOffsets)
    {
        if (pattern.IsMuted || pattern.Notes.Length == 0 || segmentEnd <= segmentStart)
        {
            return;
        }

        int blockFrames = body.ScratchLeft.Length;
        double length = pattern.LengthBeats;
        double firstPass = Math.Floor((segmentStart - slotStart) / length);
        double lastPass = Math.Floor((segmentEnd - slotStart) / length);
        for (double pass = Math.Max(0.0, firstPass); pass <= lastPass; pass++)
        {
            double passStart = slotStart + (pass * length);
            foreach (PlaygroundPatternNote note in pattern.Notes)
            {
                double noteBeat = passStart + note.StartBeat;
                if (noteBeat < segmentStart - BeatEpsilon || noteBeat >= segmentEnd - BeatEpsilon)
                {
                    continue;
                }

                if (note.Probability < 1f && chance(bodyIndex, slotIndex, note, (long)pass) >= note.Probability)
                {
                    continue;
                }

                int noteNumber = note.NoteNumber;
                if (pattern.FollowsChords && !body.IsDrumKit && chordOffsets.Length > 0)
                {
                    long bar = (long)Math.Floor(noteBeat / BeatsPerBar);
                    noteNumber = Math.Clamp(noteNumber + chordOffsets[(int)(((bar % chordOffsets.Length) + chordOffsets.Length) % chordOffsets.Length)], 0, 127);
                }

                int frame = frameOf(noteBeat, blockStart, beatsPerFrame, blockFrames);
                // Gleiche Note noch gehalten: erst beenden, damit sie neu anschlägt.
                for (int heldIndex = body.HeldCount - 1; heldIndex >= 0; heldIndex--)
                {
                    if (body.HeldNotes[heldIndex] == noteNumber)
                    {
                        addEvent(body, new MidiEvent(frame, MidiEventType.NoteOff, noteNumber, 0f));
                        removeHeld(body, heldIndex);
                    }
                }

                if (body.HeldCount < PlaygroundBodyRuntime.MaximumHeldNotes)
                {
                    addEvent(body, new MidiEvent(frame, MidiEventType.NoteOn, noteNumber, note.Velocity));
                    body.HeldNotes[body.HeldCount] = noteNumber;
                    body.HeldOffBeats[body.HeldCount] = noteBeat + note.LengthBeats;
                    body.HeldSlots[body.HeldCount] = slotIndex;
                    body.HeldCount++;
                }
            }
        }
    }

    // Gleiche Stelle im Lauf = gleiches Ergebnis (wiederholbar, ohne Zufallsquelle im Audio-Thread).
    private static float chance(int bodyIndex, int slotIndex, PlaygroundPatternNote note, long pass)
    {
        ulong hash = 1469598103934665603UL;
        hash = (hash ^ (ulong)bodyIndex) * 1099511628211UL;
        hash = (hash ^ (ulong)slotIndex) * 1099511628211UL;
        hash = (hash ^ (ulong)BitConverter.DoubleToInt64Bits(note.StartBeat)) * 1099511628211UL;
        hash = (hash ^ (ulong)note.NoteNumber) * 1099511628211UL;
        hash = (hash ^ (ulong)pass) * 1099511628211UL;
        hash ^= hash >> 29;
        return (hash & 0xFFFFFF) / (float)0x1000000;
    }

    // Beendet gehaltene Noten eines Platzes (−1 = alle).
    private static void releaseHeld(PlaygroundBodyRuntime body, int slotIndex, int frame)
    {
        for (int heldIndex = body.HeldCount - 1; heldIndex >= 0; heldIndex--)
        {
            if (slotIndex < 0 || body.HeldSlots[heldIndex] == slotIndex)
            {
                addEvent(body, new MidiEvent(frame, MidiEventType.NoteOff, body.HeldNotes[heldIndex], 0f));
                removeHeld(body, heldIndex);
            }
        }
    }

    private static void removeHeld(PlaygroundBodyRuntime body, int heldIndex)
    {
        int last = body.HeldCount - 1;
        body.HeldNotes[heldIndex] = body.HeldNotes[last];
        body.HeldOffBeats[heldIndex] = body.HeldOffBeats[last];
        body.HeldSlots[heldIndex] = body.HeldSlots[last];
        body.HeldCount = last;
    }

    private static void addEvent(PlaygroundBodyRuntime body, MidiEvent midiEvent)
    {
        if (body.EventCount < PlaygroundBodyRuntime.MaximumEventsPerBlock)
        {
            body.Events[body.EventCount++] = midiEvent;
        }
    }

    // Stabil nach Frame sortieren (Einfügen; wenige Ereignisse), bei gleichem Frame Note-Off vor Note-On.
    private static void sortEvents(PlaygroundBodyRuntime body)
    {
        MidiEvent[] events = body.Events;
        for (int index = 1; index < body.EventCount; index++)
        {
            MidiEvent current = events[index];
            int position = index - 1;
            while (position >= 0 && comesAfter(events[position], current))
            {
                events[position + 1] = events[position];
                position--;
            }

            events[position + 1] = current;
        }
    }

    private static bool comesAfter(in MidiEvent first, in MidiEvent second)
        => first.SampleOffset > second.SampleOffset
            || (first.SampleOffset == second.SampleOffset && first.EventType == MidiEventType.NoteOn && second.EventType == MidiEventType.NoteOff);

    private static int frameOf(double beat, double blockStart, double beatsPerFrame, int frameCount)
        => Math.Clamp((int)Math.Floor((beat - blockStart) / beatsPerFrame), 0, Math.Max(0, frameCount - 1));

    // Aufbau: Hochpass steigt mit dem Halten; Loslassen nach einem Aufbau springt zurück (Drop).
    private void applyBuildUp(Span<float> left, Span<float> right)
    {
        double target = Volatile.Read(ref _buildUpTarget);
        if (target <= 0.0 && _buildUpCurrent > 0.15)
        {
            _buildUpCurrent = 0.0;
        }
        else
        {
            double step = 1.0 - Math.Exp(-left.Length / (BuildUpSmoothingSeconds * _sampleRate));
            _buildUpCurrent += (target - _buildUpCurrent) * step;
        }

        if (_buildUpCurrent < 0.001)
        {
            _highPassStateLeft = 0.0;
            _highPassStateRight = 0.0;
            _highPassInputLeft = left.Length > 0 ? left[^1] : 0.0;
            _highPassInputRight = right.Length > 0 ? right[^1] : 0.0;
            return;
        }

        double cutoff = MinimumHighPassHz * Math.Pow(2.0, _buildUpCurrent * BuildUpOctaves);
        double timeConstant = 1.0 / (2.0 * Math.PI * cutoff);
        double coefficient = timeConstant / (timeConstant + (1.0 / _sampleRate));
        float lift = (float)(1.0 + (0.4 * _buildUpCurrent));
        for (int frameIndex = 0; frameIndex < left.Length; frameIndex++)
        {
            double inputLeft = left[frameIndex];
            double inputRight = right[frameIndex];
            _highPassStateLeft = coefficient * (_highPassStateLeft + inputLeft - _highPassInputLeft);
            _highPassStateRight = coefficient * (_highPassStateRight + inputRight - _highPassInputRight);
            _highPassInputLeft = inputLeft;
            _highPassInputRight = inputRight;
            left[frameIndex] = (float)_highPassStateLeft * lift;
            right[frameIndex] = (float)_highPassStateRight * lift;
        }
    }

    private void writeRetro(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        float[] retroLeft = Volatile.Read(ref _retroLeft);
        float[] retroRight = Volatile.Read(ref _retroRight);
        if (retroLeft.Length == 0 || retroRight.Length != retroLeft.Length)
        {
            return;
        }

        long written = Interlocked.Read(ref _retroWritten);
        for (int frameIndex = 0; frameIndex < left.Length; frameIndex++)
        {
            int ringIndex = (int)((written + frameIndex) % retroLeft.Length);
            retroLeft[ringIndex] = left[frameIndex];
            retroRight[ringIndex] = right[frameIndex];
        }

        Interlocked.Exchange(ref _retroWritten, written + left.Length);
    }
}
