using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Film;

/// <summary>
/// Handgriffe für den deutschen Vorstellungsfilm: Ein Demo-Song läuft ab einer Stelle, alle Zeiten sind Sekunden ab dem
/// Beginn der Szene.
/// </summary>
internal sealed class PresentationTour(MainViewModel main, IFilmAudio audio)
{
    /// <summary>Länge jeder Szene in Sekunden: 30 im Film, eine zum Überblenden des Tons.</summary>
    internal const double SceneSeconds = 31.0;

    /// <summary>Länge der nächsten Szene in Sekunden.</summary>
    internal double LengthSeconds { get; set; } = SceneSeconds;

    private const double PrerollSeconds = 4.0;
    private double _beatsPerSecond = 2.0;
    private double _startBeat;

    /// <summary>Notiert den Fortschritt der Vorbereitung (für die Fehlersuche auf dem Aufnahmerechner).</summary>
    internal static void Trace(string text)
    {
        if (Environment.GetEnvironmentVariable("AFMIXER_FILM_OUT") is { Length: > 0 } folder)
        {
            File.AppendAllText(Path.Combine(folder, "spur.txt"), DateTime.Now.ToString("HH:mm:ss ") + text + Environment.NewLine);
        }
    }

    /// <summary>Der Drehplan.</summary>
    internal FilmScript Script { get; private set; } = null!;

    /// <summary>Lädt einen Demo-Song, wahlweise vorher verändert.</summary>
    internal void Open(ExampleProjectKind kind, double startBeat, Action<ProjectDocument>? change = null)
    {
        main.OpenExampleProject(kind);
        ProjectDocument project = main.Project;
        if (change is not null)
        {
            change(project);
            main.LoadProject(project, null);
        }

        begin(project.TempoBeatsPerMinute, startBeat);
        main.Arrangement.ZoomToFitCommand.Execute(null);
    }

    /// <summary>Lädt ein eigenes Projekt.</summary>
    internal void Open(ProjectDocument project)
    {
        main.LoadProject(project, null);
        begin(project.TempoBeatsPerMinute, 0.0);
    }

    private void begin(double tempo, double startBeat)
    {
        _beatsPerSecond = tempo / 60.0;
        _startBeat = startBeat;
        main.IsLoopEnabled = false;
        main.ActiveDockTab = DockTab.Mixer;
        Script = new FilmScript { BeatsPerMinute = tempo, StartBeat = startBeat, LengthBeats = LengthSeconds * _beatsPerSecond };
        Script.At(0.0, "Start", () => { });
    }

    /// <summary>Liedstelle zu einer Zeit der Szene.</summary>
    internal double BeatAt(double seconds) => _startBeat + (seconds * _beatsPerSecond);

    /// <summary>Zeit der Szene zu einer Liedstelle.</summary>
    internal double SecondsAt(double beat) => (beat - _startBeat) / _beatsPerSecond;

    /// <summary>Startet die Wiedergabe mit etwas Vorlauf, damit liegende Töne und Hall schon da sind.</summary>
    internal FilmScript Play()
    {
        main.Arrangement.SelectClip(null);
        PlaybackEngine engine = audio.Engine!;
        double preroll = Math.Min(PrerollSeconds, _startBeat / _beatsPerSecond);
        engine.SeekToBeat(_startBeat - (preroll * _beatsPerSecond));
        engine.Play();
        float[] block = new float[1_600];
        for (int frames = (int)Math.Round(preroll * 48_000.0); frames >= 800; frames -= 800)
        {
            engine.RenderInterleaved(block);
        }

        return Script;
    }

    /// <summary>Handgriff.</summary>
    internal void Do(double seconds, string name, Action act) => Script.At(seconds * _beatsPerSecond, name, act);

    /// <summary>Gleitende Bewegung.</summary>
    internal void Glide(double from, double to, Action<double> act) => Script.Ramp(from * _beatsPerSecond, to * _beatsPerSecond, act);

    /// <summary>Spur nach Nummer.</summary>
    internal TrackViewModel Track(int index) => main.Tracks[index];

    /// <summary>Fenster eines Instruments.</summary>
    internal InstrumentEditorViewModel Editor(TrackViewModel track) => main.InstrumentEditors.First(window => ReferenceEquals(window.Track, track));

    /// <summary>Zeigt das Hauptfenster.</summary>
    internal void Main(double seconds, Action? then = null) => Do(seconds, "Hauptfenster", () =>
    {
        clearPointer();
        Script.Target = "main";
        then?.Invoke();
    });

    /// <summary>Holt ein Instrument-Fenster vor die Kamera; seine Spur tritt bis zum Ende hervor.</summary>
    internal void Instrument(double from, double to, TrackViewModel track, double louder = 3.0, double quieter = -4.5)
    {
        Do(from, "Fenster " + track.Name, () =>
        {
            clearPointer();
            main.SelectTrack(track);
            main.OpenInstrumentEditor(track);
            Script.Target = "editor:" + track.Name;
        });
        Feature(from, to, louder, quieter, track);
    }

    /// <summary>Hebt Spuren aus der Mischung hervor.</summary>
    internal void Feature(double from, double to, double louder, double quieter, params TrackViewModel[] featured)
    {
        TrackViewModel[] tracks = [.. main.Tracks];
        double[] origins = [.. tracks.Select(track => track.VolumeDecibels)];
        Glide(from, from + 0.6, part => set(part));
        Glide(to - 0.5, to, part => set(1.0 - part));

        void set(double amount)
        {
            for (int index = 0; index < tracks.Length; index++)
            {
                tracks[index].VolumeDecibels = origins[index] + (amount * (featured.Contains(tracks[index]) ? louder : quieter));
            }
        }
    }

    /// <summary>Zeigt mit der Maus auf etwas.</summary>
    internal void Point(double seconds, Func<FilmFocus?> focus, double zoom = 0.0) => Do(seconds, "Zeiger", () =>
    {
        FilmPointer.Focus = focus();
        if (zoom > 0.0)
        {
            FilmPointer.Zoom = zoom;
        }
    });

    /// <summary>Ganzes Bild ohne Zeiger.</summary>
    internal void Wide(double seconds) => Do(seconds, "Ganz", clearPointer);

    /// <summary>Klickt auf ein Bedienelement und tut etwas.</summary>
    internal void Press(double seconds, Func<FilmFocus?> focus, Action act)
    {
        Do(Math.Max(0.0, seconds - 1.0), "Zeiger", () => FilmPointer.Focus = focus());
        Do(seconds - 0.12, "Drücken", () => FilmPointer.IsPressed = true);
        Do(seconds, "Klick", act);
        Do(seconds + 0.15, "Loslassen", () => FilmPointer.IsPressed = false);
    }

    /// <summary>Öffnet ein Modul im Signalweg.</summary>
    internal void Module(double seconds, TrackViewModel track, string id) => Press(seconds, () => new FilmFocus(PathOf(Editor(track))!.Modules.First(module => module.Id == id)), () => PathOf(Editor(track))!.Select(id));

    /// <summary>Dreht einen Regler über mehrere Stellungen; −1 steht für die Ausgangsstellung.</summary>
    internal void Turn(double from, double to, TrackViewModel track, string module, string label, params double[] places)
        => Turn(from, to, () => reveal(track, module, label), 1.5, places);

    /// <summary>Dreht einen beliebigen Regler mit einer Stellung von 0 bis 1.</summary>
    internal void Turn(double from, double to, Func<MonoKnobViewModel> knob, double zoom, params double[] places)
        => Drag(from, to, () => new FilmFocus(knob()), () => knob().Position, place => knob().Position = place, zoom, places);

    /// <summary>Dreht einen der großen Regler eines Klangs.</summary>
    internal void TurnMacro(double from, double to, Func<InstrumentMacroViewModel> knob, double zoom, params double[] places)
        => Drag(from, to, () => new FilmFocus(knob()), () => knob().KnobPosition, place => knob().KnobPosition = place, zoom, places);

    /// <summary>Greift etwas, bewegt es über mehrere Stellungen und lässt es los.</summary>
    internal void Drag(double from, double to, Func<FilmFocus?> focus, Func<double> get, Action<double> set, double zoom, params double[] places)
    {
        double origin = 0.0;
        Point(Math.Max(0.0, from - 0.9), focus, zoom);
        Do(from, "Greifen", () =>
        {
            origin = get();
            FilmPointer.IsPressed = true;
        });
        Glide(from + 0.02, to, part =>
        {
            double place = part * places.Length;
            int index = Math.Min((int)place, places.Length - 1);
            set(InstrumentTour.Mix(index == 0 ? origin : at(index - 1), at(index), InstrumentTour.Ease(place - index)));
        });
        Do(to + 0.05, "Loslassen", () => FilmPointer.IsPressed = false);

        double at(int index) => places[index] < 0.0 ? origin : places[index];
    }

    // Zeigt die Reglerseite, auf der ein Regler liegt, und liefert ihn.
    private MonoKnobViewModel reveal(TrackViewModel track, string module, string label)
    {
        SignalPathViewModel path = PathOf(Editor(track))!;
        SoundModuleViewModel owner = path.Modules.First(candidate => candidate.Id == module);
        MonoControlViewModel control = owner.Section.AllControls.Concat(owner.HeadControls).Select(unwrap).FirstOrDefault(candidate => candidate.LabelKey == label)
            ?? throw new InvalidOperationException($"{module}: {label} fehlt");
        if (owner.ShowsGroups && owner.Groups.FirstOrDefault(group => group.Controls.Any(candidate => ReferenceEquals(unwrap(candidate), control))) is { } page && !ReferenceEquals(page, owner.SelectedGroup))
        {
            owner.SelectGroup(page);
        }

        return (MonoKnobViewModel)control;
    }

    private static MonoControlViewModel unwrap(MonoControlViewModel control) => control is MonoSharedSlotViewModel shared ? shared.Current : control;

    private static void clearPointer()
    {
        FilmPointer.Focus = null;
        FilmPointer.IsPressed = false;
        FilmPointer.Zoom = 1.0;
    }

    /// <summary>Signalweg eines Instrument-Fensters; null, wenn es keinen hat.</summary>
    internal static SignalPathViewModel? PathOf(InstrumentEditorViewModel editor) => editor.MonoEditor?.SignalPath ?? editor.PolyEditor?.SignalPath ?? editor.SawEditor?.SignalPath
        ?? editor.WaveEditor?.SignalPath ?? editor.FmEditor?.SignalPath ?? editor.OrganEditor?.SignalPath ?? editor.KeysEditor?.SignalPath ?? editor.PadsEditor?.SignalPath
        ?? editor.MateriaEditor?.SignalPath ?? editor.VectorEditor?.SignalPath ?? editor.NebulaEditor?.SignalPath ?? editor.PrismaEditor?.SignalPath;

    // ===== Effekte =====

    /// <summary>Karte des gezeigten Kanals, die zuletzt hinzugekommen ist.</summary>
    internal EffectViewModel Card(string kind) => main.Devices!.SelectedTarget!.Effects.Last(effect => effect.Definition.Kind == kind);

    /// <summary>
    /// Zeigt einen Effekt als große Karte: erst aus, dann per Mausklick an. Ohne Spur ist es der Effekt in der Summe.
    /// </summary>
    internal void Effect(double from, double to, double onAt, TrackViewModel? track, string kind)
    {
        Chain(from, track, kind, () => Card(kind), () => main.Devices!.SetBypassed(Card(kind).Definition, true));
        Press(onAt, () => new FilmFocus(Card(kind), "Named", RackName: Text("Effect_PowerTooltip")), () => main.Devices!.SetBypassed(Card(kind).Definition, false));
        if (track is not null)
        {
            Feature(from, to, 3.0, -8.0, track);
        }
    }

    /// <summary>Zeigt eine Karte der Geräte-Kette allein und vergrößert.</summary>
    internal void Chain(double from, TrackViewModel? track, string dock, Func<object> card, Action? then = null) => Do(from, "Karte " + dock, () =>
    {
        clearPointer();
        Script.Target = "main";
        main.ActiveView = WorkspaceView.Arrangement;
        main.DockHeight = EffectFilmScenes.s_docks[dock];
        if (track is null)
        {
            main.ShowMasterDevicesCommand.Execute(null);
        }
        else
        {
            main.ShowTrackDevicesCommand.Execute(track);
        }

        then?.Invoke();
        FilmPointer.Card = card();
    });

    /// <summary>Text der Oberfläche in der eingestellten Sprache.</summary>
    internal string Text(string key) => main.Rondo.text(key);

    /// <summary>Hängt einen ausgeschalteten Effekt an.</summary>
    internal static void Add(List<EffectDefinition> chain, string kind, params (string Name, double Value)[] values) => EffectTour.Effect(chain, kind, false, values);

    /// <summary>Spielt eine Stelle des Songs in eine Datei (für den Audio-Editor und den Sampler).</summary>
    internal void Render(double fromBeat, double toBeat, string path, TrackViewModel? solo)
    {
        PlaybackEngine engine = audio.Engine!;
        if (solo is not null)
        {
            solo.IsSoloed = true;
        }

        engine.SeekToBeat(fromBeat);
        engine.Play();
        int frames = (int)((toBeat - fromBeat) / _beatsPerSecond * 48_000.0);
        float[] left = new float[frames];
        float[] right = new float[frames];
        float[] block = new float[512];
        for (int position = 0; position < frames; position += 256)
        {
            engine.RenderInterleaved(block);
            for (int frame = 0; frame < 256 && position + frame < frames; frame++)
            {
                left[position + frame] = block[2 * frame];
                right[position + frame] = block[(2 * frame) + 1];
            }
        }

        engine.Stop();
        engine.RenderInterleaved(block);
        if (solo is not null)
        {
            solo.IsSoloed = false;
        }

        Loops.LoopLibrary.WriteWave(new Engine.Audio.AudioSource(left, right, 48_000), path);
    }
}
