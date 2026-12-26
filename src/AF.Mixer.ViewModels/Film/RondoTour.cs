using System.Windows.Input;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Rondo;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Handgriffe und Begleitung für den Film über AF Rondo. Alle Zeiten sind Schläge ab dem Beginn des laufenden Abschnitts.</summary>
internal sealed class RondoTour(MainViewModel main, IFilmAudio audio, string title, double tempo, string chords)
{
    private readonly List<(double Beat, string Name, Action<FilmScript> Act)> _cues = [];
    private readonly List<(double Start, double End, Action<double> Act)> _ramps = [];
    private readonly List<TrackDefinition> _tracks = [];
    private readonly string[] _chords = chords.Split(' ');
    private double _start;
    private double _end;

    /// <summary>Eingangspegel des Limiters in der Summe.</summary>
    internal double Gain { get; init; } = 6.0;

    /// <summary>Ende des laufenden Abschnitts.</summary>
    internal double End => _end;

    private RondoViewModel Rondo => main.Rondo;

    /// <summary>Beginnt einen Abschnitt.</summary>
    internal void Say(double beats, string heading, string line)
    {
        _start = _end;
        _end = _start + beats;
        if (heading.Length > 0)
        {
            _cues.Add((_start, FormattableString.Invariant($"TEXT|{_start + 0.6:0.##}|{_end - 0.4:0.##}|{heading}|{line}"), _ => { }));
        }
    }

    /// <summary>Handgriff.</summary>
    internal void Do(double offset, string name, Action act) => _cues.Add((_start + offset, name, _ => act()));

    /// <summary>Gleitende Bewegung.</summary>
    internal void Glide(double from, double to, Action<double> act) => _ramps.Add((_start + from, _start + to, act));

    /// <summary>Kamera für den Schnitt: Bereich des Fensters und Vergrößerung.</summary>
    internal void Camera(double offset, string area, double zoom) => Do(offset, FormattableString.Invariant($"CAM|{_start + offset:0.##}|{area}|{zoom}"), () => { });

    /// <summary>Zeigt mit der Maus auf etwas; null = Zeiger weg.</summary>
    internal void Point(double offset, Func<FilmFocus?> focus) => Do(offset, "Zeiger", () => FilmPointer.Focus = focus());

    /// <summary>Drückt die Maustaste kurz und tut etwas.</summary>
    internal void Press(double offset, Func<FilmFocus?> focus, Action act)
    {
        Point(Math.Max(0.0, offset - 1.3), focus);
        Do(offset, "Drücken", () =>
        {
            FilmPointer.IsPressed = true;
            act();
        });
        Do(offset + 0.3, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    /// <summary>Schaltet einen Schritt im Rhythmusring.</summary>
    internal void Click(double offset, int ringIndex, int stepIndex, double value = 0.5)
    {
        Point(Math.Max(0.0, offset - 1.2), () => stagePoint(ringIndex, stepIndex, value));
        Do(offset, "Klick", () =>
        {
            ensureSize();
            FilmPointer.IsPressed = true;
            (double left, double top) = Rondo.Stage.positionOf(ringIndex, stepIndex, value);
            if (!Rondo.BeginStageDrag(left, top))
            {
                throw new InvalidOperationException("Kein Schritt getroffen");
            }
        });
        Do(offset + 0.3, "Loslassen", () =>
        {
            FilmPointer.IsPressed = false;
            Rondo.EndStageDrag();
        });
        Do(offset + 1.0, "Weg", () => Rondo.LeaveStage());
    }

    /// <summary>Zieht mit gedrückter Taste an einem Ring entlang.</summary>
    internal void Sweep(double from, double to, int ringIndex, params double[] values)
    {
        (double Step, double Value) at(double part)
        {
            double place = part * (values.Length - 1);
            int index = Math.Min((int)place, values.Length - 2);
            double share = InstrumentTour.Ease(place - index);
            return (place, InstrumentTour.Mix(values[index], values[index + 1], share));
        }

        Point(Math.Max(0.0, from - 1.4), () => stagePoint(ringIndex, 0.0, values[0]));
        Do(from, "Greifen", () =>
        {
            ensureSize();
            FilmPointer.IsPressed = true;
            (double left, double top) = Rondo.Stage.positionOf(ringIndex, 0.0, values[0]);
            if (!Rondo.BeginStageDrag(left, top))
            {
                throw new InvalidOperationException("Kein Schritt getroffen");
            }
        });
        Glide(from + 0.01, to, part =>
        {
            (double step, double value) = at(part);
            FilmPointer.Focus = stagePoint(ringIndex, step, value);
            (double left, double top) = Rondo.Stage.positionOf(ringIndex, step, value);
            Rondo.DragStage(left, top);
        });
        Do(to + 0.1, "Loslassen", () =>
        {
            FilmPointer.IsPressed = false;
            Rondo.EndStageDrag();
            Rondo.LeaveStage();
        });
    }

    /// <summary>Dreht einen der vier großen Regler über mehrere Stellungen.</summary>
    internal void Turn(double from, double to, RondoMacro macro, params double[] values)
    {
        RondoMacroViewModel knob() => Rondo.Macros.First(candidate => candidate.Macro == macro);
        Point(Math.Max(0.0, from - 1.5), () => new FilmFocus(knob(), "Knob"));
        Do(from, "Drehen", () => FilmPointer.IsPressed = true);
        Glide(from + 0.01, to, part =>
        {
            double place = part * (values.Length - 1);
            int index = Math.Min((int)place, values.Length - 2);
            knob().Value = InstrumentTour.Mix(values[index], values[index + 1], InstrumentTour.Ease(place - index));
        });
        Do(to + 0.1, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    /// <summary>Öffnet ein Menü, zeigt auf einen Eintrag und wählt ihn.</summary>
    internal void Menu(double offset, Func<FilmFocus> button, Func<IReadOnlyList<Menus.MenuEntryViewModel>> entries, int entryIndex, double thinking = 2.6)
    {
        Press(offset, button, () => FilmPointer.Menu = button());
        Point(offset + 1.0, () => new FilmFocus(null, "MenuItem", RackName: entries()[entryIndex].Title));
        Do(offset + thinking, "Wählen", () => FilmPointer.IsPressed = true);
        Do(offset + thinking + 0.3, "Gewählt", () =>
        {
            FilmPointer.IsPressed = false;
            FilmPointer.Menu = null;
            FilmPointer.Focus = null;
            entries()[entryIndex].Command!.Execute(null);
        });
    }

    /// <summary>Element mit diesem Namen oder Text, wahlweise zu einem bestimmten Modell.</summary>
    internal static FilmFocus Named(string name, object? context = null, double horizontal = 0.5) => new(context, "Named", horizontal, 0.5, RackName: name);

    /// <summary>Text der Oberfläche.</summary>
    internal string Text(string key) => Rondo.text(key);

    /// <summary>Wechselt das gefilmte Fenster: main oder rondo.</summary>
    internal void Target(double offset, string target, string trackName = "") => _cues.Add((_start + offset, "Bild " + target, script =>
    {
        FilmPointer.Focus = null;
        FilmPointer.IsPressed = false;
        if (trackName.Length > 0)
        {
            Open(trackName);
        }

        if (target == "main")
        {
            main.Arrangement.SelectClip(null);
            main.Arrangement.ZoomToFitCommand.Execute(null);
        }

        script.Target = target;
    }));

    /// <summary>Öffnet den Rondo-Clip einer Spur, der gerade klingt.</summary>
    internal void Open(string trackName)
    {
        double beat = audio.Engine!.PositionBeats + 0.05;
        TrackViewModel track = main.Tracks.First(candidate => candidate.Name == trackName);
        ClipViewModel clip = track.Clips.FirstOrDefault(candidate => candidate.IsRondo && candidate.StartBeat <= beat && beat < candidate.EndBeat) ?? track.Clips.First(candidate => candidate.IsRondo);
        main.OpenRondo(clip);
        ensureSize();
    }

    /// <summary>Neue Spur.</summary>
    internal TrackDefinition Track(string name, InstrumentKind kind, string preset, double decibels, string color, double reverb = 0.2)
    {
        if (!InstrumentCatalog.PresetsFor(kind).Any(candidate => candidate.Identifier == preset))
        {
            throw new InvalidOperationException("Unbekannter Klang " + preset);
        }

        TrackDefinition track = new() { Name = name, InstrumentKind = kind, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = decibels, SendLevels = [reverb, 0.0] };
        _tracks.Add(track);
        return track;
    }

    /// <summary>Rondo-Clip auf einer Spur.</summary>
    internal static void Rings(TrackDefinition track, RondoPattern pattern, double from, double to, string name = "Rondo")
    {
        RondoContent content = new() { Pattern = pattern };
        content.KeepCurrent();
        track.Clips.Add(new MidiClipDefinition { Name = name, StartBeat = from, LengthBeats = to - from, Rondo = content });
    }

    /// <summary>Gehaltene Akkorde über einen Bereich.</summary>
    internal TrackDefinition Pad(string preset, InstrumentKind kind, double decibels, double from, double to)
    {
        TrackDefinition pad = Track("Pad", kind, preset, decibels, "track-teal", 0.3);
        MidiClipDefinition clip = new() { Name = "Chords", StartBeat = from, LengthBeats = to - from };
        for (double beat = from; beat < to; beat += 4.0)
        {
            foreach (int note in tones(beat))
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = beat - from, LengthBeats = 4.0, NoteNumber = note, Velocity = 0.7 });
            }
        }

        pad.Clips.Add(clip);
        return pad;
    }

    /// <summary>Ausgeschriebener Bass auf den Grundtönen.</summary>
    internal TrackDefinition Bass(string preset, InstrumentKind kind, double decibels, double from, double to, params double[] hits)
    {
        TrackDefinition bass = Track("Bass", kind, preset, decibels, "track-green", 0.0);
        MidiClipDefinition clip = new() { Name = "Bass", StartBeat = from, LengthBeats = to - from };
        for (double beat = from; beat < to; beat += 4.0)
        {
            for (int hitIndex = 0; hitIndex < hits.Length; hitIndex++)
            {
                double next = hitIndex + 1 < hits.Length ? hits[hitIndex + 1] : 4.0;
                clip.Notes.Add(new NoteDefinition { StartBeat = beat - from + hits[hitIndex], LengthBeats = Math.Max(0.2, (next - hits[hitIndex]) * 0.85), NoteNumber = rootAt(beat), Velocity = hitIndex == 0 ? 0.85 : 0.7 });
            }
        }

        bass.Clips.Add(clip);
        return bass;
    }

    /// <summary>Lädt das Projekt, öffnet das Fenster und liefert den Drehplan.</summary>
    internal FilmScript Build(string openTrack)
    {
        ProjectDocument project = new() { Name = title, TempoBeatsPerMinute = tempo, KeyRootPitchClass = 9, KeyIsMinor = true };
        project.Tracks.AddRange(_tracks);
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Clear();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = Gain } });
        main.LoadProject(project, null);
        return Start(openTrack, 0.0);
    }

    /// <summary>Drehplan für das geladene Projekt ab einer Stelle.</summary>
    internal FilmScript Start(string openTrack, double fromBeat)
    {
        FilmScript script = new() { BeatsPerMinute = tempo, LengthBeats = _end };
        script.At(0.0, "Start", () => { });
        foreach ((double beat, string name, Action<FilmScript> act) in _cues)
        {
            script.At(beat, name, () => act(script));
        }

        foreach ((double start, double end, Action<double> act) in _ramps)
        {
            script.Ramp(start, end, act);
        }

        audio.Engine!.SeekToBeat(fromBeat);
        Open(openTrack);
        script.Target = "rondo";
        audio.Engine!.Play();
        return script;
    }

    private void ensureSize()
    {
        if (Rondo.Stage.Width < 40.0)
        {
            Rondo.ResizeStage(900.0, 480.0);
        }
    }

    private FilmFocus stagePoint(int ringIndex, double step, double value)
    {
        ensureSize();
        (double left, double top) = Rondo.Stage.positionOf(ringIndex, step, value);
        return new FilmFocus(null, "RondoStage", left / Rondo.Stage.Width, top / Rondo.Stage.Height);
    }

    private int rootAt(double beat) => _chords[(int)(beat / 4.0) % _chords.Length] switch { "Am" => 33, "F" => 29, "C" => 36, "G" => 31, "Dm" => 38, "Em" => 28, _ => throw new InvalidOperationException("Akkord") };

    private int[] tones(double beat) => _chords[(int)(beat / 4.0) % _chords.Length] switch
    {
        "Am" => [57, 60, 64],
        "F" => [57, 60, 65],
        "C" => [55, 60, 64],
        "G" => [55, 59, 62],
        "Dm" => [57, 62, 65],
        "Em" => [55, 59, 64],
        _ => throw new InvalidOperationException("Akkord"),
    };
}
