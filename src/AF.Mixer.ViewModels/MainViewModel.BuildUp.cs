using System.Globalization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// „Build-up einfügen“: legt bei Bedarf den Build-up-Effekt auf den Master und automatisiert seine Menge über die
/// letzten Takte vor einem Drop – steigend bis 100 %, am Drop sofort zurück auf 0. Ein einziger Rückgängig-Schritt.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>Wählbare Längen in Takten.</summary>
    public static readonly IReadOnlyList<int> BuildUpBarChoices = [2, 4, 8, 16];

    /// <summary>Spannung der ansteigenden Kurve (langsamer Anfang, steiles Ende).</summary>
    public const double BuildUpTension = 0.5;

    private IRelayCommand? _insertBuildUpCommand;

    /// <summary>Build-up vor dem nächsten Abschnitt nach der Abspielposition (sonst 8 Takte nach ihr).</summary>
    public IRelayCommand InsertBuildUpCommand => _insertBuildUpCommand ??= new RelayCommand(() =>
    {
        double position = _playbackEngine?.PositionBeats ?? 0.0;
        double drop = _project.Sections.Select(section => section.StartBeat).Where(start => start > position + 1e-6).DefaultIfEmpty(double.NaN).Min();
        MeterMap meter = MeterMap.FromProject(_project);
        if (double.IsNaN(drop))
        {
            drop = meter.BarStartBeat(meter.BarAtBeat(position) + 8);
        }

        int availableBars = meter.BarAtBeat(drop) - meter.BarAtBeat(position);
        InsertBuildUp(drop, availableBars >= 8 || availableBars <= 0 ? 8 : Math.Max(2, availableBars));
    });

    /// <summary>
    /// Fügt einen Build-up ein, der am Takt von <paramref name="dropBeat"/> endet und <paramref name="bars"/> Takte
    /// davor beginnt. Vorhandene Punkte der Menge in diesem Bereich werden ersetzt.
    /// </summary>
    /// <returns>Die Effektdefinition auf dem Master (null ohne Geräte-Ansicht oder ohne Platz vor dem Drop).</returns>
    public EffectDefinition? InsertBuildUp(double dropBeat, int bars)
    {
        if (_devices is null)
        {
            return null;
        }

        MeterMap meter = MeterMap.FromProject(_project);
        int dropBar = meter.BarAtBeat(Math.Max(0.0, dropBeat + 1e-6));
        double drop = meter.BarStartBeat(dropBar);
        double start = meter.BarStartBeat(Math.Max(0, dropBar - Math.Max(1, bars)));
        if (drop - start < 1e-6)
        {
            StatusText = _localizationService["Status_BuildUpNoRoom"];
            return null;
        }

        EffectDefinition[] effectsBefore = [.. _project.MasterEffects];
        AutomationLaneDefinition[] lanesBefore = [.. _project.MasterAutomation];
        EffectDefinition? buildUp = _project.MasterEffects.FirstOrDefault(effect => effect.Kind == BuildUpEffect.Kind);
        if (buildUp is null)
        {
            buildUp = new EffectDefinition { Kind = BuildUpEffect.Kind };
            int insertIndex = _project.MasterEffects.FindLastIndex(effect => effect.Kind != LimiterEffect.Kind) + 1;
            _project.MasterEffects.Insert(insertIndex, buildUp);
        }

        string targetKey = RoutingKeys.EffectParameter(buildUp.Identifier, "amount");
        AutomationLaneDefinition? lane = _project.MasterAutomation.FirstOrDefault(candidate => candidate.TargetKey == targetKey);
        if (lane is null)
        {
            lane = new AutomationLaneDefinition { TargetKey = targetKey, Mode = _project.AutomationModes.GetValueOrDefault(RoutingKeys.Master, AutomationMode.Read) };
            _project.MasterAutomation.Add(lane);
        }

        Automation.AutomationLaneState pointsBefore = Automation.AutomationLaneState.Of(lane);
        lane.IsVisible = true;
        lane.Points.RemoveAll(point => point.Beat >= start - 1e-6 && point.Beat <= drop + 1e-6);
        lane.Points.Add(new AutomationPoint { Beat = start, Value = 0.0, Shape = AutomationCurveShape.Curve, Tension = BuildUpTension });
        lane.Points.Add(new AutomationPoint { Beat = drop - (1.0 / 64.0), Value = 100.0, Shape = AutomationCurveShape.Hold });
        lane.Points.Add(new AutomationPoint { Beat = drop, Value = 0.0, Shape = AutomationCurveShape.Linear });
        lane.Points.Sort((first, second) => first.Beat.CompareTo(second.Beat));

        BuildUpEdit edit = new(
            this,
            new MasterSnapshot([.. effectsBefore], [.. lanesBefore], lane, pointsBefore),
            new MasterSnapshot([.. _project.MasterEffects], [.. _project.MasterAutomation], lane, Automation.AutomationLaneState.Of(lane)));
        ApplyMasterSnapshotChanges();
        UndoHistory.Record(edit);
        _hasUnsavedChanges = true;
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_BuildUpInserted"], bars, dropBar + 1);
        return buildUp;
    }

    /// <summary>Einträge „Build-up bis hier“ im Menü des Lineals (Drop am Takt der Stelle).</summary>
    private List<MenuEntryViewModel> BuildBuildUpMenuEntries(double beat)
    {
        MeterMap meter = MeterMap.FromProject(_project);
        int dropBar = meter.BarAtBeat(Math.Max(0.0, beat));
        if (dropBar <= 0)
        {
            return [];
        }

        CultureInfo culture = _localizationService.CurrentCulture;
        double drop = meter.BarStartBeat(dropBar);
        List<MenuEntryViewModel> lengths = [.. BuildUpBarChoices.Where(bars => bars <= dropBar).Select(bars => MenuEntryViewModel.Item(
            string.Format(culture, _localizationService["BuildUp_Bars"], bars),
            new RelayCommand(() => InsertBuildUp(drop, bars))))];
        if (lengths.Count == 0)
        {
            lengths.Add(MenuEntryViewModel.Item(string.Format(culture, _localizationService["BuildUp_Bars"], dropBar), new RelayCommand(() => InsertBuildUp(drop, dropBar))));
        }

        return [MenuEntryViewModel.Submenu(string.Format(culture, _localizationService["BuildUp_ToBar"], dropBar + 1), lengths)];
    }

    // Kette und Kurven des Masters an Engine, Geräte- und Automation-Ansicht weitergeben.
    private void ApplyMasterSnapshotChanges()
    {
        if (_devices is not null)
        {
            _devices.RefreshChain(_devices.MasterTarget);
        }

        _automationHub?.RefreshEngine();
        _playbackEngine?.RefreshAutomation();
    }

    private void RestoreMasterSnapshot(MasterSnapshot snapshot)
    {
        _project.MasterEffects.Clear();
        _project.MasterEffects.AddRange(snapshot.Effects);
        _project.MasterAutomation.Clear();
        _project.MasterAutomation.AddRange(snapshot.Lanes);
        snapshot.AmountPoints.ApplyTo(snapshot.AmountLane);
        ApplyMasterSnapshotChanges();
        _hasUnsavedChanges = true;
    }

    // Stand des Masters vor bzw. nach dem Einfügen; die Objekte bleiben dieselben, damit ältere Schritte weiter passen.
    private sealed record MasterSnapshot(EffectDefinition[] Effects, AutomationLaneDefinition[] Lanes, AutomationLaneDefinition AmountLane, Automation.AutomationLaneState AmountPoints);

    private sealed class BuildUpEdit(MainViewModel owner, MasterSnapshot before, MasterSnapshot after) : IUndoableEdit
    {
        public string DescriptionKey => "Edit_InsertBuildUp";

        public void Undo() => owner.RestoreMasterSnapshot(before);

        public void Redo() => owner.RestoreMasterSnapshot(after);
    }
}
