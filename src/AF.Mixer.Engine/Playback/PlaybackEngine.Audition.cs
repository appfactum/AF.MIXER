using AF.Mixer.Dsp;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Was die Clip-Wiedergabe spielt: eine unveränderliche Fassung für den Audio-Thread.</summary>
/// <param name="Track">Spur, durch deren Klang und Effekte der Clip läuft.</param>
/// <param name="Clip">Kopie des Clips (Noten, Länge, Lage im Stück).</param>
/// <param name="Audio">Audio-Fassungen (leer bei Noten).</param>
internal sealed record ClipAuditionContent(TrackRuntime Track, MidiClipDefinition Clip, AudioClipPlayback[] Audio);

/// <summary>Auftrag an die Clip-Wiedergabe.</summary>
/// <param name="Content">Inhalt; null = anhalten.</param>
/// <param name="Restarts">True: von vorn beginnen; false: an derselben Stelle weiterspielen (nach einer Bearbeitung).</param>
internal sealed record ClipAuditionRequest(ClipAuditionContent? Content, bool Restarts);

/// <summary>
/// Clip-Wiedergabe der Editoren: spielt einen einzelnen Clip durch den Klang und die Effekte seiner Spur, während der Song
/// steht. Position und Schleife des Songs bleiben, wie sie sind. Sobald der Song startet, hört sie auf.
/// </summary>
public sealed partial class PlaybackEngine
{
    private readonly Lock _auditionLock = new();
    private readonly MidiEvent[] _auditionEvents = new MidiEvent[512];
    private ClipAuditionRequest? _auditionRequest;
    private volatile bool _isAuditionLooping = true;
    private double _auditionBeat = -1.0;
    private int _auditionVersion;

    // Zuletzt verlangter Inhalt (Oberfläche); daran erkennt eine Bearbeitung, ob sie die laufende Wiedergabe betrifft.
    private ClipAuditionContent? _requestedAudition;

    // Nur im Audio-Thread.
    private ClipAuditionContent? _activeAudition;
    private long _auditionPosition;

    /// <summary>True: Der Clip wiederholt sich; false: Er spielt bis zu seinem Ende und hört dann auf.</summary>
    public bool IsClipAuditionLooping
    {
        get => _isAuditionLooping;
        set => _isAuditionLooping = value;
    }

    /// <summary>Stelle der Clip-Wiedergabe in Schlägen ab Clip-Anfang; −1, wenn sie nicht läuft.</summary>
    public double ClipAuditionBeat => Volatile.Read(ref _auditionBeat);

    /// <summary>True, solange die Clip-Wiedergabe läuft oder ihr Start ansteht.</summary>
    public bool IsClipAuditionActive => ClipAuditionBeat >= 0.0 || Volatile.Read(ref _auditionRequest)?.Content is not null;

    /// <summary>
    /// Spielt einen Clip von vorn, auch wenn er nicht auf der Zeitleiste liegt. Audio wird vorher im Hintergrund
    /// bereitgestellt; ein Stopp in der Zwischenzeit verwirft den Start. Läuft der Song, geschieht nichts.
    /// </summary>
    /// <param name="track">Spur des Clips.</param>
    /// <param name="clip">Clip.</param>
    public async Task StartClipAuditionAsync(TrackRuntime track, MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.LengthBeats <= 0 || _isPlaying || !_tracks.Contains(track))
        {
            return;
        }

        int version = Interlocked.Increment(ref _auditionVersion);
        MidiClipDefinition snapshot = snapshotOf(clip);
        AudioClipPlayback[] audio = clip.IsAudio ? [.. await Task.Run(() => CreatePlaybacks(snapshot)).ConfigureAwait(true)] : [];
        lock (_auditionLock)
        {
            if (version == _auditionVersion && !_isPlaying)
            {
                requestAudition(new ClipAuditionContent(track, snapshot, audio), restarts: true);
            }
        }
    }

    /// <summary>Hält die Clip-Wiedergabe an; klingende Töne klingen aus.</summary>
    public void StopClipAudition()
    {
        lock (_auditionLock)
        {
            _auditionVersion++;
            _requestedAudition = null;
            Volatile.Write(ref _auditionRequest, new ClipAuditionRequest(null, Restarts: false));
        }
    }

    /// <summary>
    /// Übernimmt den bearbeiteten Stand der Noten in die laufende Clip-Wiedergabe; sie spielt an derselben Stelle weiter.
    /// Ohne Wirkung, wenn gerade keine Noten dieser Spur laufen.
    /// </summary>
    /// <param name="track">Spur.</param>
    /// <param name="clip">Bearbeiteter Clip.</param>
    public void RefreshClipAudition(TrackRuntime track, MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        lock (_auditionLock)
        {
            if (_requestedAudition is { Clip.IsAudio: false } requested && ReferenceEquals(requested.Track, track) && !clip.IsAudio && IsClipAuditionActive)
            {
                requestAudition(new ClipAuditionContent(track, snapshotOf(clip), []), restarts: false);
            }
        }
    }

    // Nach dem Neurechnen einer Audiospur: Die laufende Clip-Wiedergabe bekommt die neue Fassung ihres Clips. Gibt es ihn
    // nicht mehr (gelöscht, verschoben), hört sie auf.
    private void refreshAudioAudition(TrackRuntime track, IReadOnlyList<MidiClipDefinition> clips, List<AudioClipPlayback> playbacks)
    {
        lock (_auditionLock)
        {
            if (_requestedAudition is not { Clip.IsAudio: true } requested || !ReferenceEquals(requested.Track, track) || !IsClipAuditionActive)
            {
                return;
            }

            MidiClipDefinition? clip = clips.FirstOrDefault(candidate => candidate.IsAudio && Math.Abs(candidate.StartBeat - requested.Clip.StartBeat) < 1e-6);
            if (clip is null)
            {
                StopClipAudition();
            }
            else
            {
                requestAudition(new ClipAuditionContent(track, clip.Clone(), [.. playbacks.Where(playback => ReferenceEquals(playback.Owner, clip))]), restarts: false);
            }
        }
    }

    // Nach dem Neuaufbau der Noten einer Spur (auch „Rückgängig“ und Swing): laufende Clip-Wiedergabe nachziehen.
    private void refreshNoteAudition(TrackRuntime track)
    {
        if (_requestedAudition is { Clip.IsAudio: false } requested && ReferenceEquals(requested.Track, track)
            && track.Definition.Clips.FirstOrDefault(clip => !clip.IsAudio && Math.Abs(clip.StartBeat - requested.Clip.StartBeat) < 1e-6) is { } edited)
        {
            RefreshClipAudition(track, edited);
        }
    }

    // Kopie für den Audio-Thread, samt Schlägen zur Probe (die eine gewöhnliche Kopie auslässt).
    private static MidiClipDefinition snapshotOf(MidiClipDefinition clip)
    {
        MidiClipDefinition snapshot = clip.Clone();
        snapshot.TrialNotes = clip.TrialNotes;
        return snapshot;
    }

    private void requestAudition(ClipAuditionContent content, bool restarts)
    {
        // Ein noch nicht abgeholter Start bleibt ein Start, auch wenn eine Bearbeitung dazwischenkommt.
        bool isStartPending = Volatile.Read(ref _auditionRequest) is { Restarts: true, Content: not null };
        _requestedAudition = content;
        Volatile.Write(ref _auditionRequest, new ClipAuditionRequest(content, restarts || isStartPending));
    }

    // Audio-Thread: übernimmt Aufträge, stellt Noten und Audio für den Block bereit und liefert die Blocklänge. Der Block
    // endet spätestens am Clip-Ende, damit die Schleife genau aufgeht.
    private int processClipAudition(int blockFrameCount, TempoMap tempoMap)
    {
        if (Interlocked.Exchange(ref _auditionRequest, null) is { } request)
        {
            adoptAudition(request);
        }

        if (_activeAudition is not { } audition)
        {
            return blockFrameCount;
        }

        if (_isPlaying)
        {
            endAudition(audition, 0);
            return blockFrameCount;
        }

        MidiClipDefinition clip = audition.Clip;
        long clipStartSample = tempoMap.BeatToSample(clip.StartBeat, _sampleRate);
        long cycleLength = Math.Max(1, tempoMap.BeatToSample(clip.StartBeat + clip.LengthBeats, _sampleRate) - clipStartSample);
        double samplesPerBeat = cycleLength / clip.LengthBeats;
        long positionInCycle = _auditionPosition % cycleLength;
        int frameCount = (int)Math.Min(blockFrameCount, cycleLength - positionInCycle);
        if (audition.Track.AudioNode is { } audioNode)
        {
            audioNode.SetAudition(audition.Audio, clipStartSample + positionInCycle);
        }
        else
        {
            QueueLoopedClipEvents(audition.Track, clip, 0, samplesPerBeat, _auditionEvents, _auditionPosition, frameCount);
        }

        Volatile.Write(ref _auditionBeat, positionInCycle / samplesPerBeat);
        _auditionPosition += frameCount;
        bool isAtEnd = positionInCycle + frameCount >= cycleLength;
        if (isAtEnd && !_isAuditionLooping)
        {
            // Der letzte Block spielt noch; Audio verstummt danach von selbst.
            endAudition(audition, frameCount - 1, keepsAudioForThisBlock: true);
        }

        return frameCount;
    }

    private void adoptAudition(ClipAuditionRequest request)
    {
        ClipAuditionContent? previous = _activeAudition;
        if (request.Content is not { } content)
        {
            if (previous is not null)
            {
                endAudition(previous, 0);
            }

            Volatile.Write(ref _auditionBeat, -1.0);
            return;
        }

        if (request.Restarts)
        {
            if (previous is not null)
            {
                endAudition(previous, 0);
            }

            _auditionPosition = 0;
        }
        else if (previous is null)
        {
            // Inzwischen am Ende angekommen: Eine Bearbeitung startet nichts neu.
            return;
        }
        else
        {
            releaseChangedNotes(previous, content.Clip);
        }

        _activeAudition = content;
    }

    // Lässt nur Töne los, die es an dieser Stelle nicht mehr gibt; unveränderte klingen ohne Unterbrechung weiter.
    private void releaseChangedNotes(ClipAuditionContent previous, MidiClipDefinition edited)
    {
        double beat = Math.Max(0.0, Volatile.Read(ref _auditionBeat));
        foreach (NoteDefinition note in previous.Clip.Notes)
        {
            if (isSounding(previous.Clip, note, beat) && !isSoundingIn(edited, note.NoteNumber, beat))
            {
                previous.Track.InstrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.NoteOff, note.NoteNumber, 0f));
            }
        }
    }

    private static bool isSoundingIn(MidiClipDefinition clip, int noteNumber, double beat)
    {
        foreach (NoteDefinition note in clip.Notes)
        {
            if (note.NoteNumber == noteNumber && !note.IsMuted && isSounding(clip, note, beat))
            {
                return true;
            }
        }

        return false;
    }

    private static bool isSounding(MidiClipDefinition clip, NoteDefinition note, double beat)
    {
        double startBeat = NoteTiming.PlayedStartBeat(clip, note);
        return startBeat <= beat + 0.05 && startBeat + note.LengthBeats >= beat;
    }

    private void endAudition(ClipAuditionContent audition, int sampleOffset, bool keepsAudioForThisBlock = false)
    {
        audition.Track.InstrumentNode.TryQueueEvent(new MidiEvent(sampleOffset, MidiEventType.AllNotesOff, 0, 0f));
        if (!keepsAudioForThisBlock)
        {
            audition.Track.AudioNode?.SetAudition(null, 0);
        }

        _activeAudition = null;
        Volatile.Write(ref _auditionBeat, -1.0);
    }
}
