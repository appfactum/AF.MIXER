using System.Collections.ObjectModel;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Tempo;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Umrechnung zwischen Schlägen und Pixeln auf der Zeitleiste.</summary>
public static class TimelineMath
{
    /// <summary>Position in Schlägen → x-Koordinate in Pixeln.</summary>
    public static double BeatToPixel(double beatPosition, double horizontalOffsetBeats, double pixelsPerBeat)
        => (beatPosition - horizontalOffsetBeats) * pixelsPerBeat;

    /// <summary>x-Koordinate in Pixeln → Position in Schlägen.</summary>
    public static double PixelToBeat(double pixelPosition, double horizontalOffsetBeats, double pixelsPerBeat)
        => horizontalOffsetBeats + (pixelPosition / pixelsPerBeat);

    /// <summary>
    /// Sinnvoller Abstand der Taktnummern im Lineal, damit Beschriftungen nicht überlappen
    /// (1, 2, 4, 8 … Takte).
    /// </summary>
    public static int BarLabelInterval(double pixelsPerBeat, int beatsPerBar, double minimumLabelSpacingPixels = 48.0)
    {
        double pixelsPerBar = pixelsPerBeat * beatsPerBar;
        int barInterval = 1;
        while (barInterval * pixelsPerBar < minimumLabelSpacingPixels && barInterval < 1024)
        {
            barInterval *= 2;
        }

        return barInterval;
    }
}

/// <summary>Stand beim Ziehen eines Clips über Spuren hinweg.</summary>
/// <param name="Clip">Der gezogene Clip.</param>
/// <param name="Target">Spur unter der Maus (null: keine).</param>
/// <param name="StartBeat">Stelle, an der der Clip landen würde (am Raster).</param>
/// <param name="IsCopy">True: Strg ist gedrückt – der Clip wird kopiert statt verschoben.</param>
public sealed record ClipDragState(ClipViewModel Clip, TrackViewModel? Target, double StartBeat, bool IsCopy);

/// <summary>Ein Loop wird aus dem Browser über die Spuren gezogen: Name, Länge und wo er landen würde.</summary>
/// <param name="Name">Name des Loops (steht im Phantom-Clip).</param>
/// <param name="LengthBeats">Länge in Schlägen (bei eigenen Dateien zunächst ein Takt, bis die Datei gelesen ist).</param>
/// <param name="Target">Spur unter der Maus (null: keine).</param>
/// <param name="StartBeat">Stelle, an der der Loop landen würde (am Raster).</param>
/// <param name="Notes">Noten des Loops (leer: reine Audiodatei – sie passt nur auf Audiospuren).</param>
/// <param name="IsSoundFile">
/// True für Dateien, die eine Instrument-Spur auch als Klang laden kann (WAV): Instrument-Spuren bleiben neutral.
/// </param>
public sealed record LoopDragState(string Name, double LengthBeats, TrackViewModel? Target, double StartBeat, IReadOnlyList<NoteDefinition> Notes, bool IsSoundFile = false)
{
    /// <summary>True, wenn der Loop Noten hat und damit auch auf Instrument-Spuren passt.</summary>
    public bool HasMidi => Notes.Count > 0;

    /// <summary>
    /// Für einen fertigen Clip (aus dem Clip-Launcher): True = Audio-Clip, False = Noten-Clip; null für Loops aus dem
    /// Browser. Ein Clip passt nur auf Spuren seiner Art.
    /// </summary>
    public bool? IsAudioClip { get; init; }

    /// <summary>
    /// True, wenn die Spur das Gezogene aufnehmen kann. Loops: Audiospuren immer, Instrument-Spuren nur Loops mit Noten.
    /// Fertige Clips: nur Spuren ihrer Art.
    /// </summary>
    public bool Fits(TrackViewModel track) => IsAudioClip is bool isAudio ? track is not null && track.IsAudioTrack == isAudio : track is { IsAudioTrack: true } || HasMidi;
}

/// <summary>Wie eine Spur erscheint, während ein Clip über die Spuren gezogen wird.</summary>
public enum ClipDropKind
{
    /// <summary>Es wird nichts gezogen.</summary>
    None,

    /// <summary>Die Spur kann den Clip aufnehmen.</summary>
    Possible,

    /// <summary>Die Maus ist über dieser Spur und sie kann den Clip aufnehmen: hier landet er.</summary>
    Target,

    /// <summary>Die Spur kann den Clip nicht aufnehmen (Audio-Clip auf Instrument-Spur oder umgekehrt).</summary>
    Forbidden,
}

/// <summary>Ein Song-Abschnitt im Lineal.</summary>
public sealed class SectionViewModel : ObservableObject, IDisposable
{
    private readonly SongSection _section;
    private readonly ILocalizationService _localizationService;
    private readonly EventHandler _cultureChangedHandler;

    /// <summary>Erzeugt die Anzeige eines Abschnitts.</summary>
    public SectionViewModel(SongSection section, ILocalizationService localizationService)
    {
        _section = section;
        _localizationService = localizationService;
        _cultureChangedHandler = (_, _) => OnPropertyChanged(nameof(DisplayName));
        _localizationService.CultureChanged += _cultureChangedHandler;
    }

    /// <summary>Meldet sich von der Sprachumschaltung ab.</summary>
    public void Dispose() => _localizationService.CultureChanged -= _cultureChangedHandler;

    /// <summary>Angezeigter Name: eigener Name oder übersetzter Standardname („Strophe“/„Verse“).</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(_section.CustomName)
        ? _localizationService["Section_" + _section.KindKey]
        : _section.CustomName;

    /// <summary>Beginn in Schlägen.</summary>
    public double StartBeat => _section.StartBeat;

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats => _section.LengthBeats;

    /// <summary>Ressourcenschlüssel der Farbe.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(_section.ColorToken);
}

/// <summary>
/// Arrangement-Ansicht: Zoom, horizontaler Ausschnitt, Abspielposition, Song-Abschnitte und Spuren.
/// </summary>
public sealed class ArrangementViewModel : ObservableObject
{
    private const double MinimumPixelsPerBeat = 4.0;
    private const double MaximumPixelsPerBeat = 240.0;
    private const double ZoomStepFactor = 1.25;
    private const double TrailingSpaceBeats = 16.0;

    private readonly Action<double> _seekToBeat;
    private readonly Action<ClipViewModel> _openClip;
    private readonly Action<TrackViewModel> _selectTrack;
    private IRelayCommand<LoopRange>? _setLoopRangeCommand;
    private RelayCommand<double>? _renameSectionCommand;
    private ClipViewModel? _selectedClip;
    private double _pixelsPerBeat = 28.0;
    private double _horizontalOffsetBeats;
    private double _viewportWidthPixels = 800.0;
    private double _playheadBeat;
    private bool _followPlayhead = true;
    private int _beatsPerBar = 4;
    private MeterMap _meter = MeterMap.Constant(4, 4);
    private double _projectLengthBeats = 64.0;

    /// <summary>Erzeugt das Arrangement-Modell.</summary>
    /// <param name="seekToBeat">Wird aufgerufen, wenn die Abspielposition per Klick gesetzt wird.</param>
    /// <param name="openClip">Öffnet einen Clip im Piano-Roll (Doppelklick).</param>
    /// <param name="selectTrack">Wählt eine Spur aus (Klick auf Spurkopf oder Lane).</param>
    public ArrangementViewModel(Action<double> seekToBeat, Action<ClipViewModel> openClip, Action<TrackViewModel> selectTrack)
    {
        _seekToBeat = seekToBeat;
        _openClip = openClip;
        _selectTrack = selectTrack;
        OpenClipCommand = new RelayCommand<ClipViewModel>(clip =>
        {
            if (clip is not null)
            {
                _openClip(clip);
            }
        });
        SelectTrackCommand = new RelayCommand<TrackViewModel>(track =>
        {
            if (track is not null)
            {
                _selectTrack(track);
            }
        });
        DeleteSelectedClipCommand = new RelayCommand(() =>
        {
            if (_selectedClip is { } clipToDelete)
            {
                SelectClip(null);
                clipToDelete.Track.DeleteClip(clipToDelete);
            }
        });
        DuplicateSelectedClipCommand = new RelayCommand(() =>
        {
            if (_selectedClip is { } clipToDuplicate)
            {
                SelectClip(clipToDuplicate.Track.DuplicateClip(clipToDuplicate));
            }
        });
        OpenSelectedClipCommand = new RelayCommand(() =>
        {
            if (_selectedClip is { } clipToOpen)
            {
                _openClip(clipToOpen);
            }
        });
        SeekCommand = new RelayCommand<double>(beatPosition => _seekToBeat(Math.Max(0.0, beatPosition)));
        ZoomInCommand = new RelayCommand(() => ZoomAround(_viewportWidthPixels / 2.0, ZoomStepFactor));
        ZoomOutCommand = new RelayCommand(() => ZoomAround(_viewportWidthPixels / 2.0, 1.0 / ZoomStepFactor));
        ZoomToFitCommand = new RelayCommand(ZoomToFit);
    }

    private ProjectDocument? _project;
    private ILocalizationService? _localizationService;
    private List<GroupBusChannelViewModel> _busChannels = [];
    private readonly HashSet<TrackViewModel> _summaryTracks = [];

    /// <summary>Song-Abschnitte.</summary>
    public ObservableCollection<SectionViewModel> Sections { get; } = [];

    /// <summary>Spuren (dieselben Objekte wie im Mixer).</summary>
    public ObservableCollection<TrackViewModel> Tracks { get; } = [];

    /// <summary>Einrückung je Ebene unter einem Bus (Pixel).</summary>
    public const double IndentStepPixels = 14.0;

    /// <summary>
    /// Zeilen des Arrangements: Spuren und Gruppenbusse wie eine Ordnerstruktur (Busse mit ihren Spuren eingerückt
    /// darunter, zugeklappte Busse ohne). Return-Busse erscheinen nicht (sie haben keine Clips).
    /// </summary>
    public ObservableCollection<object> Rows { get; } = [];

    /// <summary>Busse oder ihr Auf-/Zuklappen haben sich geändert (Projekt geändert).</summary>
    public Action? BusLayoutChanged { get; set; }

    /// <summary>„3 Spuren“ für Bus-Zeilen.</summary>
    internal string MemberText(int count) => string.Format(_localizationService?.CurrentCulture ?? System.Globalization.CultureInfo.CurrentCulture, _localizationService?["Arrangement_BusMembers"] ?? "{0}", count);

    /// <summary>Mixer-Kanäle der Busse (Stumm, Lautstärke, Menü) den Bus-Zeilen zuordnen.</summary>
    public void AttachBusChannels(IEnumerable<GroupBusChannelViewModel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);
        _busChannels = [.. channels];
        foreach (ArrangementBusRowViewModel row in Rows.OfType<ArrangementBusRowViewModel>())
        {
            row.Channel = _busChannels.FirstOrDefault(channel => channel.Runtime.Definition.Identifier == row.Definition.Identifier);
        }
    }

    internal void OnBusExpandedChanged()
    {
        RebuildRows();
        BusLayoutChanged?.Invoke();
    }

    /// <summary>Baut die Zeilen neu auf (nach Laden, Ausgangswechsel, Auf-/Zuklappen).</summary>
    public void RebuildRows()
    {
        foreach (TrackViewModel track in _summaryTracks)
        {
            track.ClipsEdited -= OnMemberClipsChanged;
            track.ClipsReplaced -= OnMemberClipsChanged;
        }

        _summaryTracks.Clear();
        Rows.Clear();
        List<GroupBusDefinition> buses = _project?.GroupBuses ?? [];
        Dictionary<Guid, GroupBusDefinition> busById = buses.GroupBy(bus => bus.Identifier).ToDictionary(group => group.Key, group => group.First());

        // Übergeordneter Bus (bei Kreisen oder unbekanntem Ziel: Master).
        GroupBusDefinition? ParentOf(Guid identifier) => identifier != Guid.Empty && busById.TryGetValue(identifier, out GroupBusDefinition? bus) ? bus : null;
        bool IsInside(GroupBusDefinition? bus, GroupBusDefinition ancestor)
        {
            HashSet<Guid> visited = [];
            for (GroupBusDefinition? current = bus; current is not null && visited.Add(current.Identifier); current = ParentOf(current.OutputBusIdentifier))
            {
                if (ReferenceEquals(current, ancestor))
                {
                    return true;
                }
            }

            return false;
        }

        List<TrackViewModel> MembersOf(GroupBusDefinition bus) => [.. Tracks.Where(track => IsInside(ParentOf(track.Runtime.Definition.OutputBusIdentifier), bus))];

        // Position eines Eintrags = erste enthaltene Spur (leere Busse ans Ende).
        int FirstIndex(object item) => item switch
        {
            TrackViewModel track => Tracks.IndexOf(track),
            GroupBusDefinition bus => MembersOf(bus).Select(track => Tracks.IndexOf(track)).DefaultIfEmpty(int.MaxValue).Min(),
            _ => int.MaxValue,
        };

        List<object> ChildrenOf(GroupBusDefinition? parent)
        {
            Guid parentIdentifier = parent?.Identifier ?? Guid.Empty;
            List<object> children = [];
            children.AddRange(Tracks.Where(track => ReferenceEquals(ParentOf(track.Runtime.Definition.OutputBusIdentifier), parent)));
            children.AddRange(buses.Where(bus => !ReferenceEquals(bus, parent) && ReferenceEquals(ParentOf(bus.OutputBusIdentifier), parent)
                && (parent is null || !IsInside(parent, bus))));
            return [.. children.Select((item, order) => (item, order)).OrderBy(entry => FirstIndex(entry.item)).ThenBy(entry => entry.order).Select(entry => entry.item)];
        }

        HashSet<Guid> emitted = [];
        void Emit(List<object> items, int level)
        {
            foreach (object item in items)
            {
                if (item is TrackViewModel track)
                {
                    track.ArrangementIndentLevel = level;
                    Rows.Add(track);
                }
                else if (item is GroupBusDefinition bus && emitted.Add(bus.Identifier))
                {
                    List<TrackViewModel> members = MembersOf(bus);
                    ArrangementBusRowViewModel row = new(this, bus, level, members)
                    {
                        Channel = _busChannels.FirstOrDefault(channel => channel.Runtime.Definition.Identifier == bus.Identifier),
                    };
                    Rows.Add(row);
                    foreach (TrackViewModel member in members.Where(_summaryTracks.Add))
                    {
                        member.ClipsEdited += OnMemberClipsChanged;
                        member.ClipsReplaced += OnMemberClipsChanged;
                    }

                    if (row.IsExpanded)
                    {
                        Emit(ChildrenOf(bus), level + 1);
                    }
                }
            }
        }

        Emit(ChildrenOf(null), 0);

        // Spuren in Bussen, die in einem Kreis hängen (sollte nicht vorkommen): trotzdem zeigen.
        foreach (TrackViewModel track in Tracks.Where(track => !Rows.Contains(track) && !IsHiddenByCollapsedBus(track, ParentOf)))
        {
            track.ArrangementIndentLevel = 0;
            Rows.Add(track);
        }
    }

    private static bool IsHiddenByCollapsedBus(TrackViewModel track, Func<Guid, GroupBusDefinition?> parentOf)
    {
        HashSet<Guid> visited = [];
        for (GroupBusDefinition? bus = parentOf(track.Runtime.Definition.OutputBusIdentifier); bus is not null && visited.Add(bus.Identifier); bus = parentOf(bus.OutputBusIdentifier))
        {
            if (bus.IsCollapsedInArrangement)
            {
                return true;
            }
        }

        return false;
    }

    private void OnMemberClipsChanged(object? sender, EventArgs eventArguments)
    {
        foreach (ArrangementBusRowViewModel row in Rows.OfType<ArrangementBusRowViewModel>().Where(row => sender is TrackViewModel track && row.MemberTracks.Contains(track)))
        {
            row.RefreshSummary();
        }
    }

    /// <summary>Springt an eine Position (Parameter: Schlag).</summary>
    public IRelayCommand<double> SeekCommand { get; }

    /// <summary>Öffnet einen Clip im Piano-Roll (Parameter: Clip).</summary>
    public IRelayCommand<ClipViewModel> OpenClipCommand { get; }

    /// <summary>Wählt eine Spur aus (Parameter: Spur).</summary>
    public IRelayCommand<TrackViewModel> SelectTrackCommand { get; }

    /// <summary>Löscht den ausgewählten Clip (Entf).</summary>
    public IRelayCommand DeleteSelectedClipCommand { get; }

    /// <summary>Verdoppelt den ausgewählten Clip (Strg+D).</summary>
    public IRelayCommand DuplicateSelectedClipCommand { get; }

    /// <summary>Öffnet den ausgewählten Clip im Piano-Roll (Eingabe).</summary>
    public IRelayCommand OpenSelectedClipCommand { get; }

    /// <summary>Ausgewählter Clip.</summary>
    public ClipViewModel? SelectedClip => _selectedClip;

    /// <summary>Raster für Clips beim aktuellen Zoom.</summary>
    public double ClipSnapBeats => EditGrid.ArrangementSnapBeats(_pixelsPerBeat, _beatsPerBar);

    /// <summary>Hineinzoomen.</summary>
    public IRelayCommand ZoomInCommand { get; }

    /// <summary>Herauszoomen.</summary>
    public IRelayCommand ZoomOutCommand { get; }

    /// <summary>Ganzen Song einpassen.</summary>
    public IRelayCommand ZoomToFitCommand { get; }

    /// <summary>Schläge pro Takt.</summary>
    public int BeatsPerBar
    {
        get => _beatsPerBar;
        private set => SetProperty(ref _beatsPerBar, value);
    }

    /// <summary>Taktartkarte für Raster und Lineal (Taktartwechsel).</summary>
    public MeterMap Meter
    {
        get => _meter;
        private set => SetProperty(ref _meter, value);
    }

    /// <summary>Tempospur (Punkte, Taktartwechsel, Ein-/Ausblenden).</summary>
    public TempoTrackViewModel? TempoTrack { get; set; }

    /// <summary>Übernimmt eine geänderte Taktartkarte (Taktartwechsel, Anfangstaktart).</summary>
    public void SetMeter(MeterMap meter, int beatsPerBar)
    {
        ArgumentNullException.ThrowIfNull(meter);
        Meter = meter;
        BeatsPerBar = Math.Max(1, beatsPerBar);
    }

    /// <summary>Horizontaler Maßstab.</summary>
    public double PixelsPerBeat
    {
        get => _pixelsPerBeat;
        set
        {
            if (SetProperty(ref _pixelsPerBeat, Math.Clamp(value, MinimumPixelsPerBeat, MaximumPixelsPerBeat)))
            {
                OnPropertyChanged(nameof(ClipSnapBeats));
                RaiseViewportDependentPropertiesChanged();
            }
        }
    }

    /// <summary>Linker Rand des sichtbaren Ausschnitts in Schlägen.</summary>
    public double HorizontalOffsetBeats
    {
        get => _horizontalOffsetBeats;
        set
        {
            if (SetProperty(ref _horizontalOffsetBeats, Math.Clamp(value, 0.0, ScrollMaximumBeats)))
            {
                OnPropertyChanged(nameof(PlayheadPixelX));
            }
        }
    }

    /// <summary>Breite des Lane-Bereichs in Pixeln (von der Ansicht gesetzt).</summary>
    public double ViewportWidthPixels
    {
        get => _viewportWidthPixels;
        set
        {
            if (SetProperty(ref _viewportWidthPixels, Math.Max(1.0, value)))
            {
                RaiseViewportDependentPropertiesChanged();
            }
        }
    }

    /// <summary>Gesamtlänge der Zeitleiste in Schlägen (Projekt plus Platz zum Weiterarbeiten).</summary>
    public double TimelineLengthBeats => _projectLengthBeats + TrailingSpaceBeats;

    /// <summary>Sichtbare Breite in Schlägen.</summary>
    public double VisibleBeats => _viewportWidthPixels / _pixelsPerBeat;

    /// <summary>Größter sinnvoller Wert für <see cref="HorizontalOffsetBeats"/>.</summary>
    public double ScrollMaximumBeats => Math.Max(0.0, TimelineLengthBeats - VisibleBeats);

    /// <summary>Abspielposition in Schlägen.</summary>
    public double PlayheadBeat
    {
        get => _playheadBeat;
        private set
        {
            if (SetProperty(ref _playheadBeat, value))
            {
                OnPropertyChanged(nameof(PlayheadPixelX));
            }
        }
    }

    /// <summary>x-Position der Abspiellinie im Lane-Bereich.</summary>
    public double PlayheadPixelX => TimelineMath.BeatToPixel(_playheadBeat, _horizontalOffsetBeats, _pixelsPerBeat);

    /// <summary>Wird aufgerufen, wenn im Lineal eine Schleife gezogen wurde (von <see cref="MainViewModel"/> gesetzt).</summary>
    public Action<LoopRange>? LoopRangeRequested { get; set; }

    /// <summary>Setzt die Schleife (Parameter: <see cref="LoopRange"/>; Ziehen im Lineal).</summary>
    public IRelayCommand<LoopRange> SetLoopRangeCommand => _setLoopRangeCommand ??= new RelayCommand<LoopRange>(range =>
    {
        if (range is not null && range.EndBeat > range.StartBeat)
        {
            LoopRangeRequested?.Invoke(range);
        }
    });

    /// <summary>Wiedergabeschleife eingeschaltet (Anzeige im Lineal).</summary>
    public bool IsLoopEnabled { get; private set; }

    /// <summary>Beginn der Schleife in Schlägen.</summary>
    public double LoopStartBeat { get; private set; }

    /// <summary>Ende der Schleife in Schlägen.</summary>
    public double LoopEndBeat { get; private set; }

    /// <summary>Punch-Aufnahme eingeschaltet (Anzeige im Lineal).</summary>
    public bool IsPunchEnabled { get; private set; }

    /// <summary>Punch-In in Schlägen.</summary>
    public double PunchStartBeat { get; private set; }

    /// <summary>Punch-Out in Schlägen.</summary>
    public double PunchEndBeat { get; private set; }

    /// <summary>Übernimmt den Punch-Bereich für die Anzeige.</summary>
    public void SetPunchRegion(bool isEnabled, double startBeat, double endBeat)
    {
        IsPunchEnabled = isEnabled;
        PunchStartBeat = startBeat;
        PunchEndBeat = endBeat;
        OnPropertyChanged(nameof(IsPunchEnabled));
        OnPropertyChanged(nameof(PunchStartBeat));
        OnPropertyChanged(nameof(PunchEndBeat));
    }

    /// <summary>Übernimmt die Schleife für die Anzeige.</summary>
    public void SetLoopRegion(bool isEnabled, double startBeat, double endBeat)
    {
        IsLoopEnabled = isEnabled;
        LoopStartBeat = startBeat;
        LoopEndBeat = endBeat;
        OnPropertyChanged(nameof(IsLoopEnabled));
        OnPropertyChanged(nameof(LoopStartBeat));
        OnPropertyChanged(nameof(LoopEndBeat));
    }

    /// <summary>Ausschnitt folgt der Abspielposition während der Wiedergabe.</summary>
    public bool FollowPlayhead
    {
        get => _followPlayhead;
        set => SetProperty(ref _followPlayhead, value);
    }

    /// <summary>Menü des Lineals an einer Stelle (Schläge); wird vom Hauptfenster gesetzt.</summary>
    public Func<double, IReadOnlyList<MenuEntryViewModel>>? SectionMenuProvider { get; set; }

    /// <summary>Abschnitt an einer Stelle umbenennen (Doppelklick); wird vom Hauptfenster gesetzt.</summary>
    public IRelayCommand<double> RenameSectionCommand => _renameSectionCommand ??= new RelayCommand<double>(beat => RenameSectionRequested?.Invoke(beat));

    /// <summary>Ausführung des Umbenennens (Hauptfenster).</summary>
    public Action<double>? RenameSectionRequested { get; set; }

    /// <summary>Menü des Lineals an einer Stelle.</summary>
    public IReadOnlyList<MenuEntryViewModel> SectionMenuAt(double beat) => SectionMenuProvider?.Invoke(beat) ?? [];

    /// <summary>Lädt nur die Abschnitte neu (nach dem Bearbeiten).</summary>
    public void ReloadSections(ProjectDocument projectDocument, ILocalizationService localizationService)
    {
        ArgumentNullException.ThrowIfNull(projectDocument);
        foreach (SectionViewModel previousSection in Sections)
        {
            previousSection.Dispose();
        }

        Sections.Clear();
        foreach (SongSection section in projectDocument.Sections)
        {
            Sections.Add(new SectionViewModel(section, localizationService));
        }
    }

    /// <summary>Lädt Abschnitte und Spuren eines Projekts.</summary>
    public void Load(ProjectDocument projectDocument, IEnumerable<TrackViewModel> trackViewModels, ILocalizationService localizationService)
    {
        ReloadSections(projectDocument, localizationService);

        SelectClip(null);
        Tracks.Clear();
        foreach (TrackViewModel trackViewModel in trackViewModels)
        {
            Tracks.Add(trackViewModel);
        }

        _project = projectDocument;
        _localizationService = localizationService;
        _busChannels = [];
        RebuildRows();

        Meter = MeterMap.FromProject(projectDocument);
        BeatsPerBar = Meter.StartBeatsPerBar;
        _projectLengthBeats = Math.Max(16.0, projectDocument.CalculateLengthInBeats());
        _horizontalOffsetBeats = 0.0;
        RaiseViewportDependentPropertiesChanged();
        OnPropertyChanged(nameof(HorizontalOffsetBeats));
    }

    /// <summary>Wählt einen Clip aus (null = keiner) und dessen Spur.</summary>
    public void SelectClip(ClipViewModel? clip)
    {
        if (ReferenceEquals(_selectedClip, clip))
        {
            return;
        }

        if (_selectedClip is not null)
        {
            _selectedClip.IsSelected = false;
        }

        _selectedClip = clip;
        if (clip is not null)
        {
            clip.IsSelected = true;
            _selectTrack(clip.Track);
        }

        OnPropertyChanged(nameof(SelectedClip));
    }

    /// <summary>Laufendes Ziehen eines Clips über Spuren hinweg (null: keines) – die Spuren zeigen daran, ob sie ihn aufnehmen.</summary>
    public ClipDragState? ClipDrag { get; private set; }

    /// <summary>Das Ziehen hat sich geändert (Ziel, Stelle, Kopieren): die Spuren zeichnen sich neu.</summary>
    public event EventHandler? ClipDragChanged;

    /// <summary>Meldet den Stand des Ziehens: Clip, Spur unter der Maus (null: keine), Zielstelle und ob kopiert wird (Strg).</summary>
    public void UpdateClipDrag(ClipViewModel clip, TrackViewModel? target, double startBeat, bool isCopy)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ClipDragState state = new(clip, target, Math.Max(0.0, startBeat), isCopy);
        if (ClipDrag != state)
        {
            ClipDrag = state;
            ClipDragChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Beendet das Ziehen ohne Ablegen.</summary>
    public void EndClipDrag()
    {
        if (ClipDrag is not null)
        {
            ClipDrag = null;
            ClipDragChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Laufendes Ziehen eines Loops aus dem Browser (null: keines) – die Zielspur zeigt ihn als Phantom-Clip.</summary>
    public LoopDragState? LoopDrag { get; private set; }

    /// <summary>Ein Loop wird aus dem Browser gezogen (noch über keiner Spur).</summary>
    public void BeginLoopDrag(string name, double lengthBeats, IReadOnlyList<NoteDefinition>? notes = null, bool isSoundFile = false)
        => SetLoopDrag(new LoopDragState(name ?? string.Empty, Math.Max(0.25, lengthBeats), null, 0.0, notes ?? [], isSoundFile));

    /// <summary>
    /// Ein Clip wird aus dem Clip-Launcher gezogen (noch über keiner Spur): Spuren seiner Art zeigen ihn als Phantom.
    /// </summary>
    public void BeginLauncherClipDrag(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        SetLoopDrag(new LoopDragState(clip.Name, Math.Max(0.25, clip.LengthBeats), null, 0.0, clip.Notes) { IsAudioClip = clip.IsAudio });
    }

    /// <summary>
    /// Meldet die Stelle unter der Maus: Spur (null: keine) und Schlag. Der Anfang rastet am Raster des Arrangements ein
    /// (<paramref name="isSnapEnabled"/> false: frei). Audiospuren nehmen jeden Loop auf (als Audio), Instrument-Spuren
    /// Loops mit Noten (als MIDI).
    /// </summary>
    /// <returns>True, wenn der Loop hier abgelegt werden kann.</returns>
    public bool UpdateLoopDrag(TrackViewModel? target, double mouseBeat, bool isSnapEnabled = true)
    {
        if (LoopDrag is not { } drag)
        {
            return false;
        }

        double start = Math.Max(0.0, EditGrid.SnapToNearest(Math.Max(0.0, mouseBeat), isSnapEnabled ? ClipSnapBeats : 0.0));
        SetLoopDrag(drag with { Target = target, StartBeat = target is null ? 0.0 : start });
        return target is not null && drag.Fits(target);
    }

    /// <summary>Die Länge des gezogenen Loops ist jetzt bekannt (eigene Datei gelesen): das Phantom bekommt seine echte Länge.</summary>
    public void SetLoopDragLength(double lengthBeats)
    {
        if (LoopDrag is { } drag && lengthBeats > 0.0)
        {
            SetLoopDrag(drag with { LengthBeats = lengthBeats });
        }
    }

    /// <summary>Beendet das Ziehen eines Loops (abgelegt oder abgebrochen).</summary>
    public void EndLoopDrag() => SetLoopDrag(null);

    /// <summary>Wie eine Spur erscheint, während ein Loop gezogen wird.</summary>
    public ClipDropKind LoopDropKindFor(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (LoopDrag is not { } drag)
        {
            return ClipDropKind.None;
        }

        if (!drag.Fits(track))
        {
            // Eine WAV-Datei lädt die Instrument-Spur als Klang: weder Ziel für einen Clip noch gesperrt.
            return drag.IsSoundFile ? ClipDropKind.None : ClipDropKind.Forbidden;
        }

        return ReferenceEquals(drag.Target, track) ? ClipDropKind.Target : ClipDropKind.Possible;
    }

    private void SetLoopDrag(LoopDragState? state)
    {
        if (LoopDrag != state)
        {
            LoopDrag = state;
            ClipDragChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Wie eine Spur während des Ziehens erscheint.</summary>
    public ClipDropKind DropKindFor(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (ClipDrag is not { } drag)
        {
            return ClipDropKind.None;
        }

        if (!track.CanReceiveClip(drag.Clip))
        {
            return ClipDropKind.Forbidden;
        }

        return ReferenceEquals(drag.Target, track) ? ClipDropKind.Target : ClipDropKind.Possible;
    }

    /// <summary>
    /// Legt den gezogenen Clip auf der Spur unter der Maus ab (verschieben oder kopieren) und beendet das Ziehen.
    /// Ohne Zielspur oder auf einer Spur der falschen Art geschieht nichts.
    /// </summary>
    /// <returns>Der Clip auf der Zielspur oder null.</returns>
    public ClipViewModel? DropClip()
    {
        ClipDragState? drag = ClipDrag;
        EndClipDrag();
        if (drag?.Target is not { } target)
        {
            return null;
        }

        ClipViewModel? dropped = TrackViewModel.TransferClip(drag.Clip, target, drag.StartBeat, drag.IsCopy);
        if (dropped is not null)
        {
            SelectClip(dropped);
        }

        return dropped;
    }

    // Inhalt der Zwischenablage: ein eigener Abzug, den spätere Änderungen am Song nicht mehr berühren.
    private MidiClipDefinition? _clipClipboard;

    /// <summary>Legt eine Kopie des Clips in die Zwischenablage; der Song ändert sich nicht.</summary>
    public void CopyClip(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        _clipClipboard = clip.Definition.Clone();
    }

    /// <summary>Clip in der Zwischenablage (Kopie) oder null.</summary>
    internal MidiClipDefinition? ClipboardClip => _clipClipboard?.Clone();

    /// <summary>Legt einen Ausschnitt eines Clips (Audio-Editor) in dieselbe Zwischenablage wie ganze Clips.</summary>
    internal void SetClipboard(MidiClipDefinition definition) => _clipClipboard = definition.Clone();

    /// <summary>Legt den Clip in die Zwischenablage und entfernt ihn aus der Spur (eigener Rückgängig-Schritt).</summary>
    public void CutClip(ClipViewModel clip)
    {
        CopyClip(clip);
        if (ReferenceEquals(_selectedClip, clip))
        {
            SelectClip(null);
        }

        clip.Track.DeleteClip(clip, "Edit_CutClip");
    }

    /// <summary>True, wenn ein Clip in der Zwischenablage liegt, der auf diese Spur passt (Audio zu Audio, Noten zu Noten).</summary>
    public bool CanPasteClip(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        return _clipClipboard is { } clipDefinition && track.CanReceiveClip(clipDefinition);
    }

    /// <summary>
    /// Fügt den Clip der Zwischenablage in die Spur ein und wählt ihn aus (eigener Rückgängig-Schritt). Er beginnt auf der
    /// Rasterlinie links von <paramref name="beat"/>, aber nicht vor dem Ende eines Clips, der dazwischen aufhört.
    /// Die Zwischenablage bleibt gefüllt.
    /// </summary>
    /// <returns>Der eingefügte Clip oder null, wenn nichts Passendes in der Zwischenablage liegt.</returns>
    public ClipViewModel? PasteClip(TrackViewModel track, double beat)
    {
        if (!CanPasteClip(track))
        {
            return null;
        }

        double startBeat = Math.Max(0.0, EditGrid.SnapDown(beat, ClipSnapBeats));
        foreach (ClipViewModel neighbor in track.Clips)
        {
            if (neighbor.EndBeat <= beat && neighbor.EndBeat > startBeat)
            {
                startBeat = neighbor.EndBeat;
            }
        }

        MidiClipDefinition pasted = _clipClipboard!.Clone();
        pasted.StartBeat = startBeat;
        ClipViewModel clip = track.AddClip(pasted, "Edit_PasteClip");
        SelectClip(clip);
        return clip;
    }

    /// <summary>Wählt eine Spur aus (über den Rückruf des Hauptfensters).</summary>
    public void SelectTrack(TrackViewModel track) => _selectTrack(track);

    /// <summary>Übernimmt die neue Projektlänge nach einer Bearbeitung (die Zeitleiste wächst mit).</summary>
    public void RefreshProjectLength(ProjectDocument projectDocument)
    {
        _projectLengthBeats = Math.Max(16.0, projectDocument.CalculateLengthInBeats());
        RaiseViewportDependentPropertiesChanged();
        if (_selectedClip is not null && !_selectedClip.Track.Clips.Contains(_selectedClip))
        {
            // Nach Rückgängig/Wiederholen gehört der Clip zu einem neuen Objekt: an gleicher Stelle wiederfinden, damit
            // die Auswahl (und ein offener Editor) bleibt.
            ClipViewModel staleClip = _selectedClip;
            ClipViewModel? replacement = staleClip.Track.Clips.FirstOrDefault(candidate => Math.Abs(candidate.StartBeat - staleClip.StartBeat) < 1e-9);
            SelectClip(replacement);
        }
    }

    /// <summary>Übernimmt die Abspielposition; blättert bei Bedarf mit.</summary>
    public void UpdatePlayhead(double playheadBeat, bool isPlaying)
    {
        PlayheadBeat = playheadBeat;
        if (!isPlaying || !_followPlayhead)
        {
            return;
        }

        bool isBeyondRightEdge = playheadBeat > _horizontalOffsetBeats + (VisibleBeats * 0.9);
        bool isBeforeLeftEdge = playheadBeat < _horizontalOffsetBeats;
        if (isBeyondRightEdge || isBeforeLeftEdge)
        {
            HorizontalOffsetBeats = playheadBeat - (VisibleBeats * 0.1);
        }
    }

    /// <summary>Zoomt so, dass die Position unter <paramref name="anchorPixelX"/> an derselben Stelle bleibt.</summary>
    public void ZoomAround(double anchorPixelX, double zoomFactor)
    {
        double anchorBeat = TimelineMath.PixelToBeat(anchorPixelX, _horizontalOffsetBeats, _pixelsPerBeat);
        PixelsPerBeat = _pixelsPerBeat * zoomFactor;
        HorizontalOffsetBeats = anchorBeat - (anchorPixelX / _pixelsPerBeat);
    }

    /// <summary>Blättert horizontal um einen Anteil der sichtbaren Breite.</summary>
    public void ScrollByViewportFraction(double viewportFraction)
        => HorizontalOffsetBeats = _horizontalOffsetBeats + (VisibleBeats * viewportFraction);

    /// <summary>Momentaufnahme für die Übersicht über das ganze Stück (alle Spuren, auch eingeklappte).</summary>
    public ArrangementOverview CreateOverview()
    {
        List<ArrangementOverviewClip> clips = [];
        HashCode signature = default;
        signature.Add(TimelineLengthBeats);
        signature.Add(Tracks.Count);
        for (int row = 0; row < Tracks.Count; row++)
        {
            TrackViewModel track = Tracks[row];
            string color = track.ColorResourceKey;
            foreach (ClipViewModel clip in track.Clips)
            {
                clips.Add(new ArrangementOverviewClip(row, clip.StartBeat, clip.LengthBeats, color));
                signature.Add(row);
                signature.Add(clip.StartBeat);
                signature.Add(clip.LengthBeats);
                signature.Add(color);
            }
        }

        List<ArrangementOverviewSection> sections = [];
        foreach (SectionViewModel section in Sections)
        {
            sections.Add(new ArrangementOverviewSection(section.StartBeat, section.DisplayName));
            signature.Add(section.StartBeat);
            signature.Add(section.DisplayName);
        }

        return new ArrangementOverview(TimelineLengthBeats, Tracks.Count, clips, sections, signature.ToHashCode());
    }

    /// <summary>Übersicht: den sichtbaren Ausschnitt so verschieben, dass er bei <paramref name="startBeat"/> beginnt.</summary>
    /// <param name="startBeat">Neuer linker Rand in Schlägen.</param>
    public void ScrollOverviewTo(double startBeat) => HorizontalOffsetBeats = double.IsFinite(startBeat) ? startBeat : 0.0;

    /// <summary>
    /// Übersicht: den sichtbaren Ausschnitt auf <paramref name="startBeat"/> … <paramref name="endBeat"/> setzen
    /// (Rand des Rahmens gezogen = zoomen). Der Maßstab bleibt in seinen Grenzen; die gezogene Seite folgt der Maus,
    /// die andere bleibt stehen.
    /// </summary>
    /// <param name="startBeat">Linker Rand.</param>
    /// <param name="endBeat">Rechter Rand.</param>
    /// <param name="keepEnd">True, wenn der linke Rand gezogen wird (der rechte bleibt stehen).</param>
    public void SetOverviewRange(double startBeat, double endBeat, bool keepEnd = false)
    {
        if (!double.IsFinite(startBeat) || !double.IsFinite(endBeat))
        {
            return;
        }

        startBeat = Math.Clamp(startBeat, 0.0, TimelineLengthBeats);
        endBeat = Math.Clamp(endBeat, 0.0, TimelineLengthBeats);
        double span = Math.Max(_viewportWidthPixels / MaximumPixelsPerBeat, Math.Abs(endBeat - startBeat));
        PixelsPerBeat = _viewportWidthPixels / span;
        // Nach dem Begrenzen des Maßstabs kann die Spanne anders sein als gewünscht.
        HorizontalOffsetBeats = keepEnd ? Math.Max(startBeat, endBeat) - VisibleBeats : Math.Min(startBeat, endBeat);
    }

    private void ZoomToFit()
    {
        PixelsPerBeat = _viewportWidthPixels / TimelineLengthBeats;
        HorizontalOffsetBeats = 0.0;
    }

    private void RaiseViewportDependentPropertiesChanged()
    {
        OnPropertyChanged(nameof(VisibleBeats));
        OnPropertyChanged(nameof(ScrollMaximumBeats));
        OnPropertyChanged(nameof(TimelineLengthBeats));
        OnPropertyChanged(nameof(PlayheadPixelX));
        if (_horizontalOffsetBeats > ScrollMaximumBeats)
        {
            HorizontalOffsetBeats = ScrollMaximumBeats;
        }
    }
}

/// <summary>Bereich einer Schleife in Schlägen.</summary>
/// <param name="StartBeat">Beginn.</param>
/// <param name="EndBeat">Ende.</param>
public sealed record LoopRange(double StartBeat, double EndBeat);
