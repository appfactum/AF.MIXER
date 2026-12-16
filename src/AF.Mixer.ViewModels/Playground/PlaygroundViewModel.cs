using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Was der Spielplatz vom Hauptfenster braucht.</summary>
public sealed class PlaygroundContext
{
    /// <summary>Texte.</summary>
    public required ILocalizationService Localization { get; init; }

    /// <summary>Laufende Engine (null ohne Projekt).</summary>
    public required Func<PlaybackEngine?> Engine { get; init; }

    /// <summary>Offenes Projekt.</summary>
    public required Func<ProjectDocument> Project { get; init; }

    /// <summary>Projekt als geändert markieren.</summary>
    public required Action MarkChanged { get; init; }

    /// <summary>Meldung in der Statusleiste.</summary>
    public required Action<string> ShowStatus { get; init; }

    /// <summary>Mitschnitt des Spielplatzes in eine Audiospur starten oder beenden.</summary>
    public required Action ToggleRecording { get; init; }

    /// <summary>True, solange aufgenommen wird.</summary>
    public required Func<bool> IsRecording { get; init; }

    /// <summary>Audio (links, rechts, Abtastrate) als Clip auf die Spielplatz-Spur legen.</summary>
    public required Action<float[], float[], double> SaveRetroClip { get; init; }

    /// <summary>Sichert einen Loop als MIDI-Datei bei den eigenen Loops des Browsers (Klang, Clip).</summary>
    public Action<TrackDefinition, MidiClipDefinition> SaveLoop { get; init; } = (_, _) => { };

    /// <summary>Löst einen gespeicherten Audio-Pfad auf (relativ zum Projektordner).</summary>
    public Func<string, string> ResolveAudioPath { get; init; } = path => path;

    /// <summary>Ordner für neue Audio-Aufnahmen des Spielplatzes (Audio-Ordner des Projekts).</summary>
    public Func<string> AudioFolder { get; init; } = () => Path.Combine(Path.GetTempPath(), "AF.MIXER", "Playground");

    /// <summary>
    /// Sichert eine Audiodatei bei den eigenen Loops des Browsers (Pfad der Datei, gewünschter Name ohne Endung); liefert
    /// den neuen Pfad oder null.
    /// </summary>
    public Func<string, string, string?> SaveAudioLoop { get; init; } = (_, _) => null;

    /// <summary>
    /// Übernimmt eine Audiodatei (z. B. aus dem Explorer) in die eigenen Loops und liefert den Pfad dort; liegt sie schon
    /// in einem Loop-Ordner, bleibt sie, wo sie ist. Ohne Bibliothek (Tests): die Datei selbst.
    /// </summary>
    public Func<string, string> ImportAudioLoop { get; init; } = path => path;

    /// <summary>Startet die Latenzmessung (Pulse über Lautsprecher und Mikrofon).</summary>
    public Action MeasureLatency { get; init; } = () => { };
}

/// <summary>
/// Der Spielplatz: eine eigene Ansicht neben Arranger und Mixer, in der man die Instrumente von AF.MIXER live spielt.
/// Jedes Instrument ist ein Klangkörper auf der Bühne mit einem Schleifen-Fach (acht Plätze); Szenen merken sich, was
/// läuft; der Energie-Regler verdichtet; im Play-Bereich wird Gespieltes als Endlos-Loop aufgenommen und gespeichert. Die Ausgabe ist
/// eine Aufnahmequelle für Audiospuren.
/// </summary>
public sealed partial class PlaygroundViewModel : ObservableObject
{
    private const double EnergyStep = 0.1;
    private const double EnergyEpsilon = 1e-6;
    private const double BuildUpSeconds = 8.0;
    private const double MinimumBrowserWidth = 220.0;
    private const double MaximumBrowserWidth = 640.0;
    private static readonly int[][] ChordProgressions = [[0, 5, 2, 6], [0, 3, 4, 0], [0, 4, 5, 3], [0, 5, 3, 4], [0]];

    private readonly PlaygroundContext _context;
    private readonly ILocalizationService _localization;
    private PlaybackEngine? _attachedEngine;
    private PlaygroundDefinition _definition = new();
    private int _keyRoot = -1;
    private bool _keyIsMinor;
    private long _lastRefreshTicks;
    private bool _isLoading;

    /// <summary>Erzeugt den Spielplatz.</summary>
    public PlaygroundViewModel(PlaygroundContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _localization = context.Localization;
        _uiContext = SynchronizationContext.Current;
        _audioLoader = new PlaygroundAudioLoader(reportAudioError);
        Sequence = new PlaygroundSequenceViewModel(this, _localization);
        CultureInfo culture = _localization.CurrentCulture;
        DockItems = [.. PlaygroundSounds.Kinds.Select(kind => new PlaygroundDockItem(kind, _localization["Play_Dock_" + kind]))];
        Looper.SaveRequested += (_, _) => SaveTake();
        AudioLooper = new PlaygroundAudioLooperViewModel(_localization);
        AudioLooper.SaveRequested += (_, _) => SaveAudioTake();
        AudioLooper.ThresholdChanged += (_, _) => MarkChanged();
        MeasureLatencyCommand = new RelayCommand(() =>
        {
            _context.MeasureLatency();
            _context.ShowStatus(_localization["Play_MicLatencyMeasuring"]);
        });
        AudioLooper.MeasureLatencyCommand = MeasureLatencyCommand;
        ToggleRecordingCommand = new RelayCommand(() => _context.ToggleRecording());
        SaveRetroCommand = new RelayCommand(SaveRetro);
        SaveSceneCommand = new RelayCommand(SaveScene);
        NextSceneCommand = new RelayCommand(NextScene);
        StartSceneCommand = new RelayCommand<PlaygroundSceneViewModel>(scene => StartScene(scene?.Index ?? -1));
        AddBodyCommand = new RelayCommand<PlaygroundDockItem>(item => AddBody(item?.Kind ?? InstrumentKind.Keys));
        RemoveBodyCommand = new RelayCommand<PlaygroundBodyViewModel>(body => RemoveBody(body ?? SelectedBody));
        SelectBodyCommand = new RelayCommand<PlaygroundBodyViewModel>(body => SelectedBody = body);
        ToggleSlotCommand = new RelayCommand<PlaygroundSlotViewModel>(slot => ToggleSlot(slot, exclusive: false));
        SoloSlotCommand = new RelayCommand<PlaygroundSlotViewModel>(slot => ToggleSlot(slot, exclusive: true));
        EditSlotCommand = new RelayCommand<PlaygroundSlotViewModel>(EditSlot);
        ClearSlotCommand = new RelayCommand<PlaygroundSlotViewModel>(ClearSlot);
        ToggleMuteSlotCommand = new RelayCommand<PlaygroundSlotViewModel>(ToggleMute);
        CycleEnergyThresholdCommand = new RelayCommand<PlaygroundSlotViewModel>(CycleEnergyThreshold);
        ClearAllSlotsCommand = new RelayCommand<PlaygroundBodyViewModel>(ClearAllSlots);
        ToggleRunningCommand = new RelayCommand<PlaygroundBodyViewModel>(ToggleRunning);
        StartAllCommand = new RelayCommand(StartAll);
        StopAllCommand = new RelayCommand(StopAll);
        ShowInstrumentCommand = new RelayCommand<PlaygroundBodyViewModel>(body => InstrumentPanelBody = body);
        CloseInstrumentPanelCommand = new RelayCommand(() => InstrumentPanelBody = null);
        ToggleBrowserCommand = new RelayCommand(() => IsBrowserVisible = !IsBrowserVisible);
        SaveToMyLoopsCommand = new RelayCommand<PlaygroundSlotViewModel>(SaveToMyLoops);
        ShowTabCommand = new RelayCommand<PlaygroundTab>(tab => SelectedTab = tab);
        EnergyUpCommand = new RelayCommand(() => Energy += EnergyStep);
        EnergyDownCommand = new RelayCommand(() => Energy -= EnergyStep);
        NextChordsCommand = new RelayCommand(NextChordProgression);
        _ = culture;
    }

    /// <summary>Klangkörper auf der Bühne.</summary>
    public ObservableCollection<PlaygroundBodyViewModel> Bodies { get; } = [];

    /// <summary>Die vier Schlagpunkte oben (der laufende Schlag leuchtet).</summary>
    public IReadOnlyList<PlaygroundBeatDot> BeatDots { get; } = [new(), new(), new(), new()];

    /// <summary>Szenen auf dem Szenen-Pfad.</summary>
    public ObservableCollection<PlaygroundSceneViewModel> Scenes { get; } = [];

    /// <summary>Tasten der Spielfläche des gewählten Körpers.</summary>
    public ObservableCollection<PlaygroundKeyViewModel> Keys { get; } = [];

    /// <summary>Akkordfolge.</summary>
    public ObservableCollection<PlaygroundChordViewModel> Chords { get; } = [];

    /// <summary>Klänge des gewählten Körpers.</summary>
    public ObservableCollection<PlaygroundPresetItem> Presets { get; } = [];

    /// <summary>Instrumente für die Leiste „Auf die Bühne ziehen“.</summary>
    public IReadOnlyList<PlaygroundDockItem> DockItems { get; }

    /// <summary>Sequenz-Editor.</summary>
    public PlaygroundSequenceViewModel Sequence { get; }

    /// <summary>Zustand im Projekt.</summary>
    public PlaygroundDefinition Definition => _definition;

    /// <summary>Gewählter Klangkörper.</summary>
    public PlaygroundBodyViewModel? SelectedBody
    {
        get;
        set
        {
            if (!SetProperty(ref field, value))
            {
                return;
            }

            foreach (PlaygroundBodyViewModel body in Bodies)
            {
                body.IsSelected = ReferenceEquals(body, value);
            }

            _definition.SelectedBodyIdentifier = value?.Identifier ?? Guid.Empty;
            OnPropertyChanged(nameof(HasSelectedBody));
            OnPropertyChanged(nameof(SelectedPresetIdentifier));
            RebuildKeys();
            RebuildPresets();
            Sequence.Open(value, value?.Slots.FirstOrDefault(slot => slot.IsPlaying) ?? value?.Slots.FirstOrDefault(slot => slot.HasLoop) ?? value?.Slots.FirstOrDefault());
        }
    }

    /// <summary>True, wenn ein Körper gewählt ist.</summary>
    public bool HasSelectedBody => SelectedBody is not null;

    /// <summary>Gewählter Reiter unter der Bühne.</summary>
    public PlaygroundTab SelectedTab
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                attachLooper();
            }
        }
    }

    /// <summary>Energie 0 … 1.</summary>
    public double Energy
    {
        get => _definition.Energy;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, 0.0, 1.0), 3);
            if (Math.Abs(clamped - _definition.Energy) < EnergyEpsilon)
            {
                return;
            }

            _definition.Energy = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EnergyPercent));
            foreach (PlaygroundBodyViewModel body in Bodies)
            {
                PushMask(body);
            }

            MarkChanged();
        }
    }

    /// <summary>Energie in Prozent (Anzeige).</summary>
    public int EnergyPercent => (int)Math.Round(_definition.Energy * 100.0);

    /// <summary>Wann Plätze einsetzen.</summary>
    public PlaygroundLaunchMode LaunchMode
    {
        get => _definition.LaunchMode;
        set
        {
            if (_definition.LaunchMode != value)
            {
                _definition.LaunchMode = value;
                OnPropertyChanged();
                if (_attachedEngine is not null)
                {
                    _attachedEngine.Playground.LaunchMode = value;
                }

                MarkChanged();
            }
        }
    }

    /// <summary>Takte eines Szenenübergangs (0 = sofort).</summary>
    public int TransitionBars
    {
        get => _definition.TransitionBars;
        set
        {
            int clamped = Math.Clamp(value, 0, 16);
            if (_definition.TransitionBars != clamped)
            {
                _definition.TransitionBars = clamped;
                OnPropertyChanged();
                MarkChanged();
            }
        }
    }

    /// <summary>Kennung des Klangs des gewählten Körpers (Auswahl wechselt das Instrument-Preset).</summary>
    public string? SelectedPresetIdentifier
    {
        get => SelectedBody?.Definition.PresetIdentifier;
        set
        {
            if (SelectedBody is { } body && value is not null && body.Definition.PresetIdentifier != value)
            {
                body.Definition.PresetIdentifier = value;
                body.Definition.InstrumentData = string.Empty;
                RebuildRuntime(body);
                body.SoundText = SoundTextOf(body.Definition);
                OnPropertyChanged();
                MarkChanged();
            }
        }
    }

    /// <summary>Tempo („124 BPM“).</summary>
    public string TempoText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Tonart („a-Moll“).</summary>
    public string KeyText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Takt („Takt 3 von 4“ – Stelle in der Akkordfolge).</summary>
    public string BarText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Schlag im Takt 0 … 3 (Taktpunkte).</summary>
    public int BeatInBar { get; private set => SetProperty(ref field, value); }

    /// <summary>True, solange der Mitschnitt läuft.</summary>
    public bool IsRecording { get; private set => SetProperty(ref field, value); }

    /// <summary>Aufbau 0 … 1 (Halten des Energie-Reglers oder von Bild auf).</summary>
    public double BuildUp { get; private set => SetProperty(ref field, value); }

    /// <summary>True, solange der Aufbau gehalten wird.</summary>
    public bool IsBuildingUp { get; private set => SetProperty(ref field, value); }

    /// <summary>True, solange die Ansicht sichtbar ist (Rückblick an, Uhr läuft für die Anzeige).</summary>
    public bool IsActive
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value)
            {
                EnsureStarted();
                _attachedEngine?.Playground.EnableRetro();
            }

            attachLooper();
        }
    }

    /// <summary>Uhr des Spielplatzes in Schlägen (für das Bühnenbild).</summary>
    public double CurrentBeat { get; private set; }

    /// <summary>Startet die Latenzmessung (Mikrofon-Looper).</summary>
    public IRelayCommand MeasureLatencyCommand { get; }

    /// <summary>Loop-Aufnahme des Play-Bereichs.</summary>
    public PlaygroundLooperViewModel Looper { get; } = new();

    /// <summary>Mitschnitt an oder aus.</summary>
    public IRelayCommand ToggleRecordingCommand { get; }

    /// <summary>Letzte 60 Sekunden als Clip sichern.</summary>
    public IRelayCommand SaveRetroCommand { get; }

    /// <summary>Szene merken.</summary>
    public IRelayCommand SaveSceneCommand { get; }

    /// <summary>Nächste Szene.</summary>
    public IRelayCommand NextSceneCommand { get; }

    /// <summary>Szene starten.</summary>
    public IRelayCommand<PlaygroundSceneViewModel> StartSceneCommand { get; }

    /// <summary>Instrument auf die Bühne stellen.</summary>
    public IRelayCommand<PlaygroundDockItem> AddBodyCommand { get; }

    /// <summary>Klangkörper entfernen.</summary>
    public IRelayCommand<PlaygroundBodyViewModel> RemoveBodyCommand { get; }

    /// <summary>Klangkörper wählen.</summary>
    public IRelayCommand<PlaygroundBodyViewModel> SelectBodyCommand { get; }

    /// <summary>Platz an oder aus.</summary>
    public IRelayCommand<PlaygroundSlotViewModel> ToggleSlotCommand { get; }

    /// <summary>Nur diesen Platz spielen.</summary>
    public IRelayCommand<PlaygroundSlotViewModel> SoloSlotCommand { get; }

    /// <summary>Platz im Sequenz-Editor öffnen.</summary>
    public IRelayCommand<PlaygroundSlotViewModel> EditSlotCommand { get; }

    /// <summary>Platz leeren.</summary>
    public IRelayCommand<PlaygroundSlotViewModel> ClearSlotCommand { get; }

    /// <summary>Platz stumm oder hörbar.</summary>
    public IRelayCommand<PlaygroundSlotViewModel> ToggleMuteSlotCommand { get; }

    /// <summary>Energiestufe des Platzes weiterschalten (0 %, 40 %, 70 %).</summary>
    public IRelayCommand<PlaygroundSlotViewModel> CycleEnergyThresholdCommand { get; }

    /// <summary>Alle Plätze eines Körpers leeren.</summary>
    public IRelayCommand<PlaygroundBodyViewModel> ClearAllSlotsCommand { get; }

    /// <summary>Instrument starten oder stoppen (Kern auf der Bühne, F9).</summary>
    public IRelayCommand<PlaygroundBodyViewModel> ToggleRunningCommand { get; }

    /// <summary>Alle Instrumente starten.</summary>
    public IRelayCommand StartAllCommand { get; }

    /// <summary>Alle Instrumente stoppen (Umschalt+F9).</summary>
    public IRelayCommand StopAllCommand { get; }

    /// <summary>Instrument eines Körpers zeigen (Klang, Name, Aufstellung).</summary>
    public IRelayCommand<PlaygroundBodyViewModel> ShowInstrumentCommand { get; }

    /// <summary>Instrument-Feld schließen.</summary>
    public IRelayCommand CloseInstrumentPanelCommand { get; }

    /// <summary>Browser rechts ein- oder ausblenden.</summary>
    public IRelayCommand ToggleBrowserCommand { get; }

    /// <summary>Körper, dessen Instrument-Feld offen ist (null: geschlossen).</summary>
    public PlaygroundBodyViewModel? InstrumentPanelBody
    {
        get;
        set
        {
            if (value is not null)
            {
                SelectedBody = value;
            }

            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsInstrumentPanelOpen));
            }
        }
    }

    /// <summary>True, solange das Instrument-Feld offen ist.</summary>
    public bool IsInstrumentPanelOpen => InstrumentPanelBody is not null;

    /// <summary>Browser (nur Loops) rechts sichtbar.</summary>
    public bool IsBrowserVisible
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(BrowserColumnWidth));
            }
        }
    } = true;

    /// <summary>Breite des Loop-Browsers in Pixeln (mit dem Projekt gespeichert).</summary>
    public double BrowserWidth
    {
        get => _definition.BrowserWidth;
        set
        {
            double clamped = Math.Clamp(value, MinimumBrowserWidth, MaximumBrowserWidth);
            if (Math.Abs(_definition.BrowserWidth - clamped) > 0.5)
            {
                _definition.BrowserWidth = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BrowserColumnWidth));
                MarkChanged();
            }
        }
    }

    /// <summary>Breite der Browser-Spalte in der Ansicht: die Browser-Breite, ausgeblendet 0 (Ziehen setzt die Breite).</summary>
    public double BrowserColumnWidth
    {
        get => IsBrowserVisible ? BrowserWidth : 0.0;
        set
        {
            if (IsBrowserVisible)
            {
                BrowserWidth = value;
            }
        }
    }

    /// <summary>Höhe des Bereichs Spielen · Loops · Sequenz in Pixeln (mit dem Projekt gespeichert).</summary>
    public double PanelHeight
    {
        get => _definition.PanelHeight;
        set
        {
            double clamped = Math.Clamp(value, 160.0, 900.0);
            if (Math.Abs(_definition.PanelHeight - clamped) > 0.5)
            {
                _definition.PanelHeight = clamped;
                OnPropertyChanged();
                MarkChanged();
            }
        }
    }

    /// <summary>Platz in „Meine Schleifen“ sichern.</summary>
    public IRelayCommand<PlaygroundSlotViewModel> SaveToMyLoopsCommand { get; }

    /// <summary>Reiter wählen.</summary>
    public IRelayCommand<PlaygroundTab> ShowTabCommand { get; }

    /// <summary>Energie +10 %.</summary>
    public IRelayCommand EnergyUpCommand { get; }

    /// <summary>Energie −10 %.</summary>
    public IRelayCommand EnergyDownCommand { get; }

    /// <summary>Nächste Akkordfolge.</summary>
    public IRelayCommand NextChordsCommand { get; }

    // Laufzeiten vor dem Neuaufbau (laufende Plätze übernehmen).
    private Dictionary<Guid, PlaygroundBodyRuntime> _previousRuntimes = [];

    /// <summary>Lädt den Zustand aus dem Projekt und hängt ihn an die Engine (nach jedem Laden oder Neuaufbau).</summary>
    public void Load()
    {
        _isLoading = true;
        try
        {
            ProjectDocument project = _context.Project();
            _definition = project.Playground ??= new PlaygroundDefinition();
            Guid selected = _definition.SelectedBodyIdentifier;
            SelectedBody = null;
            _previousRuntimes = Bodies.Where(body => body.Runtime is not null).ToDictionary(body => body.Identifier, body => body.Runtime!);
            Bodies.Clear();
            foreach (PlaygroundBodyDefinition bodyDefinition in _definition.Bodies)
            {
                Bodies.Add(CreateBodyViewModel(bodyDefinition));
            }

            RebuildScenes();
            _keyRoot = -1;
            RefreshKey();
            AttachEngine(_context.Engine());
            SelectedBody = Bodies.FirstOrDefault(body => body.Identifier == selected) ?? Bodies.FirstOrDefault();
            OnPropertyChanged(nameof(Energy));
            OnPropertyChanged(nameof(EnergyPercent));
            OnPropertyChanged(nameof(LaunchMode));
            OnPropertyChanged(nameof(PanelHeight));
            OnPropertyChanged(nameof(BrowserWidth));
            OnPropertyChanged(nameof(BrowserColumnWidth));
            OnPropertyChanged(nameof(TransitionBars));
            if (IsActive)
            {
                _attachedEngine?.Playground.EnableRetro();
            }
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>Projekt als geändert markieren (nicht während des Ladens).</summary>
    internal void MarkChanged()
    {
        if (!_isLoading)
        {
            _context.MarkChanged();
        }
    }

    // ===== Engine =====

    // Baut die Laufzeit aller Körper in der (neuen) Engine auf und meldet die Aufnahmequellen an.
    private void AttachEngine(PlaybackEngine? engine)
    {
        PlaybackEngine? previousEngine = _attachedEngine;
        Dictionary<Guid, PlaygroundBodyRuntime> previousRuntimes = _previousRuntimes;
        _previousRuntimes = [];
        _attachedEngine = engine;
        if (engine is not null && previousEngine is not null && !ReferenceEquals(previousEngine, engine))
        {
            // Neuaufbau (z. B. neue Spur): Uhr und Rückblick weiterführen, damit der Auftritt nicht stolpert.
            engine.Playground.ContinueFrom(previousEngine.Playground);
        }

        if (engine is null)
        {
            foreach (PlaygroundBodyViewModel body in Bodies)
            {
                body.Runtime = null;
            }

            return;
        }

        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            body.Runtime = CreateRuntime(body, engine);
            PushPatterns(body);
            PushGains(body);
            if (body.Runtime is not null && previousRuntimes.TryGetValue(body.Identifier, out PlaygroundBodyRuntime? previous))
            {
                body.Runtime.AdoptPlaybackStateFrom(previous);
            }
        }

        engine.Playground.SetBodies([.. Bodies.Where(body => body.Runtime is not null).Select(body => body.Runtime!)]);
        engine.Playground.LaunchMode = _definition.LaunchMode;
        PushChords();
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            PushMask(body);
        }

        engine.RefreshPlaygroundSources();
    }

    private static PlaygroundBodyRuntime? CreateRuntime(PlaygroundBodyViewModel body, PlaybackEngine engine)
    {
        if (body.Definition.IsAudio)
        {
            // Audio-Körper: kein Instrument, die Engine mischt seine Audio-Loops.
            return new PlaygroundBodyRuntime(body.Identifier, new Engine.Audio.SilentInstrument(), isDrumKit: false, levelTrim: 1f);
        }

        TrackDefinition sound = body.Definition.ToSoundDefinition();
        try
        {
            InstrumentCreationResult creation = InstrumentFactory.Create(sound);
            creation.Instrument.Prepare(engine.Playground.SampleRate, engine.Playground.MaximumBlockSize);
            return new PlaygroundBodyRuntime(body.Identifier, creation.Instrument, body.IsDrumKit, InstrumentLevelCalibration.LinearTrim(sound));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    // Neues Instrument für einen Körper (Klang gewechselt): in der Engine ersetzen, Schleifen laufen weiter.
    private void RebuildRuntime(PlaygroundBodyViewModel body)
    {
        if (_attachedEngine is not { } engine)
        {
            return;
        }

        PlaygroundBodyRuntime? previous = body.Runtime;
        if (previous is not null)
        {
            _audioLoader.Forget(previous);
        }

        body.Runtime = CreateRuntime(body, engine);
        PushPatterns(body);
        PushGains(body);
        PushMask(body);
        if (previous is not null && body.Runtime is not null)
        {
            // Laufende Plätze sofort weiter: dieselben Startschläge, kein Warten auf den nächsten Takt.
            body.Runtime.AdoptPlaybackStateFrom(previous);
        }

        engine.Playground.SetBodies([.. Bodies.Where(candidate => candidate.Runtime is not null).Select(candidate => candidate.Runtime!)]);
        engine.RefreshPlaygroundSources();
        if (ReferenceEquals(body, SelectedBody))
        {
            Volatile.Write(ref _liveTarget, body.Runtime);
        }
    }

    /// <summary>Schleifen eines Körpers an die Engine geben (nach jeder Änderung der Noten).</summary>
    internal void PushPatterns(PlaygroundBodyViewModel body)
    {
        // Audio-Plätze bekommen ein Muster ohne Noten: Länge, Einsatz und Phase laufen wie bei Noten.
        body.Runtime?.SetPatterns([.. body.Definition.Slots.Select(slot => slot.HasLoop ? new PlaygroundPattern(slot) : null)]);
        pushAudio(body);
    }

    /// <summary>Gewünschte Plätze an die Engine: eingeschaltet, Energie erreicht, höchstens drei.</summary>
    internal void PushMask(PlaygroundBodyViewModel body)
    {
        int mask = 0;
        int count = 0;
        for (int slotIndex = 0; slotIndex < body.Definition.Slots.Count && count < PlaygroundDefinition.MaximumActiveSlots; slotIndex++)
        {
            PlaygroundSlotDefinition slot = body.Definition.Slots[slotIndex];
            if (body.Definition.IsRunning && slot.IsActive && slot.HasLoop && slot.EnergyThreshold <= _definition.Energy + EnergyEpsilon)
            {
                mask |= 1 << slotIndex;
                count++;
            }
        }

        body.Runtime?.SetDesiredMask(mask);
        if (body.Definition.IsAudio)
        {
            pushAudio(body);
        }
    }

    /// <summary>
    /// Verstärkung aus Lage, Tiefe und Lautstärke: gleiche Leistung im Panorama, hinten leiser, Lautstärke quadratisch.
    /// </summary>
    internal static void PushGains(PlaygroundBodyViewModel body)
    {
        (float left, float right) = GainsOf(body.Definition.Pan, body.Definition.Depth, body.Definition.Volume);
        body.Runtime?.SetTargetGains(left, right);
    }

    /// <summary>Verstärkung links und rechts zu Lage, Tiefe und Lautstärke.</summary>
    public static (float Left, float Right) GainsOf(double pan, double depth, double volume)
    {
        double angle = (Math.Clamp(pan, -1.0, 1.0) + 1.0) * Math.PI / 4.0;
        double level = Math.Clamp(volume, 0.0, 1.0) * Math.Clamp(volume, 0.0, 1.0) * 1.4 * (1.0 - (0.55 * Math.Clamp(depth, 0.0, 1.0)));
        return ((float)(Math.Cos(angle) * Math.Sqrt(2.0) * level), (float)(Math.Sin(angle) * Math.Sqrt(2.0) * level));
    }

    private void PushChords()
    {
        _attachedEngine?.Playground.SetChordOffsets([.. _definition.ChordDegrees.Select(degree => PlaygroundMusic.ChordOffset(degree, _keyIsMinor))]);
    }

    // ===== Körper =====

    private PlaygroundBodyViewModel CreateBodyViewModel(PlaygroundBodyDefinition definition)
    {
        PlaygroundBodyViewModel body = new(this, definition)
        {
            SoundText = SoundTextOf(definition),
            IsBass = IsBassSound(definition),
        };
        foreach (PlaygroundSlotViewModel slot in body.Slots)
        {
            slot.RefreshTexts(_localization);
        }

        return body;
    }

    private string SoundTextOf(PlaygroundBodyDefinition definition)
    {
        if (definition.IsAudio)
        {
            return _localization["Play_AudioBodySound"];
        }

        CultureInfo culture = _localization.CurrentCulture;
        return InstrumentCatalog.Info(definition.InstrumentKind).Name.ForCulture(culture) + " · " + PlaygroundSounds.PresetName(definition.InstrumentKind, definition.PresetIdentifier, culture);
    }

    private static bool IsBassSound(PlaygroundBodyDefinition definition)
        => definition.PresetIdentifier.Contains("bass", StringComparison.OrdinalIgnoreCase) || definition.PresetIdentifier.Contains("sub", StringComparison.OrdinalIgnoreCase);

    /// <summary>True, wenn ein Klang dieses Instruments auf die Bühne darf (eingebaute Instrumente ohne Dateien und Plugins).</summary>
    public static bool CanPlaceSound(InstrumentKind kind) => kind == InstrumentKind.Audio || PlaygroundSounds.Kinds.Contains(kind);

    /// <summary>
    /// Stellt einen Klang aus dem Browser auf die Bühne: das passende Instrument mit diesem Preset (bei eigenen Klängen
    /// mit ihren Klangdaten), benannt nach dem Klang.
    /// </summary>
    /// <returns>Der neue Klangkörper oder null (Instrument nicht erlaubt oder Bühne voll).</returns>
    public PlaygroundBodyViewModel? AddBodyFromSound(InstrumentKind kind, string presetIdentifier, string instrumentData, string soundName)
    {
        if (!CanPlaceSound(kind))
        {
            _context.ShowStatus(_localization["Play_SoundNotPlaceable"]);
            return null;
        }

        if (kind == InstrumentKind.Audio)
        {
            // „Mikrofon / Audio“: leerer Audio-Körper, gleich mit der Mikrofon-Leiste im Play-Bereich.
            if (AddAudioBody() is not { } audioBody)
            {
                return null;
            }

            SelectedBody = audioBody;
            SelectedTab = PlaygroundTab.Play;
            return audioBody;
        }

        return AddBody(kind, presetIdentifier, instrumentData, soundName);
    }

    /// <summary>Stellt ein Instrument auf die Bühne (mit einer passenden Schleife im ersten Platz).</summary>
    /// <param name="kind">Instrument.</param>
    /// <param name="presetIdentifier">Preset (null: Standardklang des Instruments).</param>
    /// <param name="instrumentData">Eigene Klangdaten (leer: Preset).</param>
    /// <param name="name">Name des Körpers (null: Name des Instruments).</param>
    public PlaygroundBodyViewModel? AddBody(InstrumentKind kind, string? presetIdentifier = null, string instrumentData = "", string? name = null)
    {
        if (_definition.Bodies.Count >= PlaygroundDefinition.MaximumBodies)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_TooManyBodies"], PlaygroundDefinition.MaximumBodies));
            return null;
        }

        InstrumentKindInfo info = InstrumentCatalog.Info(kind);
        PlaygroundBodyDefinition definition = new()
        {
            Name = string.IsNullOrWhiteSpace(name) ? _localization["Play_Dock_" + kind] : name.Trim(),
            InstrumentKind = kind,
            PresetIdentifier = presetIdentifier ?? info.DefaultPresetIdentifier,
            InstrumentData = instrumentData,
            ColorToken = info.DefaultColorToken,
            Pan = SuggestPan(),
            Depth = 0.35,
            Volume = 0.8,
        };
        definition.EnsureSlots();
        if (StarterLoopFor(kind, presetIdentifier ?? info.DefaultPresetIdentifier) is { } starter)
        {
            FillSlotFromFactory(definition.Slots[0], starter);
        }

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

    // Neue Körper verteilen sich über die Breite: der Platz mit dem größten Abstand zu den anderen.
    private double SuggestPan()
    {
        double[] candidates = [0.0, -0.5, 0.5, -0.8, 0.8, -0.25, 0.25];
        return candidates.MaxBy(candidate => Bodies.Count == 0 ? 1.0 : Bodies.Min(body => Math.Abs(body.Pan - candidate)));
    }

    /// <summary>Nimmt einen Klangkörper von der Bühne.</summary>
    public void RemoveBody(PlaygroundBodyViewModel? body)
    {
        if (body is null)
        {
            return;
        }

        body.Runtime?.RequestStop();
        Looper.Forget(body.Identifier);
        if (body.Runtime is not null)
        {
            _audioLoader.Forget(body.Runtime);
        }
        int index = Bodies.IndexOf(body);
        Bodies.Remove(body);
        _definition.Bodies.Remove(body.Definition);
        foreach (PlaygroundSceneDefinition scene in _definition.Scenes)
        {
            scene.ActiveSlots.RemoveAll(slot => slot.BodyIdentifier == body.Identifier);
            scene.Placements.RemoveAll(placement => placement.BodyIdentifier == body.Identifier);
        }

        refreshSceneMembers();

        if (_attachedEngine is { } engine)
        {
            engine.Playground.SetBodies([.. Bodies.Where(candidate => candidate.Runtime is not null).Select(candidate => candidate.Runtime!)]);
            engine.RefreshPlaygroundSources();
        }

        if (ReferenceEquals(SelectedBody, body))
        {
            SelectedBody = Bodies.Count == 0 ? null : Bodies[Math.Clamp(index, 0, Bodies.Count - 1)];
        }

        MarkChanged();
    }

    /// <summary>Wählt den nächsten (oder vorherigen) Klangkörper.</summary>
    public void SelectNextBody(int direction)
    {
        if (Bodies.Count == 0)
        {
            return;
        }

        int index = SelectedBody is null ? -1 : Bodies.IndexOf(SelectedBody);
        SelectedBody = Bodies[(((index + direction) % Bodies.Count) + Bodies.Count) % Bodies.Count];
    }

    // ===== Start und Stopp =====

    /// <summary>
    /// Kern angeklickt: läuft das Instrument (oder setzt es gleich ein), stoppt es am nächsten Takt – die Auswahl der
    /// Plätze bleibt. Sonst startet es; ist noch kein Platz gewählt, wird der erste belegte gewählt.
    /// </summary>
    public void ToggleRunning(PlaygroundBodyViewModel? body)
    {
        if (body is null)
        {
            return;
        }

        if (body.IsPlayingOrStarting)
        {
            setRunning(body, false);
            return;
        }

        if (!body.Definition.Slots.Any(slot => slot.IsActive && slot.HasLoop))
        {
            if (body.Slots.FirstOrDefault(slot => slot.HasLoop) is not { } first)
            {
                _context.ShowStatus(_localization["Play_NothingToStart"]);
                return;
            }

            first.Definition.IsActive = true;
        }

        setRunning(body, true);
    }

    /// <summary>
    /// Startet alle Instrumente mit mindestens einem Loop am nächsten Takt; ist bei einem keiner gewählt, wird – wie beim
    /// Klick auf den Kern – sein erster Platz mit Loop gewählt.
    /// </summary>
    public void StartAll()
    {
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            if (body.IsPlayingOrStarting)
            {
                continue;
            }

            if (!body.Definition.Slots.Any(slot => slot.IsActive && slot.HasLoop))
            {
                if (body.Slots.FirstOrDefault(slot => slot.HasLoop) is not { } first)
                {
                    continue;
                }

                first.Definition.IsActive = true;
            }

            setRunning(body, true);
        }
    }

    /// <summary>Stoppt alle Instrumente am nächsten Takt (die Auswahl bleibt).</summary>
    public void StopAll()
    {
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            setRunning(body, false);
        }
    }

    private void setRunning(PlaygroundBodyViewModel body, bool isRunning)
    {
        body.SetRunning(isRunning);
        foreach (PlaygroundSlotViewModel slot in body.Slots)
        {
            slot.RefreshTexts(_localization);
        }

        PushMask(body);
        MarkChanged();
    }

    // ===== Plätze =====

    /// <summary>Schaltet einen Platz ein oder aus (exklusiv: nur dieser Platz des Körpers).</summary>
    public void ToggleSlot(PlaygroundSlotViewModel? slot, bool exclusive)
    {
        if (slot is null || !slot.HasLoop)
        {
            if (slot is not null)
            {
                EditSlot(slot);
            }

            return;
        }

        PlaygroundBodyDefinition body = slot.Body.Definition;
        bool turnOn = exclusive || !slot.Definition.IsActive;
        if (exclusive)
        {
            foreach (PlaygroundSlotDefinition other in body.Slots)
            {
                other.IsActive = false;
            }
        }
        else if (turnOn && body.Slots.Count(candidate => candidate.IsActive) >= PlaygroundDefinition.MaximumActiveSlots)
        {
            _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_TooManySlots"], PlaygroundDefinition.MaximumActiveSlots));
            return;
        }

        slot.Definition.IsActive = turnOn;
        foreach (PlaygroundSlotViewModel each in slot.Body.Slots)
        {
            each.RefreshTexts(_localization);
        }

        PushMask(slot.Body);
        MarkChanged();
    }

    /// <summary>Schaltet Platz 1 … 8 des gewählten Körpers (F1 … F8).</summary>
    public void ToggleSlotOfSelectedBody(int slotIndex, bool exclusive)
    {
        if (SelectedBody is { } body && (uint)slotIndex < (uint)body.Slots.Count)
        {
            ToggleSlot(body.Slots[slotIndex], exclusive);
        }
    }

    /// <summary>Öffnet einen Platz im Sequenz-Editor.</summary>
    public void EditSlot(PlaygroundSlotViewModel? slot)
    {
        if (slot is null)
        {
            return;
        }

        if (!ReferenceEquals(SelectedBody, slot.Body))
        {
            SelectedBody = slot.Body;
        }

        Sequence.Open(slot.Body, slot);
        SelectedTab = PlaygroundTab.Sequence;
    }

    /// <summary>Leert einen Platz (läuft er, hört er am nächsten Takt auf).</summary>
    public void ClearSlot(PlaygroundSlotViewModel? slot)
    {
        if (slot is null || !slot.HasLoop)
        {
            return;
        }

        PlaygroundSlotDefinition definition = slot.Definition;
        definition.ClearContent();
        definition.Name = string.Empty;
        definition.IsActive = false;
        definition.Source = PlaygroundSlotSource.None;
        definition.CreatedAt = default;
        SlotContentChanged(slot);
    }

    private void ToggleMute(PlaygroundSlotViewModel? slot)
    {
        if (slot is null || !slot.HasLoop)
        {
            return;
        }

        slot.Definition.IsMuted = !slot.Definition.IsMuted;
        SlotContentChanged(slot);
    }

    private void CycleEnergyThreshold(PlaygroundSlotViewModel? slot)
    {
        if (slot is null)
        {
            return;
        }

        double current = slot.Definition.EnergyThreshold;
        slot.Definition.EnergyThreshold = current < 0.2 ? 0.4 : current < 0.55 ? 0.7 : 0.0;
        slot.RefreshTexts(_localization);
        PushMask(slot.Body);
        MarkChanged();
    }

    /// <summary>Nach einer Änderung der Noten eines Platzes: Texte, Engine, Editor, Projekt.</summary>
    internal void SlotContentChanged(PlaygroundSlotViewModel slot)
    {
        slot.RefreshTexts(_localization);
        PushPatterns(slot.Body);
        PushMask(slot.Body);
        MarkChanged();
        if (ReferenceEquals(slot.Body, SelectedBody))
        {
            Looper.RefreshTargets();
            AudioLooper.RefreshTargets();
        }
    }

    /// <summary>Erster freier Platz eines Körpers (oder null).</summary>
    internal static PlaygroundSlotViewModel? FirstEmptySlot(PlaygroundBodyViewModel body) => body.Slots.FirstOrDefault(slot => !slot.HasLoop);

    // ===== Ansicht =====

    // Beim ersten Öffnen eines leeren Spielplatzes: eine kleine Band mit Schleifen und zwei Szenen.
    private void EnsureStarted()
    {
        if (_definition.Bodies.Count > 0 || _context.Engine() is null)
        {
            return;
        }

        CreateStarterSet();
    }

    /// <summary>Wird bei jedem Bild aufgerufen (Hauptfenster): Uhr, Zustände, Übergänge, Aufbau.</summary>
    public void RefreshLive()
    {
        long now = Environment.TickCount64;
        double elapsedSeconds = _lastRefreshTicks == 0 ? 0.0 : Math.Min(0.25, (now - _lastRefreshTicks) / 1000.0);
        _lastRefreshTicks = now;
        IsRecording = _context.IsRecording();
        if (_attachedEngine is not { } engine)
        {
            return;
        }

        if (!ReferenceEquals(engine, _context.Engine()))
        {
            return;
        }

        RefreshKey();
        refreshAudioAfterTempoChange();
        double beat = engine.Playground.CurrentBeat;
        CurrentBeat = beat;
        RefreshBuildUp(engine, elapsedSeconds);
        if (IsActive && SelectedTab == PlaygroundTab.Sequence)
        {
            // Laufmarke der Piano-Roll (Stelle im Loop des offenen Platzes).
            Sequence.PianoRoll.UpdatePlayhead(0.0, Sequence.Slot?.IsPlaying == true);
        }

        Sequence.DrumEditor.Tick();

        RefreshScenes(beat);
        if (!IsActive && !IsRecording)
        {
            return;
        }

        Looper.Refresh(beat);
        AudioLooper.Refresh(beat, elapsedSeconds);

        int bar = (int)Math.Floor(beat / PlaygroundEngine.BeatsPerBar);
        BeatInBar = (int)Math.Floor(beat - (bar * PlaygroundEngine.BeatsPerBar));
        for (int dotIndex = 0; dotIndex < BeatDots.Count; dotIndex++)
        {
            BeatDots[dotIndex].IsCurrent = dotIndex == BeatInBar;
        }

        int chordCount = Math.Max(1, _definition.ChordDegrees.Count);
        int chordIndex = ((bar % chordCount) + chordCount) % chordCount;
        BarText = string.Format(_localization.CurrentCulture, _localization["Play_BarOf"], chordIndex + 1, chordCount);
        for (int index = 0; index < Chords.Count; index++)
        {
            Chords[index].IsCurrent = index == chordIndex;
        }

        RefreshChordTones(chordIndex);
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            RefreshBody(body, beat);
        }
    }

    private void RefreshBody(PlaygroundBodyViewModel body, double beat)
    {
        if (body.Runtime is not { } runtime)
        {
            body.RefreshState(0f, _localization);
            return;
        }

        int active = runtime.ActiveMask;
        int desired = runtime.DesiredMask;
        double pending = runtime.PendingSwitchBeat;
        foreach (PlaygroundSlotViewModel slot in body.Slots)
        {
            int bit = 1 << slot.Index;
            bool isPlaying = (active & bit) != 0;
            bool isQueued = ((active ^ desired) & bit) != 0;
            double length = runtime.SlotLengthBeats(slot.Index);
            double phase = isPlaying && length > 0 ? ((((beat - runtime.SlotStartBeat(slot.Index)) % length) + length) % length) / length : 0.0;
            double beatsUntil = double.IsNaN(pending) ? PlaygroundEngine.BeatsPerBar : Math.Max(0.0, pending - beat);
            double countdown = isQueued ? Math.Clamp(1.0 - (beatsUntil / (PlaygroundEngine.BeatsPerBar * (LaunchMode == PlaygroundLaunchMode.TwoBars ? 2.0 : 1.0))), 0.0, 1.0) : 0.0;
            slot.RefreshState(isPlaying, isQueued, phase, countdown, beatsUntil, _localization);
        }

        body.RefreshState(Math.Max(runtime.TakePeakLeft(), runtime.TakePeakRight()), _localization);
    }

    // Tonart des Projekts übernehmen (Spielfläche, Akkorde, Engine).
    private void RefreshKey()
    {
        ProjectDocument project = _context.Project();
        int root = ((project.KeyRootPitchClass % 12) + 12) % 12;
        string tempo = string.Format(_localization.CurrentCulture, "{0:0.#} BPM", project.TempoBeatsPerMinute);
        TempoText = tempo;
        if (root == _keyRoot && project.KeyIsMinor == _keyIsMinor)
        {
            return;
        }

        _keyRoot = root;
        _keyIsMinor = project.KeyIsMinor;
        refreshAllAudio();
        KeyText = PlaygroundMusic.KeyName(root, _keyIsMinor, _localization.CurrentCulture);
        RebuildChords();
        PushChords();
        RebuildKeys();
        Sequence.RefreshKey();
    }

    /// <summary>Das Projekt (Tonart, Taktart für die Piano-Roll).</summary>
    internal ProjectDocument Project => _context.Project();

    /// <summary>Grundton der Tonart (0–11).</summary>
    internal int KeyRoot => Math.Max(0, _keyRoot);

    /// <summary>Moll.</summary>
    internal bool KeyIsMinor => _keyIsMinor;

    /// <summary>Texte nach einem Sprachwechsel neu bilden.</summary>
    public void RefreshTexts()
    {
        _keyRoot = -1;
        RefreshKey();
        foreach (PlaygroundBodyViewModel body in Bodies)
        {
            body.SoundText = SoundTextOf(body.Definition);
            foreach (PlaygroundSlotViewModel slot in body.Slots)
            {
                slot.RefreshTexts(_localization);
            }
        }

        RebuildScenes();
        RebuildPresets();
    }

    private void RebuildChords()
    {
        Chords.Clear();
        foreach (int degree in _definition.ChordDegrees.Count == 0 ? [0] : _definition.ChordDegrees)
        {
            Chords.Add(new PlaygroundChordViewModel(PlaygroundMusic.ChordName(KeyRoot, _keyIsMinor, degree, _localization.CurrentCulture), degree));
        }
    }

    private void NextChordProgression()
    {
        int current = Array.FindIndex(ChordProgressions, progression => progression.SequenceEqual(_definition.ChordDegrees));
        _definition.ChordDegrees = [.. ChordProgressions[(current + 1) % ChordProgressions.Length]];
        RebuildChords();
        PushChords();
        MarkChanged();
    }

    private void RebuildPresets()
    {
        Presets.Clear();
        if (SelectedBody is { } body)
        {
            CultureInfo culture = _localization.CurrentCulture;
            foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(body.Kind))
            {
                Presets.Add(new PlaygroundPresetItem(preset.Identifier, preset.Name.ForCulture(culture)));
            }
        }

        OnPropertyChanged(nameof(SelectedPresetIdentifier));
    }

    // Aufbau: solange gehalten, steigt er über acht Sekunden; Loslassen = Drop.
    private void RefreshBuildUp(PlaybackEngine engine, double elapsedSeconds)
    {
        if (IsBuildingUp)
        {
            BuildUp = Math.Min(1.0, BuildUp + (elapsedSeconds / BuildUpSeconds));
        }
        else if (BuildUp > 0)
        {
            BuildUp = 0;
        }

        engine.Playground.BuildUp = (float)BuildUp;
    }

    /// <summary>Aufbau beginnen (Halten) oder loslassen (Drop).</summary>
    public void SetBuildingUp(bool isHeld) => IsBuildingUp = isHeld;
}
