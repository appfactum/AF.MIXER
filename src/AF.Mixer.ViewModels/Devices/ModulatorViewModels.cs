using AF.Mixer.Model;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Karte eines LFO in der Geräte-Kette: Form, Tempo, Ziele mit Tiefe.</summary>
public sealed class ModulatorViewModel : ObservableObject
{
    private const double MinimumRateHertz = 0.05;
    private const double MaximumRateHertz = 20.0;

    private readonly DevicesViewModel _owner;
    private readonly DeviceTargetViewModel _target;

    /// <summary>Erzeugt die Karte.</summary>
    public ModulatorViewModel(DevicesViewModel owner, DeviceTargetViewModel target, ModulatorDefinition definition)
    {
        _owner = owner;
        _target = target;
        Definition = definition;
        RemoveCommand = new RelayCommand(() => _owner.RemoveModulator(_target, Definition));
        RebuildTargets();
    }

    /// <summary>Modell.</summary>
    public ModulatorDefinition Definition { get; }

    /// <summary>Name („LFO 1“).</summary>
    public string Name => Definition.Name;

    /// <summary>Kennzeichnung „Modulator“.</summary>
    public string KindText => _owner.Text("Modulator_Kind");

    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled
    {
        get => Definition.IsEnabled;
        set
        {
            if (value != Definition.IsEnabled)
            {
                _owner.ChangeModulator(_target, Definition, nameof(IsEnabled), !value, value, (modulator, enabled) => modulator.IsEnabled = enabled);
            }
        }
    }

    /// <summary>Form.</summary>
    public ModulatorShape Shape => Definition.Shape;

    /// <summary>Name der Form.</summary>
    public string ShapeText => _owner.ShapeName(Definition.Shape);

    /// <summary>Auswahl der Form.</summary>
    public IReadOnlyList<MenuEntryViewModel> ShapeMenu => [.. DevicesViewModel.ModulatorShapes.Select(shape => MenuEntryViewModel.Item(
        _owner.ShapeName(shape),
        new RelayCommand(() => _owner.ChangeModulator(_target, Definition, nameof(Shape), Definition.Shape, shape, (modulator, value) => modulator.Shape = value)),
        shape == Definition.Shape))];

    /// <summary>Tempo-synchron.</summary>
    public bool IsSynced
    {
        get => Definition.IsSynced;
        set
        {
            if (value != Definition.IsSynced)
            {
                _owner.ChangeModulator(_target, Definition, nameof(IsSynced), !value, value, (modulator, synced) => modulator.IsSynced = synced);
            }
        }
    }

    /// <summary>Tempo als Text („1/8 synchron“, „2,0 Hz“).</summary>
    public string RateText => Definition.IsSynced
        ? _owner.PeriodText(Definition.PeriodBeats) + " " + _owner.Text("Modulator_Synced")
        : Definition.RateHertz.ToString(Definition.RateHertz < 1.0 ? "0.00" : "0.0", _owner.Culture) + " Hz";

    /// <summary>Auswahl der synchronen Periode.</summary>
    public IReadOnlyList<MenuEntryViewModel> PeriodMenu => [.. DevicesViewModel.SyncedPeriods.Select(period => MenuEntryViewModel.Item(
        _owner.PeriodText(period),
        new RelayCommand(() => _owner.ChangeModulator(_target, Definition, nameof(Definition.PeriodBeats), Definition.PeriodBeats, period, (modulator, value) =>
        {
            modulator.PeriodBeats = value;
            modulator.IsSynced = true;
        })),
        Definition.IsSynced && Math.Abs(period - Definition.PeriodBeats) < 1e-9))];

    /// <summary>Freie Frequenz als Reglerstellung 0 … 1 (logarithmisch).</summary>
    public double RatePosition
    {
        get => Math.Log(Math.Clamp(Definition.RateHertz, MinimumRateHertz, MaximumRateHertz) / MinimumRateHertz) / Math.Log(MaximumRateHertz / MinimumRateHertz);
        set
        {
            double rate = MinimumRateHertz * Math.Pow(MaximumRateHertz / MinimumRateHertz, Math.Clamp(value, 0.0, 1.0));
            if (Math.Abs(rate - Definition.RateHertz) > 1e-6)
            {
                _owner.ChangeModulator(_target, Definition, nameof(Definition.RateHertz), Definition.RateHertz, rate, (modulator, hertz) => modulator.RateHertz = hertz);
            }
        }
    }

    /// <summary>Ziele.</summary>
    public IReadOnlyList<ModulatorTargetViewModel> Targets { get; private set; } = [];

    /// <summary>True ohne Ziele (Hinweis „Rechtsklick auf einen Regler“).</summary>
    public bool HasNoTargets => Definition.Targets.Count == 0;

    /// <summary>Menü „+ Ziel“.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddTargetMenu => [.. _owner.TargetsFor(_target)
        .Where(info => Definition.Targets.All(existing => existing.TargetKey != info.TargetKey))
        .Select(info => MenuEntryViewModel.Item(info.Name, new RelayCommand(() => _owner.ToggleModulatorTarget(_target, Definition, info.TargetKey))))];

    /// <summary>Entfernt den LFO.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Liest alles neu.</summary>
    public void Refresh()
    {
        RebuildTargets();
        OnPropertyChanged(string.Empty);
    }

    // Die Ziele bleiben dieselben Objekte, solange sich an der Liste nichts ändert – sonst würde jeder Schritt am
    // Tiefe-Schieber die Zeile (und damit den Schieber unter der Maus) neu erzeugen und das Ziehen abreißen.
    private void RebuildTargets()
    {
        IReadOnlyList<AutomationTargetInfo> infos = _owner.TargetsFor(_target);
        string NameOf(ModulatorTarget target) => infos.FirstOrDefault(info => info.TargetKey == target.TargetKey)?.Name ?? target.TargetKey;
        if (Targets.Count == Definition.Targets.Count && Targets.Zip(Definition.Targets).All(pair => ReferenceEquals(pair.First.Definition, pair.Second)))
        {
            foreach (ModulatorTargetViewModel existing in Targets)
            {
                existing.Refresh(NameOf(existing.Definition));
            }

            return;
        }

        Targets = [.. Definition.Targets.Select(target => Targets.FirstOrDefault(existing => ReferenceEquals(existing.Definition, target)) is { } kept
            ? kept.Refreshed(NameOf(target))
            : new ModulatorTargetViewModel(this, target, NameOf(target)))];
    }

    internal void ChangeDepth(ModulatorTarget target, double depth)
        => _owner.ChangeModulator(_target, Definition, "depth:" + target.TargetKey, target.Depth, depth, (_, value) => target.Depth = value);

    internal void RemoveTarget(ModulatorTarget target) => _owner.ToggleModulatorTarget(_target, Definition, target.TargetKey);

    internal CultureInfo Culture => _owner.Culture;
}

/// <summary>Ein Ziel eines LFO mit Tiefe („→ Cutoff 35 %“).</summary>
public sealed class ModulatorTargetViewModel : ObservableObject
{
    private readonly ModulatorViewModel _modulator;

    internal ModulatorTargetViewModel(ModulatorViewModel modulator, ModulatorTarget definition, string name)
    {
        _modulator = modulator;
        Definition = definition;
        Name = name;
        RemoveCommand = new RelayCommand(() => _modulator.RemoveTarget(Definition));
    }

    /// <summary>Modell.</summary>
    public ModulatorTarget Definition { get; }

    /// <summary>Name des Ziels.</summary>
    public string Name { get; private set; }

    /// <summary>Liest Name und Tiefe neu (nach Reglern, Rückgängig, Sprache) – das Objekt bleibt dasselbe.</summary>
    internal void Refresh(string name)
    {
        Name = name;
        OnPropertyChanged(string.Empty);
    }

    internal ModulatorTargetViewModel Refreshed(string name)
    {
        Refresh(name);
        return this;
    }

    /// <summary>Tiefe 0 … 1.</summary>
    public double Depth
    {
        get => Definition.Depth;
        set
        {
            double clampedValue = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(clampedValue - Definition.Depth) > 1e-6)
            {
                _modulator.ChangeDepth(Definition, clampedValue);
            }
        }
    }

    /// <summary>Tiefe als Text.</summary>
    public string DepthText => (Definition.Depth * 100.0).ToString("0", _modulator.Culture) + " %";

    /// <summary>Entfernt das Ziel.</summary>
    public IRelayCommand RemoveCommand { get; }
}
