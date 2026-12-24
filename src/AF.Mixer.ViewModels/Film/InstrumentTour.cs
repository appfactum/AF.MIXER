using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Spielweisen der Beispielmusik.</summary>
internal enum TourStyle
{
    /// <summary>Stille.</summary>
    Rest,

    /// <summary>Akkord über den ganzen Takt.</summary>
    Hold,

    /// <summary>Akkord auf 1 und 3.</summary>
    Half,

    /// <summary>Kurze Akkorde im Rhythmus.</summary>
    Comp,

    /// <summary>Gebrochener Akkord in Achteln.</summary>
    Arpeggio,

    /// <summary>Gebrochener Akkord in Sechzehnteln.</summary>
    FastArpeggio,

    /// <summary>Basslinie auf dem Grundton.</summary>
    Bass,

    /// <summary>Ruhiger Bass mit langen Tönen.</summary>
    LongBass,

    /// <summary>Linke Hand mit Grundton, rechte Hand gebrochen.</summary>
    Ballad,

    /// <summary>Melodie des Kapitels über liegenden Akkorden.</summary>
    Song,

    /// <summary>Nur die Melodie des Kapitels.</summary>
    Melody,

    /// <summary>Ein gehaltener Ton je Takt (Klänge mit eigenem Sequenzer).</summary>
    Drone,
}

/// <summary>Ein Akkord: Grundton im Bass und die Töne der rechten Hand.</summary>
internal sealed record TourChord(int Root, int[] Notes);

/// <summary>
/// Rundgang durch ein Instrument: Abschnitt für Abschnitt mit Text, Musik und Handgriffen. Alle Zeiten sind Schläge ab dem
/// Beginn des laufenden Abschnitts.
/// </summary>
internal sealed class InstrumentTour
{
    private readonly MainViewModel _main;
    private readonly IFilmAudio _audio;
    private readonly List<(double Beat, string Name, Action<FilmScript> Act)> _cues = [];
    private readonly List<(double Start, double End, Action<double> Act)> _ramps = [];
    private readonly TrackDefinition _track;
    private readonly MidiClipDefinition _clip;
    private readonly List<TrackDefinition> _others = [];
    private readonly double _tempo;
    private double _start;
    private double _end;

    internal InstrumentTour(MainViewModel main, IFilmAudio audio, string name, InstrumentKind kind, string preset, double tempo, TourChord[] chords)
    {
        _main = main;
        _audio = audio;
        _tempo = tempo;
        Chords = chords;
        _track = new TrackDefinition { Name = name, InstrumentKind = kind, PresetIdentifier = preset, ColorToken = "track-amber", VolumeDecibels = -6.0 };
        _clip = new MidiClipDefinition { Name = name, StartBeat = 0.0 };
    }

    /// <summary>Akkordfolge, ein Akkord je Takt.</summary>
    internal TourChord[] Chords { get; set; }

    /// <summary>Melodie des Kapitels über die ganze Akkordfolge.</summary>
    internal (double Start, double Length, int Note)[] Line { get; set; } = [];

    /// <summary>Spielweise ab dem nächsten Abschnitt.</summary>
    internal TourStyle Style { get; set; } = TourStyle.Hold;

    /// <summary>Verschiebung in Halbtönen.</summary>
    internal int Shift { get; set; }

    /// <summary>Anschlag.</summary>
    internal double Velocity { get; set; } = 0.75;

    /// <summary>Eingangspegel des Limiters in der Summe.</summary>
    internal double Gain { get; init; } = 6.0;

    /// <summary>Grundton der Tonart.</summary>
    internal int KeyRoot { get; init; }

    /// <summary>Tonart in Moll.</summary>
    internal bool IsMinor { get; init; }

    /// <summary>Beginn des laufenden Abschnitts.</summary>
    internal double Start => _start;

    /// <summary>Ende des laufenden Abschnitts.</summary>
    internal double End => _end;

    /// <summary>Die Spurbeschreibung des Instruments.</summary>
    internal TrackDefinition Definition => _track;

    /// <summary>Spur des Instruments.</summary>
    internal TrackViewModel Track => _main.Tracks.First(candidate => candidate.Name == _track.Name);

    /// <summary>Editor-Fenster des Instruments.</summary>
    internal InstrumentEditorViewModel Editor => _main.InstrumentEditors.First(window => ReferenceEquals(window.Track, Track));

    private SignalPathViewModel Path => Editor.MonoEditor?.SignalPath ?? Editor.PolyEditor?.SignalPath ?? Editor.SawEditor?.SignalPath ?? Editor.WaveEditor?.SignalPath
        ?? Editor.FmEditor?.SignalPath ?? Editor.OrganEditor?.SignalPath ?? Editor.KeysEditor?.SignalPath ?? Editor.PadsEditor!.SignalPath;

    private ModulationStripViewModel Strip => Editor.MonoEditor?.ModulationStrip ?? Editor.PolyEditor?.ModulationStrip ?? Editor.SawEditor?.ModulationStrip ?? Editor.WaveEditor?.ModulationStrip
        ?? Editor.FmEditor?.ModulationStrip ?? Editor.OrganEditor?.ModulationStrip ?? Editor.KeysEditor?.ModulationStrip ?? Editor.PadsEditor!.ModulationStrip;

    /// <summary>Zeigt die Reglerseite eines Moduls, auf der ein Bedienelement liegt, und liefert es.</summary>
    internal MonoControlViewModel Reveal(string module, string label)
    {
        MonoControlViewModel control = Control(module, label);
        SoundModuleViewModel owner = Path.Modules.First(candidate => candidate.Id == module);
        if (owner.ShowsGroups && owner.Groups.FirstOrDefault(group => group.Controls.Any(candidate => ReferenceEquals(unwrap(candidate), control))) is { } page && !ReferenceEquals(page, owner.SelectedGroup))
        {
            owner.SelectGroup(page);
        }

        return control;
    }

    /// <summary>Zeigt zum Klangwechsel ein anderes Modul und den ersten Reiter.</summary>
    internal void Vary(double offset, int turn) => Do(offset, "Ansicht", () =>
    {
        if (Editor.GmEditor is not null || Editor.SamplerEditor is not null || Editor.RackEditor is not null || Editor.SwarmEditor is not null)
        {
            return;
        }

        List<SoundModuleViewModel> active = [.. Path.Modules.Where(module => module.IsActive)];
        Path.Select(active[(turn * 2) % active.Count]);
        Strip.Select(Strip.Tabs[Math.Min(turn % 2, Strip.Tabs.Count - 1)].Id);
    });

    /// <summary>Beginnt einen Abschnitt mit Text und spielt dazu Musik in der eingestellten Weise.</summary>
    internal void Say(double beats, string title, string line)
    {
        _start = _end;
        _end = _start + beats;
        Write(_clip, _start, _end, Style, Shift, Velocity);
        double from = _start + (_start == 0.0 ? 7.6 : 0.25);
        if (title.Length > 0)
        {
            _cues.Add((_start, FormattableString.Invariant($"TEXT|{from:0.##}|{_end - 0.35:0.##}|{title}|{line}"), _ => { }));
        }
    }

    /// <summary>Handgriff zu einer Zeit im Abschnitt.</summary>
    internal void Do(double offset, string name, Action act) => _cues.Add((_start + offset, name, _ => act()));

    /// <summary>Handgriff, der im Hintergrund lädt: Der Film wartet darauf.</summary>
    internal void Load(double offset, string name, Func<Task> act) => _cues.Add((_start + offset, name, script => script.Pending = act()));

    /// <summary>Gleitende Bewegung im Abschnitt.</summary>
    internal void Glide(double from, double to, Action<double> act) => _ramps.Add((_start + from, _start + to, act));

    /// <summary>Zeigt mit der Maus auf etwas.</summary>
    internal void Point(double offset, Func<FilmFocus?> focus, double zoom = 0.0) => Do(offset, "Zeiger", () =>
    {
        FilmPointer.Focus = focus();
        if (zoom > 0.0)
        {
            FilmPointer.Zoom = zoom;
        }
    });

    /// <summary>Zeigt das ganze Fenster ohne Zeiger.</summary>
    internal void Wide(double offset = 0.0) => Do(offset, "Ganz", () =>
    {
        FilmPointer.Focus = null;
        FilmPointer.Zoom = 1.0;
    });

    /// <summary>Bühne des Schwarms bildfüllend (nur ein Vermerk für den Schnitt).</summary>
    internal void Full(double from, double to) => Do(from, FormattableString.Invariant($"VOLL|{_start + from:0.##}|{_start + to:0.##}"), () => { });

    /// <summary>Wechselt das gefilmte Fenster (main oder editor:Spurname).</summary>
    internal void Target(double offset, string target) => _cues.Add((_start + offset, "Bild " + target, script =>
    {
        if (target.StartsWith("editor:", StringComparison.Ordinal))
        {
            TrackViewModel shown = _main.Tracks.First(candidate => candidate.Name == target[7..]);
            _main.SelectTrack(shown);
            _main.OpenInstrumentEditor(shown);
        }
        else
        {
            _main.Arrangement.SelectClip(null);
            _main.Arrangement.ZoomToFitCommand.Execute(null);
        }

        script.Target = target;
    }));

    /// <summary>Öffnet ein Modul im Signalweg.</summary>
    internal void Module(double offset, string id, double zoom = 1.0)
    {
        Point(Math.Max(0.0, offset - 0.8), () => new FilmFocus(Path.Modules.First(module => module.Id == id)), zoom);
        Do(offset, "Modul " + id, () => Path.Select(id));
    }

    /// <summary>Dreht einen Regler eines Moduls; der Verlauf bekommt die Ausgangsstellung und den Anteil.</summary>
    internal void Turn(double from, double to, string module, string label, Func<double, double, double> course, double zoom = 1.55)
    {
        double initial = 0.0;
        Do(Math.Max(0.0, from - 1.0), "Regler " + label, () =>
        {
            FilmPointer.Focus = new FilmFocus(Reveal(module, label));
            FilmPointer.Zoom = zoom;
        });
        Do(from, "Drehen " + label, () =>
        {
            initial = ((MonoKnobViewModel)Control(module, label)).Position;
            FilmPointer.IsPressed = true;
        });
        Glide(from + 0.01, to, part => ((MonoKnobViewModel)Control(module, label)).Position = Math.Clamp(course(initial, part), 0.0, 1.0));
        Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    /// <summary>Dreht einen Regler auf eine Stellung.</summary>
    internal void TurnTo(double from, double to, string module, string label, double target, double zoom = 1.55)
        => Turn(from, to, module, label, (initial, part) => Mix(initial, target, Ease(part)), zoom);

    /// <summary>Dreht einen Regler hin und wieder zurück.</summary>
    internal void Swing(double from, double to, string module, string label, double target, double zoom = 1.55)
        => Turn(from, to, module, label, (initial, part) => Mix(initial, target, Math.Sin(part * Math.PI)), zoom);

    /// <summary>Wählt eine Möglichkeit einer Auswahl.</summary>
    internal void Choose(double offset, string module, string label, int option, double zoom = 1.55)
    {
        Point(Math.Max(0.0, offset - 0.8), () => new FilmFocus(Reveal(module, label)), zoom);
        Do(offset, "Wahl " + label, () => ((MonoChoiceViewModel)Control(module, label)).Select(option));
    }

    /// <summary>Stellt einen Schalter.</summary>
    internal void Switch(double offset, string module, string label, bool isOn, double zoom = 1.55)
    {
        Point(Math.Max(0.0, offset - 0.8), () => new FilmFocus(Reveal(module, label)), zoom);
        Do(offset, "Schalter " + label, () => ((MonoToggleViewModel)Control(module, label)).IsChecked = isOn);
    }

    /// <summary>Öffnet einen Reiter der Modulationsleiste.</summary>
    internal void Tab(double offset, string id, double zoom = 1.0)
    {
        Point(Math.Max(0.0, offset - 0.8), () => new FilmFocus(Strip.Tabs.First(tab => tab.Id == id)), zoom);
        Do(offset, "Reiter " + id, () => Strip.Select(id));
    }

    /// <summary>Dreht einen Regler im Reiter eines Modulators.</summary>
    internal void TurnSource(double from, double to, string tab, string label, double target)
    {
        double initial = 0.0;
        Point(Math.Max(0.0, from - 1.0), () => new FilmFocus(SourceControl(tab, label)), 1.55);
        Do(from, "Drehen " + label, () =>
        {
            initial = ((MonoKnobViewModel)SourceControl(tab, label)).Position;
            FilmPointer.IsPressed = true;
        });
        Glide(from + 0.01, to, part => ((MonoKnobViewModel)SourceControl(tab, label)).Position = Mix(initial, target, Ease(part)));
        Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    /// <summary>Zieht eine Modulationsquelle mit der Maus auf einen Regler: greifen, ziehen, loslassen (rund sechs Schläge).</summary>
    internal void Drag(double offset, string tab, string module, string label, int chip = 0, double travel = 3.6)
    {
        Do(offset, "Quelle " + tab, () =>
        {
            Path.Select(module);
            Strip.Select(tab);
            Reveal(module, label);
            FilmPointer.Zoom = 1.0;
            FilmPointer.Focus = new FilmFocus(Source(tab, chip), "Quelle");
        });
        Do(offset + 1.4, "Greifen", () =>
        {
            FilmPointer.IsPressed = true;
            FilmPointer.Drag = new FilmDrag(Source(tab, chip), (IModulationDropTarget)Control(module, label), 0.0);
        });
        Glide(offset + 1.5, offset + 1.5 + travel, part =>
        {
            if (FilmPointer.Drag is { } drag)
            {
                FilmPointer.Drag = drag with { Share = Ease(part) };
            }
        });
        Do(offset + 2.4 + travel, "Ablegen", () =>
        {
            ((IModulationDropTarget)Control(module, label)).AcceptModulation(Source(tab, chip));
            FilmPointer.Drag = null;
            FilmPointer.IsPressed = false;
            FilmPointer.Focus = new FilmFocus(Reveal(module, label));
        });
    }

    /// <summary>Wechselt den Klang kurz vor dem nächsten Abschnitt.</summary>
    internal void Sound(string preset, double decibels = -6.0)
    {
        double beat = Math.Max(0.0, _end - 0.12);
        _cues.Add((beat, "Klang " + preset, script =>
        {
            if (_track.InstrumentKind != InstrumentKind.GmSynth && !InstrumentCatalog.PresetsFor(_track.InstrumentKind).Any(candidate => candidate.Identifier == preset))
            {
                throw new InvalidOperationException("Unbekannter Klang " + preset);
            }

            FilmPointer.Focus = null;
            FilmPointer.Zoom = 1.0;
            Track.VolumeDecibels = decibels;
            script.Pending = Track.ApplySoundAsync(new TrackSoundState(_track.InstrumentKind, preset, string.Empty, string.Empty, 0), "Edit_ChangeSound");
        }));
    }

    /// <summary>Weitere Spur mit Noten über einen Bereich in der angegebenen Spielweise.</summary>
    internal TrackDefinition Support(string name, InstrumentKind kind, string preset, double decibels, double from, double to, TourStyle style, int shift = 0, double velocity = 0.7, string color = "track-blue")
    {
        TrackDefinition support = Empty(name, kind, preset, decibels, color);
        MidiClipDefinition clip = new() { Name = name, StartBeat = from, LengthBeats = to - from };
        MidiClipDefinition absolute = new();
        Write(absolute, from, to, style, shift, velocity);
        foreach (NoteDefinition note in absolute.Notes)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = note.StartBeat - from, LengthBeats = note.LengthBeats, NoteNumber = note.NoteNumber, Velocity = note.Velocity });
        }

        support.Clips.Add(clip);
        return support;
    }

    /// <summary>Schlagzeug aus Mustern: je Zeile eine Note und 16 Sechzehntel (x = normal, X = betont, o = leise).</summary>
    internal TrackDefinition Drums(string preset, double decibels, double from, double to, params (int Note, string Pattern)[] rows)
    {
        TrackDefinition drums = Empty("Drums", InstrumentKind.Pads, preset, decibels, "track-red");
        MidiClipDefinition clip = new() { Name = "Drums", StartBeat = from, LengthBeats = to - from };
        Beat(clip, 0.0, to - from, rows);
        drums.Clips.Add(clip);
        return drums;
    }

    /// <summary>Muster in den Clip des Instruments selbst schreiben (AF Pads).</summary>
    internal void OwnBeat(params (int Note, string Pattern)[] rows) => Beat(_clip, _start, _end - _start, rows);

    /// <summary>Einzelne Noten im laufenden Abschnitt.</summary>
    internal void Notes(params (double Start, double Length, int Note)[] notes)
    {
        foreach ((double start, double length, int note) in notes)
        {
            _clip.Notes.Add(new NoteDefinition { StartBeat = _start + start, LengthBeats = length, NoteNumber = note, Velocity = Velocity });
        }
    }

    /// <summary>Leere Begleitspur.</summary>
    internal TrackDefinition Empty(string name, InstrumentKind kind, string preset, double decibels, string color)
    {
        TrackDefinition support = _others.FirstOrDefault(candidate => candidate.Name == name)
            ?? new TrackDefinition { Name = name, InstrumentKind = kind, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = decibels };
        if (!_others.Contains(support))
        {
            _others.Add(support);
        }

        return support;
    }

    /// <summary>Lädt das Projekt, öffnet das Fenster und liefert den Drehplan.</summary>
    internal FilmScript Build()
    {
        _clip.LengthBeats = _end;
        _clip.Notes.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
        _track.Clips.Add(_clip);
        _track.Clips.Add(new MidiClipDefinition { StartBeat = _end + 8.0, LengthBeats = 1.0 });
        ProjectDocument project = new() { Name = _track.Name, TempoBeatsPerMinute = _tempo, KeyRootPitchClass = KeyRoot, KeyIsMinor = IsMinor };
        project.Tracks.Add(_track);
        project.Tracks.AddRange(_others);
        project.EnsureDefaultMixerSetup();
        project.MasterEffects.Clear();
        project.MasterEffects.Add(new EffectDefinition { Kind = "limiter", Parameters = new() { ["inputGain"] = Gain } });
        _main.LoadProject(project, null);
        FilmScript script = new() { BeatsPerMinute = _tempo, LengthBeats = _end };
        script.At(0.0, "Start", () => { });
        foreach ((double beat, string name, Action<FilmScript> act) in _cues)
        {
            script.At(beat, name, () => act(script));
        }

        foreach ((double start, double end, Action<double> act) in _ramps)
        {
            script.Ramp(start, end, act);
        }

        _main.SelectTrack(Track);
        _main.OpenInstrumentEditor(Track);
        script.Target = "editor:" + _track.Name;
        _audio.Engine!.SeekToBeat(0.0);
        _audio.Engine!.Play();
        return script;
    }

    /// <summary>Weich beginnen und enden.</summary>
    internal static double Ease(double part) => part * part * (3.0 - (2.0 * part));

    /// <summary>Zwischenwert.</summary>
    internal static double Mix(double from, double to, double part) => from + ((to - from) * part);

    /// <summary>Bedienelement eines Moduls.</summary>
    internal MonoControlViewModel Control(string module, string label)
    {
        SoundModuleViewModel found = Path.Modules.First(candidate => candidate.Id == module);
        return found.Section.AllControls.Concat(found.HeadControls).Select(unwrap).FirstOrDefault(control => control.LabelKey == label)
            ?? throw new InvalidOperationException($"{module}: {label} fehlt ({string.Join(' ', found.Section.AllControls.Concat(found.HeadControls).Select(control => control.LabelKey))})");
    }

    /// <summary>Bedienelement im Reiter eines Modulators.</summary>
    internal MonoControlViewModel SourceControl(string tab, string label)
    {
        IReadOnlyList<MonoControlViewModel> controls = ((ModulatorViewModel)Source(tab, 0)).Section.AllControls;
        return controls.Select(unwrap).FirstOrDefault(control => control.LabelKey == label) ?? throw new InvalidOperationException($"{tab}: {label} fehlt ({string.Join(' ', controls.Select(control => control.LabelKey))})");
    }

    // Zwei Regler auf einem Platz (frei oder im Takt): der gerade gezeigte.
    private static MonoControlViewModel unwrap(MonoControlViewModel control) => control is MonoSharedSlotViewModel shared ? shared.Current : control;

    /// <summary>Quelle eines Reiters der Modulationsleiste.</summary>
    internal IModulationDragSource Source(string tab, int chip) => Strip.Tabs.First(candidate => candidate.Id == tab).Content switch
    {
        ModulatorViewModel modulator => modulator,
        ModulatorSetViewModel set => set.Selected,
        ModulationGroupViewModel group => group.Sources[chip],
        _ => (Editor.OrganEditor?.PadSources ?? Editor.KeysEditor?.PadSources)![chip],
    };

    private static void Beat(MidiClipDefinition clip, double from, double length, (int Note, string Pattern)[] rows)
    {
        foreach ((int note, string pattern) in rows)
        {
            for (int step = 0; step < length * 4.0; step++)
            {
                double velocity = pattern[step % pattern.Length] switch { 'X' => 0.95, 'x' => 0.72, 'o' => 0.42, _ => 0.0 };
                if (velocity > 0.0)
                {
                    clip.Notes.Add(new NoteDefinition { StartBeat = from + (step * 0.25), LengthBeats = 0.22, NoteNumber = note, Velocity = velocity });
                }
            }
        }
    }

    // Schreibt Musik in absoluten Schlägen; vor dem Ende bleibt eine kurze Lücke für den Klangwechsel.
    private void Write(MidiClipDefinition clip, double from, double to, TourStyle style, int shift, double velocity)
    {
        if (style == TourStyle.Rest)
        {
            return;
        }

        if (style is TourStyle.Song or TourStyle.Melody)
        {
            double loop = Chords.Length * 4.0;
            for (double offset = Math.Floor(from / loop) * loop; offset < to; offset += loop)
            {
                foreach ((double start, double length, int note) in Line)
                {
                    add(offset + start, length, note, velocity);
                }
            }

            if (style == TourStyle.Song)
            {
                Write(clip, from, to, TourStyle.Hold, shift, velocity * 0.72);
            }

            return;
        }

        for (double bar = Math.Floor(from / 4.0) * 4.0; bar < to; bar += 4.0)
        {
            TourChord chord = Chords[(int)(bar / 4.0) % Chords.Length];
            int[] notes = chord.Notes;
            switch (style)
            {
                case TourStyle.Hold:
                    all(bar, 3.92, velocity);
                    break;
                case TourStyle.Half:
                    all(bar, 1.9, velocity);
                    all(bar + 2.0, 1.85, velocity * 0.85);
                    break;
                case TourStyle.Comp:
                    all(bar, 1.2, velocity);
                    all(bar + 1.5, 0.35, velocity * 0.75);
                    all(bar + 2.5, 1.1, velocity * 0.9);
                    break;
                case TourStyle.Arpeggio:
                    for (int step = 0; step < 8; step++)
                    {
                        add(bar + (step * 0.5), 0.48, arpeggioNote(step), velocity * (step % 4 == 0 ? 1.0 : 0.82));
                    }

                    break;
                case TourStyle.FastArpeggio:
                    for (int step = 0; step < 16; step++)
                    {
                        add(bar + (step * 0.25), 0.23, arpeggioNote(step), velocity * (step % 4 == 0 ? 1.0 : 0.78));
                    }

                    break;
                case TourStyle.Bass:
                    foreach ((double start, double length, int interval) in new[] { (0.0, 0.7, 0), (0.75, 0.22, 0), (1.5, 0.45, 12), (2.0, 0.45, 0), (2.75, 0.22, 7), (3.0, 0.45, 12), (3.5, 0.4, 7) })
                    {
                        add(bar + start, length, chord.Root + interval, velocity);
                    }

                    break;
                case TourStyle.LongBass:
                    add(bar, 3.85, chord.Root, velocity);
                    break;
                case TourStyle.Ballad:
                    add(bar, 3.9, chord.Root, velocity * 0.9);
                    add(bar + 1.0, 2.9, chord.Root + 12, velocity * 0.6);
                    foreach ((double start, int index) in new[] { (0.0, notes.Length - 1), (1.5, 0), (2.0, 1), (2.5, 2 % notes.Length), (3.0, notes.Length - 1), (3.5, 1) })
                    {
                        add(bar + start, start == 0.0 ? 1.4 : 3.95 - start, notes[index], velocity * (start == 0.0 ? 1.0 : 0.62));
                    }

                    break;
                case TourStyle.Drone:
                    add(bar, 3.98, notes[0], velocity);
                    break;
            }

            void all(double start, double length, double strength)
            {
                foreach (int note in notes)
                {
                    add(start, length, note, strength);
                }
            }

            int arpeggioNote(int step)
            {
                int[] order = [0, 1, 2, 3, 4, 3, 2, 1];
                int position = order[step % order.Length];
                return notes[position % notes.Length] + (position >= notes.Length ? 12 : 0);
            }
        }

        void add(double start, double length, int note, double strength)
        {
            if (start >= from - 1e-6 && start < to - 0.2)
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = Math.Min(length, to - 0.2 - start), NoteNumber = note + shift, Velocity = Math.Min(1.0, strength) });
            }
        }
    }
}
