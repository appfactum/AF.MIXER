using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>
/// AF Organ – Tonrad-Orgel nach dem Vorbild der klassischen elektromagnetischen Orgeln. 91 durchlaufende Tonräder
/// (gleiche Tonhöhe = gleiches Rad, phasenstarre Teiltöne), oberes und unteres Manual mit je neun Zugriegeln in
/// 3-dB-Stufen und ein Pedal mit zwei Zugriegeln. Jede Taste schließt neun Kontakte nacheinander (langsamer Anschlag =
/// breiter gestaffelt), jeder prellt beim Schließen – daraus entsteht der Tastenklick. Leakage mischt alle laufenden
/// Räder leise in gespielte Noten, Crosstalk koppelt die beiden Räder einer Welle, Alterung streut die Pegel.
/// Single-Trigger-Perkussion auf dem oberen Manual, Scanner-Vibrato/Chorus je Manual zuschaltbar, Schwellpedal mit
/// Klangfarbe, zweifach überabgetastete Röhrenstufe, Rotor-Lautsprecher. Das Mod-Rad schaltet das Leslie um,
/// CC 11 ist das Schwellpedal. Feste Zufalls-Startwerte: zweimal rendern ergibt dasselbe.
/// </summary>
public sealed class TonewheelOrgan : IInstrument
{
    private const int ToneWheelCount = 91;
    private const int WheelSlots = ToneWheelCount + 1;
    private const int LowestWheelNoteNumber = 24;
    private const int ManualCount = 3;
    private const int KeyCount = 128;
    private const int MaximumContacts = 1024;
    private const int ShaftPartnerDistance = 48;
    private const double ContactRampSeconds = 0.002;
    private const double BounceRampSeconds = 0.0003;
    private const double OutputHeadroom = 0.05;
    private const double OutputMakeupGain = 2.0;
    private const double ExpressionRangeDecibels = 30.0;
    private const double ExpressionSmoothingSeconds = 0.02;
    private const double NoiseClickWeight = 0.3;
    private const double DrawbarSlewPerBlock = 0.25;
    private const double DeepChorusDepthSeconds = 0.0014;
    private static readonly int[] DrawbarSemitoneOffsets = [-12, 7, 0, 12, 19, 24, 28, 31, 36];

    // Reihenfolge, in der die Kontakte einer Taste den Sammelschienen begegnen (Anteil am Tastenweg).
    private static readonly double[] ContactOrder = [0.25, 0.0, 0.5, 0.125, 0.75, 0.375, 0.875, 0.625, 1.0];

    // Pedal: 16′ und 8′ sind Mischungen mehrerer Räder (Grundton plus etwas Oktave und Quinte).
    private static readonly (int Drawbar, int Offset, double Weight)[] PedalComponents =
        [(0, -12, 1.0), (0, 0, 0.32), (0, 7, 0.12), (1, 0, 1.0), (1, 12, 0.28), (1, 19, 0.1)];

    private readonly double[] _wheelPhases = new double[WheelSlots];
    private readonly double[] _wheelIncrements = new double[WheelSlots];
    private readonly double[] _wheelLevels = new double[WheelSlots];
    private readonly double[] _wheelHarmonicContent = new double[WheelSlots];
    private readonly double[] _wheelSines = new double[WheelSlots];
    private readonly double[] _wheelCosines = new double[WheelSlots];
    private readonly double[] _rotationCosines = new double[WheelSlots];
    private readonly double[] _rotationSines = new double[WheelSlots];
    private readonly int[] _manualContacts = new int[ManualCount];
    private readonly double[] _effectiveGains = new double[ManualCount * WheelSlots];
    private readonly double[] _drawbarLevels = new double[ManualCount * TonewheelOrganParameters.DrawbarCount];
    private readonly double[] _leakWeights = new double[WheelSlots];
    private readonly double[] _levelScatter = new double[WheelSlots];
    private readonly int[] _shaftPartners = new int[WheelSlots];
    private readonly double[] _wheelGains = new double[ManualCount * WheelSlots];
    private readonly double[] _busActivity = new double[ManualCount];
    private readonly Contact[] _contacts = new Contact[MaximumContacts];
    private readonly bool[] _isKeyHeld = new bool[ManualCount * KeyCount];
    private readonly int[] _upperHeldKeys = new int[KeyCount];
    private readonly AnalogDrift _randomSource = new(0x0B3);
    private readonly BiquadFilter _clickFilter = new();
    private readonly FractionalDelayLine _scannerDelay = new();
    private readonly OrganLeslie _leslie = new();
    private readonly ComboOrgan _combo = new();
    private readonly NoteExpressionTable _expressionTable = new();
    private readonly bool[] _isKeyBent = new bool[ManualCount * KeyCount];
    private readonly SpringReverb _springReverb = new();
    private double _bypassToneState;
    private double _bypassToneStateSecond;
    private readonly DcBlocker _dcBlocker = new();
    private readonly HalfBandDecimator _preampDecimator = new(31, 8.0);
    private TonewheelOrganParameters _parameters;
    private double _sampleRate = 48_000.0;
    private int _contactCount;
    private int _upperHeldCount;
    private double _percussionEnvelope;
    private double _percussionDecay;
    private double _clickEnvelope;
    private double _clickDecay;
    private double _scannerPhase;
    private double _expression = 1.0;
    private double _expressionTarget = 1.0;
    private double _expressionCoefficient;
    private double _toneState;
    private double _toneStateSecond;
    private double _preampPrevious;
    private double _appliedAge = -1.0;
    private bool _appliedGearTuning;
    private bool _isOscillating;
    private bool _areEffectiveGainsDirty = true;
    private double _appliedCrosstalk = -1.0;
    private double _appliedLeakage = -1.0;
    private double _expressionGain = 1.0;
    private double _toneCoefficient;
    private double _appliedDrive = -1.0;
    private double _preampDrive = 1.0;
    private double _preampCompensation = 1.0;
    private int _unsettledCount;

    // Kontakte verstimmter Tasten: Sie hängen nicht am Tonrad, sondern an einem eigenen Zeiger.
    private int _bentContactCount;
    private double _bentPercussion;

    /// <summary>Erzeugt die Orgel.</summary>
    public TonewheelOrgan(TonewheelOrganParameters parameters)
    {
        _parameters = parameters;
        _leslie.Speed = parameters.RotarySpeed;
        _expressionTarget = parameters.Expression;
        _expression = parameters.Expression;
    }

    /// <summary>Einstellungen.</summary>
    public TonewheelOrganParameters Parameters => _parameters;

    /// <summary>Das Leslie-Kabinett (Drehzahlen und Rotorstellung für Anzeige und Tests).</summary>
    public OrganLeslie Leslie => _leslie;

    /// <summary>Lädt andere Einstellungen (im Audio-Thread erlaubt: keine Speicheranforderung).</summary>
    public void LoadParameters(TonewheelOrganParameters parameters)
    {
        if (parameters.Model != _parameters.Model)
        {
            // Modellwechsel: gehaltene Töne der bisherigen Klangerzeugung enden, neue Anschläge spielen das neue Modell.
            for (int keyIndex = 0; keyIndex < _isKeyHeld.Length; keyIndex++)
            {
                if (_isKeyHeld[keyIndex])
                {
                    ReleaseKey((OrganManual)(keyIndex / KeyCount), keyIndex % KeyCount);
                }
            }
        }

        _parameters = parameters;
        _leslie.Speed = parameters.RotarySpeed;
        _expressionTarget = parameters.Expression;
        UpdateWheelCharacter();
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        AnalogDrift scatterSource = new(0x7E1);
        for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
        {
            _wheelPhases[wheelNumber] = (wheelNumber * 0.618034) % 1.0;
            _levelScatter[wheelNumber] = scatterSource.NextRandomBipolar();

            // Leakage: hohe Räder streuen stärker in die Sammelschienen als tiefe.
            _leakWeights[wheelNumber] = (0.4 + (0.6 * ((scatterSource.NextRandomBipolar() + 1.0) * 0.5))) * (0.3 + (0.7 * wheelNumber / ToneWheelCount));
            int partner = wheelNumber + ShaftPartnerDistance <= ToneWheelCount ? wheelNumber + ShaftPartnerDistance : wheelNumber - ShaftPartnerDistance;
            _shaftPartners[wheelNumber] = partner >= 1 ? partner : 0;
        }

        _appliedAge = -1.0;
        UpdateWheelCharacter();
        UpdateDrawbarLevels(_parameters, isImmediate: true);
        _clickFilter.Configure(BiquadFilterType.BandPass, 3_200.0, 0.8, sampleRate);
        _clickDecay = Math.Exp(-1.0 / (0.0025 * sampleRate));
        _expressionCoefficient = 1.0 - Math.Exp(-1.0 / (ExpressionSmoothingSeconds * sampleRate));
        _scannerDelay.Prepare((int)(0.005 * sampleRate));
        _combo.Prepare(sampleRate);
        _leslie.Prepare(sampleRate);
        _leslie.Configure(_parameters);
        _leslie.SnapToTarget();
        _springReverb.Prepare(sampleRate);
        _dcBlocker.Prepare(sampleRate);
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                {
                    OrganManual manual = ManualFor(midiEvent.NoteNumber, midiEvent.Channel);
                    PressKey(manual, midiEvent.NoteNumber, midiEvent.Velocity);
                    break;
                }

            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                {
                    // Losgelassen wird auf jedem Manual, auf dem die Taste klingt (Split kann sich inzwischen geändert haben).
                    for (int manualIndex = 0; manualIndex < ManualCount; manualIndex++)
                    {
                        ReleaseKey((OrganManual)manualIndex, midiEvent.NoteNumber);
                    }

                    break;
                }

            case MidiEventType.AllNotesOff:
                for (int manualIndex = 0; manualIndex < ManualCount; manualIndex++)
                {
                    for (int noteNumber = 0; noteNumber < KeyCount; noteNumber++)
                    {
                        ReleaseKey((OrganManual)manualIndex, noteNumber);
                    }
                }

                _expressionTable.Reset();
                break;
            case MidiEventType.NotePitch when _expressionTable.Handle(midiEvent):
                bendNote(midiEvent.NoteNumber);
                break;
            case MidiEventType.ModulationWheel:
                _leslie.Speed = midiEvent.Velocity >= 0.5f ? RotarySpeed.Fast : RotarySpeed.Slow;
                break;
            case MidiEventType.Expression:
                _expressionTarget = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
        }
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        TonewheelOrganParameters parameters = _parameters;
        bool isNormalPercussion = parameters.IsPercussionEnabled && !parameters.IsPercussionSoft;
        double upperVolume = isNormalPercussion && parameters.PercussionNormalLowersDrawbars ? 0.7 : 1.0;
        double percussionLevel = parameters.IsPercussionSoft ? parameters.PercussionSoftLevel : parameters.PercussionNormalLevel;
        int percussionOffset = parameters.IsPercussionThirdHarmonic ? 19 : 12;
        (double vibratoDepthSeconds, bool isChorus) = VibratoSettings(parameters.VibratoMode);
        vibratoDepthSeconds *= parameters.VibratoDepth;
        double scannerStep = parameters.ScannerRateHz * (parameters.VibratoMode == OrganVibratoMode.ChorusDeep ? 0.8 : 1.0) / _sampleRate;
        double drive = 1.0 + (parameters.Drive * 6.0);
        double crosstalk = parameters.Crosstalk * 0.06;
        double leakage = parameters.Leakage * 0.012;
        // Klickrauschen wächst mit dem Quadrat des Reglers: kleine Werte bleiben dezent.
        double clickAmount = parameters.KeyClick * parameters.KeyClick * NoiseClickWeight;
        bool upperVibrato = parameters.IsUpperVibratoOn;
        bool isLeslieOn = parameters.IsRotarySpeakerEnabled;
        bool isCombo = parameters.Model != OrganModel.Tonewheel;
        if (isCombo)
        {
            _combo.Configure(parameters);
        }

        bool isPedalBypassing = isLeslieOn && parameters.IsPedalBypassingLeslie;
        double springAmount = parameters.SpringReverb;
        if (isLeslieOn)
        {
            _leslie.Configure(parameters);
            _leslie.TempoOffset = parameters.LeslieTempoOffset;
        }
        bool lowerVibrato = parameters.IsLowerVibratoOn;

        UpdateDrawbarLevels(parameters, isImmediate: false);

        // Die Räder drehen als Zeiger (Rotation statt Tabellenzugriff), solange etwas klingt; sonst läuft nur die Phase
        // blockweise weiter, damit der nächste Ton phasenrichtig einsetzt.
        if ((_contactCount > 0 || _percussionEnvelope > 1e-5) && !_isOscillating)
        {
            StartOscillators();
        }

        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            double organSignal;
            double pedalBus = 0.0;
            if (isCombo)
            {
                organSignal = _combo.Process();
            }
            else
            {
                if (_unsettledCount > 0)
                {
                    UpdateContacts();
                    _areEffectiveGainsDirty = true;
                }

                double upperBus = 0.0;
                double lowerBus = 0.0;
                if (_isOscillating)
                {
                    // Übersprechen und Leakage hängen nur von den Kontakten ab: sie werden in wirksame Pegel je Rad
                    // eingerechnet, sobald sich etwas ändert – im eingeschwungenen Zustand bleibt eine einzige Schleife.
                    if (_areEffectiveGainsDirty || crosstalk != _appliedCrosstalk || leakage != _appliedLeakage)
                    {
                        RebuildEffectiveGains(crosstalk, leakage);
                    }

                    SynthesizeWheels(out upperBus, out lowerBus, out pedalBus);
                    if (_bentContactCount > 0)
                    {
                        synthesizeBentContacts(parameters.IsPercussionThirdHarmonic ? 4 : 3, ref upperBus, ref lowerBus, ref pedalBus);
                    }
                }

                upperBus *= upperVolume;
                if (parameters.IsPercussionEnabled && _percussionEnvelope > 1e-5)
                {
                    upperBus += PercussionSignal(percussionOffset) * _percussionEnvelope * percussionLevel;
                    _percussionEnvelope *= _percussionDecay;
                }

                double clickSample = 0.0;
                if (_clickEnvelope > 1e-5)
                {
                    clickSample = _clickFilter.Process(_randomSource.NextRandomBipolar()) * _clickEnvelope * clickAmount;
                    _clickEnvelope *= _clickDecay;
                }
                else
                {
                    _clickFilter.FlushDenormals();
                }

                double vibratoInput = (upperVibrato ? upperBus : 0.0) + (lowerVibrato ? lowerBus : 0.0);
                double dryInput = (upperVibrato ? 0.0 : upperBus) + (lowerVibrato ? 0.0 : lowerBus) + (isPedalBypassing ? 0.0 : pedalBus) + clickSample;
                organSignal = ApplyScanner(vibratoInput, vibratoDepthSeconds, isChorus, scannerStep) + dryInput;
            }


            // Schwellpedal: leiser und zugleich dunkler; die Röhrenstufe wird mit dem Pedal stärker angefahren.
            UpdateExpression(drive);
            // Zwei Tiefpass-Stufen (12 dB/Oktave): leise gespielt wird die Orgel deutlich dunkler, wie beim echten Schweller.
            _toneState = AudioMath.FlushTiny(_toneState + ((organSignal - _toneState) * _toneCoefficient));
            _toneStateSecond = AudioMath.FlushTiny(_toneStateSecond + ((_toneState - _toneStateSecond) * _toneCoefficient));
            double expressed = _toneStateSecond * _expressionGain;

            double driven = Preamp(expressed * OutputHeadroom, parameters.Drive);
            driven = _dcBlocker.Process(driven);

            // Federhall sitzt vor dem Leslie: der Hall dreht sich mit.
            if (springAmount > 0.0)
            {
                driven = _springReverb.Process(driven, springAmount);
            }

            double leftSample = driven;
            double rightSample = driven;
            if (isLeslieOn)
            {
                _leslie.Process(driven, out leftSample, out rightSample);
            }

            // Pedal am Leslie vorbei: eigener, linearer Bassweg mit Schwellpedal.
            if (isPedalBypassing)
            {
                _bypassToneState = AudioMath.FlushTiny(_bypassToneState + ((pedalBus - _bypassToneState) * _toneCoefficient));
                _bypassToneStateSecond = AudioMath.FlushTiny(_bypassToneStateSecond + ((_bypassToneState - _bypassToneStateSecond) * _toneCoefficient));
                double bass = _bypassToneStateSecond * _expressionGain * OutputHeadroom * _preampDrive * _preampCompensation;
                leftSample += bass;
                rightSample += bass;
            }

            leftChannel[frameIndex] = (float)(leftSample * parameters.Volume * OutputMakeupGain);
            rightChannel[frameIndex] = (float)(rightSample * parameters.Volume * OutputMakeupGain);
        }

        AdvancePhases(frameCount);
    }

    /// <inheritdoc />
    public void Reset()
    {
        Array.Clear(_isKeyHeld);
        Array.Clear(_isKeyBent);
        _expressionTable.Reset();
        _bentContactCount = 0;
        _bentPercussion = 0.0;
        Array.Clear(_wheelGains);
        Array.Clear(_busActivity);
        Array.Clear(_manualContacts);
        _areEffectiveGainsDirty = true;
        _contactCount = 0;
        _unsettledCount = 0;
        _isOscillating = false;
        _upperHeldCount = 0;
        _percussionEnvelope = 0.0;
        _clickEnvelope = 0.0;
        _toneState = 0.0;
        _toneStateSecond = 0.0;
        _preampPrevious = 0.0;
        _preampDecimator.Reset();
        _scannerDelay.Clear();
        _leslie.Reset();
        _combo.Reset();
        _springReverb.Reset();
        _bypassToneState = 0.0;
        _bypassToneStateSecond = 0.0;
    }

    private static (double DepthSeconds, bool IsChorus) VibratoSettings(OrganVibratoMode vibratoMode) => vibratoMode switch
    {
        OrganVibratoMode.Vibrato1 or OrganVibratoMode.Chorus1 => (0.00035, vibratoMode == OrganVibratoMode.Chorus1),
        OrganVibratoMode.Vibrato2 or OrganVibratoMode.Chorus2 => (0.0006, vibratoMode == OrganVibratoMode.Chorus2),
        OrganVibratoMode.Vibrato3 or OrganVibratoMode.Chorus3 => (0.0009, vibratoMode == OrganVibratoMode.Chorus3),
        OrganVibratoMode.ChorusDeep => (DeepChorusDepthSeconds, true),
        _ => (0.0, false),
    };

    private static double DrawbarGain(double drawbarPosition)
        => drawbarPosition <= 0.0 ? 0.0 : Math.Pow(10.0, -3.0 * (8.0 - Math.Min(8.0, drawbarPosition)) / 20.0);

    private static int WheelForNote(int noteNumber)
    {
        int wheelNumber = noteNumber - LowestWheelNoteNumber + 1;
        while (wheelNumber < 1)
        {
            wheelNumber += 12;
        }

        while (wheelNumber > ToneWheelCount)
        {
            wheelNumber -= 12;
        }

        return wheelNumber;
    }

    // Grenzfrequenz des Schwellpedal-Tiefpasses: 600 Hz (leise) bis über 20 kHz (voll).
    private double ToneCoefficient(double expression)
    {
        double cutoffHz = Math.Min(0.45 * _sampleRate, 600.0 * Math.Pow(2.0, expression * 5.2));
        return 1.0 - Math.Exp(-2.0 * Math.PI * cutoffHz / _sampleRate);
    }

    // Schwellpedal geglättet; Kurven nur neu berechnen, wenn sich der Wert merklich ändert.
    private void UpdateExpression(double drive)
    {
        double difference = _expressionTarget - _expression;
        if (Math.Abs(difference) < 1e-5 && Math.Abs(drive - _appliedDrive) < 1e-9 && _toneCoefficient > 0.0)
        {
            return;
        }

        _expression = Math.Abs(difference) < 1e-5 ? _expressionTarget : _expression + (difference * _expressionCoefficient);
        _expressionGain = AudioMath.DecibelsToGain(-ExpressionRangeDecibels * Math.Pow(1.0 - _expression, 1.4));
        _toneCoefficient = ToneCoefficient(_expression);
        _appliedDrive = drive;
        _preampDrive = drive * (0.35 + (0.65 * _expression));
        _preampCompensation = 1.0 / Math.Tanh(_preampDrive * 0.5);
    }

    // Röhrenstufe mit zweifacher Überabtastung: weicher Einsatz, leicht asymmetrisch (gerade Obertöne).
    private double Preamp(double input, double driveAmount)
    {
        double drive = _preampDrive;
        double compensation = _preampCompensation;
        double middle = 0.5 * (_preampPrevious + input);
        _preampPrevious = input;
        double first = AudioMath.FastTanh(middle * drive) * compensation * 0.5;
        double second = AudioMath.FastTanh(input * drive) * compensation * 0.5;
        first += 0.08 * driveAmount * first * first;
        second += 0.08 * driveAmount * second * second;
        return _preampDecimator.Process(first, second);
    }

    private OrganManual ManualFor(int noteNumber, int channel)
    {
        TonewheelOrganParameters parameters = _parameters;
        if (parameters.UsesMidiChannels && channel is 1 or 2)
        {
            return channel == 1 ? OrganManual.Lower : OrganManual.Pedal;
        }

        return parameters.KeyboardMode switch
        {
            OrganKeyboardMode.Split => noteNumber < parameters.SplitNote ? OrganManual.Lower : OrganManual.Upper,
            OrganKeyboardMode.SplitWithPedal => noteNumber < parameters.PedalSplitNote ? OrganManual.Pedal
                : noteNumber < parameters.SplitNote ? OrganManual.Lower : OrganManual.Upper,
            _ => OrganManual.Upper,
        };
    }

    // Pegelstreuung, Wellenform und Stimmung der Räder; nur bei Änderung neu berechnet (ohne Speicheranforderung).
    private void UpdateWheelCharacter()
    {
        TonewheelOrganParameters parameters = _parameters;
        if (Math.Abs(parameters.Age - _appliedAge) < 1e-9 && parameters.IsGearTuningOn == _appliedGearTuning)
        {
            return;
        }

        _appliedAge = parameters.Age;
        _appliedGearTuning = parameters.IsGearTuningOn;
        for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
        {
            // Die Zahnradübersetzungen des Originals treffen die gleichstufige Stimmung nicht ganz exakt.
            double gearDeviationCents = parameters.IsGearTuningOn ? (((wheelNumber * 7919) % 13) - 6) * 0.06 : 0.0;
            double frequencyHz = AudioMath.NoteNumberToFrequency(LowestWheelNoteNumber + wheelNumber - 1 + (gearDeviationCents / 100.0));
            _wheelIncrements[wheelNumber] = frequencyHz / _sampleRate;
            _rotationCosines[wheelNumber] = Math.Cos(2.0 * Math.PI * _wheelIncrements[wheelNumber]);
            _rotationSines[wheelNumber] = Math.Sin(2.0 * Math.PI * _wheelIncrements[wheelNumber]);

            // Tiefe Räder sind weniger sinusförmig (Form der Zahnflanken); Alterung verstärkt das und streut die Pegel.
            double baseHarmonic = wheelNumber <= 12 ? 0.04 : 0.012;
            _wheelHarmonicContent[wheelNumber] = baseHarmonic + (parameters.Age * 0.03);
            _wheelLevels[wheelNumber] = AudioMath.DecibelsToGain(_levelScatter[wheelNumber] * parameters.Age * 2.5);
        }
    }

    private double PercussionSignal(int percussionOffset)
    {
        double percussionSignal = _bentContactCount > 0 ? _bentPercussion : 0.0;
        for (int index = 0; index < _upperHeldCount; index++)
        {
            // Verstimmte Tasten haben ihren Anteil schon selbst geliefert (obere Tasten liegen vorn in der Liste).
            if (_isKeyBent[_upperHeldKeys[index]])
            {
                continue;
            }

            int wheelNumber = WheelForNote(_upperHeldKeys[index] + percussionOffset);
            percussionSignal += _wheelSines[wheelNumber];
        }

        return percussionSignal;
    }

    private void PressKey(OrganManual manual, int noteNumber, float velocity)
    {
        int keyIndex = ((int)manual * KeyCount) + noteNumber;
        if ((uint)noteNumber >= KeyCount || _isKeyHeld[keyIndex])
        {
            return;
        }

        _isKeyHeld[keyIndex] = true;
        _isKeyBent[keyIndex] = false;
        TonewheelOrganParameters parameters = _parameters;
        if (parameters.Model != OrganModel.Tonewheel)
        {
            _combo.Press(manual, noteNumber, _expressionTable.PitchRatio(noteNumber));
            return;
        }

        if (!_isOscillating)
        {
            StartOscillators();
        }

        if (manual == OrganManual.Upper)
        {
            // Single-Trigger: die Perkussion startet nur, wenn vorher alle Tasten des oberen Manuals losgelassen waren.
            if (_upperHeldCount == 0)
            {
                _percussionEnvelope = 1.0;
                double seconds = parameters.IsPercussionFast ? parameters.PercussionFastSeconds : parameters.PercussionSlowSeconds;
                _percussionDecay = Math.Pow(0.1, 1.0 / (Math.Max(0.01, seconds) * _sampleRate));
            }

            _upperHeldKeys[_upperHeldCount++] = noteNumber;
        }

        // Ein Akkord klickt nicht lauter als ein einzelner Ton.
        _clickEnvelope = Math.Min(1.0, _clickEnvelope + 0.7);

        // Langsamer Anschlag = die neun Kontakte schließen weiter auseinander.
        double travelSeconds = parameters.ContactSpread * (0.0003 + (0.004 * (1.0 - Math.Clamp(velocity, 0f, 1f))));
        if (manual == OrganManual.Pedal)
        {
            double[] pedalBars = parameters.PedalDrawbars;
            foreach ((int drawbar, int offset, double weight) in PedalComponents)
            {
                AddContact(manual, noteNumber, noteNumber + offset, SlotFor(manual, drawbar), weight, travelSeconds * ContactOrder[drawbar * 4]);
            }

            bendNewKey(manual, noteNumber);
            return;
        }

        // Jede Taste schließt alle neun Kontakte; die Zugriegel bestimmen den Pegel der Sammelschienen und wirken
        // deshalb auch auf gehaltene Töne sofort – wie bei der echten Orgel.
        for (int drawbarIndex = 0; drawbarIndex < TonewheelOrganParameters.DrawbarCount; drawbarIndex++)
        {
            AddContact(manual, noteNumber, noteNumber + DrawbarSemitoneOffsets[drawbarIndex], SlotFor(manual, drawbarIndex), 1.0, travelSeconds * ContactOrder[drawbarIndex]);
        }

        bendNewKey(manual, noteNumber);
    }

    private void bendNewKey(OrganManual manual, int noteNumber)
    {
        if (_expressionTable.Pitch(noteNumber) != 0.0)
        {
            bendKey(manual, noteNumber, _expressionTable.PitchRatio(noteNumber));
        }
    }

    // Tonhöhe einer Note (MIDI 2.0): auf jedem Manual, auf dem die Taste liegt.
    private void bendNote(int noteNumber)
    {
        double pitchRatio = _expressionTable.PitchRatio(noteNumber);
        _combo.SetPitch(noteNumber, pitchRatio);
        for (int manualIndex = 0; manualIndex < ManualCount; manualIndex++)
        {
            int keyIndex = (manualIndex * KeyCount) + noteNumber;
            if (_isKeyHeld[keyIndex] && (pitchRatio != 1.0 || _isKeyBent[keyIndex]))
            {
                bendKey((OrganManual)manualIndex, noteNumber, pitchRatio);
            }
        }
    }

    // Die Tonräder drehen für alle Tasten gleich. Eine verstimmte Taste bekommt deshalb eigene Zeiger, die genau in der
    // Stellung ihrer Räder beginnen – der Wechsel ist nicht zu hören. Dort bleibt sie bis zum Loslassen.
    private void bendKey(OrganManual manual, int noteNumber, double pitchRatio)
    {
        bool isNewlyBent = false;
        for (int contactIndex = 0; contactIndex < _contactCount; contactIndex++)
        {
            ref Contact contact = ref _contacts[contactIndex];
            if (contact.NoteNumber != noteNumber || contact.Manual != manual || !contact.IsClosing)
            {
                continue;
            }

            int wheelNumber = contact.WheelIndex % WheelSlots;
            if (!contact.IsBent)
            {
                contact.IsBent = true;
                contact.Sine = _wheelSines[wheelNumber];
                contact.Cosine = _wheelCosines[wheelNumber];
                _bentContactCount++;
                isNewlyBent = true;
            }

            (contact.RotationSine, contact.RotationCosine) = Math.SinCos(2.0 * Math.PI * Math.Min(0.485, _wheelIncrements[wheelNumber] * pitchRatio));
        }

        if (isNewlyBent)
        {
            _isKeyBent[((int)manual * KeyCount) + noteNumber] = true;
            RebuildWheelGains();
        }
    }

    // Verstimmte Kontakte ein Sample weiterdrehen und auf ihre Sammelschienen geben.
    private void synthesizeBentContacts(int percussionDrawbar, ref double upperBus, ref double lowerBus, ref double pedalBus)
    {
        double percussion = 0.0;
        for (int contactIndex = 0; contactIndex < _contactCount; contactIndex++)
        {
            ref Contact contact = ref _contacts[contactIndex];
            if (!contact.IsBent)
            {
                continue;
            }

            double sine = (contact.Sine * contact.RotationCosine) + (contact.Cosine * contact.RotationSine);
            contact.Cosine = (contact.Cosine * contact.RotationCosine) - (contact.Sine * contact.RotationSine);
            contact.Sine = sine;
            int wheelNumber = contact.WheelIndex % WheelSlots;
            double third = sine * (3.0 - (4.0 * sine * sine));
            double sample = _wheelLevels[wheelNumber] * (sine + (_wheelHarmonicContent[wheelNumber] * third)) * contact.CurrentGain * contact.Weight * _drawbarLevels[contact.Slot];
            switch (contact.Manual)
            {
                case OrganManual.Upper:
                    upperBus += sample;
                    if (contact.Slot == percussionDrawbar && contact.IsClosing)
                    {
                        percussion += sine;
                    }

                    break;
                case OrganManual.Lower:
                    lowerBus += sample;
                    break;
                default:
                    pedalBus += sample;
                    break;
            }
        }

        _bentPercussion = percussion;
    }

    private static int SlotFor(OrganManual manual, int drawbarIndex) => ((int)manual * TonewheelOrganParameters.DrawbarCount) + drawbarIndex;

    // Zielpegel der Sammelschienen aus den Zugriegeln; Bewegungen werden je Block begrenzt (kein Knacken beim Ziehen).
    private void UpdateDrawbarLevels(TonewheelOrganParameters parameters, bool isImmediate)
    {
        bool hasChanged = false;
        for (int manualIndex = 0; manualIndex < ManualCount; manualIndex++)
        {
            OrganManual manual = (OrganManual)manualIndex;
            double[] drawbars = manual switch
            {
                OrganManual.Upper => parameters.ActiveUpperDrawbars,
                OrganManual.Lower => parameters.ActiveLowerDrawbars,
                _ => parameters.PedalDrawbars,
            };
            for (int drawbarIndex = 0; drawbarIndex < TonewheelOrganParameters.DrawbarCount; drawbarIndex++)
            {
                bool isCancelledByPercussion = manual == OrganManual.Upper && parameters.IsPercussionEnabled
                    && parameters.PercussionCancelsOneFoot && drawbarIndex == TonewheelOrganParameters.DrawbarCount - 1;
                double target = isCancelledByPercussion || drawbarIndex >= drawbars.Length ? 0.0 : DrawbarGain(drawbars[drawbarIndex]);
                int slot = SlotFor(manual, drawbarIndex);
                double current = _drawbarLevels[slot];
                if (current == target)
                {
                    continue;
                }

                _drawbarLevels[slot] = isImmediate ? target : current + Math.Clamp(target - current, -DrawbarSlewPerBlock, DrawbarSlewPerBlock);
                hasChanged = true;
            }
        }

        if (hasChanged)
        {
            RebuildWheelGains();
        }
    }

    private void RebuildWheelGains()
    {
        Array.Clear(_wheelGains);
        Array.Clear(_busActivity);
        for (int contactIndex = 0; contactIndex < _contactCount; contactIndex++)
        {
            ref Contact contact = ref _contacts[contactIndex];
            double gain = contact.CurrentGain * contact.Weight * _drawbarLevels[contact.Slot];
            if (!contact.IsBent)
            {
                _wheelGains[contact.WheelIndex] += gain;
            }

            _busActivity[(int)contact.Manual] += gain;
        }

        _areEffectiveGainsDirty = true;
    }

    private void AddContact(OrganManual manual, int noteNumber, int wheelNote, int slot, double weight, double delaySeconds)
    {
        if (_contactCount >= MaximumContacts)
        {
            return;
        }

        double click = _parameters.KeyClick;
        double jitter = (_randomSource.NextRandomBipolar() + 1.0) * 0.5;
        _contacts[_contactCount++] = new Contact
        {
            Manual = manual,
            NoteNumber = noteNumber,
            WheelIndex = ((int)manual * WheelSlots) + WheelForNote(wheelNote),
            TargetGain = 1.0,
            Slot = slot,
            Weight = weight,
            CurrentGain = 0.0,
            DelaySamples = (int)((delaySeconds + (jitter * 0.0002 * click)) * _sampleRate),
            BounceSamples = (int)(click * (0.0002 + (0.0005 * jitter)) * _sampleRate),
            IsTouching = true,
            IsClosing = true,
        };
        _manualContacts[(int)manual]++;
        _unsettledCount++;
    }

    private void ReleaseKey(OrganManual manual, int noteNumber)
    {
        int keyIndex = ((int)manual * KeyCount) + noteNumber;
        if ((uint)noteNumber >= KeyCount || !_isKeyHeld[keyIndex])
        {
            return;
        }

        _isKeyHeld[keyIndex] = false;
        _combo.Release(manual, noteNumber);
        if (manual == OrganManual.Upper)
        {
            for (int index = 0; index < _upperHeldCount; index++)
            {
                if (_upperHeldKeys[index] == noteNumber)
                {
                    _upperHeldKeys[index] = _upperHeldKeys[--_upperHeldCount];
                    break;
                }
            }
        }

        // Beim Loslassen öffnen die Kontakte nur weich (kein Prellen, kein Rauschen) – sonst knistert jedes Notenende.
        for (int contactIndex = 0; contactIndex < _contactCount; contactIndex++)
        {
            ref Contact contact = ref _contacts[contactIndex];
            if (contact.NoteNumber == noteNumber && contact.Manual == manual && contact.IsClosing)
            {
                contact.IsClosing = false;
                contact.DelaySamples = 0;
                contact.BounceSamples = 0;
                if (contact.IsSettled)
                {
                    contact.IsSettled = false;
                    _unsettledCount++;
                }
            }
        }
    }

    private void UpdateContacts()
    {
        double rampStep = 1.0 / (ContactRampSeconds * _sampleRate);
        double bounceStep = 1.0 / (BounceRampSeconds * _sampleRate);
        for (int contactIndex = 0; contactIndex < _contactCount; contactIndex++)
        {
            ref Contact contact = ref _contacts[contactIndex];
            if (contact.IsSettled)
            {
                continue;
            }

            if (contact.DelaySamples > 0)
            {
                contact.DelaySamples--;
                continue;
            }

            // Prellen: der Kontakt berührt die Schiene in kurzen, zufälligen Abständen, bevor er fest anliegt.
            double step = rampStep;
            if (contact.BounceSamples > 0)
            {
                contact.BounceSamples--;
                if (_randomSource.NextRandomBipolar() > 0.94)
                {
                    contact.IsTouching = !contact.IsTouching;
                }

                step = bounceStep;
            }
            else
            {
                contact.IsTouching = true;
            }

            // Prellender Kontakt: berührt halb statt gar nicht – ein kurzes Rascheln, kein Knacken.
            double targetGain = !contact.IsClosing ? 0.0 : contact.IsTouching ? contact.TargetGain : contact.TargetGain * 0.5;
            double previousGain = contact.CurrentGain;
            double gainStep = contact.TargetGain * step;
            contact.CurrentGain = targetGain > previousGain
                ? Math.Min(targetGain, previousGain + gainStep)
                : Math.Max(targetGain, previousGain - gainStep);
            double change = (contact.CurrentGain - previousGain) * contact.Weight * _drawbarLevels[contact.Slot];
            if (!contact.IsBent)
            {
                _wheelGains[contact.WheelIndex] += change;
            }

            _busActivity[(int)contact.Manual] += change;

            if (contact.IsClosing && contact.BounceSamples <= 0 && contact.CurrentGain >= contact.TargetGain)
            {
                contact.IsSettled = true;
                _unsettledCount--;
            }
            else if (!contact.IsClosing && contact.CurrentGain <= 0.0 && contact.BounceSamples <= 0)
            {
                _wheelGains[contact.WheelIndex] = Math.Max(0.0, _wheelGains[contact.WheelIndex]);
                _manualContacts[(int)contact.Manual]--;
                _unsettledCount--;
                _bentContactCount -= contact.IsBent ? 1 : 0;
                _contacts[contactIndex] = _contacts[--_contactCount];
                contactIndex--;
            }
        }

        // Ohne Kontakte sind alle Räder still – Rundungsreste der schrittweisen Summen verwerfen.
        if (_contactCount == 0)
        {
            Array.Clear(_wheelGains);
            Array.Clear(_busActivity);
            Array.Clear(_manualContacts);
            _unsettledCount = 0;
        }
    }

    // Wirksame Pegel je Manual und Rad: Kontakte + Übersprechen vom Partnerrad + Leakage über die aktiven Schienen.
    private void RebuildEffectiveGains(double crosstalk, double leakage)
    {
        for (int manual = 0; manual < ManualCount; manual++)
        {
            int offset = manual * WheelSlots;
            double leak = leakage * 0.1 * _busActivity[manual];
            for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
            {
                _effectiveGains[offset + wheelNumber] = _wheelGains[offset + wheelNumber] + (leak * _leakWeights[wheelNumber]);
            }

            if (crosstalk > 0.0)
            {
                for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
                {
                    int partner = _shaftPartners[wheelNumber];
                    if (partner > 0)
                    {
                        _effectiveGains[offset + partner] += crosstalk * _wheelGains[offset + wheelNumber];
                    }
                }
            }
        }

        _appliedCrosstalk = crosstalk;
        _appliedLeakage = leakage;
        _areEffectiveGainsDirty = false;
    }

    // Alle Räder einen Schritt weiterdrehen und direkt auf die drei Sammelschienen verteilen (heißeste Schleife).
    private void SynthesizeWheels(out double upperBus, out double lowerBus, out double pedalBus)
    {
        ref double sines = ref MemoryMarshal.GetArrayDataReference(_wheelSines);
        ref double cosines = ref MemoryMarshal.GetArrayDataReference(_wheelCosines);
        ref double rotationCosines = ref MemoryMarshal.GetArrayDataReference(_rotationCosines);
        ref double rotationSines = ref MemoryMarshal.GetArrayDataReference(_rotationSines);
        ref double levels = ref MemoryMarshal.GetArrayDataReference(_wheelLevels);
        ref double harmonics = ref MemoryMarshal.GetArrayDataReference(_wheelHarmonicContent);
        ref double upperGains = ref MemoryMarshal.GetArrayDataReference(_effectiveGains);
        ref double lowerGains = ref Unsafe.Add(ref upperGains, WheelSlots);
        ref double pedalGains = ref Unsafe.Add(ref upperGains, 2 * WheelSlots);
        double upper = 0.0;
        double lower = 0.0;
        double pedal = 0.0;
        for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
        {
            double sine = Unsafe.Add(ref sines, wheelNumber);
            double cosine = Unsafe.Add(ref cosines, wheelNumber);
            double rotationCosine = Unsafe.Add(ref rotationCosines, wheelNumber);
            double rotationSine = Unsafe.Add(ref rotationSines, wheelNumber);
            double nextSine = (sine * rotationCosine) + (cosine * rotationSine);
            Unsafe.Add(ref cosines, wheelNumber) = (cosine * rotationCosine) - (sine * rotationSine);
            Unsafe.Add(ref sines, wheelNumber) = nextSine;

            // 3. Teilton aus der Grundschwingung: sin 3x = 3 sin x − 4 sin³ x.
            double third = nextSine * (3.0 - (4.0 * nextSine * nextSine));
            double sample = Unsafe.Add(ref levels, wheelNumber) * (nextSine + (Unsafe.Add(ref harmonics, wheelNumber) * third));
            upper += Unsafe.Add(ref upperGains, wheelNumber) * sample;
            lower += Unsafe.Add(ref lowerGains, wheelNumber) * sample;
            pedal += Unsafe.Add(ref pedalGains, wheelNumber) * sample;
        }

        upperBus = upper;
        lowerBus = lower;
        pedalBus = pedal;
    }

    // Zeiger aus der aktuellen Phase starten (nach einer Pause).
    private void StartOscillators()
    {
        for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
        {
            double angle = 2.0 * Math.PI * _wheelPhases[wheelNumber];
            _wheelSines[wheelNumber] = Math.Sin(angle);
            _wheelCosines[wheelNumber] = Math.Cos(angle);
        }

        _isOscillating = true;
    }

    // Phasen blockweise weiterführen; Zeiger gegen Rundungsdrift normieren; still → Zeiger anhalten.
    private void AdvancePhases(int frameCount)
    {
        for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
        {
            double phase = _wheelPhases[wheelNumber] + (_wheelIncrements[wheelNumber] * frameCount);
            _wheelPhases[wheelNumber] = phase - Math.Floor(phase);
        }

        if (!_isOscillating)
        {
            return;
        }

        if (_contactCount == 0 && _percussionEnvelope <= 1e-5)
        {
            _isOscillating = false;
            return;
        }

        for (int wheelNumber = 1; wheelNumber <= ToneWheelCount; wheelNumber++)
        {
            double sine = _wheelSines[wheelNumber];
            double cosine = _wheelCosines[wheelNumber];
            double scale = 1.0 / Math.Sqrt((sine * sine) + (cosine * cosine));
            _wheelSines[wheelNumber] = sine * scale;
            _wheelCosines[wheelNumber] = cosine * scale;
        }

        for (int contactIndex = 0; _bentContactCount > 0 && contactIndex < _contactCount; contactIndex++)
        {
            ref Contact contact = ref _contacts[contactIndex];
            if (contact.IsBent)
            {
                double scale = 1.0 / Math.Sqrt((contact.Sine * contact.Sine) + (contact.Cosine * contact.Cosine));
                contact.Sine *= scale;
                contact.Cosine *= scale;
            }
        }
    }

    private double ApplyScanner(double inputSample, double depthSeconds, bool isChorus, double phaseStep)
    {
        if (depthSeconds <= 0.0)
        {
            return inputSample;
        }

        _scannerPhase += phaseStep;
        if (_scannerPhase >= 1.0)
        {
            _scannerPhase -= 1.0;
        }

        // Der Abtaster läuft über die Verzögerungskette hin und zurück: Dreieck, leicht abgerundet.
        double triangle = _scannerPhase < 0.5 ? 4.0 * _scannerPhase - 1.0 : 3.0 - (4.0 * _scannerPhase);
        double sweep = 0.5 * (1.0 + ((0.85 * triangle) + (0.15 * SineTable.Lookup(_scannerPhase))));
        _scannerDelay.Write(inputSample);
        double delaySamples = (0.0012 + (depthSeconds * sweep)) * _sampleRate;
        double vibratoSample = _scannerDelay.Read(delaySamples);
        return isChorus ? (vibratoSample + inputSample) * 0.6 : vibratoSample;
    }

    private struct Contact
    {
        public OrganManual Manual;
        public int NoteNumber;
        public int WheelIndex;
        public double TargetGain;
        public int Slot;
        public double Weight;
        public double CurrentGain;
        public int DelaySamples;
        public int BounceSamples;
        public bool IsTouching;
        public bool IsClosing;
        public bool IsSettled;
        public bool IsBent;
        public double Sine;
        public double Cosine;
        public double RotationCosine;
        public double RotationSine;
    }
}
