namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// AF Wave: polyfoner Wavetable-Synthesizer mit drei Oszillatoren je Stimme (bis 16 Unison-Stimmen), Sub, Rauschen,
/// Filtern, Modulation und eingebauten Effekten. Neue Parameter kommen fertig vorbereitet (Tabellen berechnet) über
/// <see cref="LoadParameters"/> in den Echtzeit-Thread.
/// </summary>
public sealed partial class WavetableSynthesizer : PolyphonicInstrument<WaveVoice>, ITempoAwareInstrument
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 32;

    private WaveParameters _parameters;
    private int _parameterVersion;
    private double _outputGain;
    private double _tempo = 120.0;
    private int _lastNote = -1;
    private bool _isAnyKeyHeld;

    /// <summary>Erzeugt das Instrument (berechnet die Tabellen, falls nötig).</summary>
    public WavetableSynthesizer(WaveParameters? parameters = null)
        : this(PrepareForPlaying(parameters ?? new WaveParameters()), true)
    {
    }

    private WavetableSynthesizer(WaveParameters prepared, bool _)
        : base(MaximumVoices, () => null!)
    {
        _parameters = prepared;
        for (int index = 0; index < Voices.Length; index++)
        {
            Voices[index] = new WaveVoice(this, index);
        }

        _outputGain = AudioMath.DecibelsToGain(prepared.OutputGainDecibels) * OutputHeadroom;
        ConstructMore();
    }

    /// <summary>Gemeinsamer Pegel aller Klänge vor dem Ausgangsregler (drei volle Oszillatoren übersteuern nicht).</summary>
    internal const double OutputHeadroom = 0.32;

    /// <summary>Aktuelle (vorbereitete) Parameter.</summary>
    public WaveParameters Parameters => _parameters;

    /// <summary>Tempo in BPM (für Tempo-Sync).</summary>
    public double Tempo => _tempo;

    internal WaveParameters Current => _parameters;

    internal int ParameterVersion => _parameterVersion;

    internal double OutputGain => _outputGain;

    /// <inheritdoc />
    protected override PolyphonicPlayMode PlayMode => _parameters.PlayMode;

    /// <inheritdoc />
    protected override int VoiceLimit => _parameters.VoiceCount;

    /// <summary>
    /// Bereitet Parameter für den Echtzeit-Thread vor: begrenzt die Werte und berechnet die Tabellen der drei
    /// Oszillatoren (bandbegrenzt). Außerhalb des Echtzeit-Threads aufrufen.
    /// </summary>
    public static WaveParameters PrepareForPlaying(WaveParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Normalize();
        Wavetable[] tables = new Wavetable[WaveParameters.OscillatorCount];
        for (int index = 0; index < tables.Length; index++)
        {
            WaveOscillatorSettings settings = parameters.Oscillators[index];
            Wavetable? previous = parameters.ResolvedTables is { Length: WaveParameters.OscillatorCount } resolved ? resolved[index] : null;
            tables[index] = previous is not null && previous.Identifier == settings.Table
                ? previous
                : WavetableLibrary.Get(settings.Table, settings.CustomTable);
            if (settings.Warps.Any(warp => WaveWarpSettings.GroupOf(warp.Type) == WaveWarpGroup.Spectral))
            {
                tables[index].EnsureSpectra();
            }
        }

        parameters.ResolvedTables = tables;
        PrepareMore(parameters);
        return parameters;
    }

    /// <summary>Übernimmt vorbereitete Parameter (Echtzeit-Thread, ohne Allokation).</summary>
    public void LoadParameters(WaveParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.ResolvedTables is null)
        {
            // Nicht vorbereitet (sollte nicht vorkommen): Tabellen des bisherigen Klangs weiterverwenden.
            parameters.ResolvedTables = _parameters.ResolvedTables;
        }

        _parameters = parameters;
        _parameterVersion++;
        _outputGain = AudioMath.DecibelsToGain(parameters.OutputGainDecibels) * OutputHeadroom;
        LoadMore(parameters);
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute) => _tempo = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0);

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        PrepareModulation(sampleRate, maximumBlockSize);
        PrepareOutput(sampleRate, maximumBlockSize);
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        _lastNote = -1;
        ResetMore();
    }

    /// <summary>Gerechnete Tabelle eines Oszillators, wie sie gerade klingt; null, wenn noch nicht vorbereitet.</summary>
    public Wavetable? TableOf(int oscillatorIndex)
        => _parameters.ResolvedTables is { } tables && (uint)oscillatorIndex < (uint)tables.Length ? tables[oscillatorIndex] : null;

    internal double PitchBendSemitones(WaveVoice voice)
        => (GlobalPitchBend * _parameters.PitchBendRange) + (NotePitchBend(voice) * _parameters.MpePitchBendRange) + NotePitch(voice);

    /// <summary>Startnote fürs Gleiten (NaN = ohne Gleiten); merkt sich die neue Note.</summary>
    internal double TakeGlideStart(int noteNumber)
    {
        WaveParameters parameters = _parameters;
        double start = parameters.GlideMilliseconds > 0.0 && _lastNote >= 0 && (!parameters.IsGlideLegatoOnly || _isAnyKeyHeld)
            ? _lastNote
            : double.NaN;
        _lastNote = noteNumber;
        return start;
    }

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld) => _isAnyKeyHeld = isAnyKeyHeld;

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel) => ProcessEffects(leftChannel, rightChannel);

    partial void ConstructMore();

    static partial void PrepareMore(WaveParameters parameters);

    partial void LoadMore(WaveParameters parameters);

    partial void PrepareOutput(double sampleRate, int maximumBlockSize);

    partial void ResetMore();

    partial void ProcessEffects(Span<float> leftChannel, Span<float> rightChannel);
}
