using AF.Mixer.Dsp;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>Auftrag an das Klangbeispiel einer Spur: starten (mit Clip und Tempo) oder anhalten (ohne Clip).</summary>
/// <param name="Clip">Noten des Beispiels; null = anhalten.</param>
/// <param name="BeatsPerMinute">Tempo des Beispiels.</param>
public sealed record DemoRequest(MidiClipDefinition? Clip, double BeatsPerMinute);

/// <summary>Zustand des Klangbeispiels einer Spur (Auftrag und laufendes Beispiel).</summary>
public sealed class DemoState
{
    private const int MaximumEventsPerBlock = 512;

    private DemoRequest? _request;
    private MidiClipDefinition? _activeClip;
    private long _startSample;
    private double _samplesPerBeat = 1.0;

    internal MidiEvent[] EventScratch { get; } = new MidiEvent[MaximumEventsPerBlock];

    /// <summary>Das laufende Beispiel (null: keines). Ein gerade erst angeforderter Start zählt schon.</summary>
    public MidiClipDefinition? ActiveClip => Volatile.Read(ref _request) is { } request ? request.Clip : Volatile.Read(ref _activeClip);

    internal MidiClipDefinition? PlayingClip => Volatile.Read(ref _activeClip);

    internal long StartSample => Volatile.Read(ref _startSample);

    internal double SamplesPerBeat => Volatile.Read(ref _samplesPerBeat);

    /// <summary>Stelle im laufenden Durchgang 0 … 1 für die Uhr der Beispiele.</summary>
    public double Progress(long clockSamples)
    {
        MidiClipDefinition? clip = PlayingClip;
        if (clip is null || clip.LengthBeats <= 0)
        {
            return 0.0;
        }

        double lengthSamples = clip.LengthBeats * SamplesPerBeat;
        double offset = clockSamples - StartSample;
        return offset < 0 || lengthSamples <= 0 ? 0.0 : (offset % lengthSamples) / lengthSamples;
    }

    internal void SetRequest(DemoRequest request) => Volatile.Write(ref _request, request);

    internal DemoRequest? TakeRequest() => Interlocked.Exchange(ref _request, null);

    internal void Activate(MidiClipDefinition? clip, long startSample, double samplesPerBeat)
    {
        Volatile.Write(ref _startSample, startSample);
        Volatile.Write(ref _samplesPerBeat, Math.Max(1.0, samplesPerBeat));
        Volatile.Write(ref _activeClip, clip);
    }
}

/// <summary>
/// Klangbeispiele (Instrument-Fenster): kurze Phrasen, die in Schleife auf dem Instrument einer Spur spielen – mit dessen
/// aktuellen Einstellungen und durch die Effekte der Spur. Sie laufen auf einer eigenen Uhr mit eigenem Tempo, unabhängig
/// davon, ob der Song läuft; Änderungen am Klang sind sofort zu hören.
/// </summary>
public sealed partial class PlaybackEngine
{
    private long _demoClockSamples;

    /// <summary>Startet ein Klangbeispiel auf der Spur (ein laufendes wird ersetzt); wirksam ab dem nächsten Block.</summary>
    public void StartDemo(TrackRuntime track, MidiClipDefinition clip, double beatsPerMinute)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.LengthBeats > 0 && beatsPerMinute > 0 && _tracks.Contains(track))
        {
            track.Demo.SetRequest(new DemoRequest(clip, beatsPerMinute));
        }
    }

    /// <summary>Hält das Klangbeispiel der Spur an und lässt alle Töne los.</summary>
    public void StopDemo(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Demo.ActiveClip is not null && _tracks.Contains(track))
        {
            track.Demo.SetRequest(new DemoRequest(null, 0));
        }
    }

    /// <summary>Stelle im laufenden Durchgang des Klangbeispiels 0 … 1 (0 ohne Beispiel).</summary>
    public double DemoProgress(TrackRuntime track)
    {
        ArgumentNullException.ThrowIfNull(track);
        return track.Demo.Progress(Interlocked.Read(ref _demoClockSamples));
    }

    // Audio-Thread, je Block: Aufträge übernehmen, Noten der laufenden Beispiele einreihen, die Uhr weiterstellen.
    private void ProcessDemos(int blockFrameCount)
    {
        long blockStartSample = _demoClockSamples;
        foreach (TrackRuntime track in _tracks)
        {
            DemoState demo = track.Demo;
            if (demo.TakeRequest() is { } request)
            {
                if (demo.PlayingClip is not null)
                {
                    track.InstrumentNode.TryQueueEvent(new MidiEvent(0, MidiEventType.AllNotesOff, 0, 0f));
                }

                demo.Activate(request.Clip, blockStartSample, request.Clip is null ? 1.0 : _sampleRate * 60.0 / request.BeatsPerMinute);
            }

            if (demo.PlayingClip is { } clip)
            {
                QueueLoopedClipEvents(track, clip, demo.StartSample, demo.SamplesPerBeat, demo.EventScratch, blockStartSample, blockFrameCount);
            }
        }

        Interlocked.Exchange(ref _demoClockSamples, blockStartSample + blockFrameCount);
    }
}
