namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>
/// AF Schwarm: ein Schwarm aus 64 Stimmen in drei Schichten (Tief 12, Mitte 30, Hoch 22). Ein Akkord ist kein Anschlag,
/// sondern ein Ziel: Jede Stimme fliegt auf ihrem eigenen Weg zum nächsten freien Akkordton und kommt im Takt an. Der
/// Regler Spannung lässt die Stimmen vom Ziel abschweifen (bis zum Chaos), Puls zerlegt den Klang in einen Rhythmus aus
/// Achteln, Muster und Arpeggio, der Magnet zieht alle Stimmen an eine Stelle.
/// </summary>
/// <remarks>
/// Die Bewegung wird je Abschnitt von höchstens 64 Samples gerechnet, dazwischen laufen Tonhöhe und Pegel linear. Der
/// Render-Pfad legt keinen Speicher an. Klang und Mischung stehen in <c>SwarmSynthesizer.Sound.cs</c>.
/// </remarks>
public sealed partial class SwarmSynthesizer : IInstrument, ITempoAwareInstrument, ITransportAwareInstrument
{
    /// <summary>Zahl der Stimmen.</summary>
    public const int VoiceCount = 64;

    private const int ControlFrames = 64;
    private const int MaximumNotes = 16;
    private const int RankStride = 64;
    private const double ChordWindowSeconds = 0.03;
    private const double OverlapSeconds = 0.12;
    private const double LegatoWaitSeconds = 0.09;
    private const double RetriggerLevel = 0.05;
    private const double SilentLevel = 1e-4;
    private const double PitchBendSemitones = 2.0;

    private static readonly int[] s_layerSizes = [12, 30, 22];

    // Klingende Stimmen je Schicht für jede Einstellung des Reglers Stimmen.
    private static readonly int[][] s_audibleVoices = createAudibleVoices();

    private readonly Voice[] _voices = createVoices();
    private readonly int[] _highTargetRanks = new int[MaximumNotes * 2];
    private readonly double[] _spreads = [1.0, 1.0, 1.0];
    private readonly bool[] _pressedKeys = new bool[128];
    private readonly bool[] _pedalKeys = new bool[128];
    private readonly SwarmVoiceState[] _stage = new SwarmVoiceState[VoiceCount];
    private readonly Smoothed _tension = new();
    private readonly Smoothed _size = new();
    private readonly Smoothed _light = new();
    private readonly Smoothed _pulse = new();
    private readonly Smoothed _drive = new();
    private SwarmParameters _parameters;
    private double _sampleRate = 48_000.0;
    private double _beatsPerSecond = 2.0;
    private double _seconds;
    private double _beat;
    private double _transportBeat;
    private double _pulseBeat;
    private double _tensionPhase;
    private bool _isTransportPlaying;
    private bool _isPedalDown;
    private bool _isGateOpen;
    private bool _hasNewNote;
    private double _releaseDueSeconds = double.PositiveInfinity;
    private double _lastNoteOnSeconds = double.NegativeInfinity;
    private double _flightStartSeconds = double.NegativeInfinity;
    private double _flightStartBeat;
    private double _arrivalBeat;
    private double _arrivalSeconds;
    private double _impactBeat = double.PositiveInfinity;
    private double _envelope;
    private double _velocity = 0.8;
    private double _pitchBend;
    private readonly double[] _notePitches = new double[128];
    private double _modulationWheel;
    private double _pressure;
    private double _expression = 1.0;
    private double _highestPlayedNote = 72.0;
    private double _subPitch = 33.0;
    private int _highTargetCount = 1;
    private uint _random = 11;
    private bool _isFreshFlight;
    private int _isMagnetHeld;
    private float _magnetPitch = 60f;
    private float _magnetPan;

    /// <summary>Erzeugt das Instrument mit einem Klang (null = Standardklang).</summary>
    public SwarmSynthesizer(SwarmParameters? parameters = null)
    {
        _parameters = PrepareForPlaying(parameters ?? new SwarmParameters());
        Prepare(_sampleRate, 512);
    }

    /// <summary>Zuletzt übernommener Klang.</summary>
    public SwarmParameters Parameters => Volatile.Read(ref _parameters);

    /// <summary>True, solange Töne gehalten werden.</summary>
    public bool IsGateOpen => Volatile.Read(ref _isGateOpen);

    /// <summary>Nähe zur letzten Ankunft in Schlägen: negativ = noch im Flug (für die Bühne).</summary>
    public double BeatsSinceArrival => Volatile.Read(ref _beat) - Volatile.Read(ref _arrivalBeat);

    /// <summary>
    /// Bereitet einen Klang für <see cref="LoadParameters"/> vor (Werte begrenzt, Wellentabellen berechnet). Außerhalb
    /// des Echtzeit-Threads aufrufen.
    /// </summary>
    public static SwarmParameters PrepareForPlaying(SwarmParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Normalize();
        parameters.PreparedTables = [.. parameters.Layers.Select(layer => SwarmSources.Get(layer.Source))];
        return parameters;
    }

    /// <summary>Übernimmt einen vorbereiteten Klang (Echtzeit-Thread); klingende Stimmen spielen weiter.</summary>
    public void LoadParameters(SwarmParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PreparedTables is null)
        {
            PrepareForPlaying(parameters);
        }

        bool changesNotes = parameters.ChordHelper != _parameters.ChordHelper;
        for (int layerIndex = 0; layerIndex < SwarmParameters.LayerCount; layerIndex++)
        {
            changesNotes |= parameters.Layers[layerIndex].Octave != _parameters.Layers[layerIndex].Octave;
        }

        Volatile.Write(ref _parameters, parameters);
        if (changesNotes && _isGateOpen)
        {
            // Neue Ziele für die gehaltenen Töne: der Schwarm fliegt hin.
            _releaseDueSeconds = _seconds;
        }
    }

    /// <summary>
    /// Greift den Schwarm auf der Bühne (von der Oberfläche, jederzeit): Er folgt der Stelle, bis
    /// <see cref="ReleaseMagnet"/> ihn zum Akkord zurückkehren lässt.
    /// </summary>
    /// <param name="pitch">Tonhöhe (MIDI-Note).</param>
    /// <param name="pan">Stereoposition −1 … +1.</param>
    public void HoldMagnet(double pitch, double pan)
    {
        Volatile.Write(ref _magnetPitch, (float)Math.Clamp(pitch, 20.0, 100.0));
        Volatile.Write(ref _magnetPan, (float)Math.Clamp(pan, -1.0, 1.0));
        Volatile.Write(ref _isMagnetHeld, 1);
    }

    /// <summary>Lässt den Schwarm los.</summary>
    public void ReleaseMagnet() => Volatile.Write(ref _isMagnetHeld, 0);

    /// <summary>Kopiert den Zustand aller Stimmen für die Bühne; liefert die Anzahl.</summary>
    public int CopyStage(Span<SwarmVoiceState> target)
    {
        int count = Math.Min(target.Length, VoiceCount);
        _stage.AsSpan(0, count).CopyTo(target);
        return count;
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = Math.Max(8_000.0, sampleRate);
        prepareSound();
        Reset();
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute)
        => _beatsPerSecond = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0) / 60.0;

    /// <inheritdoc />
    public void SetTransport(double startBeat, bool isPlaying)
    {
        _transportBeat = double.IsFinite(startBeat) ? startBeat : 0.0;
        _isTransportPlaying = isPlaying;
    }

    /// <inheritdoc />
    public void Reset()
    {
        Array.Clear(_pressedKeys);
        Array.Clear(_pedalKeys);
        _isPedalDown = false;
        _isGateOpen = false;
        _hasNewNote = false;
        _releaseDueSeconds = double.PositiveInfinity;
        _lastNoteOnSeconds = double.NegativeInfinity;
        _flightStartSeconds = double.NegativeInfinity;
        _impactBeat = double.PositiveInfinity;
        _seconds = 0.0;
        _beat = 0.0;
        _pulseBeat = 0.0;
        _tensionPhase = 0.0;
        _arrivalBeat = 0.0;
        _arrivalSeconds = 0.0;
        _envelope = 0.0;
        _pitchBend = 0.0;
        _modulationWheel = 0.0;
        _pressure = 0.0;
        _expression = 1.0;
        _random = 11;
        SwarmParameters parameters = _parameters;
        _tension.Snap(parameters.Tension);
        _size.Snap(parameters.Size);
        _light.Snap(parameters.Light);
        _pulse.Snap(parameters.Pulse);
        _drive.Snap(parameters.Drive);
        foreach (Voice voice in _voices)
        {
            voice.Reset();
        }

        resetSound();
        writeStage();
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        int note = midiEvent.NoteNumber & 127;
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                _pressedKeys[note] = true;
                _pedalKeys[note] = false;
                _velocity = midiEvent.Velocity;
                _hasNewNote = true;
                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                if (_pressedKeys[note])
                {
                    _pressedKeys[note] = false;
                    _pedalKeys[note] = _isPedalDown;
                    scheduleRelease();
                }

                break;
            case MidiEventType.SustainPedal:
                _isPedalDown = midiEvent.Velocity >= 0.5f;
                if (!_isPedalDown)
                {
                    Array.Clear(_pedalKeys);
                    scheduleRelease();
                }

                break;
            case MidiEventType.AllNotesOff:
                Array.Clear(_pressedKeys);
                Array.Clear(_pedalKeys);
                Array.Clear(_notePitches);
                _isPedalDown = false;
                _hasNewNote = false;
                closeGate();
                silence();
                break;
            case MidiEventType.PitchBend:
                _pitchBend = midiEvent.Velocity * PitchBendSemitones;
                break;
            case MidiEventType.NotePitch:
                _notePitches[note] = midiEvent.Velocity;
                break;
            case MidiEventType.ModulationWheel:
                _modulationWheel = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.ChannelPressure:
                _pressure = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.Expression:
                _expression = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
        }
    }

    // Verstimmung der Taste, zu der ein Zielton gehört; Oktavlagen folgen ihrer Taste.
    private double notePitchOf(double targetPitch)
    {
        int note = Math.Clamp((int)Math.Round(targetPitch), 0, 127);
        for (int octave = 0; octave <= 2; octave++)
        {
            int below = note - (12 * octave);
            int above = note + (12 * octave);
            if (below >= 0 && _pressedKeys[below])
            {
                return _notePitches[below];
            }

            if (above < 128 && _pressedKeys[above])
            {
                return _notePitches[above];
            }
        }

        return _notePitches[note];
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        int frameOffset = 0;
        while (frameOffset < frameCount)
        {
            applyKeys();
            int frames = Math.Min(ControlFrames, frameCount - frameOffset);
            Span<float> left = leftChannel.Slice(frameOffset, frames);
            Span<float> right = rightChannel.Slice(frameOffset, frames);
            advanceClocks(frames);
            if (_isIdle && !_isGateOpen)
            {
                left.Clear();
                right.Clear();
            }
            else
            {
                double elapsedSeconds = frames / _sampleRate;
                moveVoices(elapsedSeconds);
                renderSound(left, right, elapsedSeconds);
            }

            frameOffset += frames;
        }

        writeStage();
    }

    // ---- Tasten und Ziele ----

    // Losgelassene Tasten: ohne weitere Töne endet der Klang sofort, sonst fliegt der Schwarm zu den verbliebenen.
    private void scheduleRelease()
    {
        if (!hasActiveKeys())
        {
            if (!_hasNewNote)
            {
                closeGate();
            }

            return;
        }

        // Kurz nach einem neuen Anschlag ist es der überlappende alte Akkord: gleich weiterfliegen. Sonst warten, ob die
        // übrigen Finger folgen.
        bool isOverlap = _seconds - _lastNoteOnSeconds < OverlapSeconds;
        _releaseDueSeconds = isOverlap ? _seconds : _seconds + LegatoWaitSeconds;
    }

    private bool hasActiveKeys() => _pressedKeys.AsSpan().Contains(true) || _pedalKeys.AsSpan().Contains(true);

    private void closeGate()
    {
        _isGateOpen = false;
        _releaseDueSeconds = double.PositiveInfinity;
        _impactBeat = double.PositiveInfinity;
    }

    private void applyKeys()
    {
        if (_hasNewNote)
        {
            _hasNewNote = false;
            _releaseDueSeconds = double.PositiveInfinity;

            // Im selben Moment gespielt und wieder losgelassen: nichts zu tun.
            if (!hasActiveKeys())
            {
                closeGate();
                return;
            }

            bool isSameChord = _isGateOpen && _seconds - _flightStartSeconds < ChordWindowSeconds;
            _lastNoteOnSeconds = _seconds;
            fly(isSameChord ? FlightKind.SameChord : FlightKind.NewChord);
        }
        else if (_seconds >= _releaseDueSeconds)
        {
            _releaseDueSeconds = double.PositiveInfinity;
            if (hasActiveKeys())
            {
                fly(FlightKind.RemainingKeys);
            }
        }
    }

    private void fly(FlightKind kind)
    {
        Span<int> notes = stackalloc int[MaximumNotes];
        int noteCount = collectNotes(notes, out int bassPitchClass);
        if (noteCount == 0)
        {
            return;
        }

        notes = notes[..noteCount];
        SwarmParameters parameters = _parameters;
        if (kind != FlightKind.SameChord)
        {
            _isFreshFlight = kind == FlightKind.NewChord && _envelope < RetriggerLevel;
            if (_isFreshFlight)
            {
                // Aus der Stille: der Rhythmus beginnt mit dem ersten Schritt.
                _pulseBeat = 0.0;
                _isIdle = false;
            }

            _flightStartSeconds = _seconds;
            _flightStartBeat = _beat;

            // Noch im Flug: Die Ankunft bleibt, wo sie war.
            _arrivalBeat = kind == FlightKind.RemainingKeys && _beat < _arrivalBeat
                ? Math.Max(_arrivalBeat, _beat + 0.125)
                : _beat + flightBeats(parameters.FlightBeats);
        }

        _isGateOpen = true;
        bool startsOnChord = _isFreshFlight && parameters.Entry == SwarmEntry.Chord;
        if (startsOnChord)
        {
            _arrivalBeat = _flightStartBeat;
        }

        _arrivalSeconds = _flightStartSeconds + ((_arrivalBeat - _flightStartBeat) / _beatsPerSecond);
        if (kind != FlightKind.RemainingKeys)
        {
            // Nur ein Anschlag schlägt ein, nicht das Loslassen einzelner Tasten.
            _impactBeat = parameters.Impact > 0.0 && parameters.FlightBeats >= 1.0 ? _arrivalBeat : double.PositiveInfinity;
        }

        _highestPlayedNote = notes[^1];
        setTargets(notes, bassPitchClass, kind, startsOnChord);
    }

    // Beim Abspielen landet ein Flug ab einem Schlag genau auf einem Schlag des Liedes, auch wenn die Taste etwas neben
    // dem Takt lag.
    private double flightBeats(double beats)
    {
        if (!_isTransportPlaying || beats < 1.0)
        {
            return beats;
        }

        double arrival = Math.Round(_transportBeat + beats) - _transportBeat;
        return arrival < beats * 0.5 ? arrival + 1.0 : arrival;
    }

    // Gespielte Töne (aufsteigend, mit Akkordhilfe) und die Tonklasse des Basses.
    private int collectNotes(Span<int> notes, out int bassPitchClass)
    {
        ReadOnlySpan<int> intervals = _parameters.ChordHelper switch
        {
            SwarmChordHelper.Power => [0, 7],
            SwarmChordHelper.Major => [0, 4, 7],
            SwarmChordHelper.Minor => [0, 3, 7],
            SwarmChordHelper.Suspended => [0, 5, 7],
            SwarmChordHelper.MinorSeventh => [0, 3, 7, 10],
            SwarmChordHelper.MajorNinth => [0, 4, 7, 11, 14],
            _ => [0],
        };
        int count = 0;
        int lowestKey = -1;
        for (int key = 0; key < 128 && count < notes.Length; key++)
        {
            if (!_pressedKeys[key] && !_pedalKeys[key])
            {
                continue;
            }

            lowestKey = lowestKey < 0 ? key : lowestKey;
            foreach (int interval in intervals)
            {
                int note = Math.Min(127, key + interval);
                if (count < notes.Length && !notes[..count].Contains(note))
                {
                    notes[count++] = note;
                }
            }
        }

        notes[..count].Sort();
        bassPitchClass = count == 0 ? 0
            : _parameters.ChordHelper != SwarmChordHelper.Off ? lowestKey % 12
            : findBass(notes[..count]);
        return count;
    }

    /// <summary>
    /// Tonklasse des Basses: ein deutlich tiefer gespielter Basston gilt immer, sonst der Grundton des Akkords (auch bei
    /// Umkehrungen), sonst der tiefste Ton.
    /// </summary>
    internal static int findBass(ReadOnlySpan<int> notes)
    {
        int lowest = notes[0];
        if (notes.Length == 1 || (lowest < 48 && notes[1] - lowest >= 7))
        {
            return lowest % 12;
        }

        int pitchClasses = 0;
        foreach (int note in notes)
        {
            pitchClasses |= 1 << (note % 12);
        }

        int best = lowest % 12;
        int bestScore = 0;
        for (int candidate = 0; candidate < 12; candidate++)
        {
            if (!contains(pitchClasses, candidate) || !contains(pitchClasses, candidate + 7) || !(contains(pitchClasses, candidate + 3) || contains(pitchClasses, candidate + 4)))
            {
                continue;
            }

            int score = 4 + (candidate == lowest % 12 ? 2 : 0) + (contains(pitchClasses, candidate + 10) || contains(pitchClasses, candidate + 11) ? 1 : 0);
            if (score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }

        return best;
    }

    private static bool contains(int pitchClasses, int pitchClass) => ((pitchClasses >> (pitchClass % 12)) & 1) != 0;

    // Zieltöne je Schicht: unten Grundton in drei Oktaven (und die Quinte, wenn sie zum Akkord gehört), in der Mitte der
    // Akkord und seine Oktave, oben zwei weitere Oktaven.
    private void setTargets(ReadOnlySpan<int> notes, int bassPitchClass, FlightKind kind, bool startsOnChord)
    {
        SwarmParameters parameters = _parameters;
        int bass = bassPitchClass + (bassPitchClass < 4 ? 36 : 24);
        bool hasFifth = false;
        foreach (int note in notes)
        {
            hasFifth |= note % 12 == (bassPitchClass + 7) % 12;
        }

        Span<int> targets = stackalloc int[MaximumNotes * 2];
        Span<int> priorities = stackalloc int[MaximumNotes * 2];
        for (int layerIndex = 0; layerIndex < SwarmParameters.LayerCount; layerIndex++)
        {
            int transpose = parameters.Layers[layerIndex].Octave * 12;
            int targetCount;
            int priorityCount = 0;
            if (layerIndex == 0)
            {
                targets[0] = bass + transpose;
                targets[1] = bass + 12 + transpose;
                targets[2] = bass + 12 + transpose;
                targets[3] = bass + (hasFifth ? 19 : 12) + transpose;
                targetCount = 4;
                priorityCount = 4;
                (priorities[0], priorities[1], priorities[2], priorities[3]) = (1, 0, 3, 2);
                _subPitch = bass + (bass < 33 ? 12 : 0);
            }
            else
            {
                targetCount = 0;
                int lift = layerIndex == 1 ? 0 : 12;
                foreach (int note in notes)
                {
                    addTarget(targets, ref targetCount, note + lift + transpose);
                    addTarget(targets, ref targetCount, note + lift + 12 + transpose);
                }

                targets[..targetCount].Sort();
                rankTargets(notes, bassPitchClass, layerIndex, lift + transpose, targets[..targetCount], priorities, ref priorityCount);
                if (layerIndex == 2)
                {
                    _highTargetCount = targetCount;
                    for (int rank = 0; rank < targetCount; rank++)
                    {
                        _highTargetRanks[priorities[rank]] = rank;
                    }
                }
            }

            assignTargets(layerIndex, targets[..targetCount], priorities[..priorityCount], kind, startsOnChord);
        }
    }

    // Sehr hohe Töne klappen eine Oktave nach unten; jeder Ton nur einmal.
    private static void addTarget(Span<int> targets, ref int count, int note)
    {
        note = foldDown(note);
        if (!targets[..count].Contains(note))
        {
            targets[count++] = note;
        }
    }

    private static int foldDown(int note)
    {
        while (note > 103)
        {
            note -= 12;
        }

        return note;
    }

    // Reihenfolge, in der die Zieltöne besetzt werden, wenn nur wenige Stimmen klingen: Den Grundton hat schon der Bass,
    // also beginnt die Mitte mit dem tiefsten und die Höhe mit dem höchsten der übrigen Akkordtöne. So ergeben schon
    // drei Stimmen einen Dreiklang.
    private static void rankTargets(ReadOnlySpan<int> notes, int bassPitchClass, int layerIndex, int lift, ReadOnlySpan<int> targets, Span<int> priorities, ref int count)
    {
        for (int octave = 0; octave < 2; octave++)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int position = 0; position < notes.Length; position++)
                {
                    int note = notes[layerIndex == 1 ? position : notes.Length - 1 - position];
                    if ((note % 12 == bassPitchClass) != (pass == 1))
                    {
                        continue;
                    }

                    int targetIndex = targets.IndexOf(foldDown(note + lift + (octave * 12)));
                    if (targetIndex >= 0 && !priorities[..count].Contains(targetIndex))
                    {
                        priorities[count++] = targetIndex;
                    }
                }
            }
        }
    }

    // Die Stimmen nach Tonhöhe geordnet gleichmäßig auf die Zieltöne verteilen: Jede nimmt den nächsten freien Ton, die
    // Wege kreuzen sich nicht. Klingen weniger Stimmen, bekommen die klingenden die wichtigsten Töne; die stillen fliegen
    // unhörbar mit und sind sofort am richtigen Platz, wenn der Regler sie dazuholt.
    private void assignTargets(int layerIndex, ReadOnlySpan<int> targets, ReadOnlySpan<int> priorities, FlightKind kind, bool startsOnChord)
    {
        int first = firstVoiceOf(layerIndex);
        int size = s_layerSizes[layerIndex];
        int audible = s_audibleVoices[_parameters.Voices][layerIndex];
        Span<int> order = stackalloc int[size];
        for (int position = 0; position < size; position++)
        {
            order[position] = first + position;
        }

        for (int position = 1; position < size; position++)
        {
            int voiceIndex = order[position];
            double pitch = sortKey(_voices[voiceIndex]);
            int slot = position;
            while (slot > 0 && sortKey(_voices[order[slot - 1]]) > pitch)
            {
                order[slot] = order[slot - 1];
                slot--;
            }

            order[slot] = voiceIndex;
        }

        // Plätze nach Rang: reihum die Zieltöne, jeder so oft, wie er bei voller Besetzung Stimmen hat.
        Span<int> places = stackalloc int[targets.Length];
        for (int position = 0; position < size; position++)
        {
            places[position * targets.Length / size]++;
        }

        Span<int> slots = stackalloc int[size];
        int slotCount = 0;
        while (slotCount < size)
        {
            foreach (int targetIndex in priorities)
            {
                if (places[targetIndex] > 0)
                {
                    places[targetIndex]--;
                    slots[slotCount] = (targetIndex * RankStride) + slotCount;
                    slotCount++;
                }
            }
        }

        slots[..audible].Sort();
        slots[audible..].Sort();

        SwarmFlightWay way = _parameters.Way;
        for (int position = 0; position < size; position++)
        {
            Voice voice = _voices[order[position]];
            double share = position < audible ? (double)position / audible : (double)(position - audible) / (size - audible);
            voice.TargetIndex = slots[position] / RankStride;
            voice.Rank = slots[position] % RankStride;
            voice.TargetPitch = targets[voice.TargetIndex];
            if (kind != FlightKind.SameChord)
            {
                if (_isFreshFlight)
                {
                    voice.StartFresh((layerIndex * 6) + 48.0 + (16.0 * nextRandom()));
                }

                voice.StartPitch = voice.BasePitch;
                voice.Delay = way switch
                {
                    SwarmFlightWay.Wave => 0.62 * ((layerIndex * 0.33) + (share * 0.33)),
                    SwarmFlightWay.Glide => 0.18 * nextRandom(),
                    _ => 0.1 * nextRandom(),
                };
                voice.ScatterSemitones = way == SwarmFlightWay.Scatter ? ((2.0 * nextRandom()) - 1.0) * (layerIndex == 0 ? 7.5 : 15.0) : 0.0;
            }

            if (startsOnChord)
            {
                voice.StartPitch = voice.TargetPitch;
                voice.BasePitch = voice.TargetPitch;
                voice.ScatterSemitones = 0.0;
            }
        }

        // Klingende Stimmen zuerst, innerhalb beider Gruppen nach Tonhöhe.
        double sortKey(Voice voice) => voice.BasePitch + (voice.Rank < audible ? 0.0 : 1_000.0);
    }

    private static int firstVoiceOf(int layerIndex) => layerIndex == 0 ? 0 : layerIndex == 1 ? s_layerSizes[0] : s_layerSizes[0] + s_layerSizes[1];

    private double nextRandom()
    {
        _random = (uint)((_random * 16_807UL) % 2_147_483_647UL);
        return _random / 2_147_483_647.0;
    }

    // ---- Bewegung ----

    private void advanceClocks(int frames)
    {
        double seconds = frames / _sampleRate;
        double beats = seconds * _beatsPerSecond;
        _seconds += seconds;
        _beat += beats;
        _transportBeat += beats;
        _pulseBeat += beats;
    }

    // Neue Tonhöhe, Position und Pegel aller Stimmen für das Ende des Abschnitts.
    private void moveVoices(double elapsedSeconds)
    {
        SwarmParameters parameters = _parameters;
        double glide = 1.0 - Math.Exp(-elapsedSeconds / 0.07);
        double tension = _tension.Approach(parameters.Tension + (_modulationWheel * (1.0 - parameters.Tension)), glide);
        double size = _size.Approach(parameters.Size, glide);
        _light.Approach(Math.Clamp(parameters.Light + ((_velocity - 0.8) * 0.15) + (_pressure * 0.25), 0.0, 1.0), glide);
        double pulse = _pulse.Approach(parameters.Pulse, glide);
        _drive.Approach(parameters.Drive, glide);

        double timeConstant = _isGateOpen ? parameters.AttackMilliseconds / 3_000.0 : parameters.ReleaseMilliseconds / 6_908.0;
        _envelope += ((_isGateOpen ? 1.0 : 0.0) - _envelope) * (1.0 - Math.Exp(-elapsedSeconds / timeConstant));
        if (!_isGateOpen && _envelope < SilentLevel)
        {
            _envelope = 0.0;
        }

        _tensionPhase += elapsedSeconds * (0.5 + (1.5 * tension)) / Math.Tau;
        double tremblePhase = _seconds * 2.1 / Math.Tau;
        double driftPhase = _seconds * 0.42 / Math.Tau;
        double breathPhase = _seconds * 0.9 / Math.Tau;
        double wanderSemitones = tension * tension * 11.0;
        double width = 0.12 + (0.88 * size);

        bool isHeld = Volatile.Read(ref _isMagnetHeld) != 0;
        double magnetStrength = isHeld ? 1.0 : parameters.Pull;
        double magnetPitch = isHeld ? Volatile.Read(ref _magnetPitch) : parameters.PullPitch;
        double magnetPan = isHeld ? Volatile.Read(ref _magnetPan) : parameters.PullPan;

        double flightLength = Math.Max(1e-6, _arrivalBeat - _flightStartBeat);
        double flightPosition = (_beat - _flightStartBeat) / flightLength;
        double levelGlide = 1.0 - Math.Exp(-elapsedSeconds / 0.06);
        double loudness = (0.55 + (0.45 * _velocity)) * _expression * _envelope;

        double stepPosition = (_isTransportPlaying ? _transportBeat : _pulseBeat) * 4.0;
        long step = (long)Math.Floor(stepPosition + 1e-9);
        double stepShare = stepPosition - step;
        double stepSeconds = 0.25 / _beatsPerSecond;
        int[] audibleVoices = s_audibleVoices[parameters.Voices];
        int highStep = audibleHighTarget(step, audibleVoices[2]);

        for (int layerIndex = 0; layerIndex < SwarmParameters.LayerCount; layerIndex++)
        {
            SwarmLayerSettings layer = parameters.Layers[layerIndex];
            bool isLow = layerIndex == 0;
            bool hasVibrato = layer.Source is SwarmSource.Strings or SwarmSource.Choir;
            double layerLevel = layer.Level * layer.Level * layerIndex switch
            {
                0 => 0.115 * (1.0 - (0.8 * tension)) * (0.45 + (0.55 * size)),
                1 => 0.062 * (1.0 - (0.35 * tension)),
                _ => 0.05 * (1.0 - (0.25 * tension)) * smoothStep(0.05, 0.75, size),
            };
            double octaveLevel = 0.15 + (0.85 * smoothStep(0.0, 0.6, size));

            // Puls: Hüllkurve eines Schritts je Schicht.
            double floor = Math.Pow(1.0 - pulse, 1.5);
            double holdShare = layerIndex == 2 ? 0.6 : 0.9;
            bool isLayerHit = isLow ? (step & 1) == 0 : layerIndex == 1 && parameters.IsPatternStepOn((int)(step & 15));
            double peak = 1.0 + (pulse * (layerIndex == 0 ? 0.3 : layerIndex == 1 ? 0.6 : 2.6));
            if (layerIndex == 2 && _highTargetCount > audibleVoices[2])
            {
                // Wenige Stimmen wechseln sich seltener ab, jede spielt also öfter: im Mittel gleich laut halten.
                peak *= 1.0 + (pulse * (Math.Sqrt((double)audibleVoices[2] / _highTargetCount) - 1.0));
            }

            double riseGlide = 1.0 - Math.Exp(-elapsedSeconds / 0.004);
            double fallGlide = 1.0 - Math.Exp(-elapsedSeconds / (stepSeconds * 0.3));

            // Weniger Stimmen klingen einzeln lauter (gleiche Leistung) und stehen näher an der Mitte.
            int audible = audibleVoices[layerIndex];
            layerLevel *= Math.Sqrt((double)s_layerSizes[layerIndex] / audible);
            _spreads[layerIndex] += (0.35 + (0.65 * Math.Min(1.0, (audible - 1) / 4.0)) - _spreads[layerIndex]) * glide;
            double layerWidth = width * (isLow ? 0.25 : 1.0) * _spreads[layerIndex];

            int first = firstVoiceOf(layerIndex);
            for (int voiceIndex = first; voiceIndex < first + s_layerSizes[layerIndex]; voiceIndex++)
            {
                Voice voice = _voices[voiceIndex];
                double flown = Math.Clamp((flightPosition - voice.Delay) / (1.0 - voice.Delay), 0.0, 1.0);
                double eased = flown * flown * flown * ((flown * ((flown * 6.0) - 15.0)) + 10.0);
                voice.BasePitch = voice.StartPitch + ((voice.TargetPitch - voice.StartPitch) * eased);
                double flightPitch = voice.BasePitch;
                if (voice.ScatterSemitones != 0.0 && flown < 1.0)
                {
                    flightPitch += voice.ScatterSemitones * SineTable.Lookup(flown * 0.5) * (1.0 - (flown * 0.4));
                }

                double pitch = flightPitch
                    + ((isLow ? 0.03 : 0.075 + (0.05 * size)) * voice.Detune)
                    + (0.035 * voice.Wander(tremblePhase));
                if (wanderSemitones > 1e-4)
                {
                    pitch += (isLow ? 0.45 : 1.0) * wanderSemitones * voice.Wander(_tensionPhase);
                }

                if (hasVibrato)
                {
                    pitch += 0.10 * SineTable.Lookup((_seconds * (5.1 + (voice.Detune * 0.5))) + voice.SeedA);
                }

                double drift = voice.Wander(driftPhase);
                double pan = (voice.Side * layerWidth) + ((isLow ? 0.08 : 0.34) * drift * size);

                // Magnet: jede Stimme folgt mit ihrer eigenen Trägheit.
                voice.Magnet += (magnetStrength - voice.Magnet) * Math.Min(1.0, elapsedSeconds * (magnetStrength > voice.Magnet ? 3.2 + (2.0 * Math.Abs(voice.Detune)) : 2.4));
                if (voice.Magnet > 1e-4)
                {
                    double pull = voice.Magnet * (isLow ? 0.55 : 0.94);
                    double meetingPitch = magnetPitch + ((layerIndex - 1) * (isLow ? 9.6 : 4.8)) + (voice.Detune * 0.35);
                    pitch += (meetingPitch - pitch) * pull;
                    pan += (magnetPan + (voice.Side * 0.18) - pan) * pull * 0.8;
                }

                voice.Pitch = Math.Clamp(pitch + _pitchBend + notePitchOf(voice.TargetPitch), 8.0, 124.0);
                // Am Rand weich begrenzt: Die äußeren Stimmen bleiben nebeneinander, statt sich zu stapeln.
                voice.Pan = AudioMath.SoftKnee(pan, 0.75, 1.0);

                double wantedLevel = voice.Rank >= audible ? 0.0 : layerLevel * (0.82 + (0.25 * voice.Wander(breathPhase)));
                if (layerIndex == 1 && voice.TargetPitch > _highestPlayedNote)
                {
                    wantedLevel *= octaveLevel;
                }

                voice.Level = voice.IsFresh ? wantedLevel : voice.Level + ((wantedLevel - voice.Level) * levelGlide);
                voice.IsFresh = false;

                bool isHit = layerIndex == 2 ? voice.TargetIndex == highStep : isLayerHit;
                bool isRising = isHit && stepShare < holdShare;
                double pulseTarget = pulse < 0.01 ? 1.0 : isRising ? peak : floor;
                voice.PulseGain += (pulseTarget - voice.PulseGain) * (isRising || pulse < 0.01 ? riseGlide : fallGlide);

                double level = voice.Level * voice.PulseGain * loudness;
                double angle = (voice.Pan + 1.0) * 0.125;
                voice.TargetLeft = (float)(level * SineTable.Lookup(angle + 0.25));
                voice.TargetRight = (float)(level * SineTable.Lookup(angle));
                voice.FramePosition = 3.5 + (3.3 * drift);
            }
        }
    }

    // Arpeggio nur über die Zieltöne, auf denen gerade eine Stimme klingt.
    private int audibleHighTarget(long step, int audibleVoices)
    {
        int audibleTargets = Math.Min(audibleVoices, _highTargetCount);
        int position = arpeggioStep(step, audibleTargets);
        for (int targetIndex = 0; targetIndex < _highTargetCount; targetIndex++)
        {
            if (_highTargetRanks[targetIndex] < audibleTargets && position-- == 0)
            {
                return targetIndex;
            }
        }

        return 0;
    }

    // Auf und ab über die Zieltöne der hohen Schicht.
    private static int arpeggioStep(long step, int targetCount)
    {
        if (targetCount < 2)
        {
            return 0;
        }

        int period = (2 * targetCount) - 2;
        int position = (int)(((step % period) + period) % period);
        return position < targetCount ? position : period - position;
    }

    private static double smoothStep(double lower, double upper, double value)
    {
        double share = Math.Clamp((value - lower) / (upper - lower), 0.0, 1.0);
        return share * share * (3.0 - (2.0 * share));
    }

    private void writeStage()
    {
        for (int voiceIndex = 0; voiceIndex < VoiceCount; voiceIndex++)
        {
            Voice voice = _voices[voiceIndex];
            double level = _isIdle ? 0.0 : Math.Sqrt((voice.TargetLeft * voice.TargetLeft) + (voice.TargetRight * voice.TargetRight)) / 0.12;
            _stage[voiceIndex] = new SwarmVoiceState((float)voice.Pitch, (float)voice.Pan, (float)Math.Min(1.0, level), (float)voice.TargetPitch, voice.Layer);
        }
    }

    // Jede weitere Stimme geht an die Schicht, der im Verhältnis 12 : 30 : 22 am meisten fehlt.
    private static int[][] createAudibleVoices()
    {
        int[][] table = new int[VoiceCount + 1][];
        int[] counts = [1, 1, 1];
        for (int total = 0; total <= VoiceCount; total++)
        {
            if (total > SwarmParameters.LayerCount)
            {
                int neediest = 0;
                double largestGap = double.NegativeInfinity;
                for (int layerIndex = 0; layerIndex < counts.Length; layerIndex++)
                {
                    double gap = ((double)s_layerSizes[layerIndex] * total / VoiceCount) - counts[layerIndex];
                    if (gap > largestGap && counts[layerIndex] < s_layerSizes[layerIndex])
                    {
                        neediest = layerIndex;
                        largestGap = gap;
                    }
                }

                counts[neediest]++;
            }

            table[total] = [.. counts];
        }

        return table;
    }

    private static Voice[] createVoices()
    {
        // Fester Startwert: Der Schwarm hat bei jedem Start dieselben Eigenheiten.
        Random random = new(64);
        Voice[] voices = new Voice[VoiceCount];
        int voiceIndex = 0;
        for (int layerIndex = 0; layerIndex < s_layerSizes.Length; layerIndex++)
        {
            for (int position = 0; position < s_layerSizes[layerIndex]; position++)
            {
                // Plätze gemischt (7 ist teilerfremd zu allen Schichtgrößen): Jeder Akkordton liegt überall im Stereobild.
                int place = ((position * 7) + 3) % s_layerSizes[layerIndex];
                double side = (place % 2 == 0 ? -1.0 : 1.0) * Math.Pow((place + 0.5) / s_layerSizes[layerIndex], 0.5);
                voices[voiceIndex++] = new Voice(layerIndex, position, side, random);
            }
        }

        return voices;
    }

    private enum FlightKind
    {
        NewChord,
        SameChord,
        RemainingKeys,
    }

    /// <summary>Ein Wert, der seinem Ziel weich folgt.</summary>
    private sealed class Smoothed
    {
        public double Value { get; private set; }

        public double Approach(double target, double share) => Value += (target - Value) * share;

        public void Snap(double value) => Value = value;
    }

    /// <summary>Eine der 64 Stimmen: Eigenheiten, Flug und laufender Oszillator.</summary>
    private sealed class Voice
    {
        private readonly double _seedB;
        private readonly double _seedC;
        private readonly uint _startPhase;
        private readonly int _startRank;

        public Voice(int layer, int rank, double side, Random random)
        {
            Layer = layer;
            _startRank = rank;
            Side = side;
            Detune = (2.0 * random.NextDouble()) - 1.0;
            SeedA = random.NextDouble();
            _seedB = random.NextDouble();
            _seedC = random.NextDouble();
            _startPhase = (uint)random.NextInt64(uint.MaxValue);
            Reset();
        }

        public int Layer { get; }

        public double Side { get; }

        public double Detune { get; }

        public double SeedA { get; }

        public double BasePitch { get; set; }

        public double StartPitch { get; set; }

        public double TargetPitch { get; set; }

        public int TargetIndex { get; set; }

        // Wichtigkeit in der Schicht: Es klingen die Stimmen mit dem kleinsten Rang.
        public int Rank { get; set; }

        public double Delay { get; set; }

        public double ScatterSemitones { get; set; }

        public double Magnet { get; set; }

        public double Pitch { get; set; }

        public double Pan { get; set; }

        public double Level { get; set; }

        public double PulseGain { get; set; }

        public bool IsFresh { get; set; }

        public float TargetLeft { get; set; }

        public float TargetRight { get; set; }

        public double FramePosition { get; set; }

        public uint Phase { get; set; }

        public double Increment { get; set; }

        public float LeftGain { get; set; }

        public float RightGain { get; set; }

        public void Reset()
        {
            BasePitch = StartPitch = TargetPitch = Pitch = 60.0;
            TargetIndex = 0;
            Rank = _startRank;
            Delay = ScatterSemitones = Magnet = Pan = Level = Increment = 0.0;
            PulseGain = 1.0;
            IsFresh = true;
            TargetLeft = TargetRight = LeftGain = RightGain = 0f;
            FramePosition = 3.5;
            Phase = _startPhase;
        }

        public void StartFresh(double pitch)
        {
            BasePitch = pitch;
            Increment = 0.0;
            IsFresh = true;
        }

        // Summe dreier unverwandter Sinus: gleichmäßig unruhig, ohne erkennbare Wiederholung.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Wander(double phase)
            => (SineTable.Lookup(phase + SeedA) + (0.7 * SineTable.Lookup((phase * 1.63) + _seedB)) + (0.45 * SineTable.Lookup((phase * 2.71) + _seedC))) / 2.15;
    }
}
