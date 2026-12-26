using System.Collections.ObjectModel;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Rondo;

/// <summary>Was das Rondo-Fenster vom Hauptprogramm braucht.</summary>
/// <param name="Localization">Texte.</param>
/// <param name="Conductor">Rechnet die Noten.</param>
/// <param name="Project">Offenes Projekt.</param>
/// <param name="Engine">Wiedergabe.</param>
/// <param name="Launcher">Clip-Launcher (für Clips in dessen Plätzen).</param>
/// <param name="TogglePlayback">Start und Stopp.</param>
/// <param name="ReportStatus">Statuszeile.</param>
/// <param name="ParameterMenu">Menü „Automation und LFO“ eines Spurziels.</param>
/// <param name="MarkChanged">Projekt als geändert markieren.</param>
public sealed record RondoServices(
    ILocalizationService Localization,
    RondoConductor Conductor,
    Func<ProjectDocument> Project,
    Func<PlaybackEngine?> Engine,
    Func<ClipLauncherViewModel> Launcher,
    IRelayCommand TogglePlayback,
    Action<string> ReportStatus,
    Func<TrackViewModel, string, IReadOnlyList<MenuEntryViewModel>> ParameterMenu,
    Action MarkChanged);

/// <summary>
/// Fenster von AF Rondo: zeigt und bearbeitet das Muster eines Clips – Ringe, vier große Regler, Variationen mit
/// Stammbaum, Regeln, Vorschau. Jede Änderung klingt sofort; zusammengehörige Bewegungen ergeben einen Rückgängig-Schritt.
/// </summary>
public sealed partial class RondoViewModel : ObservableObject, IDisposable
{
    private const int VariationCount = 6;
    private const int SettleMilliseconds = 450;
    private const double AdoptionLeadSeconds = 0.045;
    private const double CatchBars = 4.0;
    private const double HistoryBeats = 64.0;
    private const double PositionJitterBeats = 0.5;
    private const int ChordsPerPage = 6;

    private static readonly int[] s_newDrumNotes = [36, 38, 42, 46, 39, 37, 45, 50, 56, 70];
    private static readonly double[] s_stepChances = [1.0, 0.75, 0.5, 0.25];
    private static readonly string[] s_motionFavorites = ["cutoff", "brightness", "resonance", "light"];
    private static readonly RondoPresetKind[] s_melodicKinds = [RondoPresetKind.Melody, RondoPresetKind.Bass, RondoPresetKind.Chords];

    private readonly RondoServices _services;
    private readonly List<(double Beat, NoteDefinition Note)> _playedNotes = [];
    private TrackViewModel? _track;
    private int _clipIndex = -1;
    private int _sceneIndex = -1;
    private MidiClipDefinition? _clip;
    private MidiClipDefinition? _launcherClipBefore;
    private string _pendingEditKey = string.Empty;
    private long _settleTime;
    private bool _isGestureHeld;
    private RondoPattern? _pendingVariation;
    private double _adoptAtBeat;
    private int _variationSeed;
    private List<RondoNote> _composedNotes = [];
    private RondoContext _context = new();
    private double _lastClipBeat = double.NaN;
    private double _playedBeats;
    private int _lastBar = int.MinValue;
    private int _chordPage;
    private bool _isRefreshingView;

    /// <summary>Erzeugt das Fenster-Modell.</summary>
    public RondoViewModel(RondoServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        ToggleUnrollCommand = new RelayCommand(() => IsUnrolled = !IsUnrolled);
        NewVariationsCommand = new RelayCommand(createVariations, () => HasClip);
        AddRuleCommand = new RelayCommand(addRule, () => HasClip && Pattern.Rules.Count < RondoPattern.MaximumRuleCount);
        CatchCommand = new RelayCommand(catchLastBars, () => HasClip);
        ConvertToNotesCommand = new RelayCommand(convertToNotes, () => HasClip);
        AddChordCommand = new RelayCommand(() => edit(pattern => pattern.Progression.Add(1), "Edit_RondoChords"), () => HasClip && UsesOwnChords && Pattern.Progression.Count < 16);
        OctaveDownCommand = new RelayCommand(() => shiftOctave(-1), () => HasClip && !IsDrums && Pattern.CenterNote > 24);
        OctaveUpCommand = new RelayCommand(() => shiftOctave(1), () => HasClip && !IsDrums && Pattern.CenterNote < 96);
        AddDrumRingCommand = new RelayCommand(addDrumRing, () => HasClip && IsDrums && Pattern.Rings.Count < RondoPattern.MaximumRingCount);
        Macros = [.. Enum.GetValues<RondoMacro>().Select(macro => new RondoMacroViewModel(this, macro))];
        Variations = [.. Enumerable.Range(1, VariationCount).Select(number => new RondoVariationViewModel(this, number))];
        _services.Conductor.ClipComposed += onClipComposed;
        _services.Localization.CultureChanged += onCultureChanged;
    }

    /// <summary>Bühne (Zeichner).</summary>
    public RondoStageRenderer Stage { get; } = new();

    /// <summary>Vorschau (Zeichner).</summary>
    public RondoPreviewRenderer Preview { get; } = new();

    /// <summary>Ein anderer Clip steht im Fenster, oder das Muster hat sich geändert: Bühne neu zeichnen.</summary>
    public event EventHandler? StageChanged;

    /// <summary>Clip, der gerade im Fenster steht; null = keiner.</summary>
    public MidiClipDefinition? Clip => _clip;

    /// <summary>Spur des Clips.</summary>
    public TrackViewModel? Track => _track;

    /// <summary>Ein Clip steht im Fenster.</summary>
    public bool HasClip => _clip?.Rondo is not null;

    /// <summary>Kein Clip – das Fenster zeigt, wie es losgeht.</summary>
    public bool HasNoClip => !HasClip;

    /// <summary>Der Clip liegt im Clip-Launcher.</summary>
    public bool IsLauncherClip => _sceneIndex >= 0;

    /// <summary>Muster des Clips (leer, solange kein Clip da ist).</summary>
    public RondoPattern Pattern => _clip?.Rondo?.Pattern ?? s_emptyPattern;

    private static readonly RondoPattern s_emptyPattern = new();

    /// <summary>Name der Spur.</summary>
    public string TrackName => _track?.Name ?? string.Empty;

    /// <summary>Name des Clips, im Launcher mit Szene.</summary>
    public string ClipName => _clip is null ? string.Empty : IsLauncherClip ? _services.Launcher().SceneName(_sceneIndex) + " · " + _clip.Name : _clip.Name;

    /// <summary>Farbe der Spur.</summary>
    public string TrackColorKey => _track?.ColorResourceKey ?? "Brush.Accent";

    /// <summary>Schlagzeug-Muster: Jeder Ring ist ein Klang.</summary>
    public bool IsDrums => Pattern.IsDrums;

    /// <summary>Melodisches Muster.</summary>
    public bool IsMelodic => HasClip && !IsDrums;

    /// <summary>Ringe, von außen nach innen.</summary>
    public ObservableCollection<RondoRingViewModel> Rings { get; } = [];

    /// <summary>Die vier großen Regler.</summary>
    public IReadOnlyList<RondoMacroViewModel> Macros { get; }

    /// <summary>Sechs Vorschläge.</summary>
    public IReadOnlyList<RondoVariationViewModel> Variations { get; }

    /// <summary>Gemerkte Stände.</summary>
    public ObservableCollection<RondoTreeNodeViewModel> TreeNodes { get; } = [];

    /// <summary>Breite des Stammbaums in Pixeln.</summary>
    public double TreeWidth { get; private set; } = 40.0;

    /// <summary>Höhe des Stammbaums in Pixeln.</summary>
    public double TreeHeight { get; private set; } = 40.0;

    /// <summary>Regeln.</summary>
    public ObservableCollection<RondoRuleViewModel> Rules { get; } = [];

    /// <summary>Akkorde: die der eigenen Folge, sonst die Takte des Songs unter dem Clip.</summary>
    public ObservableCollection<RondoChordViewModel> Chords { get; } = [];

    /// <summary>Klangregler des Instruments, die der Ring „Bewegung“ führen kann.</summary>
    public ObservableCollection<RondoMotionTargetViewModel> MotionTargets { get; } = [];

    /// <summary>Ringe ab- und aufwickeln.</summary>
    public IRelayCommand ToggleUnrollCommand { get; }

    /// <summary>Neue Vorschläge.</summary>
    public IRelayCommand NewVariationsCommand { get; }

    /// <summary>Regel hinzufügen.</summary>
    public IRelayCommand AddRuleCommand { get; }

    /// <summary>Die letzten vier gespielten Takte als Noten-Clip in die Spur legen.</summary>
    public IRelayCommand CatchCommand { get; }

    /// <summary>Den Rondo-Clip in einen normalen Noten-Clip umwandeln.</summary>
    public IRelayCommand ConvertToNotesCommand { get; }

    /// <summary>Akkord an die eigene Folge anhängen.</summary>
    public IRelayCommand AddChordCommand { get; }

    /// <summary>Lage eine Oktave tiefer.</summary>
    public IRelayCommand OctaveDownCommand { get; }

    /// <summary>Lage eine Oktave höher.</summary>
    public IRelayCommand OctaveUpCommand { get; }

    /// <summary>Weiterer Schlagzeug-Klang.</summary>
    public IRelayCommand AddDrumRingCommand { get; }

    /// <summary>Start und Stopp des Songs.</summary>
    public IRelayCommand TogglePlaybackCommand => _services.TogglePlayback;

    /// <summary>Die Ringe sind zu Zeilen abgewickelt.</summary>
    public bool IsUnrolled
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                Stage.IsUnrolled = value;
                OnPropertyChanged(nameof(UnrollText));
                StageChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Beschriftung der Schaltfläche „Abwickeln“ bzw. „Aufwickeln“.</summary>
    public string UnrollText => text(IsUnrolled ? "Rondo_Roll" : "Rondo_Unroll");

    /// <summary>Abstand neuer Variationen: 0 ähnlich … 1 wild.</summary>
    public double VariationDistance
    {
        get;
        set
        {
            if (SetProperty(ref field, Math.Clamp(value, 0.0, 1.0)))
            {
                createVariations();
            }
        }
    } = 0.3;

    /// <summary>Werksmuster nach Art.</summary>
    public IReadOnlyList<MenuEntryViewModel> PresetMenu
    {
        get
        {
            bool isDrumTrack = _track?.IsDrumTrack == true;
            if (isDrumTrack)
            {
                return [.. RondoPresets.All.Where(preset => preset.Kind == RondoPresetKind.Drums).Select(presetEntry)];
            }

            return [.. s_melodicKinds.Select(kind => MenuEntryViewModel.Submenu(
                text("Rondo_PresetKind_" + kind), [.. RondoPresets.All.Where(preset => preset.Kind == kind).Select(presetEntry)]))];

            MenuEntryViewModel presetEntry(RondoPreset preset) => MenuEntryViewModel.Item(text("Rondo_Preset_" + preset.Identifier), new RelayCommand(() => LoadPreset(preset)));
        }
    }

    /// <summary>Anzahl gleichzeitiger Töne als Text.</summary>
    public string VoicesText => format("Rondo_Voices", Pattern.VoiceCount);

    /// <summary>Auswahl der gleichzeitigen Töne.</summary>
    public IReadOnlyList<MenuEntryViewModel> VoicesMenu => [.. Enumerable.Range(1, 4).Select(count => MenuEntryViewModel.Item(
        format("Rondo_Voices", count), new RelayCommand(() => edit(pattern => pattern.VoiceCount = count, "Edit_RondoVoices")), Pattern.VoiceCount == count))];

    /// <summary>Tonvorrat als Text.</summary>
    public string ToneSourceText => text("Rondo_Tones_" + Pattern.ToneSource);

    /// <summary>Auswahl des Tonvorrats.</summary>
    public IReadOnlyList<MenuEntryViewModel> ToneSourceMenu => [.. Enum.GetValues<RondoToneSource>().Select(source => MenuEntryViewModel.Item(
        text("Rondo_Tones_" + source), new RelayCommand(() => edit(pattern => pattern.ToneSource = source, "Edit_RondoTones")), Pattern.ToneSource == source))];

    /// <summary>Lage („um C4“).</summary>
    public string OctaveText => EditGrid.NoteName(Pattern.CenterNote, _services.Localization.CurrentCulture);

    /// <summary>Akkorde kommen aus der eigenen Folge statt aus dem Song.</summary>
    public bool UsesOwnChords
    {
        get => Pattern.HarmonySource == RondoHarmonySource.Own;
        set
        {
            if (value != UsesOwnChords)
            {
                edit(
                    pattern =>
                    {
                        pattern.HarmonySource = value ? RondoHarmonySource.Own : RondoHarmonySource.Song;
                        if (value && pattern.Progression.Count == 0)
                        {
                            pattern.Progression = suggestedProgression();
                        }
                    },
                    "Edit_RondoChords");
            }
        }
    }

    /// <summary>Akkorde kommen aus dem Song.</summary>
    public bool UsesSongChords
    {
        get => !UsesOwnChords;
        set
        {
            if (value)
            {
                UsesOwnChords = false;
            }
        }
    }

    /// <summary>Gehaltene Tasten dieser Spur spielen das Muster.</summary>
    public bool IsPlayedLive
    {
        get => _track?.Runtime.Definition.LiveRondo is not null;
        set
        {
            if (_track is not TrackViewModel track || value == IsPlayedLive || !HasClip)
            {
                return;
            }

            track.Runtime.Definition.LiveRondo = value ? Pattern.Clone() : null;
            _services.Engine()?.RefreshLiveRondo(track.Runtime);
            _services.MarkChanged();
            OnPropertyChanged();
        }
    }

    /// <summary>Stärke der Bewegung 0 … 1.</summary>
    public double MotionDepth
    {
        get => Pattern.MotionDepth;
        set
        {
            if (Math.Abs(value - Pattern.MotionDepth) > 1e-6 && !_isRefreshingView)
            {
                changeLive(pattern => pattern.MotionDepth = Math.Clamp(value, 0.0, 1.0), "Edit_RondoMotion");
                OnPropertyChanged(nameof(MotionDepthText));
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Stärke der Bewegung als Text.</summary>
    public string MotionDepthText => percent(Pattern.MotionDepth);

    /// <summary>Es gibt Klangregler zum Bewegen.</summary>
    public bool HasMotionTargets => IsMelodic && MotionTargets.Count > 0;

    /// <summary>Hinweis nach dem Einfangen; leer = keiner.</summary>
    public string CatchHint
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Öffnet einen Rondo-Clip des Arrangements.</summary>
    public void Open(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        CommitPendingEdit();
        attach(clip.Track, clip.Definition, clip.Track.IndexOfClip(clip), sceneIndex: -1);
    }

    /// <summary>Öffnet einen Rondo-Clip des Clip-Launchers.</summary>
    public void OpenLauncherClip(TrackViewModel track, int sceneIndex)
    {
        ArgumentNullException.ThrowIfNull(track);
        CommitPendingEdit();
        attach(track, slotClip(track, sceneIndex), clipIndex: -1, sceneIndex);
    }

    /// <summary>Nimmt den Clip aus dem Fenster.</summary>
    public void Close()
    {
        CommitPendingEdit();
        attach(null, null, -1, -1);
    }

    /// <summary>Der Clip-Launcher hat Plätze zurückgesetzt (Rückgängig) oder umgebaut: Clip neu suchen.</summary>
    public void RefreshLauncherClip()
    {
        if (IsLauncherClip && _track is not null)
        {
            _launcherClipBefore = null;
            _pendingEditKey = string.Empty;
            attach(_track, slotClip(_track, _sceneIndex), -1, _sceneIndex);
        }
    }

    /// <summary>Clips oder Spuren wurden geändert: prüfen, ob der gezeigte Clip noch da ist, und Namen auffrischen.</summary>
    public void RefreshClip()
    {
        if (_clip is null || _track is null || IsLauncherClip)
        {
            return;
        }

        int index = _track.Runtime.Definition.Clips.IndexOf(_clip);
        if (index < 0 || !_clip.IsRondo)
        {
            attach(null, null, -1, -1);
            return;
        }

        _clipIndex = index;
        OnPropertyChanged(nameof(ClipName));
        OnPropertyChanged(nameof(TrackName));
        OnPropertyChanged(nameof(TrackColorKey));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        attach(null, null, -1, -1);
        _services.Conductor.ClipComposed -= onClipComposed;
        _services.Localization.CultureChanged -= onCultureChanged;
    }

    /// <summary>
    /// Einmal je Bild: Abspielstelle, Funken, Übernahme einer gewählten Variation am Taktanfang. True, wenn neu
    /// gezeichnet werden muss.
    /// </summary>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    /// <param name="reducesMotion">Weniger Bewegung (Einstellung des Programms).</param>
    public bool Tick(double elapsedSeconds, bool reducesMotion)
    {
        if (_pendingEditKey.Length > 0 && !_isGestureHeld && global::AF.Mixer.ViewModels.Film.FilmClock.Now >= _settleTime)
        {
            CommitPendingEdit();
        }

        bool wasMoving = Stage.IsMoving;
        double clipBeat = currentClipBeat(out double absoluteBeat);
        followPlayback(clipBeat, absoluteBeat);
        adoptPendingVariation(clipBeat, absoluteBeat);
        Stage.IsCalm = reducesMotion;
        Preview.IsLooping = _clip is not null && (IsLauncherClip || isLoopOverClip(_clip));
        Stage.Advance(elapsedSeconds, double.IsNaN(clipBeat) ? double.NaN : clipBeat + Pattern.PhaseBeats);
        ClipBeat = clipBeat;
        foreach (RondoMacroViewModel macro in Macros)
        {
            macro.Follow(double.IsNaN(clipBeat) || _context.AutomatedMacro is null ? double.NaN : _context.AutomatedMacro(macro.Macro, _context.ClipStartBeat + clipBeat));
        }

        foreach (RondoRuleViewModel rule in Rules)
        {
            rule.Cool(elapsedSeconds);
        }

        return Stage.IsMoving || wasMoving;
    }

    /// <summary>Abspielstelle im Clip; NaN = steht oder außerhalb.</summary>
    public double ClipBeat { get; private set; } = double.NaN;

    /// <summary>Lädt ein Werksmuster als neuen Stand; Regeln, Akkorde und Lage bleiben.</summary>
    public void LoadPreset(RondoPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        edit(content =>
        {
            RondoPattern current = content.Pattern;
            RondoPattern loaded = preset.Create();
            loaded.Rules = [.. current.Rules.Select(rule => rule.Clone())];
            loaded.HarmonySource = current.HarmonySource;
            loaded.Progression = [.. current.Progression];
            loaded.MotionTarget = current.MotionTarget;
            loaded.MotionDepth = current.MotionDepth;
            content.Branch(loaded);
        }, "Edit_RondoPreset");
        createVariations();
    }

    /// <summary>Beginnt das Ziehen auf der Bühne. False, wenn dort kein Schritt liegt.</summary>
    public bool BeginStageDrag(double left, double top)
    {
        if (!HasClip || Stage.HitTest(left, top) is not RondoStageHit hit)
        {
            return false;
        }

        RondoRing ring = Pattern.Rings[hit.RingIndex];
        _isGestureHeld = true;
        _dragRing = hit.RingIndex;
        _dragStart = hit;
        RondoStep step = ring.StepAt(hit.StepIndex);

        // Rhythmus: ein Klick schaltet, Ziehen malt weiter. Schlagzeug: Klick auf einen Schlag löscht ihn beim Loslassen.
        _paintValue = ring.Kind == RondoRingKind.Rhythm ? (step.IsOn ? 0.0 : 1.0) : double.NaN;
        _removesOnRelease = ring.Kind == RondoRingKind.Drum && step.IsOn;
        if (!_removesOnRelease)
        {
            paint(hit);
        }

        return true;
    }

    /// <summary>Zieht weiter.</summary>
    public void DragStage(double left, double top)
    {
        if (!_isGestureHeld || Stage.HitTest(left, top, _dragRing) is not RondoStageHit hit)
        {
            return;
        }

        if (_removesOnRelease && hit.StepIndex == _dragStart.StepIndex && Math.Abs(hit.Value - _dragStart.Value) < 0.08)
        {
            return;
        }

        _removesOnRelease = false;
        paint(hit);
    }

    /// <summary>Beendet das Ziehen: ein Rückgängig-Schritt.</summary>
    public void EndStageDrag()
    {
        if (!_isGestureHeld)
        {
            return;
        }

        if (_removesOnRelease)
        {
            changeLive(pattern => pattern.Rings[_dragRing].SetStep(_dragStart.StepIndex, new RondoStep(0.0)), "Edit_RondoStep");
        }

        _isGestureHeld = false;
        _removesOnRelease = false;
        CommitPendingEdit();
        createVariations();
    }

    /// <summary>Zeigt den Schritt unter der Maus.</summary>
    public void HoverStage(double left, double top)
    {
        RondoStageHit? hit = HasClip ? Stage.HitTest(left, top) : null;
        if (hit?.RingIndex != Stage.Hover?.RingIndex || hit?.StepIndex != Stage.Hover?.StepIndex)
        {
            Stage.Hover = hit;
            Stage.HoverText = hit is RondoStageHit shown ? describeStep(shown) : string.Empty;
            StageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Die Maus hat die Bühne verlassen.</summary>
    public void LeaveStage()
    {
        if (Stage.Hover is not null && !_isGestureHeld)
        {
            Stage.Hover = null;
            Stage.HoverText = string.Empty;
            StageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Tastatur: bewegt die Marke zum nächsten Schritt oder Ring.</summary>
    public void MoveCursor(int ringChange, int stepChange)
    {
        if (!HasClip || Pattern.Rings.Count == 0)
        {
            return;
        }

        RondoStageHit current = Stage.Hover ?? new RondoStageHit(0, 0, 0.5);
        int ringIndex = Math.Clamp(Stage.Hover is null ? 0 : current.RingIndex + ringChange, 0, Pattern.Rings.Count - 1);
        int stepCount = Pattern.Rings[ringIndex].ActiveStepCount;
        int stepIndex = Stage.Hover is null ? 0 : (Math.Min(current.StepIndex, stepCount - 1) + stepChange + stepCount) % stepCount;
        Stage.Hover = new RondoStageHit(ringIndex, stepIndex, Pattern.Rings[ringIndex].StepAt(stepIndex).Value);
        Stage.HoverText = describeStep(Stage.Hover.Value);
        StageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Tastatur: ändert den Wert unter der Marke; <paramref name="change"/> 0 schaltet einen Schlag um.</summary>
    public void NudgeCursor(int change)
    {
        if (!HasClip || Stage.Hover is not RondoStageHit cursor || cursor.RingIndex >= Pattern.Rings.Count)
        {
            return;
        }

        RondoRing ring = Pattern.Rings[cursor.RingIndex];
        RondoStep step = ring.StepAt(cursor.StepIndex);
        if (ring.Kind == RondoRingKind.Rhythm || (change == 0 && ring.Kind == RondoRingKind.Drum))
        {
            _paintValue = step.IsOn ? 0.0 : 1.0;
            paint(cursor with { Value = step.IsOn ? 0.0 : 0.75 });
            return;
        }

        int highestTone = Math.Max(1, RondoComposer.ToneIndexOf(Pattern, 1.0, Pattern.Range));
        double stepSize = ring.Kind == RondoRingKind.Pitch ? 1.0 / highestTone : 0.05;
        paint(cursor with { Value = Math.Clamp(step.Value + (change * stepSize), 0.0, 1.0) });
    }

    /// <summary>Menü eines Schritts: vielleicht, Wirbel, Ring drehen; leer neben den Ringen.</summary>
    public IReadOnlyList<MenuEntryViewModel> BuildStepMenu(double left, double top)
    {
        if (!HasClip || Stage.HitTest(left, top) is not RondoStageHit hit)
        {
            return [];
        }

        RondoRing ring = Pattern.Rings[hit.RingIndex];
        if (ring.Kind is not (RondoRingKind.Rhythm or RondoRingKind.Drum))
        {
            return Rings[hit.RingIndex].Menu;
        }

        RondoStep step = ring.StepAt(hit.StepIndex);
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Submenu(text("Rondo_StepChance"), [.. s_stepChances.Select(chance => MenuEntryViewModel.Item(
                chance >= 1.0 ? text("Rondo_StepAlways") : percent(chance),
                new RelayCommand(() => setStep(hit, stepNow => switchedOn(ring, stepNow) with { Chance = chance })),
                step.IsOn && Math.Abs(step.Chance - chance) < 0.01))]),
            MenuEntryViewModel.Submenu(text("Rondo_StepRoll"), [.. Enumerable.Range(1, NoteTiming.MaximumRepeats).Select(repeats => MenuEntryViewModel.Item(
                repeats == 1 ? text("Rondo_StepSingle") : format("Rondo_StepRepeats", repeats),
                new RelayCommand(() => setStep(hit, stepNow => switchedOn(ring, stepNow) with { Repeats = repeats })),
                step.IsOn && step.Repeats == repeats))]),
            MenuEntryViewModel.Separator(),
            .. Rings[hit.RingIndex].Menu,
        ];
        return entries;
    }

    /// <summary>Zeichenfläche der Bühne hat eine neue Größe.</summary>
    public void ResizeStage(double width, double height)
    {
        Stage.Width = width;
        Stage.Height = height;
    }

    /// <summary>Schließt eine laufende Bewegung ab (Loslassen, Rückgängig, Speichern).</summary>
    public void CommitPendingEdit()
    {
        if (_pendingEditKey.Length == 0 || _track is null || _clip is null)
        {
            _pendingEditKey = string.Empty;
            return;
        }

        string descriptionKey = _pendingEditKey;
        _pendingEditKey = string.Empty;
        if (!IsLauncherClip)
        {
            _track.CommitClipEdit(descriptionKey);
        }
        else if (_launcherClipBefore is MidiClipDefinition before)
        {
            // Der Platz bekommt kurz den alten Stand zurück; der Launcher tauscht ihn dann als einen Schritt gegen den neuen.
            MidiClipDefinition edited = _clip.Clone();
            _clip.Rondo = before.Rondo;
            _clip.Notes = before.Notes;
            _launcherClipBefore = null;
            _services.Launcher().CommitEditedClip(_track, _sceneIndex, edited, descriptionKey);
            _clip = slotClip(_track, _sceneIndex);
            if (_clip is not null)
            {
                Stage.Pattern = Pattern;
                _services.Conductor.Update(_track.Runtime.Definition, _clip);
            }
        }

        refreshLivePattern();
        _services.MarkChanged();
    }

    private int _dragRing;
    private RondoStageHit _dragStart;
    private double _paintValue;
    private bool _removesOnRelease;

    // ---- Bearbeiten ------------------------------------------------------------------------------------------------

    /// <summary>Ändert das Muster als eigener Rückgängig-Schritt.</summary>
    internal void edit(Action<RondoPattern> change, string descriptionKey) => edit((RondoContent content) => change(content.Pattern), descriptionKey);

    private void edit(Action<RondoContent> change, string descriptionKey)
    {
        if (!HasClip)
        {
            return;
        }

        CommitPendingEdit();
        beginEdit(descriptionKey);
        change(_clip!.Rondo!);
        recompose();
        CommitPendingEdit();
        refreshView();
    }

    /// <summary>Ändert das Muster während einer Bewegung (Regler, Ziehen); der Schritt entsteht, wenn sie zur Ruhe kommt.</summary>
    internal void changeLive(Action<RondoPattern> change, string descriptionKey)
    {
        if (!HasClip)
        {
            return;
        }

        if (_pendingEditKey.Length > 0 && _pendingEditKey != descriptionKey)
        {
            CommitPendingEdit();
        }

        if (_pendingEditKey.Length == 0)
        {
            beginEdit(descriptionKey);
        }

        change(Pattern);
        _settleTime = global::AF.Mixer.ViewModels.Film.FilmClock.Now + SettleMilliseconds;
        recompose();
    }

    private void beginEdit(string descriptionKey)
    {
        _pendingEditKey = descriptionKey;
        if (IsLauncherClip)
        {
            _launcherClipBefore = _clip!.Clone();
        }
        else
        {
            _track!.BeginClipEdit();
        }
    }

    private void recompose() => _services.Conductor.Update(_track!.Runtime.Definition, _clip!);

    private void refreshLivePattern()
    {
        if (IsPlayedLive && _track is TrackViewModel track && HasClip)
        {
            track.Runtime.Definition.LiveRondo = Pattern.Clone();
            _services.Engine()?.RefreshLiveRondo(track.Runtime);
        }
    }

    private void paint(RondoStageHit hit)
    {
        RondoRing ring = Pattern.Rings[hit.RingIndex];
        RondoStep step = ring.StepAt(hit.StepIndex);
        RondoStep painted = ring.Kind switch
        {
            RondoRingKind.Rhythm => step with { Value = _paintValue },
            RondoRingKind.Drum => new RondoStep(hit.Value < 0.04 ? 0.0 : Math.Max(0.1, hit.Value), step.IsOn ? step.Chance : 1.0, step.IsOn ? step.Repeats : 1),
            RondoRingKind.Pitch => step with { Value = snapPitch(hit.Value) },
            _ => step with { Value = hit.Value > 0.96 ? 1.0 : hit.Value },
        };
        Stage.Hover = hit;
        if (painted != step)
        {
            changeLive(pattern => pattern.Rings[hit.RingIndex].SetStep(hit.StepIndex, painted), "Edit_RondoStep");
        }

        Stage.HoverText = describeStep(hit);
        StageChanged?.Invoke(this, EventArgs.Empty);
    }

    // Rastet auf die Mitte der nächsten Tonstufe ein, damit derselbe Ton nicht mal so, mal so gerundet wird.
    private double snapPitch(double value)
    {
        int highestTone = RondoComposer.ToneIndexOf(Pattern, 1.0, Pattern.Range);
        return highestTone <= 0 ? value : Math.Round(value * highestTone) / highestTone;
    }

    private void setStep(RondoStageHit hit, Func<RondoStep, RondoStep> change)
        => edit(pattern => pattern.Rings[hit.RingIndex].SetStep(hit.StepIndex, change(pattern.Rings[hit.RingIndex].StepAt(hit.StepIndex))), "Edit_RondoStep");

    private static RondoStep switchedOn(RondoRing ring, RondoStep step) => step.IsOn ? step : new RondoStep(ring.Kind == RondoRingKind.Drum ? 0.75 : 1.0);

    private string describeStep(RondoStageHit hit)
    {
        if (hit.RingIndex >= Pattern.Rings.Count)
        {
            return string.Empty;
        }

        RondoRing ring = Pattern.Rings[hit.RingIndex];
        RondoStep step = ring.StepAt(hit.StepIndex);
        return ring.Kind switch
        {
            RondoRingKind.Rhythm => step.IsOn ? step.Chance < 1.0 ? percent(step.Chance) : string.Empty : string.Empty,
            RondoRingKind.Drum => step.IsOn ? percent(step.Value) : string.Empty,
            RondoRingKind.Pitch => noteNameOf(RondoComposer.NoteFor(Pattern, _context, chordBeat(), RondoComposer.ToneIndexOf(Pattern, step.Value, Pattern.Range))),
            RondoRingKind.Length => step.Value >= 0.97 ? text("Rondo_Tied") : percent(step.Value),
            _ => percent(step.Value),
        };
    }

    private double chordBeat() => _context.ClipStartBeat + (double.IsNaN(ClipBeat) ? 0.0 : ClipBeat);

    private void shiftOctave(int octaves) => edit(pattern => pattern.CenterNote = Math.Clamp(pattern.CenterNote + (octaves * 12), 12, 108), "Edit_RondoOctave");

    private void addDrumRing()
    {
        int noteNumber = s_newDrumNotes.FirstOrDefault(candidate => !Pattern.Rings.Exists(ring => ring.NoteNumber == candidate), 49);
        edit(pattern => pattern.Rings.Add(new RondoRing { Kind = RondoRingKind.Drum, NoteNumber = noteNumber, StepCount = 16 }), "Edit_RondoRing");
    }

    private void addRule() => edit(pattern => pattern.Rules.Add(new RondoRule { Condition = RondoCondition.EveryNthPass, Action = RondoAction.Roll }), "Edit_RondoRule");

    // ---- Variationen und Stammbaum ---------------------------------------------------------------------------------

    /// <summary>Wählt eine Variation: Sie übernimmt am nächsten Taktanfang, bei stehendem Song sofort.</summary>
    internal void ChooseVariation(RondoVariationViewModel variation)
    {
        if (!HasClip || variation.Pattern is not RondoPattern chosen)
        {
            return;
        }

        CommitPendingEdit();
        bool isSameAgain = ReferenceEquals(_pendingVariation, chosen);
        foreach (RondoVariationViewModel other in Variations)
        {
            other.IsPending = false;
        }

        _pendingVariation = null;
        if (isSameAgain)
        {
            // Zweiter Klick nimmt die Wahl zurück.
            return;
        }

        double clipBeat = currentClipBeat(out double absoluteBeat);
        if (double.IsNaN(clipBeat))
        {
            adopt(chosen);
            return;
        }

        _pendingVariation = chosen;
        variation.IsPending = true;
        _adoptAtBeat = nextBarAfter(absoluteBeat);
    }

    /// <summary>Kehrt zu einem Stand im Stammbaum zurück.</summary>
    internal void ReturnTo(int nodeNumber)
    {
        edit(content => _ = content.ReturnTo(nodeNumber), "Edit_RondoTree");
        createVariations();
    }

    private void adoptPendingVariation(double clipBeat, double absoluteBeat)
    {
        if (_pendingVariation is not RondoPattern chosen)
        {
            return;
        }

        double leadBeats = AdoptionLeadSeconds * (_services.Engine()?.TempoMap.TempoAt(absoluteBeat) ?? 120.0) / 60.0;

        // Springt der Song zurück (Schleife), gilt der Taktanfang dort.
        bool hasJumpedBack = absoluteBeat < _adoptAtBeat - 8.0;
        if (double.IsNaN(clipBeat) || absoluteBeat >= _adoptAtBeat - leadBeats || hasJumpedBack)
        {
            adopt(chosen);
        }
    }

    private void adopt(RondoPattern chosen)
    {
        _pendingVariation = null;
        edit(
            content =>
            {
                RondoPattern current = content.Pattern;
                RondoPattern successor = chosen.Clone();

                // Regler und Regeln können sich seit dem Vorschlag bewegt haben: die aktuellen gelten.
                foreach (RondoMacro macro in Enum.GetValues<RondoMacro>())
                {
                    successor.SetMacroValue(macro, current.MacroValue(macro));
                }

                successor.Rules = [.. current.Rules.Select(rule => rule.Clone())];
                content.Branch(successor);
            },
            "Edit_RondoVariation");
        createVariations();
    }

    private void createVariations()
    {
        _pendingVariation = null;
        foreach (RondoVariationViewModel variation in Variations)
        {
            variation.IsPending = false;
            variation.Pattern = HasClip ? RondoVariations.Create(Pattern, VariationDistance, ++_variationSeed) : null;
        }
    }

    // ---- Einfangen und Umwandeln -------------------------------------------------------------------------------------

    private void catchLastBars()
    {
        if (_track is not TrackViewModel track || _clip is not MidiClipDefinition clip)
        {
            return;
        }

        CommitPendingEdit();
        double barBeats = barBeatsAt(clip.StartBeat);
        double lengthBeats = CatchBars * barBeats;
        MidiClipDefinition caught = new() { Name = clip.Name + " · " + text("Rondo_CaughtName"), LengthBeats = lengthBeats };
        if (_playedNotes.Count > 0)
        {
            // Ende auf dem letzten Taktstrich; war noch kein ganzer Takt zu hören, bis zur aktuellen Stelle aufgerundet.
            double beatsSinceBar = _lastAbsoluteBeat - barStartBefore(_lastAbsoluteBeat);
            double endBeat = _playedBeats - beatsSinceBar;
            double startBeat = endBeat - lengthBeats;
            if (_playedNotes[0].Beat >= endBeat - 1e-6)
            {
                startBeat = endBeat;
            }

            foreach ((double beat, NoteDefinition note) in _playedNotes)
            {
                double noteStart = beat - startBeat;
                if (noteStart >= -1e-6 && noteStart < lengthBeats - 1e-6)
                {
                    NoteDefinition copy = note.Clone();
                    copy.StartBeat = Math.Max(0.0, noteStart);
                    copy.LengthBeats = Math.Min(copy.LengthBeats, lengthBeats - copy.StartBeat);
                    caught.Notes.Add(copy);
                }
            }
        }
        else
        {
            // Noch nichts gespielt: der Anfang des Clips.
            caught.Notes = [.. clip.Notes.Where(note => note.StartBeat < lengthBeats).Select(note => note.Clone())];
        }

        if (caught.Notes.Count == 0)
        {
            CatchHint = text("Rondo_CatchEmpty");
            return;
        }

        caught.StartBeat = freePlaceFor(track, IsLauncherClip ? 0.0 : clip.StartBeat + clip.LengthBeats, lengthBeats, barBeats);
        track.AddClip(caught, "Edit_RondoCatch");
        int bar = MeterMap.FromProject(_services.Project()).BarAtBeat(caught.StartBeat) + 1;
        CatchHint = format("Rondo_CatchDone", bar);
        _services.ReportStatus(CatchHint);
    }

    // Erste freie Stelle ab einem Taktanfang.
    private static double freePlaceFor(TrackViewModel track, double earliestBeat, double lengthBeats, double barBeats)
    {
        double startBeat = Math.Ceiling((earliestBeat / barBeats) - 1e-6) * barBeats;
        foreach (MidiClipDefinition clip in track.Runtime.Definition.Clips.OrderBy(clip => clip.StartBeat))
        {
            if (clip.StartBeat < startBeat + lengthBeats - 1e-6 && clip.StartBeat + clip.LengthBeats > startBeat + 1e-6)
            {
                startBeat = Math.Ceiling(((clip.StartBeat + clip.LengthBeats) / barBeats) - 1e-6) * barBeats;
            }
        }

        return startBeat;
    }

    private void convertToNotes()
    {
        if (_track is not TrackViewModel track || _clip is not MidiClipDefinition clip)
        {
            return;
        }

        CommitPendingEdit();
        if (IsLauncherClip)
        {
            MidiClipDefinition converted = slotClip(track, _sceneIndex)!.Clone();
            converted.Rondo = null;
            _services.Launcher().CommitEditedClip(track, _sceneIndex, converted, "Edit_RondoConvert");
            attach(null, null, -1, -1);
        }
        else if (track.FindClip(clip) is ClipViewModel clipViewModel)
        {
            track.EditClip(clipViewModel, definition => definition.Rondo = null, "Edit_RondoConvert");
            attach(null, null, -1, -1);
        }

        _services.ReportStatus(text("Status_RondoConverted"));
    }

    // ---- Wiedergabe verfolgen ----------------------------------------------------------------------------------------

    private double _lastAbsoluteBeat;

    private double currentClipBeat(out double absoluteBeat)
    {
        absoluteBeat = 0.0;
        if (!HasClip || _track is null || _services.Engine() is not PlaybackEngine { IsPlaying: true, IsCountingIn: false } engine)
        {
            return double.NaN;
        }

        absoluteBeat = global::AF.Mixer.ViewModels.Film.FilmClock.IsFilming ? engine.PositionBeats : engine.EstimateAudiblePositionBeats();
        LauncherState launcher = _track.Runtime.Launcher;
        if (IsLauncherClip)
        {
            return ReferenceEquals(launcher.ActiveClip, _clip) ? launcher.Progress(engine.PositionSamples, engine.SamplesPerBeat) * _clip!.LengthBeats : double.NaN;
        }

        double clipBeat = absoluteBeat - _clip!.StartBeat;
        return launcher.ActiveClip is null && clipBeat >= 0.0 && clipBeat < _clip.LengthBeats ? clipBeat : double.NaN;
    }

    private void followPlayback(double clipBeat, double absoluteBeat)
    {
        if (double.IsNaN(clipBeat))
        {
            _lastClipBeat = double.NaN;
            _lastBar = int.MinValue;
            return;
        }

        // Die geschätzte Hörposition läuft der Soundkarte manchmal kurz voraus und springt dann etwas zurück: abwarten.
        if (clipBeat < _lastClipBeat && _lastClipBeat - clipBeat < PositionJitterBeats)
        {
            return;
        }

        // Neu eingestiegen oder gesprungen: nur, was genau hier beginnt.
        bool isContinuing = !double.IsNaN(_lastClipBeat) && clipBeat >= _lastClipBeat && clipBeat - _lastClipBeat < 2.0;
        double fromBeat = isContinuing ? _lastClipBeat : clipBeat - 0.02;
        _playedBeats += isContinuing ? clipBeat - _lastClipBeat : 0.0;
        for (int noteIndex = firstNoteAfter(fromBeat); noteIndex < _composedNotes.Count && _composedNotes[noteIndex].StartBeat <= clipBeat; noteIndex++)
        {
            RondoNote note = _composedNotes[noteIndex];
            flashRules(note);
            if (!note.Sounds)
            {
                continue;
            }

            Stage.Strike(note);
            Stage.CenterText = IsDrums ? ringName(note.RingIndex) : noteNameOf(note.NoteNumber);
            _playedNotes.Add((_playedBeats - (clipBeat - note.StartBeat), new NoteDefinition
            {
                LengthBeats = note.LengthBeats,
                NoteNumber = note.NoteNumber,
                Velocity = note.Velocity,
                Repeats = note.Repeats,
                Glides = note.Glides,
            }));
        }

        _lastClipBeat = clipBeat;
        _lastAbsoluteBeat = absoluteBeat;
        int expiredCount = _playedNotes.FindIndex(played => played.Beat >= _playedBeats - HistoryBeats);
        if (expiredCount > 0)
        {
            _playedNotes.RemoveRange(0, expiredCount);
        }

        int bar = MeterMapNow().BarAtBeat(IsLauncherClip ? clipBeat : absoluteBeat);
        if (bar != _lastBar)
        {
            _lastBar = bar;
            Stage.StrikeBar();
        }

        string chordName = IsDrums ? string.Empty : RondoComposer.ChordAt(_context, _context.ClipStartBeat + clipBeat).Name;
        if (chordName != Stage.CenterCaption)
        {
            Stage.CenterCaption = chordName;
        }

        markCurrentChord(clipBeat);
    }

    private MeterMap? _meterMap;

    private MeterMap MeterMapNow() => _meterMap ??= MeterMap.FromProject(_services.Project());

    private int firstNoteAfter(double beat)
    {
        int low = 0;
        int high = _composedNotes.Count;
        while (low < high)
        {
            int middle = (low + high) >> 1;
            if (_composedNotes[middle].StartBeat <= beat)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private void flashRules(RondoNote note)
    {
        for (int ruleIndex = 0; ruleIndex < Rules.Count; ruleIndex++)
        {
            if ((note.RuleMask & (1u << ruleIndex)) != 0)
            {
                Rules[ruleIndex].Flash();
            }
        }
    }

    private double nextBarAfter(double absoluteBeat)
    {
        MeterMap meterMap = MeterMapNow();
        return meterMap.BarStartBeat(meterMap.BarAtBeat(absoluteBeat) + 1);
    }

    private double barStartBefore(double absoluteBeat)
    {
        MeterMap meterMap = MeterMapNow();
        return meterMap.BarStartBeat(meterMap.BarAtBeat(absoluteBeat));
    }

    private double barBeatsAt(double absoluteBeat) => MeterMapNow().BarLengthAt(absoluteBeat);

    // ---- Anzeige ------------------------------------------------------------------------------------------------------

    private void attach(TrackViewModel? track, MidiClipDefinition? clip, int clipIndex, int sceneIndex)
    {
        if (_track is not null)
        {
            _track.ClipsReplaced -= onClipsReplaced;
            _track.SoundChanged -= onSoundChanged;
        }

        bool isOtherClip = !ReferenceEquals(track, _track) || clipIndex != _clipIndex || sceneIndex != _sceneIndex;
        _track = clip?.Rondo is null ? null : track;
        _clip = clip?.Rondo is null ? null : clip;
        _clipIndex = _clip is null ? -1 : clipIndex;
        _sceneIndex = _clip is null ? -1 : sceneIndex;
        if (_track is not null)
        {
            _track.ClipsReplaced += onClipsReplaced;
            _track.SoundChanged += onSoundChanged;
        }

        if (isOtherClip)
        {
            _playedNotes.Clear();
            _playedBeats = 0.0;
            _chordPage = 0;
            _lastClipBeat = double.NaN;
            CatchHint = string.Empty;
            Stage.CenterText = string.Empty;
            Stage.CenterCaption = string.Empty;
        }

        _isGestureHeld = false;
        Stage.Hover = null;
        recomputePreview();
        refreshView();
        createVariations();
        OnPropertyChanged(nameof(Clip));
        OnPropertyChanged(nameof(Track));
        OnPropertyChanged(nameof(HasClip));
        OnPropertyChanged(nameof(HasNoClip));
        OnPropertyChanged(nameof(IsLauncherClip));
        OnPropertyChanged(nameof(TrackName));
        OnPropertyChanged(nameof(ClipName));
        OnPropertyChanged(nameof(TrackColorKey));
        OnPropertyChanged(nameof(PresetMenu));
        CatchCommand.NotifyCanExecuteChanged();
        ConvertToNotesCommand.NotifyCanExecuteChanged();
        NewVariationsCommand.NotifyCanExecuteChanged();
    }

    private static MidiClipDefinition? slotClip(TrackViewModel track, int sceneIndex)
        => track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex)?.Clip;

    private void onClipsReplaced(object? sender, EventArgs eventArguments)
    {
        if (IsLauncherClip || _track is null)
        {
            return;
        }

        // Rückgängig/Wiederholen: neue Objekte, dieselbe Stelle in der Liste.
        _pendingEditKey = string.Empty;
        List<MidiClipDefinition> clips = _track.Runtime.Definition.Clips;
        attach(_track, (uint)_clipIndex < (uint)clips.Count ? clips[_clipIndex] : null, _clipIndex, -1);
    }

    private void onSoundChanged(object? sender, EventArgs eventArguments)
    {
        refreshView();
        OnPropertyChanged(nameof(PresetMenu));
    }

    private void onClipComposed(object? sender, MidiClipDefinition clip)
    {
        if (ReferenceEquals(clip, _clip))
        {
            recomputePreview();
            StageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void onCultureChanged(object? sender, EventArgs eventArguments)
    {
        refreshView();
        OnPropertyChanged(string.Empty);
    }

    private void recomputePreview()
    {
        _meterMap = null;
        if (_clip is not MidiClipDefinition clip || _track is not TrackViewModel track)
        {
            _composedNotes = [];
            Preview.Notes = [];
            Preview.LengthBeats = 0.0;
            return;
        }

        _context = _services.Conductor.CreateContext(track.Runtime.Definition, Pattern, IsLauncherClip ? 0.0 : clip.StartBeat, clip.LengthBeats, IsLauncherClip);
        _composedNotes = RondoComposer.Compose(Pattern, _context, clip.LengthBeats);
        Preview.Notes = _composedNotes;
        Preview.LengthBeats = clip.LengthBeats;
        Preview.IsDrums = IsDrums;
        Preview.BarBeats = barBeatsAt(clip.StartBeat);
        Preview.VisibleBeats = Preview.BarBeats * 3.0;
        Preview.IsLooping = IsLauncherClip || isLoopOverClip(clip);
        Preview.Chords = IsDrums ? [] : visibleChords(clip);
    }

    private bool isLoopOverClip(MidiClipDefinition clip)
    {
        ProjectDocument project = _services.Project();
        return project.IsLoopEnabled && Math.Abs(project.LoopStartBeat - clip.StartBeat) < 1e-6 && Math.Abs(project.LoopEndBeat - clip.StartBeat - clip.LengthBeats) < 1e-6;
    }

    // Akkorde unter dem Clip, gleiche nebeneinander nur einmal.
    private List<(double Beat, string Name)> visibleChords(MidiClipDefinition clip)
    {
        List<(double Beat, string Name)> chords = [(0.0, RondoComposer.ChordAt(_context, _context.ClipStartBeat).Name)];
        foreach (RondoChord chord in _context.Chords)
        {
            double beat = chord.StartBeat - _context.ClipStartBeat;
            if (beat > 1e-6 && beat < clip.LengthBeats && chord.Name != chords[^1].Name)
            {
                chords.Add((beat, chord.Name));
            }
        }

        return chords;
    }

    /// <summary>Alle Anzeigen aus dem Muster auffrischen.</summary>
    private void refreshView()
    {
        _isRefreshingView = true;
        Stage.Pattern = Pattern;
        Stage.EmptyHint = text("Rondo_EmptyHint");
        RondoPattern pattern = Pattern;
        syncCount(Rings, pattern.Rings.Count, index => new RondoRingViewModel(this, index));
        foreach (RondoRingViewModel ring in Rings)
        {
            ring.Refresh();
        }

        Stage.RingNames = [.. Rings.Select(ring => ring.Name)];
        foreach (RondoMacroViewModel macro in Macros)
        {
            macro.Refresh();
        }

        syncCount(Rules, pattern.Rules.Count, index => new RondoRuleViewModel(this, index));
        foreach (RondoRuleViewModel rule in Rules)
        {
            rule.Refresh();
        }

        refreshChords();
        refreshMotionTargets();
        refreshTree();
        OnPropertyChanged(nameof(Pattern));
        OnPropertyChanged(nameof(IsDrums));
        OnPropertyChanged(nameof(IsMelodic));
        OnPropertyChanged(nameof(VoicesText));
        OnPropertyChanged(nameof(VoicesMenu));
        OnPropertyChanged(nameof(ToneSourceText));
        OnPropertyChanged(nameof(ToneSourceMenu));
        OnPropertyChanged(nameof(OctaveText));
        OnPropertyChanged(nameof(UsesOwnChords));
        OnPropertyChanged(nameof(UsesSongChords));
        OnPropertyChanged(nameof(IsPlayedLive));
        OnPropertyChanged(nameof(MotionDepth));
        OnPropertyChanged(nameof(MotionDepthText));
        OnPropertyChanged(nameof(HasMotionTargets));
        AddRuleCommand.NotifyCanExecuteChanged();
        AddChordCommand.NotifyCanExecuteChanged();
        AddDrumRingCommand.NotifyCanExecuteChanged();
        OctaveDownCommand.NotifyCanExecuteChanged();
        OctaveUpCommand.NotifyCanExecuteChanged();
        _isRefreshingView = false;
        StageChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void syncCount<TItem>(ObservableCollection<TItem> items, int count, Func<int, TItem> create)
    {
        while (items.Count > count)
        {
            items.RemoveAt(items.Count - 1);
        }

        while (items.Count < count)
        {
            items.Add(create(items.Count));
        }
    }

    private void refreshChords()
    {
        List<RondoChordViewModel> chords = [];
        if (IsMelodic)
        {
            if (UsesOwnChords)
            {
                IReadOnlyList<Chord> diatonicChords = this.diatonicChords();
                chords.AddRange(Pattern.Progression.Select((degree, index) => new RondoChordViewModel(this, index, diatonicChords[Math.Clamp(degree, 1, 7) - 1].Name(_services.Localization.CurrentCulture), index * Preview.BarBeats, canEdit: true)));
            }
            else
            {
                chords.AddRange(Preview.Chords.Skip(_chordPage * ChordsPerPage).Take(ChordsPerPage).Select((chord, index) => new RondoChordViewModel(this, index, chord.Name, chord.Beat, canEdit: false)));
            }
        }

        Chords.Clear();
        foreach (RondoChordViewModel chord in chords)
        {
            Chords.Add(chord);
        }
    }

    private void markCurrentChord(double clipBeat)
    {
        double beat = clipBeat;
        if (UsesOwnChords)
        {
            beat = Chords.Count == 0 ? 0.0 : (clipBeat + Pattern.PhaseBeats) % (Chords.Count * Preview.BarBeats);
        }
        else
        {
            // Lange Clips: Die Akkorde blättern mit der Abspielstelle weiter.
            int currentIndex = 0;
            while (currentIndex + 1 < Preview.Chords.Count && Preview.Chords[currentIndex + 1].Beat <= clipBeat)
            {
                currentIndex++;
            }

            if (currentIndex / ChordsPerPage != _chordPage)
            {
                _chordPage = currentIndex / ChordsPerPage;
                refreshChords();
            }
        }

        for (int chordIndex = 0; chordIndex < Chords.Count; chordIndex++)
        {
            bool isLast = chordIndex == Chords.Count - 1;
            Chords[chordIndex].IsSelected = beat >= Chords[chordIndex].StartBeat && (isLast || beat < Chords[chordIndex + 1].StartBeat);
        }
    }

    private void refreshMotionTargets()
    {
        List<RondoMotionTargetViewModel> targets = [];
        if (IsMelodic && _track is TrackViewModel track)
        {
            targets.AddRange(InstrumentMacros.ForTrack(track.Runtime.Definition)
                .Where(info => info.Unit != Dsp.Effects.ParameterUnit.Choice)
                .OrderBy(info => Array.IndexOf(s_motionFavorites, info.Identifier) is int rank and >= 0 ? rank : int.MaxValue)
                .Select(info => new RondoMotionTargetViewModel(this, info.Identifier, info.Name.ForCulture(_services.Localization.CurrentCulture), info.Identifier == Pattern.MotionTarget)));
        }

        if (targets.Count == MotionTargets.Count && targets.Zip(MotionTargets).All(pair => pair.First.Identifier == pair.Second.Identifier && pair.First.Name == pair.Second.Name))
        {
            foreach (RondoMotionTargetViewModel target in MotionTargets)
            {
                target.IsSelected = target.Identifier == Pattern.MotionTarget;
            }

            return;
        }

        MotionTargets.Clear();
        foreach (RondoMotionTargetViewModel target in targets)
        {
            MotionTargets.Add(target);
        }
    }

    // Stammbaum von links nach rechts; Abzweigungen bekommen eine eigene Zeile.
    private void refreshTree()
    {
        const double Spacing = 36.0;
        TreeNodes.Clear();
        List<RondoTreeNode> tree = _clip?.Rondo?.Tree ?? [];
        Dictionary<int, (int Column, int Row)> places = [];
        int rowCount = 1;
        HashSet<(int, int)> takenPlaces = [];
        foreach (RondoTreeNode node in tree)
        {
            (int Column, int Row) place = (0, 0);
            if (places.TryGetValue(node.ParentNumber, out (int Column, int Row) parentPlace))
            {
                place = (parentPlace.Column + 1, parentPlace.Row);
            }

            while (takenPlaces.Contains(place))
            {
                place.Row++;
            }

            takenPlaces.Add(place);
            places[node.Number] = place;
            rowCount = Math.Max(rowCount, place.Row + 1);
            bool hasParent = places.TryGetValue(node.ParentNumber, out parentPlace);
            TreeNodes.Add(new RondoTreeNodeViewModel(
                this, node, node.Number == _clip!.Rondo!.CurrentNodeNumber, place.Column * Spacing, place.Row * Spacing,
                hasParent ? (parentPlace.Column - place.Column) * Spacing : 0.0, hasParent ? (parentPlace.Row - place.Row) * Spacing : 0.0));
        }

        TreeWidth = places.Count == 0 ? 0.0 : (places.Values.Max(place => place.Column) + 1) * Spacing;
        TreeHeight = rowCount * Spacing;
        OnPropertyChanged(nameof(TreeWidth));
        OnPropertyChanged(nameof(TreeHeight));
        OnPropertyChanged(nameof(HasTree));
    }

    /// <summary>Es gibt mindestens einen gemerkten Stand.</summary>
    public bool HasTree => TreeNodes.Count > 0;

    // ---- Hilfen für die Teile des Fensters ------------------------------------------------------------------------------

    /// <summary>Text aus den Ressourcen.</summary>
    internal string text(string key) => _services.Localization[key];

    /// <summary>Text mit einem Wert.</summary>
    internal string format(string key, object value) => string.Format(_services.Localization.CurrentCulture, _services.Localization[key], value);

    /// <summary>Wert als Prozent.</summary>
    internal string percent(double value) => (value * 100.0).ToString("0", _services.Localization.CurrentCulture) + " %";

    internal RondoServices Services => _services;

    internal bool IsRefreshingView => _isRefreshingView;

    internal string noteNameOf(int noteNumber) => EditGrid.NoteName(noteNumber, _services.Localization.CurrentCulture);

    internal IReadOnlyList<Chord> diatonicChords()
    {
        ProjectDocument project = _services.Project();
        return ChordTheory.DiatonicChords(project.KeyRootPitchClass, project.KeyIsMinor);
    }

    /// <summary>Name eines Schlagzeug-Klangs.</summary>
    internal string drumName(int noteNumber)
        => _track?.DrumNoteName(noteNumber) ?? (Dsp.Instruments.Pads.PadsKits.GeneralMidiName(noteNumber) is { Length: > 0 } name ? name : noteNameOf(noteNumber));

    internal string ringName(int ringIndex)
    {
        if ((uint)ringIndex >= (uint)Pattern.Rings.Count)
        {
            return string.Empty;
        }

        RondoRing ring = Pattern.Rings[ringIndex];
        return ring.Kind == RondoRingKind.Drum ? drumName(ring.NoteNumber) : text("Rondo_Ring_" + ring.Kind);
    }

    /// <summary>Bekannte Akkordfolge in der Tonart des Projekts als Stufen.</summary>
    private List<int> suggestedProgression()
    {
        ProjectDocument project = _services.Project();
        return [.. ChordTheory.SuggestProgression(project.KeyRootPitchClass, project.KeyIsMinor).Select(chord => chord.Degree)];
    }
}
