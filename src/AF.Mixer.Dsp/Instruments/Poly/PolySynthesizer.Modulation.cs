using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Gemeinsame Modulation von AF Poly: frei laufende LFOs (je Ebene, je Abschnitt von 8 Samples vorausberechnet), MPE,
/// Spielhilfen für die Stimmen und die Vorbereitung neuer Klänge (Morph).
/// </summary>
public sealed partial class PolySynthesizer
{
    private readonly WaveLfoRuntime[][] _globalLfos =
    [
        [new WaveLfoRuntime(0x7100_0001u), new WaveLfoRuntime(0x7100_0002u)],
        [new WaveLfoRuntime(0x7100_0011u), new WaveLfoRuntime(0x7100_0012u)],
    ];

    private double[][][] _globalLfoValues = [[[], []], [[], []]];
    private double _sharedLfoElapsedMilliseconds;
    private double _sharedLfoBlockStartMilliseconds;

    /// <inheritdoc />
    protected override bool IsMpeEnabled => _parameters.IsMpeEnabled;

    /// <inheritdoc />
    public override double MpePitchBendSemitones => _parameters.MpePitchBendRange;

    /// <summary>
    /// Bereitet Parameter für den Echtzeit-Thread vor: löst den Morph des Pads auf und begrenzt alle Werte. Außerhalb des
    /// Echtzeit-Threads aufrufen.
    /// </summary>
    public static PolyParameters PrepareForPlaying(PolyParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return PolyMorph.Resolve(parameters.Normalize()).Normalize();
    }

    /// <summary>
    /// Modulation eines Matrix-Ziels in der zuletzt angeschlagenen klingenden Stimme einer Ebene, als Anteil des
    /// Reglerwegs (Summe der Plätze, −1 … +1 und mehr). Für die Anzeige im Editor aus dem UI-Thread; NaN, wenn auf der
    /// Ebene gerade keine Stimme klingt.
    /// </summary>
    public double LiveModulation(PolyModDestination destination, bool isSecondLayer)
    {
        PolyVoice? newest = null;
        foreach (PolyVoice voice in Voices)
        {
            if (voice.IsActive && voice.IsSecondLayer == isSecondLayer && (newest is null || voice.StartOrder > newest.StartOrder))
            {
                newest = voice;
            }
        }

        return newest is null ? double.NaN : newest.Modulation(destination);
    }

    internal double ModulationWheel => ModulationWheelPosition;

    internal double Breath => BreathPosition;

    internal double GlobalBend => GlobalPitchBend;

    internal double PressureOf(PolyVoice voice) => NotePressure(voice);

    internal double SlideOf(PolyVoice voice) => NoteSlide(voice);

    internal double GlobalLfo(bool isSecondLayer, int lfoIndex, int chunkIndex)
    {
        double[] values = _globalLfoValues[isSecondLayer ? 1 : 0][lfoIndex];
        return values.Length == 0 ? 0.0 : values[Math.Clamp(chunkIndex, 0, values.Length - 1)];
    }

    /// <summary>Zeit seit der ersten Taste nach einer Pause in ms, für einen Abschnitt des laufenden Blocks.</summary>
    internal double SharedLfoElapsedMilliseconds(int chunkIndex)
        => _sharedLfoBlockStartMilliseconds + (chunkIndex * PolyVoice.ChunkSize * 1_000.0 / SampleRate);

    internal static double LfoRate(WaveLfoSettings settings, double tempo, double rateModulation)
    {
        double rate = settings.IsTempoSynced ? WaveSync.Hertz(settings.Division, tempo) : settings.RateHz;
        return rateModulation == 0.0 ? rate : rate * AudioMath.FastExp2(rateModulation * 4.0);
    }

    private void PrepareModulation(int maximumBlockSize)
    {
        int chunks = (Math.Max(MinimumCapacityFrames, maximumBlockSize) / PolyVoice.ChunkSize) + 1;
        _globalLfoValues = [.. Enumerable.Range(0, 2).Select(_ => Enumerable.Range(0, PolyParameters.LfoCount).Select(_ => new double[chunks]).ToArray())];
        foreach (WaveLfoRuntime[] layer in _globalLfos)
        {
            foreach (WaveLfoRuntime lfo in layer)
            {
                lfo.Restart(0.0);
            }
        }
    }

    partial void PrepareBlock(int frameCount)
    {
        int chunks = Math.Min((frameCount + PolyVoice.ChunkSize - 1) / PolyVoice.ChunkSize, _globalLfoValues[0][0].Length);
        double seconds = PolyVoice.ChunkSize / SampleRate;
        _sharedLfoBlockStartMilliseconds = _sharedLfoElapsedMilliseconds;
        _sharedLfoElapsedMilliseconds = Math.Min(_sharedLfoElapsedMilliseconds + (frameCount * 1_000.0 / SampleRate), 1e9);
        for (int layer = 0; layer < 2; layer++)
        {
            PolyParameters sound = layer == 0 ? _parameters : _parameters.LayerB ?? _parameters;
            if (layer == 1 && !_parameters.HasSecondLayer)
            {
                continue;
            }

            for (int lfoIndex = 0; lfoIndex < PolyParameters.LfoCount; lfoIndex++)
            {
                WaveLfoSettings settings = sound.Lfos[lfoIndex];
                if (settings.IsPerVoice)
                {
                    continue;
                }

                double rate = LfoRate(settings, _tempo, 0.0);
                double[] values = _globalLfoValues[layer][lfoIndex];
                WaveLfoRuntime runtime = _globalLfos[layer][lfoIndex];
                for (int chunk = 0; chunk < chunks; chunk++)
                {
                    values[chunk] = runtime.Advance(settings, rate, seconds);
                }
            }
        }
    }
}
