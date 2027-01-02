namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Digitaler Wellenleiter einer Saite (erweitertes Karplus-Strong): Verzögerungsleitung mit ganzzahligem Teil,
/// Allpass für den Bruchteil (genaue Stimmung ohne Höhenverlust), Zweipunkt-Tiefpass als frequenzabhängiger Verlust
/// und Schleifenverstärkung aus der Nachhallzeit. Die Laufzeit des Tiefpasses wird bei der Stimmung abgezogen.
/// Zum Abgreifen an anderen Stellen (Tonabnehmer des Clavinets) bleibt die Ausgangsgeschichte im Puffer lesbar.
/// </summary>
internal sealed class KeysString
{
    private float[] _buffer = [];
    private int _mask;
    private int _writeIndex;
    private int _integerDelay = 100;
    private float _allpassCoefficient;
    private float _allpassInput;
    private float _allpassOutput;
    private float _lowPassPrevious;
    private float _lowPassCoefficient;
    private float _loopGain;
    private float _targetLowPass;
    private float _targetGain;
    private double _periodSamples = 100.0;
    private double _fundamentalHz = 440.0;
    private double _lowPass;
    private double _decaySeconds = 1.0;
    private double _sampleRate = 48_000.0;

    /// <summary>Periode in Samples.</summary>
    public double PeriodSamples => _periodSamples;

    /// <summary>Puffer angelegt.</summary>
    public bool IsAllocated => _buffer.Length > 0;

    /// <summary>Abtastrate merken; ein vorhandener Puffer wird passend neu angelegt.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        if (IsAllocated)
        {
            _buffer = [];
            Allocate();
        }
    }

    /// <summary>Puffer für die tiefste Saite (F1) anlegen – erst wenn ein Modell mit Saiten gewählt ist.</summary>
    public void Allocate()
    {
        if (IsAllocated)
        {
            return;
        }

        int needed = (int)(_sampleRate / 40.0) + 16;
        int size = 1;
        while (size < needed)
        {
            size <<= 1;
        }

        _buffer = new float[size];
        _mask = size - 1;
        Clear();
    }

    /// <summary>Saite ruhig stellen.</summary>
    public void Clear()
    {
        Array.Clear(_buffer);
        _writeIndex = 0;
        _allpassInput = 0f;
        _allpassOutput = 0f;
        _lowPassPrevious = 0f;
    }

    /// <summary>Stimmt die Saite (Frequenz, Verlust-Tiefpass 0 … 0,5, Nachhallzeit in s) und setzt sofort.</summary>
    public void Tune(double frequencyHz, double lowPass, double decaySeconds)
    {
        setPeriod(frequencyHz, lowPass);
        SetLoss(lowPass, decaySeconds, immediate: true);
    }

    /// <summary>
    /// Stimmt die klingende Saite um (Tonhöhe je Note). Der Allpass bekommt den Zustand, den er bei der neuen Länge hätte;
    /// so gleitet der Ton ohne Knacken.
    /// </summary>
    public void Retune(double frequencyHz)
    {
        setPeriod(frequencyHz, _lowPass);
        float fraction = (1f - _allpassCoefficient) / (1f + _allpassCoefficient);
        int previousIndex = (_writeIndex - 1 - _integerDelay) & _mask;
        float newer = _buffer[previousIndex];
        float older = _buffer[(previousIndex - 1) & _mask];
        float second = _buffer[(previousIndex - 2) & _mask];
        _allpassInput = newer;

        // Der Bruchteil liegt zwischen 0,6 und 1,6 Samples.
        _allpassOutput = fraction <= 1f ? newer + ((older - newer) * fraction) : older + ((second - older) * (fraction - 1f));
        SetLoss(_lowPass, _decaySeconds);
    }

    private void setPeriod(double frequencyHz, double lowPass)
    {
        _fundamentalHz = Math.Clamp(frequencyHz, 20.0, _sampleRate * 0.4);
        _periodSamples = _sampleRate / _fundamentalHz;
        double omega = 2.0 * Math.PI * _fundamentalHz / _sampleRate;
        double a = Math.Clamp(lowPass, 0.0, 0.5);
        double filterDelay = -Math.Atan2(-a * Math.Sin(omega), (1.0 - a) + (a * Math.Cos(omega))) / omega;
        double remaining = _periodSamples - filterDelay;
        int integer = Math.Max(2, (int)Math.Floor(remaining - 0.618));
        double fraction = remaining - integer;
        _integerDelay = Math.Min(integer, _mask - 2);
        _allpassCoefficient = (float)((1.0 - fraction) / (1.0 + fraction));
    }

    /// <summary>Ändert Verlust und Nachhallzeit (Dämpfer); weich über einige Millisekunden, außer sofort.</summary>
    public void SetLoss(double lowPass, double decaySeconds, bool immediate = false)
    {
        double omega = 2.0 * Math.PI * _fundamentalHz / _sampleRate;
        double a = Math.Clamp(lowPass, 0.0, 0.5);
        _lowPass = a;
        _decaySeconds = decaySeconds;
        double magnitude = Math.Sqrt(Math.Pow((1.0 - a) + (a * Math.Cos(omega)), 2.0) + Math.Pow(a * Math.Sin(omega), 2.0));
        double gain = Math.Pow(10.0, -3.0 / (Math.Max(0.005, decaySeconds) * _fundamentalHz)) / Math.Max(1e-6, magnitude);
        _targetGain = (float)Math.Min(0.99995, gain);
        _targetLowPass = (float)a;
        if (immediate)
        {
            _loopGain = _targetGain;
            _lowPassCoefficient = _targetLowPass;
        }
    }

    /// <summary>Ein Sample: Anregung einspeisen, Saitenausgang (am Steg) liefern.</summary>
    public float Process(float excitation)
    {
        int readIndex = (_writeIndex - _integerDelay) & _mask;
        float delayed = _buffer[readIndex];
        float allpass = (_allpassCoefficient * (delayed - _allpassOutput)) + _allpassInput;
        _allpassInput = delayed;
        _allpassOutput = allpass;
        float lowPass = ((1f - _lowPassCoefficient) * allpass) + (_lowPassCoefficient * _lowPassPrevious);
        _lowPassPrevious = allpass;
        float output = (_loopGain * lowPass) + excitation;
        _buffer[_writeIndex] = output;
        _writeIndex = (_writeIndex + 1) & _mask;
        return output;
    }

    /// <summary>Ausgang von vor <paramref name="samplesAgo"/> Samples (Tonabnehmer an anderer Stelle der Saite).</summary>
    public float History(int samplesAgo) => _buffer[(_writeIndex - 1 - Math.Clamp(samplesAgo, 0, _mask)) & _mask];

    /// <summary>Verlustwerte schrittweise nachführen (einmal je Abschnitt).</summary>
    public void Glide(float fraction)
    {
        _loopGain += (_targetGain - _loopGain) * fraction;
        _lowPassCoefficient += (_targetLowPass - _lowPassCoefficient) * fraction;
        if (Math.Abs(_allpassOutput) < 1e-20f)
        {
            _allpassOutput = 0f;
        }
    }
}
