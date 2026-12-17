using System.Diagnostics;
using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Loops;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Ein Audio-Loop aus dem Browser, wie ihn der Spielplatz braucht.</summary>
/// <param name="FilePath">Audiodatei.</param>
/// <param name="Name">Name (Dateiname ohne Endung).</param>
/// <param name="TempoBeatsPerMinute">Tempo der Datei (0 = unbekannt).</param>
/// <param name="IsTempoEstimated">True, wenn das Tempo nur geschätzt ist.</param>
/// <param name="KeyRootPitchClass">Grundton (null = ohne Tonart).</param>
/// <param name="IsMinor">Moll.</param>
/// <param name="IsDrums">Schlagzeug oder Percussion (folgt nie der Tonart, rhythmische Dehnung).</param>
/// <param name="ColorToken">Farbe für einen neuen Audio-Körper.</param>
public sealed record PlaygroundAudioLoop(string FilePath, string Name, double TempoBeatsPerMinute, bool IsTempoEstimated, int? KeyRootPitchClass, bool IsMinor, bool IsDrums, string ColorToken)
{
    /// <summary>Audio-Loop aus einem Eintrag des Loop-Browsers (null bei Loops mit Noten).</summary>
    public static PlaygroundAudioLoop? From(LoopItemViewModel? loop)
        => loop is { UserFile: { } file }
            ? new PlaygroundAudioLoop(file.FilePath, loop.Name, file.TempoBeatsPerMinute, file.IsTempoEstimated, file.KeyRootPitchClass, file.IsMinor,
                loop.Category is LoopCategory.Drums or LoopCategory.Percussion, loop.ColorToken)
            : null;
}

/// <summary>Audio-Körper: Audio-Loops aus dem Browser auf Plätze legen, rechnen lassen und abspielen.</summary>
public sealed partial class PlaygroundViewModel
{
    // Nach einer Tempoänderung so lange warten, bis das Tempo ruht (Mausrad), bevor neu gerechnet wird.
    private const double AudioTempoSettleSeconds = 0.3;

    // Abweichung, ab der die Länge einer Datei als unsicher gilt.
    private const double LengthTolerance = 0.03;

    private static readonly int[] AllowedBars = [1, 2, 4, 8];

    // Bereich, in dem ein geschätztes Tempo liegen darf.
    private const double MinimumFittingTempo = 60.0;
    private const double MaximumFittingTempo = 200.0;

    // Wörter im Dateinamen, an denen Schlagzeug zu erkennen ist.
    private static readonly string[] DrumWords = ["drum", "beat", "perc", "kick", "snare", "hihat", "hi-hat", "groove", "schlagzeug", "break"];

    // Tonart im Dateinamen, wie der Browser sie liest („Am“, „F#“).
    private static readonly string[] FileKeyNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private readonly SynchronizationContext? _uiContext;
    private readonly PlaygroundAudioLoader _audioLoader;
    private double _audioTempo;
    private long _audioRefreshDueTimestamp;

    /// <summary>Löst einen gespeicherten Audio-Pfad auf (relativ zum Projektordner).</summary>
    internal string ResolveAudioPath(string storedPath) => _context.ResolveAudioPath(storedPath);

    /// <summary>Wartet, bis alle angefragten Audio-Fassungen gerechnet und an die Engine gegeben sind (Tests).</summary>
    internal Task WhenAudioReady() => _audioLoader.WhenIdle();

    /// <summary>True, wenn ein Audio-Loop auf diesen Körper darf (Audio-Körper mit freiem Platz).</summary>
    public static bool CanAcceptAudioLoop(PlaygroundBodyViewModel? body) => body is { Definition.IsAudio: true } && FirstEmptySlot(body) is not null;

    /// <summary>
    /// Stellt einen neuen Audio-Körper mit diesem Loop in Platz 1 auf die Bühne (der Loop setzt am nächsten Takt ein).
    /// </summary>
    /// <returns>Der neue Körper oder null (Bühne voll, Datei nicht lesbar).</returns>
    public PlaygroundBodyViewModel? PlaceAudioLoop(PlaygroundAudioLoop loop, double? pan = null, double? depth = null)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (!tryMeasure(loop, out double durationSeconds))
        {
            return null;
        }

        if (AddAudioBody(loop.Name, loop.ColorToken) is not { } body)
        {
            return null;
        }

        if (pan is { } panValue)
        {
            body.Pan = panValue;
        }

        if (depth is { } depthValue)
        {
            body.Depth = depthValue;
        }

        fillAudioSlot(body.Slots[0], loop, durationSeconds);
        return body;
    }

    /// <summary>Stellt einen leeren Audio-Körper auf die Bühne.</summary>
    public PlaygroundBodyViewModel? AddAudioBody(string? name = null, string colorToken = "track-teal")
    {
        if (_definition.Bodies.Count >= PlaygroundDefinition.MaximumBodies)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_TooManyBodies"], PlaygroundDefinition.MaximumBodies));
            return null;
        }

        PlaygroundBodyDefinition definition = new()
        {
            Name = string.IsNullOrWhiteSpace(name) ? _localization["Play_AudioBodyName"] : name.Trim(),
            InstrumentKind = InstrumentKind.Audio,
            ColorToken = colorToken,
            Pan = SuggestPan(),
            Depth = 0.35,
            Volume = 0.8,
        };
        definition.EnsureSlots();
        _definition.Bodies.Add(definition);
        PlaygroundBodyViewModel body = CreateBodyViewModel(definition);
        Bodies.Add(body);
        refreshSceneMembers();
        if (_attachedEngine is { } engine)
        {
            body.Runtime = CreateRuntime(body, engine);
            PushPatterns(body);
            PushGains(body);
            PushMask(body);
            engine.Playground.SetBodies([.. Bodies.Where(candidate => candidate.Runtime is not null).Select(candidate => candidate.Runtime!)]);
            engine.RefreshPlaygroundSources();
        }

        SelectedBody = body;
        MarkChanged();
        return body;
    }

    /// <summary>
    /// Legt einen Audio-Loop auf einen Audio-Körper: in den angegebenen Platz, sonst in den nächsten freien; er wird
    /// eingeschaltet, solange noch keine drei laufen.
    /// </summary>
    /// <returns>Der belegte Platz oder null.</returns>
    public PlaygroundSlotViewModel? DropAudioLoop(PlaygroundBodyViewModel? body, PlaygroundAudioLoop? loop, PlaygroundSlotViewModel? target = null)
    {
        if (body is null || loop is null)
        {
            return null;
        }

        if (!body.Definition.IsAudio)
        {
            _context.ShowStatus(_localization["Play_AudioNeedsAudioBody"]);
            return null;
        }

        PlaygroundSlotViewModel? slot = target is not null && ReferenceEquals(target.Body, body) ? target : FirstEmptySlot(body);
        if (slot is null)
        {
            _context.ShowStatus(_localization["Play_NoFreeSlot"]);
            return null;
        }

        if (!tryMeasure(loop, out double durationSeconds))
        {
            return null;
        }

        fillAudioSlot(slot, loop, durationSeconds);
        return slot;
    }

    /// <summary>
    /// Doppelklick auf einen Audio-Loop im Browser: auf den gewählten Audio-Körper, sonst als neuer Audio-Körper.
    /// </summary>
    public PlaygroundSlotViewModel? DropAudioLoopOnSelectedBody(PlaygroundAudioLoop? loop)
    {
        if (loop is null)
        {
            return null;
        }

        if (SelectedBody is { Definition.IsAudio: true } body && FirstEmptySlot(body) is not null)
        {
            return DropAudioLoop(body, loop);
        }

        return PlaceAudioLoop(loop)?.Slots[0];
    }

    /// <summary>
    /// Länge in Takten (1, 2, 4 oder 8) aus Dauer und Tempo einer Datei; unsicher, wenn sie mehr als 3 % daneben liegt.
    /// </summary>
    public static int BarsOf(double durationSeconds, double tempoBeatsPerMinute, out bool isUncertain)
    {
        double rawBars = durationSeconds * tempoBeatsPerMinute / 60.0 / PlaygroundEngine.BeatsPerBar;
        if (!(rawBars > 0))
        {
            isUncertain = true;
            return 1;
        }

        int best = AllowedBars.MinBy(bars => Math.Abs(Math.Log2(rawBars / bars)));
        isUncertain = Math.Abs(rawBars - best) / best > LengthTolerance;
        return best;
    }

    // Belegt einen Platz mit einem Audio-Loop (Länge, Tempo, Tonart, Dehnung) und schaltet ihn ein.
    private void fillAudioSlot(PlaygroundSlotViewModel slot, PlaygroundAudioLoop loop, double durationSeconds)
    {
        double projectTempo = _context.Project().TempoBeatsPerMinute;
        bool isEstimated = loop.IsTempoEstimated || loop.TempoBeatsPerMinute <= 0;

        // Tempo unbekannt: so wählen, dass die Datei genau 1, 2, 4 oder 8 Takte lang ist (nah am Tempo des Spielplatzes).
        double tempo = isEstimated ? FittingTempo(durationSeconds, projectTempo) : loop.TempoBeatsPerMinute;
        PlaygroundSlotDefinition definition = slot.Definition;
        definition.ClearContent();
        definition.Bars = BarsOf(durationSeconds, tempo, out _);
        definition.AudioFilePath = loop.FilePath;
        definition.SourceTempoBeatsPerMinute = FitToBars(durationSeconds, definition.Bars, tempo);
        definition.IsTempoEstimated = isEstimated;
        definition.IsLengthUncertain = false;
        definition.SourceKeyRootPitchClass = loop.IsDrums ? null : loop.KeyRootPitchClass;
        definition.SourceIsMinor = loop.IsMinor;
        definition.FollowsKey = !loop.IsDrums && loop.KeyRootPitchClass is not null;
        definition.StretchMode = loop.IsDrums ? AudioStretchMode.Rhythmic : AudioStretchMode.Tonal;
        definition.Name = loop.Name;
        definition.Source = PlaygroundSlotSource.MyLoops;
        definition.CreatedAt = DateTime.Now;
        definition.IsMuted = false;
        definition.IsActive = definition.IsActive || slot.Body.Definition.Slots.Count(candidate => candidate.IsActive) < PlaygroundDefinition.MaximumActiveSlots;
        SelectedBody = slot.Body;
        SlotContentChanged(slot);
        if (ReferenceEquals(Sequence.Slot, slot))
        {
            Sequence.Reload();
        }

        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_LoopPlaced"], definition.Name, slot.Index + 1));
    }

    /// <summary>
    /// Tempo, mit dem die Datei genau <paramref name="bars"/> Takte füllt: Beim Ablegen wird ein Audio-Loop so auf die
    /// nächste sinnvolle Taktlänge gekürzt oder verlängert – per Timestretching wie bei den Audio-Clips im Arrangement
    /// (der Clip wird von diesem Tempo aufs Spielplatz-Tempo gedehnt). Ohne Dauer bleibt das Tempo der Datei.
    /// </summary>
    public static double FitToBars(double durationSeconds, int bars, double fileTempo)
        => durationSeconds > 0 && bars > 0 ? bars * PlaygroundEngine.BeatsPerBar * 60.0 / durationSeconds : fileTempo;

    /// <summary>
    /// Tempo, bei dem eine Datei ohne Tempoangabe genau 1, 2, 4 oder 8 Takte lang ist – das nächste am Tempo des
    /// Spielplatzes zwischen 60 und 200 BPM (keins passt: das Tempo des Spielplatzes).
    /// </summary>
    public static double FittingTempo(double durationSeconds, double projectTempo)
    {
        if (!(durationSeconds > 0) || !(projectTempo > 0))
        {
            return projectTempo;
        }

        double bestTempo = projectTempo;
        double bestDistance = double.MaxValue;
        foreach (int bars in AllowedBars)
        {
            double candidate = bars * PlaygroundEngine.BeatsPerBar * 60.0 / durationSeconds;
            double distance = Math.Abs(Math.Log(candidate / projectTempo));
            if (candidate is >= MinimumFittingTempo and <= MaximumFittingTempo && distance < bestDistance)
            {
                bestDistance = distance;
                bestTempo = candidate;
            }
        }

        return Math.Round(bestTempo, 2);
    }

    /// <summary>
    /// Audiodateien, die aus dem Explorer abgelegt wurden: kommen zu den eigenen Loops (damit sie danach auch im Browser
    /// stehen) und auf den Audio-Körper unter der Maus – sonst auf einen neuen Audio-Körper an dieser Stelle. Weitere
    /// Dateien folgen auf die nächsten freien Plätze desselben Körpers.
    /// </summary>
    /// <returns>Der Körper mit den Dateien oder null (keine Audiodatei, kein Platz).</returns>
    public PlaygroundBodyViewModel? ImportAudioFiles(IEnumerable<string> filePaths, PlaygroundBodyViewModel? body = null, PlaygroundSlotViewModel? slot = null,
        double? pan = null, double? depth = null)
    {
        ArgumentNullException.ThrowIfNull(filePaths);
        PlaygroundBodyViewModel? target = body is { Definition.IsAudio: true } ? body : null;
        PlaygroundSlotViewModel? targetSlot = target is not null && ReferenceEquals(slot?.Body, target) ? slot : null;
        foreach (string filePath in filePaths.Where(LoopLibrary.IsAudioFile))
        {
            string imported = _context.ImportAudioLoop(filePath);
            UserLoopFile file = LoopLibrary.Describe(imported, _context.Project().TempoBeatsPerMinute);
            string name = Path.GetFileNameWithoutExtension(imported);
            bool isDrums = LooksLikeDrums(name);
            PlaygroundAudioLoop loop = new(imported, name, file.TempoBeatsPerMinute, file.IsTempoEstimated, file.KeyRootPitchClass, file.IsMinor, isDrums,
                isDrums ? "track-red" : "track-teal");
            if (target is null)
            {
                target = PlaceAudioLoop(loop, pan, depth);
                if (target is null)
                {
                    return null;
                }
            }
            else if (DropAudioLoop(target, loop, targetSlot) is null)
            {
                break;
            }

            targetSlot = null;
        }

        return target;
    }

    /// <summary>True, wenn der Dateiname nach Schlagzeug klingt (dann rhythmisch gedehnt und ohne Tonart).</summary>
    public static bool LooksLikeDrums(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (string word in DrumWords)
        {
            if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // Dauer einer Audiodatei (lädt sie in den Zwischenspeicher, den die Wiedergabe ohnehin braucht).
    private bool tryMeasure(PlaygroundAudioLoop loop, out double durationSeconds)
    {
        try
        {
            durationSeconds = AudioSourceCache.Shared.Load(_context.ResolveAudioPath(loop.FilePath)).DurationSeconds;
            return durationSeconds > 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            reportAudioError(loop.FilePath);
            durationSeconds = 0;
            return false;
        }
    }

    // Clips der Audio-Plätze anfordern (eingeschaltete) bzw. in der Engine freigeben (aus oder leer).
    private void pushAudio(PlaygroundBodyViewModel body)
    {
        if (!body.Definition.IsAudio || body.Runtime is not { } runtime || _attachedEngine is not { } engine)
        {
            return;
        }

        double tempo = _context.Project().TempoBeatsPerMinute;
        double sampleRate = engine.Playground.SampleRate;
        _audioTempo = tempo;
        for (int slotIndex = 0; slotIndex < body.Definition.Slots.Count; slotIndex++)
        {
            PlaygroundSlotDefinition slot = body.Definition.Slots[slotIndex];
            if (slot.IsAudio && slot.IsActive)
            {
                _audioLoader.Request(runtime, slotIndex, slot, _context.ResolveAudioPath(slot.AudioFilePath), sampleRate, tempo, semitonesFor(slot));
            }
            else
            {
                _audioLoader.Release(runtime, slotIndex);
            }
        }
    }

    // Transposition eines Audio-Loops auf die Tonart des Spielplatzes (über die parallelen Dur-Tonarten, ±6 Halbtöne).
    private int semitonesFor(PlaygroundSlotDefinition slot)
    {
        if (!slot.FollowsKey || slot.SourceKeyRootPitchClass is not { } sourceRoot)
        {
            return 0;
        }

        int sourceMajor = (sourceRoot + (slot.SourceIsMinor ? 3 : 0)) % 12;
        int targetMajor = (KeyRoot + (_keyIsMinor ? 3 : 0)) % 12;
        return AudioProcessing.SemitonesBetweenKeys(sourceMajor, targetMajor);
    }

    // Alle Audio-Körper neu (Tonart oder Tempo geändert).
    private void refreshAllAudio()
    {
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            if (body.Definition.IsAudio)
            {
                pushAudio(body);
            }
        }
    }

    // Tempo geändert: erst rechnen, wenn es eine Weile ruht; bis dahin spielen die alten Fassungen im neuen Takt weiter.
    private void refreshAudioAfterTempoChange()
    {
        double tempo = _context.Project().TempoBeatsPerMinute;
        long now = Stopwatch.GetTimestamp();
        if (Math.Abs(tempo - _audioTempo) > 0.005)
        {
            _audioTempo = tempo;
            _audioRefreshDueTimestamp = now + (long)(AudioTempoSettleSeconds * Stopwatch.Frequency);
            attachLooper();
        }

        if (_audioRefreshDueTimestamp != 0 && now >= _audioRefreshDueTimestamp)
        {
            _audioRefreshDueTimestamp = 0;
            refreshAllAudio();
        }
    }

    /// <summary>Mikrofon-Looper des Play-Bereichs (Audio-Körper).</summary>
    public PlaygroundAudioLooperViewModel AudioLooper { get; }

    /// <summary>Die Loop-Aufnahme des gewählten Körpers: Mikrofon bei Audio-Körpern, sonst Noten.</summary>
    public IPlaygroundLooper ActiveLooper => SelectedBody is { IsAudio: true } ? AudioLooper : Looper;

    /// <summary>
    /// SPEICHERN beim Mikrofon-Looper: die Aufnahme als WAV in den Audio-Ordner des Projekts und in den Ziel-Platz
    /// (eingeschaltet); danach ist der Loop leer.
    /// </summary>
    public void SaveAudioTake()
    {
        if (SelectedBody is not { IsAudio: true } body || _attachedEngine is not { } engine)
        {
            return;
        }

        if (!AudioLooper.HasAudio)
        {
            _context.ShowStatus(_localization["Play_NothingToCapture"]);
            return;
        }

        if ((uint)AudioLooper.TargetIndex >= (uint)body.Slots.Count || body.Slots[AudioLooper.TargetIndex].HasLoop)
        {
            _context.ShowStatus(_localization["Play_NoFreeSlot"]);
            return;
        }

        (float[] left, float[] right) = AudioLooper.Snapshot();
        DateTime now = DateTime.Now;
        string path;
        try
        {
            string folder = _context.AudioFolder();
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, "Spielplatz Mikrofon " + now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + ".wav");
            LoopLibrary.WriteWave(new AudioSource(left, right, engine.Playground.SampleRate), path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SaveFailed"], exception.Message));
            return;
        }

        PlaygroundSlotViewModel slot = body.Slots[AudioLooper.TargetIndex];
        PlaygroundSlotDefinition definition = slot.Definition;
        definition.ClearContent();
        definition.AudioFilePath = path;
        definition.Bars = AudioLooper.BarCount;
        definition.SourceTempoBeatsPerMinute = _context.Project().TempoBeatsPerMinute;
        definition.SourceKeyRootPitchClass = KeyRoot;
        definition.SourceIsMinor = _keyIsMinor;
        definition.StretchMode = AudioStretchMode.Tonal;
        definition.Name = string.Format(_localization.CurrentCulture, _localization["Play_MicTakeName"], now.ToString("t", _localization.CurrentCulture));
        definition.Source = PlaygroundSlotSource.Captured;
        definition.CreatedAt = now;
        definition.IsMuted = false;
        definition.IsActive = body.Definition.Slots.Count(candidate => candidate.IsActive) < PlaygroundDefinition.MaximumActiveSlots;
        AudioLooper.Saved();
        SlotContentChanged(slot);
        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_MicSaved"], definition.Bars, slot.Index + 1));
    }

    // Leertaste: SPEICHERN der Aufnahme, die gerade zu sehen ist.
    private void saveActiveTake()
    {
        if (SelectedBody is { IsAudio: true })
        {
            SaveAudioTake();
        }
        else
        {
            SaveTake();
        }
    }

    // Mikrofon-Looper an den gewählten Audio-Körper hängen; er nimmt nur im Play-Bereich auf.
    private void attachAudioLooper(PlaygroundBodyViewModel? body, bool isPlayArea)
    {
        PlaybackEngine? engine = _attachedEngine;
        AudioLooper.Attach(body, isPlayArea, engine?.Playground, _context.Project().TempoBeatsPerMinute, engine?.Playground.SampleRate ?? 48_000,
            engine?.Playground.MaximumBlockSize ?? 1_024, engine?.RecordingLatencyFrames ?? 0, engine?.LiveInput.ChannelCount ?? 0);
        OnPropertyChanged(nameof(ActiveLooper));
    }

    // Audio-Loop bei den eigenen Loops sichern: Name mit Tempo und Tonart, damit der Browser beides wiedererkennt.
    private void saveAudioToMyLoops(PlaygroundSlotDefinition definition)
    {
        CultureInfo invariant = CultureInfo.InvariantCulture;
        string name = definition.Name + " - " + definition.SourceTempoBeatsPerMinute.ToString("0.#", invariant) + " BPM";
        if (definition.SourceKeyRootPitchClass is { } root)
        {
            name += " - " + FileKeyNames[((root % 12) + 12) % 12] + (definition.SourceIsMinor ? "m" : string.Empty);
        }

        if (_context.SaveAudioLoop(definition.AudioFilePath, name) is not null)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_SavedToMyLoops"], definition.Name));
        }
    }

    // Datei nicht lesbar: Meldung im Bedien-Thread.
    private void reportAudioError(string filePath)
    {
        string message = string.Format(_localization.CurrentCulture, _localization["Play_AudioFileMissing"], Path.GetFileName(filePath));
        if (_uiContext is { } context && SynchronizationContext.Current != context)
        {
            context.Post(_ => _context.ShowStatus(message), null);
        }
        else
        {
            _context.ShowStatus(message);
        }
    }
}
