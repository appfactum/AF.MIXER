using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Eine Spur für Spurkopf, Arrangement und Mixer: Name, Preset, Lautstärke, Panorama, Stumm, Solo, Pegel, Clips.
/// </summary>
public sealed partial class TrackViewModel : ObservableObject, IDisposable
{
    private readonly TrackRuntime _trackRuntime;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly EventHandler _cultureChangedHandler;
    private double _meterLeftPosition;
    private double _meterRightPosition;
    private bool _isSelected;
    private List<MidiClipDefinition>? _clipsBeforeEdit;
    private IReadOnlyList<MenuEntryViewModel> _soundMenu = [];
    private IReadOnlyList<MenuEntryViewModel> _headerMenu = [];
    private int _arrangementIndentLevel;
    private string? _loadProblem;
    private string?[]? _padNoteNames;
    private string? _padNoteNamesData;
    private string _padNoteNamesPreset = string.Empty;
    private bool _isLoadingSound;
    private string _outputName = string.Empty;
    private string _audioInputText = string.Empty;
    private Launcher.LauncherTrackColumnViewModel? _launcherColumn;
    private string _emptyLaneHint = string.Empty;
    private string _mixWordText = string.Empty;
    private MixCheckState _mixWordState;
    private IReadOnlyList<MenuEntryViewModel> _audioInputMenu = [];
    private double _inputMeterPosition;
    private IReadOnlyList<MenuEntryViewModel> _outputMenu = [];
    private IReadOnlyList<MenuEntryViewModel> _vcaMenu = [];
    private string _vcaName = "–";
    private int _mixerEffectCapacity = 3;
    private bool _isEditingName;
    private string _editName = string.Empty;
    private RelayCommand? _beginRenameCommand;
    private RelayCommand? _commitRenameCommand;
    private RelayCommand? _cancelRenameCommand;

    /// <summary>Erzeugt das ViewModel für eine laufende Spur.</summary>
    public TrackViewModel(TrackRuntime trackRuntime, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _trackRuntime = trackRuntime;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        Clips = [.. trackRuntime.Definition.Clips.Select(clipDefinition => new ClipViewModel(clipDefinition, this))];
        _loadProblem = trackRuntime.InstrumentLoadProblem;
        _cultureChangedHandler = (_, _) =>
        {
            OnPropertyChanged(nameof(PresetName));
            OnPropertyChanged(nameof(InstrumentName));
            OnPropertyChanged(nameof(LoadProblemText));
            OnPropertyChanged(nameof(VolumeText));
            OnPropertyChanged(nameof(PanText));
            OnPropertyChanged(nameof(EffectsSummary));
            OnPropertyChanged(nameof(MixerEffectRows));
            foreach (SendViewModel send in Sends)
            {
                send.Refresh();
            }
        };
        _localizationService.CultureChanged += _cultureChangedHandler;
    }

    /// <summary>Meldet sich von der Sprachumschaltung ab (beim Schließen des Projekts).</summary>
    public void Dispose() => _localizationService.CultureChanged -= _cultureChangedHandler;

    /// <summary>Laufzeitobjekt der Spur in der Engine.</summary>
    public TrackRuntime Runtime => _trackRuntime;

    /// <summary>Automation (vom Hauptfenster gesetzt).</summary>
    public AutomationHub? Automation { get; set; }

    /// <summary>„Automation folgt Clips“: liefert den Schritt, der die Automation mit verschobenen Clips mitnimmt.</summary>
    public Func<IReadOnlyList<ClipMove>, IUndoableEdit?>? ClipMoveFollower { get; set; }

    /// <summary>Ziel des Ausgangs als Text („Master“, „Drum-Bus“) – vom Hauptfenster gesetzt.</summary>
    public string OutputName
    {
        get => _outputName;
        set => SetProperty(ref _outputName, value);
    }

    /// <summary>Auswahl des Ausgangs (Master oder Gruppenbus) – vom Hauptfenster gesetzt.</summary>
    public IReadOnlyList<MenuEntryViewModel> OutputMenu
    {
        get => _outputMenu;
        set => SetProperty(ref _outputMenu, value);
    }

    /// <summary>VCA-Gruppe als Text („–“ = keine) – vom Hauptfenster gesetzt.</summary>
    public string VcaName
    {
        get => _vcaName;
        set => SetProperty(ref _vcaName, value);
    }

    /// <summary>Auswahl der VCA-Gruppe – vom Hauptfenster gesetzt.</summary>
    public IReadOnlyList<MenuEntryViewModel> VcaMenu
    {
        get => _vcaMenu;
        set => SetProperty(ref _vcaMenu, value);
    }

    /// <summary>Kanalschlüssel für Automation und Routing.</summary>
    public string ChannelKey => RoutingKeys.Track(_trackRuntime.Definition.Identifier);

    /// <summary>Instrument und Klang der Spur (nur lesen).</summary>
    internal TrackDefinition SoundDefinition => _trackRuntime.Definition;

    /// <summary>Aktualisiert Regler, die gerade der Automation folgen (einmal pro Bild).</summary>
    public void RefreshAutomatedValues()
    {
        if (Automation is null)
        {
            return;
        }

        if (Automation.AutomatedValue(ChannelKey, RoutingKeys.Volume) is not null)
        {
            OnPropertyChanged(nameof(VolumeDecibels));
            OnPropertyChanged(nameof(VolumeText));
        }

        if (Automation.AutomatedValue(ChannelKey, RoutingKeys.Pan) is not null)
        {
            OnPropertyChanged(nameof(Pan));
            OnPropertyChanged(nameof(PanText));
            OnPropertyChanged(nameof(PanKnobPosition));
        }

        // LFO auf Lautstärke oder Panorama: Der gerade klingende Wert wandert als Punkt am Regler mit.
        SetLiveValue(ref _volumeLiveDecibels, Automation.ModulatedValue(ChannelKey, RoutingKeys.Volume) ?? double.NaN, nameof(VolumeLiveDecibels), nameof(HasVolumeLive), 0.02);
        SetLiveValue(ref _panLivePosition, Automation.ModulatedValue(ChannelKey, RoutingKeys.Pan) is double pan ? (pan + 1.0) / 2.0 : double.NaN, nameof(PanLivePosition), nameof(HasPanLive), 0.002);

        foreach (SendViewModel send in Sends)
        {
            send.RefreshAutomatedValue();
        }
    }

    private double _volumeLiveDecibels = double.NaN;
    private double _panLivePosition = double.NaN;

    /// <summary>Lautstärke in dB, die ein LFO gerade spielt; NaN ohne LFO. Der Fader zeigt sie als Marke.</summary>
    public double VolumeLiveDecibels => _volumeLiveDecibels;

    /// <summary>True, solange ein LFO die Lautstärke führt.</summary>
    public bool HasVolumeLive => !double.IsNaN(_volumeLiveDecibels);

    /// <summary>Eingestelltes Panorama als Reglerstellung 0 … 1 (für den Ring der LFO-Anzeige).</summary>
    public double PanKnobPosition => (Pan + 1.0) / 2.0;

    /// <summary>Panorama, das ein LFO gerade spielt, als Reglerstellung 0 … 1; NaN ohne LFO.</summary>
    public double PanLivePosition => _panLivePosition;

    /// <summary>True, solange ein LFO das Panorama führt.</summary>
    public bool HasPanLive => !double.IsNaN(_panLivePosition);

    private void SetLiveValue(ref double field, double value, string valueName, string flagName, double tolerance)
    {
        bool hadValue = !double.IsNaN(field);
        bool hasValue = !double.IsNaN(value);
        if (hadValue == hasValue && (!hasValue || Math.Abs(value - field) < tolerance))
        {
            return;
        }

        field = value;
        OnPropertyChanged(valueName);
        if (hadValue != hasValue)
        {
            OnPropertyChanged(flagName);
        }
    }

    /// <summary>Sends zu den Return-Bussen (Hall, Echo) – vom Hauptfenster gesetzt.</summary>
    public IReadOnlyList<SendViewModel> Sends { get; set; } = [];

    /// <summary>Insert-Effekte als Kurztext für den Mixer („EQ · Kompressor“); leer ohne Effekte.</summary>
    public string EffectsSummary => string.Join(" · ", _trackRuntime.Definition.Effects
        .Select(effect => AF.Mixer.Dsp.Effects.EffectCatalog.Find(effect.Kind)?.Name.ForCulture(_localizationService.CurrentCulture))
        .Where(effectName => effectName is not null));

    /// <summary>True, wenn die Spur Insert-Effekte hat.</summary>
    public bool HasEffects => _trackRuntime.Definition.Effects.Count > 0;

    /// <summary>Wie viele Effektzeilen im Mixer-Kanalzug Platz haben (von der Ansicht gesetzt, mindestens 1).</summary>
    public int MixerEffectCapacity
    {
        get => _mixerEffectCapacity;
        set
        {
            int capacity = Math.Max(1, value);
            if (capacity != _mixerEffectCapacity)
            {
                _mixerEffectCapacity = capacity;
                OnPropertyChanged(nameof(MixerEffectRows));
            }
        }
    }

    /// <summary>
    /// Effektzeilen im Mixer: je Effekt Name und Ein/Aus (Klick schaltet um). Passen nicht alle hinein, zeigt die letzte
    /// Zeile „+ x Effekte“ und öffnet die Geräte-Kette.
    /// </summary>
    public IReadOnlyList<MixerEffectRowViewModel> MixerEffectRows
    {
        get
        {
            List<EffectDefinition> effects = _trackRuntime.Definition.Effects;
            CultureInfo culture = _localizationService.CurrentCulture;
            bool overflows = effects.Count > _mixerEffectCapacity;
            int shownCount = overflows ? _mixerEffectCapacity - 1 : effects.Count;
            List<MixerEffectRowViewModel> rows = [.. effects.Take(shownCount).Select(effect => new MixerEffectRowViewModel(
                AF.Mixer.Dsp.Effects.EffectCatalog.Find(effect.Kind)?.Name.ForCulture(culture) ?? effect.Kind,
                !effect.IsBypassed,
                false,
                new RelayCommand(() => EffectBypassToggler?.Invoke(effect))))];
            if (overflows)
            {
                rows.Add(new MixerEffectRowViewModel(
                    string.Format(culture, _localizationService["Mixer_MoreEffects"], effects.Count - shownCount),
                    false,
                    true,
                    new RelayCommand(() => ShowDevicesRequested?.Invoke())));
            }

            return rows;
        }
    }

    /// <summary>Schaltet einen Effekt ein/aus (vom Hauptfenster gesetzt: über die Geräte-Kette, rückgängig zu machen).</summary>
    public Action<EffectDefinition>? EffectBypassToggler { get; set; }

    /// <summary>Öffnet die Geräte-Kette der Spur (vom Hauptfenster gesetzt).</summary>
    public Action? ShowDevicesRequested { get; set; }

    /// <summary>True, wenn der Arpeggiator eingeschaltet ist (Anzeige im Spurkopf).</summary>
    public bool IsArpeggiatorEnabled => _trackRuntime.Definition.Arpeggiator.IsEnabled;

    /// <summary>Meldet geänderte Effekte oder Arpeggiator-Einstellungen an die Anzeigen.</summary>
    public void NotifyDevicesChanged()
    {
        OnPropertyChanged(nameof(EffectsSummary));
        OnPropertyChanged(nameof(HasEffects));
        OnPropertyChanged(nameof(MixerEffectRows));
        OnPropertyChanged(nameof(IsArpeggiatorEnabled));
    }

    /// <summary>Name der Spur.</summary>
    public string Name => _trackRuntime.Definition.Name;

    /// <summary>Der Name wird gerade im Spurkopf bearbeitet (Feld statt Text).</summary>
    public bool IsEditingName
    {
        get => _isEditingName;
        private set => SetProperty(ref _isEditingName, value);
    }

    /// <summary>Name im Eingabefeld.</summary>
    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value ?? string.Empty);
    }

    /// <summary>Umbenennen beginnen (Doppelklick auf den Namen, Menü, F2).</summary>
    public IRelayCommand BeginRenameCommand => _beginRenameCommand ??= new RelayCommand(() =>
    {
        EditName = Name;
        IsEditingName = true;
    });

    /// <summary>Neuen Namen übernehmen (Eingabe, Fokus verlassen).</summary>
    public IRelayCommand CommitRenameCommand => _commitRenameCommand ??= new RelayCommand(() =>
    {
        if (!_isEditingName)
        {
            return;
        }

        IsEditingName = false;
        RenameRequested?.Invoke(this, _editName);
    });

    /// <summary>Umbenennen abbrechen (Esc).</summary>
    public IRelayCommand CancelRenameCommand => _cancelRenameCommand ??= new RelayCommand(() => IsEditingName = false);

    /// <summary>Wird vom Hauptfenster gesetzt: übernimmt einen neuen Namen (mit Rückgängig).</summary>
    public Action<TrackViewModel, string>? RenameRequested { get; set; }

    /// <summary>Name oder Farbe in der Definition geändert – alle Anzeigen aktualisieren.</summary>
    public void NotifyAppearanceChanged()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Initials));
        OnPropertyChanged(nameof(ColorResourceKey));
    }

    /// <summary>Ressourcenschlüssel der Spurfarbe (z. B. „Brush.Track.Green“).</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(_trackRuntime.Definition.ColorToken);

    /// <summary>Klang in der aktuellen Sprache: Preset, geladene DX7-Voice oder Sound-Datei.</summary>
    public string PresetName
    {
        get
        {
            if (IsAudioTrack)
            {
                return _audioInputText;
            }

            string soundDescription = InstrumentCatalog.DescribeSound(_trackRuntime.Definition, _localizationService.CurrentCulture);
            return string.IsNullOrEmpty(soundDescription) ? _localizationService["Sound_ChooseFile"] : soundDescription;
        }
    }

    /// <summary>Instrument der Spur.</summary>
    public InstrumentKind InstrumentKind => _trackRuntime.Definition.InstrumentKind;

    /// <summary>Name des Instruments in der aktuellen Sprache.</summary>
    public string InstrumentName => InstrumentCatalog.Info(InstrumentKind).Name.ForCulture(_localizationService.CurrentCulture);

    /// <summary>Aktueller Klang (für Rückgängig).</summary>
    public TrackSoundState SoundState => TrackSoundState.From(_trackRuntime.Definition);

    /// <summary>True für Drum-Spuren (Klaviatur zeigt die Instrumentnamen).</summary>
    public bool IsDrumTrack => _trackRuntime.Definition.IsDrumTrack();

    /// <summary>Menü „Klang“ (vom Hauptfenster aufgebaut).</summary>
    public IReadOnlyList<MenuEntryViewModel> SoundMenu
    {
        get => _soundMenu;
        set => SetProperty(ref _soundMenu, value);
    }

    /// <summary>Einrückung im Arrangement (Ebene unter Gruppenbussen; 0 = läuft in den Master).</summary>
    public int ArrangementIndentLevel
    {
        get => _arrangementIndentLevel;
        set
        {
            if (SetProperty(ref _arrangementIndentLevel, Math.Max(0, value)))
            {
                OnPropertyChanged(nameof(ArrangementIndentPixels));
                OnPropertyChanged(nameof(IsInBus));
            }
        }
    }

    /// <summary>Die Spur wird gerade gezogen (ihre Zeile und ihr Kanalzug sind abgeblendet).</summary>
    public bool IsBeingMoved
    {
        get => _isBeingMoved;
        internal set => SetProperty(ref _isBeingMoved, value);
    }

    private bool _isBeingMoved;

    /// <summary>Marke beim Ziehen einer anderen Spur: sie fiele vor oder hinter diese Spur.</summary>
    public TrackDropPlacement MoveDrop
    {
        get => _moveDrop;
        internal set => SetProperty(ref _moveDrop, value);
    }

    private TrackDropPlacement _moveDrop;

    /// <summary>Einrückung in Pixeln.</summary>
    public double ArrangementIndentPixels => _arrangementIndentLevel * ArrangementViewModel.IndentStepPixels;

    /// <summary>Spur läuft in einen Gruppenbus (Arrangement zeigt sie eingerückt unter ihm).</summary>
    public bool IsInBus => _arrangementIndentLevel > 0;

    /// <summary>Rechtsklick auf den Spurkopf: Klang, Effekte, Spur löschen (vom Hauptfenster aufgebaut).</summary>
    public IReadOnlyList<MenuEntryViewModel> HeaderMenu
    {
        get => _headerMenu;
        set => SetProperty(ref _headerMenu, value);
    }

    /// <summary>True, wenn das Instrument nicht vollständig geladen werden konnte.</summary>
    public bool HasLoadProblem => !string.IsNullOrEmpty(_loadProblem);

    /// <summary>Lesbare Beschreibung des Ladeproblems.</summary>
    public string LoadProblemText => _loadProblem switch
    {
        null or "" => string.Empty,
        "no-file" => _localizationService["Sound_NoFileLoaded"],
        "no-zones" => _localizationService["Sound_NoZones"],
        "stems-missing" => _localizationService["Sampler_StemsMissing"],
        "no-bank" => _localizationService["Gm_NoBank"],
        "fallback" => _localizationService["Gm_FallbackSound"],
        string problem when problem.StartsWith("missing:", StringComparison.Ordinal) => _localizationService["Sound_SomeSamplesMissing"],
        string problem => _localizationService["Sound_LoadFailed"] + " " + problem,
    };

    /// <summary>
    /// Das Instrument der Spur wurde von außen neu gebaut (andere Klangbank des AF GMSynth): Ladeproblem und Klangname
    /// neu lesen.
    /// </summary>
    internal void RefreshAfterInstrumentRebuild(string? loadProblem)
    {
        _loadProblem = loadProblem;
        OnPropertyChanged(nameof(HasLoadProblem));
        OnPropertyChanged(nameof(LoadProblemText));
        OnPropertyChanged(nameof(PresetName));
    }

    /// <summary>True, solange eine Sound-Datei im Hintergrund geladen wird.</summary>
    public bool IsLoadingSound
    {
        get => _isLoadingSound;
        private set => SetProperty(ref _isLoadingSound, value);
    }

    /// <summary>Wird nach einem Klangwechsel ausgelöst (Menü neu aufbauen).</summary>
    public event EventHandler? SoundChanged;

    /// <summary>Name einer Note für die Klaviatur (Drums: „Bassdrum“ …, AF Pads: Namen der Pads); null für normale Spuren.</summary>
    public string? DrumNoteName(int noteNumber)
    {
        if (InstrumentKind == InstrumentKind.Pads)
        {
            return (uint)noteNumber < 128 ? PadNoteNames()[noteNumber] : null;
        }

        if (InstrumentKind == InstrumentKind.GmSynth)
        {
            // Schlagzeug-Set des AF GMSynth: Namen der Schlaginstrumente nach General MIDI.
            return IsDrumTrack && Dsp.Instruments.Pads.PadsKits.GeneralMidiName(noteNumber) is { Length: > 0 } drumName ? drumName : null;
        }

        return IsDrumTrack && DrumMachine.SoundForNote(noteNumber) is DrumSoundKind soundKind
            ? DrumKitPresets.SoundName(soundKind).ForCulture(_localizationService.CurrentCulture)
            : null;
    }

    // Namen der klingenden Pads je Note; neu bestimmt, wenn sich Kit oder Klang der Spur ändern.
    private string?[] PadNoteNames()
    {
        TrackDefinition definition = _trackRuntime.Definition;
        if (_padNoteNames is null || !ReferenceEquals(_padNoteNamesData, definition.InstrumentData) || _padNoteNamesPreset != definition.PresetIdentifier)
        {
            string?[] names = new string?[128];
            if (InstrumentFactory.CreatePresetParameters(definition) is Dsp.Instruments.Pads.PadsParameters kit)
            {
                foreach (Dsp.Instruments.Pads.PadSettings pad in kit.Pads.Where(pad => pad.HasSound).Reverse())
                {
                    names[pad.NoteNumber] = pad.Name.Length > 0 ? pad.Name : Dsp.Instruments.Pads.PadsKits.GeneralMidiName(pad.NoteNumber);
                }
            }

            _padNoteNames = names;
            _padNoteNamesData = definition.InstrumentData;
            _padNoteNamesPreset = definition.PresetIdentifier;
        }

        return _padNoteNames;
    }

    /// <summary>
    /// Wechselt den Klang: Das neue Instrument wird erzeugt (Sample-Bibliotheken im Hintergrund) und während der
    /// Wiedergabe nahtlos eingesetzt. Optional als Rückgängig-Schritt.
    /// </summary>
    public async Task ApplySoundAsync(TrackSoundState newSound, string descriptionKey, bool recordUndo = true)
    {
        // Morph-Ecken: mit „Ecken behalten“ nur den Grundklang tauschen; Hinweis, wenn Ecken ersetzt werden. Rückgängig und
        // Wiederholen setzen den gespeicherten Klang so, wie er war.
        string? notice = null;
        if (recordUndo)
        {
            Instruments.MorphCornerTransfer.Outcome outcome = Instruments.MorphCornerTransfer.Prepare(_trackRuntime.Definition, newSound, KeepsMorphCorners);
            newSound = outcome.Sound;
            if (outcome.NoticeKey is { } noticeKey)
            {
                notice = string.Format(CultureInfo.CurrentCulture, _localizationService[noticeKey], outcome.SoundName);
            }
        }

        TrackSoundState previousSound = SoundState;
        newSound.ApplyTo(_trackRuntime.Definition);
        TrackDefinition definitionSnapshot = _trackRuntime.Definition;
        InstrumentCreationResult creationResult;
        if (newSound.Kind == InstrumentKind.Sampler && !string.IsNullOrEmpty(newSound.SoundFilePath))
        {
            IsLoadingSound = true;
            try
            {
                creationResult = await Task.Run(() => _playbackEngine.CreatePreparedInstrument(definitionSnapshot)).ConfigureAwait(true);
            }
            finally
            {
                IsLoadingSound = false;
            }
        }
        else
        {
            creationResult = _playbackEngine.CreatePreparedInstrument(definitionSnapshot);
        }

        _playbackEngine.ReplaceTrackInstrument(_trackRuntime, creationResult.Instrument);
        _loadProblem = creationResult.LoadProblem;
        if (recordUndo && previousSound != newSound)
        {
            _undoHistory.Record(new TrackSoundEdit(this, previousSound, newSound, descriptionKey));
        }

        OnPropertyChanged(nameof(PresetName));
        OnPropertyChanged(nameof(InstrumentKind));
        OnPropertyChanged(nameof(InstrumentName));
        OnPropertyChanged(nameof(IsDrumTrack));
        OnPropertyChanged(nameof(HasLoadProblem));
        OnPropertyChanged(nameof(LoadProblemText));
        SoundChanged?.Invoke(this, EventArgs.Empty);
        if (notice is not null)
        {
            ReportStatus?.Invoke(notice);
        }
    }

    /// <summary>
    /// Morph-Ecken beim Presetwechsel behalten (Instrumente mit X/Y-Pad): Ein neues Preset ersetzt nur den Grundklang.
    /// Gespeichert mit der Spur im Projekt.
    /// </summary>
    public bool KeepsMorphCorners
    {
        get => _trackRuntime.Definition.KeepsMorphCorners;
        set
        {
            if (_trackRuntime.Definition.KeepsMorphCorners != value)
            {
                _trackRuntime.Definition.KeepsMorphCorners = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Meldung in der Statuszeile (vom Hauptfenster gesetzt).</summary>
    internal Action<string>? ReportStatus { get; set; }

    /// <summary>Sendet Haltepedal oder Modulationsrad live an die Spur. Von jedem Thread aus aufrufbar.</summary>
    public void SendLiveController(Dsp.MidiEventType controllerType, double controllerValue, int noteNumber = 0, int channel = 0)
        => _playbackEngine.SendLiveController(_trackRuntime, controllerType, controllerValue, noteNumber, channel);

    /// <summary>Clips der Spur für das Arrangement.</summary>
    public ObservableCollection<ClipViewModel> Clips { get; }

    /// <summary>Wird ausgelöst, nachdem alle Clips ersetzt wurden (Rückgängig/Wiederholen).</summary>
    public event EventHandler? ClipsReplaced;

    /// <summary>Wird nach jeder abgeschlossenen Bearbeitung der Clips ausgelöst.</summary>
    public event EventHandler? ClipsEdited;

    /// <summary>Ausgewählte Spur: Sie empfängt MIDI-Keyboard und Computer-Tastatur und nimmt auf.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>True, solange eine Bearbeitung läuft (zwischen <see cref="BeginClipEdit"/> und Abschluss).</summary>
    public bool IsEditInProgress => _clipsBeforeEdit is not null;

    /// <summary>Baut die Wiedergabe der Noten neu auf (z. B. nach Solo im Drum-Editor, ohne Rückgängig-Schritt).</summary>
    /// <param name="letsNotesRing">Gerade klingende Töne spielen zu Ende, statt abzubrechen.</param>
    public void RebuildNotePlayback(bool letsNotesRing = false) => _playbackEngine.RebuildTrackSequence(_trackRuntime, letsNotesRing);

    /// <summary>Spielt eine Note live auf dieser Spur. Von jedem Thread aus aufrufbar.</summary>
    public void SendLiveNote(bool isNoteOn, int noteNumber, double velocity, int channel = 0)
        => _playbackEngine.SendLiveNote(_trackRuntime, isNoteOn, noteNumber, velocity, channel);

    /// <summary>Zähler der Anschläge im Instrument (Wiedergabe und live); ändert sich bei jeder neuen Note.</summary>
    public int InstrumentNoteOnCount => _trackRuntime.InstrumentNode.NoteOnCount;

    /// <summary>
    /// Beginnt eine Bearbeitung: Der aktuelle Zustand wird für Rückgängig gemerkt.
    /// Mehrfaches Aufrufen ohne Abschluss behält den ersten Zustand.
    /// </summary>
    public void BeginClipEdit() => _clipsBeforeEdit ??= ClipSnapshots.CloneAll(_trackRuntime.Definition.Clips);

    /// <summary>
    /// Schließt eine Bearbeitung ab: Die Wiedergabe übernimmt die Änderung sofort, und ein Rückgängig-Schritt
    /// wird eingetragen – aber nur, wenn sich wirklich etwas geändert hat.
    /// </summary>
    public void CommitClipEdit(string descriptionKey)
    {
        List<MidiClipDefinition>? clipsBefore = _clipsBeforeEdit;
        _clipsBeforeEdit = null;
        if (clipsBefore is null)
        {
            return;
        }

        detachEditedRondoClips();
        settleDrumLanes();
        List<MidiClipDefinition> clipsAfter = ClipSnapshots.CloneAll(_trackRuntime.Definition.Clips);
        if (ClipSnapshots.AreEquivalent(clipsBefore, clipsAfter))
        {
            return;
        }

        _playbackEngine.RebuildTrackSequence(_trackRuntime);
        IUndoableEdit clipsEdit = new TrackClipsEdit(this, clipsBefore, clipsAfter, descriptionKey);
        IUndoableEdit? automationEdit = null;
        if (ClipMoveFollower is not null && clipsBefore.Count == clipsAfter.Count)
        {
            List<ClipMove> moves = [.. clipsBefore.Zip(clipsAfter)
                .Where(pair => Math.Abs(pair.First.StartBeat - pair.Second.StartBeat) > 1e-9 && Math.Abs(pair.First.LengthBeats - pair.Second.LengthBeats) < 1e-9)
                .Select(pair => new ClipMove(pair.First.StartBeat, pair.First.LengthBeats, pair.Second.StartBeat))];
            automationEdit = moves.Count > 0 ? ClipMoveFollower(moves) : null;
        }

        _undoHistory.Record(automationEdit is null ? clipsEdit : new CompositeEdit([clipsEdit, automationEdit], descriptionKey));
        ClipsEdited?.Invoke(this, EventArgs.Empty);
    }

    // Noten eines Rondo-Clips von Hand geändert (Piano-Roll, Drum-Editor …): Er wird ein normaler Noten-Clip, sonst
    // überschriebe die nächste Berechnung die Änderung. „Rückgängig“ holt das Muster zurück.
    private void detachEditedRondoClips()
    {
        foreach (MidiClipDefinition clip in _trackRuntime.Definition.Clips)
        {
            if (clip.Rondo is { ComposedFingerprint: not 0 } rondo && rondo.ComposedFingerprint != RondoContent.Fingerprint(clip.Notes))
            {
                clip.Rondo = null;
                ReportStatus?.Invoke(_localizationService["Status_RondoDetached"]);
            }
        }
    }

    // Drum-Spuren mit eigener Länge: neue Clip-Länge füllen; was außerhalb des Drum-Editors geändert wurde, bleibt stehen.
    private void settleDrumLanes()
    {
        foreach (ClipViewModel clip in Clips)
        {
            if (clip.Definition.DrumLanes is null)
            {
                continue;
            }

            if (DrumLanes.Settle(clip.Definition))
            {
                ReportStatus?.Invoke(_localizationService["Status_DrumLanesDetached"]);
            }

            clip.RefreshNotes();
        }
    }

    /// <summary>Clip-Anzeige zu einem Clip des Projekts oder null.</summary>
    public ClipViewModel? FindClip(MidiClipDefinition definition) => Clips.FirstOrDefault(clip => ReferenceEquals(clip.Definition, definition));

    /// <summary>Bricht eine Bearbeitung ab und stellt den Zustand davor wieder her.</summary>
    public void CancelClipEdit()
    {
        List<MidiClipDefinition>? clipsBefore = _clipsBeforeEdit;
        _clipsBeforeEdit = null;
        if (clipsBefore is not null)
        {
            RestoreClips(clipsBefore);
        }
    }

    /// <summary>Verschiebt einen Clip dieser Spur (Teil einer Bearbeitung).</summary>
    public void MoveClip(ClipViewModel clip, double newStartBeat)
    {
        if (ReferenceEquals(clip.Track, this))
        {
            clip.StartBeat = Math.Max(0.0, newStartBeat);
        }
    }

    /// <summary>Ändert die Länge eines Clips dieser Spur (Teil einer Bearbeitung).</summary>
    public void ResizeClip(ClipViewModel clip, double newLengthBeats)
    {
        if (ReferenceEquals(clip.Track, this))
        {
            clip.LengthBeats = Math.Max(ClipViewModel.MinimumLengthBeats, newLengthBeats);
            if (clip.Definition.DrumLanes is not null)
            {
                // Kurze Drum-Spuren wiederholen sich schon beim Ziehen bis zum neuen Ende.
                DrumLanes.Settle(clip.Definition);
                clip.RefreshNotes();
            }
        }
    }

    /// <summary>
    /// Verschiebt den Anfang eines Clips (linker Griff, Teil einer Bearbeitung); das Ende bleibt stehen. Ausgangspunkt ist
    /// <paramref name="origin"/> (Kopie vom Beginn des Ziehens), damit Zurückziehen abgeschnittene Noten wiederbringt.
    /// MIDI: Noten rücken mit, Noten vor dem neuen Anfang fallen weg. Audio: Die Datei beginnt an der passenden Stelle;
    /// nach links höchstens bis zum Anfang der Aufnahme.
    /// </summary>
    public void TrimClipStart(ClipViewModel clip, MidiClipDefinition origin, double newStartBeat)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(origin);
        if (!ReferenceEquals(clip.Track, this))
        {
            return;
        }

        double originEnd = origin.StartBeat + origin.LengthBeats;
        double earliest = 0.0;
        double tempo = _playbackEngine.Project.TempoBeatsPerMinute;
        double lengthFactor = 1.0;
        if (origin.Audio is AudioClipContent originAudio && tempo > 0)
        {
            lengthFactor = originAudio.WarpLengthFactor(tempo);
            earliest = Math.Max(earliest, origin.StartBeat - (originAudio.SourceOffsetSeconds * tempo / 60.0 * lengthFactor));
        }

        double start = Math.Clamp(newStartBeat, earliest, Math.Max(earliest, originEnd - ClipViewModel.MinimumLengthBeats));
        double delta = start - origin.StartBeat;
        MidiClipDefinition definition = clip.Definition;
        definition.Notes = [.. origin.Notes.Where(note => note.StartBeat - delta >= -1e-9).Select(note =>
        {
            NoteDefinition moved = note.Clone();
            moved.StartBeat -= delta;
            return moved;
        })];
        if (origin.Audio is AudioClipContent sourceAudio && definition.Audio is AudioClipContent audio && tempo > 0)
        {
            audio.SourceOffsetSeconds = Math.Max(0.0, sourceAudio.SourceOffsetSeconds + (delta * 60.0 / tempo / lengthFactor));
            audio.FadeInBeats = Math.Min(sourceAudio.FadeInBeats, originEnd - start);
            audio.FadeOutBeats = Math.Min(sourceAudio.FadeOutBeats, originEnd - start);
        }

        if (origin.Rondo is RondoContent sourceRondo && definition.Rondo is RondoContent rondo)
        {
            // Das Muster läuft an derselben Songstelle weiter; die Noten rechnet AF Rondo danach neu.
            rondo.Pattern.PhaseBeats = sourceRondo.Pattern.PhaseBeats + delta;
            rondo.ComposedFingerprint = 0;
        }

        clip.StartBeat = start;
        clip.LengthBeats = originEnd - start;
        if (origin.DrumLanes is { } originLanes)
        {
            definition.DrumLanes = [.. originLanes.Select(lane => lane.Clone())];
            DrumLanes.AdjustAfterCut(definition, delta);
        }

        clip.RefreshNotes();
        clip.RefreshAudio();
    }

    /// <summary>Legt einen leeren Clip an (eigener Rückgängig-Schritt).</summary>
    public ClipViewModel CreateClip(double startBeat, double lengthBeats)
    {
        MidiClipDefinition clipDefinition = new()
        {
            Name = _localizationService["Clip_DefaultName"],
            StartBeat = Math.Max(0.0, startBeat),
            LengthBeats = Math.Max(ClipViewModel.MinimumLengthBeats, lengthBeats),
        };
        return AddClip(clipDefinition, "Edit_CreateClip");
    }

    /// <summary>Fügt einen fertigen Clip hinzu, z. B. aus einer Aufnahme (eigener Rückgängig-Schritt).</summary>
    public ClipViewModel AddClip(MidiClipDefinition clipDefinition, string descriptionKey)
    {
        BeginClipEdit();
        _trackRuntime.Definition.Clips.Add(clipDefinition);
        ClipViewModel clipViewModel = new(clipDefinition, this);
        Clips.Add(clipViewModel);
        CommitClipEdit(descriptionKey);
        return clipViewModel;
    }

    /// <summary>True, wenn diese Spur den Clip aufnehmen kann: Audio-Clips nur in Audiospuren, Noten-Clips nur in Instrument-Spuren.</summary>
    public bool CanReceiveClip(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return CanReceiveClip(clip.Definition);
    }

    /// <summary>True, wenn diese Spur den Clip-Inhalt aufnehmen kann (z. B. aus der Zwischenablage).</summary>
    public bool CanReceiveClip(MidiClipDefinition clipDefinition)
    {
        ArgumentNullException.ThrowIfNull(clipDefinition);
        return clipDefinition.IsAudio == IsAudioTrack;
    }

    /// <summary>
    /// Bringt einen Clip auf eine Spur (Ziehen im Arrangement): verschiebt ihn dorthin oder legt – mit
    /// <paramref name="isCopy"/> – eine Kopie an, an <paramref name="startBeat"/>. Über zwei Spuren hinweg ist das ein
    /// Rückgängig-Schritt.
    /// </summary>
    /// <returns>Der Clip auf der Zielspur oder null, wenn die Spur ihn nicht aufnehmen kann.</returns>
    public static ClipViewModel? TransferClip(ClipViewModel clip, TrackViewModel target, double startBeat, bool isCopy)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(target);
        TrackViewModel source = clip.Track;
        if (!target.CanReceiveClip(clip) || source.IndexOfClip(clip) < 0)
        {
            return null;
        }

        double start = Math.Max(0.0, startBeat);
        if (isCopy)
        {
            MidiClipDefinition copy = clip.Definition.Clone();
            copy.StartBeat = start;
            return target.AddClip(copy, "Edit_CopyClip");
        }

        if (ReferenceEquals(source, target))
        {
            source.BeginClipEdit();
            source.MoveClip(clip, start);
            source.CommitClipEdit("Edit_MoveClip");
            return clip;
        }

        List<MidiClipDefinition> sourceBefore = ClipSnapshots.CloneAll(source._trackRuntime.Definition.Clips);
        List<MidiClipDefinition> targetBefore = ClipSnapshots.CloneAll(target._trackRuntime.Definition.Clips);
        MidiClipDefinition moved = clip.Definition.Clone();
        moved.StartBeat = start;
        ClipViewModel result;
        using (source._undoHistory.SuspendRecording())
        {
            source.DeleteClip(clip);
            result = target.AddClip(moved, "Edit_MoveClipToTrack");
        }

        source._undoHistory.Record(new CompositeEdit(
            [
                new TrackClipsEdit(source, sourceBefore, ClipSnapshots.CloneAll(source._trackRuntime.Definition.Clips), "Edit_MoveClipToTrack"),
                new TrackClipsEdit(target, targetBefore, ClipSnapshots.CloneAll(target._trackRuntime.Definition.Clips), "Edit_MoveClipToTrack"),
            ],
            "Edit_MoveClipToTrack"));
        return result;
    }

    /// <summary>Löscht einen Clip (eigener Rückgängig-Schritt mit der angegebenen Beschreibung).</summary>
    public void DeleteClip(ClipViewModel clip, string descriptionKey = "Edit_DeleteClip")
    {
        BeginClipEdit();
        _trackRuntime.Definition.Clips.Remove(clip.Definition);
        Clips.Remove(clip);
        CommitClipEdit(descriptionKey);
    }

    /// <summary>Verdoppelt einen Clip direkt dahinter (eigener Rückgängig-Schritt).</summary>
    public ClipViewModel DuplicateClip(ClipViewModel clip)
    {
        MidiClipDefinition duplicateDefinition = clip.Definition.Clone();
        duplicateDefinition.StartBeat = clip.StartBeat + clip.LengthBeats;
        return AddClip(duplicateDefinition, "Edit_DuplicateClip");
    }

    /// <summary>
    /// Teilt einen Clip an <paramref name="splitBeat"/> (absolut) in zwei (eigener Rückgängig-Schritt). MIDI: Noten über
    /// der Schnittstelle werden gekürzt. Audio: Der zweite Teil beginnt an der passenden Stelle der Datei.
    /// </summary>
    /// <returns>Der hintere Teil oder null, wenn die Stelle nicht im Clip liegt.</returns>
    public ClipViewModel? SplitClip(ClipViewModel clip, double splitBeat)
    {
        ArgumentNullException.ThrowIfNull(clip);
        double offset = splitBeat - clip.StartBeat;
        if (!ReferenceEquals(clip.Track, this) || offset < ClipViewModel.MinimumLengthBeats || clip.LengthBeats - offset < ClipViewModel.MinimumLengthBeats)
        {
            return null;
        }

        BeginClipEdit();
        MidiClipDefinition front = clip.Definition;
        MidiClipDefinition back = Editing.ClipSplitting.SplitOff(front, offset, _playbackEngine.Project.TempoBeatsPerMinute);
        int index = _trackRuntime.Definition.Clips.IndexOf(front);
        _trackRuntime.Definition.Clips.Insert(index + 1, back);
        ClipViewModel backViewModel = new(back, this);
        Clips.Insert(Clips.IndexOf(clip) + 1, backViewModel);
        clip.RefreshFromDefinition();
        CommitClipEdit("Edit_SplitClip");
        return backViewModel;
    }

    /// <summary>Ändert einen Clip über eine Aktion (eigener Rückgängig-Schritt, z. B. Clip-Lautstärke).</summary>
    public void EditClip(ClipViewModel clip, Action<MidiClipDefinition> change, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(change);
        BeginClipEdit();
        change(clip.Definition);
        clip.RefreshFromDefinition();
        CommitClipEdit(descriptionKey);
    }

    /// <summary>Überblendungen überlappender Audio-Clips dieser Spur (aus dem aktuellen Stand berechnet).</summary>
    public IReadOnlyList<ClipCrossfade> FindCrossfades() => ClipCrossfades.Find(_trackRuntime.Definition.Clips);

    /// <summary>
    /// Legt Anfang und Ende einer Überblendung innerhalb ihrer Überlappung fest (Teil einer Bearbeitung, z. B. beim
    /// Ziehen eines Griffs). Werte außerhalb der Überlappung werden begrenzt; die Blende behält ihre kürzeste Länge.
    /// </summary>
    public void SetCrossfadeWindow(ClipCrossfade crossfade, double fadeStartBeat, double fadeEndBeat)
    {
        ArgumentNullException.ThrowIfNull(crossfade);
        if (crossfade.Later.Audio is not { } audio || !_trackRuntime.Definition.Clips.Contains(crossfade.Later))
        {
            return;
        }

        double minimum = Math.Min(ClipCrossfades.MinimumFadeBeats, crossfade.OverlapBeats);
        double start = Math.Clamp(fadeStartBeat, crossfade.OverlapStartBeat, crossfade.OverlapEndBeat - minimum);
        double end = Math.Clamp(fadeEndBeat, start + minimum, crossfade.OverlapEndBeat);
        audio.CrossfadeInsetStartBeats = start - crossfade.OverlapStartBeat < 1e-9 ? 0.0 : start - crossfade.OverlapStartBeat;
        audio.CrossfadeInsetEndBeats = crossfade.OverlapEndBeat - end < 1e-9 ? 0.0 : crossfade.OverlapEndBeat - end;
    }

    /// <summary>Wählt den Verlauf einer Überblendung (eigener Rückgängig-Schritt).</summary>
    public void SetCrossfadeCurve(ClipCrossfade crossfade, FadeCurve curve)
    {
        ArgumentNullException.ThrowIfNull(crossfade);
        if (Clips.FirstOrDefault(clip => ReferenceEquals(clip.Definition, crossfade.Later)) is { Definition.Audio: not null } later)
        {
            EditClip(later, definition => definition.Audio!.CrossfadeCurve = curve, "Edit_Crossfade");
        }
    }

    /// <summary>Stellt eine Überblendung zurück: ganze Überlappung, gleiche Leistung (eigener Rückgängig-Schritt).</summary>
    public void ResetCrossfade(ClipCrossfade crossfade)
    {
        ArgumentNullException.ThrowIfNull(crossfade);
        if (Clips.FirstOrDefault(clip => ReferenceEquals(clip.Definition, crossfade.Later)) is { Definition.Audio: not null } later)
        {
            EditClip(
                later,
                definition =>
                {
                    definition.Audio!.CrossfadeCurve = FadeCurve.EqualPower;
                    definition.Audio.CrossfadeInsetStartBeats = 0.0;
                    definition.Audio.CrossfadeInsetEndBeats = 0.0;
                },
                "Edit_Crossfade");
        }
    }

    /// <summary>Position eines Clips in der Liste; −1, wenn er nicht (mehr) zur Spur gehört.</summary>
    public int IndexOfClip(ClipViewModel clip) => Clips.IndexOf(clip);

    /// <summary>Ersetzt alle Clips (Rückgängig/Wiederholen) und übernimmt sie in die Wiedergabe.</summary>
    internal void RestoreClips(List<MidiClipDefinition> restoredClips)
    {
        _trackRuntime.Definition.Clips.Clear();
        _trackRuntime.Definition.Clips.AddRange(restoredClips);
        Clips.Clear();
        foreach (MidiClipDefinition clipDefinition in restoredClips)
        {
            Clips.Add(new ClipViewModel(clipDefinition, this));
        }

        _playbackEngine.RebuildTrackSequence(_trackRuntime);
        ClipsReplaced?.Invoke(this, EventArgs.Empty);
        ClipsEdited?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Lautstärke in dB; wirkt sofort und geglättet auf den Kanalzug.</summary>
    public double VolumeDecibels
    {
        get => Automation?.AutomatedValue(ChannelKey, RoutingKeys.Volume) ?? _trackRuntime.ChannelStrip.VolumeDecibels;
        set
        {
            if (Math.Abs(_trackRuntime.ChannelStrip.VolumeDecibels - value) < 0.001)
            {
                return;
            }

            if (Automation?.HandleControlChange(ChannelKey, RoutingKeys.Volume, value) is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(VolumeText));
                return;
            }

            _trackRuntime.ChannelStrip.VolumeDecibels = value;
            _trackRuntime.Definition.VolumeDecibels = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VolumeText));
        }
    }

    /// <summary>Lautstärke als Text im Format der aktuellen Sprache.</summary>
    public string VolumeText => DisplayFormat.Decibels(VolumeDecibels, _localizationService.CurrentCulture);

    /// <summary>Panorama −1 (links) bis +1 (rechts).</summary>
    public double Pan
    {
        get => Automation?.AutomatedValue(ChannelKey, RoutingKeys.Pan) ?? _trackRuntime.ChannelStrip.Pan;
        set
        {
            if (Math.Abs(_trackRuntime.ChannelStrip.Pan - value) < 0.0001)
            {
                return;
            }

            if (Automation?.HandleControlChange(ChannelKey, RoutingKeys.Pan, value) is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(PanText));
                return;
            }

            _trackRuntime.ChannelStrip.Pan = value;
            _trackRuntime.Definition.Pan = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PanText));
            OnPropertyChanged(nameof(PanKnobPosition));
        }
    }

    /// <summary>Panorama als Text: „L 30“, „C“, „R 15“.</summary>
    public string PanText => DisplayFormat.Pan(Pan);

    /// <summary>Stummschaltung.</summary>
    public bool IsMuted
    {
        get => _trackRuntime.ChannelStrip.IsMuted;
        set
        {
            if (_trackRuntime.ChannelStrip.IsMuted == value)
            {
                return;
            }

            _trackRuntime.ChannelStrip.IsMuted = value;
            _trackRuntime.Definition.IsMuted = value;
            Automation?.NotifyControlTouched(ChannelKey, MidiMappingDefinition.MuteTarget);
            OnPropertyChanged();
        }
    }

    /// <summary>Solo: nur Spuren mit Solo sind zu hören.</summary>
    public bool IsSoloed
    {
        get => _trackRuntime.Definition.IsSoloed;
        set
        {
            if (_trackRuntime.Definition.IsSoloed == value)
            {
                return;
            }

            _playbackEngine.SetTrackSolo(_trackRuntime, value);
            Automation?.NotifyControlTouched(ChannelKey, MidiMappingDefinition.SoloTarget);
            OnPropertyChanged();
        }
    }

    /// <summary>Aufnahmebereit: empfängt MIDI und nimmt bei laufender Aufnahme auf.</summary>
    public bool IsRecordArmed
    {
        get => _trackRuntime.Definition.IsRecordArmed;
        set
        {
            if (_trackRuntime.Definition.IsRecordArmed == value)
            {
                return;
            }

            _trackRuntime.Definition.IsRecordArmed = value;
            _playbackEngine.RefreshTrackInput(_trackRuntime);
            Automation?.NotifyControlTouched(ChannelKey, MidiMappingDefinition.ArmTarget);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsInputMeterVisible));
            InputRoutingChanged?.Invoke(this, EventArgs.Empty);
            if (value && IsAudioTrack && _trackRuntime.Definition.AudioInputChannel < 0)
            {
                RecordArmedWithoutSource?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Anteil im eigenen Kopfhörer-Mix (0 … 1, vor dem Fader); wirkt sofort.</summary>
    public double CueLevel
    {
        get => _trackRuntime.Definition.CueLevel;
        set
        {
            double clamped = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(_trackRuntime.Definition.CueLevel - clamped) > 0.0001)
            {
                _trackRuntime.Definition.CueLevel = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CueLevelText));
            }
        }
    }

    /// <summary>Anteil als Text.</summary>
    public string CueLevelText => (CueLevel * 100).ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Bewertung der Lautstärke im Mix in Worten („gut“, „etwas laut“) – vom Mix-Check gesetzt.</summary>
    public string MixWordText
    {
        get => _mixWordText;
        set => SetProperty(ref _mixWordText, value);
    }

    /// <summary>Zustand der Bewertung (Farbe).</summary>
    public MixCheckState MixWordState
    {
        get => _mixWordState;
        set
        {
            if (SetProperty(ref _mixWordState, value))
            {
                OnPropertyChanged(nameof(IsMixWordGood));
                OnPropertyChanged(nameof(IsMixWordWarning));
            }
        }
    }

    /// <summary>Bewertung „gut“.</summary>
    public bool IsMixWordGood => _mixWordState == MixCheckState.Good;

    /// <summary>Bewertung mit Hinweis.</summary>
    public bool IsMixWordWarning => _mixWordState is MixCheckState.Warning or MixCheckState.Problem;

    /// <summary>Hinweis auf der leeren Spur im Einstieg („Hier nimmst du Strophe 1 auf“); leer = keiner.</summary>
    public string EmptyLaneHint
    {
        get => _emptyLaneHint;
        set => SetProperty(ref _emptyLaneHint, value);
    }

    /// <summary>Spalte der Spur im Clip-Launcher (vom Launcher gesetzt).</summary>
    public Launcher.LauncherTrackColumnViewModel? LauncherColumn
    {
        get => _launcherColumn;
        set => SetProperty(ref _launcherColumn, value);
    }

    /// <summary>Tempo des Projekts (für Wellenform-Anzeige).</summary>
    public double ProjectTempoBeatsPerMinute => _playbackEngine.Project.TempoBeatsPerMinute;

    /// <summary>True für Audiospuren (Eingang statt Klang, Wellenform-Clips).</summary>
    public bool IsAudioTrack => _trackRuntime.IsAudioTrack;

    /// <summary>True für Instrumentspuren.</summary>
    public bool IsInstrumentTrack => !_trackRuntime.IsAudioTrack;

    /// <summary>Eingang der Audiospur als Text („Eingang 1 (Mono)“) – vom Hauptfenster gesetzt.</summary>
    public string AudioInputText
    {
        get => _audioInputText;
        set
        {
            if (SetProperty(ref _audioInputText, value))
            {
                OnPropertyChanged(nameof(PresetName));
            }
        }
    }

    /// <summary>Auswahl des Eingangs – vom Hauptfenster gesetzt.</summary>
    public IReadOnlyList<MenuEntryViewModel> AudioInputMenu
    {
        get => _audioInputMenu;
        set => SetProperty(ref _audioInputMenu, value);
    }

    /// <summary>Aufnahmequelle der Spur (Fenster „Aufnahme“).</summary>
    public RecordingSourceDefinition RecordingSource => _trackRuntime.Definition.RecordingSource;

    /// <summary>Quelle, Kanal oder Mithören haben sich geändert.</summary>
    public event EventHandler? RecordingSourceChanged;

    /// <summary>Die Audiospur wurde ohne Quelle scharf geschaltet (das Aufnahme-Fenster öffnet sich).</summary>
    public event EventHandler? RecordArmedWithoutSource;

    /// <summary>Öffnet das Aufnahme-Fenster dieser Spur (vom Hauptfenster gesetzt).</summary>
    public Action? OpenRecordingWindowRequested { get; set; }

    /// <summary>Öffnet das Aufnahme-Fenster (Schaltfläche „Quelle“ im Inspector).</summary>
    public IRelayCommand OpenRecordingWindowCommand => _openRecordingWindowCommand ??= new RelayCommand(() => OpenRecordingWindowRequested?.Invoke());

    private IRelayCommand? _openRecordingWindowCommand;

    /// <summary>Die Quelle vor dem letzten Wechsel (Karte „Zuletzt auf dieser Spur“); null, solange nicht gewechselt wurde.</summary>
    public RecordingSetting? PreviousRecordingSetting { get; private set; }

    /// <summary>
    /// Setzt Quelle, ersten Kanal, Stereo und Mithören beim Scharfschalten in einem Schritt (rückgängig machbar; schnelle
    /// Änderungen derselben Art – etwa beim Ziehen der Verstärkung – verschmelzen zu einem Schritt).
    /// </summary>
    public void SetRecordingSource(RecordingSourceDefinition source, int channel, bool isStereo, bool isMonitoringEnabled, string changeKind = nameof(SetRecordingSource))
    {
        ArgumentNullException.ThrowIfNull(source);
        TrackDefinition definition = _trackRuntime.Definition;
        RecordingSetting before = new(definition.RecordingSource.Clone(), definition.AudioInputChannel, definition.IsAudioInputStereo, definition.IsInputMonitoringEnabled);
        RecordingSetting after = new(source.Clone(), channel, isStereo, isMonitoringEnabled);
        if (before.IsSameAs(after))
        {
            return;
        }

        void Apply(RecordingSetting value)
        {
            definition.RecordingSource = value.Source.Clone();
            definition.AudioInputChannel = value.Channel;
            definition.IsAudioInputStereo = value.IsStereo;
            definition.IsInputMonitoringEnabled = value.IsMonitoringEnabled;
            _playbackEngine.RefreshTrackInput(_trackRuntime);
            OnPropertyChanged(nameof(IsInputMeterVisible));
            OnPropertyChanged(nameof(IsInputMonitoringEnabled));
            OnPropertyChanged(nameof(RecordingSource));
            RecordingSourceChanged?.Invoke(this, EventArgs.Empty);
            InputRoutingChanged?.Invoke(this, EventArgs.Empty);
        }

        if (before.Source.SourceKey() != after.Source.SourceKey() || before.Source.Kind != after.Source.Kind || (before.Channel != after.Channel && before.Source.Kind == RecordingSourceKind.Interface)
            || (before.IsStereo != after.IsStereo && before.Source.Kind == RecordingSourceKind.Interface))
        {
            PreviousRecordingSetting = before.Channel >= 0 || before.Source.Kind != RecordingSourceKind.Interface ? before : PreviousRecordingSetting;
        }

        Apply(after);
        _undoHistory.Record(new Devices.ValueEdit<RecordingSetting>(this, changeKind, before, after, Apply, "Edit_RecordingSource"));
    }

    /// <summary>Setzt den Eingang (Kanal, Stereo) des Interfaces; −1 = keiner.</summary>
    public void SetAudioInput(int channel, bool isStereo)
    {
        TrackDefinition definition = _trackRuntime.Definition;
        if (definition.RecordingSource.Kind != RecordingSourceKind.Interface)
        {
            // Aus dem Schnellmenü: zurück zum Interface, Einstellungen wie Verstärkung bleiben.
            RecordingSourceDefinition source = definition.RecordingSource.Clone();
            source.Kind = RecordingSourceKind.Interface;
            source.Identifier = string.Empty;
            source.DisplayName = string.Empty;
            source.SumsToMono = false;
            SetRecordingSource(source, channel, isStereo, definition.IsInputMonitoringEnabled);
            return;
        }

        if (definition.AudioInputChannel == channel && definition.IsAudioInputStereo == isStereo)
        {
            return;
        }

        (int Channel, bool Stereo) before = (definition.AudioInputChannel, definition.IsAudioInputStereo);
        if (before.Channel >= 0)
        {
            PreviousRecordingSetting = new RecordingSetting(definition.RecordingSource.Clone(), before.Channel, before.Stereo, definition.IsInputMonitoringEnabled);
        }

        void Apply((int Channel, bool Stereo) value)
        {
            definition.AudioInputChannel = value.Channel;
            definition.IsAudioInputStereo = value.Stereo;
            _playbackEngine.RefreshTrackInput(_trackRuntime);
            OnPropertyChanged(nameof(IsInputMeterVisible));
            RecordingSourceChanged?.Invoke(this, EventArgs.Empty);
            InputRoutingChanged?.Invoke(this, EventArgs.Empty);
        }

        Apply((channel, isStereo));
        _undoHistory.Record(new Devices.ValueEdit<(int, bool)>(this, nameof(SetAudioInput), before, (channel, isStereo), Apply, "Edit_AudioInput"));
    }

    /// <summary>Mithören beim Aufnehmen.</summary>
    public bool IsInputMonitoringEnabled
    {
        get => _trackRuntime.Definition.IsInputMonitoringEnabled;
        set
        {
            if (_trackRuntime.Definition.IsInputMonitoringEnabled != value)
            {
                _trackRuntime.Definition.IsInputMonitoringEnabled = value;
                _playbackEngine.RefreshTrackInput(_trackRuntime);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Eingangspegel 0 … 1 (zum Einpegeln, bei aufnahmebereiten Audiospuren).</summary>
    public double InputMeterPosition
    {
        get => _inputMeterPosition;
        private set => SetProperty(ref _inputMeterPosition, value);
    }

    /// <summary>True, wenn der Eingangspegel gezeigt wird.</summary>
    public bool IsInputMeterVisible => IsAudioTrack && _trackRuntime.Definition.AudioInputChannel >= 0;

    /// <summary>MIDI-Eingang der Spur (leer = alle Eingänge).</summary>
    public string MidiInputDevice
    {
        get => _trackRuntime.Definition.MidiInputDevice;
        set
        {
            value ??= string.Empty;
            if (_trackRuntime.Definition.MidiInputDevice == value)
            {
                return;
            }

            _trackRuntime.Definition.MidiInputDevice = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MidiInputText));
            InputRoutingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>MIDI-Eingang als Text („Alle MIDI-Eingänge“ oder Gerätename).</summary>
    public string MidiInputText => MidiInputDevice.Length == 0 ? _localizationService["Input_AllMidi"] : MidiInputDevice;

    /// <summary>True, wenn die Spur Nachrichten dieses MIDI-Geräts annimmt.</summary>
    public bool AcceptsMidiDevice(string deviceName) => MidiInputDevice.Length == 0 || deviceName.Length == 0 || Midi.MidiDeviceNames.IsInput(MidiInputDevice, deviceName);

    /// <summary>MIDI-Ausgang, auf dem die Spur mitspielt (leer = keiner).</summary>
    public string MidiOutputDevice
    {
        get => _trackRuntime.Definition.MidiOutputDevice;
        set => ChangeMidiOutput(value ?? string.Empty, MidiOutputChannel);
    }

    /// <summary>Kanal des MIDI-Ausgangs 0 bis 15.</summary>
    public int MidiOutputChannel
    {
        get => Math.Clamp(_trackRuntime.Definition.MidiOutputChannel, 0, 15);
        set => ChangeMidiOutput(MidiOutputDevice, Math.Clamp(value, 0, 15));
    }

    /// <summary>MIDI-Ausgang als Text („Kein MIDI-Ausgang“ oder Gerätename mit Kanal).</summary>
    public string MidiOutputText => MidiOutputDevice.Length == 0
        ? _localizationService["Output_NoMidi"]
        : MidiOutputDevice + " · " + string.Format(_localizationService.CurrentCulture, _localizationService["MidiLearn_Channel"], MidiOutputChannel + 1);

    /// <summary>MIDI-Ausgang oder dessen Kanal geändert.</summary>
    public event EventHandler? MidiOutputChanged;

    private void ChangeMidiOutput(string deviceName, int channel)
    {
        if (_trackRuntime.Definition.MidiOutputDevice == deviceName && _trackRuntime.Definition.MidiOutputChannel == channel)
        {
            return;
        }

        _trackRuntime.Definition.MidiOutputDevice = deviceName;
        _trackRuntime.Definition.MidiOutputChannel = channel;
        OnPropertyChanged(nameof(MidiOutputDevice));
        OnPropertyChanged(nameof(MidiOutputChannel));
        OnPropertyChanged(nameof(MidiOutputText));
        MidiOutputChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Aufnahmebereitschaft oder MIDI-Eingang geändert.</summary>
    public event EventHandler? InputRoutingChanged;

    /// <summary>Anfangsbuchstaben des Namens (Avatar im Einstieg).</summary>
    public string Initials
    {
        get
        {
            string[] words = Name.Split([' ', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
            return words.Length switch
            {
                0 => "?",
                1 => words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant(),
                _ => string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0])),
            };
        }
    }

    /// <summary>Pegel links 0 bis 1.</summary>
    public double MeterLeftPosition
    {
        get => _meterLeftPosition;
        private set => SetProperty(ref _meterLeftPosition, value);
    }

    /// <summary>Pegel rechts 0 bis 1.</summary>
    public double MeterRightPosition
    {
        get => _meterRightPosition;
        private set => SetProperty(ref _meterRightPosition, value);
    }

    /// <summary>Höherer der beiden Pegel (für einkanalige Anzeigen).</summary>
    public double MeterPosition => Math.Max(_meterLeftPosition, _meterRightPosition);

    /// <summary>Spitzenpegel seit dem Zurücksetzen (Zahl im Kanalzug, Marke in der Pegelanzeige, Übersteuerung).</summary>
    public ChannelPeakHold Peak => _peakHold ??= new ChannelPeakHold(_trackRuntime.ChannelStrip.Meter, () => _localizationService.CurrentCulture);
    private ChannelPeakHold? _peakHold;

    /// <summary>Übernimmt den aktuellen Pegel aus der Engine (einmal pro Bildschirmbild aufrufen).</summary>
    public void RefreshMeter()
    {
        Peak.Refresh(Environment.TickCount64);
        if (_trackRuntime.AudioNode is Engine.Audio.AudioTrackNode audioNode)
        {
            InputMeterPosition = MeterScale.ToDisplayPosition(audioNode.InputPeak);
        }

        double newLeftPosition = MeterScale.ToDisplayPosition(_trackRuntime.ChannelStrip.Meter.LeftPeak);
        double newRightPosition = MeterScale.ToDisplayPosition(_trackRuntime.ChannelStrip.Meter.RightPeak);
        bool hasChanged = Math.Abs(newLeftPosition - _meterLeftPosition) > 0.002 || Math.Abs(newRightPosition - _meterRightPosition) > 0.002;
        if (!hasChanged)
        {
            return;
        }

        MeterLeftPosition = newLeftPosition;
        MeterRightPosition = newRightPosition;
        OnPropertyChanged(nameof(MeterPosition));
    }
}

/// <summary>Ein Clip im Arrangement, mit einer Vorschau seiner Noten. Änderungen wirken direkt auf das Modell.</summary>
public sealed class ClipViewModel : ObservableObject
{
    /// <summary>Kleinste Clip-Länge in Schlägen.</summary>
    public const double MinimumLengthBeats = 0.25;

    private IReadOnlyList<NotePreview> _notes = [];
    private IReadOnlyList<float> _waveformPeaks = [];
    private IReadOnlyList<float> _waveformRms = [];
    private int _lowestNoteNumber = 60;
    private int _highestNoteNumber = 60;
    private bool _isSelected;

    /// <summary>Erzeugt die Anzeige eines Clips.</summary>
    public ClipViewModel(MidiClipDefinition clipDefinition, TrackViewModel track)
    {
        Definition = clipDefinition;
        Track = track;
        RefreshNotes();
    }

    /// <summary>
    /// Clip ohne Spur (Loop eines Platzes im Spielplatz, nur für die Piano-Roll). <see cref="Track"/> ist dann nicht
    /// gesetzt und darf nicht verwendet werden.
    /// </summary>
    internal ClipViewModel(MidiClipDefinition clipDefinition)
    {
        Definition = clipDefinition;
        Track = null!;
        RefreshNotes();
    }

    /// <summary>Der Clip im Projekt.</summary>
    public MidiClipDefinition Definition { get; }

    /// <summary>Spur, zu der der Clip gehört.</summary>
    public TrackViewModel Track { get; }

    /// <summary>Name des Clips.</summary>
    public string Name
    {
        get => Definition.Name;
        set
        {
            if (Definition.Name != value)
            {
                Definition.Name = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Beginn in Schlägen.</summary>
    public double StartBeat
    {
        get => Definition.StartBeat;
        set
        {
            if (Math.Abs(Definition.StartBeat - value) > 1e-9)
            {
                Definition.StartBeat = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(EndBeat));
            }
        }
    }

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats
    {
        get => Definition.LengthBeats;
        set
        {
            if (Math.Abs(Definition.LengthBeats - value) > 1e-9)
            {
                Definition.LengthBeats = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(EndBeat));
            }
        }
    }

    /// <summary>Ende in Schlägen.</summary>
    public double EndBeat => StartBeat + LengthBeats;

    /// <summary>Ausgewählt im Arrangement.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Noten relativ zum Clip-Anfang.</summary>
    public IReadOnlyList<NotePreview> Notes => _notes;

    /// <summary>Tiefste Note (für die vertikale Skalierung der Vorschau).</summary>
    public int LowestNoteNumber => _lowestNoteNumber;

    /// <summary>Höchste Note.</summary>
    public int HighestNoteNumber => _highestNoteNumber;

    /// <summary>True für Audio-Clips (Wellenform statt Noten).</summary>
    public bool IsAudio => Definition.Audio is not null;

    /// <summary>Name des aktiven Takes („Take 2“), leer bei MIDI.</summary>
    public string TakeName => Definition.Audio?.ActiveTake?.Name ?? string.Empty;

    /// <summary>Anzahl der Takes.</summary>
    public int TakeCount => Definition.Audio?.Takes.Count ?? 0;

    /// <summary>True für Clips von AF Rondo (Zeichen im Clip-Kopf, Doppelklick öffnet das Rondo-Fenster).</summary>
    public bool IsRondo => Definition.Rondo is not null;

    /// <summary>Dehnung des Audio-Clips (1 = Originallänge; ohne Tempo-Folgen immer 1).</summary>
    public double StretchFactor => Definition.Audio is { IsWarped: true } audio && audio.StretchFactor > 0 ? audio.StretchFactor : 1.0;

    /// <summary>True, wenn der Audio-Clip gedehnt oder gestaucht ist (Kennzeichen „×1,25“ im Clip-Kopf).</summary>
    public bool IsStretched => Math.Abs(StretchFactor - 1.0) > 1e-4;

    /// <summary>Dehnung als Kennzeichen („×1,25“, „×0,5“).</summary>
    public string StretchText(System.Globalization.CultureInfo culture) => "×" + StretchFactor.ToString("0.##", culture);

    /// <summary>True, solange die gedehnte Fassung im Hintergrund gerechnet wird (bis dahin spielt die alte).</summary>
    public bool IsRenderingAudio
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Spitzenwerte der Datei des aktiven Takes (je <see cref="WaveformFramesPerPeak"/> Frames) – vom Hauptfenster geladen.</summary>
    public IReadOnlyList<float> WaveformPeaks
    {
        get => _waveformPeaks;
        private set => SetProperty(ref _waveformPeaks, value);
    }

    /// <summary>Frames je Spitzenwert.</summary>
    public const int WaveformFramesPerPeak = 256;

    /// <summary>Abtastrate der Datei des aktiven Takes.</summary>
    public double WaveformSampleRate { get; private set; } = 48_000;

    /// <summary>Effektivwerte (RMS) in derselben Einteilung wie <see cref="WaveformPeaks"/>; leer = nur Spitzen.</summary>
    public IReadOnlyList<float> WaveformRms => _waveformRms;

    /// <summary>Übernimmt geladene Spitzen- und (optional) Effektivwerte.</summary>
    public void SetWaveform(IReadOnlyList<float> peaks, double sampleRate, IReadOnlyList<float>? rms = null)
    {
        WaveformSampleRate = sampleRate;
        _waveformRms = rms ?? [];
        WaveformPeaks = peaks;
    }

    /// <summary>
    /// Spitze und Effektivwert im Abschnitt [<paramref name="fromBeat"/>, <paramref name="toBeat"/>) relativ zum Clip-Anfang
    /// (für die gefüllte Wellenform mit Pegelkern). Ohne Effektivwerte ist Rms 0.
    /// </summary>
    public (float Peak, float Rms) LevelsBetween(double fromBeat, double toBeat)
    {
        if (!TryPeakRange(fromBeat, toBeat, out int firstPeak, out int lastPeak, out float gain))
        {
            return (0f, 0f);
        }

        float peak = 0f;
        double squareSum = 0.0;
        int count = 0;
        for (int index = Math.Max(0, firstPeak); index <= lastPeak && index < _waveformPeaks.Count; index++)
        {
            peak = MathF.Max(peak, _waveformPeaks[index]);
            if (index < _waveformRms.Count)
            {
                squareSum += _waveformRms[index] * (double)_waveformRms[index];
                count++;
            }
        }

        float rms = count > 0 ? (float)Math.Sqrt(squareSum / count) : 0f;
        return (MathF.Min(1f, peak * gain), MathF.Min(1f, rms * gain));
    }

    private bool TryPeakRange(double fromBeat, double toBeat, out int firstPeak, out int lastPeak, out float gain)
    {
        firstPeak = 0;
        lastPeak = -1;
        gain = 1f;
        double tempoBeatsPerMinute = Track.ProjectTempoBeatsPerMinute;
        if (Definition.Audio is not AudioClipContent audio || audio.ActiveTake is not AudioTakeDefinition take || _waveformPeaks.Count == 0 || tempoBeatsPerMinute <= 0)
        {
            return false;
        }

        double lengthFactor = audio.WarpLengthFactor(tempoBeatsPerMinute);
        double secondsPerBeat = 60.0 / tempoBeatsPerMinute;
        double startSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds + (fromBeat * secondsPerBeat / lengthFactor);
        double endSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds + (toBeat * secondsPerBeat / lengthFactor);
        if (audio.IsWarped && audio.WarpMarkers.Count > 0)
        {
            // Mit Warp-Markern liegt das Audio nicht mehr gleichmäßig: das Bild folgt den Markern wie der Klang.
            startSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds + Engine.Audio.ClipAudioRenderer.BeatToSourceSeconds(audio, fromBeat);
            endSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds + Engine.Audio.ClipAudioRenderer.BeatToSourceSeconds(audio, toBeat);
        }

        firstPeak = (int)Math.Floor(startSeconds * WaveformSampleRate / WaveformFramesPerPeak);
        lastPeak = Math.Max(firstPeak, (int)Math.Ceiling(endSeconds * WaveformSampleRate / WaveformFramesPerPeak) - 1);
        // Clip-Lautstärke plus Pegelkurve (in der Mitte des Abschnitts): das Bild zeigt, was man hört.
        gain = (float)Dsp.AudioMath.DecibelsToGain(audio.GainDecibels + GainEnvelope.DecibelsAt(audio.GainPoints, (fromBeat + toBeat) / 2.0));
        return true;
    }

    /// <summary>
    /// Größter Spitzenwert im Abschnitt [<paramref name="fromBeat"/>, <paramref name="toBeat"/>) relativ zum Clip-Anfang –
    /// beachtet Take-Versatz, Beginn im Take, Tempo-Anpassung und Clip-Lautstärke.
    /// </summary>
    public float PeakBetween(double fromBeat, double toBeat)
    {
        if (!TryPeakRange(fromBeat, toBeat, out int firstPeak, out int lastPeak, out float gain))
        {
            return 0f;
        }

        float peak = 0f;
        for (int index = Math.Max(0, firstPeak); index <= lastPeak && index < _waveformPeaks.Count; index++)
        {
            peak = MathF.Max(peak, _waveformPeaks[index]);
        }

        return MathF.Min(1f, peak * gain);
    }

    /// <summary>Tonumfang der Noten („C4–C5“, eine Note: „C4“); leer ohne Noten.</summary>
    public string PitchRangeText(System.Globalization.CultureInfo culture)
    {
        if (_notes.Count == 0)
        {
            return string.Empty;
        }

        string low = Editing.EditGrid.NoteName(_lowestNoteNumber, culture);
        return _lowestNoteNumber == _highestNoteNumber ? low : low + "–" + Editing.EditGrid.NoteName(_highestNoteNumber, culture);
    }

    /// <summary>Meldet geänderte Audio-Eigenschaften (Take, Lautstärke) an die Anzeige.</summary>
    public void RefreshAudio()
    {
        OnPropertyChanged(nameof(StretchFactor));
        OnPropertyChanged(nameof(IsStretched));
        OnPropertyChanged(nameof(TakeName));
        OnPropertyChanged(nameof(TakeCount));
        OnPropertyChanged(nameof(IsAudio));
        OnPropertyChanged(nameof(WaveformPeaks));
    }

    /// <summary>Meldet alle Werte aus der Definition neu (nach Teilen oder Bearbeiten im Inspektor).</summary>
    public void RefreshFromDefinition()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(StartBeat));
        OnPropertyChanged(nameof(LengthBeats));
        OnPropertyChanged(nameof(EndBeat));
        RefreshNotes();
        RefreshAudio();
    }

    /// <summary>Baut die Notenvorschau neu auf (nach dem Bearbeiten im Piano-Roll).</summary>
    public void RefreshNotes()
    {
        _notes = [.. Definition.Notes.Select(note => new NotePreview(note.StartBeat, note.LengthBeats, note.NoteNumber, note.Velocity))];
        _lowestNoteNumber = _notes.Count > 0 ? _notes.Min(note => note.NoteNumber) : 60;
        _highestNoteNumber = _notes.Count > 0 ? _notes.Max(note => note.NoteNumber) : 60;
        OnPropertyChanged(nameof(Notes));
        OnPropertyChanged(nameof(LowestNoteNumber));
        OnPropertyChanged(nameof(HighestNoteNumber));
    }
}

/// <summary>Note für die Clip-Vorschau.</summary>
/// <param name="StartBeat">Beginn relativ zum Clip.</param>
/// <param name="LengthBeats">Dauer.</param>
/// <param name="NoteNumber">MIDI-Notennummer.</param>
/// <param name="Velocity">Anschlagstärke 0 bis 1.</param>
public readonly record struct NotePreview(double StartBeat, double LengthBeats, int NoteNumber, double Velocity);

/// <summary>Eine Effektzeile im Mixer-Kanalzug.</summary>
/// <param name="Name">Name des Effekts bzw. „+ 2 Effekte“.</param>
/// <param name="IsEnabled">Effekt ist eingeschaltet (grüner Punkt).</param>
/// <param name="IsOverflow">Sammelzeile für weitere Effekte.</param>
/// <param name="Command">Klick: ein/aus bzw. Geräte-Kette öffnen.</param>
public sealed record MixerEffectRowViewModel(string Name, bool IsEnabled, bool IsOverflow, IRelayCommand Command);
