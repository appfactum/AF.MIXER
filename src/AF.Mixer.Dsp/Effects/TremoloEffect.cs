namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Tremolo und Auto-Pan in einem: Ein LFO bewegt die Lautstärke – im Takt des Songs oder frei in Hertz. „Stereo“ versetzt
/// den rechten Kanal gegen den linken: 0 % ist Tremolo (beide Seiten gemeinsam), 100 % Auto-Pan (der Klang wandert,
/// die Gesamtlautstärke bleibt gleich). Die Art „Harmonisch“ bewegt Tiefen und Höhen gegenläufig (wie die
/// Röhren-Tremolos der frühen 60er): Der Klang schimmert, statt nur lauter und leiser zu werden.
/// </summary>
public sealed class TremoloEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "tremolo";

    /// <summary>Wellenform Sinus.</summary>
    public const int ShapeSine = 0;

    /// <summary>Wellenform Dreieck.</summary>
    public const int ShapeTriangle = 1;

    /// <summary>Wellenform Rechteck (Zerhacker).</summary>
    public const int ShapeSquare = 2;

    /// <summary>Wellenform Sägezahn abwärts (Anschlag, dann abfallend).</summary>
    public const int ShapeRampDown = 3;

    /// <summary>Wellenform Sägezahn aufwärts (anschwellend).</summary>
    public const int ShapeRampUp = 4;

    private const int SyncIndex = 0;
    private const int RateIndex = 1;
    private const int DepthIndex = 2;
    private const int ShapeIndex = 3;
    private const int SmoothIndex = 4;
    private const int StereoIndex = 5;
    private const int TypeIndex = 6;
    private const double CrossoverHertz = 700.0;

    private double _freePhase;
    private long _freeRunningSample;
    private double _publishedPhase;
    private double _leftLfo = 1.0;
    private double _rightLfo = 1.0;
    private double _leftLow;
    private double _rightLow;
    private double _crossoverCoefficient;
    private bool _isLfoPrimed;

    /// <summary>Erzeugt das Tremolo.</summary>
    public TremoloEffect()
        : base(
        [
            new("sync", new("Sync", "Takt"), 0, NoteDivisions.All.Count, 5, ParameterUnit.Choice, Choices: [.. NoteDivisions.Names, new("Free (Hz)", "Frei (Hz)")]),
            new("rate", new("Rate", "Tempo"), 0.1, 20, 5, ParameterUnit.Hertz, IsLogarithmic: true),
            new("depth", new("Depth", "Tiefe"), 0, 100, 60, ParameterUnit.Percent),
            new("shape", new("Shape", "Form"), 0, 4, 0, ParameterUnit.Choice, Choices:
            [
                new("Sine", "Sinus"), new("Triangle", "Dreieck"), new("Square", "Rechteck"), new("Ramp down", "Säge ab"), new("Ramp up", "Säge auf"),
            ]),
            new("smooth", new("Smooth", "Glätten"), 0, 100, 20, ParameterUnit.Percent),
            new("stereo", new("Stereo", "Stereo"), 0, 100, 0, ParameterUnit.Percent),
            new("type", new("Type", "Art"), 0, 1, 0, ParameterUnit.Choice, Choices: [new("Classic", "Klassisch"), new("Harmonic", "Harmonisch")]),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Stellung des LFO im linken Kanal (0…1; 0 = lauteste Stelle) beim letzten Block.</summary>
    public double LfoPhase => Volatile.Read(ref _publishedPhase);

    /// <summary>
    /// Wert der Wellenform an einer Stelle des Durchlaufs: 1 = volle Lautstärke, 0 = tiefste Stelle. Alle Formen beginnen
    /// laut (Säge auf: leise), damit der Schlag im Takt betont bleibt.
    /// </summary>
    public static double Waveform(int shape, double phase)
    {
        double position = phase - Math.Floor(phase);
        return shape switch
        {
            ShapeTriangle => position < 0.5 ? 1.0 - (2.0 * position) : (2.0 * position) - 1.0,
            ShapeSquare => position < 0.5 ? 1.0 : 0.0,
            ShapeRampDown => 1.0 - position,
            ShapeRampUp => position,
            _ => 0.5 + (0.5 * Math.Cos(2.0 * Math.PI * position)),
        };
    }

    /// <summary>
    /// Verstärkung für einen LFO-Wert (1 = laut, 0 = tiefste Stelle) nach dem Gesetz gleicher Leistung: Laufen links und
    /// rechts gegenläufig, bleibt die Summe der Leistungen bei voller Tiefe konstant (kein Loch in der Mitte).
    /// </summary>
    public static double GainFor(double lfoValue, double depth)
        => Math.Cos((1.0 - Math.Clamp(lfoValue, 0.0, 1.0)) * Math.Clamp(depth, 0.0, 1.0) * Math.PI * 0.5);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
        => _crossoverCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * CrossoverHertz / sampleRate);

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _freePhase = 0.0;
        _freeRunningSample = 0;
        _leftLow = 0.0;
        _rightLow = 0.0;
        _isLfoPrimed = false;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        int sync = ChoiceParameter(SyncIndex);
        bool isFree = sync >= NoteDivisions.All.Count;
        double depth = GetParameter(DepthIndex) / 100.0;
        int shape = ChoiceParameter(ShapeIndex);
        double rightOffset = GetParameter(StereoIndex) / 100.0 * 0.5;
        bool isHarmonic = ChoiceParameter(TypeIndex) == 1;

        // Durchläufe je Sample: frei aus der Frequenz, sonst aus dem Notenwert und dem Tempo an dieser Stelle.
        double phaseIncrement = isFree
            ? GetParameter(RateIndex) / SampleRate
            : 1.0 / (NoteDivisions.BeatsAt(sync) * timing.SamplesPerBeat);
        double startPhase;
        if (isFree)
        {
            startPhase = _freePhase;
        }
        else
        {
            // Während der Wiedergabe fest am Raster (auch nach Sprüngen und Tempowechseln), sonst frei laufend.
            double startBeat = timing.IsPlaying ? timing.BeatPosition : _freeRunningSample / timing.SamplesPerBeat;
            startPhase = startBeat / NoteDivisions.BeatsAt(sync);
            startPhase -= Math.Floor(startPhase);
        }

        // Glätten: nimmt Rechteck und Säge die Kanten (sonst knackt es); höchstens rund ein Zehntel des Durchlaufs.
        double periodSamples = 1.0 / Math.Max(phaseIncrement, 1e-9);
        double smoothingSamples = (0.0004 * SampleRate) + (GetParameter(SmoothIndex) / 100.0 * 0.1 * periodSamples);
        double smoothing = 1.0 - Math.Exp(-1.0 / smoothingSamples);
        if (!_isLfoPrimed)
        {
            _leftLfo = Waveform(shape, startPhase);
            _rightLfo = Waveform(shape, startPhase + rightOffset);
            _isLfoPrimed = true;
        }

        double phase = startPhase;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            _leftLfo += smoothing * (Waveform(shape, phase) - _leftLfo);
            _rightLfo += smoothing * (Waveform(shape, phase + rightOffset) - _rightLfo);
            double left = leftChannel[frame];
            double right = rightChannel[frame];
            if (isHarmonic)
            {
                // Tiefen folgen dem LFO, Höhen dem Gegenteil; Tiefpass + Rest ergeben zusammen wieder das Original.
                _leftLow += _crossoverCoefficient * (left - _leftLow);
                _rightLow += _crossoverCoefficient * (right - _rightLow);
                left = (_leftLow * GainFor(_leftLfo, depth)) + ((left - _leftLow) * GainFor(1.0 - _leftLfo, depth));
                right = (_rightLow * GainFor(_rightLfo, depth)) + ((right - _rightLow) * GainFor(1.0 - _rightLfo, depth));
            }
            else
            {
                left *= GainFor(_leftLfo, depth);
                right *= GainFor(_rightLfo, depth);
            }

            leftChannel[frame] = (float)left;
            rightChannel[frame] = (float)right;
            phase += phaseIncrement;
            if (phase >= 1.0)
            {
                phase -= Math.Floor(phase);
            }
        }

        _leftLow = AudioMath.FlushTiny(_leftLow);
        _rightLow = AudioMath.FlushTiny(_rightLow);
        _freePhase = isFree ? phase : 0.0;
        _freeRunningSample += leftChannel.Length;
        Volatile.Write(ref _publishedPhase, startPhase);
    }
}
