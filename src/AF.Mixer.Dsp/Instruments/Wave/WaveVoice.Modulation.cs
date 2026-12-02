using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Oszillator-Teil der Stimme: drei Wavetable-Oszillatoren, Sub und Rauschen. Mit Warps (Phase, Form, FM, Ring, AM)
/// läuft der Teil mit doppelter Abtastrate und wird danach mit einem Halbband-Filter zurückgerechnet; FM-Quellen
/// werden vor ihren Zielen berechnet.
/// </summary>
public sealed partial class WaveVoice
{
    private const int SourceCount = 5;

    private readonly float[] _oversampledLeft = new float[ChunkSize * 2];
    private readonly float[] _oversampledRight = new float[ChunkSize * 2];
    private readonly float[][] _sourceSignals = [new float[ChunkSize * 2], new float[ChunkSize * 2], new float[ChunkSize * 2], new float[ChunkSize * 2], new float[ChunkSize * 2]];
    private readonly double[] _sourceFrequencies = new double[SourceCount];
    private readonly bool[] _isSourceNeeded = new bool[SourceCount];
    private readonly bool[] _isRendered = new bool[WaveParameters.OscillatorCount];
    private readonly HalfBandDecimator _leftDecimator = new(95, 9.0);
    private readonly HalfBandDecimator _rightDecimator = new(95, 9.0);
    private int _oversampling = 1;

    /// <summary>Überabtastung des Oszillator-Teils (1 oder 2).</summary>
    public int Oversampling => _oversampling;

    private const int DestinationsPerOscillator = (int)WaveModDestination.PitchB - (int)WaveModDestination.PitchA;

    private double OscillatorModulation(WaveModDestination firstOscillatorDestination, int oscillatorIndex)
        => _destinations[(int)firstOscillatorDestination + (oscillatorIndex * DestinationsPerOscillator)];

    private double PitchFactor(int oscillatorIndex)
    {
        double semitones = (_destinations[(int)WaveModDestination.Pitch] + OscillatorModulation(WaveModDestination.PitchA, oscillatorIndex)) * 24.0;
        return semitones == 0.0 ? 1.0 : Math.Pow(2.0, semitones / 12.0);
    }

    private double PositionModulation(int oscillatorIndex) => OscillatorModulation(WaveModDestination.PositionA, oscillatorIndex);

    private double LevelOffset(int oscillatorIndex) => OscillatorModulation(WaveModDestination.LevelA, oscillatorIndex);

    private double WarpModulation(int oscillatorIndex, int slot)
        => OscillatorModulation(slot == 0 ? WaveModDestination.Warp1A : WaveModDestination.Warp2A, oscillatorIndex);

    private double AmplitudeModulation() => Math.Max(0.0, 1.0 + _destinations[(int)WaveModDestination.Volume]);

    /// <summary>Doppelte Abtastrate, sobald ein Oszillator einen Phasen-, Form- oder Kopplungs-Warp hat.</summary>
    internal static int OversamplingFor(WaveParameters parameters)
    {
        foreach (WaveOscillatorSettings oscillator in parameters.Oscillators)
        {
            foreach (WaveWarpSettings warp in oscillator.Warps)
            {
                WaveWarpGroup group = WaveWarpSettings.GroupOf(warp.Type);
                if (group is WaveWarpGroup.Phase or WaveWarpGroup.Form or WaveWarpGroup.Between)
                {
                    return 2;
                }
            }
        }

        return 1;
    }

    private void UpdateOversampling(WaveParameters parameters)
    {
        int oversampling = OversamplingFor(parameters);
        if (oversampling != _oversampling)
        {
            _oversampling = oversampling;
            _leftDecimator.Reset();
            _rightDecimator.Reset();
        }
    }

    private void RenderSources(WaveParameters parameters, Span<float> left, Span<float> right, double note, double baseFrequency, int count)
    {
        int oversampling = _oversampling;
        double rate = _sampleRate * oversampling;
        int length = count * oversampling;
        Span<float> mixLeft = oversampling == 1 ? left : _oversampledLeft.AsSpan(0, length);
        Span<float> mixRight = oversampling == 1 ? right : _oversampledRight.AsSpan(0, length);
        if (oversampling > 1)
        {
            mixLeft.Clear();
            mixRight.Clear();
        }

        // Welche Signale dienen anderen Oszillatoren als Quelle (FM, Ring, AM)?
        Array.Clear(_isSourceNeeded);
        for (int index = 0; index < WaveParameters.OscillatorCount; index++)
        {
            WaveOscillatorSettings settings = parameters.Oscillators[index];
            if (!settings.IsEnabled)
            {
                continue;
            }

            foreach (WaveWarpSettings warp in settings.Warps)
            {
                if (WaveWarpSettings.GroupOf(warp.Type) == WaveWarpGroup.Between && (int)warp.Source != index)
                {
                    _isSourceNeeded[(int)warp.Source] = true;
                }
            }
        }

        RenderSub(parameters.Sub, mixLeft, mixRight, baseFrequency, rate, length);
        RenderNoise(parameters.Noise, mixLeft, mixRight, length);

        for (int index = 0; index < WaveParameters.OscillatorCount; index++)
        {
            WaveOscillatorSettings settings = parameters.Oscillators[index];
            _sourceFrequencies[index] = WaveVoice.OscillatorFrequency(settings, note, baseFrequency) * PitchFactor(index);
            _isRendered[index] = false;
        }

        // Quellen vor ihren Zielen; bei Kreisen gilt der vorige Abschnitt der Quelle.
        for (int pass = 0; pass < WaveParameters.OscillatorCount; pass++)
        {
            for (int index = 0; index < WaveParameters.OscillatorCount; index++)
            {
                if (_isRendered[index] || (pass < WaveParameters.OscillatorCount - 1 && !SourcesReady(parameters.Oscillators[index], index)))
                {
                    continue;
                }

                RenderOscillatorAt(index, parameters, mixLeft, mixRight, rate, length);
                _isRendered[index] = true;
            }
        }

        if (oversampling > 1)
        {
            for (int index = 0; index < count; index++)
            {
                left[index] += (float)_leftDecimator.Process(mixLeft[2 * index], mixLeft[(2 * index) + 1]);
                right[index] += (float)_rightDecimator.Process(mixRight[2 * index], mixRight[(2 * index) + 1]);
            }
        }
    }

    private bool SourcesReady(WaveOscillatorSettings settings, int index)
    {
        foreach (WaveWarpSettings warp in settings.Warps)
        {
            int source = (int)warp.Source;
            if (WaveWarpSettings.GroupOf(warp.Type) == WaveWarpGroup.Between && source < WaveParameters.OscillatorCount && source != index && !_isRendered[source])
            {
                return false;
            }
        }

        return true;
    }

    private void RenderOscillatorAt(int index, WaveParameters parameters, Span<float> mixLeft, Span<float> mixRight, double rate, int length)
    {
        WaveOscillatorSettings settings = parameters.Oscillators[index];
        Wavetable? table = _owner.TableOf(index);
        double frequency = _sourceFrequencies[index];
        bool isNeeded = _isSourceNeeded[index];
        if (table is null || (!settings.IsEnabled && !isNeeded))
        {
            _oscillators[index].AdvancePhases(frequency, rate, length);
            return;
        }

        _oscillators[index].Configure(settings, parameters.WidthScale, OscillatorModulation(WaveModDestination.PanA, index), OscillatorModulation(WaveModDestination.DetuneA, index) * 100.0);
        double target = Math.Clamp(settings.Position + parameters.PositionOffset + PositionModulation(index), 0.0, 1.0);
        double start = _hasPosition[index] ? _positions[index] : target;
        _positions[index] = target;
        _hasPosition[index] = true;

        WaveWarpSettings warp1 = settings.Warps[0];
        WaveWarpSettings warp2 = settings.Warps[1];
        WaveRenderRequest request = new()
        {
            Table = table,
            Left = settings.IsEnabled ? mixLeft : [],
            Right = settings.IsEnabled ? mixRight : [],
            Mono = isNeeded ? _sourceSignals[index].AsSpan(0, length) : [],
            Count = length,
            Frequency = frequency,
            SampleRate = rate,
            PositionStart = start,
            PositionEnd = target,
            PositionSpread = settings.UnisonPositionSpread,
            IsStepped = settings.IsStepped,
            Level = (float)Math.Clamp(settings.Level + LevelOffset(index), 0.0, 1.0),
            Character = settings.Character,
            Warp1 = warp1.Type,
            Amount1 = Math.Clamp(warp1.Amount + WarpModulation(index, 0), 0.0, 1.0),
            Modulator1 = SourceSignal(warp1, index, length),
            ModulatorFrequency1 = SourceFrequency(warp1),
            Warp2 = warp2.Type,
            Amount2 = Math.Clamp(warp2.Amount + WarpModulation(index, 1), 0.0, 1.0),
            Modulator2 = SourceSignal(warp2, index, length),
            ModulatorFrequency2 = SourceFrequency(warp2),
            WarpSpread = settings.UnisonWarpSpread,
            Oversampling = _oversampling,
        };
        _oscillators[index].Render(ref request);
    }

    private ReadOnlySpan<float> SourceSignal(WaveWarpSettings warp, int index, int length)
        => WaveWarpSettings.GroupOf(warp.Type) == WaveWarpGroup.Between && (int)warp.Source != index
            ? _sourceSignals[(int)warp.Source].AsSpan(0, length)
            : [];

    private double SourceFrequency(WaveWarpSettings warp) => warp.Source switch
    {
        WaveModulatorSource.Noise => _sampleRate * 0.25,
        _ => _sourceFrequencies[(int)warp.Source],
    };

    private void RenderSub(WaveSubSettings sub, Span<float> mixLeft, Span<float> mixRight, double baseFrequency, double rate, int length)
    {
        bool isAudible = sub.IsEnabled && sub.Level > 0.0;
        bool isNeeded = _isSourceNeeded[(int)WaveModulatorSource.Sub];
        double frequency = baseFrequency / (1 << sub.OctavesDown);
        _sourceFrequencies[(int)WaveModulatorSource.Sub] = frequency;
        if (!isAudible && !isNeeded)
        {
            return;
        }

        _sub.IsSine = sub.Shape == WaveSubShape.Sine;
        _sub.Shape = sub.Shape == WaveSubShape.Square ? 3.0 : 0.0;
        double increment = frequency / rate;
        (float gainLeft, float gainRight) = PanGains(sub.Pan, isAudible ? Math.Clamp(sub.Level + _destinations[(int)WaveModDestination.SubLevel], 0.0, 1.0) : 0.0);
        Span<float> signal = _sourceSignals[(int)WaveModulatorSource.Sub].AsSpan(0, length);
        for (int index = 0; index < length; index++)
        {
            float value = (float)_sub.Next(increment);
            signal[index] = value;
            mixLeft[index] += value * gainLeft;
            mixRight[index] += value * gainRight;
        }
    }

    private void RenderNoise(WaveNoiseSettings noise, Span<float> mixLeft, Span<float> mixRight, int length)
    {
        bool isAudible = noise.IsEnabled && noise.Level > 0.0;
        if (!isAudible && !_isSourceNeeded[(int)WaveModulatorSource.Noise])
        {
            return;
        }

        _noise.Color = noise.Color;
        (float gainLeft, float gainRight) = PanGains(noise.Pan, isAudible ? Math.Clamp(noise.Level + _destinations[(int)WaveModDestination.NoiseLevel], 0.0, 1.0) : 0.0);
        Span<float> signal = _sourceSignals[(int)WaveModulatorSource.Noise].AsSpan(0, length);
        for (int index = 0; index < length; index++)
        {
            float value = (float)_noise.Next();
            signal[index] = value;
            mixLeft[index] += value * gainLeft;
            mixRight[index] += value * gainRight;
        }
    }
}
