using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Werkzeug des Audio-Editors.</summary>
public enum AudioEditorTool
{
    /// <summary>Zeiger: Blenden und Pegel an ihren Griffen ziehen, Klick setzt die Abspielposition.</summary>
    Arrow,

    /// <summary>Bereich markieren.</summary>
    Range,

    /// <summary>Schere: Klick teilt den Clip.</summary>
    Scissors,

    /// <summary>Pinsel (nur im Spektrum): eine Störung übermalen, sie wird abgeschwächt.</summary>
    Brush,
}

/// <summary>Ebene über der Wellenform: was gerade bearbeitet wird.</summary>
public enum AudioEditorLayer
{
    /// <summary>Clip: Anfang, Ende, Blenden, Schneiden.</summary>
    Clip,

    /// <summary>Pegel: Kurve mit Punkten über der Wellenform.</summary>
    Level,

    /// <summary>Timing: Anschläge, Warp-Marker, Quantisieren.</summary>
    Timing,

    /// <summary>Tonhöhe: erkannte Töne korrigieren (einstimmig).</summary>
    Pitch,

    /// <summary>Spektrum: Bereiche abschwächen, Knackser, Übersteuerung und Rauschen reparieren.</summary>
    Spectrum,

    /// <summary>Plugin: der Editor des ARA-Plugins an Stelle der Wellenform (Editor im Dock).</summary>
    Plugin,

    /// <summary>Takes: alle Takes untereinander; Ziehen in einer Zeile wählt, welcher Take dort spielt (Comping).</summary>
    Takes,
}

/// <summary>Ein Ton in der Tonhöhen-Ebene des Audio-Editors.</summary>
/// <param name="Index">Platz in der Liste.</param>
/// <param name="StartBeat">Beginn in Schlägen ab Clip-Anfang.</param>
/// <param name="EndBeat">Ende.</param>
/// <param name="OriginalPitch">Gesungene/gespielte Tonhöhe als MIDI-Notennummer mit Nachkommastellen.</param>
/// <param name="ShiftSemitones">Korrektur in Halbtönen.</param>
/// <param name="StartSeconds">Beginn in Sekunden ab Anfang der Datei.</param>
/// <param name="EndSeconds">Ende in Sekunden ab Anfang der Datei.</param>
public sealed record AudioPitchNote(int Index, double StartBeat, double EndBeat, double OriginalPitch, double ShiftSemitones, double StartSeconds, double EndSeconds)
{
    /// <summary>Tonhöhe, die erklingt (mit Korrektur).</summary>
    public double Pitch => OriginalPitch + ShiftSemitones;

    /// <summary>True, wenn der Ton mehr als ein Viertel Halbton neben dem nächsten Halbton liegt.</summary>
    public bool IsOffPitch => Math.Abs(Pitch - Math.Round(Pitch)) > 0.25;
}

/// <summary>
/// Audio-Editor: steht für Audio-Clips an der Stelle der Piano-Rolle (Dock und Vollbild). Er zeigt den gewählten Clip
/// als große Wellenform und bearbeitet ihn dort, wo man ihn sieht – Blenden an Griffen, Pegel, Schneiden, Bereiche.
/// Alle Änderungen sind Eigenschaften des Clips (nichts wird in die Datei geschrieben) und lassen sich rückgängig machen.
/// Die Werte selbst gehören <see cref="AudioClipEditorViewModel"/> (derselbe wie im Inspektor); hier liegen Ausschnitt,
/// Auswahl und Werkzeug.
/// </summary>
public sealed class AudioEditorViewModel : ObservableObject
{
    /// <summary>Kleinster Maßstab (Pixel je Schlag).</summary>
    public const double MinimumPixelsPerBeat = 2.0;

    /// <summary>Größter Maßstab (Pixel je Schlag).</summary>
    public const double MaximumPixelsPerBeat = 1920.0;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private AudioClipEditorViewModel? _clip;
    private AudioEditorTool _tool = AudioEditorTool.Arrow;
    private AudioEditorLayer _layer = AudioEditorLayer.Clip;
    private double _pixelsPerBeat = 40.0;
    private double _horizontalOffsetBeats;
    private double _viewportWidthPixels = 800.0;
    private double _selectionStartBeat;
    private double _selectionEndBeat;
    private readonly Dictionary<(string Path, int Sensitivity), IReadOnlyList<double>> _transientCache = [];
    private IReadOnlyList<double> _transientFileSeconds = [];
    private Task _transientsTask = Task.CompletedTask;
    private int _transientRequest;
    private AudioClipEditorViewModel? _watchedClip;
    private readonly Dictionary<string, (IReadOnlyList<DetectedNote> Notes, double[] Track)> _pitchCache = [];
    private IReadOnlyList<DetectedNote> _detectedNotes = [];
    private double[] _pitchTrack = [];
    private Task _inTimeTask = Task.CompletedTask;
    private Task _pitchTask = Task.CompletedTask;
    private int _pitchRequest;
    private bool _isAnalyzingPitch;
    private Spectrogram? _spectrum;
    private string _spectrumKey = string.Empty;
    private Task _spectrumTask = Task.CompletedTask;
    private int _spectrumRequest;
    private bool _isAnalyzingSpectrum;
    private double _selectionLowHertz;
    private double _selectionHighHertz;
    private double _attenuateDecibels = -12.0;
    private double _repairStrength = 0.5;
    private double _brushSize = 0.35;
    private int _selectedAraPluginIndex;
    private const double TakePeaksPerSecond = 200.0;
    private readonly Dictionary<string, float[]> _takePeaks = new(StringComparer.OrdinalIgnoreCase);
    private Task _takePeaksTask = Task.CompletedTask;
    private readonly Dictionary<AudioTakeDefinition, string> _takePaths = [];
    private bool _isOpeningAra;
    private bool _isAnalyzing;
    private double _sensitivity = 0.6;
    private double _quantizeStrength = 1.0;
    private int _quantizeGridIndex = 2;

    internal AudioEditorViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        ZoomToFitCommand = new RelayCommand(ZoomToFit);
        ZoomInCommand = new RelayCommand(() => ZoomAround(_viewportWidthPixels / 2.0, 1.5));
        ZoomOutCommand = new RelayCommand(() => ZoomAround(_viewportWidthPixels / 2.0, 1.0 / 1.5));
        SplitAtPlayheadCommand = new RelayCommand(() => SplitAt(PlayheadBeat), () => IsActive);
        CutSelectionCommand = new RelayCommand(CutSelection, () => HasSelection);
        CropToSelectionCommand = new RelayCommand(CropToSelection, () => HasSelection);
        LoopSelectionCommand = new RelayCommand(LoopSelection, () => IsActive);
        ClearSelectionCommand = new RelayCommand(ClearSelection, () => HasSelection);
        SelectToolCommand = new RelayCommand<AudioEditorTool>(tool => Tool = tool);
        AttenuateCommand = new RelayCommand(() => AddRepair(AudioRepairKind.Attenuate), () => CanRepair && HasSelection);
        DeclickCommand = new RelayCommand(() => AddRepair(AudioRepairKind.Declick), () => CanRepair);
        DeclipCommand = new RelayCommand(() => AddRepair(AudioRepairKind.Declip), () => CanRepair);
        DenoiseCommand = new RelayCommand(() => AddRepair(AudioRepairKind.Denoise), () => CanRepair);
        WriteCommand = new RelayCommand(Write, () => CanWrite);
        EditWithAraCommand = new RelayCommand(EditWithAra, () => IsActive && (IsAraBound || _main.AraPlugins.Count > 0));
        RemoveAraCommand = new RelayCommand(() => { if (_clip is not null) { _main.RemoveAra(_clip.Clip); } }, () => IsAraBound);
        RestartAraCommand = new RelayCommand(
            () =>
            {
                if (_clip is not null)
                {
                    _main.RestartAraSession(_clip.Clip);
                    RaiseAraChanged();
                }
            },
            () => _clip is not null && _main.IsAraSessionRunning(_clip.Clip));
        RefreshAraCommand = new RelayCommand(() => { if (_clip is not null) { _main.RefreshAraResult(_clip.Clip); } }, () => _clip is not null && _main.IsAraSessionRunning(_clip.Clip));
        CloseAraEditorCommand = new RelayCommand(
            () =>
            {
                if (_clip is not null)
                {
                    _main.CloseAraEditor(_clip.Clip);
                    if (_layer == AudioEditorLayer.Plugin)
                    {
                        Layer = AudioEditorLayer.Clip;
                    }
                }
            },
            () => IsAraEditorOpen);
        _main.AraStateChanged += RaiseAraChanged;
        SnapAllToKeyCommand = new RelayCommand(SnapAllToKey, () => IsActive && PitchNotes.Count > 0);
        NotesToMidiCommand = new RelayCommand(NotesToMidi, () => IsActive && PitchNotes.Count > 0);
        QuantizeCommand = new RelayCommand(Quantize, () => IsActive && TransientBeats.Count > 0);
        SplitAtTransientsCommand = new RelayCommand(SplitAtTransients, () => IsActive && TransientBeats.Count > 0);
        InTimeCommand = new RelayCommand(() => _inTimeTask = PutInTimeAsync(), () => IsActive && _clip?.Clip.Definition.Audio is { IsReversed: false });
        RaiseSelectionCommand = new RelayCommand(() => OffsetSelection(RangeStepDecibels), () => HasSelection);
        LowerSelectionCommand = new RelayCommand(() => OffsetSelection(-RangeStepDecibels), () => HasSelection);
        _main.Arrangement.PropertyChanged += (_, arguments) =>
        {
            if (arguments.PropertyName == nameof(ArrangementViewModel.PlayheadBeat) && IsActive)
            {
                OnPropertyChanged(nameof(PlayheadBeat));
            }
        };
    }

    /// <summary>Der gewählte Audio-Clip mit seinen Werten (null: kein Audio-Clip gewählt).</summary>
    public AudioClipEditorViewModel? Clip => _clip;

    /// <summary>True, wenn ein Audio-Clip gewählt ist: dann steht der Audio-Editor an der Stelle der Piano-Rolle.</summary>
    public bool IsActive => _clip is not null;

    /// <summary>Länge des Clips in Schlägen.</summary>
    public double LengthBeats => _clip?.Clip.LengthBeats ?? 0.0;

    /// <summary>Beginn des Clips im Stück (Schläge): Das Lineal zeigt die Takte des Projekts.</summary>
    public double ClipStartBeat => _clip?.Clip.StartBeat ?? 0.0;

    /// <summary>Schläge je Takt (für das Lineal).</summary>
    public int BeatsPerBar => _main.Arrangement.BeatsPerBar;

    /// <summary>„Gesang · Strophe 1“.</summary>
    public string TitleText => _clip is null ? string.Empty : _clip.Clip.Track.Name + " · " + _clip.Clip.Name;

    /// <summary>Länge als Text („8 Schläge“).</summary>
    public string LengthText => LengthBeats.ToString("0.##", Culture) + " " + _localizationService["Unit_Beats"];

    /// <summary>Kleinste, anfängliche und größte Breite des linken Bereichs (Pixel).</summary>
    public const double MinimumSidePanelWidth = 220.0;

    /// <summary>Anfängliche Breite des linken Bereichs: breit genug für die Beschriftungen in beiden Sprachen.</summary>
    public const double DefaultSidePanelWidth = 288.0;

    /// <summary>Größte Breite des linken Bereichs.</summary>
    public const double MaximumSidePanelWidth = 560.0;

    /// <summary>Breite des linken Bereichs (mit dem Trenner ziehbar); gilt für den Editor im Dock und in groß.</summary>
    public double SidePanelWidth
    {
        get => _sidePanelWidth;
        set => SetProperty(ref _sidePanelWidth, double.IsFinite(value) ? Math.Clamp(value, MinimumSidePanelWidth, MaximumSidePanelWidth) : DefaultSidePanelWidth);
    }

    private double _sidePanelWidth = DefaultSidePanelWidth;
    private bool _isLayerSectionOpen = true;
    private bool _isClipSectionOpen = true;
    private bool _isPlaybackSectionOpen;
    private bool _isAraSectionOpen;

    /// <summary>Linker Bereich: Abschnitt der gewählten Ebene aufgeklappt.</summary>
    public bool IsLayerSectionOpen
    {
        get => _isLayerSectionOpen;
        set => SetProperty(ref _isLayerSectionOpen, value);
    }

    /// <summary>Linker Bereich: Abschnitt „Clip“ (Pegel, Blenden, Tonhöhe) aufgeklappt.</summary>
    public bool IsClipSectionOpen
    {
        get => _isClipSectionOpen;
        set => SetProperty(ref _isClipSectionOpen, value);
    }

    /// <summary>Linker Bereich: Abschnitt „Wiedergabe“ (Schalter) aufgeklappt.</summary>
    public bool IsPlaybackSectionOpen
    {
        get => _isPlaybackSectionOpen;
        set => SetProperty(ref _isPlaybackSectionOpen, value);
    }

    /// <summary>Linker Bereich: Abschnitt „ARA-Plugin“ aufgeklappt.</summary>
    public bool IsAraSectionOpen
    {
        get => _isAraSectionOpen;
        set => SetProperty(ref _isAraSectionOpen, value);
    }

    /// <summary>Name der gewählten Ebene als Überschrift ihres Abschnitts.</summary>
    public string LayerTitle => _localizationService["AudioEditor_Layer" + _layer];

    /// <summary>True in der Ebene „Clip“.</summary>
    public bool IsClipLayer => _layer == AudioEditorLayer.Clip;

    /// <summary>Ebene „Pegel“: Zahl der Punkte auf der Kurve (Kurzwert in der Kopfzeile des Abschnitts).</summary>
    public string LevelText
        => _clip is null ? string.Empty : string.Format(Culture, _localizationService["AudioEditor_LevelPoints"], _clip.GainPoints.Count);

    /// <summary>Abschnitt „Wiedergabe“: wie viele der drei Schalter an sind (Kurzwert in der Kopfzeile).</summary>
    public string PlaybackSummary
    {
        get
        {
            if (_clip is null)
            {
                return string.Empty;
            }

            int on = (_clip.HasSoftFades ? 1 : 0) + (_clip.IsWarped ? 1 : 0) + (_clip.IsReversed ? 1 : 0);
            return string.Format(Culture, _localizationService["AudioEditor_SwitchesOn"], on, 3);
        }
    }

    /// <summary>Abschnitt „ARA-Plugin“: Name des gebundenen Plugins (leer, wenn der Clip nicht gebunden ist).</summary>
    public string AraSummary => _clip?.Clip.Definition.Audio?.ActiveTake?.Ara?.PluginName ?? string.Empty;

    /// <summary>Werkzeug.</summary>
    public AudioEditorTool Tool
    {
        get => _tool;
        set => SetProperty(ref _tool, value == AudioEditorTool.Brush && _layer != AudioEditorLayer.Spectrum ? AudioEditorTool.Arrow : value);
    }

    /// <summary>Ebene über der Wellenform.</summary>
    public AudioEditorLayer Layer
    {
        get => _layer;
        set
        {
            if ((value == AudioEditorLayer.Plugin && !ShowPluginLayer) || (value == AudioEditorLayer.Takes && !ShowTakesLayer))
            {
                value = AudioEditorLayer.Clip;
            }

            if (SetProperty(ref _layer, value))
            {
                OnPropertyChanged(nameof(IsPluginLayer));
                OnPropertyChanged(nameof(IsTakesLayer));
                OnPropertyChanged(nameof(IsAraDockVisible));
                RefreshTakePeaks();
                if (_layer == AudioEditorLayer.Plugin && !IsAraEditorOpen)
                {
                    // Ebene „Plugin“ gewählt: den Editor des Plugins öffnen (er erscheint dann hier im Dock).
                    EditWithAra();
                }

                OnPropertyChanged(nameof(IsClipLayer));
                OnPropertyChanged(nameof(LayerTitle));
                if (_layer == AudioEditorLayer.Plugin)
                {
                    // Die Einstellungen des Plugins gehören zur Ebene „Plugin“: ihren Abschnitt gleich zeigen.
                    IsAraSectionOpen = true;
                }

                OnPropertyChanged(nameof(IsLevelLayer));
                OnPropertyChanged(nameof(IsTimingLayer));
                OnPropertyChanged(nameof(IsPitchLayer));
                OnPropertyChanged(nameof(IsSpectrumLayer));
                if (_layer != AudioEditorLayer.Spectrum)
                {
                    SetFrequencySelection(0.0, 0.0);
                    if (_tool == AudioEditorTool.Brush)
                    {
                        // Den Pinsel gibt es nur im Spektrum.
                        Tool = AudioEditorTool.Arrow;
                    }
                }

                RefreshTransients();
                RefreshPitch();
                RefreshSpectrum();
            }
        }
    }

    /// <summary>Maßstab.</summary>
    public double PixelsPerBeat
    {
        get => _pixelsPerBeat;
        set
        {
            if (SetProperty(ref _pixelsPerBeat, Math.Clamp(value, MinimumPixelsPerBeat, MaximumPixelsPerBeat)))
            {
                HorizontalOffsetBeats = _horizontalOffsetBeats;
            }
        }
    }

    /// <summary>Linker Rand des Ausschnitts, in Schlägen ab Clip-Anfang.</summary>
    public double HorizontalOffsetBeats
    {
        get => _horizontalOffsetBeats;
        set => SetProperty(ref _horizontalOffsetBeats, Math.Clamp(double.IsFinite(value) ? value : 0.0, 0.0, Math.Max(0.0, LengthBeats - VisibleBeats)));
    }

    /// <summary>Breite der Arbeitsfläche in Pixeln (von der Ansicht gesetzt).</summary>
    public double ViewportWidthPixels
    {
        get => _viewportWidthPixels;
        set
        {
            double previous = _viewportWidthPixels;
            if (SetProperty(ref _viewportWidthPixels, Math.Max(1.0, value)))
            {
                // Der Clip füllte die Breite: nach einer Größenänderung soll er das weiter tun.
                if (LengthBeats > 0.0 && Math.Abs((previous / _pixelsPerBeat) - LengthBeats) < 0.01)
                {
                    ZoomToFit();
                }

                HorizontalOffsetBeats = _horizontalOffsetBeats;
            }
        }
    }

    /// <summary>Sichtbare Breite in Schlägen.</summary>
    public double VisibleBeats => _viewportWidthPixels / _pixelsPerBeat;

    /// <summary>Abspielposition in Schlägen ab Clip-Anfang (kann außerhalb des Clips liegen).</summary>
    public double PlayheadBeat => _main.Arrangement.PlayheadBeat - ClipStartBeat;

    /// <summary>Beginn der Auswahl in Schlägen ab Clip-Anfang.</summary>
    public double SelectionStartBeat => _selectionStartBeat;

    /// <summary>Ende der Auswahl in Schlägen ab Clip-Anfang.</summary>
    public double SelectionEndBeat => _selectionEndBeat;

    /// <summary>True, wenn ein Bereich markiert ist.</summary>
    public bool HasSelection => IsActive && _selectionEndBeat - _selectionStartBeat >= ClipViewModel.MinimumLengthBeats / 4.0;

    /// <summary>„Bereich: 2 – 3,5 (1,5 Schläge)“ oder leer.</summary>
    public string SelectionText => HasSelection
        ? string.Format(Culture, _localizationService["AudioEditor_SelectionText"], _selectionStartBeat.ToString("0.##", Culture), _selectionEndBeat.ToString("0.##", Culture),
            (_selectionEndBeat - _selectionStartBeat).ToString("0.##", Culture))
        : string.Empty;

    /// <summary>Nur diese Spur hören (Solo der Spur).</summary>
    public bool ListenAlone
    {
        get => _clip?.Clip.Track.IsSoloed ?? false;
        set
        {
            if (_clip is not null && _clip.Clip.Track.IsSoloed != value)
            {
                _clip.Clip.Track.IsSoloed = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Ganzen Clip zeigen.</summary>
    public IRelayCommand ZoomToFitCommand { get; }

    /// <summary>Vergrößern.</summary>
    public IRelayCommand ZoomInCommand { get; }

    /// <summary>Verkleinern.</summary>
    public IRelayCommand ZoomOutCommand { get; }

    /// <summary>An der Abspielposition teilen.</summary>
    public IRelayCommand SplitAtPlayheadCommand { get; }

    /// <summary>Markierten Bereich herausschneiden (Stille): Davor und dahinter bleiben zwei Clips.</summary>
    public IRelayCommand CutSelectionCommand { get; }

    /// <summary>Clip auf den markierten Bereich kürzen.</summary>
    public IRelayCommand CropToSelectionCommand { get; }

    /// <summary>Schleife des Projekts auf den markierten Bereich (ohne Markierung: auf den Clip) legen.</summary>
    public IRelayCommand LoopSelectionCommand { get; }

    /// <summary>Markierung aufheben.</summary>
    public IRelayCommand ClearSelectionCommand { get; }

    /// <summary>Werkzeug wählen (Parameter: Werkzeug).</summary>
    public IRelayCommand<AudioEditorTool> SelectToolCommand { get; }

    /// <summary>Schrittweite von „Bereich anheben/absenken“ in dB.</summary>
    public const double RangeStepDecibels = 1.0;

    /// <summary>Markierten Bereich in der Pegelkurve um einen Schritt anheben.</summary>
    public IRelayCommand RaiseSelectionCommand { get; }

    /// <summary>Markierten Bereich in der Pegelkurve um einen Schritt absenken.</summary>
    public IRelayCommand LowerSelectionCommand { get; }

    /// <summary>True in der Ebene „Pegel“.</summary>
    public bool IsLevelLayer => _layer == AudioEditorLayer.Level;

    /// <summary>True in der Ebene „Timing“.</summary>
    public bool IsTimingLayer => _layer == AudioEditorLayer.Timing;

    /// <summary>True in der Ebene „Tonhöhe“.</summary>
    public bool IsPitchLayer => _layer == AudioEditorLayer.Pitch;

    /// <summary>True in der Ebene „Spektrum“.</summary>
    public bool IsSpectrumLayer => _layer == AudioEditorLayer.Spectrum;

    /// <summary>Spektrum der (reparierten) Aufnahme des aktiven Takes; null, solange es berechnet wird.</summary>
    public Spectrogram? Spectrum => _spectrum;

    /// <summary>True, solange das Spektrum berechnet wird.</summary>
    public bool IsAnalyzingSpectrum
    {
        get => _isAnalyzingSpectrum;
        private set => SetProperty(ref _isAnalyzingSpectrum, value);
    }

    /// <summary>Läuft, bis das Spektrum des gewählten Clips berechnet ist (für Tests).</summary>
    public Task SpectrumTask => _spectrumTask;

    /// <summary>Untere Frequenz der Markierung im Spektrum (0 = keine Frequenz-Markierung).</summary>
    public double SelectionLowHertz => _selectionLowHertz;

    /// <summary>Obere Frequenz der Markierung im Spektrum.</summary>
    public double SelectionHighHertz => _selectionHighHertz;

    /// <summary>True, wenn die Markierung auch einen Frequenzbereich hat.</summary>
    public bool HasFrequencySelection => HasSelection && _selectionHighHertz > _selectionLowHertz;

    /// <summary>Abschwächung für „Abschwächen“ in dB (−60 … −3).</summary>
    public double AttenuateDecibels
    {
        get => _attenuateDecibels;
        set
        {
            if (double.IsFinite(value) && SetProperty(ref _attenuateDecibels, Math.Round(Math.Clamp(value, -60.0, -3.0))))
            {
                OnPropertyChanged(nameof(AttenuateText));
            }
        }
    }

    /// <summary>„−12 dB“.</summary>
    public string AttenuateText => _attenuateDecibels.ToString("0", Culture) + " dB";

    /// <summary>Stärke für Knackser und Rauschen (0 … 1).</summary>
    public double RepairStrength
    {
        get => _repairStrength;
        set
        {
            if (double.IsFinite(value) && SetProperty(ref _repairStrength, Math.Clamp(value, 0.0, 1.0)))
            {
                OnPropertyChanged(nameof(RepairStrengthText));
            }
        }
    }

    /// <summary>„50 %“.</summary>
    public string RepairStrengthText => (_repairStrength * 100.0).ToString("0", Culture) + " %";

    /// <summary>„3 Reparaturen · Bereich 1,2–1,8 s, 2,0–5,0 kHz“.</summary>
    public string RepairsText
    {
        get
        {
            string count = string.Format(Culture, _localizationService["AudioEditor_RepairsText"], _clip?.RepairCount ?? 0);
            if (!HasFrequencySelection)
            {
                return count;
            }

            return count + " · " + string.Format(Culture, _localizationService["AudioEditor_FrequencyRange"], FormatHertz(_selectionLowHertz), FormatHertz(_selectionHighHertz));
        }
    }

    /// <summary>Markierten Bereich (Zeit, im Spektrum auch Frequenz) abschwächen.</summary>
    public IRelayCommand AttenuateCommand { get; }

    /// <summary>Knackser im markierten Bereich (ohne Markierung: im ganzen Clip) entfernen.</summary>
    public IRelayCommand DeclickCommand { get; }

    /// <summary>Übersteuerung im markierten Bereich (ohne Markierung: im ganzen Clip) reparieren.</summary>
    public IRelayCommand DeclipCommand { get; }

    /// <summary>Rauschen im markierten Bereich (ohne Markierung: im ganzen Clip) mindern.</summary>
    public IRelayCommand DenoiseCommand { get; }

    /// <summary>„Schreibe“: alle Bearbeitungen fest in eine neue Audiodatei schreiben (nicht rückgängig zu machen).</summary>
    public IRelayCommand WriteCommand { get; }

    /// <summary>True in der Ebene „Takes“.</summary>
    public bool IsTakesLayer => _layer == AudioEditorLayer.Takes;

    /// <summary>True, wenn der Clip mehrere Takes hat (dann gibt es die Ebene „Takes“).</summary>
    public bool ShowTakesLayer => _clip?.HasSeveralTakes == true;

    /// <summary>Namen der Takes des Clips, in der Reihenfolge der Zeilen.</summary>
    public IReadOnlyList<string> TakeNames => _clip?.Takes ?? [];

    /// <summary>Take, der an einer Stelle des Clips spielt (Schläge ab Clip-Anfang).</summary>
    /// <param name="relativeBeat">Stelle im Clip.</param>
    public int PlayingTakeAt(double relativeBeat) => _clip?.Clip.Definition.Audio?.TakeIndexAt(relativeBeat) ?? 0;

    /// <summary>Stellen, an denen der spielende Take wechselt (Schläge ab Clip-Anfang, ohne den Anfang).</summary>
    public IReadOnlyList<double> CompBoundaries
        => _clip?.Clip.Definition.Audio is { IsComped: true } audio
            ? [.. audio.CompSegments.Select(segment => segment.StartBeat).Where(beat => beat > 1e-9).Order()]
            : [];

    /// <summary>„3 Takes · aus 2 Takes zusammengesetzt“.</summary>
    public string TakesText
    {
        get
        {
            if (_clip?.Clip.Definition.Audio is not { } audio)
            {
                return string.Empty;
            }

            int used = audio.IsComped ? audio.CompSegments.Select(segment => segment.TakeIndex).Distinct().Count() : 1;
            return string.Format(Culture, _localizationService[audio.IsComped ? "AudioEditor_TakesComped" : "AudioEditor_TakesSingle"], audio.Takes.Count, used);
        }
    }

    /// <summary>Läuft, bis die Wellenformen aller Takes berechnet sind (für Tests).</summary>
    public Task TakePeaksTask => _takePeaksTask;

    /// <summary>
    /// Spitzenpegel eines Takes zwischen zwei Stellen des Clips (0 … 1) – für die Wellenform in seiner Zeile.
    /// 0, solange die Wellenform noch berechnet wird.
    /// </summary>
    /// <param name="takeIndex">Take.</param>
    /// <param name="fromBeat">Von (Schläge ab Clip-Anfang).</param>
    /// <param name="toBeat">Bis.</param>
    public float TakeLevel(int takeIndex, double fromBeat, double toBeat)
    {
        if (_clip?.Clip.Definition.Audio is not { } audio || takeIndex < 0 || takeIndex >= audio.Takes.Count)
        {
            return 0f;
        }

        AudioTakeDefinition take = audio.Takes[takeIndex];
        if (!_takePaths.TryGetValue(take, out string? takePath))
        {
            // Der Pfad wird je Take einmal aufgelöst (das Zeichnen fragt je Bildpunkt).
            takePath = take.PlaybackPath(_main.ResolveAudioPath);
            _takePaths[take] = takePath;
        }

        if (!_takePeaks.TryGetValue(takePath, out float[]? peaks) || peaks.Length == 0)
        {
            return 0f;
        }

        double offset = take.FileOffsetSeconds + audio.SourceOffsetSeconds;
        double first = offset + _clip.SourceSecondsAt(fromBeat);
        double second = offset + _clip.SourceSecondsAt(toBeat);
        int from = Math.Max(0, (int)(Math.Min(first, second) * TakePeaksPerSecond));
        int to = Math.Min(peaks.Length - 1, (int)(Math.Max(first, second) * TakePeaksPerSecond));
        float level = 0f;
        for (int index = from; index <= to; index++)
        {
            level = Math.Max(level, peaks[index]);
        }

        return level;
    }

    /// <summary>Comping: Zwischen zwei Stellen spielt der Take dieser Zeile.</summary>
    /// <param name="firstBeat">Eine Grenze (Schläge ab Clip-Anfang).</param>
    /// <param name="secondBeat">Die andere Grenze.</param>
    /// <param name="takeIndex">Take.</param>
    public void CompToTake(double firstBeat, double secondBeat, int takeIndex)
    {
        _clip?.SetCompRange(firstBeat, secondBeat, takeIndex);
        RaiseTakesChanged();
    }

    /// <summary>Klick in eine Zeile: Der Abschnitt unter der Maus (zwischen zwei Wechseln) spielt diesen Take.</summary>
    /// <param name="relativeBeat">Stelle im Clip.</param>
    /// <param name="takeIndex">Take.</param>
    public void CompSectionToTake(double relativeBeat, int takeIndex)
    {
        if (_clip is null)
        {
            return;
        }

        IReadOnlyList<double> boundaries = CompBoundaries;
        double start = boundaries.LastOrDefault(beat => beat <= relativeBeat + 1e-9, 0.0);
        double end = boundaries.FirstOrDefault(beat => beat > relativeBeat + 1e-9, LengthBeats);
        _clip.SetCompRange(start, end, takeIndex);
        RaiseTakesChanged();
    }

    /// <summary>Doppelklick in eine Zeile: Der ganze Clip spielt diesen Take.</summary>
    /// <param name="takeIndex">Take.</param>
    public void UseTakeEverywhere(int takeIndex)
    {
        _clip?.UseTakeEverywhere(takeIndex);
        RaiseTakesChanged();
    }

    private void RaiseTakesChanged()
    {
        _takePaths.Clear();
        if (_layer == AudioEditorLayer.Takes && !ShowTakesLayer)
        {
            Layer = AudioEditorLayer.Clip;
        }

        OnPropertyChanged(nameof(ShowTakesLayer));
        OnPropertyChanged(nameof(TakeNames));
        OnPropertyChanged(nameof(CompBoundaries));
        OnPropertyChanged(nameof(TakesText));
        OnPropertyChanged(nameof(CanWrite));
        WriteCommand.NotifyCanExecuteChanged();
    }

    // Wellenformen aller Takes (nur in der Ebene „Takes“; im Hintergrund, je Datei einmal).
    private void RefreshTakePeaks()
    {
        if (_layer != AudioEditorLayer.Takes || _clip?.Clip.Definition.Audio is not { } audio)
        {
            return;
        }

        List<string> missing = [.. audio.Takes.Where(take => take.FilePath.Length > 0)
            .Select(take => take.PlaybackPath(_main.ResolveAudioPath))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !_takePeaks.ContainsKey(path))];
        if (missing.Count > 0)
        {
            _takePeaksTask = LoadTakePeaksAsync(missing);
        }
    }

    private async Task LoadTakePeaksAsync(List<string> paths)
    {
        foreach (string path in paths)
        {
            float[] peaks;
            try
            {
                peaks = await Task.Run(() =>
                {
                    AudioSource source = AudioSourceCache.Shared.Load(path);
                    int step = Math.Max(1, (int)(source.SampleRate / TakePeaksPerSecond));
                    float[] result = new float[(source.FrameCount / step) + 1];
                    for (int frame = 0; frame < source.FrameCount; frame++)
                    {
                        float level = Math.Max(Math.Abs(source.Left[frame]), Math.Abs(source.Right[frame]));
                        int index = frame / step;
                        if (level > result[index])
                        {
                            result[index] = level;
                        }
                    }

                    return result;
                }).ConfigureAwait(true);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                peaks = [];
            }

            _takePeaks[path] = peaks;
        }

        OnPropertyChanged(nameof(TakeNames));
    }

    /// <summary>Namen der installierten ARA-Plugins (Auswahl für einen noch nicht gebundenen Clip).</summary>
    public IReadOnlyList<string> AraPluginNames => [.. _main.AraPlugins.Select(plugin => plugin.Name)];

    /// <summary>True, wenn mindestens ein ARA-Plugin installiert ist.</summary>
    public bool HasAraPlugins => _main.AraPlugins.Count > 0;

    /// <summary>Gewähltes ARA-Plugin in <see cref="AraPluginNames"/>.</summary>
    public int SelectedAraPluginIndex
    {
        get => Math.Clamp(_selectedAraPluginIndex, 0, Math.Max(0, _main.AraPlugins.Count - 1));
        set => SetProperty(ref _selectedAraPluginIndex, Math.Max(0, value));
    }

    /// <summary>True, wenn der aktive Take des Clips an ein ARA-Plugin gebunden ist.</summary>
    public bool IsAraBound => _clip?.Clip.Definition.Audio?.ActiveTake?.Ara is not null;

    /// <summary>True, wenn der Clip noch nicht gebunden ist und es ARA-Plugins zur Auswahl gibt.</summary>
    public bool CanChooseAraPlugin => IsActive && !IsAraBound && HasAraPlugins;

    /// <summary>Statuszeile der ARA-Bearbeitung; ohne ARA ein Hinweis.</summary>
    public string AraStatusText
        => _clip is null ? string.Empty
            : IsAraBound ? _main.AraStatusText(_clip.Clip)
            : _localizationService[HasAraPlugins ? "AudioEditor_AraHint" : "AudioEditor_AraNone"];

    /// <summary>„Mit … bearbeiten“ bzw. „Editor öffnen“.</summary>
    public string AraButtonText => _localizationService[IsAraBound ? "AudioEditor_AraOpen" : "AudioEditor_AraEdit"];

    /// <summary>Clip mit dem ARA-Plugin bearbeiten: binden (falls nötig) und den Editor des Plugins öffnen.</summary>
    public IRelayCommand EditWithAraCommand { get; }

    /// <summary>Ergebnis der ARA-Bearbeitung jetzt neu rechnen (wenn eine Änderung nicht von selbst ankam).</summary>
    public IRelayCommand RefreshAraCommand { get; }

    /// <summary>
    /// Beendet das laufende Plugin des Clips (auch wenn es nicht mehr antwortet); Bearbeitung und Ergebnis bleiben,
    /// „Editor öffnen“ startet es neu.
    /// </summary>
    public IRelayCommand RestartAraCommand { get; }

    /// <summary>ARA-Bearbeitung vom Clip lösen.</summary>
    public IRelayCommand RemoveAraCommand { get; }

    /// <summary>Läuft, bis der Editor des ARA-Plugins geöffnet ist (für Tests).</summary>
    public Task<bool> AraTask { get; private set; } = Task.FromResult(false);

    private void EditWithAra()
    {
        if (_clip is null)
        {
            return;
        }

        IReadOnlyList<AF.Mixer.PluginInterop.PluginDescription> plugins = _main.AraPlugins;
        AF.Mixer.PluginInterop.PluginDescription? plugin = IsAraBound || plugins.Count == 0 ? null : plugins[SelectedAraPluginIndex];
        if (_isOpeningAra)
        {
            return;
        }

        _isOpeningAra = true;
        AraTask = OpenAraAsync(_clip.Clip, plugin);
        if (_main.IsAraEditorInDock && IsAraBound)
        {
            // Im Dock erscheint der Editor in der Ebene „Plugin“.
            RaiseAraChanged();
            Layer = AudioEditorLayer.Plugin;
        }
    }

    private async Task<bool> OpenAraAsync(ClipViewModel clip, AF.Mixer.PluginInterop.PluginDescription? plugin)
    {
        try
        {
            return await _main.OpenAraEditorAsync(clip, plugin).ConfigureAwait(true);
        }
        finally
        {
            _isOpeningAra = false;
            RaiseAraChanged();
        }
    }

    /// <summary>True in der Ebene „Plugin“ (Editor des ARA-Plugins im Dock).</summary>
    public bool IsPluginLayer => _layer == AudioEditorLayer.Plugin;

    /// <summary>True, wenn es die Ebene „Plugin“ gibt: Der Clip ist gebunden und der Editor soll im Dock erscheinen.</summary>
    public bool ShowPluginLayer => IsAraBound && _main.IsAraEditorInDock;

    /// <summary>Editor eines ARA-Plugins im Dock zeigen statt in einem eigenen Fenster (Einstellung, Voreinstellung: an).</summary>
    public bool IsAraEditorInDock
    {
        get => _main.IsAraEditorInDock;
        set
        {
            if (_main.IsAraEditorInDock != value)
            {
                // Ein offener Editor wird geschlossen; beim nächsten Öffnen erscheint er am neuen Ort.
                if (_clip is not null && IsAraEditorOpen)
                {
                    _main.CloseAraEditor(_clip.Clip);
                }

                _main.IsAraEditorInDock = value;
                OnPropertyChanged();
                RaiseAraChanged();
            }
        }
    }

    /// <summary>
    /// Das ARA-Plugin läuft in Echtzeit mit (Abspielposition im Plugin, Anspielen von Noten). Beim Umschalten wird
    /// das Plugin des Clips beendet; „Editor öffnen“ startet es in der neuen Betriebsart.
    /// </summary>
    public bool IsAraRealtime
    {
        get => _main.IsAraRealtime;
        set
        {
            if (_main.IsAraRealtime != value)
            {
                _main.IsAraRealtime = value;
                if (_clip is not null)
                {
                    _main.RestartAraSession(_clip.Clip);
                }

                OnPropertyChanged();
                RaiseAraChanged();
            }
        }
    }

    /// <summary>Fenster-Handle des offenen Plugin-Editors (0 = zu).</summary>
    public IntPtr AraEditorWindowHandle => _clip is null ? IntPtr.Zero : _main.AraEditorWindowHandle(_clip.Clip);

    /// <summary>True, wenn der Editor des Plugins offen ist.</summary>
    public bool IsAraEditorOpen => AraEditorWindowHandle != IntPtr.Zero;

    /// <summary>True, wenn an Stelle der Wellenform der Editor des Plugins gezeigt wird.</summary>
    public bool IsAraDockVisible => IsPluginLayer && _main.IsAraEditorInDock && IsAraEditorOpen;

    /// <summary>Editor des Plugins schließen (die Bearbeitung bleibt).</summary>
    public IRelayCommand CloseAraEditorCommand { get; }

    /// <summary>Bettet den offenen Plugin-Editor in ein Fenster der Oberfläche ein (ruft die Ansicht auf).</summary>
    /// <param name="parentWindow">Elternfenster.</param>
    /// <param name="width">Breite in Pixeln.</param>
    /// <param name="height">Höhe in Pixeln.</param>
    public bool EmbedAraEditor(IntPtr parentWindow, int width, int height)
        => _clip is not null && _main.EmbedAraEditor(_clip.Clip, parentWindow, width, height);

    private void RaiseAraChanged()
    {
        // Die Ebene „Plugin“ gibt es nur mit offenem (oder gerade startendem) Editor im Dock.
        if (_layer == AudioEditorLayer.Plugin && (!ShowPluginLayer || (!IsAraEditorOpen && !_isOpeningAra)))
        {
            Layer = AudioEditorLayer.Clip;
        }

        OnPropertyChanged(nameof(ShowPluginLayer));
        OnPropertyChanged(nameof(IsAraEditorInDock));
        OnPropertyChanged(nameof(AraEditorWindowHandle));
        OnPropertyChanged(nameof(IsAraEditorOpen));
        OnPropertyChanged(nameof(IsAraDockVisible));
        CloseAraEditorCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsAraBound));
        OnPropertyChanged(nameof(AraSummary));
        OnPropertyChanged(nameof(CanChooseAraPlugin));
        OnPropertyChanged(nameof(AraStatusText));
        OnPropertyChanged(nameof(AraButtonText));
        OnPropertyChanged(nameof(AraPluginNames));
        OnPropertyChanged(nameof(HasAraPlugins));
        OnPropertyChanged(nameof(CanWrite));
        EditWithAraCommand.NotifyCanExecuteChanged();
        RefreshAraCommand.NotifyCanExecuteChanged();
        RestartAraCommand.NotifyCanExecuteChanged();
        RemoveAraCommand.NotifyCanExecuteChanged();
        WriteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>True, wenn es etwas zu schreiben gibt.</summary>
    public bool CanWrite => _clip is not null && MainViewModel.CanWriteAudioClip(_clip.Clip);

    private bool CanRepair => IsActive && _clip?.Clip.Definition.Audio is { IsReversed: false, ActiveTake: not null };

    /// <summary>Setzt den Frequenzbereich der Markierung (Spektrum); gleiche Werte heben ihn auf.</summary>
    /// <param name="firstHertz">Eine Grenze.</param>
    /// <param name="secondHertz">Die andere Grenze.</param>
    public void SetFrequencySelection(double firstHertz, double secondHertz)
    {
        double low = Math.Max(0.0, Math.Min(firstHertz, secondHertz));
        double high = Math.Max(firstHertz, secondHertz);
        if (!double.IsFinite(low) || !double.IsFinite(high) || high - low < 1.0)
        {
            low = 0.0;
            high = 0.0;
        }

        if (low != _selectionLowHertz || high != _selectionHighHertz)
        {
            _selectionLowHertz = low;
            _selectionHighHertz = high;
            RaiseSelectionChanged();
        }
    }

    /// <summary>Stelle in der Datei des aktiven Takes (Sekunden) zu einer Stelle im Clip (Schläge ab Clip-Anfang).</summary>
    /// <param name="relativeBeat">Stelle im Clip.</param>
    public double FileSecondsAt(double relativeBeat)
    {
        if (_clip?.Clip.Definition.Audio is not { ActiveTake: { } take } audio)
        {
            return 0.0;
        }

        return take.FileOffsetSeconds + audio.SourceOffsetSeconds + _clip.SourceSecondsAt(relativeBeat);
    }

    private string FormatHertz(double hertz)
        => hertz >= 1000.0 ? (hertz / 1000.0).ToString("0.0", Culture) + " kHz" : hertz.ToString("0", Culture) + " Hz";

    /// <summary>Größe des Pinsels (0 … 1): von fein (ein Oberton, 20 ms) bis breit (über eine Oktave, 150 ms).</summary>
    public double BrushSize
    {
        get => _brushSize;
        set
        {
            if (double.IsFinite(value) && SetProperty(ref _brushSize, Math.Clamp(value, 0.0, 1.0)))
            {
                OnPropertyChanged(nameof(BrushSizeText));
                OnPropertyChanged(nameof(BrushOctaves));
                OnPropertyChanged(nameof(BrushSeconds));
            }
        }
    }

    /// <summary>„35 %“.</summary>
    public string BrushSizeText => (_brushSize * 100.0).ToString("0", Culture) + " %";

    /// <summary>Halbe Höhe des Pinsels in Oktaven.</summary>
    public double BrushOctaves => 0.04 + (0.56 * _brushSize * _brushSize);

    /// <summary>Halbe Breite des Pinsels in Sekunden.</summary>
    public double BrushSeconds => 0.01 + (0.065 * _brushSize);

    /// <summary>
    /// Schwächt entlang einer mit dem Pinsel gemalten Spur ab (um <see cref="AttenuateDecibels"/>).
    /// </summary>
    /// <param name="stroke">Spur: Schlag ab Clip-Anfang und Frequenz.</param>
    public void AddBrushStroke(IReadOnlyList<(double Beat, double Hertz)> stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (_clip is null || !CanRepair || stroke.Count == 0)
        {
            return;
        }

        List<(double Seconds, double Hertz)> points = [.. stroke.Select(point => (FileSecondsAt(Math.Clamp(point.Beat, 0.0, LengthBeats)), point.Hertz))];
        (int takeIndex, double shiftSeconds) = takeAt(stroke[stroke.Count / 2].Beat);
        _clip.AddBrushRepair([.. points.Select(point => (point.Seconds + shiftSeconds, point.Hertz))], BrushSeconds, BrushOctaves, _attenuateDecibels, takeIndex);
        _main.ShowStatus(_localizationService["AudioEditor_RepairDone_Attenuate"]);
        RaiseRepairsChanged();
        RefreshSpectrum();
    }

    private void AddRepair(AudioRepairKind kind)
    {
        if (_clip is null || !CanRepair)
        {
            return;
        }

        double fromBeat = HasSelection ? SelectionStartBeat : 0.0;
        double toBeat = HasSelection ? SelectionEndBeat : LengthBeats;
        bool hasBand = kind == AudioRepairKind.Attenuate && HasFrequencySelection;
        AudioClipEditorViewModel clip = _clip;
        clip.AddRepair(
            kind,
            takeRanges(fromBeat, toBeat),
            hasBand ? _selectionLowHertz : 0.0,
            hasBand ? _selectionHighHertz : 0.0,
            kind == AudioRepairKind.Attenuate ? _attenuateDecibels : kind == AudioRepairKind.Declip ? 1.0 : _repairStrength);
        _main.ShowStatus(_localizationService["AudioEditor_RepairDone_" + kind]);
        RaiseRepairsChanged();
        RefreshSpectrum();
    }

    private void Write()
    {
        if (_clip is not null && _main.WriteAudioClip(_clip.Clip))
        {
            ClearSelection();
        }
    }

    private void RaiseRepairsChanged()
    {
        OnPropertyChanged(nameof(RepairsText));
        OnPropertyChanged(nameof(CanWrite));
        WriteCommand.NotifyCanExecuteChanged();
        AttenuateCommand.NotifyCanExecuteChanged();
        DeclickCommand.NotifyCanExecuteChanged();
        DeclipCommand.NotifyCanExecuteChanged();
        DenoiseCommand.NotifyCanExecuteChanged();
    }

    // Berechnet das Spektrum der reparierten Aufnahme (nur in der Ebene „Spektrum“; im Hintergrund).
    private void RefreshSpectrum()
    {
        if (_layer != AudioEditorLayer.Spectrum || _clip?.Clip.Definition.Audio?.ActiveTake is not { FilePath.Length: > 0 } take)
        {
            return;
        }

        string path = take.PlaybackPath(_main.ResolveAudioPath);
        IReadOnlyList<AudioRepair> repairs = [.. _clip.ActiveRepairs.Select(repair => repair.Clone())];
        IReadOnlyList<CompPart> parts = compParts(withRepairs: true);
        string key = parts.Count > 0 ? CompSource.Key(parts) : path + ClipAudioRenderer.EditKey(repairs, []);
        if (key == _spectrumKey && _spectrum is not null)
        {
            return;
        }

        int request = ++_spectrumRequest;
        IsAnalyzingSpectrum = true;
        _spectrumTask = AnalyzeSpectrumAsync(path, parts, repairs, key, request);
    }

    private async Task AnalyzeSpectrumAsync(string path, IReadOnlyList<CompPart> parts, IReadOnlyList<AudioRepair> repairs, string key, int request)
    {
        Spectrogram? computed;
        try
        {
            computed = await Task.Run(() => Spectrogram.Compute(parts.Count > 0 ? CompSource.Compose(path, parts) : AudioRepairProcessor.Apply(AudioSourceCache.Shared.Load(path), repairs))).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            computed = null;
        }

        if (request == _spectrumRequest)
        {
            _spectrum = computed;
            _spectrumKey = computed is null ? string.Empty : key;
            IsAnalyzingSpectrum = false;
            OnPropertyChanged(nameof(Spectrum));
        }
    }

    // Take, der an einer Stelle spielt, und der Versatz von der Zeit des aktiven Takes zu seiner Datei.
    private (int TakeIndex, double ShiftSeconds) takeAt(double relativeBeat)
    {
        if (_clip?.Clip.Definition.Audio is not { ActiveTake: { } active } audio)
        {
            return (0, 0.0);
        }

        int takeIndex = audio.TakeIndexAt(relativeBeat);
        return takeIndex >= 0 && takeIndex < audio.Takes.Count
            ? (takeIndex, audio.Takes[takeIndex].FileOffsetSeconds - active.FileOffsetSeconds)
            : (audio.ActiveTakeIndex, 0.0);
    }

    // Zerlegt einen Bereich des Clips an den Grenzen des Comps: je Stück der Take und die Stelle in seiner Datei.
    private List<(int TakeIndex, double StartSeconds, double EndSeconds)> takeRanges(double fromBeat, double toBeat)
    {
        List<double> edges = [fromBeat];
        if (_clip?.Clip.Definition.Audio is { IsComped: true } audio)
        {
            edges.AddRange(audio.CompSegments.Select(segment => segment.StartBeat).Where(beat => beat > fromBeat + 1e-6 && beat < toBeat - 1e-6).Order());
        }

        edges.Add(toBeat);
        List<(int TakeIndex, double StartSeconds, double EndSeconds)> ranges = [];
        for (int index = 0; index + 1 < edges.Count; index++)
        {
            (int takeIndex, double shiftSeconds) = takeAt((edges[index] + edges[index + 1]) / 2.0);
            ranges.Add((takeIndex, FileSecondsAt(edges[index]) + shiftSeconds, FileSecondsAt(edges[index + 1]) + shiftSeconds));
        }

        return ranges;
    }

    // Bereiche des Comps für die Analyse; leer, wenn nur ein Take spielt.
    private List<CompPart> compParts(bool withRepairs)
    {
        if (_clip?.Clip.Definition.Audio is not { IsComped: true, IsReversed: false, ActiveTake: { } active } audio)
        {
            return [];
        }

        List<CompPart> parts = [];
        foreach ((int takeIndex, double startSeconds, double endSeconds) in takeRanges(0.0, LengthBeats))
        {
            AudioTakeDefinition take = audio.Takes[takeIndex];
            double shiftSeconds = take.FileOffsetSeconds - active.FileOffsetSeconds;
            IReadOnlyList<AudioRepair> repairs = withRepairs ? [.. audio.Repairs.Where(repair => repair.TakeIndex == takeIndex).Select(repair => repair.Clone())] : [];
            if (take.FilePath.Length > 0 && endSeconds > startSeconds)
            {
                parts.Add(new CompPart(take.PlaybackPath(_main.ResolveAudioPath), startSeconds - shiftSeconds, endSeconds - shiftSeconds, shiftSeconds, repairs));
            }
        }

        return parts;
    }

    private void setNoteShift(AudioPitchNote note, double shiftSemitones)
    {
        (int takeIndex, double shiftSeconds) = takeAt((note.StartBeat + note.EndBeat) / 2.0);
        _clip!.SetPitchShift(note.StartSeconds + shiftSeconds, note.EndSeconds + shiftSeconds, shiftSemitones, takeIndex);
    }

    /// <summary>True, solange die Aufnahme nach Tönen durchsucht wird.</summary>
    public bool IsAnalyzingPitch
    {
        get => _isAnalyzingPitch;
        private set => SetProperty(ref _isAnalyzingPitch, value);
    }

    /// <summary>Läuft, bis die Töne des gewählten Clips gefunden sind (für Tests).</summary>
    public Task PitchTask => _pitchTask;

    /// <summary>Erkannte Töne im Clip (einstimmig), mit ihrer Korrektur.</summary>
    public IReadOnlyList<AudioPitchNote> PitchNotes
    {
        get
        {
            if (_clip?.Clip.Definition.Audio is not { ActiveTake: { } take } audio || audio.IsReversed)
            {
                return [];
            }

            double length = LengthBeats;
            double offsetSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds;
            List<AudioPitchNote> notes = [];
            foreach (DetectedNote detected in _detectedNotes)
            {
                double start = _clip.BeatOfSourceSeconds(detected.StartSeconds - offsetSeconds);
                double end = _clip.BeatOfSourceSeconds(detected.EndSeconds - offsetSeconds);
                if (end > 1e-6 && start < length - 1e-6)
                {
                    double visibleStart = Math.Max(0.0, start);
                    double visibleEnd = Math.Min(length, end);
                    (int takeIndex, double shiftSeconds) = takeAt((visibleStart + visibleEnd) / 2.0);
                    notes.Add(new AudioPitchNote(notes.Count, visibleStart, visibleEnd, detected.Pitch, _clip.PitchShiftOf(detected.StartSeconds + shiftSeconds, takeIndex), detected.StartSeconds, detected.EndSeconds));
                }
            }

            return notes;
        }
    }

    /// <summary>„9 Töne · 2 korrigiert · A-Moll“.</summary>
    public string PitchText
    {
        get
        {
            IReadOnlyList<AudioPitchNote> notes = PitchNotes;
            return string.Format(Culture, _localizationService["AudioEditor_PitchText"], notes.Count, notes.Count(note => Math.Abs(note.ShiftSemitones) >= 1e-4), _main.KeyText);
        }
    }

    /// <summary>
    /// Der feine Verlauf der Tonhöhe innerhalb eines Tons (Vibrato, Anschleifen): Punkte aus Schlag ab Clip-Anfang und
    /// Tonhöhe (mit der Korrektur des Tons), höchstens etwa 60 Stück.
    /// </summary>
    /// <param name="note">Ton aus <see cref="PitchNotes"/>.</param>
    public IReadOnlyList<(double Beat, double Pitch)> PitchCurveOf(AudioPitchNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (_clip?.Clip.Definition.Audio is not { ActiveTake: { } take } audio || _pitchTrack.Length == 0)
        {
            return [];
        }

        double offsetSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds;
        int first = Math.Max(0, (int)Math.Ceiling(note.StartSeconds / PitchDetector.HopSeconds));
        int last = Math.Min(_pitchTrack.Length - 1, (int)Math.Floor(note.EndSeconds / PitchDetector.HopSeconds));
        int step = Math.Max(1, (last - first + 1) / 60);
        List<(double Beat, double Pitch)> points = [];
        for (int frame = first; frame <= last; frame += step)
        {
            double pitch = _pitchTrack[frame];
            // Ausreißer (Oktavsprünge der Erkennung) gehören nicht zum Verlauf.
            if (double.IsNaN(pitch) || Math.Abs(pitch - note.OriginalPitch) > 2.0)
            {
                continue;
            }

            double beat = _clip.BeatOfSourceSeconds((frame * PitchDetector.HopSeconds) - offsetSeconds);
            if (beat >= note.StartBeat - 1e-6 && beat <= note.EndBeat + 1e-6)
            {
                points.Add((beat, pitch + note.ShiftSemitones));
            }
        }

        return points;
    }

    /// <summary>
    /// „Im Takt“: sucht die Anschläge der Aufnahme und zieht sie in einem Schritt auf das Sechzehntel-Raster des
    /// Stücks – ohne dass man die Ebene „Timing“ kennen muss.
    /// </summary>
    public IRelayCommand InTimeCommand { get; }

    /// <summary>Läuft, bis „Im Takt“ fertig ist (für Tests).</summary>
    public Task InTimeTask => _inTimeTask;

    private async Task PutInTimeAsync()
    {
        if (_clip is null)
        {
            return;
        }

        AudioClipEditorViewModel clip = _clip;
        Layer = AudioEditorLayer.Timing;
        await _transientsTask.ConfigureAwait(true);
        if (!ReferenceEquals(_clip, clip) && _clip?.Clip != clip.Clip)
        {
            return;
        }

        if (TransientBeats.Count == 0)
        {
            _main.ShowStatus(_localizationService["AudioEditor_InTimeNothing"]);
            return;
        }

        QuantizeGridIndex = Math.Max(0, QuantizeGrids.ToList().IndexOf(0.25));
        QuantizeStrength = 1.0;
        Quantize();
    }

    /// <summary>Alle Töne auf den nächsten Ton der Tonart des Projekts ziehen.</summary>
    public IRelayCommand SnapAllToKeyCommand { get; }

    /// <summary>Aus den Tönen einen MIDI-Clip auf einer neuen Instrument-Spur machen.</summary>
    public IRelayCommand NotesToMidiCommand { get; }

    /// <summary>Nächster Ton der Tonart zu einer Tonhöhe (Dur oder natürliches Moll).</summary>
    /// <param name="pitch">Tonhöhe als MIDI-Notennummer mit Nachkommastellen.</param>
    /// <param name="keyRootPitchClass">Grundton 0 (C) … 11 (H).</param>
    /// <param name="isMinor">True für Moll.</param>
    public static double SnapPitchToKey(double pitch, int keyRootPitchClass, bool isMinor)
    {
        int[] steps = isMinor ? [0, 2, 3, 5, 7, 8, 10] : [0, 2, 4, 5, 7, 9, 11];
        double best = Math.Round(pitch);
        double bestDistance = double.MaxValue;
        for (int candidate = (int)Math.Floor(pitch) - 2; candidate <= (int)Math.Ceiling(pitch) + 2; candidate++)
        {
            int degree = (((candidate - keyRootPitchClass) % 12) + 12) % 12;
            double distance = Math.Abs(candidate - pitch);
            if (Array.IndexOf(steps, degree) >= 0 && distance < bestDistance - 1e-9)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Verschiebt einen Ton auf eine Korrektur (Halbtöne gegenüber dem Original; 0 = Original).</summary>
    /// <param name="index">Platz in <see cref="PitchNotes"/>.</param>
    /// <param name="shiftSemitones">Korrektur.</param>
    public void ShiftNote(int index, double shiftSemitones)
    {
        IReadOnlyList<AudioPitchNote> notes = PitchNotes;
        if (_clip is null || index < 0 || index >= notes.Count)
        {
            return;
        }

        setNoteShift(notes[index], shiftSemitones);
        RaisePitchChanged();
    }

    /// <summary>Zieht einen Ton auf den nächsten Ton der Tonart des Projekts.</summary>
    /// <param name="index">Platz in <see cref="PitchNotes"/>.</param>
    public void SnapNoteToKey(int index)
    {
        IReadOnlyList<AudioPitchNote> notes = PitchNotes;
        if (index >= 0 && index < notes.Count)
        {
            ShiftNote(index, SnapPitchToKey(notes[index].OriginalPitch, _main.Project.KeyRootPitchClass, _main.Project.KeyIsMinor) - notes[index].OriginalPitch);
        }
    }

    /// <summary>Raster zum Quantisieren in Schlägen: Viertel, Achtel, Sechzehntel, Zweiunddreißigstel.</summary>
    public static IReadOnlyList<double> QuantizeGrids { get; } = [1.0, 0.5, 0.25, 0.125];

    /// <summary>Namen der Raster („1/4“ …).</summary>
    public static IReadOnlyList<string> QuantizeGridNames { get; } = ["1/4", "1/8", "1/16", "1/32"];

    /// <summary>Gewähltes Raster zum Quantisieren (Platz in <see cref="QuantizeGrids"/>).</summary>
    public int QuantizeGridIndex
    {
        get => _quantizeGridIndex;
        set => SetProperty(ref _quantizeGridIndex, Math.Clamp(value, 0, QuantizeGrids.Count - 1));
    }

    /// <summary>Stärke des Quantisierens: 0 = nichts, 1 = genau aufs Raster.</summary>
    public double QuantizeStrength
    {
        get => _quantizeStrength;
        set
        {
            if (SetProperty(ref _quantizeStrength, Math.Clamp(double.IsFinite(value) ? value : 1.0, 0.0, 1.0)))
            {
                OnPropertyChanged(nameof(QuantizeStrengthText));
            }
        }
    }

    /// <summary>„80 %“.</summary>
    public string QuantizeStrengthText => Math.Round(_quantizeStrength * 100.0).ToString("0", Culture) + " %";

    /// <summary>Empfindlichkeit der Anschlagerkennung: 0 = nur deutliche, 1 = auch leise.</summary>
    public double Sensitivity
    {
        get => _sensitivity;
        set
        {
            if (SetProperty(ref _sensitivity, Math.Clamp(double.IsFinite(value) ? value : 0.6, 0.0, 1.0)))
            {
                OnPropertyChanged(nameof(SensitivityText));
                RefreshTransients();
            }
        }
    }

    /// <summary>„60 %“.</summary>
    public string SensitivityText => Math.Round(_sensitivity * 100.0).ToString("0", Culture) + " %";

    /// <summary>True, solange die Aufnahme nach Anschlägen durchsucht wird.</summary>
    public bool IsAnalyzing
    {
        get => _isAnalyzing;
        private set => SetProperty(ref _isAnalyzing, value);
    }

    /// <summary>Läuft, bis die Anschläge des gewählten Clips gefunden sind (für Tests).</summary>
    public Task TransientsTask => _transientsTask;

    /// <summary>
    /// Erkannte Anschläge im Clip, in Schlägen ab Clip-Anfang. Sie gehören zum Audio: Wird es gedehnt (Warp-Marker),
    /// wandern sie mit.
    /// </summary>
    public IReadOnlyList<double> TransientBeats
    {
        get
        {
            if (_clip?.Clip.Definition.Audio is not { ActiveTake: { } take } audio || audio.IsReversed)
            {
                return [];
            }

            double length = LengthBeats;
            List<double> beats = [];
            foreach (double fileSeconds in _transientFileSeconds)
            {
                double beat = _clip.BeatOfSourceSeconds(fileSeconds - take.FileOffsetSeconds - audio.SourceOffsetSeconds);
                if (beat > 1e-6 && beat < length - 1e-6)
                {
                    beats.Add(beat);
                }
            }

            return beats;
        }
    }

    /// <summary>„12 Anschläge · 4 Marker“.</summary>
    public string TimingText => _clip is null
        ? string.Empty
        : string.Format(Culture, _localizationService["AudioEditor_TimingText"], TransientBeats.Count, _clip.WarpMarkers.Count);

    /// <summary>Anschläge auf das Raster ziehen (mit <see cref="QuantizeStrength"/>): setzt je Anschlag einen Warp-Marker.</summary>
    public IRelayCommand QuantizeCommand { get; }

    /// <summary>Clip an jedem Anschlag teilen.</summary>
    public IRelayCommand SplitAtTransientsCommand { get; }

    /// <summary>Anschlag, der einer Stelle am nächsten liegt (Schläge ab Clip-Anfang), oder null, wenn keiner in Reichweite ist.</summary>
    /// <param name="relativeBeat">Stelle.</param>
    /// <param name="toleranceBeats">Reichweite.</param>
    public double? NearestTransient(double relativeBeat, double toleranceBeats)
    {
        double? nearest = null;
        foreach (double beat in TransientBeats)
        {
            if (Math.Abs(beat - relativeBeat) <= toleranceBeats && (nearest is null || Math.Abs(beat - relativeBeat) < Math.Abs(nearest.Value - relativeBeat)))
            {
                nearest = beat;
            }
        }

        return nearest;
    }

    private CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Markiert einen Bereich (Schläge ab Clip-Anfang; die Reihenfolge ist egal, außerhalb wird begrenzt).</summary>
    /// <param name="fromBeat">Eine Seite.</param>
    /// <param name="toBeat">Andere Seite.</param>
    public void SetSelection(double fromBeat, double toBeat)
    {
        if (!IsActive || !double.IsFinite(fromBeat) || !double.IsFinite(toBeat))
        {
            return;
        }

        double start = Math.Clamp(Math.Min(fromBeat, toBeat), 0.0, LengthBeats);
        double end = Math.Clamp(Math.Max(fromBeat, toBeat), 0.0, LengthBeats);
        if (Math.Abs(start - _selectionStartBeat) < 1e-9 && Math.Abs(end - _selectionEndBeat) < 1e-9)
        {
            return;
        }

        _selectionStartBeat = start;
        _selectionEndBeat = end;
        RaiseSelectionChanged();
    }

    /// <summary>Raster in Schlägen, passend zum Maßstab (wie im Arrangement).</summary>
    public double SnapBeats => Editing.EditGrid.ArrangementSnapBeats(_pixelsPerBeat, BeatsPerBar);

    /// <summary>
    /// Rastet eine Stelle (Schläge ab Clip-Anfang) auf das Raster des Projekts ein – die Rasterlinien liegen auf den
    /// Takten des Stücks, auch wenn der Clip nicht auf einem Schlag beginnt.
    /// </summary>
    /// <param name="relativeBeat">Stelle im Clip.</param>
    /// <param name="isFree">True: nicht einrasten (Alt gedrückt).</param>
    public double Snap(double relativeBeat, bool isFree = false)
    {
        double snap = SnapBeats;
        if (isFree || snap <= 0.0 || !double.IsFinite(relativeBeat))
        {
            return Math.Clamp(double.IsFinite(relativeBeat) ? relativeBeat : 0.0, 0.0, LengthBeats);
        }

        double absolute = Math.Round((ClipStartBeat + relativeBeat) / snap) * snap;
        return Math.Clamp(absolute - ClipStartBeat, 0.0, LengthBeats);
    }

    /// <summary>
    /// Verstärkung durch die Blenden an einer Stelle (Schläge ab Clip-Anfang): 0 = still, 1 = voll. Für das Bild der
    /// Wellenform, die unter den Blenden schmaler wird.
    /// </summary>
    /// <param name="relativeBeat">Stelle im Clip.</param>
    public double FadeGainAt(double relativeBeat)
    {
        if (_clip?.Clip.Definition.Audio is not { } audio)
        {
            return 1.0;
        }

        double gain = 1.0;
        if (audio.FadeInBeats > 0.0 && relativeBeat < audio.FadeInBeats)
        {
            gain *= AF.Mixer.Model.ClipCrossfades.Gain(relativeBeat / audio.FadeInBeats, audio.FadeInCurve);
        }

        double fromEnd = LengthBeats - relativeBeat;
        if (audio.FadeOutBeats > 0.0 && fromEnd < audio.FadeOutBeats)
        {
            gain *= AF.Mixer.Model.ClipCrossfades.Gain(fromEnd / audio.FadeOutBeats, audio.FadeOutCurve);
        }

        return Math.Clamp(gain, 0.0, 1.0);
    }

    /// <summary>Hebt die Markierung auf.</summary>
    public void ClearSelection()
    {
        if (_selectionStartBeat == 0.0 && _selectionEndBeat == 0.0)
        {
            return;
        }

        _selectionStartBeat = 0.0;
        _selectionEndBeat = 0.0;
        _selectionLowHertz = 0.0;
        _selectionHighHertz = 0.0;
        RaiseSelectionChanged();
    }

    /// <summary>Setzt die Abspielposition (Schläge ab Clip-Anfang).</summary>
    /// <param name="relativeBeat">Stelle im Clip.</param>
    public void Seek(double relativeBeat)
    {
        if (IsActive && double.IsFinite(relativeBeat) && _main.Arrangement.SeekCommand.CanExecute(ClipStartBeat + relativeBeat))
        {
            _main.Arrangement.SeekCommand.Execute(ClipStartBeat + Math.Clamp(relativeBeat, 0.0, LengthBeats));
        }
    }

    /// <summary>Teilt den Clip (Schläge ab Clip-Anfang). Der vordere Teil bleibt gewählt.</summary>
    /// <param name="relativeBeat">Schnittstelle.</param>
    /// <returns>True, wenn geteilt wurde.</returns>
    public bool SplitAt(double relativeBeat)
    {
        if (_clip is null || !double.IsFinite(relativeBeat))
        {
            return false;
        }

        ClipViewModel clip = _clip.Clip;
        if (clip.Track.SplitClip(clip, clip.StartBeat + relativeBeat) is null)
        {
            _main.ShowStatus(_localizationService["Status_SplitHint"]);
            return false;
        }

        _main.ShowStatus(_localizationService["Status_ClipSplit"]);
        Reattach(clip);
        return true;
    }

    /// <summary>Vergrößert oder verkleinert um eine Stelle der Arbeitsfläche (bleibt unter der Maus stehen).</summary>
    /// <param name="anchorPixelX">Stelle in Pixeln ab linkem Rand.</param>
    /// <param name="factor">Faktor (&gt; 1 vergrößert).</param>
    public void ZoomAround(double anchorPixelX, double factor)
    {
        if (!double.IsFinite(anchorPixelX) || !double.IsFinite(factor) || factor <= 0.0)
        {
            return;
        }

        double anchorBeat = _horizontalOffsetBeats + (anchorPixelX / _pixelsPerBeat);
        // Weiter als „ganzer Clip“ lässt sich nicht herauszoomen.
        double fit = LengthBeats > 0.0 ? _viewportWidthPixels / LengthBeats : MinimumPixelsPerBeat;
        PixelsPerBeat = Math.Max(Math.Min(fit, MaximumPixelsPerBeat), _pixelsPerBeat * factor);
        HorizontalOffsetBeats = anchorBeat - (anchorPixelX / _pixelsPerBeat);
        OnPropertyChanged(nameof(VisibleBeats));
    }

    /// <summary>Zeigt den ganzen Clip.</summary>
    public void ZoomToFit()
    {
        if (LengthBeats <= 0.0)
        {
            return;
        }

        PixelsPerBeat = _viewportWidthPixels / LengthBeats;
        HorizontalOffsetBeats = 0.0;
        OnPropertyChanged(nameof(VisibleBeats));
    }

    /// <summary>Übernimmt den gewählten Audio-Clip (oder keinen). Ein anderer Clip beginnt mit ganzem Bild und ohne Markierung.</summary>
    internal void Attach(AudioClipEditorViewModel? clip)
    {
        bool isSameClip = clip is not null && _clip is not null && ReferenceEquals(clip.Clip, _clip.Clip);
        bool wasActive = IsActive;
        _clip = clip;
        if (!isSameClip)
        {
            _selectionStartBeat = 0.0;
            _selectionEndBeat = 0.0;
            if (clip is not null)
            {
                _pixelsPerBeat = Math.Clamp(_viewportWidthPixels / Math.Max(ClipViewModel.MinimumLengthBeats, clip.Clip.LengthBeats), MinimumPixelsPerBeat, MaximumPixelsPerBeat);
                _horizontalOffsetBeats = 0.0;
            }
        }
        else
        {
            // Derselbe Clip, vielleicht kürzer (geteilt): Auswahl und Ausschnitt bleiben, soweit sie noch passen.
            _selectionEndBeat = Math.Min(_selectionEndBeat, LengthBeats);
            _selectionStartBeat = Math.Min(_selectionStartBeat, _selectionEndBeat);
            _horizontalOffsetBeats = Math.Clamp(_horizontalOffsetBeats, 0.0, Math.Max(0.0, LengthBeats - VisibleBeats));
        }

        OnPropertyChanged(nameof(Clip));
        if (wasActive != IsActive)
        {
            OnPropertyChanged(nameof(IsActive));
        }

        OnPropertyChanged(nameof(LengthBeats));
        OnPropertyChanged(nameof(ClipStartBeat));
        OnPropertyChanged(nameof(BeatsPerBar));
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(PlaybackSummary));
        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(LengthText));
        OnPropertyChanged(nameof(PixelsPerBeat));
        OnPropertyChanged(nameof(HorizontalOffsetBeats));
        OnPropertyChanged(nameof(VisibleBeats));
        OnPropertyChanged(nameof(PlayheadBeat));
        OnPropertyChanged(nameof(ListenAlone));
        RaiseSelectionChanged();
        SplitAtPlayheadCommand.NotifyCanExecuteChanged();
        LoopSelectionCommand.NotifyCanExecuteChanged();
        if (!isSameClip)
        {
            _transientFileSeconds = [];
            _detectedNotes = [];
            _pitchTrack = [];
            _spectrum = null;
            _spectrumKey = string.Empty;
            OnPropertyChanged(nameof(Spectrum));
        }

        if (clip is not null && !ReferenceEquals(clip, _watchedClip))
        {
            // Marker ändern sich: die Anschläge wandern mit dem Audio.
            _watchedClip = clip;
            clip.PropertyChanged += (_, arguments) =>
            {
                if (arguments.PropertyName == nameof(AudioClipEditorViewModel.WarpMarkers) && ReferenceEquals(_clip, clip))
                {
                    RaiseTransientsChanged();
                    RaisePitchChanged();
                }
                else if (arguments.PropertyName == nameof(AudioClipEditorViewModel.HasPitchEdits) && ReferenceEquals(_clip, clip))
                {
                    RaisePitchChanged();
                    RaiseRepairsChanged();
                }
                else if (arguments.PropertyName == nameof(AudioClipEditorViewModel.RepairCount) && ReferenceEquals(_clip, clip))
                {
                    RaiseRepairsChanged();
                    RefreshSpectrum();
                }
                else if (ReferenceEquals(_clip, clip))
                {
                    OnPropertyChanged(nameof(PlaybackSummary));
                    OnPropertyChanged(nameof(LevelText));
                    OnPropertyChanged(nameof(CanWrite));
                    WriteCommand.NotifyCanExecuteChanged();
                }
            };
        }

        RaiseTransientsChanged();
        RefreshTransients();
        RaisePitchChanged();
        RefreshPitch();
        RaiseRepairsChanged();
        RefreshSpectrum();
        RaiseAraChanged();
        RaiseTakesChanged();
        RefreshTakePeaks();
    }

    // Sucht die Töne des gewählten Clips (nur in der Ebene „Tonhöhe“; im Hintergrund, je Datei einmal).
    private void RefreshPitch()
    {
        if (_layer != AudioEditorLayer.Pitch || _clip?.Clip.Definition.Audio?.ActiveTake is not { FilePath.Length: > 0 } take)
        {
            return;
        }

        string path = take.PlaybackPath(_main.ResolveAudioPath);
        IReadOnlyList<CompPart> parts = compParts(withRepairs: false);
        string key = parts.Count > 0 ? CompSource.Key(parts) : path;
        int request = ++_pitchRequest;
        if (_pitchCache.TryGetValue(key, out (IReadOnlyList<DetectedNote> Notes, double[] Track) known))
        {
            _detectedNotes = known.Notes;
            _pitchTrack = known.Track;
            RaisePitchChanged();
            return;
        }

        IsAnalyzingPitch = true;
        _pitchTask = AnalyzePitchAsync(path, parts, key, request);
    }

    private async Task AnalyzePitchAsync(string path, IReadOnlyList<CompPart> parts, string key, int request)
    {
        IReadOnlyList<DetectedNote> found;
        double[] track;
        try
        {
            (found, track) = await Task.Run(() =>
            {
                double[] pitches = PitchDetector.Track(parts.Count > 0 ? CompSource.Compose(path, parts) : AudioSourceCache.Shared.Load(path));
                return (PitchDetector.Segment(pitches), pitches);
            }).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            found = [];
            track = [];
        }

        _pitchCache[key] = (found, track);
        if (request == _pitchRequest)
        {
            _detectedNotes = found;
            _pitchTrack = track;
            IsAnalyzingPitch = false;
            RaisePitchChanged();
        }
    }

    private void RaisePitchChanged()
    {
        OnPropertyChanged(nameof(PitchNotes));
        OnPropertyChanged(nameof(PitchText));
        SnapAllToKeyCommand.NotifyCanExecuteChanged();
        NotesToMidiCommand.NotifyCanExecuteChanged();
    }

    private void SnapAllToKey()
    {
        if (_clip is null)
        {
            return;
        }

        // Ein Rückgängig-Schritt für alle Töne.
        _clip.BeginChangeCommand.Execute(null);
        foreach (AudioPitchNote note in PitchNotes)
        {
            setNoteShift(note, SnapPitchToKey(note.OriginalPitch, _main.Project.KeyRootPitchClass, _main.Project.KeyIsMinor) - note.OriginalPitch);
        }

        _clip.EndChangeCommand.Execute(null);
        RaisePitchChanged();
    }

    private void NotesToMidi()
    {
        if (_clip is null)
        {
            return;
        }

        IReadOnlyList<AudioPitchNote> detected = PitchNotes;
        List<AF.Mixer.Model.NoteDefinition> notes = [.. detected.Select(note => new AF.Mixer.Model.NoteDefinition
        {
            StartBeat = note.StartBeat,
            LengthBeats = Math.Max(0.0625, note.EndBeat - note.StartBeat),
            NoteNumber = Math.Clamp((int)Math.Round(note.Pitch), 0, 127),
            Velocity = 0.8,
        })];
        if (notes.Count == 0)
        {
            return;
        }

        string name = _clip.Clip.Name + " (MIDI)";
        AF.Mixer.Model.InstrumentKind kind = AF.Mixer.Model.InstrumentKind.Keys;
        Loops.GeneratedLoopDefinition loop = new(
            "audio-notes-" + Guid.NewGuid().ToString("N"),
            new AF.Mixer.Dsp.Instruments.LocalizedName(name, name),
            Loops.LoopCategory.User,
            kind,
            AF.Mixer.Engine.Playback.InstrumentCatalog.Info(kind).DefaultPresetIdentifier,
            Math.Max(1, (int)Math.Ceiling((LengthBeats - 1e-6) / 4.0)),
            (_, _) => [.. notes.Select(note => note.Clone())],
            Loops.LoopGenre.Pop);
        ClipViewModel audioClip = _clip.Clip;
        if (_main.InsertMidiLoop(null, loop, name, audioClip.StartBeat) is not null)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["AudioEditor_NotesToMidiDone"], notes.Count));
            // Der Audio-Clip bleibt gewählt und im Editor.
            _main.Arrangement.SelectClip(audioClip);
        }
    }

    // Sucht die Anschläge des gewählten Clips (nur in der Ebene „Timing“; im Hintergrund, je Datei und Empfindlichkeit einmal).
    private void RefreshTransients()
    {
        if (_layer != AudioEditorLayer.Timing || _clip?.Clip.Definition.Audio?.ActiveTake is not { FilePath.Length: > 0 } take)
        {
            return;
        }

        string path = take.PlaybackPath(_main.ResolveAudioPath);
        IReadOnlyList<CompPart> parts = compParts(withRepairs: false);
        (string Path, int Sensitivity) key = (parts.Count > 0 ? CompSource.Key(parts) : path, (int)Math.Round(_sensitivity * 100.0));
        int request = ++_transientRequest;
        if (_transientCache.TryGetValue(key, out IReadOnlyList<double>? known))
        {
            _transientFileSeconds = known;
            RaiseTransientsChanged();
            return;
        }

        double sensitivity = _sensitivity;
        IsAnalyzing = true;
        _transientsTask = AnalyzeAsync(path, parts, key, sensitivity, request);
    }

    private async Task AnalyzeAsync(string path, IReadOnlyList<CompPart> parts, (string Path, int Sensitivity) key, double sensitivity, int request)
    {
        IReadOnlyList<double> found;
        try
        {
            found = await Task.Run(() => TransientDetector.Detect(parts.Count > 0 ? CompSource.Compose(path, parts) : AudioSourceCache.Shared.Load(path), sensitivity)).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            found = [];
        }

        _transientCache[key] = found;
        if (request == _transientRequest)
        {
            _transientFileSeconds = found;
            IsAnalyzing = false;
            RaiseTransientsChanged();
        }
    }

    private void RaiseTransientsChanged()
    {
        OnPropertyChanged(nameof(TransientBeats));
        OnPropertyChanged(nameof(TimingText));
        QuantizeCommand.NotifyCanExecuteChanged();
        SplitAtTransientsCommand.NotifyCanExecuteChanged();
    }

    private void Quantize()
    {
        if (_clip?.Clip.Definition.Audio is not { ActiveTake: { } take } audio)
        {
            return;
        }

        double grid = QuantizeGrids[_quantizeGridIndex];
        double start = ClipStartBeat;
        List<(double SourceSeconds, double Beat)> markers = [];
        foreach (double fileSeconds in _transientFileSeconds)
        {
            double sourceSeconds = fileSeconds - take.FileOffsetSeconds - audio.SourceOffsetSeconds;
            double beat = _clip.BeatOfSourceSeconds(sourceSeconds);
            if (sourceSeconds <= 1e-4 || beat <= 0.0 || beat >= LengthBeats)
            {
                continue;
            }

            // Das Raster liegt auf den Schlägen des Stücks, nicht des Clips.
            double snapped = (Math.Round((start + beat) / grid) * grid) - start;
            markers.Add((sourceSeconds, beat + ((snapped - beat) * _quantizeStrength)));
        }

        _clip.SetWarpMarkers(markers);
        _main.ShowStatus(string.Format(Culture, _localizationService["AudioEditor_Quantized"], _clip.WarpMarkers.Count));
    }

    private void SplitAtTransients()
    {
        if (_clip is null)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        TrackViewModel track = clip.Track;
        double start = clip.StartBeat;
        int count = 0;
        // Von hinten nach vorn: so bleibt „clip“ der vorderste Teil und die Stellen davor stimmen weiter.
        foreach (double beat in TransientBeats.OrderByDescending(beat => beat))
        {
            if (track.SplitClip(clip, start + beat) is not null)
            {
                count++;
            }
        }

        _main.Arrangement.SelectClip(clip);
        _main.ShowStatus(string.Format(Culture, _localizationService["AudioEditor_SplitCount"], count + 1));
    }

    // Nach einem Schnitt: denselben Clip wieder wählen (die Auswahl im Arrangement erzeugt die Werte neu).
    private void Reattach(ClipViewModel clip)
    {
        _main.Arrangement.SelectClip(clip);
        if (_clip is not null && ReferenceEquals(_clip.Clip, clip))
        {
            Attach(_clip);
        }
    }

    private void CutSelection()
    {
        if (_clip is null || !HasSelection)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        TrackViewModel track = clip.Track;
        double start = clip.StartBeat + _selectionStartBeat;
        double end = clip.StartBeat + _selectionEndBeat;
        bool reachesEnd = _selectionEndBeat >= clip.LengthBeats - ClipViewModel.MinimumLengthBeats;
        bool reachesStart = _selectionStartBeat <= ClipViewModel.MinimumLengthBeats;
        if (reachesStart && reachesEnd)
        {
            _main.ShowStatus(_localizationService["AudioEditor_CutWholeHint"]);
            return;
        }

        // Erst hinten teilen, dann vorn: so bleibt „clip“ der vordere Teil.
        ClipViewModel? back = reachesEnd ? null : track.SplitClip(clip, end);
        ClipViewModel? middle = reachesStart ? clip : track.SplitClip(clip, start);
        if (middle is null)
        {
            _main.ShowStatus(_localizationService["Status_SplitHint"]);
            return;
        }

        track.DeleteClip(middle);
        ClearSelection();
        _main.Arrangement.SelectClip(reachesStart ? back! : clip);
        _main.ShowStatus(_localizationService["AudioEditor_CutDone"]);
    }

    private void CropToSelection()
    {
        if (_clip is null || !HasSelection)
        {
            return;
        }

        ClipViewModel clip = _clip.Clip;
        TrackViewModel track = clip.Track;
        double start = clip.StartBeat + _selectionStartBeat;
        double end = clip.StartBeat + _selectionEndBeat;
        if (track.SplitClip(clip, end) is { } back)
        {
            track.DeleteClip(back);
        }

        ClipViewModel kept = clip;
        if (track.SplitClip(clip, start) is { } middle)
        {
            track.DeleteClip(clip);
            kept = middle;
        }

        ClearSelection();
        _main.Arrangement.SelectClip(kept);
        _main.ShowStatus(_localizationService["AudioEditor_CropDone"]);
    }

    private void OffsetSelection(double deltaDecibels)
    {
        if (_clip is not null && HasSelection)
        {
            _clip.OffsetGainRange(_selectionStartBeat, _selectionEndBeat, deltaDecibels);
            Layer = AudioEditorLayer.Level;
        }
    }

    private void LoopSelection()
    {
        if (_clip is null)
        {
            return;
        }

        double start = ClipStartBeat + (HasSelection ? _selectionStartBeat : 0.0);
        double end = ClipStartBeat + (HasSelection ? _selectionEndBeat : LengthBeats);
        LoopRange range = new(start, end);
        if (_main.Arrangement.SetLoopRangeCommand.CanExecute(range))
        {
            _main.Arrangement.SetLoopRangeCommand.Execute(range);
        }
    }

    private void RaiseSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectionStartBeat));
        OnPropertyChanged(nameof(SelectionEndBeat));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionText));
        OnPropertyChanged(nameof(SelectionLowHertz));
        OnPropertyChanged(nameof(SelectionHighHertz));
        OnPropertyChanged(nameof(HasFrequencySelection));
        OnPropertyChanged(nameof(RepairsText));
        AttenuateCommand.NotifyCanExecuteChanged();
        CutSelectionCommand.NotifyCanExecuteChanged();
        RaiseSelectionCommand.NotifyCanExecuteChanged();
        LowerSelectionCommand.NotifyCanExecuteChanged();
        CropToSelectionCommand.NotifyCanExecuteChanged();
        ClearSelectionCommand.NotifyCanExecuteChanged();
    }
}
