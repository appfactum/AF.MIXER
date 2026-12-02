using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Parameter-Locks und Spielweise eines Schlags.</summary>
/// <param name="Modifiers">Tonhöhe, Filter, Start, Länge.</param>
/// <param name="Articulation">0 = Spielweise des Pads, 1 = Flam, 2 = Drag.</param>
internal readonly record struct PadHitLocks(PadHitModifiers Modifiers, int Articulation)
{
    /// <summary>Ohne Locks.</summary>
    public static PadHitLocks None { get; } = new(PadHitModifiers.None, 0);
}

/// <summary>Mischen (Pad-Effekte, Busse, Sends, Summe), Spielweisen, Parameter-Locks und das Rechnen je Block.</summary>
public sealed partial class PadsInstrument
{
    private const int MaximumScheduledHits = 128;

    private readonly AudioEffect?[] _padEffects = new AudioEffect?[PadsParameters.PadCount * PadSettings.MaximumEffects];
    private readonly AudioEffect?[] _busEffects = new AudioEffect?[PadsParameters.BusCount * PadsBusSettings.MaximumEffects];
    private readonly bool[] _padDirect = new bool[PadsParameters.PadCount];
    private readonly bool[] _padUsed = new bool[PadsParameters.PadCount];
    private readonly int[] _usedPads = new int[PadsParameters.PadCount];
    private readonly bool[] _padAudible = new bool[PadsParameters.PadCount];
    private readonly float[] _busLeftGain = new float[PadsParameters.BusCount];
    private readonly float[] _busRightGain = new float[PadsParameters.BusCount];
    private readonly bool[] _busSeparate = new bool[PadsParameters.BusCount];
    private readonly bool[] _busActive = new bool[PadsParameters.BusCount];
    private readonly float[] _lockValues = new float[128 * ParameterLockKind.Count];
    private readonly int[] _lockMasks = new int[128];
    private readonly bool[] _rollHeld = new bool[128];
    private readonly ScheduledHit[] _scheduled = new ScheduledHit[MaximumScheduledHits];
    private AudioEffect? _masterEffect;
    private float[][] _padLeft = [];
    private float[][] _padRight = [];
    private float[][] _busLeft = [];
    private float[][] _busRight = [];
    private int _blockCapacity;
    private int _usedPadCount;
    private int _scheduledCount;
    private long _renderedFrames;
    private int _lastBlockFrames;

    /// <summary>
    /// Ausgang eines Busses, der als eigener Mixer-Kanal hinausgeht (nach dem letzten Block); false, wenn der Bus in
    /// die Summe des Instruments läuft.
    /// </summary>
    public bool TryGetBusOutput(int bus, out ReadOnlySpan<float> left, out ReadOnlySpan<float> right)
    {
        if ((uint)bus >= PadsParameters.BusCount || !_busSeparate[bus] || _busLeft.Length == 0)
        {
            left = default;
            right = default;
            return false;
        }

        left = _busLeft[bus].AsSpan(0, _lastBlockFrames);
        right = _busRight[bus].AsSpan(0, _lastBlockFrames);
        return true;
    }

    /// <inheritdoc />
    public void RenderBlock(ReadOnlySpan<MidiEvent> events, Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        if (frameCount > _blockCapacity)
        {
            // Größer als vorbereitet (nur ohne Engine denkbar): in Teilen rechnen.
            int offset = 0;
            int eventStart = 0;
            while (offset < frameCount)
            {
                int length = Math.Min(Math.Max(1, _blockCapacity), frameCount - offset);
                int eventEnd = eventStart;
                while (eventEnd < events.Length && events[eventEnd].SampleOffset < offset + length)
                {
                    eventEnd++;
                }

                RenderPart(events[eventStart..eventEnd], offset, leftChannel.Slice(offset, length), rightChannel.Slice(offset, length), timing);
                eventStart = eventEnd;
                offset += length;
            }

            return;
        }

        RenderPart(events, 0, leftChannel[..frameCount], rightChannel[..frameCount], timing);
    }

    private void RenderPart(ReadOnlySpan<MidiEvent> events, int eventOrigin, Span<float> left, Span<float> right, in EffectTiming timing)
    {
        int frameCount = left.Length;
        left.Clear();
        right.Clear();
        for (int bus = 0; bus < PadsParameters.BusCount; bus++)
        {
            _busLeft[bus].AsSpan(0, frameCount).Clear();
            _busRight[bus].AsSpan(0, frameCount).Clear();
        }

        for (int index = 0; index < _usedPadCount; index++)
        {
            _padUsed[_usedPads[index]] = false;
        }

        _usedPadCount = 0;
        Array.Clear(_busActive);

        // Bis zum nächsten Ereignis oder geplanten Schlag rechnen, dann auslösen (abtastgenau).
        int position = 0;
        int eventIndex = 0;
        while (true)
        {
            _currentOffset = position;
            while (eventIndex < events.Length && events[eventIndex].SampleOffset - eventOrigin <= position)
            {
                HandleEvent(events[eventIndex++]);
            }

            TriggerDueHits(_renderedFrames + position);
            if (position >= frameCount)
            {
                break;
            }

            int next = frameCount;
            if (eventIndex < events.Length)
            {
                next = Math.Min(next, Math.Max(position + 1, events[eventIndex].SampleOffset - eventOrigin));
            }

            long due = NextDueFrame();
            if (due < _renderedFrames + next)
            {
                next = (int)Math.Max(position + 1, due - _renderedFrames);
            }

            RenderVoices(position, next - position, left, right);
            position = next;
        }

        _currentOffset = 0;
        _renderedFrames += frameCount;
        _lastBlockFrames = frameCount;
        MixPads(frameCount, left, right, timing);
    }

    private void RenderVoices(int start, int count, Span<float> left, Span<float> right)
    {
        foreach (PadsVoice voice in _voices)
        {
            if (!voice.IsActive)
            {
                continue;
            }

            int pad = voice.PadIndex;
            if (pad < 0 || _padDirect[pad])
            {
                voice.RenderAdding(left.Slice(start, count), right.Slice(start, count));
                continue;
            }

            if (!_padUsed[pad])
            {
                _padUsed[pad] = true;
                _usedPads[_usedPadCount++] = pad;
                _padLeft[pad].AsSpan(0, left.Length).Clear();
                _padRight[pad].AsSpan(0, left.Length).Clear();
            }

            voice.RenderAdding(_padLeft[pad].AsSpan(start, count), _padRight[pad].AsSpan(start, count));
        }
    }

    // Pads mit eigenem Kanal: Effekte, dann Ziel (Summe oder Bus) und Sends; danach Busse, Summen-Effekt, Ausgang.
    private void MixPads(int frameCount, Span<float> left, Span<float> right, in EffectTiming timing)
    {
        PadsParameters kit = _parameters;
        for (int index = 0; index < _usedPadCount; index++)
        {
            int pad = _usedPads[index];
            Span<float> padLeft = _padLeft[pad].AsSpan(0, frameCount);
            Span<float> padRight = _padRight[pad].AsSpan(0, frameCount);
            for (int slot = 0; slot < PadSettings.MaximumEffects; slot++)
            {
                _padEffects[(pad * PadSettings.MaximumEffects) + slot]?.Process(padLeft, padRight, timing);
            }

            PadSettings settings = kit.Pads[pad];
            int target = settings.OutputBus;
            AddScaled(padLeft, padRight, target == 0 ? left : _busLeft[target - 1].AsSpan(0, frameCount), target == 0 ? right : _busRight[target - 1].AsSpan(0, frameCount), 1f);
            if (target > 0)
            {
                _busActive[target - 1] = true;
            }

            double[] sends = settings.Sends;
            for (int bus = 0; bus < PadsParameters.BusCount; bus++)
            {
                if (sends[bus] > 0.0)
                {
                    AddScaled(padLeft, padRight, _busLeft[bus].AsSpan(0, frameCount), _busRight[bus].AsSpan(0, frameCount), (float)sends[bus]);
                    _busActive[bus] = true;
                }
            }
        }

        float outputGain = (float)_outputGain;
        for (int bus = 0; bus < PadsParameters.BusCount; bus++)
        {
            bool hasEffects = false;
            for (int slot = 0; slot < PadsBusSettings.MaximumEffects; slot++)
            {
                hasEffects |= _busEffects[(bus * PadsBusSettings.MaximumEffects) + slot] is not null;
            }

            if (!_busActive[bus] && !hasEffects)
            {
                continue;
            }

            Span<float> busLeft = _busLeft[bus].AsSpan(0, frameCount);
            Span<float> busRight = _busRight[bus].AsSpan(0, frameCount);
            for (int slot = 0; slot < PadsBusSettings.MaximumEffects; slot++)
            {
                _busEffects[(bus * PadsBusSettings.MaximumEffects) + slot]?.Process(busLeft, busRight, timing);
            }

            // Pegel und Panorama des Busses; als eigener Kanal mit Ausgangspegel, sonst in die Summe.
            float leftGain = _busLeftGain[bus];
            float rightGain = _busRightGain[bus];
            if (_busSeparate[bus])
            {
                for (int frame = 0; frame < frameCount; frame++)
                {
                    busLeft[frame] *= leftGain * outputGain;
                    busRight[frame] *= rightGain * outputGain;
                }
            }
            else
            {
                for (int frame = 0; frame < frameCount; frame++)
                {
                    left[frame] += busLeft[frame] * leftGain;
                    right[frame] += busRight[frame] * rightGain;
                }
            }
        }

        _masterEffect?.Process(left, right, timing);
        for (int frame = 0; frame < frameCount; frame++)
        {
            left[frame] *= outputGain;
            right[frame] *= outputGain;
        }
    }

    private static void AddScaled(ReadOnlySpan<float> sourceLeft, ReadOnlySpan<float> sourceRight, Span<float> targetLeft, Span<float> targetRight, float gain)
    {
        for (int frame = 0; frame < sourceLeft.Length; frame++)
        {
            targetLeft[frame] += sourceLeft[frame] * gain;
            targetRight[frame] += sourceRight[frame] * gain;
        }
    }

    private void PrepareMixing(double sampleRate, int maximumBlockSize)
    {
        _blockCapacity = Math.Max(64, maximumBlockSize);
        _padLeft = [.. Enumerable.Range(0, PadsParameters.PadCount).Select(_ => new float[_blockCapacity])];
        _padRight = [.. Enumerable.Range(0, PadsParameters.PadCount).Select(_ => new float[_blockCapacity])];
        _busLeft = [.. Enumerable.Range(0, PadsParameters.BusCount).Select(_ => new float[_blockCapacity])];
        _busRight = [.. Enumerable.Range(0, PadsParameters.BusCount).Select(_ => new float[_blockCapacity])];
        foreach (AudioEffect? effect in _padEffects.Concat(_busEffects).Append(_masterEffect))
        {
            effect?.Prepare(sampleRate, _blockCapacity);
        }
    }

    private void ResetMixing()
    {
        foreach (AudioEffect? effect in _padEffects.Concat(_busEffects).Append(_masterEffect))
        {
            effect?.RequestReset();
        }

        Array.Clear(_lockMasks);
        Array.Clear(_rollHeld);
        _usedPadCount = 0;
        Array.Clear(_padUsed);
    }

    // Übernimmt Wege, Pegel und Effekte (Audio-Thread): gleiche Effektart = nur Werte, neue Art = vorbereiteter Effekt.
    private void ApplyMixing(PadsParameters kit)
    {
        PadsEffectSet? prepared = kit.Prepared?.Effects;
        bool anySolo = false;
        foreach (PadSettings pad in kit.Pads)
        {
            anySolo |= pad.IsSoloed;
        }

        for (int pad = 0; pad < PadsParameters.PadCount; pad++)
        {
            PadSettings settings = kit.Pads[pad];
            _padAudible[pad] = !settings.IsMuted && (!anySolo || settings.IsSoloed);
            bool hasEffect = false;
            for (int slot = 0; slot < PadSettings.MaximumEffects; slot++)
            {
                int index = (pad * PadSettings.MaximumEffects) + slot;
                PadEffectSettings? wanted = slot < settings.Effects.Count ? settings.Effects[slot] : null;
                _padEffects[index] = AdoptEffect(_padEffects[index], wanted, prepared?.Pads[index], prepared);
                hasEffect |= _padEffects[index] is not null;
            }

            _padDirect[pad] = settings.OutputBus == 0 && !hasEffect && settings.Sends.All(send => send <= 0.0);
        }

        for (int bus = 0; bus < PadsParameters.BusCount; bus++)
        {
            PadsBusSettings settings = kit.Buses[bus];
            for (int slot = 0; slot < PadsBusSettings.MaximumEffects; slot++)
            {
                int index = (bus * PadsBusSettings.MaximumEffects) + slot;
                PadEffectSettings? wanted = slot < settings.Effects.Count ? settings.Effects[slot] : null;
                _busEffects[index] = AdoptEffect(_busEffects[index], wanted, prepared?.Buses[index], prepared);
            }

            double gain = settings.IsMuted ? 0.0 : AudioMath.DecibelsToGain(settings.LevelDecibels);
            double angle = (settings.Pan + 1.0) * Math.PI / 4.0;
            _busLeftGain[bus] = (float)(gain * Math.Cos(angle) * Math.Sqrt(2.0));
            _busRightGain[bus] = (float)(gain * Math.Sin(angle) * Math.Sqrt(2.0));
            _busSeparate[bus] = settings.IsSeparateOutput;
            _busActive[bus] = false;
        }

        _masterEffect = AdoptEffect(_masterEffect, kit.MasterEffects.Count > 0 ? kit.MasterEffects[0] : null, prepared?.Master, prepared);
    }

    private AudioEffect? AdoptEffect(AudioEffect? current, PadEffectSettings? wanted, AudioEffect? preparedEffect, PadsEffectSet? prepared)
    {
        if (wanted is null)
        {
            return null;
        }

        if (current is not null && current.KindIdentifier == wanted.Kind)
        {
            PadsEffectSet.Apply(current, wanted);
            return current;
        }

        if (preparedEffect is not null && prepared is not null && (Math.Abs(prepared.SampleRate - _sampleRate) > 0.5 || prepared.BlockSize < _blockCapacity))
        {
            // Für ein anderes Format angelegt (selten): neu vorbereiten.
            preparedEffect.Prepare(_sampleRate, Math.Max(_blockCapacity, 64));
            PadsEffectSet.Apply(preparedEffect, wanted);
        }

        return preparedEffect;
    }

    private bool IsAudible(int padIndex) => _padAudible[padIndex];

    // ---- Parameter-Locks ----

    private void SetLock(int noteNumber, int kind, float value)
    {
        if ((uint)noteNumber < 128 && (uint)kind < ParameterLockKind.Count)
        {
            _lockValues[(noteNumber * ParameterLockKind.Count) + kind] = value;
            _lockMasks[noteNumber] |= 1 << kind;
        }
    }

    private PadHitLocks TakeLocks(int noteNumber)
    {
        if ((uint)noteNumber >= 128 || _lockMasks[noteNumber] == 0)
        {
            return PadHitLocks.None;
        }

        int mask = _lockMasks[noteNumber];
        _lockMasks[noteNumber] = 0;
        int baseIndex = noteNumber * ParameterLockKind.Count;
        float Value(int kind, float fallback) => (mask & (1 << kind)) != 0 ? _lockValues[baseIndex + kind] : fallback;
        PadHitModifiers modifiers = new(
            Value(ParameterLockKind.Pitch, 0f),
            Value(ParameterLockKind.Filter, 0f),
            Value(ParameterLockKind.Start, 0f),
            Value(ParameterLockKind.Length, 1f));
        return new PadHitLocks(modifiers, (int)Value(ParameterLockKind.Articulation, 0f));
    }

    // ---- Spielweisen ----

    private void PlayWithArticulation(int padIndex, int noteNumber, float velocity, in PadHitLocks locks)
    {
        PadSettings pad = _parameters.Pads[padIndex];
        PadArticulation articulation = locks.Articulation switch
        {
            1 => PadArticulation.Flam,
            2 => PadArticulation.Drag,
            _ => pad.Articulation,
        };
        double flamFrames = pad.FlamMilliseconds * 0.001 * _sampleRate;
        float grace = (float)(velocity * pad.GraceLevel);
        long now = _renderedFrames + _currentOffset;
        switch (articulation)
        {
            case PadArticulation.Flam:
                StartHit(padIndex, noteNumber, grace, locks.Modifiers, isGrace: true);
                Schedule(now + (long)flamFrames, padIndex, noteNumber, velocity, locks.Modifiers, isRoll: false);
                break;
            case PadArticulation.Drag:
                StartHit(padIndex, noteNumber, grace, locks.Modifiers, isGrace: true);
                Schedule(now + (long)(flamFrames * 0.5), padIndex, noteNumber, grace * 0.9f, locks.Modifiers, isRoll: false, isGrace: true);
                Schedule(now + (long)flamFrames, padIndex, noteNumber, velocity, locks.Modifiers, isRoll: false);
                break;
            case PadArticulation.Roll when locks.Articulation == 0:
                StartHit(padIndex, noteNumber, velocity, locks.Modifiers, isGrace: false);
                _rollHeld[noteNumber & 127] = true;
                Schedule(now + RollInterval(pad), padIndex, noteNumber, velocity, locks.Modifiers, isRoll: true);
                break;
            default:
                StartHit(padIndex, noteNumber, velocity, locks.Modifiers, isGrace: false);
                break;
        }
    }

    private long RollInterval(PadSettings pad) => Math.Max(1L, (long)(_sampleRate * 60.0 / _tempo * 4.0 / pad.RollDivision));

    private void ReleaseNote(int noteNumber)
    {
        if ((uint)noteNumber < 128)
        {
            _rollHeld[noteNumber] = false;
        }

        foreach (PadsVoice voice in _voices)
        {
            if (voice.IsActive && voice.NoteNumber == noteNumber)
            {
                voice.Release();
            }
        }
    }

    // ---- Geplante Schläge (Flam, Drag, Wirbel) ----

    private long _currentOffset;

    private void Schedule(long dueFrame, int padIndex, int noteNumber, float velocity, in PadHitModifiers modifiers, bool isRoll, bool isGrace = false)
    {
        if (_scheduledCount < MaximumScheduledHits)
        {
            _scheduled[_scheduledCount++] = new ScheduledHit(dueFrame, padIndex, noteNumber, velocity, modifiers, isRoll, isGrace);
        }
    }

    private long NextDueFrame()
    {
        long next = long.MaxValue;
        for (int index = 0; index < _scheduledCount; index++)
        {
            next = Math.Min(next, _scheduled[index].DueFrame);
        }

        return next;
    }

    private void TriggerDueHits(long frame)
    {
        for (int index = 0; index < _scheduledCount; index++)
        {
            ScheduledHit hit = _scheduled[index];
            if (hit.DueFrame > frame)
            {
                continue;
            }

            // Entfernen (Reihenfolge egal), dann auslösen – ein Wirbel plant dabei den nächsten Schlag.
            _scheduled[index] = _scheduled[--_scheduledCount];
            index--;
            if (hit.IsRoll)
            {
                if (!_rollHeld[hit.NoteNumber & 127])
                {
                    continue;
                }

                StartHit(hit.PadIndex, hit.NoteNumber, hit.Velocity, hit.Modifiers, isGrace: false);
                Schedule(frame + RollInterval(_parameters.Pads[hit.PadIndex]), hit.PadIndex, hit.NoteNumber, hit.Velocity, hit.Modifiers, isRoll: true);
            }
            else
            {
                StartHit(hit.PadIndex, hit.NoteNumber, hit.Velocity, hit.Modifiers, hit.IsGrace);
            }
        }
    }

    private void ClearScheduledHits()
    {
        _scheduledCount = 0;
        Array.Clear(_rollHeld);
    }

    private readonly record struct ScheduledHit(long DueFrame, int PadIndex, int NoteNumber, float Velocity, PadHitModifiers Modifiers, bool IsRoll, bool IsGrace);
}
