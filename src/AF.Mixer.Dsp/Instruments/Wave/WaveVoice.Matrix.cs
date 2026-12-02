using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Modulation und Filter der Stimme: Hüllkurven 2–4, LFOs, Schritt-Modulator und die Matrix (je Abschnitt von 32
/// Samples ausgewertet), danach zwei Filter seriell, parallel oder als Stereo-Paar.
/// </summary>
public sealed partial class WaveVoice
{
    private const int SourceSlots = (int)WaveModSource.PadAngle + 1;
    internal const int DestinationSlots = (int)WaveModDestination.FxReverb + 1;

    private readonly MonoEnvelope[] _modulationEnvelopes = [new(), new(), new()];
    private readonly EnvelopeSettings[] _scaledModulationEnvelopes = [new(), new(), new()];
    private readonly WaveLfoRuntime[] _lfos;
    private readonly WaveStepRuntime _steps = new();
    private readonly WaveFilterUnit[] _filters = [new(), new()];
    private readonly double[] _sources = new double[SourceSlots];
    private readonly double[] _destinations = new double[DestinationSlots];
    private readonly double[] _cutoffs = new double[2];
    private readonly bool[] _hasCutoff = new bool[2];
    private readonly float[] _parallelLeft = new float[ChunkSize];
    private readonly float[] _parallelRight = new float[ChunkSize];
    private double _noteRandom;
    private float _releaseVelocity = 0.5f;
    private int _chunkIndex;
    private double _ampPan;
    private double _tiltLeft;
    private double _tiltRight;

    /// <summary>Summe der Modulation eines Ziels im letzten Abschnitt (für Anzeige und Tests).</summary>
    public double ModulationOf(WaveModDestination destination) => _destinations[(int)destination];

    /// <summary>Wert einer Quelle im letzten Abschnitt (für Anzeige und Tests).</summary>
    public double SourceValue(WaveModSource source) => _sources[(int)source];

    partial void PrepareMore(double sampleRate)
    {
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Prepare(sampleRate);
        }

        foreach (WaveFilterUnit filter in _filters)
        {
            filter.Prepare(sampleRate);
        }
    }

    partial void StartMore(WaveParameters parameters, int noteNumber, bool isStolen)
    {
        _noteRandom = (WaveOscillator.NextUnit(ref _randomState) * 2.0) - 1.0;
        _releaseVelocity = 0.5f;
        for (int index = 0; index < WaveParameters.LfoCount; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            if (lfo.IsPerVoice && lfo.IsRetriggered)
            {
                _lfos[index].Restart(lfo.Phase);
            }
        }

        _steps.Restart();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Trigger();
        }

        if (!isStolen)
        {
            foreach (WaveFilterUnit filter in _filters)
            {
                filter.Reset();
            }

            _hasCutoff[0] = false;
            _hasCutoff[1] = false;
        }
    }

    partial void ReleaseMore()
    {
        _releaseVelocity = _owner.ReleaseVelocityOf(NoteNumber);
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.ReleaseNote();
        }
    }

    partial void SilenceMore()
    {
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Reset();
        }

        foreach (WaveFilterUnit filter in _filters)
        {
            filter.Reset();
        }

        _hasCutoff[0] = false;
        _hasCutoff[1] = false;
        _tiltLeft = 0.0;
        _tiltRight = 0.0;
    }

    partial void ConfigureMoreEnvelopes(WaveParameters parameters)
    {
        for (int index = 0; index < _modulationEnvelopes.Length; index++)
        {
            EnvelopeSettings settings = parameters.Envelopes[index + 1];
            CopyEnvelope(settings, _scaledModulationEnvelopes[index], parameters.ReleaseScale);
            _modulationEnvelopes[index].Configure(_scaledModulationEnvelopes[index], KeyTimeScale(settings) * TempoTimeScale(parameters, index + 1), releaseFollowsDecay: false);
        }
    }

    internal double TempoTimeScale(WaveParameters parameters, int envelopeIndex)
        => parameters.EnvelopeTempoSync[envelopeIndex] ? 120.0 / Math.Max(20.0, _owner.Tempo) : 1.0;

    partial void BeginModulation(WaveParameters parameters, int count)
    {
        double seconds = count / _sampleRate;
        double[] sources = _sources;

        // Hüllkurven (1 = Lautstärke, Wert am Abschnittsanfang; 2–4 laufen hier mit, wenn sie gebraucht werden).
        WaveModulationUsage? usage = parameters.Usage;
        sources[(int)WaveModSource.Envelope1] = _amplitudeEnvelope.CurrentLevel;
        for (int index = 0; index < _modulationEnvelopes.Length; index++)
        {
            if (usage is not null && !usage.Sources[(int)WaveModSource.Envelope2 + index])
            {
                continue;
            }

            MonoEnvelope envelope = _modulationEnvelopes[index];
            double value = 0.0;
            for (int sample = 0; sample < count; sample++)
            {
                value = envelope.NextSample();
            }

            sources[(int)WaveModSource.Envelope2 + index] = value;
        }

        // LFOs und Schritte: je Stimme oder gemeinsam (vom Instrument je Abschnitt vorausberechnet).
        double motion = parameters.MotionScale;
        for (int index = 0; index < WaveParameters.LfoCount; index++)
        {
            if (usage is not null && !usage.Sources[(int)WaveModSource.Lfo1 + index])
            {
                continue;
            }

            WaveLfoSettings lfo = parameters.Lfos[index];
            double value = lfo.IsPerVoice
                ? _lfos[index].Advance(lfo, _owner.LfoRate(lfo, _destinations[(int)WaveModDestination.Lfo1Rate + index]), seconds)
                : _owner.GlobalLfoValue(index, _chunkIndex);
            sources[(int)WaveModSource.Lfo1 + index] = value * motion;
        }

        WaveStepModulatorSettings stepSettings = parameters.StepModulator;
        if (usage is null || usage.Sources[(int)WaveModSource.StepModulator])
        {
            double stepValue = stepSettings.IsPerVoice
                ? _steps.Advance(stepSettings, 1.0 / (WaveSync.Beats(stepSettings.Division) * 60.0 / _owner.Tempo), seconds)
                : _owner.GlobalStepValue(_chunkIndex);
            sources[(int)WaveModSource.StepModulator] = stepValue * motion;
        }

        sources[(int)WaveModSource.PadX] = parameters.PadX;
        sources[(int)WaveModSource.PadY] = parameters.PadY;
        sources[(int)WaveModSource.PadZ] = parameters.PadZ;
        for (int index = 0; index < WaveParameters.MacroCount; index++)
        {
            sources[(int)WaveModSource.Macro1 + index] = parameters.MacroValues[index];
        }

        sources[(int)WaveModSource.Velocity] = _velocity;
        sources[(int)WaveModSource.ReleaseVelocity] = _releaseVelocity;
        sources[(int)WaveModSource.KeyTrack] = Math.Clamp((_targetNote - 60.0) / 60.0, -1.0, 1.0);
        sources[(int)WaveModSource.Aftertouch] = _owner.PressureOf(this);
        sources[(int)WaveModSource.Slide] = _owner.SlideOf(this);
        sources[(int)WaveModSource.RandomPerNote] = _noteRandom;
        sources[(int)WaveModSource.ModWheel] = _owner.ModWheel;
        sources[(int)WaveModSource.PitchWheel] = _owner.PitchWheel;
        double padX = parameters.PadX - 0.5;
        double padY = parameters.PadY - 0.5;
        sources[(int)WaveModSource.PadDistance] = Math.Min(1.0, Math.Sqrt((padX * padX) + (padY * padY)) / Math.Sqrt(0.5));
        double angle = Math.Atan2(padY, padX) / (2.0 * Math.PI);
        sources[(int)WaveModSource.PadAngle] = angle < 0.0 ? angle + 1.0 : angle;

        // Matrix: Summe je Ziel (nur die aktiven Plätze).
        Array.Clear(_destinations);
        WaveModulationSlot[] matrix = parameters.Matrix;
        int slotCount = usage?.Slots.Length ?? matrix.Length;
        for (int position = 0; position < slotCount; position++)
        {
            WaveModulationSlot slot = matrix[usage?.Slots[position] ?? position];
            if (!slot.IsActive)
            {
                continue;
            }

            double value = Shape(sources[(int)slot.Source], slot.Curve) * slot.Amount;
            if (slot.Via != WaveModSource.None)
            {
                value *= sources[(int)slot.Via];
            }

            _destinations[(int)slot.Destination] += value;
        }
    }

    partial void EndModulation(int count) => _chunkIndex++;

    partial void ProcessVoice(WaveParameters parameters, Span<float> left, Span<float> right)
    {
        WaveFilterSettings first = parameters.Filters[0];
        WaveFilterSettings second = parameters.Filters[1];

        // Mono-Stimme (links = rechts): die Filter rechnen nur links, rechts wird danach kopiert.
        bool isMono = parameters.Usage is { IsStereo: false } && (first.IsEnabled || second.IsEnabled) && parameters.FilterRouting != WaveFilterRouting.Stereo;
        Span<float> filteredRight = isMono ? [] : right;
        switch (parameters.FilterRouting)
        {
            case WaveFilterRouting.Parallel when first.IsEnabled && second.IsEnabled:
            {
                Span<float> copyLeft = _parallelLeft.AsSpan(0, left.Length);
                Span<float> copyRight = _parallelRight.AsSpan(0, right.Length);
                left.CopyTo(copyLeft);
                right.CopyTo(copyRight);
                RunFilter(0, parameters, left, filteredRight);
                RunFilter(1, parameters, copyLeft, isMono ? [] : copyRight);
                for (int index = 0; index < left.Length; index++)
                {
                    left[index] = (left[index] + copyLeft[index]) * 0.7f;
                    right[index] = (right[index] + copyRight[index]) * 0.7f;
                }

                break;
            }

            case WaveFilterRouting.Stereo:
                if (first.IsEnabled)
                {
                    RunFilter(0, parameters, left, []);
                }

                if (second.IsEnabled)
                {
                    RunFilter(1, parameters, [], right);
                }
                else if (first.IsEnabled)
                {
                    // Ohne zweites Filter folgt der rechte Kanal dem ersten.
                    RunFilter(1, parameters, [], right, settingsOverride: first);
                }

                break;
            default:
                if (first.IsEnabled)
                {
                    RunFilter(0, parameters, left, filteredRight);
                }

                if (second.IsEnabled)
                {
                    RunFilter(1, parameters, left, filteredRight);
                }

                break;
        }

        if (isMono)
        {
            left.CopyTo(right);
        }

        // Ohne Filter wirkt der Helligkeits-Makro als sanfte Klangneigung (dunkler: Tiefpass, heller: Höhenanhebung).
        if (!first.IsEnabled && !second.IsEnabled && parameters.BrightnessOffset != 0.0)
        {
            ApplyTilt(parameters.BrightnessOffset, left, right);
        }

        // Panorama-Modulation des Verstärkers (gleichbleibende Leistung).
        _ampPan = Math.Clamp(_destinations[(int)WaveModDestination.Pan], -1.0, 1.0);
        if (_ampPan != 0.0)
        {
            double angle = (_ampPan + 1.0) * Math.PI / 4.0;
            float leftGain = (float)(Math.Cos(angle) * Math.Sqrt(2.0));
            float rightGain = (float)(Math.Sin(angle) * Math.Sqrt(2.0));
            for (int index = 0; index < left.Length; index++)
            {
                left[index] *= leftGain;
                right[index] *= rightGain;
            }
        }
    }

    private void ApplyTilt(double brightness, Span<float> left, Span<float> right)
    {
        double amount = Math.Clamp(brightness, -1.0, 1.0);
        double cutoff = amount < 0.0 ? 20_000.0 * Math.Pow(2.0, 8.0 * amount) : 1_500.0;
        double coefficient = 1.0 - Math.Exp(-2.0 * Math.PI * Math.Min(cutoff, _sampleRate * 0.45) / _sampleRate);
        double boost = amount > 0.0 ? 1.5 * amount : 0.0;
        for (int index = 0; index < left.Length; index++)
        {
            _tiltLeft += (left[index] - _tiltLeft) * coefficient;
            _tiltRight += (right[index] - _tiltRight) * coefficient;
            if (amount < 0.0)
            {
                left[index] = (float)_tiltLeft;
                right[index] = (float)_tiltRight;
            }
            else
            {
                left[index] += (float)((left[index] - _tiltLeft) * boost);
                right[index] += (float)((right[index] - _tiltRight) * boost);
            }
        }

        _tiltLeft = AudioMath.FlushTiny(_tiltLeft);
        _tiltRight = AudioMath.FlushTiny(_tiltRight);
    }

    private void RunFilter(int slot, WaveParameters parameters, Span<float> left, Span<float> right, WaveFilterSettings? settingsOverride = null)
    {
        WaveFilterSettings settings = settingsOverride ?? parameters.Filters[slot];
        int destinationOffset = slot == 0 ? 0 : (int)WaveModDestination.Filter2Cutoff - (int)WaveModDestination.Filter1Cutoff;
        double cutoffModulation = _destinations[(int)WaveModDestination.Filter1Cutoff + destinationOffset];
        double resonance = Math.Clamp(settings.Resonance + _destinations[(int)WaveModDestination.Filter1Resonance + destinationOffset], 0.0, 1.0);
        double drive = Math.Clamp(settings.Drive * Math.Pow(2.0, 3.0 * _destinations[(int)WaveModDestination.Filter1Drive + destinationOffset]), 1.0, 16.0);
        double morph = Math.Clamp(settings.Morph + (3.0 * _destinations[(int)WaveModDestination.Filter1Morph + destinationOffset]), 0.0, 3.0);
        double mix = Math.Clamp(settings.Mix + _destinations[(int)WaveModDestination.Filter1Mix + destinationOffset], 0.0, 1.0);

        double envelope = _sources[(int)WaveModSource.Envelope1 + Math.Clamp(settings.EnvelopeIndex, 0, WaveParameters.EnvelopeCount - 1)];
        double octaves = Math.Log2(settings.CutoffHz)
            + (settings.KeyTracking * (_currentNote - 60.0) / 12.0)
            + (settings.EnvelopeOctaves * envelope)
            + (settings.VelocityOctaves * (_velocity - 0.5) * 2.0)
            + (parameters.BrightnessOffset * 4.0)
            + (cutoffModulation * 6.0);
        double cutoff = Math.Clamp(Math.Pow(2.0, octaves), 16.0, 20_000.0);
        double start = _hasCutoff[slot] ? _cutoffs[slot] : cutoff;
        _cutoffs[slot] = cutoff;
        _hasCutoff[slot] = true;
        _filters[slot].Process(left, right, settings.Type, start, cutoff, resonance, drive, morph, mix);
    }

    private static double Shape(double value, WaveModCurve curve)
    {
        double magnitude = Math.Abs(value);
        return curve switch
        {
            WaveModCurve.Exponential => Math.Sign(value) * magnitude * magnitude,
            WaveModCurve.Logarithmic => Math.Sign(value) * Math.Sqrt(magnitude),
            WaveModCurve.SCurve => Math.Sign(value) * Math.Clamp(magnitude * magnitude * (3.0 - (2.0 * Math.Min(magnitude, 1.0))), 0.0, 1.0),
            _ => value,
        };
    }
}
