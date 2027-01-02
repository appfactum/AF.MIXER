namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Gemeinsame Modulation: frei laufende LFOs und Schritt-Modulator je Abschnitt, Ausdruck, Loslass-Anschlag.</summary>
public sealed partial class WavetableSynthesizer
{
    private readonly WaveLfoRuntime[] _globalLfos = [new(0x6100_0001u), new(0x6100_0002u), new(0x6100_0003u), new(0x6100_0004u)];
    private readonly WaveStepRuntime _globalSteps = new();
    private readonly float[] _releaseVelocities = new float[128];
    private double[][] _globalLfoValues = [new double[64], new double[64], new double[64], new double[64]];
    private double[] _globalStepValues = new double[64];
    private double _sampleRate = 48_000.0;

    /// <inheritdoc />
    protected override bool IsMpeEnabled => _parameters.IsMpeEnabled;

    /// <inheritdoc />
    public override double MpePitchBendSemitones => _parameters.MpePitchBendRange;

    internal double ModWheel => ModulationWheelPosition;

    /// <summary>Die Stimmen (für Tests und Anzeigen; nicht im Echtzeit-Thread verändern).</summary>
    internal IReadOnlyList<WaveVoice> VoiceList => Voices;

    internal double PitchWheel => GlobalPitchBend;

    internal double PressureOf(WaveVoice voice) => NotePressure(voice);

    internal double SlideOf(WaveVoice voice) => NoteSlide(voice);

    internal float ReleaseVelocityOf(int noteNumber) => (uint)noteNumber < 128u ? _releaseVelocities[noteNumber] : 0.5f;

    /// <summary>
    /// Modulation eines Matrix-Ziels in der zuletzt angeschlagenen klingenden Stimme, als Anteil des Reglerwegs (Summe
    /// der Plätze, −1 … +1 und mehr). Für die Anzeige im Editor aus dem UI-Thread; NaN, wenn keine Stimme klingt.
    /// </summary>
    public double LiveModulation(WaveModDestination destination)
        => (uint)destination < (uint)WaveVoice.DestinationSlots && NewestVoice() is { } voice ? voice.ModulationOf(destination) : double.NaN;

    /// <summary>
    /// Laufender Schritt des Schritt-Modulators (0 … Länge − 1): je Stimme der der zuletzt angeschlagenen, sonst der
    /// gemeinsame; −1, solange keine Stimme klingt. Für die Anzeige im Editor.
    /// </summary>
    public int LiveStep
    {
        get
        {
            if (NewestVoice() is not { } voice)
            {
                return -1;
            }

            int length = Math.Clamp(_parameters.StepModulator.Length, 1, WaveStepModulatorSettings.MaximumSteps);
            return Math.Clamp(_parameters.StepModulator.IsPerVoice ? voice.StepIndex : _globalSteps.Step, 0, length - 1);
        }
    }

    // Die zuletzt angeschlagene klingende Stimme (für Anzeigen).
    private WaveVoice? NewestVoice()
    {
        WaveVoice? newest = null;
        foreach (WaveVoice voice in Voices)
        {
            if (voice.IsActive && (newest is null || voice.StartOrder > newest.StartOrder))
            {
                newest = voice;
            }
        }

        return newest;
    }

    /// <summary>Tempo eines LFO in Hz (Sync, Grundtempo, Modulation in Oktaven).</summary>
    internal double LfoRate(WaveLfoSettings settings, double modulation)
    {
        double rate = settings.IsTempoSynced ? WaveSync.Hertz(settings.Division, _tempo) : settings.RateHz;
        return modulation == 0.0 ? rate : rate * Math.Pow(2.0, 4.0 * modulation);
    }

    internal double GlobalLfoValue(int lfoIndex, int chunkIndex)
    {
        double[] values = _globalLfoValues[lfoIndex];
        return values[Math.Clamp(chunkIndex, 0, values.Length - 1)];
    }

    internal double GlobalStepValue(int chunkIndex) => _globalStepValues[Math.Clamp(chunkIndex, 0, _globalStepValues.Length - 1)];

    /// <inheritdoc />
    protected override void OnNoteReleasing(int noteNumber, float releaseVelocity)
    {
        if ((uint)noteNumber < 128u)
        {
            _releaseVelocities[noteNumber] = Math.Clamp(releaseVelocity, 0f, 1f);
        }
    }

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        WaveParameters parameters = _parameters;
        int chunks = Math.Min(_globalStepValues.Length, (frameCount + WaveVoice.ChunkSize - 1) / WaveVoice.ChunkSize);
        for (int chunk = 0; chunk < chunks; chunk++)
        {
            int count = Math.Min(WaveVoice.ChunkSize, frameCount - (chunk * WaveVoice.ChunkSize));
            double seconds = count / _sampleRate;
            for (int index = 0; index < LfoCount; index++)
            {
                WaveLfoSettings lfo = parameters.Lfos[index];
                if (!lfo.IsPerVoice && (parameters.Usage is null || parameters.Usage.Sources[(int)WaveModSource.Lfo1 + index]))
                {
                    _globalLfoValues[index][chunk] = _globalLfos[index].Advance(lfo, LfoRate(lfo, 0.0), seconds);
                }
            }

            WaveStepModulatorSettings steps = parameters.StepModulator;
            if (!steps.IsPerVoice)
            {
                _globalStepValues[chunk] = _globalSteps.Advance(steps, 1.0 / (WaveSync.Beats(steps.Division) * 60.0 / _tempo), seconds);
            }
        }

        RenderStartingMore(frameCount);
    }

    private const int LfoCount = WaveParameters.LfoCount;

    private void PrepareModulation(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        int chunks = Math.Max(1, (maximumBlockSize + WaveVoice.ChunkSize - 1) / WaveVoice.ChunkSize) + 1;
        _globalLfoValues = [.. Enumerable.Range(0, LfoCount).Select(_ => new double[chunks])];
        _globalStepValues = new double[chunks];
        Array.Fill(_releaseVelocities, 0.5f);
    }

    partial void RenderStartingMore(int frameCount);
}
