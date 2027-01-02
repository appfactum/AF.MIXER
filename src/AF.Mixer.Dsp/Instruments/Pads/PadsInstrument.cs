using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// AF Pads: Drum-Sampler mit 64 Pads in 4 Bänken (Noten 36–99, Bank A nach General MIDI), bis zu 8 Ebenen je Pad nach
/// Anschlag, reihum, zufällig oder alle; Synth-Ebenen aus der Drum-Maschine; Hüllkurve, Filter, Drive, Bitreduktion;
/// Choke-Gruppen mit Abschneiden (3 ms) oder Ausblenden. Bis zu 64 Stimmen klingen gleichzeitig; ist alles belegt,
/// blendet die älteste in 3 ms aus. Zufall mit festem Startwert je Kit: gleiche Noten ergeben dieselbe Ausgabe.
/// Gemischt wird über zwei Effekte je Pad, vier Busse mit je drei Effekten und Sends sowie einen Summen-Effekt; Busse
/// können als eigene Mixer-Kanäle hinausgehen. Parameter-Locks und Spielweisen (Flam, Drag, Wirbel) wirken je Schlag.
/// </summary>
public sealed partial class PadsInstrument : IInstrument, ITempoAwareInstrument, IBlockInstrument
{
    /// <summary>Höchste Zahl gleichzeitig klingender Stimmen.</summary>
    public const int MaximumVoices = 64;

    /// <summary>Ausblendzeit beim Abschneiden und beim Stimmenklau in ms.</summary>
    public const double CutMilliseconds = 3.0;

    /// <summary>Schläge in diesem Abstand gelten als gleichzeitig und würgen sich in einer Choke-Gruppe nicht ab.</summary>
    public const double SimultaneousHitMilliseconds = 5.0;

    /// <summary>Gemeinsamer Pegel aller Kits vor dem Ausgangsregler.</summary>
    internal const double OutputHeadroom = 0.3;

    // Zusätzliche Stimmen, die nur ausblenden, während neue Schläge beginnen.
    private const int FadeReserve = 16;

    private readonly PadsVoice[] _voices = [.. Enumerable.Range(0, MaximumVoices + FadeReserve).Select(_ => new PadsVoice())];
    private readonly int[] _roundRobin = new int[PadsParameters.PadCount];
    private readonly int[] _lastRandom = new int[PadsParameters.PadCount];
    private readonly int[] _chosenLayers = new int[PadsParameters.MaximumLayers];
    private readonly int[] _hitCounters = new int[PadsParameters.PadCount];
    private readonly NoteExpressionTable _expression = new();
    private PadsParameters _parameters;
    private double _sampleRate = 48_000.0;
    private double _outputGain;
    private double _tempo = 120.0;
    private long _startCounter;
    private uint _randomState;

    /// <summary>Erzeugt das Instrument (lädt und rechnet die Klänge, falls nötig).</summary>
    public PadsInstrument(PadsParameters? parameters = null)
    {
        _parameters = PrepareForPlaying(parameters ?? new PadsParameters());
        _outputGain = AudioMath.DecibelsToGain(_parameters.OutputGainDecibels) * OutputHeadroom;
        ResetRandom();
        ApplyMixing(_parameters);
    }

    /// <summary>Aktuelle (vorbereitete) Parameter.</summary>
    public PadsParameters Parameters => _parameters;

    /// <summary>Ebenen, deren Datei fehlt oder unlesbar ist.</summary>
    public int MissingFileCount => _parameters.Prepared?.MissingFileCount ?? 0;

    /// <summary>Anzahl gerade klingender Stimmen (Anzeige, Tests).</summary>
    public int ActiveVoiceCount => _voices.Count(voice => voice.IsActive);

    /// <summary>Tempo in BPM.</summary>
    public double Tempo => _tempo;

    /// <summary>Zahl der Anschläge eines Pads seit dem Start (die Oberfläche lässt das Pad aufleuchten).</summary>
    public int HitCount(int padIndex) => (uint)padIndex < PadsParameters.PadCount ? Volatile.Read(ref _hitCounters[padIndex]) : 0;

    /// <summary>
    /// Bereitet Parameter für den Echtzeit-Thread vor: begrenzt die Werte, lädt die WAV-Dateien, rechnet die
    /// Synth-Ebenen (über einen Zwischenspeicher) und legt die Effekte an. Außerhalb des Echtzeit-Threads aufrufen.
    /// </summary>
    public static PadsParameters PrepareForPlaying(PadsParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Normalize();
        parameters.Prepared = PadSamples.Prepare(parameters) with { Effects = PadsEffectSet.Create(parameters) };
        return parameters;
    }

    /// <summary>Übernimmt vorbereitete Parameter (Echtzeit-Thread, ohne Allokation).</summary>
    public void LoadParameters(PadsParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Prepared is null)
        {
            // Nicht vorbereitet (sollte nicht vorkommen): die Klänge des bisherigen Kits weiterverwenden.
            parameters.Prepared = _parameters.Prepared;
        }

        bool isNewSeed = parameters.Seed != _parameters.Seed;
        _parameters = parameters;
        _outputGain = AudioMath.DecibelsToGain(parameters.OutputGainDecibels) * OutputHeadroom;
        if (isNewSeed)
        {
            ResetRandom();
        }

        ApplyMixing(parameters);
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute) => _tempo = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0);

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        PadsEffectSet.RememberFormat(sampleRate, maximumBlockSize);
        PrepareMixing(sampleRate, maximumBlockSize);
        Reset();
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                Trigger(midiEvent.NoteNumber, Math.Clamp(midiEvent.Velocity, 0f, 1f));
                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                ReleaseNote(midiEvent.NoteNumber);
                break;
            case MidiEventType.ParameterLock:
                SetLock(midiEvent.NoteNumber, midiEvent.Channel, midiEvent.Velocity);
                break;
            case MidiEventType.AllNotesOff:
                foreach (PadsVoice voice in _voices)
                {
                    voice.FadeOut(CutMilliseconds, _sampleRate);
                }

                _expression.Reset();
                ClearScheduledHits();
                break;
            case MidiEventType.NotePitch or MidiEventType.NoteVolume or MidiEventType.NotePan when _expression.Handle(midiEvent):
                foreach (PadsVoice voice in _voices)
                {
                    if (voice.IsActive && voice.NoteNumber == midiEvent.NoteNumber)
                    {
                        voice.SetExpression(_expression, isImmediate: false);
                    }
                }

                break;
        }
    }

    /// <summary>Spielt ein Pad direkt (Klick auf ein Pad, Vorhören).</summary>
    public void TriggerPad(int padIndex, float velocity)
    {
        if ((uint)padIndex < PadsParameters.PadCount)
        {
            int note = _parameters.Pads[padIndex].NoteNumber;
            PlayWithArticulation(padIndex, note, velocity, TakeLocks(note));
        }
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
        => RenderBlock([], leftChannel, rightChannel, new EffectTiming(_sampleRate, _sampleRate * 60.0 / _tempo, _renderedFrames, IsPlaying: false));

    /// <inheritdoc />
    public void Reset()
    {
        foreach (PadsVoice voice in _voices)
        {
            voice.Silence();
        }

        _expression.Reset();
        ResetRandom();
        ClearScheduledHits();
        ResetMixing();
    }

    // Startet alle Pads, die auf einer Note liegen (mit Spielweise und Locks).
    private void Trigger(int noteNumber, float velocity)
    {
        PadSettings[] pads = _parameters.Pads;
        PadHitLocks locks = TakeLocks(noteNumber);
        for (int padIndex = 0; padIndex < pads.Length; padIndex++)
        {
            if (pads[padIndex].NoteNumber == noteNumber)
            {
                PlayWithArticulation(padIndex, noteNumber, velocity, locks);
            }
        }
    }

    // Ein Schlag eines Pads: Choke-Gruppe, Ebenen wählen, Stimmen starten.
    private void StartHit(int padIndex, int noteNumber, float velocity, in PadHitModifiers modifiers, bool isGrace)
    {
        PadsParameters kit = _parameters;
        PadSettings pad = kit.Pads[padIndex];
        PadPreparedLayer[] layers = kit.Prepared?.Layers[padIndex] ?? [];
        if (layers.Length == 0 || !IsAudible(padIndex))
        {
            return;
        }

        // Choke: alle klingenden Stimmen der Gruppe (auch dieses Pads) enden – nicht der eigene Vorschlag und nicht, was
        // gleichzeitig angeschlagen wurde (Kick und Hi-Hat auf demselben Schritt klingen beide, statt sich zu verschlucken).
        long now = _renderedFrames + _currentOffset;
        if (pad.ChokeGroup > 0 && !isGrace)
        {
            double fade = pad.ChokeMode == PadChokeMode.Fade ? pad.ChokeFadeMilliseconds : CutMilliseconds;
            long simultaneous = (long)(SimultaneousHitMilliseconds * 0.001 * _sampleRate);
            foreach (PadsVoice voice in _voices)
            {
                if (voice.IsActive && voice.ChokeGroup == pad.ChokeGroup && !(voice.PadIndex == padIndex && voice.IsGrace)
                    && (voice.PadIndex == padIndex || now - voice.StartFrame > simultaneous))
                {
                    voice.FadeOut(fade, _sampleRate);
                }
            }
        }

        int count = ChooseLayers(pad, padIndex, layers, velocity);
        PadModulationContext context = ModulationContext(pad);
        long order = ++_startCounter;
        for (int index = 0; index < count; index++)
        {
            PadsVoice voice = FreeVoice();
            voice.Start(kit, pad, padIndex, layers[_chosenLayers[index]], noteNumber, velocity, order, _sampleRate, modifiers, context);
            voice.SetExpression(_expression, isImmediate: true);
            voice.IsGrace = isGrace;
            voice.StartFrame = now;
        }

        Interlocked.Increment(ref _hitCounters[padIndex]);
    }

    // Zufall und LFO-Phase eines Schlags (ein Wert für alle Ebenen, damit sie zusammen klingen). Zufall wird nur gezogen,
    // wenn das Pad ihn nutzt – so bleibt die Folge der Zufalls-Ebenen anderer Kits wie bisher.
    private PadModulationContext ModulationContext(PadSettings pad)
    {
        if (pad.Modulation is not { } modulation || !modulation.HasActiveSlots)
        {
            return PadModulationContext.None;
        }

        double random = modulation.Uses(PadModulationSource.Random) ? (NextRandom() * 2.0) - 1.0 : 0.0;
        double rate = modulation.LfoRate(_tempo);
        double cycles = (_renderedFrames + _currentOffset) / _sampleRate * rate;
        return new PadModulationContext(random, cycles - Math.Floor(cycles), rate);
    }

    /// <summary>
    /// Was die Modulation eines Pads gerade auf ein Ziel gibt (jüngste klingende Stimme, in der Einheit des Ziels:
    /// Halbtöne, Oktaven, dB, Anteil); NaN, solange das Pad nicht klingt. Für die Anzeige im Editor.
    /// </summary>
    public double LiveModulation(int padIndex, PadModulationTarget target)
    {
        PadsVoice? newest = null;
        foreach (PadsVoice voice in _voices)
        {
            if (voice.IsActive && !voice.IsFading && voice.PadIndex == padIndex && (newest is null || voice.StartOrder > newest.StartOrder))
            {
                newest = voice;
            }
        }

        return newest?.LiveOffset(target) ?? double.NaN;
    }

    // Wählt die Ebenen eines Schlags; liefert ihre Zahl (Indizes in _chosenLayers).
    private int ChooseLayers(PadSettings pad, int padIndex, PadPreparedLayer[] layers, float velocity)
    {
        switch (pad.LayerMode)
        {
            case PadLayerMode.All:
                for (int index = 0; index < layers.Length; index++)
                {
                    _chosenLayers[index] = index;
                }

                return layers.Length;
            case PadLayerMode.RoundRobin:
                _chosenLayers[0] = _roundRobin[padIndex] % layers.Length;
                _roundRobin[padIndex] = (_chosenLayers[0] + 1) % layers.Length;
                return 1;
            case PadLayerMode.Random:
                int choice = (int)(NextRandom() * layers.Length) % layers.Length;
                if (layers.Length > 1 && choice == _lastRandom[padIndex])
                {
                    choice = (choice + 1 + (int)(NextRandom() * (layers.Length - 1))) % layers.Length;
                }

                _lastRandom[padIndex] = choice;
                _chosenLayers[0] = choice;
                return 1;
            default:
                int midiVelocity = Math.Clamp((int)Math.Round(velocity * 127.0), 1, 127);
                int matched = 0;
                int nearest = 0;
                int nearestDistance = int.MaxValue;
                for (int index = 0; index < layers.Length; index++)
                {
                    PadPreparedLayer layer = layers[index];
                    if (midiVelocity >= layer.VelocityLow && midiVelocity <= layer.VelocityHigh)
                    {
                        _chosenLayers[matched++] = index;
                    }

                    int distance = midiVelocity < layer.VelocityLow ? layer.VelocityLow - midiVelocity : midiVelocity - layer.VelocityHigh;
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = index;
                    }
                }

                if (matched == 0)
                {
                    _chosenLayers[0] = nearest;
                    matched = 1;
                }

                return matched;
        }
    }

    // Eine freie Stimme; sind 64 belegt, blendet die älteste in 3 ms aus und eine Reserve-Stimme übernimmt.
    private PadsVoice FreeVoice()
    {
        int active = 0;
        PadsVoice? free = null;
        PadsVoice? oldest = null;
        PadsVoice? oldestFading = null;
        foreach (PadsVoice voice in _voices)
        {
            if (!voice.IsActive)
            {
                free ??= voice;
                continue;
            }

            if (voice.IsFading)
            {
                if (oldestFading is null || voice.StartOrder < oldestFading.StartOrder)
                {
                    oldestFading = voice;
                }

                continue;
            }

            active++;
            if (oldest is null || voice.StartOrder < oldest.StartOrder)
            {
                oldest = voice;
            }
        }

        if (active >= MaximumVoices && oldest is not null)
        {
            oldest.FadeOut(CutMilliseconds, _sampleRate);
        }

        if (free is not null)
        {
            return free;
        }

        // Alles belegt, auch die Reserve: die älteste ausblendende Stimme hart übernehmen (sehr selten).
        PadsVoice taken = oldestFading ?? oldest ?? _voices[0];
        taken.Silence();
        return taken;
    }

    private double NextRandom()
    {
        uint state = _randomState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _randomState = state;
        return state / (uint.MaxValue + 1.0);
    }

    private void ResetRandom()
    {
        _randomState = 0x9E37_79B9u ^ (uint)_parameters.Seed;
        if (_randomState == 0)
        {
            _randomState = 1;
        }

        Array.Clear(_roundRobin);
        Array.Fill(_lastRandom, -1);
        _startCounter = 0;
    }
}
