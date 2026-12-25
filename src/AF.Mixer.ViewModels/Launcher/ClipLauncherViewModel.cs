using System.Collections.ObjectModel;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Launcher;

/// <summary>Zustand eines Slots.</summary>
public enum LauncherSlotState
{
    /// <summary>Leer.</summary>
    Empty,

    /// <summary>Clip vorhanden, spielt nicht.</summary>
    Stopped,

    /// <summary>Startet am nächsten Takt.</summary>
    Queued,

    /// <summary>Spielt.</summary>
    Playing,

    /// <summary>Spielt und stoppt am nächsten Takt.</summary>
    StopQueued,
}

/// <summary>Ein Slot (Spur × Szene) im Clip-Launcher.</summary>
public sealed class LauncherSlotViewModel : ObservableObject
{
    private readonly ClipLauncherViewModel _launcher;
    private LauncherSlotState _state;
    private double _progress;
    private IReadOnlyList<MenuEntryViewModel> _contextMenu = [];

    private bool _isDropTarget;

    internal LauncherSlotViewModel(ClipLauncherViewModel launcher, TrackViewModel track, int sceneIndex)
    {
        _launcher = launcher;
        Track = track;
        SceneIndex = sceneIndex;
        LaunchCommand = new RelayCommand(() => _launcher.LaunchSlot(this));
        EditCommand = new RelayCommand(() => _launcher.EditSlot(this));
    }

    /// <summary>Doppelklick: Noten-Clip im Editor bearbeiten bzw. im leeren Slot einer Noten-Spur einen neuen anlegen.</summary>
    public IRelayCommand EditCommand { get; }

    /// <summary>Spur.</summary>
    public TrackViewModel Track { get; }

    /// <summary>Szene.</summary>
    public int SceneIndex { get; }

    /// <summary>Gespeicherter Slot; null = leer.</summary>
    public LauncherSlotDefinition? Definition => Track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == SceneIndex);

    /// <summary>True mit Clip.</summary>
    public bool HasClip => Definition is not null;

    /// <summary>Name des Clips.</summary>
    public string Name => Definition?.Clip.Name ?? string.Empty;

    /// <summary>Länge als Text („4 Takte“).</summary>
    public string LengthText => Definition is { } slot ? _launcher.FormatLength(slot.Clip.LengthBeats) : string.Empty;

    /// <summary>True für Audio-Clips.</summary>
    public bool IsAudio => Definition?.Clip.IsAudio == true;

    /// <summary>Spurfarbe.</summary>
    public string ColorResourceKey => Track.ColorResourceKey;

    /// <summary>Zustand.</summary>
    public LauncherSlotState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsPlaying));
                OnPropertyChanged(nameof(IsQueued));
                OnPropertyChanged(nameof(StateGlyph));
            }
        }
    }

    /// <summary>True, solange der Clip spielt.</summary>
    public bool IsPlaying => _state is LauncherSlotState.Playing or LauncherSlotState.StopQueued;

    /// <summary>True, solange der Start oder Stopp wartet (blinkt).</summary>
    public bool IsQueued => _state is LauncherSlotState.Queued or LauncherSlotState.StopQueued;

    /// <summary>Symbol: ▶ spielt, ▷ wartet, ■ gestoppt (leer: nichts).</summary>
    public string StateGlyph => _state switch
    {
        LauncherSlotState.Playing => "▶",
        LauncherSlotState.Queued or LauncherSlotState.StopQueued => "▷",
        LauncherSlotState.Stopped => "■",
        _ => string.Empty,
    };

    /// <summary>Fortschritt im Clip (0 … 1).</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    /// <summary>True, während ein Loop aus dem Browser über diesem Slot schwebt und hier abgelegt werden kann.</summary>
    public bool IsDropTarget
    {
        get => _isDropTarget;
        set => SetProperty(ref _isDropTarget, value);
    }

    /// <summary>Starten (oder stoppen, wenn er spielt).</summary>
    public IRelayCommand LaunchCommand { get; }

    /// <summary>Kontextmenü.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu
    {
        get => _contextMenu;
        internal set => SetProperty(ref _contextMenu, value);
    }

    /// <summary>Hilfe-/Tooltip-Text.</summary>
    public string ToolTipText => _launcher.DescribeSlot(this);

    internal void Update(PlaybackEngine engine)
    {
        LauncherState launcherState = Track.Runtime.Launcher;
        MidiClipDefinition? clip = Definition?.Clip;
        if (clip is null)
        {
            State = LauncherSlotState.Empty;
            Progress = 0;
            return;
        }

        bool isActive = ReferenceEquals(launcherState.ActiveClip, clip);
        bool isPending = ReferenceEquals(launcherState.PendingClip, clip);
        State = isActive
            ? launcherState.IsStopPending || (launcherState.PendingClip is not null && !isPending) ? LauncherSlotState.StopQueued : LauncherSlotState.Playing
            : isPending ? LauncherSlotState.Queued : LauncherSlotState.Stopped;
        Progress = isActive ? launcherState.Progress(engine.PositionSamples, engine.SamplesPerBeat) : 0;
    }

    internal void RefreshDefinition()
    {
        OnPropertyChanged(nameof(Definition));
        OnPropertyChanged(nameof(HasClip));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(LengthText));
        OnPropertyChanged(nameof(IsAudio));
        OnPropertyChanged(nameof(ToolTipText));
        OnPropertyChanged(nameof(ColorResourceKey));
    }
}

/// <summary>Eine Spalte (Spur) im Clip-Launcher.</summary>
public sealed class LauncherTrackColumnViewModel
{
    internal LauncherTrackColumnViewModel(ClipLauncherViewModel launcher, TrackViewModel track, int sceneCount)
    {
        Track = track;
        Slots = [.. Enumerable.Range(0, sceneCount).Select(scene => new LauncherSlotViewModel(launcher, track, scene))];
        StopCommand = new RelayCommand(() => launcher.StopTrack(track));
    }

    /// <summary>Spur.</summary>
    public TrackViewModel Track { get; }

    /// <summary>Slots je Szene.</summary>
    public IReadOnlyList<LauncherSlotViewModel> Slots { get; }

    /// <summary>Spur stoppen.</summary>
    public IRelayCommand StopCommand { get; }
}

/// <summary>Eine Szene (Zeile).</summary>
public sealed class LauncherSceneViewModel : ObservableObject
{
    private readonly ClipLauncherViewModel _launcher;
    private bool _isEditing;
    private string _editName = string.Empty;

    internal LauncherSceneViewModel(ClipLauncherViewModel launcher, int index, string name, string colorToken)
    {
        _launcher = launcher;
        Index = index;
        Name = name;
        ColorToken = colorToken;
        LaunchCommand = new RelayCommand(() => launcher.LaunchScene(index));
        BeginRenameCommand = new RelayCommand(BeginRename);
        CommitRenameCommand = new RelayCommand(CommitRename);
        CancelRenameCommand = new RelayCommand(() => IsEditing = false);
    }

    /// <summary>Index.</summary>
    public int Index { get; }

    /// <summary>Name („Szene 1“ oder eigener Name).</summary>
    public string Name { get; }

    /// <summary>Eigene Farbe (Token); leer = keine.</summary>
    public string ColorToken { get; }

    /// <summary>True mit eigener Farbe.</summary>
    public bool HasColor => ColorToken.Length > 0;

    /// <summary>Ressourcenschlüssel der Farbe.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(ColorToken);

    /// <summary>Alle Clips der Szene starten.</summary>
    public IRelayCommand LaunchCommand { get; }

    /// <summary>Kontextmenü: umbenennen, duplizieren, einfügen, aus dem Loop-Bereich füllen, löschen.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu => _launcher.BuildSceneMenu(this);

    /// <summary>Name wird gerade bearbeitet (Feld statt Knopf).</summary>
    public bool IsEditing
    {
        get => _isEditing;
        private set => SetProperty(ref _isEditing, value);
    }

    /// <summary>Name im Eingabefeld.</summary>
    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value ?? string.Empty);
    }

    /// <summary>Umbenennen beginnen (Doppelklick, Menü, F2).</summary>
    public IRelayCommand BeginRenameCommand { get; }

    /// <summary>Neuen Namen übernehmen (Eingabe, Fokus verlassen).</summary>
    public IRelayCommand CommitRenameCommand { get; }

    /// <summary>Umbenennen abbrechen (Esc).</summary>
    public IRelayCommand CancelRenameCommand { get; }

    private void BeginRename()
    {
        EditName = Name;
        IsEditing = true;
    }

    private void CommitRename()
    {
        if (!_isEditing)
        {
            return;
        }

        IsEditing = false;
        _launcher.RenameScene(Index, _editName);
    }
}

/// <summary>
/// Clip-Launcher (Experte): Szenen × Spuren, Start und Stopp taktgenau, Szenen auf einmal, zurück zum Arrangement.
/// Slots werden über das Kontextmenü gefüllt (ausgewählten Arrangement-Clip hierher kopieren), Änderungen sind rückgängig
/// zu machen.
/// </summary>
public sealed class ClipLauncherViewModel : ObservableObject
{
    private readonly Func<PlaybackEngine?> _engine;
    private readonly Func<ProjectDocument> _project;
    private readonly Func<ClipViewModel?> _selectedClip;
    private readonly Action<TrackViewModel, MidiClipDefinition> _insertIntoArrangement;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private IReadOnlyList<TrackViewModel> _tracks = [];

    /// <summary>Erzeugt den Launcher.</summary>
    public ClipLauncherViewModel(
        Func<PlaybackEngine?> engine,
        Func<ProjectDocument> project,
        Func<ClipViewModel?> selectedClip,
        Action<TrackViewModel, MidiClipDefinition> insertIntoArrangement,
        ILocalizationService localizationService,
        UndoHistory undoHistory)
    {
        _engine = engine;
        _project = project;
        _selectedClip = selectedClip;
        _insertIntoArrangement = insertIntoArrangement;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        StopAllCommand = new RelayCommand(StopAll);
        AddSceneCommand = new RelayCommand(AddScene);
    }

    /// <summary>Szenen.</summary>
    public ObservableCollection<LauncherSceneViewModel> Scenes { get; } = [];

    /// <summary>Spalten je Spur (gleiche Reihenfolge wie die Spurköpfe).</summary>
    public ObservableCollection<LauncherTrackColumnViewModel> Columns { get; } = [];

    /// <summary>Anzahl der Szenen (Spalten der Slot-Raster).</summary>
    public int SceneCount => Scenes.Count;

    /// <summary>Alle stoppen – zurück zum Arrangement.</summary>
    public IRelayCommand StopAllCommand { get; }

    /// <summary>Szene hinzufügen.</summary>
    public IRelayCommand AddSceneCommand { get; }

    /// <summary>Ein Noten-Clip soll im Editor geöffnet werden (Spur, Szene); das Hauptfenster öffnet die Piano-Roll.</summary>
    public Action<TrackViewModel, int>? EditRequested { get; set; }

    /// <summary>Bereitet die Kopie eines Clips für die Schleife vor, bevor sie in einen Slot kommt (AF Rondo).</summary>
    public Action<MidiClipDefinition>? ClipPreparer { get; set; }

    /// <summary>In einem leeren Slot soll ein Rondo-Clip entstehen.</summary>
    public Action<LauncherSlotViewModel>? NewRondoRequested { get; set; }

    /// <summary>Slots einer Spur wurden von außen ersetzt (Rückgängig/Wiederholen) – ein offener Editor lädt neu.</summary>
    public event EventHandler<TrackViewModel>? SlotsRestored;

    /// <summary>Szenen wurden umgebaut (gelöscht, eingefügt, Rückgängig) – ein offener Launcher-Editor schließt.</summary>
    public event EventHandler? ScenesRestructured;

    /// <summary>Name einer Szene („Intro“ oder „Szene 3“).</summary>
    public string SceneName(int sceneIndex) => (uint)sceneIndex < (uint)Scenes.Count ? Scenes[sceneIndex].Name : string.Empty;

    /// <summary>Doppelklick bzw. „Im Editor bearbeiten“: vorhandenen Noten-Clip öffnen, im leeren Slot einen Takt anlegen.</summary>
    public void EditSlot(LauncherSlotViewModel slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (slot.Track.IsAudioTrack || slot.IsAudio)
        {
            return;
        }

        if (!slot.HasClip)
        {
            CreateEmptyClip(slot, bars: 1);
            return;
        }

        EditRequested?.Invoke(slot.Track, slot.SceneIndex);
    }

    /// <summary>Neuer leerer Noten-Clip im Slot (ein Rückgängig-Schritt), gleich im Editor geöffnet.</summary>
    public void CreateEmptyClip(LauncherSlotViewModel slot, int bars)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (slot.Track.IsAudioTrack)
        {
            return;
        }

        int beatsPerBar = MeterMap.FromProject(_project()).StartBeatsPerBar;
        MidiClipDefinition clip = new()
        {
            Name = string.Format(_localizationService.CurrentCulture, _localizationService["Launcher_NewClipName"], slot.Track.Name, SceneName(slot.SceneIndex)),
            LengthBeats = Math.Max(1, bars) * beatsPerBar,
        };
        SetSlot(slot, clip, "Edit_LauncherNewClip");
        EditRequested?.Invoke(slot.Track, slot.SceneIndex);
    }

    /// <summary>
    /// Übernimmt die im Editor bearbeitete Kopie als neuen Inhalt des Slots (ein Rückgängig-Schritt). Läuft der Clip,
    /// spielt die neue Fassung sofort in derselben Phase weiter.
    /// </summary>
    public void CommitEditedClip(TrackViewModel track, int sceneIndex, MidiClipDefinition editedClip, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(editedClip);
        List<LauncherSlotDefinition> slots = track.Runtime.Definition.LauncherSlots;
        if (slots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex) is not LauncherSlotDefinition definition)
        {
            return;
        }

        MidiClipDefinition replacement = editedClip.Clone();
        replacement.StartBeat = 0;
        if (Editing.ClipSnapshots.AreEquivalent([definition.Clip], [replacement]))
        {
            return;
        }

        List<LauncherSlotDefinition> before = [.. slots.Select(item => item.Clone())];
        MidiClipDefinition previousClip = definition.Clip;
        definition.Clip = replacement;
        _engine()?.ReplaceLauncherClip(track.Runtime, previousClip, replacement);
        List<LauncherSlotDefinition> after = [.. slots.Select(item => item.Clone())];
        _undoHistory.Record(new LauncherSlotsEdit(this, track, before, after, descriptionKey));
        RefreshTrack(track);
    }

    /// <summary>Szene umbenennen (leer = Standardname; rückgängig zu machen).</summary>
    public void RenameScene(int sceneIndex, string name)
    {
        ProjectDocument project = _project();
        if ((uint)sceneIndex >= (uint)project.Scenes.Count)
        {
            return;
        }

        string trimmed = name.Trim();
        string previous = project.Scenes[sceneIndex].Name;
        if (trimmed == previous || trimmed == Scenes[sceneIndex].Name)
        {
            return;
        }

        RecordScenes("Edit_LauncherRenameScene", () => project.Scenes[sceneIndex].Name = trimmed);
    }

    /// <summary>Farbe einer Szene setzen (gleiche Farbe noch einmal = keine Farbe; rückgängig zu machen).</summary>
    public void SetSceneColor(int sceneIndex, string colorToken)
    {
        ProjectDocument project = _project();
        if ((uint)sceneIndex >= (uint)project.Scenes.Count)
        {
            return;
        }

        string newToken = string.Equals(project.Scenes[sceneIndex].ColorToken, colorToken, StringComparison.Ordinal) ? string.Empty : colorToken ?? string.Empty;
        RecordScenes("Edit_LauncherSceneColor", () => project.Scenes[sceneIndex].ColorToken = newToken);
    }

    /// <summary>Spurname oder -farbe geändert: Slots neu zeichnen.</summary>
    public void RefreshTrackAppearance(TrackViewModel track) => RefreshTrack(track);

    /// <summary>Szene löschen: ihre Clips gehen mit, die folgenden Szenen rücken nach.</summary>
    public void DeleteScene(int sceneIndex)
    {
        ProjectDocument project = _project();
        if ((uint)sceneIndex >= (uint)project.Scenes.Count || project.Scenes.Count <= 1)
        {
            return;
        }

        StopAll();
        RecordScenes("Edit_LauncherDeleteScene", () =>
        {
            project.Scenes.RemoveAt(sceneIndex);
            foreach (TrackViewModel track in _tracks)
            {
                List<LauncherSlotDefinition> slots = track.Runtime.Definition.LauncherSlots;
                slots.RemoveAll(slot => slot.SceneIndex == sceneIndex);
                slots.Where(slot => slot.SceneIndex > sceneIndex).ToList().ForEach(slot => slot.SceneIndex--);
            }
        });
    }

    /// <summary>Szene duplizieren (Kopie direkt dahinter, mit allen Clips).</summary>
    public void DuplicateScene(int sceneIndex) => InsertScene(sceneIndex + 1, copyFrom: sceneIndex);

    /// <summary>Leere Szene an einer Stelle einfügen (bzw. als Kopie einer Szene).</summary>
    public void InsertScene(int sceneIndex, int copyFrom = -1)
    {
        ProjectDocument project = _project();
        int insertAt = Math.Clamp(sceneIndex, 0, project.Scenes.Count);
        RecordScenes(copyFrom >= 0 ? "Edit_LauncherDuplicateScene" : "Edit_LauncherAddScene", () =>
        {
            string name = copyFrom >= 0 && copyFrom < Scenes.Count
                ? string.Format(_localizationService.CurrentCulture, _localizationService["Launcher_SceneCopyName"], Scenes[copyFrom].Name)
                : string.Empty;
            string colorToken = copyFrom >= 0 && copyFrom < project.Scenes.Count ? project.Scenes[copyFrom].ColorToken : string.Empty;
            project.Scenes.Insert(insertAt, new SceneDefinition { Name = name, ColorToken = colorToken });
            foreach (TrackViewModel track in _tracks)
            {
                List<LauncherSlotDefinition> slots = track.Runtime.Definition.LauncherSlots;
                int sourceScene = copyFrom >= insertAt ? copyFrom + 1 : copyFrom;
                slots.Where(slot => slot.SceneIndex >= insertAt).ToList().ForEach(slot => slot.SceneIndex++);
                if (copyFrom >= 0 && slots.FirstOrDefault(slot => slot.SceneIndex == sourceScene) is LauncherSlotDefinition source)
                {
                    LauncherSlotDefinition copy = source.Clone();
                    copy.SceneIndex = insertAt;
                    slots.Add(copy);
                }
            }
        });
    }

    /// <summary>
    /// Füllt einen Slot aus dem Arrangement: alle Noten der Spur im Bereich (MIDI) bzw. der Audio-Clip, der dort beginnt.
    /// </summary>
    public bool CaptureRange(LauncherSlotViewModel slot, double startBeat, double endBeat)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (endBeat - startBeat < 1e-6)
        {
            return false;
        }

        TrackDefinition track = slot.Track.Runtime.Definition;
        MidiClipDefinition? captured;
        if (slot.Track.IsAudioTrack)
        {
            captured = track.Clips.Where(clip => clip.IsAudio && clip.StartBeat < endBeat && clip.StartBeat + clip.LengthBeats > startBeat)
                .OrderBy(clip => Math.Abs(clip.StartBeat - startBeat)).FirstOrDefault()?.Clone();
        }
        else
        {
            List<NoteDefinition> notes = [];
            foreach (MidiClipDefinition clip in track.Clips.Where(clip => !clip.IsAudio))
            {
                foreach (NoteDefinition note in clip.Notes)
                {
                    double absoluteStart = clip.StartBeat + note.StartBeat;
                    if (absoluteStart >= startBeat - 1e-9 && absoluteStart < endBeat - 1e-9 && note.StartBeat < clip.LengthBeats)
                    {
                        NoteDefinition copy = note.Clone();
                        copy.StartBeat = absoluteStart - startBeat;
                        copy.LengthBeats = Math.Min(copy.LengthBeats, endBeat - absoluteStart);
                        notes.Add(copy);
                    }
                }
            }

            captured = notes.Count == 0 ? null : new MidiClipDefinition
            {
                Name = track.Name,
                LengthBeats = endBeat - startBeat,
                Notes = [.. notes.OrderBy(note => note.StartBeat)],
            };
        }

        if (captured is null)
        {
            return false;
        }

        SetSlot(slot, captured, "Edit_LauncherSetClip");
        return true;
    }

    /// <summary>Füllt alle Slots einer Szene aus dem Loop-Bereich des Arrangements.</summary>
    public int CaptureSceneFromLoop(int sceneIndex)
    {
        ProjectDocument project = _project();
        (double start, double end) = LoopRange(project);
        int filled = 0;
        foreach (LauncherTrackColumnViewModel column in Columns)
        {
            if ((uint)sceneIndex < (uint)column.Slots.Count && CaptureRange(column.Slots[sceneIndex], start, end))
            {
                filled++;
            }
        }

        return filled;
    }

    /// <summary>Menü einer Szene.</summary>
    internal IReadOnlyList<MenuEntryViewModel> BuildSceneMenu(LauncherSceneViewModel scene) =>
    [
        MenuEntryViewModel.Item(_localizationService["Launcher_LaunchScene"], scene.LaunchCommand),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(_localizationService["Launcher_RenameScene"], scene.BeginRenameCommand),
        MenuEntryViewModel.Submenu(_localizationService["Menu_Color"], TrackColorPalette.Menu(_localizationService, scene.ColorToken, token => SetSceneColor(scene.Index, token))),
        MenuEntryViewModel.Item(_localizationService["Launcher_CaptureSceneFromLoop"], new RelayCommand(() => CaptureSceneFromLoop(scene.Index))),
        MenuEntryViewModel.Item(_localizationService["Launcher_DuplicateScene"], new RelayCommand(() => DuplicateScene(scene.Index))),
        MenuEntryViewModel.Item(_localizationService["Launcher_InsertSceneBefore"], new RelayCommand(() => InsertScene(scene.Index))),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(_localizationService["Launcher_DeleteScene"], new RelayCommand(() => DeleteScene(scene.Index), () => Scenes.Count > 1)),
    ];

    // Loop-Bereich, sonst der erste Takt-Abschnitt von vier Takten ab der Abspielposition.
    private (double Start, double End) LoopRange(ProjectDocument project)
    {
        if (project.LoopEndBeat - project.LoopStartBeat > 1e-6)
        {
            return (project.LoopStartBeat, project.LoopEndBeat);
        }

        int beatsPerBar = MeterMap.FromProject(project).StartBeatsPerBar;
        double position = _engine()?.PositionBeats ?? 0.0;
        double barStart = Math.Floor(position / beatsPerBar) * beatsPerBar;
        return (barStart, barStart + (4 * beatsPerBar));
    }

    // Szenen ändern sich (Zahl, Namen, Slot-Zuordnung) – ein Rückgängig-Schritt für alles.
    private void RecordScenes(string descriptionKey, Action change)
    {
        ScenesSnapshot before = ScenesSnapshot.Take(_project(), _tracks);
        change();
        ScenesSnapshot after = ScenesSnapshot.Take(_project(), _tracks);
        _undoHistory.Record(new LauncherScenesEdit(this, before, after, descriptionKey));
        Load(_tracks);
        if (descriptionKey is not "Edit_LauncherRenameScene" and not "Edit_LauncherSceneColor")
        {
            ScenesRestructured?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void RestoreScenes(ScenesSnapshot snapshot)
    {
        StopAll();
        snapshot.ApplyTo(_project(), _tracks);
        Load(_tracks);
        ScenesRestructured?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>True, solange mindestens ein Launcher-Clip spielt („Zurück zum Arrangement“ hervorheben).</summary>
    public bool IsAnyPlaying => _engine()?.IsAnyLauncherActive == true;

    /// <summary>Baut Szenen und Slots für die Spuren neu auf.</summary>
    public void Load(IReadOnlyList<TrackViewModel> tracks)
    {
        _tracks = tracks;
        ProjectDocument project = _project();
        if (project.Scenes.Count == 0)
        {
            // Neues Projekt: vier Szenen wie im Entwurf; danach bestimmt der Nutzer die Zahl (auch weniger).
            project.EnsureScenes();
        }

        Scenes.Clear();
        for (int index = 0; index < project.Scenes.Count; index++)
        {
            // Ohne eigenen Namen: die ersten vier wie im Entwurf (Intro, Drop, Break, Drop 2), danach „Szene N“.
            string name = project.Scenes[index].Name is { Length: > 0 } custom
                ? custom
                : index < 4
                    ? _localizationService["Launcher_DefaultScene" + (index + 1).ToString(CultureInfo.InvariantCulture)]
                    : string.Format(_localizationService.CurrentCulture, _localizationService["Launcher_SceneName"], index + 1);
            Scenes.Add(new LauncherSceneViewModel(this, index, name, project.Scenes[index].ColorToken ?? string.Empty));
        }

        Columns.Clear();
        foreach (TrackViewModel track in tracks)
        {
            LauncherTrackColumnViewModel column = new(this, track, project.Scenes.Count);
            Columns.Add(column);
            track.LauncherColumn = column;
        }

        OnPropertyChanged(nameof(SceneCount));

        foreach (LauncherSlotViewModel slot in Columns.SelectMany(column => column.Slots))
        {
            slot.ContextMenu = BuildContextMenu(slot);
        }

        PrewarmAudio();
    }

    /// <summary>Pro Bild: Zustände und Fortschritt.</summary>
    public void Tick()
    {
        if (_engine() is not PlaybackEngine engine)
        {
            return;
        }

        foreach (LauncherTrackColumnViewModel column in Columns)
        {
            foreach (LauncherSlotViewModel slot in column.Slots)
            {
                slot.Update(engine);
            }
        }

        OnPropertyChanged(nameof(IsAnyPlaying));
    }

    /// <summary>Startet einen Slot (spielt er schon, wird er gestoppt; leer = Spur stoppen).</summary>
    public void LaunchSlot(LauncherSlotViewModel slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (_engine() is not PlaybackEngine engine)
        {
            return;
        }

        if (slot.Definition is not LauncherSlotDefinition definition)
        {
            engine.StopLauncher(slot.Track.Runtime);
        }
        else if (slot.State == LauncherSlotState.Playing)
        {
            engine.StopLauncher(slot.Track.Runtime);
        }
        else
        {
            AudioClipPlayback? playback = definition.Clip.IsAudio ? engine.CreatePlayback(definition.Clip) : null;
            engine.Launch(slot.Track.Runtime, definition.Clip, playback);
        }

        Tick();
    }

    /// <summary>Startet alle Clips einer Szene; Spuren ohne Clip in der Szene stoppen.</summary>
    public void LaunchScene(int sceneIndex)
    {
        if (_engine() is not PlaybackEngine engine)
        {
            return;
        }

        foreach (LauncherTrackColumnViewModel column in Columns)
        {
            LauncherSlotViewModel slot = column.Slots[sceneIndex];
            if (slot.Definition is LauncherSlotDefinition definition)
            {
                engine.Launch(slot.Track.Runtime, definition.Clip, definition.Clip.IsAudio ? engine.CreatePlayback(definition.Clip) : null);
            }
            else
            {
                engine.StopLauncher(slot.Track.Runtime);
            }
        }

        Tick();
    }

    /// <summary>Stoppt den Launcher einer Spur.</summary>
    public void StopTrack(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        _engine()?.StopLauncher(track.Runtime);
        Tick();
    }

    /// <summary>Stoppt alles – die Spuren spielen wieder das Arrangement.</summary>
    public void StopAll()
    {
        if (_engine() is PlaybackEngine engine)
        {
            foreach (TrackViewModel track in _tracks)
            {
                engine.StopLauncher(track.Runtime);
            }
        }

        Tick();
    }

    /// <summary>Legt einen Clip in einen Slot (Rückgängig-Schritt).</summary>
    public void SetSlot(LauncherSlotViewModel slot, MidiClipDefinition? clip, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(slot);
        TrackDefinition track = slot.Track.Runtime.Definition;
        List<LauncherSlotDefinition> before = [.. track.LauncherSlots.Select(item => item.Clone())];
        track.LauncherSlots.RemoveAll(item => item.SceneIndex == slot.SceneIndex);
        if (clip is not null)
        {
            MidiClipDefinition copy = clip.Clone();
            ClipPreparer?.Invoke(copy);
            copy.StartBeat = 0;
            track.LauncherSlots.Add(new LauncherSlotDefinition { SceneIndex = slot.SceneIndex, Clip = copy });
        }

        List<LauncherSlotDefinition> after = [.. track.LauncherSlots.Select(item => item.Clone())];
        _undoHistory.Record(new LauncherSlotsEdit(this, slot.Track, before, after, descriptionKey));
        RefreshTrack(slot.Track);
        PrewarmAudio();
    }

    /// <summary>True, wenn der Slot den Clip aufnehmen kann: Audio-Clips nur auf Audiospuren, Noten-Clips nur auf Instrument-Spuren.</summary>
    public static bool CanReceive(LauncherSlotViewModel slot, MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(clip);
        return slot.Track.IsAudioTrack == clip.IsAudio;
    }

    /// <summary>
    /// Legt eine Kopie eines Clips aus dem Arrangement in einen Slot (Ziehen aus der Spur). Der Clip im Arrangement
    /// bleibt, wo er ist; ein Clip, der schon im Slot liegt, wird ersetzt. Ein Rückgängig-Schritt.
    /// </summary>
    /// <returns>False, wenn der Slot den Clip nicht aufnehmen kann.</returns>
    public bool DropClip(LauncherSlotViewModel slot, ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(clip);
        if (!CanReceive(slot, clip.Definition))
        {
            return false;
        }

        SetSlot(slot, clip.Definition, "Edit_ClipToLauncher");
        return true;
    }

    /// <summary>
    /// Legt eine Kopie des Clips eines Slots in einen anderen Slot (Ziehen von Slot zu Slot). Ein Rückgängig-Schritt.
    /// </summary>
    /// <returns>False, wenn die Quelle leer ist, Quelle und Ziel derselbe Slot sind oder die Art nicht passt.</returns>
    public bool CopySlot(LauncherSlotViewModel source, LauncherSlotViewModel target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (ReferenceEquals(source, target) || source.Definition is not { } filled || !CanReceive(target, filled.Clip))
        {
            return false;
        }

        SetSlot(target, filled.Clip, "Edit_ClipToLauncher");
        return true;
    }

    /// <summary>
    /// Legt eine Kopie des Clips eines Slots ins Arrangement (Ziehen aus dem Launcher in eine Spur). Der Slot bleibt
    /// belegt. Ein Rückgängig-Schritt.
    /// </summary>
    /// <returns>Der neue Clip; null, wenn der Slot leer ist oder die Spur ihn nicht aufnehmen kann.</returns>
    public static ClipViewModel? DropSlotOnTrack(LauncherSlotViewModel slot, TrackViewModel target, double startBeat)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(target);
        if (slot.Definition is not { } filled || target.IsAudioTrack != filled.Clip.IsAudio)
        {
            return null;
        }

        MidiClipDefinition copy = filled.Clip.Clone();
        copy.StartBeat = Math.Max(0.0, startBeat);
        return target.AddClip(copy, "Edit_LauncherToTrack");
    }

    /// <summary>Übernimmt Slots (Rückgängig/Wiederholen).</summary>
    internal void RestoreSlots(TrackViewModel track, List<LauncherSlotDefinition> slots)
    {
        // Ein laufender Clip spielt in seiner wiederhergestellten Fassung weiter; ist sein Slot leer, stoppt er.
        List<LauncherSlotDefinition> previous = [.. track.Runtime.Definition.LauncherSlots];
        track.Runtime.Definition.LauncherSlots.Clear();
        track.Runtime.Definition.LauncherSlots.AddRange(slots.Select(slot => slot.Clone()));
        if (_engine() is PlaybackEngine engine)
        {
            MidiClipDefinition? active = track.Runtime.Launcher.ActiveClip ?? track.Runtime.Launcher.PendingClip;
            LauncherSlotDefinition? activeSlot = previous.FirstOrDefault(slot => ReferenceEquals(slot.Clip, active));
            LauncherSlotDefinition? restored = activeSlot is null ? null : track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == activeSlot.SceneIndex);
            if (activeSlot is not null && restored is not null && restored.Clip.IsAudio == activeSlot.Clip.IsAudio && !restored.Clip.IsAudio)
            {
                engine.ReplaceLauncherClip(track.Runtime, activeSlot.Clip, restored.Clip);
            }
            else if (active is not null)
            {
                engine.StopLauncher(track.Runtime);
            }
        }

        RefreshTrack(track);
        SlotsRestored?.Invoke(this, track);
    }

    /// <summary>„4 Takte“.</summary>
    public string FormatLength(double lengthBeats)
    {
        double bars = lengthBeats / MeterMap.FromProject(_project()).StartBeatsPerBar;
        return Math.Abs(bars - Math.Round(bars)) < 1e-6
            ? string.Format(_localizationService.CurrentCulture, _localizationService[Math.Round(bars) == 1 ? "Loops_Bar" : "Loops_Bars"], Math.Round(bars))
            : lengthBeats.ToString("0.##", _localizationService.CurrentCulture) + " " + _localizationService["Unit_Beats"];
    }

    // „Takt 9“.
    private string BarText(double beat)
        => string.Format(_localizationService.CurrentCulture, _localizationService["Launcher_BarNumber"], (int)Math.Floor(beat / MeterMap.FromProject(_project()).StartBeatsPerBar) + 1);

    /// <summary>Tooltip eines Slots.</summary>
    public string DescribeSlot(LauncherSlotViewModel slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return slot.HasClip
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Launcher_SlotToolTip"], slot.Name, slot.LengthText)
            : _localizationService["Launcher_EmptySlotToolTip"];
    }

    /// <summary>Sprache gewechselt.</summary>
    public void RefreshLocalization() => Load(_tracks);

    private void RefreshTrack(TrackViewModel track)
    {
        foreach (LauncherSlotViewModel slot in Columns.Where(column => ReferenceEquals(column.Track, track)).SelectMany(column => column.Slots))
        {
            slot.RefreshDefinition();
            slot.ContextMenu = BuildContextMenu(slot);
        }

        Tick();
    }

    private void AddScene() => InsertScene(_project().Scenes.Count);

    private List<MenuEntryViewModel> BuildContextMenu(LauncherSlotViewModel slot)
    {
        // Belegen: ausgewählter Clip, ein Clip dieser Spur aus dem Arrangement, oder der Loop-Bereich (alle Noten).
        TrackDefinition track = slot.Track.Runtime.Definition;
        List<MenuEntryViewModel> trackClips = [.. track.Clips
            .Where(clip => clip.IsAudio == slot.Track.IsAudioTrack)
            .OrderBy(clip => clip.StartBeat)
            .Take(40)
            .Select(clip => MenuEntryViewModel.Item(
                string.Format(_localizationService.CurrentCulture, _localizationService["Launcher_ArrangementClipEntry"], clip.Name.Length > 0 ? clip.Name : track.Name, BarText(clip.StartBeat), FormatLength(clip.LengthBeats)),
                new RelayCommand(() => SetSlot(slot, clip, "Edit_LauncherSetClip"))))];
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_localizationService["Launcher_CopySelectedClip"], new RelayCommand(
                () =>
                {
                    if (_selectedClip() is ClipViewModel selected && selected.IsAudio == slot.Track.IsAudioTrack)
                    {
                        SetSlot(slot, selected.Definition, "Edit_LauncherSetClip");
                    }
                },
                () => _selectedClip() is ClipViewModel selected && selected.IsAudio == slot.Track.IsAudioTrack)),
            trackClips.Count > 0
                ? MenuEntryViewModel.Submenu(_localizationService["Launcher_FromArrangement"], trackClips)
                : MenuEntryViewModel.Item(_localizationService["Launcher_NoArrangementClips"], new RelayCommand(() => { }, () => false)),
            MenuEntryViewModel.Item(_localizationService["Launcher_CaptureLoop"], new RelayCommand(() =>
            {
                (double start, double end) = LoopRange(_project());
                CaptureRange(slot, start, end);
            })),
        ];
        if (!slot.Track.IsAudioTrack)
        {
            // Noten-Clips: im Editor bearbeiten bzw. leer anlegen (1, 2 oder 4 Takte).
            entries.Insert(0, slot.HasClip
                ? MenuEntryViewModel.Item(_localizationService["Launcher_EditClip"], new RelayCommand(() => EditSlot(slot)))
                : MenuEntryViewModel.Submenu(_localizationService["Launcher_NewClip"],
                [
                    MenuEntryViewModel.Item(FormatLength(MeterMap.FromProject(_project()).StartBeatsPerBar), new RelayCommand(() => CreateEmptyClip(slot, 1))),
                    MenuEntryViewModel.Item(FormatLength(2 * MeterMap.FromProject(_project()).StartBeatsPerBar), new RelayCommand(() => CreateEmptyClip(slot, 2))),
                    MenuEntryViewModel.Item(FormatLength(4 * MeterMap.FromProject(_project()).StartBeatsPerBar), new RelayCommand(() => CreateEmptyClip(slot, 4))),
                ]));
            if (!slot.HasClip)
            {
                entries.Insert(1, MenuEntryViewModel.Item(_localizationService["Launcher_NewRondo"], new RelayCommand(() => NewRondoRequested?.Invoke(slot), () => NewRondoRequested is not null)));
            }

            entries.Insert(slot.HasClip ? 1 : 2, MenuEntryViewModel.Separator());
        }

        if (slot.Definition is LauncherSlotDefinition definition)
        {
            entries.Add(MenuEntryViewModel.Item(_localizationService["Launcher_InsertIntoArrangement"], new RelayCommand(() => _insertIntoArrangement(slot.Track, definition.Clip.Clone()))));
            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(_localizationService["Launcher_DeleteClip"], new RelayCommand(() => SetSlot(slot, null, "Edit_LauncherDeleteClip"))));
        }

        return entries;
    }

    // Audio-Slots vorab rechnen (Time-Stretch), damit der Start nicht wartet.
    private void PrewarmAudio()
    {
        if (_engine() is not PlaybackEngine engine)
        {
            return;
        }

        List<MidiClipDefinition> audioClips = [.. _tracks.SelectMany(track => track.Runtime.Definition.LauncherSlots).Select(slot => slot.Clip).Where(clip => clip.IsAudio)];
        if (audioClips.Count > 0)
        {
            _ = Task.Run(() =>
            {
                foreach (MidiClipDefinition clip in audioClips)
                {
                    engine.CreatePlayback(clip);
                }
            });
        }
    }
}

/// <summary>Szenen und Slot-Zuordnung aller Spuren (für Rückgängig).</summary>
internal sealed class ScenesSnapshot
{
    private readonly List<SceneDefinition> _scenes;
    private readonly Dictionary<Guid, List<LauncherSlotDefinition>> _slots;

    private ScenesSnapshot(List<SceneDefinition> scenes, Dictionary<Guid, List<LauncherSlotDefinition>> slots)
    {
        _scenes = scenes;
        _slots = slots;
    }

    public static ScenesSnapshot Take(ProjectDocument project, IReadOnlyList<TrackViewModel> tracks) => new(
        [.. project.Scenes.Select(scene => new SceneDefinition { Name = scene.Name, ColorToken = scene.ColorToken })],
        tracks.ToDictionary(track => track.Runtime.Definition.Identifier, track => track.Runtime.Definition.LauncherSlots.Select(slot => slot.Clone()).ToList()));

    public void ApplyTo(ProjectDocument project, IReadOnlyList<TrackViewModel> tracks)
    {
        project.Scenes.Clear();
        project.Scenes.AddRange(_scenes.Select(scene => new SceneDefinition { Name = scene.Name, ColorToken = scene.ColorToken }));
        foreach (TrackViewModel track in tracks)
        {
            if (_slots.TryGetValue(track.Runtime.Definition.Identifier, out List<LauncherSlotDefinition>? slots))
            {
                track.Runtime.Definition.LauncherSlots.Clear();
                track.Runtime.Definition.LauncherSlots.AddRange(slots.Select(slot => slot.Clone()));
            }
        }
    }
}

/// <summary>Rückgängig-Schritt: Szenen (hinzufügen, löschen, umbenennen, duplizieren).</summary>
internal sealed class LauncherScenesEdit(ClipLauncherViewModel launcher, ScenesSnapshot before, ScenesSnapshot after, string descriptionKey) : IUndoableEdit
{
    public string DescriptionKey { get; } = descriptionKey;

    public void Undo() => launcher.RestoreScenes(before);

    public void Redo() => launcher.RestoreScenes(after);
}

/// <summary>Rückgängig-Schritt: Slots einer Spur.</summary>
internal sealed class LauncherSlotsEdit(ClipLauncherViewModel launcher, TrackViewModel track, List<LauncherSlotDefinition> before, List<LauncherSlotDefinition> after, string descriptionKey) : IUndoableEdit
{
    public string DescriptionKey { get; } = descriptionKey;

    public void Undo() => launcher.RestoreSlots(track, before);

    public void Redo() => launcher.RestoreSlots(track, after);
}
