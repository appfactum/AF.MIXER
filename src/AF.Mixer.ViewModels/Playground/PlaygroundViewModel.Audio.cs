using System.Diagnostics;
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

    private readonly SynchronizationContext? _uiContext;
    private readonly PlaygroundAudioLoader _audioLoader;
    private double _audioTempo;
    private long _audioRefreshDueTimestamp;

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
        double tempo = loop.TempoBeatsPerMinute > 0 ? loop.TempoBeatsPerMinute : _context.Project().TempoBeatsPerMinute;
        PlaygroundSlotDefinition definition = slot.Definition;
        definition.ClearContent();
        definition.Bars = BarsOf(durationSeconds, tempo, out bool isUncertain);
        definition.AudioFilePath = loop.FilePath;
        definition.SourceTempoBeatsPerMinute = tempo;
        definition.IsTempoEstimated = loop.IsTempoEstimated || loop.TempoBeatsPerMinute <= 0;
        definition.IsLengthUncertain = isUncertain;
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
        }

        if (_audioRefreshDueTimestamp != 0 && now >= _audioRefreshDueTimestamp)
        {
            _audioRefreshDueTimestamp = 0;
            refreshAllAudio();
        }
    }

    // Mikrofon-Aufnahme an den gewählten Audio-Körper hängen (folgt im nächsten Schritt).
    private static void attachAudioLooper(PlaygroundBodyViewModel? body, bool isPlayArea)
    {
        _ = body;
        _ = isPlayArea;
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
