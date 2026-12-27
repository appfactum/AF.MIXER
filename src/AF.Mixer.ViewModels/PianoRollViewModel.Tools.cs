using System.Collections.ObjectModel;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Werkzeuge der Piano-Roll.</summary>
public enum PianoRollTool
{
    /// <summary>Zeiger: wählen, verschieben, Länge ändern; Doppelklick setzt Noten.</summary>
    Select,

    /// <summary>Stift: Klick setzt eine Note.</summary>
    Pencil,

    /// <summary>Radierer: Klick löscht eine Note.</summary>
    Eraser,

    /// <summary>Schere: Klick teilt eine Note.</summary>
    Scissors,
}

/// <summary>Akkord-Stempel: der Stift setzt statt eines Tons einen Akkord.</summary>
public enum ChordStamp
{
    /// <summary>Einzelne Note.</summary>
    None,

    /// <summary>Leitereigener Dreiklang auf dem Ton.</summary>
    Triad,

    /// <summary>Leitereigener Vierklang.</summary>
    Seventh,

    /// <summary>Powerchord.</summary>
    Power,
}

/// <summary>Note einer anderen Spur, blass hinter den eigenen Noten.</summary>
/// <param name="StartBeat">Beginn relativ zum Clip.</param>
/// <param name="LengthBeats">Länge.</param>
/// <param name="NoteNumber">Tonhöhe.</param>
/// <param name="ColorResourceKey">Farbe der Spur.</param>
public sealed record GhostNote(double StartBeat, double LengthBeats, int NoteNumber, string ColorResourceKey);

/// <summary>Erkannter Akkord eines Takts in der Akkordspur.</summary>
/// <param name="StartBeat">Beginn relativ zum Clip.</param>
/// <param name="LengthBeats">Länge.</param>
/// <param name="Name">Name („Am“).</param>
/// <param name="RomanNumeral">Stufe („vi“).</param>
/// <param name="IsCurrent">Der aktuelle Akkord (an der Abspielposition bzw. Einfügeposition).</param>
public sealed record ChordTrackEntry(double StartBeat, double LengthBeats, string Name, string RomanNumeral, bool IsCurrent = false);

/// <summary>Eine Taste der kleinen Klaviatur im Akkord-Helfer (eine Oktave ab C).</summary>
/// <param name="PitchClass">Tonklasse 0 … 11.</param>
/// <param name="Name">Tonname in der Sprache (deutsch: H).</param>
/// <param name="IsBlack">Schwarze Taste.</param>
/// <param name="IsChordTone">Ton des aktuellen Akkords.</param>
/// <param name="Left">Linke Kante als Anteil der Breite (0 … 1).</param>
/// <param name="Width">Breite als Anteil.</param>
public sealed record ChordKeyViewModel(int PitchClass, string Name, bool IsBlack, bool IsChordTone, double Left, double Width);

/// <summary>Clip in der Song-Übersicht (Lage relativ zum ganzen Song, 0 … 1).</summary>
/// <param name="StartFraction">Beginn.</param>
/// <param name="LengthFraction">Länge.</param>
/// <param name="IsCurrent">Der bearbeitete Clip.</param>
public sealed record OverviewClip(double StartFraction, double LengthFraction, bool IsCurrent);

/// <summary>Akkord im Akkord-Helfer.</summary>
public sealed class ChordChoiceViewModel : ObservableObject
{
    internal ChordChoiceViewModel(Chord chord, CultureInfo culture, bool isSuggestion)
    {
        Chord = chord;
        Name = chord.Name(culture);
        RomanNumeral = chord.RomanNumeral;
        IsSuggestion = isSuggestion;
    }

    /// <summary>Akkord.</summary>
    public Chord Chord { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Stufe.</summary>
    public string RomanNumeral { get; }

    /// <summary>Vorschlag für die nächste Harmonie.</summary>
    public bool IsSuggestion { get; }

    /// <summary>Wie der Akkord wirkt („baut Spannung auf“).</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>
/// Werkzeuge und Helfer der Piano-Roll: Werkzeugwahl, Akkord-Stempel, Humanisieren, Geisternoten anderer Spuren,
/// Akkordspur, Song-Übersicht, Akkord-Helfer mit Vorschlägen und Akkordfolge. Die Stufe des Bereichs „Editor“
/// bestimmt Werkzeuge und Dichte: Einstieg größer mit offenem Akkord-Helfer, Experte dichter mit Zahlenwerten.
/// </summary>
public sealed partial class PianoRollViewModel
{
    private const double HumanizeTimingBeats = 0.02;
    private const double HumanizeVelocity = 0.08;

    private ProjectDocument? _project;
    private ComplexityLevel _level = ComplexityLevel.Standard;
    private PianoRollTool _activeTool = PianoRollTool.Pencil;
    private ChordStamp _chordStamp = ChordStamp.None;
    private bool _showGhostNotes = true;
    private bool _isChordHelperOpen = true;
    private string _hoverText = string.Empty;
    private int _humanizeSeed = 1;
    private IRelayCommand<PianoRollTool>? _setToolCommand;
    private IRelayCommand<ChordStamp>? _setChordStampCommand;
    private RelayCommand? _humanizeCommand;
    private IRelayCommand<ChordChoiceViewModel>? _insertChordCommand;
    private IRelayCommand<ChordChoiceViewModel>? _auditionChordCommand;
    private RelayCommand? _suggestProgressionCommand;
    private IRelayCommand? _toggleChordHelperCommand;
    private IRelayCommand? _generateAccompanimentCommand;

    /// <summary>Spielt Noten mit dem Klang der Spur zum Vorhören (von <see cref="MainViewModel"/> gesetzt).</summary>
    public Action<TrackDefinition, IReadOnlyList<NoteDefinition>>? PreviewNotes { get; set; }

    /// <summary>Öffnet den Begleitmusiker mit den Akkorden der Akkordspur (vom Hauptfenster gesetzt).</summary>
    public Action? OpenAccompanist { get; set; }

    /// <summary>„Begleitung aus Akkordspur erzeugen“.</summary>
    public IRelayCommand GenerateAccompanimentCommand => _generateAccompanimentCommand ??= new RelayCommand(() => OpenAccompanist?.Invoke());

    /// <summary>Sprache für Akkordnamen (von <see cref="MainViewModel"/> gesetzt).</summary>
    public Func<CultureInfo> CultureProvider { get; set; } = () => CultureInfo.CurrentUICulture;

    /// <summary>Übersetzte Texte (von <see cref="MainViewModel"/> gesetzt).</summary>
    public Func<string, string> TextProvider { get; set; } = key => key;

    /// <summary>Akkord-Stempel als Text.</summary>
    public string ChordStampText => TextProvider("ChordStamp_" + _chordStamp);

    /// <summary>Stufe des Bereichs „Editor“.</summary>
    public ComplexityLevel Level
    {
        get => _level;
        set
        {
            if (SetProperty(ref _level, value))
            {
                RowHeight = value switch
                {
                    ComplexityLevel.Beginner => 22.0,
                    ComplexityLevel.Expert => 12.0,
                    _ => 16.0,
                };
                if (value == ComplexityLevel.Beginner)
                {
                    IsChordHelperOpen = true;
                    if (_activeTool == PianoRollTool.Scissors)
                    {
                        ActiveTool = PianoRollTool.Select;
                    }
                }

                OnPropertyChanged(nameof(IsBeginnerLayout));
                OnPropertyChanged(nameof(IsExpertLayout));
                OnPropertyChanged(nameof(IsAtLeastStandard));
                OnPropertyChanged(nameof(AvailableTools));
            }
        }
    }

    /// <summary>Einstieg: größere Zeilen, weniger Werkzeuge, Helfer offen.</summary>
    public bool IsBeginnerLayout => _level == ComplexityLevel.Beginner;

    /// <summary>Experte: Zahlenwerte (Anschlag, Position) sichtbar.</summary>
    public bool IsExpertLayout => _level == ComplexityLevel.Expert;

    /// <summary>Standard oder Experte (Schere, Humanisieren, Akkord-Stempel).</summary>
    public bool IsAtLeastStandard => _level != ComplexityLevel.Beginner;

    /// <summary>Werkzeuge der Stufe.</summary>
    public IReadOnlyList<PianoRollTool> AvailableTools => IsBeginnerLayout
        ? [PianoRollTool.Select, PianoRollTool.Pencil, PianoRollTool.Eraser]
        : [PianoRollTool.Select, PianoRollTool.Pencil, PianoRollTool.Eraser, PianoRollTool.Scissors];

    /// <summary>Aktives Werkzeug.</summary>
    public PianoRollTool ActiveTool
    {
        get => _activeTool;
        set
        {
            if (SetProperty(ref _activeTool, AvailableTools.Contains(value) ? value : PianoRollTool.Select))
            {
                OnPropertyChanged(nameof(IsPointerTool));
                OnPropertyChanged(nameof(IsPencilTool));
                OnPropertyChanged(nameof(IsEraserTool));
                OnPropertyChanged(nameof(IsScissorsTool));
            }
        }
    }

    /// <summary>Zeiger aktiv.</summary>
    public bool IsPointerTool => _activeTool == PianoRollTool.Select;

    /// <summary>Stift aktiv.</summary>
    public bool IsPencilTool => _activeTool == PianoRollTool.Pencil;

    /// <summary>Radierer aktiv.</summary>
    public bool IsEraserTool => _activeTool == PianoRollTool.Eraser;

    /// <summary>Schere aktiv.</summary>
    public bool IsScissorsTool => _activeTool == PianoRollTool.Scissors;

    /// <summary>Wählt ein Werkzeug.</summary>
    public IRelayCommand<PianoRollTool> SetToolCommand => _setToolCommand ??= new RelayCommand<PianoRollTool>(tool => ActiveTool = tool);

    /// <summary>Akkord-Stempel.</summary>
    public ChordStamp ChordStamp
    {
        get => _chordStamp;
        set
        {
            if (SetProperty(ref _chordStamp, value))
            {
                OnPropertyChanged(nameof(ChordStampText));
                OnPropertyChanged(nameof(ChordStampMenu));
            }
        }
    }

    /// <summary>Auswahl des Akkord-Stempels (Menü der Werkzeugleiste).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> ChordStampMenu => [.. Enum.GetValues<ChordStamp>().Select(stamp => Menus.MenuEntryViewModel.Item(
        TextProvider("ChordStamp_" + stamp),
        new RelayCommand(() => ChordStamp = stamp),
        stamp == _chordStamp))];

    /// <summary>Setzt den Akkord-Stempel.</summary>
    public IRelayCommand<ChordStamp> SetChordStampCommand => _setChordStampCommand ??= new RelayCommand<ChordStamp>(stamp => ChordStamp = stamp);

    /// <summary>Verschiebt Anschlag und Zeitpunkt der gewählten (sonst aller) Noten leicht zufällig.</summary>
    public IRelayCommand HumanizeCommand => _humanizeCommand ??= new RelayCommand(Humanize, () => HasClip);

    /// <summary>Geisternoten anderer Spuren anzeigen.</summary>
    public bool ShowGhostNotes
    {
        get => _showGhostNotes;
        set
        {
            if (SetProperty(ref _showGhostNotes, value))
            {
                OnPropertyChanged(nameof(GhostNotes));
            }
        }
    }

    /// <summary>Noten der anderen Spuren im Zeitraum des Clips (ohne Schlagzeug).</summary>
    public IReadOnlyList<GhostNote> GhostNotes
    {
        get
        {
            // Launcher-Clips liegen nicht auf der Zeitleiste: keine Geisternoten anderer Spuren.
            if (!_showGhostNotes || _project is null || _clip is null || _track is null || IsDrumTrack || isDetachedClip())
            {
                return [];
            }

            double clipStart = _clip.StartBeat;
            double clipEnd = _clip.EndBeat;
            List<GhostNote> ghostNotes = [];
            foreach (TrackDefinition otherTrack in _project.Tracks.Where(track => !ReferenceEquals(track, _track.Runtime.Definition) && !track.IsDrumTrack()))
            {
                string colorKey = DesignTokenKeys.BrushKeyForToken(otherTrack.ColorToken);
                foreach (MidiClipDefinition otherClip in otherTrack.Clips.Where(other => other.StartBeat < clipEnd && other.StartBeat + other.LengthBeats > clipStart))
                {
                    foreach (NoteDefinition note in otherClip.Notes)
                    {
                        double absoluteStart = otherClip.StartBeat + note.StartBeat;
                        if (absoluteStart < clipEnd && absoluteStart + note.LengthBeats > clipStart && note.StartBeat < otherClip.LengthBeats)
                        {
                            ghostNotes.Add(new GhostNote(absoluteStart - clipStart, note.LengthBeats, note.NoteNumber, colorKey));
                        }
                    }
                }
            }

            return ghostNotes;
        }
    }

    /// <summary>Erkannte Akkorde je Takt aus allen Spuren (ohne Schlagzeug).</summary>
    public IReadOnlyList<ChordTrackEntry> ChordTrack
    {
        get
        {
            if (_project is null || _clip is null)
            {
                return [];
            }

            CultureInfo culture = CultureProvider();
            List<ChordTrackEntry> entries = [];
            double clipStart = _clip.StartBeat;
            for (double barStart = 0.0; barStart < _clip.LengthBeats; barStart += _beatsPerBar)
            {
                double absoluteStart = clipStart + barStart;
                double absoluteEnd = absoluteStart + _beatsPerBar;
                List<int> soundingNotes = [];

                // Launcher-Clip: Akkorde aus dem Clip selbst (er liegt nicht auf der Zeitleiste der anderen Spuren).
                IEnumerable<MidiClipDefinition> sources = isDetachedClip() ? [_clip.Definition]
                    : _project.Tracks.Where(track => !track.IsDrumTrack()).SelectMany(track => track.Clips);
                foreach (MidiClipDefinition clip in sources)
                {
                    foreach (NoteDefinition note in clip.Notes)
                    {
                        double noteStart = clip.StartBeat + note.StartBeat;
                        if (note.StartBeat < clip.LengthBeats && noteStart < absoluteEnd && noteStart + note.LengthBeats > absoluteStart)
                        {
                            soundingNotes.Add(note.NoteNumber);
                        }
                    }
                }

                if (ChordTheory.Detect(soundingNotes, _keyRootPitchClass, _keyIsMinor) is Chord chord)
                {
                    entries.Add(new ChordTrackEntry(barStart, Math.Min(_beatsPerBar, _clip.LengthBeats - barStart), chord.Name(culture), chord.RomanNumeral));
                }
            }

            // Aktueller Akkord: der Takt an der Abspiel- bzw. Einfügeposition, sonst der letzte davor, sonst der erste.
            double currentBeat = CurrentChordBeat();
            ChordTrackEntry? current = entries.FirstOrDefault(entry => currentBeat >= entry.StartBeat && currentBeat < entry.StartBeat + entry.LengthBeats)
                ?? entries.LastOrDefault(entry => entry.StartBeat <= currentBeat)
                ?? entries.FirstOrDefault();
            return [.. entries.Select(entry => ReferenceEquals(entry, current) ? entry with { IsCurrent = true } : entry)];
        }
    }

    /// <summary>Clips der Spur über den ganzen Song (Song-Übersicht oben).</summary>
    public IReadOnlyList<OverviewClip> SongOverview
    {
        get
        {
            if (_project is null || _track is null || _clip is null || isDetachedClip())
            {
                return [];
            }

            double songLength = Math.Max(_project.CalculateLengthInBeats(), _clip.EndBeat);
            if (songLength <= 0)
            {
                return [];
            }

            return [.. _track.Clips.Select(clip => new OverviewClip(clip.StartBeat / songLength, clip.LengthBeats / songLength, ReferenceEquals(clip, _clip)))];
        }
    }

    /// <summary>Name der Tonart („C-Dur“).</summary>
    public string ScaleText => ChordTheory.KeyName(_keyRootPitchClass, _keyIsMinor, CultureProvider());

    /// <summary>Akkord-Helfer geöffnet.</summary>
    public bool IsChordHelperOpen
    {
        get => _isChordHelperOpen;
        set => SetProperty(ref _isChordHelperOpen, value);
    }

    /// <summary>Öffnet oder schließt den Akkord-Helfer.</summary>
    public IRelayCommand ToggleChordHelperCommand => _toggleChordHelperCommand ??= new RelayCommand(() => IsChordHelperOpen = !IsChordHelperOpen);

    /// <summary>Leitereigene Akkorde der Tonart.</summary>
    public IReadOnlyList<ChordChoiceViewModel> DiatonicChords
        => [.. ChordTheory.DiatonicChords(_keyRootPitchClass, _keyIsMinor, withSevenths: IsExpertLayout).Select(chord => new ChordChoiceViewModel(chord, CultureProvider(), isSuggestion: false) { Description = ChordDescription(chord) })];

    /// <summary>Aktueller Akkord: an der Abspielposition (im Clip), sonst vor der Einfügeposition, sonst der erste im Clip.</summary>
    public ChordTrackEntry? CurrentChordEntry
    {
        get
        {
            IReadOnlyList<ChordTrackEntry> chordTrack = ChordTrack;
            return chordTrack.FirstOrDefault(entry => entry.IsCurrent);
        }
    }

    /// <summary>True, wenn ein Akkord erkannt ist.</summary>
    public bool HasCurrentChord => CurrentChordEntry is not null;

    /// <summary>Name des aktuellen Akkords („Am“).</summary>
    public string CurrentChordName => CurrentChordEntry?.Name ?? "–";

    /// <summary>Stufe des aktuellen Akkords („vi“).</summary>
    public string CurrentChordRoman => CurrentChordEntry?.RomanNumeral ?? string.Empty;

    /// <summary>Töne des aktuellen Akkords („A · C · E“).</summary>
    public string CurrentChordTonesText => CurrentChord is Chord chord
        ? string.Join(" · ", chord.Intervals.Select(interval => ChordTheory.PitchClassName((chord.RootPitchClass + interval) % 12, CultureProvider())))
        : string.Empty;

    /// <summary>Kleine Klaviatur (eine Oktave) mit den Tönen des aktuellen Akkords.</summary>
    public IReadOnlyList<ChordKeyViewModel> CurrentChordKeys
    {
        get
        {
            HashSet<int> tones = CurrentChord is Chord chord ? [.. chord.Intervals.Select(interval => (chord.RootPitchClass + interval) % 12)] : [];
            CultureInfo culture = CultureProvider();
            int[] whiteKeys = [0, 2, 4, 5, 7, 9, 11];
            (int PitchClass, double Center)[] blackKeys = [(1, 1.0), (3, 2.0), (6, 4.0), (8, 5.0), (10, 6.0)];
            const double whiteWidth = 1.0 / 7.0;
            const double blackWidth = whiteWidth * 0.6;
            List<ChordKeyViewModel> keys = [.. whiteKeys.Select((pitchClass, index) => new ChordKeyViewModel(
                pitchClass, ChordTheory.PitchClassName(pitchClass, culture), false, tones.Contains(pitchClass), index * whiteWidth, whiteWidth))];
            keys.AddRange(blackKeys.Select(key => new ChordKeyViewModel(
                key.PitchClass, ChordTheory.PitchClassName(key.PitchClass, culture), true, tones.Contains(key.PitchClass), (key.Center * whiteWidth) - (blackWidth / 2.0), blackWidth)));
            return keys;
        }
    }

    /// <summary>True, wenn eine Note zum aktuellen Akkord gehört (Hervorhebung in der Klaviatur der Piano-Roll).</summary>
    public bool IsCurrentChordTone(int noteNumber)
        => !IsDrumTrack && CurrentChord is Chord chord && chord.Intervals.Any(interval => (chord.RootPitchClass + interval) % 12 == noteNumber % 12);

    private Chord? CurrentChord => CurrentChordEntry is ChordTrackEntry entry
        ? ChordTheory.Detect(NotesInRange(entry.StartBeat, entry.StartBeat + entry.LengthBeats), _keyRootPitchClass, _keyIsMinor)
        : null;

    // Wirkung einer Stufe in der Tonart (Dur und Moll getrennt).
    private string ChordDescription(Chord chord)
        => chord.Degree is >= 1 and <= 7 ? TextProvider((_keyIsMinor ? "ChordFunction_Minor" : "ChordFunction_Major") + chord.Degree.ToString(CultureInfo.InvariantCulture)) : string.Empty;

    // Takt, in dem der aktuelle Akkord gesucht wird (Abspielposition im Clip, sonst kurz vor der Einfügeposition).
    private double CurrentChordBeat()
    {
        if (_clip is not null && _playheadBeat >= 0 && _playheadBeat < _clip.LengthBeats)
        {
            return _playheadBeat;
        }

        return Math.Max(0.0, ChordInsertBeat() - 1e-6);
    }

    /// <summary>Vorschläge für den nächsten Akkord nach dem letzten Akkord vor der Einfügeposition.</summary>
    public IReadOnlyList<ChordChoiceViewModel> SuggestedChords
    {
        get
        {
            double insertBeat = ChordInsertBeat();
            Chord? previous = ChordTrack.LastOrDefault(entry => entry.StartBeat < insertBeat) is ChordTrackEntry entry
                ? ChordTheory.Detect(NotesInRange(entry.StartBeat, entry.StartBeat + entry.LengthBeats), _keyRootPitchClass, _keyIsMinor)
                : null;
            return [.. ChordTheory.SuggestNext(previous, _keyRootPitchClass, _keyIsMinor).Select(chord => new ChordChoiceViewModel(chord, CultureProvider(), isSuggestion: true) { Description = ChordDescription(chord) })];
        }
    }

    /// <summary>Spielt einen Akkord zum Vorhören.</summary>
    public IRelayCommand<ChordChoiceViewModel> AuditionChordCommand => _auditionChordCommand ??= new RelayCommand<ChordChoiceViewModel>(choice =>
    {
        if (choice is not null && (_external?.Sound ?? _track?.Runtime.Definition) is { } sound)
        {
            PreviewNotes?.Invoke(sound, [.. choice.Chord.Voicing().Select(note => new NoteDefinition { StartBeat = 0, LengthBeats = 1.5, NoteNumber = note, Velocity = 0.75 })]);
        }
    });

    /// <summary>Fügt einen Akkord (ein Takt) an der Einfügeposition ein.</summary>
    public IRelayCommand<ChordChoiceViewModel> InsertChordCommand => _insertChordCommand ??= new RelayCommand<ChordChoiceViewModel>(choice =>
    {
        if (choice is not null)
        {
            InsertChords([choice.Chord], ChordInsertBeat(), "Edit_InsertChord");
        }
    });

    /// <summary>Setzt eine bewährte Akkordfolge (vier Takte) ab der Einfügeposition ein.</summary>
    public IRelayCommand SuggestProgressionCommand => _suggestProgressionCommand ??= new RelayCommand(
        () => InsertChords(ChordTheory.SuggestProgression(_keyRootPitchClass, _keyIsMinor), ChordInsertBeat(), "Edit_InsertProgression"),
        () => HasClip && !IsDrumTrack);

    /// <summary>Text unter dem Mauszeiger („A3 · Takt 2.3 · Anschlag 80“).</summary>
    public string HoverText
    {
        get => _hoverText;
        private set => SetProperty(ref _hoverText, value);
    }

    /// <summary>Aktualisiert den Hover-Text (von der Ansicht beim Bewegen der Maus).</summary>
    public void UpdateHover(double beatPosition, int noteNumber)
    {
        if (_clip is null)
        {
            HoverText = string.Empty;
            return;
        }

        CultureInfo culture = CultureProvider();
        string noteName = NoteLabel(noteNumber) ?? EditGrid.NoteName(noteNumber, culture);
        double absoluteBeat = _clip.StartBeat + Math.Max(0.0, beatPosition);
        string position = _project is null ? MainViewModel.FormatPosition(absoluteBeat, _beatsPerBar) : MeterMap.FromProject(_project).FormatPosition(absoluteBeat);
        PianoNoteViewModel? hoveredNote = FindNoteAt(beatPosition, noteNumber);
        string velocityText = hoveredNote is null
            ? string.Empty
            : " · " + (IsExpertLayout ? "Vel " + Math.Round(hoveredNote.Velocity * 127).ToString(CultureInfo.InvariantCulture) : Math.Round(hoveredNote.Velocity * 100).ToString(CultureInfo.InvariantCulture) + " %");
        HoverText = noteName + " · " + position + velocityText;
    }

    /// <summary>Löscht die Hover-Anzeige.</summary>
    public void ClearHover() => HoverText = string.Empty;

    /// <summary>Teilt eine Note an einer Position (Schere); beide Teile behalten Tonhöhe und Anschlag.</summary>
    public void SplitNoteAt(PianoNoteViewModel note, double beatPosition, bool snapToGrid = true)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (_clip is null || !hasOwner())
        {
            return;
        }

        double splitBeat = snapToGrid ? EditGrid.SnapToNearest(beatPosition, GridBeats) : beatPosition;
        if (splitBeat <= note.StartBeat + MinimumNoteLengthBeats || splitBeat >= note.EndBeat - MinimumNoteLengthBeats)
        {
            return;
        }

        BeginEditSession();
        double originalEnd = note.EndBeat;
        note.LengthBeats = splitBeat - note.StartBeat;
        // Kopie der Note: Wahrscheinlichkeit, Panorama, Wirbel, Stummschaltung und Klangwerte bleiben erhalten.
        NoteDefinition secondPart = note.Definition.Clone();
        secondPart.StartBeat = splitBeat;
        secondPart.LengthBeats = originalEnd - splitBeat;
        _clip.Definition.Notes.Add(secondPart);
        Notes.Add(new PianoNoteViewModel(secondPart));
        CompleteEdit("Edit_SplitNote");
    }

    /// <summary>Löscht eine Note (Radierer) als eigenen Rückgängig-Schritt.</summary>
    public void EraseNote(PianoNoteViewModel note)
    {
        ArgumentNullException.ThrowIfNull(note);
        DeleteNote(note);
    }

    /// <summary>Neu lesen, wenn sich andere Spuren oder die Tonart geändert haben.</summary>
    public void RefreshHelpers()
    {
        OnPropertyChanged(nameof(GhostNotes));
        RaiseCurrentChordChanged();
        OnPropertyChanged(nameof(SongOverview));
        OnPropertyChanged(nameof(DiatonicChords));
        OnPropertyChanged(nameof(SuggestedChords));
        OnPropertyChanged(nameof(ScaleText));
    }

    /// <summary>Akkordspur und aktueller Akkord neu (auch beim Wandern der Abspielposition in einen anderen Takt).</summary>
    private void RaiseCurrentChordChanged()
    {
        OnPropertyChanged(nameof(ChordTrack));
        OnPropertyChanged(nameof(CurrentChordEntry));
        OnPropertyChanged(nameof(HasCurrentChord));
        OnPropertyChanged(nameof(CurrentChordName));
        OnPropertyChanged(nameof(CurrentChordRoman));
        OnPropertyChanged(nameof(CurrentChordTonesText));
        OnPropertyChanged(nameof(CurrentChordKeys));
        CurrentChordChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Der aktuelle Akkord hat sich geändert (Klaviatur neu zeichnen).</summary>
    public event EventHandler? CurrentChordChanged;

    private IEnumerable<PianoNoteViewModel> AddChordStampNotes(NoteDefinition rootNote)
    {
        if (_chordStamp == ChordStamp.None || IsDrumTrack || _clip is null)
        {
            yield break;
        }

        Chord chord = _chordStamp == ChordStamp.Power
            ? new Chord(rootNote.NoteNumber % 12, ChordQuality.Power, 0)
            : ChordTheory.DiatonicChordOn(rootNote.NoteNumber, _keyRootPitchClass, _keyIsMinor, _chordStamp == ChordStamp.Seventh);
        int rootOffset = rootNote.NoteNumber - (rootNote.NoteNumber % 12) + chord.RootPitchClass;
        if (rootOffset > rootNote.NoteNumber)
        {
            rootOffset -= 12;
        }

        foreach (int interval in chord.Intervals.Where(interval => interval != 0))
        {
            int stampNoteNumber = rootOffset + interval;
            if (stampNoteNumber == rootNote.NoteNumber || stampNoteNumber > 127)
            {
                continue;
            }

            NoteDefinition stampNote = new() { StartBeat = rootNote.StartBeat, LengthBeats = rootNote.LengthBeats, NoteNumber = stampNoteNumber, Velocity = rootNote.Velocity * 0.92 };
            _clip.Definition.Notes.Add(stampNote);
            PianoNoteViewModel stampViewModel = new(stampNote);
            Notes.Add(stampViewModel);
            yield return stampViewModel;
        }
    }

    private void Humanize()
    {
        if (!hasOwner() || Notes.Count == 0)
        {
            return;
        }

        Random random = new(_humanizeSeed++);
        BeginEditSession();
        foreach (PianoNoteViewModel note in SelectedOrAllNotes())
        {
            note.StartBeat = Math.Max(0.0, note.StartBeat + ((random.NextDouble() * 2.0) - 1.0) * HumanizeTimingBeats);
            note.Velocity = Math.Clamp(note.Velocity + ((random.NextDouble() * 2.0) - 1.0) * HumanizeVelocity, 0.05, 1.0);
        }

        CompleteEdit("Edit_Humanize");
    }

    private double ChordInsertBeat()
    {
        if (_clip is null)
        {
            return 0.0;
        }

        if (Notes.Any(note => note.IsSelected))
        {
            return EditGrid.SnapUp(Notes.Where(note => note.IsSelected).Max(note => note.EndBeat), _beatsPerBar);
        }

        double playheadInClip = _playheadBeat;
        return playheadInClip >= 0 && playheadInClip < _clip.LengthBeats ? EditGrid.SnapDown(playheadInClip, _beatsPerBar) : 0.0;
    }

    private IEnumerable<int> NotesInRange(double startBeat, double endBeat)
        => Notes.Where(note => note.StartBeat < endBeat && note.EndBeat > startBeat).Select(note => note.NoteNumber);

    private void InsertChords(IReadOnlyList<Chord> chords, double startBeat, string descriptionKey)
    {
        if (_clip is null || !hasOwner() || IsDrumTrack)
        {
            return;
        }

        BeginEditSession();
        ClearSelection();
        for (int chordIndex = 0; chordIndex < chords.Count; chordIndex++)
        {
            double chordStart = startBeat + (chordIndex * _beatsPerBar);
            foreach (int noteNumber in chords[chordIndex].Voicing())
            {
                NoteDefinition noteDefinition = new() { StartBeat = chordStart, LengthBeats = _beatsPerBar, NoteNumber = noteNumber, Velocity = 0.75 };
                _clip.Definition.Notes.Add(noteDefinition);
                Notes.Add(new PianoNoteViewModel(noteDefinition) { IsSelected = true });
            }
        }

        CompleteEdit(descriptionKey);
        RefreshHelpers();
    }
}
