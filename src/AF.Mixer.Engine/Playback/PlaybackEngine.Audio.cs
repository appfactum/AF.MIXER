using AF.Mixer.Dsp;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Ein Start- oder Stopp-Auftrag des Clip-Launchers.</summary>
/// <param name="Clip">Clip (null = zurück zur Zeitleiste).</param>
/// <param name="AudioClip">Audio-Fassung bei Audio-Clips.</param>
/// <param name="LaunchSample">Zeitpunkt auf der Zeitleiste (Samples).</param>
internal sealed record LaunchRequest(MidiClipDefinition? Clip, AudioClipPlayback? AudioClip, long LaunchSample);

/// <summary>Zustand des Clip-Launchers einer Spur (Auftrag und laufender Clip).</summary>
public sealed class LauncherState
{
    private const int MaximumEventsPerBlock = 512;

    private LaunchRequest? _pending;
    private Tuple<MidiClipDefinition, MidiClipDefinition>? _replacement;
    private MidiClipDefinition? _activeClip;
    private long _activeStartSample;

    internal MidiEvent[] EventScratch { get; } = new MidiEvent[MaximumEventsPerBlock];

    /// <summary>Laufender Clip (null = die Spur spielt die Zeitleiste).</summary>
    public MidiClipDefinition? ActiveClip => Volatile.Read(ref _activeClip);

    /// <summary>Clip, der beim nächsten Rasterpunkt startet (null = keiner oder Stopp).</summary>
    public MidiClipDefinition? PendingClip => Volatile.Read(ref _pending)?.Clip;

    /// <summary>True, wenn ein Stopp (zurück zur Zeitleiste) wartet.</summary>
    public bool IsStopPending => Volatile.Read(ref _pending) is { Clip: null };

    /// <summary>Beginn des laufenden Clips in Samples.</summary>
    public long ActiveStartSample => Volatile.Read(ref _activeStartSample);

    /// <summary>Fortschritt im laufenden Clip 0 … 1.</summary>
    public double Progress(long positionSamples, double samplesPerBeat)
    {
        MidiClipDefinition? clip = ActiveClip;
        if (clip is null || clip.LengthBeats <= 0)
        {
            return 0.0;
        }

        double lengthSamples = clip.LengthBeats * samplesPerBeat;
        double offset = positionSamples - ActiveStartSample;
        return offset < 0 ? 0.0 : (offset % lengthSamples) / lengthSamples;
    }

    internal LaunchRequest? TakePending() => Interlocked.Exchange(ref _pending, null);

    // Bearbeiteter Clip ersetzt den laufenden (Audio-Thread übernimmt ihn am nächsten Blockanfang).
    internal void SetReplacement(MidiClipDefinition oldClip, MidiClipDefinition newClip) => Volatile.Write(ref _replacement, Tuple.Create(oldClip, newClip));

    internal Tuple<MidiClipDefinition, MidiClipDefinition>? TakeReplacement() => Interlocked.Exchange(ref _replacement, null);

    internal LaunchRequest? PeekPending() => Volatile.Read(ref _pending);

    internal void SetPending(LaunchRequest? request) => Volatile.Write(ref _pending, request);

    internal void Activate(MidiClipDefinition? clip, long startSample)
    {
        Volatile.Write(ref _activeStartSample, startSample);
        Volatile.Write(ref _activeClip, clip);
    }
}

/// <summary>Audiospuren: Eingang, Aufnahme, Audio-Clips, Clip-Launcher und Vorhören von Audio.</summary>
public sealed partial class PlaybackEngine
{
    private Task _audioLoading = Task.CompletedTask;

    /// <summary>Eingänge des Audio-Interfaces.</summary>
    public LiveInputBuffer LiveInput { get; } = new();

    private LatencyProbe? _latencyProbe;

    /// <summary>Laufende oder letzte Latenzmessung.</summary>
    public LatencyProbe? LatencyProbe => Volatile.Read(ref _latencyProbe);

    /// <summary>Startet eine Latenzmessung (Kabel vom Ausgang zum Eingang); die Pulse gehen direkt auf den Ausgang.</summary>
    public LatencyProbe StartLatencyMeasurement()
    {
        LatencyProbe probe = new(_sampleRate);
        Volatile.Write(ref _latencyProbe, probe);
        return probe;
    }

    /// <summary>
    /// Schaltet eine Spur auf vorausberechnet (Signal aus dem Speicher, Instrument ruht) oder zurück auf live (null).
    /// </summary>
    public void SetFrozenAudio(TrackRuntime track, Nodes.FrozenTrackAudio? audio)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (!_tracks.Contains(track) || track.IsAudioTrack)
        {
            return;
        }

        track.ChannelStrip.FrozenAudio = audio is not null && Math.Abs(audio.SampleRate - _sampleRate) < 0.5 ? audio : null;
        track.InstrumentNode.IsSuspended = track.ChannelStrip.FrozenAudio is not null;
    }

    /// <summary>Beendet die Messung (z. B. beim Schließen des Dialogs).</summary>
    public void StopLatencyMeasurement() => Volatile.Write(ref _latencyProbe, null);

    /// <summary>Wandelt gespeicherte Pfade in vollständige (relativ zum Projektordner); Standard: unverändert.</summary>
    public Func<string, string> AudioFileResolver
    {
        get;
        set
        {
            field = value;
            RefreshVoices();
        }
    } = path => path;

    /// <summary>Eingangslatenz des Geräts in Sekunden (vom Audio-Dienst gemeldet).</summary>
    public double InputLatencySeconds { get; set; }

    /// <summary>Probleme beim Laden von Audiodateien (Pfad und Grund).</summary>
    public IReadOnlyList<string> AudioLoadProblems => _audioLoadProblems;

    /// <summary>Laufendes Laden der Audio-Clips (Export wartet darauf).</summary>
    public Task AudioLoading => _audioLoading;

    /// <summary>True, wenn mindestens ein Launcher-Clip läuft.</summary>
    public bool IsAnyLauncherActive => _tracks.Any(track => track.Launcher.ActiveClip is not null);

    /// <summary>
    /// Verzögerung zwischen Hören und Aufnehmen in Frames: was der Musiker hört, kommt um Ausgabe- und Eingangslatenz
    /// plus Pufferung später an. Um so viel wird eine Aufnahme nach vorn geschoben.
    /// </summary>
    public long RecordingLatencyFrames => (long)Math.Round(((OutputLatencySeconds + InputLatencySeconds) * _sampleRate) + LiveInputBuffer.BufferingFrames);

    /// <summary>
    /// Verzögerung zwischen Hören und Aufnehmen für eine Spur: beim Interface wie <see cref="RecordingLatencyFrames"/>,
    /// bei weiteren Quellen mit deren Latenz und Pufferung; dazu der Latenzausgleich der Quelle (Stufe Experte).
    /// </summary>
    public long RecordingLatencyFramesFor(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        RecordingSourceDefinition source = track.Definition.RecordingSource ?? new RecordingSourceDefinition();
        double offsetFrames = source.LatencyOffsetMilliseconds / 1000.0 * _sampleRate;
        if (source.Kind == RecordingSourceKind.Playground)
        {
            // Der Spielplatz rechnet im selben Block wie die Aufnahme: keine Latenz von Ein- oder Ausgang.
            return (long)Math.Round(offsetFrames);
        }

        LiveInputBuffer? input = ResolveInputSource(track.Definition);
        if (input is null || ReferenceEquals(input, LiveInput))
        {
            return (long)Math.Round(RecordingLatencyFrames + offsetFrames);
        }

        // Ein Programm oder eine CD spielt nicht zu dem, was man aus AF.MIXER hört: ohne die Latenz der Ausgabe.
        bool followsOutput = source.Kind is not (RecordingSourceKind.Application or RecordingSourceKind.SystemExceptSelf or RecordingSourceKind.AudioCd);
        double seconds = (followsOutput ? OutputLatencySeconds : 0) + input.LatencySeconds + input.BufferingSeconds(_sampleRate);
        return (long)Math.Round((seconds * _sampleRate) + offsetFrames);
    }

    /// <summary>
    /// Meldet eine weitere Eingangsquelle unter ihrem Schlüssel (<see cref="RecordingSourceDefinition.SourceKey"/>) an;
    /// der Audio-Thread holt ab jetzt je Block ihren Block ab, und Spuren mit dieser Quelle lesen daraus.
    /// </summary>
    public void RegisterInputSource(string key, LiveInputBuffer buffer)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(buffer);
        lock (_inputSourceLock)
        {
            _inputSourcesByKey[key] = buffer;
            Volatile.Write(ref _extraInputs, [.. _inputSourcesByKey.Values.Distinct()]);
        }

        RefreshAllTrackInputs();
    }

    /// <summary>Meldet eine weitere Eingangsquelle ab (Spuren damit haben dann keine Quelle).</summary>
    public void UnregisterInputSource(string key)
    {
        lock (_inputSourceLock)
        {
            if (!_inputSourcesByKey.Remove(key))
            {
                return;
            }

            Volatile.Write(ref _extraInputs, [.. _inputSourcesByKey.Values.Distinct()]);
        }

        RefreshAllTrackInputs();
    }

    /// <summary>Puffer einer angemeldeten Quelle oder null.</summary>
    public LiveInputBuffer? FindInputSource(string key)
    {
        lock (_inputSourceLock)
        {
            return _inputSourcesByKey.GetValueOrDefault(key);
        }
    }

    /// <summary>Schlüssel aller angemeldeten weiteren Quellen.</summary>
    public IReadOnlyList<string> RegisteredInputSourceKeys
    {
        get
        {
            lock (_inputSourceLock)
            {
                return [.. _inputSourcesByKey.Keys];
            }
        }
    }

    /// <summary>Puffer der Aufnahmequelle einer Spur: das Interface, eine angemeldete Quelle oder null (läuft nicht).</summary>
    public LiveInputBuffer? ResolveInputSource(TrackDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        RecordingSourceDefinition? source = definition.RecordingSource;
        return source is null || source.Kind == RecordingSourceKind.Interface ? LiveInput : FindInputSource(source.SourceKey());
    }

    /// <summary>Übernimmt Eingang und Mithören aller Audiospuren (nach An- oder Abmelden einer Quelle).</summary>
    public void RefreshAllTrackInputs()
    {
        foreach (TrackRuntime track in _tracks.ToArray())
        {
            RefreshTrackInput(track);
        }

        RefreshVoices();
    }

    /// <summary>Beginnt eine Probeaufnahme des Eingangs einer Audiospur (unabhängig vom Transport); null ohne Quelle.</summary>
    public ProbeTap? StartInputProbe(TrackRuntime track, double seconds = 5.0)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AudioNode is not AudioTrackNode audioNode || audioNode.InputSource is null || track.Definition.AudioInputChannel < 0)
        {
            return null;
        }

        ProbeTap probe = new((int)Math.Max(1, seconds * _sampleRate));
        audioNode.ProbeTap = probe;
        return probe;
    }

    /// <summary>Beendet die Probeaufnahme einer Spur.</summary>
    public static void StopInputProbe(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AudioNode is AudioTrackNode audioNode)
        {
            audioNode.ProbeTap = null;
        }
    }

    // Weitere Eingangsquellen (Geräte, Programme, Audio-CD); der Audio-Thread liest das Feld ohne Sperre.
    private readonly Lock _inputSourceLock = new();
    private readonly Dictionary<string, LiveInputBuffer> _inputSourcesByKey = new(StringComparer.Ordinal);
    private LiveInputBuffer[] _extraInputs = [];

    private void BeginExtraInputBlocks(int blockFrameCount)
    {
        foreach (LiveInputBuffer input in Volatile.Read(ref _extraInputs))
        {
            input.BeginBlock(blockFrameCount);
        }
    }

    private readonly List<string> _audioLoadProblems = [];

    /// <summary>Lädt die Audio-Clips aller Spuren im Hintergrund.</summary>
    public Task LoadAllAudioAsync()
    {
        TrackRuntime[] audioTracks = [.. _tracks.Where(track => track.IsAudioTrack)];
        _audioLoading = Task.Run(() =>
        {
            foreach (TrackRuntime track in audioTracks)
            {
                RefreshAudioClips(track);
            }
        });
        return _audioLoading;
    }

    /// <summary>Lädt die Audio-Clips einer Spur im Hintergrund neu (nach Bearbeiten, Takewechsel, Tempo).</summary>
    public Task RefreshAudioClipsAsync(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        Task loading = Task.Run(() => RefreshAudioClips(track));
        _audioLoading = Task.WhenAll(_audioLoading, loading);
        return loading;
    }

    /// <summary>Länge der Überblendung zwischen zwei Comp-Bereichen.</summary>
    public const double CompCrossfadeSeconds = 0.01;

    /// <summary>
    /// Lädt die Audio-Clips einer Spur (im aufrufenden Thread) und übergibt sie dem Audio-Thread. Überlappen sich zwei
    /// Clips, wird im Überlappungsbereich mit gleicher Leistung übergeblendet.
    /// </summary>
    public void RefreshAudioClips(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AudioNode is not AudioTrackNode audioNode)
        {
            return;
        }

        List<AudioClipPlayback> playbacks = [];
        List<MidiClipDefinition> clips = [.. track.Definition.Clips];
        foreach (MidiClipDefinition clip in clips)
        {
            playbacks.AddRange(CreatePlaybacks(clip));
        }

        refreshAudioAudition(track, clips, playbacks);

        audioNode.Clips = ApplyOverlapCrossfades(playbacks);
    }

    /// <summary>
    /// Blendet überlappende Clips (verschiedene Clips derselben Spur) mit gleicher Leistung über: der frühere blendet
    /// im Überlappungsbereich aus, der spätere ein. Liegt ein Clip ganz in einem anderen, bleibt es beim Mischen.
    /// </summary>
    public static IReadOnlyList<AudioClipPlayback> ApplyOverlapCrossfades(IReadOnlyList<AudioClipPlayback> playbacks)
    {
        ArgumentNullException.ThrowIfNull(playbacks);
        AudioClipPlayback[] sorted = [.. playbacks.OrderBy(playback => playback.StartBeat)];
        for (int first = 0; first < sorted.Length; first++)
        {
            for (int second = first + 1; second < sorted.Length; second++)
            {
                AudioClipPlayback earlier = sorted[first];
                AudioClipPlayback later = sorted[second];
                if (later.StartBeat >= earlier.EndBeat - 1e-9)
                {
                    break;
                }

                if ((earlier.Owner is not null && ReferenceEquals(earlier.Owner, later.Owner)) || later.EndBeat <= earlier.EndBeat + 1e-9)
                {
                    continue;
                }

                double overlap = earlier.EndBeat - later.StartBeat;
                if (later.Owner?.Audio is { } settings
                    && (settings.CrossfadeCurve != FadeCurve.EqualPower || settings.CrossfadeInsetStartBeats > 1e-9 || settings.CrossfadeInsetEndBeats > 1e-9))
                {
                    // Vom Anwender eingestellte Überblendung: Verlauf und Fenster innerhalb der Überlappung gelten genau so.
                    (double fadeStart, double fadeEnd) = ClipCrossfades.Window(later.StartBeat, earlier.EndBeat, settings.CrossfadeInsetStartBeats, settings.CrossfadeInsetEndBeats);
                    double fadeBeats = fadeEnd - fadeStart;
                    sorted[first] = earlier with { FadeOutBeats = fadeBeats, FadeOutCurve = settings.CrossfadeCurve, FadeOutLeadBeats = earlier.EndBeat - fadeEnd };
                    sorted[second] = later with { FadeInBeats = fadeBeats, FadeInCurve = settings.CrossfadeCurve, FadeInDelayBeats = fadeStart - later.StartBeat };
                    continue;
                }

                if (overlap > earlier.FadeOutBeats || earlier.FadeOutCurve != FadeCurve.EqualPower)
                {
                    sorted[first] = earlier with { FadeOutBeats = Math.Max(earlier.FadeOutBeats, overlap), FadeOutCurve = FadeCurve.EqualPower };
                }

                if (overlap > later.FadeInBeats || later.FadeInCurve != FadeCurve.EqualPower)
                {
                    sorted[second] = later with { FadeInBeats = Math.Max(later.FadeInBeats, overlap), FadeInCurve = FadeCurve.EqualPower };
                }
            }
        }

        return sorted;
    }

    /// <summary>
    /// Audio-Fassung eines Clips für den Clip-Launcher (ein Stück, der aktive Take); null ohne Audio oder bei Fehlern.
    /// </summary>
    public AudioClipPlayback? CreatePlayback(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        IReadOnlyList<AudioClipPlayback> playbacks = CreatePlaybacks(clip, ignoreComp: true);
        return playbacks.Count > 0 ? playbacks[0] : null;
    }

    /// <summary>
    /// Audio-Fassungen eines Clips (lädt und rechnet bei Bedarf): ein Stück je Comp-Bereich (mit kurzer Überblendung an
    /// den Grenzen), sonst eins. Gewarptes Audio folgt der Tempokarte und den Warp-Markern. Leer ohne Audio oder bei Fehlern.
    /// </summary>
    public IReadOnlyList<AudioClipPlayback> CreatePlaybacks(MidiClipDefinition clip, bool ignoreComp = false)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Audio is not AudioClipContent audio || audio.Takes.Count == 0)
        {
            return [];
        }

        List<(double Start, double End, int TakeIndex)> segments = CompSegmentsOf(audio, clip.LengthBeats, ignoreComp);
        Dictionary<int, (AudioSource Source, long OffsetFrames)> sources = [];
        List<AudioClipPlayback> playbacks = [];
        TempoMap tempoMap = TempoMap;
        long clipStartSample = tempoMap.BeatToSample(clip.StartBeat, _sampleRate);
        float gain = (float)AudioMath.DecibelsToGain(audio.GainDecibels);
        for (int segmentIndex = 0; segmentIndex < segments.Count; segmentIndex++)
        {
            (double segmentStart, double segmentEnd, int takeIndex) = segments[segmentIndex];
            if (!sources.TryGetValue(takeIndex, out (AudioSource Source, long OffsetFrames) source))
            {
                if (LoadTakeSource(clip, audio, takeIndex) is not { } loaded)
                {
                    continue;
                }

                source = loaded;
                sources[takeIndex] = source;
            }

            bool isFirst = segmentIndex == 0;
            bool isLast = segmentIndex == segments.Count - 1;
            double crossfadeBeats = segments.Count > 1 ? CompCrossfadeSeconds * tempoMap.TempoAt(clip.StartBeat + segmentStart) / 60.0 : 0.0;
            double playStart = isFirst ? segmentStart : Math.Max(0.0, segmentStart - (crossfadeBeats / 2));
            double playEnd = isLast ? segmentEnd : Math.Min(clip.LengthBeats, segmentEnd + (crossfadeBeats / 2));
            if (playEnd <= playStart)
            {
                continue;
            }

            long offsetFrames = source.OffsetFrames + (tempoMap.BeatToSample(clip.StartBeat + playStart, _sampleRate) - clipStartSample);
            playbacks.Add(new AudioClipPlayback(
                clip.StartBeat + playStart,
                playEnd - playStart,
                source.Source,
                offsetFrames,
                gain,
                isFirst ? audio.FadeInBeats : crossfadeBeats,
                isLast ? audio.FadeOutBeats : crossfadeBeats,
                isFirst ? audio.FadeInCurve : FadeCurve.EqualPower,
                isLast ? audio.FadeOutCurve : FadeCurve.EqualPower,
                clip,
                Envelope: audio.GainPoints.Count > 0 ? new GainEnvelopePlayback(audio.GainPoints, playStart) : null));
        }

        return playbacks;
    }

    /// <summary>Höchster Pegel eines Audio-Clips in dBFS (ohne Clip-Lautstärke); null ohne Audio.</summary>
    public double? MeasurePeakDecibels(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        float peak = 0f;
        bool hasAudio = false;
        foreach (AudioClipPlayback playback in CreatePlaybacks(clip))
        {
            hasAudio = true;
            long frames = TempoMap.BeatToSample(playback.EndBeat, _sampleRate) - TempoMap.BeatToSample(playback.StartBeat, _sampleRate);
            long from = Math.Clamp(playback.SourceOffsetFrames, 0, playback.Source.FrameCount);
            long to = Math.Clamp(playback.SourceOffsetFrames + frames, 0, playback.Source.FrameCount);
            for (long frame = from; frame < to; frame++)
            {
                peak = MathF.Max(peak, MathF.Max(MathF.Abs(playback.Source.Left[frame]), MathF.Abs(playback.Source.Right[frame])));
            }
        }

        return hasAudio ? 20.0 * Math.Log10(Math.Max(1e-9, peak)) : null;
    }

    // Bereiche (Schläge ab Clipanfang) mit ihrem Take; benachbarte Bereiche mit gleichem Take werden zusammengelegt.
    private static List<(double Start, double End, int TakeIndex)> CompSegmentsOf(AudioClipContent audio, double clipLength, bool ignoreComp)
    {
        int Clamp(int takeIndex) => Math.Clamp(takeIndex, 0, audio.Takes.Count - 1);
        if (ignoreComp || !audio.IsComped)
        {
            return [(0.0, clipLength, Clamp(audio.ActiveTakeIndex))];
        }

        List<(double Start, int TakeIndex)> starts = [(0.0, Clamp(audio.ActiveTakeIndex))];
        foreach (AudioCompSegment segment in audio.CompSegments.OrderBy(segment => segment.StartBeat))
        {
            double start = Math.Clamp(segment.StartBeat, 0.0, clipLength);
            if (start <= 1e-9)
            {
                starts[0] = (0.0, Clamp(segment.TakeIndex));
            }
            else if (start < clipLength - 1e-9)
            {
                starts.Add((start, Clamp(segment.TakeIndex)));
            }
        }

        List<(double Start, double End, int TakeIndex)> segments = [];
        for (int index = 0; index < starts.Count; index++)
        {
            double end = index + 1 < starts.Count ? starts[index + 1].Start : clipLength;
            if (segments.Count > 0 && segments[^1].TakeIndex == starts[index].TakeIndex)
            {
                segments[^1] = (segments[^1].Start, end, segments[^1].TakeIndex);
            }
            else if (end > starts[index].Start)
            {
                segments.Add((starts[index].Start, end, starts[index].TakeIndex));
            }
        }

        return segments;
    }

    // Quelle eines Takes und die Stelle darin, die zum Clipanfang gehört (in Frames der Quelle = Samples der Zeitleiste).
    // Die Datei in der Abtastrate der Wiedergabe, repariert und mit verschobenen Tönen (zwischengespeichert je Satz von Bearbeitungen).
    private static AudioSource PitchCorrectedSource(string filePath, int sampleRate, List<AudioRepair> repairs, List<(double StartSeconds, double EndSeconds, double Semitones)> pitchEdits, string pitchKey)
    {
        AudioSource plain = AudioSourceCache.Shared.GetProcessed(filePath, sampleRate, 1.0, 0);
        return pitchKey.Length == 0
            ? plain
            : AudioSourceCache.Shared.GetRendered(
                filePath,
                "edit|" + sampleRate.ToString(System.Globalization.CultureInfo.InvariantCulture) + pitchKey,
                () => ClipAudioRenderer.ApplyEdits(plain, repairs, pitchEdits));
    }

    private (AudioSource Source, long OffsetFrames)? LoadTakeSource(MidiClipDefinition clip, AudioClipContent audio, int takeIndex)
    {
        AudioTakeDefinition take = audio.Takes[takeIndex];
        if (string.IsNullOrEmpty(take.FilePath))
        {
            return null;
        }

        // Mit ARA-Bearbeitung spielt deren gerechnetes Ergebnis statt der Aufnahme.
        string filePath = take.PlaybackPath(AudioFileResolver);
        int sampleRate = (int)Math.Round(_sampleRate);
        double sourceStartSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds;
        // Tonhöhenkorrektur einzelner Töne dieses Takes: wirkt auf die Datei, bevor gedehnt und transponiert wird.
        List<(double StartSeconds, double EndSeconds, double Semitones)> pitchEdits =
            [.. audio.PitchEdits.Where(edit => edit.TakeIndex == takeIndex && Math.Abs(edit.ShiftSemitones) >= 1e-4)
                .OrderBy(edit => edit.StartSeconds)
                .Select(edit => (edit.StartSeconds, edit.EndSeconds, edit.ShiftSemitones))];
        List<AudioRepair> repairs = [.. audio.Repairs.Where(repair => repair.TakeIndex == takeIndex)];
        string pitchKey = ClipAudioRenderer.EditKey(repairs, pitchEdits);
        TempoMap tempoMap = TempoMap;
        try
        {
            if (ClipAudioRenderer.NeedsAlignedRendering(audio, tempoMap, clip.StartBeat, clip.LengthBeats))
            {
                string key = ClipAudioRenderer.CacheKey(sourceStartSeconds, audio, clip.StartBeat, clip.LengthBeats, tempoMap, sampleRate) + pitchKey;
                AudioSource aligned = AudioSourceCache.Shared.GetRendered(filePath, key, () => ClipAudioRenderer.RenderAligned(
                    PitchCorrectedSource(filePath, sampleRate, repairs, pitchEdits, pitchKey), sourceStartSeconds, audio, clip.StartBeat, clip.LengthBeats, tempoMap, sampleRate));
                return (aligned, 0);
            }

            // Gleichbleibendes Tempo im Clip: gemeinsame Fassung, gedehnt auf das Tempo am Clipanfang.
            double lengthFactor = audio.WarpLengthFactor(tempoMap.TempoAt(clip.StartBeat));
            AudioStretchMode stretchMode = Math.Abs(lengthFactor - 1.0) > 1e-5 ? audio.StretchMode : AudioStretchMode.Automatic;
            AudioSource source = pitchKey.Length == 0 && stretchMode == AudioStretchMode.Automatic
                ? AudioSourceCache.Shared.GetProcessed(filePath, sampleRate, lengthFactor, audio.TransposeSemitones)
                : AudioSourceCache.Shared.GetRendered(
                    filePath,
                    string.Create(System.Globalization.CultureInfo.InvariantCulture, $"plain|{sampleRate}|{lengthFactor:R}|{audio.TransposeSemitones}|{(int)stretchMode}{pitchKey}"),
                    () => AudioProcessing.StretchAndTranspose(PitchCorrectedSource(filePath, sampleRate, repairs, pitchEdits, pitchKey), lengthFactor, audio.TransposeSemitones, stretchMode));
            return (source, (long)Math.Round(sourceStartSeconds * lengthFactor * source.SampleRate));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            lock (_audioLoadProblems)
            {
                _audioLoadProblems.Add(filePath + ": " + exception.Message);
            }

            return null;
        }
    }

    /// <summary>Übernimmt Eingang und Mithören einer Audiospur aus dem Projekt (Mithören nur, wenn aufnahmebereit).</summary>
    public void RefreshTrackInput(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (_tracks.Contains(track) && track.AudioNode is AudioTrackNode audioNode)
        {
            TrackDefinition definition = track.Definition;
            RecordingSourceDefinition source = definition.RecordingSource ?? new RecordingSourceDefinition();
            audioNode.InputSource = ResolveInputSource(definition);
            audioNode.InputChannel = definition.AudioInputChannel;
            audioNode.IsInputStereo = definition.IsAudioInputStereo && !source.SumsToMono;
            audioNode.SumsToMono = source.SumsToMono;
            audioNode.InputGain = (float)Math.Pow(10.0, Math.Clamp(source.GainDecibels, -60.0, 40.0) / 20.0);
            audioNode.InvertsPhase = source.InvertsPhase;
            // Den Spielplatz hört man schon direkt am Ausgang: die aufnehmende Spur hört nicht doppelt mit.
            audioNode.IsMonitoring = definition.AudioInputChannel >= 0 && source.Kind != RecordingSourceKind.Playground
                && ((definition.IsRecordArmed && definition.IsInputMonitoringEnabled) || source.MonitorsAlways);
        }
    }

    /// <summary>Beginnt die Aufnahme einer Audiospur in einen Puffer; der Aufrufer schreibt ihn in eine Datei.</summary>
    public RecordingTap? StartAudioRecording(TrackRuntime track, double bufferSeconds = 20.0)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AudioNode is not AudioTrackNode audioNode || track.Definition.AudioInputChannel < 0)
        {
            return null;
        }

        bool isStereo = track.Definition.IsAudioInputStereo && !(track.Definition.RecordingSource?.SumsToMono ?? false);
        RecordingTap tap = new(isStereo ? 2 : 1, (int)(bufferSeconds * _sampleRate));
        audioNode.RecordingTap = tap;
        return tap;
    }

    /// <summary>Beendet die Aufnahme einer Audiospur.</summary>
    public static void StopAudioRecording(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.AudioNode is AudioTrackNode audioNode)
        {
            audioNode.RecordingTap = null;
        }
    }

    /// <summary>
    /// Startet einen Launcher-Clip am nächsten Rasterpunkt (<see cref="ProjectDocument.LaunchQuantizationBeats"/>);
    /// steht der Transport, startet er sofort und mit ihm die Wiedergabe. Audio-Clips brauchen ihre Audio-Fassung.
    /// </summary>
    public void Launch(TrackRuntime track, MidiClipDefinition clip, AudioClipPlayback? audioClip = null)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.LengthBeats <= 0)
        {
            return;
        }

        track.Launcher.SetPending(new LaunchRequest(clip, audioClip, NextLaunchSample()));
        if (!_isPlaying)
        {
            Play();
        }
    }

    /// <summary>
    /// Ein bearbeiteter Launcher-Clip ersetzt seine alte Fassung: läuft sie, spielt ab dem nächsten Block die neue (in
    /// derselben Phase), wartet sie auf ihren Start, startet die neue.
    /// </summary>
    public void ReplaceLauncherClip(TrackRuntime track, MidiClipDefinition oldClip, MidiClipDefinition newClip)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(oldClip);
        ArgumentNullException.ThrowIfNull(newClip);
        if (track.Launcher.PeekPending() is LaunchRequest { Clip: not null } request && ReferenceEquals(request.Clip, oldClip))
        {
            track.Launcher.SetPending(request with { Clip = newClip });
        }

        if (!ReferenceEquals(track.Launcher.ActiveClip, oldClip))
        {
            return;
        }

        if (_isPlaying)
        {
            track.Launcher.SetReplacement(oldClip, newClip);
        }
        else
        {
            track.Launcher.Activate(newClip, track.Launcher.ActiveStartSample);
        }
    }

    /// <summary>Beendet den Launcher-Clip einer Spur am nächsten Rasterpunkt; die Spur spielt wieder die Zeitleiste.</summary>
    public void StopLauncher(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Launcher.ActiveClip is null && track.Launcher.PendingClip is null)
        {
            return;
        }

        track.Launcher.SetPending(new LaunchRequest(null, null, _isPlaying ? NextLaunchSample() : PositionSamples));
    }

    /// <summary>Spielt Audio vor (Browser): in Schleife und – läuft der Song – im Takt zur Abspielposition.</summary>
    /// <param name="source">Das Audio.</param>
    /// <param name="loopLengthBeats">Länge in Schlägen.</param>
    /// <param name="loopCount">Ganze Durchläufe, danach endet das Vorhören (0 = endlos).</param>
    public void StartAudioPreview(AudioSource source, double loopLengthBeats, int loopCount = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        long startFrame = 0;
        if (_isPlaying && loopLengthBeats > 0)
        {
            double loopSamples = loopLengthBeats * SamplesPerBeat;
            startFrame = (long)(PositionSamples % loopSamples * (source.SampleRate / _sampleRate));
        }

        Preview.StartAudio(source, startFrame, isLooping: true, loopCount);
    }

    private long NextLaunchSample()
    {
        long position = PositionSamples;
        if (!_isPlaying)
        {
            return position;
        }

        double quantizationSamples = Math.Max(0.0, Project.LaunchQuantizationBeats) * SamplesPerBeat;
        if (quantizationSamples < 1)
        {
            return position;
        }

        return (long)(Math.Ceiling(position / quantizationSamples) * quantizationSamples);
    }

    // Kürzt den Block so, dass ein Launcher-Start genau auf einen Blockanfang fällt (sample-genau).
    private int LimitBlockToPendingLaunches(long blockStartSample, int blockFrameCount)
    {
        foreach (TrackRuntime track in _tracks)
        {
            if (track.Launcher.PeekPending() is LaunchRequest request && request.LaunchSample > blockStartSample)
            {
                blockFrameCount = (int)Math.Min(blockFrameCount, request.LaunchSample - blockStartSample);
            }
        }

        return Math.Max(1, blockFrameCount);
    }

    private void ActivateDueLaunches(long blockStartSample)
    {
        foreach (TrackRuntime track in _tracks)
        {
            if (track.Launcher.TakeReplacement() is { } replacement && ReferenceEquals(track.Launcher.ActiveClip, replacement.Item1))
            {
                // Bearbeitet: klingende Noten der alten Fassung beenden, neue Fassung in derselben Phase weiterspielen.
                track.InstrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
                track.Launcher.Activate(replacement.Item2, track.Launcher.ActiveStartSample);
            }

            if (track.Launcher.PeekPending() is not LaunchRequest request || request.LaunchSample > blockStartSample)
            {
                continue;
            }

            track.Launcher.TakePending();
            track.InstrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
            track.Launcher.Activate(request.Clip, blockStartSample);
            track.AudioNode?.SetLauncherClip(request.AudioClip, blockStartSample);
            if (request.Clip is null)
            {
                track.EventSequence.SeekToBeat(SampleToBeat(blockStartSample));
            }
        }
    }

    // Noten eines Launcher-Clips in Schleife für einen Block (sortiert nach Position).
    private void QueueLauncherEvents(TrackRuntime track, long blockStartSample, int blockFrameCount)
    {
        if (track.Launcher.ActiveClip is { } clip)
        {
            QueueLoopedClipEvents(track, clip, track.Launcher.ActiveStartSample, SamplesPerBeat, track.Launcher.EventScratch, blockStartSample, blockFrameCount);
        }
    }

    // Noten eines Clips in Schleife für einen Block: Launcher (Takt des Songs) und Klangbeispiele (eigene Uhr, eigenes Tempo).
    private static void QueueLoopedClipEvents(TrackRuntime track, MidiClipDefinition clip, long startSample, double samplesPerBeat, MidiEvent[] events, long blockStartSample, int blockFrameCount)
    {
        // Schläge zur Probe einmal lesen: Die Oberfläche kann sie jederzeit austauschen.
        NoteDefinition[] trialNotes = clip.TrialNotes ?? [];
        List<NoteDefinition> clipNotes = clip.Notes;
        int clipNoteCount = clipNotes.Count;
        bool hasControlData = clip.Controllers is { Count: > 0 } || clip.SystemExclusives is { Count: > 0 };
        if (clip.LengthBeats <= 0 || (clipNoteCount + trialNotes.Length == 0 && !hasControlData))
        {
            return;
        }

        UInt128 expressedKeys = ExpressedKeys(clipNotes, clipNoteCount);
        double loopSamples = clip.LengthBeats * samplesPerBeat;
        long blockEndSample = blockStartSample + blockFrameCount;
        int eventCount = 0;
        Span<(int Kind, float Value)> lockValues = stackalloc (int, float)[ParameterLockKind.Count];
        long firstCycle = (long)Math.Floor((blockStartSample - startSample) / loopSamples) - 1;
        long lastCycle = (long)Math.Floor((blockEndSample - startSample) / loopSamples);
        for (long cycle = Math.Max(0, firstCycle); cycle <= lastCycle; cycle++)
        {
            double cycleStart = startSample + (cycle * loopSamples);
            if (hasControlData)
            {
                eventCount = QueueLoopedControlData(track, clip, cycleStart, samplesPerBeat, events, eventCount, blockStartSample, blockEndSample);
            }

            for (int noteIndex = 0; noteIndex < clipNoteCount + trialNotes.Length; noteIndex++)
            {
                NoteDefinition note = noteIndex < clipNoteCount ? clipNotes[noteIndex] : trialNotes[noteIndex - clipNoteCount];
                if (note.StartBeat >= clip.LengthBeats || note.LengthBeats <= 0 || !NoteTiming.Sounds(clip, note, note.StartBeat, cycle))
                {
                    continue;
                }

                double playedStartBeat = NoteTiming.PlayedStartBeat(clip, note);
                double playedEndBeat = Math.Min(playedStartBeat + note.LengthBeats, clip.LengthBeats);
                if ((expressedKeys & (UInt128.One << (note.NoteNumber & 127))) != UInt128.Zero)
                {
                    eventCount = AddLoopedExpression(note, cycleStart + (playedStartBeat * samplesPerBeat), playedEndBeat - playedStartBeat, samplesPerBeat, events, eventCount, blockStartSample, blockEndSample);
                }

                int repeatCount = NoteTiming.RepeatCount(note);
                double repeatLength = (playedEndBeat - playedStartBeat) / repeatCount;
                for (int repeatIndex = 0; repeatIndex < repeatCount; repeatIndex++)
                {
                    double repeatStart = playedStartBeat + (repeatIndex * repeatLength);
                    double repeatEnd = repeatIndex == repeatCount - 1 ? playedEndBeat : repeatStart + (repeatLength * 0.9);
                    long onSample = (long)Math.Round(cycleStart + (repeatStart * samplesPerBeat));
                    long offSample = (long)Math.Round(cycleStart + (repeatEnd * samplesPerBeat));
                    if (offSample >= blockStartSample && offSample < blockEndSample && eventCount < events.Length)
                    {
                        events[eventCount++] = new MidiEvent((int)(offSample - blockStartSample), MidiEventType.NoteOff, note.NoteNumber, (float)Math.Clamp(note.ReleaseVelocity ?? 0.0, 0.0, 1.0));
                    }

                    if (onSample >= blockStartSample && onSample < blockEndSample && eventCount < events.Length)
                    {
                        if (note.Locks is { IsEmpty: false } locks)
                        {
                            // Parameter-Locks direkt vor dem Anschlag (die Sortierung unten erhält ihre Reihenfolge).
                            int lockCount = NoteEventSequence.LockValues(locks, lockValues);
                            for (int lockIndex = 0; lockIndex < lockCount && eventCount < events.Length - 1; lockIndex++)
                            {
                                events[eventCount++] = new MidiEvent((int)(onSample - blockStartSample), MidiEventType.ParameterLock, note.NoteNumber, lockValues[lockIndex].Value, lockValues[lockIndex].Kind);
                            }
                        }

                        events[eventCount++] = new MidiEvent((int)(onSample - blockStartSample), MidiEventType.NoteOn, note.NoteNumber, (float)Math.Clamp(note.Velocity, 0.0, 1.0));
                    }
                }
            }
        }

        // Einfügesortierung: wenige Ereignisse, keine Allokation; bei gleicher Position zuerst Loslassen.
        for (int index = 1; index < eventCount; index++)
        {
            MidiEvent current = events[index];
            int position = index - 1;
            while (position >= 0 && (events[position].SampleOffset > current.SampleOffset
                || (events[position].SampleOffset == current.SampleOffset && events[position].EventType != MidiEventType.NoteOff && current.EventType == MidiEventType.NoteOff)))
            {
                events[position + 1] = events[position];
                position--;
            }

            events[position + 1] = current;
        }

        for (int index = 0; index < eventCount; index++)
        {
            track.InstrumentNode.TryQueueEvent(events[index]);
        }
    }

    // Tasten, auf denen mindestens eine Note eigenen Ausdruck trägt (Bit je Note).
    private static UInt128 ExpressedKeys(List<NoteDefinition> notes, int noteCount)
    {
        UInt128 keys = UInt128.Zero;
        for (int noteIndex = 0; noteIndex < noteCount; noteIndex++)
        {
            if (notes[noteIndex].Expression is { Count: > 0 })
            {
                keys |= UInt128.One << (notes[noteIndex].NoteNumber & 127);
            }
        }

        return keys;
    }

    // Ausdruck einer Note in Schleife; am Anfang stehen klare Werte für alles, was die Note selbst nicht festlegt.
    private static int AddLoopedExpression(NoteDefinition note, double noteStartSample, double lengthBeats, double samplesPerBeat, MidiEvent[] events, int eventCount, long blockStartSample, long blockEndSample)
    {
        long onSample = (long)Math.Round(noteStartSample);
        if (onSample >= blockStartSample && onSample < blockEndSample)
        {
            for (NoteExpressionKind kind = NoteExpressionKind.Pitch; kind <= NoteExpressionKind.Pan && eventCount < events.Length; kind++)
            {
                events[eventCount++] = new MidiEvent((int)(onSample - blockStartSample), NoteEventSequence.EventTypeOf(kind), note.NoteNumber, (float)NoteExpressionPoint.NeutralValue(kind));
            }
        }

        if (note.Expression is not { } expression)
        {
            return eventCount;
        }

        for (int pointIndex = 0; pointIndex < expression.Count && eventCount < events.Length; pointIndex++)
        {
            NoteExpressionPoint point = expression[pointIndex];
            long pointSample = (long)Math.Round(noteStartSample + (Math.Max(0.0, point.Beat) * samplesPerBeat));
            if (point.Beat <= lengthBeats && pointSample >= blockStartSample && pointSample < blockEndSample)
            {
                events[eventCount++] = new MidiEvent((int)(pointSample - blockStartSample), NoteEventSequence.EventTypeOf(point.Kind), note.NoteNumber, (float)point.Value);
            }
        }

        return eventCount;
    }

    // Reglerverläufe und System Exclusive eines Clips in Schleife.
    private static int QueueLoopedControlData(TrackRuntime track, MidiClipDefinition clip, double cycleStart, double samplesPerBeat, MidiEvent[] events, int eventCount, long blockStartSample, long blockEndSample)
    {
        if (clip.Controllers is { } controllers)
        {
            for (int pointIndex = 0; pointIndex < controllers.Count && eventCount < events.Length; pointIndex++)
            {
                ClipControllerPoint point = controllers[pointIndex];
                long pointSample = (long)Math.Round(cycleStart + (point.Beat * samplesPerBeat));
                if (point.Beat < clip.LengthBeats && pointSample >= blockStartSample && pointSample < blockEndSample)
                {
                    events[eventCount++] = new MidiEvent((int)(pointSample - blockStartSample), NoteEventSequence.EventTypeOf(point.Controller), point.Controller, (float)point.Value);
                }
            }
        }

        if (clip.SystemExclusives is { } messages)
        {
            for (int messageIndex = 0; messageIndex < messages.Count; messageIndex++)
            {
                long messageSample = (long)Math.Round(cycleStart + (messages[messageIndex].Beat * samplesPerBeat));
                if (messageSample >= blockStartSample && messageSample < blockEndSample)
                {
                    track.InstrumentNode.TryQueueSystemExclusive((int)(messageSample - blockStartSample), messages[messageIndex].Data);
                }
            }
        }

        return eventCount;
    }

    // Bei einem Sprung der Position (Schleife, Springen) behalten laufende Launcher-Clips ihre Phase.
    private void ReanchorLaunchers(long previousPosition, long newPosition)
    {
        foreach (TrackRuntime track in _tracks)
        {
            MidiClipDefinition? clip = track.Launcher.ActiveClip;
            if (clip is null || clip.LengthBeats <= 0)
            {
                continue;
            }

            long loopSamples = Math.Max(1, (long)Math.Round(clip.LengthBeats * SamplesPerBeat));
            long phase = ((previousPosition - track.Launcher.ActiveStartSample) % loopSamples + loopSamples) % loopSamples;
            long newStart = newPosition - phase;
            track.Launcher.Activate(clip, newStart);
            if (track.AudioNode is AudioTrackNode audioNode)
            {
                audioNode.SetLauncherStart(newStart);
            }

            if (track.Launcher.PeekPending() is LaunchRequest request)
            {
                track.Launcher.SetPending(request with { LaunchSample = request.LaunchSample - previousPosition + newPosition });
            }
        }
    }

    private void StopAllLaunchersNow()
    {
        foreach (TrackRuntime track in _tracks)
        {
            track.Launcher.SetPending(null);
            if (track.Launcher.ActiveClip is not null)
            {
                track.Launcher.Activate(null, 0);
                track.AudioNode?.SetLauncherClip(null, 0);
                track.EventSequence.SeekToBeat(SampleToBeat(_positionSamples));
            }
        }
    }
}
