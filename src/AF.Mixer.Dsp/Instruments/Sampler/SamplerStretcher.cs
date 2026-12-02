using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>
/// Vorrat an Zeitdehnern für die Stimmen des AF Sampler. Außerhalb des Audio-Threads angelegt; Ausleihen und Zurückgeben
/// legen nichts an.
/// </summary>
public sealed class SamplerStretcherPool
{
    /// <summary>Standardgröße (so viele Stimmen können gleichzeitig mit gleicher Länge spielen).</summary>
    public const int DefaultSize = 32;

    private readonly SamplerStretcher[] _free;
    private int _freeCount;

    /// <summary>Legt den Vorrat an.</summary>
    public SamplerStretcherPool(int size)
    {
        _free = new SamplerStretcher[Math.Max(1, size)];
        for (int index = 0; index < _free.Length; index++)
        {
            _free[index] = new SamplerStretcher();
        }

        _freeCount = _free.Length;
    }

    /// <summary>Freie Zeitdehner.</summary>
    public int Available => _freeCount;

    internal SamplerStretcher? Borrow() => _freeCount > 0 ? _free[--_freeCount] : null;

    internal void Return(SamplerStretcher stretcher)
    {
        if (_freeCount < _free.Length)
        {
            _free[_freeCount++] = stretcher;
        }
    }
}

/// <summary>
/// Tonhöhe und Tempo unabhängig in Echtzeit für eine Stimme: Phasenvocoder (FFT 2048, vierfache Überlappung) mit
/// Phasenkopplung an den Spitzen (Laroche/Dolson) und Phasen-Neustart bei Einsätzen, danach Umrechnung auf die
/// Tonhöhe. Weil das Sample vorliegt, liest er voraus: kein zusätzlicher Versatz, der Klang beginnt sofort.
/// Links und rechts laufen gemeinsam durch eine komplexe FFT (links reell, rechts imaginär).
/// </summary>
internal sealed class SamplerStretcher
{
    public const int FrameSize = 2_048;
    public const int Hop = FrameSize / 4;
    private const int Bins = (FrameSize / 2) + 1;
    private const int StreamSize = 8_192;
    private const int StreamMask = StreamSize - 1;
    private const double TransientThreshold = 0.6;

    private readonly ComplexFft _fft = new(FrameSize);
    private readonly float[] _window = new float[FrameSize];
    private readonly float[] _real = new float[FrameSize];
    private readonly float[] _imaginary = new float[FrameSize];
    private readonly float[] _olaLeft = new float[FrameSize];
    private readonly float[] _olaRight = new float[FrameSize];
    private readonly float[] _streamLeft = new float[StreamSize];
    private readonly float[] _streamRight = new float[StreamSize];
    private readonly Channel _left = new();
    private readonly Channel _right = new();
    private readonly int[] _peaks = new int[Bins];
    private readonly float _outputScale;

    private SampleZone? _zone;
    private double _analysisPosition;
    private long _previousFrameStart;
    private double _analysisHop;
    private double _increment;
    private double _readPosition;
    private long _streamWritten;
    private long _olaStart;
    private long _contentOffset;
    private bool _isFirstFrame;
    private bool _isExhausted;
    private bool _wasLooping;

    public SamplerStretcher()
    {
        for (int index = 0; index < FrameSize; index++)
        {
            _window[index] = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / FrameSize)));
        }

        // Hann × Hann bei Viertel-Überlappung summiert sich auf 1,5; die Rücktransformation ist nicht skaliert.
        _outputScale = 1f / (FrameSize * 1.5f);
    }

    /// <summary>Beginnt mit einer Zone.</summary>
    /// <param name="zone">Zone.</param>
    /// <param name="engineSampleRate">Abtastrate der Ausgabe.</param>
    /// <param name="pitchRatio">Tonhöhe (2 = Oktave höher).</param>
    /// <param name="speed">Tempo (2 = doppelt so schnell).</param>
    public void Begin(SampleZone zone, double engineSampleRate, double pitchRatio, double speed)
    {
        _zone = zone;
        double stretch = Math.Clamp(pitchRatio / Math.Max(1e-3, speed), 0.05, 20.0);
        _analysisHop = Math.Max(1.0, Hop / stretch);
        _increment = pitchRatio * zone.Sample.SampleRate / engineSampleRate;
        _contentOffset = 0;
        _olaStart = -3 * Hop;
        _analysisPosition = zone.StartIndex - (3.0 * _analysisHop);
        _previousFrameStart = (long)Math.Round(_analysisPosition - _analysisHop);
        _readPosition = 0.0;
        _streamWritten = 0;
        _isFirstFrame = true;
        _isExhausted = false;
        _wasLooping = false;
        Array.Clear(_olaLeft);
        Array.Clear(_olaRight);
        _left.Reset();
        _right.Reset();
    }

    /// <summary>Nächster Ausgabewert; false, wenn das Sample zu Ende ist.</summary>
    public bool Next(bool isLooping, out double left, out double right)
    {
        SampleZone? zone = _zone;
        if (zone is null)
        {
            left = right = 0.0;
            return false;
        }

        if (_wasLooping && !isLooping)
        {
            // Schleife endet: ab der aktuellen Stelle linear weiterlesen.
            long current = (long)Math.Round(_analysisPosition);
            _contentOffset = current - Map(zone, current, isLooping: true);
        }

        _wasLooping = isLooping;
        long index = (long)_readPosition;
        while (_streamWritten < index + 3 && !_isExhausted)
        {
            ProcessFrame(zone, isLooping);
        }

        if (_isExhausted && index >= _streamWritten)
        {
            left = right = 0.0;
            return false;
        }

        double fraction = _readPosition - index;
        if (index >= 1 && index + 2 < _streamWritten)
        {
            // Üblicher Fall: alle vier Werte liegen im Ring.
            int a = (int)((index - 1) & StreamMask), b = (int)(index & StreamMask), c = (int)((index + 1) & StreamMask), d = (int)((index + 2) & StreamMask);
            left = Cubic(_streamLeft[a], _streamLeft[b], _streamLeft[c], _streamLeft[d], fraction);
            right = Cubic(_streamRight[a], _streamRight[b], _streamRight[c], _streamRight[d], fraction);
        }
        else
        {
            left = Cubic(StreamAt(_streamLeft, index - 1), StreamAt(_streamLeft, index), StreamAt(_streamLeft, index + 1), StreamAt(_streamLeft, index + 2), fraction);
            right = Cubic(StreamAt(_streamRight, index - 1), StreamAt(_streamRight, index), StreamAt(_streamRight, index + 1), StreamAt(_streamRight, index + 2), fraction);
        }

        _readPosition += _increment;
        return true;
    }

    private static double Cubic(double previous, double current, double next, double afterNext, double fraction)
    {
        double linear = 0.5 * (next - previous);
        double quadratic = previous - (2.5 * current) + (2.0 * next) - (0.5 * afterNext);
        double cubic = (0.5 * (afterNext - previous)) + (1.5 * (current - next));
        return (((((cubic * fraction) + quadratic) * fraction) + linear) * fraction) + current;
    }

    private double StreamAt(float[] stream, long index) => index < 0 || index >= _streamWritten || index < _streamWritten - StreamSize ? 0.0 : stream[index & StreamMask];

    private long Map(SampleZone zone, long position, bool isLooping)
    {
        long index = position - _contentOffset;
        if (isLooping && index >= zone.LoopEndIndex)
        {
            long loopLength = Math.Max(1, zone.LoopEndIndex - zone.LoopStartIndex);
            index = zone.LoopStartIndex + ((index - zone.LoopStartIndex) % loopLength);
        }

        return index;
    }

    private float Read(SampleZone zone, float[] samples, long position, bool isLooping)
    {
        long index = Map(zone, position, isLooping);
        if (index < zone.StartIndex || index >= zone.EndIndex || index >= samples.Length)
        {
            return 0f;
        }

        double value = samples[index];
        if (isLooping && zone.LoopCrossfadeLength > 0 && index >= zone.LoopEndIndex - zone.LoopCrossfadeLength)
        {
            double fade = (double)(index - (zone.LoopEndIndex - zone.LoopCrossfadeLength)) / zone.LoopCrossfadeLength;
            long earlier = index - (zone.LoopEndIndex - zone.LoopStartIndex);
            double earlierValue = earlier >= zone.StartIndex && earlier < samples.Length ? samples[earlier] : 0.0;
            value = (value * Math.Cos(fade * Math.PI * 0.5)) + (earlierValue * Math.Sin(fade * Math.PI * 0.5));
        }

        if (zone.FadeInLength > 0 && index - zone.StartIndex < zone.FadeInLength)
        {
            value *= (double)(index - zone.StartIndex) / zone.FadeInLength;
        }

        if (!isLooping && zone.FadeOutLength > 0 && zone.EndIndex - index < zone.FadeOutLength)
        {
            value *= (double)(zone.EndIndex - index) / zone.FadeOutLength;
        }

        return (float)value;
    }

    private void ProcessFrame(SampleZone zone, bool isLooping)
    {
        long frameStart = (long)Math.Round(_analysisPosition);
        int hop = (int)Math.Max(1, frameStart - _previousFrameStart);
        float[] leftSamples = zone.Sample.Samples;
        float[] rightSamples = zone.Sample.RightSamples ?? leftSamples;
        bool isSilent = true;
        long first = frameStart - _contentOffset;
        bool isPlain = first >= zone.StartIndex + zone.FadeInLength && first + FrameSize <= zone.EndIndex - zone.FadeOutLength
            && first + FrameSize <= leftSamples.Length && (!isLooping || first + FrameSize <= zone.LoopEndIndex - zone.LoopCrossfadeLength);
        if (isPlain)
        {
            // Der ganze Rahmen liegt im Sample, ohne Blenden und Schleife: direkt kopieren.
            int offset = (int)first;
            for (int index = 0; index < FrameSize; index++)
            {
                _real[index] = leftSamples[offset + index] * _window[index];
                _imaginary[index] = rightSamples[offset + index] * _window[index];
            }

            isSilent = false;
        }
        else
        {
            for (int index = 0; index < FrameSize; index++)
            {
                float leftValue = Read(zone, leftSamples, frameStart + index, isLooping);
                float rightValue = Read(zone, rightSamples, frameStart + index, isLooping);
                isSilent &= leftValue == 0f && rightValue == 0f;
                _real[index] = leftValue * _window[index];
                _imaginary[index] = rightValue * _window[index];
            }
        }

        if (!isLooping && Map(zone, frameStart, isLooping) >= zone.EndIndex && isSilent)
        {
            _isExhausted = true;
        }

        _fft.Transform(_real, _imaginary, inverse: false);
        for (int bin = 0; bin < Bins; bin++)
        {
            int mirror = (FrameSize - bin) & (FrameSize - 1);
            float a = _real[bin], b = _imaginary[bin], c = _real[mirror], d = _imaginary[mirror];
            _left.Re[bin] = 0.5f * (a + c);
            _left.Im[bin] = 0.5f * (b - d);
            _right.Re[bin] = 0.5f * (b + d);
            _right.Im[bin] = 0.5f * (c - a);
        }

        ProcessChannel(_left, hop);
        ProcessChannel(_right, hop);
        _isFirstFrame = false;

        // Zurück: Z = Y_links + i · Y_rechts, dann reelle Teile links, imaginäre rechts.
        for (int bin = 0; bin < Bins; bin++)
        {
            float leftRe = _left.Re[bin], leftIm = _left.Im[bin], rightRe = _right.Re[bin], rightIm = _right.Im[bin];
            _real[bin] = leftRe - rightIm;
            _imaginary[bin] = leftIm + rightRe;
            if (bin > 0 && bin < Bins - 1)
            {
                _real[FrameSize - bin] = leftRe + rightIm;
                _imaginary[FrameSize - bin] = rightRe - leftIm;
            }
        }

        _fft.Transform(_real, _imaginary, inverse: true);
        for (int index = 0; index < FrameSize; index++)
        {
            float weight = _window[index] * _outputScale;
            _olaLeft[index] += _real[index] * weight;
            _olaRight[index] += _imaginary[index] * weight;
        }

        for (int index = 0; index < Hop; index++)
        {
            long streamIndex = _olaStart + index;
            if (streamIndex >= 0)
            {
                _streamLeft[streamIndex & StreamMask] = _olaLeft[index];
                _streamRight[streamIndex & StreamMask] = _olaRight[index];
                _streamWritten = streamIndex + 1;
            }
        }

        Array.Copy(_olaLeft, Hop, _olaLeft, 0, FrameSize - Hop);
        Array.Copy(_olaRight, Hop, _olaRight, 0, FrameSize - Hop);
        Array.Clear(_olaLeft, FrameSize - Hop, Hop);
        Array.Clear(_olaRight, FrameSize - Hop, Hop);
        _olaStart += Hop;
        _previousFrameStart = frameStart;
        _analysisPosition += _analysisHop;
    }

    // Phasenkopplung: Nur die Spitzen bekommen eine neue Phase, die Fächer daneben drehen sich mit ihrer Spitze mit.
    private void ProcessChannel(Channel channel, int analysisHop)
    {
        double energy = 0.0, rise = 0.0;
        float largest = 0f;
        for (int bin = 0; bin < Bins; bin++)
        {
            float magnitude = (channel.Re[bin] * channel.Re[bin]) + (channel.Im[bin] * channel.Im[bin]);
            energy += magnitude;
            rise += Math.Max(0f, magnitude - channel.PreviousMagnitude[bin]);
            channel.Magnitude[bin] = magnitude;
            largest = Math.Max(largest, magnitude);
        }

        bool isTransient = energy > 1e-12 && rise / energy > TransientThreshold;
        int peakCount = 0;
        if (!_isFirstFrame && !isTransient)
        {
            // Spitzen nur bis 70 dB unter der stärksten (Leistung 1e-7); leisere Fächer drehen mit der nächsten Spitze.
            float floor = Math.Max(1e-14f, largest * 1e-7f);
            for (int bin = 2; bin < Bins - 2; bin++)
            {
                float magnitude = channel.Magnitude[bin];
                if (magnitude > floor && magnitude > channel.Magnitude[bin - 1] && magnitude >= channel.Magnitude[bin + 1]
                    && magnitude > channel.Magnitude[bin - 2] && magnitude >= channel.Magnitude[bin + 2])
                {
                    _peaks[peakCount++] = bin;
                }
            }
        }

        if (peakCount == 0)
        {
            // Erster Rahmen, Einsatz oder Stille: Phasen neu von der Analyse übernehmen (scharfe Einsätze).
            for (int bin = 0; bin < Bins; bin++)
            {
                channel.StorePrevious(bin, channel.Re[bin], channel.Im[bin], channel.Re[bin], channel.Im[bin]);
            }

            return;
        }

        double synthesisToAnalysis = (double)Hop / analysisHop;
        int region = 0;
        for (int peakIndex = 0; peakIndex < peakCount; peakIndex++)
        {
            int peak = _peaks[peakIndex];
            double omega = 2.0 * Math.PI * peak / FrameSize;
            double phase = Math.Atan2(channel.Im[peak], channel.Re[peak]);
            double previousPhase = Math.Atan2(channel.PreviousAnalysisIm[peak], channel.PreviousAnalysisRe[peak]);
            double previousSynthesis = Math.Atan2(channel.PreviousSynthesisIm[peak], channel.PreviousSynthesisRe[peak]);
            double deviation = phase - previousPhase - (omega * analysisHop);
            deviation -= 2.0 * Math.PI * Math.Round(deviation / (2.0 * Math.PI));
            double synthesis = previousSynthesis + (((omega * analysisHop) + deviation) * synthesisToAnalysis);
            double rotation = synthesis - phase;
            float rotationRe = (float)Math.Cos(rotation), rotationIm = (float)Math.Sin(rotation);
            int regionEnd = peakIndex == peakCount - 1 ? Bins : (peak + _peaks[peakIndex + 1] + 1) / 2;
            for (int bin = region; bin < regionEnd; bin++)
            {
                float re = channel.Re[bin], im = channel.Im[bin];
                float newRe = (re * rotationRe) - (im * rotationIm);
                float newIm = (re * rotationIm) + (im * rotationRe);
                channel.StorePrevious(bin, re, im, newRe, newIm);
                channel.Re[bin] = newRe;
                channel.Im[bin] = newIm;
            }

            region = regionEnd;
        }
    }

    private sealed class Channel
    {
        public readonly float[] Re = new float[Bins];
        public readonly float[] Im = new float[Bins];
        public readonly float[] Magnitude = new float[Bins];
        public readonly float[] PreviousMagnitude = new float[Bins];
        public readonly float[] PreviousAnalysisRe = new float[Bins];
        public readonly float[] PreviousAnalysisIm = new float[Bins];
        public readonly float[] PreviousSynthesisRe = new float[Bins];
        public readonly float[] PreviousSynthesisIm = new float[Bins];

        public void Reset()
        {
            Array.Clear(PreviousMagnitude);
            Array.Clear(PreviousAnalysisRe);
            Array.Clear(PreviousAnalysisIm);
            Array.Clear(PreviousSynthesisRe);
            Array.Clear(PreviousSynthesisIm);
        }

        public void StorePrevious(int bin, float analysisRe, float analysisIm, float synthesisRe, float synthesisIm)
        {
            PreviousAnalysisRe[bin] = analysisRe;
            PreviousAnalysisIm[bin] = analysisIm;
            PreviousSynthesisRe[bin] = synthesisRe;
            PreviousSynthesisIm[bin] = synthesisIm;
            PreviousMagnitude[bin] = Magnitude[bin];
        }
    }
}
