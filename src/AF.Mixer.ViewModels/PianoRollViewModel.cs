using System.Collections.ObjectModel;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Eine Note im Piano-Roll-Editor. Änderungen wirken direkt auf das Modell.</summary>
public sealed class PianoNoteViewModel : ObservableObject
{
    private bool _isSelected;

    /// <summary>Erzeugt die Anzeige einer Note.</summary>
    public PianoNoteViewModel(NoteDefinition noteDefinition)
    {
        Definition = noteDefinition;
    }

    /// <summary>Die Note im Projekt.</summary>
    public NoteDefinition Definition { get; }

    /// <summary>Beginn relativ zum Clip in Schlägen.</summary>
    public double StartBeat
    {
        get => Definition.StartBeat;
        set
        {
            if (Math.Abs(Definition.StartBeat - value) > 1e-9)
            {
                Definition.StartBeat = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Dauer in Schlägen.</summary>
    public double LengthBeats
    {
        get => Definition.LengthBeats;
        set
        {
            if (Math.Abs(Definition.LengthBeats - value) > 1e-9)
            {
                Definition.LengthBeats = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Ende relativ zum Clip.</summary>
    public double EndBeat => StartBeat + LengthBeats;

    /// <summary>MIDI-Notennummer.</summary>
    public int NoteNumber
    {
        get => Definition.NoteNumber;
        set
        {
            int clampedNoteNumber = Math.Clamp(value, 0, 127);
            if (Definition.NoteNumber != clampedNoteNumber)
            {
                Definition.NoteNumber = clampedNoteNumber;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Anschlagstärke 0 bis 1.</summary>
    public double Velocity
    {
        get => Definition.Velocity;
        set
        {
            double clampedVelocity = Math.Clamp(value, 0.01, 1.0);
            if (Math.Abs(Definition.Velocity - clampedVelocity) > 1e-9)
            {
                Definition.Velocity = clampedVelocity;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Wahrscheinlichkeit 0 bis 1 (Drum-Editor).</summary>
    public double Probability
    {
        get => Definition.Probability;
        set
        {
            double clampedProbability = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(Definition.Probability - clampedProbability) > 1e-9)
            {
                Definition.Probability = clampedProbability;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Stereoposition −1 (links) … +1 (rechts) (Drum-Editor).</summary>
    public double Pan
    {
        get => Definition.Pan;
        set
        {
            double clampedPan = Math.Clamp(double.IsFinite(value) ? value : 0.0, -1.0, 1.0);
            if (Math.Abs(Definition.Pan - clampedPan) > 1e-9)
            {
                Definition.Pan = clampedPan;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Wirbel: Zahl der Schläge 1 bis 4 (Drum-Editor).</summary>
    public int Repeats
    {
        get => Definition.Repeats;
        set
        {
            int clampedRepeats = Math.Clamp(value, 1, NoteTiming.MaximumRepeats);
            if (Definition.Repeats != clampedRepeats)
            {
                Definition.Repeats = clampedRepeats;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Stumm geschaltet.</summary>
    public bool IsMuted
    {
        get => Definition.IsMuted;
        set
        {
            if (Definition.IsMuted != value)
            {
                Definition.IsMuted = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Ausgewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// Piano-Roll-Editor für einen Clip: Noten zeichnen, verschieben, verlängern, löschen, quantisieren, transponieren,
/// Anschlagstärke. Einsteigerfreundlich: Tonart-Sperre hält neue und verschobene Noten in der Tonart des Songs.
/// Positionen sind relativ zum Clip-Anfang.
/// </summary>
public sealed partial class PianoRollViewModel : ObservableObject
{
    private bool _isProjectLoopEnabled;
    private double _projectLoopStartBeat;
    private double _projectLoopEndBeat;
    private RelayCommand<LoopRange>? _setLoopRangeCommand;
    /// <summary>Kleinste Notenlänge in Schlägen (1/64).</summary>
    public const double MinimumNoteLengthBeats = 1.0 / 16.0;

    private const double MinimumPixelsPerBeat = 12.0;
    private const double MaximumPixelsPerBeat = 480.0;
    private const double MinimumRowHeight = 8.0;
    private const double MaximumRowHeight = 36.0;
    private const double ZoomStepFactor = 1.25;
    private const double TrailingSpaceBeats = 8.0;
    private const int NoteCount = 128;
    private const double DefaultNewNoteVelocity = 0.8;

    private readonly Dictionary<PianoNoteViewModel, (double StartBeat, double LengthBeats, int NoteNumber)> _gestureOrigins = [];
    private TrackViewModel? _track;
    private ClipViewModel? _clip;
    private int _clipIndex = -1;
    private int _launcherSceneIndex = -1;
    private string _launcherSceneName = string.Empty;
    private MidiClipDefinition? _launcherEditBefore;
    private PianoRollExternalClip? _external;
    private Action<NoteDefinition[]?>? _applyTrialNotes;
    private GridDivision _selectedGridDivision = EditGrid.DefaultDivision;
    private bool _isScaleLockEnabled;
    private int _keyRootPitchClass;
    private bool _keyIsMinor;
    private int _beatsPerBar = 4;
    private double _pixelsPerBeat = 64.0;
    private double _horizontalOffsetBeats;
    private double _viewportWidthPixels = 800.0;
    private double _rowHeight = 16.0;
    private double _viewportHeightPixels = 400.0;
    private double _verticalScrollRows = 127 - 84;
    private double _playheadBeat = -1.0;
    private double _lastNoteLengthBeats = 0.5;
    private int? _auditionedNoteNumber;
    private bool _isGestureInProgress;
    private bool _isPlaying;

    /// <summary>Erzeugt den Editor (zunächst ohne Clip).</summary>
    public PianoRollViewModel()
    {
        DeleteSelectedCommand = new RelayCommand(DeleteSelectedNotes);
        SelectAllCommand = new RelayCommand(SelectAllNotes);
        QuantizeCommand = new RelayCommand(QuantizeNotes);
        TransposeUpCommand = new RelayCommand(() => TransposeNotes(1));
        TransposeDownCommand = new RelayCommand(() => TransposeNotes(-1));
        OctaveUpCommand = new RelayCommand(() => TransposeNotes(12));
        OctaveDownCommand = new RelayCommand(() => TransposeNotes(-12));
        DuplicateSelectedCommand = new RelayCommand(DuplicateSelectedNotes);
        ZoomInCommand = new RelayCommand(() => ZoomHorizontallyAround(_viewportWidthPixels / 2.0, ZoomStepFactor));
        ZoomOutCommand = new RelayCommand(() => ZoomHorizontallyAround(_viewportWidthPixels / 2.0, 1.0 / ZoomStepFactor));
        ZoomToFitCommand = new RelayCommand(ZoomToFit);
        SeekCommand = new RelayCommand<double>(relativeBeat =>
        {
            // Launcher-Clips liegen nicht auf der Zeitleiste: kein Springen.
            if (_clip is not null && !isDetachedClip())
            {
                SeekToAbsoluteBeat?.Invoke(_clip.StartBeat + Math.Max(0.0, relativeBeat));
            }
        });
    }

    /// <summary>Springt in der Wiedergabe an eine Position (absolut in Schlägen); vom Hauptfenster gesetzt.</summary>
    public Action<double>? SeekToAbsoluteBeat { get; set; }

    /// <summary>Setzt die Schleife des Projekts (absolut in Schlägen) und schaltet sie ein; vom Hauptfenster gesetzt.</summary>
    public Action<double, double>? LoopRangeRequested { get; set; }

    /// <summary>Schaltet die Schleife des Projekts um; vom Hauptfenster gesetzt.</summary>
    public Action<bool>? LoopEnabledRequested { get; set; }

    /// <summary>Schleife ist an und im Editor sichtbar (nicht bei Launcher-Clips).</summary>
    public bool IsLoopEnabled
    {
        get => _isProjectLoopEnabled && _clip is not null && !isDetachedClip();
        set
        {
            if (value != IsLoopEnabled && _clip is not null && !isDetachedClip())
            {
                if (value && _projectLoopEndBeat <= _projectLoopStartBeat)
                {
                    // Noch keine Schleife: den ganzen Clip.
                    LoopRangeRequested?.Invoke(_clip.StartBeat, _clip.StartBeat + Math.Max(GridBeats, _clip.LengthBeats));
                    return;
                }

                LoopEnabledRequested?.Invoke(value);
            }
        }
    }

    /// <summary>Beginn der Schleife relativ zum Clip.</summary>
    public double LoopStartBeat => _projectLoopStartBeat - (_clip?.StartBeat ?? 0.0);

    /// <summary>Ende der Schleife relativ zum Clip.</summary>
    public double LoopEndBeat => _projectLoopEndBeat - (_clip?.StartBeat ?? 0.0);

    /// <summary>Schleife im Lineal ziehen (Parameter: Bereich relativ zum Clip) – wie im Arrangement.</summary>
    public IRelayCommand<LoopRange> SetLoopRangeCommand => _setLoopRangeCommand ??= new RelayCommand<LoopRange>(range =>
    {
        if (range is not null && range.EndBeat > range.StartBeat && _clip is not null && !isDetachedClip())
        {
            LoopRangeRequested?.Invoke(_clip.StartBeat + Math.Max(0.0, range.StartBeat), _clip.StartBeat + range.EndBeat);
        }
    });

    /// <summary>Übernimmt die Schleife des Projekts (absolut in Schlägen) für die Anzeige.</summary>
    public void SetLoopRegion(bool isEnabled, double startBeat, double endBeat)
    {
        _isProjectLoopEnabled = isEnabled;
        _projectLoopStartBeat = startBeat;
        _projectLoopEndBeat = endBeat;
        RaiseLoopChanged();
    }

    private void RaiseLoopChanged()
    {
        OnPropertyChanged(nameof(IsLoopEnabled));
        OnPropertyChanged(nameof(LoopStartBeat));
        OnPropertyChanged(nameof(LoopEndBeat));
    }

    /// <summary>Setzt die Abspielposition per Klick ins Lineal (Parameter: Schlag relativ zum Clip).</summary>
    public IRelayCommand<double> SeekCommand { get; }

    /// <summary>Wird ausgelöst, wenn sich die Noten geändert haben (für Neuzeichnen und Vorschau).</summary>
    public event EventHandler? NotesChanged;

    /// <summary>Noten des Clips.</summary>
    public ObservableCollection<PianoNoteViewModel> Notes { get; } = [];

    /// <summary>Löscht die ausgewählten Noten (Entf).</summary>
    public IRelayCommand DeleteSelectedCommand { get; }

    /// <summary>Wählt alle Noten (Strg+A).</summary>
    public IRelayCommand SelectAllCommand { get; }

    /// <summary>Rastet die ausgewählten Noten (oder alle) auf das Raster ein (Q).</summary>
    public IRelayCommand QuantizeCommand { get; }

    /// <summary>Einen Halbton (bei Tonart-Sperre: eine Stufe) höher.</summary>
    public IRelayCommand TransposeUpCommand { get; }

    /// <summary>Einen Halbton (bei Tonart-Sperre: eine Stufe) tiefer.</summary>
    public IRelayCommand TransposeDownCommand { get; }

    /// <summary>Eine Oktave höher.</summary>
    public IRelayCommand OctaveUpCommand { get; }

    /// <summary>Eine Oktave tiefer.</summary>
    public IRelayCommand OctaveDownCommand { get; }

    /// <summary>Verdoppelt die Auswahl direkt dahinter (Strg+D).</summary>
    public IRelayCommand DuplicateSelectedCommand { get; }

    /// <summary>Hineinzoomen.</summary>
    public IRelayCommand ZoomInCommand { get; }

    /// <summary>Herauszoomen.</summary>
    public IRelayCommand ZoomOutCommand { get; }

    /// <summary>Ganzen Clip einpassen.</summary>
    public IRelayCommand ZoomToFitCommand { get; }

    /// <summary>Bearbeitete Spur.</summary>
    public TrackViewModel? Track => _track;

    /// <summary>Bearbeiteter Clip.</summary>
    public ClipViewModel? Clip => _clip;

    /// <summary>True, wenn ein Clip geöffnet ist.</summary>
    public bool HasClip => _clip is not null;

    /// <summary>Titel: „Spur · Clip“.</summary>
    public string Title => _clip is not null && _external is not null ? _external.Title()
        : _clip is null || _track is null ? string.Empty
        : IsLauncherClip ? $"{_track.Name} · {_launcherSceneName} · {_clip.Name}"
        : $"{_track.Name} · {_clip.Name}";

    /// <summary>Ressourcenschlüssel der Spurfarbe.</summary>
    public string ColorResourceKey => _external?.ColorResourceKey ?? _track?.ColorResourceKey ?? DesignTokenKeys.BrushKeyForToken(string.Empty);

    /// <summary>Wählbare Raster.</summary>
    public IReadOnlyList<GridDivision> GridDivisions { get; } = EditGrid.Divisions;

    /// <summary>Gewähltes Raster.</summary>
    public GridDivision SelectedGridDivision
    {
        get => _selectedGridDivision;
        set
        {
            if (SetProperty(ref _selectedGridDivision, value ?? EditGrid.DefaultDivision))
            {
                OnPropertyChanged(nameof(GridBeats));
            }
        }
    }

    /// <summary>Länge einer Rastereinheit in Schlägen.</summary>
    public double GridBeats => _selectedGridDivision.LengthBeats;

    /// <summary>Tonart-Sperre: neue und verschobene Noten bleiben in der Tonart.</summary>
    public bool IsScaleLockEnabled
    {
        get => _isScaleLockEnabled;
        set => SetProperty(ref _isScaleLockEnabled, value);
    }

    private bool IsScaleLockActive => _isScaleLockEnabled && !IsDrumTrack;

    /// <summary>Grundton der Tonart (0 = C).</summary>
    public int KeyRootPitchClass => _keyRootPitchClass;

    /// <summary>True für Moll.</summary>
    public bool KeyIsMinor => _keyIsMinor;

    /// <summary>Schläge pro Takt.</summary>
    public int BeatsPerBar => _beatsPerBar;

    /// <summary>Länge des Clips in Schlägen.</summary>
    public double ClipLengthBeats => _clip?.LengthBeats ?? 0.0;

    /// <summary>Horizontaler Maßstab.</summary>
    public double PixelsPerBeat
    {
        get => _pixelsPerBeat;
        set
        {
            if (SetProperty(ref _pixelsPerBeat, Math.Clamp(value, MinimumPixelsPerBeat, MaximumPixelsPerBeat)))
            {
                RaiseHorizontalViewportChanged();
            }
        }
    }

    /// <summary>Linker Rand des Ausschnitts (relativ zum Clip) in Schlägen.</summary>
    public double HorizontalOffsetBeats
    {
        get => _horizontalOffsetBeats;
        set
        {
            if (SetProperty(ref _horizontalOffsetBeats, Math.Clamp(value, 0.0, HorizontalScrollMaximumBeats)))
            {
                OnPropertyChanged(nameof(PlayheadPixelX));
            }
        }
    }

    /// <summary>Breite des Notenbereichs in Pixeln (von der Ansicht gesetzt).</summary>
    public double ViewportWidthPixels
    {
        get => _viewportWidthPixels;
        set
        {
            if (SetProperty(ref _viewportWidthPixels, Math.Max(1.0, value)))
            {
                RaiseHorizontalViewportChanged();
            }
        }
    }

    /// <summary>Sichtbare Breite in Schlägen.</summary>
    public double VisibleBeats => _viewportWidthPixels / _pixelsPerBeat;

    /// <summary>Gesamtbreite der Zeitleiste (Clip plus Platz zum Verlängern).</summary>
    public double TimelineLengthBeats => ClipLengthBeats + TrailingSpaceBeats;

    /// <summary>Größter Wert für <see cref="HorizontalOffsetBeats"/>.</summary>
    public double HorizontalScrollMaximumBeats => Math.Max(0.0, TimelineLengthBeats - VisibleBeats);

    /// <summary>Höhe einer Notenzeile in Pixeln.</summary>
    public double RowHeight
    {
        get => _rowHeight;
        set
        {
            if (SetProperty(ref _rowHeight, Math.Clamp(value, MinimumRowHeight, MaximumRowHeight)))
            {
                RaiseVerticalViewportChanged();
            }
        }
    }

    /// <summary>Höhe des Notenbereichs in Pixeln (von der Ansicht gesetzt).</summary>
    public double ViewportHeightPixels
    {
        get => _viewportHeightPixels;
        set
        {
            if (SetProperty(ref _viewportHeightPixels, Math.Max(1.0, value)))
            {
                RaiseVerticalViewportChanged();
            }
        }
    }

    /// <summary>Anzahl sichtbarer Notenzeilen.</summary>
    public double VisibleRowCount => _viewportHeightPixels / _rowHeight;

    /// <summary>Größter Wert für <see cref="VerticalScrollRows"/>.</summary>
    public double VerticalScrollMaximumRows => Math.Max(0.0, NoteCount - VisibleRowCount);

    /// <summary>Vertikaler Ausschnitt in Zeilen, gezählt von der höchsten Note (127) abwärts.</summary>
    public double VerticalScrollRows
    {
        get => _verticalScrollRows;
        set
        {
            if (SetProperty(ref _verticalScrollRows, Math.Clamp(value, 0.0, VerticalScrollMaximumRows)))
            {
                OnPropertyChanged(nameof(TopNoteNumber));
            }
        }
    }

    /// <summary>Note in der obersten (teilweise) sichtbaren Zeile, als Kommazahl für weiches Scrollen.</summary>
    public double TopNoteNumber => (NoteCount - 1) - _verticalScrollRows;

    /// <summary>x-Position der Abspiellinie im Notenbereich; negativ, wenn sie außerhalb des Clips liegt.</summary>
    public double PlayheadPixelX => _playheadBeat < 0
        ? -10.0
        : TimelineMath.BeatToPixel(_playheadBeat, _horizontalOffsetBeats, _pixelsPerBeat);

    /// <summary>Länge, die neu gezeichnete Noten bekommen (zuletzt verwendete Länge).</summary>
    public double LastNoteLengthBeats => _lastNoteLengthBeats;

    /// <summary>True, wenn Noten ausgewählt sind.</summary>
    public bool HasSelection => Notes.Any(note => note.IsSelected);

    /// <summary>Tonart des Projekts hat sich geändert (Skalenraster, Akkordhilfe).</summary>
    public void RefreshProjectKey(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        _keyRootPitchClass = project.KeyRootPitchClass;
        _keyIsMinor = project.KeyIsMinor;
        _beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        OnPropertyChanged(nameof(KeyRootPitchClass));
        OnPropertyChanged(nameof(KeyIsMinor));
        OnPropertyChanged(nameof(BeatsPerBar));
        RaiseCurrentChordChanged();
    }

    /// <summary>
    /// True, wenn ein Clip des Clip-Launchers bearbeitet wird. Die Piano-Roll arbeitet dann auf einer Kopie; jede
    /// abgeschlossene Änderung wird als neuer Slot-Inhalt übernommen (ein Rückgängig-Schritt), ein laufender Clip
    /// spielt sie sofort.
    /// </summary>
    public bool IsLauncherClip => _launcherSceneIndex >= 0;

    /// <summary>True, wenn ein Clip ohne Spur bearbeitet wird (Loop eines Platzes im Spielplatz).</summary>
    public bool IsExternalClip => _external is not null;

    // Clip liegt nicht auf der Zeitleiste (Launcher oder Spielplatz): kein Springen, keine Projekt-Schleife, keine Geisternoten.
    private bool isDetachedClip() => IsLauncherClip || IsExternalClip;

    // Es gibt etwas, dem der Clip gehört (Spur oder Spielplatz).
    private bool hasOwner() => _track is not null || _external is not null;

    // Spielt eine Note auf dem Instrument des Besitzers an.
    private void sendLiveNote(bool isNoteOn, int noteNumber, double velocity)
    {
        if (_external is not null)
        {
            _external.SendLiveNote(isNoteOn, noteNumber, velocity);
        }
        else
        {
            _track?.SendLiveNote(isNoteOn, noteNumber, velocity);
        }
    }

    /// <summary>
    /// Öffnet einen Clip, der auf keiner Spur liegt (Loop im Spielplatz), als Arbeitskopie. Jede abgeschlossene
    /// Bearbeitung geht über <see cref="PianoRollExternalClip.Commit"/> zurück.
    /// </summary>
    public void OpenExternal(PianoRollExternalClip external, MidiClipDefinition clip, ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(external);
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(project);
        StopAudition();
        ClearTrialNotes();
        DetachFromTrack();
        _track = null;
        _external = external;
        _launcherSceneIndex = -1;
        _launcherEditBefore = null;
        MidiClipDefinition working = clip.Clone();
        working.StartBeat = 0;
        _clip = new ClipViewModel(working);
        _clipIndex = -1;
        _keyRootPitchClass = project.KeyRootPitchClass;
        _keyIsMinor = project.KeyIsMinor;
        _beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        _project = project;
        ReloadNotes();
        _horizontalOffsetBeats = 0.0;
        CenterOnNotes();
        RaiseClipChanged();
    }

    /// <summary>Der Clip ohne Spur hat sich von außen geändert (Würfeln, Länge, Rückgängig): Arbeitskopie neu laden.</summary>
    public void ReloadExternal(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (_external is null || _isGestureInProgress)
        {
            return;
        }

        ClearTrialNotes();
        MidiClipDefinition working = clip.Clone();
        working.StartBeat = 0;
        _clip = new ClipViewModel(working);
        _launcherEditBefore = null;
        ReloadNotes();
        RaiseClipChanged();
    }

    /// <summary>Szene des bearbeiteten Launcher-Clips (−1 = Arrangement-Clip).</summary>
    public int LauncherSceneIndex => _launcherSceneIndex;

    /// <summary>Name der Szene des bearbeiteten Launcher-Clips (leer bei Arrangement-Clips).</summary>
    public string LauncherCaption => IsLauncherClip ? _launcherSceneName : string.Empty;

    /// <summary>Position im laufenden Launcher-Clip in Schlägen (−1 = läuft nicht); vom Hauptfenster gesetzt.</summary>
    public Func<TrackViewModel, int, double>? LauncherPlayheadProvider { get; set; }

    /// <summary>Eine Bearbeitung eines Launcher-Clips ist abgeschlossen (Spur, Szene, bearbeitete Kopie, Beschreibung).</summary>
    public Action<TrackViewModel, int, MidiClipDefinition, string>? LauncherClipCommitted { get; set; }

    /// <summary>Solo im Drum-Editor gilt bei Launcher-Clips auch für den spielenden Slot (vom Hauptfenster gesetzt).</summary>
    public Action<TrackViewModel, int, HashSet<int>>? LauncherSoloChanged { get; set; }

    /// <summary>Schläge zur Probe gelten bei Launcher-Clips auch für den spielenden Slot (vom Hauptfenster gesetzt).</summary>
    public Action<TrackViewModel, int, NoteDefinition[]?>? LauncherTrialChanged { get; set; }

    /// <summary>True, wenn die Wiedergabe gerade durch diesen Clip läuft.</summary>
    public bool IsClipSounding => _isPlaying && _playheadBeat >= 0.0;

    /// <summary>
    /// Lässt Schläge zur Probe in der laufenden Wiedergabe mitspielen, ohne den Clip zu ändern. Sie enden mit
    /// <see cref="ClearTrialNotes"/>, jeder Bearbeitung und jedem Wechsel des Clips.
    /// </summary>
    public void SetTrialNotes(NoteDefinition[] trialNotes)
    {
        ArgumentNullException.ThrowIfNull(trialNotes);
        ClearTrialNotes();
        if (_clip is null || !hasOwner() || _isGestureInProgress)
        {
            return;
        }

        ClipViewModel clip = _clip;
        TrackViewModel? track = _track;
        PianoRollExternalClip? external = _external;
        int sceneIndex = _launcherSceneIndex;
        // Merkt sich den Besitzer: Beim Beenden kann schon ein anderer Clip offen sein.
        _applyTrialNotes = notes =>
        {
            clip.Definition.TrialNotes = notes;
            if (external is not null)
            {
                external.TrialChanged(notes);
            }
            else if (track is not null && sceneIndex >= 0)
            {
                LauncherTrialChanged?.Invoke(track, sceneIndex, notes);
            }
            else if (track is not null)
            {
                track.RebuildNotePlayback(letsNotesRing: true);
            }
        };
        _applyTrialNotes(trialNotes);
    }

    /// <summary>Nimmt die Schläge zur Probe wieder heraus.</summary>
    public void ClearTrialNotes()
    {
        if (_applyTrialNotes is { } applyTrialNotes)
        {
            _applyTrialNotes = null;
            applyTrialNotes(null);
        }
    }

    /// <summary>Gibt das Solo (vorübergehend, nicht gespeichert) an den Slot weiter, wenn ein Launcher-Clip offen ist.</summary>
    public void ShareSoloWithLauncher(HashSet<int> soloNoteNumbers)
    {
        if (IsLauncherClip && _track is not null)
        {
            LauncherSoloChanged?.Invoke(_track, _launcherSceneIndex, soloNoteNumbers);
        }

        _external?.SoloChanged(soloNoteNumbers);
    }

    /// <summary>Öffnet einen Clip des Clip-Launchers (eine Kopie davon) im Editor.</summary>
    public void OpenLauncherClip(TrackViewModel track, int sceneIndex, string sceneName, MidiClipDefinition slotClip, ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(slotClip);
        MidiClipDefinition working = slotClip.Clone();
        working.StartBeat = 0;
        Open(track, new ClipViewModel(working, track), project);
        _launcherSceneIndex = sceneIndex;
        _launcherSceneName = sceneName;
        RaiseClipChanged();
    }

    /// <summary>Slot-Inhalt hat sich von außen geändert (Rückgängig, Szene gelöscht): Kopie neu laden oder schließen.</summary>
    public void ReloadLauncherClip(MidiClipDefinition? slotClip, int sceneIndex, string sceneName)
    {
        if (!IsLauncherClip || _track is null)
        {
            return;
        }

        ClearTrialNotes();
        if (slotClip is null || slotClip.IsAudio)
        {
            Close();
            return;
        }

        MidiClipDefinition working = slotClip.Clone();
        working.StartBeat = 0;
        _clip = new ClipViewModel(working, _track);
        _launcherSceneIndex = sceneIndex;
        _launcherSceneName = sceneName;
        _launcherEditBefore = null;
        ReloadNotes();
        RaiseClipChanged();
    }

    /// <summary>
    /// Beginnt eine Bearbeitung (ein Rückgängig-Schritt bis <see cref="CommitEditSession"/>): bei Arrangement-Clips über
    /// die Spur, bei Launcher-Clips über die Kopie. Auch für Werkzeuge außerhalb der Piano-Roll (Swing im Drum-Editor).
    /// </summary>
    public void BeginEditSession()
    {
        ClearTrialNotes();
        if (isDetachedClip())
        {
            _launcherEditBefore ??= _clip?.Definition.Clone();
        }
        else
        {
            _track?.BeginClipEdit();
        }
    }

    /// <summary>Schließt eine Bearbeitung ab.</summary>
    public void CommitEditSession(string descriptionKey)
    {
        if (!isDetachedClip())
        {
            _track?.CommitClipEdit(descriptionKey);
            return;
        }

        MidiClipDefinition? before = _launcherEditBefore;
        _launcherEditBefore = null;
        if (before is not null && _clip is not null && _external is not null)
        {
            _external.Commit(_clip.Definition, descriptionKey);
        }
        else if (before is not null && _clip is not null && _track is not null)
        {
            LauncherClipCommitted?.Invoke(_track, _launcherSceneIndex, _clip.Definition, descriptionKey);
        }
    }

    /// <summary>Bricht eine Bearbeitung ab und stellt den Zustand davor wieder her.</summary>
    public void CancelEditSession()
    {
        if (!isDetachedClip())
        {
            _track?.CancelClipEdit();
            return;
        }

        if (_launcherEditBefore is { } before && _clip is not null)
        {
            _clip.Definition.Notes = [.. before.Notes.Select(note => note.Clone())];
            _clip.LengthBeats = before.LengthBeats;
            _clip.Definition.SwingPercent = before.SwingPercent;
            _clip.Definition.DrumLanes = before.Clone().DrumLanes;
            _clip.Definition.DrumRows = before.DrumRows;
            ReloadNotes();
        }

        _launcherEditBefore = null;
    }

    /// <summary>Öffnet einen Clip im Editor.</summary>
    public void Open(TrackViewModel track, ClipViewModel clip, ProjectDocument project)
    {
        ClearTrialNotes();
        DetachFromTrack();
        _external = null;
        _launcherSceneIndex = -1;
        _launcherEditBefore = null;
        _track = track;
        _clip = clip;
        _clipIndex = track.IndexOfClip(clip);
        _keyRootPitchClass = project.KeyRootPitchClass;
        _keyIsMinor = project.KeyIsMinor;
        _beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        _project = project;
        _track.ClipsReplaced += OnTrackClipsReplaced;
        ReloadNotes();
        _horizontalOffsetBeats = 0.0;
        CenterOnNotes();
        RaiseClipChanged();
    }

    /// <summary>Schließt den Editor.</summary>
    public void Close()
    {
        StopAudition();
        ClearTrialNotes();
        DetachFromTrack();
        _track = null;
        _external = null;
        _clip = null;
        _clipIndex = -1;
        _launcherSceneIndex = -1;
        _launcherEditBefore = null;
        Notes.Clear();
        RaiseClipChanged();
    }

    /// <summary>Übernimmt die Abspielposition (absolut in Schlägen).</summary>
    public void UpdatePlayhead(double absolutePlayheadBeat, bool isPlaying)
    {
        // Läuft der Clip für sich, zeigt die Linie seine Stelle statt der des Songs.
        double auditionBeat = Audition?.BeatOf(_clip) ?? -1.0;
        isPlaying |= auditionBeat >= 0.0;
        _isPlaying = isPlaying;
        // Launcher-Clip: Position im laufenden Clip (läuft er nicht, keine Abspielmarke).
        double relativeBeat = _clip is null ? -1.0
            : auditionBeat >= 0.0 ? auditionBeat
            : _external is not null ? _external.PlayheadBeat()
            : IsLauncherClip ? (_track is null ? -1.0 : LauncherPlayheadProvider?.Invoke(_track, _launcherSceneIndex) ?? -1.0)
            : absolutePlayheadBeat - _clip.StartBeat;
        double newPlayheadBeat = _clip is not null && relativeBeat >= 0 && relativeBeat <= _clip.LengthBeats ? relativeBeat : -1.0;
        if (Math.Abs(newPlayheadBeat - _playheadBeat) < 1e-6)
        {
            return;
        }

        int previousBar = _playheadBeat < 0 ? -1 : (int)Math.Floor(_playheadBeat / Math.Max(1, _beatsPerBar));
        _playheadBeat = newPlayheadBeat;
        OnPropertyChanged(nameof(PlayheadPixelX));
        int currentBar = newPlayheadBeat < 0 ? -1 : (int)Math.Floor(newPlayheadBeat / Math.Max(1, _beatsPerBar));
        if (currentBar != previousBar && !IsDrumTrack)
        {
            RaiseCurrentChordChanged();
        }
        if (isPlaying && newPlayheadBeat >= 0 && (newPlayheadBeat > _horizontalOffsetBeats + (VisibleBeats * 0.9) || newPlayheadBeat < _horizontalOffsetBeats))
        {
            HorizontalOffsetBeats = newPlayheadBeat - (VisibleBeats * 0.1);
        }
    }

    // ===== Abfragen für die Ansicht =====

    /// <summary>
    /// True, wenn die Zeile hervorgehoben wird: Töne der Tonart, bei Drum-Spuren die belegten Instrumente.
    /// </summary>
    public bool IsInScale(int noteNumber)
        => IsDrumTrack ? NoteLabel(noteNumber) is not null : EditGrid.IsInScale(noteNumber, _keyRootPitchClass, _keyIsMinor);

    /// <summary>True für Drum-Spuren (dann gibt es keine Tonart-Sperre).</summary>
    public bool IsDrumTrack => _external is not null ? _external.IsDrum : _track?.IsDrumTrack == true;

    /// <summary>Beschriftung einer Zeile der Klaviatur: Drum-Name oder null (dann zeigt die Klaviatur die Note).</summary>
    public string? NoteLabel(int noteNumber) => _external is not null ? (_external.IsDrum ? _external.DrumNoteName(noteNumber) : null) : _track?.DrumNoteName(noteNumber);

    /// <summary>Note unter einer Position; die zuletzt gezeichnete gewinnt bei Überlappung.</summary>
    public PianoNoteViewModel? FindNoteAt(double beatPosition, int noteNumber)
    {
        for (int noteIndex = Notes.Count - 1; noteIndex >= 0; noteIndex--)
        {
            PianoNoteViewModel note = Notes[noteIndex];
            if (note.NoteNumber == noteNumber && beatPosition >= note.StartBeat && beatPosition < note.EndBeat)
            {
                return note;
            }
        }

        return null;
    }

    /// <summary>Zeichenhilfe: Note → Zeile (0 = oben im sichtbaren Bereich) als Kommazahl.</summary>
    public double NoteToRowPosition(int noteNumber) => TopNoteNumber - noteNumber;

    /// <summary>Zeichenhilfe: y-Koordinate → Note.</summary>
    public int PixelToNoteNumber(double pixelY) => Math.Clamp((int)Math.Ceiling(TopNoteNumber - (pixelY / _rowHeight) - 1e-9), 0, 127);

    // ===== Auswahl =====

    /// <summary>Wählt nur diese Note aus.</summary>
    public void SelectOnly(PianoNoteViewModel selectedNote)
    {
        foreach (PianoNoteViewModel note in Notes)
        {
            note.IsSelected = ReferenceEquals(note, selectedNote);
        }

        OnPropertyChanged(nameof(HasSelection));
    }

    /// <summary>Schaltet die Auswahl einer Note um (Strg+Klick).</summary>
    public void ToggleSelection(PianoNoteViewModel note)
    {
        note.IsSelected = !note.IsSelected;
        OnPropertyChanged(nameof(HasSelection));
    }

    /// <summary>Hebt die Auswahl auf.</summary>
    public void ClearSelection()
    {
        foreach (PianoNoteViewModel note in Notes)
        {
            note.IsSelected = false;
        }

        OnPropertyChanged(nameof(HasSelection));
    }

    /// <summary>Wählt alle Noten, die ein Rechteck berühren (Auswahlrahmen).</summary>
    public void SelectInRange(double firstBeat, double secondBeat, int firstNoteNumber, int secondNoteNumber, bool addToSelection)
    {
        double rangeStartBeat = Math.Min(firstBeat, secondBeat);
        double rangeEndBeat = Math.Max(firstBeat, secondBeat);
        int lowestNoteNumber = Math.Min(firstNoteNumber, secondNoteNumber);
        int highestNoteNumber = Math.Max(firstNoteNumber, secondNoteNumber);
        foreach (PianoNoteViewModel note in Notes)
        {
            bool isInside = note.NoteNumber >= lowestNoteNumber && note.NoteNumber <= highestNoteNumber
                && note.EndBeat > rangeStartBeat && note.StartBeat < rangeEndBeat;
            note.IsSelected = isInside || (addToSelection && note.IsSelected);
        }

        OnPropertyChanged(nameof(HasSelection));
    }

    // ===== Gesten: Beginn → Vorschau → Abschluss =====

    /// <summary>Beginnt eine Mausgeste; merkt die Ausgangslage aller ausgewählten Noten.</summary>
    public void BeginGesture()
    {
        if (!hasOwner())
        {
            return;
        }

        BeginEditSession();
        _isGestureInProgress = true;
        _gestureOrigins.Clear();
        foreach (PianoNoteViewModel note in Notes.Where(note => note.IsSelected))
        {
            _gestureOrigins[note] = (note.StartBeat, note.LengthBeats, note.NoteNumber);
        }
    }

    /// <summary>Setzt eine neue Note unter dem Mauszeiger (Beginn auf dem Raster, zuletzt verwendete Länge).</summary>
    public PianoNoteViewModel? AddNoteAt(double beatPosition, int noteNumber, bool snapToGrid = true)
    {
        if (_clip is null || !hasOwner())
        {
            return null;
        }

        if (!_isGestureInProgress)
        {
            BeginGesture();
        }

        double startBeat = Math.Max(0.0, snapToGrid ? EditGrid.SnapDown(beatPosition, GridBeats) : beatPosition);
        int targetNoteNumber = IsScaleLockActive ? EditGrid.NearestScaleNote(noteNumber, _keyRootPitchClass, _keyIsMinor) : noteNumber;
        NoteDefinition noteDefinition = new()
        {
            StartBeat = startBeat,
            LengthBeats = Math.Max(MinimumNoteLengthBeats, _lastNoteLengthBeats),
            NoteNumber = Math.Clamp(targetNoteNumber, 0, 127),
            Velocity = DefaultNewNoteVelocity,
        };
        _clip.Definition.Notes.Add(noteDefinition);
        PianoNoteViewModel noteViewModel = new(noteDefinition);
        Notes.Add(noteViewModel);
        SelectOnly(noteViewModel);
        _gestureOrigins.Clear();
        _gestureOrigins[noteViewModel] = (noteViewModel.StartBeat, noteViewModel.LengthBeats, noteViewModel.NoteNumber);
        foreach (PianoNoteViewModel stampNote in AddChordStampNotes(noteDefinition))
        {
            stampNote.IsSelected = true;
            _gestureOrigins[stampNote] = (stampNote.StartBeat, stampNote.LengthBeats, stampNote.NoteNumber);
        }

        RaiseNotesChanged();
        return noteViewModel;
    }

    /// <summary>
    /// Verschiebt die ausgewählten Noten um einen Abstand gegenüber der Ausgangslage.
    /// Mit Raster rastet der zeitliche Abstand ein, sodass Rhythmen erhalten bleiben.
    /// </summary>
    public void DragSelected(double deltaBeats, int deltaNoteNumbers, bool snapToGrid)
    {
        if (_gestureOrigins.Count == 0)
        {
            return;
        }

        double appliedDeltaBeats = snapToGrid ? EditGrid.SnapToNearest(deltaBeats, GridBeats) : deltaBeats;
        double earliestOriginBeat = _gestureOrigins.Values.Min(origin => origin.StartBeat);
        appliedDeltaBeats = Math.Max(appliedDeltaBeats, -earliestOriginBeat);

        foreach ((PianoNoteViewModel note, (double originStartBeat, _, int originNoteNumber)) in _gestureOrigins)
        {
            note.StartBeat = originStartBeat + appliedDeltaBeats;
            note.NoteNumber = IsScaleLockActive
                ? EditGrid.MoveByScaleSteps(originNoteNumber, ScaleStepsForSemitones(originNoteNumber, deltaNoteNumbers), _keyRootPitchClass, _keyIsMinor)
                : originNoteNumber + deltaNoteNumbers;
        }

        RaiseNotesChanged();
    }

    /// <summary>Ändert die Länge der ausgewählten Noten (Ziehen am rechten Rand). Das Ende rastet ein.</summary>
    public void ResizeSelected(double deltaBeats, bool snapToGrid)
    {
        foreach ((PianoNoteViewModel note, (double originStartBeat, double originLengthBeats, _)) in _gestureOrigins)
        {
            double requestedEndBeat = originStartBeat + originLengthBeats + deltaBeats;
            double snappedEndBeat = snapToGrid ? EditGrid.SnapToNearest(requestedEndBeat, GridBeats) : requestedEndBeat;
            double minimumLength = snapToGrid ? Math.Min(GridBeats, originLengthBeats) : MinimumNoteLengthBeats;
            note.LengthBeats = Math.Max(Math.Max(MinimumNoteLengthBeats, minimumLength), snappedEndBeat - originStartBeat);
        }

        if (_gestureOrigins.Count > 0)
        {
            _lastNoteLengthBeats = _gestureOrigins.Keys.First().LengthBeats;
        }

        RaiseNotesChanged();
    }

    /// <summary>Setzt die Anschlagstärke einer Note (Anschlag-Spur).</summary>
    public void SetVelocity(PianoNoteViewModel note, double velocity)
    {
        if (!_isGestureInProgress)
        {
            BeginGesture();
        }

        note.Velocity = velocity;
        RaiseNotesChanged();
    }

    /// <summary>
    /// Setzt einen Schlag (Drum-Editor) innerhalb einer Geste: feste Position und Länge, ohne Akkord-Stempel und ohne
    /// die Auswahl zu ändern.
    /// </summary>
    public PianoNoteViewModel? AddHitDuringGesture(double startBeat, double lengthBeats, int noteNumber, double velocity)
    {
        if (_clip is null || !hasOwner())
        {
            return null;
        }

        if (!_isGestureInProgress)
        {
            BeginGesture();
        }

        NoteDefinition noteDefinition = new()
        {
            StartBeat = Math.Max(0.0, startBeat),
            LengthBeats = Math.Max(MinimumNoteLengthBeats / 4.0, lengthBeats),
            NoteNumber = Math.Clamp(noteNumber, 0, 127),
            Velocity = Math.Clamp(velocity, 0.01, 1.0),
        };
        _clip.Definition.Notes.Add(noteDefinition);
        PianoNoteViewModel noteViewModel = new(noteDefinition);
        Notes.Add(noteViewModel);
        absorbDrumLanes();
        RaiseNotesChanged();
        return noteViewModel;
    }

    /// <summary>Entfernt eine Note innerhalb einer laufenden Geste (Malen im Drum-Editor).</summary>
    public void RemoveNoteDuringGesture(PianoNoteViewModel note)
    {
        if (_clip is null || !hasOwner())
        {
            return;
        }

        if (!_isGestureInProgress)
        {
            BeginGesture();
        }

        RemoveNote(note);
        absorbDrumLanes();
        RaiseNotesChanged();
    }

    /// <summary>Meldet eine Änderung an Noten innerhalb einer Geste (Werte im Drum-Editor).</summary>
    public void NotifyNotesEditedDuringGesture()
    {
        if (!_isGestureInProgress)
        {
            BeginGesture();
        }

        absorbDrumLanes();
        RaiseNotesChanged();
    }

    /// <summary>
    /// True während einer Bearbeitung, die bei Drum-Spuren mit eigener Länge nur im bearbeiteten Durchlauf gilt. Endet mit
    /// der Bearbeitung.
    /// </summary>
    public bool EditsOnlyThisPass { get; set; }

    /// <summary>
    /// Ändert Drum-Spuren (Länge, Ausnahmen) als eigener Rückgängig-Schritt. Schläge, die bleiben, behalten ihr Objekt und
    /// ihre Auswahl.
    /// </summary>
    public void EditDrumLanes(Action<MidiClipDefinition> change, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (_clip is null || !hasOwner())
        {
            return;
        }

        BeginEditSession();
        double lengthBefore = _clip.LengthBeats;
        change(_clip.Definition);
        double lengthAfter = _clip.Definition.LengthBeats;
        // Über die Anzeige setzen, damit auch das Arrangement die neue Länge erfährt.
        _clip.Definition.LengthBeats = lengthBefore;
        _clip.LengthBeats = lengthAfter;
        SyncNotes();
        CompleteEdit(descriptionKey);
    }

    /// <summary>Gleicht die Anzeige mit den Noten des Clips ab, ohne vorhandene Einträge zu ersetzen.</summary>
    public void SyncNotes()
    {
        if (_clip is null)
        {
            return;
        }

        HashSet<NoteDefinition> missing = [.. _clip.Definition.Notes];
        for (int noteIndex = Notes.Count - 1; noteIndex >= 0; noteIndex--)
        {
            if (!missing.Remove(Notes[noteIndex].Definition))
            {
                Notes.RemoveAt(noteIndex);
            }
        }

        foreach (NoteDefinition definition in _clip.Definition.Notes)
        {
            if (missing.Contains(definition))
            {
                Notes.Add(new PianoNoteViewModel(definition));
            }
        }

        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(ClipLengthBeats));
        RaiseHorizontalViewportChanged();
        RaiseNotesChanged();
    }

    /// <summary>Ersetzt Noten in einem Schritt als eigener Rückgängig-Schritt (Vorlagen, Variation, Fill im Drum-Editor).</summary>
    /// <param name="change">Änderung am Clip.</param>
    /// <param name="descriptionKey">Name des Rückgängig-Schritts.</param>
    /// <param name="onlyThisPass">Drum-Spuren mit eigener Länge: Die Änderung gilt nur im bearbeiteten Durchlauf.</param>
    public void ApplyBulkEdit(Action<MidiClipDefinition> change, string descriptionKey, bool onlyThisPass = false)
    {
        if (_clip is null || !hasOwner())
        {
            return;
        }

        BeginEditSession();
        EditsOnlyThisPass = onlyThisPass;
        change(_clip.Definition);
        ReloadNotes();
        CompleteEdit(descriptionKey);
    }

    /// <summary>Spielt den Klang der Spur sofort an (Vorhören im Drum-Editor, mehrere gleichzeitig möglich).</summary>
    public void SendLiveNote(bool isNoteOn, int noteNumber, double velocity) => sendLiveNote(isNoteOn, noteNumber, velocity);

    /// <summary>Wählt die Rasterweite (Drum-Editor stellt beim Öffnen 1/16 ein).</summary>
    public void SelectGridDivision(double lengthBeats)
    {
        if (GridDivisions.FirstOrDefault(division => Math.Abs(division.LengthBeats - lengthBeats) < 1e-9) is { } division)
        {
            SelectedGridDivision = division;
        }
    }

    /// <summary>Löscht eine einzelne Note (Rechtsklick).</summary>
    public void DeleteNote(PianoNoteViewModel note)
    {
        if (_clip is null || !hasOwner())
        {
            return;
        }

        BeginEditSession();
        RemoveNote(note);
        CompleteEdit("Edit_DeleteNotes");
    }

    /// <summary>Schließt eine Geste ab: Clip wird bei Bedarf verlängert, Wiedergabe aktualisiert, Rückgängig eingetragen.</summary>
    public void CompleteGesture(string descriptionKey)
    {
        if (!_isGestureInProgress)
        {
            return;
        }

        _isGestureInProgress = false;
        _gestureOrigins.Clear();
        CompleteEdit(descriptionKey);
    }

    /// <summary>Bricht eine Geste ab (Esc) und stellt den Zustand davor wieder her.</summary>
    public void CancelGesture()
    {
        if (!_isGestureInProgress)
        {
            return;
        }

        _isGestureInProgress = false;
        EditsOnlyThisPass = false;
        _gestureOrigins.Clear();
        CancelEditSession();
    }

    // ===== Vorhören =====

    /// <summary>Spielt eine Note zum Vorhören an (beim Klicken und Ziehen).</summary>
    public void StartAudition(int noteNumber, double velocity = DefaultNewNoteVelocity)
    {
        if (_auditionedNoteNumber == noteNumber)
        {
            return;
        }

        StopAudition();
        sendLiveNote(true, noteNumber, velocity);
        _auditionedNoteNumber = noteNumber;
    }

    /// <summary>Beendet das Vorhören.</summary>
    public void StopAudition()
    {
        if (_auditionedNoteNumber is int auditionedNoteNumber)
        {
            sendLiveNote(false, auditionedNoteNumber, 0.0);
            _auditionedNoteNumber = null;
        }
    }

    // ===== Zoom und Scrollen =====

    /// <summary>Zoomt horizontal um einen Punkt, der an seiner Stelle bleibt.</summary>
    public void ZoomHorizontallyAround(double anchorPixelX, double zoomFactor)
    {
        double anchorBeat = TimelineMath.PixelToBeat(anchorPixelX, _horizontalOffsetBeats, _pixelsPerBeat);
        PixelsPerBeat = _pixelsPerBeat * zoomFactor;
        HorizontalOffsetBeats = anchorBeat - (anchorPixelX / _pixelsPerBeat);
    }

    /// <summary>Zoomt vertikal (Zeilenhöhe) um einen Punkt.</summary>
    public void ZoomVerticallyAround(double anchorPixelY, double zoomFactor)
    {
        double anchorRow = _verticalScrollRows + (anchorPixelY / _rowHeight);
        RowHeight = _rowHeight * zoomFactor;
        VerticalScrollRows = anchorRow - (anchorPixelY / _rowHeight);
    }

    /// <summary>Scrollt vertikal um Zeilen (positiv = tiefer).</summary>
    public void ScrollRows(double rowDelta) => VerticalScrollRows = _verticalScrollRows + rowDelta;

    /// <summary>Scrollt horizontal um einen Anteil der sichtbaren Breite.</summary>
    public void ScrollByViewportFraction(double viewportFraction)
        => HorizontalOffsetBeats = _horizontalOffsetBeats + (VisibleBeats * viewportFraction);

    // ===== intern =====

    private void CompleteEdit(string descriptionKey)
    {
        if (_clip is null || !hasOwner())
        {
            return;
        }

        absorbDrumLanes();
        EditsOnlyThisPass = false;
        ExtendClipToFitNotes();
        if (_clip.Definition.DrumLanes is { } drumLanes && drumLanes.Exists(lane => Math.Abs(lane.ComposedClipLengthBeats - _clip.LengthBeats) > 1e-9))
        {
            // Der Clip ist gewachsen: Kurze Drum-Spuren füllen den neuen Teil.
            DrumLanes.Settle(_clip.Definition);
            SyncNotes();
        }

        _clip.RefreshNotes();
        CommitEditSession(descriptionKey);
        RaiseNotesChanged();
    }

    // Drum-Spuren mit eigener Länge: Die Änderung wandert ins Muster, die Wiederholungen folgen sofort.
    private void absorbDrumLanes()
    {
        if (_clip?.Definition.DrumLanes is not null && DrumLanes.Absorb(_clip.Definition, Math.Max(1.0 / 64.0, GridBeats), EditsOnlyThisPass))
        {
            SyncNotes();
        }
    }

    private void ExtendClipToFitNotes()
    {
        // Ein fremder Clip (Loop im Spielplatz) behält seine Länge; der Besitzer kürzt überstehende Noten.
        if (_clip is null || Notes.Count == 0 || IsExternalClip)
        {
            return;
        }

        double latestNoteEndBeat = Notes.Max(note => note.EndBeat);
        if (latestNoteEndBeat > _clip.LengthBeats + 1e-9)
        {
            _clip.LengthBeats = EditGrid.SnapUp(latestNoteEndBeat, _beatsPerBar);
            OnPropertyChanged(nameof(ClipLengthBeats));
            RaiseHorizontalViewportChanged();
        }
    }

    private void DeleteSelectedNotes()
    {
        if (!hasOwner() || !HasSelection)
        {
            return;
        }

        BeginEditSession();
        foreach (PianoNoteViewModel selectedNote in Notes.Where(note => note.IsSelected).ToList())
        {
            RemoveNote(selectedNote);
        }

        CompleteEdit("Edit_DeleteNotes");
    }

    private void RemoveNote(PianoNoteViewModel note)
    {
        _clip?.Definition.Notes.Remove(note.Definition);
        Notes.Remove(note);
        OnPropertyChanged(nameof(HasSelection));
    }

    private void SelectAllNotes()
    {
        foreach (PianoNoteViewModel note in Notes)
        {
            note.IsSelected = true;
        }

        OnPropertyChanged(nameof(HasSelection));
    }

    private IEnumerable<PianoNoteViewModel> SelectedOrAllNotes()
        => HasSelection ? Notes.Where(note => note.IsSelected) : Notes;

    private void QuantizeNotes()
    {
        if (!hasOwner() || Notes.Count == 0)
        {
            return;
        }

        BeginEditSession();
        foreach (PianoNoteViewModel note in SelectedOrAllNotes())
        {
            note.StartBeat = Math.Max(0.0, EditGrid.SnapToNearest(note.StartBeat, GridBeats));
        }

        CompleteEdit("Edit_Quantize");
    }

    private void TransposeNotes(int semitones)
    {
        if (!hasOwner() || Notes.Count == 0)
        {
            return;
        }

        BeginEditSession();
        bool isOctaveStep = Math.Abs(semitones) == 12;
        foreach (PianoNoteViewModel note in SelectedOrAllNotes())
        {
            note.NoteNumber = IsScaleLockActive && !isOctaveStep
                ? EditGrid.MoveByScaleSteps(note.NoteNumber, Math.Sign(semitones), _keyRootPitchClass, _keyIsMinor)
                : note.NoteNumber + semitones;
        }

        CompleteEdit("Edit_Transpose");
    }

    private void DuplicateSelectedNotes()
    {
        if (_clip is null || !hasOwner() || !HasSelection)
        {
            return;
        }

        List<PianoNoteViewModel> selectedNotes = [.. Notes.Where(note => note.IsSelected)];
        double selectionStartBeat = selectedNotes.Min(note => note.StartBeat);
        double selectionEndBeat = selectedNotes.Max(note => note.EndBeat);
        double offsetBeats = Math.Max(GridBeats, EditGrid.SnapUp(selectionEndBeat - selectionStartBeat, GridBeats));

        BeginEditSession();
        ClearSelection();
        foreach (PianoNoteViewModel sourceNote in selectedNotes)
        {
            NoteDefinition duplicateDefinition = sourceNote.Definition.Clone();
            duplicateDefinition.StartBeat += offsetBeats;
            _clip.Definition.Notes.Add(duplicateDefinition);
            Notes.Add(new PianoNoteViewModel(duplicateDefinition) { IsSelected = true });
        }

        OnPropertyChanged(nameof(HasSelection));
        CompleteEdit("Edit_DuplicateNotes");
    }

    private int ScaleStepsForSemitones(int originNoteNumber, int deltaNoteNumbers)
    {
        // Mauszeiger-Abstand in Halbtönen → Anzahl Tonleiterstufen bis zur Zielnote.
        int targetNoteNumber = Math.Clamp(originNoteNumber + deltaNoteNumbers, 0, 127);
        int nearestTarget = EditGrid.NearestScaleNote(targetNoteNumber, _keyRootPitchClass, _keyIsMinor);
        int nearestOrigin = EditGrid.NearestScaleNote(originNoteNumber, _keyRootPitchClass, _keyIsMinor);
        int lowerNote = Math.Min(nearestOrigin, nearestTarget);
        int upperNote = Math.Max(nearestOrigin, nearestTarget);
        int scaleStepCount = 0;
        for (int noteNumber = lowerNote + 1; noteNumber <= upperNote; noteNumber++)
        {
            if (EditGrid.IsInScale(noteNumber, _keyRootPitchClass, _keyIsMinor))
            {
                scaleStepCount++;
            }
        }

        return nearestTarget >= nearestOrigin ? scaleStepCount : -scaleStepCount;
    }

    /// <summary>Die Noten des Clips wurden von außen neu gerechnet (AF Rondo): neu anzeigen.</summary>
    public void RefreshNotes() => ReloadNotes();

    private void ReloadNotes()
    {
        Notes.Clear();
        if (_clip is null)
        {
            return;
        }

        foreach (NoteDefinition noteDefinition in _clip.Definition.Notes)
        {
            Notes.Add(new PianoNoteViewModel(noteDefinition));
        }

        RaiseNotesChanged();
    }

    private void CenterOnNotes()
    {
        double defaultCenter = IsDrumTrack ? 44.0 : 60.0;
        double centerNoteNumber = Notes.Count > 0 ? (Notes.Min(note => note.NoteNumber) + Notes.Max(note => note.NoteNumber)) / 2.0 : defaultCenter;
        VerticalScrollRows = (NoteCount - 1) - centerNoteNumber - (VisibleRowCount / 2.0);
    }

    private void ZoomToFit()
    {
        PixelsPerBeat = _viewportWidthPixels / Math.Max(1.0, ClipLengthBeats);
        HorizontalOffsetBeats = 0.0;
    }

    private void OnTrackClipsReplaced(object? sender, EventArgs eventArguments)
    {
        // Launcher-Clips gehören nicht zu den Arrangement-Clips (eigene Benachrichtigung über ReloadLauncherClip).
        if (IsLauncherClip)
        {
            return;
        }

        // Nach Rückgängig/Wiederholen gehört der Clip zu neuen Objekten: über seine Position wiederfinden.
        if (_track is not null && _clipIndex >= 0 && _clipIndex < _track.Clips.Count)
        {
            _clip = _track.Clips[_clipIndex];
            ReloadNotes();
            RaiseClipChanged();
        }
        else
        {
            Close();
        }
    }

    private void DetachFromTrack()
    {
        if (_track is not null)
        {
            _track.ClipsReplaced -= OnTrackClipsReplaced;
        }
    }

    private void RaiseNotesChanged()
    {
        NotesChanged?.Invoke(this, EventArgs.Empty);
        RefreshHelpers();
    }

    /// <summary>Name oder Farbe einer Spur geändert: Titel und Farbe neu, wenn es die offene Spur ist.</summary>
    public void NotifyTrackAppearanceChanged(TrackViewModel track)
    {
        if (ReferenceEquals(track, _track))
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(ColorResourceKey));
        }
    }

    private void RaiseClipChanged()
    {
        OnPropertyChanged(nameof(Track));
        OnPropertyChanged(nameof(Clip));
        OnPropertyChanged(nameof(HasClip));
        _humanizeCommand?.NotifyCanExecuteChanged();
        RaiseLoopChanged();
        _suggestProgressionCommand?.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsLauncherClip));
        OnPropertyChanged(nameof(LauncherCaption));
        OnPropertyChanged(nameof(ColorResourceKey));
        OnPropertyChanged(nameof(IsDrumTrack));
        OnPropertyChanged(nameof(ClipLengthBeats));
        OnPropertyChanged(nameof(BeatsPerBar));
        OnPropertyChanged(nameof(HasSelection));
        RaiseHorizontalViewportChanged();
        RaiseVerticalViewportChanged();
    }

    private void RaiseHorizontalViewportChanged()
    {
        OnPropertyChanged(nameof(VisibleBeats));
        OnPropertyChanged(nameof(TimelineLengthBeats));
        OnPropertyChanged(nameof(HorizontalScrollMaximumBeats));
        OnPropertyChanged(nameof(PlayheadPixelX));
        if (_horizontalOffsetBeats > HorizontalScrollMaximumBeats)
        {
            HorizontalOffsetBeats = HorizontalScrollMaximumBeats;
        }
    }

    private void RaiseVerticalViewportChanged()
    {
        OnPropertyChanged(nameof(VisibleRowCount));
        OnPropertyChanged(nameof(VerticalScrollMaximumRows));
        OnPropertyChanged(nameof(TopNoteNumber));
        if (_verticalScrollRows > VerticalScrollMaximumRows)
        {
            VerticalScrollRows = VerticalScrollMaximumRows;
        }
    }
}
