using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// AF.Rack: monophoner modularer Synthesizer im Eurorack-Stil. Rechnet den Patch intern mit zweifacher Abtastrate in
/// Blöcken zu 32 Samples und dezimiert danach (Halbband-Filter). Die Ausgangsstufe entfernt Gleichspannung, bleibt bis
/// −4,4 dBFS unverändert und begrenzt darüber weich bis 0 dBFS. Neue Patches werden außerhalb des Audio-Threads übersetzt
/// und als Ganzes ausgetauscht; reine Reglerwerte wirken sofort und geglättet.
/// </summary>
public sealed partial class RackInstrument : IInstrument, ITempoAwareInstrument, ITransportAwareInstrument, IThreadPoolWorkItem
{
    private const double OutputKnee = 0.6;
    private const double OutputCeiling = 1.0;
    private const double DcBlockerHz = 5.0;

    private readonly Lock _compileLock = new();
    private readonly Dictionary<int, RackModuleProcessor> _processorCache = [];
    private readonly RackContext _context = new();
    private readonly HalfBandDecimator _decimatorLeft = new(63, 9.0);
    private readonly HalfBandDecimator _decimatorRight = new(63, 9.0);
    private RackPlan? _plan;
    private RackPatch? _requestedPatch;
    private int _isCompileQueued;
    private bool _isPrepared;
    private double _freeRunningBeat;
    private double _transportBeat;
    private bool _wasPlaying;
    private double _lastBlockEndBeat = double.NaN;
    private double _dcCoefficient;
    private double _dcLeftInput;
    private double _dcLeftOutput;
    private double _dcRightInput;
    private double _dcRightOutput;
    private double _targetGain = 1.0;
    private double _gain = 1.0;
    private double _gainCoefficient = 0.001;

    /// <summary>Erzeugt das Instrument mit einem Patch (null = Grundpatch).</summary>
    public RackInstrument(RackPatch? patch = null)
    {
        Patch = PrepareForPlaying(patch ?? RackFactoryPatches.CreateBasicPatch());
    }

    /// <summary>Zuletzt übernommener Patch.</summary>
    public RackPatch Patch { get; private set; }

    /// <summary>Aktueller Plan (für Anzeigen der Oberfläche, nur lesen).</summary>
    public RackPlan? CurrentPlan => Volatile.Read(ref _plan);

    /// <summary>Gemeinsamer Zustand (Tempo, Transport).</summary>
    public RackContext Context => _context;

    /// <summary>
    /// Bereitet einen Patch für das Laden im Audio-Thread vor (prüft ihn und berechnet die Aufbau-Kennung). Außerhalb
    /// des Audio-Threads aufrufen.
    /// </summary>
    public static RackPatch PrepareForPlaying(RackPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        patch.Normalize();
        patch.PreparedStructureKey = RackPlan.ComputeStructureKey(patch);
        return patch;
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _context.OversamplingFactor = 2;
        _context.SampleRate = sampleRate * _context.OversamplingFactor;
        _dcCoefficient = Math.Exp(-2.0 * Math.PI * DcBlockerHz / sampleRate);
        _gainCoefficient = 1.0 - Math.Exp(-1.0 / (0.02 * sampleRate));
        prepareVoice(maximumBlockSize);
        _targetGain = volumeGain(Patch);
        _gain = _targetGain;
        lock (_compileLock)
        {
            foreach (RackModuleProcessor processor in _processorCache.Values)
            {
                processor.Prepare(_context);
            }

            _isPrepared = true;
            Volatile.Write(ref _plan, compile(Patch));
        }

        Reset();
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        countNoteOn(in midiEvent);
        Volatile.Read(ref _plan)?.Midi?.HandleEvent(in midiEvent);
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute)
    {
        if (double.IsFinite(beatsPerMinute) && beatsPerMinute > 0.0)
        {
            _context.Tempo = Math.Clamp(beatsPerMinute, 20.0, 400.0);
        }
    }

    /// <inheritdoc />
    public void SetTransport(double startBeat, bool isPlaying)
    {
        // Start der Wiedergabe oder Sprung: Clocks, LFOs und Sequenzer beginnen neu.
        bool isJump = isPlaying && _wasPlaying && double.IsFinite(_lastBlockEndBeat) && Math.Abs(startBeat - _lastBlockEndBeat) > 0.01;
        _context.IsRestart = (isPlaying && !_wasPlaying) || isJump;
        _context.IsPlaying = isPlaying;
        _wasPlaying = isPlaying;
        _transportBeat = startBeat;
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        RackPlan? plan = Volatile.Read(ref _plan);
        RackOutputProcessor? output = plan?.Output;
        if (plan is null || output is null)
        {
            leftChannel.Clear();
            rightChannel.Clear();
            return;
        }

        int factor = _context.OversamplingFactor;
        int framesPerBlock = RackModuleProcessor.BlockSize / factor;
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        double beat = _context.IsPlaying ? _transportBeat : _freeRunningBeat;
        fetchVoice(frameCount);
        int frameOffset = 0;
        while (frameOffset < frameCount)
        {
            int frames = Math.Min(framesPerBlock, frameCount - frameOffset);
            int internalCount = frames * factor;
            _context.BlockStartBeat = beat;
            _context.VoiceFrameOffset = frameOffset;
            plan.Process(internalCount);
            _context.IsRestart = false;
            beat += internalCount * _context.BeatsPerSample;

            double[] left = output.Outputs[RackOutputProcessor.LeftMonitorOutput];
            double[] right = output.Outputs[RackOutputProcessor.RightMonitorOutput];
            for (int frame = 0; frame < frames; frame++)
            {
                int first = frame * factor;
                double leftSample = _decimatorLeft.Process(left[first] / RackVolts.FullScale, left[first + 1] / RackVolts.FullScale);
                double rightSample = _decimatorRight.Process(right[first] / RackVolts.FullScale, right[first + 1] / RackVolts.FullScale);

                // Gleichspannung entfernen (Hochpass erster Ordnung), dann weiche Ausgangsstufe.
                double leftFiltered = leftSample - _dcLeftInput + (_dcCoefficient * _dcLeftOutput);
                _dcLeftInput = leftSample;
                _dcLeftOutput = AudioMath.FlushTiny(leftFiltered);
                double rightFiltered = rightSample - _dcRightInput + (_dcCoefficient * _dcRightOutput);
                _dcRightInput = rightSample;
                _dcRightOutput = AudioMath.FlushTiny(rightFiltered);

                _gain += (_targetGain - _gain) * _gainCoefficient;
                leftChannel[frameOffset + frame] = (float)AudioMath.SoftKnee(leftFiltered * _gain, OutputKnee, OutputCeiling);
                rightChannel[frameOffset + frame] = (float)AudioMath.SoftKnee(rightFiltered * _gain, OutputKnee, OutputCeiling);
            }

            frameOffset += frames;
        }

        if (_context.IsPlaying)
        {
            _lastBlockEndBeat = beat;
        }
        else
        {
            _freeRunningBeat = beat;
            _lastBlockEndBeat = double.NaN;
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        Volatile.Read(ref _plan)?.Reset();
        _decimatorLeft.Reset();
        _decimatorRight.Reset();
        _dcLeftInput = 0.0;
        _dcLeftOutput = 0.0;
        _dcRightInput = 0.0;
        _dcRightOutput = 0.0;
    }

    /// <summary>
    /// Übernimmt einen Patch im Audio-Thread (Klangwechsel, Makros). Bei gleichem Aufbau werden nur die Reglerwerte
    /// gesetzt (ohne Speicher anzulegen); sonst wird der Plan im Thread-Pool neu übersetzt und danach getauscht.
    /// </summary>
    public void LoadPatch(RackPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        RackPlan? plan = Volatile.Read(ref _plan);
        if (plan is not null && patch.PreparedStructureKey is { } key && string.Equals(key, plan.StructureKey, StringComparison.Ordinal))
        {
            applyParameters(plan, patch);
            Patch = patch;
            _targetGain = volumeGain(patch);
            return;
        }

        Volatile.Write(ref _requestedPatch, patch);
        if (Interlocked.Exchange(ref _isCompileQueued, 1) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        }
    }

    /// <summary>Übernimmt einen Patch sofort (Oberfläche; nicht im Audio-Thread): übersetzt und tauscht den Plan.</summary>
    public void ApplyPatch(RackPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        RackPatch prepared = PrepareForPlaying(patch.Clone());
        _targetGain = volumeGain(prepared);
        lock (_compileLock)
        {
            Patch = prepared;
            if (_isPrepared)
            {
                Volatile.Write(ref _plan, compile(prepared));
            }
        }
    }

    /// <summary>Setzt einen Regler live (beliebiger Thread).</summary>
    public void SetParameter(int moduleId, string parameterName, double value)
    {
        if (Volatile.Read(ref _plan) is { } plan && plan.ProcessorsById.TryGetValue(moduleId, out RackModuleProcessor? processor))
        {
            processor.SetParameterTarget(processor.Descriptor.FindParameter(parameterName), value);
        }
    }

    /// <summary>Klangerzeugung eines Moduls im aktuellen Plan (für LCDs und das Oszilloskop) oder null.</summary>
    public RackModuleProcessor? FindProcessor(int moduleId)
        => Volatile.Read(ref _plan) is { } plan && plan.ProcessorsById.TryGetValue(moduleId, out RackModuleProcessor? processor) ? processor : null;

    /// <summary>Übersetzt den zuletzt angeforderten Patch (Thread-Pool).</summary>
    void IThreadPoolWorkItem.Execute()
    {
        Volatile.Write(ref _isCompileQueued, 0);
        if (Interlocked.Exchange(ref _requestedPatch, null) is not { } patch)
        {
            return;
        }

        _targetGain = volumeGain(patch);
        lock (_compileLock)
        {
            Patch = patch;
            if (_isPrepared)
            {
                Volatile.Write(ref _plan, compile(patch));
            }
        }
    }

    // Übersetzt unter der Sperre: vorhandene Module (gleiche Kennung und gleicher Typ) behalten ihren Zustand und gleiten
    // zu den neuen Reglerwerten, neue werden vorbereitet und übernehmen ihre Werte sofort.
    private RackPlan compile(RackPatch patch)
    {
        HashSet<int> usedIds = [];
        RackPlan plan = RackPlan.Compile(patch, module =>
        {
            RackModuleDescriptor? descriptor = RackModuleCatalog.Find(module.Type);
            if (descriptor is null)
            {
                return null;
            }

            usedIds.Add(module.Id);
            if (_processorCache.TryGetValue(module.Id, out RackModuleProcessor? existing) && existing.Descriptor == descriptor)
            {
                applyParameters(existing, module);
                return existing;
            }

            RackModuleProcessor created = descriptor.CreateProcessor();
            created.ModuleId = module.Id;
            created.LoadState(module);
            created.Prepare(_context);
            _processorCache[module.Id] = created;
            return created;
        });

        foreach (int removedId in _processorCache.Keys.Where(moduleId => !usedIds.Contains(moduleId)).ToArray())
        {
            _processorCache.Remove(removedId);
        }

        return plan;
    }

    // Lautstärke des Patches als Faktor.
    private static double volumeGain(RackPatch patch) => Math.Pow(10.0, (patch.VolumeDecibels + patch.OutputTrimDecibels) / 20.0);

    // Setzt die Reglerwerte aller Module des Patches (ohne Speicher anzulegen).
    private static void applyParameters(RackPlan plan, RackPatch patch)
    {
        foreach (RackModuleState module in patch.Modules)
        {
            if (plan.ProcessorsById.TryGetValue(module.Id, out RackModuleProcessor? processor))
            {
                applyParameters(processor, module);
            }
        }
    }

    // Reglerwerte eines Moduls nach Namen.
    private static void applyParameters(RackModuleProcessor processor, RackModuleState module)
    {
        foreach (KeyValuePair<string, double> entry in module.Parameters)
        {
            processor.SetParameterTarget(processor.Descriptor.FindParameter(entry.Key), entry.Value);
        }
    }
}
