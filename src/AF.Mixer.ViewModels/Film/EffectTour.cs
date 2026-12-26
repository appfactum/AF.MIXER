using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Handgriffe für die Takes des Effektfilms: Musik, Effekt, Schalter und Regler. Alle Zeiten sind Schläge ab dem Beginn der Szene.</summary>
internal sealed class EffectTour(MainViewModel main, IFilmAudio audio, double lengthBeats)
{
    /// <summary>Tempo aller Takes.</summary>
    internal const double Tempo = 110.0;

    /// <summary>Länge der Schleife, die jeder Take dreimal spielt.</summary>
    internal const double Loop = 8.0;

    private readonly List<(double Beat, string Name, Action Act)> _cues = [];
    private readonly List<(double Start, double End, Action<double> Act)> _ramps = [];

    /// <summary>Projekt des Takes.</summary>
    internal ProjectDocument Project { get; } = new() { Name = "Effects", TempoBeatsPerMinute = Tempo, KeyRootPitchClass = 9, KeyIsMinor = true };

    /// <summary>Kanal, dessen Kette gezeigt wird.</summary>
    internal DeviceTargetViewModel Shown => main.Devices!.SelectedTarget!;

    /// <summary>Handgriff.</summary>
    internal void Do(double beat, string name, Action act) => _cues.Add((beat, name, act));

    /// <summary>Text für den Schnitt.</summary>
    internal void Say(double from, double to, string state, string line) => Do(from, FormattableString.Invariant($"TEXT|{from}|{to}|{state}|{line}"), static () => { });

    /// <summary>Neue Spur mit einem Klang aus dem Katalog.</summary>
    internal TrackDefinition Track(string name, string preset, double decibels, string color = "track-teal")
    {
        InstrumentKind kind = Enum.GetValues<InstrumentKind>().First(candidate => InstrumentCatalog.PresetsFor(candidate).Any(entry => entry.Identifier == preset));
        TrackDefinition track = new() { Name = name, InstrumentKind = kind, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = decibels, SendLevels = [0.0, 0.0] };
        track.Clips.Add(new MidiClipDefinition { Name = name, StartBeat = 0.0, LengthBeats = lengthBeats });
        Project.Tracks.Add(track);
        return track;
    }

    /// <summary>Schreibt eine Schleife von acht Schlägen so oft, wie der Take lang ist.</summary>
    internal TrackDefinition Notes(TrackDefinition track, params (double Start, double Length, int Note, double Velocity)[] notes)
    {
        MidiClipDefinition clip = (MidiClipDefinition)track.Clips[0];
        for (double offset = 0.0; offset < lengthBeats; offset += Loop)
        {
            foreach ((double start, double length, int note, double velocity) in notes)
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = offset + start, LengthBeats = length, NoteNumber = note, Velocity = velocity });
            }
        }

        return track;
    }

    /// <summary>Akkorde: je Eintrag Beginn, Länge und Töne.</summary>
    internal TrackDefinition Chords(TrackDefinition track, double velocity, params (double Start, double Length, int[] Notes)[] chords)
        => Notes(track, [.. chords.SelectMany(chord => chord.Notes.Select(note => (chord.Start, chord.Length, note, velocity)))]);

    /// <summary>Schlagzeugspur aus Mustern in Sechzehnteln (X laut, x mittel, o leise).</summary>
    internal TrackDefinition Drums(string preset, double decibels, params (int Note, string Pattern)[] rows)
    {
        TrackDefinition drums = Track("Drums", preset, decibels, "track-red");
        List<(double, double, int, double)> notes = [];
        foreach ((int note, string pattern) in rows)
        {
            for (int step = 0; step < 32; step++)
            {
                double velocity = pattern[step % pattern.Length] switch { 'X' => 0.95, 'x' => 0.72, 'o' => 0.42, _ => 0.0 };
                if (velocity > 0.0)
                {
                    notes.Add((step * 0.25, 0.22, note, velocity));
                }
            }
        }

        return Notes(drums, [.. notes]);
    }

    /// <summary>Hängt einen Effekt an eine Kette; ausgeschaltet, bis der Film ihn einschaltet.</summary>
    internal static void Effect(List<EffectDefinition> chain, string kind, bool isOn, params (string Name, double Value)[] values)
        => chain.Add(new EffectDefinition { Kind = kind, IsBypassed = !isOn, Parameters = values.ToDictionary(value => value.Name, value => value.Value) });

    /// <summary>Karte des gezeigten Effekts.</summary>
    internal EffectViewModel Card(string kind) => Shown.Effects.First(effect => effect.Definition.Kind == kind);

    /// <summary>Schaltet einen Effekt mit der Maus ein.</summary>
    internal void Switch(double beat, string kind) => press(beat, () => new FilmFocus(Card(kind), "Named", RackName: "Switch effect on or off (compare with and without)"), () => main.Devices!.SetBypassed(Card(kind).Definition, false));

    /// <summary>Schaltet einen MIDI-Effekt mit der Maus ein.</summary>
    internal void Switch(double beat, string name, Func<object> card, Action act) => press(beat, () => new FilmFocus(card(), "Named", RackName: name), act);

    /// <summary>Klickt auf ein Bedienelement und tut etwas.</summary>
    internal void Click(double beat, Func<FilmFocus?> focus, Action act) => press(beat, focus, act);

    /// <summary>Dreht einen Effektregler über mehrere Werte (in der Einheit des Reglers).</summary>
    internal void Turn(double from, double to, string kind, string parameter, params double[] values)
    {
        EffectParameterViewModel knob() => Card(kind).Parameters.First(candidate => candidate.Info.Identifier == parameter);
        turn(from, to, () => new FilmFocus(knob(), "Knob"), place => knob().KnobPosition = place, [.. values.Select((_, index) => (Func<double>)(() => knob().Info.ToNormalized(values[index])))]);
    }

    /// <summary>Zieht das mittlere Band an der Kurve des Equalizers.</summary>
    internal void DragBand(double from, double to, params double[] frequencies)
    {
        double current = frequencies[0];
        FilmFocus handle() => new(null, "EqCurve", Math.Log(current / 20.0) / Math.Log(1_000.0), 0.32);
        turn(from, to, handle, value =>
        {
            current = Math.Exp(value);
            main.Devices!.ChangeParameter(Card("eq").Definition, "midFrequency", current);
            FilmPointer.Focus = handle();
        }, [.. frequencies.Select(value => (Func<double>)(() => Math.Log(value)))]);
    }

    /// <summary>Dreht einen benannten Regler einer MIDI-Karte.</summary>
    internal void Turn(double from, double to, string name, Func<object> card, Action<double> set, params double[] values)
        => turn(from, to, () => new FilmFocus(card(), "Named", 0.5, 0.5, RackName: name), set, [.. values.Select(value => (Func<double>)(() => value))]);

    /// <summary>Lädt das Projekt, zeigt die Kette und liefert den Drehplan.</summary>
    internal FilmScript Build(string trackName, Func<EffectTour, object>? card, double dockHeight, bool hasSafety = true)
    {
        Project.EnsureDefaultMixerSetup();
        List<EffectDefinition> shownOnMaster = [.. Project.MasterEffects.Where(effect => _ownMaster.Contains(effect.Kind))];
        Project.MasterEffects.Clear();
        Project.MasterEffects.AddRange(shownOnMaster);
        if (hasSafety)
        {
            Effect(Project.MasterEffects, "limiter", true, ("inputGain", 0.0), ("ceiling", -0.3));
        }

        main.LoadProject(Project, null);
        main.IsBrowserVisible = false;
        main.VirtualKeyboard.IsShown = false;
        FilmPointer.DockHeight = dockHeight;
        FilmPointer.Focus = null;
        FilmScript script = new() { BeatsPerMinute = Tempo, LengthBeats = lengthBeats };
        script.At(0.0, "Start", () => { });
        foreach ((double beat, string name, Action act) in _cues)
        {
            script.At(beat, name, act);
        }

        foreach ((double start, double end, Action<double> act) in _ramps)
        {
            script.Ramp(start, end, act);
        }

        if (trackName.Length == 0)
        {
            main.ShowMasterDevicesCommand.Execute(null);
        }
        else
        {
            main.ShowTrackDevicesCommand.Execute(main.Tracks.First(track => track.Name == trackName));
        }

        main.Arrangement.SelectClip(null);
        main.Arrangement.ZoomToFitCommand.Execute(null);
        FilmPointer.Card = card?.Invoke(this);
        audio.Engine!.SeekToBeat(0.0);
        audio.Engine!.Play();
        return script;
    }

    private readonly HashSet<string> _ownMaster = [];

    /// <summary>Effekt in der Summe.</summary>
    internal void Master(string kind, params (string Name, double Value)[] values)
    {
        _ownMaster.Add(kind);
        Effect(Project.MasterEffects, kind, false, values);
    }

    private void press(double beat, Func<FilmFocus?> focus, Action act)
    {
        Do(Math.Max(0.0, beat - 2.2), "Zeiger", () => FilmPointer.Focus = focus());
        Do(beat - 0.25, "Drücken", () => FilmPointer.IsPressed = true);
        Do(beat, "Klick", act);
        Do(beat + 0.25, "Loslassen", () => FilmPointer.IsPressed = false);
        Do(beat + 1.0, "Weg", () => FilmPointer.Focus = null);
    }

    private void turn(double from, double to, Func<FilmFocus> focus, Action<double> set, Func<double>[] values)
    {
        Do(from - 1.6, "Zeiger", () => FilmPointer.Focus = focus());
        Do(from - 0.1, "Greifen", () => FilmPointer.IsPressed = true);
        _ramps.Add((from, to, part =>
        {
            double place = part * (values.Length - 1);
            int index = Math.Min((int)place, values.Length - 2);
            set(InstrumentTour.Mix(values[index](), values[index + 1](), InstrumentTour.Ease(place - index)));
        }));
        Do(to + 0.1, "Loslassen", () => FilmPointer.IsPressed = false);
        Do(to + 0.9, "Weg", () => FilmPointer.Focus = null);
    }
}
