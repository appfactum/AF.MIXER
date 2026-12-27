using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Modulation einer Stimme von AF Poly: zwei LFOs (je Stimme oder gemeinsam, Verzögerung und Einblenden ab jedem
/// Anschlag), Vibrato über das Modulationsrad und die Matrix mit 16 Plätzen. Wird je Abschnitt von 8 Samples
/// berechnet; ohne aktive Plätze entfällt die Matrix ganz.
/// </summary>
public sealed partial class PolyVoice
{
    private const int SourceCount = (int)PolyModSource.VoicePitch + 1;
    private const int DestinationCount = (int)PolyModDestination.VocoderOriginal + 1;

    private readonly WaveLfoRuntime[] _lfos = new WaveLfoRuntime[PolyParameters.LfoCount];
    private readonly double[] _lfoValues = new double[PolyParameters.LfoCount];
    private readonly double[] _lfoRateModulation = new double[PolyParameters.LfoCount];
    private readonly bool[] _usesLfo = new bool[PolyParameters.LfoCount];
    private readonly double[] _sources = new double[SourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private double _noteElapsedMilliseconds;
    private double _randomPerNote;
    private uint _noteRandomState;
    private bool _hasMatrix;
    private double _vibratoSemitones;

    /// <summary>Wert eines Matrix-Ziels im laufenden Abschnitt (Tests und Anzeige).</summary>
    internal double Modulation(PolyModDestination destination) => _destinations[(int)destination];

    /// <summary>Wert eines LFO im laufenden Abschnitt (mit Verzögerung und Einblenden).</summary>
    internal double LfoValue(int lfoIndex) => _lfoValues[lfoIndex];

    private double Mod(PolyModDestination destination) => _destinations[(int)destination];

    private void CreateModulation()
    {
        uint seed = 0x51F0_0000u + ((uint)Index * 0x9E37_79B9u);
        for (int index = 0; index < _lfos.Length; index++)
        {
            _lfos[index] = new WaveLfoRuntime(seed + (uint)index);
        }

        _noteRandomState = seed ^ 0x00C0_FFEEu;
    }

    partial void StartMore(PolyParameters parameters, int noteNumber, bool isFresh)
    {
        _noteElapsedMilliseconds = 0.0;
        uint state = _noteRandomState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _noteRandomState = state;
        _randomPerNote = (state * (2.0 / uint.MaxValue)) - 1.0;
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            if (lfo.IsPerVoice && lfo.IsRetriggered)
            {
                _lfos[index].Restart(lfo.Phase);
            }
        }
    }

    partial void ConfigureMore(PolyParameters parameters)
    {
        _hasMatrix = false;
        Array.Clear(_usesLfo);
        _usesLfo[1] = parameters.ModWheelVibrato > 0.0;
        foreach (PolyModulationSlot slot in parameters.Matrix)
        {
            if (!slot.IsActive)
            {
                continue;
            }

            _hasMatrix = true;
            MarkLfo(slot.Source);
            MarkLfo(slot.Via);
        }

        if (!_hasMatrix)
        {
            Array.Clear(_destinations);
            Array.Clear(_lfoRateModulation);
        }
    }

    partial void SilenceMore()
    {
        Array.Clear(_destinations);
        Array.Clear(_lfoValues);
        Array.Clear(_lfoRateModulation);
        _vibratoSemitones = 0.0;
    }

    partial void AddPitchModulation(PolyParameters parameters, ref double semitones)
        => semitones += (Mod(PolyModDestination.Pitch) * 24.0) + _vibratoSemitones;

    partial void AddCutoffModulation(PolyParameters parameters, ref double octaves)
        => octaves += Mod(PolyModDestination.Cutoff) * 5.0;

    private void MarkLfo(PolyModSource source)
    {
        if (source == PolyModSource.Lfo1)
        {
            _usesLfo[0] = true;
        }
        else if (source == PolyModSource.Lfo2)
        {
            _usesLfo[1] = true;
        }
    }

    // Rechnet LFOs und Matrix für den nächsten Abschnitt.
    private void EvaluateModulation(PolyParameters parameters, int chunkIndex)
    {
        PolyParameters root = _owner.Current;
        double seconds = ChunkSize / _sampleRate;
        _noteElapsedMilliseconds += seconds * 1_000.0;
        double motion = root.MotionScale;
        for (int index = 0; index < _lfos.Length; index++)
        {
            if (!_usesLfo[index])
            {
                _lfoValues[index] = 0.0;
                continue;
            }

            WaveLfoSettings settings = parameters.Lfos[index];
            double value;
            if (settings.IsPerVoice)
            {
                value = _lfos[index].Advance(settings, PolySynthesizer.LfoRate(settings, _owner.Tempo, _lfoRateModulation[index]), seconds);
                if (!settings.IsRetriggered)
                {
                    value *= NoteFade(settings);
                }
            }
            else
            {
                value = _owner.GlobalLfo(_isSecondLayer, index, chunkIndex)
                    * (parameters.IsLfoDelayShared ? Fade(settings, _owner.SharedLfoElapsedMilliseconds(chunkIndex)) : NoteFade(settings));
            }

            _lfoValues[index] = value;
        }

        _vibratoSemitones = _usesLfo[1] ? _owner.ModulationWheel * parameters.ModWheelVibrato * _lfoValues[1] * motion : 0.0;
        if (!_hasMatrix)
        {
            return;
        }

        _sources[(int)PolyModSource.Lfo1] = _lfoValues[0];
        _sources[(int)PolyModSource.Lfo2] = _lfoValues[1];
        _sources[(int)PolyModSource.FilterEnvelope] = _filterEnvelope.CurrentLevel;
        _sources[(int)PolyModSource.AmplitudeEnvelope] = _amplitudeEnvelope.CurrentLevel;
        _sources[(int)PolyModSource.Velocity] = _velocity;
        _sources[(int)PolyModSource.KeyTrack] = Math.Clamp((_currentNote - 60.0) / 24.0, -1.0, 1.0);
        _sources[(int)PolyModSource.Aftertouch] = _owner.PressureOf(this);
        _sources[(int)PolyModSource.ModWheel] = _owner.ModulationWheel;
        _sources[(int)PolyModSource.PitchBend] = _owner.GlobalBend;
        _sources[(int)PolyModSource.Breath] = _owner.Breath;
        _sources[(int)PolyModSource.Slide] = _owner.SlideOf(this);
        _sources[(int)PolyModSource.PadX] = root.PadX;
        _sources[(int)PolyModSource.PadY] = root.PadY;
        _sources[(int)PolyModSource.PadZ] = root.PadZ;
        for (int macro = 0; macro < PolyParameters.MacroCount; macro++)
        {
            _sources[(int)PolyModSource.Macro1 + macro] = root.MacroValues[macro];
        }

        _sources[(int)PolyModSource.RandomPerNote] = _randomPerNote;
        _sources[(int)PolyModSource.VoiceLevel] = _owner.VoiceLevel(chunkIndex);
        _sources[(int)PolyModSource.VoiceUnvoiced] = _owner.VoiceUnvoiced;
        _sources[(int)PolyModSource.VoicePitch] = _owner.VoicePitch;
        Array.Clear(_destinations);
        foreach (PolyModulationSlot slot in parameters.Matrix)
        {
            if (!slot.IsActive)
            {
                continue;
            }

            double value = _sources[(int)slot.Source] * slot.Amount;
            if (slot.Via != PolyModSource.None)
            {
                value *= _sources[(int)slot.Via];
            }

            if (slot.Source is PolyModSource.Lfo1 or PolyModSource.Lfo2)
            {
                value *= motion;
            }

            _destinations[(int)slot.Destination] += value;
        }

        _lfoRateModulation[0] = Mod(PolyModDestination.Lfo1Rate);
        _lfoRateModulation[1] = Mod(PolyModDestination.Lfo2Rate);
    }

    // Verzögerung und Einblenden eines LFO ab dem Anschlag der Stimme.
    private double NoteFade(WaveLfoSettings settings) => Fade(settings, _noteElapsedMilliseconds);

    private static double Fade(WaveLfoSettings settings, double elapsedMilliseconds)
    {
        if (elapsedMilliseconds < settings.DelayMilliseconds)
        {
            return 0.0;
        }

        return settings.FadeMilliseconds <= 0.0
            ? 1.0
            : Math.Clamp((elapsedMilliseconds - settings.DelayMilliseconds) / settings.FadeMilliseconds, 0.0, 1.0);
    }
}
