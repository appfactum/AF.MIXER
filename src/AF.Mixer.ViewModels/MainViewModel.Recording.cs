using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Recording;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Aufnahme-Werkzeuge: Vorzähler, Vorlauf, Punch-In/-Out und nachträgliche Aufnahme.</summary>
public sealed partial class MainViewModel
{
    private static readonly int[] RecordBarChoices = [0, 1, 2];
    private readonly RetrospectiveRecorder _retrospectiveRecorder = new();
    private IRelayCommand? _captureCommand;
    private IRelayCommand? _togglePunchCommand;
    private IRelayCommand? _punchToLoopCommand;

    /// <summary>Vorzähler in Takten (0 = aus); gilt für alle Projekte.</summary>
    public int CountInBars
    {
        get => _settings.CountInBars;
        set
        {
            int clamped = Math.Clamp(value, 0, 4);
            if (clamped != _settings.CountInBars)
            {
                _settings.CountInBars = clamped;
                SaveSettings();
                OnPropertyChanged();
                OnPropertyChanged(nameof(RecordOptionsMenu));
            }
        }
    }

    /// <summary>Vorlauf in Takten (0 = aus); gilt für alle Projekte.</summary>
    public int PreRollBars
    {
        get => _settings.PreRollBars;
        set
        {
            int clamped = Math.Clamp(value, 0, 4);
            if (clamped != _settings.PreRollBars)
            {
                _settings.PreRollBars = clamped;
                SaveSettings();
                OnPropertyChanged();
                OnPropertyChanged(nameof(RecordOptionsMenu));
            }
        }
    }

    /// <summary>Punch-Aufnahme eingeschaltet (aufgenommen wird nur im Punch-Bereich).</summary>
    public bool IsPunchEnabled
    {
        get => _project.IsPunchEnabled;
        set
        {
            if (value == _project.IsPunchEnabled)
            {
                return;
            }

            if (value && _project.PunchEndBeat <= _project.PunchStartBeat)
            {
                // Noch kein Bereich: die Schleife oder die nächsten vier Takte ab der Abspielposition.
                SetDefaultPunchRange();
            }

            _project.IsPunchEnabled = value;
            MarkProjectChanged();
            RaisePunchChanged();
        }
    }

    /// <summary>Punch-In in Schlägen.</summary>
    public double PunchStartBeat => _project.PunchStartBeat;

    /// <summary>Punch-Out in Schlägen.</summary>
    public double PunchEndBeat => _project.PunchEndBeat;

    /// <summary>Punch-Bereich als Text („Takt 5 – 9“).</summary>
    public string PunchRangeText
    {
        get
        {
            MeterMap meter = TempoTrack.MeterMap;
            return string.Format(
                _localizationService.CurrentCulture,
                _localizationService["Punch_RangeText"],
                meter.FormatPosition(_project.PunchStartBeat),
                meter.FormatPosition(_project.PunchEndBeat));
        }
    }

    /// <summary>Letztes Gespieltes als Clip übernehmen (nachträgliche Aufnahme).</summary>
    public IRelayCommand CaptureCommand => _captureCommand ??= new RelayCommand(CaptureLastPlayed);

    /// <summary>Punch ein/aus.</summary>
    public IRelayCommand TogglePunchCommand => _togglePunchCommand ??= new RelayCommand(() => IsPunchEnabled = !IsPunchEnabled);

    /// <summary>Punch-Bereich = Schleife.</summary>
    public IRelayCommand PunchToLoopCommand => _punchToLoopCommand ??= new RelayCommand(() => SetPunchRange(_project.LoopStartBeat, _project.LoopEndBeat), () => _project.LoopEndBeat > _project.LoopStartBeat);

    /// <summary>Menü der Aufnahme-Optionen (Rechtsklick auf die Aufnahmetaste, Menü Transport).</summary>
    public IReadOnlyList<MenuEntryViewModel> RecordOptionsMenu =>
    [
        MenuEntryViewModel.Submenu(_localizationService["Record_CountIn"], [.. RecordBarChoices.Select(bars => MenuEntryViewModel.Item(
            BarsText(bars), new RelayCommand(() => CountInBars = bars), CountInBars == bars))]),
        MenuEntryViewModel.Submenu(_localizationService["Record_PreRoll"], [.. RecordBarChoices.Select(bars => MenuEntryViewModel.Item(
            BarsText(bars), new RelayCommand(() => PreRollBars = bars), PreRollBars == bars))]),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(_localizationService["Record_Punch"], TogglePunchCommand, IsPunchEnabled),
        MenuEntryViewModel.Item(_localizationService["Record_PunchToLoop"], PunchToLoopCommand),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(_localizationService["Record_Capture"], CaptureCommand),
    ];

    /// <summary>Setzt den Punch-Bereich (Schläge); Ende vor Anfang wird getauscht.</summary>
    public void SetPunchRange(double startBeat, double endBeat)
    {
        double start = Math.Max(0.0, Math.Min(startBeat, endBeat));
        double end = Math.Max(startBeat, endBeat);
        if (end - start < 1e-6)
        {
            return;
        }

        _project.PunchStartBeat = start;
        _project.PunchEndBeat = end;
        MarkProjectChanged();
        RaisePunchChanged();
    }

    /// <summary>Punch-In an einer Stelle (Lineal); ein Ende davor wird auf einen Takt danach gelegt.</summary>
    public void SetPunchIn(double beat)
    {
        double end = _project.PunchEndBeat > beat ? _project.PunchEndBeat : beat + TempoTrack.MeterMap.BarLengthAt(beat);
        SetPunchRange(beat, end);
    }

    /// <summary>Punch-Out an einer Stelle (Lineal); ein Anfang danach wird auf einen Takt davor gelegt.</summary>
    public void SetPunchOut(double beat)
    {
        double start = _project.PunchStartBeat < beat ? _project.PunchStartBeat : Math.Max(0.0, beat - TempoTrack.MeterMap.BarLengthAt(beat));
        SetPunchRange(start, beat);
    }

    /// <summary>Menüeinträge für das Lineal (Punch-In/-Out an der Stelle).</summary>
    private List<MenuEntryViewModel> BuildPunchMenuEntries(double beat)
    {
        double snapped = Math.Max(0.0, Math.Round(beat * 4.0) / 4.0);
        return
        [
            MenuEntryViewModel.Item(_localizationService["Record_PunchInHere"], new RelayCommand(() =>
            {
                SetPunchIn(snapped);
                IsPunchEnabled = true;
            })),
            MenuEntryViewModel.Item(_localizationService["Record_PunchOutHere"], new RelayCommand(() =>
            {
                SetPunchOut(snapped);
                IsPunchEnabled = true;
            })),
        ];
    }

    /// <summary>
    /// Aufnahmefenster und Startposition für eine neue Aufnahme: Punch begrenzt auf den Punch-Bereich, Vorlauf beginnt
    /// die Wiedergabe Takte früher (aufgenommen wird erst ab dem Punch-In bzw. der Position), Vorzähler zählt ein.
    /// </summary>
    internal (double? WindowStart, double? WindowEnd, double PlayFromBeat, int CountInBars) PlanRecording(double positionBeats, bool isPlaying)
    {
        bool hasPunch = _project.IsPunchEnabled && _project.PunchEndBeat > _project.PunchStartBeat;
        double? windowStart = hasPunch ? _project.PunchStartBeat : null;
        double? windowEnd = hasPunch ? _project.PunchEndBeat : null;
        double playFrom = positionBeats;
        if (!isPlaying && PreRollBars > 0)
        {
            double anchor = hasPunch ? _project.PunchStartBeat : positionBeats;
            windowStart ??= anchor;
            MeterMap meter = TempoTrack.MeterMap;
            double preRollBeats = 0.0;
            double cursor = anchor;
            for (int bar = 0; bar < PreRollBars && cursor > 1e-9; bar++)
            {
                double length = meter.BarLengthAt(Math.Max(0.0, cursor - 1e-6));
                preRollBeats += length;
                cursor -= length;
            }

            playFrom = Math.Max(0.0, anchor - preRollBeats);
        }

        return (windowStart, windowEnd, playFrom, isPlaying ? 0 : CountInBars);
    }

    private void RaisePunchChanged()
    {
        OnPropertyChanged(nameof(IsPunchEnabled));
        OnPropertyChanged(nameof(PunchStartBeat));
        OnPropertyChanged(nameof(PunchEndBeat));
        OnPropertyChanged(nameof(PunchRangeText));
        OnPropertyChanged(nameof(RecordOptionsMenu));
        Arrangement.SetPunchRegion(_project.IsPunchEnabled, _project.PunchStartBeat, _project.PunchEndBeat);
    }

    private void SetDefaultPunchRange()
    {
        if (_project.LoopEndBeat > _project.LoopStartBeat)
        {
            _project.PunchStartBeat = _project.LoopStartBeat;
            _project.PunchEndBeat = _project.LoopEndBeat;
            return;
        }

        MeterMap meter = TempoTrack.MeterMap;
        int bar = meter.BarAtBeat(_playbackEngine?.PositionBeats ?? 0.0);
        _project.PunchStartBeat = meter.BarStartBeat(bar);
        _project.PunchEndBeat = meter.BarStartBeat(bar + 4);
    }

    private string BarsText(int bars) => bars == 0
        ? _localizationService["Record_Off"]
        : string.Format(_localizationService.CurrentCulture, _localizationService[bars == 1 ? "Record_OneBar" : "Record_Bars"], bars);

    // Live gespielte Noten ohne laufende Aufnahme: für die nachträgliche Aufnahme merken.
    private void RememberLiveNote(bool isNoteOn, int noteNumber, double velocity, int channel, PlaybackEngine playbackEngine)
    {
        double beat = playbackEngine.EstimateAudiblePositionBeats();
        if (isNoteOn)
        {
            _retrospectiveRecorder.NoteOn(noteNumber, velocity, beat, playbackEngine.IsPlaying && !playbackEngine.IsCountingIn, channel);
        }
        else
        {
            _retrospectiveRecorder.NoteOff(noteNumber, beat, velocity);
        }
    }

    private void CaptureLastPlayed()
    {
        if (Volatile.Read(ref _liveInputTrack) is not TrackViewModel target || !target.IsInstrumentTrack)
        {
            StatusText = _localizationService["Status_CaptureNoTrack"];
            return;
        }

        MidiClipDefinition? clip = _retrospectiveRecorder.Capture(TempoTrack.MeterMap, TempoTrack.TempoMap, _playbackEngine?.PositionBeats ?? 0.0, _localizationService["Clip_CaptureName"]);
        if (clip is null)
        {
            StatusText = _localizationService["Status_CaptureEmpty"];
            return;
        }

        ClipViewModel added = target.AddClip(clip, "Edit_Capture");
        Arrangement.SelectClip(added);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_Captured"], clip.Notes.Count, target.Name);
    }
}
