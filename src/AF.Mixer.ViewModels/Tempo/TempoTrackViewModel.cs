using System.Collections.ObjectModel;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Tempo;

/// <summary>Ein Punkt der Tempospur (der erste ist das Anfangstempo bei Schlag 0).</summary>
public sealed class TempoPointViewModel : ObservableObject
{
    private double _beat;
    private double _beatsPerMinute;
    private bool _isRamp;
    private bool _isSelected;

    /// <summary>Erzeugt den Punkt.</summary>
    public TempoPointViewModel(double beat, double beatsPerMinute, bool isRamp, bool isStart)
    {
        _beat = beat;
        _beatsPerMinute = beatsPerMinute;
        _isRamp = isRamp;
        IsStart = isStart;
    }

    /// <summary>True beim Anfangstempo (nicht verschieb- oder löschbar).</summary>
    public bool IsStart { get; }

    /// <summary>Position in Schlägen.</summary>
    public double Beat
    {
        get => _beat;
        internal set => SetProperty(ref _beat, value);
    }

    /// <summary>Tempo in Viertelnoten pro Minute.</summary>
    public double BeatsPerMinute
    {
        get => _beatsPerMinute;
        internal set => SetProperty(ref _beatsPerMinute, value);
    }

    /// <summary>True: Das Tempo gleitet vom vorigen Punkt hierher.</summary>
    public bool IsRamp
    {
        get => _isRamp;
        internal set => SetProperty(ref _isRamp, value);
    }

    /// <summary>Ausgewählt (zum Ziehen und Löschen).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>Ein Taktartwechsel für die Anzeige im Lineal.</summary>
/// <param name="Bar">Takt (0-basiert).</param>
/// <param name="Beat">Anfang in Schlägen.</param>
/// <param name="Text">Taktart („6/8“).</param>
public sealed record TimeSignatureMarker(int Bar, double Beat, string Text);

/// <summary>
/// Tempospur und Taktartwechsel: Punkte mit Sprung oder gleitendem Übergang, Wechsel der Taktart an Taktanfängen.
/// Jede Änderung schreibt ins Projekt, ist rückgängig zu machen und meldet sich über den Rückruf, damit Engine
/// (Tempokarte, Metronom, Audio) und Ansichten nachziehen.
/// </summary>
public sealed class TempoTrackViewModel : ObservableObject
{
    /// <summary>Gängige Taktarten für Menüs.</summary>
    public static IReadOnlyList<(int Numerator, int Denominator)> CommonTimeSignatures { get; } =
        [(2, 4), (3, 4), (4, 4), (5, 4), (6, 4), (3, 8), (5, 8), (6, 8), (7, 8), (9, 8), (12, 8)];

    /// <summary>Tempi im Menü eines Punkts.</summary>
    private static readonly double[] TempoPresets = [60, 70, 80, 90, 100, 110, 120, 128, 140, 160, 174];

    private readonly Func<ProjectDocument> _projectProvider;
    private readonly UndoHistory _undoHistory;
    private readonly Action _changed;
    private readonly ILocalizationService _localizationService;
    private TempoMap _tempoMap = TempoMap.Constant(120.0);
    private MeterMap _meterMap = MeterMap.Constant(4, 4);
    private bool _isVisible;
    private double _minimumDisplayTempo = 60.0;
    private double _maximumDisplayTempo = 180.0;

    /// <summary>Erzeugt die Spur.</summary>
    /// <param name="projectProvider">Aktuelles Projekt.</param>
    /// <param name="undoHistory">Rückgängig-Verlauf.</param>
    /// <param name="changed">Nach jeder Änderung (auch Rückgängig): Engine und Ansichten nachziehen.</param>
    /// <param name="localizationService">Texte der Menüs und Anzeigen.</param>
    public TempoTrackViewModel(Func<ProjectDocument> projectProvider, UndoHistory undoHistory, Action changed, ILocalizationService localizationService)
    {
        _projectProvider = projectProvider;
        _undoHistory = undoHistory;
        _changed = changed;
        _localizationService = localizationService;
        ToggleVisibilityCommand = new RelayCommand(() => IsVisible = !IsVisible);

        // Bis zum ersten Laden eines Projekts: nur das Anfangstempo.
        Points.Add(new TempoPointViewModel(0.0, 120.0, false, true));
    }

    /// <summary>Punkte der Tempospur (der erste ist das Anfangstempo).</summary>
    public ObservableCollection<TempoPointViewModel> Points { get; } = [];

    /// <summary>Taktartwechsel ab Takt 2 (für das Lineal).</summary>
    public ObservableCollection<TimeSignatureMarker> TimeSignatureMarkers { get; } = [];

    /// <summary>Aktuelle Tempokarte.</summary>
    public TempoMap TempoMap
    {
        get => _tempoMap;
        private set => SetProperty(ref _tempoMap, value);
    }

    /// <summary>Aktuelle Taktartkarte.</summary>
    public MeterMap MeterMap
    {
        get => _meterMap;
        private set => SetProperty(ref _meterMap, value);
    }

    /// <summary>Tempospur im Arrangement eingeblendet.</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

    /// <summary>Blendet die Tempospur ein oder aus.</summary>
    public IRelayCommand ToggleVisibilityCommand { get; }

    /// <summary>Unterer Rand der Anzeige in BPM.</summary>
    public double MinimumDisplayTempo
    {
        get => _minimumDisplayTempo;
        private set => SetProperty(ref _minimumDisplayTempo, value);
    }

    /// <summary>Oberer Rand der Anzeige in BPM.</summary>
    public double MaximumDisplayTempo
    {
        get => _maximumDisplayTempo;
        private set => SetProperty(ref _maximumDisplayTempo, value);
    }

    /// <summary>True, wenn das Projekt Tempowechsel hat.</summary>
    public bool HasTempoChanges => Points.Count > 1;

    /// <summary>Ausgewählter Punkt (ohne Auswahl: keiner).</summary>
    public TempoPointViewModel? SelectedPoint => Points.FirstOrDefault(point => point.IsSelected);

    /// <summary>Tempo des gewählten Punkts (ohne Auswahl: Anfangstempo) als editierbarer Text.</summary>
    public string SelectedTempoText
    {
        get => (SelectedPoint ?? Points[0]).BeatsPerMinute.ToString("0.##", _localizationService.CurrentCulture);
        set
        {
            if (TryParseTempo(value, out double tempo))
            {
                SetPointTempo(SelectedPoint ?? Points[0], tempo);
            }

            OnPropertyChanged();
        }
    }

    /// <summary>Position des gewählten Punkts („009.1.1“; ohne Auswahl: Anfang).</summary>
    public string SelectedPositionText => MeterMap.FormatPosition((SelectedPoint ?? Points[0]).Beat);

    /// <summary>Beschriftung eines Punkts („128 BPM“, bei gleitendem Übergang mit Pfeil).</summary>
    public string PointLabel(TempoPointViewModel point)
    {
        ArgumentNullException.ThrowIfNull(point);
        string tempo = point.BeatsPerMinute.ToString("0.##", _localizationService.CurrentCulture) + " BPM";
        return point.IsRamp ? "↗ " + tempo : tempo;
    }

    /// <summary>Menü eines Punkts: Übergang, Tempo wählen, löschen.</summary>
    public IReadOnlyList<MenuEntryViewModel> PointMenu(TempoPointViewModel point)
    {
        ArgumentNullException.ThrowIfNull(point);
        CultureInfo culture = _localizationService.CurrentCulture;
        List<MenuEntryViewModel> entries = [];
        if (!point.IsStart)
        {
            entries.Add(MenuEntryViewModel.Item(_localizationService["Tempo_Ramp"], new RelayCommand(() => ToggleRamp(point)), point.IsRamp));
            entries.Add(MenuEntryViewModel.Separator());
        }

        entries.Add(MenuEntryViewModel.Submenu(_localizationService["Tempo_SetTempo"], [.. TempoPresets.Select(tempo => MenuEntryViewModel.Item(
            tempo.ToString("0", culture) + " BPM",
            new RelayCommand(() => SetPointTempo(point, tempo)),
            Math.Abs(point.BeatsPerMinute - tempo) < 0.01))]));
        entries.Add(MenuEntryViewModel.Item(_localizationService["Tempo_Half"], new RelayCommand(() => SetPointTempo(point, point.BeatsPerMinute / 2.0))));
        entries.Add(MenuEntryViewModel.Item(_localizationService["Tempo_Double"], new RelayCommand(() => SetPointTempo(point, point.BeatsPerMinute * 2.0))));
        if (!point.IsStart)
        {
            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(_localizationService["Tempo_DeleteChange"], new RelayCommand(() => DeletePoint(point))));
        }

        return entries;
    }

    /// <summary>Menü der freien Fläche: Wechsel einfügen (an der Stelle oder am Taktanfang), Spur ausblenden.</summary>
    public IReadOnlyList<MenuEntryViewModel> LaneMenu(double beat)
    {
        double position = Math.Max(0.0, beat);
        int bar = MeterMap.BarAtBeat(position);
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_localizationService["Tempo_AddChangeHere"], new RelayCommand(() => AddPoint(Math.Round(position * 4.0) / 4.0))),
        ];
        int nextBar = MeterMap.BarStartBeat(bar) < position - 1e-6 ? bar + 1 : bar;
        if (nextBar > 0)
        {
            entries.Add(MenuEntryViewModel.Item(
                string.Format(_localizationService.CurrentCulture, _localizationService["Tempo_AddChangeAtBar"], nextBar + 1),
                new RelayCommand(() => AddPointAtBar(nextBar))));
        }

        entries.Add(MenuEntryViewModel.Separator());
        entries.Add(MenuEntryViewModel.Item(_localizationService["Tempo_HideTrack"], ToggleVisibilityCommand));
        return entries;
    }

    /// <summary>Liest ein Tempo (Sprache der Oberfläche oder mit Punkt).</summary>
    public bool TryParseTempo(string? text, out double tempo)
    {
        tempo = 0.0;
        string trimmed = (text ?? string.Empty).Replace("BPM", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        bool parsed = double.TryParse(trimmed, NumberStyles.Float, _localizationService.CurrentCulture, out tempo)
                      || double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out tempo);
        return parsed && tempo >= TempoMap.MinimumBeatsPerMinute && tempo <= TempoMap.MaximumBeatsPerMinute;
    }

    /// <summary>Liest Punkte und Taktartwechsel neu aus dem Projekt (nach Laden oder Rückgängig).</summary>
    public void Reload()
    {
        ProjectDocument project = _projectProvider();
        TempoMap = TempoMap.FromProject(project);
        MeterMap = MeterMap.FromProject(project);
        TempoPointViewModel? selected = Points.FirstOrDefault(point => point.IsSelected);
        Points.Clear();
        for (int pointIndex = 0; pointIndex < TempoMap.PointCount; pointIndex++)
        {
            TempoPointViewModel point = new(TempoMap.PointBeat(pointIndex), TempoMap.PointTempo(pointIndex), TempoMap.PointIsRamp(pointIndex), pointIndex == 0);
            point.IsSelected = selected is not null && Math.Abs(selected.Beat - point.Beat) < 1e-6;
            Points.Add(point);
        }

        TimeSignatureMarkers.Clear();
        foreach (MeterSegment segment in MeterMap.Segments.Skip(1))
        {
            TimeSignatureMarkers.Add(new TimeSignatureMarker(segment.StartBar, segment.StartBeat, FormatSignature(segment.Numerator, segment.Denominator)));
        }

        double minimum = Points.Min(point => point.BeatsPerMinute);
        double maximum = Points.Max(point => point.BeatsPerMinute);
        double low = Math.Max(TempoMap.MinimumBeatsPerMinute, Math.Floor((minimum - 15.0) / 10.0) * 10.0);
        double high = Math.Min(TempoMap.MaximumBeatsPerMinute, Math.Ceiling((maximum + 15.0) / 10.0) * 10.0);
        if (high - low < 40.0)
        {
            high = Math.Min(TempoMap.MaximumBeatsPerMinute, low + 40.0);
            low = Math.Max(TempoMap.MinimumBeatsPerMinute, high - 40.0);
        }

        MinimumDisplayTempo = low;
        MaximumDisplayTempo = high;
        OnPropertyChanged(nameof(HasTempoChanges));
        OnPropertyChanged(nameof(SelectedPoint));
        OnPropertyChanged(nameof(SelectedTempoText));
        OnPropertyChanged(nameof(SelectedPositionText));
        if (HasTempoChanges)
        {
            IsVisible = true;
        }
    }

    /// <summary>Fügt einen Tempowechsel ein (Tempo an dieser Stelle, als Sprung).</summary>
    public void AddPoint(double beat)
    {
        if (beat <= 1e-6 || Points.Any(point => Math.Abs(point.Beat - beat) < 1e-6))
        {
            return;
        }

        double tempo = Math.Round(TempoMap.TempoAt(beat), 2);
        Edit("Edit_TempoChange", project => project.TempoChanges.Add(new TempoChangeDefinition { Beat = beat, BeatsPerMinute = tempo }));
        SelectPointAt(beat);
    }

    /// <summary>Fügt am Anfang eines Takts einen Tempowechsel ein (Menü des Lineals).</summary>
    public void AddPointAtBar(int bar) => AddPoint(MeterMap.BarStartBeat(Math.Max(1, bar)));

    /// <summary>Zeigt einen Punkt während des Ziehens an einer neuen Stelle (ohne Projektänderung).</summary>
    public static void PreviewPoint(TempoPointViewModel point, double beat, double beatsPerMinute)
    {
        ArgumentNullException.ThrowIfNull(point);
        point.BeatsPerMinute = Math.Clamp(beatsPerMinute, TempoMap.MinimumBeatsPerMinute, TempoMap.MaximumBeatsPerMinute);
        if (!point.IsStart)
        {
            point.Beat = Math.Max(1e-3, beat);
        }
    }

    /// <summary>Verschiebt einen Punkt (Anfangstempo: nur das Tempo).</summary>
    public void MovePoint(TempoPointViewModel point, double beat, double beatsPerMinute)
    {
        ArgumentNullException.ThrowIfNull(point);
        int index = Points.IndexOf(point);
        double tempo = Math.Round(Math.Clamp(beatsPerMinute, TempoMap.MinimumBeatsPerMinute, TempoMap.MaximumBeatsPerMinute), 2);
        double originalBeat = OriginalBeat(index);
        double newBeat = point.IsStart ? 0.0 : Math.Max(1e-3, beat);
        Edit("Edit_TempoChange", project =>
        {
            if (index <= 0)
            {
                project.TempoBeatsPerMinute = tempo;
                return;
            }

            TempoChangeDefinition? change = FindChange(project, originalBeat);
            if (change is not null)
            {
                change.Beat = newBeat;
                change.BeatsPerMinute = tempo;
            }
        });
        SelectPointAt(newBeat);
    }

    /// <summary>Setzt das Tempo eines Punkts (Eingabe).</summary>
    public void SetPointTempo(TempoPointViewModel point, double beatsPerMinute)
    {
        ArgumentNullException.ThrowIfNull(point);
        MovePoint(point, OriginalBeat(Points.IndexOf(point)), beatsPerMinute);
    }

    /// <summary>Setzt das Tempo, das an einer Stelle gilt (Kopfzeile): ändert den Punkt davor bzw. das Anfangstempo.</summary>
    public void SetTempoAt(double beat, double beatsPerMinute)
    {
        int governingIndex = 0;
        for (int pointIndex = 1; pointIndex < Points.Count; pointIndex++)
        {
            if (Points[pointIndex].Beat <= beat + 1e-6)
            {
                governingIndex = pointIndex;
            }
        }

        SetPointTempo(Points[governingIndex], beatsPerMinute);
    }

    /// <summary>Schaltet zwischen Sprung und gleitendem Übergang zum Punkt um.</summary>
    public void ToggleRamp(TempoPointViewModel point)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (point.IsStart)
        {
            return;
        }

        double beat = OriginalBeat(Points.IndexOf(point));
        Edit("Edit_TempoChange", project =>
        {
            if (FindChange(project, beat) is TempoChangeDefinition change)
            {
                change.IsRamp = !change.IsRamp;
            }
        });
    }

    /// <summary>Löscht einen Tempowechsel (nicht das Anfangstempo).</summary>
    public void DeletePoint(TempoPointViewModel point)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (point.IsStart)
        {
            return;
        }

        double beat = OriginalBeat(Points.IndexOf(point));
        Edit("Edit_TempoChange", project => project.TempoChanges.RemoveAll(change => Math.Abs(change.Beat - beat) < 1e-6));
    }

    /// <summary>Löscht den ausgewählten Tempowechsel (Entf).</summary>
    public void DeleteSelected()
    {
        if (Points.FirstOrDefault(point => point.IsSelected && !point.IsStart) is TempoPointViewModel selected)
        {
            DeletePoint(selected);
        }
    }

    /// <summary>Wählt genau einen Punkt aus.</summary>
    public void Select(TempoPointViewModel? point)
    {
        foreach (TempoPointViewModel candidate in Points)
        {
            candidate.IsSelected = ReferenceEquals(candidate, point);
        }

        OnPropertyChanged(nameof(SelectedPoint));
        OnPropertyChanged(nameof(SelectedTempoText));
        OnPropertyChanged(nameof(SelectedPositionText));
    }

    /// <summary>Setzt die Taktart ab einem Takt (Takt 0 = Anfangstaktart).</summary>
    public void SetTimeSignature(int bar, int numerator, int denominator)
    {
        int clampedBar = Math.Max(0, bar);
        Edit("Edit_TimeSignatureChange", project =>
        {
            project.TimeSignatureChanges.RemoveAll(change => change.Bar == clampedBar);
            if (clampedBar == 0)
            {
                project.TimeSignatureNumerator = Math.Clamp(numerator, 1, 32);
                project.TimeSignatureDenominator = denominator is 2 or 4 or 8 or 16 ? denominator : 4;
                return;
            }

            project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = clampedBar, Numerator = numerator, Denominator = denominator });
            project.TimeSignatureChanges.Sort((first, second) => first.Bar.CompareTo(second.Bar));
        });
    }

    /// <summary>Entfernt den Taktartwechsel an einem Takt.</summary>
    public void RemoveTimeSignature(int bar)
    {
        if (!_projectProvider().TimeSignatureChanges.Any(change => change.Bar == bar))
        {
            return;
        }

        Edit("Edit_TimeSignatureChange", project => project.TimeSignatureChanges.RemoveAll(change => change.Bar == bar));
    }

    /// <summary>True, wenn an diesem Takt eine Taktart wechselt.</summary>
    public bool HasTimeSignatureChangeAt(int bar) => _projectProvider().TimeSignatureChanges.Any(change => change.Bar == bar);

    /// <summary>Taktart als Text („6/8“).</summary>
    public static string FormatSignature(int numerator, int denominator)
        => numerator.ToString(CultureInfo.InvariantCulture) + "/" + denominator.ToString(CultureInfo.InvariantCulture);

    private static TempoChangeDefinition? FindChange(ProjectDocument project, double beat)
        => project.TempoChanges.FirstOrDefault(change => Math.Abs(change.Beat - beat) < 1e-6);

    // Schlag des Punkts laut Projekt (der Punkt selbst zeigt beim Ziehen schon die Vorschau).
    private double OriginalBeat(int index) => index <= 0 ? 0.0 : TempoMap.PointBeat(Math.Min(index, TempoMap.PointCount - 1));

    private void SelectPointAt(double beat)
        => Select(Points.FirstOrDefault(point => Math.Abs(point.Beat - beat) < 1e-6));

    private void Edit(string descriptionKey, Action<ProjectDocument> change)
    {
        ProjectDocument project = _projectProvider();
        TempoSnapshot before = TempoSnapshot.From(project);
        change(project);
        project.TempoChanges.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        TempoSnapshot after = TempoSnapshot.From(project);
        if (before.IsSameAs(after))
        {
            Reload();
            return;
        }

        _undoHistory.Record(new TempoEdit(this, before, after, descriptionKey));
        Reload();
        _changed();
    }

    private void Apply(TempoSnapshot snapshot)
    {
        snapshot.ApplyTo(_projectProvider());
        Reload();
        _changed();
    }

    /// <summary>Zustand von Tempo und Taktart für Rückgängig.</summary>
    private sealed record TempoSnapshot(double StartTempo, int Numerator, int Denominator, (double Beat, double Tempo, bool IsRamp)[] Changes, (int Bar, int Numerator, int Denominator)[] Signatures)
    {
        public static TempoSnapshot From(ProjectDocument project) => new(
            project.TempoBeatsPerMinute,
            project.TimeSignatureNumerator,
            project.TimeSignatureDenominator,
            [.. project.TempoChanges.Select(change => (change.Beat, change.BeatsPerMinute, change.IsRamp))],
            [.. project.TimeSignatureChanges.Select(change => (change.Bar, change.Numerator, change.Denominator))]);

        public bool IsSameAs(TempoSnapshot other)
            => Math.Abs(StartTempo - other.StartTempo) < 1e-9 && Numerator == other.Numerator && Denominator == other.Denominator
               && Changes.SequenceEqual(other.Changes) && Signatures.SequenceEqual(other.Signatures);

        public void ApplyTo(ProjectDocument project)
        {
            project.TempoBeatsPerMinute = StartTempo;
            project.TimeSignatureNumerator = Numerator;
            project.TimeSignatureDenominator = Denominator;
            project.TempoChanges = [.. Changes.Select(change => new TempoChangeDefinition { Beat = change.Beat, BeatsPerMinute = change.Tempo, IsRamp = change.IsRamp })];
            project.TimeSignatureChanges = [.. Signatures.Select(change => new TimeSignatureChangeDefinition { Bar = change.Bar, Numerator = change.Numerator, Denominator = change.Denominator })];
        }
    }

    private sealed class TempoEdit(TempoTrackViewModel owner, TempoSnapshot before, TempoSnapshot after, string descriptionKey) : IUndoableEdit
    {
        public string DescriptionKey => descriptionKey;

        public void Undo() => owner.Apply(before);

        public void Redo() => owner.Apply(after);
    }
}
