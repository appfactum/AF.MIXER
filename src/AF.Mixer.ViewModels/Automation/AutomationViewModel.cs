using System.Collections.ObjectModel;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Automation;

/// <summary>Zeichenwerkzeug der Automation.</summary>
public enum AutomationDrawTool
{
    /// <summary>Gerade Linien: Klick setzt Punkte, Ziehen zeichnet eine Gerade.</summary>
    Line,

    /// <summary>Gebogene Abschnitte.</summary>
    Curve,

    /// <summary>Rampe von Anfang bis Ende des gezogenen Bereichs.</summary>
    Ramp,

    /// <summary>Sinus im gezogenen Bereich (Periode = Raster × 4).</summary>
    Sine,
}

/// <summary>Eine Wahl in einem Segmentschalter (Modus, Werkzeug) mit Zwei-Wege-Auswahl.</summary>
/// <typeparam name="TValue">Art des Werts.</typeparam>
public sealed class AutomationChoice<TValue> : ObservableObject
{
    private readonly Func<TValue, bool> _isSelected;
    private readonly Action<TValue> _select;

    internal AutomationChoice(TValue value, string name, string explanation, Func<TValue, bool> isSelected, Action<TValue> select)
    {
        Value = value;
        Name = name;
        Explanation = explanation;
        _isSelected = isSelected;
        _select = select;
    }

    /// <summary>Wert.</summary>
    public TValue Value { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Erklärung (Modi: rechts unter „So wirken die Modi“).</summary>
    public string Explanation { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected(Value);
        set
        {
            if (value)
            {
                _select(Value);
            }
        }
    }

    /// <summary>Liest die Auswahl neu.</summary>
    public void Refresh() => OnPropertyChanged(nameof(IsSelected));
}

/// <summary>Ein Punkt einer Automationsspur.</summary>
public sealed class AutomationPointViewModel : ObservableObject
{
    private bool _isSelected;

    internal AutomationPointViewModel(AutomationLaneViewModel lane, AutomationPoint definition)
    {
        Lane = lane;
        Definition = definition;
    }

    /// <summary>Spur.</summary>
    public AutomationLaneViewModel Lane { get; }

    /// <summary>Modell.</summary>
    public AutomationPoint Definition { get; }

    /// <summary>Position in Schlägen.</summary>
    public double Beat => Definition.Beat;

    /// <summary>Wert 0 … 1 (für die Zeichnung).</summary>
    public double NormalizedValue => Lane.Info.ToNormalized(Definition.Value);

    /// <summary>Wert als Text.</summary>
    public string ValueText => Lane.Info.Format(Definition.Value);

    /// <summary>Gewählt (gefüllt gezeichnet).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>Eine Automationsspur: Kurve mit Punkten, Wert an der Abspielposition, Modus, Modulation.</summary>
public sealed class AutomationLaneViewModel : ObservableObject
{
    private readonly AutomationViewModel _owner;
    private AutomationLaneState? _stateBeforeEdit;
    private string _valueText = string.Empty;
    private AutomationPointViewModel? _selectedPoint;
    private int _version;

    internal AutomationLaneViewModel(AutomationViewModel owner, AutomationChannelRowViewModel row, AutomationLaneDefinition definition, AutomationTargetInfo info)
    {
        _owner = owner;
        Row = row;
        Definition = definition;
        Info = info;
        RebuildPoints();
        HideCommand = new RelayCommand(() => _owner.Hub.HideLane(Row.Channel, Definition.TargetKey));
        ClearCommand = new RelayCommand(Clear, () => Definition.Points.Count > 0);
    }

    /// <summary>Kanal.</summary>
    public AutomationChannelRowViewModel Row { get; }

    /// <summary>Modell.</summary>
    public AutomationLaneDefinition Definition { get; }

    /// <summary>Ziel.</summary>
    public AutomationTargetInfo Info { get; }

    /// <summary>Name („Lautstärke“).</summary>
    public string Name => Info.Name;

    /// <summary>Punkte.</summary>
    public IReadOnlyList<AutomationPointViewModel> Points { get; private set; } = [];

    /// <summary>Zählt jede Änderung (die Zeichenfläche zeichnet neu).</summary>
    public int Version
    {
        get => _version;
        private set => SetProperty(ref _version, value);
    }

    /// <summary>Wert an der Abspielposition.</summary>
    public string ValueText
    {
        get => _valueText;
        private set => SetProperty(ref _valueText, value);
    }

    /// <summary>Modus als Text (Kennzeichen an der Spur).</summary>
    public string ModeText => _owner.ModeName(_owner.Hub.ModeOf(Row.Channel.Key));

    /// <summary>True bei Touch, Latch, Schreiben, Trim (Kennzeichen in Akzentfarbe).</summary>
    public bool IsModeHighlighted => _owner.Hub.ModeOf(Row.Channel.Key) != AutomationMode.Read;

    /// <summary>Untertitel („6 Punkte · Trim +1,5 dB“).</summary>
    public string Subtitle
    {
        get
        {
            string pointsText = string.Format(_owner.Culture, _owner.Text(Definition.Points.Count == 1 ? "Automation_PointOne" : "Automation_PointCount"), Definition.Points.Count);
            return Math.Abs(Definition.TrimOffset) > 1e-9
                ? pointsText + " · Trim " + (Definition.TrimOffset > 0 ? "+" : string.Empty) + Definition.TrimOffset.ToString("0.0#", _owner.Culture)
                : pointsText;
        }
    }

    /// <summary>Modulation auf diesem Ziel („+ LFO 1“), leer ohne.</summary>
    public string ModulationText
    {
        get
        {
            string[] names = [.. (Row.Channel.Modulators ?? [])
                .Where(modulator => modulator.IsEnabled && modulator.Targets.Any(target => target.TargetKey == Definition.TargetKey && target.Depth > 0))
                .Select(modulator => modulator.Name)];
            return names.Length == 0 ? string.Empty : "+ " + string.Join(", ", names);
        }
    }

    /// <summary>True, wenn ein Modulator auf das Ziel wirkt (violettes Band).</summary>
    public bool HasModulation => ModulationText.Length > 0;

    /// <summary>Stärkste Modulationstiefe 0 … 1 (Höhe des Bands).</summary>
    public double ModulationDepth => (Row.Channel.Modulators ?? [])
        .Where(modulator => modulator.IsEnabled)
        .SelectMany(modulator => modulator.Targets)
        .Where(target => target.TargetKey == Definition.TargetKey)
        .Select(target => target.Depth)
        .DefaultIfEmpty(0.0)
        .Max();

    /// <summary>Gewählter Punkt.</summary>
    public AutomationPointViewModel? SelectedPoint
    {
        get => _selectedPoint;
        set
        {
            AutomationPointViewModel? previous = _selectedPoint;
            if (SetProperty(ref _selectedPoint, value))
            {
                previous?.IsSelected = false;
                value?.IsSelected = true;
                OnPropertyChanged(nameof(HasSelectedPoint));
                OnPropertyChanged(nameof(SelectedPointBeatText));
                OnPropertyChanged(nameof(SelectedPointValueText));
                if (value is not null)
                {
                    _owner.SelectedLane = this;
                }
            }
        }
    }

    /// <summary>True mit gewähltem Punkt.</summary>
    public bool HasSelectedPoint => _selectedPoint is not null;

    /// <summary>Nach einem Taktartwechsel: Positionstext neu melden.</summary>
    internal void NotifyMeterChanged() => OnPropertyChanged(nameof(SelectedPointBeatText));

    /// <summary>Position des gewählten Punkts als Takt-Text (Experte, editierbar).</summary>
    public string SelectedPointBeatText
    {
        get => _selectedPoint is null ? string.Empty : _owner.Meter.FormatPosition(_selectedPoint.Beat);
        set
        {
            if (_selectedPoint is not null && _owner.TryParsePosition(value, out double beat))
            {
                BeginEdit();
                _selectedPoint.Definition.Beat = Math.Max(0.0, beat);
                EndEdit("Edit_AutomationMove");
            }
        }
    }

    /// <summary>Wert des gewählten Punkts als Zahl (Experte, editierbar).</summary>
    public string SelectedPointValueText
    {
        get => _selectedPoint is null ? string.Empty : _selectedPoint.Definition.Value.ToString("0.###", _owner.Culture);
        set
        {
            if (_selectedPoint is not null && double.TryParse(value?.Replace('−', '-'), NumberStyles.Float, _owner.Culture, out double parsedValue))
            {
                BeginEdit();
                _selectedPoint.Definition.Value = Math.Clamp(parsedValue, Info.Minimum, Info.Maximum);
                EndEdit("Edit_AutomationMove");
            }
        }
    }

    /// <summary>Blendet die Spur aus.</summary>
    public IRelayCommand HideCommand { get; }

    /// <summary>Löscht alle Punkte.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>Kontextmenü der Spur.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu =>
    [
        MenuEntryViewModel.Item(_owner.Text("Automation_Hide"), HideCommand),
        MenuEntryViewModel.Item(_owner.Text("Automation_Clear"), ClearCommand),
    ];

    /// <summary>Wert 0 … 1 an einer Stelle (Kurve mit Trim) – zum Zeichnen; ohne Punkte der Reglerwert.</summary>
    public double NormalizedValueAt(double beat, AutomationCurve curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        double value = curve.PointCount == 0 ? Row.Channel.ManualValue(Definition.TargetKey) : curve.ValueAt(beat) + Definition.TrimOffset;
        return Info.ToNormalized(value);
    }

    /// <summary>Unveränderliche Kurve der aktuellen Punkte (zum Zeichnen).</summary>
    public AutomationCurve CreateCurve() => new(Definition.Points);

    /// <summary>Beginnt eine Bearbeitung (Ziehen eines Punkts, Zeichnen).</summary>
    public void BeginEdit() => _stateBeforeEdit ??= AutomationLaneState.Of(Definition);

    /// <summary>Schließt eine Bearbeitung als Rückgängig-Schritt ab.</summary>
    public void EndEdit(string descriptionKey)
    {
        AutomationLaneState? before = _stateBeforeEdit;
        _stateBeforeEdit = null;
        if (before is not null)
        {
            _owner.Hub.CommitLaneChange(Definition, before, descriptionKey);
        }
    }

    /// <summary>Setzt einen Punkt (Teil einer Bearbeitung; Raster wird beachtet).</summary>
    public AutomationPointViewModel AddPoint(double beat, double normalizedValue, bool snapToGrid = true)
    {
        BeginEdit();
        AutomationPoint point = new()
        {
            Beat = Math.Max(0.0, snapToGrid ? _owner.Snap(beat) : beat),
            Value = Info.FromNormalized(normalizedValue),
            Shape = _owner.DrawTool == AutomationDrawTool.Curve ? AutomationCurveShape.Curve : AutomationCurveShape.Linear,
            Tension = _owner.DrawTool == AutomationDrawTool.Curve ? 0.5 : 0.0,
        };
        Definition.Points.Add(point);
        Definition.Points.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        RebuildPoints();
        AutomationPointViewModel pointViewModel = Points.First(candidate => ReferenceEquals(candidate.Definition, point));
        SelectedPoint = pointViewModel;
        return pointViewModel;
    }

    /// <summary>Verschiebt einen Punkt (Teil einer Bearbeitung).</summary>
    public void MovePoint(AutomationPointViewModel point, double beat, double normalizedValue, bool snapToGrid = true)
    {
        ArgumentNullException.ThrowIfNull(point);
        BeginEdit();
        point.Definition.Beat = Math.Max(0.0, snapToGrid ? _owner.Snap(beat) : beat);
        point.Definition.Value = Info.FromNormalized(normalizedValue);
        Definition.Points.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        RebuildPoints(keepSelection: true);
    }

    /// <summary>Löscht einen Punkt (Doppelklick; eigener Rückgängig-Schritt).</summary>
    public void DeletePoint(AutomationPointViewModel point)
    {
        ArgumentNullException.ThrowIfNull(point);
        BeginEdit();
        Definition.Points.Remove(point.Definition);
        if (ReferenceEquals(_selectedPoint, point))
        {
            SelectedPoint = null;
        }

        RebuildPoints();
        EndEdit("Edit_AutomationDelete");
    }

    /// <summary>Kurvenform ab einem Punkt (Rechtsklick).</summary>
    public IReadOnlyList<MenuEntryViewModel> ShapeMenu(AutomationPointViewModel point)
    {
        ArgumentNullException.ThrowIfNull(point);
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_owner.Text("Automation_ShapeLinear"), new RelayCommand(() => SetShape(point, AutomationCurveShape.Linear, 0.0)), point.Definition.Shape == AutomationCurveShape.Linear),
            MenuEntryViewModel.Item(_owner.Text("Automation_ShapeCurveIn"), new RelayCommand(() => SetShape(point, AutomationCurveShape.Curve, 0.5)), point.Definition.Shape == AutomationCurveShape.Curve && point.Definition.Tension > 0),
            MenuEntryViewModel.Item(_owner.Text("Automation_ShapeCurveOut"), new RelayCommand(() => SetShape(point, AutomationCurveShape.Curve, -0.5)), point.Definition.Shape == AutomationCurveShape.Curve && point.Definition.Tension < 0),
        ];
        if (_owner.Level.IsAtLeastStandard)
        {
            entries.Add(MenuEntryViewModel.Item(_owner.Text("Automation_ShapeHold"), new RelayCommand(() => SetShape(point, AutomationCurveShape.Hold, 0.0)), point.Definition.Shape == AutomationCurveShape.Hold));
        }

        entries.Add(MenuEntryViewModel.Separator());
        entries.Add(MenuEntryViewModel.Item(_owner.Text("Automation_DeletePoint"), new RelayCommand(() => DeletePoint(point))));
        return entries;
    }

    /// <summary>
    /// Zeichnet im Bereich <paramref name="startBeat"/> … <paramref name="endBeat"/> mit dem gewählten Werkzeug
    /// (ersetzt die Punkte dort; eigener Rückgängig-Schritt).
    /// </summary>
    public void DrawRange(double startBeat, double endBeat, double startNormalized, double endNormalized)
    {
        double fromBeat = Math.Max(0.0, _owner.Snap(Math.Min(startBeat, endBeat)));
        double toBeat = Math.Max(fromBeat + _owner.MinimumDrawBeats, _owner.Snap(Math.Max(startBeat, endBeat)));
        double fromValue = startBeat <= endBeat ? startNormalized : endNormalized;
        double toValue = startBeat <= endBeat ? endNormalized : startNormalized;
        BeginEdit();
        Definition.Points.RemoveAll(point => point.Beat >= fromBeat - 1e-9 && point.Beat <= toBeat + 1e-9);
        switch (_owner.DrawTool)
        {
            case AutomationDrawTool.Sine:
                {
                    double periodBeats = Math.Max(0.25, _owner.GridBeats * 4.0);
                    double center = fromValue;
                    double amplitude = Math.Abs(toValue - fromValue);
                    int stepsPerPeriod = 16;
                    int stepCount = Math.Max(2, (int)Math.Ceiling((toBeat - fromBeat) / periodBeats * stepsPerPeriod));
                    for (int stepIndex = 0; stepIndex <= stepCount; stepIndex++)
                    {
                        double beat = fromBeat + ((toBeat - fromBeat) * stepIndex / stepCount);
                        double normalized = center + (amplitude * Math.Sin(2.0 * Math.PI * (beat - fromBeat) / periodBeats));
                        Definition.Points.Add(new AutomationPoint { Beat = beat, Value = Info.FromNormalized(normalized) });
                    }

                    break;
                }

            case AutomationDrawTool.Curve:
                Definition.Points.Add(new AutomationPoint { Beat = fromBeat, Value = Info.FromNormalized(fromValue), Shape = AutomationCurveShape.Curve, Tension = 0.5 });
                Definition.Points.Add(new AutomationPoint { Beat = toBeat, Value = Info.FromNormalized(toValue) });
                break;

            default:
                Definition.Points.Add(new AutomationPoint { Beat = fromBeat, Value = Info.FromNormalized(fromValue) });
                Definition.Points.Add(new AutomationPoint { Beat = toBeat, Value = Info.FromNormalized(toValue) });
                break;
        }

        Definition.Points.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        RebuildPoints();
        EndEdit("Edit_AutomationDraw");
    }

    /// <summary>Liest Punkte und Texte neu.</summary>
    public void Refresh()
    {
        RebuildPoints(keepSelection: true);
        OnPropertyChanged(nameof(ModeText));
        OnPropertyChanged(nameof(IsModeHighlighted));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(ModulationText));
        OnPropertyChanged(nameof(HasModulation));
        OnPropertyChanged(nameof(ModulationDepth));
        ClearCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Aktualisiert den Wert an der Abspielposition.</summary>
    public void RefreshValue() => ValueText = Info.Format(_owner.Hub.CurrentValue(Row.Channel, Definition.TargetKey));

    private void SetShape(AutomationPointViewModel point, AutomationCurveShape shape, double tension)
    {
        BeginEdit();
        point.Definition.Shape = shape;
        point.Definition.Tension = tension;
        EndEdit("Edit_AutomationShape");
        RebuildPoints(keepSelection: true);
    }

    private void Clear()
    {
        BeginEdit();
        Definition.Points.Clear();
        Definition.TrimOffset = 0.0;
        SelectedPoint = null;
        RebuildPoints();
        EndEdit("Edit_AutomationClear");
    }

    private void RebuildPoints(bool keepSelection = false)
    {
        AutomationPoint? selectedDefinition = keepSelection ? _selectedPoint?.Definition : null;
        Points = [.. Definition.Points.Select(point => new AutomationPointViewModel(this, point))];
        _selectedPoint = null;
        if (selectedDefinition is not null && Points.FirstOrDefault(point => ReferenceEquals(point.Definition, selectedDefinition)) is AutomationPointViewModel reselected)
        {
            _selectedPoint = reselected;
            reselected.IsSelected = true;
        }

        OnPropertyChanged(nameof(Points));
        OnPropertyChanged(nameof(SelectedPoint));
        OnPropertyChanged(nameof(HasSelectedPoint));
        OnPropertyChanged(nameof(SelectedPointBeatText));
        OnPropertyChanged(nameof(SelectedPointValueText));
        OnPropertyChanged(nameof(Subtitle));
        Version++;
    }
}

/// <summary>Ein Kanal in der Automation-Ansicht: Kopfzeile mit Clips und darunter seine Spuren.</summary>
public sealed class AutomationChannelRowViewModel : ObservableObject
{
    private readonly AutomationViewModel _owner;
    private bool _isExpanded = true;
    private bool _isSelected;

    internal AutomationChannelRowViewModel(AutomationViewModel owner, AutomationChannel channel)
    {
        _owner = owner;
        Channel = channel;
        ToggleExpandedCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        SelectCommand = new RelayCommand(() => _owner.SelectedRow = this);
    }

    /// <summary>Kanal.</summary>
    public AutomationChannel Channel { get; }

    /// <summary>Name.</summary>
    public string Name => Channel.NameProvider();

    /// <summary>Farbe.</summary>
    public string ColorResourceKey => Channel.ColorResourceKey;

    /// <summary>Spur (Clips zeichnen); null bei Bussen und Master.</summary>
    public TrackViewModel? Track => Channel.Track;

    /// <summary>True beim Master.</summary>
    public bool IsMaster => Channel.Kind == AutomationChannelKind.Master;

    /// <summary>Untertitel („Klavier · 2 Automationen“).</summary>
    public string Subtitle
    {
        get
        {
            string kindText = Channel.Track?.InstrumentName ?? _owner.Text(Channel.Kind switch
            {
                AutomationChannelKind.GroupBus => "Automation_KindGroupBus",
                AutomationChannelKind.ReturnBus => "Automation_KindReturnBus",
                _ => "Automation_KindMaster",
            });
            int count = Channel.Lanes.Count(lane => lane.Points.Count > 0);
            return kindText + " · " + string.Format(_owner.Culture, _owner.Text(count == 1 ? "Automation_CountOne" : "Automation_Count"), count);
        }
    }

    /// <summary>Spuren aufgeklappt.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ExpandGlyph));
            }
        }
    }

    /// <summary>Pfeil ▾/▸.</summary>
    public string ExpandGlyph => _isExpanded ? "▾" : "▸";

    /// <summary>Gewählt (Parameter rechts gehören zu diesem Kanal).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Sichtbare Spuren.</summary>
    public ObservableCollection<AutomationLaneViewModel> Lanes { get; } = [];

    /// <summary>Klappt auf oder zu.</summary>
    public IRelayCommand ToggleExpandedCommand { get; }

    /// <summary>Wählt den Kanal.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Gleicht die Spuren mit dem Modell ab.</summary>
    public void Rebuild(IReadOnlyList<AutomationTargetInfo> targets)
    {
        Dictionary<AutomationLaneDefinition, AutomationLaneViewModel> existing = Lanes.ToDictionary<AutomationLaneViewModel, AutomationLaneDefinition>(lane => lane.Definition, ReferenceEqualityComparer.Instance);
        List<AutomationLaneViewModel> ordered = [];
        foreach (AutomationLaneDefinition lane in Channel.Lanes.Where(lane => lane.IsVisible))
        {
            if (targets.FirstOrDefault(target => target.TargetKey == lane.TargetKey) is not AutomationTargetInfo info)
            {
                continue;
            }

            if (existing.TryGetValue(lane, out AutomationLaneViewModel? laneViewModel) && laneViewModel.Info.Name == info.Name)
            {
                laneViewModel.Refresh();
            }
            else
            {
                laneViewModel = new AutomationLaneViewModel(_owner, this, lane, info);
            }

            ordered.Add(laneViewModel);
        }

        if (!ordered.SequenceEqual(Lanes))
        {
            Lanes.Clear();
            foreach (AutomationLaneViewModel lane in ordered)
            {
                Lanes.Add(lane);
            }
        }

        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Name));
    }
}

/// <summary>Ein Parameter in der Liste rechts („Parameter von „Gesang““) mit Häkchen und Kennzeichen „automatisiert“.</summary>
public sealed class AutomationParameterOptionViewModel : ObservableObject
{
    private readonly AutomationViewModel _owner;
    private readonly AutomationChannel _channel;

    internal AutomationParameterOptionViewModel(AutomationViewModel owner, AutomationChannel channel, AutomationTargetInfo info)
    {
        _owner = owner;
        _channel = channel;
        Info = info;
    }

    /// <summary>Ziel.</summary>
    public AutomationTargetInfo Info { get; }

    /// <summary>Name.</summary>
    public string Name => Info.Name;

    /// <summary>Als Spur sichtbar.</summary>
    public bool IsShown
    {
        get => _channel.LaneFor(Info.TargetKey) is { IsVisible: true };
        set
        {
            if (value == IsShown)
            {
                return;
            }

            if (value)
            {
                _owner.Hub.ShowLane(_channel, Info.TargetKey);
            }
            else
            {
                _owner.Hub.HideLane(_channel, Info.TargetKey);
            }
        }
    }

    /// <summary>Hat eine Kurve oder einen Modulator.</summary>
    public bool IsAutomated => _channel.LaneFor(Info.TargetKey) is { Points.Count: > 0 }
        || (_channel.Modulators?.Any(modulator => modulator.IsEnabled && modulator.Targets.Any(target => target.TargetKey == Info.TargetKey)) ?? false);

    /// <summary>Liest neu.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(IsShown));
        OnPropertyChanged(nameof(IsAutomated));
    }
}

/// <summary>
/// Automation-Ansicht: Kanäle mit ihren Spuren, Modus, Zeichenwerkzeuge, Raster, „Automation folgt Clips“ und die
/// Parameterliste des gewählten Kanals.
/// </summary>
public sealed class AutomationViewModel : ObservableObject
{
    private static readonly AutomationMode[] AllModes = [AutomationMode.Read, AutomationMode.Touch, AutomationMode.Latch, AutomationMode.Write, AutomationMode.Trim];
    private static readonly AutomationMode[] BeginnerModes = [AutomationMode.Read, AutomationMode.Touch];
    private static readonly AutomationDrawTool[] AllTools = [AutomationDrawTool.Line, AutomationDrawTool.Curve, AutomationDrawTool.Ramp, AutomationDrawTool.Sine];
    private static readonly AutomationDrawTool[] BeginnerTools = [AutomationDrawTool.Line, AutomationDrawTool.Ramp];

    private readonly ILocalizationService _localizationService;
    private readonly Func<ProjectDocument> _projectProvider;
    private AutomationHub? _hub;
    private AutomationChannelRowViewModel? _selectedRow;
    private AutomationLaneViewModel? _selectedLane;
    private AutomationDrawTool _drawTool = AutomationDrawTool.Line;
    private int _gridIndex = 1;
    private AutomationChannel? _parameterChannel;

    /// <summary>Erzeugt die Ansicht.</summary>
    public AutomationViewModel(ILocalizationService localizationService, AreaLevel level, Func<ProjectDocument> projectProvider)
    {
        _localizationService = localizationService;
        Level = level;
        _projectProvider = projectProvider;
        SetModeCommand = new RelayCommand<AutomationMode>(mode =>
        {
            if (_selectedRow is not null)
            {
                Hub.SetMode(_selectedRow.Channel.Key, mode);
            }
        });
        SetDrawToolCommand = new RelayCommand<AutomationDrawTool>(tool => DrawTool = tool);
        Level.PropertyChanged += (_, _) => RaiseLevelChanged();
        _localizationService.CultureChanged += (_, _) => Rebuild();
    }

    /// <summary>Bedienstufe des Bereichs Automation.</summary>
    public AreaLevel Level { get; }

    /// <summary>Zentrale (nach dem Laden des Projekts gesetzt).</summary>
    public AutomationHub Hub => _hub ?? throw new InvalidOperationException("No project loaded.");

    /// <summary>Kanäle.</summary>
    public ObservableCollection<AutomationChannelRowViewModel> Rows { get; } = [];

    /// <summary>Nur der gewählte Kanal (Reiter „Automation“ in den Details der Spur: die im Arrangement oder Mixer gewählte Spur).</summary>
    public ObservableCollection<AutomationChannelRowViewModel> SelectedRows { get; } = [];

    /// <summary>Gewählter Kanal.</summary>
    public AutomationChannelRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set
        {
            AutomationChannelRowViewModel? previous = _selectedRow;
            if (SetProperty(ref _selectedRow, value))
            {
                previous?.IsSelected = false;
                value?.IsSelected = true;
                SyncSelectedRows();
                RebuildParameterOptions();
                OnPropertyChanged(nameof(SelectedMode));
                OnPropertyChanged(nameof(ModeChoices));
                OnPropertyChanged(nameof(ParameterPanelTitle));
            }
        }
    }

    /// <summary>Spur mit dem zuletzt gewählten Punkt (Zahlenfelder im Experten).</summary>
    public AutomationLaneViewModel? SelectedLane
    {
        get => _selectedLane;
        set
        {
            AutomationLaneViewModel? previous = _selectedLane;
            if (SetProperty(ref _selectedLane, value) && previous is not null && !ReferenceEquals(previous, value))
            {
                previous.SelectedPoint = null;
            }
        }
    }

    /// <summary>Modus des gewählten Kanals.</summary>
    public AutomationMode SelectedMode
    {
        get => _selectedRow is null || _hub is null ? AutomationMode.Read : Hub.ModeOf(_selectedRow.Channel.Key);
        set => SetModeCommand.Execute(value);
    }

    /// <summary>Modi dieser Stufe (Einstieg: Lesen und Touch).</summary>
    public IReadOnlyList<AutomationMode> ModeOptions => Level.IsBeginner ? BeginnerModes : AllModes;

    /// <summary>Werkzeuge dieser Stufe (Einstieg: Linie und Rampe).</summary>
    public IReadOnlyList<AutomationDrawTool> ToolOptions => Level.IsBeginner ? BeginnerTools : AllTools;

    /// <summary>Modi als Segmentschalter.</summary>
    public IReadOnlyList<AutomationChoice<AutomationMode>> ModeChoices => [.. ModeOptions.Select(mode => new AutomationChoice<AutomationMode>(
        mode, ModeName(mode), _localizationService["Automation_Explain" + mode], candidate => candidate == SelectedMode, candidate => SetModeCommand.Execute(candidate)))];

    /// <summary>Werkzeuge als Segmentschalter.</summary>
    public IReadOnlyList<AutomationChoice<AutomationDrawTool>> ToolChoices => [.. ToolOptions.Select(tool => new AutomationChoice<AutomationDrawTool>(
        tool, ToolName(tool), string.Empty, candidate => candidate == DrawTool, candidate => DrawTool = candidate))];

    /// <summary>Setzt den Modus des gewählten Kanals.</summary>
    public IRelayCommand<AutomationMode> SetModeCommand { get; }

    /// <summary>Wählt ein Werkzeug.</summary>
    public IRelayCommand<AutomationDrawTool> SetDrawToolCommand { get; }

    /// <summary>Zeichenwerkzeug.</summary>
    public AutomationDrawTool DrawTool
    {
        get => _drawTool;
        set
        {
            if (SetProperty(ref _drawTool, value))
            {
                OnPropertyChanged(nameof(ToolChoices));
            }
        }
    }

    /// <summary>Raster-Auswahl (1/4, 1/8, 1/16, 1/32, Aus).</summary>
    public IReadOnlyList<string> GridOptions => ["1/4", "1/8", "1/16", "1/32", _localizationService["Automation_GridOff"]];

    /// <summary>Gewähltes Raster.</summary>
    public int GridIndex
    {
        get => _gridIndex;
        set
        {
            if (SetProperty(ref _gridIndex, Math.Clamp(value, 0, 4)))
            {
                OnPropertyChanged(nameof(GridText));
            }
        }
    }

    /// <summary>Raster als Text („Raster 1/8“).</summary>
    public string GridText => _localizationService["Automation_Grid"] + " " + GridOptions[_gridIndex];

    /// <summary>Menü der Raster.</summary>
    public IReadOnlyList<MenuEntryViewModel> GridMenu => [.. GridOptions.Select((label, index) => MenuEntryViewModel.Item(label, new RelayCommand(() => GridIndex = index), index == _gridIndex))];

    /// <summary>Rasterlänge in Schlägen (0 = aus).</summary>
    public double GridBeats => _gridIndex switch
    {
        0 => 1.0,
        1 => 0.5,
        2 => 0.25,
        3 => 0.125,
        _ => 0.0,
    };

    /// <summary>Kleinster gezeichneter Bereich.</summary>
    public double MinimumDrawBeats => GridBeats > 0 ? GridBeats : 0.0625;

    /// <summary>„Automation folgt Clips“.</summary>
    public bool IsFollowingClips
    {
        get => _projectProvider().IsAutomationFollowingClips;
        set
        {
            if (_projectProvider().IsAutomationFollowingClips != value)
            {
                _projectProvider().IsAutomationFollowingClips = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Schläge (Viertel) pro Takt der Anfangstaktart.</summary>
    public int BeatsPerBar => Meter.StartBeatsPerBar;

    /// <summary>Taktartkarte des Projekts (Taktartwechsel).</summary>
    public MeterMap Meter => MeterMap.FromProject(_projectProvider());

    /// <summary>Nach einem Taktartwechsel: Raster und Positionstexte neu melden.</summary>
    public void NotifyMeterChanged()
    {
        OnPropertyChanged(nameof(BeatsPerBar));
        OnPropertyChanged(nameof(Meter));
        foreach (AutomationLaneViewModel lane in Rows.SelectMany(row => row.Lanes))
        {
            lane.NotifyMeterChanged();
        }
    }

    /// <summary>Titel der Parameterliste („Parameter von „Gesang““).</summary>
    public string ParameterPanelTitle => _selectedRow is null
        ? _localizationService["Automation_Parameters"]
        : string.Format(Culture, _localizationService["Automation_ParametersOf"], _selectedRow.Name);

    /// <summary>Parameter des gewählten Kanals.</summary>
    public ObservableCollection<AutomationParameterOptionViewModel> ParameterOptions { get; } = [];

    /// <summary>Fußzeile („6 Automationen im Projekt“).</summary>
    public string AutomationCountText => _hub is null
        ? string.Empty
        : string.Format(Culture, _localizationService[_hub.AutomationCount == 1 ? "Automation_ProjectCountOne" : "Automation_ProjectCount"], _hub.AutomationCount);

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Übersetzt einen Text.</summary>
    public string Text(string resourceKey) => _localizationService[resourceKey];

    /// <summary>Name eines Modus.</summary>
    public string ModeName(AutomationMode mode) => _localizationService["Automation_Mode" + mode];

    /// <summary>Name eines Werkzeugs.</summary>
    public string ToolName(AutomationDrawTool tool) => _localizationService["Automation_Tool" + tool];

    /// <summary>Name des Song-Abschnitts an einer Stelle (vom Hauptfenster gesetzt).</summary>
    public Func<double, string?> SectionNameProvider { get; set; } = _ => null;

    /// <summary>Name des Song-Abschnitts an einer Stelle.</summary>
    public string? SectionNameAt(double beat) => SectionNameProvider(beat);

    /// <summary>Rundet auf das Raster.</summary>
    public double Snap(double beat) => EditGrid.SnapToNearest(beat, GridBeats);

    /// <summary>Liest „Takt.Schlag.Teil“ oder eine Zahl in Schlägen.</summary>
    public bool TryParsePosition(string? text, out double beat)
    {
        beat = 0.0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Trim().Split('.');
        if (parts.Length == 3
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bar)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int beatInBar)
            && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sixteenth))
        {
            beat = Meter.ParsePosition(bar, beatInBar, sixteenth);
            return beat >= 0.0;
        }

        return double.TryParse(text, NumberStyles.Float, Culture, out beat) && beat >= 0.0;
    }

    /// <summary>Übernimmt die Zentrale eines neu geladenen Projekts.</summary>
    public void Load(AutomationHub hub)
    {
        ArgumentNullException.ThrowIfNull(hub);
        if (_hub is not null)
        {
            _hub.LanesChanged -= OnLanesChanged;
        }

        _hub = hub;
        _hub.LanesChanged += OnLanesChanged;
        string? selectedKey = _selectedRow?.Channel.Key;
        Rows.Clear();
        _selectedRow = null;
        _selectedLane = null;
        SelectedRows.Clear();
        Rebuild();
        SelectedRow = Rows.FirstOrDefault(row => row.Channel.Key == selectedKey) ?? Rows.FirstOrDefault();
        OnPropertyChanged(nameof(IsFollowingClips));
    }

    /// <summary>Wählt den Kanal und zeigt die Spur eines Ziels (aus der Geräte-Kette: „Automation zeigen“).</summary>
    public void ShowLane(string channelKey, string targetKey)
    {
        if (_hub?.FindChannel(channelKey) is not AutomationChannel channel)
        {
            return;
        }

        _hub.ShowLane(channel, targetKey);
        AutomationChannelRowViewModel? row = Rows.FirstOrDefault(candidate => candidate.Channel.Key == channelKey);
        if (row is not null)
        {
            row.IsExpanded = true;
            SelectedRow = row;
        }
    }

    /// <summary>Wählt den Kanal einer Spur (Auswahl im Arrangement).</summary>
    public void SelectChannel(string channelKey)
    {
        if (Rows.FirstOrDefault(row => row.Channel.Key == channelKey) is AutomationChannelRowViewModel row)
        {
            SelectedRow = row;
        }
    }

    /// <summary>Aktualisiert die Werte an der Abspielposition (einmal pro Bild, nur wenn sichtbar).</summary>
    public void RefreshValues()
    {
        foreach (AutomationChannelRowViewModel row in Rows)
        {
            if (!row.IsExpanded)
            {
                continue;
            }

            foreach (AutomationLaneViewModel lane in row.Lanes)
            {
                lane.RefreshValue();
                if (_hub?.IsRecording == true)
                {
                    lane.Refresh();
                }
            }
        }
    }

    private void OnLanesChanged(object? sender, EventArgs eventArguments) => Rebuild();

    private void SyncSelectedRows()
    {
        if (SelectedRows.Count == 1 && ReferenceEquals(SelectedRows[0], _selectedRow))
        {
            return;
        }

        SelectedRows.Clear();
        if (_selectedRow is not null)
        {
            SelectedRows.Add(_selectedRow);
        }
    }

    private void Rebuild()
    {
        if (_hub is null)
        {
            return;
        }

        Dictionary<string, AutomationChannelRowViewModel> existing = Rows.ToDictionary(row => row.Channel.Key, StringComparer.Ordinal);
        List<AutomationChannelRowViewModel> ordered = [];
        foreach (AutomationChannel channel in _hub.Channels)
        {
            if (!existing.TryGetValue(channel.Key, out AutomationChannelRowViewModel? row) || !ReferenceEquals(row.Channel, channel))
            {
                row = new AutomationChannelRowViewModel(this, channel);
            }

            row.Rebuild(_hub.TargetsFor(channel));
            ordered.Add(row);
        }

        if (!ordered.SequenceEqual(Rows))
        {
            Rows.Clear();
            foreach (AutomationChannelRowViewModel row in ordered)
            {
                Rows.Add(row);
            }
        }

        if (_selectedRow is not null && !Rows.Contains(_selectedRow))
        {
            SelectedRow = Rows.FirstOrDefault();
        }

        SyncSelectedRows();

        RebuildParameterOptions();
        OnPropertyChanged(nameof(SelectedMode));
        OnPropertyChanged(nameof(ModeChoices));
        OnPropertyChanged(nameof(ToolChoices));
        OnPropertyChanged(nameof(AutomationCountText));
        OnPropertyChanged(nameof(GridOptions));
        OnPropertyChanged(nameof(GridText));
        OnPropertyChanged(nameof(GridMenu));
        OnPropertyChanged(nameof(ParameterPanelTitle));
    }

    private void RebuildParameterOptions()
    {
        if (_selectedRow is null || _hub is null)
        {
            ParameterOptions.Clear();
            return;
        }

        IReadOnlyList<AutomationTargetInfo> targets = _hub.TargetsFor(_selectedRow.Channel);
        if (ReferenceEquals(_parameterChannel, _selectedRow.Channel)
            && ParameterOptions.Select(option => option.Info.TargetKey).SequenceEqual(targets.Select(target => target.TargetKey)))
        {
            foreach (AutomationParameterOptionViewModel option in ParameterOptions)
            {
                option.Refresh();
            }

            return;
        }

        _parameterChannel = _selectedRow.Channel;
        ParameterOptions.Clear();
        foreach (AutomationTargetInfo target in targets)
        {
            ParameterOptions.Add(new AutomationParameterOptionViewModel(this, _selectedRow.Channel, target));
        }
    }

    private void RaiseLevelChanged()
    {
        OnPropertyChanged(nameof(ModeOptions));
        OnPropertyChanged(nameof(ToolOptions));
        OnPropertyChanged(nameof(ModeChoices));
        if (!ToolOptions.Contains(_drawTool))
        {
            DrawTool = AutomationDrawTool.Line;
        }

        OnPropertyChanged(nameof(ToolChoices));
    }
}
