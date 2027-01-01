using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Werte unter dem Schritt-Raster.</summary>
public enum DrumValueLane
{
    /// <summary>Lautstärke (Anschlag).</summary>
    Velocity,

    /// <summary>Wahrscheinlichkeit, mit der der Schlag erklingt.</summary>
    Probability,

    /// <summary>Feines Vor- und Zurückschieben gegenüber dem Raster.</summary>
    Nudge,

    /// <summary>Wirbel: Schlag in 2, 3 oder 4 Schläge geteilt.</summary>
    Roll,

    /// <summary>Stereoposition des Schlags (links … rechts).</summary>
    Pan,
}

/// <summary>Auswahl einer Werte-Spur (Reiter).</summary>
/// <param name="Lane">Spur.</param>
/// <param name="Title">Beschriftung.</param>
public sealed record DrumLaneChoice(DrumValueLane Lane, string Title);

/// <summary>Ein Kästchen der Vorschau einer Vorlage (16 Schritte × Bassdrum, Snare, Hi-Hat).</summary>
/// <param name="ColorResourceKey">Farbe; leer = kein Schlag.</param>
public sealed record DrumPreviewCell(string ColorResourceKey);

/// <summary>Eine Zeile im Drum-Editor: ein Sound (eine Notennummer).</summary>
public sealed class DrumRowViewModel : ObservableObject
{
    private string _name = string.Empty;
    private string _metaText = string.Empty;
    private bool _isSelected;
    private bool _isMuted;
    private bool _isSolo;
    private int _hitCount;

    internal DrumRowViewModel(int noteNumber, string colorResourceKey)
    {
        NoteNumber = noteNumber;
        ColorResourceKey = colorResourceKey;
    }

    /// <summary>Notennummer des Sounds.</summary>
    public int NoteNumber { get; }

    /// <summary>Farbe der Sound-Gruppe (Bassdrum, Snare, Hi-Hat, Tom, Becken).</summary>
    public string ColorResourceKey { get; }

    /// <summary>Name des Sounds.</summary>
    public string Name
    {
        get => _name;
        internal set => SetProperty(ref _name, value);
    }

    /// <summary>Zweite Zeile: Zahl der Schläge, im Experten-Modus mit Notenname und -nummer.</summary>
    public string MetaText
    {
        get => _metaText;
        internal set => SetProperty(ref _metaText, value);
    }

    /// <summary>Anzahl der Schläge im Clip.</summary>
    public int HitCount
    {
        get => _hitCount;
        internal set => SetProperty(ref _hitCount, value);
    }

    /// <summary>Gewählte Zeile (ihre Werte stehen unter dem Raster).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Alle Schläge dieses Sounds sind stumm.</summary>
    public bool IsMuted
    {
        get => _isMuted;
        internal set => SetProperty(ref _isMuted, value);
    }

    /// <summary>Nur dieser Sound (und weitere Solo-Sounds) erklingt in diesem Clip.</summary>
    public bool IsSolo
    {
        get => _isSolo;
        internal set => SetProperty(ref _isSolo, value);
    }

    /// <summary>Länge der Zeile als Text („2 Takte“; ohne eigene Länge „Clip“).</summary>
    public string LengthText
    {
        get;
        internal set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>True, wenn sich die Zeile mit eigener Länge wiederholt.</summary>
    public bool HasOwnLength
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    /// <summary>Gesperrt: Vorlagen, Vorschläge, Variation und Fill lassen die Zeile stehen.</summary>
    public bool IsLocked
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    /// <summary>Menü der Länge (wird beim Öffnen neu gebaut).</summary>
    public IReadOnlyList<MenuEntryViewModel> LengthMenu => LengthMenuProvider();

    /// <summary>Baut das Menü der Länge (vom Editor gesetzt).</summary>
    internal Func<IReadOnlyList<MenuEntryViewModel>> LengthMenuProvider { get; set; } = () => [];

    /// <summary>Stumm umschalten (vom Editor gesetzt).</summary>
    public IRelayCommand ToggleMuteCommand { get; internal set; } = new RelayCommand(() => { });

    /// <summary>Solo umschalten (vom Editor gesetzt).</summary>
    public IRelayCommand ToggleSoloCommand { get; internal set; } = new RelayCommand(() => { });

    /// <summary>Sound anhören (vom Editor gesetzt).</summary>
    public IRelayCommand AuditionCommand { get; internal set; } = new RelayCommand(() => { });

    /// <summary>Zeile wählen (vom Editor gesetzt).</summary>
    public IRelayCommand SelectCommand { get; internal set; } = new RelayCommand(() => { });
}

/// <summary>Ein Musikstil im Groove-Helfer.</summary>
public sealed class DrumStyleViewModel : ObservableObject
{
    private bool _isSelected;

    internal DrumStyleViewModel(DrumGrooveStyle style, string title, IRelayCommand selectCommand)
    {
        Style = style;
        Title = title;
        SelectCommand = selectCommand;
    }

    /// <summary>Stil.</summary>
    public DrumGrooveStyle Style { get; }

    /// <summary>Name.</summary>
    public string Title { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Wählt den Stil.</summary>
    public IRelayCommand SelectCommand { get; }
}

/// <summary>Eine Vorlage im Groove-Helfer.</summary>
/// <param name="Template">Vorlage.</param>
/// <param name="Title">Name.</param>
/// <param name="Description">Wofür sie passt.</param>
/// <param name="PreviewCells">48 Kästchen: Bassdrum, Snare, Hi-Hat je 16 Schritte.</param>
public sealed record DrumTemplateViewModel(DrumGrooveTemplate Template, string Title, string Description, IReadOnlyList<DrumPreviewCell> PreviewCells);

/// <summary>
/// Drum-Editor: ersetzt bei Drum-Spuren die Piano-Roll. Eine Zeile je Sound, der ganze Clip als Schritt-Raster
/// (waagerecht blätterbar, gleicher Ausschnitt und gleiches Rückgängig wie die Piano-Roll), darunter Lautstärke,
/// Wahrscheinlichkeit, Verschiebung und Wirbel der gewählten Zeile, rechts der Groove-Helfer.
/// </summary>
public sealed partial class DrumEditorViewModel : ObservableObject
{
    /// <summary>Höhe einer Zeile in Pixeln.</summary>
    public const double RowHeight = 36.0;

    /// <summary>Größte Verschiebung gegenüber dem Raster (Anteil eines Schritts), damit der Schlag seinem Schritt zugeordnet bleibt.</summary>
    public const double MaximumNudge = 0.45;

    private const double TargetStepPixels = 28.0;
    private const double DefaultNewHitVelocity = 0.8;
    private const double PreviewNoteSeconds = 0.08;
    private static readonly int[] CoreNoteNumbers = [DrumGrooves.Kick, DrumGrooves.Snare, DrumGrooves.ClosedHiHat, DrumGrooves.OpenHiHat];
    private static readonly int[] KitNoteNumbers =
    [
        DrumGrooves.Kick, DrumGrooves.Snare, DrumGrooves.Rimshot, DrumGrooves.Clap, DrumGrooves.ClosedHiHat, DrumGrooves.OpenHiHat,
        DrumGrooves.HighTom, DrumGrooves.MidTom, DrumGrooves.LowTom, DrumGrooves.Crash, DrumGrooves.Ride, DrumGrooves.Cowbell,
    ];

    private static readonly double[] VelocityLevels = [0.35, 0.6, 0.8, 1.0];

    private readonly ILocalizationService _localizationService;
    private readonly Func<double> _tempoProvider;
    private readonly HashSet<int> _addedNoteNumbers = [];
    private readonly Dictionary<(int NoteNumber, int Step), PianoNoteViewModel> _hits = [];
    private readonly Stopwatch _previewClock = new();
    private readonly List<(double Seconds, bool IsNoteOn, int NoteNumber, double Velocity)> _previewEvents = [];
    private ClipViewModel? _observedClip;
    private ComplexityLevel _level = ComplexityLevel.Standard;
    private bool _showOnlyUsedSounds = true;
    private DrumRowViewModel? _selectedRow;
    private DrumValueLane _activeLane = DrumValueLane.Velocity;
    private DrumStyleViewModel? _selectedStyle;
    private IReadOnlyList<DrumStyleViewModel> _styles = [];
    private IReadOnlyList<DrumTemplateViewModel> _templates = [];
    private int _cursorRowIndex;
    private int _cursorStep;
    private bool? _paintAdds;
    private int _paintedRowIndex = -1;
    private bool _isSwingGesture;
    private int _previewEventIndex;
    private DrumTemplateViewModel? _previewingTemplate;
    private (double PixelsPerBeat, GridDivision Division)? _pianoRollView;

    /// <summary>Erzeugt den Editor; er hängt an der Piano-Roll (Clip, Ausschnitt, Rückgängig).</summary>
    public DrumEditorViewModel(PianoRollViewModel editor, ILocalizationService localizationService, Func<double> tempoProvider)
    {
        Editor = editor;
        _localizationService = localizationService;
        _tempoProvider = tempoProvider;
        Editor.PropertyChanged += OnEditorPropertyChanged;
        Editor.NotesChanged += (_, _) => RefreshFromNotes();
        _localizationService.CultureChanged += (_, _) => RefreshLocalization();
        InsertTemplateCommand = new RelayCommand<DrumTemplateViewModel>(InsertTemplate, template => template is not null && IsActive);
        PreviewTemplateCommand = new RelayCommand<DrumTemplateViewModel>(TogglePreview);
        AddVariationCommand = new RelayCommand(() => Editor.ApplyBulkEdit(clip => DrumGrooves.AddVariation(clip, Editor.BeatsPerBar), "Edit_DrumVariation", onlyThisPass: true), () => IsActive);
        AddFillCommand = new RelayCommand(() => Editor.ApplyBulkEdit(DrumGrooves.AddFill, "Edit_DrumFill", onlyThisPass: true), () => IsActive);
        CopySelectionCommand = new RelayCommand(CopySelection, () => IsActive && HasHitSelection);
        CutSelectionCommand = new RelayCommand(CutSelection, () => IsActive && HasHitSelection);
        PasteCommand = new RelayCommand(PasteAtCursor, () => IsActive && DrumClipboard.Hits.Count > 0);
        DuplicateSelectionCommand = new RelayCommand(DuplicateSelection, () => IsActive && HasHitSelection);
        DeleteSelectionCommand = new RelayCommand(DeleteSelectionOrCursor, () => IsActive);
        SelectAllHitsCommand = new RelayCommand(SelectAllHits, () => IsActive && Editor.Notes.Count > 0);
        SuggestCommand = new RelayCommand(InsertSuggestion, () => IsActive);
        RepeatBarCommand = new RelayCommand(() => RepeatBarAtCursor(), () => IsActive && Editor.ClipLengthBeats > Editor.BeatsPerBar + 1e-9);
        BuildStyles();
    }

    /// <summary>Die Piano-Roll, deren Clip, Ausschnitt (Zoom, Blättern), Raster und Rückgängig der Editor teilt.</summary>
    public PianoRollViewModel Editor { get; }

    /// <summary>Wird ausgelöst, wenn das Raster neu gezeichnet werden muss.</summary>
    public event EventHandler? StepsChanged;

    /// <summary>True, wenn ein Clip einer Drum-Spur offen ist: dann steht der Drum-Editor statt der Piano-Roll da.</summary>
    public bool IsActive => Editor.HasClip && Editor.IsDrumTrack;

    /// <summary>Zeilen (Sounds).</summary>
    public ObservableCollection<DrumRowViewModel> Rows { get; } = [];

    /// <summary>Höhe aller Zeilen zusammen.</summary>
    public double RowsHeight => Rows.Count * RowHeight;

    /// <summary>Gewählte Zeile.</summary>
    public DrumRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (ReferenceEquals(_selectedRow, value))
            {
                return;
            }

            if (_selectedRow is not null)
            {
                _selectedRow.IsSelected = false;
            }

            _selectedRow = value;
            if (_selectedRow is not null)
            {
                _selectedRow.IsSelected = true;
                _cursorRowIndex = Math.Max(0, Rows.IndexOf(_selectedRow));
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedRowTitle));
            OnPropertyChanged(nameof(SelectedRowColorResourceKey));
            RaiseStepsChanged();
        }
    }

    /// <summary>Name der gewählten Zeile (über den Werten).</summary>
    public string SelectedRowTitle => _selectedRow?.Name ?? string.Empty;

    /// <summary>Farbe der gewählten Zeile.</summary>
    public string SelectedRowColorResourceKey => _selectedRow?.ColorResourceKey ?? DesignTokenKeys.BrushKeyForToken(string.Empty);

    /// <summary>Titel: Spur · Clip.</summary>
    public string Title => Editor.Title;

    /// <summary>Schrittweiten, die im Drum-Editor sinnvoll sind.</summary>
    public IReadOnlyList<GridDivision> StepDivisions { get; } = [.. EditGrid.Divisions.Where(division => division.LengthBeats <= 0.5 + 1e-9)];

    /// <summary>Gewählte Schrittweite (das Raster der Piano-Roll).</summary>
    public GridDivision SelectedStepDivision
    {
        get => Editor.SelectedGridDivision;
        set
        {
            if (value is not null && !ReferenceEquals(Editor.SelectedGridDivision, value))
            {
                Editor.SelectedGridDivision = value;
                Editor.PixelsPerBeat = TargetStepPixels / value.LengthBeats;
                OnPropertyChanged();
                RefreshFromNotes();
            }
        }
    }

    /// <summary>Länge eines Schritts in Schlägen.</summary>
    public double StepBeats => Math.Max(1.0 / 64.0, Editor.GridBeats);

    /// <summary>Anzahl der Schritte über den ganzen Clip.</summary>
    public int StepCount => stepCountFor(StepBeats);

    /// <summary>Komplexitätsstufe (Bereich Editor).</summary>
    public ComplexityLevel Level
    {
        get => _level;
        set
        {
            if (SetProperty(ref _level, value))
            {
                if (value == ComplexityLevel.Beginner)
                {
                    ActiveLane = DrumValueLane.Velocity;
                }

                OnPropertyChanged(nameof(IsAtLeastStandard));
                OnPropertyChanged(nameof(IsExpertLayout));
                OnPropertyChanged(nameof(LaneChoices));
                RefreshRowTexts();
            }
        }
    }

    /// <summary>Standard oder Experte: Wahrscheinlichkeit, Verschiebung, Wirbel, Swing und Humanisieren.</summary>
    public bool IsAtLeastStandard => _level != ComplexityLevel.Beginner;

    /// <summary>Experte: Notennamen und -nummern an den Zeilen.</summary>
    public bool IsExpertLayout => _level == ComplexityLevel.Expert;

    /// <summary>Nur Sounds mit Schlägen zeigen (plus hinzugefügte); aus = das ganze Kit.</summary>
    public bool ShowOnlyUsedSounds
    {
        get => _showOnlyUsedSounds;
        set
        {
            if (SetProperty(ref _showOnlyUsedSounds, value))
            {
                ResetStickyRows();
                RebuildRows();
            }
        }
    }

    /// <summary>Menü „+ Sound aus dem Kit“: Sounds, die noch keine Zeile haben.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddSoundMenu => [.. KitNoteNumbers
        .Where(noteNumber => Rows.All(row => row.NoteNumber != noteNumber))
        .Select(noteNumber => MenuEntryViewModel.Item(SoundName(noteNumber), new RelayCommand(() => AddSoundRow(noteNumber))))];

    /// <summary>True, wenn das Kit noch Sounds ohne Zeile hat.</summary>
    public bool CanAddSound => KitNoteNumbers.Any(noteNumber => Rows.All(row => row.NoteNumber != noteNumber));

    /// <summary>Kurzliste der noch freien Sounds („Ride · Kuhglocke …“).</summary>
    public string FreeSoundsText
    {
        get
        {
            List<string> names = [.. KitNoteNumbers.Where(noteNumber => Rows.All(row => row.NoteNumber != noteNumber)).Select(SoundName)];
            return names.Count == 0 ? _localizationService["DrumEditor_KitComplete"]
                : string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_FreeSounds"], string.Join(" · ", names));
        }
    }

    /// <summary>Reiter der Werte-Spur (Einstieg nur Lautstärke).</summary>
    public IReadOnlyList<DrumLaneChoice> LaneChoices => IsAtLeastStandard
        ? [Choice(DrumValueLane.Velocity), Choice(DrumValueLane.Probability), Choice(DrumValueLane.Nudge), Choice(DrumValueLane.Roll), Choice(DrumValueLane.Pan)]
        : [Choice(DrumValueLane.Velocity)];

    /// <summary>Gezeigte Werte-Spur.</summary>
    public DrumValueLane ActiveLane
    {
        get => _activeLane;
        set
        {
            if (SetProperty(ref _activeLane, value))
            {
                OnPropertyChanged(nameof(LaneHint));
                OnPropertyChanged(nameof(LaneTopText));
                OnPropertyChanged(nameof(LaneMiddleText));
                OnPropertyChanged(nameof(LaneBottomText));
                RaiseStepsChanged();
            }
        }
    }

    /// <summary>Hinweis rechts über der Werte-Spur.</summary>
    public string LaneHint => _localizationService["DrumEditor_LaneHint" + _activeLane];

    /// <summary>Beschriftung oben an der Werte-Spur.</summary>
    public string LaneTopText => _activeLane switch
    {
        DrumValueLane.Velocity => "127",
        DrumValueLane.Probability => "100 %",
        DrumValueLane.Nudge => _localizationService["DrumEditor_NudgeLate"],
        DrumValueLane.Pan => _localizationService["DrumEditor_PanRight"],
        _ => "4×",
    };

    /// <summary>Beschriftung in der Mitte.</summary>
    public string LaneMiddleText => _activeLane switch
    {
        DrumValueLane.Velocity => "64",
        DrumValueLane.Probability => "50 %",
        DrumValueLane.Nudge => _localizationService["DrumEditor_NudgeExact"],
        DrumValueLane.Pan => _localizationService["DrumEditor_PanCenter"],
        _ => "2×",
    };

    /// <summary>Beschriftung unten.</summary>
    public string LaneBottomText => _activeLane switch
    {
        DrumValueLane.Velocity => "0",
        DrumValueLane.Probability => "0 %",
        DrumValueLane.Nudge => _localizationService["DrumEditor_NudgeEarly"],
        DrumValueLane.Pan => _localizationService["DrumEditor_PanLeft"],
        _ => _localizationService["DrumEditor_RollOff"],
    };

    /// <summary>Swing des Clips in Prozent (50 = gerade).</summary>
    public double SwingPercent
    {
        get => Editor.Clip?.Definition.SwingPercent ?? NoteTiming.StraightSwingPercent;
        set
        {
            if (Editor.Clip is not { } clip || (Editor.Track is null && !Editor.IsExternalClip))
            {
                return;
            }

            double clampedValue = Math.Round(Math.Clamp(value, NoteTiming.StraightSwingPercent, NoteTiming.MaximumSwingPercent));
            if (Math.Abs(clip.Definition.SwingPercent - clampedValue) < 1e-9)
            {
                return;
            }

            if (!_isSwingGesture)
            {
                Editor.BeginEditSession();
            }

            clip.Definition.SwingPercent = clampedValue;
            if (_isSwingGesture)
            {
                Editor.Track?.RebuildNotePlayback();
            }
            else
            {
                Editor.CommitEditSession("Edit_Swing");
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(SwingText));
        }
    }

    /// <summary>Swing als Text („56 %“).</summary>
    public string SwingText => string.Format(CultureInfo.CurrentCulture, "{0:0} %", SwingPercent);

    /// <summary>Stile im Groove-Helfer.</summary>
    public IReadOnlyList<DrumStyleViewModel> Styles => _styles;

    /// <summary>Vorlagen des gewählten Stils.</summary>
    public IReadOnlyList<DrumTemplateViewModel> Templates => _templates;

    /// <summary>Überschrift der Vorlagen („Vorlagen für Pop“).</summary>
    public string TemplatesTitle => string.Format(CultureInfo.CurrentCulture, _localizationService["Groove_TemplatesFor"], _selectedStyle?.Title ?? string.Empty);

    /// <summary>Groove-Tipp zum gewählten Stil.</summary>
    public string GrooveTip => _selectedStyle is null ? string.Empty : _localizationService[_selectedStyle.Style.TipKey];

    /// <summary>Vorlage in den Clip einsetzen (ersetzt seinen Inhalt; rückgängig machbar).</summary>
    public IRelayCommand<DrumTemplateViewModel> InsertTemplateCommand { get; }

    /// <summary>Vorlage anhören bzw. Vorhören beenden.</summary>
    public IRelayCommand<DrumTemplateViewModel> PreviewTemplateCommand { get; }

    /// <summary>Variation in jedem zweiten Takt.</summary>
    public IRelayCommand AddVariationCommand { get; }

    /// <summary>Fill im letzten Schlag des Clips.</summary>
    public IRelayCommand AddFillCommand { get; }

    /// <summary>Gerade vorgehörte Vorlage.</summary>
    public DrumTemplateViewModel? PreviewingTemplate => _previewingTemplate;

    /// <summary>Zeile unter der Tastatur-Markierung.</summary>
    public int CursorRowIndex => _cursorRowIndex;

    /// <summary>Schritt unter der Tastatur-Markierung.</summary>
    public int CursorStep => _cursorStep;

    /// <summary>Fußzeile: Zahl der ausgewählten Schläge, sonst gewählte Zeile und Zahl ihrer Schläge.</summary>
    public string StatusText => SelectedHitCount is int selectedCount and > 0 ? selectionStatusText(selectedCount)
        : _selectedRow is null ? string.Empty
        : string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_Status"], _selectedRow.Name, _selectedRow.HitCount, Math.Max(1, (int)Math.Ceiling(Editor.ClipLengthBeats / Math.Max(1, Editor.BeatsPerBar))));

    // ===== Raster =====

    /// <summary>Länge eines Schritts in dieser Zeile (eigenes Raster oder das des Editors).</summary>
    public double RowStepBeats(int rowIndex) => rowIndex >= 0 && rowIndex < Rows.Count ? stepBeatsFor(Rows[rowIndex].NoteNumber) : StepBeats;

    /// <summary>Anzahl der Schritte dieser Zeile über den ganzen Clip.</summary>
    public int RowStepCount(int rowIndex) => stepCountFor(RowStepBeats(rowIndex));

    /// <summary>Beginn eines Schritts dieser Zeile relativ zum Clip.</summary>
    public double StepStartBeat(int rowIndex, int step) => step * RowStepBeats(rowIndex);

    /// <summary>Länge eines Schritts in der gewählten Zeile (Werte-Spur).</summary>
    public double LaneStepBeats => _selectedRow is null ? StepBeats : stepBeatsFor(_selectedRow.NoteNumber);

    /// <summary>Anzahl der Schritte in der gewählten Zeile (Werte-Spur).</summary>
    public int LaneStepCount => stepCountFor(LaneStepBeats);

    /// <summary>Schlag in einer Zeile an einem Schritt, sonst null.</summary>
    public PianoNoteViewModel? HitAt(int rowIndex, int step)
        => rowIndex >= 0 && rowIndex < Rows.Count && _hits.TryGetValue((Rows[rowIndex].NoteNumber, step), out PianoNoteViewModel? hit) ? hit : null;

    /// <summary>Beginnt Malen: Klick auf ein leeres Feld setzt (und Ziehen setzt weiter), auf ein volles löscht; rechts löscht immer.</summary>
    /// <param name="rowIndex">Zeile.</param>
    /// <param name="step">Schritt.</param>
    /// <param name="erase">Nur löschen.</param>
    /// <param name="onlyThisPass">Bei Spuren mit eigener Länge nur in diesem Durchlauf (Alt).</param>
    public void BeginPaint(int rowIndex, int step, bool erase, bool onlyThisPass = false)
    {
        if (!IsActive || rowIndex < 0 || rowIndex >= Rows.Count || step < 0 || step >= RowStepCount(rowIndex))
        {
            return;
        }

        EndHintTrial();
        SelectedRow = Rows[rowIndex];
        _cursorRowIndex = rowIndex;
        _cursorStep = step;
        // Malen beginnt ohne Auswahl: Entf und Werte wirken danach wieder auf die Markierung.
        if (clearSelectionCore())
        {
            onSelectionChanged();
        }

        Editor.BeginGesture();
        Editor.EditsOnlyThisPass = onlyThisPass;
        _paintAdds = !erase && HitAt(rowIndex, step) is null;
        _paintedRowIndex = rowIndex;
        ApplyPaint(rowIndex, step, audition: true);
    }

    /// <summary>Malen über weitere Felder (gleiche Aktion wie beim ersten Feld).</summary>
    public void PaintAt(int rowIndex, int step)
    {
        if (_paintAdds is null || rowIndex < 0 || rowIndex >= Rows.Count || step < 0 || step >= RowStepCount(rowIndex))
        {
            return;
        }

        ApplyPaint(rowIndex, step, audition: rowIndex != _paintedRowIndex);
        _paintedRowIndex = rowIndex;
    }

    /// <summary>Beendet das Malen (ein Rückgängig-Schritt).</summary>
    public void EndPaint()
    {
        if (_paintAdds is null)
        {
            return;
        }

        _paintAdds = null;
        _paintedRowIndex = -1;
        Editor.CompleteGesture("Edit_DrumSteps");
    }

    /// <summary>Bricht das Malen ab (Esc).</summary>
    public void CancelPaint()
    {
        if (_paintAdds is null)
        {
            return;
        }

        _paintAdds = null;
        Editor.CancelGesture();
        RefreshFromNotes();
    }

    // ===== Tastatur =====

    /// <summary>Bewegt die Tastatur-Markierung.</summary>
    public void MoveCursor(int rowDelta, int stepDelta)
    {
        if (Rows.Count == 0)
        {
            return;
        }

        double cursorBeat = StepStartBeat(_cursorRowIndex, _cursorStep);
        int previousRowIndex = _cursorRowIndex;
        _cursorRowIndex = Math.Clamp(_cursorRowIndex + rowDelta, 0, Rows.Count - 1);
        double rowStepBeats = RowStepBeats(_cursorRowIndex);
        if (_cursorRowIndex != previousRowIndex)
        {
            // Zeile mit anderem Raster: an derselben Stelle der Zeit bleiben.
            _cursorStep = (int)Math.Floor((cursorBeat / rowStepBeats) + 1e-6);
        }

        _cursorStep = Math.Clamp(_cursorStep + stepDelta, 0, Math.Max(0, RowStepCount(_cursorRowIndex) - 1));
        SelectedRow = Rows[_cursorRowIndex];
        double stepStart = StepStartBeat(_cursorRowIndex, _cursorStep);
        if (stepStart < Editor.HorizontalOffsetBeats || stepStart + rowStepBeats > Editor.HorizontalOffsetBeats + Editor.VisibleBeats)
        {
            Editor.HorizontalOffsetBeats = stepStart - (Editor.VisibleBeats / 2.0);
        }

        RaiseStepsChanged();
    }

    /// <summary>Eingabetaste: Schritt unter der Markierung setzen oder löschen (die Leertaste bleibt Start/Stopp).</summary>
    public void ToggleAtCursor()
    {
        BeginPaint(_cursorRowIndex, _cursorStep, erase: false);
        EndPaint();
    }

    /// <summary>Tasten 1 bis 4: Lautstärke leise bis betont (setzt den Schlag, falls leer).</summary>
    public void SetVelocityLevelAtCursor(int level)
    {
        if (!IsActive || Rows.Count == 0)
        {
            return;
        }

        double velocity = VelocityLevels[Math.Clamp(level, 1, VelocityLevels.Length) - 1];
        Editor.BeginGesture();
        if (HitAt(_cursorRowIndex, _cursorStep) is { } hit)
        {
            hit.Velocity = velocity;
            Editor.NotifyNotesEditedDuringGesture();
        }
        else
        {
            AddHit(_cursorRowIndex, _cursorStep, velocity);
        }

        Editor.SendLiveNote(true, Rows[_cursorRowIndex].NoteNumber, velocity);
        Editor.SendLiveNote(false, Rows[_cursorRowIndex].NoteNumber, 0.0);
        Editor.CompleteGesture("Edit_DrumVelocity");
    }

    /// <summary>Taste R: Wirbel des Schlags 1 → 2 → 3 → 4 → 1.</summary>
    public void CycleRollAtCursor()
    {
        if (!IsAtLeastStandard || HitAt(_cursorRowIndex, _cursorStep) is not { } hit)
        {
            return;
        }

        Editor.BeginGesture();
        hit.Repeats = hit.Repeats >= NoteTiming.MaximumRepeats ? 1 : hit.Repeats + 1;
        Editor.NotifyNotesEditedDuringGesture();
        Editor.CompleteGesture("Edit_DrumRoll");
    }

    /// <summary>Entf: Schlag unter der Markierung löschen.</summary>
    public void DeleteAtCursor()
    {
        if (HitAt(_cursorRowIndex, _cursorStep) is { } hit)
        {
            Editor.BeginGesture();
            Editor.RemoveNoteDuringGesture(hit);
            Editor.CompleteGesture("Edit_DrumSteps");
        }
    }

    // ===== Werte-Spur =====

    /// <summary>Wert des Schlags der gewählten Zeile an einem Schritt (0 … 1), null = kein Schlag.</summary>
    public double? LaneValue(int step)
    {
        if (_selectedRow is null || !_hits.TryGetValue((_selectedRow.NoteNumber, step), out PianoNoteViewModel? hit))
        {
            return null;
        }

        return _activeLane switch
        {
            DrumValueLane.Velocity => hit.Velocity,
            DrumValueLane.Probability => hit.Probability,
            DrumValueLane.Nudge => 0.5 + (((hit.StartBeat - (step * LaneStepBeats)) / LaneStepBeats) / (2.0 * MaximumNudge)),
            DrumValueLane.Pan => 0.5 + (hit.Pan / 2.0),
            _ => (hit.Repeats - 1) / (double)(NoteTiming.MaximumRepeats - 1),
        };
    }

    /// <summary>Beginnt das Zeichnen in der Werte-Spur.</summary>
    public void BeginLaneEdit()
    {
        beginLaneGroupCheck();
        Editor.BeginGesture();
    }

    /// <summary>Setzt den Wert eines Schritts (0 … 1); leere Schritte bleiben leer.</summary>
    public void SetLaneValue(int step, double normalizedValue)
    {
        bool isGroupEdit = tryApplyLaneGroup(ref step);
        if (_selectedRow is null || !_hits.TryGetValue((_selectedRow.NoteNumber, step), out PianoNoteViewModel? hit))
        {
            return;
        }

        double value = Math.Clamp(normalizedValue, 0.0, 1.0);
        switch (_activeLane)
        {
            case DrumValueLane.Velocity:
                hit.Velocity = Math.Max(0.02, value);
                break;
            case DrumValueLane.Probability:
                hit.Probability = Math.Round(value * 20.0) / 20.0;
                break;
            case DrumValueLane.Nudge:
                double nudge = Math.Abs(value - 0.5) < 0.04 ? 0.0 : (value - 0.5) * 2.0 * MaximumNudge;
                hit.StartBeat = Math.Max(0.0, (step + nudge) * LaneStepBeats);
                break;
            case DrumValueLane.Pan:
                // Nahe der Mitte rastet der Wert auf „Mitte“ ein.
                hit.Pan = Math.Abs(value - 0.5) < 0.04 ? 0.0 : Math.Round((value - 0.5) * 2.0, 2);
                break;
            default:
                hit.Repeats = 1 + (int)Math.Round(value * (NoteTiming.MaximumRepeats - 1));
                break;
        }

        if (isGroupEdit)
        {
            propagateLaneGroup();
        }

        Editor.NotifyNotesEditedDuringGesture();
    }

    /// <summary>Schließt das Zeichnen in der Werte-Spur ab.</summary>
    public void EndLaneEdit()
    {
        beginLaneGroupCheck();
        completeLaneGesture();
    }

    private void completeLaneGesture() => Editor.CompleteGesture(_activeLane switch
    {
        DrumValueLane.Velocity => "Edit_DrumVelocity",
        DrumValueLane.Probability => "Edit_DrumProbability",
        DrumValueLane.Nudge => "Edit_DrumNudge",
        DrumValueLane.Pan => "Edit_DrumPan",
        _ => "Edit_DrumRoll",
    });

    // ===== Swing-Geste (Schieberegler) =====

    /// <summary>Beginn des Ziehens am Swing-Regler: Wiedergabe folgt live, ein Rückgängig-Schritt am Ende.</summary>
    public void BeginSwingGesture()
    {
        if ((Editor.Track is not null || Editor.IsExternalClip) && !_isSwingGesture)
        {
            Editor.BeginEditSession();
            _isSwingGesture = true;
        }
    }

    /// <summary>Ende des Ziehens am Swing-Regler.</summary>
    public void CompleteSwingGesture()
    {
        if (_isSwingGesture)
        {
            _isSwingGesture = false;
            Editor.CommitEditSession("Edit_Swing");
        }
    }

    // ===== Vorhören der Vorlagen (Takt des Hauptfensters) =====

    /// <summary>Spielt fällige Schläge der Vorlage (aus dem Bild-Takt des Hauptfensters aufgerufen).</summary>
    public void Tick()
    {
        if (_previewingTemplate is null)
        {
            return;
        }

        double elapsedSeconds = _previewClock.Elapsed.TotalSeconds;
        while (_previewEventIndex < _previewEvents.Count && _previewEvents[_previewEventIndex].Seconds <= elapsedSeconds)
        {
            (_, bool isNoteOn, int noteNumber, double velocity) = _previewEvents[_previewEventIndex++];
            Editor.SendLiveNote(isNoteOn, noteNumber, velocity);
        }

        if (_previewEventIndex >= _previewEvents.Count)
        {
            StopPreview();
        }
    }

    /// <summary>Beendet das Vorhören.</summary>
    public void StopPreview()
    {
        if (_previewingTemplate is null)
        {
            return;
        }

        for (; _previewEventIndex < _previewEvents.Count; _previewEventIndex++)
        {
            if (!_previewEvents[_previewEventIndex].IsNoteOn)
            {
                Editor.SendLiveNote(false, _previewEvents[_previewEventIndex].NoteNumber, 0.0);
            }
        }

        _previewingTemplate = null;
        _previewEvents.Clear();
        _previewClock.Reset();
        OnPropertyChanged(nameof(PreviewingTemplate));
    }

    // ===== intern =====

    private double stepBeatsFor(int noteNumber) => Editor.Clip?.Definition is { } clip ? DrumRows.StepBeats(clip, noteNumber, StepBeats) : StepBeats;

    private int stepCountFor(double stepBeats) => (int)Math.Ceiling((Editor.ClipLengthBeats / stepBeats) - 1e-6);

    private DrumLaneChoice Choice(DrumValueLane lane) => new(lane, _localizationService["DrumEditor_Lane" + lane]);

    private void ApplyPaint(int rowIndex, int step, bool audition)
    {
        DrumRowViewModel row = Rows[rowIndex];
        PianoNoteViewModel? hit = HitAt(rowIndex, step);
        if (_paintAdds == true && hit is null)
        {
            // Ein leuchtendes Feld bringt seine Lautstärke mit.
            double velocity = HintAt(rowIndex, step)?.Velocity ?? DefaultNewHitVelocity;
            _erasedPositions.Remove(erasedKey(row.NoteNumber, step));
            AddHit(rowIndex, step, velocity);
            if (audition)
            {
                Editor.SendLiveNote(true, row.NoteNumber, velocity);
                Editor.SendLiveNote(false, row.NoteNumber, 0.0);
            }
        }
        else if (_paintAdds == false && hit is not null)
        {
            _erasedPositions.Add(erasedKey(row.NoteNumber, step));
            Editor.RemoveNoteDuringGesture(hit);
        }
    }

    private void AddHit(int rowIndex, int step, double velocity)
    {
        DrumRowViewModel row = Rows[rowIndex];
        // Vorher merken: Der neue Schlag klingt zuerst, danach gilt die Zeile nicht mehr als stumm.
        bool isRowMuted = row.IsMuted;
        PianoNoteViewModel? hit = Editor.AddHitDuringGesture(StepStartBeat(rowIndex, step), RowStepBeats(rowIndex), row.NoteNumber, velocity);
        if (hit is not null && isRowMuted)
        {
            hit.IsMuted = true;
        }
    }

    private void AddSoundRow(int noteNumber)
    {
        _addedNoteNumbers.Add(noteNumber);
        RebuildRows();
        SelectedRow = Rows.FirstOrDefault(row => row.NoteNumber == noteNumber);
        Editor.SendLiveNote(true, noteNumber, DefaultNewHitVelocity);
        Editor.SendLiveNote(false, noteNumber, 0.0);
    }

    private void ToggleMute(DrumRowViewModel row)
    {
        bool mute = !row.IsMuted;
        if (row.HitCount == 0)
        {
            return;
        }

        Editor.ApplyBulkEdit(clip =>
        {
            foreach (NoteDefinition note in clip.Notes.Where(note => note.NoteNumber == row.NoteNumber))
            {
                note.IsMuted = mute;
            }

            if (DrumLanes.Find(clip, row.NoteNumber) is { } lane)
            {
                // Auch Schläge, die gerade in keinem Durchlauf zu sehen sind.
                foreach (NoteDefinition hit in lane.Hits.Concat(lane.Overrides.Select(laneOverride => laneOverride.Hit).OfType<NoteDefinition>()))
                {
                    hit.IsMuted = mute;
                }
            }
        }, mute ? "Edit_DrumMute" : "Edit_DrumUnmute");
    }

    private void ToggleSolo(DrumRowViewModel row)
    {
        if (Editor.Clip is not { } clip || (Editor.Track is null && !Editor.IsExternalClip))
        {
            return;
        }

        HashSet<int> solo = [.. clip.Definition.SoloNoteNumbers];
        if (!solo.Remove(row.NoteNumber))
        {
            solo.Add(row.NoteNumber);
        }

        // Neue Menge statt Änderung: der Audio-Thread liest sie gleichzeitig.
        clip.Definition.SoloNoteNumbers = solo;
        Editor.Track?.RebuildNotePlayback();
        Editor.ShareSoloWithLauncher(solo);
        RefreshRowStates();
        refreshHints();
    }

    private static void ClearSolo(ClipViewModel? clip)
    {
        // Clips ohne Spur (Spielplatz) haben ihr Solo beim Platz; dort bleibt es bis zum Wechsel des Platzes.
        if (clip is not null && clip.Definition.SoloNoteNumbers.Count > 0 && clip.Track is not null)
        {
            clip.Definition.SoloNoteNumbers = [];
            clip.Track.RebuildNotePlayback();
        }
    }

    private void Audition(DrumRowViewModel row)
    {
        Editor.SendLiveNote(true, row.NoteNumber, DefaultNewHitVelocity);
        Editor.SendLiveNote(false, row.NoteNumber, 0.0);
    }

    private void InsertTemplate(DrumTemplateViewModel? template)
    {
        if (template is null || !IsActive)
        {
            return;
        }

        StopPreview();
        Editor.ApplyBulkEdit(template.Template.WriteInto, "Edit_DrumTemplate");
        OnPropertyChanged(nameof(SwingPercent));
        OnPropertyChanged(nameof(SwingText));
    }

    private void TogglePreview(DrumTemplateViewModel? template)
    {
        bool wasSameTemplate = ReferenceEquals(_previewingTemplate, template);
        StopPreview();
        if (template is null || wasSameTemplate || !Editor.HasClip)
        {
            return;
        }

        // Zwei Durchläufe im Tempo des Songs, mit dem Swing der Vorlage.
        double secondsPerBeat = 60.0 / Math.Clamp(_tempoProvider(), 20.0, 400.0);
        MidiClipDefinition previewClip = new() { LengthBeats = DrumGrooveTemplate.LengthBeats * 2.0 };
        template.Template.WriteInto(previewClip);
        foreach (NoteDefinition note in previewClip.Notes)
        {
            double startBeat = NoteTiming.PlayedStartBeat(previewClip, note);
            int repeats = NoteTiming.RepeatCount(note);
            for (int repeatIndex = 0; repeatIndex < repeats; repeatIndex++)
            {
                double onSeconds = (startBeat + (repeatIndex * note.LengthBeats / repeats)) * secondsPerBeat;
                _previewEvents.Add((onSeconds, true, note.NoteNumber, note.Velocity));
                _previewEvents.Add((onSeconds + PreviewNoteSeconds, false, note.NoteNumber, 0.0));
            }
        }

        _previewEvents.Sort((first, second) => first.Seconds.CompareTo(second.Seconds));
        _previewEventIndex = 0;
        _previewingTemplate = template;
        _previewClock.Restart();
        OnPropertyChanged(nameof(PreviewingTemplate));
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs changeArguments)
    {
        switch (changeArguments.PropertyName)
        {
            case nameof(PianoRollViewModel.Clip) or nameof(PianoRollViewModel.HasClip) or nameof(PianoRollViewModel.IsDrumTrack):
                OnClipChanged();
                break;
            case nameof(PianoRollViewModel.SelectedGridDivision) or nameof(PianoRollViewModel.GridBeats):
                OnPropertyChanged(nameof(SelectedStepDivision));
                OnPropertyChanged(nameof(StepBeats));
                OnPropertyChanged(nameof(StepCount));
                RefreshFromNotes();
                break;
            case nameof(PianoRollViewModel.ClipLengthBeats):
                OnPropertyChanged(nameof(StepCount));
                refreshHints();
                RaiseStepsChanged();
                break;
            case nameof(PianoRollViewModel.HorizontalOffsetBeats) or nameof(PianoRollViewModel.PixelsPerBeat):
                EndHintTrial();
                keepHintsInView();
                break;
            case nameof(PianoRollViewModel.Title):
                OnPropertyChanged(nameof(Title));
                break;
            default:
                break;
        }
    }

    private void OnClipChanged()
    {
        if (!ReferenceEquals(_observedClip, Editor.Clip))
        {
            // Nach Rückgängig gehört derselbe Clip zu einem neuen Objekt: dann Ausschnitt und Solo behalten.
            bool isSamePlace = _observedClip is not null && Editor.Clip is not null
                && ReferenceEquals(_observedClip.Track, Editor.Clip.Track)
                && Math.Abs(_observedClip.StartBeat - Editor.Clip.StartBeat) < 1e-9;
            if (!isSamePlace)
            {
                ClearSolo(_observedClip);
            }

            _observedClip = Editor.Clip;
            if (!isSamePlace && IsActive)
            {
                PrepareViewForDrums();
                ResetStickyRows();
                _erasedPositions.Clear();
            }
            else if (!IsActive && Editor.HasClip && _pianoRollView is (double pixelsPerBeat, GridDivision division))
            {
                // Zurück in der Piano-Roll: deren Zoom und Raster wie vor dem Drum-Clip.
                _pianoRollView = null;
                Editor.SelectedGridDivision = division;
                Editor.PixelsPerBeat = pixelsPerBeat;
            }
        }

        StopPreview();
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(StepCount));
        OnPropertyChanged(nameof(SwingPercent));
        OnPropertyChanged(nameof(SwingText));
        AddVariationCommand.NotifyCanExecuteChanged();
        AddFillCommand.NotifyCanExecuteChanged();
        InsertTemplateCommand.NotifyCanExecuteChanged();
        SuggestCommand.NotifyCanExecuteChanged();
        notifyEditCommands();
        RebuildRows();
    }

    private void PrepareViewForDrums()
    {
        _pianoRollView ??= (Editor.PixelsPerBeat, Editor.SelectedGridDivision);
        if (StepDivisions.All(division => !ReferenceEquals(division, Editor.SelectedGridDivision)))
        {
            Editor.SelectGridDivision(0.25);
        }

        Editor.PixelsPerBeat = TargetStepPixels / StepBeats;
        Editor.HorizontalOffsetBeats = 0.0;
        _cursorStep = 0;
        _cursorRowIndex = 0;
        OnPropertyChanged(nameof(SelectedStepDivision));
    }

    private void RefreshFromNotes()
    {
        _hits.Clear();
        if (IsActive)
        {
            foreach (PianoNoteViewModel note in Editor.Notes)
            {
                int step = (int)Math.Round(note.StartBeat / stepBeatsFor(note.NoteNumber));
                _hits.TryAdd((note.NoteNumber, step), note);
            }
        }

        refreshLaneCells();
        if (IsActive && _paintAdds is null && NeedsRowRebuild())
        {
            RebuildRows();
            return;
        }

        RefreshRowStates();
        OnPropertyChanged(nameof(StepCount));
        OnPropertyChanged(nameof(SelectedHitCount));
        OnPropertyChanged(nameof(HasHitSelection));
        notifyEditCommands();
        refreshHints();
        RaiseStepsChanged();
    }

    private bool NeedsRowRebuild()
    {
        HashSet<int> wanted = [.. WantedNoteNumbers()];
        return wanted.Count != Rows.Count || Rows.Any(row => !wanted.Contains(row.NoteNumber));
    }

    // Zeilen bleiben stehen, solange der Clip offen ist (auch wenn ihr letzter Schlag gelöscht wird), damit nichts springt.
    private IEnumerable<int> WantedNoteNumbers()
    {
        IEnumerable<int> candidates = Editor.Notes.Select(note => note.NoteNumber).Concat(_addedNoteNumbers);
        if (!_showOnlyUsedSounds)
        {
            candidates = candidates.Concat(KitNoteNumbers);
        }

        return candidates.Distinct().OrderBy(SortKey);
    }

    // Beim Öffnen: die benutzten Sounds; ein leerer Clip beginnt mit Bassdrum, Snare und den Hi-Hats.
    private void ResetStickyRows()
    {
        _addedNoteNumbers.Clear();
        _addedNoteNumbers.UnionWith(Editor.Notes.Select(note => note.NoteNumber));
        if (_addedNoteNumbers.Count == 0)
        {
            _addedNoteNumbers.UnionWith(CoreNoteNumbers);
        }
    }

    private static int SortKey(int noteNumber)
    {
        int kitIndex = Array.IndexOf(KitNoteNumbers, noteNumber);
        if (kitIndex >= 0)
        {
            return kitIndex * 2;
        }

        // Andere Belegungen desselben Sounds (z. B. Bassdrum 35) direkt hinter dem Kit-Eintrag, Unbekanntes ans Ende.
        int? siblingIndex = DrumMachine.SoundForNote(noteNumber) is DrumSoundKind kind
            ? Array.FindIndex(KitNoteNumbers, kitNote => DrumMachine.SoundForNote(kitNote) == kind)
            : null;
        return siblingIndex is int index and >= 0 ? (index * 2) + 1 : 1000 + noteNumber;
    }

    private void RebuildRows()
    {
        int? selectedNoteNumber = _selectedRow?.NoteNumber;
        Rows.Clear();
        _selectedRow = null;
        if (IsActive)
        {
            _addedNoteNumbers.UnionWith(Editor.Notes.Select(note => note.NoteNumber));
            foreach (int noteNumber in WantedNoteNumbers())
            {
                DrumRowViewModel row = new(noteNumber, ColorKeyFor(noteNumber));
                row.ToggleMuteCommand = new RelayCommand(() => ToggleMute(row));
                row.ToggleSoloCommand = new RelayCommand(() => ToggleSolo(row));
                row.AuditionCommand = new RelayCommand(() => Audition(row));
                row.SelectCommand = new RelayCommand(() => SelectedRow = row);
                row.LengthMenuProvider = () => BuildLengthMenu(row);
                Rows.Add(row);
            }
        }

        RefreshRowTexts();
        RefreshRowStates();
        SelectedRow = Rows.FirstOrDefault(row => row.NoteNumber == selectedNoteNumber)
            ?? Rows.FirstOrDefault(row => row.NoteNumber == DrumGrooves.Snare)
            ?? Rows.FirstOrDefault();
        _cursorRowIndex = Math.Clamp(_cursorRowIndex, 0, Math.Max(0, Rows.Count - 1));
        OnPropertyChanged(nameof(RowsHeight));
        OnPropertyChanged(nameof(AddSoundMenu));
        OnPropertyChanged(nameof(CanAddSound));
        OnPropertyChanged(nameof(FreeSoundsText));
        refreshHints();
        RaiseStepsChanged();
    }

    private void RefreshRowStates()
    {
        HashSet<int> solo = Editor.Clip?.Definition.SoloNoteNumbers ?? [];
        foreach (DrumRowViewModel row in Rows)
        {
            List<PianoNoteViewModel> rowNotes = [.. Editor.Notes.Where(note => note.NoteNumber == row.NoteNumber)];
            row.HitCount = rowNotes.Count;
            row.IsMuted = rowNotes.Count > 0 && rowNotes.All(note => note.IsMuted);
            row.IsSolo = solo.Contains(row.NoteNumber);
        }

        RefreshRowTexts();
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CycleHint));
    }

    private void RefreshRowTexts()
    {
        foreach (DrumRowViewModel row in Rows)
        {
            row.Name = SoundName(row.NoteNumber);
            refreshRowLength(row);
            string hits = string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_HitCount"], row.HitCount);
            row.MetaText = IsExpertLayout
                ? string.Format(CultureInfo.InvariantCulture, "{0} · {1} · {2}", NoteName(row.NoteNumber), row.NoteNumber, hits)
                : hits;
            refreshRowSettings(row);
        }

        OnPropertyChanged(nameof(SelectedRowTitle));
    }

    private void RefreshLocalization()
    {
        BuildStyles();
        RefreshRowTexts();
        OnPropertyChanged(nameof(DensityChoices));
        OnPropertyChanged(nameof(LaneChoices));
        OnPropertyChanged(nameof(LaneHint));
        OnPropertyChanged(nameof(LaneTopText));
        OnPropertyChanged(nameof(LaneMiddleText));
        OnPropertyChanged(nameof(LaneBottomText));
        OnPropertyChanged(nameof(FreeSoundsText));
        OnPropertyChanged(nameof(AddSoundMenu));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CycleHint));
    }

    private void BuildStyles()
    {
        string? selectedIdentifier = _selectedStyle?.Style.Identifier;
        _styles = [.. DrumGrooves.Styles.Select(style =>
        {
            DrumStyleViewModel? created = null;
            created = new DrumStyleViewModel(style, _localizationService[style.NameKey], new RelayCommand(() => SelectStyle(created!)));
            return created;
        })];
        OnPropertyChanged(nameof(Styles));
        SelectStyle(_styles.FirstOrDefault(style => style.Style.Identifier == selectedIdentifier) ?? _styles[0]);
    }

    private void SelectStyle(DrumStyleViewModel style)
    {
        if (_selectedStyle is not null)
        {
            _selectedStyle.IsSelected = false;
        }

        _selectedStyle = style;
        style.IsSelected = true;
        _templates = [.. style.Style.Templates.Select(template => new DrumTemplateViewModel(
            template, _localizationService[template.NameKey], _localizationService[template.DescriptionKey], PreviewCellsFor(template)))];
        OnPropertyChanged(nameof(Templates));
        OnPropertyChanged(nameof(TemplatesTitle));
        OnPropertyChanged(nameof(GrooveTip));
        refreshHints();
    }

    private static List<DrumPreviewCell> PreviewCellsFor(DrumGrooveTemplate template)
    {
        List<DrumPreviewCell> cells = [];
        (int[] Notes, string Key)[] previewRows =
        [
            ([DrumGrooves.Kick], ColorKeyFor(DrumGrooves.Kick)),
            ([DrumGrooves.Snare, DrumGrooves.Clap, DrumGrooves.Rimshot], ColorKeyFor(DrumGrooves.Snare)),
            ([DrumGrooves.ClosedHiHat, DrumGrooves.OpenHiHat], ColorKeyFor(DrumGrooves.ClosedHiHat)),
        ];
        foreach ((int[] notes, string key) in previewRows)
        {
            for (int step = 0; step < 16; step++)
            {
                bool hasHit = template.Parts.Any(part => notes.Contains(part.NoteNumber) && part.Hits.Any(hit => hit.Step == step));
                cells.Add(new DrumPreviewCell(hasHit ? key : string.Empty));
            }
        }

        return cells;
    }

    private string SoundName(int noteNumber) => noteNumber switch
    {
        DrumGrooves.Crash => _localizationService["DrumEditor_Crash"],
        DrumGrooves.Ride => _localizationService["DrumEditor_Ride"],
        _ => DrumMachine.SoundForNote(noteNumber) is DrumSoundKind kind
            ? DrumKitPresets.SoundName(kind).ForCulture(_localizationService.CurrentCulture)
            : string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_UnknownNote"], NoteName(noteNumber)),
    };

    private static string NoteName(int noteNumber)
    {
        string[] names = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "H"];
        return names[noteNumber % 12] + ((noteNumber / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Farbe der Sound-Gruppe.</summary>
    internal static string ColorKeyFor(int noteNumber) => DrumMachine.SoundForNote(noteNumber) switch
    {
        DrumSoundKind.Kick => DesignTokenKeys.BrushKeyForToken("track-orange"),
        DrumSoundKind.Snare or DrumSoundKind.Clap or DrumSoundKind.Rimshot => DesignTokenKeys.BrushKeyForToken("track-violet"),
        DrumSoundKind.ClosedHiHat or DrumSoundKind.OpenHiHat => DesignTokenKeys.BrushKeyForToken("track-teal"),
        DrumSoundKind.LowTom or DrumSoundKind.MidTom or DrumSoundKind.HighTom => DesignTokenKeys.BrushKeyForToken("track-blue"),
        DrumSoundKind.Cowbell or DrumSoundKind.Cymbal => DesignTokenKeys.BrushKeyForToken("track-amber"),
        _ => DesignTokenKeys.BrushKeyForToken(string.Empty),
    };

    private void RaiseStepsChanged() => StepsChanged?.Invoke(this, EventArgs.Empty);
}
