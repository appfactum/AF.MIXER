using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Klangformung des Verstärkers: Klangregelung je Modell und Lautsprecherbox mit Mikrofon. Effekt und Bild nutzen
/// dieselben Filter, damit die Kurve im Bild genau das zeigt, was klingt.
/// </summary>
public static class AmpVoicing
{
    /// <summary>Anzahl der Filter der Klangregelung (Bässe, Mitten, Höhen, Präsenz).</summary>
    public const int ToneFilterCount = 4;

    /// <summary>Anzahl der Filter einer Box.</summary>
    public const int CabinetFilterCount = 6;

    /// <summary>Box „Aus“: kein Lautsprecher (für eine externe Box oder Impulsantwort).</summary>
    public const int CabinetOff = 3;

    /// <summary>Modell „Bass“.</summary>
    public const int BassModel = 3;

    // Je Modell (Clean, Crunch, Lead, Bass): Eingangs-Hochpass, kleinste und größte Vorverstärkung, Mittenfrequenz.
    private static readonly double[] _inputHighPassHertz = [70.0, 90.0, 110.0, 30.0];
    private static readonly double[] _minimumGainDecibels = [0.0, 6.0, 12.0, 0.0];
    private static readonly double[] _maximumGainDecibels = [18.0, 36.0, 36.0, 24.0];
    private static readonly double[] _midHertz = [600.0, 700.0, 750.0, 500.0];

    // Je Box (1×12 offen, 2×12, 4×12 geschlossen): Hochpass, Tiefen-Resonanz (Hz, dB), Senke (Hz, dB), Präsenz-Spitze
    // (Hz, dB) und Tiefpass.
    private static readonly double[] _cabinetHighPassHertz = [85.0, 75.0, 70.0];
    private static readonly double[] _cabinetLowPeakHertz = [130.0, 115.0, 100.0];
    private static readonly double[] _cabinetLowPeakDecibels = [1.5, 3.0, 5.0];
    private static readonly double[] _cabinetDipHertz = [500.0, 450.0, 400.0];
    private static readonly double[] _cabinetDipDecibels = [-1.0, -2.0, -3.0];
    private static readonly double[] _cabinetPeakHertz = [2_400.0, 2_100.0, 2_000.0];
    private static readonly double[] _cabinetPeakDecibels = [4.0, 3.5, 4.0];
    private static readonly double[] _cabinetLowPassHertz = [5_600.0, 5_000.0, 4_500.0];

    /// <summary>Eingangs-Hochpass eines Modells.</summary>
    public static double InputHighPassHertz(int model) => _inputHighPassHertz[Math.Clamp(model, 0, 3)];

    /// <summary>Vorverstärkung in dB für „Gain“ in Prozent.</summary>
    public static double PreampGainDecibels(int model, double gainPercent)
    {
        int index = Math.Clamp(model, 0, 3);
        return _minimumGainDecibels[index] + ((_maximumGainDecibels[index] - _minimumGainDecibels[index]) * Math.Clamp(gainPercent, 0.0, 100.0) / 100.0);
    }

    /// <summary>Stellt die Klangregelung ein: Bässe, Mitten, Höhen (je ±12 dB) und Präsenz (0…100 %, bis +8 dB).</summary>
    public static void ConfigureTone(ReadOnlySpan<BiquadFilter> filters, int model, double bassDecibels, double midDecibels, double trebleDecibels, double presencePercent, double sampleRate)
    {
        filters[0].Configure(BiquadFilterType.LowShelf, 120.0, 0.7, sampleRate, bassDecibels);
        filters[1].Configure(BiquadFilterType.Peak, _midHertz[Math.Clamp(model, 0, 3)], 0.8, sampleRate, midDecibels);
        filters[2].Configure(BiquadFilterType.HighShelf, 2_500.0, 0.7, sampleRate, trebleDecibels);
        filters[3].Configure(BiquadFilterType.HighShelf, 4_500.0, 0.8, sampleRate, Math.Clamp(presencePercent, 0.0, 100.0) / 100.0 * 8.0);
    }

    /// <summary>
    /// Stellt die Box ein. Mikrofon 0 % = Mitte der Membran (heller), 100 % = Rand (weicher). Bei „Aus“ lassen alle
    /// Filter das Signal unverändert durch.
    /// </summary>
    public static void ConfigureCabinet(ReadOnlySpan<BiquadFilter> filters, int cabinet, double micPercent, bool isBass, double sampleRate)
    {
        if (cabinet is < 0 or >= CabinetOff)
        {
            foreach (BiquadFilter filter in filters)
            {
                filter.Configure(BiquadFilterType.Peak, 1_000.0, 0.7, sampleRate, 0.0);
            }

            return;
        }

        double mic = Math.Clamp(micPercent, 0.0, 100.0) / 100.0;
        double lowPassHertz = _cabinetLowPassHertz[cabinet] * (1.25 - (0.55 * mic));
        double highPassHertz = _cabinetHighPassHertz[cabinet] * (isBass ? 0.5 : 1.0);
        filters[0].Configure(BiquadFilterType.HighPass, highPassHertz, 0.8, sampleRate);
        filters[1].Configure(BiquadFilterType.Peak, _cabinetLowPeakHertz[cabinet] * (isBass ? 0.7 : 1.0), 1.1, sampleRate, _cabinetLowPeakDecibels[cabinet]);
        filters[2].Configure(BiquadFilterType.Peak, _cabinetDipHertz[cabinet], 0.9, sampleRate, _cabinetDipDecibels[cabinet]);
        filters[3].Configure(BiquadFilterType.Peak, _cabinetPeakHertz[cabinet], 1.2, sampleRate, _cabinetPeakDecibels[cabinet] + 2.5 - (4.0 * mic));
        filters[4].Configure(BiquadFilterType.LowPass, lowPassHertz, 0.8, sampleRate);
        filters[5].Configure(BiquadFilterType.LowPass, Math.Min(sampleRate * 0.45, lowPassHertz * 1.3), 0.6, sampleRate);
    }
}

/// <summary>
/// Verstärker: Vorstufe (Röhren-Kennlinie, beim Modell „Lead“ zweistufig), Klangregelung, Endstufe, Präsenz,
/// Lautsprecherbox mit Mikrofon und ein kleiner Raum. Die Vorstufe gleicht ihren Pegel selbst aus: Bei wenig Gain
/// bleibt er etwa gleich, bei viel Gain wird er begrenzt – „Master“ stellt die Lautstärke danach ein.
/// </summary>
public sealed class AmpEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "amp";

    /// <summary>Pegel, auf den die Vorstufe den Eingang ausgleicht (typischer Gitarrenpegel).</summary>
    private const double NominalLevel = 0.3;

    private const int ModelIndex = 0;
    private const int GainIndex = 1;
    private const int BassIndex = 2;
    private const int MidIndex = 3;
    private const int TrebleIndex = 4;
    private const int PresenceIndex = 5;
    private const int MasterIndex = 6;
    private const int CabinetIndex = 7;
    private const int MicIndex = 8;
    private const int RoomIndex = 9;
    private const int MixIndex = 10;
    private const int LeadModel = 2;

    // Raum: zwei kurze Reflexionen je Kanal (Millisekunden), links und rechts leicht verschieden.
    private static readonly double[][] _reflectionMilliseconds = [[7.3, 12.9], [8.1, 14.2]];

    private readonly ChannelState[] _channels = [new(), new()];
    private readonly double[] _oversampled = new double[Oversampler4.Factor];
    private double _preampGain;
    private double _preampNormalization;
    private double _masterGain;
    private double _roomAmount;
    private double _wetAmount;
    private bool _isLead;
    private bool _hasCabinet;

    /// <summary>Erzeugt den Verstärker.</summary>
    public AmpEffect()
        : base(
        [
            new("model", new("Model", "Modell"), 0, 3, 1, ParameterUnit.Choice, Choices: [new("Clean", "Clean"), new("Crunch", "Crunch"), new("Lead", "Lead"), new("Bass", "Bass")]),
            new("gain", new("Gain", "Gain"), 0, 100, 55, ParameterUnit.Percent),
            new("bass", new("Bass", "Bässe"), -12, 12, 0, ParameterUnit.Decibels),
            new("mid", new("Mids", "Mitten"), -12, 12, 0, ParameterUnit.Decibels),
            new("treble", new("Treble", "Höhen"), -12, 12, 0, ParameterUnit.Decibels),
            new("presence", new("Presence", "Präsenz"), 0, 100, 40, ParameterUnit.Percent),
            new("master", new("Master", "Master"), -36, 12, 0, ParameterUnit.Decibels),
            new("cabinet", new("Cabinet", "Box"), 0, 3, 2, ParameterUnit.Choice, Choices: [new("1×12", "1×12"), new("2×12", "2×12"), new("4×12", "4×12"), new("Off", "Aus")]),
            new("mic", new("Microphone", "Mikrofon"), 0, 100, 30, ParameterUnit.Percent),
            new("room", new("Room", "Raum"), 0, 100, 15, ParameterUnit.Percent),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        int length = (int)Math.Ceiling(sampleRate * 0.02) + 2;
        for (int channelIndex = 0; channelIndex < 2; channelIndex++)
        {
            ChannelState channel = _channels[channelIndex];
            channel.Oversampler.Configure(sampleRate);
            channel.DcBlocker.Prepare(sampleRate);
            channel.Room = new double[length];
            channel.RoomPosition = 0;
            channel.FirstReflection = (int)Math.Round(_reflectionMilliseconds[channelIndex][0] * sampleRate / 1_000.0);
            channel.SecondReflection = (int)Math.Round(_reflectionMilliseconds[channelIndex][1] * sampleRate / 1_000.0);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        int model = Math.Clamp(ChoiceParameter(ModelIndex), 0, 3);
        int cabinet = Math.Clamp(ChoiceParameter(CabinetIndex), 0, 3);
        _isLead = model == LeadModel;
        _hasCabinet = cabinet != AmpVoicing.CabinetOff;
        _preampGain = AudioMath.DecibelsToGain(AmpVoicing.PreampGainDecibels(model, GetParameter(GainIndex)));

        // Ausgleich: Bei wenig Gain bleibt der typische Pegel gleich, bei viel Gain wird er begrenzt.
        _preampNormalization = NominalLevel / Math.Tanh(NominalLevel * _preampGain);
        _masterGain = AudioMath.DecibelsToGain(GetParameter(MasterIndex));
        _roomAmount = GetParameter(RoomIndex) / 100.0 * 0.35;
        _wetAmount = GetParameter(MixIndex) / 100.0;
        foreach (ChannelState channel in _channels)
        {
            channel.InputHighPass.Configure(BiquadFilterType.HighPass, AmpVoicing.InputHighPassHertz(model), 0.707, SampleRate);
            channel.InterstageHighPass.Configure(BiquadFilterType.HighPass, model == AmpVoicing.BassModel ? 40.0 : 120.0, 0.707, SampleRate);
            channel.InterstageLowPass.Configure(BiquadFilterType.LowPass, 7_000.0, 0.707, SampleRate);
            channel.RoomLowPass.Configure(BiquadFilterType.LowPass, 3_000.0, 0.707, SampleRate);
            AmpVoicing.ConfigureTone(channel.Tone, model, GetParameter(BassIndex), GetParameter(MidIndex), GetParameter(TrebleIndex), GetParameter(PresenceIndex), SampleRate);
            AmpVoicing.ConfigureCabinet(channel.Cabinet, cabinet, GetParameter(MicIndex), model == AmpVoicing.BassModel, SampleRate);
        }
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        foreach (ChannelState channel in _channels)
        {
            channel.Reset();
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        processChannel(leftChannel, _channels[0]);
        processChannel(rightChannel, _channels[1]);
    }

    private void processChannel(Span<float> channelSamples, ChannelState channel)
    {
        Span<double> oversampled = _oversampled;
        for (int frameIndex = 0; frameIndex < channelSamples.Length; frameIndex++)
        {
            double drySample = channelSamples[frameIndex];

            // Vorstufe, überabgetastet; „Lead“ verzerrt ein zweites Mal hinter einem Koppelfilter.
            channel.Oversampler.Upsample(channel.InputHighPass.Process(drySample) * _preampGain, oversampled);
            for (int index = 0; index < Oversampler4.Factor; index++)
            {
                oversampled[index] = GuitarShapes.Tube(oversampled[index]);
            }

            double sample = channel.Oversampler.Downsample(oversampled) * _preampNormalization;
            sample = channel.InterstageLowPass.Process(channel.InterstageHighPass.Process(sample));
            if (_isLead)
            {
                sample = GuitarShapes.Tube(sample * 8.0) * 0.35;
            }

            // Klangregelung, Endstufe (weich begrenzt), Präsenz und Box.
            foreach (BiquadFilter filter in channel.Tone.AsSpan(0, 3))
            {
                sample = filter.Process(sample);
            }

            sample = AudioMath.FastTanh(sample * 2.0) * 0.5;
            sample = channel.Tone[3].Process(sample);
            if (_hasCabinet)
            {
                foreach (BiquadFilter filter in channel.Cabinet)
                {
                    sample = filter.Process(sample);
                }
            }

            sample = channel.DcBlocker.Process(sample);

            // Raum: zwei kurze, gedämpfte Reflexionen.
            double[] room = channel.Room;
            int position = channel.RoomPosition;
            room[position] = sample;
            if (_roomAmount > 0.0)
            {
                double first = room[(position - channel.FirstReflection + room.Length) % room.Length];
                double second = room[(position - channel.SecondReflection + room.Length) % room.Length];
                sample += channel.RoomLowPass.Process((first * 0.6) + (second * 0.4)) * _roomAmount;
            }

            channel.RoomPosition = (position + 1) % room.Length;
            double wetSample = sample * _masterGain;
            channelSamples[frameIndex] = (float)((drySample * (1.0 - _wetAmount)) + (wetSample * _wetAmount));
        }
    }

    /// <summary>Filter und Zustand eines Kanals.</summary>
    private sealed class ChannelState
    {
        public Oversampler4 Oversampler { get; } = new();

        public BiquadFilter InputHighPass { get; } = new();

        public BiquadFilter InterstageHighPass { get; } = new();

        public BiquadFilter InterstageLowPass { get; } = new();

        public BiquadFilter[] Tone { get; } = [new(), new(), new(), new()];

        public BiquadFilter[] Cabinet { get; } = [new(), new(), new(), new(), new(), new()];

        public BiquadFilter RoomLowPass { get; } = new();

        public DcBlocker DcBlocker { get; } = new();

        public double[] Room { get; set; } = new double[1];

        public int RoomPosition { get; set; }

        public int FirstReflection { get; set; }

        public int SecondReflection { get; set; }

        public void Reset()
        {
            Oversampler.Reset();
            InputHighPass.Reset();
            InterstageHighPass.Reset();
            InterstageLowPass.Reset();
            RoomLowPass.Reset();
            DcBlocker.Reset();
            foreach (BiquadFilter filter in Tone)
            {
                filter.Reset();
            }

            foreach (BiquadFilter filter in Cabinet)
            {
                filter.Reset();
            }

            Array.Clear(Room);
            RoomPosition = 0;
        }
    }
}

/// <summary>
/// Wah: wanderndes Resonanzfilter. Die Stellung kommt vom „Pedal“ (Regler – automatisieren oder einem MIDI-Regler
/// zuweisen), von der Hüllkurve (der Anschlag öffnet das Filter: Auto-Wah) oder wippt im Takt. Filter: Zustandsvariablen-
/// Filter (stabil bei schneller Bewegung), Bandpass mit etwas Tiefpass darunter wie beim klassischen Pedal.
/// </summary>
public sealed class WahEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "wah";

    /// <summary>Steuerung „Pedal“.</summary>
    public const int PedalMode = 0;

    /// <summary>Steuerung „Hüllkurve“.</summary>
    public const int EnvelopeMode = 1;

    /// <summary>Steuerung „Takt“.</summary>
    public const int TempoMode = 2;

    private const int ModeIndex = 0;
    private const int PedalIndex = 1;
    private const int ResonanceIndex = 2;
    private const int RangeIndex = 3;
    private const int MovementIndex = 4;
    private const int RateIndex = 5;
    private const int MixIndex = 6;
    private const int ControlInterval = 16;

    // Bereiche: Klassisch, Tief (z. B. Bass), Weit.
    private static readonly double[] _lowestHertz = [350.0, 180.0, 250.0];
    private static readonly double[] _highestHertz = [2_200.0, 1_100.0, 3_600.0];

    private readonly double[] _firstIntegrators = new double[2];
    private readonly double[] _secondIntegrators = new double[2];
    private double _currentFrequencyHertz = 1_000.0;
    private double _gCoefficient;
    private double _dampingFactor;
    private double _normalization;
    private double _wetAmount;
    private double _envelope;
    private double _smoothedPosition = double.NaN;
    private double _attackCoefficient;
    private double _releaseCoefficient;
    private double _smoothingCoefficient;
    private int _mode;
    private int _range;

    /// <summary>Erzeugt das Wah.</summary>
    public WahEffect()
        : base(
        [
            new("mode", new("Control", "Steuerung"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Pedal", "Pedal"), new("Envelope", "Hüllkurve"), new("Tempo", "Takt")]),
            new("pedal", new("Pedal", "Pedal"), 0, 100, 50, ParameterUnit.Percent),
            new("resonance", new("Resonance", "Resonanz"), 0, 100, 60, ParameterUnit.Percent),
            new("range", new("Range", "Bereich"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Classic", "Klassisch"), new("Low", "Tief"), new("Wide", "Weit")]),
            new("movement", new("Movement", "Bewegung"), 0, 100, 60, ParameterUnit.Percent),
            new("rate", new("Rate", "Takt"), 0, NoteDivisions.All.Count - 1, 5, ParameterUnit.Choice, Choices: NoteDivisions.Names),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Frequenz, auf der das Filter gerade steht (Hz).</summary>
    public double CurrentFrequencyHertz => Volatile.Read(ref _currentFrequencyHertz);

    /// <summary>Frequenz einer Pedalstellung (0…1) im Bereich (0 Klassisch, 1 Tief, 2 Weit).</summary>
    public static double FrequencyAt(double position, int range)
    {
        int index = Math.Clamp(range, 0, 2);
        return _lowestHertz[index] * Math.Pow(_highestHertz[index] / _lowestHertz[index], Math.Clamp(position, 0.0, 1.0));
    }

    /// <summary>Pedalstellung (0…1) einer Frequenz im Bereich – die Umkehrung von <see cref="FrequencyAt"/>.</summary>
    public static double PositionAt(double frequencyHertz, int range)
    {
        int index = Math.Clamp(range, 0, 2);
        return Math.Clamp(Math.Log(Math.Max(1.0, frequencyHertz) / _lowestHertz[index]) / Math.Log(_highestHertz[index] / _lowestHertz[index]), 0.0, 1.0);
    }

    /// <summary>Güte des Filters für „Resonanz“ in Prozent.</summary>
    public static double Quality(double resonancePercent) => 1.5 + (9.0 * Math.Clamp(resonancePercent, 0.0, 100.0) / 100.0);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _attackCoefficient = AudioMath.OnePoleCoefficient(4.0, sampleRate);
        _releaseCoefficient = AudioMath.OnePoleCoefficient(150.0, sampleRate);
        _smoothingCoefficient = AudioMath.OnePoleCoefficient(20.0, sampleRate / ControlInterval);
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _mode = Math.Clamp(ChoiceParameter(ModeIndex), 0, 2);
        _range = Math.Clamp(ChoiceParameter(RangeIndex), 0, 2);
        _dampingFactor = 1.0 / Quality(GetParameter(ResonanceIndex));
        _wetAmount = GetParameter(MixIndex) / 100.0;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        Array.Clear(_firstIntegrators);
        Array.Clear(_secondIntegrators);
        _envelope = 0.0;
        _smoothedPosition = double.NaN;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double pedal = GetParameter(PedalIndex) / 100.0;
        double movement = GetParameter(MovementIndex) / 100.0;
        double periodBeats = NoteDivisions.BeatsAt(ChoiceParameter(RateIndex));
        double blockStartBeat = timing.BeatPosition;
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            // Hüllkurve des Eingangs (für die Steuerung „Hüllkurve“).
            double level = Math.Max(Math.Abs(leftChannel[frameIndex]), Math.Abs(rightChannel[frameIndex]));
            _envelope += (level > _envelope ? _attackCoefficient : _releaseCoefficient) * (level - _envelope);
            if (frameIndex % ControlInterval == 0)
            {
                double modulation = _mode switch
                {
                    EnvelopeMode => Math.Clamp((AudioMath.GainToDecibels(Math.Max(_envelope, 1e-6)) + 42.0) / 36.0, 0.0, 1.0),
                    // Im Takt: von der Grundstellung hinauf und zurück, an der Zeitleiste ausgerichtet.
                    TempoMode => 0.5 * (1.0 + SineTable.Lookup(((blockStartBeat + (frameIndex / timing.SamplesPerBeat)) / periodBeats) - 0.25)),
                    _ => 0.0,
                };
                double target = pedal + (movement * (1.0 - pedal) * modulation);
                _smoothedPosition = double.IsNaN(_smoothedPosition) ? target : _smoothedPosition + (_smoothingCoefficient * (target - _smoothedPosition));
                double frequency = Math.Min(FrequencyAt(_smoothedPosition, _range), SampleRate * 0.45);
                _gCoefficient = Math.Tan(Math.PI * frequency / SampleRate);
                _normalization = 1.0 / (1.0 + (_gCoefficient * (_gCoefficient + _dampingFactor)));
                if (frameIndex == 0)
                {
                    Volatile.Write(ref _currentFrequencyHertz, frequency);
                }
            }

            leftChannel[frameIndex] = (float)processSample(leftChannel[frameIndex], 0);
            rightChannel[frameIndex] = (float)processSample(rightChannel[frameIndex], 1);
        }

        _envelope = AudioMath.FlushTiny(_envelope);
    }

    private double processSample(double inputSample, int channelIndex)
    {
        double highPass = (inputSample - ((_dampingFactor + _gCoefficient) * _firstIntegrators[channelIndex]) - _secondIntegrators[channelIndex]) * _normalization;
        double bandPass = (_gCoefficient * highPass) + _firstIntegrators[channelIndex];
        _firstIntegrators[channelIndex] = (_gCoefficient * highPass) + bandPass;
        double lowPass = (_gCoefficient * bandPass) + _secondIntegrators[channelIndex];
        _secondIntegrators[channelIndex] = (_gCoefficient * bandPass) + lowPass;

        // Bandpass mit Spitze 0 dB, darunter etwas Tiefpass (Bässe bleiben hörbar).
        double wetSample = (bandPass * _dampingFactor) + (lowPass * _dampingFactor * 0.25);
        return (inputSample * (1.0 - _wetAmount)) + (wetSample * _wetAmount);
    }
}
