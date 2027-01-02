namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// MIDI-Modul (fest eingebaut): Notenstapel mit Priorität (letzte, tiefste, höchste), Legato, Glide und Tonhöhenrad.
/// Liefert Tonhöhe (1 V/Okt), Gate, Trigger, Anschlag, Modulation (Rad oder Aftertouch) und Bend. Ein neuer Anschlag
/// ohne Legato schließt das Gate für zwei Samples, damit nachfolgende Hüllkurven neu starten.
/// </summary>
public sealed class RackMidiProcessor : RackModuleProcessor
{
    private const int MaximumHeldNotes = 32;
    private const int RetriggerGapSamples = 2;

    private readonly int[] _heldNotes = new int[MaximumHeldNotes];
    private readonly int _glide;
    private readonly int _priority;
    private readonly int _legato;
    private readonly int _bendRange;
    private readonly int _pitchOutput;
    private readonly int _gateOutput;
    private readonly int _velocityOutput;
    private readonly int _triggerOutput;
    private readonly int _modOutput;
    private readonly int _bendOutput;
    private int _heldCount;
    private int _note = -1;
    private int _expressionNote;
    private double _targetVolts;
    private double _currentVolts;
    private bool _hasPlayed;
    private bool _isGateOpen;
    private int _gapSamples;
    private int _triggerSamples;
    private double _velocity;
    private double _modWheel;
    private double _aftertouch;
    private double _pitchBend;
    private readonly double[] _notePitches = new double[128];
    private double _glideCoefficient = 1.0;

    /// <summary>Erzeugt das Modul.</summary>
    public RackMidiProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _glide = ParameterIndex("glide");
        _priority = ParameterIndex("priority");
        _legato = ParameterIndex("legato");
        _bendRange = ParameterIndex("bendRange");
        _pitchOutput = OutputIndex("pitch");
        _gateOutput = OutputIndex("gate");
        _velocityOutput = OutputIndex("velocity");
        _triggerOutput = OutputIndex("trigger");
        _modOutput = OutputIndex("mod");
        _bendOutput = OutputIndex("bend");
    }

    /// <summary>Gespielte Note (−1 = keine Taste).</summary>
    public int CurrentNote => Volatile.Read(ref _note);

    /// <summary>Anschlag der letzten Note (0 bis 1).</summary>
    public double CurrentVelocity => _velocity;

    /// <summary>Verarbeitet ein MIDI-Ereignis (Audio-Thread).</summary>
    public void HandleEvent(in MidiEvent midiEvent)
    {
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                removeNote(midiEvent.NoteNumber);
                if (_heldCount == MaximumHeldNotes)
                {
                    Array.Copy(_heldNotes, 1, _heldNotes, 0, MaximumHeldNotes - 1);
                    _heldCount--;
                }

                _heldNotes[_heldCount++] = Math.Clamp(midiEvent.NoteNumber, 0, 127);
                _velocity = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                selectNote(isNewKey: true);
                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                if (removeNote(midiEvent.NoteNumber))
                {
                    selectNote(isNewKey: false);
                }

                break;
            case MidiEventType.AllNotesOff:
                _heldCount = 0;
                Array.Clear(_notePitches);
                selectNote(isNewKey: false);
                break;
            case MidiEventType.ModulationWheel:
                _modWheel = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.PitchBend:
                _pitchBend = Math.Clamp(midiEvent.Velocity, -1f, 1f);
                break;
            case MidiEventType.NotePitch:
                _notePitches[midiEvent.NoteNumber & 127] = midiEvent.Velocity;
                break;
            case MidiEventType.ChannelPressure:
            case MidiEventType.PolyPressure:
                _aftertouch = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
        }
    }

    /// <inheritdoc />
    public override void Reset()
    {
        _heldCount = 0;
        Volatile.Write(ref _note, -1);
        _isGateOpen = false;
        _gapSamples = 0;
        _triggerSamples = 0;
        _hasPlayed = false;
        _modWheel = 0.0;
        _aftertouch = 0.0;
        _pitchBend = 0.0;
        Array.Clear(_notePitches);
    }

    /// <inheritdoc />
    protected override void OnBlockStart()
    {
        double glideMilliseconds = Parameter(_glide);
        _glideCoefficient = glideMilliseconds <= 0.5 ? 1.0 : 1.0 - Math.Exp(-1.0 / (glideMilliseconds * 0.001 * Context.SampleRate));
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] pitch = Outputs[_pitchOutput];
        double[] gate = Outputs[_gateOutput];
        double[] velocity = Outputs[_velocityOutput];
        double[] trigger = Outputs[_triggerOutput];
        double[] mod = Outputs[_modOutput];
        double[] bend = Outputs[_bendOutput];
        double bendVolts = ((_pitchBend * Parameter(_bendRange)) + _notePitches[_expressionNote]) / 12.0;
        double velocityVolts = _velocity * RackVolts.GateHigh;
        double modVolts = Math.Max(_modWheel, _aftertouch) * RackVolts.GateHigh;
        double bendOutput = _pitchBend * RackVolts.AudioPeak;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            _currentVolts += (_targetVolts - _currentVolts) * _glideCoefficient;
            pitch[sampleIndex] = _currentVolts + bendVolts;
            bool isOpen = _isGateOpen && _gapSamples == 0;
            if (_gapSamples > 0)
            {
                _gapSamples--;
                if (_gapSamples == 0)
                {
                    _triggerSamples = Math.Max(1, (int)(RackVolts.TriggerSeconds * Context.SampleRate));
                }
            }

            gate[sampleIndex] = isOpen ? RackVolts.GateHigh : 0.0;
            trigger[sampleIndex] = _triggerSamples > 0 ? RackVolts.GateHigh : 0.0;
            if (_triggerSamples > 0)
            {
                _triggerSamples--;
            }

            velocity[sampleIndex] = velocityVolts;
            mod[sampleIndex] = modVolts;
            bend[sampleIndex] = bendOutput;
        }
    }

    // Entfernt eine Taste aus dem Stapel; true, wenn sie gehalten war.
    private bool removeNote(int noteNumber)
    {
        for (int index = 0; index < _heldCount; index++)
        {
            if (_heldNotes[index] == noteNumber)
            {
                Array.Copy(_heldNotes, index + 1, _heldNotes, index, _heldCount - index - 1);
                _heldCount--;
                return true;
            }
        }

        return false;
    }

    // Wählt die klingende Note nach der Priorität und steuert Gate und Trigger.
    private void selectNote(bool isNewKey)
    {
        if (_heldCount == 0)
        {
            _isGateOpen = false;
            _gapSamples = 0;
            Volatile.Write(ref _note, -1);
            return;
        }

        int selected = _heldNotes[_heldCount - 1];
        int priority = (int)ParameterTarget(_priority);
        for (int index = 0; index < _heldCount; index++)
        {
            int candidate = _heldNotes[index];
            if ((priority == 1 && candidate < selected) || (priority == 2 && candidate > selected))
            {
                selected = candidate;
            }
        }

        bool isLegato = ParameterTarget(_legato) >= 0.5;
        bool noteChanged = selected != _note;
        _targetVolts = RackVolts.FromNoteNumber(selected);
        if (!_hasPlayed || (!_isGateOpen && ParameterTarget(_glide) <= 0.5))
        {
            _currentVolts = _targetVolts;
        }

        _hasPlayed = true;
        if (!_isGateOpen)
        {
            _isGateOpen = true;
            _triggerSamples = Math.Max(1, (int)(RackVolts.TriggerSeconds * Context.SampleRate));
        }
        else if (!isLegato && (isNewKey || noteChanged))
        {
            // Neuer Anschlag ohne Legato: Gate kurz schließen, damit Hüllkurven neu beginnen (Trigger nach der Lücke).
            _gapSamples = RetriggerGapSamples;
        }

        // Auch nach dem Loslassen gilt die Verstimmung der letzten Note weiter, solange sie ausklingt.
        _expressionNote = selected & 127;
        Volatile.Write(ref _note, selected);
    }
}

/// <summary>
/// Ausgangsmodul (fest eingebaut): Pegel und zwei Eingänge, R ist mit L normalverbunden. ±10 V ergeben 0 dBFS. Die
/// unsichtbaren Ausgänge tragen das Signal nach dem Pegel (für das Instrument und als Normalverbindung des Oszilloskops).
/// </summary>
public sealed class RackOutputProcessor : RackModuleProcessor
{
    /// <summary>Index des linken Ausgangs nach dem Pegel.</summary>
    public const int LeftMonitorOutput = 0;

    /// <summary>Index des rechten Ausgangs nach dem Pegel.</summary>
    public const int RightMonitorOutput = 1;

    private readonly int _level;
    private readonly int _leftInput;
    private readonly int _rightInput;

    /// <summary>Erzeugt das Modul.</summary>
    public RackOutputProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _level = ParameterIndex("level");
        _leftInput = InputIndex("left");
        _rightInput = InputIndex("right");
    }

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] left = inputs.Buffers[_leftInput];
        double[] right = inputs.IsPatched(_rightInput) ? inputs.Buffers[_rightInput] : left;
        double[] leftOut = Outputs[LeftMonitorOutput];
        double[] rightOut = Outputs[RightMonitorOutput];
        double level = Parameter(_level);
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            leftOut[sampleIndex] = left[sampleIndex] * level;
            rightOut[sampleIndex] = right[sampleIndex] * level;
        }
    }
}

/// <summary>Makro-Modul: vier Regler als Steuerspannung 0 bis 10 V – dieselben Regler wie die Makros des Instruments.</summary>
public sealed class RackMacroProcessor : RackModuleProcessor
{
    /// <summary>Namen der vier Makro-Regler.</summary>
    public static readonly string[] MacroNames = ["m1", "m2", "m3", "m4"];

    private readonly int[] _parameters;
    private readonly int[] _outputs;

    /// <summary>Erzeugt das Modul.</summary>
    public RackMacroProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _parameters = [.. MacroNames.Select(ParameterIndex)];
        _outputs = [.. MacroNames.Select(OutputIndex)];
    }

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        for (int macroIndex = 0; macroIndex < _parameters.Length; macroIndex++)
        {
            Array.Fill(Outputs[_outputs[macroIndex]], Parameter(_parameters[macroIndex]) * RackVolts.GateHigh, firstSample, endSample - firstSample);
        }
    }
}

/// <summary>
/// Oszilloskop: schreibt sein Eingangssignal (ohne Kabel das Ausgangssignal nach dem Pegel) in einen Ringpuffer mit der
/// Ausgaberate, den die Oberfläche ohne Sperre liest; „Durch“ reicht das Signal unverändert weiter. Misst Spitze und
/// Periode (für die Anzeige von Spannung und Note).
/// </summary>
public sealed class RackScopeProcessor : RackModuleProcessor
{
    /// <summary>Länge des Ringpuffers (Zweierpotenz, gut 2,7 s bei 48 kHz).</summary>
    public const int BufferLength = 131_072;

    private readonly float[] _buffer = new float[BufferLength];
    private readonly int _signalInput;
    private readonly int _throughOutput;
    private long _writeCount;
    private int _decimationPhase;
    private double _peak;
    private double _previousSample;
    private long _lastCrossing = -1;
    private long _sampleCounter;
    private double _period;

    /// <summary>Erzeugt das Modul.</summary>
    public RackScopeProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _signalInput = InputIndex("signal");
        _throughOutput = OutputIndex("through");
    }

    /// <summary>Zahl der bisher geschriebenen Werte (Schreibposition = Zahl modulo Pufferlänge).</summary>
    public long WriteCount => Volatile.Read(ref _writeCount);

    /// <summary>Abtastrate des Ringpuffers.</summary>
    public double BufferSampleRate => Context.SampleRate / Context.OversamplingFactor;

    /// <summary>Spitzenspannung der letzten Zeit (fällt langsam).</summary>
    public double PeakVolts => Volatile.Read(ref _peak);

    /// <summary>Gemessene Frequenz (0 = keine Schwingung erkannt).</summary>
    public double FrequencyHz
    {
        get
        {
            double period = Volatile.Read(ref _period);
            return period > 0.0 ? Context.SampleRate / period : 0.0;
        }
    }

    /// <summary>Kopiert die neuesten Werte (ältester zuerst) in das Ziel; liefert die Zahl der kopierten Werte.</summary>
    public int CopyRecent(Span<float> destination)
    {
        long written = WriteCount;
        int count = (int)Math.Min(Math.Min(destination.Length, BufferLength), written);
        long first = written - count;
        for (int index = 0; index < count; index++)
        {
            destination[index] = _buffer[(int)((first + index) & (BufferLength - 1))];
        }

        return count;
    }

    /// <inheritdoc />
    public override void Reset()
    {
        _peak = 0.0;
        _previousSample = 0.0;
        _lastCrossing = -1;
        _period = 0.0;
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] signal = inputs.Buffers[_signalInput];
        double[] through = Outputs[_throughOutput];
        int factor = Context.OversamplingFactor;
        double peakDecay = 1.0 - (1.0 / (0.3 * Context.SampleRate));
        double peak = _peak;
        long written = _writeCount;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double sample = signal[sampleIndex];
            through[sampleIndex] = sample;
            double magnitude = Math.Abs(sample);
            peak = magnitude > peak ? magnitude : peak * peakDecay;

            // Steigender Nulldurchgang: Periode für die Frequenzanzeige (gleitend gemittelt).
            if (_previousSample <= 0.0 && sample > 0.0)
            {
                if (_lastCrossing >= 0)
                {
                    double period = _sampleCounter - _lastCrossing;
                    _period = _period <= 0.0 || Math.Abs(period - _period) > _period * 0.2 ? period : _period + ((period - _period) * 0.2);
                }

                _lastCrossing = _sampleCounter;
            }
            else if (_lastCrossing >= 0 && _sampleCounter - _lastCrossing > Context.SampleRate * 0.25)
            {
                _period = 0.0;
                _lastCrossing = -1;
            }

            _previousSample = sample;
            _sampleCounter++;
            if (++_decimationPhase >= factor)
            {
                _decimationPhase = 0;
                _buffer[(int)(written & (BufferLength - 1))] = (float)sample;
                written++;
            }
        }

        Volatile.Write(ref _peak, peak);
        Volatile.Write(ref _writeCount, written);
    }
}
