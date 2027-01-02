using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// AF Keys: Flügel, Klavier, E-Pianos, Clavinet und Cembalo in einem Instrument. Zwei Schichten (A, B) spielen
/// einzeln, übereinander oder geteilt; Anschlagkurve und Hammer-Response formen den Anschlag (leise Töne setzen wie
/// bei einer echten Mechanik minimal später ein). Haltepedal mit Halbpedal (CC 64 stufenlos), Sostenuto (CC 66) und
/// Leise-Pedal (CC 67); Schwellpedal (CC 11) regelt die Lautstärke. Ein gemeinsamer Raum (Studio, Saal, Kirche,
/// Platte) liegt über beiden Schichten.
/// </summary>
public sealed class KeysInstrument : IInstrument, ITempoAwareInstrument
{
    private readonly NoteExpressionTable _expressionTable = new();
    private readonly KeysLayerEngine _layerA;
    private readonly KeysLayerEngine _layerB;
    private readonly ReverbEffect _room = new();
    private readonly KeysEarlyReflections _reflections = new();
    private KeysParameters _parameters;
    private float[] _leftB = new float[512];
    private float[] _rightB = new float[512];
    private double _sampleRate = 48_000.0;
    private double _samplesPerBeat = 24_000.0;
    private double _expression = 1.0;
    private double _smoothedGainA = -1.0;
    private double _smoothedGainB = -1.0;
    private double _configuredDistance = double.NaN;
    private KeysRoomType _configuredRoom = (KeysRoomType)(-1);
    private double _configuredRoomAmount = double.NaN;
    private readonly bool[] _layerBKeys = new bool[128];
    private readonly bool[] _layerAKeys = new bool[128];

    /// <summary>Erzeugt das Instrument.</summary>
    public KeysInstrument(KeysParameters parameters)
    {
        _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        _layerA = new KeysLayerEngine(0x4B45_5941, _expressionTable);
        _layerB = new KeysLayerEngine(0x4B45_5942, _expressionTable);
        _layerA.Load(parameters.LayerA, parameters);
        _layerB.Load(parameters.LayerB, parameters);
    }

    /// <summary>Einstellungen.</summary>
    public KeysParameters Parameters => _parameters;

    /// <summary>Klingende Stimmen beider Schichten (Tests).</summary>
    public int ActiveVoiceCount => _layerA.ActiveVoiceCount + _layerB.ActiveVoiceCount;

    /// <summary>Lädt neue Einstellungen (Audio-Thread).</summary>
    public void LoadParameters(KeysParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = parameters;
        _layerA.Load(parameters.LayerA, parameters);
        _layerB.Load(parameters.LayerB, parameters);
        ConfigureRoom();
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        int size = Math.Clamp(maximumBlockSize, 64, 1_024);
        _leftB = new float[size];
        _rightB = new float[size];
        _layerA.Prepare(sampleRate, size);
        _layerB.Prepare(sampleRate, size);
        _layerA.Load(_parameters.LayerA, _parameters);
        _layerB.Load(_parameters.LayerB, _parameters);
        _room.Prepare(sampleRate, size);
        _reflections.Prepare(sampleRate);
        _configuredRoom = (KeysRoomType)(-1);
        _configuredRoomAmount = double.NaN;
        ConfigureRoom();
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute)
    {
        double tempo = Math.Clamp(beatsPerMinute, 20.0, 400.0);
        _samplesPerBeat = _sampleRate * 60.0 / tempo;
        _layerA.BeatsPerMinute = tempo;
        _layerB.BeatsPerMinute = tempo;
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        KeysParameters parameters = _parameters;
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                NoteOn(midiEvent.NoteNumber, midiEvent.Velocity, parameters);
                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                NoteOff(midiEvent.NoteNumber);
                break;
            case MidiEventType.SustainPedal:
                _layerA.SustainPedal = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                _layerB.SustainPedal = _layerA.SustainPedal;
                break;
            case MidiEventType.SostenutoPedal:
                _layerA.SetSostenuto(midiEvent.Velocity >= 0.5f);
                _layerB.SetSostenuto(midiEvent.Velocity >= 0.5f);
                break;
            case MidiEventType.SoftPedal:
                _layerA.SoftPedal = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                _layerB.SoftPedal = _layerA.SoftPedal;
                break;
            case MidiEventType.ModulationWheel:
                _layerA.ModulationWheel = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                _layerB.ModulationWheel = _layerA.ModulationWheel;
                break;
            case MidiEventType.Expression:
                _expression = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.AllNotesOff:
                _layerA.AllNotesOff();
                _layerB.AllNotesOff();
                _layerA.SustainPedal = 0.0;
                _layerB.SustainPedal = 0.0;
                _layerA.SoftPedal = 0.0;
                _layerB.SoftPedal = 0.0;
                Array.Clear(_layerAKeys);
                Array.Clear(_layerBKeys);
                _expressionTable.Reset();
                break;
            case MidiEventType.NotePitch or MidiEventType.NoteVolume or MidiEventType.NotePan when _expressionTable.Handle(midiEvent):
                _layerA.UpdateExpression(midiEvent.NoteNumber);
                _layerB.UpdateExpression(midiEvent.NoteNumber);
                break;
        }
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        int total = Math.Min(leftChannel.Length, rightChannel.Length);
        for (int offset = 0; offset < total; offset += _leftB.Length)
        {
            int length = Math.Min(_leftB.Length, total - offset);
            RenderBlock(leftChannel.Slice(offset, length), rightChannel.Slice(offset, length));
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        _layerA.Reset();
        _layerB.Reset();
        _room.RequestReset();
        _reflections.Reset();
        Array.Clear(_layerAKeys);
        Array.Clear(_layerBKeys);
        _expressionTable.Reset();
    }

    /// <summary>Formt die Anschlagstärke nach der Kurve.</summary>
    public static double ShapeVelocity(KeysParameters parameters, double velocity)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        double clamped = Math.Clamp(velocity, 0.0, 1.0);
        return parameters.VelocityCurve switch
        {
            KeysVelocityCurve.Light => Math.Pow(clamped, 0.65),
            KeysVelocityCurve.Heavy => Math.Pow(clamped, 1.55),
            KeysVelocityCurve.Fixed => parameters.FixedVelocity,
            _ => clamped,
        };
    }

    private void NoteOn(int noteNumber, float rawVelocity, KeysParameters parameters)
    {
        if ((uint)noteNumber >= 128u)
        {
            return;
        }

        double velocity = ShapeVelocity(parameters, rawVelocity);

        // Hammer-Response: der Hammer braucht bei sanftem Anschlag länger zur Saite (bis ~25 ms).
        int delay = (int)(parameters.HammerResponse * Math.Pow(1.0 - velocity, 2.0) * 0.025 * _sampleRate);
        bool playsA = parameters.Mode != KeysLayerMode.Split || noteNumber >= parameters.SplitNote;
        bool playsB = parameters.Mode == KeysLayerMode.Layer || (parameters.Mode == KeysLayerMode.Split && noteNumber < parameters.SplitNote);
        if (playsA)
        {
            int delayA = parameters.LayerA.IsHammered ? delay : delay / 3;
            _layerA.NoteOn(noteNumber, velocity, delayA);
            _layerAKeys[noteNumber] = true;
        }

        if (playsB)
        {
            int delayB = parameters.LayerB.IsHammered ? delay : delay / 3;
            _layerB.NoteOn(noteNumber, velocity, delayB);
            _layerBKeys[noteNumber] = true;
        }
    }

    private void NoteOff(int noteNumber)
    {
        if ((uint)noteNumber >= 128u)
        {
            return;
        }

        // Losgelassen wird in der Schicht, die den Ton angeschlagen hat (auch wenn sich der Split inzwischen änderte).
        if (_layerAKeys[noteNumber])
        {
            _layerA.NoteOff(noteNumber);
            _layerAKeys[noteNumber] = false;
        }

        if (_layerBKeys[noteNumber])
        {
            _layerB.NoteOff(noteNumber);
            _layerBKeys[noteNumber] = false;
        }
    }

    private void ConfigureRoom()
    {
        KeysParameters parameters = _parameters;
        if (parameters.RoomType == _configuredRoom && parameters.RoomAmount == _configuredRoomAmount && parameters.Distance == _configuredDistance)
        {
            return;
        }

        _configuredRoom = parameters.RoomType;
        _configuredRoomAmount = parameters.RoomAmount;
        _configuredDistance = parameters.Distance;
        (double size, double decay, double damping, double preDelay, double lowCut) = parameters.RoomType switch
        {
            KeysRoomType.Studio => (35.0, 0.9, 55.0, 6.0, 160.0),
            KeysRoomType.Church => (95.0, 4.8, 40.0, 38.0, 120.0),
            KeysRoomType.Plate => (55.0, 2.0, 20.0, 12.0, 220.0),
            _ => (75.0, 2.3, 45.0, 24.0, 140.0),
        };
        _room.SetParameter("size", size);
        _room.SetParameter("decay", decay);
        _room.SetParameter("damping", damping);
        _room.SetParameter("preDelay", preDelay);
        _room.SetParameter("lowCut", lowCut);
        _room.SetParameter("width", 100.0);
        _room.SetParameter("mix", parameters.RoomAmount * 55.0);
        _room.IsBypassed = parameters.RoomAmount <= 0.0;
        _reflections.Configure(parameters.RoomType, Math.Min(1.0, parameters.RoomAmount * 2.5) * 0.6 * parameters.Distance);
    }

    private void RenderBlock(Span<float> left, Span<float> right)
    {
        KeysParameters parameters = _parameters;
        EffectTiming timing = new(_sampleRate, _samplesPerBeat, 0, true);
        int length = left.Length;
        _layerA.Render(left, right, timing);

        double balance = parameters.Balance;
        double targetA = parameters.Mode == KeysLayerMode.Solo ? 1.0 : balance < 0.0 ? 1.0 + balance : 1.0;
        double targetB = parameters.Mode == KeysLayerMode.Solo ? 0.0 : balance > 0.0 ? 1.0 - balance : 1.0;
        if (_smoothedGainA < 0.0)
        {
            _smoothedGainA = targetA;
            _smoothedGainB = targetB;
        }

        bool renderB = targetB > 0.0 || _smoothedGainB > 1e-4 || _layerB.IsBusy;
        Span<float> leftB = _leftB.AsSpan(0, length);
        Span<float> rightB = _rightB.AsSpan(0, length);
        if (renderB)
        {
            _layerB.Render(leftB, rightB, timing);
        }

        double volume = parameters.Volume * _expression;
        double gainA = _smoothedGainA;
        double gainB = _smoothedGainB;
        double stepA = (targetA - gainA) / length;
        double stepB = (targetB - gainB) / length;
        for (int frame = 0; frame < length; frame++)
        {
            gainA += stepA;
            gainB += stepB;
            double l = left[frame] * gainA;
            double r = right[frame] * gainA;
            if (renderB)
            {
                l += leftB[frame] * gainB;
                r += rightB[frame] * gainB;
            }

            left[frame] = (float)(l * volume);
            right[frame] = (float)(r * volume);
        }

        _smoothedGainA = targetA;
        _smoothedGainB = targetB;
        _reflections.Process(left, right);
        _room.Process(left, right, timing);
    }
}
