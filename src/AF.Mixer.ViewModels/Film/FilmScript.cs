using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Drehplan einer Szene: Tempo, Länge in Schlägen, Ereignisse und gleitende Bewegungen.</summary>
public sealed class FilmScript
{
    private readonly List<(double Beat, string Name, Action Act)> _cues = [];
    private readonly List<(double Start, double End, Action<double> Act)> _ramps = [];
    private int _nextCue;

    /// <summary>Tempo der Szene.</summary>
    public double BeatsPerMinute { get; init; }

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats { get; init; }

    /// <summary>Liedstelle, an der die Szene beginnt.</summary>
    public double StartBeat { get; init; }

    /// <summary>Welches Fenster gefilmt wird: main, mixer, assistant oder editor:Spurname.</summary>
    public string Target { get; set; } = "main";

    /// <summary>Spur mit AF Schwarm, deren Bühne zusätzlich bildfüllend gefilmt wird; leer = keine.</summary>
    public string StageTrack { get; set; } = string.Empty;

    /// <summary>Kleines Fenster über dem Hauptfenster: recording, prompt oder leer.</summary>
    public string Overlay { get; set; } = string.Empty;

    /// <summary>Arbeit im Hintergrund, auf die der Film wartet (Filmzeit steht so lange).</summary>
    public Task Pending { get; set; } = Task.CompletedTask;

    /// <summary>Länge in Sekunden.</summary>
    public double Seconds => LengthBeats * 60.0 / BeatsPerMinute;

    /// <summary>Ereignis ab einem Schlag der Szene.</summary>
    public void At(double beat, string name, Action act) => _cues.Add((beat, name, act));

    /// <summary>Gleitende Bewegung zwischen zwei Schlägen (Anteil 0 … 1).</summary>
    public void Ramp(double start, double end, Action<double> act) => _ramps.Add((start, end, act));

    /// <summary>Führt alles aus, was bis zu diesem Schlag fällig ist; liefert Meldungen für das Protokoll.</summary>
    public IReadOnlyList<string> Advance(double beat, double previousBeat)
    {
        List<string> messages = [];
        if (_nextCue == 0)
        {
            List<(double Beat, string Name, Action Act)> ordered = [.. _cues.OrderBy(cue => cue.Beat)];
            _cues.Clear();
            _cues.AddRange(ordered);
        }

        while (_nextCue < _cues.Count && _cues[_nextCue].Beat <= beat + 1e-9)
        {
            (double cueBeat, string name, Action act) = _cues[_nextCue++];
            try
            {
                act();
                messages.Add($"CUE {cueBeat:0.##} {name}");
            }
            catch (Exception exception)
            {
                messages.Add($"FEHLER {cueBeat:0.##} {name}: {exception}");
            }
        }

        foreach ((double start, double end, Action<double> act) in _ramps)
        {
            if (beat >= start && previousBeat < end)
            {
                try
                {
                    act(Math.Clamp((beat - start) / (end - start), 0.0, 1.0));
                }
                catch (Exception exception)
                {
                    messages.Add($"FEHLER Rampe {start:0.##}: {exception.GetType().Name} {exception.Message}");
                }
            }
        }

        return messages;
    }
}

/// <summary>Audio-Ausgabe für den Film: kein Gerät, die Aufnahme holt den Ton selbst aus der Engine.</summary>
public interface IFilmAudio
{
    /// <summary>Die Engine, die gerade spielt.</summary>
    PlaybackEngine? Engine { get; }
}
