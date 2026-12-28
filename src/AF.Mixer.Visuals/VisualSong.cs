using AF.Mixer.Model;

namespace AF.Mixer.Visuals;

/// <summary>Eine Note auf der Zeitleiste des Songs.</summary>
/// <param name="Time">Beginn in Sekunden ab Songanfang.</param>
/// <param name="Length">Länge in Sekunden.</param>
/// <param name="Pitch">MIDI-Notennummer.</param>
/// <param name="Velocity">Anschlag 0 … 1.</param>
/// <param name="Part">Nummer der Stimme (Spur) in <see cref="VisualSong.PartCount"/>.</param>
public readonly record struct VisualNote(double Time, double Length, int Pitch, float Velocity, int Part)
{
    /// <summary>Ende in Sekunden.</summary>
    public double End => Time + Length;
}

/// <summary>Ein Schlag des Schlagzeugs.</summary>
/// <param name="Time">Zeitpunkt in Sekunden.</param>
/// <param name="Velocity">Anschlag 0 … 1.</param>
public readonly record struct VisualHit(double Time, float Velocity);

/// <summary>
/// Der Song, wie ihn der Visualizer braucht: hörbare Noten in Sekunden, nach Zeit sortiert, Schlagzeug getrennt nach
/// Kick, Snare und Hi-Hat. Unveränderlich – er wird im Oberflächen-Thread gebaut und im Zeichen-Thread gelesen.
/// </summary>
public sealed class VisualSong
{
    private readonly TempoMap _tempoMap;
    private readonly VisualNote[] _notes;
    private readonly VisualHit[] _kicks;
    private readonly VisualHit[] _snares;
    private readonly VisualHit[] _hats;

    /// <summary>Erzeugt einen Song aus fertigen Noten (Beispielbild, Tests).</summary>
    public VisualSong(TempoMap tempoMap, IEnumerable<VisualNote> notes, IEnumerable<VisualHit> kicks, IEnumerable<VisualHit> snares, IEnumerable<VisualHit> hats)
    {
        ArgumentNullException.ThrowIfNull(tempoMap);
        _tempoMap = tempoMap;
        _notes = [.. notes.OrderBy(note => note.Time)];
        _kicks = [.. kicks.OrderBy(hit => hit.Time)];
        _snares = [.. snares.OrderBy(hit => hit.Time)];
        _hats = [.. hats.OrderBy(hit => hit.Time)];
        PartCount = _notes.Length == 0 ? 0 : _notes.Max(note => note.Part) + 1;
        LongestNote = _notes.Length == 0 ? 0.0 : _notes.Max(note => note.Length);
        LowestPitch = _notes.Length == 0 ? 48 : _notes.Min(note => note.Pitch);
        HighestPitch = _notes.Length == 0 ? 83 : _notes.Max(note => note.Pitch);
    }

    /// <summary>Song ohne Noten.</summary>
    public static VisualSong Empty { get; } = new(TempoMap.Constant(120.0), [], [], [], []);

    /// <summary>Alle Noten außer dem Schlagzeug, nach Beginn sortiert.</summary>
    public ReadOnlySpan<VisualNote> Notes => _notes;

    /// <summary>Schläge der Bassdrum.</summary>
    public ReadOnlySpan<VisualHit> Kicks => _kicks;

    /// <summary>Schläge der Snare (auch Klatschen und Rimshot).</summary>
    public ReadOnlySpan<VisualHit> Snares => _snares;

    /// <summary>Schläge der Hi-Hat.</summary>
    public ReadOnlySpan<VisualHit> Hats => _hats;

    /// <summary>Anzahl der Stimmen mit Noten.</summary>
    public int PartCount { get; }

    /// <summary>Länge der längsten Note in Sekunden.</summary>
    public double LongestNote { get; }

    /// <summary>Tiefste Note.</summary>
    public int LowestPitch { get; }

    /// <summary>Höchste Note.</summary>
    public int HighestPitch { get; }

    /// <summary>Position in Schlägen zu einer Zeit in Sekunden.</summary>
    public double BeatAt(double time) => _tempoMap.SecondsToBeat(Math.Max(0.0, time));

    /// <summary>Zeit in Sekunden zu einer Position in Schlägen.</summary>
    public double TimeAt(double beat) => _tempoMap.BeatToSeconds(beat);

    /// <summary>
    /// Noten, die im Zeitraum beginnen oder noch klingen: <paramref name="lookBack"/> Sekunden vor bis
    /// <paramref name="lookAhead"/> Sekunden nach <paramref name="time"/>; längere Noten reichen weiter zurück.
    /// </summary>
    public ReadOnlySpan<VisualNote> NotesAround(double time, double lookBack, double lookAhead)
    {
        int first = firstNoteFrom(time - Math.Max(lookBack, Math.Min(LongestNote, 30.0) + 0.5));
        int end = firstNoteFrom(time + lookAhead);
        return _notes.AsSpan(first, end - first);
    }

    /// <summary>Nachhall des letzten Schlags: 1 beim Anschlag, dann abklingend; 0 ohne Schlag.</summary>
    /// <param name="hits">Schläge.</param>
    /// <param name="time">Zeit in Sekunden.</param>
    /// <param name="decaySeconds">Abklingzeit.</param>
    public static float Pulse(ReadOnlySpan<VisualHit> hits, double time, double decaySeconds)
    {
        int lower = 0;
        int upper = hits.Length;
        while (lower < upper)
        {
            int middle = (lower + upper) / 2;
            if (hits[middle].Time <= time + 1e-4)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower == 0 ? 0f : (float)(Math.Exp(-(time - hits[lower - 1].Time) / decaySeconds) * hits[lower - 1].Velocity);
    }

    /// <summary>
    /// Baut die Zeitleiste aus einem Projekt: nur hörbare Spuren (Stumm, Solo) und Noten, mit Swing, Wirbeln und
    /// Wahrscheinlichkeit wie bei der Wiedergabe. Im Oberflächen-Thread aufrufen.
    /// </summary>
    public static VisualSong FromProject(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        TempoMap tempoMap = TempoMap.FromProject(project);
        bool hasSolo = project.Tracks.Exists(track => track.IsSoloed);
        List<VisualNote> notes = [];
        List<VisualHit> kicks = [];
        List<VisualHit> snares = [];
        List<VisualHit> hats = [];
        int partCount = 0;
        foreach (TrackDefinition track in project.Tracks)
        {
            if (track.IsMuted || (hasSolo && !track.IsSoloed))
            {
                continue;
            }

            bool isDrumTrack = track.IsDrumTrack();
            int noteCountBefore = notes.Count;
            foreach (MidiClipDefinition clip in track.Clips)
            {
                if (clip.IsAudio)
                {
                    continue;
                }

                foreach (NoteDefinition note in clip.Notes)
                {
                    addNote(clip, note, isDrumTrack);
                }
            }

            if (notes.Count > noteCountBefore)
            {
                partCount++;
            }
        }

        return new VisualSong(tempoMap, notes, kicks, snares, hats);

        void addNote(MidiClipDefinition clip, NoteDefinition note, bool isDrumTrack)
        {
            double clipEnd = clip.StartBeat + clip.LengthBeats;
            double writtenStart = clip.StartBeat + note.StartBeat;
            if (writtenStart >= clipEnd || !NoteTiming.Sounds(clip, note, writtenStart))
            {
                return;
            }

            double startBeat = clip.StartBeat + NoteTiming.PlayedStartBeat(clip, note);
            double endBeat = Math.Min(startBeat + note.LengthBeats, clipEnd);
            int repeatCount = NoteTiming.RepeatCount(note);
            double repeatBeats = (endBeat - startBeat) / repeatCount;
            float velocity = (float)Math.Clamp(note.Velocity, 0.0, 1.0);
            for (int repeat = 0; repeat < repeatCount; repeat++)
            {
                double time = tempoMap.BeatToSeconds(startBeat + (repeat * repeatBeats));
                if (!isDrumTrack)
                {
                    double end = tempoMap.BeatToSeconds(startBeat + ((repeat + 1) * repeatBeats));
                    notes.Add(new VisualNote(time, Math.Max(0.01, end - time), note.NoteNumber, velocity, partCount));
                    continue;
                }

                // Belegung nach General MIDI, wie bei AF Pads und dem AF GMSynth.
                List<VisualHit>? target = note.NoteNumber switch
                {
                    35 or 36 => kicks,
                    37 or 38 or 39 or 40 => snares,
                    42 or 44 or 46 => hats,
                    _ => null,
                };
                target?.Add(new VisualHit(time, velocity));
            }
        }
    }

    private int firstNoteFrom(double time)
    {
        int lower = 0;
        int upper = _notes.Length;
        while (lower < upper)
        {
            int middle = (lower + upper) / 2;
            if (_notes[middle].Time < time)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }
}
