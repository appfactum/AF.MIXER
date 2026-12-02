namespace AF.Mixer.Dsp.Analysis;

/// <summary>
/// Lautheitsmessung nach ITU-R BS.1770-4 / EBU R 128: Momentary (400 ms), Short-Term (3 s), Integrated (mit
/// Gating), True Peak (4-fach überabgetastet) sowie Korrelation und Stereo-Breite für den Mix-Check.
/// </summary>
/// <remarks>
/// <see cref="Process"/> läuft im Audio-Thread und allokiert nicht. Die Ergebnisse werden alle 100 ms
/// veröffentlicht und können aus jedem Thread gelesen werden. Integrated wird über ein Histogramm der
/// 400-ms-Blöcke berechnet (0,1 LU je Fach); dadurch bleibt der Speicher auch bei stundenlangen Songs konstant.
/// </remarks>
public sealed class LoudnessMeter
{
    /// <summary>Wert für „noch keine Messung“ bzw. Stille.</summary>
    public const double SilenceLufs = -70.0;

    private const double LoudnessOffset = -0.691;
    private const int SubBlocksPerMomentary = 4;
    private const int SubBlocksPerShortTerm = 30;
    private const double HistogramMinimumLufs = -70.0;
    private const double HistogramMaximumLufs = 6.0;
    private const double HistogramStepLu = 0.1;
    private const int TruePeakOversampling = 4;
    private const int TruePeakTapsPerPhase = 12;

    private readonly double[] _subBlockEnergies = new double[SubBlocksPerShortTerm];
    private readonly long[] _histogramCounts;
    private readonly double[] _histogramEnergies;
    private readonly double[] _truePeakCoefficients = new double[TruePeakOversampling * TruePeakTapsPerPhase];
    private readonly double[] _truePeakHistoryLeft = new double[TruePeakTapsPerPhase];
    private readonly double[] _truePeakHistoryRight = new double[TruePeakTapsPerPhase];

    private KWeightingFilter _leftFilter;
    private KWeightingFilter _rightFilter;
    private int _samplesPerSubBlock = 4_800;
    private int _subBlockSampleCount;
    private double _subBlockEnergy;
    private int _subBlockWriteIndex;
    private int _filledSubBlockCount;
    private int _truePeakHistoryIndex;
    private double _subBlockCorrelationProduct;
    private double _subBlockLeftSquares;
    private double _subBlockRightSquares;
    private double _subBlockMidEnergy;
    private double _subBlockSideEnergy;
    private double _subBlockTruePeak;
    private double _sampleRate = 48_000;

    private double _momentaryLufs = SilenceLufs;
    private double _shortTermLufs = SilenceLufs;
    private double _integratedLufs = SilenceLufs;
    private double _maximumTruePeakDecibels = double.NegativeInfinity;
    private double _currentTruePeakDecibels = double.NegativeInfinity;
    private double _correlation = 1.0;
    private double _stereoWidth;
    private double _smoothedCorrelationProduct;
    private double _smoothedLeftSquares;
    private double _smoothedRightSquares;
    private double _smoothedMidEnergy;
    private double _smoothedSideEnergy;
    private int _resetRequested;

    /// <summary>Erzeugt den Messer.</summary>
    public LoudnessMeter()
    {
        int binCount = (int)Math.Ceiling((HistogramMaximumLufs - HistogramMinimumLufs) / HistogramStepLu) + 1;
        _histogramCounts = new long[binCount];
        _histogramEnergies = new double[binCount];
        Prepare(48_000);
    }

    /// <summary>Lautheit der letzten 400 ms in LUFS.</summary>
    public double MomentaryLufs => Volatile.Read(ref _momentaryLufs);

    /// <summary>Lautheit der letzten 3 s in LUFS.</summary>
    public double ShortTermLufs => Volatile.Read(ref _shortTermLufs);

    /// <summary>Lautheit seit dem letzten Zurücksetzen (gegated) in LUFS.</summary>
    public double IntegratedLufs => Volatile.Read(ref _integratedLufs);

    /// <summary>Höchster True Peak seit dem letzten Zurücksetzen in dBTP.</summary>
    public double MaximumTruePeakDecibels => Volatile.Read(ref _maximumTruePeakDecibels);

    /// <summary>True Peak der letzten 100 ms in dBTP.</summary>
    public double CurrentTruePeakDecibels => Volatile.Read(ref _currentTruePeakDecibels);

    /// <summary>Phasenkorrelation −1 … +1 (+1 = mono, 0 = unabhängig, &lt; 0 = Auslöschung in Mono).</summary>
    public double Correlation => Volatile.Read(ref _correlation);

    /// <summary>Stereo-Breite 0 (mono) … 1 (nur Seitenanteil).</summary>
    public double StereoWidth => Volatile.Read(ref _stereoWidth);

    /// <summary>Stellt Abtastrate ein und setzt alles zurück (nicht im Audio-Thread).</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _samplesPerSubBlock = Math.Max(1, (int)Math.Round(sampleRate * 0.1));
        _leftFilter = KWeightingFilter.Create(sampleRate);
        _rightFilter = KWeightingFilter.Create(sampleRate);
        DesignTruePeakFilter();
        ResetState();
    }

    /// <summary>Fordert das Zurücksetzen von Integrated und Höchstwert an (aus jedem Thread).</summary>
    public void RequestReset() => Interlocked.Exchange(ref _resetRequested, 1);

    /// <summary>Misst einen Block (Audio-Thread).</summary>
    public void Process(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        if (Interlocked.Exchange(ref _resetRequested, 0) == 1)
        {
            ResetState();
        }

        for (int frameIndex = 0; frameIndex < left.Length; frameIndex++)
        {
            double leftSample = left[frameIndex];
            double rightSample = right[frameIndex];
            double weightedLeft = _leftFilter.Process(leftSample);
            double weightedRight = _rightFilter.Process(rightSample);
            _subBlockEnergy += (weightedLeft * weightedLeft) + (weightedRight * weightedRight);

            _subBlockCorrelationProduct += leftSample * rightSample;
            _subBlockLeftSquares += leftSample * leftSample;
            _subBlockRightSquares += rightSample * rightSample;
            double midSample = 0.5 * (leftSample + rightSample);
            double sideSample = 0.5 * (leftSample - rightSample);
            _subBlockMidEnergy += midSample * midSample;
            _subBlockSideEnergy += sideSample * sideSample;

            _truePeakHistoryLeft[_truePeakHistoryIndex] = leftSample;
            _truePeakHistoryRight[_truePeakHistoryIndex] = rightSample;
            _subBlockTruePeak = Math.Max(_subBlockTruePeak, Math.Max(OversampledPeak(_truePeakHistoryLeft), OversampledPeak(_truePeakHistoryRight)));
            _truePeakHistoryIndex = (_truePeakHistoryIndex + 1) % TruePeakTapsPerPhase;

            if (++_subBlockSampleCount >= _samplesPerSubBlock)
            {
                CompleteSubBlock();
            }
        }
    }

    /// <summary>Wandelt eine mittlere Quadratsumme (beide Kanäle addiert) in LUFS.</summary>
    public static double EnergyToLufs(double meanSquareSum) => meanSquareSum <= 1e-12 ? SilenceLufs : Math.Max(SilenceLufs, LoudnessOffset + (10.0 * Math.Log10(meanSquareSum)));

    private void CompleteSubBlock()
    {
        _subBlockEnergies[_subBlockWriteIndex] = _subBlockEnergy / _subBlockSampleCount;
        _subBlockWriteIndex = (_subBlockWriteIndex + 1) % SubBlocksPerShortTerm;
        _filledSubBlockCount = Math.Min(_filledSubBlockCount + 1, SubBlocksPerShortTerm);

        double momentaryEnergy = MeanOfRecentSubBlocks(SubBlocksPerMomentary);
        double shortTermEnergy = MeanOfRecentSubBlocks(SubBlocksPerShortTerm);
        double momentaryLufs = EnergyToLufs(momentaryEnergy);
        Volatile.Write(ref _momentaryLufs, momentaryLufs);
        Volatile.Write(ref _shortTermLufs, EnergyToLufs(shortTermEnergy));

        // Gating-Block = 400 ms mit 75 % Überlappung: jeder neue 100-ms-Abschnitt schließt einen Block ab.
        if (_filledSubBlockCount >= SubBlocksPerMomentary && momentaryLufs > HistogramMinimumLufs)
        {
            int binIndex = Math.Clamp((int)((momentaryLufs - HistogramMinimumLufs) / HistogramStepLu), 0, _histogramCounts.Length - 1);
            _histogramCounts[binIndex]++;
            _histogramEnergies[binIndex] += momentaryEnergy;
            Volatile.Write(ref _integratedLufs, ComputeIntegratedLufs());
        }

        double peakDecibels = _subBlockTruePeak <= 1e-9 ? double.NegativeInfinity : 20.0 * Math.Log10(_subBlockTruePeak);
        Volatile.Write(ref _currentTruePeakDecibels, peakDecibels);
        if (peakDecibels > _maximumTruePeakDecibels)
        {
            Volatile.Write(ref _maximumTruePeakDecibels, peakDecibels);
        }

        // Korrelation und Breite über etwa 300 ms geglättet.
        const double smoothing = 0.33;
        _smoothedCorrelationProduct += smoothing * (_subBlockCorrelationProduct - _smoothedCorrelationProduct);
        _smoothedLeftSquares += smoothing * (_subBlockLeftSquares - _smoothedLeftSquares);
        _smoothedRightSquares += smoothing * (_subBlockRightSquares - _smoothedRightSquares);
        _smoothedMidEnergy += smoothing * (_subBlockMidEnergy - _smoothedMidEnergy);
        _smoothedSideEnergy += smoothing * (_subBlockSideEnergy - _smoothedSideEnergy);
        double squareProduct = _smoothedLeftSquares * _smoothedRightSquares;
        Volatile.Write(ref _correlation, squareProduct > 1e-18 ? Math.Clamp(_smoothedCorrelationProduct / Math.Sqrt(squareProduct), -1.0, 1.0) : 1.0);
        double totalEnergy = _smoothedMidEnergy + _smoothedSideEnergy;
        Volatile.Write(ref _stereoWidth, totalEnergy > 1e-18 ? _smoothedSideEnergy / totalEnergy : 0.0);

        _subBlockEnergy = 0.0;
        _subBlockSampleCount = 0;
        _subBlockTruePeak = 0.0;
        _subBlockCorrelationProduct = 0.0;
        _subBlockLeftSquares = 0.0;
        _subBlockRightSquares = 0.0;
        _subBlockMidEnergy = 0.0;
        _subBlockSideEnergy = 0.0;
    }

    private double MeanOfRecentSubBlocks(int subBlockCount)
    {
        int availableCount = Math.Min(subBlockCount, _filledSubBlockCount);
        if (availableCount == 0)
        {
            return 0.0;
        }

        double energySum = 0.0;
        for (int offset = 1; offset <= availableCount; offset++)
        {
            int index = (_subBlockWriteIndex - offset + SubBlocksPerShortTerm) % SubBlocksPerShortTerm;
            energySum += _subBlockEnergies[index];
        }

        // Für Momentary/Short-Term zählt das volle Fenster; zu Beginn fehlende Abschnitte gelten als Stille.
        return energySum / subBlockCount;
    }

    private double ComputeIntegratedLufs()
    {
        long absoluteCount = 0;
        double absoluteEnergy = 0.0;
        for (int binIndex = 0; binIndex < _histogramCounts.Length; binIndex++)
        {
            absoluteCount += _histogramCounts[binIndex];
            absoluteEnergy += _histogramEnergies[binIndex];
        }

        if (absoluteCount == 0)
        {
            return SilenceLufs;
        }

        double relativeGateLufs = EnergyToLufs(absoluteEnergy / absoluteCount) - 10.0;
        int firstBin = Math.Clamp((int)Math.Ceiling((relativeGateLufs - HistogramMinimumLufs) / HistogramStepLu), 0, _histogramCounts.Length);
        long gatedCount = 0;
        double gatedEnergy = 0.0;
        for (int binIndex = firstBin; binIndex < _histogramCounts.Length; binIndex++)
        {
            gatedCount += _histogramCounts[binIndex];
            gatedEnergy += _histogramEnergies[binIndex];
        }

        return gatedCount == 0 ? SilenceLufs : EnergyToLufs(gatedEnergy / gatedCount);
    }

    private double OversampledPeak(double[] history)
    {
        double peak = 0.0;
        for (int phaseIndex = 0; phaseIndex < TruePeakOversampling; phaseIndex++)
        {
            double interpolatedSample = 0.0;
            int coefficientOffset = phaseIndex * TruePeakTapsPerPhase;
            for (int tapIndex = 0; tapIndex < TruePeakTapsPerPhase; tapIndex++)
            {
                int historyIndex = (_truePeakHistoryIndex - tapIndex + TruePeakTapsPerPhase) % TruePeakTapsPerPhase;
                interpolatedSample += _truePeakCoefficients[coefficientOffset + tapIndex] * history[historyIndex];
            }

            peak = Math.Max(peak, Math.Abs(interpolatedSample));
        }

        return peak;
    }

    private void DesignTruePeakFilter()
    {
        // Polyphasen-Interpolator (gefensterter Sinc, 48 Taps), wie in BS.1770-4 Anhang 2 beschrieben.
        int totalTaps = TruePeakOversampling * TruePeakTapsPerPhase;
        double center = (totalTaps - 1) / 2.0;
        for (int tapIndex = 0; tapIndex < totalTaps; tapIndex++)
        {
            double distance = (tapIndex - center) / TruePeakOversampling;
            double sinc = Math.Abs(distance) < 1e-12 ? 1.0 : Math.Sin(Math.PI * distance) / (Math.PI * distance);
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * (tapIndex + 0.5) / totalTaps));
            int phaseIndex = tapIndex % TruePeakOversampling;
            int phaseTap = tapIndex / TruePeakOversampling;
            _truePeakCoefficients[(phaseIndex * TruePeakTapsPerPhase) + phaseTap] = sinc * window;
        }
    }

    private void ResetState()
    {
        Array.Clear(_subBlockEnergies);
        Array.Clear(_histogramCounts);
        Array.Clear(_histogramEnergies);
        Array.Clear(_truePeakHistoryLeft);
        Array.Clear(_truePeakHistoryRight);
        _leftFilter.Reset();
        _rightFilter.Reset();
        _subBlockEnergy = 0.0;
        _subBlockSampleCount = 0;
        _subBlockWriteIndex = 0;
        _filledSubBlockCount = 0;
        _subBlockTruePeak = 0.0;
        Volatile.Write(ref _momentaryLufs, SilenceLufs);
        Volatile.Write(ref _shortTermLufs, SilenceLufs);
        Volatile.Write(ref _integratedLufs, SilenceLufs);
        Volatile.Write(ref _maximumTruePeakDecibels, double.NegativeInfinity);
        Volatile.Write(ref _currentTruePeakDecibels, double.NegativeInfinity);
    }

    /// <summary>K-Bewertung: Hochton-Kuhschwanz (+4 dB ab etwa 1,7 kHz) und Hochpass (38 Hz).</summary>
    private struct KWeightingFilter
    {
        private double _shelfB0, _shelfB1, _shelfB2, _shelfA1, _shelfA2;
        private double _highPassA1, _highPassA2;
        private double _shelfState1, _shelfState2, _highPassState1, _highPassState2;

        public static KWeightingFilter Create(double sampleRate)
        {
            // Koeffizienten aus dem analogen Prototyp, gültig für jede Abtastrate (wie libebur128).
            KWeightingFilter filter = default;
            double shelfFrequency = 1_681.974450955533;
            double shelfGainDecibels = 3.999843853973347;
            double shelfQuality = 0.7071752369554196;
            double warp = Math.Tan(Math.PI * shelfFrequency / sampleRate);
            double highGain = Math.Pow(10.0, shelfGainDecibels / 20.0);
            double bandGain = Math.Pow(highGain, 0.4996667741545416);
            double normalization = 1.0 + (warp / shelfQuality) + (warp * warp);
            filter._shelfB0 = (highGain + (bandGain * warp / shelfQuality) + (warp * warp)) / normalization;
            filter._shelfB1 = 2.0 * ((warp * warp) - highGain) / normalization;
            filter._shelfB2 = (highGain - (bandGain * warp / shelfQuality) + (warp * warp)) / normalization;
            filter._shelfA1 = 2.0 * ((warp * warp) - 1.0) / normalization;
            filter._shelfA2 = (1.0 - (warp / shelfQuality) + (warp * warp)) / normalization;

            double highPassFrequency = 38.13547087602444;
            double highPassQuality = 0.5003270373238773;
            warp = Math.Tan(Math.PI * highPassFrequency / sampleRate);
            normalization = 1.0 + (warp / highPassQuality) + (warp * warp);
            filter._highPassA1 = 2.0 * ((warp * warp) - 1.0) / normalization;
            filter._highPassA2 = (1.0 - (warp / highPassQuality) + (warp * warp)) / normalization;
            return filter;
        }

        public double Process(double inputSample)
        {
            // Direktform II transponiert.
            double shelfOutput = (_shelfB0 * inputSample) + _shelfState1;
            _shelfState1 = (_shelfB1 * inputSample) - (_shelfA1 * shelfOutput) + _shelfState2;
            _shelfState2 = (_shelfB2 * inputSample) - (_shelfA2 * shelfOutput);

            double highPassOutput = shelfOutput + _highPassState1;
            _highPassState1 = (-2.0 * shelfOutput) - (_highPassA1 * highPassOutput) + _highPassState2;
            _highPassState2 = shelfOutput - (_highPassA2 * highPassOutput);
            return highPassOutput;
        }

        public void Reset()
        {
            _shelfState1 = 0.0;
            _shelfState2 = 0.0;
            _highPassState1 = 0.0;
            _highPassState2 = 0.0;
        }
    }
}
