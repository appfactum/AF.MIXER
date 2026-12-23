using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Swarm;

// Klang: Oszillatoren, Filter der Schichten, Sättigung, Tiefbass, Luft, Einschlag, Echo, Hall und Summe.
public sealed partial class SwarmSynthesizer
{
    private const double MixHeadroom = 0.42;
    private const double MaximumDriveGain = 90.0;
    private const double TypicalMixLevel = 0.06;
    private const double CompressorThreshold = -16.0;
    private const double CompressorRatio = 3.5;
    private const double CompressorMakeUpDecibels = 5.0;

    private readonly LayerSound[] _layers = [new(), new(), new()];
    private readonly SwarmSaturator _leftSaturator = new();
    private readonly SwarmSaturator _rightSaturator = new();
    private readonly ReverbEffect _reverb = new();
    private readonly SwarmEcho _echo = new();
    private readonly BiquadFilter _leftLowCut = new();
    private readonly BiquadFilter _rightLowCut = new();
    private readonly float[] _mixLeft = new float[ControlFrames];
    private readonly float[] _mixRight = new float[ControlFrames];
    private readonly float[] _reverbLeft = new float[ControlFrames];
    private readonly float[] _reverbRight = new float[ControlFrames];
    private readonly float[] _echoInput = new float[ControlFrames];
    private readonly float[] _echoLeft = new float[ControlFrames];
    private readonly float[] _echoRight = new float[ControlFrames];
    private readonly float[] _airLeft = new float[ControlFrames];
    private readonly float[] _airRight = new float[ControlFrames];
    private readonly float[] _airBandLeft = new float[ControlFrames];
    private readonly float[] _airBandRight = new float[ControlFrames];
    private SwarmFilter _airFilter;
    private uint _noiseState = 0x9E3779B9;
    private double _subPhase;
    private double _subHertz = 55.0;
    private double _subGain;
    private double _airGain;
    private double _preGain;
    private double _postGain;
    private double _reverbSend;
    private double _echoSend;
    private double _compressorLevel;
    private double _compressorGain = 1.0;
    private double _outputGain;
    private double _impactSeconds = double.PositiveInfinity;
    private double _impactStrength;
    private double _impactPhase;
    private double _impactNoiseLeft;
    private double _impactNoiseRight;
    private double _quietSeconds;
    private bool _isIdle = true;

    private void prepareSound()
    {
        _reverb.Prepare(_sampleRate, ControlFrames);
        _reverb.SetParameter("size", 92.0);
        _reverb.SetParameter("damping", 32.0);
        _reverb.SetParameter("preDelay", 18.0);
        _reverb.SetParameter("lowCut", 170.0);
        _reverb.SetParameter("width", 100.0);
        _reverb.SetParameter("mix", 100.0);
        _reverb.SetParameter("decay", _parameters.ReverbSeconds);
        _echo.Prepare(_sampleRate);
        _leftLowCut.Configure(BiquadFilterType.HighPass, 26.0, 0.7, _sampleRate);
        _rightLowCut.Configure(BiquadFilterType.HighPass, 26.0, 0.7, _sampleRate);
        for (int layerIndex = 0; layerIndex < _layers.Length; layerIndex++)
        {
            _layers[layerIndex].Prepare(layerIndex, _sampleRate);
        }
    }

    private void resetSound()
    {
        silence();
        _noiseState = 0x9E3779B9;
        _subPhase = 0.0;
        for (int layerIndex = 0; layerIndex < _layers.Length; layerIndex++)
        {
            _layers[layerIndex].Table = null;
        }
    }

    // Alles sofort still (Stopp): Hall, Echo und Filter leeren.
    private void silence()
    {
        _envelope = 0.0;
        _reverb.RequestReset();
        _echo.Reset();
        _leftSaturator.Reset();
        _rightSaturator.Reset();
        _leftLowCut.Reset();
        _rightLowCut.Reset();
        _airFilter.Reset();
        _impactSeconds = double.PositiveInfinity;
        _subGain = 0.0;
        _airGain = 0.0;
        _compressorLevel = 0.0;
        _compressorGain = AudioMath.DecibelsToGain(CompressorMakeUpDecibels);
        _outputGain = outputGain();
        _quietSeconds = 0.0;
        _isIdle = true;
        foreach (LayerSound layer in _layers)
        {
            layer.Reset();
        }

        foreach (Voice voice in _voices)
        {
            voice.LeftGain = voice.RightGain = voice.TargetLeft = voice.TargetRight = 0f;
        }
    }

    private double outputGain() => _parameters.Volume * _parameters.Volume * 1.5625 * AudioMath.DecibelsToGain(_parameters.OutputTrimDecibels);

    private void renderSound(Span<float> left, Span<float> right, double elapsedSeconds)
    {
        int frames = left.Length;
        SwarmParameters parameters = _parameters;
        double tension = _tension.Value;
        double size = _size.Value;
        double light = _light.Value;
        double drive = _drive.Value;
        double pulse = _pulse.Value;
        double glide = 1.0 - Math.Exp(-elapsedSeconds / 0.05);

        Span<float> mixLeft = _mixLeft.AsSpan(0, frames);
        Span<float> mixRight = _mixRight.AsSpan(0, frames);
        Span<float> reverbLeft = _reverbLeft.AsSpan(0, frames);
        Span<float> reverbRight = _reverbRight.AsSpan(0, frames);
        Span<float> echoInput = _echoInput.AsSpan(0, frames);
        mixLeft.Clear();
        mixRight.Clear();
        reverbLeft.Clear();
        reverbRight.Clear();
        echoInput.Clear();

        // ---- Schichten ----
        double baseHertz = 190.0 * Math.Pow(2.0, light * 6.7) * (1.0 + (tension * 0.6));
        for (int layerIndex = 0; layerIndex < _layers.Length; layerIndex++)
        {
            LayerSound layer = _layers[layerIndex];
            renderVoices(layerIndex, layer, parameters, frames, elapsedSeconds);
            SwarmSource source = layer.Source;

            // Blech strahlt nach der Ankunft auf.
            double bloom = source == SwarmSource.Brass ? 0.75 + (0.35 * Math.Sin(Math.Clamp((_seconds - _arrivalSeconds) * 2.0, 0.0, Math.PI / 2.0))) : 1.0;
            double cutoff = Math.Clamp(baseHertz * bloom * (layerIndex == 0 ? 0.55 : layerIndex == 1 ? 1.1 : 2.8), 90.0, 18_000.0);
            double resonance = AudioMath.DecibelsToGain(0.8 + (5.0 * tension * tension) + (source == SwarmSource.Brass ? 1.4 : 0.0));
            layer.Shape(frames, cutoff, resonance, _seconds, layerIndex, glide, mixLeft, mixRight, reverbLeft, reverbRight, layerIndex == 2 ? echoInput : default);
        }

        // ---- Druck ----
        // Bis 39 dB Antrieb; die Nachverstärkung gleicht die Lautheit bis auf einen kleinen Schub aus.
        double targetPreGain = Math.Pow(MaximumDriveGain, drive);
        double drivenLevel = targetPreGain * TypicalMixLevel / 0.8;
        double targetPostGain = (1.1 + (0.5 * drive)) * Math.Sqrt(1.0 + (drivenLevel * drivenLevel)) / targetPreGain;
        if (_preGain == 0.0)
        {
            _preGain = targetPreGain;
            _postGain = targetPostGain;
        }

        double preStep = (targetPreGain - _preGain) * glide / frames;
        double postStep = (targetPostGain - _postGain) * glide / frames;

        // ---- Tiefbass, Luft und Einschlag ----
        double wantedSub = 0.085 * parameters.Layers[0].Level * (0.3 + (0.7 * size)) * (1.0 - (0.6 * tension)) * _envelope * (1.0 - (0.5 * pulse));
        double subStep = (wantedSub - _subGain) * glide / frames;
        _subHertz += (AudioMath.NoteNumberToFrequency(_subPitch + _pitchBend) - _subHertz) * glide;
        double wantedAir = parameters.Air * (0.012 + (0.10 * tension * tension)) * _envelope;
        double airStep = (wantedAir - _airGain) * glide / frames;
        Span<float> airLeft = _airLeft.AsSpan(0, frames);
        Span<float> airRight = _airRight.AsSpan(0, frames);
        Span<float> airBandLeft = _airBandLeft.AsSpan(0, frames);
        Span<float> airBandRight = _airBandRight.AsSpan(0, frames);
        for (int frame = 0; frame < frames; frame++)
        {
            airLeft[frame] = nextNoise();
            airRight[frame] = nextNoise();
        }

        airBandLeft.Clear();
        airBandRight.Clear();
        _airFilter.Configure(Math.Min(16_000.0, 260.0 * Math.Pow(2.0, (light * 3.0) + (tension * 2.6) + (0.5 * SineTable.Lookup(_seconds * 0.4 / Math.Tau)))), 1.1, _sampleRate);
        _airFilter.AddBandPass(airLeft, airRight, airBandLeft, airBandRight, 1f);

        if (_beat >= _impactBeat)
        {
            _impactBeat = double.PositiveInfinity;
            _impactSeconds = 0.0;
            _impactStrength = parameters.Impact * (0.4 + (0.6 * _velocity));
            _impactPhase = 0.0;
        }

        // ---- Raum ----
        double wantedReverb = parameters.Reverb * (0.3 + (0.9 * size)) * (1.0 - (0.55 * pulse));
        double reverbStep = (wantedReverb - _reverbSend) * glide / frames;
        double wantedEcho = parameters.Echo * 0.9 * size;
        double echoStep = (wantedEcho - _echoSend) * glide / frames;
        Span<float> echoLeft = _echoLeft.AsSpan(0, frames);
        Span<float> echoRight = _echoRight.AsSpan(0, frames);
        for (int frame = 0; frame < frames; frame++)
        {
            _echoSend += echoStep;
            echoInput[frame] *= (float)_echoSend;
        }

        _echo.Process(echoInput, echoLeft, echoRight, _sampleRate / _beatsPerSecond);

        double subIncrement = _subHertz / _sampleRate;
        for (int frame = 0; frame < frames; frame++)
        {
            _preGain += preStep;
            _postGain += postStep;
            _subGain += subStep;
            _airGain += airStep;
            _reverbSend += reverbStep;
            _subPhase += subIncrement;
            _subPhase -= _subPhase >= 1.0 ? 1.0 : 0.0;
            double sub = SineTable.Lookup(_subPhase) * _subGain;
            double airSampleLeft = airBandLeft[frame] * _airGain;
            double airSampleRight = airBandRight[frame] * _airGain;
            double saturatedLeft = _leftSaturator.Process(mixLeft[frame] * _preGain) * _postGain;
            double saturatedRight = _rightSaturator.Process(mixRight[frame] * _preGain) * _postGain;
            double impactLeft = 0.0;
            double impactRight = 0.0;
            if (_impactSeconds < 1.8)
            {
                nextImpact(out impactLeft, out impactRight, out double impactNoiseLeft, out double impactNoiseRight);
                reverbLeft[frame] += (float)impactNoiseLeft;
                reverbRight[frame] += (float)impactNoiseRight;
            }

            mixLeft[frame] = (float)(saturatedLeft + sub + airSampleLeft + impactLeft + echoLeft[frame]);
            mixRight[frame] = (float)(saturatedRight + sub + airSampleRight + impactRight + echoRight[frame]);
            reverbLeft[frame] = (float)((reverbLeft[frame] + airSampleLeft + (echoLeft[frame] * 0.4)) * _reverbSend);
            reverbRight[frame] = (float)((reverbRight[frame] + airSampleRight + (echoRight[frame] * 0.4)) * _reverbSend);
        }

        _reverb.SetParameter("decay", parameters.ReverbSeconds);
        _reverb.Process(reverbLeft, reverbRight, new EffectTiming(_sampleRate, _sampleRate / _beatsPerSecond, 0, false));
        finish(left, right, mixLeft, mixRight, reverbLeft, reverbRight, elapsedSeconds, glide);
    }

    // Summe: Hall dazu, Kompressor (stereo gekoppelt), Tiefsperre, weiche Grenze, Lautstärke, Ruhe erkennen.
    private void finish(Span<float> left, Span<float> right, ReadOnlySpan<float> mixLeft, ReadOnlySpan<float> mixRight, ReadOnlySpan<float> reverbLeft, ReadOnlySpan<float> reverbRight, double elapsedSeconds, double glide)
    {
        int frames = left.Length;
        double attack = 1.0 - Math.Exp(-1.0 / (0.012 * _sampleRate));
        double release = 1.0 - Math.Exp(-1.0 / (0.22 * _sampleRate));
        for (int frame = 0; frame < frames; frame++)
        {
            float sampleLeft = mixLeft[frame] + (reverbLeft[frame] * 1.4f);
            float sampleRight = mixRight[frame] + (reverbRight[frame] * 1.4f);
            left[frame] = sampleLeft;
            right[frame] = sampleRight;
            double magnitude = Math.Max(Math.Abs(sampleLeft), Math.Abs(sampleRight));
            _compressorLevel += (magnitude - _compressorLevel) * (magnitude > _compressorLevel ? attack : release);
        }

        double levelDecibels = AudioMath.GainToDecibels(Math.Max(1e-6, _compressorLevel));
        double over = levelDecibels - CompressorThreshold;
        double reduction = over <= -6.0 ? 0.0
            : over < 6.0 ? (over + 6.0) * (over + 6.0) / 24.0 * (1.0 - (1.0 / CompressorRatio))
            : over * (1.0 - (1.0 / CompressorRatio));
        double wantedGain = AudioMath.DecibelsToGain(CompressorMakeUpDecibels - reduction);
        double gainStep = (wantedGain - _compressorGain) / frames;
        double outputStep = (outputGain() - _outputGain) * glide / frames;
        double peak = 0.0;
        for (int frame = 0; frame < frames; frame++)
        {
            _compressorGain += gainStep;
            _outputGain += outputStep;
            double sampleLeft = AudioMath.SoftKnee(_leftLowCut.Process(left[frame] * _compressorGain) * _outputGain, 0.65, 0.98);
            double sampleRight = AudioMath.SoftKnee(_rightLowCut.Process(right[frame] * _compressorGain) * _outputGain, 0.65, 0.98);
            left[frame] = (float)sampleLeft;
            right[frame] = (float)sampleRight;
            peak = Math.Max(peak, Math.Max(Math.Abs(sampleLeft), Math.Abs(sampleRight)));
        }

        // Nach dem Ausklang (auch von Hall und Echo) nichts mehr rechnen.
        _quietSeconds = peak < 2e-5 && !_isGateOpen && _envelope == 0.0 ? _quietSeconds + elapsedSeconds : 0.0;
        if (_quietSeconds > 1.0)
        {
            silence();
        }
    }

    // Einschlag bei der Ankunft: fallender Tiefton und dunkler werdendes Rauschen.
    private void nextImpact(out double left, out double right, out double noiseLeft, out double noiseRight)
    {
        double seconds = _impactSeconds;
        double hertz = 34.0 + (76.0 * Math.Exp(-seconds * 9.0));
        _impactPhase += hertz / _sampleRate;
        double boom = 0.62 * Math.Min(1.0, seconds / 0.006) * Math.Exp(-seconds * 3.8) * SineTable.Lookup(_impactPhase);
        double remaining = Math.Max(0.0, 1.0 - (seconds / 1.6));
        double brightness = 0.12 + (0.38 * remaining * remaining);
        _impactNoiseLeft += (nextNoise() - _impactNoiseLeft) * brightness;
        _impactNoiseRight += (nextNoise() - _impactNoiseRight) * brightness;
        double noiseLevel = 0.22 * Math.Min(1.0, seconds * 53.0) * remaining * remaining * Math.Sqrt(remaining) * _impactStrength;
        noiseLeft = _impactNoiseLeft * noiseLevel;
        noiseRight = _impactNoiseRight * noiseLevel;
        left = (boom * _impactStrength) + noiseLeft;
        right = (boom * _impactStrength) + noiseRight;
        _impactSeconds = seconds + (1.0 / _sampleRate);
    }

    // Weißes Rauschen −1 … +1 (xorshift, ohne Aufruf der Bibliothek).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float nextNoise()
    {
        uint state = _noiseState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _noiseState = state;
        return (int)state * (1f / int.MaxValue);
    }

    // Oszillatoren einer Schicht: Tonhöhe und Pegel laufen linear zum Wert am Ende des Abschnitts.
    private void renderVoices(int layerIndex, LayerSound layer, SwarmParameters parameters, int frames, double elapsedSeconds)
    {
        Span<float> left = layer.Left.AsSpan(0, frames);
        Span<float> right = layer.Right.AsSpan(0, frames);
        left.Clear();
        right.Clear();
        layer.SelectTable(parameters.PreparedTables![layerIndex], parameters.Layers[layerIndex].Source, elapsedSeconds);
        Wavetable table = layer.Table!;
        double phaseScale = 4_294_967_296.0 / _sampleRate;
        int first = firstVoiceOf(layerIndex);
        for (int voiceIndex = first; voiceIndex < first + s_layerSizes[layerIndex]; voiceIndex++)
        {
            Voice voice = _voices[voiceIndex];
            double hertz = AudioMath.NoteNumberToFrequency(voice.Pitch);
            double increment = hertz * phaseScale;
            double startIncrement = voice.Increment == 0.0 ? increment : voice.Increment;
            voice.Increment = increment;
            float leftGain = voice.LeftGain;
            float rightGain = voice.RightGain;
            float targetLeft = voice.TargetLeft * layer.SwapGain;
            float targetRight = voice.TargetRight * layer.SwapGain;
            voice.LeftGain = targetLeft;
            voice.RightGain = targetRight;
            if (leftGain + rightGain + targetLeft + targetRight < 1e-7f)
            {
                voice.Phase += (uint)(long)((startIncrement + increment) * 0.5 * frames);
                continue;
            }

            double highestHertz = Math.Max(increment, startIncrement) / phaseScale;
            int level = Math.Clamp((int)Math.Ceiling(Wavetable.LevelForFrequency(highestHertz, _sampleRate)), 0, Wavetable.LevelCount - 1);
            double framePosition = Math.Clamp(voice.FramePosition, 0.0, table.FrameCount - 1.001);
            int frameIndex = (int)framePosition;
            float blend = (float)(framePosition - frameIndex);
            int offset = level * Wavetable.LevelStride;
            ref float lowerWave = ref table.LevelsOf(frameIndex)![offset];
            ref float upperWave = ref table.LevelsOf(frameIndex + 1)![offset];
            float leftStep = (targetLeft - leftGain) / frames;
            float rightStep = (targetRight - rightGain) / frames;
            int incrementNow = (int)startIncrement;
            int incrementStep = (int)((increment - startIncrement) / frames);
            uint phase = voice.Phase;
            for (int frame = 0; frame < frames; frame++)
            {
                nint index = (nint)(phase >> 21);
                float fraction = (phase & 0x1F_FFFF) * (1f / 2_097_152f);
                float lower = Unsafe.Add(ref lowerWave, index);
                lower += (Unsafe.Add(ref lowerWave, index + 1) - lower) * fraction;
                float upper = Unsafe.Add(ref upperWave, index);
                upper += (Unsafe.Add(ref upperWave, index + 1) - upper) * fraction;
                float sample = lower + ((upper - lower) * blend);
                leftGain += leftStep;
                rightGain += rightStep;
                left[frame] += sample * leftGain;
                right[frame] += sample * rightGain;
                incrementNow += incrementStep;
                phase += (uint)incrementNow;
            }

            voice.Phase = phase;
        }
    }

    /// <summary>Eine Schicht: Tabelle, Filter und Formanten.</summary>
    private sealed class LayerSound
    {
        private static readonly double[] s_formantHertz = [520.0, 980.0, 2_600.0, 3_400.0];
        private static readonly double[] s_formantQuality = [7.0, 9.0, 11.0, 12.0];
        private static readonly double[] s_formantLevel = [3.6, 2.7, 1.8, 1.08];

        private readonly SwarmFilter[] _formants = new SwarmFilter[4];
        private readonly BiquadFilter _leftBody = new();
        private readonly BiquadFilter _rightBody = new();
        private readonly float[] _shapedLeft = new float[ControlFrames];
        private readonly float[] _shapedRight = new float[ControlFrames];
        private SwarmFilter _firstLowPass;
        private SwarmFilter _secondLowPass;
        private double _sampleRate;
        private double _cutoff;
        private double _level;

        public float[] Left { get; } = new float[ControlFrames];

        public float[] Right { get; } = new float[ControlFrames];

        public Wavetable? Table { get; set; }

        public SwarmSource Source { get; private set; }

        public float SwapGain { get; private set; } = 1f;

        public void Prepare(int layerIndex, double sampleRate)
        {
            _sampleRate = sampleRate;
            _leftBody.Configure(BiquadFilterType.Peak, layerIndex == 0 ? 110.0 : 420.0, 0.8, sampleRate, 2.0);
            _rightBody.Configure(BiquadFilterType.Peak, layerIndex == 0 ? 110.0 : 420.0, 0.8, sampleRate, 2.0);
        }

        public void Reset()
        {
            _firstLowPass.Reset();
            _secondLowPass.Reset();
            _leftBody.Reset();
            _rightBody.Reset();
            for (int formantIndex = 0; formantIndex < _formants.Length; formantIndex++)
            {
                _formants[formantIndex].Reset();
            }

            _cutoff = 0.0;
            _level = 0.0;
            SwapGain = 1f;
        }

        // Neue Klangquelle: kurz ausblenden, umschalten, einblenden – ohne Knacken.
        public void SelectTable(Wavetable wanted, SwarmSource source, double elapsedSeconds)
        {
            if (Table is null)
            {
                Table = wanted;
                Source = source;
                return;
            }

            float change = (float)(elapsedSeconds / 0.012);
            if (!ReferenceEquals(Table, wanted))
            {
                // Umgeschaltet wird erst, wenn der vorige Abschnitt schon ganz still endete.
                if (SwapGain == 0f)
                {
                    Table = wanted;
                    Source = source;
                    return;
                }

                SwapGain = Math.Max(0f, SwapGain - change);
            }
            else if (SwapGain < 1f)
            {
                SwapGain = Math.Min(1f, SwapGain + change);
            }
        }

        public void Shape(int frames, double cutoff, double resonance, double seconds, int layerIndex, double glide, Span<float> mixLeft, Span<float> mixRight, Span<float> reverbLeft, Span<float> reverbRight, Span<float> echo)
        {
            Span<float> left = Left.AsSpan(0, frames);
            Span<float> right = Right.AsSpan(0, frames);
            if (Source == SwarmSource.Choir)
            {
                // Vokale: Die beiden unteren Formanten wandern langsam zwischen „o“ und „a“.
                Span<float> shapedLeft = _shapedLeft.AsSpan(0, frames);
                Span<float> shapedRight = _shapedRight.AsSpan(0, frames);
                double vowel = 0.5 + (0.5 * SineTable.Lookup(((seconds * 0.23) + (layerIndex * 2.0)) / Math.Tau));
                double lift = layerIndex == 2 ? 1.2 : 1.0;
                for (int frame = 0; frame < frames; frame++)
                {
                    shapedLeft[frame] = left[frame] * 0.10f;
                    shapedRight[frame] = right[frame] * 0.10f;
                }

                for (int formantIndex = 0; formantIndex < _formants.Length; formantIndex++)
                {
                    double hertz = formantIndex switch
                    {
                        0 => (430.0 + (330.0 * vowel)) * lift,
                        1 => (820.0 + (400.0 * vowel)) * lift,
                        _ => s_formantHertz[formantIndex],
                    };
                    _formants[formantIndex].Configure(hertz, s_formantQuality[formantIndex], _sampleRate);
                    _formants[formantIndex].AddBandPass(left, right, shapedLeft, shapedRight, (float)s_formantLevel[formantIndex]);
                }

                shapedLeft.CopyTo(left);
                shapedRight.CopyTo(right);
            }

            _cutoff = _cutoff == 0.0 ? cutoff : _cutoff + ((cutoff - _cutoff) * glide);
            _firstLowPass.Configure(_cutoff, 1.07, _sampleRate);
            _secondLowPass.Configure(_cutoff, resonance, _sampleRate);
            _firstLowPass.LowPass(left, right);
            _secondLowPass.LowPass(left, right);

            double wantedLevel = SwarmSources.LevelOf(Source) * MixHeadroom * 2.0;
            _level = _level == 0.0 ? wantedLevel : _level + ((wantedLevel - _level) * glide);
            float level = (float)_level;
            for (int frame = 0; frame < frames; frame++)
            {
                float sampleLeft = (float)_leftBody.Process(left[frame]) * level;
                float sampleRight = (float)_rightBody.Process(right[frame]) * level;
                mixLeft[frame] += sampleLeft;
                mixRight[frame] += sampleRight;
                reverbLeft[frame] += sampleLeft * 0.4f;
                reverbRight[frame] += sampleRight * 0.4f;
            }

            if (!echo.IsEmpty)
            {
                for (int frame = 0; frame < frames; frame++)
                {
                    echo[frame] += (left[frame] + right[frame]) * 0.5f * level;
                }
            }
        }
    }
}
