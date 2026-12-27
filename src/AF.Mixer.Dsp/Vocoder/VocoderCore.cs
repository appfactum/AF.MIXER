using System.Numerics;

namespace AF.Mixer.Dsp.Vocoder;

/// <summary>
/// Rechenkern des Vocoders. Die Stimme läuft durch eine Bank aus Bandpässen; die Hüllkurve jedes Bandes regelt das
/// passende Band des Synths. Alle Bänder rechnen gleichzeitig in SIMD-Vektoren, ohne Vorausschau und ohne Allokation.
/// Zischlaute, die der Synth nicht enthält, ergänzt Rauschen in den oberen Bändern. Die Regelwerte wechseln in einem
/// festen Raster, das nicht von der Blockgröße abhängt: Export und Wiedergabe ergeben dasselbe.
/// </summary>
public sealed class VocoderCore
{
    /// <summary>Höchste Bandzahl.</summary>
    public const int MaximumBands = 40;

    private const int MaximumStages = 4;
    private const int ControlFrames = 16;
    private const double LowestHertz = 90.0;
    private const double HighestHertz = 11_000.0;
    private const double NoiseFromHertz = 2_600.0;
    private const double CenteredBelowHertz = 220.0;
    private const double TargetVoiceLevel = 0.1;
    private const double SilenceLevel = 1e-3;
    private const double OutputGain = 7.0;
    private const double NoiseGain = 4.9;
    private const double LoudnessSteps = 900.0;

    private static readonly int s_vectorWidth = Vector<double>.Count;
    private static readonly int s_maximumVectors = (MaximumBands + s_vectorWidth - 1) / s_vectorWidth;

    // Koeffizienten und Zustände: Stufe × Vektor; drei Bänke (Stimme, Synth links, Synth rechts).
    private readonly Vector<double>[] _gain = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _feedbackOne = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _feedbackTwo = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _voiceOne = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _voiceTwo = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _leftOne = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _leftTwo = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _rightOne = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _rightTwo = new Vector<double>[MaximumStages * s_maximumVectors];
    private readonly Vector<double>[] _envelope = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _smoothEnvelope = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _carrierLevel = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _leftBandGain = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _rightBandGain = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _leftBandStep = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _rightBandStep = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _noiseLevel = new Vector<double>[s_maximumVectors];
    private readonly Vector<double>[] _noiseMask = new Vector<double>[s_maximumVectors];

    private readonly double[] _edges = new double[MaximumBands + 1];
    private readonly double[] _centers = new double[MaximumBands];
    private readonly double[] _noiseShape = new double[MaximumBands];
    private readonly double[] _pan = new double[MaximumBands];
    private readonly int[] _shuffle = new int[MaximumBands];
    private readonly double[] _bandEnvelopes = new double[s_maximumVectors * s_vectorWidth];
    private readonly double[] _bandCarriers = new double[s_maximumVectors * s_vectorWidth];
    private readonly double[] _targetLeft = new double[s_maximumVectors * s_vectorWidth];
    private readonly double[] _targetRight = new double[s_maximumVectors * s_vectorWidth];
    private readonly double[] _targetNoise = new double[s_maximumVectors * s_vectorWidth];
    private readonly float[] _meterBands = new float[MaximumBands];

    private double _sampleRate = 48_000.0;
    private int _bandCount;
    private int _vectorCount;
    private int _stageCount;
    private VocoderCharacter _character;
    private VocoderSettings _settings = new();
    private double _attack;
    private double _release;
    private double _voiceGain = 1.0;
    private double _threshold = 1.5;
    private double _formant;
    private double _clarity;
    private double _unvoicedAmount;
    private double _original;
    private double _smoothing;
    private double _slow;
    private double _levelAttack;
    private double _levelRelease;
    private double _noiseAttack;
    private double _noiseRelease;
    private double _highPass;
    private double _lowPass;
    private double _bandEnergy;
    private double _highOne;
    private double _highTwo;
    private double _lowOne;
    private double _lowTwo;
    private double _highEnergy;
    private double _lowEnergy;
    private double _unvoiced;
    private double _voiceEnergy;
    private double _totalCarrier;
    private double _fastCarrier;
    private double _leveling = 1.0;
    private double _loudness = OutputGain;
    private double _loudnessSteps;
    private int _controlPosition;
    private uint _noiseState = 0x5EED_0F07u;

    /// <summary>Aktuelle Bandzahl.</summary>
    public int BandCount => _bandCount;

    /// <summary>Anteil der stimmlosen Laute 0 … 1 (gerade jetzt).</summary>
    public double UnvoicedAmount => _unvoiced;

    /// <summary>Verschiebung des Formanten durch Modulation in Halbtönen (zusätzlich zum Regler).</summary>
    public double FormantModulation { get; set; }

    /// <summary>Verschiebung der Klarheit durch Modulation −1 … +1.</summary>
    public double ClarityModulation { get; set; }

    /// <summary>Verschiebung des Rausch-Anteils durch Modulation −1 … +1.</summary>
    public double UnvoicedModulation { get; set; }

    /// <summary>Verschiebung des Original-Anteils durch Modulation −1 … +1.</summary>
    public double OriginalModulation { get; set; }

    /// <summary>Hält die Stimme an, zusätzlich zum Schalter der Einstellungen (Eingang „Halten“ im Rack).</summary>
    public bool IsHeld { get; set; }

    /// <summary>Pegel je Band 0 … 1 für die Anzeige (beliebiger Thread; einzelne Werte dürfen einen Block alt sein).</summary>
    public ReadOnlySpan<float> MeterBands => _meterBands.AsSpan(0, _bandCount);

    /// <summary>Mittenfrequenz eines Bandes in Hz.</summary>
    public double CenterOf(int bandIndex) => (uint)bandIndex < (uint)_bandCount ? _centers[bandIndex] : 0.0;

    /// <summary>Pegel der Stimme in Tiefen (bis 350 Hz), Mitten und Höhen (ab 2,5 kHz), je 0 … 1 (Steuerspannungen im Rack).</summary>
    public (double Low, double Middle, double High) VoiceRegions()
    {
        double low = 0.0;
        double middle = 0.0;
        double high = 0.0;
        for (int band = 0; band < _bandCount; band++)
        {
            double level = _bandEnvelopes[band];
            if (_centers[band] < 350.0)
            {
                low = Math.Max(low, level);
            }
            else if (_centers[band] < 2_500.0)
            {
                middle = Math.Max(middle, level);
            }
            else
            {
                high = Math.Max(high, level);
            }
        }

        return (Math.Min(1.0, low * 8.0), Math.Min(1.0, middle * 8.0), Math.Min(1.0, high * 20.0));
    }

    /// <summary>Bereitet den Kern auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _smoothing = onePole(2.0);
        _slow = onePole(250.0);
        _levelAttack = onePole(25.0);
        _levelRelease = onePole(1_500.0);
        _noiseAttack = onePole(4.0);
        _noiseRelease = onePole(60.0);
        _bandEnergy = onePole(6.0);
        _highPass = 1.0 - Math.Exp(-2.0 * Math.PI * 3_500.0 / sampleRate);
        _lowPass = 1.0 - Math.Exp(-2.0 * Math.PI * 1_200.0 / sampleRate);
        _bandCount = 0;
        Configure(_settings);
        Reset();
    }

    /// <summary>Übernimmt Einstellungen (Audio-Thread, ohne Allokation). Eine neue Bandzahl beginnt mit leeren Filtern.</summary>
    public void Configure(VocoderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        bool isClassic = settings.Character == VocoderCharacter.Classic;
        _attack = onePole(isClassic ? Math.Max(6.0, settings.AttackMilliseconds) : settings.AttackMilliseconds);
        _release = onePole(isClassic ? Math.Max(35.0, settings.ReleaseMilliseconds) : settings.ReleaseMilliseconds);
        _voiceGain = AudioMath.DecibelsToGain(settings.VoiceGainDecibels);
        _threshold = 3.0 * Math.Pow(0.25, settings.Sensitivity);
        int bandCount = Math.Clamp(settings.BandCount, 4, MaximumBands);
        if (bandCount != _bandCount || settings.Character != _character)
        {
            _bandCount = bandCount;
            _character = settings.Character;
            design();
            resetFilters();
        }

        for (int band = 0; band < _bandCount; band++)
        {
            _pan[band] = _centers[band] < CenteredBelowHertz ? 0.0 : (band % 2 == 0 ? -1.0 : 1.0) * settings.Width;
        }
    }

    /// <summary>Löscht alle Zustände.</summary>
    public void Reset()
    {
        resetFilters();
        _highOne = _highTwo = _lowOne = _lowTwo = 0.0;
        _highEnergy = _lowEnergy = _unvoiced = _voiceEnergy = _totalCarrier = _fastCarrier = 0.0;
        _leveling = 1.0;
        _loudness = OutputGain;
        _loudnessSteps = 0.0;
        _controlPosition = 0;
        _formant = _settings.FormantSemitones;
        _clarity = _settings.Clarity;
        _unvoicedAmount = _settings.Unvoiced;
        _original = _settings.Original;
        _noiseState = 0x5EED_0F07u;
        Array.Clear(_meterBands);
    }

    /// <summary>Formt den Synth (links, rechts, an Ort und Stelle) mit der Stimme.</summary>
    public void Process(ReadOnlySpan<float> voice, Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(voice.Length, Math.Min(leftChannel.Length, rightChannel.Length));
        int position = 0;
        while (position < frameCount)
        {
            if (_controlPosition == 0)
            {
                updateControls();
            }

            int count = Math.Min(frameCount - position, ControlFrames - _controlPosition);
            processFrames(voice.Slice(position, count), leftChannel.Slice(position, count), rightChannel.Slice(position, count));
            position += count;
            _controlPosition = (_controlPosition + count) % ControlFrames;
        }
    }

    private void processFrames(ReadOnlySpan<float> voice, Span<float> leftChannel, Span<float> rightChannel)
    {
        int vectorCount = _vectorCount;
        int stateCount = vectorCount * _stageCount;
        bool isHeld = _settings.IsFrozen || IsHeld;
        Vector<double> attack = new(_attack);
        Vector<double> release = new(_release);
        Vector<double> smoothing = new(_smoothing);
        Vector<double> slow = new(_slow);
        Vector<double> zero = Vector<double>.Zero;
        double wet = 1.0 - _original;
        for (int frame = 0; frame < voice.Length; frame++)
        {
            double left = leftChannel[frame];
            double right = rightChannel[frame];
            double unvoiced = _unvoiced * _unvoicedAmount;
            double raw = voice[frame] * _voiceGain;
            double voiceSample = raw * _leveling;
            detect(raw);
            double carrier = 0.5 * ((left * left) + (right * right));
            _totalCarrier += _slow * (carrier - _totalCarrier);
            _fastCarrier += (carrier > _fastCarrier ? _noiseAttack : _noiseRelease) * (carrier - _fastCarrier);
            double noise = 0.0;
            if (unvoiced > 1e-4)
            {
                _noiseState ^= _noiseState << 13;
                _noiseState ^= _noiseState >> 17;
                _noiseState ^= _noiseState << 5;
                noise = ((_noiseState / 2_147_483_648.0) - 1.0) * 1.732 * unvoiced;
            }

            Vector<double> voiceInput = new(voiceSample);
            Vector<double> leftInput = new(left);
            Vector<double> rightInput = new(right);
            Vector<double> tonal = new(1.0 - unvoiced);
            Vector<double> noiseInput = new(noise);
            Vector<double> leftSum = zero;
            Vector<double> rightSum = zero;
            for (int vector = 0; vector < vectorCount; vector++)
            {
                if (!isHeld)
                {
                    Vector<double> level = Vector.Abs(filter(voiceInput, _voiceOne, _voiceTwo, vector, stateCount));
                    Vector<double> difference = level - _envelope[vector];
                    _envelope[vector] += Vector.ConditionalSelect(Vector.GreaterThan(difference, zero), attack, release) * difference;
                    _smoothEnvelope[vector] += smoothing * (_envelope[vector] - _smoothEnvelope[vector]);
                }

                Vector<long> isNoisy = Vector.GreaterThan(_noiseMask[vector], zero);
                Vector<double> added = noiseInput * _noiseLevel[vector];
                Vector<double> leftBand = filter(Vector.ConditionalSelect(isNoisy, (leftInput * tonal) + added, leftInput), _leftOne, _leftTwo, vector, stateCount);
                Vector<double> rightBand = filter(Vector.ConditionalSelect(isNoisy, (rightInput * tonal) + added, rightInput), _rightOne, _rightTwo, vector, stateCount);

                // Der Pegel des Synths je Band ruht, solange Rauschen spielt: er soll den Synth messen, nicht das Rauschen.
                _carrierLevel[vector] += slow * tonal * (Vector.Max(Vector.Abs(leftBand), Vector.Abs(rightBand)) - _carrierLevel[vector]);
                _leftBandGain[vector] += _leftBandStep[vector];
                _rightBandGain[vector] += _rightBandStep[vector];
                leftSum += leftBand * _leftBandGain[vector];
                rightSum += rightBand * _rightBandGain[vector];
            }

            leftChannel[frame] = (float)(AudioMath.SoftKnee(Vector.Sum(leftSum) * wet, 0.7, 1.4) + (left * _original));
            rightChannel[frame] = (float)(AudioMath.SoftKnee(Vector.Sum(rightSum) * wet, 0.7, 1.4) + (right * _original));
        }
    }

    // Stimmlos: viel Energie oberhalb von 3,5 kHz, wenig unterhalb von 1,2 kHz. Dazu der Pegel für „Angleichen“.
    private void detect(double sample)
    {
        _highOne += _highPass * (sample - _highOne);
        double high = sample - _highOne;
        _highTwo += _highPass * (high - _highTwo);
        high -= _highTwo;
        _lowOne += _lowPass * (sample - _lowOne);
        _lowTwo += _lowPass * (_lowOne - _lowTwo);
        _highEnergy += _bandEnergy * ((high * high) - _highEnergy);
        _lowEnergy += _bandEnergy * ((_lowTwo * _lowTwo) - _lowEnergy);
        double ratio = _highEnergy / (_lowEnergy + 1e-12);
        double target = _highEnergy < 1e-7 ? 0.0 : Math.Clamp((ratio - _threshold) / (2.0 * _threshold), 0.0, 1.0);
        _unvoiced += _bandEnergy * (target - _unvoiced);
        double energy = sample * sample;
        _voiceEnergy += (energy > _voiceEnergy ? _levelAttack : _levelRelease) * (energy - _voiceEnergy);
    }

    // Alle 16 Samples: Regler, Zuordnung und Verstärkung je Band neu; dazwischen läuft die Verstärkung linear.
    private void updateControls()
    {
        VocoderSettings settings = _settings;
        const double glide = 0.08;
        _formant += glide * (Math.Clamp(settings.FormantSemitones + FormantModulation, -24.0, 24.0) - _formant);
        _clarity += glide * (Math.Clamp(settings.Clarity + ClarityModulation, 0.0, 1.0) - _clarity);
        _unvoicedAmount += glide * (Math.Clamp(settings.Unvoiced + UnvoicedModulation, 0.0, 1.0) - _unvoicedAmount);
        _original += glide * (Math.Clamp(settings.Original + OriginalModulation, 0.0, 1.0) - _original);
        double voiceLevel = Math.Sqrt(_voiceEnergy);
        if (voiceLevel > SilenceLevel)
        {
            double wanted = settings.Leveling <= 0.0 ? 1.0 : Math.Pow(TargetVoiceLevel / voiceLevel, settings.Leveling);
            _leveling += 0.05 * (Math.Clamp(wanted, 0.06, 30.0) - _leveling);
        }

        int bandCount = _bandCount;
        int vectorCount = _vectorCount;
        for (int vector = 0; vector < vectorCount; vector++)
        {
            _smoothEnvelope[vector].CopyTo(_bandEnvelopes, vector * s_vectorWidth);
            _carrierLevel[vector].CopyTo(_bandCarriers, vector * s_vectorWidth);
        }

        double totalCarrier = Math.Sqrt(_totalCarrier);
        double noiseCarrier = Math.Sqrt(_fastCarrier);
        double floor = Math.Max(1e-7, totalCarrier * 0.004);
        double reference = totalCarrier / Math.Sqrt(bandCount);
        double frequencyRatio = AudioMath.FastExp2(-_formant / 12.0);
        double lowestPlace = erbOf(LowestHertz);
        double placesPerErb = bandCount / (erbOf(HighestHertz) - lowestPlace);
        bool alternates = _character == VocoderCharacter.Classic;
        double characterGain = _character switch
        {
            VocoderCharacter.Clear => 1.0,
            VocoderCharacter.Classic => 1.0,
            _ => 2.0 / Math.Sqrt(bandCount),
        };
        double expectedPower = 0.0;
        double voicePower = 0.0;
        for (int band = 0; band < bandCount; band++)
        {
            int sourceBand = settings.Mapping switch
            {
                VocoderBandMapping.Reversed => bandCount - 1 - band,
                VocoderBandMapping.Shuffled => _shuffle[band],
                _ => band,
            };
            double envelope;
            if (Math.Abs(_formant) < 0.01)
            {
                envelope = _bandEnvelopes[sourceBand];
            }
            else
            {
                // Formant: Der Pegel kommt von der Stelle der Stimme, die um die Verschiebung tiefer (höher) liegt.
                double place = ((erbOf(_centers[sourceBand] * frequencyRatio) - lowestPlace) * placesPerErb) - 0.5;
                int lower = (int)Math.Floor(place);
                double fraction = place - lower;
                double first = lower >= 0 && lower < bandCount ? _bandEnvelopes[lower] : 0.0;
                double second = lower + 1 >= 0 && lower + 1 < bandCount ? _bandEnvelopes[lower + 1] : 0.0;
                envelope = first + (fraction * (second - first));
            }

            double whitening = 1.0 - _clarity + (_clarity * reference / Math.Max(_bandCarriers[band], floor));
            double gain = envelope * whitening * _loudness;
            double expected = envelope * whitening * _bandCarriers[band];
            expectedPower += expected * expected;
            voicePower += envelope * envelope;

            // Bandpässe 4. Ordnung löschen sich an der Grenze zum Nachbarn aus; jedes zweite Band umgepolt behebt das.
            gain = alternates && band % 2 != 0 ? -gain : gain;
            _targetLeft[band] = gain * (1.0 - _pan[band]);
            _targetRight[band] = gain * (1.0 + _pan[band]);
            _targetNoise[band] = _noiseShape[band] * noiseCarrier * NoiseGain / Math.Max(whitening * _loudness, 1e-6);
            _meterBands[band] = (float)Math.Clamp(1.0 + (Math.Log10(_bandEnvelopes[band] + 1e-6) / 2.4) + 0.35, 0.0, 1.0);
        }

        // Gleiche Lautheit für alle Einstellungen: Zusammen sollen die Bänder so laut sein wie der Synth, bewegt von der
        // Stimme. Nur messen, solange beide zu hören sind und kein Rauschen spielt.
        if (voiceLevel > SilenceLevel && totalCarrier > SilenceLevel * 0.1 && expectedPower > 1e-16 && _unvoiced < 0.3)
        {
            double wanted = Math.Clamp(totalCarrier * OutputGain * characterGain * Math.Sqrt(voicePower / expectedPower), 0.5, 200.0);
            _loudnessSteps = Math.Min(_loudnessSteps + 1, LoudnessSteps);
            _loudness += (wanted - _loudness) / _loudnessSteps;
        }

        Vector<double> perFrame = new(1.0 / ControlFrames);
        for (int vector = 0; vector < vectorCount; vector++)
        {
            int offset = vector * s_vectorWidth;
            _leftBandStep[vector] = (new Vector<double>(_targetLeft, offset) - _leftBandGain[vector]) * perFrame;
            _rightBandStep[vector] = (new Vector<double>(_targetRight, offset) - _rightBandGain[vector]) * perFrame;
            _noiseLevel[vector] = new Vector<double>(_targetNoise, offset);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Vector<double> filter(Vector<double> input, Vector<double>[] firstState, Vector<double>[] secondState, int vector, int stateCount)
    {
        Vector<double> sample = input;
        for (int index = vector; index < stateCount; index += _vectorCount)
        {
            Vector<double> scaled = sample * _gain[index];
            Vector<double> output = scaled + firstState[index];
            firstState[index] = secondState[index] - (_feedbackOne[index] * output);
            secondState[index] = -scaled - (_feedbackTwo[index] * output);
            sample = output;
        }

        return sample;
    }

    // Butterworth-Bandpässe mit gleichen Abständen auf der ERB-Skala (so breit, wie das Ohr Frequenzen trennt).
    private void design()
    {
        _stageCount = _character switch
        {
            VocoderCharacter.Clear => 4,
            VocoderCharacter.Classic => 2,
            _ => 1,
        };
        _vectorCount = (_bandCount + s_vectorWidth - 1) / s_vectorWidth;
        int slotCount = _vectorCount * s_vectorWidth;
        double highest = Math.Min(HighestHertz, _sampleRate * 0.45);
        double lowestPlace = erbOf(LowestHertz);
        double step = (erbOf(highest) - lowestPlace) / _bandCount;
        for (int edge = 0; edge <= _bandCount; edge++)
        {
            _edges[edge] = hertzOf(lowestPlace + (edge * step));
        }

        Span<double> gains = stackalloc double[s_vectorWidth];
        Span<double> ones = stackalloc double[s_vectorWidth];
        Span<double> twos = stackalloc double[s_vectorWidth];
        for (int band = 0; band < _bandCount; band++)
        {
            _centers[band] = hertzOf(lowestPlace + ((band + 0.5) * step));
            _noiseShape[band] = _edges[band] > NoiseFromHertz ? 1.0 / Math.Sqrt((_edges[band + 1] - _edges[band]) / _sampleRate) : 0.0;
            int group = band / 4 * 4;
            int partner = group + (((band - group) * 3 + 2) % 4);
            _shuffle[band] = partner < _bandCount ? partner : band;
        }

        for (int stage = 0; stage < _stageCount; stage++)
        {
            for (int vector = 0; vector < _vectorCount; vector++)
            {
                for (int lane = 0; lane < s_vectorWidth; lane++)
                {
                    int band = (vector * s_vectorWidth) + lane;
                    (gains[lane], ones[lane], twos[lane]) = band < _bandCount ? designStage(band, stage) : (0.0, 0.0, 0.0);
                }

                int index = (stage * _vectorCount) + vector;
                _gain[index] = new Vector<double>(gains);
                _feedbackOne[index] = new Vector<double>(ones);
                _feedbackTwo[index] = new Vector<double>(twos);
            }
        }

        for (int vector = 0; vector < _vectorCount; vector++)
        {
            for (int lane = 0; lane < s_vectorWidth; lane++)
            {
                int band = (vector * s_vectorWidth) + lane;
                gains[lane] = band < _bandCount ? _noiseShape[band] : 0.0;
            }

            _noiseMask[vector] = new Vector<double>(gains);
        }

        Array.Clear(_targetLeft, 0, slotCount);
        Array.Clear(_targetRight, 0, slotCount);
        Array.Clear(_targetNoise, 0, slotCount);
    }

    // Eine Stufe eines Bandes: Butterworth-Tiefpass → Bandpass → bilineare Transformation, Verstärkung 1 in der Mitte.
    private (double Gain, double FeedbackOne, double FeedbackTwo) designStage(int band, int stage)
    {
        double lower = 2.0 * _sampleRate * Math.Tan(Math.PI * _edges[band] / _sampleRate);
        double upper = 2.0 * _sampleRate * Math.Tan(Math.PI * _edges[band + 1] / _sampleRate);
        double middle = Math.Sqrt(lower * upper);
        int order = _stageCount;
        Complex prototype = Complex.FromPolarCoordinates(1.0, Math.PI * ((2 * (stage / 2)) + order + 1) / (2.0 * order));
        Complex half = prototype * (upper - lower) / 2.0;
        Complex root = Complex.Sqrt((half * half) - (middle * middle));
        Complex pole = stage % 2 == 0 ? half + root : half - root;
        Complex digital = ((2.0 * _sampleRate) + pole) / ((2.0 * _sampleRate) - pole);
        double feedbackOne = -2.0 * digital.Real;
        double feedbackTwo = (digital.Real * digital.Real) + (digital.Imaginary * digital.Imaginary);
        Complex delay = Complex.Exp(new Complex(0.0, -2.0 * Math.Atan(middle / (2.0 * _sampleRate))));
        double response = Complex.Abs((1.0 - (delay * delay)) / (1.0 + (feedbackOne * delay) + (feedbackTwo * delay * delay)));
        return (1.0 / response, feedbackOne, feedbackTwo);
    }

    private void resetFilters()
    {
        foreach (Vector<double>[] state in (ReadOnlySpan<Vector<double>[]>)[_voiceOne, _voiceTwo, _leftOne, _leftTwo, _rightOne, _rightTwo, _envelope, _smoothEnvelope,
            _carrierLevel, _leftBandGain, _rightBandGain, _leftBandStep, _rightBandStep, _noiseLevel])
        {
            Array.Clear(state);
        }
    }

    private double onePole(double milliseconds) => 1.0 - Math.Exp(-1_000.0 / (Math.Max(0.01, milliseconds) * _sampleRate));

    private static double erbOf(double hertz) => 21.4 * Math.Log10(1.0 + (0.00437 * hertz));

    private static double hertzOf(double erb) => (Math.Pow(10.0, erb / 21.4) - 1.0) / 0.00437;
}
