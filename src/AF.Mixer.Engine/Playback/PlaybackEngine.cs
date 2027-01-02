using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Laufzeitobjekte einer Spur. Die Noten-Ereignisse können während der Wiedergabe ersetzt werden:
/// Die Oberfläche baut eine neue Sequenz, der Audio-Thread übernimmt sie zu Beginn des nächsten Blocks.
/// </summary>
public sealed class TrackRuntime
{
    private NoteEventSequence _eventSequence;
    private NoteEventSequence? _pendingEventSequence;
    private NoteEventSequence? _ringingSequence;

    internal TrackRuntime(int trackIndex, TrackDefinition definition, InstrumentNode instrumentNode, ChannelStripNode channelStrip, IReadOnlyList<SendNode> sends)
    {
        Sends = sends;
        TrackIndex = trackIndex;
        Definition = definition;
        InstrumentNode = instrumentNode;
        ChannelStrip = channelStrip;
        _eventSequence = new NoteEventSequence(definition.Clips);
    }

    /// <summary>Position der Spur im Projekt.</summary>
    public int TrackIndex { get; }

    /// <summary>Spur im Projekt.</summary>
    public TrackDefinition Definition { get; }

    /// <summary>Klangerzeuger-Knoten.</summary>
    public InstrumentNode InstrumentNode { get; }

    /// <summary>Kanalzug-Knoten.</summary>
    public ChannelStripNode ChannelStrip { get; }

    /// <summary>Insert-Effekte der Spur.</summary>
    public EffectChainRuntime Effects => ChannelStrip.Inserts!;

    /// <summary>Latenzausgleich zwischen Kanalzug und Ziel.</summary>
    public LatencyDelayNode OutputDelay { get; internal init; } = null!;

    /// <summary>Gruppenbus, in den die Spur läuft (null = Master).</summary>
    public GroupBusRuntime? OutputTarget { get; internal init; }

    /// <summary>Klangquelle einer Audiospur (null bei Instrumentspuren).</summary>
    public AF.Mixer.Engine.Audio.AudioTrackNode? AudioNode { get; internal init; }

    /// <summary>True für Audiospuren.</summary>
    public bool IsAudioTrack => AudioNode is not null;

    /// <summary>Zustand des Clip-Launchers dieser Spur.</summary>
    public LauncherState Launcher { get; } = new();

    /// <summary>Klangbeispiel dieser Spur (Instrument-Fenster): läuft unabhängig vom Transport in Schleife.</summary>
    public DemoState Demo { get; } = new();

    /// <summary>Sends zu den Return-Bussen (gleiche Reihenfolge wie die Busse).</summary>
    public IReadOnlyList<SendNode> Sends { get; }

    /// <summary>Problem beim Laden des Instruments (z. B. Sound-Datei fehlt) oder null.</summary>
    public string? InstrumentLoadProblem { get; set; }

    /// <summary>Aktuell gespielte Noten-Ereignisse.</summary>
    public NoteEventSequence EventSequence => Volatile.Read(ref _eventSequence);

    /// <summary>Automation und Modulatoren auf Instrument-Schnellreglern (leer = keine).</summary>
    public IReadOnlyList<MacroAutomation> MacroAutomations { get; internal set; } = [];

    /// <summary>Rondo-Clips, die Schnellregler bewegen (Kopien, als Ganzes ausgetauscht).</summary>
    internal IReadOnlyList<RondoMotionSpan> RondoMotions { get; set; } = [];

    /// <summary>Schnellregler, die Rondo-Clips dieser Spur bewegen.</summary>
    internal IReadOnlyList<string> RondoMotionTargets { get; set; } = [];

    /// <summary>Zuletzt an das Instrument gegebene Reglerwerte (vermeidet unnötige Updates).</summary>
    internal Dictionary<string, double> LastAppliedMacros { get; } = [];

    /// <summary>
    /// Wert eines Schnellreglers, den Automation oder ein Modulator gerade an das Instrument gegeben hat (Anzeige der
    /// Bewegung beim Abspielen). False, wenn der Regler nicht automatisiert ist oder noch kein Wert ankam.
    /// </summary>
    public bool TryGetAppliedMacro(string macroIdentifier, out double value)
    {
        lock (LastAppliedMacros)
        {
            return LastAppliedMacros.TryGetValue(macroIdentifier, out value);
        }
    }

    /// <summary>Hinterlegt eine neue Sequenz für den nächsten Block (UI-Thread).</summary>
    /// <param name="newSequence">Neue Sequenz.</param>
    internal void SchedulePendingSequence(NoteEventSequence newSequence) => Interlocked.Exchange(ref _pendingEventSequence, newSequence);

    /// <summary>
    /// Übernimmt eine hinterlegte Sequenz (Audio-Thread). True, wenn getauscht wurde und klingende Töne enden müssen;
    /// lässt die neue Sequenz sie ausklingen, spielt die alte nur noch ihre Schlüsse.
    /// </summary>
    internal bool TryAdoptPendingSequence(double currentBeat)
    {
        NoteEventSequence? pendingSequence = Interlocked.Exchange(ref _pendingEventSequence, null);
        if (pendingSequence is null)
        {
            return false;
        }

        pendingSequence.SeekToBeat(currentBeat);
        NoteEventSequence previousSequence = _eventSequence;
        Volatile.Write(ref _eventSequence, pendingSequence);
        if (!pendingSequence.LetsPreviousNotesRing)
        {
            _ringingSequence = null;
            return true;
        }

        // Klingt noch eine vorletzte Sequenz aus (schnelles Drehen am Regler), enden deren Töne jetzt.
        bool hasOlderNotes = _ringingSequence is { HasSoundingNotes: true };
        _ringingSequence = !hasOlderNotes && previousSequence.HasSoundingNotes ? previousSequence : null;
        return hasOlderNotes;
    }

    /// <summary>Reicht die Ereignisse eines Blocks weiter, dazu die Schlüsse der ausklingenden alten Sequenz (Audio-Thread).</summary>
    internal void QueueSequenceEvents(long blockStartSample, int blockFrameCount, TempoMap tempoMap, double sampleRate)
    {
        if (_ringingSequence is { } ringingSequence)
        {
            _eventSequence.StopRepeatedNotes(ringingSequence, blockStartSample, blockFrameCount, tempoMap, sampleRate, InstrumentNode);
            ringingSequence.QueueEndings(blockStartSample, blockFrameCount, tempoMap, sampleRate, InstrumentNode);
            if (!ringingSequence.HasSoundingNotes)
            {
                _ringingSequence = null;
            }
        }

        _eventSequence.QueueEventsForBlock(blockStartSample, blockFrameCount, tempoMap, sampleRate, InstrumentNode);
    }

    /// <summary>Setzt die Sequenz an eine andere Stelle (Audio-Thread; klingende Töne hat der Aufrufer beendet).</summary>
    internal void SeekSequence(double beat)
    {
        _ringingSequence = null;
        _eventSequence.SeekToBeat(beat);
    }
}

/// <summary>Laufzeitobjekte eines Return-Busses.</summary>
public sealed class ReturnBusRuntime
{
    internal ReturnBusRuntime(ReturnBusDefinition definition, ChannelStripNode channelStrip)
    {
        Definition = definition;
        ChannelStrip = channelStrip;
    }

    /// <summary>Der Bus im Projekt.</summary>
    public ReturnBusDefinition Definition { get; }

    /// <summary>Kanalzug des Busses (Effekte, Lautstärke, Pegel).</summary>
    public ChannelStripNode ChannelStrip { get; }

    /// <summary>Effekte des Busses.</summary>
    public EffectChainRuntime Effects => ChannelStrip.Inserts!;

    /// <summary>Latenzausgleich zum Master.</summary>
    public LatencyDelayNode OutputDelay { get; internal init; } = null!;
}

/// <summary>Laufzeitobjekte eines Gruppenbusses.</summary>
public sealed class GroupBusRuntime
{
    internal GroupBusRuntime(GroupBusDefinition definition, ChannelStripNode channelStrip, LatencyDelayNode outputDelay)
    {
        Definition = definition;
        ChannelStrip = channelStrip;
        OutputDelay = outputDelay;
    }

    /// <summary>Der Bus im Projekt.</summary>
    public GroupBusDefinition Definition { get; }

    /// <summary>Kanalzug des Busses.</summary>
    public ChannelStripNode ChannelStrip { get; }

    /// <summary>Effekte des Busses.</summary>
    public EffectChainRuntime Effects => ChannelStrip.Inserts!;

    /// <summary>Latenzausgleich zum Ziel.</summary>
    public LatencyDelayNode OutputDelay { get; }

    /// <summary>Übergeordneter Bus (null = Master).</summary>
    public GroupBusRuntime? OutputTarget { get; internal set; }
}

/// <summary>Eine Note, die live gespielt wird (MIDI-Keyboard, Computer-Tastatur, Vorhören im Editor).</summary>
/// <param name="TrackIndex">Zielspur.</param>
/// <param name="EventType">Anschlagen oder Loslassen.</param>
/// <param name="NoteNumber">MIDI-Notennummer.</param>
/// <param name="Velocity">Anschlagstärke 0 bis 1 bzw. Reglerwert.</param>
/// <param name="Channel">MIDI-Kanal 0 bis 15.</param>
internal readonly record struct LiveNoteMessage(int TrackIndex, MidiEventType EventType, int NoteNumber, float Velocity, int Channel = 0);

/// <summary>
/// Spielt ein Projekt ab: baut den Graphen (Instrument → Kanalzug → Master), führt Transport, Schleife
/// und Positionen und liefert Stereo-Audio blockweise – für das Audiogerät wie für den Offline-Export.
/// Befehle der Oberfläche (Play, Stop, Springen) werden zu Beginn des nächsten Blocks übernommen.
/// </summary>
public sealed partial class PlaybackEngine : IDisposable
{
    private const long NoPendingSeek = -1;
    private const int LiveNoteQueueCapacity = 1_024;

    private readonly AudioGraph _graph = new();
    private readonly GraphScheduler _scheduler;
    private readonly List<TrackRuntime> _tracks = [];
    private readonly List<ReturnBusRuntime> _returnBuses = [];
    private readonly BoundedMessageQueue<LiveNoteMessage> _liveNoteQueue = new(LiveNoteQueueCapacity);
    private CompiledAudioGraph? _compiledGraph;
    private double _sampleRate = 48_000.0;
    private Audio.PadsCapture? _padsCapture;
    private int _padsCaptureBlockSize;
    private TempoMap _tempoMap;
    private MeterMap _meterMap;
    private int _maximumBlockSize = 512;
    private long _positionSamples;
    private readonly AF.Mixer.Engine.Audio.RecordingWindow _recordingWindow = new();
    private long _countInRemaining;
    private long _countInInterval;
    private long _countInUntilClick;
    private int _countInClickIndex;
    private int _countInClicksPerBar;
    private long _pendingSeekSample = NoPendingSeek;
    private volatile bool _isPlaying;
    private volatile bool _stopRequested;
    private volatile bool _isLooping;
    private double _loopStartBeat;
    private double _loopEndBeat;
    private double _songEndBeat;
    private volatile bool _stopsAtSongEnd = true;
    private long _renderCallStartSample;
    private long _renderCallStartTimestamp;
    private int _renderCallFrameCount;
    private double _monitorTrimDecibels;
    private float _monitorTrimGain = 1f;
    private volatile bool _isMonitorProtectionEnabled;

    /// <summary>Baut die Engine für ein Projekt.</summary>
    /// <param name="projectDocument">Abzuspielendes Projekt.</param>
    /// <param name="workerThreadCount">Zusätzliche Worker-Threads; null = empfohlene Anzahl.</param>
    public PlaybackEngine(ProjectDocument projectDocument, int? workerThreadCount = null)
    {
        Project = projectDocument;
        projectDocument.EnsureDefaultMixerSetup();
        GmBankLocator.Configure(projectDocument.GeneralMidi);
        _tempoMap = TempoMap.FromProject(projectDocument);
        _meterMap = MeterMap.FromProject(projectDocument);
        _scheduler = new GraphScheduler(workerThreadCount ?? GraphScheduler.RecommendedWorkerThreadCount, isRealtime: !RenderScope.IsOffline);
        Master = _graph.AddNode(new MasterOutputNode { Inserts = new EffectChainRuntime(projectDocument.MasterEffects) });
        Metronome = _graph.AddNode(new MetronomeNode(projectDocument.TimeSignatureNumerator) { Meter = _meterMap });
        _metronomeDelay = _graph.AddNode(new LatencyDelayNode("Metronome delay"));
        _graph.Connect(Metronome, _metronomeDelay);
        _graph.Connect(_metronomeDelay, Master);

        foreach (ReturnBusDefinition busDefinition in projectDocument.ReturnBuses)
        {
            ChannelStripNode busStrip = _graph.AddNode(new ChannelStripNode(busDefinition.Name)
            {
                VolumeDecibels = busDefinition.VolumeDecibels,
                IsMuted = busDefinition.IsMuted,
                Inserts = new EffectChainRuntime(busDefinition.Effects),
            });
            LatencyDelayNode busDelay = _graph.AddNode(new LatencyDelayNode($"{busDefinition.Name} delay"));
            _graph.Connect(busStrip, busDelay);
            _graph.Connect(busDelay, Master);
            _returnBuses.Add(new ReturnBusRuntime(busDefinition, busStrip) { OutputDelay = busDelay });
        }

        BuildGroupBuses(projectDocument);

        foreach (TrackDefinition trackDefinition in projectDocument.Tracks)
        {
            InstrumentCreationResult creationResult = InstrumentFactory.Create(trackDefinition);
            InstrumentNode instrumentNode = _graph.AddNode(new InstrumentNode(trackDefinition.Name, creationResult.Instrument)
            {
                LevelTrim = InstrumentLevelCalibration.LinearTrim(trackDefinition),
                ArpeggiatorSettings = ToArpeggiatorSettings(trackDefinition.Arpeggiator),
                MidiEffectSettings = ToMidiEffectSettings(trackDefinition.MidiEffects, projectDocument),
                MidiTimingSettings = ToMidiTimingSettings(trackDefinition),
            });
            ChannelStripNode channelStrip = _graph.AddNode(new ChannelStripNode(trackDefinition.Name)
            {
                VolumeDecibels = trackDefinition.VolumeDecibels,
                Pan = trackDefinition.Pan,
                IsMuted = trackDefinition.IsMuted,
                Inserts = new EffectChainRuntime(trackDefinition.Effects),
                SourceLatency = () => instrumentNode.LatencySamples,
            });
            _graph.Connect(instrumentNode, channelStrip);
            AF.Mixer.Engine.Audio.AudioTrackNode? audioNode = null;
            if (trackDefinition.InstrumentKind == InstrumentKind.Audio)
            {
                audioNode = _graph.AddNode(new AF.Mixer.Engine.Audio.AudioTrackNode(trackDefinition.Name + " audio", LiveInput, _recordingWindow));
                _graph.Connect(audioNode, channelStrip);
            }

            LatencyDelayNode trackDelay = _graph.AddNode(new LatencyDelayNode($"{trackDefinition.Name} delay"));
            GroupBusRuntime? outputTarget = FindGroupBus(trackDefinition.OutputBusIdentifier);
            _graph.Connect(channelStrip, trackDelay);
            _graph.Connect(trackDelay, outputTarget is null ? Master : outputTarget.ChannelStrip);

            List<SendNode> sends = [];
            for (int busIndex = 0; busIndex < _returnBuses.Count; busIndex++)
            {
                SendNode sendNode = _graph.AddNode(new SendNode($"{trackDefinition.Name} → {_returnBuses[busIndex].Definition.Name}")
                {
                    Level = trackDefinition.SendLevel(busIndex),
                });
                _graph.Connect(channelStrip, sendNode);
                _graph.Connect(sendNode, _returnBuses[busIndex].ChannelStrip);
                sends.Add(sendNode);
            }

            _tracks.Add(new TrackRuntime(_tracks.Count, trackDefinition, instrumentNode, channelStrip, sends)
            {
                InstrumentLoadProblem = creationResult.LoadProblem,
                OutputDelay = trackDelay,
                OutputTarget = outputTarget,
                AudioNode = audioNode,
            });
            RefreshTrackInput(_tracks[^1]);
        }

        BuildSidechainDependencies();
        buildVoiceDependencies();
        BuildInstrumentBusSources();
        Master.VolumeDecibels = projectDocument.MasterVolumeDecibels;
        RefreshEffectBindings();
        RefreshVcaGroups();
        RefreshSoloState();
        RefreshSongEnd();
        foreach (TrackRuntime track in _tracks)
        {
            RefreshRondoMotion(track);
            RefreshLiveRondo(track);
        }
    }

    /// <summary>Das abgespielte Projekt.</summary>
    public ProjectDocument Project { get; }

    // Audiospuren als Kanal eines Instrument-Busses (AF Pads): Quelle setzen, Instrument vorher rechnen lassen.
    private void BuildInstrumentBusSources()
    {
        foreach (TrackRuntime track in _tracks)
        {
            if (track.AudioNode is not { } audioNode
                || !AF.Mixer.Engine.Audio.InstrumentBusTap.TryParse(track.Definition.InstrumentBusSource, out Guid sourceIdentifier, out int busIndex))
            {
                continue;
            }

            TrackRuntime? source = _tracks.FirstOrDefault(candidate => candidate.Definition.Identifier == sourceIdentifier && !candidate.IsAudioTrack);
            if (source is null || _graph.WouldCreateCycle(source.InstrumentNode, audioNode))
            {
                _routingProblems.Add($"Bus {busIndex + 1} → {track.Definition.Name}: source missing");
                continue;
            }

            _graph.AddDependency(source.InstrumentNode, audioNode);
            audioNode.BusSource = new AF.Mixer.Engine.Audio.InstrumentBusTap(source.InstrumentNode, busIndex);
        }
    }

    /// <summary>Spuren mit ihren Laufzeitobjekten.</summary>
    public IReadOnlyList<TrackRuntime> Tracks => _tracks;

    /// <summary>Master-Summe.</summary>
    public MasterOutputNode Master { get; }

    /// <summary>Return-Busse.</summary>
    public IReadOnlyList<ReturnBusRuntime> ReturnBuses => _returnBuses;

    /// <summary>Effekte der Master-Summe.</summary>
    public EffectChainRuntime MasterEffects => Master.Inserts!;

    /// <summary>Vorhören (Browser, Testton): wird hinter dem Master auf den Ausgang gemischt, nicht exportiert.</summary>
    public PreviewNode Preview { get; } = new();

    /// <summary>Rechenlast und Aussetzer des Audio-Threads.</summary>
    public PerformanceMonitor Performance { get; } = new();

    /// <summary>Anzahl der Audio-Threads (für die Last je Kern).</summary>
    public int AudioThreadCount => _scheduler.AudioThreadCount;

    /// <summary>Summierte Rechenzeit je Audio-Thread (Stopwatch-Ticks).</summary>
    public void CopyThreadBusyTicks(Span<long> destination) => _scheduler.CopyThreadBusyTicks(destination);

    /// <summary>
    /// Abhör-Korrektur in dB hinter dem Master (z. B. Lautheitsangleich beim A/B-Vergleich der Mix-Schnappschüsse,
    /// −120 = stumm für den Referenztrack des Master-Assistenten). Wirkt nur auf das Abhören, nicht auf Messung und Export.
    /// </summary>
    public double MonitorTrimDecibels
    {
        get => Volatile.Read(ref _monitorTrimDecibels);
        set
        {
            double clampedValue = Math.Clamp(value, -120.0, 24.0);
            Volatile.Write(ref _monitorTrimDecibels, clampedValue);
            Volatile.Write(ref _monitorTrimGain, (float)Math.Pow(10.0, clampedValue / 20.0));
        }
    }

    /// <summary>Metronom (wird in die Master-Summe gemischt).</summary>
    public MetronomeNode Metronome { get; }

    /// <summary>
    /// True (Standard): Die Wiedergabe hält am Song-Ende an und springt an den Anfang zurück.
    /// Während der Aufnahme ausgeschaltet, damit über das Ende hinaus weitergespielt werden kann.
    /// </summary>
    public bool StopsAtSongEnd
    {
        get => _stopsAtSongEnd;
        set => _stopsAtSongEnd = value;
    }

    /// <summary>Song-Ende in Schlägen (Ende des letzten Clips oder Abschnitts).</summary>
    public double SongEndBeat => Volatile.Read(ref _songEndBeat);

    /// <summary>Verzögerung zwischen Berechnung und Hörbarkeit (vom Audiogerät gemeldet), für die Aufnahme.</summary>
    public double OutputLatencySeconds { get; set; }

    /// <summary>Abtastrate nach <see cref="Prepare"/>.</summary>
    public double SampleRate => _sampleRate;

    /// <summary>Größte Blocklänge der Wiedergabe.</summary>
    public int MaximumBlockSize => _maximumBlockSize;

    /// <summary>True, wenn der Transport läuft.</summary>
    public bool IsPlaying => _isPlaying;

    /// <summary>Anzahl der Worker-Threads des Schedulers.</summary>
    public int WorkerThreadCount => _scheduler.WorkerThreadCount;

    /// <summary>True: Engine der Audioausgabe (Worker mit Echtzeit-Vorrang); false bei Export, Einfrieren und Vorausberechnung.</summary>
    public bool UsesRealtimeThreads => _scheduler.IsRealtime;

    /// <summary>Wiedergabeposition in Samples.</summary>
    public long PositionSamples => Interlocked.Read(ref _positionSamples);

    /// <summary>Wiedergabeposition in Schlägen.</summary>
    public double PositionBeats => SampleToBeat(PositionSamples);

    /// <summary>Position nach einem angeforderten, vom Audio-Thread noch nicht ausgeführten Sprung (sonst die Wiedergabeposition).</summary>
    public double TargetPositionBeats
    {
        get
        {
            long pendingSeek = Interlocked.Read(ref _pendingSeekSample);
            return pendingSeek != NoPendingSeek ? SampleToBeat(pendingSeek) : PositionBeats;
        }
    }

    /// <summary>Samples pro Schlag beim Tempo an der Wiedergabeposition.</summary>
    public double SamplesPerBeat => _sampleRate * 60.0 / Volatile.Read(ref _tempoMap).TempoAt(PositionBeats);

    /// <summary>Tempokarte (Anfangstempo und Tempowechsel); wird bei Änderungen ausgetauscht.</summary>
    public TempoMap TempoMap => Volatile.Read(ref _tempoMap);

    /// <summary>Taktartkarte (Anfangstaktart und Wechsel).</summary>
    public MeterMap MeterMap => Volatile.Read(ref _meterMap);

    /// <summary>Sample-Position eines Schlags (mit Tempowechseln).</summary>
    public long BeatToSample(double beat) => Volatile.Read(ref _tempoMap).BeatToSample(beat, _sampleRate);

    /// <summary>Schlag an einer Sample-Position (mit Tempowechseln).</summary>
    public double SampleToBeat(double sample) => Volatile.Read(ref _tempoMap).SampleToBeat(sample, _sampleRate);

    /// <summary>
    /// Übernimmt geänderte Tempo- und Taktartwechsel aus dem Projekt (UI-Thread). Die Wiedergabe bleibt auf demselben
    /// Schlag; Noten und Automation folgen sofort, Audio-Clips nach <see cref="RefreshAudioClipsAsync"/>.
    /// </summary>
    public void RefreshTempoMap()
    {
        double positionBeats = PositionBeats;
        long pendingSeek = Interlocked.Read(ref _pendingSeekSample);
        double pendingSeekBeats = pendingSeek == NoPendingSeek ? positionBeats : SampleToBeat(pendingSeek);
        MeterMap meterMap = MeterMap.FromProject(Project);
        Volatile.Write(ref _meterMap, meterMap);
        Metronome.Meter = meterMap;
        Metronome.BeatsPerBar = Project.TimeSignatureNumerator;
        TempoMap tempoMap = TempoMap.FromProject(Project);
        Volatile.Write(ref _tempoMap, tempoMap);
        long newPosition = tempoMap.BeatToSample(positionBeats, _sampleRate);
        Interlocked.Exchange(ref _positionSamples, newPosition);
        RequestSeek(tempoMap.BeatToSample(pendingSeekBeats, _sampleRate));
    }

    /// <summary>Schaltet Solo einer Spur und berechnet, welche Spuren dadurch verstummen.</summary>
    public void SetTrackSolo(TrackRuntime track, bool isSoloed)
    {
        track.Definition.IsSoloed = isSoloed;
        RefreshSoloState();
    }

    /// <summary>Überträgt Fader und Stumm der VCA-Gruppen auf die Kanalzüge ihrer Spuren (UI-Thread).</summary>
    public void RefreshVcaGroups()
    {
        foreach (TrackRuntime track in _tracks)
        {
            Guid vcaIdentifier = track.Definition.VcaGroupIdentifier;
            VcaGroupDefinition? vca = vcaIdentifier == Guid.Empty ? null : Project.VcaGroups.FirstOrDefault(group => group.Identifier == vcaIdentifier);
            track.ChannelStrip.VcaOffsetDecibels = vca?.VolumeDecibels ?? 0.0;
            track.ChannelStrip.IsVcaMuted = vca?.IsMuted ?? false;
        }
    }

    /// <summary>
    /// Setzt die Solo-Unterdrückung aller Spuren: Ist mindestens eine Spur solo, sind alle übrigen still.
    /// </summary>
    public void RefreshSoloState()
    {
        bool isAnyTrackSoloed = _tracks.Any(track => track.Definition.IsSoloed);
        foreach (TrackRuntime track in _tracks)
        {
            track.ChannelStrip.IsSoloSuppressed = isAnyTrackSoloed && !track.Definition.IsSoloed;
        }
    }

    /// <summary>Setzt den Send-Pegel einer Spur zu einem Return-Bus (und speichert ihn im Projekt).</summary>
    public void SetSendLevel(TrackRuntime track, int busIndex, double level)
    {
        if (!_tracks.Contains(track))
        {
            return;
        }

        track.Definition.SetSendLevel(busIndex, level);
        if (busIndex < track.Sends.Count)
        {
            track.Sends[busIndex].Level = level;
        }
    }

    /// <summary>Übernimmt die Arpeggiator-Einstellungen aus dem Projekt (wirkt ab dem nächsten Block).</summary>
    public void RefreshArpeggiator(TrackRuntime track)
    {
        if (_tracks.Contains(track))
        {
            track.InstrumentNode.ArpeggiatorSettings = ToArpeggiatorSettings(track.Definition.Arpeggiator);
        }
    }

    /// <summary>Übernimmt die MIDI-Effekte aller Spuren (nach Änderung oder Tonartwechsel; wirkt ab dem nächsten Block).</summary>
    public void RefreshMidiEffects()
    {
        foreach (TrackRuntime track in _tracks)
        {
            track.InstrumentNode.MidiEffectSettings = ToMidiEffectSettings(track.Definition.MidiEffects, Project);
            track.InstrumentNode.MidiTimingSettings = ToMidiTimingSettings(track.Definition);
        }
    }

    /// <summary>Übersetzt die gespeicherten MIDI-Effekte (Tonart aus dem Projekt).</summary>
    public static MidiEffectSettings ToMidiEffectSettings(MidiEffectsDefinition? definition, ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (definition is null || !definition.IsEnabled)
        {
            return MidiEffectSettings.Disabled;
        }

        return new(
            true,
            Math.Clamp(definition.TransposeSemitones, -24, 24),
            (MidiChordMode)Math.Clamp(definition.ChordMode, 0, (int)MidiChordMode.DiatonicSeventh),
            definition.IsScaleLocked,
            project.KeyRootPitchClass,
            project.KeyIsMinor,
            Math.Clamp(definition.VelocityCurve, -1.0, 1.0),
            Math.Clamp(definition.VelocityRandom, 0.0, 1.0),
            Math.Clamp(definition.VelocityMinimum, 0.0, 1.0),
            Math.Clamp(definition.VelocityMaximum, 0.0, 1.0));
    }

    /// <summary>Übersetzt Humanizer, Groove und das Anschlagen von Akkorden einer Spur.</summary>
    public static MidiTimingSettings ToMidiTimingSettings(TrackDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        HumanizerDefinition humanizer = definition.Humanizer ?? new HumanizerDefinition();
        GrooveDefinition groove = definition.Groove ?? new GrooveDefinition();
        MidiEffectsDefinition? midiEffects = definition.MidiEffects;
        bool isStrumming = midiEffects is { IsEnabled: true, StrumMilliseconds: > 0.0 };
        if (!humanizer.IsEnabled && !groove.IsEnabled && !isStrumming)
        {
            return MidiTimingSettings.Neutral;
        }

        return new(
            humanizer.IsEnabled,
            Math.Clamp(humanizer.TimingMilliseconds, 0.0, 50.0),
            Math.Clamp(humanizer.Velocity, 0.0, 1.0),
            Math.Clamp(humanizer.Length, 0.0, 1.0),
            groove.IsEnabled,
            (GrooveTemplate)Math.Clamp(groove.Template, 0, (int)GrooveTemplate.Backbeat),
            Math.Clamp(groove.Amount, 0.0, 1.0),
            Math.Clamp(groove.Accent, 0.0, 1.0),
            isStrumming ? Math.Clamp(midiEffects!.StrumMilliseconds, 0.0, 120.0) : 0.0,
            (StrumDirection)Math.Clamp(midiEffects?.StrumDirection ?? 0, 0, 2));
    }

    /// <summary>Übersetzt die gespeicherten Arpeggiator-Einstellungen.</summary>
    public static ArpeggiatorSettings ToArpeggiatorSettings(ArpeggiatorDefinition definition) => new(
        definition.IsEnabled,
        (ArpeggiatorMode)Math.Clamp(definition.Mode, 0, 4),
        definition.RateIndex,
        Math.Clamp(definition.Octaves, 1, 4),
        Math.Clamp(definition.Gate, 0.05, 1.0));

    /// <summary>Berechnet das Song-Ende neu (nach dem Bearbeiten von Clips oder Abschnitten).</summary>
    public void RefreshSongEnd() => Volatile.Write(ref _songEndBeat, Project.CalculateLengthInBeats());

    /// <summary>
    /// Übernimmt geänderte Clips einer Spur in die Wiedergabe. Im UI-Thread aufrufen, nachdem das Modell geändert wurde;
    /// wirkt ab dem nächsten Audio-Block, auch während der Wiedergabe.
    /// </summary>
    /// <param name="track">Spur.</param>
    /// <param name="letsNotesRing">
    /// Gerade klingende Töne spielen zu Ende, statt abzubrechen (AF Rondo: Regler lassen sich ohne Lücken drehen).
    /// </param>
    public void RebuildTrackSequence(TrackRuntime track, bool letsNotesRing = false)
    {
        track.SchedulePendingSequence(new NoteEventSequence(track.Definition.Clips) { LetsPreviousNotesRing = letsNotesRing });
        RefreshRondoMotion(track);
        RefreshSongEnd();
        refreshNoteAudition(track);
    }

    /// <summary>
    /// Spielt eine Note live auf einer Spur (MIDI-Keyboard, Computer-Tastatur, Vorhören).
    /// Darf von jedem Thread aufgerufen werden; wirkt ab dem nächsten Audio-Block.
    /// </summary>
    public bool SendLiveNote(TrackRuntime track, bool isNoteOn, int noteNumber, double velocity, int channel = 0)
    {
        LiveNoteMessage liveNote = new(
            track.TrackIndex,
            isNoteOn ? MidiEventType.NoteOn : MidiEventType.NoteOff,
            Math.Clamp(noteNumber, 0, 127),
            isNoteOn ? (float)Math.Clamp(velocity, 0.0, 1.0) : 0f,
            channel & 15);
        return _liveNoteQueue.TryEnqueue(in liveNote);
    }

    /// <summary>
    /// Sendet einen Regler live an eine Spur: Haltepedal, Modulationsrad, Blaswandler, Slide, Aftertouch (Wert 0 bis 1)
    /// oder Tonhöhenrad (Wert −1 bis +1). Polyfoner Aftertouch nennt die Taste. Von jedem Thread aus aufrufbar.
    /// </summary>
    public bool SendLiveController(TrackRuntime track, MidiEventType controllerType, double controllerValue, int noteNumber = 0, int channel = 0)
    {
        LiveNoteMessage controllerMessage = new(track.TrackIndex, controllerType, Math.Clamp(noteNumber, 0, 127), Math.Clamp((float)controllerValue, MidiEvent.MinimumValue(controllerType), MidiEvent.MaximumValue(controllerType)), channel & 15);
        return _liveNoteQueue.TryEnqueue(in controllerMessage);
    }

    /// <summary>
    /// Erzeugt das Instrument für die (geänderte) Definition einer Spur und bereitet es vor. Kann Dateien lesen –
    /// bei Samplern in einem Hintergrund-Thread aufrufen. Danach mit <see cref="ReplaceTrackInstrument"/> einsetzen.
    /// </summary>
    public InstrumentCreationResult CreatePreparedInstrument(TrackDefinition trackDefinition)
    {
        InstrumentCreationResult creationResult = InstrumentFactory.Create(trackDefinition);
        creationResult.Instrument.Prepare(_sampleRate, _maximumBlockSize);
        return creationResult;
    }

    /// <summary>
    /// Überträgt geänderte Schnellregler (<see cref="TrackDefinition.InstrumentMacros"/>) live auf das Instrument
    /// der Spur; laufende Töne klingen weiter.
    /// </summary>
    public void RefreshInstrumentMacros(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (_tracks.Contains(track))
        {
            track.InstrumentNode.ScheduleParameterUpdate(InstrumentFactory.CreateParameters(track.Definition), InstrumentLevelCalibration.LinearTrim(track.Definition));
        }
    }

    /// <summary>
    /// Lädt vorübergehend die Klangparameter einer anderen Definition in das Instrument einer Spur
    /// (Vergleich mit dem unveränderten Preset). Die Spurdefinition bleibt unverändert;
    /// <see cref="RefreshInstrumentMacros"/> stellt den gespeicherten Klang wieder her.
    /// </summary>
    public void AuditionInstrumentParameters(TrackRuntime track, TrackDefinition soundDefinition)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(soundDefinition);
        if (_tracks.Contains(track) && soundDefinition.InstrumentKind == track.Definition.InstrumentKind)
        {
            track.InstrumentNode.ScheduleParameterUpdate(InstrumentFactory.CreateParameters(soundDefinition), InstrumentLevelCalibration.LinearTrim(soundDefinition));
        }
    }

    /// <summary>
    /// Spielt einen Klang zum Vorhören (Browser): eigenes Instrument, neben dem Song, nicht im Export.
    /// Liefert das Ladeproblem des Klangs (null = in Ordnung).
    /// </summary>
    /// <param name="soundDefinition">Spurdefinition mit Instrument, Preset und Daten des Klangs.</param>
    /// <param name="phrase">Noten der Vorhör-Phrase (Schläge ab Start).</param>
    public string? StartPreview(TrackDefinition soundDefinition, IReadOnlyList<NoteDefinition> phrase)
    {
        ArgumentNullException.ThrowIfNull(soundDefinition);
        ArgumentNullException.ThrowIfNull(phrase);
        InstrumentCreationResult creationResult = CreatePreparedInstrument(soundDefinition);
        List<(long Sample, MidiEvent Event)> scheduledEvents = [];
        double samplesPerBeat = SamplesPerBeat;
        foreach (NoteDefinition note in phrase)
        {
            long startSample = (long)Math.Round(note.StartBeat * samplesPerBeat);
            long endSample = (long)Math.Round((note.StartBeat + note.LengthBeats) * samplesPerBeat);
            scheduledEvents.Add((startSample, new MidiEvent(0, MidiEventType.NoteOn, note.NoteNumber, (float)note.Velocity)));
            scheduledEvents.Add((Math.Max(startSample + 1, endSample), new MidiEvent(0, MidiEventType.NoteOff, note.NoteNumber, 0f)));
        }

        scheduledEvents.Sort((first, second) => first.Sample != second.Sample
            ? first.Sample.CompareTo(second.Sample)
            : (first.Event.EventType == MidiEventType.NoteOff ? 0 : 1).CompareTo(second.Event.EventType == MidiEventType.NoteOff ? 0 : 1));
        Preview.Start(creationResult.Instrument, [.. scheduledEvents.Select(entry => entry.Event)], [.. scheduledEvents.Select(entry => entry.Sample)], 0, InstrumentLevelCalibration.LinearTrim(soundDefinition));
        return creationResult.LoadProblem;
    }

    /// <summary>Spielt einen Testton (Einrichtung, Audio-Einstellungen).</summary>
    public void StartTestTone(double frequencyHz = 440.0, double durationSeconds = 1.5) => Preview.StartTestTone(frequencyHz, durationSeconds);

    /// <summary>Beendet das Vorhören.</summary>
    public void StopPreview() => Preview.Stop();

    /// <summary>
    /// Übernimmt geänderte Einstellungen des AF GMSynth (Klangbank, Betriebsart, Stimmen) für alle seine Spuren: die
    /// Bank wird neu geladen und jedes Instrument neu gebaut. Liest Dateien – nicht im Audio-Thread aufrufen.
    /// </summary>
    /// <param name="force">True: auch bei gleichen Einstellungen (eine Bank-Datei wurde ersetzt).</param>
    public void RefreshGeneralMidi(bool force = false)
    {
        if (!GmBankLocator.Configure(Project.GeneralMidi, force))
        {
            return;
        }

        foreach (TrackRuntime track in _tracks)
        {
            if (track.Definition.InstrumentKind == InstrumentKind.GmSynth)
            {
                InstrumentCreationResult creationResult = CreatePreparedInstrument(track.Definition);
                ReplaceTrackInstrument(track, creationResult.Instrument);
                track.InstrumentLoadProblem = creationResult.LoadProblem;
            }
        }
    }

    /// <summary>Setzt ein vorbereitetes Instrument in eine Spur ein (wirkt ab dem nächsten Block, auch während der Wiedergabe).</summary>
    public void ReplaceTrackInstrument(TrackRuntime track, IInstrument preparedInstrument)
    {
        if (_tracks.Contains(track))
        {
            track.InstrumentNode.ScheduleInstrumentReplacement(preparedInstrument, InstrumentLevelCalibration.LinearTrim(track.Definition));
        }
    }

    /// <summary>
    /// Schätzt die gerade hörbare Position in Schlägen – genauer als <see cref="PositionBeats"/>, das nur blockweise
    /// springt. Berücksichtigt die Zeit seit dem letzten Audio-Aufruf und die Ausgabelatenz. Für die Aufnahme.
    /// </summary>
    public double EstimateAudiblePositionBeats()
    {
        long callStartSample = Interlocked.Read(ref _renderCallStartSample);
        long callStartTimestamp = Interlocked.Read(ref _renderCallStartTimestamp);
        int callFrameCount = Volatile.Read(ref _renderCallFrameCount);
        if (!_isPlaying || callStartTimestamp == 0)
        {
            return PositionBeats;
        }

        double elapsedSeconds = Stopwatch.GetElapsedTime(callStartTimestamp).TotalSeconds;
        double elapsedSamples = Math.Min(elapsedSeconds * _sampleRate, callFrameCount * 2.0);
        double audibleSample = callStartSample + elapsedSamples - (OutputLatencySeconds * _sampleRate);
        return Math.Max(0.0, SampleToBeat(audibleSample));
    }

    /// <summary>Bereitet Graph und Puffer vor. Nicht im Echtzeit-Thread aufrufen.</summary>
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        // Neues Gerät mit anderer Abtastrate: die musikalische Position (in Schlägen) bleibt erhalten.
        bool wasPreparedBefore = _compiledGraph is not null;
        double previousSampleRate = _sampleRate;
        double previousPositionBeats = PositionBeats;
        long previousPendingSeek = Interlocked.Read(ref _pendingSeekSample);
        _sampleRate = sampleRate;
        _maximumBlockSize = maximumBlockSize;
        foreach (AudioNode node in _graph.Nodes)
        {
            node.Prepare(sampleRate, maximumBlockSize);
        }

        Preview.Prepare(sampleRate, maximumBlockSize);
        Playground.Prepare(sampleRate, maximumBlockSize);
        if (Volatile.Read(ref _padsCapture) is { } capture && (Math.Abs(capture.SampleRate - sampleRate) > 0.5 || maximumBlockSize > _padsCaptureBlockSize))
        {
            // Andere Abtastrate oder größere Blöcke: neue Puffer (der Rückblick beginnt von vorn).
            _padsCaptureBlockSize = maximumBlockSize;
            Volatile.Write(ref _padsCapture, new Audio.PadsCapture(sampleRate, maximumBlockSize));
        }

        _compiledGraph = _graph.Compile(Master);
        _scheduler.PrepareFor(_compiledGraph);
        MonitorProtection.Prepare(sampleRate);
        RefreshVoices();
        RefreshLatencyCompensation();
        Interlocked.Exchange(ref _renderCallStartTimestamp, 0);

        if (wasPreparedBefore && Math.Abs(previousSampleRate - sampleRate) > 0.5)
        {
            long convertedPosition = BeatToSample(previousPositionBeats);
            Interlocked.Exchange(ref _positionSamples, convertedPosition);
            long convertedSeekTarget = previousPendingSeek == NoPendingSeek
                ? convertedPosition
                : (long)Math.Round(previousPendingSeek * sampleRate / previousSampleRate);
            RequestSeek(convertedSeekTarget);
        }
    }

    /// <summary>
    /// Zeitpunkt (<see cref="Stopwatch.GetTimestamp"/>) des letzten Abrufs durch das Audiogerät; 0, wenn seit dem
    /// letzten <see cref="Prepare"/> noch keiner kam. Damit erkennt die Oberfläche ein verstummtes Gerät.
    /// </summary>
    public long LastRenderTimestamp => Interlocked.Read(ref _renderCallStartTimestamp);

    /// <summary>Startet die Wiedergabe ab der aktuellen Position.</summary>
    public void Play()
    {
        // Einen bereits angeforderten Sprung nicht überschreiben; sonst ab der aktuellen Position starten.
        Interlocked.CompareExchange(ref _pendingSeekSample, PositionSamples, NoPendingSeek);
        _isPlaying = true;
    }

    /// <summary>Hält an; klingende Töne werden losgelassen (ihre Ausklingphase bleibt hörbar).</summary>
    public void Stop()
    {
        Interlocked.Exchange(ref _countInRemaining, 0);
        _isPlaying = false;
        _stopRequested = true;
    }

    /// <summary>True, solange der Vorzähler läuft (Transport wartet, Metronom zählt ein).</summary>
    public bool IsCountingIn => _isPlaying && Interlocked.Read(ref _countInRemaining) > 0;

    /// <summary>
    /// Startet mit Vorzähler: zuerst <paramref name="bars"/> Takte Metronom (Zählzeiten der Taktart an der Startposition,
    /// erster Schlag betont), dann läuft die Wiedergabe ab der Position los. Ohne Takte wie <see cref="Play"/>.
    /// </summary>
    public void PlayWithCountIn(int bars)
    {
        if (bars <= 0 || _isPlaying)
        {
            Play();
            return;
        }

        long pendingSeek = Interlocked.Read(ref _pendingSeekSample);
        double startBeat = SampleToBeat(pendingSeek != NoPendingSeek ? pendingSeek : PositionSamples);
        MeterSegment meter = Volatile.Read(ref _meterMap).SegmentAtBeat(startBeat);
        double samplesPerUnit = meter.BeatUnitBeats * 60.0 / Volatile.Read(ref _tempoMap).TempoAt(startBeat) * _sampleRate;
        _countInClicksPerBar = meter.Numerator;
        _countInInterval = Math.Max(1, (long)Math.Round(samplesPerUnit));
        _countInUntilClick = 0;
        _countInClickIndex = 0;
        Interlocked.Exchange(ref _countInRemaining, Math.Max(1, (long)Math.Round(bars * meter.Numerator * samplesPerUnit)));
        Play();
    }

    /// <summary>Aufnahmefenster aller Audiospuren (Punch, Vorlauf).</summary>
    public AF.Mixer.Engine.Audio.RecordingWindow RecordingWindow => _recordingWindow;

    /// <summary>Begrenzt die Aufnahme auf einen Bereich in Schlägen (null = offen).</summary>
    public void SetRecordingWindow(double? startBeat, double? endBeat)
        => _recordingWindow.Set(startBeat is double start ? BeatToSample(start) : null, endBeat is double end ? BeatToSample(end) : null);

    /// <summary>Springt an eine Position in Schlägen.</summary>
    public void SeekToBeat(double beatPosition) => RequestSeek(BeatToSample(Math.Max(0.0, beatPosition)));

    /// <summary>Schaltet eine Wiedergabeschleife ein (Ende größer als Anfang) oder aus.</summary>
    public void SetLoop(bool isEnabled, double startBeat = 0.0, double endBeat = 0.0)
    {
        _loopStartBeat = Math.Max(0.0, startBeat);
        _loopEndBeat = Math.Max(_loopStartBeat, endBeat);
        _isLooping = isEnabled && _loopEndBeat > _loopStartBeat;
    }

    /// <summary>
    /// Klangerzeugung des Spielplatzes: eigene Klangkörper neben dem Song, hörbar am Ausgang und als Aufnahmequelle
    /// für Audiospuren (nicht im Export).
    /// </summary>
    public Playground.PlaygroundEngine Playground { get; } = new();

    /// <summary>
    /// Meldet Summe und Klangkörper des Spielplatzes als Aufnahmequellen an (Schlüssel wie
    /// <see cref="RecordingSourceDefinition.SourceKey"/>) und alte Körper ab. Nach jeder Änderung der Körper aufrufen.
    /// </summary>
    public void RefreshPlaygroundSources()
    {
        string masterKey = new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground }.SourceKey();
        HashSet<string> wanted = new(StringComparer.Ordinal) { masterKey };
        lock (_inputSourceLock)
        {
            _inputSourcesByKey[masterKey] = Playground.Output;
            foreach (Playground.PlaygroundBodyRuntime body in Playground.Bodies)
            {
                string key = new RecordingSourceDefinition { Kind = RecordingSourceKind.Playground, Identifier = body.Identifier.ToString("D") }.SourceKey();
                _inputSourcesByKey[key] = body.Output;
                wanted.Add(key);
            }

            string prefix = RecordingSourceKind.Playground + ":";
            foreach (string stale in _inputSourcesByKey.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal) && !wanted.Contains(key)).ToList())
            {
                _inputSourcesByKey.Remove(stale);
            }

            Volatile.Write(ref _extraInputs, [.. _inputSourcesByKey.Values.Distinct()]);
        }

        RefreshAllTrackInputs();
    }

    /// <summary>Aufnahme für AF Pads (Rückblick und Aufnahme aufs Pad); null, solange nicht eingeschaltet.</summary>
    public Audio.PadsCapture? PadsCapture => Volatile.Read(ref _padsCapture);

    /// <summary>
    /// Schaltet die Aufnahme für AF Pads ein (legt 2 × 60 s Stereo-Puffer an, etwa 46 MB bei 48 kHz); danach hält die
    /// Engine die letzten 60 Sekunden von Eingang und Summe im Speicher. Mehrfacher Aufruf liefert dieselbe Aufnahme.
    /// </summary>
    public Audio.PadsCapture EnablePadsCapture()
    {
        if (Volatile.Read(ref _padsCapture) is { } existing)
        {
            return existing;
        }

        _padsCaptureBlockSize = Math.Max(_maximumBlockSize, 1);
        Audio.PadsCapture capture = new(_sampleRate, _padsCaptureBlockSize);
        return Interlocked.CompareExchange(ref _padsCapture, capture, null) ?? capture;
    }

    /// <summary>Schaltet die Aufnahme für AF Pads aus und gibt den Speicher frei.</summary>
    public void DisablePadsCapture() => Volatile.Write(ref _padsCapture, null);

    /// <summary>
    /// Füllt einen Stereo-Puffer (verschachtelt L, R, L, R …). Läuft im Audio-Thread; keine Allokationen.
    /// </summary>
    public void RenderInterleaved(Span<float> interleavedOutput)
    {
        CompiledAudioGraph compiledGraph = _compiledGraph ?? throw new InvalidOperationException("Prepare must be called first.");
        int totalFrameCount = interleavedOutput.Length / 2;
        int renderedFrameCount = 0;
        long renderStartTimestamp = Stopwatch.GetTimestamp();
        Performance.ReportCallbackStart(renderStartTimestamp, totalFrameCount / _sampleRate);
        Interlocked.Exchange(ref _renderCallStartSample, _positionSamples);
        Volatile.Write(ref _renderCallFrameCount, totalFrameCount);
        Interlocked.Exchange(ref _renderCallStartTimestamp, renderStartTimestamp);
        while (renderedFrameCount < totalFrameCount)
        {
            ApplyPendingCommands();
            if (AppliesMacrosSynchronously)
            {
                ApplyMacroAutomation(SampleToBeat(_positionSamples));
            }

            AdoptPendingSequences();
            QueueLiveNotes();
            int blockFrameCount = Math.Min(_maximumBlockSize, totalFrameCount - renderedFrameCount);
            long blockStartSample = _positionSamples;
            bool isPlaying = _isPlaying;
            TempoMap tempoMap = Volatile.Read(ref _tempoMap);
            MeterMap meterMap = Volatile.Read(ref _meterMap);

            // Vorzähler: Der Transport steht, nur das Metronom zählt ein; danach läuft die Wiedergabe im selben Block weiter.
            long countInRemaining = isPlaying ? Interlocked.Read(ref _countInRemaining) : 0;
            bool isCountingIn = countInRemaining > 0;
            if (isCountingIn)
            {
                blockFrameCount = (int)Math.Min(blockFrameCount, countInRemaining);
                while (_countInUntilClick < blockFrameCount)
                {
                    Metronome.ScheduleCountInClick((int)_countInUntilClick, _countInClickIndex % Math.Max(1, _countInClicksPerBar) == 0);
                    _countInClickIndex++;
                    _countInUntilClick += _countInInterval;
                }

                _countInUntilClick -= blockFrameCount;
                isPlaying = false;
            }

            if (isPlaying && _isLooping)
            {
                long loopEndSample = tempoMap.BeatToSample(_loopEndBeat, _sampleRate);
                long framesUntilLoopEnd = loopEndSample - blockStartSample;
                if (framesUntilLoopEnd > 0)
                {
                    blockFrameCount = (int)Math.Min(blockFrameCount, framesUntilLoopEnd);
                }
            }

            if (isPlaying)
            {
                blockFrameCount = LimitBlockToPendingLaunches(blockStartSample, blockFrameCount);
                ActivateDueLaunches(blockStartSample);
            }

            blockFrameCount = processClipAudition(blockFrameCount, tempoMap);
            ProcessDemos(blockFrameCount);
            Playground.Process(blockStartSample, blockFrameCount, isPlaying, tempoMap);
            LiveInput.BeginBlock(blockFrameCount);
            BeginExtraInputBlocks(blockFrameCount);
            Playground.CaptureInput(LiveInput, blockFrameCount);
            beginLiveVoices(blockStartSample, blockFrameCount);
            if (isPlaying)
            {
                foreach (TrackRuntime track in _tracks)
                {
                    if (track.Launcher.ActiveClip is not null)
                    {
                        QueueLauncherEvents(track, blockStartSample, blockFrameCount);
                    }
                    else
                    {
                        track.QueueSequenceEvents(blockStartSample, blockFrameCount, tempoMap, _sampleRate);
                    }
                }
            }

            double blockTempo = tempoMap.TempoAt(tempoMap.SampleToBeat(blockStartSample, _sampleRate));
            ProcessContext context = new(_sampleRate, blockFrameCount, blockStartSample, blockTempo, isPlaying, tempoMap, meterMap);
            _scheduler.ProcessBlock(compiledGraph, in context);
            Preview.Process(in context);
            CopyMasterToInterleaved(compiledGraph.OutputNode, Preview, Volatile.Read(ref _monitorTrimGain), interleavedOutput.Slice(renderedFrameCount * 2, blockFrameCount * 2), blockFrameCount);
            Playground.MixInto(interleavedOutput.Slice(renderedFrameCount * 2, blockFrameCount * 2), blockFrameCount);
            if (Volatile.Read(ref _padsCapture) is { } padsCapture)
            {
                Buffers.AudioBuffer masterOutput = compiledGraph.OutputNode.OutputBuffer;
                padsCapture.Process(LiveInput, masterOutput.GetChannel(0, blockFrameCount), masterOutput.GetChannel(1, blockFrameCount), _tracks, blockFrameCount);
            }

            Volatile.Read(ref _latencyProbe)?.Process(interleavedOutput.Slice(renderedFrameCount * 2, blockFrameCount * 2), LiveInput, blockFrameCount);
            if (_isCueRenderActive)
            {
                MixCueBlock(interleavedOutput.Slice(renderedFrameCount * 2, blockFrameCount * 2), renderedFrameCount, blockFrameCount);
            }

            if (isCountingIn)
            {
                Interlocked.CompareExchange(ref _countInRemaining, Math.Max(0, countInRemaining - blockFrameCount), countInRemaining);
            }

            if (isPlaying)
            {
                long nextPosition = blockStartSample + blockFrameCount;
                if (_isLooping && nextPosition >= tempoMap.BeatToSample(_loopEndBeat, _sampleRate))
                {
                    ReleaseAllNotes();
                    long loopEndPosition = nextPosition;
                    nextPosition = tempoMap.BeatToSample(_loopStartBeat, _sampleRate);
                    SeekSequences(nextPosition);
                    ReanchorLaunchers(loopEndPosition, nextPosition);
                }

                else if (!_isLooping && _stopsAtSongEnd && !IsAnyLauncherActive && HasCrossedSongEnd(blockStartSample, nextPosition))
                {
                    // Song zu Ende: anhalten und für das nächste Abspielen an den Anfang springen.
                    _isPlaying = false;
                    ReleaseAllNotes();
                    nextPosition = 0;
                    SeekSequences(nextPosition);
                }

                Interlocked.Exchange(ref _positionSamples, nextPosition);
            }

            renderedFrameCount += blockFrameCount;
        }

        if (_isMonitorProtectionEnabled)
        {
            MonitorProtection.Process(interleavedOutput);
        }

        Performance.Report(Stopwatch.GetElapsedTime(renderStartTimestamp).TotalSeconds, totalFrameCount / _sampleRate);
    }

    /// <summary>Abhörschutz am Ausgang (Zähler für die Anzeige); wirkt nur, wenn <see cref="IsMonitorProtectionEnabled"/> gesetzt ist.</summary>
    public MonitorProtector MonitorProtection { get; } = new();

    /// <summary>
    /// Schaltet den Abhörschutz ein: nur für die Engine der Audioausgabe gedacht. Export, Einfrieren und Messungen lassen
    /// ihn aus (Vorgabe) – dort soll das Ergebnis unverändert bleiben.
    /// </summary>
    public bool IsMonitorProtectionEnabled
    {
        get => _isMonitorProtectionEnabled;
        set => _isMonitorProtectionEnabled = value;
    }

    /// <summary>Engine für Export und Vorausberechnung: Plugins bekommen eine eigene Sandbox (<see cref="RenderScope"/>).</summary>
    public static PlaybackEngine CreateOffline(ProjectDocument projectDocument, int? workerThreadCount = null)
    {
        using IDisposable scope = RenderScope.BeginOffline();
        return new PlaybackEngine(projectDocument, workerThreadCount);
    }

    /// <summary>
    /// Schreibt den Zustand aller Plugins (Effekte und Instrumente) in die Projektdefinitionen – vor dem Speichern
    /// im UI-Thread aufrufen.
    /// </summary>
    public void CapturePluginStates()
    {
        foreach (TrackRuntime track in _tracks)
        {
            track.Effects.CaptureStates();
            if (track.InstrumentNode.Instrument is Dsp.IStatefulProcessor stateful && stateful.CaptureState() is string state)
            {
                track.Definition.InstrumentData = state;
            }
        }

        foreach (ReturnBusRuntime returnBus in _returnBuses)
        {
            returnBus.Effects.CaptureStates();
        }

        foreach (GroupBusRuntime groupBus in _groupBuses)
        {
            groupBus.Effects.CaptureStates();
        }

        MasterEffects.CaptureStates();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        StopMacroThread();
        _scheduler.Dispose();
        Preview.Dispose();
        foreach (AudioNode node in _graph.Nodes)
        {
            node.Dispose();
        }
    }

    /// <summary>Nur das Überschreiten zählt: Wer hinter dem Ende startet, kann weiter abspielen.</summary>
    private bool HasCrossedSongEnd(long blockStartSample, long nextPosition)
    {
        long songEndSample = BeatToSample(SongEndBeat);
        return songEndSample > 0 && blockStartSample < songEndSample && nextPosition >= songEndSample;
    }

    private void AdoptPendingSequences()
    {
        double currentBeat = SampleToBeat(_positionSamples);
        foreach (TrackRuntime track in _tracks)
        {
            if (track.TryAdoptPendingSequence(currentBeat))
            {
                // Noten der alten Sequenz loslassen, damit nach dem Bearbeiten keine hängen bleiben.
                track.InstrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
            }
        }
    }

    private void QueueLiveNotes()
    {
        while (_liveNoteQueue.TryDequeue(out LiveNoteMessage liveNote))
        {
            if ((uint)liveNote.TrackIndex < (uint)_tracks.Count)
            {
                _tracks[liveNote.TrackIndex].InstrumentNode.TryQueueLiveEvent(new MidiEvent(0, liveNote.EventType, liveNote.NoteNumber, liveNote.Velocity, liveNote.Channel));
            }
        }
    }

    private void RequestSeek(long targetSample) => Interlocked.Exchange(ref _pendingSeekSample, targetSample);

    private void ApplyPendingCommands()
    {
        if (_stopRequested)
        {
            _stopRequested = false;
            ReleaseAllNotes();
            StopAllLaunchersNow();
        }

        long seekTarget = Interlocked.Exchange(ref _pendingSeekSample, NoPendingSeek);
        if (seekTarget != NoPendingSeek)
        {
            ReleaseAllNotes();
            ReanchorLaunchers(_positionSamples, seekTarget);
            Interlocked.Exchange(ref _positionSamples, seekTarget);
            SeekSequences(seekTarget);
        }
    }

    private void SeekSequences(long targetSample)
    {
        double targetBeat = SampleToBeat(targetSample);
        foreach (TrackRuntime track in _tracks)
        {
            track.SeekSequence(targetBeat);
        }
    }

    private void ReleaseAllNotes()
    {
        foreach (TrackRuntime track in _tracks)
        {
            track.InstrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
            track.EventSequence.QueueRestPositions(track.InstrumentNode);
        }
    }

    private static void CopyMasterToInterleaved(AudioNode outputNode, PreviewNode preview, float monitorGain, Span<float> interleavedDestination, int frameCount)
    {
        ReadOnlySpan<float> leftChannel = outputNode.OutputBuffer.GetChannel(0, frameCount);
        ReadOnlySpan<float> rightChannel = outputNode.OutputBuffer.GetChannel(1, frameCount);
        ReadOnlySpan<float> previewLeft = preview.OutputBuffer.GetChannel(0, frameCount);
        ReadOnlySpan<float> previewRight = preview.OutputBuffer.GetChannel(1, frameCount);
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            interleavedDestination[frameIndex * 2] = (leftChannel[frameIndex] * monitorGain) + previewLeft[frameIndex];
            interleavedDestination[(frameIndex * 2) + 1] = (rightChannel[frameIndex] * monitorGain) + previewRight[frameIndex];
        }
    }
}
